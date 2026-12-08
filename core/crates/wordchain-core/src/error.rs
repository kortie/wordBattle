//! 엔진 에러 (`docs/architecture.md` §4.3).

use thiserror::Error;

use crate::lookup::LookupError;

/// 설정의 어느 값이 왜 잘못됐는지.
#[derive(Debug, Clone, PartialEq, Eq, Error)]
pub enum ConfigError {
    /// `hits_to_win`이 1~9 밖이다.
    #[error("hits_to_win must be between 1 and 9 (got {0})")]
    HitsToWinOutOfRange(u8),
    /// `banned_categories`에 사전이 모르는 카테고리 id가 있다.
    #[error("unknown category id: {0}")]
    UnknownCategory(String),
}

/// [`GameState::apply`](crate::GameState::apply)의 에러. `Err`이면 상태는 호출 전과 같다.
///
/// FFI는 변형만 보고 오류 `code`를 정한다(`docs/ffi-contract.md` §6.2):
/// `InvalidConfig` → `invalid_config`, `NoStartWord` → `no_start_word`,
/// `Dictionary` → `dict_error`, `Internal` → `internal_error`.
///
/// ```
/// use wordchain_core::test_support::FakeDictionary;
/// use wordchain_core::{Command, ConfigError, EngineError, GameState, MatchConfig};
///
/// let dict = FakeDictionary::new().with_start_word("기차").with_noun("차표");
/// let mut config = MatchConfig::new(1);
/// config.hits_to_win = 0;
/// let err = GameState::new().apply(&dict, Command::StartMatch { config }).unwrap_err();
/// assert_eq!(err, EngineError::InvalidConfig(ConfigError::HitsToWinOutOfRange(0)));
/// ```
#[derive(Debug, Clone, PartialEq, Eq, Error)]
pub enum EngineError {
    /// 설정 값이 범위 밖이거나 모르는 카테고리 id가 있다.
    #[error("invalid config: {0}")]
    InvalidConfig(#[from] ConfigError),
    /// 이 설정으로는 시작 단어 후보가 없다 (ADR-0018).
    #[error("no start word is available with this config")]
    NoStartWord,
    /// 사전 조회 실패, 또는 사전에 안전 프리셋 카테고리가 없다.
    #[error("dictionary error: {0}")]
    Dictionary(#[from] LookupError),
    /// 있어서는 안 되는 상태(패닉 대신). 이 에러를 받은 쪽은 엔진을 더 쓰지 않는다.
    #[error("internal engine error")]
    Internal,
}
