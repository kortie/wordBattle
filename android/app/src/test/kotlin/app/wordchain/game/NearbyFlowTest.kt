package app.wordchain.game

import app.wordchain.ui.NearbyRematchView
import app.wordchain.ui.nearbyRematchOf
import app.wordchain.ui.resultViewOf
import java.io.File
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNotNull
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Test

/** 친구 폰과 대결의 화면 흐름(단위 B3): 단계 고르기, 권한 흐름, 문구 표, 닫기. */
class NearbyFlowTest {
    private val gateway = FakeNearbyGateway()
    private val flow = NearbyFlow(gateway)

    private fun playing(you: Int = 1, opponent: Boolean = true, log: List<LogEntry> = listOf(LogEntry.Start("기차"))) = NearbyBattleState(
        battle = BattleState(
            snapshot = MatchSnapshot(phase = Phase.Playing, you = you, hitsToWin = 3, round = 1, turn = 1, turnPlayer = you, log = log),
            myName = "토끼0001",
            opponentName = GameText.NEARBY_UNKNOWN_NAME,
        ),
        opponentPresent = opponent,
    )

    private fun ended(base: NearbyBattleState, reason: EndReason, winner: Int?) = base.copy(
        battle = base.battle.copy(
            snapshot = base.battle.snapshot.copy(phase = Phase.Ended, end = MatchEnd(reason, winner), turnPlayer = null),
        ),
    )

    // ───────────────────────── 권한 ─────────────────────────

    @Test
    fun `권한은 안내 화면 뒤에만 묻는다 - 들어오자마자 묻지 않는다`() {
        assertEquals(NearbyStage.Preparing, flow.stage)
        gateway.lobby.value = NearbyLobby.RadioProblem(NearbyRadio.PermissionNeeded)
        assertEquals(NearbyStage.PermissionIntro, flow.stage)
        // 흐름을 만들고 단계를 읽는 것만으로는 아무 동작도 일어나지 않는다(권한 창은 화면의 "허락하러 가기"만 띄운다).
        assertEquals(emptyList<String>(), gateway.calls)
        assertEquals(3, flow.permissionsToRequest.size)
        assertTrue(flow.permissionsToRequest.all { it.startsWith("android.permission.BLUETOOTH_") })
    }

    @Test
    fun `허락하면 무선 상태를 다시 보고 부딪히기로 간다`() {
        gateway.lobby.value = NearbyLobby.RadioProblem(NearbyRadio.PermissionNeeded)
        flow.onPermissionRequested()
        flow.onPermissionResult(granted = true, rationaleBefore = false, rationaleAfter = false)
        assertEquals(listOf("refreshRadio:false"), gateway.calls)
        gateway.lobby.value = NearbyLobby.WaitingForBump
        assertEquals(NearbyStage.WaitingForBump(again = false), flow.stage)
    }

    @Test
    fun `거절하면 탓하지 않고 AI 대결을 권한다 - 다시 안내로 돌아갈 수 있다`() {
        gateway.lobby.value = NearbyLobby.RadioProblem(NearbyRadio.PermissionNeeded)
        flow.onPermissionRequested()
        flow.onPermissionResult(granted = false, rationaleBefore = false, rationaleAfter = true)
        assertEquals(NearbyStage.PermissionDeclined, flow.stage)
        assertEquals(listOf("refreshRadio:false"), gateway.calls)
        val copy = GameText.nearbyStage(flow.stage)!!
        assertEquals(GameText.NEARBY_DECLINED_TITLE, copy.title)
        flow.backToPermissionIntro()
        assertEquals(NearbyStage.PermissionIntro, flow.stage)
    }

    @Test
    fun `영구 거절이면 어른에게 기기 설정을 부탁한다`() {
        gateway.lobby.value = NearbyLobby.RadioProblem(NearbyRadio.PermissionNeeded)
        // 한 번 거절한 적이 있어 설명이 필요했는데, 이번에는 설명도 없이 거절됐다 → 영구 거절.
        flow.onPermissionResult(granted = false, rationaleBefore = true, rationaleAfter = false)
        assertEquals(listOf("refreshRadio:true"), gateway.calls)
        assertEquals(NearbyStage.PermissionBlocked, flow.stage)
        gateway.lobby.value = NearbyLobby.RadioProblem(NearbyRadio.PermissionDeniedForever)
        assertEquals(NearbyStage.PermissionBlocked, flow.stage)
        // 설정에서 켜고 돌아오면 다시 본다(영구 거절이었다는 값을 함께 넘긴다).
        flow.onResume()
        assertEquals("refreshRadio:true", gateway.calls.last())
        gateway.lobby.value = NearbyLobby.WaitingForBump
        assertEquals(NearbyStage.WaitingForBump(again = false), flow.stage)
    }

    @Test
    fun `영구 거절 짐작 - 처음 닫은 창은 거절, 두 번째부터는 영구`() {
        assertFalse(NearbyPermissions.isPermanent(granted = true, rationaleBefore = true, rationaleAfter = false, askedBefore = true))
        assertFalse(NearbyPermissions.isPermanent(granted = false, rationaleBefore = false, rationaleAfter = true, askedBefore = false))
        assertFalse(NearbyPermissions.isPermanent(granted = false, rationaleBefore = false, rationaleAfter = false, askedBefore = false))
        assertTrue(NearbyPermissions.isPermanent(granted = false, rationaleBefore = false, rationaleAfter = false, askedBefore = true))
        assertTrue(NearbyPermissions.isPermanent(granted = false, rationaleBefore = true, rationaleAfter = false, askedBefore = false))

        gateway.lobby.value = NearbyLobby.RadioProblem(NearbyRadio.PermissionNeeded)
        flow.onPermissionResult(granted = false, rationaleBefore = false, rationaleAfter = false)
        assertEquals(NearbyStage.PermissionDeclined, flow.stage)
        flow.backToPermissionIntro()
        flow.onPermissionResult(granted = false, rationaleBefore = false, rationaleAfter = false)
        assertEquals(NearbyStage.PermissionBlocked, flow.stage)
    }

    @Test
    fun `블루투스 꺼짐·지원 안 함·기기 제한은 각자의 안내`() {
        gateway.lobby.value = NearbyLobby.RadioProblem(NearbyRadio.BluetoothOff)
        assertEquals(NearbyStage.BluetoothOff, flow.stage)
        gateway.lobby.value = NearbyLobby.RadioProblem(NearbyRadio.Unsupported)
        assertEquals(NearbyStage.RadioUnavailable(NearbyRadio.Unsupported), flow.stage)
        gateway.lobby.value = NearbyLobby.RadioProblem(NearbyRadio.BackgroundRestricted)
        assertEquals(NearbyStage.RadioUnavailable(NearbyRadio.BackgroundRestricted), flow.stage)
        gateway.lobby.value = NearbyLobby.RadioProblem(NearbyRadio.Ready)
        assertEquals(NearbyStage.Preparing, flow.stage)
    }

    // ───────────────────────── 합류 → 대결 → 결과 ─────────────────────────

    @Test
    fun `합류 단계를 그대로 따라간다`() {
        gateway.lobby.value = NearbyLobby.WaitingForBump
        assertEquals(NearbyStage.WaitingForBump(false), flow.stage)
        gateway.lobby.value = NearbyLobby.Searching
        assertEquals(NearbyStage.Searching, flow.stage)
        gateway.lobby.value = NearbyLobby.TryBumpAgain
        assertEquals(NearbyStage.WaitingForBump(true), flow.stage)
        gateway.lobby.value = NearbyLobby.Confirm("27", "펭귄1234", waitingForPeer = false, remainingMs = 20_000)
        assertEquals(NearbyStage.Confirm("27", "펭귄1234", false), flow.stage)
        assertEquals(GameText.NEARBY_CONFIRM_NOTE, GameText.nearbyStage(flow.stage)!!.note)
        gateway.lobby.value = NearbyLobby.Confirm("27", "펭귄1234", waitingForPeer = true, remainingMs = 10_000)
        assertEquals(GameText.NEARBY_CONFIRM_WAITING, GameText.nearbyStage(flow.stage)!!.note)
        gateway.lobby.value = NearbyLobby.Joining
        assertEquals(NearbyStage.Joining, flow.stage)
        gateway.lobby.value = NearbyLobby.InSession()
        assertEquals(NearbyStage.Joining, flow.stage) // 첫 화면을 받기 전
        gateway.lobby.value = NearbyLobby.Failed(NearbyFailure.NoPeerFound)
        assertEquals(NearbyStage.Failed(NearbyFailure.NoPeerFound), flow.stage)
    }

    @Test
    fun `방을 만든 쪽은 친구를 기다리고, 친구가 오면 대결, 끝나면 결과`() {
        gateway.lobby.value = NearbyLobby.InSession()
        val waiting = NearbyBattleState(battle = BattleState(snapshot = MatchSnapshot(phase = Phase.Waiting)), opponentPresent = false)
        gateway.battle.value = waiting
        assertEquals(NearbyStage.WaitingForFriend(), flow.stage)
        gateway.battle.value = waiting.copy(opponentPresent = true)
        assertEquals(NearbyStage.Joining, flow.stage)

        val p = playing()
        gateway.battle.value = p
        assertEquals(NearbyStage.Battle(p), flow.stage)

        val won = ended(p, EndReason.HitsReached, winner = 1)
        gateway.battle.value = won
        assertTrue(flow.stage is NearbyStage.Result)
        assertEquals(GameText.RESULT_I_WON, resultViewOf(won.battle).title)

        val lost = ended(p, EndReason.HitsReached, winner = 0)
        assertEquals(GameText.RESULT_FRIEND_WON, resultViewOf(lost.battle).title)
        assertEquals(GameText.RESULT_FRIEND_WON_NOTE, resultViewOf(lost.battle).note)
    }

    @Test
    fun `연결 끊김·그만하기 결과는 승자가 없다`() {
        gateway.lobby.value = NearbyLobby.InSession()
        val p = playing()
        val cut = ended(p, EndReason.Disconnected, winner = null).copy(sessionOver = true)
        gateway.battle.value = cut
        // 세션이 끝나 합류 단계가 바뀌어도 결과는 그대로 보인다.
        gateway.lobby.value = NearbyLobby.WaitingForBump
        val stage = flow.stage
        assertTrue(stage is NearbyStage.Result)
        val view = resultViewOf(cut.battle)
        assertEquals(GameText.RESULT_NO_WINNER_TITLE, view.title)
        assertEquals(GameText.RESULT_DISCONNECTED, view.note)
        assertNull(view.iWon)
        assertTrue(view.neutral)
        // 끊김 결과에는 "한 번 더!"가 없고 까닭 줄을 겹쳐 적지 않는다.
        assertEquals(NearbyRematchView(show = false, enabled = false, note = null), nearbyRematchOf(cut))

        val quit = ended(p, EndReason.Forfeit, winner = null) // 화면 상태는 기권의 승자를 싣지 않는다(SnapshotFolder)
        val quitView = resultViewOf(quit.battle)
        assertEquals(GameText.RESULT_BY_FORFEIT, quitView.note)
        assertNull(quitView.iWon)
    }

    @Test
    fun `시작 전에 끝난 세션은 결과가 아니다 - 빈 방을 닫으면 합류 처음으로`() {
        val empty = NearbyBattleState(
            battle = BattleState(snapshot = MatchSnapshot(phase = Phase.Ended, end = MatchEnd(EndReason.Disconnected, null))),
            sessionOver = true,
        )
        gateway.battle.value = empty
        gateway.lobby.value = NearbyLobby.WaitingForBump
        assertEquals(NearbyStage.WaitingForBump(false), flow.stage)
    }

    @Test
    fun `한 번 더 - 친구를 기다림, 친구가 준비됨, 친구가 나감`() {
        val p = ended(playing(you = 0), EndReason.HitsReached, winner = 0)
        assertEquals(NearbyRematchView(true, true, null), nearbyRematchOf(p))
        assertEquals(NearbyRematchView(true, false, GameText.NEARBY_REMATCH_WAITING), nearbyRematchOf(p.copy(rematch = listOf(true, false))))
        assertEquals(NearbyRematchView(true, true, GameText.NEARBY_REMATCH_FRIEND_READY), nearbyRematchOf(p.copy(rematch = listOf(false, true))))
        assertEquals(NearbyRematchView(false, false, GameText.NEARBY_FRIEND_LEFT), nearbyRematchOf(p.copy(opponentPresent = false)))
        assertFalse(nearbyRematchOf(p.copy(reconnecting = true)).enabled)
        // 이상한 rematch 목록(길이가 틀림)에도 죽지 않는다.
        assertEquals(NearbyRematchView(true, true, null), nearbyRematchOf(p.copy(rematch = emptyList())))
    }

    @Test
    fun `닫으면 세션에서 나가고 게이트웨이를 닫는다 - 두 번 닫아도 한 번`() {
        gateway.lobby.value = NearbyLobby.InSession()
        flow.close()
        flow.close()
        assertEquals(listOf("leave", "close"), gateway.calls)
        assertTrue(gateway.closed)
        // 닫은 뒤에는 아무것도 부르지 않는다.
        flow.onFrame()
        flow.onResume()
        flow.onPermissionResult(true, false, false)
        assertEquals(listOf("leave", "close"), gateway.calls)
    }

    @Test
    fun `세션 밖에서 닫으면 나가기 없이 닫기만`() {
        gateway.lobby.value = NearbyLobby.WaitingForBump
        flow.close()
        assertEquals(listOf("close"), gateway.calls)
    }

    // ───────────────────────── 문구 표 ─────────────────────────

    @Test
    fun `모든 합류 단계·사유·무선 상태에 문구가 있다`() {
        for (r in NearbyFailure.entries) {
            val c = GameText.nearbyFailure(r)
            assertTrue(r.name, c.title.isNotBlank() && !c.note.isNullOrBlank())
        }
        for (r in NearbyRadio.entries) assertTrue(r.name, GameText.nearbyRadio(r).title.isNotBlank())
        val lobbyStages = listOf(
            NearbyStage.Preparing,
            NearbyStage.PermissionIntro,
            NearbyStage.PermissionDeclined,
            NearbyStage.PermissionBlocked,
            NearbyStage.BluetoothOff,
            NearbyStage.WaitingForBump(false),
            NearbyStage.WaitingForBump(true),
            NearbyStage.Searching,
            NearbyStage.Confirm("12", "친구", false),
            NearbyStage.Confirm("12", "친구", true),
            NearbyStage.Joining,
            NearbyStage.WaitingForFriend(),
        ) + NearbyRadio.entries.map { NearbyStage.RadioUnavailable(it) } + NearbyFailure.entries.map { NearbyStage.Failed(it) }
        for (s in lobbyStages) assertNotNull(s.toString(), GameText.nearbyStage(s)?.title?.takeIf { it.isNotBlank() })
        // 모든 합류 단계(NearbyLobby)가 화면 단계로 이어지고 문구가 있다.
        val lobbies = listOf(
            NearbyLobby.Preparing,
            NearbyLobby.WaitingForBump,
            NearbyLobby.Searching,
            NearbyLobby.TryBumpAgain,
            NearbyLobby.Confirm("01", "친구", false, 0),
            NearbyLobby.Joining,
            NearbyLobby.InSession(),
        ) + NearbyRadio.entries.map { NearbyLobby.RadioProblem(it) } + NearbyFailure.entries.map { NearbyLobby.Failed(it) }
        for (l in lobbies) {
            val stage = nearbyStageOf(l, null, NearbyPermission())
            assertNotNull(l.toString(), GameText.nearbyStage(stage))
        }
    }

    @Test
    fun `안내 문구는 탓하지 않고 짧다`() {
        val texts = buildList {
            NearbyFailure.entries.forEach { add(GameText.nearbyFailure(it).title); GameText.nearbyFailure(it).note?.let(::add) }
            NearbyRadio.entries.forEach { add(GameText.nearbyRadio(it).title); GameText.nearbyRadio(it).note?.let(::add) }
            addAll(
                listOf(
                    GameText.NEARBY_PERMISSION_FACT_INTERNET, GameText.NEARBY_PERMISSION_FACT_LOCATION, GameText.NEARBY_DECLINED_TITLE,
                    GameText.NEARBY_DECLINED_NOTE, GameText.NEARBY_BUMP_TITLE, GameText.NEARBY_BUMP_NOTE, GameText.NEARBY_BUMP_AGAIN_TITLE,
                    GameText.NEARBY_BUMP_AGAIN_NOTE, GameText.NEARBY_CONFIRM_TITLE, GameText.NEARBY_CONFIRM_NOTE,
                    GameText.NEARBY_RECONNECTING, GameText.RESULT_FRIEND_WON, GameText.NEARBY_FRIEND_LEFT, GameText.OPPONENT_TURN,
                ),
            )
        }
        val blaming = listOf("틀렸", "실패", "잘못", "때문", "못해", "졌", "에러", "오류")
        for (t in texts) {
            assertTrue("너무 길다: $t", t.length <= 60)
            for (b in blaming) assertFalse("탓하는 말 '$b': $t", b in t)
        }
        // 권한 안내는 어른과 함께, 위치를 쓰지 않는다, 인터넷을 쓰지 않는다를 말한다(ADR-0054 §3).
        assertTrue("어른" in GameText.NEARBY_PERMISSION_TITLE || "보호자" in GameText.NEARBY_PERMISSION_NOTE)
        assertTrue("위치" in GameText.NEARBY_PERMISSION_FACT_LOCATION)
        assertTrue("인터넷" in GameText.NEARBY_PERMISSION_FACT_INTERNET)
        // 끊김 종료 문구는 game-rules.md §9.1과 글자 그대로.
        val doc = File("../../docs/game-rules.md")
        if (doc.exists()) assertTrue(doc.readText().contains(GameText.RESULT_DISCONNECTED))
    }

    @Test
    fun `곧 만나요 자리는 없어졌다`() {
        val main = File("src/main/kotlin/app/wordchain/MainActivity.kt").readText()
        assertFalse("ComingSoon" in main)
        assertTrue("vm::openNearby" in main)
    }
}
