package app.wordchain.game

import app.wordchain.bridge.FakeWordChainEngine
import app.wordchain.bridge.MatchStarted
import app.wordchain.bridge.TurnTimer as BridgeTimer

// 시험용 도우미: 가짜 시계, 가짜 엔진(ffi-bridge의 FakeWordChainEngine)을 어댑터로 감싼 것.

class FakeClock(var nanos: Long = 1_000_000_000L) : MonotonicClock {
    override fun nowNanos(): Long = nanos

    fun advanceMs(ms: Long) {
        nanos += ms * 1_000_000L
    }
}

const val LIMIT_MS = 20_000L

fun bridgeTimer(player: Int, remaining: Long = LIMIT_MS): BridgeTimer = BridgeTimer(player, remaining, LIMIT_MS)

fun gameTimer(player: Int, remaining: Long = LIMIT_MS): TurnTimer = TurnTimer(player, remaining, LIMIT_MS)

/** 시작 응답을 넣은 가짜 엔진과 그것을 쓰는 세션. 사람 = 0번, AI = 1번. */
class Harness(firstPlayer: Int = 0, startWord: String = "기차", nextChars: List<String> = listOf("차")) {
    val fake = FakeWordChainEngine()
    val clock = FakeClock()
    val session = BattleSession(BridgeGameEngine(fake), clock)

    init {
        fake.enqueue(bridgeTimer(firstPlayer), MatchStarted(firstPlayer, startWord, nextChars, 3))
    }

    fun start(settings: AiMatchSettings = AiMatchSettings()): StartOutcome = session.start(settings, 42uL)

    /** 연출 구간을 끝내 입력을 연다. */
    fun finishPresentation() {
        clock.advanceMs(2_000)
        session.onFrame()
    }

    val state: BattleState get() = session.state.value
}
