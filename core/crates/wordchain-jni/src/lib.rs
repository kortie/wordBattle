//! 끝말잇기 배틀 규칙 엔진의 JNI 어댑터 (`docs/ffi-contract.md` §14.6, ADR-0043).
//!
//! 이 크레이트는 **번역만** 한다.
//!
//! - Java 바이트 배열(UTF-8) ↔ C 문자열
//! - 엔진 핸들(포인터) ↔ `Long`
//!
//! 판정·JSON 해석·기본값은 없다. 일은 모두 `wordchain-ffi`의 C 함수(`wc_*`)가 한다.
//! 로그를 쓰지 않는다(logcat에 단어·금지어가 남지 않게 — §14.6의 8).
//!
//! 내보내는 JNI 함수는 다섯 개다(Kotlin `app.wordchain.bridge.NativeEngine`):
//! `nativeAbiVersion`, `nativeEngineNew`, `nativeEngineApply`, `nativeEngineFree`, `nativeProgressApply`(§15.3).
//!
//! 구조: JNI를 모르는 부분([`engine_new`], [`engine_apply`], [`engine_free`], [`progress_apply`])과 JNI 번역(`Java_…` 함수)을 나눴다.
//! 앞의 것은 JVM 없이 `cargo test`로 시험한다. 뒤의 것은 호스트용 `.so`를 JVM 단위 시험이 불러 시험한다.
//!
//! `unsafe`를 쓰는 크레이트는 작업 공간에서 `wordchain-ffi`와 이것 둘뿐이다. 모든 `unsafe` 블록에 `// SAFETY:` 주석을 단다.

// panic = "abort"면 catch_unwind가 무력해져 패닉이 앱 프로세스를 끝낸다(§6.3, §10).
#[cfg(panic = "abort")]
compile_error!(
    "wordchain-jni must be built with panic = \"unwind\" (use --profile ffi-release); \
     panic = \"abort\" disables catch_unwind at the JNI boundary"
);

use std::ffi::{c_char, CStr, CString};
use std::panic::{catch_unwind, AssertUnwindSafe};

use jni::objects::{JByteArray, JObject, JObjectArray};
use jni::sys::{jbyteArray, jint, jlong};
use jni::{Env, EnvUnowned, Outcome};
use wordchain_ffi::{
    wc_abi_version, wc_engine_apply, wc_engine_free, wc_engine_new, wc_progress_apply,
    wc_string_free, WcEngine,
};

/// 입력 바이트 배열에 NUL이 있을 때의 오류 응답(§14.6의 3). C 문자열로 바꿀 수 없으므로 `wc_*`를 부르지 않는다.
pub const NUL_IN_INPUT_ERROR_JSON: &str =
    r#"{"ok":false,"error":{"code":"invalid_command","message":"input contains a NUL byte"}}"#;

/// JNI 번역 중에 패닉했을 때의 오류 응답(§14.6의 4). 문구에 입력을 싣지 않는다.
pub const PANIC_ERROR_JSON: &str =
    r#"{"ok":false,"error":{"code":"internal_error","message":"panic in the JNI layer"}}"#;

/// 엔진을 만든다. 성공하면 0이 아닌 핸들, 실패하면 오류 응답 JSON(UTF-8 바이트).
///
/// `dict_db_path_utf8`에 NUL이 있으면 `wc_engine_new`를 부르지 않는다.
pub fn engine_new(dict_db_path_utf8: &[u8]) -> Result<jlong, Vec<u8>> {
    let Ok(path) = CString::new(dict_db_path_utf8) else {
        return Err(NUL_IN_INPUT_ERROR_JSON.as_bytes().to_vec());
    };
    let mut error: *mut c_char = std::ptr::null_mut();
    // SAFETY: `path`는 NUL로 끝나고 호출 동안 살아 있다. `&mut error`는 `char*` 하나를 쓸 수 있는 정렬된 주소다.
    let engine = unsafe { wc_engine_new(path.as_ptr(), &mut error) };
    if !engine.is_null() {
        return Ok(handle_from_engine(engine));
    }
    // SAFETY: `error`는 NULL이거나 `wc_engine_new`가 방금 쓴 문자열이고 아직 해제하지 않았다.
    Err(unsafe { take_ffi_string(error) }
        // 계약상 실패하면 오류 문자열이 있다. 없으면 내부 오류로 다룬다.
        .unwrap_or_else(|| PANIC_ERROR_JSON.as_bytes().to_vec()))
}

/// 명령 하나(JSON, UTF-8 바이트)를 적용하고 응답 JSON(UTF-8 바이트)을 돌려준다.
///
/// Rust 문자열은 이 함수 안에서 복사한 뒤 해제한다(소유권이 경계를 넘지 않는다 — §14.6의 2).
/// `handle`이 0이면 `null_pointer` 오류 응답이다(`wc_engine_apply`가 만든다).
///
/// # Safety
///
/// `handle`은 0이거나, [`engine_new`]가 돌려줬고 아직 [`engine_free`]에 넘기지 않은 값이어야 한다.
/// 같은 핸들에 대한 다른 호출과 겹치면 안 된다(§8.1).
pub unsafe fn engine_apply(handle: jlong, command_json_utf8: &[u8]) -> Vec<u8> {
    let Ok(command) = CString::new(command_json_utf8) else {
        return NUL_IN_INPUT_ERROR_JSON.as_bytes().to_vec();
    };
    // SAFETY: 핸들은 이 함수의 안전 조건 그대로다. `command`는 NUL로 끝나고 호출 동안 살아 있다.
    let response = unsafe { wc_engine_apply(engine_from_handle(handle), command.as_ptr()) };
    // SAFETY: `wc_engine_apply`가 방금 돌려준 문자열이고 아직 해제하지 않았다.
    unsafe { take_ffi_string(response) }
        // `wc_engine_apply`는 NULL을 돌려주지 않는다. 그래도 NULL이면 내부 오류로 다룬다.
        .unwrap_or_else(|| PANIC_ERROR_JSON.as_bytes().to_vec())
}

/// 경험치 요청 하나(JSON, UTF-8 바이트)를 처리하고 응답 JSON(UTF-8 바이트)을 돌려준다(§15.3). 상태가 없다.
///
/// 입력에 NUL이 있으면 `wc_progress_apply`를 부르지 않고 `invalid_command`다(§14.6의 3).
pub fn progress_apply(request_json_utf8: &[u8]) -> Vec<u8> {
    let Ok(request) = CString::new(request_json_utf8) else {
        return NUL_IN_INPUT_ERROR_JSON.as_bytes().to_vec();
    };
    // SAFETY: `request`는 NUL로 끝나고 호출 동안 살아 있다.
    let response = unsafe { wc_progress_apply(request.as_ptr()) };
    // SAFETY: `wc_progress_apply`가 방금 돌려준 문자열이고 아직 해제하지 않았다.
    unsafe { take_ffi_string(response) }
        // `wc_progress_apply`는 NULL을 돌려주지 않는다. 그래도 NULL이면 내부 오류로 다룬다.
        .unwrap_or_else(|| PANIC_ERROR_JSON.as_bytes().to_vec())
}

/// 엔진을 해제한다. 0은 아무 일도 하지 않는다.
///
/// # Safety
///
/// `handle`은 0이거나, [`engine_new`]가 돌려줬고 아직 해제하지 않은 값이어야 한다.
/// 같은 핸들에 대한 다른 호출과 겹치면 안 된다(§8.1).
pub unsafe fn engine_free(handle: jlong) {
    // SAFETY: 이 함수의 안전 조건 그대로다(0은 NULL이 되고 `wc_engine_free`가 무시한다).
    unsafe { wc_engine_free(engine_from_handle(handle)) };
}

/// 포인터 → `Long`. 64비트 대상(arm64-v8a, 개발 PC)에서 값이 그대로 들어간다.
pub fn handle_from_engine(engine: *mut WcEngine) -> jlong {
    engine as usize as jlong
}

fn engine_from_handle(handle: jlong) -> *mut WcEngine {
    handle as usize as *mut WcEngine
}

/// `wc_*`가 돌려준 문자열을 바이트로 복사하고 **그 자리에서 `wc_string_free`** 한다. NULL이면 `None`.
///
/// # Safety
///
/// `s`는 NULL이거나, `wc_engine_new`의 `*out_error`, `wc_engine_apply`·`wc_progress_apply`의 반환값이고
/// 아직 해제하지 않은 것이어야 한다.
unsafe fn take_ffi_string(s: *mut c_char) -> Option<Vec<u8>> {
    if s.is_null() {
        return None;
    }
    // SAFETY: NULL이 아니고, `wc_*`가 만든 NUL로 끝나는 문자열이다(호출자의 보장).
    let bytes = unsafe { CStr::from_ptr(s) }.to_bytes().to_vec();
    // SAFETY: 위에서 복사를 마쳤고 이 뒤로 `s`를 쓰지 않는다. 한 번만 해제한다.
    unsafe { wc_string_free(s) };
    Some(bytes)
}

/// JNI 호출 결과를 정리한다: JNI 오류·패닉이면 걸려 있는 Java 예외를 지우고 `fallback`을 돌려준다
/// (JNI 예외를 던지지 않는다 — §14.6의 4·5).
fn settle<'local, T>(
    env: &mut EnvUnowned<'local>,
    outcome: Outcome<T, jni::errors::Error>,
    fallback: impl FnOnce(&mut Env<'local>) -> jni::errors::Result<T>,
    last_resort: T,
) -> T {
    let panicked = match outcome {
        Outcome::Ok(value) => return value,
        Outcome::Err(_) => false,
        Outcome::Panic(payload) => {
            // 내용물을 해제하다가 다시 패닉할 수 있으므로 해제하지 않고 버린다(§6.3).
            std::mem::forget(payload);
            true
        }
    };
    let recovered = env
        .with_env(|env| -> jni::errors::Result<Option<T>> {
            if env.exception_check() {
                env.exception_clear();
            }
            // JNI 자체의 실패(배열 할당 등)는 값 없이 돌아간다(§14.6의 5). 패닉이면 오류 응답을 만들어 본다.
            if panicked {
                fallback(env).map(Some)
            } else {
                Ok(None)
            }
        })
        .into_outcome();
    match recovered {
        Outcome::Ok(Some(value)) => value,
        Outcome::Ok(None) | Outcome::Err(_) => last_resort,
        Outcome::Panic(payload) => {
            std::mem::forget(payload);
            last_resort
        }
    }
}

/// `nativeAbiVersion(): Int` — `wc_abi_version`의 값 그대로. 실패하면 0(어느 버전도 아니다).
#[no_mangle]
pub extern "system" fn Java_app_wordchain_bridge_NativeEngine_nativeAbiVersion<'local>(
    _env: EnvUnowned<'local>,
    _this: JObject<'local>,
) -> jint {
    catch_unwind(|| jint::try_from(wc_abi_version()).unwrap_or(0)).unwrap_or_else(|payload| {
        std::mem::forget(payload);
        0
    })
}

/// `nativeEngineNew(dictDbPathUtf8: ByteArray, outError: Array<ByteArray?>): Long`
///
/// 성공: 0이 아닌 핸들. 실패: 0을 돌려주고 `outError[0]`에 오류 JSON(UTF-8)을 넣는다.
#[no_mangle]
pub extern "system" fn Java_app_wordchain_bridge_NativeEngine_nativeEngineNew<'local>(
    mut env: EnvUnowned<'local>,
    _this: JObject<'local>,
    dict_db_path_utf8: JByteArray<'local>,
    out_error: JObjectArray<'local, JByteArray<'local>>,
) -> jlong {
    let outcome = env
        .with_env(|env| -> jni::errors::Result<jlong> {
            let path = env.convert_byte_array(&dict_db_path_utf8)?;
            match engine_new(&path) {
                Ok(handle) => Ok(handle),
                Err(error_json) => {
                    write_out_error(env, &out_error, &error_json)?;
                    Ok(0)
                }
            }
        })
        .into_outcome();
    settle(
        &mut env,
        outcome,
        |env| {
            write_out_error(env, &out_error, PANIC_ERROR_JSON.as_bytes())?;
            Ok(0)
        },
        0,
    )
}

/// `outError[0]`에 오류 JSON을 넣는다. 배열이 null이거나 길이가 0이면 넣지 않는다(오류 내용은 버려진다).
fn write_out_error<'local>(
    env: &mut Env<'local>,
    out_error: &JObjectArray<'local, JByteArray<'local>>,
    error_json: &[u8],
) -> jni::errors::Result<()> {
    if out_error.is_null() || out_error.len(env)? == 0 {
        return Ok(());
    }
    let bytes = env.byte_array_from_slice(error_json)?;
    out_error.set_element(env, 0, &bytes)
}

/// `nativeEngineApply(handle: Long, commandJsonUtf8: ByteArray): ByteArray?`
///
/// 응답 JSON(UTF-8)을 새 바이트 배열로 돌려준다. JNI 자체가 실패하면 `null`.
#[no_mangle]
pub extern "system" fn Java_app_wordchain_bridge_NativeEngine_nativeEngineApply<'local>(
    mut env: EnvUnowned<'local>,
    _this: JObject<'local>,
    handle: jlong,
    command_json_utf8: JByteArray<'local>,
) -> jbyteArray {
    let outcome = env
        .with_env(|env| -> jni::errors::Result<jbyteArray> {
            let command = env.convert_byte_array(&command_json_utf8)?;
            // SAFETY: Kotlin 브리지가 지킨다 — 핸들은 `nativeEngineNew`가 돌려준 뒤 아직 해제하지 않은 값이거나 0이고,
            // 한 핸들의 호출을 잠금으로 줄 세운다(§14.6의 6·7).
            let response = unsafe { engine_apply(handle, &command) };
            Ok(env.byte_array_from_slice(&response)?.into_raw())
        })
        .into_outcome();
    settle(
        &mut env,
        outcome,
        |env| {
            Ok(env
                .byte_array_from_slice(PANIC_ERROR_JSON.as_bytes())?
                .into_raw())
        },
        std::ptr::null_mut(),
    )
}

/// `nativeProgressApply(requestJsonUtf8: ByteArray): ByteArray?` — 엔진 핸들이 필요 없다(§15.3).
///
/// 응답 JSON(UTF-8)을 새 바이트 배열로 돌려준다. JNI 자체가 실패하면 `null`.
#[no_mangle]
pub extern "system" fn Java_app_wordchain_bridge_NativeEngine_nativeProgressApply<'local>(
    mut env: EnvUnowned<'local>,
    _this: JObject<'local>,
    request_json_utf8: JByteArray<'local>,
) -> jbyteArray {
    let outcome = env
        .with_env(|env| -> jni::errors::Result<jbyteArray> {
            let request = env.convert_byte_array(&request_json_utf8)?;
            let response = progress_apply(&request);
            Ok(env.byte_array_from_slice(&response)?.into_raw())
        })
        .into_outcome();
    settle(
        &mut env,
        outcome,
        |env| {
            Ok(env
                .byte_array_from_slice(PANIC_ERROR_JSON.as_bytes())?
                .into_raw())
        },
        std::ptr::null_mut(),
    )
}

/// `nativeEngineFree(handle: Long)` — 0은 아무 일도 하지 않는다.
#[no_mangle]
pub extern "system" fn Java_app_wordchain_bridge_NativeEngine_nativeEngineFree<'local>(
    _env: EnvUnowned<'local>,
    _this: JObject<'local>,
    handle: jlong,
) {
    let result = catch_unwind(AssertUnwindSafe(|| {
        // SAFETY: Kotlin 브리지가 지킨다 — 핸들은 `nativeEngineNew`가 돌려준 값이고 정확히 한 번만 해제하며(0으로 바꾼다),
        // 다른 호출과 겹치지 않는다(§14.6의 6·7).
        unsafe { engine_free(handle) }
    }));
    if let Err(payload) = result {
        std::mem::forget(payload);
    }
}

#[cfg(test)]
mod tests {
    //! JVM 없이 시험할 수 있는 부분(§14.9 "JNI 왕복"의 Rust 쪽). JNI 번역 자체는 호스트 `.so` + JVM 시험이 본다.

    use serde_json::Value;
    use wordchain_core::test_support::FakeDictionary;

    use super::*;

    fn json(bytes: &[u8]) -> Value {
        serde_json::from_slice(bytes).expect("응답이 JSON이 아니다")
    }

    fn code(bytes: &[u8]) -> String {
        let value = json(bytes);
        assert_eq!(value["ok"], Value::Bool(false), "{value}");
        value["error"]["code"]
            .as_str()
            .expect("code가 없다")
            .to_string()
    }

    fn fake_engine() -> jlong {
        let dict = ["기차", "차표", "표지", "지도", "도구", "구두"]
            .into_iter()
            .fold(FakeDictionary::new(), |dict, word| {
                dict.with_start_word(word)
            });
        handle_from_engine(wordchain_ffi::testing::engine_with_lookup(Box::new(dict)))
    }

    #[test]
    fn the_fixed_error_responses_have_the_contract_shape() {
        assert_eq!(code(NUL_IN_INPUT_ERROR_JSON.as_bytes()), "invalid_command");
        assert_eq!(code(PANIC_ERROR_JSON.as_bytes()), "internal_error");
        for text in [NUL_IN_INPUT_ERROR_JSON, PANIC_ERROR_JSON] {
            assert!(json(text.as_bytes())["error"]["message"].is_string());
            assert!(!text.contains('\0'));
        }
    }

    #[test]
    fn a_path_with_nul_is_invalid_command_and_no_engine_is_made() {
        let error = engine_new(b"/data/dict\0/words.sqlite").expect_err("오류여야 한다");
        assert_eq!(code(&error), "invalid_command");
    }

    #[test]
    fn a_missing_dictionary_reports_dict_open_failed() {
        let error = engine_new("/no/such/폴더/words.sqlite".as_bytes()).expect_err("오류여야 한다");
        assert_eq!(code(&error), "dict_open_failed");
    }

    #[test]
    fn a_path_that_is_not_utf8_reports_invalid_utf8() {
        let error = engine_new(&[0xff, 0xfe, b'/']).expect_err("오류여야 한다");
        assert_eq!(code(&error), "invalid_utf8");
    }

    #[test]
    fn a_command_with_nul_is_invalid_command_and_the_engine_stays_usable() {
        let handle = fake_engine();
        // SAFETY: 방금 만든 핸들이고 이 스레드만 쓴다.
        let response = unsafe { engine_apply(handle, b"{\"type\":\"tick\",\0\"elapsed_ms\":1}") };
        assert_eq!(code(&response), "invalid_command");
        // SAFETY: 위와 같다.
        let response = unsafe { engine_apply(handle, br#"{"type":"tick","elapsed_ms":1}"#) };
        assert_eq!(
            json(&response),
            serde_json::json!({"ok":true,"events":[],"timer":null})
        );
        // SAFETY: 한 번만 해제한다.
        unsafe { engine_free(handle) };
    }

    #[test]
    fn a_zero_handle_is_a_null_pointer_error_and_freeing_it_does_nothing() {
        // SAFETY: 0은 허용된 값이다.
        let response = unsafe { engine_apply(0, br#"{"type":"tick","elapsed_ms":1}"#) };
        assert_eq!(code(&response), "null_pointer");
        // SAFETY: 0은 허용된 값이다.
        unsafe { engine_free(0) };
    }

    #[test]
    fn a_command_round_trips_as_utf8_bytes() {
        let handle = fake_engine();
        let start = r#"{"type":"start_match","config":{"battle_mode":"tank","hits_to_win":3,"banned_words":[],"banned_categories":[],"rules":{"dueum_forward":true,"dueum_reverse":false,"allow_dead_end_words":false,"allow_dialect":true,"allow_north_korean":true,"allow_archaic":true,"allow_opendict_only":true},"seed":42}}"#;
        // SAFETY: 방금 만든 핸들이고 이 스레드만 쓴다.
        let started = json(&unsafe { engine_apply(handle, start.as_bytes()) });
        assert_eq!(started["ok"], Value::Bool(true), "{started}");
        assert_eq!(started["events"][0]["type"], "match_started");
        // 한글이 바이트 그대로 오간다.
        let word = started["events"][0]["start_word"]
            .as_str()
            .expect("start_word");
        assert!(word.chars().all(|c| ('가'..='힣').contains(&c)), "{word}");
        // 잘못된 UTF-8은 오류 응답이다(패닉·깨진 문자열이 아니다).
        // SAFETY: 위와 같다.
        let response = unsafe { engine_apply(handle, &[b'{', 0xff, b'}']) };
        assert_eq!(code(&response), "invalid_utf8");
        // SAFETY: 한 번만 해제한다.
        unsafe { engine_free(handle) };
    }

    #[test]
    fn a_progress_request_round_trips_as_utf8_bytes() {
        let request = br#"{"total_xp":120,"result":{"opponent":"ai_hard","end":"hits_reached","won":true,"accepted_words":6}}"#;
        assert_eq!(
            progress_apply(request),
            br#"{"ok":true,"gained":47,"leveled_up":false,"total_xp":167,"level":3,"level_xp":67,"level_xp_needed":80,"max_level":false}"#.to_vec()
        );
    }

    #[test]
    fn a_progress_request_with_nul_or_bad_bytes_is_an_error_response() {
        assert_eq!(
            code(&progress_apply(b"{\"total_xp\":1,\0\"result\":null}")),
            "invalid_command"
        );
        assert_eq!(code(&progress_apply(&[b'{', 0xff, b'}'])), "invalid_utf8");
        assert_eq!(code(&progress_apply(b"")), "invalid_json");
        assert_eq!(
            code(&progress_apply(br#"{"total_xp":-1,"result":null}"#)),
            "invalid_command"
        );
    }

    #[test]
    fn handles_keep_the_pointer_value() {
        let engine = wordchain_ffi::testing::engine_with_lookup(Box::new(FakeDictionary::new()));
        let handle = handle_from_engine(engine);
        assert_ne!(handle, 0);
        assert_eq!(engine_from_handle(handle), engine);
        assert!(engine_from_handle(0).is_null());
        // SAFETY: 한 번만 해제한다.
        unsafe { engine_free(handle) };
    }
}
