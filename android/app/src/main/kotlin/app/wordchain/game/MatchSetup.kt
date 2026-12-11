package app.wordchain.game

// 대결 전 설정의 모델(ADR-0056). 판정 로직이 없다 — 값을 start_match 설정으로 옮기기만 한다.
// - 안전 프리셋 5종은 엔진이 항상 적용한다. banned_categories에 적지 않고 끌 방법도 없다(ffi-contract §4.1).
// - 두음법칙 정방향은 늘 켬(설정 항목 없음). 한방단어는 늘 허용으로 보낸다 — 엔진이 라운드 첫 수에서만
//   dead_end_on_first_move로 막는다(ADR-0057, ADR-0049 대체). 종목은 늘 "tank"(ADR-0045).
// - 선수 이름은 엔진에 보내지 않는다.

/** AI 대결에서 사람의 자리와 AI의 자리(ADR-0048). */
object Seats {
    const val HUMAN = 0
    const val AI = 1
}

/**
 * 어른이 더 막을 수 있는 카테고리. id는 ffi-contract §4.1 banned_categories의 값과 같다.
 * 순서는 설정 화면의 순서다. [defaultBanned]: 처음 켰을 때의 값 — 금속(ADR-0058)만 켜짐, 나머지는 꺼짐(허용).
 * 안전 프리셋 5종과 달리 어른이 끌 수 있다.
 */
enum class OptionalCategory(val id: String, val defaultBanned: Boolean = false) {
    Specialized("specialized"),
    Religion("religion"),
    Military("military"),
    Metal("metal", defaultBanned = true),
    Mimetic("mimetic"),
    ;

    companion object {
        fun fromId(id: String): OptionalCategory? = entries.firstOrNull { it.id == id }

        /** 기본으로 켜진 카테고리(금속). */
        val defaults: Set<OptionalCategory> get() = entries.filter { it.defaultBanned }.toSet()
    }
}

/**
 * 설정 화면에서 고르는 규칙과 금지 설정(모든 대결에 쓴다). 스위치 값만 기기에 저장한다(RulesStore — ADR-0056).
 * 기본값: 역방향 OFF, 단어 종류 4개 허용, 금지어 없음, 추가 카테고리는 금속만(ADR-0058).
 */
data class MatchRules(
    val dueumReverse: Boolean = false,
    val allowDialect: Boolean = true,
    val allowNorthKorean: Boolean = true,
    val allowArchaic: Boolean = true,
    val allowOpendictOnly: Boolean = true,
    /** 어른이 넣은 금지어. 설정 화면에서만 보이고(ADR-0014) 저장하지 않는다 — 앱이 켜져 있는 동안 메모리에만. */
    val bannedWords: List<String> = emptyList(),
    val extraBannedCategories: Set<OptionalCategory> = OptionalCategory.defaults,
) {
    /** 금지어 하나를 더한다. 공백을 빼고, 비었거나 이미 있거나 너무 길거나 목록이 꽉 찼으면 그대로 둔다. */
    fun withBannedWord(raw: String): MatchRules {
        val word = cleanBannedWord(raw) ?: return this
        if (word in bannedWords || bannedWords.size >= MAX_BANNED_WORDS) return this
        return copy(bannedWords = bannedWords + word)
    }

    fun withoutBannedWord(word: String): MatchRules = copy(bannedWords = bannedWords - word)

    fun withCategory(category: OptionalCategory, banned: Boolean): MatchRules =
        copy(extraBannedCategories = if (banned) extraBannedCategories + category else extraBannedCategories - category)

    /** 화면 순서(enum 순서)로 정렬한 id 목록. */
    val extraBannedCategoryIds: List<String>
        get() = OptionalCategory.entries.filter { it in extraBannedCategories }.map { it.id }

    companion object {
        const val MAX_BANNED_WORDS = 200
        const val MAX_BANNED_WORD_LENGTH = 20

        /** 공백을 모두 뺀다(엔진도 공백을 지우고 정규화한다 — 저장할 때 줄바꿈이 섞이지 않게). */
        fun cleanBannedWord(raw: String): String? {
            val word = raw.filterNot { it.isWhitespace() }
            return if (word.isEmpty() || word.length > MAX_BANNED_WORD_LENGTH) null else word
        }
    }
}

/**
 * 규칙 → start_match 설정(AI 대결·BLE 대결이 같은 길을 쓴다). seed는 기기에서 만든 값.
 * BLE 대결에서는 호스트 기기의 규칙이 그 대결의 규칙이고 aiPlayers는 비어 있다(ADR-0052 §1).
 */
fun MatchRules.toStartConfig(seed: ULong, aiPlayers: List<AiSeat>): StartConfig = StartConfig(
    hitsToWin = AiMatchSettings.HITS_TO_WIN,
    bannedWords = bannedWords,
    bannedCategories = extraBannedCategoryIds,
    dueumReverse = dueumReverse,
    allowDialect = allowDialect,
    allowNorthKorean = allowNorthKorean,
    allowArchaic = allowArchaic,
    allowOpendictOnly = allowOpendictOnly,
    seed = seed,
    aiPlayers = aiPlayers,
)

/** AI 대결 한 판의 설정. */
data class AiMatchSettings(
    val level: AiLevel = AiLevel.Easy,
    val name: PlayerName = PlayerName(animal = 0, number = 0),
    val rules: MatchRules = MatchRules(),
) {
    val myName: String get() = name.display

    /** 설정 → start_match 설정. seed는 기기에서 만든 값. */
    fun toStartConfig(seed: ULong): StartConfig = rules.toStartConfig(seed, aiPlayers = listOf(AiSeat(Seats.AI, level)))

    companion object {
        /** 공격 성공 목표(R2). 화면에서 바꾸지 않는다. */
        const val HITS_TO_WIN = 3
    }
}
