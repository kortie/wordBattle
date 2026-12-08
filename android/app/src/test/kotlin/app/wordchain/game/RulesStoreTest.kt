package app.wordchain.game

import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Test

/** 설정 저장(ADR-0056 시험 S3·S4). */
class RulesStoreTest {
    /** 맵으로 만든 저장소. 형이 틀린 값을 넣을 수 있다. */
    private class MapStore(val map: MutableMap<String, Any> = mutableMapOf()) : KeyValueStore {
        override fun getBoolean(key: String): Boolean? = map[key]?.let { it as Boolean }

        @Suppress("UNCHECKED_CAST")
        override fun getStringSet(key: String): Set<String>? = map[key]?.let { it as Set<String> }

        override fun keys(): Set<String> = map.keys.toSet()

        override fun edit(block: KeyValueStore.Editor.() -> Unit) {
            object : KeyValueStore.Editor {
                override fun putBoolean(key: String, value: Boolean) {
                    map[key] = value
                }

                override fun putStringSet(key: String, value: Set<String>) {
                    map[key] = value
                }

                override fun remove(key: String) {
                    map.remove(key)
                }
            }.block()
        }
    }

    @Test
    fun s3_saveThenLoad_isSameSwitches() {
        val store = MapStore()
        val rules = MatchRules(
            dueumReverse = true,
            allowDialect = false,
            allowNorthKorean = true,
            allowArchaic = false,
            allowOpendictOnly = false,
        ).withCategory(OptionalCategory.Religion, true).withCategory(OptionalCategory.Military, true)
        RulesStore(store).save(rules)
        assertEquals(rules, RulesStore(store).load())
    }

    @Test
    fun s3_emptyStore_isDefaults() {
        assertEquals(MatchRules(), RulesStore(MapStore()).load())
    }

    @Test
    fun s3_brokenValues_fallBackToDefaults() {
        val store = MapStore(
            mutableMapOf(
                RulesStore.KEY_DUEUM_REVERSE to "yes",
                RulesStore.KEY_ALLOW_DIALECT to 3,
                RulesStore.KEY_EXTRA_CATEGORIES to 42,
            ),
        )
        assertEquals(MatchRules(), RulesStore(store).load())
        // 모르는 카테고리 id·안전 프리셋 id는 버린다. 알던 목록이 없으면(금속 이전 판) 금속은 기본값(켜짐).
        store.map[RulesStore.KEY_EXTRA_CATEGORIES] = setOf("profanity", "nope", "military")
        assertEquals(setOf(OptionalCategory.Military, OptionalCategory.Metal), RulesStore(store).load().extraBannedCategories)
    }

    @Test
    fun metal_turnedOff_staysOffAfterReload() {
        val store = MapStore()
        RulesStore(store).save(MatchRules().withCategory(OptionalCategory.Metal, false))
        assertEquals(emptySet<OptionalCategory>(), RulesStore(store).load().extraBannedCategories)
    }

    @Test
    fun oldVersionSave_withoutMetal_getsMetalOn() {
        // 금속 이전 판이 "모두 끔"으로 저장한 값: 켠 것 목록만 있고 알던 목록이 없다.
        val store = MapStore(mutableMapOf(RulesStore.KEY_EXTRA_CATEGORIES to emptySet<String>()))
        assertEquals(setOf(OptionalCategory.Metal), RulesStore(store).load().extraBannedCategories)
    }

    @Test
    fun knownList_futureCategoryFallsBackToDefault() {
        // 알던 목록에 금속이 없으면(가정) 금속은 기본값 — 알던 것만 저장 값을 따른다.
        val store = MapStore(
            mutableMapOf(
                RulesStore.KEY_EXTRA_CATEGORIES to setOf("religion"),
                RulesStore.KEY_KNOWN_CATEGORIES to setOf("specialized", "religion", "military"),
            ),
        )
        assertEquals(setOf(OptionalCategory.Religion, OptionalCategory.Metal), RulesStore(store).load().extraBannedCategories)
    }

    @Test
    fun s3_noNameInStore() {
        val store = MapStore()
        val settings = AiMatchSettings(name = PlayerName(2, 1234).rename("별님"), rules = MatchRules(dueumReverse = true))
        RulesStore(store).save(settings.rules)
        assertTrue(store.keys().all { it in RulesStore.KNOWN_KEYS })
        val values = store.map.values.joinToString { it.toString() }
        assertFalse(values.contains("별님"))
        assertFalse(values.contains("다람쥐"))
        assertFalse(values.contains("1234"))
    }

    @Test
    fun s4_bannedWords_areNotStored() {
        val store = MapStore()
        RulesStore(store).save(MatchRules().withBannedWord("비밀단어").withBannedWord("바보"))
        val dump = store.map.toString()
        assertFalse(dump.contains("비밀단어"))
        assertFalse(dump.contains("바보"))
        assertEquals(emptyList<String>(), RulesStore(store).load().bannedWords)
    }

    @Test
    fun unknownKeys_fromOldVersions_areRemoved() {
        val store = MapStore(mutableMapOf("name_index" to 3, RulesStore.KEY_DUEUM_REVERSE to true))
        RulesStore(store).removeUnknownKeys()
        assertEquals(setOf(RulesStore.KEY_DUEUM_REVERSE), store.keys())
    }
}
