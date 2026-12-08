package app.wordchain.billing

import kotlin.random.Random
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.flow.Flow
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.launch
import kotlinx.coroutines.withTimeoutOrNull

// 커피 후원(ADR-0060). About 화면 아래 버튼 하나에서만 시작한다 — 다른 화면에서 결제를 권하지 않는다.
// - 어른 확인(두 자리 × 두 자리 곱셈)을 통과해야만 결제 흐름에 들어간다.
// - Play 결제 게이트웨이는 어른 확인을 처음 통과한 뒤에 만들고 연결한다. 앱 시작·다른 화면에서는 만들지 않는다
//   (ADR-0060 §2의 7·§3). 끝내지 못한 구매는 그 연결 뒤에 조용히 마무리한다.
// - 상품 "coffee"는 일회성 소모성. 결제되면 소비(consume)한다 — 소비가 곧 확인(acknowledge)이다.
// - 아무 기능도 열지 않는다. "고마워요!"만 보인다.
// - 구매 토큰·주문 정보를 로그에 쓰지 않는다(이 패키지는 로그를 쓰지 않는다).
// 화면은 [CoffeeSupport]에만 기대고, Play 결제 라이브러리 타입은 PlayBillingGateway.kt 안에만 있다.

/** Play 결제 상품 id(일회성 소모성). */
const val COFFEE_PRODUCT_ID = "coffee"

/** 어른 확인 문제: [a] × [b](두 자리 × 두 자리, ADR-0060). 아이가 단번에 풀기 어렵고 어른은 풀 수 있는 정도. */
data class AdultQuestion(val a: Int, val b: Int) {
    val answer: Int get() = a * b
    val text: String get() = "$a × $b = ?"
}

object AdultGate {
    /**
     * 12~19 × 12~19 (답 144~361). 10·11은 너무 쉬워(×10, ×11) 뺀다. 20 이상은 어른도 암산이 길어져 뺀다.
     */
    fun newQuestion(random: Random): AdultQuestion =
        AdultQuestion(random.nextInt(MIN_FACTOR, MAX_FACTOR + 1), random.nextInt(MIN_FACTOR, MAX_FACTOR + 1))

    /** 숫자만 받는다. 앞뒤 공백은 무시. */
    fun isCorrect(question: AdultQuestion, input: String): Boolean {
        val digits = input.trim()
        if (digits.isEmpty() || digits.length > MAX_ANSWER_LENGTH || !digits.all { it in '0'..'9' }) return false
        return digits.toInt() == question.answer
    }

    const val MAX_ANSWER_LENGTH = 4
    const val MIN_FACTOR = 12
    const val MAX_FACTOR = 19
}

/** 후원 창의 상태(화면이 그대로 그린다). */
sealed interface CoffeeUi {
    /** 창 없음. */
    data object Idle : CoffeeUi

    /** 어른 확인 문제. [wrongBefore]면 "답이 달라요" 줄을 보인다. */
    data class AdultCheck(val question: AdultQuestion, val wrongBefore: Boolean = false) : CoffeeUi

    /** Play 스토어와 이야기하는 중(결제 창이 떠 있는 동안도). */
    data object Working : CoffeeUi

    /** 결제를 기다리는 중(보류 결제). */
    data object Pending : CoffeeUi

    data object Thanks : CoffeeUi

    /** Play 스토어 없음·상품 없음·연결 실패·결제 오류. */
    data object Unavailable : CoffeeUi
}

/** 화면이 기대는 인터페이스. */
interface CoffeeSupport {
    val state: StateFlow<CoffeeUi>

    /** "커피 한 잔" 버튼 → 어른 확인 문제. */
    fun request()

    /** 어른 확인 답. 맞으면 결제 흐름, 틀리면 새 문제. */
    fun answer(input: String)

    /** 창 닫기. */
    fun dismiss()
}

/** Play 결제에서 온 구매 소식. */
sealed interface PurchaseUpdate {
    /** 결제 끝. [token]은 소비할 때만 쓴다(화면·로그에 내보내지 않는다). */
    class Purchased(val token: String) : PurchaseUpdate {
        override fun toString(): String = "Purchased(<hidden>)"
    }

    data object Pending : PurchaseUpdate

    data object Canceled : PurchaseUpdate

    data object Failed : PurchaseUpdate
}

/** Play 결제와의 경계. 앱에서는 PlayBillingGateway, 시험에서는 가짜. 모든 함수는 화면 스레드에서 부른다. */
interface BillingGateway {
    /** 결제 서비스에 붙는다. 이미 붙어 있으면 바로 참. Play 스토어가 없거나 실패하면 거짓. */
    suspend fun connect(): Boolean

    /** 상품 [COFFEE_PRODUCT_ID]를 찾았는가. */
    suspend fun findCoffee(): Boolean

    /** 결제 창을 띄운다(먼저 [findCoffee]가 참이어야 한다). 띄우지 못하면 거짓. 결과는 [updates]로 온다. */
    suspend fun launchCoffee(): Boolean

    /** 결제 창의 결과. */
    val updates: Flow<PurchaseUpdate>

    /** 결제는 끝났지만 아직 소비하지 않은 커피 구매의 토큰(앱이 꺼졌다 켜진 때 등). */
    suspend fun unfinishedCoffeeTokens(): List<String>

    /** 소비(= 확인). 성공하면 참. */
    suspend fun consume(token: String): Boolean

    fun close()
}

/**
 * 후원 흐름. [scope]는 화면 스레드의 범위(ViewModel). 판정 없음 — Play가 알려 준 결과를 보여 주기만 한다.
 *
 * [gatewayFactory]는 어른 확인을 처음 통과했을 때 한 번만 불린다(ADR-0060 §2의 7). 그 전에는 Play 결제 쪽 객체가 없다.
 */
class CoffeeDonation(
    private val gatewayFactory: () -> BillingGateway,
    private val scope: CoroutineScope,
    private val random: Random = Random.Default,
) : CoffeeSupport {
    private val _state = MutableStateFlow<CoffeeUi>(CoffeeUi.Idle)
    override val state: StateFlow<CoffeeUi> = _state.asStateFlow()

    /** 어른 확인을 통과하기 전에는 null. */
    private var gateway: BillingGateway? = null

    /** 게이트웨이를 처음 쓸 때 만들고 결제 결과를 듣기 시작한다. 어른 확인 통과 뒤에만 부른다. */
    private fun openGateway(): BillingGateway =
        gateway ?: gatewayFactory().also { g ->
            gateway = g
            scope.launch { g.updates.collect { onUpdate(g, it) } }
        }

    override fun request() {
        if (_state.value != CoffeeUi.Idle) return
        _state.value = CoffeeUi.AdultCheck(AdultGate.newQuestion(random))
    }

    override fun answer(input: String) {
        val check = _state.value as? CoffeeUi.AdultCheck ?: return
        if (!AdultGate.isCorrect(check.question, input)) {
            _state.value = CoffeeUi.AdultCheck(AdultGate.newQuestion(random), wrongBefore = true)
            return
        }
        _state.value = CoffeeUi.Working
        val g = openGateway()
        scope.launch { buy(g) }
    }

    override fun dismiss() {
        // 결제 창이 떠 있는 동안에는 닫지 않는다(결과가 곧 온다).
        if (_state.value == CoffeeUi.Working) return
        _state.value = CoffeeUi.Idle
    }

    private suspend fun buy(gateway: BillingGateway) {
        // 결제 창을 띄우기 전까지가 너무 오래 걸리면(Play 스토어가 답하지 않음) "지금은 안 돼요"로 — "잠시만요"에 갇히지 않게.
        val launched = withTimeoutOrNull(PREPARE_TIMEOUT_MS) {
            if (!gateway.connect()) return@withTimeoutOrNull false
            // 끝내지 못한 구매(보류였다가 끝난 것, 앱이 꺼져 소비하지 못한 것)는 이 연결 뒤에 조용히 마무리한다.
            consumeLeftovers(gateway)
            gateway.findCoffee() && gateway.launchCoffee()
        } ?: false
        if (!launched) unavailable()
        // 결과는 updates로 온다.
    }

    private suspend fun consumeLeftovers(gateway: BillingGateway) {
        for (token in gateway.unfinishedCoffeeTokens()) gateway.consume(token)
    }

    private suspend fun onUpdate(gateway: BillingGateway, update: PurchaseUpdate) {
        val waiting = _state.value == CoffeeUi.Working || _state.value == CoffeeUi.Pending
        when (update) {
            is PurchaseUpdate.Purchased -> {
                val consumed = gateway.consume(update.token)
                // 창을 연 흐름이 아니면(늦게 끝난 보류 결제 등) 조용히 소비만 한다.
                if (waiting) _state.value = if (consumed) CoffeeUi.Thanks else CoffeeUi.Unavailable
            }
            PurchaseUpdate.Pending -> if (waiting) _state.value = CoffeeUi.Pending
            PurchaseUpdate.Canceled -> if (waiting) _state.value = CoffeeUi.Idle
            PurchaseUpdate.Failed -> if (waiting) unavailable()
        }
    }

    private fun unavailable() {
        _state.value = CoffeeUi.Unavailable
    }

    /** 게이트웨이를 만든 적이 있을 때만 닫는다(만들지 않았으면 아무것도 하지 않는다). */
    fun close() {
        gateway?.close()
        gateway = null
    }

    companion object {
        /** 연결·상품 찾기·결제 창 띄우기까지의 한도. */
        const val PREPARE_TIMEOUT_MS = 15_000L
    }
}
