//! 경험치 요청·응답 JSON (`docs/ffi-contract.md` §15.3, ADR-0064).
//!
//! JSON ↔ `wordchain_progress`의 형 변환만 한다. 수치·곡선·"어떤 종료가 경험치를 주는가"는
//! 전부 `wordchain-progress`에 있다.

use serde::{Deserialize, Serialize};
use wordchain_progress::{EndKind, MatchResult, Opponent, ProgressRequest, ProgressResponse};

use crate::response::{self, ErrorCode};

/// 요청 `{"total_xp": …, "result": {…} | null}`. 모르는 필드는 오류다(§15.3 — 작은 고정 형식).
#[derive(Deserialize)]
#[serde(deny_unknown_fields)]
struct WireRequest {
    total_xp: u64,
    /// 바깥 `None` = 필드가 없다(오류), `Some(None)` = `null`("지금 레벨만").
    #[serde(default, deserialize_with = "present")]
    result: Option<Option<WireResult>>,
}

#[derive(Deserialize)]
#[serde(deny_unknown_fields)]
struct WireResult {
    /// 이름 표는 `wordchain-progress`의 것을 쓴다(`from_wire_name`).
    opponent: String,
    end: String,
    won: bool,
    /// u32를 넘는 값도 오류가 아니다(10개까지만 센다 — 잘라서 넘긴다).
    accepted_words: u64,
}

/// 필드가 있으면 `Some(값)`. `null`은 `Some(None)`이 된다.
fn present<'de, D, T>(deserializer: D) -> Result<Option<Option<T>>, D::Error>
where
    D: serde::Deserializer<'de>,
    T: Deserialize<'de>,
{
    Option::<T>::deserialize(deserializer).map(Some)
}

/// 응답. 필드 순서가 계약 예시의 순서다(글자 그대로 비교한다).
#[derive(Serialize)]
struct WireResponse {
    ok: bool,
    gained: u32,
    leveled_up: bool,
    total_xp: u32,
    level: u8,
    level_xp: u32,
    level_xp_needed: u32,
    max_level: bool,
}

impl From<ProgressResponse> for WireResponse {
    fn from(r: ProgressResponse) -> Self {
        WireResponse {
            ok: r.ok,
            gained: r.gained,
            leveled_up: r.leveled_up,
            total_xp: r.total_xp,
            level: r.level,
            level_xp: r.level_xp,
            level_xp_needed: r.level_xp_needed,
            max_level: r.max_level,
        }
    }
}

/// 요청 문자열 → 응답 JSON(성공 또는 오류). `compute`는 보통 `wordchain_progress::apply_request`다.
/// 쓰기에 실패하면 `None`(부르는 쪽이 정적 오류 응답으로 바꾼다).
pub(crate) fn handle(
    text: &str,
    compute: impl FnOnce(&ProgressRequest) -> ProgressResponse,
) -> Option<String> {
    let request = match parse(text) {
        Ok(request) => request,
        Err((code, message)) => return response::failure(code, &message),
    };
    serde_json::to_string(&WireResponse::from(compute(&request))).ok()
}

fn parse(text: &str) -> Result<ProgressRequest, (ErrorCode, String)> {
    let wire: WireRequest = serde_json::from_str(text).map_err(|e| response::json_error(&e))?;
    let invalid = |message: &str| (ErrorCode::InvalidCommand, message.to_string());
    let result = match wire.result {
        None => return Err(invalid("missing field `result`")),
        Some(None) => None,
        Some(Some(result)) => {
            // 모르는 이름은 문구에 싣지 않는다(입력 값 — §6.4의 취지).
            let opponent = Opponent::from_wire_name(&result.opponent)
                .ok_or_else(|| invalid("unknown opponent"))?;
            let end = EndKind::from_wire_name(&result.end).ok_or_else(|| invalid("unknown end"))?;
            Some(MatchResult {
                opponent,
                end,
                won: result.won,
                accepted_words: u32::try_from(result.accepted_words).unwrap_or(u32::MAX),
            })
        }
    };
    Ok(ProgressRequest {
        total_xp: wire.total_xp,
        result,
    })
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn null_result_and_missing_result_are_told_apart() {
        let ok = handle(
            r#"{"total_xp":0,"result":null}"#,
            wordchain_progress::apply_request,
        )
        .expect("응답");
        assert!(ok.starts_with(r#"{"ok":true,"#), "{ok}");
        let missing = handle(r#"{"total_xp":0}"#, wordchain_progress::apply_request).expect("응답");
        assert!(missing.contains(r#""code":"invalid_command""#), "{missing}");
    }

    #[test]
    fn unknown_names_are_not_echoed_in_the_message() {
        let text = r#"{"total_xp":0,"result":{"opponent":"비밀단어","end":"hits_reached","won":true,"accepted_words":1}}"#;
        let response = handle(text, wordchain_progress::apply_request).expect("응답");
        assert!(response.contains("invalid_command"), "{response}");
        assert!(!response.contains("비밀단어"), "{response}");
    }
}
