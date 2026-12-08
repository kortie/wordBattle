//! 경계 안전 테스트 (`docs/ffi-contract.md` §11 "경계 안전", "`out_error`", "패닉").
//!
//! NULL·잘못된 UTF-8·잘못된 JSON·범위 밖 값이 정해진 `code`가 되고 상태가 바뀌지 않는지,
//! 패닉이 `internal_error`와 poison이 되는지 본다.
#![allow(clippy::unwrap_used, clippy::expect_used, clippy::panic)]

mod common;

use std::ffi::{c_char, CStr, CString};
use std::path::Path;
use std::ptr;
use std::sync::atomic::Ordering;

use common::{
    apply_raw, error_code, small_dictionary, start_match, start_with, take_string, Engine, FAIL,
    NORMAL, PANIC,
};
use serde_json::{json, Value};
use wordchain_core::test_support::FakeDictionary;
use wordchain_ffi::testing::{self, BoxedLookup, OpenFailure};
use wordchain_ffi::{
    wc_engine_apply, wc_engine_free, wc_engine_new, wc_string_free, MAX_COMMAND_BYTES,
};

/// 대결 중인 엔진(선공 0, 시작 단어 `기차`, 8초 경과).
fn engine_in_match() -> Engine {
    let engine = Engine::new(small_dictionary());
    start_with(&engine, &start_match(0), 0, "기차");
    engine.apply(r#"{"type":"tick","elapsed_ms":8000}"#);
    engine
}

fn parse(text: &str) -> Value {
    serde_json::from_str(text).expect("응답이 JSON이 아니다")
}

// ───────────── NULL ─────────────

#[test]
fn null_engine_is_an_error_response_not_a_crash() {
    let command = CString::new(r#"{"type":"tick","elapsed_ms":1}"#).unwrap();
    let response = parse(&apply_raw(ptr::null_mut(), command.as_ptr()));
    assert_eq!(error_code(&response), "null_pointer");

    // 둘 다 NULL이어도 같다.
    let response = parse(&apply_raw(ptr::null_mut(), ptr::null()));
    assert_eq!(error_code(&response), "null_pointer");
}

#[test]
fn null_command_is_an_error_and_state_is_unchanged() {
    let engine = engine_in_match();
    let before = engine.timer();
    let response = parse(&apply_raw(engine.raw, ptr::null()));
    assert_eq!(error_code(&response), "null_pointer");
    assert_eq!(engine.timer(), before);
}

#[test]
fn freeing_null_is_a_no_op() {
    // SAFETY: NULL은 두 함수 모두 무시한다고 계약돼 있다.
    unsafe {
        wc_string_free(ptr::null_mut());
        wc_engine_free(ptr::null_mut());
    }
}

// ───────────── 잘못된 UTF-8 · JSON · 값 ─────────────

#[test]
fn invalid_utf8_command_is_an_error_and_state_is_unchanged() {
    let engine = engine_in_match();
    let before = engine.timer();
    let response = engine.apply_bytes(&[b'{', 0xff, 0xfe, b'}', 0]);
    assert_eq!(error_code(&response), "invalid_utf8");
    assert_eq!(engine.timer(), before);
}

#[test]
fn malformed_json_is_invalid_json() {
    let engine = engine_in_match();
    let before = engine.timer();
    for command in [
        "",
        "{",
        r#"{"type":"#,
        "차표",
        r#"{"type":"tick","elapsed_ms":1} trailing"#,
        r#"{"type":"tick","elapsed_ms":1,}"#,
    ] {
        let response = engine.apply(command);
        assert_eq!(error_code(&response), "invalid_json", "{command}");
    }
    assert_eq!(engine.timer(), before);
}

#[test]
fn well_formed_json_that_breaks_the_contract_is_invalid_command() {
    let engine = engine_in_match();
    let before = engine.timer();
    let mut hits_256 = start_match(1);
    hits_256["config"]["hits_to_win"] = json!(256);
    let mut hits_negative = start_match(1);
    hits_negative["config"]["hits_to_win"] = json!(-1);
    let mut hits_float = start_match(1);
    hits_float["config"]["hits_to_win"] = json!(3.5);
    let mut bad_mode = start_match(1);
    bad_mode["config"]["battle_mode"] = json!("chess");
    let mut mode_as_number = start_match(1);
    mode_as_number["config"]["battle_mode"] = json!(0);
    let mut missing_rule = start_match(1);
    missing_rule["config"]["rules"]
        .as_object_mut()
        .unwrap()
        .remove("dueum_reverse");
    let mut missing_seed = start_match(1);
    missing_seed["config"]
        .as_object_mut()
        .unwrap()
        .remove("seed");

    let cases: Vec<(&str, String)> = vec![
        ("모르는 type", r#"{"type":"dance","player":0}"#.into()),
        ("type 없음", r#"{"player":0,"word":"차표"}"#.into()),
        (
            "빠진 필드(word)",
            r#"{"type":"submit_word","player":0}"#.into(),
        ),
        ("빠진 필드(player)", r#"{"type":"give_up_turn"}"#.into()),
        (
            "플레이어 2",
            r#"{"type":"submit_word","player":2,"word":"차표"}"#.into(),
        ),
        ("플레이어 -1", r#"{"type":"forfeit","player":-1}"#.into()),
        (
            "플레이어가 문자열",
            r#"{"type":"forfeit","player":"0"}"#.into(),
        ),
        (
            "word가 null",
            r#"{"type":"submit_word","player":0,"word":null}"#.into(),
        ),
        (
            "elapsed_ms 음수",
            r#"{"type":"tick","elapsed_ms":-1}"#.into(),
        ),
        (
            "elapsed_ms 2^32",
            r#"{"type":"tick","elapsed_ms":4294967296}"#.into(),
        ),
        (
            "elapsed_ms 부동소수",
            r#"{"type":"tick","elapsed_ms":1.5}"#.into(),
        ),
        ("객체가 아님", "[]".into()),
        ("hits_to_win 256", hits_256.to_string()),
        ("hits_to_win 음수", hits_negative.to_string()),
        ("hits_to_win 부동소수", hits_float.to_string()),
        ("모르는 battle_mode", bad_mode.to_string()),
        ("숫자 enum", mode_as_number.to_string()),
        ("빠진 규칙 필드", missing_rule.to_string()),
        ("빠진 seed", missing_seed.to_string()),
    ];
    for (name, command) in &cases {
        let response = engine.apply(command);
        assert_eq!(error_code(&response), "invalid_command", "{name}");
    }
    assert_eq!(engine.timer(), before, "오류 뒤에 상태가 바뀌었다");
}

#[test]
fn unknown_fields_are_ignored() {
    let engine = engine_in_match();
    let response = engine.apply(r#"{"type":"tick","elapsed_ms":1000,"future_field":[1,2,3]}"#);
    assert_eq!(response["ok"], true, "{response}");
    assert_eq!(response["timer"]["remaining_ms"], 11000);
}

#[test]
fn elapsed_ms_upper_bound_is_accepted() {
    let engine = Engine::new(small_dictionary());
    let response = engine.apply(r#"{"type":"tick","elapsed_ms":4294967295}"#);
    assert_eq!(response, json!({"ok":true,"events":[],"timer":null}));
}

#[test]
fn out_of_range_config_is_invalid_config_and_the_running_match_continues() {
    let engine = engine_in_match();
    let before = engine.timer();

    for hits in [0, 10, 255] {
        let mut command = start_match(1);
        command["config"]["hits_to_win"] = json!(hits);
        assert_eq!(
            error_code(&engine.send(&command)),
            "invalid_config",
            "hits_to_win {hits}"
        );
    }
    let mut command = start_match(1);
    command["config"]["banned_categories"] = json!(["no_such_category"]);
    assert_eq!(error_code(&engine.send(&command)), "invalid_config");

    // 진행 중이던 대결이 그대로 이어진다(§4.1).
    assert_eq!(engine.timer(), before);
    let response = engine.apply(r#"{"type":"submit_word","player":0,"word":"차표"}"#);
    assert_eq!(response["events"][0]["type"], "word_accepted");
}

#[test]
fn hits_to_win_1_and_9_are_valid() {
    for hits in [1, 9] {
        let mut command = start_match(1);
        command["config"]["hits_to_win"] = json!(hits);
        let response = Engine::new(small_dictionary()).send(&command);
        assert_eq!(response["events"][0]["hits_to_win"], hits, "{response}");
    }
}

#[test]
fn no_start_word_is_its_own_code() {
    // 시작 단어 후보(등급 있는 단어)가 하나도 없는 사전
    let engine = Engine::new(FakeDictionary::new().with_nouns(["차표", "표범"]));
    let response = engine.send(&start_match(1));
    assert_eq!(error_code(&response), "no_start_word");
    assert_eq!(engine.timer(), Value::Null);
}

#[test]
fn dictionary_without_safety_preset_categories_is_dict_error() {
    // 사전과 라이브러리가 맞지 않는다: 안전 필터 없이 대결을 시작하지 않는다(§6.2).
    let dict = FakeDictionary::without_categories()
        .with_start_word("기차")
        .with_noun("차표");
    let engine = Engine::new(dict);
    assert_eq!(error_code(&engine.send(&start_match(1))), "dict_error");
    assert_eq!(engine.timer(), Value::Null);
}

#[test]
fn dictionary_failure_is_dict_error_and_does_not_poison() {
    let engine = engine_in_match();
    let before = engine.timer();

    engine.set_mode(FAIL);
    let text = engine.apply_text(r#"{"type":"submit_word","player":0,"word":"차표"}"#);
    let response = parse(&text);
    assert_eq!(error_code(&response), "dict_error");
    assert!(
        !text.contains("차표"),
        "message에 입력 단어가 실렸다: {text}"
    );
    assert_eq!(error_code(&engine.send(&start_match(1))), "dict_error");

    // 상태는 그대로이고 엔진은 계속 쓸 수 있다.
    engine.set_mode(NORMAL);
    assert_eq!(engine.timer(), before);
    let response = engine.apply(r#"{"type":"submit_word","player":0,"word":"차표"}"#);
    assert_eq!(response["events"][0]["type"], "word_accepted");
}

// ───────────── 1 MiB ─────────────

/// 길이가 정확히 `len`바이트인 올바른 `tick` 명령(공백으로 채운다).
fn padded_tick(len: usize) -> String {
    let body = r#"{"type":"tick","elapsed_ms":0}"#;
    let mut command = String::with_capacity(len);
    command.push_str(body);
    command.extend(std::iter::repeat_n(' ', len - body.len()));
    assert_eq!(command.len(), len);
    command
}

#[test]
fn command_of_exactly_1_mib_is_read() {
    let engine = engine_in_match();
    let response = engine.apply(&padded_tick(MAX_COMMAND_BYTES));
    assert_eq!(response["ok"], true, "{response}");
}

#[test]
fn command_over_1_mib_is_invalid_command_without_being_parsed() {
    assert_eq!(MAX_COMMAND_BYTES, 1_048_576);
    let engine = engine_in_match();
    let before = engine.timer();

    // 올바른 JSON이어도 1바이트 넘으면 거절한다.
    let response = engine.apply(&padded_tick(MAX_COMMAND_BYTES + 1));
    assert_eq!(error_code(&response), "invalid_command");

    // JSON이 아니어도 invalid_json이 아니라 invalid_command다(읽기 전에 걸린다).
    let garbage = "x".repeat(MAX_COMMAND_BYTES + 1);
    let response = engine.apply(&garbage);
    assert_eq!(error_code(&response), "invalid_command");

    // 큰 금지어 목록도 같은 상한을 따른다.
    let mut command = start_match(1);
    command["config"]["banned_words"] = json!(vec!["가나다라마바사"; 60_000]);
    let text = command.to_string();
    assert!(text.len() > MAX_COMMAND_BYTES);
    let response_text = engine.apply_text(&text);
    assert_eq!(error_code(&parse(&response_text)), "invalid_command");
    assert!(!response_text.contains("가나다라마바사"));

    assert_eq!(engine.timer(), before);
}

// ───────────── 패닉과 poison ─────────────

#[test]
fn panic_in_the_dictionary_becomes_internal_error_then_engine_poisoned() {
    let engine = engine_in_match();

    engine.set_mode(PANIC);
    let text = engine.apply_text(r#"{"type":"submit_word","player":0,"word":"차표"}"#);
    let response = parse(&text);
    assert_eq!(error_code(&response), "internal_error");
    // 문구에는 위치만 있다. 패닉 문구와 입력 단어는 없다(§6.4).
    let message = response["error"]["message"].as_str().unwrap();
    assert!(message.contains(".rs:"), "{message}");
    assert!(!text.contains("비밀단어"), "{text}");
    assert!(!text.contains("차표"), "{text}");

    // 사전이 멀쩡해져도 이 엔진은 더 쓸 수 없다. 어떤 명령이든 engine_poisoned다.
    engine.set_mode(NORMAL);
    for command in [
        r#"{"type":"tick","elapsed_ms":0}"#.to_string(),
        r#"{"type":"submit_word","player":0,"word":"차표"}"#.to_string(),
        start_match(1).to_string(),
        "not json".to_string(),
    ] {
        assert_eq!(
            error_code(&engine.apply(&command)),
            "engine_poisoned",
            "{command}"
        );
    }
    let response = parse(&apply_raw(engine.raw, ptr::null()));
    assert_eq!(error_code(&response), "engine_poisoned");

    // 해제는 정상 동작한다.
    let drops = engine.drops.clone();
    engine.free();
    assert_eq!(drops.load(Ordering::SeqCst), 1);
}

#[test]
fn panic_during_start_match_also_poisons() {
    let engine = Engine::new(small_dictionary());
    engine.set_mode(PANIC);
    assert_eq!(error_code(&engine.send(&start_match(1))), "internal_error");
    engine.set_mode(NORMAL);
    assert_eq!(error_code(&engine.send(&start_match(1))), "engine_poisoned");
}

#[test]
fn errors_that_are_not_internal_do_not_poison() {
    let engine = engine_in_match();
    let before = engine.timer();
    assert_eq!(error_code(&engine.apply("{")), "invalid_json");
    assert_eq!(
        error_code(&engine.apply(r#"{"type":"dance"}"#)),
        "invalid_command"
    );
    assert_eq!(
        error_code(&parse(&apply_raw(engine.raw, ptr::null()))),
        "null_pointer"
    );
    assert_eq!(engine.timer(), before);
}

#[test]
fn static_internal_error_string_survives_wc_string_free() {
    let raw = testing::static_internal_error();
    assert!(!raw.is_null());
    // C#은 구분하지 않고 평소처럼 해제한다. 여러 번 와도 안전하다(할당한 것이 아니다).
    // SAFETY: 정적 응답의 주소는 해제하지 않고 돌아온다고 계약돼 있다(§6.3).
    unsafe {
        wc_string_free(raw);
        wc_string_free(raw);
    }
    // SAFETY: 정적 문자열이라 계속 유효하다.
    let text = unsafe { CStr::from_ptr(raw) }.to_str().unwrap();
    assert_eq!(error_code(&parse(text)), "internal_error");
}

// ───────────── 핸들 수명 ─────────────

#[test]
fn freeing_the_engine_closes_the_dictionary_exactly_once() {
    let engine = engine_in_match();
    let drops = engine.drops.clone();
    assert_eq!(drops.load(Ordering::SeqCst), 0);
    engine.free();
    assert_eq!(drops.load(Ordering::SeqCst), 1);
}

#[test]
fn a_handle_can_move_to_another_thread() {
    // 한 핸들에 대한 호출이 겹치지 않으면 어느 스레드든 된다(§8.1). 종료자 스레드의 해제도 포함한다.
    struct Handle(*mut wordchain_ffi::WcEngine);
    // SAFETY: WcEngine은 Send다(크레이트가 컴파일 때 확인한다). 이 테스트는 호출을 겹치지 않는다.
    unsafe impl Send for Handle {}

    let engine = engine_in_match();
    let drops = engine.drops.clone();
    let handle = Handle(engine.raw);
    std::mem::forget(engine);

    std::thread::spawn(move || {
        let handle = handle;
        let command = CString::new(r#"{"type":"tick","elapsed_ms":1000}"#).unwrap();
        // SAFETY: 살아 있는 핸들이고 이 스레드만 쓴다.
        let raw = unsafe { wc_engine_apply(handle.0, command.as_ptr()) };
        let response = parse(&take_string(raw));
        assert_eq!(response["timer"]["remaining_ms"], 11000);
        // SAFETY: 한 번만 해제한다.
        unsafe { wc_engine_free(handle.0) };
    })
    .join()
    .unwrap();
    assert_eq!(drops.load(Ordering::SeqCst), 1);
}

// ───────────── wc_engine_new와 out_error ─────────────

/// 이전 값을 읽거나 해제하면 바로 드러나는 쓰레기 주소.
fn garbage() -> *mut c_char {
    ptr::dangling_mut::<c_char>()
}

fn open_ok(_: &Path) -> Result<BoxedLookup, OpenFailure> {
    Ok(Box::new(small_dictionary()))
}

#[test]
fn engine_new_success_overwrites_out_error_with_null() {
    let path = CString::new("/data/dict/words.sqlite").unwrap();
    let mut error = garbage();
    // SAFETY: 경로는 NUL 종료 문자열이고 out_error는 쓸 수 있는 주소다.
    let engine = unsafe { testing::engine_new_with_opener(path.as_ptr(), &mut error, open_ok) };
    assert!(!engine.is_null());
    assert!(error.is_null(), "성공하면 *out_error는 NULL이다");

    // 만든 엔진은 대결이 없는 상태다.
    let command = CString::new(r#"{"type":"tick","elapsed_ms":0}"#).unwrap();
    let response = parse(&apply_raw(engine, command.as_ptr()));
    assert_eq!(response, json!({"ok":true,"events":[],"timer":null}));
    // SAFETY: 한 번만 해제한다.
    unsafe { wc_engine_free(engine) };
}

#[test]
fn engine_new_passes_the_path_to_the_opener_unchanged() {
    let path = CString::new("/저장소/dict/words.sqlite").unwrap();
    let mut seen = None;
    // SAFETY: 위와 같다. out_error는 NULL이어도 된다.
    let engine = unsafe {
        testing::engine_new_with_opener(path.as_ptr(), ptr::null_mut(), |p| {
            seen = Some(p.to_path_buf());
            open_ok(p)
        })
    };
    assert!(!engine.is_null());
    assert_eq!(
        seen.as_deref(),
        Some(Path::new("/저장소/dict/words.sqlite"))
    );
    // SAFETY: 한 번만 해제한다.
    unsafe { wc_engine_free(engine) };
}

#[test]
fn engine_new_null_path_is_null_pointer() {
    let mut error = garbage();
    // SAFETY: 경로 NULL은 오류로 처리된다고 계약돼 있다.
    let engine = unsafe { wc_engine_new(ptr::null(), &mut error) };
    assert!(engine.is_null());
    assert!(!error.is_null());
    assert_eq!(error_code(&parse(&take_string(error))), "null_pointer");
}

#[test]
fn engine_new_invalid_utf8_path_is_invalid_utf8() {
    let path = [b'/', 0xff, 0xfe, 0];
    let mut error = garbage();
    // SAFETY: NUL 종료 바이트열이다.
    let engine = unsafe { wc_engine_new(path.as_ptr().cast(), &mut error) };
    assert!(engine.is_null());
    assert_eq!(error_code(&parse(&take_string(error))), "invalid_utf8");
}

#[test]
fn engine_new_is_safe_when_out_error_is_null() {
    // SAFETY: out_error가 NULL이면 오류 내용은 버려진다고 계약돼 있다.
    unsafe {
        assert!(wc_engine_new(ptr::null(), ptr::null_mut()).is_null());
        let path = CString::new("/no/such/dir/words.sqlite").unwrap();
        assert!(wc_engine_new(path.as_ptr(), ptr::null_mut()).is_null());
        let failing = |_: &Path| Err(OpenFailure::Open("x".into()));
        assert!(testing::engine_new_with_opener(path.as_ptr(), ptr::null_mut(), failing).is_null());
    }
}

#[test]
fn engine_new_reports_a_missing_dictionary_file() {
    // 실제 wc_engine_new 경로. wordchain-dict를 연결한 뒤에도 그대로 통과해야 한다.
    let path = CString::new("/no/such/dir/words.sqlite").unwrap();
    let mut error = garbage();
    // SAFETY: 경로는 NUL 종료 문자열이고 out_error는 쓸 수 있는 주소다.
    let engine = unsafe { wc_engine_new(path.as_ptr(), &mut error) };
    assert!(engine.is_null());
    assert_eq!(error_code(&parse(&take_string(error))), "dict_open_failed");
}

#[test]
fn engine_new_maps_open_failures_to_their_codes() {
    let path = CString::new("/data/dict/words.sqlite").unwrap();
    let cases: [(OpenFailure, &str); 2] = [
        (
            OpenFailure::Open("not a database".into()),
            "dict_open_failed",
        ),
        (
            OpenFailure::SchemaMismatch("schema 9, supported 1".into()),
            "dict_schema_mismatch",
        ),
    ];
    for (failure, code) in cases {
        let mut error = garbage();
        // SAFETY: 위와 같다.
        let engine =
            unsafe { testing::engine_new_with_opener(path.as_ptr(), &mut error, |_| Err(failure)) };
        assert!(engine.is_null());
        assert_eq!(error_code(&parse(&take_string(error))), code);
    }
}

#[test]
fn panic_while_opening_is_internal_error_and_no_engine_is_created() {
    let path = CString::new("/data/dict/words.sqlite").unwrap();
    let mut error = garbage();
    let exploding = |_: &Path| -> Result<BoxedLookup, OpenFailure> {
        panic!("여는 중 패닉 (비밀단어)")
    };
    // SAFETY: 위와 같다.
    let engine = unsafe { testing::engine_new_with_opener(path.as_ptr(), &mut error, exploding) };
    assert!(engine.is_null());
    let text = take_string(error);
    assert_eq!(error_code(&parse(&text)), "internal_error");
    assert!(!text.contains("비밀단어"), "{text}");
}

// ───────────── 실제 사전(wordchain-dict)으로 여는 경로 ─────────────

#[test]
fn engine_new_rejects_a_file_that_is_not_a_dictionary() {
    let dir = Path::new(env!("CARGO_TARGET_TMPDIR")).join("wordchain-ffi-not-a-db");
    std::fs::create_dir_all(&dir).unwrap();
    let file = dir.join("words.sqlite");
    std::fs::write(&file, b"this is not a sqlite database, just some text").unwrap();

    let path = CString::new(file.to_str().unwrap()).unwrap();
    let mut error = garbage();
    // SAFETY: 경로는 NUL 종료 문자열이고 out_error는 쓸 수 있는 주소다.
    let engine = unsafe { wc_engine_new(path.as_ptr(), &mut error) };
    assert!(engine.is_null());
    assert_eq!(error_code(&parse(&take_string(error))), "dict_open_failed");
    // 읽기 전용으로 연다: 파일이 그대로다.
    assert_eq!(
        std::fs::read(&file).unwrap(),
        b"this is not a sqlite database, just some text"
    );
}

/// 빌드된 앱 DB(`core/data/build/dict/words.sqlite`). 커밋하지 않는 산출물이라 없을 수 있다.
fn real_dictionary() -> Option<std::path::PathBuf> {
    let path = Path::new(env!("CARGO_MANIFEST_DIR")).join("../../data/build/dict/words.sqlite");
    path.exists().then_some(path)
}

#[test]
fn real_dictionary_round_trip_through_the_c_functions() {
    let Some(db) = real_dictionary() else {
        eprintln!("건너뜀: 앱 DB가 없다(/dict-db-rebuild로 만든다)");
        return;
    };
    let path = CString::new(db.to_str().unwrap()).unwrap();
    let mut error = garbage();
    // SAFETY: 경로는 NUL 종료 문자열이고 out_error는 쓸 수 있는 주소다.
    let engine = unsafe { wc_engine_new(path.as_ptr(), &mut error) };
    assert!(error.is_null(), "성공하면 *out_error는 NULL이다");
    assert!(!engine.is_null());

    let send = |command: &str| {
        let command = CString::new(command).unwrap();
        parse(&apply_raw(engine, command.as_ptr()))
    };

    // 계약 §4.1의 예시 그대로 대결을 시작한다.
    let started =
        send(&common::contract_examples("\n### 4.1 `start_match`", "\n### 4.2")[0].to_string());
    assert_eq!(started["ok"], true, "{started}");
    let event = &started["events"][0];
    assert_eq!(event["type"], "match_started");
    let first = event["first_player"].as_u64().unwrap();
    assert_eq!(
        started["timer"],
        json!({"player": first, "remaining_ms": 20000, "limit_ms": 20000})
    );

    // 사전에 없는 말은 거절되고 단어는 돌아오지 않는다.
    let rejected = send(&json!({"type":"submit_word","player":first,"word":"zzz"}).to_string());
    assert_eq!(
        rejected["events"],
        json!([{"type":"word_rejected","player":first,"reason":"invalid_input","word":null}])
    );

    // 같은 seed면 같은 시작이다(결정론).
    let again =
        send(&common::contract_examples("\n### 4.1 `start_match`", "\n### 4.2")[0].to_string());
    assert_eq!(again, started);

    // SAFETY: 한 번만 해제한다.
    unsafe { wc_engine_free(engine) };
}
