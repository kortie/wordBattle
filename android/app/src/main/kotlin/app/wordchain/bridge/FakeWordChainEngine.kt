// 가짜 엔진 (docs/ffi-contract.md §11 "가짜 엔진"). 네이티브 라이브러리 없이 화면·흐름을 JVM 단위 시험과
// 미리보기에서 돌릴 수 있게 한다. 판정을 흉내 내지 않는다: 미리 넣어 둔 응답을 순서대로 돌려줄 뿐이다.
package app.wordchain.bridge

/**
 * 대본대로 응답하는 [WordChainEngine].
 *
 * ```
 * val engine = FakeWordChainEngine()
 *     .enqueue(TurnTimer(0, 30_000, 30_000), MatchStarted(0, "기차", listOf("차"), 3))
 *     .enqueue(TurnTimer(1, 30_000, 30_000), WordAccepted(0, "차표", listOf("표"), 1))
 * engine.apply(StartMatch(MatchConfig(seed = 42u)))
 * engine.apply(SubmitWord(0, "차표"))
 * ```
 *
 * 한 스레드에서 쓰는 것을 전제로 한다(잠금 없음).
 */
class FakeWordChainEngine : WordChainEngine {
    private val script = ArrayDeque<() -> EngineResponse>()
    private val receivedCommands = mutableListOf<WordChainCommand>()
    private var lastTimer: TurnTimer? = null

    /** 받은 명령 전부, 받은 순서대로([Tick] 포함). */
    val received: List<WordChainCommand> get() = receivedCommands

    /** 아직 돌려주지 않은 응답 수. */
    val pending: Int get() = script.size

    /** 경험치 요청([progressApply])에 답하는 대본. 응답은 여기에 넣는다(`fake.progress.enqueue(…)`). */
    val progress: FakeProgressCalculator = FakeProgressCalculator()

    /** [close]가 불렸는가. */
    var isClosed: Boolean = false
        private set

    /**
     * 참이면 [Tick]은 대본을 쓰지 않고 "이벤트 없음 + 마지막 타이머"로 답한다(기본값).
     * tick의 결과(시간 경고, 시간 초과, **AI의 수**)를 시험하려면 거짓으로 두고 응답을 넣는다.
     */
    var autoAnswerTicks: Boolean = true

    /** 다음 명령에 돌려줄 응답을 넣는다. */
    fun enqueue(response: EngineResponse): FakeWordChainEngine {
        script.addLast { response }
        return this
    }

    /** 타이머와 이벤트로 응답을 넣는다. */
    fun enqueue(timer: TurnTimer?, vararg events: WordChainEvent): FakeWordChainEngine =
        enqueue(EngineResponse(events.toList(), timer))

    /**
     * 계약 문서의 응답 JSON(§3, §5.9, §6, §14.4)을 그대로 넣는다. 실제 브리지와 같은 코드로 읽으므로
     * `ok:false`면 그 차례에 같은 예외가 난다.
     */
    fun enqueueJson(responseJson: String): FakeWordChainEngine {
        script.addLast { WordChainJson.parseResponse(responseJson) }
        return this
    }

    /** 다음 명령에서 오류 응답(계약 §6)을 받은 것처럼 예외를 던진다. */
    fun enqueueError(code: String, message: String = "fake error"): FakeWordChainEngine {
        script.addLast { throw WordChainJson.engineException(code, message) }
        return this
    }

    override fun apply(command: WordChainCommand): EngineResponse {
        check(!isClosed) { "engine is closed" }
        receivedCommands += command
        if (command is Tick && autoAnswerTicks) {
            return EngineResponse(emptyList(), lastTimer)
        }
        val next = script.removeFirstOrNull()
            ?: error("FakeWordChainEngine has no scripted response left for ${command::class.simpleName}")
        return next().also { lastTimer = it.timer }
    }

    /** [progress]에 넣어 둔 응답을 돌려준다(닫은 뒤에도 — 실제 엔진처럼 상태와 상관없다). */
    override fun progressApply(request: ProgressRequest): ProgressResponse = progress.progressApply(request)

    override fun close() {
        isClosed = true
    }
}
