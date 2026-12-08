//! 끝말잇기 배틀의 한글 처리 크레이트.
//!
//! 한글 연산(입력 정규화, 음절 분해·조합, 두음법칙)은 **이 크레이트에만** 둔다.
//! 모든 함수는 사전·시계·난수와 무관한 순수 함수다.
//!
//! # 쓰는 순서
//!
//! 1. [`normalize_word`]로 입력을 정규화하고(NFC + 공백 제거) 완성형 한글인지 확인한다.
//! 2. [`syllable_count`], [`first_syllable`], [`last_syllable`]로 음절을 본다.
//! 3. [`next_chars`]로 다음 단어의 허용 첫 글자를 구하고, [`can_follow`]로 이어지는지 본다.
//!
//! ```
//! use wordchain_hangul::{last_syllable, next_chars, normalize_word, words_chain, DueumOptions};
//!
//! let opts = DueumOptions::default(); // 정방향 ON, 역방향 OFF (ADR-0003 기본값)
//! let word = normalize_word(" 능 력 ")?;
//! assert_eq!(word, "능력");
//! assert_eq!(next_chars(last_syllable(&word)?, opts), vec!['력', '역']);
//! assert!(words_chain("능력", "역사", opts)?);
//! # Ok::<(), wordchain_hangul::HangulError>(())
//! ```
//!
//! 표제어 기호(`-`, `^`, 동형어 번호) 제거 같은 사전 데이터 전용 처리는 이 크레이트의 범위가 아니다.

#![forbid(unsafe_code)]

mod dueum;
mod error;
mod normalize;
mod syllable;

pub use dueum::{can_follow, next_chars, words_chain, DueumOptions};
pub use error::HangulError;
pub use normalize::{normalize, normalize_word, validate_hangul_syllables};
pub use syllable::{
    compose, decompose, first_syllable, is_hangul_syllable, last_syllable, syllable_count, Jamo,
    CHOSEONG_COUNT, JONGSEONG_COUNT, JUNGSEONG_COUNT,
};
