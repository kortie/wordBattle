//! 표제어 정규화: 사전 표기 기호 제거 → `wordchain-hangul`로 정규화.
//!
//! 순서(`docs/dictionary-data.md` §3.0):
//! 1. 동형어 번호(표준 끝 2자리, 우리말샘 끝 3자리 숫자) 제거 — 기초사전은 번호가 별도 속성이라 하지 않는다
//! 2. 붙임표 `-`, 띄어쓰기 표시 `^` 제거
//! 3. [`wordchain_hangul::normalize_word`] (NFC + 공백 제거 + 완성형 검사)
//! 4. [`wordchain_hangul::syllable_count`]로 음절 수 기록 (2음절 이상 여부는 앱 DB 단계에서 본다)
//!
//! 기호 제거는 ASCII 기호만 다루므로 한글 연산이 아니다. 한글 판단은 모두 `wordchain-hangul`이 한다.

use crate::flags::Dict;

/// 정규화 결과.
#[derive(Debug, Clone, PartialEq, Eq)]
pub struct Headword {
    /// 정규화된 표기. 완성형 한글이 아닌 글자가 있거나 비어 있으면 `None`.
    pub norm: Option<String>,
    /// 정규화에 실패한 이유(사람이 읽는 문장).
    pub error: Option<String>,
    /// 음절 수(`norm`이 있을 때만).
    pub syllables: Option<u32>,
    /// 표기에서 떼어 낸 동형어 번호.
    pub homonym: Option<u32>,
}

/// 표제어 표기 기호를 떼어 낸다. 반환값은 (기호를 뗀 표기, 동형어 번호).
///
/// ```
/// use dict_builder::headword::strip_markers;
/// assert_eq!(strip_markers("가나다-순", true), ("가나다순".to_string(), None));
/// assert_eq!(strip_markers("사과01", true), ("사과".to_string(), Some(1)));
/// assert_eq!(strip_markers("윗몸^일으키기", true), ("윗몸일으키기".to_string(), None));
/// assert_eq!(strip_markers("자음-자001", true), ("자음자".to_string(), Some(1)));
/// // 기초사전은 동형어 번호를 표기에 붙이지 않는다
/// assert_eq!(strip_markers("사과", false), ("사과".to_string(), None));
/// ```
pub fn strip_markers(raw: &str, strip_homonym_digits: bool) -> (String, Option<u32>) {
    let mut base = raw.trim();
    let mut homonym = None;
    if strip_homonym_digits {
        let without_digits = base.trim_end_matches(|c: char| c.is_ascii_digit());
        if without_digits.len() < base.len() && !without_digits.is_empty() {
            homonym = base[without_digits.len()..].parse::<u32>().ok();
            base = without_digits;
        }
    }
    let cleaned: String = base.chars().filter(|c| *c != '-' && *c != '^').collect();
    (cleaned, homonym)
}

/// 표기 기호를 떼고 `wordchain-hangul`로 정규화한다.
///
/// ```
/// use dict_builder::flags::Dict;
/// use dict_builder::headword::normalize_headword;
///
/// let h = normalize_headword("가나다-순", Dict::Stdict);
/// assert_eq!(h.norm.as_deref(), Some("가나다순"));
/// assert_eq!(h.syllables, Some(4));
///
/// let bad = normalize_headword("러셀·아인슈타인^선언", Dict::Stdict);
/// assert_eq!(bad.norm, None);
/// assert!(bad.error.is_some());
/// ```
pub fn normalize_headword(raw: &str, dict: Dict) -> Headword {
    let strip_digits = !matches!(dict, Dict::Krdict);
    let (cleaned, homonym) = strip_markers(raw, strip_digits);
    normalize_cleaned(&cleaned, homonym)
}

/// 이미 기호를 뗀 표기(수작업 목록, 뜻풀이 안 참조어)를 정규화한다.
///
/// 참조어(‘X’의 방언)의 X에는 동형어 번호가 붙을 수 있으므로 끝 숫자도 뗀다.
/// 표준국어대사전은 뜻 번호(`「1」`, `[Ⅰ]`, `[1]`)를, 우리말샘은 원어(`(物件)`)를, 일부 뜻풀이는
/// `<sp_no>…</sp_no>` 같은 태그를 붙이므로 먼저 떼어 낸다([`strip_sense_markers`]).
///
/// ```
/// use dict_builder::headword::normalize_reference;
/// assert_eq!(normalize_reference("대권 항로").as_deref(), Some("대권항로"));
/// assert_eq!(normalize_reference("사과01").as_deref(), Some("사과"));
/// assert_eq!(normalize_reference("나무01[Ⅰ]「1」").as_deref(), Some("나무"));
/// assert_eq!(normalize_reference("가지다[Ⅰ][1]「1」").as_deref(), Some("가지다"));
/// assert_eq!(normalize_reference("물건(物件)").as_deref(), Some("물건"));
/// assert_eq!(normalize_reference("abc"), None);
/// ```
pub fn normalize_reference(text: &str) -> Option<String> {
    let without_senses = strip_sense_markers(text);
    let (cleaned, homonym) = strip_markers(&without_senses, true);
    normalize_cleaned(&cleaned, homonym).norm
}

/// 참조어 표기에 붙은 뜻 번호·원어·태그를 떼어 낸다.
///
/// `「…」`, `[…]`, `(…)` 괄호 묶음과 `<태그>…</태그>` 묶음을 내용째 지운다. 괄호가 닫히지 않으면 원래 문자열을 그대로 돌려준다
/// (정규화에서 실패해 참조어로 잡히지 않는다). 다루는 글자는 모두 기호라 한글 연산이 아니다.
///
/// ```
/// use dict_builder::headword::strip_sense_markers;
/// assert_eq!(strip_sense_markers("나무01[Ⅰ]「1」"), "나무01");
/// assert_eq!(strip_sense_markers("<sp_no>123</sp_no>나무"), "나무");
/// assert_eq!(strip_sense_markers("톤세(ton稅)"), "톤세");
/// assert_eq!(strip_sense_markers("나무「1"), "나무「1");
/// ```
pub fn strip_sense_markers(text: &str) -> String {
    let mut out = String::with_capacity(text.len());
    let mut rest = text;
    while let Some(c) = rest.chars().next() {
        let close = match c {
            '「' => Some("」"),
            '[' => Some("]"),
            '(' => Some(")"),
            '<' => Some("</"),
            _ => None,
        };
        let Some(close) = close else {
            out.push(c);
            rest = &rest[c.len_utf8()..];
            continue;
        };
        let after_open = &rest[c.len_utf8()..];
        let Some(pos) = after_open.find(close) else {
            return text.to_string();
        };
        let mut next = &after_open[pos + close.len()..];
        if c == '<' {
            // 닫는 태그 `</이름>`의 `>`까지 건너뛴다
            let Some(gt) = next.find('>') else {
                return text.to_string();
            };
            next = &next[gt + 1..];
        }
        rest = next;
    }
    out
}

fn normalize_cleaned(cleaned: &str, homonym: Option<u32>) -> Headword {
    match wordchain_hangul::normalize_word(cleaned) {
        Ok(norm) if norm.is_empty() => Headword {
            norm: None,
            error: Some("빈 표기".to_string()),
            syllables: None,
            homonym,
        },
        Ok(norm) => match wordchain_hangul::syllable_count(&norm) {
            Ok(n) => Headword {
                syllables: u32::try_from(n).ok(),
                norm: Some(norm),
                error: None,
                homonym,
            },
            Err(e) => Headword {
                norm: None,
                error: Some(e.to_string()),
                syllables: None,
                homonym,
            },
        },
        Err(e) => Headword {
            norm: None,
            error: Some(e.to_string()),
            syllables: None,
            homonym,
        },
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn digits_only_word_is_not_stripped_to_empty() {
        let (s, h) = strip_markers("123", true);
        assert_eq!(s, "123");
        assert_eq!(h, None);
    }

    #[test]
    fn nfd_headword_is_composed() {
        let h = normalize_headword("\u{1100}\u{1175}\u{110E}\u{1161}01", Dict::Stdict);
        assert_eq!(h.norm.as_deref(), Some("기차"));
        assert_eq!(h.homonym, Some(1));
    }

    #[test]
    fn single_syllable_is_kept_with_count() {
        let h = normalize_headword("가01", Dict::Stdict);
        assert_eq!(h.norm.as_deref(), Some("가"));
        assert_eq!(h.syllables, Some(1));
    }

    #[test]
    fn stdict_sense_numbers_in_reference_are_removed() {
        // 표준국어대사전의 "‘상놈「2」’의 센말" 꼴: 뜻 번호 때문에 참조어를 놓치면 상속이 끊긴다(3차 검토 #1)
        assert_eq!(normalize_reference("상놈「2」").as_deref(), Some("상놈"));
        assert_eq!(
            normalize_reference("자식01[Ⅰ]「1」").as_deref(),
            Some("자식")
        );
        assert_eq!(normalize_reference("다음01「10」").as_deref(), Some("다음"));
        assert_eq!(
            normalize_reference("<ptrn_no>1</ptrn_no>간단하다").as_deref(),
            Some("간단하다")
        );
        assert_eq!(normalize_reference("러시아·터키 전쟁"), None);
    }

    #[test]
    fn affix_marker_removed() {
        let h = normalize_headword("-는데", Dict::Stdict);
        assert_eq!(h.norm.as_deref(), Some("는데"));
    }
}
