//! 사전 열기. **`wordchain-dict`를 쓰는 곳은 이 파일 하나다.**
//!
//! `wc_engine_new`는 사전을 [`open_dictionary`]로만 연다. 이 크레이트의 나머지는 사전을
//! `Box<dyn WordLookup + Send>`로만 보고, SQLite를 모른다.

use std::path::Path;

use wordchain_core::WordLookup;
use wordchain_dict::{DictOpenError, SqliteDictionary};

/// 엔진이 가지는 사전. 핸들을 다른 스레드로 넘길 수 있어야 하므로 `Send`다(`docs/ffi-contract.md` §8.1).
pub type BoxedLookup = Box<dyn WordLookup + Send>;

/// 사전을 열지 못한 이유. 변형이 오류 `code`를 정한다(`docs/ffi-contract.md` §6.2).
///
/// 문구는 개발자용이다.
#[derive(Debug, Clone, PartialEq, Eq)]
pub enum OpenFailure {
    /// `dict_open_failed` — 파일 없음, 권한, SQLite 파일이 아님, `application_id`가 다름, 필요한 표가 없음
    Open(String),
    /// `dict_schema_mismatch` — 이 라이브러리가 모르는 스키마 버전
    SchemaMismatch(String),
}

/// 사전 DB 파일을 읽기 전용으로 연다(`wordchain_dict::SqliteDictionary::open`).
///
/// `SqliteDictionary`는 파일을 `immutable=1`로 연다. **열어 둔 동안 그 파일을 바꾸거나 지우면 안 된다.**
/// 사전 파일을 바꾸려면 먼저 `wc_engine_free`로 엔진을 닫는다(계약 §1.2, §9.3의 1).
pub(crate) fn open_dictionary(db_path: &Path) -> Result<BoxedLookup, OpenFailure> {
    match SqliteDictionary::open(db_path) {
        // `SqliteDictionary`가 `Send`가 아니게 되면 여기서 컴파일 오류가 난다.
        Ok(dict) => Ok(Box::new(dict)),
        Err(error) => Err(open_failure(error)),
    }
}

/// `wordchain-dict`의 열기 에러 → 이 크레이트의 실패 종류(§6.2).
fn open_failure(error: DictOpenError) -> OpenFailure {
    match error {
        DictOpenError::SchemaMismatch { found, supported } => OpenFailure::SchemaMismatch(format!(
            "dictionary schema version {found} is not supported (this library supports {supported})"
        )),
        DictOpenError::Open(message) => OpenFailure::Open(message),
        // `DictOpenError`는 `#[non_exhaustive]`다. 모르는 변형은 "열 수 없다"로 다룬다.
        other => OpenFailure::Open(other.to_string()),
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn dict_open_errors_map_to_the_two_failure_kinds() {
        assert_eq!(
            open_failure(DictOpenError::Open("x".into())),
            OpenFailure::Open("x".into())
        );
        let mismatch = open_failure(DictOpenError::SchemaMismatch {
            found: 9,
            supported: 2,
        });
        assert!(
            matches!(&mismatch, OpenFailure::SchemaMismatch(m) if m.contains('9') && m.contains('2')),
            "{mismatch:?}"
        );
    }

    #[test]
    fn a_missing_file_is_an_open_failure() {
        let result = open_dictionary(Path::new("/no/such/dir/words.sqlite"));
        assert!(matches!(result, Err(OpenFailure::Open(_))));
    }
}
