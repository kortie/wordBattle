package app.wordchain.game

import java.io.File
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNotNull
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Test

/** 방 번호로 들어가기(ADR-0065)의 순수 규칙·화면 단계·문구. */
class NearbyCodeJoinTest {

    // ───────────────────────── 번호 형식 ─────────────────────────

    @Test
    fun `번호는 숫자 6자리만 받는다`() {
        assertEquals("382517", NearbyRoomCode.normalize("382517"))
        assertEquals("041902", NearbyRoomCode.normalize("041902")) // 앞 0 그대로
        for (bad in listOf(null, "", "38251", "3825170", "38251a", "382 517", " 382517", "３８２５１７", "٣٨٢٥١٧", "38251.", "-38251")) {
            assertNull("$bad", NearbyRoomCode.normalize(bad))
        }
    }

    @Test
    fun `보일 때는 세 자리씩 띄운다`() {
        assertEquals("382 517", NearbyRoomCode.format("382517"))
        assertEquals("041 902", NearbyRoomCode.format("041902"))
        assertNull(NearbyRoomCode.format("12345"))
    }

    @Test
    fun `키패드 - 6자리에서 멈추고 지우기는 한 자리씩`() {
        var s = ""
        for (d in listOf(3, 8, 2, 5, 1, 7, 9)) s = NearbyRoomCode.append(s, d)
        assertEquals("382517", s)
        assertEquals("382517", NearbyRoomCode.append(s, 0))
        assertEquals("", NearbyRoomCode.append("", 10))
        assertEquals("", NearbyRoomCode.append("", -1))
        assertEquals("38251", NearbyRoomCode.deleteLast(s))
        assertEquals("", NearbyRoomCode.deleteLast(""))
    }

    // ───────────────────────── 시간에 매인 규칙 ─────────────────────────

    @Test
    fun `연속 3번 못 들어가면 30초 쉬고, 지나면 다시 3번`() {
        val l = CodeEntryLimiter()
        l.onFailure(0)
        l.onFailure(1_000)
        assertNull(l.restRemainingMs(1_500))
        l.onFailure(2_000)
        assertEquals(30_000L, l.restRemainingMs(2_000))
        assertEquals(1L, l.restRemainingMs(31_999))
        // 쉬는 동안의 실패는 세지 않는다.
        l.onFailure(10_000)
        assertNull(l.restRemainingMs(32_000))
        assertEquals(0, l.consecutiveFailures)
        l.onFailure(33_000)
        assertNull(l.restRemainingMs(33_000))
    }

    @Test
    fun `들어가면 횟수는 0`() {
        val l = CodeEntryLimiter()
        l.onFailure(0)
        l.onFailure(0)
        l.onSuccess()
        l.onFailure(0)
        assertNull(l.restRemainingMs(0))
        assertEquals(1, l.consecutiveFailures)
    }

    @Test
    fun `친구 없이 5분이면 방 닫기, 친구가 오면 시계가 멈춘다`() {
        val t = IdleRoomTimer()
        assertFalse(t.update(true, 0))
        assertFalse(t.update(true, 299_999))
        assertTrue(t.update(true, 300_000))
        // 친구가 들어오면 멈추고, 다시 혼자가 되면 0부터.
        assertFalse(t.update(false, 300_001))
        assertFalse(t.update(true, 400_000))
        assertFalse(t.update(true, 699_999))
        assertTrue(t.update(true, 700_000))
    }

    @Test
    fun `확인 숫자는 0점5초 같을 때만 보인다`() {
        val s = StableValue<String>()
        assertNull(s.update("47", 0))
        assertNull(s.update("47", 499))
        assertEquals("47", s.update("47", 500))
        assertNull(s.update("12", 600)) // 바뀌면 다시 잰다
        assertEquals("12", s.update("12", 1_100))
        assertNull(s.update(null, 1_200))
        assertNull(s.update("12", 1_300))
    }

    // ───────────────────────── 화면 단계 ─────────────────────────

    private fun waiting(opponent: Boolean = false) =
        NearbyBattleState(battle = BattleState(snapshot = MatchSnapshot(phase = Phase.Waiting)), opponentPresent = opponent)

    @Test
    fun `방장 - 친구를 기다리는 화면에 방 번호, 요청이 오면 승인 화면`() {
        val p = NearbyPermission()
        val lobby = NearbyLobby.InSession(roomCode = "382517")
        assertEquals(NearbyStage.WaitingForFriend("382517", false), nearbyStageOf(lobby, waiting(), p))
        assertEquals(
            NearbyStage.WaitingForFriend("382517", true),
            nearbyStageOf(lobby.copy(codeChanged = true), waiting(), p),
        )
        // 이상한 번호 값은 보이지 않는다.
        assertEquals(NearbyStage.WaitingForFriend(null, false), nearbyStageOf(NearbyLobby.InSession(roomCode = "12ab56"), waiting(), p))

        val ask = CodeJoinAsk("47", "토끼0042", 18_000)
        assertEquals(
            NearbyStage.ApproveCodeJoin("47", "토끼0042", 18_000),
            nearbyStageOf(lobby.copy(codeJoin = ask), waiting(), p),
        )
        // 친구가 들어오면 번호도 요청도 보이지 않는다.
        assertEquals(NearbyStage.Joining, nearbyStageOf(lobby.copy(codeJoin = ask), waiting(opponent = true), p))
    }

    @Test
    fun `친구 쪽 번호 단계`() {
        val p = NearbyPermission()
        assertEquals(NearbyStage.EnteringCode(null), nearbyStageOf(NearbyLobby.EnteringCode(), null, p))
        assertEquals(NearbyStage.EnteringCode(12_000), nearbyStageOf(NearbyLobby.EnteringCode(12_000), null, p))
        assertEquals(NearbyStage.CodeWaiting(null), nearbyStageOf(NearbyLobby.CodeWaiting(null), null, p))
        assertEquals(NearbyStage.CodeWaiting("47"), nearbyStageOf(NearbyLobby.CodeWaiting("47"), null, p))
        assertEquals(NearbyStage.CodeJoinFailed(CodeFailure.NotFound), nearbyStageOf(NearbyLobby.CodeJoinFailed(CodeFailure.NotFound), null, p))
        assertEquals(NearbyStage.RoomClosedIdle, nearbyStageOf(NearbyLobby.RoomClosedIdle, null, p))
        // 방을 닫아 세션이 끝난 대결 상태가 남아도 결과가 아니라 "방을 닫았어요".
        val over = NearbyBattleState(
            battle = BattleState(snapshot = MatchSnapshot(phase = Phase.Ended, end = MatchEnd(EndReason.Disconnected, null))),
            sessionOver = true,
        )
        assertEquals(NearbyStage.RoomClosedIdle, nearbyStageOf(NearbyLobby.RoomClosedIdle, over, p))
    }

    @Test
    fun `세션 안에서 닫으면 나간다 - InSession은 값이 있어도 같다`() {
        val g = FakeNearbyGateway()
        g.lobby.value = NearbyLobby.InSession(roomCode = "382517", codeJoin = CodeJoinAsk("47", "친구", 1))
        NearbyFlow(g).close()
        assertEquals(listOf("leave", "close"), g.calls)
    }

    // ───────────────────────── 문구 ─────────────────────────

    private val codeTexts = listOf(
        GameText.NEARBY_CODE_ENTRY_BUTTON, GameText.NEARBY_CODE_ENTRY_TITLE, GameText.NEARBY_CODE_ENTRY_NOTE, GameText.NEARBY_CODE_JOIN,
        GameText.NEARBY_CODE_DELETE, GameText.NEARBY_CODE_BUMP_INSTEAD, GameText.NEARBY_CODE_REST_TITLE, GameText.NEARBY_CODE_WAITING_TITLE,
        GameText.NEARBY_CODE_WAITING_NOTE, GameText.NEARBY_CODE_FAILED_TITLE, GameText.NEARBY_CODE_FAILED_NOTE, GameText.NEARBY_CODE_TRY_AGAIN,
        GameText.NEARBY_ROOM_CODE_LABEL, GameText.NEARBY_ROOM_CODE_NOTE, GameText.NEARBY_ROOM_CODE_ONLY_FRIEND, GameText.NEARBY_ROOM_CODE_CHANGED,
        GameText.NEARBY_APPROVE_TITLE, GameText.NEARBY_APPROVE_NOTE, GameText.NEARBY_APPROVE_YES, GameText.NEARBY_APPROVE_NO,
        GameText.NEARBY_ROOM_CLOSED_TITLE, GameText.NEARBY_ROOM_REOPEN,
    )

    @Test
    fun `모든 번호 단계에 문구가 있다`() {
        for (r in CodeFailure.entries) {
            val c = GameText.nearbyCodeFailure(r)
            assertTrue(r.name, c.title.isNotBlank() && !c.note.isNullOrBlank())
        }
        val stages = listOf(
            NearbyStage.EnteringCode(null), NearbyStage.EnteringCode(5_000), NearbyStage.CodeWaiting(null), NearbyStage.CodeWaiting("47"),
            NearbyStage.ApproveCodeJoin("47", "친구", 20_000), NearbyStage.RoomClosedIdle, NearbyStage.WaitingForFriend("382517", true),
        ) + CodeFailure.entries.map { NearbyStage.CodeJoinFailed(it) }
        for (s in stages) assertNotNull(s.toString(), GameText.nearbyStage(s)?.title?.takeIf { it.isNotBlank() })
        assertEquals(GameText.NEARBY_CODE_REST_TITLE, GameText.nearbyStage(NearbyStage.EnteringCode(1))!!.title)
        assertEquals(GameText.NEARBY_SEARCHING, GameText.nearbyStage(NearbyStage.CodeWaiting(null))!!.title)
        assertEquals("30초", GameText.nearbyRestSeconds(30_000))
        assertEquals("1초", GameText.nearbyRestSeconds(1))
        assertEquals("0초", GameText.nearbyRestSeconds(-5))
    }

    @Test
    fun `번호 문구는 탓하지 않고 짧다 - 실패 문구는 ADR 그대로`() {
        val blaming = listOf("틀렸", "실패", "잘못", "때문", "못해", "졌", "에러", "오류", "누가")
        for (t in codeTexts) {
            assertTrue("너무 길다: $t", t.length <= 60)
            for (b in blaming) assertFalse("탓하는 말 '$b': $t", b in t)
        }
        assertEquals("번호로 방을 찾지 못했어요", GameText.NEARBY_CODE_FAILED_TITLE)
        assertEquals("친구 화면의 번호를 다시 보고 넣어 봐요", GameText.NEARBY_CODE_FAILED_NOTE)
        assertEquals("번호가 바뀌었어요. 친구에게 새 번호를 보여 줘요", GameText.NEARBY_ROOM_CODE_CHANGED)
        assertEquals("친구가 오지 않아서 방을 닫았어요", GameText.NEARBY_ROOM_CLOSED_TITLE)
        assertTrue("같을 때만" in GameText.NEARBY_APPROVE_NOTE)
    }

    @Test
    fun `번호 화면은 저장·기록하지 않는다`() {
        val root = File("src/main/kotlin/app/wordchain")
        for (rel in listOf("game/NearbyCodeJoin.kt", "ui/NearbyScreens.kt", "ui/NearbyRoute.kt", "game/NearbyFlow.kt")) {
            val text = File(root, rel).readText()
            assertFalse("$rel stores", "SharedPreferences" in text || "DataStore" in text || "openFileOutput" in text)
            assertFalse("$rel saves state", "rememberSaveable" in text && rel == "ui/NearbyScreens.kt")
            assertFalse("$rel logs", Regex("""\bLog\.[a-z]\(""").containsMatchIn(text) || "println(" in text)
        }
        // 키패드는 앱이 그린다 — 시스템 글자판(입력창)을 쓰지 않는다.
        val screens = File(root, "ui/NearbyScreens.kt").readText()
        assertFalse("TextField" in screens || "BasicTextField" in screens || "KeyboardOptions" in screens)
    }
}
