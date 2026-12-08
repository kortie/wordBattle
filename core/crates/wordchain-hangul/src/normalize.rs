//! 입력 정규화: NFC + 공백 제거, 완성형 한글 검사 (`docs/game-rules.md` §3).

use unicode_normalization::UnicodeNormalization;

use crate::error::HangulError;
use crate::syllable::syllable_count;

/// 입력을 NFC로 정규화하고 모든 공백을 제거한다.
///
/// - NFC: 자모가 분리된 입력(NFD, U+1100~)을 완성형 음절로 합친다.
/// - 공백: [`char::is_whitespace`]에 해당하는 모든 글자(스페이스, 탭, 줄바꿈, 전각 공백 U+3000 등)를
///   앞뒤·중간 가리지 않고 제거한다.
///
/// 한글인지 검사하지는 않는다. 검사까지 하려면 [`normalize_word`]를 쓴다.
///
/// ```
/// use wordchain_hangul::normalize;
///
/// assert_eq!(normalize("기 차"), "기차");
/// assert_eq!(normalize("  기차\t"), "기차");
/// // 자모 분리 입력(ㄱ ㅣ ㅊ ㅏ)
/// assert_eq!(normalize("\u{1100}\u{1175}\u{110E}\u{1161}"), "기차");
/// // 한글이 아닌 글자는 그대로 남는다
/// assert_eq!(normalize("기차 1"), "기차1");
/// ```
pub fn normalize(input: &str) -> String {
    input.nfc().filter(|c| !c.is_whitespace()).collect()
}

/// 문자열의 모든 글자가 완성형 한글 음절(가~힣)인지 검사한다. 정규화는 하지 않는다.
///
/// 처음 만난 잘못된 글자를 [`HangulError::NotHangulSyllable`]로 알려 준다.
/// 빈 문자열은 `Ok(())`다.
///
/// ```
/// use wordchain_hangul::{validate_hangul_syllables, HangulError};
///
/// assert_eq!(validate_hangul_syllables("기차"), Ok(()));
/// assert_eq!(
///     validate_hangul_syllables("ㄱ차"),
///     Err(HangulError::NotHangulSyllable { ch: 'ㄱ', index: 0 })
/// );
/// ```
pub fn validate_hangul_syllables(s: &str) -> Result<(), HangulError> {
    syllable_count(s).map(|_| ())
}

/// 입력을 정규화([`normalize`])한 뒤 전부 완성형 한글 음절인지 검사해 정규화된 표기를 반환한다.
///
/// 판정·비교·사전 키에는 항상 이 함수의 결과를 쓴다.
/// 한글이 아닌 글자(영문·숫자·낱자·기호)가 남으면 [`HangulError::NotHangulSyllable`]을 반환하며,
/// 규칙 엔진에서는 거절 사유 `InvalidInput`에 대응한다(ADR-0006).
/// `index`는 **정규화된 뒤**의 글자 위치다.
///
/// 음절 수는 검사하지 않는다. 공백만 있는 입력은 `Ok("")`이고, 1음절도 `Ok`다
/// (규칙 엔진에서 `TooShort`로 다룬다).
///
/// ```
/// use wordchain_hangul::{normalize_word, HangulError};
///
/// assert_eq!(normalize_word("차 표")?, "차표");
/// assert_eq!(normalize_word("\u{1100}\u{1175}\u{110E}\u{1161}")?, "기차");
/// assert_eq!(
///     normalize_word("기차1"),
///     Err(HangulError::NotHangulSyllable { ch: '1', index: 2 })
/// );
/// assert_eq!(normalize_word("  ")?, "");
/// # Ok::<(), HangulError>(())
/// ```
pub fn normalize_word(input: &str) -> Result<String, HangulError> {
    let normalized = normalize(input);
    validate_hangul_syllables(&normalized)?;
    Ok(normalized)
}

#[cfg(test)]
mod tests {
    use super::*;

    // reference.md §6 정규화 테스트 벡터 ------------------------------------

    #[test]
    fn ref6_inner_space() {
        assert_eq!(normalize_word("기 차").unwrap(), "기차");
    }

    #[test]
    fn ref6_leading_trailing_space_and_tab() {
        assert_eq!(normalize_word("  기차\t").unwrap(), "기차");
    }

    #[test]
    fn ref6_nfd_input() {
        let nfd = "\u{1100}\u{1175}\u{110E}\u{1161}";
        assert_eq!(nfd.chars().count(), 4);
        let out = normalize_word(nfd).unwrap();
        assert_eq!(out, "\u{AE30}\u{CC28}");
        assert_eq!(out, "기차");
    }

    #[test]
    fn ref6_digit_is_invalid_input() {
        assert_eq!(
            normalize_word("기차1"),
            Err(HangulError::NotHangulSyllable { ch: '1', index: 2 })
        );
    }

    #[test]
    fn ref6_compat_jamo_is_invalid_input() {
        assert_eq!(
            normalize_word("ㄱ차"),
            Err(HangulError::NotHangulSyllable {
                ch: 'ㄱ', index: 0
            })
        );
    }

    #[test]
    fn ref6_single_syllable_is_valid_here_too_short_in_core() {
        // `TooShort` 판정은 규칙 엔진 몫이다. 이 크레이트는 음절 수만 알려 준다.
        let out = normalize_word("기").unwrap();
        assert_eq!(out, "기");
        assert_eq!(crate::syllable_count(&out).unwrap(), 1);
    }

    // 그 밖의 정규화 ---------------------------------------------------------

    #[test]
    fn removes_every_kind_of_whitespace() {
        // 스페이스, 탭, 줄바꿈, 전각 공백(U+3000), 줄 바꿈 없는 공백(U+00A0)
        assert_eq!(normalize("기 \t차\n\r\u{3000}표\u{00A0}"), "기차표");
        assert_eq!(
            normalize_word("\u{3000}차\u{3000}표\u{3000}").unwrap(),
            "차표"
        );
    }

    #[test]
    fn empty_and_whitespace_only_are_ok_empty() {
        // 빈 입력은 InvalidInput이 아니라 TooShort다(game-rules.md §4)
        assert_eq!(normalize_word("").unwrap(), "");
        assert_eq!(normalize_word("  ").unwrap(), "");
        assert_eq!(normalize_word(" \t\u{3000}").unwrap(), "");
    }

    #[test]
    fn nfd_with_final_consonant_and_spaces() {
        // 능력: ㄴ ㅡ ㅇ(종성) / ㄹ ㅕ ㄱ(종성), 중간에 공백
        let nfd = "\u{1102}\u{1173}\u{11BC} \u{1105}\u{1167}\u{11A8}";
        assert_eq!(normalize_word(nfd).unwrap(), "능력");
    }

    #[test]
    fn nfd_double_final_consonant() {
        // 닭: ㄷ ㅏ ㄺ(종성 U+11B0)
        assert_eq!(normalize_word("\u{1103}\u{1161}\u{11B0}").unwrap(), "닭");
    }

    #[test]
    fn already_nfc_is_unchanged() {
        assert_eq!(normalize("사과나무"), "사과나무");
        assert_eq!(normalize_word("사과나무").unwrap(), "사과나무");
    }

    #[test]
    fn normalize_is_idempotent() {
        for s in [
            "기 차",
            "\u{1100}\u{1175}\u{110E}\u{1161}",
            "기차1",
            " a b ",
        ] {
            let once = normalize(s);
            assert_eq!(normalize(&once), once);
        }
    }

    #[test]
    fn normalize_keeps_non_hangul() {
        assert_eq!(normalize(" a b 1 "), "ab1");
        assert_eq!(normalize("기-차"), "기-차");
    }

    #[test]
    fn rejects_non_hangul_inputs() {
        for (input, ch, index) in [
            ("abc", 'a', 0),
            ("기차a", 'a', 2),
            ("기-차", '-', 1),
            ("기^차", '^', 1),
            ("기차!", '!', 2),
            ("ㅏ", 'ㅏ', 0),
            ("기ㅊ", 'ㅊ', 1),
            ("漢字", '漢', 0),
            ("기·차", '·', 1),
            ("기\u{200B}차", '\u{200B}', 1), // 폭 없는 공백은 공백 문자가 아니다
        ] {
            assert_eq!(
                normalize_word(input),
                Err(HangulError::NotHangulSyllable { ch, index }),
                "{input:?}"
            );
        }
    }

    #[test]
    fn error_index_is_after_normalization() {
        // 공백이 빠진 뒤의 위치: "기 차 1" → "기차1" → 2
        assert_eq!(
            normalize_word("기 차 1"),
            Err(HangulError::NotHangulSyllable { ch: '1', index: 2 })
        );
    }

    #[test]
    fn lone_conjoining_jamo_is_rejected() {
        // 초성만 있는 조합용 자모는 NFC로도 음절이 되지 않는다
        assert_eq!(
            normalize_word("\u{1100}"),
            Err(HangulError::NotHangulSyllable {
                ch: '\u{1100}',
                index: 0
            })
        );
    }

    #[test]
    fn validate_does_not_normalize() {
        assert_eq!(validate_hangul_syllables(""), Ok(()));
        assert_eq!(validate_hangul_syllables("기차"), Ok(()));
        assert_eq!(
            validate_hangul_syllables("기 차"),
            Err(HangulError::NotHangulSyllable { ch: ' ', index: 1 })
        );
        assert!(validate_hangul_syllables("\u{1100}\u{1175}").is_err());
    }

    #[test]
    fn error_message_is_korean_and_names_the_char() {
        let msg = normalize_word("기차1").unwrap_err().to_string();
        assert!(msg.contains("완성형 한글"), "{msg}");
        assert!(msg.contains('1'), "{msg}");
    }
}
