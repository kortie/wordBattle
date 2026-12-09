package app.wordchain.bridge

import kotlinx.serialization.json.JsonArray
import kotlinx.serialization.json.JsonObject
import kotlinx.serialization.json.JsonPrimitive
import kotlinx.serialization.json.jsonArray
import kotlinx.serialization.json.jsonObject
import kotlinx.serialization.json.jsonPrimitive
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNull
import org.junit.Assert.assertThrows
import org.junit.Assert.assertTrue
import org.junit.Test

/** 계약의 모든 명령·이벤트·응답 예시를 Kotlin 브리지가 값 그대로 쓰고 읽는가(계약 §14.8, §14.9 "Kotlin 쓰기·읽기"). */
class WordChainJsonContractTest {
    private val commandExamples = ContractDoc.examples("\n## 4. 명령", "\n## 5. 이벤트")
    private val eventExamples = ContractDoc.examples("\n### 5.1 `match_started`", "\n### 5.9 응답 전체 예시")
    private val abi3StartMatch = ContractDoc.examples("\n### 14.2 `start_match`", "\n### 14.3")[0]
    private val abi4Examples = ContractDoc.examples("\n### 15.2 `\"expert\"`", "\n### 15.3")

    /** Kotlin은 `ai_players`를 늘 적는다. 예시에 없으면 `[]`를 더한 것이 기대값이다. */
    private fun withAiPlayers(command: JsonObject): JsonObject {
        val config = command["config"]?.jsonObject ?: return command
        if ("ai_players" in config) return command
        return JsonObject(command + ("config" to JsonObject(config + ("ai_players" to JsonArray(emptyList())))))
    }

    @Test
    fun everyCommandExampleRoundTripsWithTheSameJsonValue() {
        assertEquals("§4의 예시 수가 바뀌었다", 7, commandExamples.size)
        for (example in commandExamples + abi3StartMatch + abi4Examples[0]) {
            val command = WordChainJson.decodeCommand(example.toString())
            val written = ContractDoc.parse(WordChainJson.encodeCommand(command))
            assertEquals(withAiPlayers(example), written)
        }
        val types = commandExamples.map { it["type"]!!.jsonPrimitive.content }.toSet()
        assertEquals(setOf("start_match", "submit_word", "give_up_turn", "tick", "forfeit"), types)
    }

    @Test
    fun commandsAreWrittenWithEveryFieldAndSnakeCaseNames() {
        val written = WordChainJson.encodeCommand(StartMatch(MatchConfig(seed = 42u)))
        assertEquals(
            ContractDoc.parse(
                """{"type":"start_match","config":{"battle_mode":"tank","hits_to_win":3,"banned_words":[],
                |"banned_categories":[],"rules":{"dueum_forward":true,"dueum_reverse":false,
                |"allow_dead_end_words":true,"allow_dialect":true,"allow_north_korean":true,"allow_archaic":true,
                |"allow_opendict_only":true},"seed":42,"ai_players":[]}}""".trimMargin(),
            ),
            ContractDoc.parse(written),
        )
        assertEquals(
            """{"type":"submit_word","player":0,"word":" 차 표 "}""",
            WordChainJson.encodeCommand(SubmitWord(0, " 차 표 ")),
        )
        assertEquals("""{"type":"give_up_turn","player":1}""", WordChainJson.encodeCommand(GiveUpTurn(1)))
        assertEquals("""{"type":"tick","elapsed_ms":100}""", WordChainJson.encodeCommand(Tick(100)))
        assertEquals("""{"type":"forfeit","player":1}""", WordChainJson.encodeCommand(Forfeit(1)))
    }

    @Test
    fun aiSeatsAreWrittenAsInTheContract() {
        val command = StartMatch(MatchConfig(seed = 42u, aiPlayers = listOf(AiSeat(1, AiLevel.EASY))))
        assertEquals(abi3StartMatch, ContractDoc.parse(WordChainJson.encodeCommand(command)))
        val levels = listOf(
            AiLevel.EASY to "easy", AiLevel.NORMAL to "normal", AiLevel.HARD to "hard", AiLevel.EXPERT to "expert",
        )
        assertEquals(AiLevel.entries.toList(), levels.map { it.first })
        for ((level, name) in levels) {
            val text = WordChainJson.encodeCommand(StartMatch(MatchConfig(seed = 1u, aiPlayers = listOf(AiSeat(0, level)))))
            assertTrue(text, text.contains(""""ai_players":[{"player":0,"level":"$name"}]"""))
        }
    }

    /** 계약 §15.2: 전문가 자리가 든 `start_match`와 `dead_end`가 든 `word_accepted`. */
    @Test
    fun abi4ExpertSeatAndDeadEndAreWrittenAndReadAsInTheContract() {
        assertEquals("§15.2의 예시 수가 바뀌었다", 2, abi4Examples.size)
        val expert = StartMatch(
            MatchConfig(
                bannedCategories = listOf("metal"),
                seed = 42u,
                aiPlayers = listOf(AiSeat(1, AiLevel.EXPERT)),
            ),
        )
        assertEquals(abi4Examples[0], ContractDoc.parse(WordChainJson.encodeCommand(expert)))
        assertEquals(expert, WordChainJson.decodeCommand(abi4Examples[0].toString()))

        val deadEnd = WordChainJson.decodeEvent(abi4Examples[1].toString()) as WordAccepted
        assertEquals(WordAccepted(1, "알루미늄", listOf("늄", "윰"), 0, deadEnd = true), deadEnd)
        assertEquals(abi4Examples[1], ContractDoc.parse(WordChainJson.encodeEvent(deadEnd)))
        // 쓰기는 늘 `dead_end`를 적는다(기본값도 생략하지 않는다).
        assertTrue(WordChainJson.encodeEvent(WordAccepted(0, "차표", listOf("표"), 1)).contains(""""dead_end":false"""))
    }

    @Test
    fun seedBoundariesAreWrittenAndReadExactlyAsUnquotedIntegers() {
        val boundaries = listOf(ULong.MAX_VALUE to "18446744073709551615", 9007199254740993uL to "9007199254740993")
        val examples = commandExamples.filter { it["type"]!!.jsonPrimitive.content == "start_match" }
        assertEquals(3, examples.size)
        for ((index, boundary) in boundaries.withIndex()) {
            val (seed, digits) = boundary
            // 읽기: 문서의 경계 예시
            val read = WordChainJson.decodeCommand(examples[index + 1].toString()) as StartMatch
            assertEquals(seed, read.config.seed)
            // 쓰기: 따옴표 없는 정수, 지수·소수점 없음
            val written = WordChainJson.encodeCommand(StartMatch(MatchConfig(seed = seed)))
            assertTrue(written, written.contains(""""seed":$digits,"""))
            assertEquals(seed, (WordChainJson.decodeCommand(written) as StartMatch).config.seed)
        }
        assertTrue(WordChainJson.encodeCommand(StartMatch(MatchConfig(seed = 0u))).contains(""""seed":0,"""))
    }

    @Test
    fun everyEventExampleRoundTripsWithTheSameJsonValue() {
        // §5.1~§5.8: 1 + 1 + 12 + 1 + 1 + 1 + 3 + 2
        assertEquals("§5의 이벤트 예시 수가 바뀌었다", 22, eventExamples.size)
        val ignoredByAi = ContractDoc.examples("\n### 14.3 `command_ignored`", "\n### 14.4")[0]
        for (example in eventExamples + ignoredByAi) {
            val event = WordChainJson.decodeEvent(example.toString())
            assertEquals(example, ContractDoc.parse(WordChainJson.encodeEvent(event)))
        }
        val types = eventExamples.map { it["type"]!!.jsonPrimitive.content }.toSet()
        assertEquals(
            setOf(
                "match_started", "word_accepted", "word_rejected", "timer_warning",
                "attack_hit", "round_reset", "match_ended", "command_ignored",
            ),
            types,
        )
    }

    @Test
    fun allElevenRejectReasonsAndThreeIgnoreReasonsAreRead() {
        val reasons = eventExamples
            .filter { it["type"]!!.jsonPrimitive.content == "word_rejected" }
            .map { (WordChainJson.decodeEvent(it.toString()) as WordRejected).reason }
        assertEquals(RejectReason.entries.toSet(), reasons.toSet())
        assertEquals(11, RejectReason.entries.size)
        // 선언 순서 = 판정 순서 = 문서의 예시 순서
        assertEquals(RejectReason.entries.toList(), reasons.distinct())

        val ignored = listOf("not_your_turn", "no_match_in_progress", "ai_controlled").map {
            (WordChainJson.decodeEvent("""{"type":"command_ignored","player":1,"reason":"$it"}""") as CommandIgnored).reason
        }
        assertEquals(IgnoreReason.entries.toList(), ignored)
    }

    @Test
    fun nullableFieldsAreReadAsNull() {
        val rejected = WordChainJson.decodeEvent(
            """{"type":"word_rejected","player":0,"reason":"banned_word","word":null}""",
        ) as WordRejected
        assertNull(rejected.word)
        val ended = WordChainJson.decodeEvent(
            """{"type":"match_ended","winner":null,"reason":"no_start_word","hits":[1,1]}""",
        ) as MatchEnded
        assertNull(ended.winner)
        assertEquals(listOf(1, 1), ended.hits)
    }

    @Test
    fun fullResponseExamplesAreRead() {
        val examples = ContractDoc.examples("\n### 5.9 응답 전체 예시", "\n## 6. 오류 응답")
        assertEquals(9, examples.size)
        for (example in examples) {
            val response = WordChainJson.parseResponse(example.toString())
            val events = example["events"]!!.jsonArray
            assertEquals(events.size, response.events.size)
            for ((index, event) in response.events.withIndex()) {
                assertEquals(events[index], ContractDoc.parse(WordChainJson.encodeEvent(event)))
            }
            if (example["timer"] is JsonPrimitive) assertNull(response.timer) else {
                val timer = example["timer"]!!.jsonObject
                assertEquals(timer["player"]!!.jsonPrimitive.content.toInt(), response.timer!!.player)
                assertEquals(timer["remaining_ms"]!!.jsonPrimitive.content.toLong(), response.timer!!.remainingMs)
                assertEquals(timer["limit_ms"]!!.jsonPrimitive.content.toLong(), response.timer!!.limitMs)
            }
        }
        // 시간 초과 → 타격 → 라운드 리셋이 한 응답에
        val reset = WordChainJson.parseResponse(examples[6].toString())
        assertEquals(
            listOf(
                AttackHit(0, 1, listOf(1, 0), HitCause.TIMEOUT),
                RoundReset(2, 1, "녹차", listOf("차")),
            ),
            reset.events,
        )
        assertEquals(TurnTimer(1, 30_000, 30_000), reset.timer)
    }

    @Test
    fun aiMovesInATickResponseAreReadLikeAnyOtherEvents() {
        val examples = ContractDoc.examples("\n### 14.4 AI의 수", "\n### 14.5")
        assertEquals(2, examples.size)
        val moved = WordChainJson.parseResponse(examples[0].toString())
        assertEquals(listOf(WordAccepted(1, "차표", listOf("표"), 0)), moved.events)
        val gaveUp = WordChainJson.parseResponse(examples[1].toString())
        assertEquals(
            listOf(AttackHit(0, 1, listOf(1, 0), HitCause.GAVE_UP), RoundReset(2, 1, "나무", listOf("무"))),
            gaveUp.events,
        )
    }

    @Test
    fun errorResponsesBecomeExceptionsWithTheCode() {
        val section3 = ContractDoc.examples("\n## 3. 응답 형식", "\n### 3.1")[1]
        val invalid = assertThrows(WordChainEngineException::class.java) {
            WordChainJson.parseResponse(section3.toString())
        }
        assertEquals(WordChainErrorCodes.INVALID_COMMAND, invalid.code)
        assertFalse(invalid.engineUnusable)

        assertThrows(NoStartWordException::class.java) {
            WordChainJson.parseResponse("""{"ok":false,"error":{"code":"no_start_word","message":"m"}}""")
        }
        for (code in listOf("internal_error", "engine_poisoned")) {
            val e = assertThrows(WordChainEngineException::class.java) {
                WordChainJson.parseResponse("""{"ok":false,"error":{"code":"$code","message":"m"}}""")
            }
            assertTrue(e.engineUnusable)
        }
        // 모르는 code는 닫지 않는다: 일반 오류로 읽힌다.
        val unknown = assertThrows(WordChainEngineException::class.java) {
            WordChainJson.parseResponse("""{"ok":false,"error":{"code":"brand_new_code","message":"m"}}""")
        }
        assertEquals("brand_new_code", unknown.code)
    }

    @Test
    fun anythingOutsideTheContractIsAProtocolErrorThatDoesNotQuoteTheResponse() {
        val secret = "비밀단어"
        val bad = listOf(
            // 모르는 type
            """{"ok":true,"events":[{"type":"dance","word":"$secret"}],"timer":null}""",
            // 모르는 열거 값
            """{"ok":true,"events":[{"type":"word_rejected","player":0,"reason":"rude","word":"$secret"}],"timer":null}""",
            """{"ok":true,"events":[{"type":"command_ignored","player":0,"reason":"sleeping"}],"timer":null}""",
            // 모르는 필드
            """{"ok":true,"events":[{"type":"word_accepted","player":0,"word":"$secret","next_chars":["어"],"next_player":1,"extra":1}],"timer":null}""",
            """{"ok":true,"events":[],"timer":null,"extra":"$secret"}""",
            // 빠진 필드(null이 올 수 있는 필드도 생략은 안 된다)
            """{"ok":true,"events":[{"type":"word_rejected","player":0,"reason":"too_short"}],"timer":null}""",
            """{"ok":true,"events":[]}""",
            """{"ok":true,"timer":null}""",
            // 형이 다름
            """{"ok":"true","events":[],"timer":null}""",
            """{"ok":true,"events":[{"type":"timer_warning","player":0,"remaining_ms":"soon"}],"timer":null}""",
            // 주의: kotlinx-serialization-json은 따옴표 친 숫자("0")를 정수로 받아들인다. 그 경우는 여기서 걸러지지 않는다.
            // 자리 번호가 0·1이 아님
            """{"ok":true,"events":[{"type":"word_accepted","player":2,"word":"$secret","next_chars":["어"],"next_player":1}],"timer":null}""",
            """{"ok":true,"events":[],"timer":{"player":7,"remaining_ms":1,"limit_ms":30000}}""",
            // dead_end의 형이 다름
            """{"ok":true,"events":[{"type":"word_accepted","player":0,"word":"$secret","next_chars":["어"],"next_player":1,"dead_end":"yes"}],"timer":null}""",
            // hits는 두 칸
            """{"ok":true,"events":[{"type":"match_ended","winner":0,"reason":"forfeit","hits":[1]}],"timer":null}""",
            // 깨진 JSON, 객체가 아님, ok 없음
            """{"ok":true,"events":[""",
            """[]""",
            """{"events":[],"timer":null}""",
            """{"ok":false}""",
            """{"ok":false,"error":{"code":"x"}}""",
        )
        for (text in bad) {
            val e = assertThrows(text, WordChainProtocolException::class.java) { WordChainJson.parseResponse(text) }
            assertFalse(e.message, e.message!!.contains(secret))
            assertNull(e.cause)
        }
    }

    @Test
    fun commandsRejectValuesOutsideTheContractTypes() {
        assertThrows(IllegalArgumentException::class.java) { SubmitWord(2, "차표") }
        assertThrows(IllegalArgumentException::class.java) { GiveUpTurn(-1) }
        assertThrows(IllegalArgumentException::class.java) { Forfeit(2) }
        assertThrows(IllegalArgumentException::class.java) { Tick(-1) }
        assertThrows(IllegalArgumentException::class.java) { AiSeat(2, AiLevel.EASY) }
    }

    @Test
    fun wordsBannedWordsAndSeedsStayOutOfToString() {
        val submit = SubmitWord(0, "비밀단어").toString()
        assertFalse(submit, submit.contains("비밀단어"))
        val config = MatchConfig(bannedWords = listOf("금지된말"), seed = 987654321u).toString()
        assertFalse(config, config.contains("금지된말"))
        assertFalse(config, config.contains("987654321"))
        assertFalse(StartMatch(MatchConfig(bannedWords = listOf("금지된말"), seed = 1u)).toString().contains("금지된말"))
    }

    @Test
    fun androidDefaultsAreTheFixedValuesOfTheContract() {
        val config = MatchConfig(seed = 1u)
        assertEquals(BattleMode.TANK, config.battleMode)
        assertEquals(3, config.hitsToWin)
        assertTrue("한방단어는 첫 수만 금지 — 앱은 늘 허용으로 보냄(ADR-0057)", config.rules.allowDeadEndWords)
        assertTrue(config.rules.dueumForward)
        assertFalse(config.rules.dueumReverse)
        assertTrue(config.bannedCategories.isEmpty())
        assertTrue(config.aiPlayers.isEmpty())
    }
}
