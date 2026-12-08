// 브리지가 던지는 예외와 오류 code (docs/ffi-contract.md §6, §7, §14.8).
package app.wordchain.bridge

/**
 * 오류 `code` 문자열(계약 §6.1). code는 열거형으로 닫지 않는다: 모르는 code도 일반 오류로 다룬다(§14.8).
 */
object WordChainErrorCodes {
    const val NULL_POINTER = "null_pointer"
    const val INVALID_UTF8 = "invalid_utf8"
    const val INVALID_JSON = "invalid_json"
    const val INVALID_COMMAND = "invalid_command"
    const val INVALID_CONFIG = "invalid_config"
    const val NO_START_WORD = "no_start_word"
    const val DICT_OPEN_FAILED = "dict_open_failed"
    const val DICT_SCHEMA_MISMATCH = "dict_schema_mismatch"
    const val DICT_ERROR = "dict_error"
    const val ENGINE_POISONED = "engine_poisoned"
    const val INTERNAL_ERROR = "internal_error"
}

/**
 * 엔진이 오류 응답(`ok:false`)을 돌려줬다. [code]로 분기한다.
 * [message]는 개발자용이다. **아이에게 보여 주지 않는다.**
 *
 * @property code 오류 code(계약 §6.1). 이 버전이 모르는 값일 수 있다.
 */
open class WordChainEngineException(val code: String, message: String) : RuntimeException(message) {
    /** 이 엔진을 더 쓸 수 없는가(`internal_error`, `engine_poisoned`). 참이면 엔진을 닫고 새로 만든다. */
    val engineUnusable: Boolean
        get() = code == WordChainErrorCodes.INTERNAL_ERROR || code == WordChainErrorCodes.ENGINE_POISONED
}

/**
 * 이 설정으로는 시작 단어 후보가 없다(`no_start_word`). 프로그램 오류가 아니다.
 * 설정 화면으로 돌아가 금지 설정을 줄이도록 안내한다(계약 §6.1).
 */
class NoStartWordException(message: String) :
    WordChainEngineException(WordChainErrorCodes.NO_START_WORD, message)

/**
 * 응답 JSON이 계약과 다르다: 모르는 `type`·열거 값·필드, 빠진 필드, 형이 다름(계약 §14.8).
 * ABI가 맞으면 일어나지 않는 일이다. `internal_error`처럼 다루고 대결을 멈춘다.
 *
 * 문구에는 응답 내용을 싣지 않는다(단어가 로그에 남지 않게).
 */
class WordChainProtocolException(message: String) : RuntimeException(message)

/**
 * 네이티브 라이브러리를 쓸 수 없다: 찾지 못함, 함수가 없음, ABI 버전이 다름(계약 §7, §14.6의 9 — 모두 같은 경로).
 * 엔진을 만들지 않고 "앱을 다시 설치해 주세요" 안내로 간다.
 */
class WordChainLibraryException(message: String, cause: Throwable? = null) : RuntimeException(message, cause)
