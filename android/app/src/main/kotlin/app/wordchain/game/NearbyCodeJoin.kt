package app.wordchain.game

// 친구 폰과 대결의 "방 번호로 들어가기"(ADR-0065)에서 쓰는 순수 규칙. BLE 라이브러리의 형이 없다.
// - 번호는 방장 기기의 라이브러리가 만든 숫자 6자리다. 앱은 읽어서 보이기만 하고 만들지 않는다.
// - 번호·확인 숫자는 기록(logcat)·저장소·BLE 대결 메시지 어디에도 쓰지 않는다. 여기 값은 앱이 켜진 동안 메모리에만 있다.
// - 시간은 모두 단조 시계(ms)로 받는다.

/** 방 번호 형식(숫자 6자리 — 라이브러리의 세션 코드 그대로). */
object NearbyRoomCode {
    const val LENGTH = 6

    /** 숫자 6자리(ASCII `0`~`9`)일 때만 그대로 돌려준다. 공백·영문·전각 숫자·길이가 다르면 null. */
    fun normalize(input: String?): String? {
        if (input == null || input.length != LENGTH) return null
        return if (input.all { it in '0'..'9' }) input else null
    }

    /** 화면에 보일 꼴: 세 자리씩 띄어 `382 517`. 앞 0도 그대로. 형식이 틀리면 null. */
    fun format(code: String?): String? {
        val c = normalize(code) ?: return null
        return c.substring(0, 3) + " " + c.substring(3)
    }

    /** 키패드에서 숫자 하나를 더한다(6자리가 차면 그대로). [digit]이 0~9가 아니면 그대로. */
    fun append(current: String, digit: Int): String =
        if (digit !in 0..9 || current.length >= LENGTH) current else current + ('0' + digit)

    /** 키패드의 "지우기": 마지막 한 자리를 지운다. */
    fun deleteLast(current: String): String = current.dropLast(1)
}

/** ADR-0065의 제안값. */
object NearbyCodeLimits {
    /** 친구 쪽: 연속으로 이만큼 못 들어가면 쉰다. */
    const val MAX_FAILURES = 3

    /** 쉬는 시간(ms). */
    const val REST_MS = 30_000L

    /** 방장 쪽: 친구 없이 이만큼 열린 방은 앱이 닫는다(ms). */
    const val IDLE_ROOM_MS = 5 * 60_000L

    /** 방장 쪽: 번호 합류 요청에 답하는 시간(ms) — 라이브러리 confirming_ms와 같다. 앱이 요청을 받은 때부터 잰다. */
    const val APPROVE_MS = 20_000L

    /** 친구 쪽: 확인 숫자는 이만큼 같을 때만 보인다(깜빡임 방지 — 표시만의 규칙). */
    const val STABLE_CODE_MS = 500L
}

/**
 * 친구 쪽 시도 제한: 연속 [maxFailures]번 못 들어가면 [restMs] 동안 쉰다(ADR-0065 §2).
 * 들어가면 0으로. 쉬는 시간이 끝나도 0으로. 저장하지 않는다(앱이 켜진 동안만).
 */
class CodeEntryLimiter(
    private val maxFailures: Int = NearbyCodeLimits.MAX_FAILURES,
    private val restMs: Long = NearbyCodeLimits.REST_MS,
) {
    private var failures = 0
    private var restUntil: Long? = null

    val consecutiveFailures: Int get() = failures

    fun onFailure(nowMs: Long) {
        if (restRemainingMs(nowMs) != null) return
        failures++
        if (failures >= maxFailures) restUntil = nowMs + restMs
    }

    fun onSuccess() {
        failures = 0
        restUntil = null
    }

    /** 쉬는 중이면 남은 ms, 아니면 null. 쉬는 시간이 지나면 횟수를 0으로 되돌린다. */
    fun restRemainingMs(nowMs: Long): Long? {
        val until = restUntil ?: return null
        val left = until - nowMs
        if (left <= 0) {
            restUntil = null
            failures = 0
            return null
        }
        return left
    }
}

/** 방장 쪽: 친구 없이 열린 시간을 잰다. 친구가 들어오면 멈추고 다시 0부터. */
class IdleRoomTimer(private val limitMs: Long = NearbyCodeLimits.IDLE_ROOM_MS) {
    private var since: Long? = null

    /** [waiting]: 지금 친구 없이 기다리는 중. 한계를 넘었으면 true. */
    fun update(waiting: Boolean, nowMs: Long): Boolean {
        if (!waiting) {
            since = null
            return false
        }
        val start = since ?: nowMs.also { since = it }
        return nowMs - start >= limitMs
    }

    fun reset() {
        since = null
    }
}

/** 값이 [holdMs] 이상 같을 때만 내보낸다(바뀌면 다시 잰다). null이 들어오면 null. */
class StableValue<T : Any>(private val holdMs: Long = NearbyCodeLimits.STABLE_CODE_MS) {
    private var value: T? = null
    private var since = 0L

    fun update(next: T?, nowMs: Long): T? {
        if (next == null) {
            value = null
            return null
        }
        if (next != value) {
            value = next
            since = nowMs
        }
        return if (nowMs - since >= holdMs) next else null
    }

    fun reset() {
        value = null
    }
}

/** 번호로 들어가지 못한 까닭. 라이브러리 0.1.0은 사유 값을 주지 않으므로 1단계는 하나뿐이다(ADR-0065 §2, §7 G1). */
enum class CodeFailure {
    /** 번호로 방을 찾지 못했다(틀린 번호·닿지 않음·방장이 거절·시간 지남을 가르지 않는다). */
    NotFound,
}

/**
 * 방장 화면에 보일 번호 합류 요청 하나. [peerName]은 받은 이름 글을 그대로 쓰지 않고
 * 동물 번호로 찾은 이름이거나 "친구"다(ADR-0056 §3). [confirmCode]는 친구 화면과 견줄 확인 숫자(2자리).
 */
data class CodeJoinAsk(val confirmCode: String, val peerName: String, val remainingMs: Long)
