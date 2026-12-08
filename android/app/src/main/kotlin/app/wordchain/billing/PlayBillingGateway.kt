package app.wordchain.billing

import android.app.Activity
import android.content.Context
import com.android.billingclient.api.BillingClient
import com.android.billingclient.api.BillingClientStateListener
import com.android.billingclient.api.BillingFlowParams
import com.android.billingclient.api.BillingResult
import com.android.billingclient.api.ConsumeParams
import com.android.billingclient.api.PendingPurchasesParams
import com.android.billingclient.api.ProductDetails
import com.android.billingclient.api.Purchase
import com.android.billingclient.api.PurchasesUpdatedListener
import com.android.billingclient.api.QueryProductDetailsParams
import com.android.billingclient.api.QueryPurchasesParams
import com.android.billingclient.api.consumePurchase
import com.android.billingclient.api.queryProductDetails
import com.android.billingclient.api.queryPurchasesAsync
import kotlin.coroutines.resume
import kotlinx.coroutines.channels.BufferOverflow
import kotlinx.coroutines.flow.Flow
import kotlinx.coroutines.flow.MutableSharedFlow
import kotlinx.coroutines.flow.asSharedFlow
import kotlinx.coroutines.suspendCancellableCoroutine

/**
 * Play 결제 라이브러리(billing-ktx)로 만든 [BillingGateway]. 라이브러리 타입은 이 파일 밖으로 나가지 않는다.
 * - 어른 확인을 통과한 뒤에만 만든다(CoffeeDonation의 gatewayFactory — ADR-0060 §2의 7). 앱 시작 경로에서 만들지 않는다.
 * - 결제 창은 Activity가 있어야 띄울 수 있다 — [host]가 지금 화면의 Activity를 준다(없으면 null).
 * - 로그를 쓰지 않는다(구매 토큰·주문 정보가 남지 않게).
 * - 인터넷 권한이 없다: 결제는 Play 스토어 앱이 처리한다(ADR-0060).
 */
class PlayBillingGateway(context: Context, private val host: () -> Activity?) : BillingGateway {
    private val _updates = MutableSharedFlow<PurchaseUpdate>(extraBufferCapacity = 8, onBufferOverflow = BufferOverflow.DROP_OLDEST)
    override val updates: Flow<PurchaseUpdate> = _updates.asSharedFlow()

    private val listener = PurchasesUpdatedListener { result, purchases -> onPurchasesUpdated(result, purchases) }

    private val client: BillingClient = BillingClient.newBuilder(context.applicationContext)
        .setListener(listener)
        .enablePendingPurchases(PendingPurchasesParams.newBuilder().enableOneTimeProducts().build())
        .enableAutoServiceReconnection()
        .build()

    private var coffee: ProductDetails? = null

    override suspend fun connect(): Boolean {
        if (client.isReady) return true
        return suspendCancellableCoroutine { cont ->
            client.startConnection(object : BillingClientStateListener {
                override fun onBillingSetupFinished(result: BillingResult) {
                    if (cont.isActive) cont.resume(result.responseCode == BillingClient.BillingResponseCode.OK)
                }

                override fun onBillingServiceDisconnected() {
                    if (cont.isActive) cont.resume(false)
                }
            })
        }
    }

    override suspend fun findCoffee(): Boolean {
        val params = QueryProductDetailsParams.newBuilder()
            .setProductList(
                listOf(
                    QueryProductDetailsParams.Product.newBuilder()
                        .setProductId(COFFEE_PRODUCT_ID)
                        .setProductType(BillingClient.ProductType.INAPP)
                        .build(),
                ),
            )
            .build()
        val result = runCatching { client.queryProductDetails(params) }.getOrNull() ?: return false
        if (result.billingResult.responseCode != BillingClient.BillingResponseCode.OK) return false
        coffee = result.productDetailsList?.firstOrNull { it.productId == COFFEE_PRODUCT_ID }
        return coffee != null
    }

    override suspend fun launchCoffee(): Boolean {
        val details = coffee ?: return false
        val activity = host() ?: return false
        val product = BillingFlowParams.ProductDetailsParams.newBuilder().setProductDetails(details)
        details.oneTimePurchaseOfferDetailsList?.firstOrNull()?.offerToken?.let { product.setOfferToken(it) }
        val params = BillingFlowParams.newBuilder().setProductDetailsParamsList(listOf(product.build())).build()
        val result = runCatching { client.launchBillingFlow(activity, params) }.getOrNull() ?: return false
        return result.responseCode == BillingClient.BillingResponseCode.OK
    }

    override suspend fun unfinishedCoffeeTokens(): List<String> {
        val params = QueryPurchasesParams.newBuilder().setProductType(BillingClient.ProductType.INAPP).build()
        val result = runCatching { client.queryPurchasesAsync(params) }.getOrNull() ?: return emptyList()
        if (result.billingResult.responseCode != BillingClient.BillingResponseCode.OK) return emptyList()
        return result.purchasesList
            .filter { it.isCoffee() && it.purchaseState == Purchase.PurchaseState.PURCHASED }
            .map { it.purchaseToken }
    }

    override suspend fun consume(token: String): Boolean {
        val params = ConsumeParams.newBuilder().setPurchaseToken(token).build()
        val result = runCatching { client.consumePurchase(params) }.getOrNull() ?: return false
        return result.billingResult.responseCode == BillingClient.BillingResponseCode.OK
    }

    override fun close() {
        client.endConnection()
    }

    private fun onPurchasesUpdated(result: BillingResult, purchases: List<Purchase>?) {
        val update = when (result.responseCode) {
            BillingClient.BillingResponseCode.OK -> {
                val mine = purchases.orEmpty().filter { it.isCoffee() }
                val done = mine.firstOrNull { it.purchaseState == Purchase.PurchaseState.PURCHASED }
                when {
                    done != null -> PurchaseUpdate.Purchased(done.purchaseToken)
                    mine.any { it.purchaseState == Purchase.PurchaseState.PENDING } -> PurchaseUpdate.Pending
                    else -> PurchaseUpdate.Failed
                }
            }
            BillingClient.BillingResponseCode.USER_CANCELED -> PurchaseUpdate.Canceled
            else -> PurchaseUpdate.Failed
        }
        _updates.tryEmit(update)
    }

    private fun Purchase.isCoffee(): Boolean = COFFEE_PRODUCT_ID in products
}
