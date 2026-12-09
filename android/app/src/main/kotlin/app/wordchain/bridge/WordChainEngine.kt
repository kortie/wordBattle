// 규칙 엔진의 Kotlin 쪽 얼굴 (docs/ffi-contract.md §14.6, docs/architecture.md §12.3).
// 화면(`ui`)·흐름(`game`)은 이 인터페이스에만 의존한다. 네이티브 호출은 bridge/ 안의 NativeEngine 한 곳에만 있다.
package app.wordchain.bridge

import kotlinx.serialization.SerialName
import kotlinx.serialization.Serializable

/**
 * 규칙 엔진. 명령 하나를 보내고 결과를 **반환값으로만** 받는다(콜백·흐름 없음 → 재진입이 생기지 않는다).
 *
 * - 판정·점수·승패·AI의 수는 모두 엔진(Rust)이 정한다. 부르는 쪽은 받은 이벤트를 보여 주기만 한다.
 * - **모든 응답의 이벤트를 같은 길로 처리한다.** [Tick]의 응답에도 AI가 둔 수
 *   ([WordAccepted], [AttackHit], [RoundReset], [MatchEnded])가 실려 올 수 있다(계약 §14.4).
 * - 규칙상의 거절([WordRejected])·무시([CommandIgnored])는 예외가 아니라 이벤트다.
 * - 한 엔진에 대한 호출은 겹치지 않는다(계약 §8.1). 실제 구현은 안에서 잠금으로 줄 세우므로 어느 스레드에서
 *   불러도 되지만, 사전을 여는 것과 `start_match`는 수십 ms가 걸릴 수 있으니 화면 스레드 밖에서 부르는 것을 권한다.
 * - 다 쓰면 [close]. 닫은 뒤의 [apply]는 [IllegalStateException]이다. [close]는 여러 번 불러도 된다.
 * - 경험치 계산([progressApply], 계약 §15.3)은 엔진 상태와 상관없다. 엔진 없이 부르려면 [WordChainNative.progressCalculator].
 *
 * 구현: 실제 엔진은 [WordChainNative.openEngine], 시험·미리보기용은 [FakeWordChainEngine].
 */
interface WordChainEngine : AutoCloseable, ProgressCalculator {
    /**
     * 명령 하나를 적용하고 응답을 돌려준다.
     *
     * @throws NoStartWordException 이 설정으로는 시작 단어가 없다(프로그램 오류가 아니다 — 설정 화면 안내).
     * @throws WordChainEngineException 엔진이 오류 응답(`ok:false`)을 돌려줬다. [WordChainEngineException.engineUnusable]이
     *   참이면 이 엔진을 닫고 새로 만든다.
     * @throws WordChainProtocolException 응답이 계약과 다르다(모르는 `type`·값·필드). 대결을 멈춘다.
     * @throws IllegalStateException 이미 닫은 엔진이다.
     */
    fun apply(command: WordChainCommand): EngineResponse

    /** 엔진을 닫고 사전 파일을 놓는다. 사전 파일을 바꾸거나 지우기 전에 반드시 부른다(계약 §9.3의 1). */
    override fun close()
}

/**
 * 성공 응답(계약 §3): 이 명령으로 생긴 이벤트와, 적용한 **뒤**의 턴 타이머.
 *
 * @property events 일어난 순서대로. 없으면 빈 목록.
 * @property timer 대결 중이 아니면 `null`. 표시용이다 — 시간 초과는 [AttackHit]으로만 안다.
 */
data class EngineResponse(
    val events: List<WordChainEvent>,
    val timer: TurnTimer?,
)

/**
 * 턴 타이머(계약 §3). 제한시간 숫자를 클라이언트가 따로 갖지 않게 [limitMs]를 함께 준다.
 *
 * @property player 지금 턴을 가진 자리(0 또는 1). AI 차례에도 실린다.
 * @property remainingMs 그 턴의 남은 시간(ms).
 * @property limitMs 턴 제한시간(ms, 지금 30000 — ADR-0061). 시간 막대의 비율은 이 값으로 계산한다.
 */
@Serializable
data class TurnTimer(
    val player: Int,
    @SerialName("remaining_ms") val remainingMs: Long,
    @SerialName("limit_ms") val limitMs: Long,
) {
    init {
        requirePlayer(player)
    }
}

/** 자리 번호는 0 또는 1뿐이다(계약 §2). */
internal fun requirePlayer(player: Int): Int {
    require(player == 0 || player == 1) { "player must be 0 or 1" }
    return player
}
