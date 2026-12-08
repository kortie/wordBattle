package app.wordchain.billing

import kotlin.random.Random
import kotlinx.coroutines.ExperimentalCoroutinesApi
import kotlinx.coroutines.awaitCancellation
import kotlinx.coroutines.test.advanceTimeBy
import kotlinx.coroutines.flow.Flow
import kotlinx.coroutines.flow.MutableSharedFlow
import kotlinx.coroutines.test.TestScope
import kotlinx.coroutines.test.UnconfinedTestDispatcher
import kotlinx.coroutines.test.runTest
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Test

/** 커피 후원 흐름(ADR-0060) — 가짜 Play 결제로. */
@OptIn(ExperimentalCoroutinesApi::class)
class CoffeeDonationTest {
    private class FakeGateway : BillingGateway {
        var connectOk = true
        var hasCoffee = true
        var launchOk = true
        var consumeOk = true
        var leftovers = mutableListOf<String>()
        val consumed = mutableListOf<String>()
        var connectCalls = 0
        var launchCalls = 0
        var closed = false
        val flow = MutableSharedFlow<PurchaseUpdate>(extraBufferCapacity = 8)
        override val updates: Flow<PurchaseUpdate> = flow

        var connectHangs = false

        override suspend fun connect(): Boolean {
            connectCalls++
            if (connectHangs) awaitCancellation()
            return connectOk
        }

        override suspend fun findCoffee(): Boolean = hasCoffee

        override suspend fun launchCoffee(): Boolean {
            launchCalls++
            return launchOk
        }

        override suspend fun unfinishedCoffeeTokens(): List<String> = leftovers.toList().also { leftovers.clear() }

        override suspend fun consume(token: String): Boolean {
            consumed += token
            return consumeOk
        }

        override fun close() {
            closed = true
        }
    }

    /** 게이트웨이를 만든 횟수를 세는 공장. */
    private class CountingFactory(val gateway: FakeGateway) : () -> BillingGateway {
        var created = 0
        override fun invoke(): BillingGateway {
            created++
            return gateway
        }
    }

    private fun TestScope.donation(gateway: FakeGateway) = CoffeeDonation({ gateway }, backgroundScope, Random(1))

    private fun TestScope.donation(factory: CountingFactory) = CoffeeDonation(factory, backgroundScope, Random(1))

    private fun CoffeeDonation.passAdultCheck() {
        request()
        passAdultCheckAgain()
    }

    /** 이미 문제가 떠 있을 때 맞게 답한다. */
    private fun CoffeeDonation.passAdultCheckAgain() {
        val q = (state.value as CoffeeUi.AdultCheck).question
        answer(q.answer.toString())
    }

    @Test
    fun adultGate_questionsAreTwoDigitTimesTwoDigit() {
        val r = Random(7)
        repeat(500) {
            val q = AdultGate.newQuestion(r)
            assertTrue(q.a in 12..19)
            assertTrue(q.b in 12..19)
            assertTrue(q.answer in 144..361)
            assertTrue(q.answer.toString().length <= AdultGate.MAX_ANSWER_LENGTH)
            assertEquals("${q.a} × ${q.b} = ?", q.text)
        }
    }

    @Test
    fun adultGate_checksDigitsOnly() {
        val q = AdultQuestion(13, 7)
        assertTrue(AdultGate.isCorrect(q, "91"))
        assertTrue(AdultGate.isCorrect(q, " 91 "))
        assertFalse(AdultGate.isCorrect(q, "90"))
        assertFalse(AdultGate.isCorrect(q, ""))
        assertFalse(AdultGate.isCorrect(q, "9 1"))
        assertFalse(AdultGate.isCorrect(q, "-91"))
        assertFalse(AdultGate.isCorrect(q, "91.0"))
        assertFalse(AdultGate.isCorrect(q, "00091"))
    }

    @Test
    fun gateway_notCreated_untilAdultCheckPassed() = runTest(UnconfinedTestDispatcher()) {
        val f = CountingFactory(FakeGateway())
        val d = donation(f)
        // 흐름 객체를 만들어도(About 화면에 들어와도) 게이트웨이는 없다.
        assertEquals(0, f.created)
        d.request()
        val q = (d.state.value as CoffeeUi.AdultCheck).question
        d.answer((q.answer + 1).toString())
        d.dismiss()
        assertEquals(0, f.created)
        assertEquals(0, f.gateway.connectCalls)
        // 만들지 않았으면 닫을 것도 없다.
        d.close()
        assertFalse(f.gateway.closed)
    }

    @Test
    fun gateway_createdAndConnected_afterAdultCheck_once() = runTest(UnconfinedTestDispatcher()) {
        val f = CountingFactory(FakeGateway())
        val d = donation(f)
        d.passAdultCheck()
        assertEquals(1, f.created)
        assertEquals(1, f.gateway.connectCalls)
        assertEquals(1, f.gateway.launchCalls)
        f.gateway.flow.emit(PurchaseUpdate.Canceled)
        // 통과는 기억하지 않는다: 다시 누르면 새 문제. 게이트웨이는 다시 만들지 않는다.
        d.request()
        assertTrue(d.state.value is CoffeeUi.AdultCheck)
        assertEquals(1, f.gateway.launchCalls)
        d.passAdultCheckAgain()
        assertEquals(1, f.created)
        assertEquals(2, f.gateway.launchCalls)
        d.close()
        assertTrue(f.gateway.closed)
    }

    @Test
    fun noBilling_beforeAdultCheck() = runTest(UnconfinedTestDispatcher()) {
        val g = FakeGateway()
        val d = donation(g)
        d.request()
        assertTrue(d.state.value is CoffeeUi.AdultCheck)
        assertEquals(0, g.connectCalls)
        assertEquals(0, g.launchCalls)
    }

    @Test
    fun wrongAnswer_newQuestion_noBilling() = runTest(UnconfinedTestDispatcher()) {
        val g = FakeGateway()
        val d = donation(g)
        d.request()
        val q = (d.state.value as CoffeeUi.AdultCheck).question
        d.answer((q.answer + 1).toString())
        val s = d.state.value as CoffeeUi.AdultCheck
        assertTrue(s.wrongBefore)
        assertEquals(0, g.connectCalls)
        assertEquals(0, g.launchCalls)
        d.dismiss()
        assertEquals(CoffeeUi.Idle, d.state.value)
    }

    @Test
    fun answerWithoutRequest_isIgnored() = runTest(UnconfinedTestDispatcher()) {
        val g = FakeGateway()
        val d = donation(g)
        d.answer("91")
        assertEquals(CoffeeUi.Idle, d.state.value)
        assertEquals(0, g.connectCalls)
    }

    @Test
    fun purchase_consumed_thanks() = runTest(UnconfinedTestDispatcher()) {
        val g = FakeGateway()
        val d = donation(g)
        d.passAdultCheck()
        assertEquals(1, g.launchCalls)
        assertEquals(CoffeeUi.Working, d.state.value)
        // 결제 창이 떠 있는 동안 닫기는 무시
        d.dismiss()
        assertEquals(CoffeeUi.Working, d.state.value)
        g.flow.emit(PurchaseUpdate.Purchased("tok-1"))
        assertEquals(listOf("tok-1"), g.consumed)
        assertEquals(CoffeeUi.Thanks, d.state.value)
        d.dismiss()
        assertEquals(CoffeeUi.Idle, d.state.value)
    }

    @Test
    fun consumeFails_unavailable() = runTest(UnconfinedTestDispatcher()) {
        val g = FakeGateway().apply { consumeOk = false }
        val d = donation(g)
        d.passAdultCheck()
        g.flow.emit(PurchaseUpdate.Purchased("tok-1"))
        assertEquals(CoffeeUi.Unavailable, d.state.value)
    }

    @Test
    fun noPlayStore_unavailable() = runTest(UnconfinedTestDispatcher()) {
        val g = FakeGateway().apply { connectOk = false }
        val d = donation(g)
        d.passAdultCheck()
        assertEquals(CoffeeUi.Unavailable, d.state.value)
        assertEquals(0, g.launchCalls)
    }

    @Test
    fun playStoreSilent_timesOut_unavailable() = runTest(UnconfinedTestDispatcher()) {
        val g = FakeGateway().apply { connectHangs = true }
        val d = donation(g)
        d.passAdultCheck()
        assertEquals(CoffeeUi.Working, d.state.value)
        advanceTimeBy(CoffeeDonation.PREPARE_TIMEOUT_MS + 1)
        assertEquals(CoffeeUi.Unavailable, d.state.value)
        assertEquals(0, g.launchCalls)
    }

    @Test
    fun noProduct_unavailable()= runTest(UnconfinedTestDispatcher()) {
        val g = FakeGateway().apply { hasCoffee = false }
        val d = donation(g)
        d.passAdultCheck()
        assertEquals(CoffeeUi.Unavailable, d.state.value)
        assertEquals(0, g.launchCalls)
    }

    @Test
    fun launchFails_unavailable() = runTest(UnconfinedTestDispatcher()) {
        val g = FakeGateway().apply { launchOk = false }
        val d = donation(g)
        d.passAdultCheck()
        assertEquals(CoffeeUi.Unavailable, d.state.value)
    }

    @Test
    fun canceled_backToIdle_failed_unavailable() = runTest(UnconfinedTestDispatcher()) {
        val g = FakeGateway()
        val d = donation(g)
        d.passAdultCheck()
        g.flow.emit(PurchaseUpdate.Canceled)
        assertEquals(CoffeeUi.Idle, d.state.value)
        d.passAdultCheck()
        g.flow.emit(PurchaseUpdate.Failed)
        assertEquals(CoffeeUi.Unavailable, d.state.value)
    }

    @Test
    fun pending_thenPurchased_thanks() = runTest(UnconfinedTestDispatcher()) {
        val g = FakeGateway()
        val d = donation(g)
        d.passAdultCheck()
        g.flow.emit(PurchaseUpdate.Pending)
        assertEquals(CoffeeUi.Pending, d.state.value)
        g.flow.emit(PurchaseUpdate.Purchased("tok-2"))
        assertEquals(CoffeeUi.Thanks, d.state.value)
    }

    @Test
    fun lateUpdate_whenIdle_consumesSilently() = runTest(UnconfinedTestDispatcher()) {
        val g = FakeGateway()
        val d = donation(g)
        // 결제 창을 한 번 열었다가 닫은 뒤(보류 결제가 늦게 끝난 경우 등)
        d.passAdultCheck()
        g.flow.emit(PurchaseUpdate.Canceled)
        assertEquals(CoffeeUi.Idle, d.state.value)
        g.flow.emit(PurchaseUpdate.Purchased("late"))
        assertEquals(listOf("late"), g.consumed)
        assertEquals(CoffeeUi.Idle, d.state.value)
        g.flow.emit(PurchaseUpdate.Failed)
        assertEquals(CoffeeUi.Idle, d.state.value)
    }

    @Test
    fun leftovers_areConsumed_onlyAfterAdultCheckConnect() = runTest(UnconfinedTestDispatcher()) {
        val f = CountingFactory(FakeGateway().apply { leftovers += "old-1" })
        val d = donation(f)
        // 앱 시작·About 진입·문제 보기만으로는 마무리하지 않는다.
        d.request()
        assertEquals(emptyList<String>(), f.gateway.consumed)
        d.passAdultCheckAgain()
        assertEquals(listOf("old-1"), f.gateway.consumed)
        assertEquals(1, f.gateway.launchCalls)
        f.gateway.flow.emit(PurchaseUpdate.Canceled)
        f.gateway.leftovers += "old-2"
        d.passAdultCheck()
        assertEquals(listOf("old-1", "old-2"), f.gateway.consumed)
    }

    @Test
    fun leftovers_notConsumed_whenConnectFails() = runTest(UnconfinedTestDispatcher()) {
        val f = CountingFactory(FakeGateway().apply { leftovers += "old-1"; connectOk = false })
        val d = donation(f)
        d.passAdultCheck()
        assertEquals(emptyList<String>(), f.gateway.consumed)
        assertEquals(CoffeeUi.Unavailable, d.state.value)
    }

    @Test
    fun purchasedToString_hidesToken() {
        assertFalse(PurchaseUpdate.Purchased("secret-token").toString().contains("secret-token"))
    }

    @Test
    fun close_closesGateway_onlyIfCreated() = runTest(UnconfinedTestDispatcher()) {
        val g = FakeGateway()
        donation(g).close()
        assertFalse(g.closed)
        val d = donation(g)
        d.passAdultCheck()
        d.close()
        assertTrue(g.closed)
    }
}
