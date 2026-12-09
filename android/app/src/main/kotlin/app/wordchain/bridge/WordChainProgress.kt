// 경험치와 레벨 (docs/ffi-contract.md §15.3, ADR-0064). 계산은 Rust(`wordchain-progress`)가 한다.
// Kotlin은 누적 경험치 숫자를 넘기고, 돌려받은 값을 저장·표시만 한다 — 수치·곡선을 여기에 두지 않는다.
package app.wordchain.bridge

import kotlinx.serialization.SerialName
import kotlinx.serialization.Serializable

/**
 * 경험치 계산기. 상태가 없고 엔진 핸들도 필요 없다(제목 화면·BLE로 들어온 기기에서도 부를 수 있다).
 *
 * 구현: 실제는 [WordChainNative.progressCalculator](또는 열린 [WordChainEngine]), 시험용은 [FakeProgressCalculator].
 */
interface ProgressCalculator {
    /**
     * 누적 경험치에 대결 결과 하나를 더한다(`result`가 `null`이면 지금 레벨만 알려 준다).
     *
     * @throws WordChainEngineException 오류 응답(`ok:false` — 예: `invalid_command`). 프로그램 오류다.
     * @throws WordChainProtocolException 응답이 계약과 다르다.
     * @throws WordChainLibraryException 네이티브 라이브러리를 쓸 수 없다.
     */
    fun progressApply(request: ProgressRequest): ProgressResponse
}

/**
 * 요청 `{"total_xp":120,"result":{…}|null}`(계약 §15.3).
 *
 * @property totalXp 기기에 저장해 둔 누적 경험치(0 이상). 상한을 넘으면 Rust가 잘라서 계산한다.
 * @property result 방금 끝난 대결. `null`이면 "지금 레벨만". 필드는 늘 적힌다(`null`도 생략하지 않는다).
 */
@Serializable
data class ProgressRequest(
    @SerialName("total_xp") val totalXp: Long,
    val result: ProgressMatchResult?,
) {
    init {
        require(totalXp >= 0) { "total_xp must not be negative" }
    }
}

/**
 * 이 기기에서 본 대결 하나의 결과(계약 §15.3).
 *
 * @property won 내가 이겼는가. [end]가 [ProgressEndKind.HITS_REACHED]가 아니면 Rust가 쓰지 않는다.
 * @property acceptedWords 내가 낸 단어 가운데 엔진이 수락한 수(화면 기록에서 센 값 — 판정이 아니다).
 */
@Serializable
data class ProgressMatchResult(
    val opponent: ProgressOpponent,
    val end: ProgressEndKind,
    val won: Boolean,
    @SerialName("accepted_words") val acceptedWords: Int,
) {
    init {
        require(acceptedWords >= 0) { "accepted_words must not be negative" }
    }
}

/** 대결 상대(계약 §15.3의 `opponent`). */
@Serializable
enum class ProgressOpponent {
    @SerialName("ai_easy") AI_EASY,
    @SerialName("ai_normal") AI_NORMAL,
    @SerialName("ai_hard") AI_HARD,
    @SerialName("ai_expert") AI_EXPERT,
    @SerialName("nearby") NEARBY,
    ;

    companion object {
        /** AI 난이도 → 상대 값(이름 짝짓기일 뿐 점수 계산이 아니다). */
        fun of(level: AiLevel): ProgressOpponent = when (level) {
            AiLevel.EASY -> AI_EASY
            AiLevel.NORMAL -> AI_NORMAL
            AiLevel.HARD -> AI_HARD
            AiLevel.EXPERT -> AI_EXPERT
        }
    }
}

/** 대결이 끝난 까닭(계약 §15.3의 `end`). `hits_reached`가 아니면 받는 경험치는 0이다(Rust가 정한다). */
@Serializable
enum class ProgressEndKind {
    @SerialName("hits_reached") HITS_REACHED,
    @SerialName("forfeit") FORFEIT,
    @SerialName("no_start_word") NO_START_WORD,
    /** BLE 연결이 끊김(엔진의 `match_ended` 사유에는 없다 — ADR-0052). */
    @SerialName("disconnected") DISCONNECTED,
    ;

    companion object {
        /** 엔진의 종료 사유 → 끝난 까닭. */
        fun of(reason: MatchEndReason): ProgressEndKind = when (reason) {
            MatchEndReason.HITS_REACHED -> HITS_REACHED
            MatchEndReason.FORFEIT -> FORFEIT
            MatchEndReason.NO_START_WORD -> NO_START_WORD
        }
    }
}

/**
 * 성공 응답(계약 §15.3). 모든 값은 Rust가 계산한 것이다 — 그대로 저장·표시한다.
 *
 * @property gained 이번에 실제로 더해진 경험치.
 * @property leveledUp 레벨이 올랐는가.
 * @property totalXp 더한 뒤의 누적 경험치. **이 값을 저장한다.**
 * @property level 1..99.
 * @property levelXp 이 레벨에서 쌓은 경험치(막대의 채운 양).
 * @property levelXpNeeded 다음 레벨까지 필요한 전체량(막대의 길이). 최고 레벨이면 0.
 * @property maxLevel 최고 레벨인가.
 */
data class ProgressResponse(
    val gained: Int,
    val leveledUp: Boolean,
    val totalXp: Long,
    val level: Int,
    val levelXp: Int,
    val levelXpNeeded: Int,
    val maxLevel: Boolean,
)

/** 응답 원문의 모양(`ok` 포함). [WordChainJson]만 쓴다. */
@Serializable
internal data class ProgressResponseWire(
    val ok: Boolean,
    val gained: Int,
    @SerialName("leveled_up") val leveledUp: Boolean,
    @SerialName("total_xp") val totalXp: Long,
    val level: Int,
    @SerialName("level_xp") val levelXp: Int,
    @SerialName("level_xp_needed") val levelXpNeeded: Int,
    @SerialName("max_level") val maxLevel: Boolean,
) {
    fun toResponse() = ProgressResponse(gained, leveledUp, totalXp, level, levelXp, levelXpNeeded, maxLevel)
}

/**
 * 대본대로 답하는 [ProgressCalculator](시험·미리보기용). **경험치를 계산하지 않는다** — 넣어 둔 응답을 차례로 돌려준다.
 * 한 스레드에서 쓰는 것을 전제로 한다.
 */
class FakeProgressCalculator : ProgressCalculator {
    private val script = ArrayDeque<() -> ProgressResponse>()
    private val receivedRequests = mutableListOf<ProgressRequest>()

    /** 받은 요청 전부, 받은 순서대로. */
    val received: List<ProgressRequest> get() = receivedRequests

    /** 아직 돌려주지 않은 응답 수. */
    val pending: Int get() = script.size

    /** 다음 요청에 돌려줄 응답을 넣는다. */
    fun enqueue(response: ProgressResponse): FakeProgressCalculator {
        script.addLast { response }
        return this
    }

    /** 계약 문서의 응답 JSON(§15.3)을 그대로 넣는다. 실제 브리지와 같은 코드로 읽는다(`ok:false`면 그 차례에 예외). */
    fun enqueueJson(responseJson: String): FakeProgressCalculator {
        script.addLast { WordChainJson.parseProgressResponse(responseJson) }
        return this
    }

    /** 다음 요청에서 오류 응답을 받은 것처럼 예외를 던진다. */
    fun enqueueError(code: String, message: String = "fake error"): FakeProgressCalculator {
        script.addLast { throw WordChainJson.engineException(code, message) }
        return this
    }

    override fun progressApply(request: ProgressRequest): ProgressResponse {
        receivedRequests += request
        val next = script.removeFirstOrNull()
            ?: error("FakeProgressCalculator has no scripted response left")
        return next()
    }
}

/** 네이티브 계산기. 핸들이 없으므로 잠금도 없다(Rust 쪽 함수가 상태를 갖지 않는다). */
internal object NativeProgressCalculator : ProgressCalculator {
    override fun progressApply(request: ProgressRequest): ProgressResponse {
        val requestJson = WordChainJson.encodeProgressRequest(request).toByteArray(Charsets.UTF_8)
        val responseJson = NativeEngine.nativeProgressApply(requestJson)
            ?: throw WordChainEngineException(
                // JNI 자체의 실패(계약 §14.6의 5).
                WordChainErrorCodes.INTERNAL_ERROR,
                "native progress apply returned no response",
            )
        return WordChainJson.parseProgressResponse(String(responseJson, Charsets.UTF_8))
    }
}
