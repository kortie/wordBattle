//! 끝말잇기 배틀의 AI 상대 (ADR-0050, ADR-0051, `docs/ffi-contract.md` §14).
//!
//! - AI는 규칙 엔진 **밖**에 있는 "코드로 된 선수"다. 엔진의 읽기 전용 조회
//!   ([`wordchain_core::MatchView`])와 사전([`wordchain_core::WordLookup`])을 보고
//!   사람과 같은 명령(`SubmitWord`·`GiveUpTurn`)을 만든다. AI의 단어는 사람의 단어와 같은 판정을 거친다.
//! - 시계·파일·OS 난수를 쓰지 않는다. 시간은 `Tick`, 난수는 대결 seed와 자리 번호에서 만든
//!   **AI 전용 흐름**뿐이다(엔진의 난수 — 첫 선공·시작 단어 — 에 영향을 주지 않는다).
//! - 세기를 정하는 값은 [`AiParamTable::DEFAULT`] 한 곳에만 있다. 확률은 천분율 정수다(부동소수 없음).
//!
//! | 요소 | 역할 |
//! |---|---|
//! | [`AiLevel`] | 쉬움 / 보통 / 어려움 / 전문가(둘째 수부터 한방단어도 낸다 — ADR-0063) |
//! | [`AiParams`], [`AiParamTable`] | 난이도별 조절값 표 |
//! | [`AiPlayer`] | 한 자리의 AI. 차례가 오면 "얼마 뒤에 무엇을 할지"([`AiPlan`])를 정한다 |
//! | [`MatchDriver`] | `GameState` + 자리별 AI. `tick`으로 흐른 시간이 생각하는 시간에 닿으면 AI의 수를 둔다 |
//! | [`simulate`] | AI끼리의 대결을 돌려 승수를 센다(`wordchain-cli simulate`) |
//!
//! ```
//! use wordchain_ai::{AiLevel, AiSeat, DriverCommand, DriverMatchConfig, MatchDriver};
//! use wordchain_core::test_support::{start_word_noun, FakeDictionary};
//! use wordchain_core::{Difficulty, Event, MatchConfig, PlayerId};
//!
//! // 시작 단어는 `기차`(초급)뿐이다. `차표`는 등급이 없어 사람만 낼 수 있고,
//! // 그 뒤에 AI(어려움)가 낼 수 있는 등급어는 `표지`(고급)뿐이다. `지도` → `도구` → `구도` → `도구`…
//! let mut advanced = start_word_noun();
//! advanced.difficulty = Some(Difficulty::Advanced);
//! let dict = FakeDictionary::new()
//!     .with_start_word("기차")
//!     .with_word("표지", advanced)
//!     .with_nouns(["차표", "지도", "도구", "구도"]);
//! let mut base = MatchConfig::new(7);
//! base.rules.allow_dead_end_words = true; // 앱은 늘 한방단어 허용(ADR-0057) — 어려움 이하의 AI는 그래도 한방단어를 내지 않는다
//!
//! // 자리 1에 AI를 앉힌다. 선공은 seed로 정해지므로, 사람(자리 0)이 선공인 seed를 찾아 시작한다.
//! let human = PlayerId::P0;
//! let ai = AiSeat { player: PlayerId::P1, level: AiLevel::Hard };
//! let mut driver = MatchDriver::new();
//! for seed in 0.. {
//!     base.seed = seed;
//!     let config = DriverMatchConfig::new(base.clone(), [ai]);
//!     let started = driver.apply(&dict, DriverCommand::StartMatch { config }).unwrap();
//!     if matches!(started[0], Event::MatchStarted { first_player, .. } if first_player == human) {
//!         break;
//!     }
//! }
//!
//! // 사람이 `차표`를 내면 차례가 AI에게 넘어간다. 클라이언트는 `tick`만 보낸다.
//! driver
//!     .apply(&dict, DriverCommand::SubmitWord { player: human, word: "차표".into() })
//!     .unwrap();
//! let mut events = Vec::new();
//! while events.is_empty() {
//!     events = driver.apply(&dict, DriverCommand::Tick { elapsed_ms: 250 }).unwrap();
//! }
//! // 생각하는 시간(15초 미만)에 닿는 `tick`에서 AI의 수가 나온다: `표지`를 내거나 포기한다.
//! assert!(matches!(
//!     &events[0],
//!     Event::WordAccepted { player, word, .. } if *player == ai.player && word == "표지"
//! ) || matches!(&events[0], Event::AttackHit { defender, .. } if *defender == ai.player));
//! ```

#![forbid(unsafe_code)]

mod driver;
mod params;
mod player;
mod rng;
pub mod simulate;

#[cfg(test)]
mod tests;

pub use driver::{DriverCommand, DriverError, DriverMatchConfig, DriverStats, MatchDriver};
pub use params::{AiLevel, AiParamTable, AiParams, PickPolicy, MAX_THINK_MS};
pub use player::{AiAction, AiPlan, AiPlayer, AiSeat, GiveUpCause};
