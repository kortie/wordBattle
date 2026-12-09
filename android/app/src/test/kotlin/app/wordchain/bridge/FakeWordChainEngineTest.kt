package app.wordchain.bridge

import org.junit.Assert.assertEquals
import org.junit.Assert.assertThrows
import org.junit.Assert.assertTrue
import org.junit.Test

class FakeWordChainEngineTest {
    private val timer = TurnTimer(0, 30_000, 30_000)

    @Test
    fun scriptedResponsesComeBackInOrderAndCommandsAreRecorded() {
        val started = MatchStarted(0, "기차", listOf("차"), 3)
        val accepted = WordAccepted(0, "차표", listOf("표"), 1)
        val engine = FakeWordChainEngine()
            .enqueue(timer, started)
            .enqueue(TurnTimer(1, 30_000, 30_000), accepted)
        val start = StartMatch(MatchConfig(seed = 42u))

        assertEquals(EngineResponse(listOf(started), timer), engine.apply(start))
        assertEquals(listOf<WordChainEvent>(accepted), engine.apply(SubmitWord(0, "차표")).events)
        assertEquals(listOf(start, SubmitWord(0, "차표")), engine.received)
        assertEquals(0, engine.pending)
    }

    @Test
    fun ticksAreAnsweredWithTheLastTimerUnlessScripted() {
        val engine = FakeWordChainEngine().enqueue(timer, MatchStarted(0, "기차", listOf("차"), 3))
        assertEquals(EngineResponse(emptyList(), null), engine.apply(Tick(100)))
        engine.apply(StartMatch(MatchConfig(seed = 1u)))
        assertEquals(EngineResponse(emptyList(), timer), engine.apply(Tick(100)))

        // AI의 수는 tick의 응답으로 온다: 대본으로 넣는다.
        engine.autoAnswerTicks = false
        engine.enqueueJson(
            """{"ok":true,"events":[{"type":"word_accepted","player":1,"word":"차표","next_chars":["표"],"next_player":0,"dead_end":false}],"timer":{"player":0,"remaining_ms":30000,"limit_ms":30000}}""",
        )
        assertEquals(listOf<WordChainEvent>(WordAccepted(1, "차표", listOf("표"), 0)), engine.apply(Tick(100)).events)
    }

    @Test
    fun scriptedErrorsThrowTheSameExceptionsAsTheRealBridge() {
        val engine = FakeWordChainEngine()
            .enqueueError(WordChainErrorCodes.NO_START_WORD)
            .enqueueError(WordChainErrorCodes.INTERNAL_ERROR)
            .enqueueJson("""{"ok":false,"error":{"code":"invalid_config","message":"m"}}""")
        assertThrows(NoStartWordException::class.java) { engine.apply(StartMatch(MatchConfig(seed = 1u))) }
        assertTrue(assertThrows(WordChainEngineException::class.java) { engine.apply(GiveUpTurn(0)) }.engineUnusable)
        assertEquals(
            WordChainErrorCodes.INVALID_CONFIG,
            assertThrows(WordChainEngineException::class.java) { engine.apply(GiveUpTurn(0)) }.code,
        )
    }

    @Test
    fun progressRequestsAreAnsweredFromTheirOwnScriptAndRecorded() {
        val engine = FakeWordChainEngine()
        val response = ProgressResponse(47, false, 167, 3, 67, 80, false)
        engine.progress.enqueue(response)
            .enqueueError(WordChainErrorCodes.INVALID_COMMAND)
        val request = ProgressRequest(120, ProgressMatchResult(ProgressOpponent.AI_HARD, ProgressEndKind.HITS_REACHED, true, 6))

        assertEquals(response, engine.progressApply(request))
        assertEquals(
            WordChainErrorCodes.INVALID_COMMAND,
            assertThrows(WordChainEngineException::class.java) { engine.progressApply(ProgressRequest(0, null)) }.code,
        )
        assertEquals(listOf(request, ProgressRequest(0, null)), engine.progress.received)
        // 엔진 명령의 대본과는 따로다.
        assertTrue(engine.received.isEmpty())
        assertThrows(IllegalStateException::class.java) { engine.progressApply(request) }
    }

    @Test
    fun anEmptyScriptAndAClosedEngineAreErrors() {
        val engine = FakeWordChainEngine()
        assertThrows(IllegalStateException::class.java) { engine.apply(GiveUpTurn(0)) }
        engine.close()
        engine.close()
        assertTrue(engine.isClosed)
        assertThrows(IllegalStateException::class.java) { engine.apply(Tick(1)) }
    }
}
