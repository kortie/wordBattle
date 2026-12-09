package app.wordchain.nearby

import app.wordchain.game.CodeFailure
import app.wordchain.game.CodeJoinAsk
import app.wordchain.game.GameText
import app.wordchain.game.NearbyLobby
import app.wordchain.game.NearbyName
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Test

/** 방 번호 합류의 판단(ADR-0065 §1~§3) — 라이브러리 없이, 가짜 시계로. */
class CodeJoinCoordinatorTest {
    private var now = 1_000L
    private val c = CodeJoinCoordinator { now }

    private fun req(id: Int, name: String = "a2-0042", sas: String? = "47") = PendingCodeJoin(id, name, sas)

    // ───────────────────────── 친구 쪽 ─────────────────────────

    @Test
    fun `번호 화면에 들어가야 보낼 수 있고 형식이 틀리면 보내지 않는다`() {
        assertNull(c.submit("382517"))
        c.openEntry()
        assertTrue(c.entryOpen)
        assertEquals(NearbyLobby.EnteringCode(null), c.onIdle())
        assertNull(c.submit("38251"))
        assertNull(c.submit("38251a"))
        assertEquals("382517", c.submit("382517"))
        assertTrue(c.attempting)
        // 시도 중에는 한 번 더 보내지 않는다.
        assertNull(c.submit("382517"))
    }

    @Test
    fun `확인 숫자는 0점5초 같아야 보이고, 처음 화면으로 돌아오면 못 들어간 것`() {
        c.openEntry()
        c.submit("382517")
        assertEquals(NearbyLobby.CodeWaiting(null), c.onCodeWaiting(null))
        assertEquals(NearbyLobby.CodeWaiting(null), c.onCodeWaiting("47"))
        now += 300
        assertEquals(NearbyLobby.CodeWaiting(null), c.onCodeWaiting("47"))
        now += 200
        assertEquals(NearbyLobby.CodeWaiting("47"), c.onCodeWaiting("47"))
        // 다음 방을 시도해 숫자가 바뀌면 다시 숨긴다(깜빡임 방지).
        assertEquals(NearbyLobby.CodeWaiting(null), c.onCodeWaiting("12"))
        assertEquals(NearbyLobby.CodeJoinFailed(CodeFailure.NotFound), c.onIdle())
        assertFalse(c.attempting)
        // 못 들어간 화면에서는 "다시 넣기"를 눌러야 보낼 수 있다.
        assertNull(c.submit("382517"))
        c.openEntry()
        assertEquals(NearbyLobby.EnteringCode(null), c.onIdle())
    }

    private fun failOnce() {
        c.openEntry()
        c.submit("000000")
        c.onCodeWaiting(null)
        c.onIdle()
    }

    @Test
    fun `연속 3번 못 들어가면 30초 키패드 잠김`() {
        failOnce()
        failOnce()
        failOnce()
        c.openEntry()
        assertEquals(NearbyLobby.EnteringCode(30_000), c.onIdle())
        assertNull(c.submit("382517"))
        now += 29_000
        assertEquals(NearbyLobby.EnteringCode(1_000), c.onIdle())
        // "부딪히기로 하기"로 나갔다 와도 쉬기는 그대로(이 기능을 나갈 때까지).
        c.closeEntry()
        c.openEntry()
        assertEquals(NearbyLobby.EnteringCode(1_000), c.onIdle())
        now += 1_000
        assertEquals(NearbyLobby.EnteringCode(null), c.onIdle())
        assertEquals("382517", c.submit("382517"))
    }

    @Test
    fun `그만두기는 실패로 세지 않는다`() {
        repeat(5) {
            c.openEntry()
            c.submit("382517")
            c.cancelAttempt()
            assertEquals(NearbyLobby.EnteringCode(null), c.onIdle())
        }
    }

    @Test
    fun `들어가면 횟수는 0, 번호 화면이 아니면 처음 화면은 부딪히기 흐름이 그린다`() {
        failOnce()
        failOnce()
        c.openEntry()
        c.submit("382517")
        c.onJoined()
        assertFalse(c.entryOpen)
        assertNull(c.onIdle())
        failOnce()
        failOnce()
        c.openEntry()
        assertEquals(NearbyLobby.EnteringCode(null), c.onIdle()) // 2번뿐 — 쉬지 않는다
    }

    // ───────────────────────── 방장 쪽 ─────────────────────────

    @Test
    fun `요청이 없으면 번호만, 요청이 오면 하나만 보이고 이름은 목록에서`() {
        val d0 = c.onHostSession("382517", emptyList(), friendPresent = false)
        assertEquals(NearbyLobby.InSession(roomCode = "382517"), d0.lobby)
        assertEquals(emptyList<Int>(), d0.reject)

        val d1 = c.onHostSession("382517", listOf(req(1), req(2, sas = "90")), friendPresent = false)
        assertEquals(listOf(2), d1.reject)
        assertEquals(CodeJoinAsk("47", NearbyName.displayForReceived("a2-0042"), 20_000), d1.lobby.codeJoin)
        // 다음 화면 값에도 거절한 요청은 다시 거절하지 않고, 보이던 것은 그대로.
        now += 5_000
        val d2 = c.onHostSession("382517", listOf(req(1), req(2, sas = "90")), friendPresent = false)
        assertEquals(emptyList<Int>(), d2.reject)
        assertEquals(15_000L, d2.lobby.codeJoin!!.remainingMs)

        assertEquals(1, c.answer())
        assertNull(c.answer())
        // 답한 요청은 라이브러리 목록에 남아 있어도 다시 보이지 않는다.
        assertNull(c.onHostSession("382517", listOf(req(1)), friendPresent = false).lobby.codeJoin)
    }

    @Test
    fun `받은 이름 글은 그대로 그리지 않는다`() {
        for (weird in listOf("", "안녕하세요 나는 누구게", "a99-0001", "a1-12345", "<b>hi</b>", "a1-0001\n")) {
            c.onRoomGone()
            val d = c.onHostSession("382517", listOf(req(7, name = weird)), friendPresent = false)
            val name = d.lobby.codeJoin!!.peerName
            assertTrue("$weird -> $name", name == GameText.NEARBY_UNKNOWN_NAME || name == NearbyName.displayForReceived(weird))
            assertFalse(name.contains("안녕"))
        }
    }

    @Test
    fun `친구가 이미 있으면 모두 거절, 확인 숫자가 없는 요청도 거절`() {
        val d = c.onHostSession("382517", listOf(req(1), req(2)), friendPresent = true)
        assertEquals(listOf(1, 2), d.reject)
        assertNull(d.lobby.codeJoin)
        c.onRoomGone()
        val e = c.onHostSession("382517", listOf(req(3, sas = null), req(4)), friendPresent = false)
        assertEquals(listOf(3), e.reject)
        // 확인 숫자가 있는 다음 요청을 보인다.
        assertEquals("47", e.lobby.codeJoin!!.confirmCode)
    }

    @Test
    fun `20초 안에 답이 없으면 거절하고 대기 화면으로`() {
        c.onHostSession("382517", listOf(req(1)), friendPresent = false)
        now += 19_999
        assertEquals(1L, c.onHostSession("382517", listOf(req(1)), friendPresent = false).lobby.codeJoin!!.remainingMs)
        now += 1
        val d = c.onHostSession("382517", listOf(req(1)), friendPresent = false)
        assertEquals(listOf(1), d.reject)
        assertNull(d.lobby.codeJoin)
    }

    @Test
    fun `라이브러리가 요청을 치우면 보이던 것도 사라진다`() {
        c.onHostSession("382517", listOf(req(1)), friendPresent = false)
        assertNull(c.onHostSession("382517", emptyList(), friendPresent = false).lobby.codeJoin)
        assertNull(c.answer())
    }

    @Test
    fun `번호가 바뀌면 알리고, 새 방이면 지운다`() {
        assertFalse(c.onHostSession("382517", emptyList(), false).lobby.codeChanged)
        assertFalse(c.onHostSession(null, emptyList(), false).lobby.codeChanged)
        val d = c.onHostSession("904113", emptyList(), false)
        assertTrue(d.lobby.codeChanged)
        assertEquals("904113", d.lobby.roomCode)
        c.onRoomGone()
        assertFalse(c.onHostSession("111222", emptyList(), false).lobby.codeChanged)
    }

    @Test
    fun `친구 없이 5분이면 방을 닫는다 - 승인 화면이 떠 있으면 닫지 않는다`() {
        assertFalse(c.onHostSession("382517", emptyList(), false).closeRoom)
        now += 299_999
        assertFalse(c.onHostSession("382517", emptyList(), false).closeRoom)
        now += 1
        assertTrue(c.onHostSession("382517", emptyList(), false).closeRoom)

        c.onRoomGone()
        c.onHostSession("382517", emptyList(), false)
        now += 299_000
        c.onHostSession("382517", listOf(req(1)), false)
        now += 1_000
        assertFalse(c.onHostSession("382517", listOf(req(1)), false).closeRoom)
        // 친구가 들어오면 시계가 멈춘다.
        c.onRoomGone()
        c.onHostSession("382517", emptyList(), false)
        now += 200_000
        c.onHostSession("382517", emptyList(), true)
        now += 200_000
        assertFalse(c.onHostSession("382517", emptyList(), false).closeRoom)
    }

    @Test
    fun `다른 확인 화면 중이면 보이던 요청을 거절할 id`() {
        assertNull(c.onHostBusy())
        c.onHostSession("382517", listOf(req(5)), false)
        assertEquals(5, c.onHostBusy())
        assertNull(c.onHostBusy())
    }
}
