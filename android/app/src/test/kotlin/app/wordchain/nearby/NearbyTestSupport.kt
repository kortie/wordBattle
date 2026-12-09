package app.wordchain.nearby

import app.wordchain.game.EndReason
import app.wordchain.game.EngineReply
import app.wordchain.game.GameEngine
import app.wordchain.game.GameEvent
import app.wordchain.game.HitCause
import app.wordchain.game.IgnoredReason
import app.wordchain.game.RejectReason
import app.wordchain.game.StartConfig
import app.wordchain.game.TurnTimer

/**
 * BLE 시험용 가짜 엔진. 판정은 하지 않는다 — 시험이 정한 대로만 답한다:
 * [rejects]에 있는 단어는 그 사유로 거절, 나머지는 받아들인다. 차례가 아닌 사람의 명령은 not_your_turn으로 무시한다.
 * (실제 엔진의 규칙을 흉내 내지 않는다. 앱 코드가 엔진 응답을 그대로 옮기는지만 본다.)
 */
class ToyEngine(
    private val hitsToWin: Int = 3,
    private val limitMs: Long = 30_000,
) : GameEngine {
    val calls = mutableListOf<String>()
    val configs = mutableListOf<StartConfig>()
    val rejects = mutableMapOf<String, RejectReason>()

    /** 받아들일 때 dead_end: true로 알릴 단어(엔진이 계산한 값을 흉내 — 앱이 그 값을 옮기는지만 본다). */
    val deadEnds = mutableSetOf<String>()

    /** 참이면 숨김 사유에도 단어를 실어 보낸다(앱의 방어를 보려고). 실제 엔진은 싣지 않는다. */
    var leakHiddenWords = false
    var failStartWith: String? = null
    var failNext = false

    private var turn = 0
    private var hits = mutableListOf(0, 0)
    private var round = 1
    private var remaining = limitMs
    private var running = false
    private var warned = false

    override fun startMatch(config: StartConfig): EngineReply {
        calls += "start"
        configs += config
        failStartWith?.let { return EngineReply.Failed(it) }
        if (fail()) return EngineReply.Failed("internal")
        turn = 0
        hits = mutableListOf(0, 0)
        round = 1
        remaining = limitMs
        running = true
        warned = false
        return ok(listOf(GameEvent.MatchStarted(0, "기차", listOf("차"), config.hitsToWin)))
    }

    override fun submitWord(player: Int, word: String): EngineReply {
        calls += "submit:$player"
        if (fail()) return EngineReply.Failed("internal")
        if (!running) return ok(listOf(GameEvent.CommandIgnored(player, IgnoredReason.NoMatchInProgress)))
        if (player != turn) return ok(listOf(GameEvent.CommandIgnored(player, IgnoredReason.NotYourTurn)))
        rejects[word]?.let { reason ->
            val hidden = reason in HIDDEN
            return ok(listOf(GameEvent.WordRejected(player, reason, if (hidden && !leakHiddenWords) null else word)))
        }
        turn = 1 - turn
        remaining = limitMs
        warned = false
        return ok(listOf(GameEvent.WordAccepted(player, word, listOf(word.takeLast(1)), turn, deadEnd = word in deadEnds)))
    }

    override fun giveUpTurn(player: Int): EngineReply {
        calls += "give_up:$player"
        if (fail()) return EngineReply.Failed("internal")
        if (!running) return ok(emptyList())
        if (player != turn) return ok(listOf(GameEvent.CommandIgnored(player, IgnoredReason.NotYourTurn)))
        return hit(player, HitCause.GaveUp)
    }

    override fun tick(elapsedMs: Long): EngineReply {
        calls += "tick:$elapsedMs"
        if (fail()) return EngineReply.Failed("internal")
        if (!running) return ok(emptyList())
        remaining -= elapsedMs
        if (remaining <= 0) return hit(turn, HitCause.Timeout)
        if (remaining <= WARN_MS && !warned) {
            warned = true
            return ok(listOf(GameEvent.TimerWarning(turn, remaining)))
        }
        return ok(emptyList())
    }

    override fun forfeit(player: Int): EngineReply {
        calls += "forfeit:$player"
        if (fail()) return EngineReply.Failed("internal")
        if (!running) return ok(emptyList())
        running = false
        return ok(listOf(GameEvent.MatchEnded(1 - player, EndReason.Forfeit, hits.toList())))
    }

    override fun close() = Unit

    private fun hit(defender: Int, cause: HitCause): EngineReply {
        val attacker = 1 - defender
        hits[attacker] += 1
        val events = mutableListOf<GameEvent>(GameEvent.AttackHit(attacker, defender, hits.toList(), cause))
        if (hits[attacker] >= hitsToWin) {
            running = false
            events += GameEvent.MatchEnded(attacker, EndReason.HitsReached, hits.toList())
            return ok(events)
        }
        round += 1
        turn = defender
        remaining = limitMs
        warned = false
        events += GameEvent.RoundReset(round, defender, "나무", listOf("무"))
        return ok(events)
    }

    private fun fail(): Boolean = failNext.also { failNext = false }

    private fun ok(events: List<GameEvent>): EngineReply.Ok =
        EngineReply.Ok(events, if (running) TurnTimer(turn, remaining, limitMs) else null)

    companion object {
        const val WARN_MS = 5_000L
        val HIDDEN = setOf(RejectReason.NotInDictionary, RejectReason.ExcludedWordKind, RejectReason.BannedCategory)
    }
}

/** 호스트 코어가 부탁한 일을 적어 둔다. 타이머는 시험이 직접 [fire]한다. */
internal class RecordingOutput : HostOutput {
    var publishes = 0
    val cues = mutableListOf<ByteArray>()
    val scheduled = mutableMapOf<String, Long>()
    var sessionEnded = false

    override fun publishViews() {
        publishes += 1
    }

    override fun sendCue(bytes: ByteArray) {
        cues += bytes
    }

    override fun schedule(delayMs: Long, token: String) {
        scheduled[token] = delayMs
    }

    override fun cancel(token: String) {
        scheduled.remove(token)
    }

    override fun endSession() {
        sessionEnded = true
    }
}
