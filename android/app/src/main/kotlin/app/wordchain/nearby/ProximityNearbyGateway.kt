package app.wordchain.nearby

import android.content.Context
import android.content.Intent
import android.os.SystemClock
import androidx.annotation.RequiresApi
import app.wordchain.game.GameEngine
import app.wordchain.game.MatchRules
import app.wordchain.game.MonotonicClock
import app.wordchain.game.NearbyBattleState
import app.wordchain.game.NearbyFailure
import app.wordchain.game.NearbyLobby
import app.wordchain.game.NearbyMatchGateway
import app.wordchain.game.NearbyName
import app.wordchain.game.NearbyRadio
import app.wordchain.game.PlayerName
import dev.proximity.core.api.ClientState
import dev.proximity.core.api.GameClient
import dev.proximity.core.api.Role
import dev.proximity.core.config.ProximityConfig
import dev.proximity.core.node.NodePlatform
import dev.proximity.core.node.ProximityNode
import dev.proximity.core.state.FailureReason
import dev.proximity.core.ux.RadioStatus
import dev.proximity.core.ux.Screen
import dev.proximity.core.ux.UiState
import dev.proximity.crypto.BouncyCastleCryptoBox
import dev.proximity.platform.AndroidBumpSensor
import dev.proximity.platform.AndroidClock
import dev.proximity.platform.AndroidRadio
import dev.proximity.platform.RadioCheck
import dev.proximity.platform.RadioState
import java.security.SecureRandom
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.Job
import kotlinx.coroutines.SupervisorJob
import kotlinx.coroutines.cancel
import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.isActive
import kotlinx.coroutines.launch

/**
 * 가까운 친구와 대결을 연다. [app.wordchain.game.NearbyAvailability.isSupported]가 참일 때만 부른다 —
 * API 31 미만에서는 이 파일의 클래스를 불러오지 않는다(ADR-0053).
 *
 * @param engine 이 기기의 엔진. 이 기기가 호스트가 되면 이 엔진으로만 판정한다(ADR-0052 §2).
 * @param rules 호스트가 될 때 쓸 규칙(대결을 시작할 때마다 읽는다). 금지어는 엔진으로만 간다 — 상대 기기에 보내지 않는다.
 * @param name 이 기기의 이름. 상대에게는 동물 번호와 숫자만 보낸다(고친 이름은 보내지 않는다 — ADR-0056).
 */
@RequiresApi(NEARBY_MIN_SDK)
fun openNearbyGateway(context: Context, engine: GameEngine, rules: () -> MatchRules, name: PlayerName): NearbyMatchGateway =
    ProximityNearbyGateway(context, engine, rules, name)

private const val NEARBY_MIN_SDK = 31

/**
 * BLE Proximity 라이브러리 배선. 라이브러리의 형은 이 패키지 밖으로 나가지 않는다.
 * 모든 호출은 화면(메인) 스레드에서 한다 — 라이브러리의 ProximityNode도 한 스레드 규칙이다.
 */
@RequiresApi(NEARBY_MIN_SDK)
internal class ProximityNearbyGateway(
    context: Context,
    engine: GameEngine,
    rules: () -> MatchRules,
    private val name: PlayerName,
) : NearbyMatchGateway {
    private val appContext = context.applicationContext
    private val scope = CoroutineScope(SupervisorJob() + Dispatchers.Main.immediate)
    private val random = SecureRandom()
    private val monotonic = MonotonicClock { SystemClock.elapsedRealtimeNanos() }

    /** 방 번호 합류의 판단(라이브러리 형 없음). 번호·확인 숫자는 여기 메모리에만 — 기록·저장하지 않는다. */
    private val codes = CodeJoinCoordinator { SystemClock.elapsedRealtime() }

    private val config = ProximityConfig.fromYaml(appContext.assets.open(CONFIG_ASSET).bufferedReader().use { it.readText() })
    private val clock = AndroidClock()
    private val radio = AndroidRadio(appContext, clock, scope, config.matching.attemptTimeoutMs)
    private val module = WordChainGameModule(engine, rules) { random.nextLong().toULong() }
    private val node = ProximityNode(
        config = config,
        platform = NodePlatform(
            ble = radio.ble,
            rendezvous = radio.rendezvous,
            sessionHost = radio.sessionHost,
            newSessionClient = radio::newSessionClient,
            // 번호 화면에 있는 동안 부딪힘을 버린다(ADR-0065 §2).
            bumpSensor = GatedBumpSensor(AndroidBumpSensor(appContext, config.bump.samplePeriodUs)) { codes.entryOpen },
        ),
        crypto = BouncyCastleCryptoBox(),
        clock = clock,
        scope = scope,
        game = module,
    )

    private val _lobby = MutableStateFlow<NearbyLobby>(NearbyLobby.Preparing)
    override val lobby: StateFlow<NearbyLobby> = _lobby.asStateFlow()

    private val _battle = MutableStateFlow<NearbyBattleState?>(null)
    override val battle: StateFlow<NearbyBattleState?> = _battle.asStateFlow()

    override val requiredPermissions: List<String> = RadioCheck.permissions

    private var client: NearbyClientCore? = null
    private val clientJobs = mutableListOf<Job>()
    private var bumpAgain = false
    private var permanentlyDenied = false
    private var isHost = false
    private var closed = false

    /** 마지막으로 받은 라이브러리 화면(쉬는 시간·확인 숫자 안정·승인 시간을 주기적으로 다시 계산하려고). */
    private var lastUi: UiState? = null

    /** 방장 세션 안에 있었다(나오면 번호 상태를 지운다). */
    private var hostedRoom = false

    /** 친구 없이 5분이 지나 앱이 방을 닫았다 — 처음 화면 대신 "방을 닫았어요". */
    private var closedIdle = false

    init {
        node.setDisplayName(name.toNearby().encode())
        scope.launch { node.ui.collect(::render) }
        scope.launch { node.gameClient.collect(::attach) }
        scope.launch { RadioCheck.observe(appContext).collect { node.setRadio(statusOf(it)) } }
        scope.launch {
            // 확인 화면의 남은 시간을 줄여 보인다(라이브러리 안내대로 주기적으로 refresh).
            while (isActive) {
                delay(REFRESH_MS)
                node.refresh()
                // 같은 화면 값이면 흐름이 다시 알려 주지 않으므로, 시간에 매인 값(쉬기·확인 숫자·승인 시간·5분)을 여기서 다시 본다.
                lastUi?.let(::render)
            }
        }
    }

    // ───────────────────────── 합류 ─────────────────────────

    override fun refreshRadio(permanentlyDenied: Boolean) {
        if (closed) return
        this.permanentlyDenied = permanentlyDenied
        node.setRadio(statusOf(RadioCheck.current(appContext)))
    }

    override fun enableBluetoothIntent(): Intent? = runCatching { RadioCheck.enableBluetoothIntent() }.getOrNull()

    override fun createRoom() {
        if (closed) return
        closedIdle = false
        codes.closeEntry()
        node.createRoom()
    }

    override fun accept() {
        if (!closed) node.accept()
    }

    override fun decline() {
        if (!closed) node.decline()
    }

    override fun cancel() {
        if (closed) return
        codes.cancelAttempt()
        node.cancel()
    }

    override fun retry() {
        if (closed) return
        bumpAgain = false
        node.retry()
    }

    // ───────────────────────── 방 번호 (ADR-0065) ─────────────────────────

    override fun openCodeEntry() {
        if (closed) return
        closedIdle = false
        codes.openEntry()
        lastUi?.let(::render)
    }

    override fun closeCodeEntry() {
        if (closed) return
        if (codes.attempting) {
            codes.cancelAttempt()
            node.cancel()
            node.retry()
        }
        codes.closeEntry()
        lastUi?.let(::render)
    }

    override fun joinWithCode(code: String) {
        if (closed) return
        val c = codes.submit(code) ?: return
        node.joinWithCode(c)
    }

    override fun answerCodeJoin(accept: Boolean) {
        if (closed) return
        val id = codes.answer() ?: return
        node.answerCodeJoin(id, accept)
        lastUi?.let(::render)
    }

    private fun render(ui: UiState) {
        if (closed) return
        lastUi = ui
        val screen = ui.screen
        if (screen !is Screen.InSession && hostedRoom) {
            hostedRoom = false
            codes.onRoomGone()
        }
        // 라이브러리의 안내 글(ui.notice)은 그리지 않는다 — 종류 값만 보고 문구는 앱의 문구 표에서(ADR-0052 §5).
        val next: NearbyLobby = when (screen) {
            is Screen.NeedsName -> NearbyLobby.Preparing
            is Screen.RadioProblem -> NearbyLobby.RadioProblem(radioOf(screen.status))
            is Screen.Home -> codes.onIdle() ?: when {
                closedIdle -> NearbyLobby.RoomClosedIdle
                bumpAgain -> NearbyLobby.TryBumpAgain
                else -> NearbyLobby.WaitingForBump
            }
            Screen.Searching -> {
                bumpAgain = false
                closedIdle = false
                NearbyLobby.Searching
            }
            is Screen.ManualPick -> {
                // 후보 목록을 보이지 않는다(ADR-0052 §5): 이 시도를 그만두고 "다시 부딪혀 봐요".
                bumpAgain = true
                node.cancel()
                // cancel은 상태를 Idle로 돌리고 무선을 끈다 — 다시 부딪힘을 받으려면 광고를 되살려야 한다.
                node.retry()
                NearbyLobby.TryBumpAgain
            }
            is Screen.Confirm -> {
                bumpAgain = false
                closedIdle = false
                // 다른 확인 중에는 번호 합류 요청에 답하지 않는다 — 보이던 것이 있으면 거절(ADR-0065 §3).
                codes.onHostBusy()?.let { node.answerCodeJoin(it, false) }
                NearbyLobby.Confirm(
                    code = screen.sas,
                    peerName = NearbyName.displayForReceived(screen.peerName),
                    waitingForPeer = screen.waitingForPeer,
                    remainingMs = screen.remainingMs,
                )
            }
            is Screen.CodeWaiting -> if (codes.attempting) codes.onCodeWaiting(screen.sas) else NearbyLobby.Joining
            Screen.Joining -> NearbyLobby.Joining
            is Screen.InSession -> {
                isHost = screen.isHost
                if (screen.isHost) hostSession(screen) else guestSession()
            }
            is Screen.Failed ->
                codes.onIdle() ?: if (bumpAgain && screen.reason == FailureReason.Cancelled) {
                    NearbyLobby.TryBumpAgain
                } else {
                    NearbyLobby.Failed(failureOf(screen.reason))
                }
        }
        _lobby.value = next
    }

    /**
     * 방장 세션: 번호 합류 요청을 ADR-0065 §3대로 거른다(친구가 있으면 모두 거절, 아니면 먼저 온 하나만 보이고 나머지 거절,
     * 20초 지나면 거절). 친구 없이 5분이면 방을 닫는다.
     */
    private fun hostSession(screen: Screen.InSession): NearbyLobby {
        hostedRoom = true
        val panel = screen.host
        val friendPresent = screen.participants.count { it.role == Role.Player } >= 2
        val pending = panel?.pendingCodeJoins.orEmpty().map { PendingCodeJoin(it.id, it.displayName, it.sas) }
        val decision = codes.onHostSession(panel?.sessionCode, pending, friendPresent)
        decision.reject.forEach { node.answerCodeJoin(it, false) }
        if (decision.closeRoom && !closedIdle) {
            closedIdle = true
            node.leave()
        }
        return decision.lobby
    }

    /** 친구 쪽 세션. 이 화면에서 그만둔 번호 시도가 뒤늦게 승인돼 들어왔으면 곧바로 나간다(라이브러리는 그만둔 뒤에도 답을 기다린다). */
    private fun guestSession(): NearbyLobby {
        if (codes.entryOpen && !codes.attempting) {
            node.leave()
            return codes.onIdle() ?: NearbyLobby.Joining
        }
        codes.onJoined()
        return NearbyLobby.InSession()
    }

    private fun statusOf(state: RadioState): RadioStatus = when (state) {
        RadioState.Ready -> RadioStatus.Ready
        RadioState.BluetoothOff -> RadioStatus.BluetoothOff
        RadioState.Unsupported -> RadioStatus.Unsupported
        is RadioState.PermissionMissing ->
            if (permanentlyDenied) RadioStatus.PermissionDeniedForever else RadioStatus.PermissionNeeded
        // 광고·스캔 시작 오류: 라이브러리 견본과 같이 준비됨으로 두고 합류 단계의 실패로 보인다.
        is RadioState.Failed -> RadioStatus.Ready
    }

    // ───────────────────────── 대결 ─────────────────────────

    private fun attach(gc: GameClient?) {
        clientJobs.forEach { it.cancel() }
        clientJobs.clear()
        if (gc == null) {
            client?.let { if (!it.state.value.sessionOver) it.onSessionEnded() }
            return
        }
        val core = NearbyClientCore(monotonic, name.display) { bytes ->
            // 결과는 view로 본다. 보내지 못한 행동(끊김·속도 제한)은 버린다 — 다시 누르면 된다.
            scope.launch { gc.sendAction(bytes) }
        }
        client = core
        clientJobs += scope.launch { core.state.collect { _battle.value = it } }
        clientJobs += scope.launch { gc.views.collect { core.onView(it.data) } }
        clientJobs += scope.launch { gc.events.collect { core.onCue(it.data) } }
        clientJobs += scope.launch {
            gc.participants.collect { list ->
                // 합류하는 쪽은 WELCOME 전에 me()가 예외를 던진다 — 아직이면 상대를 정하지 않고 다음 명단을 기다린다.
                val me = runCatching { gc.me().id }.getOrNull()
                core.onParticipants(
                    if (me == null) null else list.firstOrNull { it.id != me && it.role == Role.Player }?.displayName,
                )
            }
        }
        clientJobs += scope.launch {
            gc.state.collect { s ->
                when (s) {
                    ClientState.Paused -> core.onPaused(true)
                    ClientState.Live, ClientState.Syncing -> core.onPaused(false)
                    is ClientState.Ended -> core.onSessionEnded()
                }
            }
        }
        // 라이브러리의 social(자유 메시지)은 받지 않는다 — gc.socials를 모으지 않는다(ADR-0052 §5).
    }

    override fun onInputChange(text: String) {
        client?.onInputChange(text)
    }

    override fun submit() {
        client?.submit()
    }

    override fun requestGiveUp() {
        client?.requestGiveUp()
    }

    override fun confirmGiveUp() {
        client?.confirmGiveUp()
    }

    override fun requestForfeit() {
        client?.requestForfeit()
    }

    override fun confirmForfeit() {
        client?.confirmForfeit()
    }

    override fun dismissDialog() {
        client?.dismissDialog()
    }

    override fun rematch() {
        client?.rematch()
    }

    override fun leave() {
        if (!closed) node.leave()
    }

    override fun onFrame() {
        client?.onFrame()
    }

    override fun close() {
        if (closed) return
        closed = true
        node.close()
        scope.cancel()
    }

    private companion object {
        const val CONFIG_ASSET = "proximity-default.yaml"
        const val REFRESH_MS = 500L

        fun radioOf(status: RadioStatus): NearbyRadio = when (status) {
            RadioStatus.Ready -> NearbyRadio.Ready
            RadioStatus.BluetoothOff -> NearbyRadio.BluetoothOff
            RadioStatus.PermissionNeeded -> NearbyRadio.PermissionNeeded
            RadioStatus.PermissionDeniedForever -> NearbyRadio.PermissionDeniedForever
            RadioStatus.BackgroundRestricted -> NearbyRadio.BackgroundRestricted
            RadioStatus.Unsupported -> NearbyRadio.Unsupported
        }

        fun failureOf(reason: FailureReason): NearbyFailure = when (reason) {
            FailureReason.NoCandidate, FailureReason.NoHostCapable, FailureReason.HostBidTie, FailureReason.NoSessionToWatch ->
                NearbyFailure.NoPeerFound
            FailureReason.GameMismatch -> NearbyFailure.VersionMismatch
            FailureReason.SessionFull, FailureReason.Rejected, FailureReason.SessionConflict -> NearbyFailure.Refused
            FailureReason.Timeout -> NearbyFailure.TimedOut
            FailureReason.Cancelled -> NearbyFailure.Cancelled
            FailureReason.Internal -> NearbyFailure.Other
        }
    }
}

