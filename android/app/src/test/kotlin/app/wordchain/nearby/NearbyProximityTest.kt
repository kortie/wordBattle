package app.wordchain.nearby

import app.wordchain.game.EndReason
import app.wordchain.game.MatchRules
import app.wordchain.game.RejectReason
import dev.proximity.core.api.ActionResult
import dev.proximity.core.api.GameDescriptor
import dev.proximity.core.api.GameHostContext
import dev.proximity.core.api.JoinDecision
import dev.proximity.core.api.LeaveReason
import dev.proximity.core.api.Participant
import dev.proximity.core.api.Role
import dev.proximity.core.api.SocialOutcome
import dev.proximity.core.config.ProximityConfig
import dev.proximity.core.game.SessionGameClient
import dev.proximity.core.host.GameHost
import dev.proximity.core.interfaces.GameModule
import dev.proximity.core.router.HostInbox
import dev.proximity.core.router.SessionClient
import dev.proximity.core.router.SessionRouter
import dev.proximity.core.session.JoinOutcome
import dev.proximity.core.session.JoinRequest
import dev.proximity.core.session.SessionManager
import dev.proximity.crypto.BouncyCastleCryptoBox
import dev.proximity.testing.FakeSessionNetwork
import dev.proximity.testing.contract.GameContractKit
import java.io.File
import kotlinx.coroutines.ExperimentalCoroutinesApi
import kotlinx.coroutines.launch
import kotlinx.coroutines.test.UnconfinedTestDispatcher
import kotlinx.coroutines.test.runTest
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNotEquals
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Test
import dev.proximity.testing.FakeClock as NetClock

/**
 * BLE Proximity 라이브러리의 시험 도구(proximity-testing)로 본 GameModule.
 * 실제 무선 없이 라이브러리의 호스트·세션·클라이언트 코드를 그대로 돌린다.
 */
@OptIn(ExperimentalCoroutinesApi::class)
class NearbyProximityTest {
    private val yaml = File("src/main/assets/proximity-default.yaml").readText()
    private val config = ProximityConfig.fromYaml(yaml)

    @Test
    fun `앱의 라이브러리 설정 — 1대1, 관전자 없음, social 없음`() {
        assertEquals(2, config.session.maxPlayers)
        assertEquals(0, config.session.maxSpectators)
        assertEquals(0, config.social.maxMsgPerMin)
        assertTrue(config.game.maxViewBytes >= NearbyLimits.MAX_VIEW_BYTES)
        assertTrue(config.game.maxActionBytes >= NearbyLimits.MAX_ACTION_BYTES)
        assertTrue(config.game.maxEventBytes >= NearbyLimits.MAX_EVENT_BYTES)
    }

    /**
     * 라이브러리의 계약 키트. 키트는 "호스트 + 플레이어 2명"(3명)을 넣는데 이 게임은 1:1이라, 시험에서만 정원을 3으로 늘려
     * 세 번째 사람을 자리 없이 들인다(자리 없는 참가자의 행동은 버리고 view는 you=-1).
     */
    @Test
    fun `GameContractKit 계약을 지킨다`() = runTest(UnconfinedTestDispatcher()) {
        val engine = ToyEngine()
        val module = WordChainGameModule(engine, { MatchRules(bannedWords = listOf("비밀금지어")) }, { 7uL })
        val kitConfig = ProximityConfig.fromYaml(yaml.replace("max_players: 2", "max_players: 3"))
        val kit = GameContractKit(ThreeSeatKitAdapter(module), kitConfig, BouncyCastleCryptoBox(), backgroundScope, NetClock(1_000))
        val words = listOf("차표", "표지", "지구", "구름", "름름", "\"따옴표\"", "")
        val violations = kit.run(steps = 40) { p, step ->
            when (step % 5) {
                0 -> NearbyWire.encodeAction(NearbyAction.SubmitWord(module.core.snapshot.turn, words[step % words.size]))
                1 -> NearbyWire.encodeAction(NearbyAction.GiveUpTurn(module.core.snapshot.turn))
                2 -> "{\"type\":\"hack\",\"player\":${p.id.value}}".toByteArray()
                3 -> NearbyWire.encodeAction(NearbyAction.SubmitWord(module.core.snapshot.turn - 1, "늦은말"))
                else -> NearbyWire.encodeAction(NearbyAction.RematchReady)
            }
        }
        assertEquals(emptyList<String>(), violations)
        assertTrue(engine.calls.contains("start"))
    }

    @Test
    fun `두 기기 — 손님 자리·안내는 낸 사람에게만·social 막힘·떠나면 승자 없이 끝`() = runTest(UnconfinedTestDispatcher()) {
        val clock = NetClock(1_000)
        val crypto = BouncyCastleCryptoBox()
        val engine = ToyEngine()
        val module = WordChainGameModule(engine, { MatchRules(bannedWords = listOf(BANNED)) }, { 9uL })
        val net = FakeSessionNetwork()
        val sessions = SessionManager(config.session, clock, crypto)
        val session = sessions.create(Role.Player, "a0-0001")
        val hostTransport = net.host()
        hostTransport.open(session.sessionTag, ByteArray(0))
        val router = SessionRouter(config, hostTransport, HostInbox(clock), sessions, crypto, clock, backgroundScope)
        router.start()
        val gameHost = GameHost(config, module, clock)
        val host = gameHost.attachHost(router, sessions, backgroundScope) as SessionGameClient

        val nonce = crypto.randomBytes(16)
        val ticket = sessions.issueToken(nonce, Role.Player)!!
        val sc = SessionClient(config, net.client(), crypto, clock, backgroundScope)
        val guest = SessionGameClient(config, sc, clock, backgroundScope)
        val d = module.descriptor()
        val joined = sc.join(ticket, JoinRequest(nonce, Role.Player, "a2-0042", d.gameId, d.gameVersion))
        assertTrue("$joined", joined is JoinOutcome.Joined)

        // 손님 기기가 받은 모든 바이트(view·event) — 금지어·숨김 단어가 없어야 한다.
        val received = mutableListOf<ByteArray>()
        backgroundScope.launch { guest.views.collect { received += it.data } }
        backgroundScope.launch { guest.events.collect { received += it.data } }

        fun guestView() = NearbyWire.decodeView(guest.latestView!!.data)!!
        fun hostView() = NearbyWire.decodeView(host.latestView!!.data)!!

        assertEquals(1, guestView().you)
        assertEquals(0, hostView().you)
        clock.advanceBy(1_300) // 시작 연출
        assertEquals(WirePhase.Playing, guestView().phase)
        assertEquals(0, guestView().turnPlayer)

        // 손님이 호스트 차례에 낸다 — 손님 자리(1)로만 들어가고, 안내는 손님에게만.
        backgroundScope.launch { guest.sendAction(NearbyWire.encodeAction(NearbyAction.SubmitWord(guestView().turn, "차표"))) }
        clock.advanceBy(50)
        assertEquals("submit:1", engine.calls.last { it.startsWith("submit") })
        assertTrue(guestView().notice is WireNotice.NotYourTurn)
        assertNull(hostView().notice)

        // 호스트가 사전에 없는 말을 낸다 — 안내는 호스트에게만, 단어는 어디에도 없다.
        engine.rejects[SECRET] = RejectReason.NotInDictionary
        engine.leakHiddenWords = true
        backgroundScope.launch { host.sendAction(NearbyWire.encodeAction(NearbyAction.SubmitWord(hostView().turn, SECRET))) }
        clock.advanceBy(50)
        assertEquals(RejectReason.NotInDictionary, (hostView().notice as WireNotice.Rejected).reason)
        assertNull((hostView().notice as WireNotice.Rejected).word)
        assertFalse(guestView().notice is WireNotice.Rejected)

        backgroundScope.launch { host.sendAction(NearbyWire.encodeAction(NearbyAction.SubmitWord(hostView().turn, "차표"))) }
        clock.advanceBy(50)
        assertEquals(1, guestView().turnPlayer)
        assertNull(hostView().notice)

        // social(자유 글)은 보내지지 않는다.
        var social: SocialOutcome? = null
        backgroundScope.launch { social = guest.sendSocial("안녕".toByteArray()) }
        clock.advanceBy(50)
        assertNotEquals(SocialOutcome.Delivered, social)

        // 시간은 호스트가 잰다 — 손님 차례 시간이 흐른다.
        val before = guestView().timer!!.remainingMs
        clock.advanceBy(2_100)
        assertTrue(guestView().timer!!.remainingMs < before)

        // 손님이 떠난다 — 호스트 화면은 승자 없이 연결 끊김.
        backgroundScope.launch { sc.leave() }
        clock.advanceBy(100)
        val end = hostView().end!!
        assertEquals(EndReason.Disconnected, end.reason)
        assertNull(end.winner)
        assertEquals("forfeit:1", engine.calls.last())

        for (bytes in received) {
            val text = bytes.decodeToString()
            assertFalse(text.contains(SECRET))
            assertFalse(text.contains(BANNED))
        }
        assertTrue(received.isNotEmpty())
        gameHost.end(null)
        clock.advanceBy(100)
    }

    /** 키트 전용: 정원 3, 모두 들인다. 나머지는 그대로 넘긴다. */
    private class ThreeSeatKitAdapter(private val inner: GameModule) : GameModule by inner {
        override fun descriptor(): GameDescriptor = inner.descriptor().copy(maxPlayers = 3)

        override fun onJoinRequest(role: Role, displayName: String): JoinDecision = JoinDecision.Admit

        override fun onAction(ctx: GameHostContext, sender: Participant, action: ByteArray): ActionResult =
            inner.onAction(ctx, sender, action)

        override fun onLeave(ctx: GameHostContext, participant: Participant, reason: LeaveReason) =
            inner.onLeave(ctx, participant, reason)
    }

    private companion object {
        const val BANNED = "비밀금지어"
        const val SECRET = "없는말쿵쿵"
    }
}
