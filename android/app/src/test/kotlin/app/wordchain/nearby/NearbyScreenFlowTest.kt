package app.wordchain.nearby

import android.content.Intent
import app.wordchain.game.Animals
import app.wordchain.game.EndReason
import app.wordchain.game.FakeClock
import app.wordchain.game.GameText
import app.wordchain.game.LogEntry
import app.wordchain.game.MatchRules
import app.wordchain.game.NearbyBattleState
import app.wordchain.game.NearbyFlow
import app.wordchain.game.NearbyLobby
import app.wordchain.game.NearbyMatchGateway
import app.wordchain.game.NearbyName
import app.wordchain.game.NearbyRadio
import app.wordchain.game.NearbyStage
import app.wordchain.game.Notice
import app.wordchain.game.Phase
import app.wordchain.game.RejectReason
import app.wordchain.ui.nearbyRematchOf
import app.wordchain.ui.resultViewOf
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Test

/**
 * 단위 B3의 끝까지 흐름: 가짜 망(메모리 안에서 호스트 코어 ↔ 두 화면 코어)으로 합류 → 대결 → 결과.
 * BLE 라이브러리 없이, 화면이 보는 단계(NearbyFlow.stage)와 그 단계가 그리는 글을 확인한다.
 */
class NearbyScreenFlowTest {
    private val engine = ToyEngine()
    private var now = 1_000L
    private val timers = mutableMapOf<String, Long>()
    private val clients = linkedMapOf<Int, NearbyClientCore>()
    private var sessionEndedByHost = false

    private lateinit var host: NearbyHostCore

    private val output = object : HostOutput {
        override fun publishViews() {
            clients.forEach { (pid, c) -> c.onView(host.viewFor(pid)) }
        }

        override fun sendCue(bytes: ByteArray) {
            clients.values.forEach { it.onCue(bytes) }
        }

        override fun schedule(delayMs: Long, token: String) {
            timers[token] = delayMs
        }

        override fun cancel(token: String) {
            timers.remove(token)
        }

        override fun endSession() {
            sessionEndedByHost = true
        }
    }

    init {
        host = NearbyHostCore(engine, { MatchRules(bannedWords = listOf(SECRET_BANNED)) }, { 9uL }, output)
    }

    private val clock = FakeClock()

    private fun client(pid: Int, name: String) = NearbyClientCore(clock, name) { bytes -> host.onAction(pid, bytes, now) }

    private val hostClient = client(HOST, "펭귄0001")
    private val guestClient = client(GUEST, "토끼0002")
    private val guestGateway = CoreGateway(guestClient)
    private val hostGateway = CoreGateway(hostClient)
    private val guest = NearbyFlow(guestGateway)
    private val hostFlow = NearbyFlow(hostGateway)

    private fun finishPresentation() {
        assertTrue("연출 타이머가 걸려 있어야 한다", NearbyHostCore.TOKEN_PRESENT in timers)
        now += 2_000
        host.onTimer(NearbyHostCore.TOKEN_PRESENT, now)
    }

    /** 두 기기가 세션에 들어간다(이름 글은 각 기기가 받은 그대로 — 이상한 글도). */
    private fun join(hostSeesGuestAs: String = "a1-0002", guestSeesHostAs: String = "a0-0001") {
        hostGateway.lobby.value = NearbyLobby.InSession()
        guestGateway.lobby.value = NearbyLobby.InSession()
        hostGateway.inSession = true
        guestGateway.inSession = true
        clients[HOST] = hostClient
        host.onJoin(HOST, now)
        hostClient.onParticipants(null)
        assertEquals(NearbyStage.WaitingForFriend(), hostFlow.stage)
        clients[GUEST] = guestClient
        host.onJoin(GUEST, now)
        hostClient.onParticipants(hostSeesGuestAs)
        guestClient.onParticipants(guestSeesHostAs)
    }

    private fun NearbyClientCore.say(word: String) {
        onInputChange(word)
        submit()
    }

    private fun NearbyClientCore.giveUp() {
        requestGiveUp()
        confirmGiveUp()
    }

    /** 화면에 그려질 수 있는 모든 글(이름, 말풍선, 안내 칸의 단어). */
    private fun visibleText(st: NearbyBattleState): List<String> {
        val b = st.battle
        return buildList {
            add(b.myName)
            add(b.opponentName)
            b.snapshot.log.forEach {
                when (it) {
                    is LogEntry.Start -> add(it.word)
                    is LogEntry.Word -> add(it.word)
                    else -> Unit
                }
            }
            (b.snapshot.notice as? Notice.Rejected)?.word?.let(::add)
        }
    }

    @Test
    fun `권한 안내 → 허락 → 부딪히기 → 확인 숫자 → 대결 → 결과`() {
        // 1. 들어오면 권한 안내부터(시스템 창은 아직).
        guestGateway.lobby.value = NearbyLobby.RadioProblem(NearbyRadio.PermissionNeeded)
        assertEquals(NearbyStage.PermissionIntro, guest.stage)
        assertTrue(guestGateway.calls.isEmpty())
        guest.onPermissionRequested()
        guest.onPermissionResult(granted = true, rationaleBefore = false, rationaleAfter = false)
        assertEquals(listOf("refreshRadio:false"), guestGateway.calls)

        // 2. 블루투스가 꺼져 있었다 → 켜기 안내 → 켜짐.
        guestGateway.lobby.value = NearbyLobby.RadioProblem(NearbyRadio.BluetoothOff)
        assertEquals(NearbyStage.BluetoothOff, guest.stage)
        guestGateway.lobby.value = NearbyLobby.WaitingForBump

        // 3. 부딪히기 → 못 찾음 → 다시 → 확인 숫자. 상대 이름 글이 이상해도 "친구"로만 보인다.
        assertEquals(NearbyStage.WaitingForBump(again = false), guest.stage)
        guestGateway.lobby.value = NearbyLobby.Searching
        guestGateway.lobby.value = NearbyLobby.TryBumpAgain
        assertEquals(GameText.NEARBY_BUMP_AGAIN_TITLE, GameText.nearbyStage(guest.stage)!!.title)
        val weird = "<b>바보</b> 010-1234-5678 http://x.y"
        guestGateway.lobby.value = NearbyLobby.Confirm("27", NearbyName.displayForReceived(weird), waitingForPeer = false, remainingMs = 20_000)
        val confirm = guest.stage as NearbyStage.Confirm
        assertEquals("27", confirm.code)
        assertEquals(GameText.NEARBY_UNKNOWN_NAME, confirm.peerName)
        guestGateway.accept()
        guestGateway.lobby.value = NearbyLobby.Joining
        assertEquals(NearbyStage.Joining, guest.stage)

        // 4. 세션 — 호스트가 시작한다. 두 화면 모두 대결 단계.
        join(guestSeesHostAs = "a3-0042")
        assertTrue(guest.stage is NearbyStage.Battle)
        assertTrue(hostFlow.stage is NearbyStage.Battle)
        assertEquals(Animals.NAMES[3] + "0042", guestClient.state.value.battle.opponentName)
        finishPresentation()

        // 5. 상대(호스트) 차례: 손님이 내도 보내지 않는다. 호스트가 낸 단어가 두 화면에 같은 말풍선.
        val g0 = guestClient.state.value.battle
        assertEquals(Phase.Playing, g0.snapshot.phase)
        assertFalse(g0.canSubmit)
        guestClient.say("몰래")
        assertEquals(listOf("start"), engine.calls)
        hostClient.say("차표")
        guestClient.say("표지")
        val words = { c: NearbyClientCore -> c.state.value.battle.snapshot.log.filterIsInstance<LogEntry.Word>().map { it.word } }
        assertEquals(listOf("차표", "표지"), words(guestClient))
        assertEquals(words(guestClient), words(hostClient))

        // 6. 숨김 사유의 거절은 낸 사람에게만, 단어 없이.
        engine.rejects["숨김말"] = RejectReason.BannedCategory
        hostClient.say("숨김말")
        val hostNotice = hostClient.state.value.battle.snapshot.notice as Notice.Rejected
        assertNull(hostNotice.word)
        assertNull(guestClient.state.value.battle.snapshot.notice)

        // 7. 호스트가 세 번 공격에 성공한다(손님이 '모르겠어요').
        repeat(3) { round ->
            val g = guestClient.state.value.battle.snapshot
            if (g.turnPlayer != g.you) hostClient.say("단어$round")
            guestClient.giveUp()
            finishPresentation()
        }
        assertTrue(guest.stage is NearbyStage.Result)
        assertTrue(hostFlow.stage is NearbyStage.Result)
        val guestView = resultViewOf(guestClient.state.value.battle)
        val hostView = resultViewOf(hostClient.state.value.battle)
        assertEquals(GameText.RESULT_FRIEND_WON, guestView.title)
        assertEquals(GameText.RESULT_I_WON, hostView.title)

        // 8. "한 번 더!" — 두 사람이 모두 눌러야 새 대결.
        assertTrue(nearbyRematchOf(guestClient.state.value).show)
        guestClient.rematch()
        assertEquals(GameText.NEARBY_REMATCH_WAITING, nearbyRematchOf(guestClient.state.value).note)
        assertEquals(GameText.NEARBY_REMATCH_FRIEND_READY, nearbyRematchOf(hostClient.state.value).note)
        hostClient.rematch()
        assertEquals(2, engine.calls.count { it == "start" })
        assertTrue(guest.stage is NearbyStage.Battle)

        // 9. 대결 중 손님이 사라진다 → 두 화면 모두 승자 없는 "연결이 끊겨서" 결과.
        finishPresentation()
        host.onLeave(GUEST, now)
        guestClient.onSessionEnded()
        for (c in listOf(hostClient, guestClient)) {
            val v = resultViewOf(c.state.value.battle)
            assertEquals(GameText.RESULT_DISCONNECTED, v.note)
            assertNull(v.iWon)
            assertTrue(v.neutral)
        }
        guestGateway.lobby.value = NearbyLobby.WaitingForBump
        assertTrue("세션이 끝나도 결과는 남는다", guest.stage is NearbyStage.Result)
        assertFalse(nearbyRematchOf(guestClient.state.value).show)

        // 10. 화면에 그려질 수 있는 어떤 글에도 금지어·받은 이름 글이 없다.
        for (c in listOf(hostClient, guestClient)) {
            for (t in visibleText(c.state.value)) {
                assertFalse(t, SECRET_BANNED in t)
                assertFalse(t, "바보" in t || "010" in t || "http" in t)
            }
        }

        // 11. 처음으로 → 세션에서 나가고 닫는다.
        guest.close()
        assertEquals("close", guestGateway.calls.last())
    }

    @Test
    fun `그만하기로 끝나면 두 화면 모두 승자 없음`() {
        join()
        finishPresentation()
        guestClient.requestForfeit()
        guestClient.confirmForfeit()
        finishPresentation()
        for (c in listOf(hostClient, guestClient)) {
            assertEquals(EndReason.Forfeit, c.state.value.battle.snapshot.end?.reason)
            val v = resultViewOf(c.state.value.battle)
            assertEquals(GameText.RESULT_BY_FORFEIT, v.note)
            assertNull(v.iWon)
        }
    }

    @Test
    fun `이상한 이름 글은 모두 친구로 보인다`() {
        val weirdNames = listOf(
            "",
            " ",
            "a99-0001",
            "a-1-0001",
            "a1-12345",
            "a01-0001",
            "펭귄1234",
            "a1-0001 ",
            "A1-0001",
            "a1-0001\n나쁜 말",
            "x".repeat(500),
            "‮a1-0001",
            "a１-０００１",
        )
        for (raw in weirdNames) {
            guestClient.onParticipants(raw)
            assertEquals("'$raw'", GameText.NEARBY_UNKNOWN_NAME, guestClient.state.value.battle.opponentName)
        }
    }

    @Test
    fun `알 수 없는 메시지를 받아도 화면 상태는 그대로`() {
        join()
        finishPresentation()
        val before = guestClient.state.value
        val stageBefore = guest.stage
        val junk = listOf(
            ByteArray(0),
            "not json".toByteArray(),
            "{}".toByteArray(),
            """{"t":"view","v":1,"seq":999999,"phase":"exploding","you":0}""".toByteArray(),
            """{"t":"view","v":99}""".toByteArray(),
            """{"t":"social","text":"나쁜 말"}""".toByteArray(),
            ByteArray(10_000) { 0x41 },
            byteArrayOf(0xFF.toByte(), 0xFE.toByte(), 0x00),
        )
        for (bytes in junk) {
            guestClient.onView(bytes)
            guestClient.onCue(bytes)
        }
        assertEquals(before, guestClient.state.value)
        assertEquals(stageBefore, guest.stage)
    }

    @Test
    fun `잠깐 끊기면 다시 연결 중이고 그동안 보내지 않는다`() {
        join()
        finishPresentation()
        hostClient.say("차표") // 손님 차례로
        val sentBefore = engine.calls.size
        guestClient.onPaused(true)
        assertTrue(guestClient.state.value.reconnecting)
        assertTrue(guest.stage is NearbyStage.Battle)
        guestClient.say("표지")
        assertEquals(sentBefore, engine.calls.size)
        guestClient.onPaused(false)
        guestClient.submit()
        assertEquals(sentBefore + 1, engine.calls.size)
    }

    private companion object {
        const val HOST = 11
        const val GUEST = 22
        const val SECRET_BANNED = "비밀금지어"
    }
}

/** 화면 코어 하나를 감싼 시험용 게이트웨이(합류 단계는 시험이 넣는다). */
private class CoreGateway(private val core: NearbyClientCore) : NearbyMatchGateway {
    override val lobby = MutableStateFlow<NearbyLobby>(NearbyLobby.Preparing)

    /** 세션 안일 때만 대결 상태가 보인다(실제 게이트웨이처럼 세션에 들어가야 값이 생긴다). */
    var inSession = false
    private val none = MutableStateFlow<NearbyBattleState?>(null)
    override val battle: StateFlow<NearbyBattleState?> get() = if (inSession) core.state else none

    override val requiredPermissions = listOf("android.permission.BLUETOOTH_SCAN")
    val calls = mutableListOf<String>()

    override fun refreshRadio(permanentlyDenied: Boolean) {
        calls += "refreshRadio:$permanentlyDenied"
    }

    override fun enableBluetoothIntent(): Intent? = null

    override fun createRoom() {
        calls += "createRoom"
    }

    override fun accept() {
        calls += "accept"
    }

    override fun decline() {
        calls += "decline"
    }

    override fun cancel() {
        calls += "cancel"
    }

    override fun retry() {
        calls += "retry"
    }

    override fun openCodeEntry() {
        calls += "openCodeEntry"
    }

    override fun closeCodeEntry() {
        calls += "closeCodeEntry"
    }

    override fun joinWithCode(code: String) {
        calls += "joinWithCode"
    }

    override fun answerCodeJoin(accept: Boolean) {
        calls += "answerCodeJoin:$accept"
    }

    override fun onInputChange(text: String) = core.onInputChange(text)

    override fun submit() = core.submit()

    override fun requestGiveUp() = core.requestGiveUp()

    override fun confirmGiveUp() = core.confirmGiveUp()

    override fun requestForfeit() = core.requestForfeit()

    override fun confirmForfeit() = core.confirmForfeit()

    override fun dismissDialog() = core.dismissDialog()

    override fun rematch() = core.rematch()

    override fun leave() {
        calls += "leave"
    }

    override fun onFrame() = core.onFrame()

    override fun close() {
        calls += "close"
    }
}
