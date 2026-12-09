package app.wordchain.game

import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.update

// 친구 폰과 대결(BLE)의 화면 흐름(단위 B3 — ADR-0052·0054). 이 파일에는 BLE 라이브러리의 형이 없다.
//
//   권한 안내(어른과 함께) → 시스템 권한 창 → 블루투스 안내 → 부딪히기 → 확인 숫자 → 들어가는 중
//   → (방을 만든 쪽) 친구 기다리기(방 번호) → 대결
//   번호로 들어가기(ADR-0065): 부딪히기 → 번호 넣기 → 확인 숫자(방장이 "들어와요") → 대결 / 못 들어감 → 결과(이김·짐·그만하기·연결 끊김 = 승자 없음)
//
// - 어느 화면을 보일지는 [nearbyStageOf] 한 곳에서 정한다(순수 함수 — 시험 대상).
// - 권한은 이 기능에 들어온 뒤 안내 화면에서 아이가 누를 때만 묻는다. 거절해도 AI 대결은 된다.
// - 저장하는 것이 없다. 권한을 거절했다는 사실도 앱이 켜져 있는 동안만 기억한다.

/** 화면이 보일 단계 하나. */
sealed interface NearbyStage {
    /** 무선 상태를 아직 모른다. */
    data object Preparing : NearbyStage

    /** 권한을 묻기 전의 안내(어른과 함께). "허락하러 가기"를 눌러야 시스템 창이 뜬다. */
    data object PermissionIntro : NearbyStage

    /** 권한 창에서 거절했다 — 탓하지 않고 AI 대결을 권한다. */
    data object PermissionDeclined : NearbyStage

    /** 다시 물을 수 없게 거절됐다 — 어른에게 기기 설정을 부탁한다. */
    data object PermissionBlocked : NearbyStage

    data object BluetoothOff : NearbyStage

    /** 이 기기에서 지금은 할 수 없다(지원하지 않음·기기 설정이 막음). */
    data class RadioUnavailable(val radio: NearbyRadio) : NearbyStage

    /** 부딪히기를 기다린다. [again]이면 "다시 부딪혀 봐요". */
    data class WaitingForBump(val again: Boolean) : NearbyStage

    data object Searching : NearbyStage

    /** 확인 숫자. [peerName]은 동물 이름 또는 "친구"(받은 글을 그대로 쓰지 않는다 — 게이트웨이가 이미 걸렀다). */
    data class Confirm(val code: String, val peerName: String, val waitingForPeer: Boolean) : NearbyStage

    data object Joining : NearbyStage

    /**
     * 방을 만들고 친구를 기다린다. [roomCode]는 숫자 6자리(없으면 번호를 보이지 않는다),
     * [codeChanged]면 "번호가 바뀌었어요"를 띄운다(ADR-0065 §1).
     */
    data class WaitingForFriend(val roomCode: String? = null, val codeChanged: Boolean = false) : NearbyStage

    /** 친구 쪽: 방 번호를 넣는다. [restMs]가 있으면 쉬는 중(키패드 잠김). */
    data class EnteringCode(val restMs: Long? = null) : NearbyStage

    /** 친구 쪽: 방장의 답을 기다린다. [confirmCode]가 없으면 아직 찾는 중. */
    data class CodeWaiting(val confirmCode: String?) : NearbyStage

    data class CodeJoinFailed(val reason: CodeFailure) : NearbyStage

    /** 방장 쪽: 친구가 번호로 들어오려 한다 — 확인 숫자를 보고 "들어와요"/"아니에요"(ADR-0065 §3). */
    data class ApproveCodeJoin(val confirmCode: String, val peerName: String, val remainingMs: Long) : NearbyStage

    /** 방장 쪽: 친구 없이 5분이 지나 방을 닫았다. */
    data object RoomClosedIdle : NearbyStage

    data class Battle(val state: NearbyBattleState) : NearbyStage

    data class Result(val state: NearbyBattleState) : NearbyStage

    data class Failed(val reason: NearbyFailure) : NearbyStage
}

/** 권한에 대해 이 화면이 기억하는 것(앱이 켜져 있는 동안만 — 저장하지 않는다). */
data class NearbyPermission(
    /** 이번에 권한 창에서 거절했다. */
    val declined: Boolean = false,
    /** 다시 물을 수 없게 거절됐다(시스템이 창을 더 띄우지 않는다). */
    val permanentlyDenied: Boolean = false,
    /** 이번 실행에서 권한 창을 띄운 적이 있다. */
    val askedBefore: Boolean = false,
)

object NearbyPermissions {
    /**
     * 권한 창이 닫힌 뒤 "다시 물을 수 없게 거절됐는가"를 정한다.
     *
     * 시스템은 영구 거절을 직접 알려 주지 않는다. "설명이 필요한가"(shouldShowRequestPermissionRationale) 값을
     * 창 앞뒤로 재어 짐작한다:
     * - 뒤에 참이면 → 한 번 거절한 것(다시 물을 수 있다).
     * - 앞에 참이었는데 뒤에 거짓 → 이번에 영구 거절.
     * - 앞뒤 모두 거짓 → 처음 물었는데 창을 그냥 닫았거나, 이미 영구 거절이어서 창이 뜨지 않았다.
     *   구분할 수 없으므로 이번 실행에서 처음이면 "거절"로, 두 번째부터는 "영구 거절"로 본다(아무것도 저장하지 않는다).
     */
    fun isPermanent(granted: Boolean, rationaleBefore: Boolean, rationaleAfter: Boolean, askedBefore: Boolean): Boolean {
        if (granted || rationaleAfter) return false
        return rationaleBefore || askedBefore
    }
}

/**
 * 지금 보일 단계(순수 함수).
 *
 * 1. 끝난 대결이 있으면(세션이 끝났거나 대결 끝) 결과를 먼저 보인다 — 합류 단계가 바뀌어도 결과는 사라지지 않는다.
 *    대결이 시작되기 전에 끝난 세션(빈 방을 닫음 등)은 결과가 아니다.
 * 2. 세션 안이면 대결 상태대로: 상대가 없으면 친구 기다리기, 첫 화면 전이면 들어가는 중, 그 밖에는 대결.
 * 3. 그 밖에는 합류 단계대로. 모르는 값이 와도 [NearbyStage.Preparing]이다.
 */
fun nearbyStageOf(lobby: NearbyLobby, battle: NearbyBattleState?, permission: NearbyPermission): NearbyStage {
    if (battle != null) {
        val snap = battle.battle.snapshot
        val started = snap.log.isNotEmpty()
        val ended = snap.phase == Phase.Ended || snap.end != null
        if (started && (ended || battle.sessionOver)) return NearbyStage.Result(battle)
        if (lobby is NearbyLobby.InSession && !battle.sessionOver) {
            // 상대가 없으면 방을 만들고 기다리는 중(번호 합류 요청이 있으면 그 승인), 상대가 있는데 대결 전이면 첫 화면을 받는 중.
            return when {
                started -> NearbyStage.Battle(battle)
                !battle.opponentPresent -> lobby.codeJoin
                    ?.let { NearbyStage.ApproveCodeJoin(it.confirmCode, it.peerName, it.remainingMs) }
                    ?: NearbyStage.WaitingForFriend(NearbyRoomCode.normalize(lobby.roomCode), lobby.codeChanged)
                else -> NearbyStage.Joining
            }
        }
    }
    return when (lobby) {
        NearbyLobby.Preparing -> NearbyStage.Preparing
        is NearbyLobby.RadioProblem -> when (lobby.radio) {
            NearbyRadio.PermissionNeeded ->
                if (permission.permanentlyDenied) {
                    NearbyStage.PermissionBlocked
                } else if (permission.declined) {
                    NearbyStage.PermissionDeclined
                } else {
                    NearbyStage.PermissionIntro
                }
            NearbyRadio.PermissionDeniedForever -> NearbyStage.PermissionBlocked
            NearbyRadio.BluetoothOff -> NearbyStage.BluetoothOff
            NearbyRadio.BackgroundRestricted, NearbyRadio.Unsupported -> NearbyStage.RadioUnavailable(lobby.radio)
            NearbyRadio.Ready -> NearbyStage.Preparing
        }
        NearbyLobby.WaitingForBump -> NearbyStage.WaitingForBump(again = false)
        NearbyLobby.TryBumpAgain -> NearbyStage.WaitingForBump(again = true)
        NearbyLobby.Searching -> NearbyStage.Searching
        is NearbyLobby.Confirm -> NearbyStage.Confirm(lobby.code, lobby.peerName, lobby.waitingForPeer)
        NearbyLobby.Joining -> NearbyStage.Joining
        // 세션 안인데 대결 상태가 아직 없다(첫 화면을 받는 중) — 들어가는 중으로 보인다.
        is NearbyLobby.InSession -> NearbyStage.Joining
        is NearbyLobby.Failed -> NearbyStage.Failed(lobby.reason)
        is NearbyLobby.EnteringCode -> NearbyStage.EnteringCode(lobby.restMs)
        is NearbyLobby.CodeWaiting -> NearbyStage.CodeWaiting(lobby.confirmCode)
        is NearbyLobby.CodeJoinFailed -> NearbyStage.CodeJoinFailed(lobby.reason)
        NearbyLobby.RoomClosedIdle -> NearbyStage.RoomClosedIdle
    }
}

/**
 * 친구 폰과 대결 하나(이 화면에 들어와서 나갈 때까지). 게이트웨이를 들고 권한 흐름을 기억한다.
 * 화면 스레드에서만 부른다. 다 쓰면 [close] — 세션에서 나가고 광고·검색을 멈춘다.
 */
class NearbyFlow(val gateway: NearbyMatchGateway) : AutoCloseable {
    private val _permission = MutableStateFlow(NearbyPermission())
    val permission: StateFlow<NearbyPermission> = _permission.asStateFlow()

    private var closed = false

    /** 시스템 권한 창에 넘길 이름들. */
    val permissionsToRequest: List<String> get() = gateway.requiredPermissions

    val stage: NearbyStage get() = nearbyStageOf(gateway.lobby.value, gateway.battle.value, _permission.value)

    /** 권한 창을 띄우기 직전. */
    fun onPermissionRequested() {
        _permission.update { it.copy(declined = false) }
    }

    /** 권한 창이 닫혔다. [rationaleBefore]·[rationaleAfter]는 화면이 창 앞뒤로 잰 값([NearbyPermissions.isPermanent]). */
    fun onPermissionResult(granted: Boolean, rationaleBefore: Boolean, rationaleAfter: Boolean) {
        if (closed) return
        val before = _permission.value
        val permanent = NearbyPermissions.isPermanent(granted, rationaleBefore, rationaleAfter, before.askedBefore)
        _permission.value = NearbyPermission(
            declined = !granted && !permanent,
            permanentlyDenied = permanent,
            askedBefore = true,
        )
        gateway.refreshRadio(permanentlyDenied = permanent)
    }

    /** "다시 허락하러 가기"(거절 화면에서) — 안내 화면으로 돌아간다. */
    fun backToPermissionIntro() {
        _permission.update { it.copy(declined = false) }
    }

    /** 앱이 돌아왔다(기기 설정에서 권한·블루투스를 켜고 왔을 수 있다). */
    fun onResume() {
        if (!closed) gateway.refreshRadio(permanentlyDenied = _permission.value.permanentlyDenied)
    }

    /** 화면 시계(약 100ms마다). */
    fun onFrame() {
        if (!closed) gateway.onFrame()
    }

    /** 방을 만들고 기다리다 그만둔다 — 합류 처음으로 돌아간다. */
    fun leaveRoom() {
        if (!closed) gateway.leave()
    }

    override fun close() {
        if (closed) return
        closed = true
        if (gateway.lobby.value is NearbyLobby.InSession) gateway.leave()
        gateway.close()
    }

    companion object {
        /** 화면 시계 주기(ms). */
        const val FRAME_MS = 100L
    }
}
