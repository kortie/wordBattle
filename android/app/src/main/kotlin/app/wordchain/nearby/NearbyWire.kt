package app.wordchain.nearby

import app.wordchain.game.BattleSession
import app.wordchain.game.EndReason
import app.wordchain.game.GameEvent
import app.wordchain.game.HitCause
import app.wordchain.game.LogEntry
import app.wordchain.game.RejectReason
import kotlinx.serialization.json.Json
import kotlinx.serialization.json.JsonArray
import kotlinx.serialization.json.JsonElement
import kotlinx.serialization.json.JsonNull
import kotlinx.serialization.json.JsonObject
import kotlinx.serialization.json.JsonPrimitive
import kotlinx.serialization.json.booleanOrNull
import kotlinx.serialization.json.buildJsonArray
import kotlinx.serialization.json.buildJsonObject
import kotlinx.serialization.json.contentOrNull
import kotlinx.serialization.json.intOrNull
import kotlinx.serialization.json.longOrNull
import kotlinx.serialization.json.put

// 근접(BLE) 대결 메시지 — 앱끼리의 형식(ffi-contract.md §14.7). 엔진 계약이 아니다.
//
// - 모든 메시지는 UTF-8 JSON 한 개다.
// - 읽을 때: 모르는 필드는 무시한다(두 기기의 앱 버전이 다를 수 있다). 모르는 type·깨진 JSON·한도를 넘는 메시지는
//   null로 돌려준다 — 부르는 쪽은 조용히 버린다. 어디에도 기록하지 않는다(단어가 로그에 남지 않게).
// - 이 파일에는 BLE 라이브러리의 형이 없다(바이트 배열만 다룬다). 그래서 API 31 미만과 무관하게 JVM에서 시험된다.
// - 싣지 않는 것: 금지어 목록, 설정, seed, 기기 이름, 자유 글, 고친 이름, 레벨·경험치(ADR-0062·0064).
//   이 형식에는 그런 필드가 아예 없다.

/** 형식 버전(§14.7의 gameVersion·view의 v). 형식을 바꾸면 올린다. */
internal const val NEARBY_FORMAT_VERSION = 1

/** 라이브러리 한도(proximity-default.yaml의 game.*). 보내기 전에 바이트 수를 잰다. */
internal object NearbyLimits {
    const val MAX_ACTION_BYTES = 512
    const val MAX_VIEW_BYTES = 4096
    const val MAX_EVENT_BYTES = 1024

    /** view의 기록 꼬리(§14.7 (2), §14.10의 6). */
    const val LOG_TAIL_MAX_ENTRIES = 24
    const val LOG_TAIL_MAX_BYTES = 3_800

    /** 입력 상한(UTF-16 단위) — 한 기기 대결과 같다. */
    const val MAX_WORD_UTF16 = BattleSession.MAX_INPUT_UTF16
}

// ───────────────────────── 행동: 기기 → 호스트 ─────────────────────────

/** 행동(§14.7 (1)). `player`가 없다 — 호스트가 보낸 참가자로 자리를 정한다. */
internal sealed interface NearbyAction {
    data class SubmitWord(val turn: Int, val word: String) : NearbyAction {
        /** 단어가 로그에 남지 않게 가린다. */
        override fun toString(): String = "SubmitWord(turn=$turn, word=<hidden>)"
    }

    data class GiveUpTurn(val turn: Int) : NearbyAction

    data object Forfeit : NearbyAction

    data object RematchReady : NearbyAction
}

// ───────────────────────── view: 호스트 → 각 기기 ─────────────────────────

internal enum class WirePhase(val wire: String) {
    Waiting("waiting"),
    Playing("playing"),
    Presenting("presenting"),
    Ended("ended"),
    ;

    companion object {
        fun of(wire: String?): WirePhase? = entries.firstOrNull { it.wire == wire }
    }
}

internal data class WireTimer(val remainingMs: Long, val limitMs: Long, val warning: Boolean)

/** 받는 사람에게만 보일 안내(§14.7 (2)의 notice). */
internal sealed interface WireNotice {
    val id: Int

    data class Rejected(override val id: Int, val reason: RejectReason, val word: String?) : WireNotice

    data class NotYourTurn(override val id: Int) : WireNotice
}

/** 대결 끝. [winner]는 [reason]이 [EndReason.HitsReached]일 때만 값이 있다(ADR-0027·0052, §14.10의 5). */
internal data class WireEnd(val reason: EndReason, val winner: Int?)

/** view 하나(§14.7 (2)). */
internal data class NearbyView(
    val seq: Long,
    val phase: WirePhase,
    val you: Int,
    val hits: List<Int>,
    val hitsToWin: Int,
    val round: Int,
    val turn: Int,
    val turnPlayer: Int?,
    val nextChars: List<String>,
    val timer: WireTimer?,
    val logFrom: Int,
    val log: List<LogEntry>,
    val notice: WireNotice?,
    val end: WireEnd?,
    val rematch: List<Boolean>,
) {
    override fun toString(): String = "NearbyView(seq=$seq, phase=$phase, you=$you, turn=$turn, log=${log.size} entries)"
}

/** 연출용 event(§14.7 (3)). [seq]는 이 이벤트 뒤에 만든 view의 seq다. */
internal data class NearbyCue(val seq: Long, val event: GameEvent)

// ───────────────────────── 쓰기·읽기 ─────────────────────────

internal object NearbyWire {
    private val json = Json {
        ignoreUnknownKeys = true
        isLenient = false
    }

    // ── 행동 ──

    fun encodeAction(action: NearbyAction): ByteArray = buildJsonObject {
        when (action) {
            is NearbyAction.SubmitWord -> {
                put("type", "submit_word")
                put("turn", action.turn)
                put("word", action.word)
            }
            is NearbyAction.GiveUpTurn -> {
                put("type", "give_up_turn")
                put("turn", action.turn)
            }
            NearbyAction.Forfeit -> put("type", "forfeit")
            NearbyAction.RematchReady -> put("type", "rematch_ready")
        }
    }.toBytes()

    /** 한도를 넘거나, 깨졌거나, 모르는 type이면 null. */
    fun decodeAction(bytes: ByteArray): NearbyAction? {
        if (bytes.size > NearbyLimits.MAX_ACTION_BYTES) return null
        val obj = parseObject(bytes) ?: return null
        return when (obj.string("type")) {
            "submit_word" -> {
                val turn = obj.int("turn") ?: return null
                val word = obj.string("word") ?: return null
                if (word.length > NearbyLimits.MAX_WORD_UTF16) return null
                NearbyAction.SubmitWord(turn, word)
            }
            "give_up_turn" -> NearbyAction.GiveUpTurn(obj.int("turn") ?: return null)
            "forfeit" -> NearbyAction.Forfeit
            "rematch_ready" -> NearbyAction.RematchReady
            else -> null
        }
    }

    // ── view ──

    fun encodeView(view: NearbyView): ByteArray = viewObject(view, view.log).toBytes()

    /**
     * 전체 기록에서 꼬리를 골라 view를 만든다: 최신 항목부터 거꾸로 [NearbyLimits.LOG_TAIL_MAX_ENTRIES]개까지,
     * 직렬화한 view 전체가 [NearbyLimits.LOG_TAIL_MAX_BYTES]를 넘기 직전까지. 가장 최신 항목 하나는 늘 넣는다.
     * 그래도 4KB를 넘으면 줄인다(최신 하나만 남아도 넘으면 기록 없이 보낸다 — 일어나지 않는 경우의 방어).
     */
    fun encodeViewWithTail(base: NearbyView, fullLog: List<LogEntry>): Pair<NearbyView, ByteArray> {
        var count = minOf(fullLog.size, NearbyLimits.LOG_TAIL_MAX_ENTRIES)
        while (true) {
            val tail = fullLog.subList(fullLog.size - count, fullLog.size)
            val view = base.copy(logFrom = fullLog.size - count, log = tail)
            val bytes = viewObject(view, tail).toBytes()
            val limit = if (count <= 1) NearbyLimits.MAX_VIEW_BYTES else NearbyLimits.LOG_TAIL_MAX_BYTES
            if (bytes.size <= limit || count == 0) return view to bytes
            count -= 1
        }
    }

    fun decodeView(bytes: ByteArray): NearbyView? {
        if (bytes.size > NearbyLimits.MAX_VIEW_BYTES) return null
        val obj = parseObject(bytes) ?: return null
        if (obj.int("v") != NEARBY_FORMAT_VERSION) return null
        val hits = obj.intList("hits")?.takeIf { it.size == 2 } ?: return null
        val rematch = (obj["rematch"] as? JsonArray)?.map { (it as? JsonPrimitive)?.booleanOrNull ?: false }
            ?.takeIf { it.size == 2 } ?: listOf(false, false)
        val log = (obj["log"] as? JsonArray)?.mapNotNull { decodeLogEntry(it) } ?: emptyList()
        return NearbyView(
            seq = obj.long("seq") ?: return null,
            phase = WirePhase.of(obj.string("phase")) ?: return null,
            you = obj.int("you") ?: return null,
            hits = hits,
            hitsToWin = obj.int("hits_to_win") ?: return null,
            round = obj.int("round") ?: 0,
            turn = obj.int("turn") ?: return null,
            turnPlayer = obj.int("turn_player"),
            nextChars = obj.stringList("next_chars") ?: emptyList(),
            timer = (obj["timer"] as? JsonObject)?.let { t ->
                WireTimer(
                    remainingMs = t.long("remaining_ms") ?: return null,
                    limitMs = t.long("limit_ms") ?: return null,
                    warning = (t["warning"] as? JsonPrimitive)?.booleanOrNull ?: false,
                )
            },
            logFrom = obj.int("log_from") ?: 0,
            log = log,
            notice = (obj["notice"] as? JsonObject)?.let(::decodeNotice),
            end = (obj["end"] as? JsonObject)?.let(::decodeEnd),
            rematch = rematch,
        )
    }

    private fun viewObject(view: NearbyView, log: List<LogEntry>): JsonObject = buildJsonObject {
        put("v", NEARBY_FORMAT_VERSION)
        put("seq", view.seq)
        put("phase", view.phase.wire)
        put("you", view.you)
        put("hits", intArray(view.hits))
        put("hits_to_win", view.hitsToWin)
        put("round", view.round)
        put("turn", view.turn)
        put("turn_player", view.turnPlayer?.let(::JsonPrimitive) ?: JsonNull)
        put("next_chars", buildJsonArray { view.nextChars.forEach { add(JsonPrimitive(it)) } })
        put(
            "timer",
            view.timer?.let { t ->
                buildJsonObject {
                    put("remaining_ms", t.remainingMs)
                    put("limit_ms", t.limitMs)
                    put("warning", t.warning)
                }
            } ?: JsonNull,
        )
        put("log_from", view.logFrom)
        put("log", buildJsonArray { log.forEach { add(logEntry(it)) } })
        put("notice", view.notice?.let(::noticeObject) ?: JsonNull)
        put(
            "end",
            view.end?.let { e ->
                buildJsonObject {
                    put("reason", endReasonWire(e.reason))
                    // 승자를 표시하지 않는 종료에서는 승자 값을 무선으로 보내지 않는다(§14.10의 5).
                    put("winner", if (e.reason == EndReason.HitsReached) e.winner?.let(::JsonPrimitive) ?: JsonNull else JsonNull)
                }
            } ?: JsonNull,
        )
        put("rematch", buildJsonArray { view.rematch.forEach { add(JsonPrimitive(it)) } })
    }

    private fun logEntry(entry: LogEntry): JsonObject = buildJsonObject {
        when (entry) {
            is LogEntry.Start -> {
                put("k", "start")
                put("w", entry.word)
            }
            is LogEntry.Word -> {
                put("k", "word")
                put("p", entry.player)
                put("w", entry.word)
                // 한방단어일 때만 "d":true(ABI 4 — §14.7 (2)·§15.2, ADR-0063). 없으면 false. v는 1 그대로.
                if (entry.deadEnd) put("d", true)
            }
            is LogEntry.Hit -> {
                put("k", "hit")
                put("a", entry.attacker)
                put("d", entry.defender)
                put("c", hitCauseWire(entry.cause))
            }
            is LogEntry.Round -> {
                put("k", "round")
                put("n", entry.round)
            }
        }
    }

    private fun decodeLogEntry(element: JsonElement): LogEntry? {
        val o = element as? JsonObject ?: return null
        return when (o.string("k")) {
            "start" -> LogEntry.Start(o.string("w") ?: return null)
            "word" -> LogEntry.Word(
                o.seat("p") ?: return null,
                o.string("w") ?: return null,
                // 없거나 bool이 아니면 false(옛 앱의 view도 그대로 읽힌다).
                deadEnd = (o["d"] as? JsonPrimitive)?.takeIf { !it.isString }?.booleanOrNull ?: false,
            )
            "hit" -> LogEntry.Hit(o.seat("a") ?: return null, o.seat("d") ?: return null, hitCauseOf(o.string("c")) ?: return null)
            "round" -> LogEntry.Round(o.int("n") ?: return null)
            else -> null
        }
    }

    private fun noticeObject(notice: WireNotice): JsonObject = buildJsonObject {
        put("id", notice.id)
        when (notice) {
            is WireNotice.Rejected -> {
                put("kind", "rejected")
                put("reason", rejectReasonWire(notice.reason))
                put("word", notice.word?.let(::JsonPrimitive) ?: JsonNull)
            }
            is WireNotice.NotYourTurn -> put("kind", "not_your_turn")
        }
    }

    private fun decodeNotice(o: JsonObject): WireNotice? {
        val id = o.int("id") ?: return null
        return when (o.string("kind")) {
            "rejected" -> WireNotice.Rejected(id, rejectReasonOf(o.string("reason")) ?: return null, o.string("word"))
            "not_your_turn" -> WireNotice.NotYourTurn(id)
            else -> null
        }
    }

    private fun decodeEnd(o: JsonObject): WireEnd? {
        val reason = endReasonOf(o.string("reason")) ?: return null
        // 받은 쪽도 같은 규칙: 승자는 hits_reached일 때만.
        val winner = if (reason == EndReason.HitsReached) o.seat("winner") else null
        return WireEnd(reason, winner)
    }

    // ── event ──

    /** 연출용 event. 보내는 종류는 다섯 가지뿐이다 — 그 밖의 이벤트는 null(보내지 않는다). */
    fun encodeCue(seq: Long, event: GameEvent): ByteArray? {
        val body = when (event) {
            is GameEvent.MatchStarted -> buildJsonObject {
                put("type", "match_started")
                put("first_player", event.firstPlayer)
                put("start_word", event.startWord)
                put("next_chars", stringArray(event.nextChars))
                put("hits_to_win", event.hitsToWin)
            }
            is GameEvent.WordAccepted -> buildJsonObject {
                put("type", "word_accepted")
                put("player", event.player)
                put("word", event.word)
                put("next_chars", stringArray(event.nextChars))
                put("next_player", event.nextPlayer)
            }
            is GameEvent.AttackHit -> buildJsonObject {
                put("type", "attack_hit")
                put("attacker", event.attacker)
                put("defender", event.defender)
                put("hits", intArray(event.hits))
                put("cause", hitCauseWire(event.cause))
            }
            is GameEvent.RoundReset -> buildJsonObject {
                put("type", "round_reset")
                put("round", event.round)
                put("first_player", event.firstPlayer)
                put("start_word", event.startWord)
                put("next_chars", stringArray(event.nextChars))
            }
            is GameEvent.MatchEnded -> buildJsonObject {
                put("type", "match_ended")
                // hits_reached가 아니면 승자를 비운다(§14.7 (3), §14.10의 5).
                put("winner", if (event.reason == EndReason.HitsReached) event.winner?.let(::JsonPrimitive) ?: JsonNull else JsonNull)
                put("reason", endReasonWire(event.reason))
                put("hits", intArray(event.hits))
            }
            // 거절·무시는 낸 사람의 notice로만, 시간 경고는 view의 timer.warning으로만 간다.
            is GameEvent.WordRejected, is GameEvent.CommandIgnored, is GameEvent.TimerWarning -> return null
        }
        val bytes = buildJsonObject {
            put("seq", seq)
            put("event", body)
        }.toBytes()
        return bytes.takeIf { it.size <= NearbyLimits.MAX_EVENT_BYTES }
    }

    fun decodeCue(bytes: ByteArray): NearbyCue? {
        if (bytes.size > NearbyLimits.MAX_EVENT_BYTES) return null
        val obj = parseObject(bytes) ?: return null
        val seq = obj.long("seq") ?: return null
        val e = obj["event"] as? JsonObject ?: return null
        val event: GameEvent = when (e.string("type")) {
            "match_started" -> GameEvent.MatchStarted(
                e.seat("first_player") ?: return null,
                e.string("start_word") ?: return null,
                e.stringList("next_chars") ?: return null,
                e.int("hits_to_win") ?: return null,
            )
            "word_accepted" -> GameEvent.WordAccepted(
                e.seat("player") ?: return null,
                e.string("word") ?: return null,
                e.stringList("next_chars") ?: return null,
                e.seat("next_player") ?: return null,
            )
            "attack_hit" -> GameEvent.AttackHit(
                e.seat("attacker") ?: return null,
                e.seat("defender") ?: return null,
                e.intList("hits")?.takeIf { it.size == 2 } ?: return null,
                hitCauseOf(e.string("cause")) ?: return null,
            )
            "round_reset" -> GameEvent.RoundReset(
                e.int("round") ?: return null,
                e.seat("first_player") ?: return null,
                e.string("start_word") ?: return null,
                e.stringList("next_chars") ?: return null,
            )
            "match_ended" -> {
                val reason = endReasonOf(e.string("reason")) ?: return null
                GameEvent.MatchEnded(
                    if (reason == EndReason.HitsReached) e.seat("winner") else null,
                    reason,
                    e.intList("hits")?.takeIf { it.size == 2 } ?: return null,
                )
            }
            else -> return null
        }
        return NearbyCue(seq, event)
    }

    // ── 값 이름 ──

    private val rejectNames: Map<RejectReason, String> = mapOf(
        RejectReason.InvalidInput to "invalid_input",
        RejectReason.TooShort to "too_short",
        RejectReason.WrongStartChar to "wrong_start_char",
        RejectReason.AlreadyUsed to "already_used",
        RejectReason.BannedWord to "banned_word",
        RejectReason.NotInDictionary to "not_in_dictionary",
        RejectReason.NotNoun to "not_noun",
        RejectReason.ExcludedWordKind to "excluded_word_kind",
        RejectReason.BannedCategory to "banned_category",
        RejectReason.DeadEndWord to "dead_end_word",
        RejectReason.DeadEndOnFirstMove to "dead_end_on_first_move",
    )

    fun rejectReasonWire(reason: RejectReason): String = rejectNames.getValue(reason)

    private fun rejectReasonOf(wire: String?): RejectReason? = rejectNames.entries.firstOrNull { it.value == wire }?.key

    private fun hitCauseWire(cause: HitCause): String = when (cause) {
        HitCause.Timeout -> "timeout"
        HitCause.GaveUp -> "gave_up"
    }

    private fun hitCauseOf(wire: String?): HitCause? = when (wire) {
        "timeout" -> HitCause.Timeout
        "gave_up" -> HitCause.GaveUp
        else -> null
    }

    private fun endReasonWire(reason: EndReason): String = when (reason) {
        EndReason.HitsReached -> "hits_reached"
        EndReason.Forfeit -> "forfeit"
        EndReason.NoStartWord -> "no_start_word"
        EndReason.Disconnected -> "disconnected"
    }

    private fun endReasonOf(wire: String?): EndReason? = when (wire) {
        "hits_reached" -> EndReason.HitsReached
        "forfeit" -> EndReason.Forfeit
        "no_start_word" -> EndReason.NoStartWord
        "disconnected" -> EndReason.Disconnected
        else -> null
    }

    // ── 도우미 ──

    private fun JsonObject.toBytes(): ByteArray = json.encodeToString(JsonObject.serializer(), this).encodeToByteArray()

    private fun parseObject(bytes: ByteArray): JsonObject? = try {
        json.parseToJsonElement(bytes.decodeToString(throwOnInvalidSequence = true)) as? JsonObject
    } catch (e: IllegalArgumentException) {
        // 깨진 JSON(SerializationException 포함)·깨진 UTF-8(CharacterCodingException은 IllegalArgumentException이 아니다 — 아래).
        null
    } catch (e: java.nio.charset.CharacterCodingException) {
        null
    }

    private fun intArray(values: List<Int>): JsonArray = buildJsonArray { values.forEach { add(JsonPrimitive(it)) } }

    private fun stringArray(values: List<String>): JsonArray = buildJsonArray { values.forEach { add(JsonPrimitive(it)) } }

    private fun JsonObject.primitive(key: String): JsonPrimitive? = this[key] as? JsonPrimitive

    private fun JsonObject.string(key: String): String? = primitive(key)?.takeIf { it.isString }?.contentOrNull

    private fun JsonObject.int(key: String): Int? = primitive(key)?.takeIf { !it.isString }?.intOrNull

    private fun JsonObject.long(key: String): Long? = primitive(key)?.takeIf { !it.isString }?.longOrNull

    /** 자리 번호(0 또는 1). 그 밖의 값은 null. */
    private fun JsonObject.seat(key: String): Int? = int(key)?.takeIf { it == 0 || it == 1 }

    private fun JsonObject.intList(key: String): List<Int>? =
        (this[key] as? JsonArray)?.map { (it as? JsonPrimitive)?.takeIf { p -> !p.isString }?.intOrNull ?: return null }

    private fun JsonObject.stringList(key: String): List<String>? =
        (this[key] as? JsonArray)?.map { (it as? JsonPrimitive)?.takeIf { p -> p.isString }?.content ?: return null }
}
