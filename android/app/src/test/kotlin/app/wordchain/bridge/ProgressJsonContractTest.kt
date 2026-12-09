package app.wordchain.bridge

import org.junit.Assert.assertEquals
import org.junit.Assert.assertNull
import org.junit.Assert.assertThrows
import org.junit.Test

/** 경험치 요청·응답(계약 §15.3)을 Kotlin 브리지가 문서 그대로 쓰고 읽는가. 계산은 하지 않는다. */
class ProgressJsonContractTest {
    private val examples = ContractDoc.examples("\n### 15.3 `wc_progress_apply`", "\n### 15.4")

    private val win = ProgressRequest(
        120,
        ProgressMatchResult(ProgressOpponent.AI_HARD, ProgressEndKind.HITS_REACHED, won = true, acceptedWords = 6),
    )

    @Test
    fun requestsAreWrittenAsInTheContract() {
        assertEquals("§15.3의 예시 수가 바뀌었다", 4, examples.size)
        assertEquals(examples[0], ContractDoc.parse(WordChainJson.encodeProgressRequest(win)))
        // result가 null이어도 필드를 적는다.
        assertEquals(examples[2], ContractDoc.parse(WordChainJson.encodeProgressRequest(ProgressRequest(167, null))))
    }

    @Test
    fun responsesAreReadAsInTheContract() {
        assertEquals(ProgressResponse(47, false, 167, 3, 67, 80, false), WordChainJson.parseProgressResponse(examples[1].toString()))
        assertEquals(ProgressResponse(0, false, 167, 3, 67, 80, false), WordChainJson.parseProgressResponse(examples[3].toString()))
    }

    @Test
    fun everyOpponentAndEndNameIsWritten() {
        val opponents = mapOf(
            ProgressOpponent.AI_EASY to "ai_easy", ProgressOpponent.AI_NORMAL to "ai_normal",
            ProgressOpponent.AI_HARD to "ai_hard", ProgressOpponent.AI_EXPERT to "ai_expert",
            ProgressOpponent.NEARBY to "nearby",
        )
        assertEquals(ProgressOpponent.entries.toSet(), opponents.keys)
        for ((opponent, name) in opponents) {
            val text = WordChainJson.encodeProgressRequest(ProgressRequest(0, win.result!!.copy(opponent = opponent)))
            assertEquals(true, text.contains(""""opponent":"$name""""))
        }
        val ends = mapOf(
            ProgressEndKind.HITS_REACHED to "hits_reached", ProgressEndKind.FORFEIT to "forfeit",
            ProgressEndKind.NO_START_WORD to "no_start_word", ProgressEndKind.DISCONNECTED to "disconnected",
        )
        assertEquals(ProgressEndKind.entries.toSet(), ends.keys)
        for ((end, name) in ends) {
            val text = WordChainJson.encodeProgressRequest(ProgressRequest(0, win.result!!.copy(end = end)))
            assertEquals(true, text.contains(""""end":"$name""""))
        }
        // 이름 짝짓기(계산이 아니다)
        assertEquals(ProgressOpponent.AI_EXPERT, ProgressOpponent.of(AiLevel.EXPERT))
        assertEquals(ProgressEndKind.FORFEIT, ProgressEndKind.of(MatchEndReason.FORFEIT))
    }

    @Test
    fun errorResponsesBecomeExceptionsWithTheCode() {
        val e = assertThrows(WordChainEngineException::class.java) {
            WordChainJson.parseProgressResponse("""{"ok":false,"error":{"code":"invalid_command","message":"m"}}""")
        }
        assertEquals(WordChainErrorCodes.INVALID_COMMAND, e.code)
    }

    @Test
    fun anythingOutsideTheContractIsAProtocolError() {
        val bad = listOf(
            """{"ok":true,"gained":47,"leveled_up":false,"total_xp":167,"level":3,"level_xp":67,"level_xp_needed":80}""",
            """{"ok":true,"gained":47,"leveled_up":false,"total_xp":167,"level":3,"level_xp":67,"level_xp_needed":80,"max_level":false,"extra":1}""",
            """{"ok":true,"gained":"47","leveled_up":false,"total_xp":167,"level":3,"level_xp":67,"level_xp_needed":80,"max_level":"no"}""",
            """{"gained":0}""",
            """[]""",
            """{"ok":true""",
        )
        for (text in bad) {
            val e = assertThrows(text, WordChainProtocolException::class.java) { WordChainJson.parseProgressResponse(text) }
            assertNull(e.cause)
        }
    }

    @Test
    fun negativeValuesCannotBeBuilt() {
        assertThrows(IllegalArgumentException::class.java) { ProgressRequest(-1, null) }
        assertThrows(IllegalArgumentException::class.java) { win.result!!.copy(acceptedWords = -1) }
    }
}
