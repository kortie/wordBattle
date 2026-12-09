// 이벤트 (docs/ffi-contract.md §5, §14.3). JSON에서 읽는 것은 WordChainJson이 한다.
// 화면은 여기 실린 값만 보여 준다(다음 첫 글자 등을 Kotlin에서 다시 계산하지 않는다).
package app.wordchain.bridge

import kotlinx.serialization.SerialName
import kotlinx.serialization.Serializable

/** 엔진이 돌려주는 이벤트. 구체 형은 여덟 가지다. */
@Serializable
sealed interface WordChainEvent

/**
 * `match_started`(계약 §5.1).
 *
 * @property firstPlayer 첫 라운드의 선공.
 * @property startWord 첫 라운드의 시작 단어.
 * @property nextChars 시작 단어를 이을 때 허용되는 첫 글자 목록(글자 하나짜리 문자열).
 * @property hitsToWin 설정에서 받은 값(화면 표시용).
 */
@Serializable
@SerialName("match_started")
data class MatchStarted(
    @SerialName("first_player") val firstPlayer: Int,
    @SerialName("start_word") val startWord: String,
    @SerialName("next_chars") val nextChars: List<String>,
    @SerialName("hits_to_win") val hitsToWin: Int,
) : WordChainEvent {
    init {
        requirePlayer(firstPlayer)
    }
}

/**
 * `word_accepted`(계약 §5.2). 사람의 단어도 AI의 단어도 이 이벤트로 온다.
 *
 * @property word 정규화된 표기.
 * @property nextChars 다음 단어의 허용 첫 글자 목록(1~3개). 계산하지 않고 이 값을 표시한다.
 * @property nextPlayer 다음 턴을 가진 자리.
 * @property deadEnd 이을 단어가 없는 한방단어인가(ABI 4, 계약 §15.2). 표시용이다 — 판정·턴 흐름과 상관없다.
 *   엔진이 늘 싣는다. 기본값 `false`는 코드에서 만들 때(시험 등)만 쓰인다.
 */
@Serializable
@SerialName("word_accepted")
data class WordAccepted(
    val player: Int,
    val word: String,
    @SerialName("next_chars") val nextChars: List<String>,
    @SerialName("next_player") val nextPlayer: Int,
    @SerialName("dead_end") val deadEnd: Boolean = false,
) : WordChainEvent {
    init {
        requirePlayer(player)
        requirePlayer(nextPlayer)
    }
}

/**
 * `word_rejected`(계약 §5.3). 턴과 타이머는 그대로다 — 낸 사람이 다시 입력한다.
 *
 * @property word 다시 보여 줘도 되는 표기, 또는 `null`. **`null`이면 낸 단어를 화면에 다시 띄우지 않는다.**
 *   자신이 가진 입력 문자열로 대신 띄워도 안 된다(ADR-0020·0024).
 */
@Serializable
@SerialName("word_rejected")
data class WordRejected(
    val player: Int,
    val reason: RejectReason,
    val word: String?,
) : WordChainEvent {
    init {
        requirePlayer(player)
    }
}

/** `timer_warning`(계약 §5.4). 남은 시간이 5초 이하로 처음 내려갔다. AI 차례에는 나오지 않는다. */
@Serializable
@SerialName("timer_warning")
data class TimerWarning(
    val player: Int,
    @SerialName("remaining_ms") val remainingMs: Long,
) : WordChainEvent {
    init {
        requirePlayer(player)
    }
}

/**
 * `attack_hit`(계약 §5.5). 같은 응답에서 바로 뒤에 [RoundReset] 또는 [MatchEnded]가 온다.
 *
 * @property hits 이 타격을 더한 뒤의 `[자리 0, 자리 1]` 공격 성공 횟수.
 */
@Serializable
@SerialName("attack_hit")
data class AttackHit(
    val attacker: Int,
    val defender: Int,
    val hits: List<Int>,
    val cause: HitCause,
) : WordChainEvent {
    init {
        requirePlayer(attacker)
        requirePlayer(defender)
        requireHits(hits)
    }
}

/**
 * `round_reset`(계약 §5.6).
 *
 * @property round 새 라운드 번호(2부터).
 * @property firstPlayer 새 라운드의 선공(방금 타격을 입은 자리).
 */
@Serializable
@SerialName("round_reset")
data class RoundReset(
    val round: Long,
    @SerialName("first_player") val firstPlayer: Int,
    @SerialName("start_word") val startWord: String,
    @SerialName("next_chars") val nextChars: List<String>,
) : WordChainEvent {
    init {
        requirePlayer(firstPlayer)
    }
}

/**
 * `match_ended`(계약 §5.7).
 *
 * @property winner 승자. 사유가 [MatchEndReason.NO_START_WORD]일 때만 `null`이다.
 *   **[MatchEndReason.FORFEIT]이면 값이 실려 오지만 화면에 승자를 표시하지 않는다**(ADR-0027).
 */
@Serializable
@SerialName("match_ended")
data class MatchEnded(
    val winner: Int?,
    val reason: MatchEndReason,
    val hits: List<Int>,
) : WordChainEvent {
    init {
        if (winner != null) requirePlayer(winner)
        requireHits(hits)
    }
}

/**
 * `command_ignored`(계약 §5.8, §14.3). 오류가 아니다 — 예: "지금은 친구 차례예요".
 * [IgnoreReason.AI_CONTROLLED]는 클라이언트의 잘못이므로 아이에게 문구를 띄우지 않는다.
 */
@Serializable
@SerialName("command_ignored")
data class CommandIgnored(
    val player: Int,
    val reason: IgnoreReason,
) : WordChainEvent {
    init {
        requirePlayer(player)
    }
}

/** 단어 거절 사유 11종(계약 §5.3). 선언 순서는 엔진의 판정 순서와 같다. */
@Serializable
enum class RejectReason {
    @SerialName("invalid_input") INVALID_INPUT,
    @SerialName("too_short") TOO_SHORT,
    @SerialName("wrong_start_char") WRONG_START_CHAR,
    @SerialName("already_used") ALREADY_USED,
    @SerialName("banned_word") BANNED_WORD,
    @SerialName("not_in_dictionary") NOT_IN_DICTIONARY,
    @SerialName("not_noun") NOT_NOUN,
    @SerialName("excluded_word_kind") EXCLUDED_WORD_KIND,
    @SerialName("banned_category") BANNED_CATEGORY,
    @SerialName("dead_end_word") DEAD_END_WORD,
    @SerialName("dead_end_on_first_move") DEAD_END_ON_FIRST_MOVE,
}

/** 턴 실패(타격)의 원인(계약 §5.5). AI의 포기도 [GAVE_UP]이다. */
@Serializable
enum class HitCause {
    @SerialName("timeout") TIMEOUT,
    @SerialName("gave_up") GAVE_UP,
}

/** 대결 종료 원인(계약 §5.7). */
@Serializable
enum class MatchEndReason {
    @SerialName("hits_reached") HITS_REACHED,
    @SerialName("forfeit") FORFEIT,
    @SerialName("no_start_word") NO_START_WORD,
}

/** 명령을 무시한 이유 3종(계약 §5.8, §14.3). */
@Serializable
enum class IgnoreReason {
    @SerialName("not_your_turn") NOT_YOUR_TURN,
    @SerialName("no_match_in_progress") NO_MATCH_IN_PROGRESS,
    /** AI가 앉은 자리로 명령이 왔다(ABI 3). */
    @SerialName("ai_controlled") AI_CONTROLLED,
}

private fun requireHits(hits: List<Int>) {
    require(hits.size == 2) { "hits must have exactly two entries" }
}
