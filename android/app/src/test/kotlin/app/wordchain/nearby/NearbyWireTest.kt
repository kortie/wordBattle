package app.wordchain.nearby

import app.wordchain.game.EndReason
import app.wordchain.game.GameEvent
import app.wordchain.game.HitCause
import app.wordchain.game.LogEntry
import app.wordchain.game.RejectReason
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNotNull
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Test

/** 두 기기 사이 메시지(ffi-contract §14.7)의 크기·형식. */
class NearbyWireTest {
    @Test
    fun `가장 큰 행동도 512B 안이다`() {
        // 입력창 상한 40(UTF-16)을 가장 길게 부풀리는 글자들: 따옴표·역슬래시·제어 문자(이스케이프), 4바이트 글자.
        for (word in listOf("\"".repeat(40), "\\".repeat(40), "\u0001".repeat(40), "😀".repeat(20), "가".repeat(40))) {
            val bytes = NearbyWire.encodeAction(NearbyAction.SubmitWord(Int.MAX_VALUE, word))
            assertTrue("${bytes.size}B", bytes.size <= NearbyLimits.MAX_ACTION_BYTES)
            assertEquals(NearbyAction.SubmitWord(Int.MAX_VALUE, word), NearbyWire.decodeAction(bytes))
        }
    }

    @Test
    fun `행동에는 자리가 없다`() {
        val text = NearbyWire.encodeAction(NearbyAction.SubmitWord(3, "기차")).decodeToString()
        assertFalse(text.contains("player"))
        assertFalse(NearbyWire.encodeAction(NearbyAction.Forfeit).decodeToString().contains("player"))
    }

    @Test
    fun `틀린 행동은 버린다`() {
        val bad = listOf(
            "",
            "[]",
            "{",
            """{"type":"submit_word","turn":"1","word":"기차"}""",
            """{"type":"submit_word","turn":1}""",
            """{"type":"submit_word","turn":1,"word":"${"가".repeat(41)}"}""",
            """{"type":"chat","text":"안녕"}""",
            """{"turn":1}""",
        )
        for (text in bad) assertNull(text, NearbyWire.decodeAction(text.toByteArray()))
        assertNull(NearbyWire.decodeAction(byteArrayOf(0xC3.toByte(), 0x28)))
        assertNull(NearbyWire.decodeAction(ByteArray(600) { ' '.code.toByte() }))
    }

    @Test
    fun `행동의 toString에 단어가 없다`() {
        assertFalse(NearbyAction.SubmitWord(1, "비밀단어").toString().contains("비밀단어"))
    }

    @Test
    fun `긴 기록은 끝부분만 4KB 안에 싣는다`() {
        val log = (0 until 200).map { LogEntry.Word(it % 2, "\"".repeat(40)) }
        val base = baseView()
        val (view, bytes) = NearbyWire.encodeViewWithTail(base, log)
        assertTrue("${bytes.size}B", bytes.size <= NearbyLimits.MAX_VIEW_BYTES)
        assertEquals(log.size - view.log.size, view.logFrom)
        val decoded = NearbyWire.decodeView(bytes)!!
        assertEquals(view.log, decoded.log)
        assertEquals(view.logFrom, decoded.logFrom)
    }

    @Test
    fun `view는 왕복하고 다른 버전은 버린다`() {
        val v = baseView().copy(
            notice = WireNotice.Rejected(3, RejectReason.AlreadyUsed, "기차"),
            end = WireEnd(EndReason.HitsReached, 1),
            timer = WireTimer(1200, 20_000, true),
            log = listOf(LogEntry.Start("기차"), LogEntry.Word(0, "차표"), LogEntry.Hit(1, 0, HitCause.Timeout), LogEntry.Round(2)),
        )
        val decoded = NearbyWire.decodeView(NearbyWire.encodeView(v))
        assertEquals(v, decoded)
        val other = NearbyWire.encodeView(v).decodeToString().replace("\"v\":1", "\"v\":2")
        assertNull(NearbyWire.decodeView(other.toByteArray()))
    }

    @Test
    fun `hits_reached가 아니면 view의 승자를 지운다`() {
        val v = baseView().copy(end = WireEnd(EndReason.Forfeit, 1))
        assertNull(NearbyWire.decodeView(NearbyWire.encodeView(v))!!.end!!.winner)
        val text = NearbyWire.encodeView(baseView().copy(end = WireEnd(EndReason.Disconnected, null))).decodeToString()
        assertTrue(text.contains("disconnected"))
    }

    @Test
    fun `연출 event는 다섯 종류만, 1KB 안, 승자는 hits_reached일 때만`() {
        val big = GameEvent.MatchStarted(0, "가".repeat(40), (0 until 30).map { "가" }, 3)
        val bytes = NearbyWire.encodeCue(Long.MAX_VALUE, big)!!
        assertTrue(bytes.size <= NearbyLimits.MAX_EVENT_BYTES)
        assertEquals(big, NearbyWire.decodeCue(bytes)!!.event)

        assertNull(NearbyWire.encodeCue(1, GameEvent.WordRejected(0, RejectReason.NotInDictionary, null)))
        assertNull(NearbyWire.encodeCue(1, GameEvent.TimerWarning(0, 5_000)))
        assertNull(NearbyWire.encodeCue(1, GameEvent.CommandIgnored(0, app.wordchain.game.IgnoredReason.NotYourTurn)))

        val forfeit = NearbyWire.decodeCue(NearbyWire.encodeCue(2, GameEvent.MatchEnded(1, EndReason.Forfeit, listOf(0, 1)))!!)!!
        assertNull((forfeit.event as GameEvent.MatchEnded).winner)
        val won = NearbyWire.decodeCue(NearbyWire.encodeCue(2, GameEvent.MatchEnded(1, EndReason.HitsReached, listOf(0, 3)))!!)!!
        assertEquals(1, (won.event as GameEvent.MatchEnded).winner)
        assertNotNull(NearbyWire.decodeCue(NearbyWire.encodeCue(3, GameEvent.AttackHit(0, 1, listOf(1, 0), HitCause.GaveUp))!!))
    }

    @Test
    fun `모든 거절 사유가 왕복한다`() {
        for (reason in RejectReason.entries) {
            val v = baseView().copy(notice = WireNotice.Rejected(1, reason, null))
            assertEquals(reason, (NearbyWire.decodeView(NearbyWire.encodeView(v))!!.notice as WireNotice.Rejected).reason)
        }
    }

    private fun baseView() = NearbyView(
        seq = 7,
        phase = WirePhase.Playing,
        you = 1,
        hits = listOf(1, 2),
        hitsToWin = 3,
        round = 4,
        turn = 12,
        turnPlayer = 0,
        nextChars = listOf("력", "역"),
        timer = null,
        logFrom = 0,
        log = emptyList(),
        notice = null,
        end = null,
        rematch = listOf(false, true),
    )
}
