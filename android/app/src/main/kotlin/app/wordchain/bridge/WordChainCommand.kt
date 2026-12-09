// 명령 (docs/ffi-contract.md §4, §14.2). JSON 모양은 여기의 @SerialName이 정하고 WordChainJson이 쓴다.
// 판정 로직은 없다. 값의 범위 검사는 엔진이 한다(자리 번호와 음수 시간만 계약의 형이라 여기서 막는다).
package app.wordchain.bridge

import kotlinx.serialization.SerialName
import kotlinx.serialization.Serializable

/** 엔진에 보내는 명령. 구체 형은 다섯 가지다. */
@Serializable
sealed interface WordChainCommand

/**
 * `start_match` — 새 대결을 시작한다. 진행 중이던 대결은 버려진다(계약 §4.1).
 * 성공하면 [MatchStarted] 하나가 온다. 실패(`invalid_config`, `no_start_word`, `dict_error`)하면 상태는 그대로다.
 */
@Serializable
@SerialName("start_match")
data class StartMatch(val config: MatchConfig) : WordChainCommand

/**
 * `submit_word` — 단어를 낸다. [word]는 **입력 그대로** 보낸다(정규화는 엔진이 한다).
 * 결과: [WordAccepted] / [WordRejected] / [CommandIgnored] 가운데 하나.
 */
@Serializable
@SerialName("submit_word")
data class SubmitWord(val player: Int, val word: String) : WordChainCommand {
    init {
        requirePlayer(player)
    }

    /** 단어가 로그에 남지 않게 가린다(계약 §14.8). */
    override fun toString(): String = "SubmitWord(player=$player, word=<hidden>)"
}

/** `give_up_turn` — '모르겠어요'. 이번 턴만 포기한다(계약 §4.3). */
@Serializable
@SerialName("give_up_turn")
data class GiveUpTurn(val player: Int) : WordChainCommand {
    init {
        requirePlayer(player)
    }
}

/**
 * `tick` — 지난번 tick 뒤로 흐른 시간을 알린다. 시계 규칙(100ms 이하 주기, 한 번에 250ms 상한, 연출 중·뒤로 간 동안에는
 * 보내지 않음)은 `game/`의 몫이다(architecture.md §12.3). AI의 수는 이 명령의 응답으로 온다(계약 §14.4).
 *
 * @property elapsedMs 0 이상의 정수 ms. 0이면 상태를 바꾸지 않고 지금의 타이머만 돌려준다.
 */
@Serializable
@SerialName("tick")
data class Tick(@SerialName("elapsed_ms") val elapsedMs: Int) : WordChainCommand {
    init {
        require(elapsedMs >= 0) { "elapsedMs must not be negative" }
    }
}

/** `forfeit` — "그만하기". 대결 전체를 기권한다(계약 §4.5). AI의 자리로는 보내지 않는다(무시된다 — §14.3). */
@Serializable
@SerialName("forfeit")
data class Forfeit(val player: Int) : WordChainCommand {
    init {
        requirePlayer(player)
    }
}

/**
 * 대결 설정(계약 §4.1, §14.2). JSON에는 **모든 필드**를 쓴다([aiPlayers]도 늘 적는다 — AI가 없으면 `[]`).
 *
 * 기본값은 Android 클라이언트의 고정값이다: [battleMode]는 늘 `tank`(ADR-0045), 한방단어는 늘 금지(ADR-0049).
 * 기본 안전 프리셋 5종은 엔진이 항상 적용하므로 [bannedCategories]에 적지 않는다.
 *
 * @property hitsToWin 승리에 필요한 공격 성공 횟수. 유효 범위(1~9)는 엔진이 검사한다.
 * @property bannedWords 금지어. 입력 그대로 넣는다(정규화는 엔진이 한다).
 * @property bannedCategories **추가로** 금지할 카테고리 id(docs/categories.md §1).
 * @property seed 난수 seed(u64). `ULong`으로만 다룬다 — `Double`·`Long`·문자열을 거치지 않는다.
 * @property aiPlayers AI가 앉는 자리. AI 대결은 `[AiSeat(1, level)]`, 가까운 기기 대결(호스트)은 빈 목록.
 */
@Serializable
data class MatchConfig(
    @SerialName("battle_mode") val battleMode: BattleMode = BattleMode.TANK,
    @SerialName("hits_to_win") val hitsToWin: Int = 3,
    @SerialName("banned_words") val bannedWords: List<String> = emptyList(),
    @SerialName("banned_categories") val bannedCategories: List<String> = emptyList(),
    val rules: RuleOptions = RuleOptions(),
    val seed: ULong,
    @SerialName("ai_players") val aiPlayers: List<AiSeat> = emptyList(),
) {
    /** 금지어·seed가 로그에 남지 않게 가린다(계약 §14.8). */
    override fun toString(): String =
        "MatchConfig(battleMode=$battleMode, hitsToWin=$hitsToWin, bannedWords=<${bannedWords.size} hidden>, " +
            "bannedCategories=$bannedCategories, rules=$rules, seed=<hidden>, aiPlayers=$aiPlayers)"
}

/**
 * 규칙 옵션(계약 §4.1). 기본값은 화면 기본값이다(정방향 ON, 역방향 OFF, 종류 스위치 모두 ON).
 *
 * @property allowDeadEndWords Android 클라이언트는 **늘 `true`** 를 보낸다(ADR-0057, 계약 §14.2 — 한방단어는 라운드 첫 수에서만 거절). 설정 화면에 스위치가 없다.
 */
@Serializable
data class RuleOptions(
    @SerialName("dueum_forward") val dueumForward: Boolean = true,
    @SerialName("dueum_reverse") val dueumReverse: Boolean = false,
    @SerialName("allow_dead_end_words") val allowDeadEndWords: Boolean = true,
    @SerialName("allow_dialect") val allowDialect: Boolean = true,
    @SerialName("allow_north_korean") val allowNorthKorean: Boolean = true,
    @SerialName("allow_archaic") val allowArchaic: Boolean = true,
    @SerialName("allow_opendict_only") val allowOpendictOnly: Boolean = true,
)

/** AI가 앉는 자리와 난이도(계약 §14.2). 난이도의 조절값은 엔진 안에만 있다. */
@Serializable
data class AiSeat(val player: Int, val level: AiLevel) {
    init {
        requirePlayer(player)
    }
}

/** AI 난이도(계약 §14.2). */
@Serializable
enum class AiLevel {
    @SerialName("easy") EASY,
    @SerialName("normal") NORMAL,
    @SerialName("hard") HARD,
    /** 전문가(ABI 4, ADR-0063). 첫 수가 아닌 차례에 한방단어를 낼 수 있다. */
    @SerialName("expert") EXPERT,
}

/** 대결 종목. 엔진은 저장만 한다. Android 클라이언트는 늘 [TANK]를 보낸다(ADR-0045). */
@Serializable
enum class BattleMode {
    @SerialName("tank") TANK,
    @SerialName("arm_wrestling") ARM_WRESTLING,
    @SerialName("tug_of_war") TUG_OF_WAR,
    @SerialName("robot_boxing") ROBOT_BOXING,
}
