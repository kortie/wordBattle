package app.wordchain.game

// 설정 화면 값의 저장(ADR-0056 §2의 4, architecture.md §12.12.2).
// - 저장하는 것: 두음법칙 역방향, 사전 종류 4개, 선택 카테고리 4개(금속 — ADR-0058) — 스위치 값뿐.
// - 카테고리는 "켠 것" 목록과 "저장할 때 알던 것" 목록을 함께 둔다. 저장할 때 몰랐던 카테고리(새로 생긴 금속 등)는
//   그 카테고리의 기본값을 따른다 — 이전 판의 저장 값 때문에 금속이 꺼지지 않게.
// - 저장하지 않는 것: 금지어 목록(앱이 켜져 있는 동안 메모리에만 — 2026-12-04 결정). 이름은 ProfileStore(별도 파일, ADR-0062).
// - 값이 없거나 형이 틀려 읽을 수 없으면 기본값.
// - 저장소에 아는 키 밖의 것(이전 판이 남긴 값 등)이 있으면 지운다.

/** 키-값 저장소(앱에서는 SharedPreferences, 시험에서는 맵). */
interface KeyValueStore {
    /** 키가 없으면 null. 형이 다르면 예외를 던질 수 있다. */
    fun getBoolean(key: String): Boolean?
    fun getStringSet(key: String): Set<String>?
    fun keys(): Set<String>
    fun edit(block: Editor.() -> Unit)

    interface Editor {
        fun putBoolean(key: String, value: Boolean)
        fun putStringSet(key: String, value: Set<String>)
        fun remove(key: String)
    }
}

class RulesStore(private val store: KeyValueStore) {
    /** 저장된 스위치 값 → 규칙. 금지어는 늘 빈 목록이다(저장하지 않는다). */
    fun load(): MatchRules {
        val d = MatchRules()
        val banned = safe { store.getStringSet(KEY_EXTRA_CATEGORIES) }
        val categories = if (banned == null) {
            d.extraBannedCategories
        } else {
            // 알던 목록이 없으면 금속 이전 판이 저장한 값이다.
            val known = safe { store.getStringSet(KEY_KNOWN_CATEGORIES) } ?: LEGACY_KNOWN_CATEGORY_IDS
            OptionalCategory.entries.filter { cat ->
                if (cat.id in known) cat.id in banned else cat.defaultBanned
            }.toSet()
        }
        return MatchRules(
            dueumReverse = bool(KEY_DUEUM_REVERSE, d.dueumReverse),
            allowDialect = bool(KEY_ALLOW_DIALECT, d.allowDialect),
            allowNorthKorean = bool(KEY_ALLOW_NORTH_KOREAN, d.allowNorthKorean),
            allowArchaic = bool(KEY_ALLOW_ARCHAIC, d.allowArchaic),
            allowOpendictOnly = bool(KEY_ALLOW_OPENDICT_ONLY, d.allowOpendictOnly),
            extraBannedCategories = categories,
        )
    }

    /** 스위치 값만 저장한다. [rules]의 금지어는 저장하지 않는다. */
    fun save(rules: MatchRules) {
        store.edit {
            putBoolean(KEY_DUEUM_REVERSE, rules.dueumReverse)
            putBoolean(KEY_ALLOW_DIALECT, rules.allowDialect)
            putBoolean(KEY_ALLOW_NORTH_KOREAN, rules.allowNorthKorean)
            putBoolean(KEY_ALLOW_ARCHAIC, rules.allowArchaic)
            putBoolean(KEY_ALLOW_OPENDICT_ONLY, rules.allowOpendictOnly)
            putStringSet(KEY_EXTRA_CATEGORIES, rules.extraBannedCategoryIds.toSet())
            putStringSet(KEY_KNOWN_CATEGORIES, OptionalCategory.entries.map { it.id }.toSet())
        }
    }

    /** 아는 키 밖의 값을 지운다(앱이 켜질 때 한 번). */
    fun removeUnknownKeys() {
        val unknown = store.keys() - KNOWN_KEYS
        if (unknown.isNotEmpty()) store.edit { unknown.forEach { remove(it) } }
    }

    private fun bool(key: String, default: Boolean): Boolean = safe { store.getBoolean(key) } ?: default

    private inline fun <T> safe(read: () -> T?): T? = try {
        read()
    } catch (e: ClassCastException) {
        null
    }

    companion object {
        const val KEY_DUEUM_REVERSE = "rule_dueum_reverse"
        const val KEY_ALLOW_DIALECT = "rule_allow_dialect"
        const val KEY_ALLOW_NORTH_KOREAN = "rule_allow_north_korean"
        const val KEY_ALLOW_ARCHAIC = "rule_allow_archaic"
        const val KEY_ALLOW_OPENDICT_ONLY = "rule_allow_opendict_only"
        const val KEY_EXTRA_CATEGORIES = "extra_banned_categories"
        const val KEY_KNOWN_CATEGORIES = "known_categories"

        /** 금속(ADR-0058) 이전 판이 알던 카테고리. */
        val LEGACY_KNOWN_CATEGORY_IDS: Set<String> = setOf("specialized", "religion", "military")

        val KNOWN_KEYS: Set<String> = setOf(
            KEY_KNOWN_CATEGORIES,
            KEY_DUEUM_REVERSE,
            KEY_ALLOW_DIALECT,
            KEY_ALLOW_NORTH_KOREAN,
            KEY_ALLOW_ARCHAIC,
            KEY_ALLOW_OPENDICT_ONLY,
            KEY_EXTRA_CATEGORIES,
        )
    }
}
