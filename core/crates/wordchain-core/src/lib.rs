//! 끝말잇기 배틀의 규칙 엔진.
//!
//! - 모든 판정·점수·승패는 이 크레이트가 정한다(`docs/architecture.md` P1).
//! - 시계·OS 난수·파일을 쓰지 않는다. 시간은 [`Command::Tick`], 난수는 [`MatchConfig::seed`]로만 들어온다(P2).
//! - `Command → GameState::apply() → Vec<Event>` 모델이다. 같은 사전·설정·seed·명령 순서면 같은 이벤트가 나온다(P3).
//! - 사전은 [`WordLookup`] trait으로만 본다. 실제 구현은 `wordchain-dict`(SQLite), 테스트는 메모리 가짜 사전이다.
//! - 한글 연산은 모두 `wordchain-hangul`에 맡긴다(P8).
//!
//! 규칙의 명세는 `docs/game-rules.md`, 타입과 상태 머신은 `docs/architecture.md` §4~§7,
//! 직렬화 모양은 `docs/ffi-contract.md` §2·§4·§5가 기준이다.
//!
//! ```
//! use wordchain_core::test_support::FakeDictionary;
//! use wordchain_core::{Command, Event, GameState, MatchConfig, PlayerId};
//!
//! // 시작 단어 후보 `기차`(초급)와 이을 단어 `차표`(→ `표지`)가 있는 작은 사전.
//! // 라운드의 첫 수는 한방단어일 수 없으므로 `차표` 뒤에 이을 단어도 있어야 한다(ADR-0025).
//! let dict = FakeDictionary::new().with_start_word("기차").with_nouns(["차표", "표지"]);
//! let mut game = GameState::new();
//!
//! let events = game
//!     .apply(&dict, Command::StartMatch { config: MatchConfig::new(42) })
//!     .unwrap();
//! let Event::MatchStarted { first_player, start_word, next_chars, .. } = &events[0] else {
//!     unreachable!()
//! };
//! assert_eq!(start_word, "기차");
//! assert_eq!(next_chars, &vec!['차']);
//!
//! // 선공이 `차표`를 내면 수락되고 턴이 상대에게 넘어간다.
//! let events = game
//!     .apply(&dict, Command::SubmitWord { player: *first_player, word: " 차 표 ".into() })
//!     .unwrap();
//! assert_eq!(
//!     events,
//!     vec![Event::WordAccepted {
//!         player: *first_player,
//!         word: "차표".into(),
//!         next_chars: vec!['표'],
//!         next_player: first_player.opponent(),
//!         dead_end: false, // `표지`로 이을 수 있다
//!     }]
//! );
//! assert_eq!(game.turn_timer().unwrap().player, first_player.opponent());
//! ```

#![forbid(unsafe_code)]

mod command;
mod config;
mod engine;
mod error;
mod event;
mod lookup;
mod rng;

#[cfg(any(test, feature = "test-support"))]
pub mod test_support;

#[cfg(test)]
mod tests;

pub use command::Command;
pub use config::{
    BattleMode, CategoryId, InvalidPlayerId, MatchConfig, PlayerId, RuleOptions,
    DEFAULT_HITS_TO_WIN, FIRST_MOVE_LOOKUP_PAGE, MAX_HITS_TO_WIN, MIN_HITS_TO_WIN, SAFETY_PRESET,
    START_WORD_MIN_CONTINUATIONS, TIMER_WARNING_MS, TURN_TIME_MS,
};
pub use engine::{GameState, MatchView, TurnTimer};
pub use error::{ConfigError, EngineError};
pub use event::{Event, HitCause, IgnoreReason, MatchEndReason, RejectReason};
pub use lookup::{
    CategorySet, Difficulty, LookupError, NounKinds, Sources, UsageKinds, WordFilter, WordInfo,
    WordLookup,
};
