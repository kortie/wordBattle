//! 끝말잇기 배틀 규칙 엔진의 C ABI (`docs/ffi-contract.md`).
//!
//! 이 크레이트는 **얇은 어댑터**다. 하는 일은 다섯뿐이다.
//!
//! 1. 핸들([`WcEngine`]) 만들기·해제
//! 2. 명령 JSON → `wordchain_ai::DriverCommand`, 이벤트 → 응답 JSON
//! 3. 경험치 요청 JSON ↔ `wordchain_progress`의 형(§15.3 — 상태 없음)
//! 4. 에러 → 오류 응답(`code`·`message`)
//! 5. 패닉이 C 쪽으로 넘어가지 않게 막기
//!
//! 규칙·판정·상수는 여기에 없다(전부 `wordchain-core`, 경험치 수치는 `wordchain-progress`). AI의 수와 AI 자리의 명령 무시도 여기에 없다
//! (전부 `wordchain-ai`의 `MatchDriver` — §14.3, §14.4). 한글 연산도 하지 않는다.
//!
//! 내보내는 C 함수는 여섯 개다: [`wc_abi_version`], [`wc_engine_new`], [`wc_engine_apply`],
//! [`wc_string_free`], [`wc_engine_free`], [`wc_progress_apply`].
//!
//! `unsafe`는 작업 공간에서 이 크레이트에만 있다. 모든 `unsafe` 블록에 `// SAFETY:` 주석을 단다.

// panic = "abort"면 catch_unwind가 무력해져 패닉이 Unity 프로세스를 끝낸다(§6.3, §10).
// 배포 빌드는 작업 공간 루트의 [profile.ffi-release](panic = "unwind")로 한다.
#[cfg(panic = "abort")]
compile_error!(
    "wordchain-ffi must be built with panic = \"unwind\" (use --profile ffi-release); \
     panic = \"abort\" disables catch_unwind at the FFI boundary"
);

mod boundary;
mod dict_open;
mod progress;
mod response;

use std::ffi::{c_char, CStr, CString};
use std::path::Path;

use wordchain_ai::{DriverCommand, DriverError, MatchDriver};
use wordchain_core::EngineError;

use crate::dict_open::{BoxedLookup, OpenFailure};
use crate::response::ErrorCode;

/// 이 라이브러리가 구현한 계약 버전(§7).
///
/// `3`: `start_match.config.ai_players`, `command_ignored.reason`의 `ai_controlled`, `tick` 응답의 AI의 수,
/// JNI 함수 4개(§14, ADR-0043·0050).
/// `4`: `ai_players[].level`의 `"expert"`, `word_accepted.dead_end`, C 함수 [`wc_progress_apply`]와
/// JNI 함수 `nativeProgressApply`(§15, ADR-0063·0064).
/// Kotlin 브리지의 `WordChainNative.EXPECTED_ABI_VERSION`과 함께 고친다.
pub const WC_ABI_VERSION: u32 = 4;

/// 명령 JSON의 최대 길이(바이트, NUL 제외). 넘으면 JSON으로 읽지 않고 `invalid_command`다(§1.5).
pub const MAX_COMMAND_BYTES: usize = 1024 * 1024;

/// 핸들이 가리키는 것. 필드는 비공개다.
///
/// `Send`이고 `Sync`는 아니다: 한 핸들에 대한 호출이 겹치지 않으면 어느 스레드에서 불러도 된다(§8.1).
/// 내부에 잠금이 없다.
pub struct WcEngine {
    dict: BoxedLookup,
    /// 규칙 엔진의 상태와 자리별 AI(§14.5). AI가 없는 대결에서는 ABI 2의 `GameState`와 같은 동작이다.
    driver: MatchDriver,
    /// `internal_error`가 한 번 났거나 호출 도중에 패닉한 엔진이다(§6.3).
    poisoned: bool,
}

// 핸들을 다른 스레드로 넘길 수 있다는 계약(§8.1)을 컴파일 때 확인한다.
const _: fn() = || {
    fn assert_send<T: Send>() {}
    assert_send::<WcEngine>();
};

impl WcEngine {
    fn into_handle(dict: BoxedLookup) -> *mut WcEngine {
        Box::into_raw(Box::new(WcEngine {
            dict,
            driver: MatchDriver::new(),
            poisoned: false,
        }))
    }
}

/// 이 라이브러리가 구현한 계약 버전을 돌려준다. 실패하지 않는다.
///
/// Unity는 시작할 때 가장 먼저 부르고, 기대값과 다르면 엔진을 만들지 않는다(§7).
#[no_mangle]
pub extern "C" fn wc_abi_version() -> u32 {
    // 패닉할 코드가 없지만 "모든 함수 본문은 경계 안"이라는 규칙을 예외 없이 지킨다. 0은 어느 버전도 아니다.
    boundary::guard(|| WC_ABI_VERSION).unwrap_or(0)
}

/// 엔진을 만든다(§1.1). 대결은 시작하지 않는다.
///
/// - 성공: 핸들을 돌려준다. `*out_error`는 NULL이다.
/// - 실패: NULL을 돌려주고, `out_error`가 NULL이 아니면 `*out_error`에 오류 응답 JSON을 쓴다
///   (호출자가 [`wc_string_free`]로 해제한다).
///
/// # Safety
///
/// - `dict_db_path_utf8`는 NULL이거나, NUL로 끝나는 문자열을 가리켜야 하고 호출 동안 유효해야 한다.
/// - `out_error`는 NULL이거나, `char*` 하나를 쓸 수 있는 정렬된 주소여야 한다. 이전 값은 읽지 않는다.
#[no_mangle]
pub unsafe extern "C" fn wc_engine_new(
    dict_db_path_utf8: *const c_char,
    out_error: *mut *mut c_char,
) -> *mut WcEngine {
    // SAFETY: 이 함수의 안전 조건을 그대로 넘긴다.
    unsafe { engine_new_with(dict_db_path_utf8, out_error, dict_open::open_dictionary) }
}

/// [`wc_engine_new`]의 본문. 사전을 여는 방법만 인자로 받는다(테스트가 가짜 사전을 넣는다).
///
/// # Safety
///
/// [`wc_engine_new`]와 같다.
unsafe fn engine_new_with(
    dict_db_path_utf8: *const c_char,
    out_error: *mut *mut c_char,
    open: impl FnOnce(&Path) -> Result<BoxedLookup, OpenFailure>,
) -> *mut WcEngine {
    // 모든 경로에서 가장 먼저 *out_error = NULL을 쓴다(§1.1). 포인터 하나를 쓰는 것이라 패닉하지 않는다.
    if !out_error.is_null() {
        // SAFETY: NULL이 아니고, 호출자가 `char*` 하나를 쓸 수 있는 주소라고 보장했다. 이전 값은 읽지 않는다.
        unsafe { out_error.write(std::ptr::null_mut()) };
    }

    let outcome = boundary::guard(|| -> Result<*mut WcEngine, *mut c_char> {
        if dict_db_path_utf8.is_null() {
            return Err(response::failure_raw(
                ErrorCode::NullPointer,
                "dict_db_path_utf8 is null",
            ));
        }
        // SAFETY: NULL이 아니고, 호출자가 NUL로 끝나며 호출 동안 유효한 문자열이라고 보장했다.
        let path = unsafe { CStr::from_ptr(dict_db_path_utf8) };
        let Ok(path) = path.to_str() else {
            return Err(response::failure_raw(
                ErrorCode::InvalidUtf8,
                "dict_db_path_utf8 is not valid UTF-8",
            ));
        };
        match open(Path::new(path)) {
            Ok(dict) => Ok(WcEngine::into_handle(dict)),
            Err(failure) => {
                let (code, message) = response::open_failure(failure);
                Err(response::failure_raw(code, &message))
            }
        }
    });

    let error = match outcome {
        Ok(Ok(engine)) => return engine,
        Ok(Err(error)) => error,
        // 엔진은 만들어지지 않았다.
        Err(location) => internal_error_after_panic(&location),
    };
    if out_error.is_null() {
        // 오류 내용은 버려진다(§1.1). 만든 문자열을 여기서 해제한다.
        free_string(error);
    } else {
        // SAFETY: 위와 같다.
        unsafe { out_error.write(error) };
    }
    std::ptr::null_mut()
}

/// 명령 하나(JSON)를 적용하고 응답 JSON(§3)을 돌려준다.
///
/// **항상 NULL이 아닌 문자열**을 돌려준다. 호출자가 [`wc_string_free`]로 해제한다.
///
/// # Safety
///
/// - `engine`은 NULL이거나, [`wc_engine_new`]가 돌려줬고 아직 [`wc_engine_free`]에 넘기지 않은 핸들이어야 한다.
/// - 같은 핸들에 대한 다른 호출과 겹치면 안 된다(§8.1).
/// - `command_json_utf8`는 NULL이거나, NUL로 끝나는 문자열을 가리켜야 하고 호출 동안 유효해야 한다.
#[no_mangle]
pub unsafe extern "C" fn wc_engine_apply(
    engine: *mut WcEngine,
    command_json_utf8: *const c_char,
) -> *mut c_char {
    let outcome = boundary::guard(|| {
        // SAFETY: NULL이면 None이 된다. NULL이 아니면 살아 있는 핸들이고, 이 호출 동안 다른 호출이
        // 같은 핸들을 쓰지 않는다고 호출자가 보장했다(§8.1). 그래서 독점 참조를 만들 수 있다.
        let engine = unsafe { engine.as_mut() };
        let command = if command_json_utf8.is_null() {
            None
        } else {
            // SAFETY: NULL이 아니고, 호출자가 NUL로 끝나며 호출 동안 유효한 문자열이라고 보장했다.
            Some(unsafe { CStr::from_ptr(command_json_utf8) })
        };
        apply(engine, command)
    });
    match outcome {
        Ok(response) => response,
        // 패닉이 났다. 엔진은 apply()가 미리 세운 poisoned 표시가 그대로 남아 있다.
        Err(location) => internal_error_after_panic(&location),
    }
}

/// [`wc_engine_apply`]의 본문(경계 안에서 돈다).
fn apply(engine: Option<&mut WcEngine>, command: Option<&CStr>) -> *mut c_char {
    let Some(engine) = engine else {
        return response::failure_raw(ErrorCode::NullPointer, "engine is null");
    };
    if engine.poisoned {
        return response::failure_raw(
            ErrorCode::EnginePoisoned,
            "this engine had an internal error; free it and create a new one",
        );
    }

    // 먼저 poisoned로 두고, 응답 문자열까지 정상으로 만든 뒤에만 되돌린다(§6.3).
    // 그 사이에 패닉하면 표시가 그대로 남는다.
    engine.poisoned = true;
    let (json, internal) = run_command(engine, command);
    match response::into_raw(json) {
        Some(raw) => {
            engine.poisoned = internal;
            raw
        }
        // 응답을 만들지 못했다. 상태가 이미 바뀌었을 수 있으므로 poisoned로 남긴다.
        None => response::static_internal_error(),
    }
}

/// 명령을 읽고 운전기에 넘긴다. 돌려주는 것은 (응답 JSON, `internal_error`인가).
fn run_command(engine: &mut WcEngine, command: Option<&CStr>) -> (Option<String>, bool) {
    let fail = |code: ErrorCode, message: &str| (response::failure(code, message), false);

    let Some(command) = command else {
        return fail(ErrorCode::NullPointer, "command_json_utf8 is null");
    };
    // 크기 검사는 JSON으로 읽기 전에 한다(§1.5).
    if command.to_bytes().len() > MAX_COMMAND_BYTES {
        return fail(ErrorCode::InvalidCommand, "command is larger than 1 MiB");
    }
    let Ok(text) = command.to_str() else {
        return fail(
            ErrorCode::InvalidUtf8,
            "command_json_utf8 is not valid UTF-8",
        );
    };
    let command: DriverCommand = match serde_json::from_str(text) {
        Ok(command) => command,
        Err(error) => {
            let (code, message) = response::json_error(&error);
            return fail(code, &message);
        }
    };

    // `dyn WordLookup + Send` → `dyn WordLookup`. 운전기는 사전을 빌려 쓰기만 한다.
    let dict: &dyn wordchain_core::WordLookup = engine.dict.as_ref();
    match engine.driver.apply(dict, command) {
        Ok(events) => (
            response::success(&events, engine.driver.game().turn_timer()),
            false,
        ),
        Err(error) => {
            let (code, message) = response::driver_error(&error);
            (
                response::failure(code, &message),
                matches!(error, DriverError::Engine(EngineError::Internal)),
            )
        }
    }
}

/// Rust가 돌려준 문자열을 해제한다. NULL은 무시한다.
///
/// 정적 오류 응답(§6.3)의 주소가 오면 해제하지 않고 돌아온다.
///
/// # Safety
///
/// `s`는 NULL이거나, [`wc_engine_new`]의 `*out_error`, [`wc_engine_apply`]·[`wc_progress_apply`]의 반환값이어야 하고
/// 아직 해제하지 않은 것이어야 한다. 받은 뒤 내용을 고쳤으면 안 된다(§1.3).
#[no_mangle]
pub unsafe extern "C" fn wc_string_free(s: *mut c_char) {
    let _ = boundary::guard(|| {
        if s.is_null() || response::is_static_internal_error(s) {
            return;
        }
        // SAFETY: 정적 응답이 아니므로, 이 크레이트가 `CString::into_raw`로 넘긴 포인터다(호출자의 보장).
        // 아직 해제되지 않았고 내용(길이)이 바뀌지 않았다.
        drop(unsafe { CString::from_raw(s) });
    });
}

/// 엔진을 해제하고 사전을 닫는다. NULL은 무시한다. 해제한 핸들은 다시 쓰면 안 된다.
///
/// # Safety
///
/// `engine`은 NULL이거나, [`wc_engine_new`]가 돌려줬고 아직 해제하지 않은 핸들이어야 한다.
/// 같은 핸들에 대한 다른 호출과 겹치면 안 된다(§8.1).
#[no_mangle]
pub unsafe extern "C" fn wc_engine_free(engine: *mut WcEngine) {
    let _ = boundary::guard(|| {
        if engine.is_null() {
            return;
        }
        // SAFETY: NULL이 아니므로 `Box::into_raw`로 넘긴 핸들이다(호출자의 보장). 아직 해제되지 않았고
        // 다른 호출이 쓰고 있지 않다.
        drop(unsafe { Box::from_raw(engine) });
    });
}

/// 경험치 요청 하나(JSON)를 처리하고 응답 JSON(§15.3)을 돌려준다. **상태가 없다**(엔진 핸들이 필요 없다).
///
/// 요청 예: `{"total_xp":120,"result":{"opponent":"ai_hard","end":"hits_reached","won":true,"accepted_words":6}}`
/// → `{"ok":true,"gained":47,"leveled_up":false,"total_xp":167,"level":3,"level_xp":67,"level_xp_needed":80,"max_level":false}`.
///
/// **항상 NULL이 아닌 문자열**을 돌려준다. 호출자가 [`wc_string_free`]로 해제한다.
/// NULL → `null_pointer`, UTF-8 아님 → `invalid_utf8`, JSON 문법 오류 → `invalid_json`,
/// 모르는 필드·이름, 음수, 빠진 필드, 1 MiB 초과 → `invalid_command`, 패닉 → `internal_error`.
///
/// # Safety
///
/// `request_json_utf8`는 NULL이거나, NUL로 끝나는 문자열을 가리켜야 하고 호출 동안 유효해야 한다.
#[no_mangle]
pub unsafe extern "C" fn wc_progress_apply(request_json_utf8: *const c_char) -> *mut c_char {
    // SAFETY: 이 함수의 안전 조건을 그대로 넘긴다.
    unsafe { progress_apply_with(request_json_utf8, wordchain_progress::apply_request) }
}

/// [`wc_progress_apply`]의 본문. 계산 함수만 인자로 받는다(테스트가 패닉하는 계산을 넣는다).
///
/// # Safety
///
/// [`wc_progress_apply`]와 같다.
unsafe fn progress_apply_with(
    request_json_utf8: *const c_char,
    compute: impl FnOnce(&wordchain_progress::ProgressRequest) -> wordchain_progress::ProgressResponse,
) -> *mut c_char {
    let outcome = boundary::guard(|| {
        if request_json_utf8.is_null() {
            return response::failure_raw(ErrorCode::NullPointer, "request_json_utf8 is null");
        }
        // SAFETY: NULL이 아니고, 호출자가 NUL로 끝나며 호출 동안 유효한 문자열이라고 보장했다.
        let request = unsafe { CStr::from_ptr(request_json_utf8) };
        if request.to_bytes().len() > MAX_COMMAND_BYTES {
            return response::failure_raw(
                ErrorCode::InvalidCommand,
                "request is larger than 1 MiB",
            );
        }
        let Ok(text) = request.to_str() else {
            return response::failure_raw(
                ErrorCode::InvalidUtf8,
                "request_json_utf8 is not valid UTF-8",
            );
        };
        response::into_raw(progress::handle(text, compute))
            .unwrap_or_else(response::static_internal_error)
    });
    match outcome {
        Ok(response) => response,
        // 상태가 없으므로 poison할 것도 없다.
        Err(location) => internal_error_after_panic(&location),
    }
}

/// 패닉을 잡은 뒤의 `internal_error` 응답. 만들다 실패해도 NULL이 아닌 정적 응답을 돌려준다.
fn internal_error_after_panic(location: &str) -> *mut c_char {
    boundary::guard(|| response::failure_raw(ErrorCode::InternalError, location))
        .unwrap_or_else(|_| response::static_internal_error())
}

/// 이 크레이트가 만든 문자열을 해제한다(정적 응답은 건드리지 않는다).
fn free_string(s: *mut c_char) {
    // SAFETY: `s`는 방금 이 크레이트가 만든 응답(또는 정적 응답)이고 아직 누구에게도 넘기지 않았다.
    unsafe { wc_string_free(s) };
}

/// 테스트 전용 경로. **C로 내보내지 않는다**(C 함수는 여섯 개 그대로 — §11, §15.4).
///
/// `tests/`의 통합 테스트가 가짜 사전(패닉하는 것 포함)을 넣는 데 쓴다. 앱 코드는 쓰지 않는다.
#[doc(hidden)]
pub mod testing {
    use std::ffi::c_char;
    use std::path::Path;

    pub use crate::dict_open::{BoxedLookup, OpenFailure};
    use crate::WcEngine;

    /// 주어진 사전으로 엔진을 만든다. [`wc_engine_free`](crate::wc_engine_free)로 해제한다.
    pub fn engine_with_lookup(dict: BoxedLookup) -> *mut WcEngine {
        WcEngine::into_handle(dict)
    }

    /// [`wc_engine_new`](crate::wc_engine_new)와 같은 본문을, 사전 여는 방법만 바꿔서 돈다.
    ///
    /// # Safety
    ///
    /// [`wc_engine_new`](crate::wc_engine_new)와 같다.
    pub unsafe fn engine_new_with_opener(
        dict_db_path_utf8: *const c_char,
        out_error: *mut *mut c_char,
        open: impl FnOnce(&Path) -> Result<BoxedLookup, OpenFailure>,
    ) -> *mut WcEngine {
        // SAFETY: 이 함수의 안전 조건을 그대로 넘긴다.
        unsafe { crate::engine_new_with(dict_db_path_utf8, out_error, open) }
    }

    /// [`wc_progress_apply`](crate::wc_progress_apply)와 같은 본문을, 계산 함수만 바꿔서 돈다
    /// (패닉 경로 시험용).
    ///
    /// # Safety
    ///
    /// [`wc_progress_apply`](crate::wc_progress_apply)와 같다.
    pub unsafe fn progress_apply_with(
        request_json_utf8: *const c_char,
        compute: impl FnOnce(
            &wordchain_progress::ProgressRequest,
        ) -> wordchain_progress::ProgressResponse,
    ) -> *mut c_char {
        // SAFETY: 이 함수의 안전 조건을 그대로 넘긴다.
        unsafe { crate::progress_apply_with(request_json_utf8, compute) }
    }

    /// 정적 오류 응답(§6.3)의 주소.
    pub fn static_internal_error() -> *mut c_char {
        crate::response::static_internal_error()
    }
}
