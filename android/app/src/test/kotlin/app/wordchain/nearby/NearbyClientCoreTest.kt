package app.wordchain.nearby

import app.wordchain.game.Animals
import app.wordchain.game.BattleDialog
import app.wordchain.game.EndReason
import app.wordchain.game.FakeClock
import app.wordchain.game.GameText
import app.wordchain.game.LogEntry
import app.wordchain.game.MatchEnd
import app.wordchain.game.Notice
import app.wordchain.game.Phase
import app.wordchain.game.RejectReason
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Test

/** 화면 쪽: view를 그대로 옮기고, 행동에는 차례 번호만 싣는다. */
class NearbyClientCoreTest {
    private val clock = FakeClock()
    private val sent = mutableListOf<NearbyAction>()
    private val core = NearbyClientCore(clock, "토끼0001") { sent += NearbyWire.decodeAction(it)!! }
    private var seq = 0L

    private fun view(
        phase: WirePhase = WirePhase.Playing,
        you: Int = 1,
        turn: Int = 5,
        turnPlayer: Int? = 1,
        log: List<LogEntry> = listOf(LogEntry.Start("기차")),
        logFrom: Int = 0,
        notice: WireNotice? = null,
        end: WireEnd? = null,
        timer: WireTimer? = WireTimer(15_000, 20_000, false),
        hits: List<Int> = listOf(0, 0),
        rematch: List<Boolean> = listOf(false, false),
    ) = core.onView(
        NearbyWire.encodeView(
            NearbyView(++seq, phase, you, hits, 3, 1, turn, turnPlayer, listOf("차"), timer, logFrom, log, notice, end, rematch),
        ),
    )

    private val battle get() = core.state.value.battle

    @Test
    fun `view를 그대로 옮긴다`() {
        view(hits = listOf(2, 1))
        val s = battle.snapshot
        assertEquals(Phase.Playing, s.phase)
        assertEquals(1, s.you)
        assertEquals(listOf(2, 1), s.hits)
        assertEquals(listOf("차"), s.nextChars)
        assertEquals(1, s.balloonsLeft(1))
        assertTrue(battle.canSubmit)
        assertNull(battle.aiSeat)
    }

    @Test
    fun `오래된 view는 버린다`() {
        view(turn = 5)
        val newer = NearbyWire.encodeView(NearbyView(10, WirePhase.Playing, 1, listOf(0, 0), 3, 1, 9, 0, emptyList(), null, 0, emptyList(), null, null, listOf(false, false)))
        val older = NearbyWire.encodeView(NearbyView(9, WirePhase.Playing, 1, listOf(0, 0), 3, 1, 8, 1, emptyList(), null, 0, emptyList(), null, null, listOf(false, false)))
        core.onView(newer)
        core.onView(older)
        assertEquals(9, battle.snapshot.turn)
        core.onView("{garbage".toByteArray())
        assertEquals(9, battle.snapshot.turn)
    }

    @Test
    fun `제출에는 차례 번호와 단어만 싣는다`() {
        view(turn = 7)
        core.onInputChange("차표")
        core.submit()
        assertEquals(listOf(NearbyAction.SubmitWord(7, "차표")), sent)
    }

    @Test
    fun `내 차례가 아니거나 끊긴 동안에는 보내지 않는다`() {
        view(turnPlayer = 0)
        core.onInputChange("차표")
        core.submit()
        core.requestGiveUp()
        assertNull(battle.dialog)
        view(turnPlayer = 1)
        core.onPaused(true)
        assertTrue(core.state.value.reconnecting)
        core.submit()
        assertTrue(sent.isEmpty())
        core.onPaused(false)
        core.submit()
        assertEquals(1, sent.size)
    }

    @Test
    fun `모르겠어요는 확인 뒤에만, 차례가 넘어가면 창을 닫는다`() {
        view(turn = 5)
        core.requestGiveUp()
        assertEquals(BattleDialog.GiveUp, battle.dialog)
        view(turn = 6, turnPlayer = 0)
        assertNull(battle.dialog)
        view(turn = 7, turnPlayer = 1)
        core.requestGiveUp()
        core.confirmGiveUp()
        assertEquals(listOf(NearbyAction.GiveUpTurn(7)), sent)
    }

    @Test
    fun `그만하기는 확인 뒤 한 번 보낸다`() {
        view()
        core.confirmForfeit()
        assertTrue(sent.isEmpty())
        core.requestForfeit()
        core.confirmForfeit()
        assertEquals(listOf(NearbyAction.Forfeit), sent)
    }

    @Test
    fun `거절 안내 — 숨김 사유의 단어는 보이지 않고, 입력하면 사라진다`() {
        view(notice = WireNotice.Rejected(1, RejectReason.NotInDictionary, "새어나온말"))
        val n = battle.snapshot.notice as Notice.Rejected
        assertNull(n.word)
        core.onInputChange("다른")
        assertNull(battle.snapshot.notice)
        // 같은 안내가 다시 와도(2초마다 다시 보내는 view) 지운 것은 다시 보이지 않는다.
        view(notice = WireNotice.Rejected(1, RejectReason.NotInDictionary, null))
        assertNull(battle.snapshot.notice)
        view(notice = WireNotice.Rejected(2, RejectReason.AlreadyUsed, "기차"))
        assertEquals("기차", (battle.snapshot.notice as Notice.Rejected).word)
    }

    @Test
    fun `입력창은 문구 표가 정한 거절과 내 단어가 받아들여질 때 비운다`() {
        view(turn = 5)
        core.onInputChange("차표")
        view(turn = 5, notice = WireNotice.Rejected(1, RejectReason.AlreadyUsed, "차표"))
        assertEquals(GameText.reject(RejectReason.AlreadyUsed).clearInput, battle.input.isEmpty())
        core.onInputChange("차표")
        view(turn = 6, turnPlayer = 0, log = listOf(LogEntry.Start("기차"), LogEntry.Word(1, "차표")))
        assertEquals("", battle.input)
        core.onInputChange("표")
        view(turn = 7, turnPlayer = 1, log = listOf(LogEntry.Start("기차"), LogEntry.Word(1, "차표"), LogEntry.Word(0, "표지")))
        assertEquals("표", battle.input)
    }

    @Test
    fun `기록은 끝부분을 이어 붙인다`() {
        val a = LogEntry.Start("기차")
        val b = LogEntry.Word(0, "차표")
        val c = LogEntry.Word(1, "표지")
        val d = LogEntry.Word(0, "지구")
        assertEquals(listOf(a, b, c, d), NearbyClientCore.mergeLog(listOf(a, b, c), 2, listOf(c, d)))
        assertEquals(listOf(d), NearbyClientCore.mergeLog(listOf(a), 3, listOf(d)))
        assertEquals(listOf(a), NearbyClientCore.mergeLog(listOf(a, b, c), 0, listOf(a)))
    }

    @Test
    fun `남은 시간은 이 기기 시계로 줄여 보이기만 한다`() {
        view(timer = WireTimer(15_000, 20_000, false))
        clock.advanceMs(1_500)
        core.onFrame()
        assertEquals(13_500, battle.snapshot.timer!!.remainingMs)
        clock.advanceMs(60_000)
        core.onFrame()
        assertEquals(0, battle.snapshot.timer!!.remainingMs)
        assertTrue(sent.isEmpty()) // 시간이 다 돼도 이 기기는 아무것도 보내지 않는다(판정은 호스트)
        core.onPaused(true)
        view(timer = WireTimer(9_000, 20_000, false))
        clock.advanceMs(3_000)
        core.onFrame()
        assertEquals(9_000, battle.snapshot.timer!!.remainingMs)
    }

    @Test
    fun `대결 중에 세션이 끝나면 승자 없이 연결 끊김(N6·N7)`() {
        view()
        core.onSessionEnded()
        val st = core.state.value
        assertTrue(st.sessionOver)
        assertEquals(Phase.Ended, st.battle.snapshot.phase)
        assertEquals(MatchEnd(EndReason.Disconnected, null), st.battle.snapshot.end)
        core.onInputChange("차표")
        core.submit()
        core.rematch()
        assertTrue(sent.isEmpty())
    }

    @Test
    fun `이미 끝난 대결의 결과는 세션이 끝나도 그대로다`() {
        view(phase = WirePhase.Ended, end = WireEnd(EndReason.HitsReached, 1), turnPlayer = null, timer = null)
        core.onSessionEnded()
        assertEquals(MatchEnd(EndReason.HitsReached, 1), battle.snapshot.end)
    }

    @Test
    fun `한 번 더는 끝난 뒤, 상대가 있을 때, 한 번만`() {
        core.onParticipants("a1-0002")
        view()
        core.rematch()
        assertTrue(sent.isEmpty())
        view(phase = WirePhase.Ended, end = WireEnd(EndReason.Forfeit, null), turnPlayer = null, timer = null)
        core.rematch()
        assertEquals(listOf(NearbyAction.RematchReady), sent)
        view(phase = WirePhase.Ended, end = WireEnd(EndReason.Forfeit, null), turnPlayer = null, timer = null, rematch = listOf(false, true))
        core.rematch()
        assertEquals(1, sent.size)
        core.onParticipants(null)
        assertFalse(core.state.value.opponentPresent)
    }

    @Test
    fun `상대 이름은 동물 번호로 찾고, 이상한 글은 친구로 보인다`() {
        core.onParticipants("a3-0042")
        assertEquals(Animals.NAMES[3] + "0042", battle.opponentName)
        for (raw in listOf("<script>", "욕설이름", "a999-0001", "a3-42", "")) {
            core.onParticipants(raw)
            assertEquals(raw, GameText.NEARBY_UNKNOWN_NAME, battle.opponentName)
        }
        assertEquals("토끼0001", battle.myName)
    }

    @Test
    fun `새 대결이 시작되면 입력창을 비운다`() {
        view(phase = WirePhase.Ended, end = WireEnd(EndReason.Forfeit, null), turnPlayer = null, timer = null)
        core.onInputChange("남은글")
        view(phase = WirePhase.Presenting, turn = 9)
        assertEquals("", battle.input)
    }
}
