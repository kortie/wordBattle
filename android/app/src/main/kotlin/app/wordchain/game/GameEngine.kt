package app.wordchain.game

// 화면 쪽(game/·ui/)이 보는 엔진의 모양(포트).
//
// - 값은 모두 엔진(Rust)이 정한다. 여기에는 판정·끝글자·두음법칙·사전 조회가 없다(원칙 P1).
// - 실제 엔진은 bridge/의 WordChainEngine(ffi-bridge 소유)이다. 둘을 잇는 것은 EngineAdapter.kt 한 파일뿐이다.
// - 이름과 값은 docs/ffi-contract.md §3~§6과 §14(ABI 3 초안)를 따른다.

/** 거절 사유 11종(ffi-contract §5.3 — 판정 순서대로). */
enum class RejectReason {
    InvalidInput,
    TooShort,
    WrongStartChar,
    AlreadyUsed,
    BannedWord,
    NotInDictionary,
    NotNoun,
    ExcludedWordKind,
    BannedCategory,
    DeadEndWord,
    DeadEndOnFirstMove,
}

/** 타격 원인(ffi-contract §5.5). */
enum class HitCause { Timeout, GaveUp }

/** 대결이 끝난 까닭(ffi-contract §5.7). Disconnected는 BLE 대결의 화면 전용 값(§14.7). */
enum class EndReason { HitsReached, Forfeit, NoStartWord, Disconnected }

/** 명령을 적용하지 않은 까닭(ffi-contract §5.8, §14.3). */
enum class IgnoredReason { NotYourTurn, NoMatchInProgress, AiControlled }

/** AI 난이도(ffi-contract §14.2·§15.2의 level). 순서: 쉬움 < 보통 < 어려움 < 전문가(ADR-0063). 기본은 쉬움(ADR-0048). */
enum class AiLevel { Easy, Normal, Hard, Expert }

/** 엔진 이벤트(ffi-contract §5). */
sealed interface GameEvent {
    data class MatchStarted(
        val firstPlayer: Int,
        val startWord: String,
        val nextChars: List<String>,
        val hitsToWin: Int,
    ) : GameEvent

    /** deadEnd: 엔진이 이미 계산한 "이을 단어가 없는 한방단어인가"(ABI 4 — 표시용, 판정 아님. ffi-contract §15.2). */
    data class WordAccepted(
        val player: Int,
        val word: String,
        val nextChars: List<String>,
        val nextPlayer: Int,
        val deadEnd: Boolean = false,
    ) : GameEvent

    /** word는 엔진이 다시 보여도 된다고 정한 때만 실린다(ADR-0020·0024). */
    data class WordRejected(val player: Int, val reason: RejectReason, val word: String?) : GameEvent

    data class TimerWarning(val player: Int, val remainingMs: Long) : GameEvent

    data class AttackHit(
        val attacker: Int,
        val defender: Int,
        val hits: List<Int>,
        val cause: HitCause,
    ) : GameEvent

    data class RoundReset(
        val round: Int,
        val firstPlayer: Int,
        val startWord: String,
        val nextChars: List<String>,
    ) : GameEvent

    /** winner는 엔진 값 그대로다. 화면은 reason으로만 승자 표시 여부를 정한다(ADR-0027). */
    data class MatchEnded(val winner: Int?, val reason: EndReason, val hits: List<Int>) : GameEvent

    data class CommandIgnored(val player: Int, val reason: IgnoredReason) : GameEvent
}

/** 응답의 턴 타이머(ffi-contract §3). 표시용이다 — 시간 초과는 이벤트로만 안다. */
data class TurnTimer(val player: Int, val remainingMs: Long, val limitMs: Long)

/** 엔진 응답. */
sealed interface EngineReply {
    data class Ok(val events: List<GameEvent>, val timer: TurnTimer?) : EngineReply

    /** ok:false. code는 문자열 그대로(ffi-contract §14.8 — 모르는 code도 같은 안내). */
    data class Failed(val code: String) : EngineReply

    companion object {
        const val CODE_NO_START_WORD = "no_start_word"
    }
}

/** AI 자리 하나(ffi-contract §14.2 ai_players). */
data class AiSeat(val player: Int, val level: AiLevel)

/**
 * start_match의 설정(ffi-contract §4.1, §14.2). Android가 고정으로 보내는 값은 기본값에 두었다.
 * 선수 이름은 엔진에 보내지 않는다.
 */
data class StartConfig(
    val hitsToWin: Int = 3,
    val bannedWords: List<String> = emptyList(),
    val bannedCategories: List<String> = emptyList(),
    val dueumReverse: Boolean = false,
    val allowDialect: Boolean = true,
    val allowNorthKorean: Boolean = true,
    val allowArchaic: Boolean = true,
    val allowOpendictOnly: Boolean = true,
    val seed: ULong,
    val aiPlayers: List<AiSeat>,
) {
    /** 늘 "tank"(ADR-0045 — 엔진은 규칙에 쓰지 않는다). */
    val battleMode: String get() = "tank"

    /** 두음법칙 정방향은 늘 켬(ADR-0056) — 설정 항목이 없다. */
    val dueumForward: Boolean get() = true

    /**
     * 한방단어는 늘 허용으로 보낸다 — 라운드 첫 수에서만 엔진이 dead_end_on_first_move로 막는다(ADR-0057, ADR-0025).
     * 스위치가 없다.
     */
    val allowDeadEndWords: Boolean get() = true

    /** 금지어가 로그에 남지 않게 가린다. */
    override fun toString(): String =
        "StartConfig(hitsToWin=$hitsToWin, bannedWords=<${bannedWords.size} hidden>, bannedCategories=$bannedCategories, " +
            "dueumReverse=$dueumReverse, kinds=[$allowDialect,$allowNorthKorean,$allowArchaic,$allowOpendictOnly], " +
            "seed=<hidden>, aiPlayers=$aiPlayers)"
}

/** 화면 쪽이 쓰는 엔진. 호출은 한 실행 흐름(화면 스레드)에서만 한다 — 겹치지 않는다(ffi-contract §8.1). */
interface GameEngine : AutoCloseable {
    fun startMatch(config: StartConfig): EngineReply
    fun submitWord(player: Int, word: String): EngineReply
    fun giveUpTurn(player: Int): EngineReply
    fun tick(elapsedMs: Long): EngineReply
    fun forfeit(player: Int): EngineReply
}

// ───────────────────────── 경험치·레벨 (ADR-0064, ffi-contract §15.3) ─────────────────────────
// 계산은 Rust(wordchain-progress)가 한다. 여기에는 수치·곡선이 없다 — 요청을 만들 값과 응답을 담을 형만 있다.

/** 대결 상대(경험치 요청의 opponent). 이름 짝짓기일 뿐 점수가 아니다. */
enum class MatchOpponent {
    AiEasy,
    AiNormal,
    AiHard,
    AiExpert,
    Nearby,
    ;

    companion object {
        fun of(level: AiLevel): MatchOpponent = when (level) {
            AiLevel.Easy -> AiEasy
            AiLevel.Normal -> AiNormal
            AiLevel.Hard -> AiHard
            AiLevel.Expert -> AiExpert
        }
    }
}

/**
 * 이 기기에서 본 대결 하나의 결과(경험치 요청의 result).
 * @property won 내가 이겼는가(화면의 shownWinner == 내 자리). end가 HitsReached가 아니면 Rust가 쓰지 않는다.
 * @property acceptedWords 기록에서 센 내 자리의 수락 단어 수(판정이 아니라 엔진이 수락한 것을 센 값).
 */
data class MatchOutcome(val opponent: MatchOpponent, val end: EndReason, val won: Boolean, val acceptedWords: Int)

/** Rust가 돌려준 레벨 진행(응답 값 그대로). */
data class LevelProgress(
    val gained: Int,
    val leveledUp: Boolean,
    val totalXp: Long,
    val level: Int,
    val levelXp: Int,
    val levelXpNeeded: Int,
    val maxLevel: Boolean,
) {
    /** 막대의 채운 비율(0~1) — 응답의 두 값을 나눈 표시용 값. 최고 레벨이면 가득. */
    val fraction: Float
        get() = when {
            maxLevel || levelXpNeeded <= 0 -> 1f
            else -> (levelXp.toFloat() / levelXpNeeded).coerceIn(0f, 1f)
        }

    /** 경험치·숫자가 로그에 남지 않게 가린다. */
    override fun toString(): String = "LevelProgress(<hidden>)"
}

/** 경험치 계산기(bridge의 ProgressCalculator를 감싼 것). 오류면 null — 대결 흐름을 막지 않는다(ADR-0064 §4). */
fun interface ProgressPort {
    fun apply(totalXp: Long, outcome: MatchOutcome?): LevelProgress?
}
