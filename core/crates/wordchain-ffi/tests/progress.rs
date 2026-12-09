//! `wc_progress_apply` 시험 (`docs/ffi-contract.md` §15.3·§15.4, ADR-0064).
//!
//! 요청·응답 예시 넷을 **문서에서 글자 그대로** 읽어 보내고, 응답 문자열이 문서와 글자 그대로 같은지 본다.
#![allow(clippy::unwrap_used, clippy::expect_used, clippy::panic)]

mod common;

use std::ffi::{c_char, CString};

use common::{take_string, CONTRACT};
use serde_json::{json, Value};
use wordchain_ffi::{testing, wc_progress_apply};

/// §15.3의 ```json 블록 원문(요청, 응답, 요청, 응답).
fn section_15_3_raw_examples() -> Vec<&'static str> {
    let from = CONTRACT
        .find("\n### 15.3 `wc_progress_apply`")
        .expect("절이 없다");
    let len = CONTRACT[from..].find("\n### 15.4").expect("절이 없다");
    let mut blocks = Vec::new();
    let mut rest = &CONTRACT[from..from + len];
    while let Some(open) = rest.find("```json\n") {
        let body = &rest[open + "```json\n".len()..];
        let close = body.find("```").expect("닫히지 않은 json 블록");
        blocks.push(body[..close].trim_end());
        rest = &body[close + 3..];
    }
    blocks
}

fn progress_raw(request: *const c_char) -> String {
    // SAFETY: NULL이거나 NUL로 끝나는 살아 있는 문자열이다.
    take_string(unsafe { wc_progress_apply(request) })
}

fn progress_text(request: &str) -> String {
    let request = CString::new(request).unwrap();
    progress_raw(request.as_ptr())
}

fn progress(request: &Value) -> Value {
    serde_json::from_str(&progress_text(&request.to_string())).expect("응답이 JSON이 아니다")
}

fn code_of(response: &Value) -> String {
    assert_eq!(response["ok"], false, "{response}");
    assert!(response["error"]["message"].is_string(), "{response}");
    response["error"]["code"].as_str().unwrap().to_string()
}

fn win_request() -> Value {
    json!({"total_xp":120,"result":{"opponent":"ai_hard","end":"hits_reached","won":true,"accepted_words":6}})
}

#[test]
fn the_documented_examples_round_trip_character_for_character() {
    let examples = section_15_3_raw_examples();
    assert_eq!(examples.len(), 4, "§15.3의 예시 수가 바뀌었다");
    for pair in examples.chunks(2) {
        assert_eq!(progress_text(pair[0]), pair[1], "요청: {}", pair[0]);
    }
}

#[test]
fn every_opponent_and_end_name_is_read() {
    for opponent in ["ai_easy", "ai_normal", "ai_hard", "ai_expert", "nearby"] {
        for end in ["hits_reached", "forfeit", "no_start_word", "disconnected"] {
            let mut request = win_request();
            request["result"]["opponent"] = json!(opponent);
            request["result"]["end"] = json!(end);
            let response = progress(&request);
            assert_eq!(response["ok"], true, "{opponent} {end}: {response}");
            // hits_reached가 아니면 0이다.
            if end != "hits_reached" {
                assert_eq!(response["gained"], 0, "{opponent} {end}");
                assert_eq!(response["total_xp"], 120, "{opponent} {end}");
            }
        }
    }
    // 값은 Rust 표 그대로다(전문가 승리 50 + 낱말 6개 12).
    let mut request = win_request();
    request["result"]["opponent"] = json!("ai_expert");
    assert_eq!(progress(&request)["gained"], 62);
}

#[test]
fn large_values_are_clamped_not_errors() {
    // 누적 상한을 넘는 값(u64 범위 안)은 잘라서 계산한다.
    let response = progress(&json!({"total_xp": 18_446_744_073_709_551_615u64, "result": null}));
    assert_eq!(response["ok"], true, "{response}");
    assert_eq!(response["total_xp"], 1_000_000);
    assert_eq!(response["level"], 99);
    assert_eq!(response["max_level"], true);

    // 낱말 수는 10까지만 센다(u32를 넘는 값도 오류가 아니다).
    let mut request = win_request();
    request["result"]["accepted_words"] = json!(10_000_000_000u64);
    let response = progress(&request);
    assert_eq!(response["gained"], 35 + 20, "{response}");
}

#[test]
fn contract_violations_are_invalid_command() {
    let mut cases: Vec<(&str, Value)> = Vec::new();
    let mut push = |name, edit: &dyn Fn(&mut Value)| {
        let mut request = win_request();
        edit(&mut request);
        cases.push((name, request));
    };
    push("모르는 opponent", &|r| {
        r["result"]["opponent"] = json!("hard")
    });
    push("모르는 end", &|r| r["result"]["end"] = json!("timeout"));
    push("음수 total_xp", &|r| r["total_xp"] = json!(-1));
    push("소수 total_xp", &|r| r["total_xp"] = json!(1.5));
    push("문자열 total_xp", &|r| r["total_xp"] = json!("120"));
    push("u64 밖 total_xp", &|r| {
        r["total_xp"] = serde_json::from_str("18446744073709551616").unwrap()
    });
    push("음수 accepted_words", &|r| {
        r["result"]["accepted_words"] = json!(-3)
    });
    push("빠진 won", &|r| {
        r["result"].as_object_mut().unwrap().remove("won");
    });
    push("빠진 total_xp", &|r| {
        r.as_object_mut().unwrap().remove("total_xp");
    });
    push("빠진 result", &|r| {
        r.as_object_mut().unwrap().remove("result");
    });
    push("모르는 필드", &|r| r["name"] = json!("x"));
    push("result의 모르는 필드", &|r| {
        r["result"]["level"] = json!(3)
    });
    push("result가 배열", &|r| r["result"] = json!([]));
    cases.push(("최상위가 배열", json!([])));
    for (name, request) in cases {
        assert_eq!(code_of(&progress(&request)), "invalid_command", "{name}");
    }
}

#[test]
fn malformed_input_reports_the_boundary_codes() {
    assert_eq!(
        code_of(&serde_json::from_str(&progress_raw(std::ptr::null())).unwrap()),
        "null_pointer"
    );
    let bad_utf8 = [b'{', 0xff, b'}', 0];
    assert_eq!(
        code_of(&serde_json::from_str(&progress_raw(bad_utf8.as_ptr().cast())).unwrap()),
        "invalid_utf8"
    );
    for text in [
        "",
        "{\"total_xp\":",
        "레벨",
        "{\"total_xp\":1,\"result\":null} x",
    ] {
        let response: Value = serde_json::from_str(&progress_text(text)).unwrap();
        assert_eq!(code_of(&response), "invalid_json", "{text:?}");
    }
    // 1 MiB를 넘는 요청은 읽지 않는다.
    let huge = format!(
        "{{\"total_xp\":1,\"result\":null,\"pad\":\"{}\"}}",
        "a".repeat(1 << 20)
    );
    let response: Value = serde_json::from_str(&progress_text(&huge)).unwrap();
    assert_eq!(code_of(&response), "invalid_command");
}

#[test]
fn a_panic_inside_becomes_internal_error_and_the_next_call_works() {
    let request = CString::new(win_request().to_string()).unwrap();
    // SAFETY: NUL로 끝나는 살아 있는 문자열이다.
    let raw = unsafe {
        testing::progress_apply_with(request.as_ptr(), |_| panic!("경험치 계산이 패닉한다"))
    };
    let response: Value = serde_json::from_str(&take_string(raw)).unwrap();
    assert_eq!(code_of(&response), "internal_error");
    // 상태가 없으므로 다음 호출은 평소대로다.
    assert_eq!(progress(&win_request())["total_xp"], 167);
}

#[test]
fn responses_carry_no_words_and_the_shape_is_fixed() {
    let response = progress(&win_request());
    let keys: Vec<&str> = response
        .as_object()
        .unwrap()
        .keys()
        .map(String::as_str)
        .collect();
    let mut expected = vec![
        "ok",
        "gained",
        "leveled_up",
        "total_xp",
        "level",
        "level_xp",
        "level_xp_needed",
        "max_level",
    ];
    let mut sorted = keys.clone();
    sorted.sort_unstable();
    expected.sort_unstable();
    assert_eq!(sorted, expected);
}
