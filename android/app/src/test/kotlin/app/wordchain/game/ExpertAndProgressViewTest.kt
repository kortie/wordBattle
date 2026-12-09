package app.wordchain.game

import app.wordchain.bridge.WordAccepted
import app.wordchain.ui.levelCardRows
import app.wordchain.ui.noticeTextOf
import app.wordchain.ui.resultXpOf
import java.io.File
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Assume.assumeTrue
import org.junit.Test

/** 한방단어 안내(ADR-0063), 난이도 카드 배치, 결과 화면의 경험치 구역(ADR-0064 §5), 새 문구. */
class ExpertAndProgressViewTest {
    private fun ok(timer: TurnTimer?, vararg events: GameEvent) = EngineReply.Ok(events.toList(), timer)

    private fun started(): MatchSnapshot =
        SnapshotFolder.fold(MatchSnapshot(), ok(gameTimer(1), GameEvent.MatchStarted(1, "참새", listOf("새"), 3))).snapshot.copy(phase = Phase.Playing)

    // ───────── 한방단어 안내 ─────────

    @Test
    fun deadEnd_isCarriedToLog_andHintOnlyOnMyTurnAfterOpponentWord() {
        val s1 = SnapshotFolder.fold(started(), ok(gameTimer(0), GameEvent.WordAccepted(1, "알루미늄", listOf("늄", "윰"), 0, deadEnd = true))).snapshot
        // 말풍선은 수락된 단어 그대로 하나만 더해진다.
        assertEquals(LogEntry.Word(1, "알루미늄", deadEnd = true), s1.log.last())
        assertEquals(2, s1.log.size)
        assertTrue(s1.deadEndHint)
        assertEquals(GameText.DEAD_END_HINT, noticeTextOf(BattleState(snapshot = s1))!!.first)

        // 거절 안내가 떠 있으면 그것이 먼저다.
        val rejected = s1.copy(notice = Notice.Rejected(1, RejectReason.NotInDictionary, null))
        assertEquals(GameText.reject(RejectReason.NotInDictionary).message, noticeTextOf(BattleState(snapshot = rejected))!!.first)

        // 연출 중·대결 끝에는 없다.
        assertFalse(s1.copy(phase = Phase.Presenting).deadEndHint)
        assertFalse(s1.copy(end = MatchEnd(EndReason.HitsReached, 1)).deadEndHint)
    }

    @Test
    fun noHint_forOwnDeadEndWord_orNormalWord() {
        // 내가 낸 한방단어(둘째 수부터 허용) — 내 화면에는 안내가 없다(상대 차례).
        val mine = SnapshotFolder.fold(started().copy(turnPlayer = 0), ok(gameTimer(1), GameEvent.WordAccepted(0, "알루미늄", listOf("늄"), 1, deadEnd = true))).snapshot
        assertFalse(mine.deadEndHint)
        val normal = SnapshotFolder.fold(started(), ok(gameTimer(0), GameEvent.WordAccepted(1, "새알", listOf("알"), 0))).snapshot
        assertFalse(normal.deadEndHint)
        assertNull(noticeTextOf(BattleState(snapshot = normal)))
    }

    @Test
    fun deadEnd_comesFromBridgeEvent() {
        val h = Harness(firstPlayer = 1, startWord = "참새", nextChars = listOf("새"))
        h.start(AiMatchSettings(level = AiLevel.Expert))
        h.finishPresentation()
        h.fake.autoAnswerTicks = false
        h.fake.enqueue(bridgeTimer(0), WordAccepted(1, "알루미늄", listOf("늄", "윰"), 0, deadEnd = true))
        h.clock.advanceMs(50)
        h.session.onFrame()
        assertTrue(h.state.snapshot.deadEndHint)
    }

    @Test
    fun firstMoveDeadEnd_isStillARejection() {
        // 사람이 첫 수로 한방단어를 내면 엔진이 거절한다 — 앱은 문구만 보인다(기록은 그대로).
        val s = started().copy(turnPlayer = 0)
        val r = SnapshotFolder.fold(s, ok(gameTimer(0), GameEvent.WordRejected(0, RejectReason.DeadEndOnFirstMove, "알루미늄"))).snapshot
        assertEquals(s.log, r.log)
        assertEquals(RejectReason.DeadEndOnFirstMove, (r.notice as Notice.Rejected).reason)
    }

    // ───────── 난이도 카드 ─────────

    @Test
    fun levelCards_twoByTwoWhenNarrow_oneRowWhenWide() {
        assertEquals(listOf(listOf(AiLevel.Easy, AiLevel.Normal), listOf(AiLevel.Hard, AiLevel.Expert)), levelCardRows(328f))
        assertEquals(listOf(AiLevel.entries.toList()), levelCardRows(700f))
    }

    // ───────── 결과 화면 경험치 구역 ─────────

    private fun endedState(reason: EndReason, winner: Int?) =
        BattleState(snapshot = MatchSnapshot(phase = Phase.Ended, log = listOf(LogEntry.Start("기차")), end = MatchEnd(reason, winner)))

    private fun rec(reason: EndReason, p: LevelProgress?) = RecordedMatch("k", reason, p, celebrationPending = p?.leveledUp == true)

    @Test
    fun xpSection_onlyForHitsReached() {
        val p = LevelProgress(47, false, 167, 3, 67, 80, false)
        val v = resultXpOf(endedState(EndReason.HitsReached, 0), rec(EndReason.HitsReached, p))!!
        assertEquals("경험치 +47", v.gainedLine)
        assertEquals("레벨 3", v.levelLine)
        assertNull(v.levelUpLine)
        for (reason in listOf(EndReason.Forfeit, EndReason.NoStartWord, EndReason.Disconnected)) {
            assertNull(resultXpOf(endedState(reason, null), rec(reason, p.copy(gained = 0))))
        }
        assertNull(resultXpOf(endedState(EndReason.HitsReached, 0), null))
        assertNull(resultXpOf(endedState(EndReason.HitsReached, 0), rec(EndReason.HitsReached, null)))
    }

    @Test
    fun xpSection_hidesZeroGain_andShowsLevelUpForLoserToo() {
        val zero = resultXpOf(endedState(EndReason.HitsReached, 1), rec(EndReason.HitsReached, LevelProgress(0, false, 100, 3, 0, 80, false)))!!
        assertNull(zero.gainedLine)
        val up = resultXpOf(endedState(EndReason.HitsReached, 1), rec(EndReason.HitsReached, LevelProgress(18, true, 188, 4, 8, 100, false)))!!
        assertEquals("레벨 4가 됐어요!", up.levelUpLine)
    }

    // ───────── 문구 ─────────

    @Test
    fun levelUp_particle() {
        assertEquals("레벨 2가 됐어요!", GameText.levelUp(2))
        assertEquals("레벨 3이 됐어요!", GameText.levelUp(3))
        assertEquals("레벨 10이 됐어요!", GameText.levelUp(10))
        assertEquals("레벨 99가 됐어요!", GameText.levelUp(99))
        assertEquals("레벨 16이 됐어요!", GameText.levelUp(16))
        assertEquals("레벨 5가 됐어요!", GameText.levelUp(5))
    }

    @Test
    fun newCopy_matchesGameRulesDoc() {
        val doc = File("../../docs/game-rules.md")
        assumeTrue("docs/game-rules.md 없음", doc.exists())
        val text = doc.readText()
        for (s in listOf(GameText.DEAD_END_HINT, GameText.RESET_CONFIRM_FULL)) assertTrue("문서에 없음: $s", text.contains(s))
    }

    @Test
    fun resetCopy_mentionsNameAndLevel() {
        assertTrue(GameText.SETTINGS_RESET_NOTE.contains("이름"))
        assertTrue(GameText.SETTINGS_RESET_NOTE.contains("레벨"))
    }
}
