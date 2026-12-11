package app.wordchain.game

import app.wordchain.bridge.StartMatch
import app.wordchain.bridge.WordChainJson
import kotlinx.serialization.json.Json
import kotlinx.serialization.json.boolean
import kotlinx.serialization.json.jsonArray
import kotlinx.serialization.json.jsonObject
import kotlinx.serialization.json.jsonPrimitive
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Test

/** 설정 → start_match 설정(ADR-0056, 한방단어 ADR-0057, 금속 ADR-0058). */
class MatchSetupTest {
    @Test
    fun defaults_forwardOn_reverseOff_kindsAllowed_deadEndAllowed_metalBanned() {
        val c = AiMatchSettings().toStartConfig(7uL)
        assertTrue(c.dueumForward)
        assertFalse(c.dueumReverse)
        // 한방단어는 허용으로 보낸다 — 엔진이 라운드 첫 수에서만 막는다(ADR-0057).
        assertTrue(c.allowDeadEndWords)
        assertTrue(c.allowDialect && c.allowNorthKorean && c.allowArchaic && c.allowOpendictOnly)
        assertEquals(emptyList<String>(), c.bannedWords)
        // 금속만 기본 켜짐(ADR-0058).
        assertEquals(listOf("metal"), c.bannedCategories)
        assertEquals("tank", c.battleMode)
        assertEquals(3, c.hitsToWin)
        assertEquals(listOf(AiSeat(Seats.AI, AiLevel.Easy)), c.aiPlayers)
    }

    @Test
    fun metal_isOnByDefault_othersOff() {
        assertEquals(setOf(OptionalCategory.Metal), MatchRules().extraBannedCategories)
        assertEquals(setOf(OptionalCategory.Metal), OptionalCategory.defaults)
        for (c in OptionalCategory.entries) assertEquals(c == OptionalCategory.Metal, c.defaultBanned)
    }

    @Test
    fun metal_canBeTurnedOff() {
        val c = AiMatchSettings(rules = MatchRules().withCategory(OptionalCategory.Metal, false)).toStartConfig(1uL)
        assertEquals(emptyList<String>(), c.bannedCategories)
    }

    @Test
    fun rules_areCarriedToConfig() {
        val rules = MatchRules(
            dueumReverse = true,
            allowDialect = false,
            allowNorthKorean = false,
            allowArchaic = true,
            allowOpendictOnly = false,
        ).withBannedWord("바보").withCategory(OptionalCategory.Military, true).withCategory(OptionalCategory.Specialized, true)
        val c = AiMatchSettings(level = AiLevel.Normal, rules = rules).toStartConfig(1uL)
        assertTrue(c.dueumForward)
        assertTrue(c.dueumReverse)
        assertFalse(c.allowDialect)
        assertFalse(c.allowNorthKorean)
        assertTrue(c.allowArchaic)
        assertFalse(c.allowOpendictOnly)
        assertEquals(listOf("바보"), c.bannedWords)
        // 화면 순서대로, 계약의 id 문자열로(금속은 기본 켜짐)
        assertEquals(listOf("specialized", "military", "metal"), c.bannedCategories)
        assertTrue(c.allowDeadEndWords)
    }

    @Test
    fun safetyPreset_isNeverWrittenToBannedCategories() {
        val all = OptionalCategory.entries.fold(MatchRules()) { r, cat -> r.withCategory(cat, true) }
        val ids = AiMatchSettings(rules = all).toStartConfig(1uL).bannedCategories
        assertEquals(listOf("specialized", "religion", "military", "metal", "mimetic"), ids)
        for (preset in listOf("profanity", "sexual", "violence", "hate", "substance")) assertFalse(preset in ids)
    }

    @Test
    fun categoryIds_matchContract() {
        assertEquals(listOf("specialized", "religion", "military", "metal", "mimetic"), OptionalCategory.entries.map { it.id })
        assertEquals(OptionalCategory.Religion, OptionalCategory.fromId("religion"))
        assertEquals(OptionalCategory.Metal, OptionalCategory.fromId("metal"))
        assertEquals(null, OptionalCategory.fromId("profanity"))
    }

    @Test
    fun metal_hasNameAndNote() {
        assertEquals("금속 이름 막기", GameText.categoryName(OptionalCategory.Metal))
        assertEquals("마그네슘처럼 금속 이름", GameText.categoryNote(OptionalCategory.Metal))
        assertEquals(null, GameText.categoryNote(OptionalCategory.Religion))
    }

    @Test
    fun fixedRule_deadEnd_mentionsFirstWordOnly() {
        assertEquals("첫 단어로는 끝이 막히는 말(한방단어)을 쓸 수 없어요", GameText.FIXED_RULE_DEAD_END)
    }

    @Test
    fun bannedWords_addTrimDedupeRemove() {
        var r = MatchRules()
        r = r.withBannedWord("  사 과 ")
        r = r.withBannedWord("사과")
        r = r.withBannedWord("   ")
        r = r.withBannedWord("가".repeat(MatchRules.MAX_BANNED_WORD_LENGTH + 1))
        assertEquals(listOf("사과"), r.bannedWords)
        r = r.withBannedWord("포도").withoutBannedWord("사과")
        assertEquals(listOf("포도"), r.bannedWords)
    }

    @Test
    fun bridgeConfig_alwaysForwardTrue_andDeadEndTrue() {
        val h = Harness()
        h.start(AiMatchSettings(rules = MatchRules(dueumReverse = false, allowArchaic = false).withBannedWord("바보")))
        val config = (h.fake.received.first() as StartMatch).config
        assertTrue(config.rules.dueumForward)
        assertFalse(config.rules.dueumReverse)
        assertTrue(config.rules.allowDeadEndWords)
        assertFalse(config.rules.allowArchaic)
        assertTrue(config.rules.allowDialect)
        assertEquals(listOf("바보"), config.bannedWords)
        assertEquals(listOf("metal"), config.bannedCategories)
    }

    @Test
    fun startConfig_toString_hidesBannedWords() {
        val c = AiMatchSettings(rules = MatchRules().withBannedWord("비밀단어")).toStartConfig(1uL)
        assertFalse(c.toString().contains("비밀단어"))
    }

    /** S1: 설정의 모든 조합(스위치 5개 × 카테고리 5개 × 난이도 4개)에서 정방향 true, 한방단어 true(ADR-0057) — JSON으로 확인. */
    @Test
    fun s1_everyCombination_forwardTrue_deadEndTrue() {
        val categoryCount = OptionalCategory.entries.size
        var count = 0
        for (bits in 0 until (1 shl (5 + categoryCount))) for (level in AiLevel.entries) {
            fun b(i: Int) = (bits shr i) and 1 == 1
            var rules = MatchRules(
                dueumReverse = b(0),
                allowDialect = b(1),
                allowNorthKorean = b(2),
                allowArchaic = b(3),
                allowOpendictOnly = b(4),
            )
            OptionalCategory.entries.forEachIndexed { i, c -> rules = rules.withCategory(c, b(5 + i)) }
            val h = Harness()
            h.start(AiMatchSettings(level = level, rules = rules))
            val json = WordChainJson.encodeCommand(h.fake.received.first())
            val config = Json.parseToJsonElement(json).jsonObject["config"]!!.jsonObject
            val r = config["rules"]!!.jsonObject
            assertTrue(r["dueum_forward"]!!.jsonPrimitive.boolean)
            assertTrue(r["allow_dead_end_words"]!!.jsonPrimitive.boolean)
            assertEquals(b(0), r["dueum_reverse"]!!.jsonPrimitive.boolean)
            val ids = config["banned_categories"]!!.jsonArray.map { it.jsonPrimitive.content }
            assertEquals(b(5 + OptionalCategory.Metal.ordinal), "metal" in ids)
            count++
        }
        assertEquals((1 shl (5 + categoryCount)) * AiLevel.entries.size, count)
    }

    /** S2: 설정 화면 값 → start_match JSON. */
    @Test
    fun s2_settingsToStartMatchJson() {
        val rules = MatchRules(dueumReverse = true, allowDialect = false, allowNorthKorean = true, allowArchaic = false, allowOpendictOnly = true)
            .withBannedWord("바보")
            .withCategory(OptionalCategory.Religion, true)
        val h = Harness()
        h.start(AiMatchSettings(rules = rules))
        val config = Json.parseToJsonElement(WordChainJson.encodeCommand(h.fake.received.first())).jsonObject["config"]!!.jsonObject
        val r = config["rules"]!!.jsonObject
        assertTrue(r["dueum_reverse"]!!.jsonPrimitive.boolean)
        assertFalse(r["allow_dialect"]!!.jsonPrimitive.boolean)
        assertTrue(r["allow_north_korean"]!!.jsonPrimitive.boolean)
        assertFalse(r["allow_archaic"]!!.jsonPrimitive.boolean)
        assertTrue(r["allow_opendict_only"]!!.jsonPrimitive.boolean)
        assertTrue(r["allow_dead_end_words"]!!.jsonPrimitive.boolean)
        assertEquals(listOf("바보"), config["banned_words"]!!.jsonArray.map { it.jsonPrimitive.content })
        assertEquals(listOf("religion", "metal"), config["banned_categories"]!!.jsonArray.map { it.jsonPrimitive.content })
        assertEquals("tank", config["battle_mode"]!!.jsonPrimitive.content)
    }

    /** ADR-0063: 난이도 넷, 순서 쉬움 < 보통 < 어려움 < 전문가, 기본 쉬움. */
    @Test
    fun levels_areFour_inOrder_defaultEasy() {
        assertEquals(listOf(AiLevel.Easy, AiLevel.Normal, AiLevel.Hard, AiLevel.Expert), AiLevel.entries.toList())
        assertEquals(AiLevel.Easy, AiMatchSettings().level)
        assertEquals(listOf("쉬움", "보통", "어려움", "전문가"), AiLevel.entries.map { GameText.levelName(it) })
    }

    /** 난이도 화면에서 고른 값 → start_match JSON의 ai_players[].level(ADR-0063 §6). */
    @Test
    fun chosenLevel_goesToStartMatchJson() {
        val expected = mapOf(AiLevel.Easy to "easy", AiLevel.Normal to "normal", AiLevel.Hard to "hard", AiLevel.Expert to "expert")
        for ((level, wire) in expected) {
            val h = Harness()
            h.start(AiMatchSettings(level = level))
            val config = Json.parseToJsonElement(WordChainJson.encodeCommand(h.fake.received.first())).jsonObject["config"]!!.jsonObject
            val ai = config["ai_players"]!!.jsonArray.single().jsonObject
            assertEquals(1, ai["player"]!!.jsonPrimitive.content.toInt())
            assertEquals(wire, ai["level"]!!.jsonPrimitive.content)
        }
    }

    /** 전문가 카드의 한 줄 설명만 있고(ADR-0063 §7), 어느 카드에도 점수가 없다(ADR-0064 §5). */
    @Test
    fun levelNotes_onlyExpert_noPoints() {
        assertEquals("이을 단어가 없는 단어(한방단어)도 써요", GameText.levelNote(AiLevel.Expert))
        for (l in listOf(AiLevel.Easy, AiLevel.Normal, AiLevel.Hard)) assertEquals(null, GameText.levelNote(l))
        for (l in AiLevel.entries) {
            val text = GameText.levelName(l) + (GameText.levelNote(l) ?: "")
            assertFalse(text.any { it.isDigit() })
            assertFalse(text.contains("경험치"))
        }
    }

    /** 사람이 첫 수에서 한방단어를 내면 거절되는 규칙은 그대로 — 앱은 늘 allow_dead_end_words: true(전문가에서도). */
    @Test
    fun expert_stillSendsDeadEndAllowed() {
        assertTrue(AiMatchSettings(level = AiLevel.Expert).toStartConfig(1uL).allowDeadEndWords)
    }
}
