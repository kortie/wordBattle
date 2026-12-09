// 명령 쓰기와 응답 읽기 (docs/ffi-contract.md §3, §6, §14.8). kotlinx-serialization-json만 쓴다(리플렉션 없음).
package app.wordchain.bridge

import kotlinx.serialization.Serializable
import kotlinx.serialization.json.Json
import kotlinx.serialization.json.JsonElement
import kotlinx.serialization.json.JsonObject
import kotlinx.serialization.json.JsonPrimitive
import kotlinx.serialization.json.booleanOrNull

internal object WordChainJson {
    /**
     * 브리지 전용 설정(계약 §14.8).
     * - 구분자는 `type`, 이름은 @SerialName 그대로(snake_case).
     * - 쓰기: 모든 필드를 적는다(기본값·null 생략 없음).
     * - 읽기: 모르는 필드·`type`·열거 값, 빠진 필드는 오류다.
     */
    private val json = Json {
        classDiscriminator = "type"
        encodeDefaults = true
        explicitNulls = true
        ignoreUnknownKeys = false
        isLenient = false
        coerceInputValues = false
    }

    @Serializable
    private data class SuccessWire(val ok: Boolean, val events: List<WordChainEvent>, val timer: TurnTimer?)

    @Serializable
    private data class FailureWire(val ok: Boolean, val error: ErrorWire)

    @Serializable
    private data class ErrorWire(val code: String, val message: String)

    /** 명령 → JSON 문자열. */
    fun encodeCommand(command: WordChainCommand): String =
        json.encodeToString(WordChainCommand.serializer(), command)

    /** JSON 문자열 → 명령. 시험과 가짜 엔진용이다(엔진은 명령을 돌려주지 않는다). */
    fun decodeCommand(text: String): WordChainCommand =
        guarded("command") { json.decodeFromString(WordChainCommand.serializer(), text) }

    /** 이벤트 하나 → JSON 문자열(시험, 그리고 BLE의 연출용 event — 계약 §14.7의 3). */
    fun encodeEvent(event: WordChainEvent): String = json.encodeToString(WordChainEvent.serializer(), event)

    /** JSON 문자열 → 이벤트 하나. */
    fun decodeEvent(text: String): WordChainEvent =
        guarded("event") { json.decodeFromString(WordChainEvent.serializer(), text) }

    /**
     * 엔진 응답을 읽는다. `ok:true`면 [EngineResponse], `ok:false`면 [WordChainEngineException]
     * (`no_start_word`는 [NoStartWordException])을 던진다. 계약과 다르면 [WordChainProtocolException].
     */
    fun parseResponse(text: String): EngineResponse {
        val root: JsonElement = guarded("response") { json.parseToJsonElement(text) }
        val ok = ((root as? JsonObject)?.get("ok") as? JsonPrimitive)
            ?.takeIf { !it.isString }
            ?.booleanOrNull
            ?: throw WordChainProtocolException("response has no boolean 'ok'")
        if (ok) {
            val wire = guarded("response") { json.decodeFromJsonElement(SuccessWire.serializer(), root) }
            return EngineResponse(wire.events, wire.timer)
        }
        val error = guarded("error response") { json.decodeFromJsonElement(FailureWire.serializer(), root) }.error
        throw engineException(error.code, error.message)
    }

    /** 경험치 요청 → JSON 문자열(계약 §15.3). `result`가 `null`이어도 필드를 적는다. */
    fun encodeProgressRequest(request: ProgressRequest): String =
        json.encodeToString(ProgressRequest.serializer(), request)

    /**
     * 경험치 응답을 읽는다(계약 §15.3). `ok:false`면 [WordChainEngineException], 계약과 다르면 [WordChainProtocolException].
     */
    fun parseProgressResponse(text: String): ProgressResponse {
        val root: JsonElement = guarded("progress response") { json.parseToJsonElement(text) }
        val ok = ((root as? JsonObject)?.get("ok") as? JsonPrimitive)
            ?.takeIf { !it.isString }
            ?.booleanOrNull
            ?: throw WordChainProtocolException("progress response has no boolean 'ok'")
        if (ok) {
            return guarded("progress response") {
                json.decodeFromJsonElement(ProgressResponseWire.serializer(), root)
            }.toResponse()
        }
        val error = guarded("error response") { json.decodeFromJsonElement(FailureWire.serializer(), root) }.error
        throw engineException(error.code, error.message)
    }

    /** 오류 code → 예외. */
    fun engineException(code: String, message: String): WordChainEngineException =
        if (code == WordChainErrorCodes.NO_START_WORD) NoStartWordException(message)
        else WordChainEngineException(code, message)

    /**
     * 읽기 오류를 [WordChainProtocolException]으로 바꾼다. 원래 예외의 문구에는 JSON 조각(단어가 들어 있을 수 있다)이
     * 실리므로 **문구도 원인도 넘기지 않고** 예외의 종류만 남긴다(계약 §14.8 "로그").
     */
    private inline fun <T> guarded(what: String, body: () -> T): T =
        try {
            body()
        } catch (e: IllegalArgumentException) { // SerializationException 포함
            throw WordChainProtocolException("$what does not match the contract (${e::class.simpleName})")
        }
}
