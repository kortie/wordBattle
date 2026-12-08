//! 통합 테스트 공용 도우미. C 함수 다섯 개만으로 엔진을 다룬다(C# 브리지가 하는 순서 그대로).
#![allow(dead_code, clippy::unwrap_used, clippy::expect_used, clippy::panic)]

use std::ffi::{c_char, CStr, CString};
use std::sync::atomic::{AtomicU8, AtomicUsize, Ordering};
use std::sync::Arc;

use serde_json::Value;
use wordchain_core::test_support::FakeDictionary;
use wordchain_core::{
    CategoryId, CategorySet, Difficulty, LookupError, WordFilter, WordInfo, WordLookup,
};
use wordchain_ffi::{testing, wc_engine_apply, wc_engine_free, wc_string_free, WcEngine};

/// 가짜 사전의 동작.
pub const NORMAL: u8 = 0;
/// 모든 조회가 `LookupError::Backend`로 실패한다.
pub const FAIL: u8 = 1;
/// 모든 조회가 패닉한다.
pub const PANIC: u8 = 2;

/// 엔진에 넣은 뒤에도 밖에서 동작을 바꿀 수 있는 가짜 사전.
pub struct SwitchableDictionary {
    inner: FakeDictionary,
    mode: Arc<AtomicU8>,
    drops: Arc<AtomicUsize>,
}

impl SwitchableDictionary {
    fn check(&self) -> Result<(), LookupError> {
        match self.mode.load(Ordering::SeqCst) {
            NORMAL => Ok(()),
            FAIL => Err(LookupError::Backend("switched off".to_string())),
            _ => panic!("가짜 사전이 패닉한다 (비밀단어)"),
        }
    }
}

impl Drop for SwitchableDictionary {
    fn drop(&mut self) {
        self.drops.fetch_add(1, Ordering::SeqCst);
    }
}

impl WordLookup for SwitchableDictionary {
    fn resolve_categories(&self, ids: &[CategoryId]) -> Result<CategorySet, LookupError> {
        self.check()?;
        self.inner.resolve_categories(ids)
    }

    fn lookup(&self, word: &str) -> Result<Option<WordInfo>, LookupError> {
        self.check()?;
        self.inner.lookup(word)
    }

    fn count_allowed_by_first_char(
        &self,
        filter: &WordFilter,
    ) -> Result<Vec<(char, u32)>, LookupError> {
        self.check()?;
        self.inner.count_allowed_by_first_char(filter)
    }

    fn graded_words(&self, max: Difficulty) -> Result<Vec<(String, WordInfo)>, LookupError> {
        self.check()?;
        self.inner.graded_words(max)
    }

    fn words_starting_with(
        &self,
        first: char,
        offset: u32,
        limit: u32,
    ) -> Result<Vec<(String, WordInfo)>, LookupError> {
        self.check()?;
        self.inner.words_starting_with(first, offset, limit)
    }
}

/// 테스트가 쥐는 엔진. 떨어질 때 `wc_engine_free`를 부른다.
pub struct Engine {
    pub raw: *mut WcEngine,
    pub mode: Arc<AtomicU8>,
    pub drops: Arc<AtomicUsize>,
}

impl Engine {
    pub fn new(dict: FakeDictionary) -> Engine {
        let mode = Arc::new(AtomicU8::new(NORMAL));
        let drops = Arc::new(AtomicUsize::new(0));
        let raw = testing::engine_with_lookup(Box::new(SwitchableDictionary {
            inner: dict,
            mode: Arc::clone(&mode),
            drops: Arc::clone(&drops),
        }));
        Engine { raw, mode, drops }
    }

    pub fn set_mode(&self, mode: u8) {
        self.mode.store(mode, Ordering::SeqCst);
    }

    /// 명령 JSON 문자열을 보내고 응답 원문을 받는다.
    pub fn apply_text(&self, command: &str) -> String {
        let command = CString::new(command).unwrap();
        apply_raw(self.raw, command.as_ptr())
    }

    /// 명령 JSON 문자열을 보내고 응답을 JSON 값으로 받는다.
    pub fn apply(&self, command: &str) -> Value {
        serde_json::from_str(&self.apply_text(command)).expect("응답이 JSON이 아니다")
    }

    /// 명령 값(JSON)을 보낸다.
    pub fn send(&self, command: &Value) -> Value {
        self.apply(&command.to_string())
    }

    /// NUL로 끝나는 바이트열을 그대로 보낸다(잘못된 UTF-8 시험용).
    pub fn apply_bytes(&self, bytes_with_nul: &[u8]) -> Value {
        assert_eq!(bytes_with_nul.last(), Some(&0));
        let text = apply_raw(self.raw, bytes_with_nul.as_ptr().cast());
        serde_json::from_str(&text).expect("응답이 JSON이 아니다")
    }

    /// 상태를 바꾸지 않고 지금의 타이머만 본다(`tick` 0 — §4.4).
    pub fn timer(&self) -> Value {
        let response = self.apply(r#"{"type":"tick","elapsed_ms":0}"#);
        assert_eq!(response["ok"], true, "{response}");
        assert_eq!(response["events"], serde_json::json!([]), "{response}");
        response["timer"].clone()
    }

    /// 지금 해제한다(떨어질 때 다시 해제하지 않는다).
    pub fn free(mut self) {
        // SAFETY: 살아 있는 핸들이고 한 번만 해제한다(아래에서 NULL로 바꾼다).
        unsafe { wc_engine_free(self.raw) };
        self.raw = std::ptr::null_mut();
    }
}

impl Drop for Engine {
    fn drop(&mut self) {
        // SAFETY: 살아 있는 핸들이거나 NULL이다. NULL은 무시된다.
        unsafe { wc_engine_free(self.raw) };
    }
}

/// `wc_engine_apply`를 부르고, 응답을 복사한 뒤 곧바로 `wc_string_free`로 돌려준다.
pub fn apply_raw(engine: *mut WcEngine, command: *const c_char) -> String {
    // SAFETY: 테스트가 넘기는 핸들은 살아 있거나 NULL이고, 문자열은 NUL로 끝나거나 NULL이다.
    let raw = unsafe { wc_engine_apply(engine, command) };
    assert!(!raw.is_null(), "wc_engine_apply는 NULL을 돌려주지 않는다");
    take_string(raw)
}

/// Rust가 돌려준 문자열을 복사하고 해제한다.
pub fn take_string(raw: *mut c_char) -> String {
    // SAFETY: Rust가 돌려준 NUL 종료 문자열이다.
    let text = unsafe { CStr::from_ptr(raw) }
        .to_str()
        .expect("응답이 UTF-8이 아니다")
        .to_owned();
    // SAFETY: 방금 받은 문자열이고 한 번만 해제한다.
    unsafe { wc_string_free(raw) };
    text
}

/// 오류 응답의 `code`. 오류가 아니면 테스트가 실패한다.
pub fn error_code(response: &Value) -> &str {
    assert_eq!(response["ok"], false, "오류 응답이어야 한다: {response}");
    assert!(response["error"]["message"].is_string(), "{response}");
    response["error"]["code"]
        .as_str()
        .expect("code는 문자열이다")
}

/// 화면 기본값 설정의 `start_match` 명령.
pub fn start_match(seed: u64) -> Value {
    serde_json::json!({
        "type": "start_match",
        "config": {
            "battle_mode": "tank",
            "hits_to_win": 3,
            "banned_words": [],
            "banned_categories": [],
            "rules": {
                "dueum_forward": true,
                "dueum_reverse": false,
                "allow_dead_end_words": true,
                "allow_dialect": true,
                "allow_north_korean": true,
                "allow_archaic": true,
                "allow_opendict_only": true
            },
            "seed": seed
        }
    })
}

/// 시작 단어 후보 `기차`·`녹차`와 이을 단어 몇 개가 있는 사전.
pub fn small_dictionary() -> FakeDictionary {
    FakeDictionary::new()
        .with_start_word("기차")
        .with_start_word("녹차")
        .with_nouns(["차표", "차도", "표범", "사과", "도로"])
}

/// 선공이 `first_player`이고 시작 단어가 `start_word`가 되는 seed로 대결을 시작한다.
/// 돌려주는 것은 그 `start_match`의 응답이다.
pub fn start_with(engine: &Engine, config: &Value, first_player: u64, start_word: &str) -> Value {
    for seed in 0..2_000u64 {
        let mut command = config.clone();
        command["config"]["seed"] = seed.into();
        let response = engine.send(&command);
        assert_eq!(response["ok"], true, "{response}");
        let started = &response["events"][0];
        if started["first_player"] == first_player && started["start_word"] == start_word {
            return response;
        }
    }
    panic!("조건에 맞는 seed를 찾지 못했다");
}

/// 계약 문서 원문.
pub const CONTRACT: &str = include_str!("../../../../../docs/ffi-contract.md");

/// `start` 제목부터 `end` 제목 전까지의 ```json 블록들.
pub fn contract_examples(start: &str, end: &str) -> Vec<Value> {
    let from = CONTRACT.find(start).expect("절이 없다");
    let len = CONTRACT[from..].find(end).expect("절이 없다");
    let mut blocks = Vec::new();
    let mut rest = &CONTRACT[from..from + len];
    while let Some(open) = rest.find("```json\n") {
        let body = &rest[open + "```json\n".len()..];
        let close = body.find("```").expect("닫히지 않은 json 블록");
        blocks.push(serde_json::from_str(&body[..close]).expect("예시가 JSON이 아니다"));
        rest = &body[close + 3..];
    }
    blocks
}
