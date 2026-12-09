package app.wordchain.nearby

import app.wordchain.game.MatchRules
import app.wordchain.game.NearbyName
import dev.proximity.core.api.Role
import dev.proximity.core.config.ProximityConfig
import dev.proximity.core.interfaces.AccelSample
import dev.proximity.core.interfaces.BumpSensor
import dev.proximity.core.interfaces.HostRef
import dev.proximity.core.router.HostInbox
import dev.proximity.core.router.SessionClient
import dev.proximity.core.router.SessionRouter
import dev.proximity.core.session.JoinOutcome
import dev.proximity.core.session.JoinRequest
import dev.proximity.core.session.SessionManager
import dev.proximity.core.session.TokenResult
import dev.proximity.crypto.BouncyCastleCryptoBox
import dev.proximity.testing.FakeSessionNetwork
import java.io.File
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.CoroutineStart
import kotlinx.coroutines.ExperimentalCoroutinesApi
import kotlinx.coroutines.async
import kotlinx.coroutines.flow.MutableSharedFlow
import kotlinx.coroutines.flow.toList
import kotlinx.coroutines.launch
import kotlinx.coroutines.test.TestScope
import kotlinx.coroutines.test.UnconfinedTestDispatcher
import kotlinx.coroutines.test.runTest
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNotEquals
import org.junit.Assert.assertNotNull
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Test
import dev.proximity.testing.FakeClock as NetClock

/**
 * 방 번호 합류(ADR-0065)를 라이브러리의 실제 호스트·클라이언트 코드(가짜 망)에 대고 본다.
 * 방장 쪽 판단은 앱의 [CodeJoinCoordinator]가 한다 — ProximityNearbyGateway가 하는 배선과 같다.
 */
@OptIn(ExperimentalCoroutinesApi::class)
class NearbyCodeJoinProximityTest {
    private val config = ProximityConfig.fromYaml(File("src/main/assets/proximity-default.yaml").readText())
    private val crypto = BouncyCastleCryptoBox()

    private inner class Host(val scope: CoroutineScope) {
        val clock = NetClock(1_000)
        val net = FakeSessionNetwork()
        val module = WordChainGameModule(ToyEngine(), { MatchRules() }, { 1uL })
        val sessions = SessionManager(config.session, clock, crypto).also {
            val d = module.descriptor()
            it.gameId = d.gameId
            it.gameMaxPlayers = d.maxPlayers
        }
        val session = sessions.create(Role.Player, "a0-0001")
        val transport = net.host()
        val router = SessionRouter(config, transport, HostInbox(clock), sessions, crypto, clock, scope)
        val coordinator = CodeJoinCoordinator { clock.now() }
        val pending = mutableListOf<PendingCodeJoin>()

        /** 게이트웨이처럼: 화면 값이 바뀔 때마다 판단하고, 거절할 것은 곧바로 거절한다. */
        fun decide() = coordinator.onHostSession(
            sessions.sessionCode(),
            pending.toList(),
            friendPresent = router.participants().count { it.role == Role.Player } >= 2,
        ).also { d -> d.reject.forEach { router.answerCodeJoin(it, false) } }

        suspend fun start() {
            router.onCodeJoinRequest = { pending += PendingCodeJoin(it.id, it.displayName, it.sas) }
            router.onCodeJoinClosed = { id -> pending.removeAll { it.id == id } }
            transport.open(session.sessionTag, router.sessionInfo())
            router.start()
            router.attachLoopback(sessions.participants().first()) { _, _ -> }
        }

        fun client() = SessionClient(config, net.client(), crypto, clock, scope)

        fun request(name: String = "a2-0042", role: Role = Role.Player): JoinRequest {
            val d = module.descriptor()
            return JoinRequest(crypto.randomBytes(16), role, name, d.gameId, d.gameVersion)
        }
    }

    private fun TestScope.host() = Host(CoroutineScope(backgroundScope.coroutineContext + UnconfinedTestDispatcher(testScheduler)))

    @Test
    fun `맞는 번호 - 방장에 확인 숫자가 뜨고 들어와요를 눌러야 들어온다`() = runTest {
        val h = host().apply { start() }
        val code = h.sessions.sessionCode()!!
        var guestSas: String? = null
        val outcome = async(start = CoroutineStart.UNDISPATCHED) {
            h.client().joinWithCode(HostRef(h.session.sessionTag), code, h.request()) { guestSas = it }
        }
        val d = h.decide()
        val ask = d.lobby.codeJoin!!
        assertEquals(guestSas, ask.confirmCode)
        assertEquals(NearbyName.displayForReceived("a2-0042"), ask.peerName)
        assertEquals(1, h.router.participants().size) // 승인 전에는 참가자가 아니다
        h.router.answerCodeJoin(h.coordinator.answer()!!, true)
        assertTrue(outcome.await() is JoinOutcome.Joined)
        assertEquals(2, h.router.participants().size)
        // 친구가 들어온 뒤의 요청은 곧바로 거절(방이 찼다).
        val late = async(start = CoroutineStart.UNDISPATCHED) {
            h.client().joinWithCode(HostRef(h.session.sessionTag), code, h.request("a3-0003")) {}
        }
        h.decide()
        assertTrue(late.await() is JoinOutcome.Refused)
    }

    @Test
    fun `아니에요·20초 지남 - 들어오지 않는다`() = runTest {
        val h = host().apply { start() }
        val code = h.sessions.sessionCode()!!
        val declined = async(start = CoroutineStart.UNDISPATCHED) {
            h.client().joinWithCode(HostRef(h.session.sessionTag), code, h.request()) {}
        }
        h.decide()
        h.router.answerCodeJoin(h.coordinator.answer()!!, false)
        assertEquals(JoinOutcome.Refused(TokenResult.CODE_DENIED), declined.await())

        val ignored = async(start = CoroutineStart.UNDISPATCHED) {
            h.client().joinWithCode(HostRef(h.session.sessionTag), code, h.request()) {}
        }
        assertNotNull(h.decide().lobby.codeJoin)
        h.clock.advanceBy(config.timeouts.confirmingMs)
        h.decide()
        assertEquals(JoinOutcome.Refused(TokenResult.CODE_DENIED), ignored.await())
        assertNull(h.decide().lobby.codeJoin)
        assertEquals(1, h.router.participants().size)
    }

    @Test
    fun `요청 둘 - 먼저 온 하나만 보이고 나머지는 거절`() = runTest {
        val h = host().apply { start() }
        val code = h.sessions.sessionCode()!!
        val first = async(start = CoroutineStart.UNDISPATCHED) {
            h.client().joinWithCode(HostRef(h.session.sessionTag), code, h.request("a2-0042")) {}
        }
        val second = async(start = CoroutineStart.UNDISPATCHED) {
            h.client().joinWithCode(HostRef(h.session.sessionTag), code, h.request("a3-0003")) {}
        }
        val d = h.decide()
        assertEquals(NearbyName.displayForReceived("a2-0042"), d.lobby.codeJoin!!.peerName)
        assertEquals(1, d.reject.size)
        assertEquals(JoinOutcome.Refused(TokenResult.CODE_DENIED), second.await())
        h.router.answerCodeJoin(h.coordinator.answer()!!, true)
        assertTrue(first.await() is JoinOutcome.Joined)
    }

    @Test
    fun `틀린 번호 - 방장에게 묻지 않고, 쌓이면 번호가 바뀌어 알린다`() = runTest {
        val h = host().apply { start() }
        val code = h.sessions.sessionCode()!!
        assertFalse(h.decide().lobby.codeChanged)
        val wrong = if (code == "000000") "111111" else "000000"
        repeat(config.security.maxAuthFailures) {
            val o = h.client().joinWithCode(HostRef(h.session.sessionTag), wrong, h.request()) {}
            assertEquals(JoinOutcome.Refused(TokenResult.BAD_CODE), o)
            assertNull(h.decide().lobby.codeJoin)
        }
        assertTrue(h.pending.isEmpty())
        val d = h.decide()
        assertNotEquals(code, d.lobby.roomCode)
        assertTrue(d.lobby.codeChanged)
    }

    @Test
    fun `관전 역할로 들어오려 하면 승인해도 들어오지 않는다`() = runTest {
        val h = host().apply { start() }
        val code = h.sessions.sessionCode()!!
        val o = async(start = CoroutineStart.UNDISPATCHED) {
            h.client().joinWithCode(HostRef(h.session.sessionTag), code, h.request(role = Role.Spectator)) {}
        }
        h.decide()
        h.coordinator.answer()?.let { h.router.answerCodeJoin(it, true) }
        assertTrue(o.await() is JoinOutcome.Refused)
        assertEquals(1, h.router.participants().size)
    }

    @Test
    fun `번호 화면 동안 부딪힘 표본을 버린다`() = runTest(UnconfinedTestDispatcher()) {
        val source = MutableSharedFlow<AccelSample>()
        var started = 0
        val inner = object : BumpSensor {
            override val samples = source

            override fun start() {
                started++
            }

            override fun stop() = Unit
        }
        var blocked = false
        val gated = GatedBumpSensor(inner) { blocked }
        val got = mutableListOf<AccelSample>()
        val job = launch { gated.samples.toList(got) }
        gated.start()
        assertEquals(1, started)
        source.emit(AccelSample(1, 0f, 0f, 9.8f))
        blocked = true
        source.emit(AccelSample(2, 30f, 0f, 9.8f))
        blocked = false
        source.emit(AccelSample(3, 0f, 0f, 9.8f))
        job.cancel()
        assertEquals(listOf(1L, 3L), got.map { it.timestampMs })
    }
}
