//! 응답 JSON 쓰기와 오류 대응 표 (`docs/ffi-contract.md` §3, §6).

use std::ffi::{c_char, CStr, CString};

use serde::Serialize;
use wordchain_ai::DriverError;
use wordchain_core::{ConfigError, EngineError, Event, LookupError, TurnTimer};

use crate::dict_open::OpenFailure;

/// 오류 `code` (§6.1). 문자열 값이 계약이다.
#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub(crate) enum ErrorCode {
    NullPointer,
    InvalidUtf8,
    InvalidJson,
    InvalidCommand,
    InvalidConfig,
    NoStartWord,
    DictOpenFailed,
    DictSchemaMismatch,
    DictError,
    EnginePoisoned,
    InternalError,
}

impl ErrorCode {
    pub(crate) const fn as_str(self) -> &'static str {
        match self {
            ErrorCode::NullPointer => "null_pointer",
            ErrorCode::InvalidUtf8 => "invalid_utf8",
            ErrorCode::InvalidJson => "invalid_json",
            ErrorCode::InvalidCommand => "invalid_command",
            ErrorCode::InvalidConfig => "invalid_config",
            ErrorCode::NoStartWord => "no_start_word",
            ErrorCode::DictOpenFailed => "dict_open_failed",
            ErrorCode::DictSchemaMismatch => "dict_schema_mismatch",
            ErrorCode::DictError => "dict_error",
            ErrorCode::EnginePoisoned => "engine_poisoned",
            ErrorCode::InternalError => "internal_error",
        }
    }
}

/// 응답 문자열을 만드는 것 자체가 실패했을 때 돌려주는 정적 오류 응답(§6.3).
/// 할당한 것이 아니므로 `wc_string_free`는 주소로 알아보고 해제하지 않는다.
static STATIC_INTERNAL_ERROR: &CStr =
    c"{\"ok\":false,\"error\":{\"code\":\"internal_error\",\"message\":\"failed to build the response\"}}";

/// 정적 오류 응답의 주소. 받은 쪽은 내용을 고치지 않는다(§1.3).
pub(crate) fn static_internal_error() -> *mut c_char {
    STATIC_INTERNAL_ERROR.as_ptr().cast_mut()
}

/// `ptr`이 정적 오류 응답인가.
pub(crate) fn is_static_internal_error(ptr: *const c_char) -> bool {
    std::ptr::eq(ptr, STATIC_INTERNAL_ERROR.as_ptr())
}

#[derive(Serialize)]
struct Success<'a> {
    ok: bool,
    events: &'a [Event],
    // 대결 중이 아니면 null. 필드를 생략하지 않는다(§2).
    timer: Option<TurnTimer>,
}

#[derive(Serialize)]
struct Failure<'a> {
    ok: bool,
    error: FailureBody<'a>,
}

#[derive(Serialize)]
struct FailureBody<'a> {
    code: &'a str,
    message: &'a str,
}

/// 성공 응답(§3). 쓰기에 실패하면 `None`.
pub(crate) fn success(events: &[Event], timer: Option<TurnTimer>) -> Option<String> {
    serde_json::to_string(&Success {
        ok: true,
        events,
        timer,
    })
    .ok()
}

/// 오류 응답(§6). 쓰기에 실패하면 `None`.
pub(crate) fn failure(code: ErrorCode, message: &str) -> Option<String> {
    serde_json::to_string(&Failure {
        ok: false,
        error: FailureBody {
            code: code.as_str(),
            message,
        },
    })
    .ok()
}

/// 응답 문자열을 C 문자열로 넘긴다. 호출자가 `wc_string_free`로 돌려준다.
/// 만들 수 없으면(`None`, 문자열 안의 NUL) `None`.
pub(crate) fn into_raw(json: Option<String>) -> Option<*mut c_char> {
    let json = json?;
    CString::new(json).ok().map(CString::into_raw)
}

/// 오류 응답을 C 문자열로 넘긴다. 만들 수 없으면 정적 오류 응답을 돌려준다(NULL이 아니다).
pub(crate) fn failure_raw(code: ErrorCode, message: &str) -> *mut c_char {
    into_raw(failure(code, message)).unwrap_or_else(static_internal_error)
}

/// 명령 JSON을 읽다 난 오류 → `code`와 문구(§6.2, §6.4).
///
/// `serde_json`의 원문에는 입력 값이 들어갈 수 있다. 릴리스 빌드에서는 분류와 위치만 싣는다.
pub(crate) fn json_error(error: &serde_json::Error) -> (ErrorCode, String) {
    use serde_json::error::Category;
    let (code, kind) = match error.classify() {
        Category::Data => (ErrorCode::InvalidCommand, "data"),
        Category::Syntax => (ErrorCode::InvalidJson, "syntax"),
        Category::Eof => (ErrorCode::InvalidJson, "eof"),
        // 문자열에서 읽으므로 일어나지 않는다. 일어나면 "읽을 수 없다"로 다룬다.
        Category::Io => (ErrorCode::InvalidJson, "io"),
    };
    let message = if cfg!(debug_assertions) {
        // 디버그 빌드 전용: 원문에 위치가 들어 있다.
        format!("{kind} error: {error}")
    } else {
        format!(
            "{kind} error at line {} column {}",
            error.line(),
            error.column()
        )
    };
    (code, message)
}

/// 운전기의 에러 → `code`와 문구. 코어의 에러는 §6.2 그대로, 같은 AI 자리가 두 번이면 `invalid_config`(§14.2의 2).
pub(crate) fn driver_error(error: &DriverError) -> (ErrorCode, String) {
    match error {
        DriverError::Engine(engine) => engine_error(engine),
        // 문구에는 자리 번호(0·1)만 들어 있다.
        DriverError::DuplicateAiPlayer(_) => (ErrorCode::InvalidConfig, error.to_string()),
    }
}

/// 코어의 에러 → `code`와 문구(§6.2). ffi는 변형만 본다.
pub(crate) fn engine_error(error: &EngineError) -> (ErrorCode, String) {
    match error {
        EngineError::InvalidConfig(config) => (ErrorCode::InvalidConfig, config_message(config)),
        EngineError::NoStartWord => (ErrorCode::NoStartWord, error.to_string()),
        EngineError::Dictionary(lookup) => (ErrorCode::DictError, lookup_message(lookup)),
        EngineError::Internal => (ErrorCode::InternalError, error.to_string()),
    }
}

fn config_message(error: &ConfigError) -> String {
    match error {
        ConfigError::HitsToWinOutOfRange(_) => error.to_string(),
        // id는 호출자가 보낸 문자열이다. 릴리스 빌드의 문구에는 싣지 않는다(§6.4의 취지).
        ConfigError::UnknownCategory(_) if cfg!(debug_assertions) => error.to_string(),
        ConfigError::UnknownCategory(_) => "unknown category id in banned_categories".to_string(),
    }
}

fn lookup_message(error: &LookupError) -> String {
    match error {
        // 안전 프리셋의 id(코어 상수)다. 사전과 라이브러리가 맞지 않는다.
        LookupError::UnknownCategory(_) => error.to_string(),
        // 사전 구현이 만든 문구다. 무엇이 들어 있는지 ffi는 모르므로 릴리스 빌드에서는 싣지 않는다.
        LookupError::Backend(_) if cfg!(debug_assertions) => error.to_string(),
        LookupError::Backend(_) => "dictionary backend error".to_string(),
    }
}

/// 사전 열기 실패 → `code`와 문구(§6.2).
pub(crate) fn open_failure(failure: OpenFailure) -> (ErrorCode, String) {
    match failure {
        OpenFailure::Open(message) => (ErrorCode::DictOpenFailed, message),
        OpenFailure::SchemaMismatch(message) => (ErrorCode::DictSchemaMismatch, message),
    }
}

#[cfg(test)]
mod tests {
    //! 계약 문서의 응답 예시(§3, §5.9, §6)를 **문서에서 그대로 읽어** 응답 쓰기와 맞춘다(§11 "응답 쓰기").

    use serde_json::Value;
    use wordchain_core::{Command, ConfigError, EngineError, Event, LookupError, TurnTimer};

    use super::*;

    const CONTRACT: &str = include_str!("../../../../docs/ffi-contract.md");

    fn section(start: &str, end: &str) -> &'static str {
        let from = CONTRACT
            .find(start)
            .unwrap_or_else(|| panic!("절이 없다: {start}"));
        let len = CONTRACT[from..]
            .find(end)
            .unwrap_or_else(|| panic!("절이 없다: {end}"));
        &CONTRACT[from..from + len]
    }

    fn json_blocks(text: &str) -> Vec<Value> {
        let mut blocks = Vec::new();
        let mut rest = text;
        while let Some(open) = rest.find("```json\n") {
            let body = &rest[open + "```json\n".len()..];
            let close = body.find("```").expect("닫히지 않은 json 블록");
            blocks.push(serde_json::from_str(&body[..close]).expect("예시가 JSON이 아니다"));
            rest = &body[close + 3..];
        }
        blocks
    }

    /// 예시의 `events`·`timer`를 코어 타입으로 읽어 응답 쓰기에 넣으면 예시와 같은 JSON 값이 나온다.
    fn assert_success_example(example: &Value) {
        assert_eq!(example["ok"], Value::Bool(true), "{example}");
        let events: Vec<Event> = serde_json::from_value(example["events"].clone())
            .unwrap_or_else(|e| panic!("events를 읽지 못했다: {example} ({e})"));
        let timer: Option<TurnTimer> = serde_json::from_value(example["timer"].clone())
            .unwrap_or_else(|e| panic!("timer를 읽지 못했다: {example} ({e})"));
        let written: Value =
            serde_json::from_str(&success(&events, timer).expect("응답 쓰기")).expect("JSON");
        assert_eq!(&written, example);
    }

    /// 오류 예시는 모양(`ok`, `error.code`, `error.message`)과 `code`만 비교한다. 문구는 계약이 아니다.
    fn assert_failure_example(example: &Value, code: ErrorCode) {
        let written: Value =
            serde_json::from_str(&failure(code, "any message").expect("응답 쓰기")).expect("JSON");
        assert_eq!(written["ok"], Value::Bool(false));
        assert_eq!(written["ok"], example["ok"]);
        assert_eq!(written["error"]["code"], example["error"]["code"]);
        assert!(written["error"]["message"].is_string());
        let keys = |value: &Value| -> Vec<String> {
            value.as_object().expect("객체").keys().cloned().collect()
        };
        assert_eq!(keys(&written), keys(example));
        assert_eq!(keys(&written["error"]), keys(&example["error"]));
    }

    #[test]
    fn section_3_response_examples_match() {
        let examples = json_blocks(section("\n## 3. 응답 형식", "\n### 3.1"));
        assert_eq!(examples.len(), 2, "§3의 예시 수가 바뀌었다");
        assert_success_example(&examples[0]);
        assert_failure_example(&examples[1], ErrorCode::InvalidCommand);
    }

    #[test]
    fn section_5_9_full_response_examples_match() {
        let examples = json_blocks(section("\n### 5.9 응답 전체 예시", "\n## 6. 오류 응답"));
        assert_eq!(examples.len(), 9, "§5.9의 예시 수가 바뀌었다");
        for example in &examples {
            assert_success_example(example);
        }
        // 대결이 끝난 뒤에는 timer가 null로 **실린다**(생략하지 않는다).
        let ended = success(&[], None).expect("응답 쓰기");
        assert_eq!(ended, r#"{"ok":true,"events":[],"timer":null}"#);
    }

    #[test]
    fn section_6_error_example_matches() {
        let examples = json_blocks(section("\n## 6. 오류 응답", "\n### 6.1"));
        assert_eq!(examples.len(), 1, "§6의 예시 수가 바뀌었다");
        let (code, message) = engine_error(&EngineError::InvalidConfig(
            ConfigError::HitsToWinOutOfRange(0),
        ));
        assert_failure_example(&examples[0], code);
        assert!(message.contains("hits_to_win"), "{message}");
    }

    #[test]
    fn every_code_in_the_contract_table_exists_and_nothing_else() {
        // §6.1 표의 첫 칸(`code`)을 문서에서 읽는다.
        let table = section("\n### 6.1 `code` 목록", "\n### 6.2");
        let mut documented: Vec<&str> = table
            .lines()
            .filter_map(|line| line.strip_prefix("| `"))
            .filter_map(|rest| rest.split('`').next())
            .filter(|code| *code != "code")
            .collect();
        documented.sort_unstable();
        let mut implemented: Vec<&str> = [
            ErrorCode::NullPointer,
            ErrorCode::InvalidUtf8,
            ErrorCode::InvalidJson,
            ErrorCode::InvalidCommand,
            ErrorCode::InvalidConfig,
            ErrorCode::NoStartWord,
            ErrorCode::DictOpenFailed,
            ErrorCode::DictSchemaMismatch,
            ErrorCode::DictError,
            ErrorCode::EnginePoisoned,
            ErrorCode::InternalError,
        ]
        .iter()
        .map(|code| code.as_str())
        .collect();
        implemented.sort_unstable();
        assert_eq!(implemented, documented);
    }

    #[test]
    fn engine_errors_map_to_the_documented_codes() {
        let cases = [
            (
                EngineError::InvalidConfig(ConfigError::HitsToWinOutOfRange(10)),
                ErrorCode::InvalidConfig,
            ),
            (
                EngineError::InvalidConfig(ConfigError::UnknownCategory("x".into())),
                ErrorCode::InvalidConfig,
            ),
            (EngineError::NoStartWord, ErrorCode::NoStartWord),
            (
                EngineError::Dictionary(LookupError::Backend("x".into())),
                ErrorCode::DictError,
            ),
            (
                EngineError::Dictionary(LookupError::UnknownCategory("profanity".into())),
                ErrorCode::DictError,
            ),
            (EngineError::Internal, ErrorCode::InternalError),
        ];
        for (error, expected) in cases {
            assert_eq!(engine_error(&error).0, expected, "{error:?}");
        }
    }

    #[test]
    fn open_failures_map_to_the_documented_codes() {
        assert_eq!(
            open_failure(OpenFailure::Open("x".into())).0,
            ErrorCode::DictOpenFailed
        );
        assert_eq!(
            open_failure(OpenFailure::SchemaMismatch("x".into())).0,
            ErrorCode::DictSchemaMismatch
        );
    }

    #[test]
    fn json_errors_are_classified_as_syntax_or_data() {
        let code = |text: &str| {
            let error = serde_json::from_str::<Command>(text).expect_err("오류여야 한다");
            json_error(&error).0
        };
        assert_eq!(code("{\"type\":"), ErrorCode::InvalidJson);
        assert_eq!(code("차표"), ErrorCode::InvalidJson);
        assert_eq!(
            code("{\"type\":\"tick\",\"elapsed_ms\":1} x"),
            ErrorCode::InvalidJson
        );
        assert_eq!(code("{\"type\":\"dance\"}"), ErrorCode::InvalidCommand);
        assert_eq!(code("{\"type\":\"tick\"}"), ErrorCode::InvalidCommand);
        assert_eq!(code("[]"), ErrorCode::InvalidCommand);
    }

    #[test]
    fn a_string_with_nul_cannot_become_a_response_and_falls_back_to_the_static_one() {
        assert_eq!(into_raw(Some("a\0b".to_string())), None);
        assert_eq!(into_raw(None), None);
        let ptr = static_internal_error();
        assert!(is_static_internal_error(ptr));
        // 정적 응답도 계약의 오류 모양이다.
        let value: Value =
            serde_json::from_str(STATIC_INTERNAL_ERROR.to_str().expect("UTF-8")).expect("JSON");
        assert_eq!(value["ok"], Value::Bool(false));
        assert_eq!(value["error"]["code"], "internal_error");
    }
}
