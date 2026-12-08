//! 한글 처리 에러 타입.

use thiserror::Error;

/// 한글 처리에서 생길 수 있는 에러.
///
/// 규칙 엔진(`wordchain-core`)에서는 [`HangulError::NotHangulSyllable`]이
/// 거절 사유 `InvalidInput`에 대응한다(ADR-0006).
///
/// ```
/// use wordchain_hangul::{normalize_word, HangulError};
///
/// assert_eq!(
///     normalize_word("기차1"),
///     Err(HangulError::NotHangulSyllable { ch: '1', index: 2 })
/// );
/// ```
#[derive(Debug, Clone, Copy, PartialEq, Eq, Hash, Error)]
#[non_exhaustive]
pub enum HangulError {
    /// 완성형 한글 음절(가~힣, U+AC00~U+D7A3)이 아닌 글자가 있다.
    ///
    /// `index`는 검사한 문자열에서 그 글자의 위치(0부터, 글자 단위)다.
    #[error("완성형 한글 음절이 아닌 글자가 있습니다: {ch:?} ({index}번째 글자, 0부터)")]
    NotHangulSyllable {
        /// 문제가 된 글자
        ch: char,
        /// 글자 단위 위치(0부터)
        index: usize,
    },

    /// 빈 문자열이라 첫 음절·끝 음절이 없다.
    #[error("빈 문자열에는 음절이 없습니다")]
    Empty,

    /// 초성·중성·종성 번호가 범위를 벗어나 음절을 조합할 수 없다.
    #[error("자모 번호가 범위를 벗어났습니다 (초성 {cho}, 중성 {jung}, 종성 {jong})")]
    JamoOutOfRange {
        /// 초성 번호(0~18이어야 한다)
        cho: u8,
        /// 중성 번호(0~20이어야 한다)
        jung: u8,
        /// 종성 번호(0~27이어야 한다)
        jong: u8,
    },
}
