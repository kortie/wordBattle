package app.wordchain.game

import android.content.Intent
import kotlinx.coroutines.flow.StateFlow

// 가까운 친구와 대결(BLE)의 들머리(ADR-0053 §4). `game/`·`ui/`는 이 파일의 형만 안다 — BLE 라이브러리의 형이 없다.
// 구현은 `nearby/`에 있고, NearbyAvailability.isSupported가 참일 때만 만든다(API 31 미만에서는 만들지도 부르지도 않는다).
//
// 화면(B3)이 그릴 것은 두 가지다.
//  - [NearbyMatchGateway.lobby]: 합류 단계(무선 확인 → 부딪히기 → 확인 코드 → 들어가는 중).
//  - [NearbyMatchGateway.battle]: 대결 화면 상태. 안의 [BattleState]는 AI 대결과 같은 형이라 BattleScreen을 그대로 쓴다.
// 라이브러리가 주는 안내 글(UiState.notice·UxCopy)은 여기 싣지 않는다 — 종류 값만 싣고 문구는 앱의 문구 표에서 고른다(ADR-0052 §5).

/** 블루투스·권한 상태(라이브러리 값을 옮긴 것). */
enum class NearbyRadio { Ready, BluetoothOff, PermissionNeeded, PermissionDeniedForever, BackgroundRestricted, Unsupported }

/** 합류가 안 된 까닭(라이브러리의 사유를 화면용으로 줄인 것). */
enum class NearbyFailure {
    /** 가까운 기기를 찾지 못했다 — "다시 부딪혀 봐요". */
    NoPeerFound,

    /** 상대가 거절했거나 자리가 없다. */
    Refused,

    /** 두 기기의 앱 버전(메시지 형식)이 맞지 않는다. */
    VersionMismatch,

    /** 시간 안에 수락하지 않았다. */
    TimedOut,

    /** 이 기기에서 그만뒀다. */
    Cancelled,

    Other,
}

/** 합류 단계의 화면 상태. */
sealed interface NearbyLobby {
    /** 아직 무선 상태를 모른다. */
    data object Preparing : NearbyLobby

    /** 블루투스가 꺼졌거나 권한이 없거나 지원하지 않는 기기. */
    data class RadioProblem(val radio: NearbyRadio) : NearbyLobby

    /** 부딪히기를 기다린다. */
    data object WaitingForBump : NearbyLobby

    /** 부딪힌 뒤 상대를 찾는 중. */
    data object Searching : NearbyLobby

    /**
     * 자동으로 상대를 고르지 못했다. 후보 목록을 보이지 않고(ADR-0052 §5) "다시 부딪혀 봐요"로 돌아간다.
     * 앞의 시도는 이미 취소했다.
     */
    data object TryBumpAgain : NearbyLobby

    /**
     * 확인 화면: 두 기기에 같은 [code](2자리)가 보인다. [peerName]은 받은 이름 글을 그대로 쓰지 않고
     * 동물 번호로 찾은 이름이거나 "친구"다(ADR-0056 §3).
     */
    data class Confirm(val code: String, val peerName: String, val waitingForPeer: Boolean, val remainingMs: Long) : NearbyLobby

    /** 수락 뒤 세션에 들어가는 중. */
    data object Joining : NearbyLobby

    /**
     * 세션 안 — [NearbyMatchGateway.battle]을 그린다.
     * 방장이면 [roomCode](숫자 6자리 — 친구를 기다리는 화면에만 보인다), 번호가 바뀌었는지([codeChanged]),
     * 지금 답할 번호 합류 요청([codeJoin], 한 번에 하나)을 싣는다(ADR-0065 §1·§3). 친구 쪽은 모두 비어 있다.
     */
    data class InSession(
        val roomCode: String? = null,
        val codeChanged: Boolean = false,
        val codeJoin: CodeJoinAsk? = null,
    ) : NearbyLobby

    /** 친구 쪽: 방 번호를 넣는 중. [restMs]가 있으면 쉬는 중(키패드 잠김 — 연속 3번 못 들어감, ADR-0065 §2). */
    data class EnteringCode(val restMs: Long? = null) : NearbyLobby

    /** 친구 쪽: 번호를 보내고 방장의 답을 기다린다. [confirmCode]는 0.5초 이상 같을 때만 있다(없으면 찾는 중). */
    data class CodeWaiting(val confirmCode: String?) : NearbyLobby

    /** 친구 쪽: 번호로 들어가지 못했다. */
    data class CodeJoinFailed(val reason: CodeFailure) : NearbyLobby

    /** 방장 쪽: 친구 없이 5분이 지나 앱이 방을 닫았다(ADR-0065 §1). */
    data object RoomClosedIdle : NearbyLobby

    data class Failed(val reason: NearbyFailure) : NearbyLobby
}

/**
 * BLE 대결의 화면 상태.
 *
 * @property battle 대결 화면 상태(AI 대결과 같은 형). 판정·점수·차례는 모두 호스트 엔진의 값이다.
 * @property reconnecting 호스트와의 연결이 잠깐 끊겼다 — "다시 연결하고 있어요". 그동안 입력을 보내지 않는다.
 * @property rematch 자리별 "한 번 더" 준비 여부.
 * @property opponentPresent 상대가 아직 세션에 있다(없으면 "한 번 더"를 할 수 없다).
 * @property sessionOver 세션이 끝났다(나가기·끊김). 결과 화면 뒤에는 처음으로 돌아간다.
 */
data class NearbyBattleState(
    val battle: BattleState,
    val reconnecting: Boolean = false,
    val rematch: List<Boolean> = listOf(false, false),
    val opponentPresent: Boolean = false,
    val sessionOver: Boolean = false,
)

/**
 * BLE 대결 하나(화면 하나가 열려 있는 동안). 모든 호출은 화면 스레드에서 한다.
 * 다 쓰면 [close] — 광고·검색을 멈추고 세션을 닫는다(ADR-0054 §3 "대결이 끝나면").
 */
interface NearbyMatchGateway : AutoCloseable {
    val lobby: StateFlow<NearbyLobby>

    /** 세션에 들어가면 값이 생긴다. */
    val battle: StateFlow<NearbyBattleState?>

    /** 실행 중에 물어야 하는 권한(시스템 창에 넘길 이름). */
    val requiredPermissions: List<String>

    /** 앱이 돌아왔거나 권한 창이 닫혔다 — 무선 상태를 다시 본다. [permanentlyDenied]: 다시 물을 수 없게 거절됐다. */
    fun refreshRadio(permanentlyDenied: Boolean = false)

    /** 시스템의 "블루투스 켜기" 창을 띄울 인텐트(블루투스가 꺼졌을 때, 안내 화면 뒤에). 만들 수 없으면 null. */
    fun enableBluetoothIntent(): Intent?

    /** "방 만들기" — 이 기기가 호스트가 된다(엔진이 있을 때만). */
    fun createRoom()

    fun accept()

    fun decline()

    fun cancel()

    fun retry()

    // ───────── 방 번호로 들어가기 (ADR-0065) ─────────

    /** 번호 화면에 들어간다 — 그동안 부딪힘을 무시한다. */
    fun openCodeEntry()

    /** 번호 화면에서 나간다(부딪히기로) — 부딪힘을 다시 받는다. */
    fun closeCodeEntry()

    /** 친구 쪽: 숫자 6자리로 들어가기. 형식이 틀리거나 쉬는 중이면 아무것도 하지 않는다. */
    fun joinWithCode(code: String)

    /** 방장 쪽: 지금 보이는 번호 합류 요청 하나에 답한다("들어와요" / "아니에요"). */
    fun answerCodeJoin(accept: Boolean)

    // ───────── 대결 (BattleSession과 같은 이름) ─────────

    fun onInputChange(text: String)

    fun submit()

    fun requestGiveUp()

    fun confirmGiveUp()

    fun requestForfeit()

    fun confirmForfeit()

    fun dismissDialog()

    /** 결과 화면의 "한 번 더!". 두 사람이 모두 누르면 호스트가 새 대결을 시작한다. */
    fun rematch()

    /** 세션에서 나간다(호스트면 세션을 끝낸다). */
    fun leave()

    /** 화면 시계(100ms쯤마다). 남은 시간 표시를 줄인다 — 표시용 보간일 뿐 판정이 아니다(ADR-0052 §3). */
    fun onFrame()
}
