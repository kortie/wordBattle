//! 완성형 한글 음절의 분해·조합과 단어의 첫 음절·끝 음절·음절 수.
//!
//! 유니코드 한글 음절 영역의 상수는 이 파일에만 둔다.

use crate::error::HangulError;

/// 완성형 한글 음절 영역의 첫 글자 `가`.
const SYLLABLE_BASE: u32 = 0xAC00;
/// 완성형 한글 음절 영역의 끝 글자 `힣`.
const SYLLABLE_LAST: u32 = 0xD7A3;

/// 초성의 가짓수(ㄱ~ㅎ, 19개).
pub const CHOSEONG_COUNT: u8 = 19;
/// 중성의 가짓수(ㅏ~ㅣ, 21개).
pub const JUNGSEONG_COUNT: u8 = 21;
/// 종성의 가짓수(받침 없음 포함 28개).
pub const JONGSEONG_COUNT: u8 = 28;

/// 한 음절을 이루는 초성·중성·종성 번호.
///
/// 번호는 유니코드 한글 음절 배열 순서를 따른다.
///
/// - 초성(0~18): ㄱ0 ㄲ1 ㄴ2 ㄷ3 ㄸ4 ㄹ5 ㅁ6 ㅂ7 ㅃ8 ㅅ9 ㅆ10 ㅇ11 ㅈ12 ㅉ13 ㅊ14 ㅋ15 ㅌ16 ㅍ17 ㅎ18
/// - 중성(0~20): ㅏ0 ㅐ1 ㅑ2 ㅒ3 ㅓ4 ㅔ5 ㅕ6 ㅖ7 ㅗ8 ㅘ9 ㅙ10 ㅚ11 ㅛ12 ㅜ13 ㅝ14 ㅞ15 ㅟ16 ㅠ17 ㅡ18 ㅢ19 ㅣ20
/// - 종성(0~27): 0은 받침 없음, ㄱ1 ㄲ2 ㄳ3 ㄴ4 ㄵ5 ㄶ6 ㄷ7 ㄹ8 ㄺ9 ㄻ10 ㄼ11 ㄽ12 ㄾ13 ㄿ14 ㅀ15 ㅁ16 ㅂ17 ㅄ18 ㅅ19 ㅆ20 ㅇ21 ㅈ22 ㅊ23 ㅋ24 ㅌ25 ㅍ26 ㅎ27
///
/// ```
/// use wordchain_hangul::{compose, decompose, Jamo};
///
/// // "능력"의 끝글자 `력` = ㄹ(5) + ㅕ(6) + ㄱ(1)
/// let jamo = decompose('력')?;
/// assert_eq!(jamo, Jamo { cho: 5, jung: 6, jong: 1 });
/// assert!(jamo.has_jong());
///
/// // 초성만 ㅇ(11)으로 바꾸면 `역`
/// assert_eq!(compose(Jamo { cho: 11, ..jamo })?, '역');
/// # Ok::<(), wordchain_hangul::HangulError>(())
/// ```
#[derive(Debug, Clone, Copy, PartialEq, Eq, Hash)]
pub struct Jamo {
    /// 초성 번호(0~18)
    pub cho: u8,
    /// 중성 번호(0~20)
    pub jung: u8,
    /// 종성 번호(0~27, 0은 받침 없음)
    pub jong: u8,
}

impl Jamo {
    /// 받침(종성)이 있으면 `true`.
    ///
    /// ```
    /// use wordchain_hangul::decompose;
    ///
    /// assert!(decompose('닭')?.has_jong()); // "통닭"의 끝글자
    /// assert!(!decompose('차')?.has_jong()); // "기차"의 끝글자
    /// # Ok::<(), wordchain_hangul::HangulError>(())
    /// ```
    pub fn has_jong(self) -> bool {
        self.jong != 0
    }
}

/// 글자가 완성형 한글 음절(가~힣, U+AC00~U+D7A3)이면 `true`.
///
/// 낱자(`ㄱ`, `ㅏ`), 조합용 자모(U+1100~), 영문·숫자·기호는 `false`다.
///
/// ```
/// use wordchain_hangul::is_hangul_syllable;
///
/// assert!(is_hangul_syllable('차')); // "기차"
/// assert!(!is_hangul_syllable('ㄱ'));
/// assert!(!is_hangul_syllable('a'));
/// ```
pub fn is_hangul_syllable(c: char) -> bool {
    (SYLLABLE_BASE..=SYLLABLE_LAST).contains(&u32::from(c))
}

/// 완성형 한글 음절을 초성·중성·종성 번호로 분해한다.
///
/// 완성형 한글 음절이 아니면 [`HangulError::NotHangulSyllable`](`index`는 0)을 반환한다.
///
/// ```
/// use wordchain_hangul::{decompose, HangulError, Jamo};
///
/// // "통닭"의 끝글자 `닭` = ㄷ(3) + ㅏ(0) + ㄺ(9)
/// assert_eq!(decompose('닭')?, Jamo { cho: 3, jung: 0, jong: 9 });
/// assert_eq!(
///     decompose('ㄱ'),
///     Err(HangulError::NotHangulSyllable { ch: 'ㄱ', index: 0 })
/// );
/// # Ok::<(), HangulError>(())
/// ```
pub fn decompose(c: char) -> Result<Jamo, HangulError> {
    if !is_hangul_syllable(c) {
        return Err(HangulError::NotHangulSyllable { ch: c, index: 0 });
    }
    let code = u32::from(c) - SYLLABLE_BASE;
    let per_cho = u32::from(JUNGSEONG_COUNT) * u32::from(JONGSEONG_COUNT);
    let jong_count = u32::from(JONGSEONG_COUNT);
    // 음절 영역 안이므로 각 값은 항상 u8에 들어간다(초성 < 19, 중성 < 21, 종성 < 28).
    let part =
        |v: u32| u8::try_from(v).map_err(|_| HangulError::NotHangulSyllable { ch: c, index: 0 });
    Ok(Jamo {
        cho: part(code / per_cho)?,
        jung: part(code % per_cho / jong_count)?,
        jong: part(code % jong_count)?,
    })
}

/// 초성·중성·종성 번호를 완성형 한글 음절로 조합한다.
///
/// 번호가 범위를 벗어나면 [`HangulError::JamoOutOfRange`]를 반환한다.
///
/// ```
/// use wordchain_hangul::{compose, HangulError, Jamo};
///
/// // ㅇ(11) + ㅕ(6) + ㄱ(1) = `역` ("역사"의 첫 글자)
/// assert_eq!(compose(Jamo { cho: 11, jung: 6, jong: 1 })?, '역');
/// assert_eq!(
///     compose(Jamo { cho: 19, jung: 0, jong: 0 }),
///     Err(HangulError::JamoOutOfRange { cho: 19, jung: 0, jong: 0 })
/// );
/// # Ok::<(), HangulError>(())
/// ```
pub fn compose(jamo: Jamo) -> Result<char, HangulError> {
    let Jamo { cho, jung, jong } = jamo;
    let out_of_range = HangulError::JamoOutOfRange { cho, jung, jong };
    if cho >= CHOSEONG_COUNT || jung >= JUNGSEONG_COUNT || jong >= JONGSEONG_COUNT {
        return Err(out_of_range);
    }
    let code = SYLLABLE_BASE
        + (u32::from(cho) * u32::from(JUNGSEONG_COUNT) + u32::from(jung))
            * u32::from(JONGSEONG_COUNT)
        + u32::from(jong);
    char::from_u32(code).ok_or(out_of_range)
}

/// 단어의 첫 음절을 반환한다.
///
/// **정규화된 표기**를 받는다(정규화는 [`normalize_word`](crate::normalize_word)가 한다).
/// 빈 문자열이면 [`HangulError::Empty`], 첫 글자가 완성형 한글 음절이 아니면
/// [`HangulError::NotHangulSyllable`]을 반환한다. 첫 글자 외의 글자는 검사하지 않는다.
///
/// ```
/// use wordchain_hangul::{first_syllable, HangulError};
///
/// assert_eq!(first_syllable("역사")?, '역');
/// assert_eq!(first_syllable(""), Err(HangulError::Empty));
/// # Ok::<(), HangulError>(())
/// ```
pub fn first_syllable(word: &str) -> Result<char, HangulError> {
    let ch = word.chars().next().ok_or(HangulError::Empty)?;
    if is_hangul_syllable(ch) {
        Ok(ch)
    } else {
        Err(HangulError::NotHangulSyllable { ch, index: 0 })
    }
}

/// 단어의 끝 음절(끝글자)을 반환한다.
///
/// **정규화된 표기**를 받는다(정규화는 [`normalize_word`](crate::normalize_word)가 한다).
/// 빈 문자열이면 [`HangulError::Empty`], 끝 글자가 완성형 한글 음절이 아니면
/// [`HangulError::NotHangulSyllable`]을 반환한다. 끝 글자 외의 글자는 검사하지 않는다.
///
/// ```
/// use wordchain_hangul::{last_syllable, HangulError};
///
/// assert_eq!(last_syllable("능력")?, '력');
/// assert_eq!(last_syllable("기차")?, '차');
/// # Ok::<(), HangulError>(())
/// ```
pub fn last_syllable(word: &str) -> Result<char, HangulError> {
    let ch = word.chars().next_back().ok_or(HangulError::Empty)?;
    if is_hangul_syllable(ch) {
        Ok(ch)
    } else {
        Err(HangulError::NotHangulSyllable {
            ch,
            index: word.chars().count() - 1,
        })
    }
}

/// 단어의 음절 수를 센다.
///
/// **정규화된 표기**를 받는다. 완성형 한글 음절이 아닌 글자가 있으면
/// [`HangulError::NotHangulSyllable`]을 반환한다. 빈 문자열은 `Ok(0)`이다
/// (규칙 엔진에서 빈 입력은 `InvalidInput`이 아니라 `TooShort`다 — `docs/game-rules.md` §4).
///
/// ```
/// use wordchain_hangul::syllable_count;
///
/// assert_eq!(syllable_count("기차")?, 2);
/// assert_eq!(syllable_count("사과나무")?, 4);
/// assert_eq!(syllable_count("")?, 0);
/// assert!(syllable_count("기차1").is_err());
/// # Ok::<(), wordchain_hangul::HangulError>(())
/// ```
pub fn syllable_count(word: &str) -> Result<usize, HangulError> {
    word.chars().enumerate().try_fold(0, |_, (index, ch)| {
        if is_hangul_syllable(ch) {
            Ok(index + 1)
        } else {
            Err(HangulError::NotHangulSyllable { ch, index })
        }
    })
}

#[cfg(test)]
mod tests {
    use super::*;

    fn jamo(cho: u8, jung: u8, jong: u8) -> Jamo {
        Jamo { cho, jung, jong }
    }

    #[test]
    fn is_hangul_syllable_boundaries() {
        assert!(is_hangul_syllable('가')); // U+AC00
        assert!(is_hangul_syllable('힣')); // U+D7A3
        assert!(is_hangul_syllable('\u{AC00}'));
        assert!(is_hangul_syllable('\u{D7A3}'));
        assert!(!is_hangul_syllable('\u{ABFF}'));
        assert!(!is_hangul_syllable('\u{D7A4}'));
    }

    #[test]
    fn is_hangul_syllable_rejects_non_syllables() {
        for c in [
            'ㄱ', 'ㅏ', '\u{1100}', '\u{1161}', '\u{11A8}', 'a', 'Z', '1', '-', '^', '·', ' ',
            '漢', 'あ',
        ] {
            assert!(!is_hangul_syllable(c), "{c:?}");
        }
    }

    #[test]
    fn decompose_examples() {
        assert_eq!(decompose('가').unwrap(), jamo(0, 0, 0));
        assert_eq!(decompose('힣').unwrap(), jamo(18, 20, 27));
        assert_eq!(decompose('력').unwrap(), jamo(5, 6, 1));
        assert_eq!(decompose('역').unwrap(), jamo(11, 6, 1));
        assert_eq!(decompose('차').unwrap(), jamo(14, 0, 0));
        assert_eq!(decompose('닭').unwrap(), jamo(3, 0, 9)); // 겹받침 ㄺ
        assert_eq!(decompose('삶').unwrap(), jamo(9, 0, 10)); // 겹받침 ㄻ
        assert_eq!(decompose('의').unwrap(), jamo(11, 19, 0)); // ㅢ
        assert_eq!(decompose('늄').unwrap(), jamo(2, 17, 16));
    }

    #[test]
    fn decompose_rejects_non_syllables() {
        for c in ['ㄱ', 'ㅏ', '\u{1100}', 'a', '1', ' '] {
            assert_eq!(
                decompose(c),
                Err(HangulError::NotHangulSyllable { ch: c, index: 0 }),
                "{c:?}"
            );
        }
    }

    #[test]
    fn compose_examples() {
        assert_eq!(compose(jamo(0, 0, 0)).unwrap(), '가');
        assert_eq!(compose(jamo(18, 20, 27)).unwrap(), '힣');
        assert_eq!(compose(jamo(11, 6, 1)).unwrap(), '역');
        assert_eq!(compose(jamo(3, 0, 9)).unwrap(), '닭');
        assert_eq!(compose(jamo(11, 19, 0)).unwrap(), '의');
    }

    #[test]
    fn compose_rejects_out_of_range() {
        for (cho, jung, jong) in [(19, 0, 0), (0, 21, 0), (0, 0, 28), (255, 255, 255)] {
            assert_eq!(
                compose(jamo(cho, jung, jong)),
                Err(HangulError::JamoOutOfRange { cho, jung, jong })
            );
        }
    }

    #[test]
    fn decompose_compose_roundtrip_all_syllables() {
        let mut count = 0u32;
        for code in SYLLABLE_BASE..=SYLLABLE_LAST {
            let c = char::from_u32(code).unwrap();
            let j = decompose(c).unwrap();
            assert!(j.cho < CHOSEONG_COUNT && j.jung < JUNGSEONG_COUNT && j.jong < JONGSEONG_COUNT);
            assert_eq!(compose(j).unwrap(), c);
            count += 1;
        }
        assert_eq!(count, 11_172);
    }

    #[test]
    fn has_jong() {
        assert!(decompose('력').unwrap().has_jong());
        assert!(decompose('삶').unwrap().has_jong());
        assert!(!decompose('의').unwrap().has_jong());
    }

    #[test]
    fn first_and_last_syllable() {
        assert_eq!(first_syllable("기차").unwrap(), '기');
        assert_eq!(last_syllable("기차").unwrap(), '차');
        assert_eq!(first_syllable("사과나무").unwrap(), '사');
        assert_eq!(last_syllable("사과나무").unwrap(), '무');
        assert_eq!(last_syllable("통닭").unwrap(), '닭');
        assert_eq!(last_syllable("주의").unwrap(), '의');
        // 1음절 단어는 첫 음절과 끝 음절이 같다
        assert_eq!(first_syllable("기").unwrap(), '기');
        assert_eq!(last_syllable("기").unwrap(), '기');
    }

    #[test]
    fn first_and_last_syllable_errors() {
        assert_eq!(first_syllable(""), Err(HangulError::Empty));
        assert_eq!(last_syllable(""), Err(HangulError::Empty));
        assert_eq!(
            first_syllable("ㄱ차"),
            Err(HangulError::NotHangulSyllable {
                ch: 'ㄱ', index: 0
            })
        );
        assert_eq!(
            last_syllable("기차1"),
            Err(HangulError::NotHangulSyllable { ch: '1', index: 2 })
        );
        // 정규화하지 않은 NFD 입력은 음절이 아니다(먼저 normalize_word를 거쳐야 한다)
        assert!(first_syllable("\u{1100}\u{1175}\u{110E}\u{1161}").is_err());
    }

    #[test]
    fn syllable_count_examples() {
        assert_eq!(syllable_count("").unwrap(), 0);
        assert_eq!(syllable_count("기").unwrap(), 1); // 규칙 엔진에서는 TooShort
        assert_eq!(syllable_count("기차").unwrap(), 2);
        assert_eq!(syllable_count("사과나무").unwrap(), 4);
        assert_eq!(
            syllable_count("기차1"),
            Err(HangulError::NotHangulSyllable { ch: '1', index: 2 })
        );
        assert_eq!(
            syllable_count("기 차"),
            Err(HangulError::NotHangulSyllable { ch: ' ', index: 1 })
        );
    }
}
