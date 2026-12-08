//! 국립국어원 사전 3종(표준국어대사전·우리말샘·한국어기초사전) XML을 끝말잇기용 SQLite 단어 DB로 바꾸는 빌드 도구.
//!
//! 2단계 파이프라인(ADR-0011, `docs/dictionary-data.md` §9·§10):
//!
//! 1. [`staging::stage`] — 원본 XML → 스테이징 SQLite. 바뀐 사전만 다시 적재한다.
//! 2. [`app::build_app`] — 스테이징 → 앱 DB(`words.sqlite`) + `manifest.json` + `DATA_LICENSE.txt` + 빌드 리포트.
//!
//! 네트워크를 쓰지 않는다. 한글 정규화는 모두 `wordchain-hangul`을 통한다.
//!
//! ```
//! use dict_builder::flags::Dict;
//! use dict_builder::headword::normalize_headword;
//! assert_eq!(normalize_headword("사과-나무01", Dict::Stdict).norm.as_deref(), Some("사과나무"));
//! ```

#![forbid(unsafe_code)]

pub mod app;
pub mod error;
pub mod flags;
pub mod headword;
pub mod parse;
pub mod report;
pub mod review;
pub mod rules;
pub mod sanitize;
pub mod staging;
pub mod util;

pub use error::{BuildError, Result};
