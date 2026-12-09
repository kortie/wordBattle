package app.wordchain.nearby

import app.wordchain.game.CodeEntryLimiter
import app.wordchain.game.CodeFailure
import app.wordchain.game.CodeJoinAsk
import app.wordchain.game.IdleRoomTimer
import app.wordchain.game.NearbyCodeLimits
import app.wordchain.game.NearbyLobby
import app.wordchain.game.NearbyName
import app.wordchain.game.NearbyRoomCode
import app.wordchain.game.StableValue

/** 방장 화면에 올라온 번호 합류 요청(라이브러리의 CodeJoinRequest를 옮긴 것 — 라이브러리 형 없음). */
internal data class PendingCodeJoin(val id: Int, val displayName: String, val confirmCode: String?)

/**
 * 방장 쪽 판단 한 번의 결과.
 * @property reject 곧바로 거절할 요청 id(라이브러리 answerCodeJoin(id, false)).
 * @property lobby 화면에 보일 세션 상태(방 번호·바뀜·보일 요청 하나).
 * @property closeRoom 친구 없이 5분 — 방을 닫는다.
 */
internal data class HostCodeDecision(val reject: List<Int>, val lobby: NearbyLobby.InSession, val closeRoom: Boolean)

/**
 * "방 번호로 들어가기"(ADR-0065)의 판단을 한곳에 모은다. 라이브러리 형이 없어 JVM 시험으로 본다.
 * [ProximityNearbyGateway]가 라이브러리 화면 값을 옮겨 넣고, 돌려받은 값대로 라이브러리를 부른다.
 * 번호·확인 숫자는 이 객체의 메모리에만 있다 — 기록·저장하지 않는다.
 *
 * @param now 단조 시계(ms).
 */
internal class CodeJoinCoordinator(private val now: () -> Long) {

    // ───────────────────────── 친구(번호를 넣는 쪽) ─────────────────────────

    /** 번호 화면(넣기·기다리기·못 들어감)에 있다 — 이동안 부딪힘을 버린다. */
    var entryOpen: Boolean = false
        private set

    /** 번호를 보냈고 라이브러리가 시도 중이다. */
    var attempting: Boolean = false
        private set

    private var failed: CodeFailure? = null
    private val limiter = CodeEntryLimiter()
    private val stableCode = StableValue<String>()

    fun openEntry() {
        entryOpen = true
        failed = null
    }

    /** "부딪히기로 하기". 시도 횟수는 이 기능(친구 폰과 대결)을 나갈 때까지 남긴다 — 들락날락으로 쉬기를 건너뛰지 않게. */
    fun closeEntry() {
        entryOpen = false
        attempting = false
        failed = null
        stableCode.reset()
    }

    /** 보낼 번호(숫자 6자리)를 돌려준다. 번호 화면이 아니거나·시도 중이거나·쉬는 중이거나·형식이 틀리면 null. */
    fun submit(code: String): String? {
        if (!entryOpen || attempting || failed != null) return null
        if (limiter.restRemainingMs(now()) != null) return null
        val c = NearbyRoomCode.normalize(code) ?: return null
        attempting = true
        stableCode.reset()
        return c
    }

    /** 이 기기에서 "그만두기" — 실패로 세지 않는다. */
    fun cancelAttempt() {
        attempting = false
        stableCode.reset()
    }

    /** 라이브러리가 코드 합류를 기다리는 중(확인 숫자가 생겼을 수 있다). */
    fun onCodeWaiting(confirmCode: String?): NearbyLobby.CodeWaiting {
        val shown = stableCode.update(confirmCode?.takeIf { it.isNotBlank() }, now())
        return NearbyLobby.CodeWaiting(shown)
    }

    /**
     * 라이브러리가 처음 화면(또는 실패 화면)으로 돌아왔다. 시도 중이었으면 못 들어간 것이다.
     * 번호 화면이 아니면 null(부딪히기 흐름이 그린다).
     */
    fun onIdle(): NearbyLobby? {
        if (attempting) {
            attempting = false
            stableCode.reset()
            failed = CodeFailure.NotFound
            limiter.onFailure(now())
        }
        if (!entryOpen) return null
        failed?.let { return NearbyLobby.CodeJoinFailed(it) }
        return NearbyLobby.EnteringCode(limiter.restRemainingMs(now()))
    }

    /** 세션에 들어왔다(번호든 부딪히기든). 시도 횟수를 0으로. */
    fun onJoined() {
        if (attempting || entryOpen) limiter.onSuccess()
        attempting = false
        entryOpen = false
        failed = null
        stableCode.reset()
    }

    // ───────────────────────── 방장 ─────────────────────────

    private var roomCode: String? = null
    private var codeChanged = false
    private var shown: Shown? = null
    private val answered = mutableSetOf<Int>()
    private val idle = IdleRoomTimer()

    private data class Shown(val id: Int, val confirmCode: String, val peerName: String, val receivedAt: Long)

    /**
     * 방장 세션 화면 값 하나를 받아 판단한다.
     * - 친구가 이미 있으면 모든 요청을 거절한다.
     * - 아니면 먼저 온 하나만 보이고 나머지는 거절한다. 20초가 지나면 그것도 거절한다.
     * - 번호가 앞 값과 다르면 [NearbyLobby.InSession.codeChanged].
     * - 친구 없이 5분이면 [HostCodeDecision.closeRoom](승인 화면이 떠 있으면 닫지 않는다).
     */
    fun onHostSession(code: String?, pending: List<PendingCodeJoin>, friendPresent: Boolean): HostCodeDecision {
        val t = now()
        val normalized = NearbyRoomCode.normalize(code)
        if (normalized != null) {
            if (roomCode != null && roomCode != normalized) codeChanged = true
            roomCode = normalized
        }

        val open = pending.filter { it.id !in answered }
        val reject = mutableListOf<Int>()
        if (friendPresent) {
            reject += open.map { it.id }
            shown = null
        } else {
            val current = shown
            if (current != null && open.none { it.id == current.id }) shown = null
            if (shown == null) {
                // 먼저 온 요청 하나. 확인 숫자가 없는 요청은 견줄 수 없으니 보이지 않는다(아래에서 거절).
                val first = open.firstOrNull { !it.confirmCode.isNullOrBlank() }
                if (first != null) {
                    shown = Shown(first.id, first.confirmCode.orEmpty(), NearbyName.displayForReceived(first.displayName), t)
                }
            }
            val keep = shown?.id
            reject += open.filter { it.id != keep }.map { it.id }
            shown?.let {
                if (t - it.receivedAt >= NearbyCodeLimits.APPROVE_MS) {
                    reject += it.id
                    shown = null
                }
            }
        }
        answered += reject

        val expired = idle.update(waiting = !friendPresent, nowMs = t)
        val ask = shown?.let { CodeJoinAsk(it.confirmCode, it.peerName, (NearbyCodeLimits.APPROVE_MS - (t - it.receivedAt)).coerceAtLeast(0)) }
        return HostCodeDecision(
            reject = reject.distinct(),
            lobby = NearbyLobby.InSession(roomCode = roomCode, codeChanged = codeChanged, codeJoin = ask),
            closeRoom = expired && shown == null,
        )
    }

    /** "들어와요"/"아니에요": 답할 요청 id(보이는 것이 없으면 null). 답한 요청은 다시 보이지 않는다. */
    fun answer(): Int? {
        val s = shown ?: return null
        shown = null
        answered += s.id
        return s.id
    }

    /** 방장이 세션 밖에 있다(다른 확인 화면 등) — 보이던 요청이 있으면 거절할 id. */
    fun onHostBusy(): Int? = answer()

    /** 방(세션)이 끝났다 — 방장 값을 지운다. 다음 방은 새 번호다. */
    fun onRoomGone() {
        roomCode = null
        codeChanged = false
        shown = null
        answered.clear()
        idle.reset()
    }
}
