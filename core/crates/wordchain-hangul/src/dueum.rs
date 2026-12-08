//! 두음법칙과 끝말 잇기 판정 (ADR-0003, `docs/game-rules.md` §5).
//!
//! 사전과 무관한 순수 함수다. 음절(초성·중성)만 보고 판정하며 한자어 여부는 따지지 않는다.

use crate::error::HangulError;
use crate::syllable::{compose, decompose, first_syllable, last_syllable, Jamo};

/// 초성 ㄴ의 번호.
const CHO_NIEUN: u8 = 2;
/// 초성 ㄹ의 번호.
const CHO_RIEUL: u8 = 5;
/// 초성 ㅇ의 번호.
const CHO_IEUNG: u8 = 11;
/// 두음법칙에서 ㄴ·ㄹ이 ㅇ으로 바뀌는 중성: ㅑ ㅕ ㅖ ㅛ ㅠ ㅣ.
const IY_JUNGSEONG: [u8; 6] = [2, 6, 7, 12, 17, 20];

/// 두음법칙 설정. 정방향과 역방향을 각각 켜고 끈다(ADR-0003).
///
/// | 필드 | 의미 | 예 | 기본값 |
/// |---|---|---|---|
/// | `forward` | 정방향: 끝글자의 ㄹ·ㄴ을 두음법칙대로 바꾼 글자로도 시작 가능 | 력→역, 녀→여, 라→나 | 켬 |
/// | `reverse` | 역방향: 정방향 표를 거꾸로 적용한 글자로도 시작 가능 | 역→력·녁, 나→라 | 끔 |
///
/// ```
/// use wordchain_hangul::{next_chars, DueumOptions};
///
/// // 기본값: 정방향만 켬
/// assert_eq!(DueumOptions::default(), DueumOptions::new(true, false));
///
/// // "지역"의 끝글자 `역`
/// assert_eq!(next_chars('역', DueumOptions::default()), vec!['역']);
/// assert_eq!(next_chars('역', DueumOptions::new(false, true)), vec!['역', '력', '녁']);
/// ```
#[derive(Debug, Clone, Copy, PartialEq, Eq, Hash)]
pub struct DueumOptions {
    /// 정방향(력→역, 라→나) 허용 여부
    pub forward: bool,
    /// 역방향(역→력·녁, 나→라) 허용 여부
    pub reverse: bool,
}

impl DueumOptions {
    /// 두 방향을 지정해 설정을 만든다.
    ///
    /// ```
    /// use wordchain_hangul::DueumOptions;
    ///
    /// let both = DueumOptions::new(true, true);
    /// assert!(both.forward && both.reverse);
    /// ```
    pub const fn new(forward: bool, reverse: bool) -> Self {
        Self { forward, reverse }
    }
}

impl Default for DueumOptions {
    /// ADR-0003의 기본값: 정방향 켬, 역방향 끔.
    fn default() -> Self {
        Self::new(true, false)
    }
}

/// 끝글자 `last` 뒤에 올 단어의 **허용 첫 글자 목록**을 만든다.
///
/// - 순서는 고정이다: 원래 글자 → 정방향 후보 → 역방향 후보(ㄹ → ㄴ). 중복은 없다.
/// - 원래 글자는 항상 첫 번째로 들어 있다. 두 방향 모두 끄면 `[last]`다.
/// - 받침(종성)은 그대로 유지하고, **한 단계만** 적용한다(`리→이`로 얻은 `이`를 다시 바꾸지 않는다).
/// - 그 글자로 시작하는 단어가 사전에 있는지는 보지 않는다.
/// - `last`가 완성형 한글 음절이 아니면 `[last]`를 반환한다.
///
/// ```
/// use wordchain_hangul::{next_chars, DueumOptions};
///
/// let default = DueumOptions::default(); // 정방향만
/// assert_eq!(next_chars('력', default), vec!['력', '역']); // 능력 → 역사
/// assert_eq!(next_chars('리', default), vec!['리', '이']); // 요리 → 이불
/// assert_eq!(next_chars('라', default), vec!['라', '나']); // 나라 → 나비
/// assert_eq!(next_chars('차', default), vec!['차']); // 기차 → 차표
///
/// let reverse_only = DueumOptions::new(false, true);
/// assert_eq!(next_chars('이', reverse_only), vec!['이', '리', '니']); // 나이 → 리본
/// assert_eq!(next_chars('나', reverse_only), vec!['나', '라']); // 바나나 → 라면
///
/// assert_eq!(next_chars('력', DueumOptions::new(false, false)), vec!['력']);
/// ```
pub fn next_chars(last: char, opts: DueumOptions) -> Vec<char> {
    let mut out = vec![last];
    let Ok(jamo) = decompose(last) else {
        return out;
    };
    let is_iy = IY_JUNGSEONG.contains(&jamo.jung);
    let mut push = |cho: u8| {
        if let Ok(c) = compose(Jamo { cho, ..jamo }) {
            if !out.contains(&c) {
                out.push(c);
            }
        }
    };
    if opts.forward {
        match (jamo.cho, is_iy) {
            (CHO_NIEUN | CHO_RIEUL, true) => push(CHO_IEUNG),
            (CHO_RIEUL, false) => push(CHO_NIEUN),
            _ => {}
        }
    }
    if opts.reverse {
        match (jamo.cho, is_iy) {
            (CHO_IEUNG, true) => {
                push(CHO_RIEUL);
                push(CHO_NIEUN);
            }
            (CHO_NIEUN, false) => push(CHO_RIEUL),
            _ => {}
        }
    }
    out
}

/// 앞 단어의 끝 음절 `prev_last` 뒤에 `next_first`로 시작하는 단어가 이어질 수 있으면 `true`.
///
/// `next_chars(prev_last, opts)`에 `next_first`가 들어 있는지와 같다.
///
/// ```
/// use wordchain_hangul::{can_follow, DueumOptions};
///
/// let default = DueumOptions::default();
/// assert!(can_follow('차', '차', default)); // 기차 → 차표
/// assert!(can_follow('력', '역', default)); // 능력 → 역사
/// assert!(!can_follow('이', '리', default)); // 나이 → 리본 (역방향이 꺼져 있다)
/// assert!(can_follow('이', '리', DueumOptions::new(false, true)));
/// ```
pub fn can_follow(prev_last: char, next_first: char, opts: DueumOptions) -> bool {
    next_chars(prev_last, opts).contains(&next_first)
}

/// 단어 `prev` 뒤에 단어 `next`가 이어질 수 있는지 판단한다.
///
/// `prev`의 끝 음절과 `next`의 첫 음절만 본다(단어 내부 음절에는 두음법칙을 적용하지 않는다).
/// 두 단어 모두 **정규화된 표기**여야 한다. 빈 문자열이거나 해당 음절이 완성형 한글이 아니면
/// 에러를 반환한다. 사전 등재 여부·음절 수는 보지 않는다.
///
/// ```
/// use wordchain_hangul::{words_chain, DueumOptions};
///
/// let default = DueumOptions::default();
/// assert!(words_chain("기차", "차표", default)?);
/// assert!(words_chain("능력", "역사", default)?);
/// assert!(words_chain("소녀", "여우", default)?);
/// assert!(!words_chain("나이", "리본", default)?);
/// assert!(!words_chain("능력", "역사", DueumOptions::new(false, false))?);
/// # Ok::<(), wordchain_hangul::HangulError>(())
/// ```
pub fn words_chain(prev: &str, next: &str, opts: DueumOptions) -> Result<bool, HangulError> {
    let prev_last = last_syllable(prev)?;
    let next_first = first_syllable(next)?;
    Ok(can_follow(prev_last, next_first, opts))
}

#[cfg(test)]
mod tests {
    use super::*;

    const FORWARD: DueumOptions = DueumOptions::new(true, false);
    const REVERSE: DueumOptions = DueumOptions::new(false, true);
    const BOTH: DueumOptions = DueumOptions::new(true, true);
    const OFF: DueumOptions = DueumOptions::new(false, false);

    fn all_syllables() -> impl Iterator<Item = char> {
        '가'..='힣'
    }

    /// `"력역"` → `('력', ['력', '역'])`: 첫 글자가 끝글자, 전체가 기대 목록.
    fn check(opts: DueumOptions, table: &[&str]) {
        for row in table {
            let expected: Vec<char> = row.chars().collect();
            let last = expected[0];
            assert_eq!(
                next_chars(last, opts),
                expected,
                "끝글자 {last:?}, {opts:?}"
            );
        }
    }

    #[test]
    fn default_is_forward_on_reverse_off() {
        assert_eq!(DueumOptions::default(), FORWARD);
    }

    // reference.md §2 — 정방향만 --------------------------------------------

    #[test]
    fn ref2_forward_only() {
        check(
            FORWARD,
            &[
                "력역", "녀여", "뇨요", "뉴유", "니이", "녁역", "례예", "료요", "률율", "리이",
                "림임", "라나", "락낙", "래내", "로노", "론논", "뢰뇌", "루누", "릉능", "르느",
                "나", "노", "가", "역",
            ],
        );
    }

    // reference.md §3 — 역방향만 --------------------------------------------

    #[test]
    fn ref3_reverse_only() {
        check(
            REVERSE,
            &[
                "역력녁",
                "이리니",
                "요료뇨",
                "유류뉴",
                "예례녜",
                "나라",
                "노로",
                "능릉",
                "력",
                "가",
                "아",
            ],
        );
    }

    // reference.md §4 — 둘 다 켬 --------------------------------------------

    #[test]
    fn ref4_both_on() {
        check(BOTH, &["력역", "역력녁", "로노", "노로", "녀여"]);
    }

    // reference.md §5 — 둘 다 끔 --------------------------------------------

    #[test]
    fn ref5_both_off_is_identity_for_every_syllable() {
        let mut count = 0;
        for c in all_syllables() {
            assert_eq!(next_chars(c, OFF), vec![c]);
            count += 1;
        }
        assert_eq!(count, 11_172);
    }

    // SKILL.md §3·§6, ADR-0003 예시 ------------------------------------------

    #[test]
    fn skill_examples_with_real_words() {
        let last = |w: &str| last_syllable(w).unwrap();
        assert_eq!(next_chars(last("능력"), FORWARD), vec!['력', '역']);
        assert_eq!(next_chars(last("요리"), FORWARD), vec!['리', '이']);
        assert_eq!(next_chars(last("기차"), FORWARD), vec!['차']);
        assert_eq!(next_chars(last("소녀"), FORWARD), vec!['녀', '여']);
        assert_eq!(next_chars(last("나라"), FORWARD), vec!['라', '나']);
        assert_eq!(next_chars(last("나이"), FORWARD), vec!['이']);
        assert_eq!(next_chars(last("능력"), OFF), vec!['력']);
        assert_eq!(next_chars(last("나이"), REVERSE), vec!['이', '리', '니']);
        assert_eq!(next_chars(last("바나나"), REVERSE), vec!['나', '라']);
        assert_eq!(next_chars(last("능력"), REVERSE), vec!['력']);
        assert_eq!(next_chars(last("지역"), BOTH), vec!['역', '력', '녁']);
        assert_eq!(next_chars(last("요리"), BOTH), vec!['리', '이']);
    }

    #[test]
    fn skill_table_forward_examples() {
        check(FORWARD, &["녀여", "뇨요", "뉴유", "니이", "녁역"]);
        check(FORWARD, &["력역", "료요", "류유", "리이", "례예"]);
        check(FORWARD, &["라나", "래내", "로노", "뢰뇌", "루누", "르느"]);
    }

    #[test]
    fn skill_table_reverse_examples() {
        check(REVERSE, &["역력녁", "이리니", "요료뇨"]);
        check(REVERSE, &["나라", "노로", "능릉"]);
    }

    #[test]
    fn one_step_only() {
        // 리→이 뒤에 이→니로 한 번 더 가지 않는다
        assert_eq!(next_chars('리', BOTH), vec!['리', '이']);
        assert!(!next_chars('리', BOTH).contains(&'니'));
        // 라→나 뒤에 다시 바꾸지 않는다
        assert_eq!(next_chars('라', BOTH), vec!['라', '나']);
        // 니→이(정방향)만, 이→리(역방향의 다음 단계)는 없다
        assert_eq!(next_chars('니', BOTH), vec!['니', '이']);
    }

    #[test]
    fn jongseong_is_kept() {
        check(
            FORWARD,
            &["력역", "릉능", "률율", "랑낭", "량양", "념염", "룡용"],
        );
        check(REVERSE, &["능릉", "역력녁", "양량냥", "용룡뇽", "난란"]);
    }

    #[test]
    fn rare_vowels_follow_the_rule_too() {
        // reference.md §1: ㄹ + ㅒ/ㅢ/ㅘ 등 드문 조합도 규칙대로
        check(FORWARD, &["럐냬", "릐늬", "롸놔"]);
        check(REVERSE, &["냬럐", "늬릐", "놔롸"]);
        // ㄴ + i/y 계열은 역방향 대상이 아니고, ㅇ + 그 밖의 모음도 대상이 아니다
        check(REVERSE, &["녀", "니", "아", "오", "의"]);
    }

    #[test]
    fn unrelated_initials_never_change() {
        // ㄴ·ㄹ·ㅇ이 아닌 초성은 어떤 설정에서도 바뀌지 않는다
        check(
            BOTH,
            &["가", "차", "닭", "삶", "힣", "마", "하", "쇼", "미", "겨"],
        );
    }

    #[test]
    fn boundaries() {
        assert_eq!(next_chars('가', BOTH), vec!['가']); // U+AC00
        assert_eq!(next_chars('힣', BOTH), vec!['힣']); // U+D7A3
        assert_eq!(next_chars('닭', BOTH), vec!['닭']); // 겹받침
        assert_eq!(next_chars('삶', BOTH), vec!['삶']);
        assert_eq!(next_chars('의', BOTH), vec!['의']); // ㅇ + ㅢ는 대상 아님
        assert_eq!(next_chars('늄', FORWARD), vec!['늄', '윰']); // ㄴ + ㅠ
    }

    #[test]
    fn non_syllable_input_is_returned_as_is() {
        for c in ['ㄱ', 'ㅏ', 'a', '1', ' ', '\u{1105}'] {
            assert_eq!(next_chars(c, BOTH), vec![c]);
        }
    }

    #[test]
    fn invariants_for_every_syllable() {
        for c in all_syllables() {
            for opts in [FORWARD, REVERSE, BOTH, OFF] {
                let out = next_chars(c, opts);
                // 원래 글자가 맨 앞
                assert_eq!(out[0], c);
                // 중복 없음
                for (i, a) in out.iter().enumerate() {
                    assert!(!out[i + 1..].contains(a), "{c:?} {opts:?} {out:?}");
                }
                // 최대 3개, 모두 완성형 음절, 중성·종성은 그대로
                assert!(out.len() <= 3);
                let j = decompose(c).unwrap();
                for o in &out {
                    let oj = decompose(*o).unwrap();
                    assert_eq!((oj.jung, oj.jong), (j.jung, j.jong));
                }
            }
            // 둘 다 켬 = 원래 글자 + 정방향 후보 + 역방향 후보 (순서 유지)
            let mut union = next_chars(c, FORWARD);
            for r in next_chars(c, REVERSE) {
                if !union.contains(&r) {
                    union.push(r);
                }
            }
            assert_eq!(next_chars(c, BOTH), union);
        }
    }

    #[test]
    fn reverse_is_the_inverse_of_forward() {
        for c in all_syllables() {
            // 정방향 c→d 이면 역방향 d→c
            for d in next_chars(c, FORWARD).into_iter().skip(1) {
                assert!(next_chars(d, REVERSE).contains(&c), "{c:?}→{d:?}");
            }
            // 역방향 c→d 이면 정방향 d→c
            for d in next_chars(c, REVERSE).into_iter().skip(1) {
                assert!(next_chars(d, FORWARD).contains(&c), "{c:?}→{d:?}");
            }
        }
    }

    // can_follow / words_chain ----------------------------------------------

    #[test]
    fn can_follow_matches_next_chars() {
        assert!(can_follow('차', '차', OFF));
        assert!(!can_follow('차', '자', BOTH));
        assert!(can_follow('력', '역', FORWARD));
        assert!(can_follow('력', '력', FORWARD));
        assert!(!can_follow('력', '역', OFF));
        assert!(!can_follow('력', '역', REVERSE));
        assert!(can_follow('역', '력', REVERSE));
        assert!(can_follow('역', '녁', REVERSE));
        assert!(!can_follow('역', '력', FORWARD));
        // 받침이 다르면 이어지지 않는다
        assert!(!can_follow('력', '여', FORWARD));
        // 음절이 아닌 글자는 자기 자신과만 같다
        assert!(!can_follow('ㄱ', '가', BOTH));
    }

    /// ADR-0003 예시 표(설정, 앞 단어, 입력, 이어지는가).
    #[test]
    fn adr0003_example_table() {
        for (opts, prev, next, expected) in [
            (FORWARD, "능력", "역사", true),
            (FORWARD, "소녀", "여우", true),
            (FORWARD, "나라", "나비", true),
            (FORWARD, "나이", "리본", false),
            (OFF, "능력", "역사", false),
            (REVERSE, "나이", "리본", true),
            (REVERSE, "바나나", "라면", true),
            (REVERSE, "능력", "역사", false),
            (BOTH, "지역", "역사", true),
            (BOTH, "요리", "이불", true),
        ] {
            assert_eq!(
                words_chain(prev, next, opts).unwrap(),
                expected,
                "{prev} → {next} {opts:?}"
            );
        }
    }

    #[test]
    fn words_chain_basic() {
        assert!(words_chain("기차", "차표", OFF).unwrap());
        assert!(!words_chain("기차", "기차", OFF).unwrap());
        assert!(!words_chain("기차", "표지", BOTH).unwrap());
    }

    #[test]
    fn dueum_applies_only_to_the_first_syllable_of_next_word() {
        // 앞 단어의 내부 음절(력)은 보지 않는다: "역사"의 끝글자는 `사`
        assert!(!words_chain("력사", "역사", BOTH).unwrap());
        // 다음 단어의 둘째 음절이 맞아도 소용없다
        assert!(!words_chain("능력", "지역", BOTH).unwrap());
        // 첫 글자 조건만 본다: `력사`는 사전에 없지만 여기서는 이어진다(사전 판정은 규칙 엔진 몫)
        assert!(words_chain("능력", "력사", FORWARD).unwrap());
    }

    #[test]
    fn words_chain_errors() {
        assert_eq!(words_chain("", "차표", FORWARD), Err(HangulError::Empty));
        assert_eq!(words_chain("기차", "", FORWARD), Err(HangulError::Empty));
        assert_eq!(
            words_chain("기차1", "차표", FORWARD),
            Err(HangulError::NotHangulSyllable { ch: '1', index: 2 })
        );
        assert_eq!(
            words_chain("기차", "ㅊ표", FORWARD),
            Err(HangulError::NotHangulSyllable {
                ch: 'ㅊ', index: 0
            })
        );
    }
}
