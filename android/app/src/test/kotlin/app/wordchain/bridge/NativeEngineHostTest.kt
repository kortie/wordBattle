package app.wordchain.bridge

import java.io.File
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNotEquals
import org.junit.Assert.assertNotNull
import org.junit.Assert.assertNull
import org.junit.Assert.assertThrows
import org.junit.Assert.assertTrue
import org.junit.Assume.assumeTrue
import org.junit.BeforeClass
import org.junit.Test

/**
 * JNI 왕복(계약 §14.9·§15.4): 개발 PC용 `libwordchain_jni.so`를 JVM에 불러 실제 JNI 함수 5개를 부른다.
 *
 * 준비: `./scripts/build-native.sh host`. 라이브러리가 없으면 이 시험은 **건너뛴다**(실패가 아니다).
 * - 라이브러리: 시스템 속성 `wordchain.jni.hostLib` → 환경 변수 `WORDCHAIN_JNI_HOST_LIB` →
 *   `core/target/ffi-release/libwordchain_jni.so`
 * - 사전: 환경 변수 `WORDCHAIN_DICT_DB` → `android/app/src/main/assets/dict/words.sqlite` →
 *   `unity/.../StreamingAssets/dict/words.sqlite`. 없으면 사전이 필요한 시험만 건너뛴다.
 */
class NativeEngineHostTest {
    companion object {
        private fun firstExisting(vararg paths: String?): File? =
            paths.filterNotNull().filter { it.isNotEmpty() }.map(::File).firstOrNull { it.isFile }

        private val hostLib: File? = firstExisting(
            System.getProperty("wordchain.jni.hostLib"),
            System.getenv("WORDCHAIN_JNI_HOST_LIB"),
            "../../core/target/ffi-release/libwordchain_jni.so",
        )
        private val dictDb: File? = firstExisting(
            System.getenv("WORDCHAIN_DICT_DB"),
            "src/main/assets/dict/words.sqlite",
            "../../unity/WordChainBattle/Assets/StreamingAssets/dict/words.sqlite",
        )

        @JvmStatic
        @BeforeClass
        fun loadHostLibrary() {
            assumeTrue("host libwordchain_jni.so not built (./scripts/build-native.sh host)", hostLib != null)
            WordChainNative.ensureLoaded { System.load(hostLib!!.absolutePath) }
        }
    }

    private fun errorCode(json: ByteArray?): String {
        assertNotNull(json)
        return assertThrows(WordChainEngineException::class.java) {
            WordChainJson.parseResponse(String(json!!, Charsets.UTF_8))
        }.code
    }

    private fun startMatch(seed: ULong = 42u) = StartMatch(MatchConfig(seed = seed))

    @Test
    fun abiVersionMatchesTheKotlinConstant() {
        assertEquals(WordChainNative.EXPECTED_ABI_VERSION, NativeEngine.nativeAbiVersion())
        assertEquals(4, WordChainNative.EXPECTED_ABI_VERSION)
    }

    /** 계약 §15.3: 요청 예시 → 응답 예시(글자 그대로). 사전·엔진 없이 된다. */
    @Test
    fun progressApplyRoundTripsTheDocumentedExamplesWithoutAnEngine() {
        val examples = ContractDoc.examples("\n### 15.3 `wc_progress_apply`", "\n### 15.4")
        assertEquals(4, examples.size)
        for (pair in examples.chunked(2)) {
            val raw = NativeEngine.nativeProgressApply(pair[0].toString().toByteArray(Charsets.UTF_8))
            assertEquals(pair[1], ContractDoc.parse(String(raw!!, Charsets.UTF_8)))
        }
        val calculator = WordChainNative.progressCalculator()
        val win = ProgressRequest(120, ProgressMatchResult(ProgressOpponent.AI_HARD, ProgressEndKind.HITS_REACHED, true, 6))
        assertEquals(ProgressResponse(47, false, 167, 3, 67, 80, false), calculator.progressApply(win))
        assertEquals(ProgressResponse(0, false, 167, 3, 67, 80, false), calculator.progressApply(ProgressRequest(167, null)))
        // 그만하기는 0(Rust가 정한다)
        val quit = win.copy(result = win.result!!.copy(end = ProgressEndKind.FORFEIT))
        assertEquals(0, calculator.progressApply(quit).gained)
    }

    @Test
    fun progressApplyErrorsAreErrorResponses() {
        fun code(bytes: ByteArray): String = assertThrows(WordChainEngineException::class.java) {
            WordChainJson.parseProgressResponse(String(NativeEngine.nativeProgressApply(bytes)!!, Charsets.UTF_8))
        }.code
        assertEquals(WordChainErrorCodes.INVALID_COMMAND, code("{\"total_xp\":1,\u0000\"result\":null}".toByteArray()))
        assertEquals(WordChainErrorCodes.INVALID_COMMAND, code("""{"total_xp":-1,"result":null}""".toByteArray()))
        assertEquals(WordChainErrorCodes.INVALID_COMMAND, code("""{"total_xp":1,"result":null,"extra":1}""".toByteArray()))
        val unknownOpponent = """{"total_xp":1,"result":{"opponent":"boss","end":"hits_reached","won":true,"accepted_words":1}}"""
        assertEquals(WordChainErrorCodes.INVALID_COMMAND, code(unknownOpponent.toByteArray()))
        assertEquals(WordChainErrorCodes.INVALID_UTF8, code(byteArrayOf(0x7b, -1, 0x7d)))
        assertEquals(WordChainErrorCodes.INVALID_JSON, code("{".toByteArray()))
    }

    @Test
    fun aMissingDictionaryComesBackThroughOutError() {
        val outError = arrayOfNulls<ByteArray>(1)
        val handle = NativeEngine.nativeEngineNew("/no/such/폴더/words.sqlite".toByteArray(Charsets.UTF_8), outError)
        assertEquals(0L, handle)
        assertEquals(WordChainErrorCodes.DICT_OPEN_FAILED, errorCode(outError[0]))

        val e = assertThrows(WordChainEngineException::class.java) {
            WordChainNative.openEngine(File("/no/such/폴더/words.sqlite"))
        }
        assertEquals(WordChainErrorCodes.DICT_OPEN_FAILED, e.code)
    }

    @Test
    fun aPathWithNulIsInvalidCommandAndAnEmptyOutErrorArrayDoesNotThrow() {
        val outError = arrayOfNulls<ByteArray>(1)
        assertEquals(0L, NativeEngine.nativeEngineNew(byteArrayOf(0x2f, 0x00, 0x61), outError))
        assertEquals(WordChainErrorCodes.INVALID_COMMAND, errorCode(outError[0]))
        // 길이 0인 배열: 오류 내용은 버려지고 예외는 없다.
        assertEquals(0L, NativeEngine.nativeEngineNew(byteArrayOf(0x2f, 0x00, 0x61), arrayOfNulls(0)))
    }

    @Test
    fun aZeroHandleIsAnErrorResponseAndFreeingItDoesNothing() {
        val response = NativeEngine.nativeEngineApply(0L, """{"type":"tick","elapsed_ms":1}""".toByteArray())
        assertEquals(WordChainErrorCodes.NULL_POINTER, errorCode(response))
        NativeEngine.nativeEngineFree(0L)
    }

    @Test
    fun aFullRoundTripAgainstTheRealDictionary() {
        assumeTrue("dictionary DB not found", dictDb != null)
        WordChainNative.openEngine(dictDb!!).use { engine ->
            // 대결 전: 타이머 없음
            assertEquals(EngineResponse(emptyList(), null), engine.apply(Tick(0)))

            val started = engine.apply(startMatch())
            val match = started.events.single() as MatchStarted
            assertEquals(3, match.hitsToWin)
            assertTrue(match.startWord.all { it in '가'..'힣' })
            assertTrue(match.nextChars.isNotEmpty())
            assertEquals(match.firstPlayer, started.timer!!.player)
            assertEquals(started.timer!!.limitMs, started.timer!!.remainingMs)

            // 차례가 아닌 자리
            val other = 1 - match.firstPlayer
            assertEquals(
                listOf<WordChainEvent>(CommandIgnored(other, IgnoreReason.NOT_YOUR_TURN)),
                engine.apply(SubmitWord(other, "아무말")).events,
            )
            // 거절: 한글이 아님 → 단어는 null
            assertEquals(
                listOf<WordChainEvent>(WordRejected(match.firstPlayer, RejectReason.INVALID_INPUT, null)),
                engine.apply(SubmitWord(match.firstPlayer, "abc")).events,
            )
            // 시간이 흐른다
            val ticked = engine.apply(Tick(250))
            assertTrue(ticked.events.isEmpty())
            assertEquals(started.timer!!.limitMs - 250, ticked.timer!!.remainingMs)
            // '모르겠어요' → 타격 → 라운드 리셋
            val gaveUp = engine.apply(GiveUpTurn(match.firstPlayer)).events
            assertEquals(AttackHit(other, match.firstPlayer, if (other == 0) listOf(1, 0) else listOf(0, 1), HitCause.GAVE_UP), gaveUp[0])
            assertEquals(2L, (gaveUp[1] as RoundReset).round)
            // 기권
            val ended = engine.apply(Forfeit(0)).events.single() as MatchEnded
            assertEquals(MatchEndReason.FORFEIT, ended.reason)
            assertEquals(1, ended.winner)

            // 같은 seed → 같은 시작
            assertEquals(match, engine.apply(startMatch()).events.single())
            // u64 경계 seed가 엔진까지 그대로 간다(오류가 아니다)
            assertTrue(engine.apply(startMatch(ULong.MAX_VALUE)).events.single() is MatchStarted)
            assertTrue(engine.apply(startMatch(9007199254740993uL)).events.single() is MatchStarted)
        }
    }

    /** 계약 §14.3·§14.4: AI 자리로 온 명령은 무시되고, AI의 수는 `tick`의 응답으로 온다(실제 사전). */
    @Test
    fun anAiSeatMovesThroughTickResponsesAndRefusesOutsideCommands() {
        assumeTrue("dictionary DB not found", dictDb != null)
        WordChainNative.openEngine(dictDb!!).use { engine ->
            val ai = 1
            // 선공이 AI인 seed를 찾는다(선공은 seed로 정해진다).
            val seed = (0uL..63uL).first { candidate ->
                val config = MatchConfig(seed = candidate, aiPlayers = listOf(AiSeat(ai, AiLevel.HARD)))
                (engine.apply(StartMatch(config)).events.single() as MatchStarted).firstPlayer == ai
            }
            val config = MatchConfig(seed = seed, aiPlayers = listOf(AiSeat(ai, AiLevel.HARD)))
            // AI가 있어도 첫 선공·시작 단어는 같은 seed의 AI 없는 대결과 같다.
            val withoutAi = engine.apply(StartMatch(MatchConfig(seed = seed))).events.single()
            assertEquals(withoutAi, engine.apply(StartMatch(config)).events.single())

            for (command in listOf(SubmitWord(ai, "아무말"), GiveUpTurn(ai), Forfeit(ai))) {
                assertEquals(
                    listOf<WordChainEvent>(CommandIgnored(ai, IgnoreReason.AI_CONTROLLED)),
                    engine.apply(command).events,
                )
            }

            // 250ms씩 15초 안에 AI가 둔다. 그 전에는 이벤트가 없다(timer_warning도 없다).
            var moved: EngineResponse? = null
            repeat(60) {
                if (moved == null) {
                    val response = engine.apply(Tick(250))
                    if (response.events.isNotEmpty()) moved = response else assertEquals(ai, response.timer!!.player)
                }
            }
            val events = moved!!.events
            when (val first = events.first()) {
                is WordAccepted -> {
                    assertEquals(ai, first.player)
                    assertEquals(1 - ai, first.nextPlayer)
                    assertEquals(1, events.size)
                    assertEquals(1 - ai, moved!!.timer!!.player)
                }
                is AttackHit -> {
                    assertEquals(ai, first.defender)
                    assertEquals(HitCause.GAVE_UP, first.cause)
                }
                else -> throw AssertionError("unexpected event type in the AI's tick response")
            }
            assertEquals(moved!!.timer!!.limitMs, moved!!.timer!!.remainingMs)
        }
    }

    @Test
    fun nulInACommandIsInvalidCommandAndTheEngineStaysUsable() {
        assumeTrue("dictionary DB not found", dictDb != null)
        val outError = arrayOfNulls<ByteArray>(1)
        val handle = NativeEngine.nativeEngineNew(dictDb!!.absolutePath.toByteArray(Charsets.UTF_8), outError)
        assertNotEquals(0L, handle)
        assertNull(outError[0])
        try {
            val withNul = "{\"type\":\"submit_word\",\"player\":0,\"word\":\"차\u0000표\"}".toByteArray(Charsets.UTF_8)
            assertEquals(WordChainErrorCodes.INVALID_COMMAND, errorCode(NativeEngine.nativeEngineApply(handle, withNul)))
            assertEquals(WordChainErrorCodes.INVALID_UTF8, errorCode(NativeEngine.nativeEngineApply(handle, byteArrayOf(0x7b, -1, 0x7d))))
            assertEquals(WordChainErrorCodes.INVALID_JSON, errorCode(NativeEngine.nativeEngineApply(handle, "{".toByteArray())))
            val ok = NativeEngine.nativeEngineApply(handle, """{"type":"tick","elapsed_ms":0}""".toByteArray())
            assertEquals(EngineResponse(emptyList(), null), WordChainJson.parseResponse(String(ok!!, Charsets.UTF_8)))
        } finally {
            NativeEngine.nativeEngineFree(handle)
        }
    }

    @Test
    fun aClosedEngineRefusesCommandsAndCloseIsIdempotent() {
        assumeTrue("dictionary DB not found", dictDb != null)
        val engine = WordChainNative.openEngine(dictDb!!)
        engine.close()
        engine.close()
        assertThrows(IllegalStateException::class.java) { engine.apply(Tick(1)) }
    }
}
