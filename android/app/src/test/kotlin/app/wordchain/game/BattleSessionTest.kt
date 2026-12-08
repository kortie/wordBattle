package app.wordchain.game

import app.wordchain.bridge.AiLevel as BridgeAiLevel
import app.wordchain.bridge.AttackHit
import app.wordchain.bridge.Forfeit
import app.wordchain.bridge.GiveUpTurn
import app.wordchain.bridge.HitCause as BridgeHitCause
import app.wordchain.bridge.MatchEndReason
import app.wordchain.bridge.MatchEnded
import app.wordchain.bridge.RejectReason as BridgeRejectReason
import app.wordchain.bridge.RoundReset
import app.wordchain.bridge.StartMatch
import app.wordchain.bridge.SubmitWord
import app.wordchain.bridge.Tick
import app.wordchain.bridge.WordAccepted
import app.wordchain.bridge.WordChainErrorCodes
import app.wordchain.bridge.WordRejected
import app.wordchain.ui.resultViewOf
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Test

/** 대결 진행(가짜 엔진 + 가짜 시계). */
class BattleSessionTest {
    private fun ticks(h: Harness): List<Int> = h.fake.received.filterIsInstance<Tick>().map { it.elapsedMs }

    @Test
    fun startMatch_sendsAiSeatAndFixedRules() {
        val h = Harness()
        assertEquals(
            StartOutcome.Started,
            h.start(AiMatchSettings(level = AiLevel.Hard, rules = MatchRules(dueumReverse = true))),
        )
        val config = (h.fake.received.first() as StartMatch).config
        assertEquals(3, config.hitsToWin)
        assertEquals(1, config.aiPlayers.single().player)
        assertEquals(BridgeAiLevel.HARD, config.aiPlayers.single().level)
        assertTrue(config.rules.allowDeadEndWords) // ADR-0057: 첫 수에서만 엔진이 막는다
        assertTrue(config.rules.dueumForward)
        assertTrue(config.rules.dueumReverse)
        assertEquals(42uL, config.seed)
        assertEquals(Phase.Presenting, h.state.snapshot.phase)
    }

    @Test
    fun noStartWord_onStart_returnsOutcome() {
        val fake = app.wordchain.bridge.FakeWordChainEngine().enqueueError(WordChainErrorCodes.NO_START_WORD)
        val session = BattleSession(BridgeGameEngine(fake), FakeClock())
        assertEquals(StartOutcome.NoStartWord, session.start(AiMatchSettings(), 1uL))
    }

    @Test
    fun otherStartError_isFailed() {
        val fake = app.wordchain.bridge.FakeWordChainEngine().enqueueError(WordChainErrorCodes.INTERNAL_ERROR)
        val session = BattleSession(BridgeGameEngine(fake), FakeClock())
        assertEquals(StartOutcome.Failed, session.start(AiMatchSettings(), 1uL))
    }

    @Test
    fun noTicks_whilePresenting_thenTicksWhenPlaying() {
        val h = Harness()
        h.start()
        h.clock.advanceMs(100)
        h.session.onFrame()
        assertTrue(ticks(h).isEmpty())
        h.finishPresentation()
        assertEquals(Phase.Playing, h.state.snapshot.phase)
        assertTrue(ticks(h).isEmpty()) // 연출 끝 프레임은 시계만 맞춘다
        h.clock.advanceMs(50)
        h.session.onFrame()
        assertEquals(listOf(50), ticks(h))
    }

    @Test
    fun tick_capsAt250_andCarriesSubMillisecond() {
        val h = Harness()
        h.start()
        h.finishPresentation()
        h.clock.advanceMs(1_000)
        h.session.onFrame()
        assertEquals(listOf(250), ticks(h)) // 넘친 시간은 버린다
        h.clock.nanos += 700_000 // 0.7ms
        h.session.onFrame()
        h.clock.nanos += 700_000 // 합 1.4ms → 1ms 보내고 0.4ms 남김
        h.session.onFrame()
        assertEquals(listOf(250, 1), ticks(h))
    }

    @Test
    fun noTicks_whilePaused_andFirstIntervalAfterResumeIsDropped() {
        val h = Harness()
        h.start()
        h.finishPresentation()
        h.session.onPause()
        h.clock.advanceMs(5_000)
        h.session.onFrame()
        assertTrue(ticks(h).isEmpty())
        h.session.onResume()
        h.clock.advanceMs(3_000)
        h.session.onFrame() // 첫 간격은 버린다
        assertTrue(ticks(h).isEmpty())
        h.clock.advanceMs(40)
        h.session.onFrame()
        assertEquals(listOf(40), ticks(h))
    }

    @Test
    fun ticksContinue_whileDialogIsOpen() {
        val h = Harness()
        h.start()
        h.finishPresentation()
        h.session.requestGiveUp()
        assertEquals(BattleDialog.GiveUp, h.state.dialog)
        h.clock.advanceMs(60)
        h.session.onFrame()
        assertEquals(listOf(60), ticks(h))
    }

    @Test
    fun submit_onlyOnMyTurn_andAcceptedClearsInput() {
        val h = Harness()
        h.start()
        h.session.onInputChange("차표")
        h.session.submit() // 연출 중 — 보내지 않는다
        assertTrue(h.fake.received.none { it is SubmitWord })
        h.finishPresentation()
        h.fake.enqueue(bridgeTimer(1), WordAccepted(0, "차표", listOf("표"), 1))
        h.session.submit()
        assertEquals(SubmitWord(0, "차표"), h.fake.received.last())
        assertEquals("", h.state.input)
        assertTrue(h.state.aiThinking)
        assertFalse(h.state.canSubmit)
    }

    @Test
    fun rejectedVisibleReason_keepsInput_andShowsWord() {
        val h = Harness()
        h.start()
        h.finishPresentation()
        h.session.onInputChange("차표")
        h.fake.enqueue(bridgeTimer(0, 15_000), WordRejected(0, BridgeRejectReason.ALREADY_USED, "차표"))
        h.session.submit()
        assertEquals("차표", h.state.input)
        assertEquals("차표", (h.state.snapshot.notice as Notice.Rejected).word)
        // 다시 치기 시작하면 안내가 사라진다
        h.session.onInputChange("차표다")
        assertNull(h.state.snapshot.notice)
    }

    @Test
    fun rejectedHiddenReason_clearsInput_andHidesWord() {
        val h = Harness()
        h.start()
        h.finishPresentation()
        h.session.onInputChange("무엇")
        val before = h.state.inputResetCount
        h.fake.enqueue(bridgeTimer(0), WordRejected(0, BridgeRejectReason.BANNED_CATEGORY, null))
        h.session.submit()
        assertEquals("", h.state.input)
        assertEquals(before + 1, h.state.inputResetCount)
        assertNull((h.state.snapshot.notice as Notice.Rejected).word)
    }

    @Test
    fun inputLimit_is40Utf16() {
        val h = Harness()
        h.start()
        h.session.onInputChange("가".repeat(40))
        assertEquals(40, h.state.input.length)
        h.session.onInputChange("가".repeat(41))
        assertEquals(40, h.state.input.length)
    }

    @Test
    fun giveUp_needsConfirm_andSendsMySeat() {
        val h = Harness()
        h.start()
        h.finishPresentation()
        h.session.requestGiveUp()
        h.session.dismissDialog()
        assertTrue(h.fake.received.none { it is GiveUpTurn })
        h.session.requestGiveUp()
        h.fake.enqueue(
            bridgeTimer(0),
            AttackHit(1, 0, listOf(0, 1), BridgeHitCause.GAVE_UP),
            RoundReset(2, 0, "사과", listOf("과")),
        )
        h.session.confirmGiveUp()
        assertEquals(GiveUpTurn(0), h.fake.received.last())
        assertNull(h.state.dialog)
        assertEquals(2, h.state.snapshot.balloonsLeft(0))
        assertEquals(Phase.Presenting, h.state.snapshot.phase)
    }

    @Test
    fun forfeit_sendsMySeat_withoutAsking_andEndsWithoutWinner() {
        val h = Harness(firstPlayer = 1)
        h.start()
        h.finishPresentation()
        // AI 차례여도 그만할 수 있다
        h.session.requestForfeit()
        assertEquals(BattleDialog.Forfeit, h.state.dialog)
        h.fake.enqueue(null, MatchEnded(1, MatchEndReason.FORFEIT, listOf(0, 0)))
        h.session.confirmForfeit()
        assertEquals(Forfeit(0), h.fake.received.last())
        assertEquals(MatchEnd(EndReason.Forfeit, null), h.state.snapshot.end)
        h.finishPresentation()
        assertEquals(Phase.Ended, h.state.snapshot.phase)
        val view = resultViewOf(h.state)
        assertEquals(GameText.RESULT_NO_WINNER_TITLE, view.title)
        assertEquals(GameText.RESULT_BY_FORFEIT, view.note)
        assertTrue(view.neutral)
        assertNull(view.iWon)
    }

    @Test
    fun aiMove_arrivesInTickResponse() {
        val h = Harness()
        h.start()
        h.finishPresentation()
        h.fake.enqueue(bridgeTimer(1), WordAccepted(0, "차표", listOf("표"), 1))
        h.session.onInputChange("차표")
        h.session.submit()
        assertTrue(h.state.aiThinking)
        h.fake.autoAnswerTicks = false
        h.fake.enqueue(bridgeTimer(0), WordAccepted(1, "표지", listOf("지"), 0))
        h.clock.advanceMs(50)
        h.session.onFrame()
        assertFalse(h.state.aiThinking)
        assertTrue(h.state.canSubmit)
        assertEquals(LogEntry.Word(1, "표지"), h.state.snapshot.log.last())
        assertEquals(listOf("지"), h.state.snapshot.nextChars)
    }

    @Test
    fun winByHits_showsWinner_onResult() {
        val h = Harness()
        h.start()
        h.finishPresentation()
        h.fake.autoAnswerTicks = false
        h.fake.enqueue(
            null,
            AttackHit(0, 1, listOf(3, 0), BridgeHitCause.TIMEOUT),
            MatchEnded(0, MatchEndReason.HITS_REACHED, listOf(3, 0)),
        )
        h.clock.advanceMs(50)
        h.session.onFrame()
        h.finishPresentation()
        assertEquals(Phase.Ended, h.state.snapshot.phase)
        val view = resultViewOf(h.state)
        assertEquals(GameText.RESULT_I_WON, view.title)
        assertEquals(true, view.iWon)
        assertEquals(0, h.state.snapshot.balloonsLeft(1))
    }

    @Test
    fun loseByHits_showsGentleMessage() {
        val h = Harness()
        h.start()
        h.finishPresentation()
        h.fake.autoAnswerTicks = false
        h.fake.enqueue(null, MatchEnded(1, MatchEndReason.HITS_REACHED, listOf(0, 3)))
        h.clock.advanceMs(50)
        h.session.onFrame()
        val view = resultViewOf(h.state)
        assertEquals(GameText.RESULT_AI_WON, view.title)
        assertEquals(GameText.RESULT_AI_WON_NOTE, view.note)
        assertEquals(false, view.iWon)
    }

    @Test
    fun noStartWordEnding_hasNoWinner() {
        val h = Harness()
        h.start()
        h.finishPresentation()
        h.fake.autoAnswerTicks = false
        h.fake.enqueue(null, MatchEnded(null, MatchEndReason.NO_START_WORD, listOf(2, 2)))
        h.clock.advanceMs(50)
        h.session.onFrame()
        val view = resultViewOf(h.state)
        assertEquals(GameText.RESULT_NO_WINNER_TITLE, view.title)
        assertEquals(GameText.RESULT_NO_START_WORD, view.note)
        assertTrue(view.neutral)
    }

    @Test
    fun engineError_midMatch_setsErrorAndStopsTicks() {
        val h = Harness()
        h.start()
        h.finishPresentation()
        h.fake.autoAnswerTicks = false
        h.fake.enqueueError(WordChainErrorCodes.INTERNAL_ERROR)
        h.clock.advanceMs(50)
        h.session.onFrame()
        assertTrue(h.state.error)
        val count = ticks(h).size
        h.clock.advanceMs(50)
        h.session.onFrame()
        assertEquals(count, ticks(h).size)
    }
}
