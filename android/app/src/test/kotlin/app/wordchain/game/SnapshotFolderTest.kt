package app.wordchain.game

import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Test

/** 엔진 응답 → 화면 상태(MatchSnapshot) 접기. */
class SnapshotFolderTest {
    private fun ok(timer: TurnTimer?, vararg events: GameEvent) = EngineReply.Ok(events.toList(), timer)

    private fun started(first: Int = 0, hitsToWin: Int = 3): MatchSnapshot =
        SnapshotFolder.fold(
            MatchSnapshot(),
            ok(gameTimer(first), GameEvent.MatchStarted(first, "기차", listOf("차"), hitsToWin)),
        ).snapshot

    @Test
    fun matchStarted_resetsLog_andStartsPresentation() {
        val r = SnapshotFolder.fold(
            MatchSnapshot(),
            ok(gameTimer(1), GameEvent.MatchStarted(1, "기차", listOf("차"), 3)),
        )
        assertEquals(listOf<LogEntry>(LogEntry.Start("기차")), r.snapshot.log)
        assertEquals(listOf("차"), r.snapshot.nextChars)
        assertEquals(1, r.snapshot.turnPlayer)
        assertEquals(1, r.snapshot.round)
        assertEquals(3, r.snapshot.hitsToWin)
        assertTrue(r.clearInput)
        assertEquals(SnapshotFolder.PRESENT_START_MS, r.presentationMs)
        assertEquals(3, r.snapshot.balloonsLeft(0))
        assertEquals(3, r.snapshot.balloonsLeft(1))
    }

    @Test
    fun wordAccepted_appendsBubble_updatesHint_andClearsOwnInput() {
        val s0 = started()
        val r = SnapshotFolder.fold(
            s0,
            ok(gameTimer(1), GameEvent.WordAccepted(0, "차표", listOf("표"), 1)),
        )
        assertEquals(LogEntry.Word(0, "차표"), r.snapshot.log.last())
        assertEquals(listOf("표"), r.snapshot.nextChars)
        assertEquals(1, r.snapshot.turnPlayer)
        assertEquals(s0.turn + 1, r.snapshot.turn)
        assertTrue(r.clearInput)
        assertEquals(0L, r.presentationMs)
    }

    @Test
    fun aiWordAccepted_doesNotClearMyInput() {
        val r = SnapshotFolder.fold(
            started(first = 1),
            ok(gameTimer(0), GameEvent.WordAccepted(1, "차표", listOf("표"), 0)),
        )
        assertFalse(r.clearInput)
        assertEquals(0, r.snapshot.turnPlayer)
    }

    @Test
    fun dueum_nextCharsAreShownAsEngineSends() {
        val r = SnapshotFolder.fold(
            started(),
            ok(gameTimer(1), GameEvent.WordAccepted(0, "차력", listOf("력", "역"), 1)),
        )
        assertEquals(listOf("력", "역"), r.snapshot.nextChars)
    }

    @Test
    fun rejection_neverEntersLog() {
        val s0 = started()
        val r = SnapshotFolder.fold(
            s0,
            ok(gameTimer(0, 12_000), GameEvent.WordRejected(0, RejectReason.NotInDictionary, null)),
        )
        assertEquals(s0.log, r.snapshot.log)
        assertTrue(r.snapshot.notice is Notice.Rejected)
        assertEquals(12_000L, r.snapshot.timer?.remainingMs)
    }

    @Test
    fun redisplay_followsTableAndEngine_forAllReasons() {
        for (reason in RejectReason.entries) {
            val entry = GameText.reject(reason)
            val r = SnapshotFolder.fold(
                started(),
                ok(gameTimer(0), GameEvent.WordRejected(0, reason, "차돌")),
            )
            val notice = r.snapshot.notice as Notice.Rejected
            assertEquals(reason, notice.reason)
            if (entry.mayRedisplayWord) {
                assertEquals("redisplay $reason", "차돌", notice.word)
            } else {
                assertNull("hide $reason", notice.word)
            }
            assertEquals("clearInput $reason", entry.clearInput, r.clearInput)
        }
    }

    @Test
    fun redisplay_engineNullWordIsNeverInvented() {
        // 엔진이 word를 안 보내면(ADR-0024 — 끈 종류·인명) 표가 허락해도 보이지 않는다.
        val r = SnapshotFolder.fold(
            started(),
            ok(gameTimer(0), GameEvent.WordRejected(0, RejectReason.WrongStartChar, null)),
        )
        assertNull((r.snapshot.notice as Notice.Rejected).word)
    }

    @Test
    fun hiddenReasons_shareOneMessage_andClearInput() {
        val hidden = listOf(RejectReason.BannedWord, RejectReason.ExcludedWordKind, RejectReason.BannedCategory)
        for (reason in hidden) {
            val entry = GameText.reject(reason)
            assertEquals(GameText.HIDDEN_WORD_MESSAGE, entry.message)
            assertFalse(entry.mayRedisplayWord)
            assertTrue(entry.clearInput)
        }
        val others = RejectReason.entries - hidden.toSet()
        for (reason in others) assertFalse("$reason keeps input", GameText.reject(reason).clearInput)
    }

    @Test
    fun opponentRejection_isNotShownToMe() {
        val r = SnapshotFolder.fold(
            started(first = 1),
            ok(gameTimer(1), GameEvent.WordRejected(1, RejectReason.NotInDictionary, null)),
        )
        assertNull(r.snapshot.notice)
    }

    @Test
    fun newNotice_getsNewId() {
        val s1 = SnapshotFolder.fold(
            started(),
            ok(gameTimer(0), GameEvent.WordRejected(0, RejectReason.TooShort, null)),
        ).snapshot
        val s2 = SnapshotFolder.fold(
            s1,
            ok(gameTimer(0), GameEvent.WordRejected(0, RejectReason.TooShort, null)),
        ).snapshot
        assertTrue(s2.notice!!.id != s1.notice!!.id)
    }

    @Test
    fun timerWarning_setsWarning_untilTurnChanges() {
        val s1 = SnapshotFolder.fold(started(), ok(gameTimer(0, 5_000), GameEvent.TimerWarning(0, 5_000))).snapshot
        assertTrue(s1.timer!!.warning)
        assertEquals(5, s1.timer!!.seconds)
        val s2 = SnapshotFolder.fold(s1, ok(gameTimer(0, 4_900))).snapshot
        assertTrue(s2.timer!!.warning)
        val s3 = SnapshotFolder.fold(s2, ok(gameTimer(1), GameEvent.WordAccepted(0, "차표", listOf("표"), 1))).snapshot
        assertFalse(s3.timer!!.warning)
    }

    @Test
    fun attackHit_andRoundReset_popBalloon_andAddDivider() {
        val r = SnapshotFolder.fold(
            started(),
            ok(
                gameTimer(0),
                GameEvent.AttackHit(1, 0, listOf(0, 1), HitCause.Timeout),
                GameEvent.RoundReset(2, 0, "사과", listOf("과")),
            ),
        )
        val s = r.snapshot
        assertEquals(listOf(0, 1), s.hits)
        assertEquals(2, s.balloonsLeft(0)) // 상대가 한 번 맞혔다 → 내 풍선 2개
        assertEquals(3, s.balloonsLeft(1))
        assertEquals(
            listOf(LogEntry.Hit(1, 0, HitCause.Timeout), LogEntry.Round(2), LogEntry.Start("사과")),
            s.log.takeLast(3),
        )
        assertEquals(2, s.round)
        assertEquals(listOf("과"), s.nextChars)
        assertEquals(0, s.turnPlayer)
        assertEquals(SnapshotFolder.PRESENT_HIT_MS, r.presentationMs)
    }

    @Test
    fun balloonsLeft_usesHitsToWinFromEngine() {
        val s = started(hitsToWin = 5).copy(hits = listOf(2, 4))
        assertEquals(1, s.balloonsLeft(0))
        assertEquals(3, s.balloonsLeft(1))
        // 넘쳐도 음수가 되지 않는다
        assertEquals(0, s.copy(hits = listOf(0, 9)).balloonsLeft(0))
    }

    @Test
    fun matchEnded_hitsReached_showsWinner() {
        val r = SnapshotFolder.fold(
            started(),
            ok(
                null,
                GameEvent.AttackHit(0, 1, listOf(3, 2), HitCause.GaveUp),
                GameEvent.MatchEnded(0, EndReason.HitsReached, listOf(3, 2)),
            ),
        )
        assertEquals(MatchEnd(EndReason.HitsReached, 0), r.snapshot.end)
        assertNull(r.snapshot.timer)
        assertNull(r.snapshot.turnPlayer)
        assertEquals(SnapshotFolder.PRESENT_END_MS, r.presentationMs)
    }

    @Test
    fun matchEnded_forfeit_hidesWinner_evenIfEngineNamesOne() {
        val r = SnapshotFolder.fold(
            started(),
            ok(null, GameEvent.MatchEnded(1, EndReason.Forfeit, listOf(0, 0))),
        )
        assertEquals(MatchEnd(EndReason.Forfeit, null), r.snapshot.end)
    }

    @Test
    fun matchEnded_noStartWord_hasNoWinner() {
        val r = SnapshotFolder.fold(
            started(),
            ok(null, GameEvent.MatchEnded(null, EndReason.NoStartWord, listOf(1, 1))),
        )
        assertEquals(MatchEnd(EndReason.NoStartWord, null), r.snapshot.end)
        assertEquals(listOf(1, 1), r.snapshot.hits)
    }

    @Test
    fun notYourTurn_showsTurnNotice_otherIgnoresAreSilent() {
        val s0 = started(first = 1)
        val a = SnapshotFolder.fold(s0, ok(gameTimer(1), GameEvent.CommandIgnored(0, IgnoredReason.NotYourTurn))).snapshot
        assertTrue(a.notice is Notice.NotYourTurn)
        val b = SnapshotFolder.fold(s0, ok(gameTimer(1), GameEvent.CommandIgnored(0, IgnoredReason.AiControlled))).snapshot
        assertNull(b.notice)
        assertEquals(s0.log, b.log)
    }

    @Test
    fun turnPlayer_followsTimer() {
        val s = SnapshotFolder.fold(started(first = 0), ok(gameTimer(1))).snapshot
        assertEquals(1, s.turnPlayer)
    }
}
