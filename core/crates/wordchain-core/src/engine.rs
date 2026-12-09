//! 게임 상태 머신 (`docs/architecture.md` §6, §5.4, §5.5, §7).

use std::collections::{BTreeMap, BTreeSet};

use serde::{Deserialize, Serialize};
use wordchain_hangul::{
    first_syllable, last_syllable, next_chars, normalize, normalize_word, syllable_count,
    validate_hangul_syllables, DueumOptions,
};

use crate::command::Command;
use crate::config::{
    BattleMode, CategoryId, MatchConfig, PlayerId, RuleOptions, FIRST_MOVE_LOOKUP_PAGE,
    MAX_HITS_TO_WIN, MIN_HITS_TO_WIN, SAFETY_PRESET, START_WORD_MIN_CONTINUATIONS,
    TIMER_WARNING_MS, TURN_TIME_MS,
};
use crate::error::{ConfigError, EngineError};
use crate::event::{Event, HitCause, IgnoreReason, MatchEndReason, RejectReason};
use crate::lookup::{Difficulty, LookupError, WordFilter, WordInfo, WordLookup};
use crate::rng::MatchRng;

/// 단어의 최소 음절 수.
const MIN_SYLLABLES: usize = 2;

/// 지금 흐르고 있는 턴 타이머. 표시용이며, 시간 초과는 엔진이 `AttackHit`으로 알린다.
///
/// JSON 모양은 응답의 `timer`와 같다(`docs/ffi-contract.md` §3).
///
/// ```
/// use wordchain_core::test_support::FakeDictionary;
/// use wordchain_core::{Command, GameState, MatchConfig, TURN_TIME_MS};
///
/// let dict = FakeDictionary::new().with_start_word("기차").with_nouns(["차표", "표지"]);
/// let mut game = GameState::new();
/// assert_eq!(game.turn_timer(), None);
///
/// game.apply(&dict, Command::StartMatch { config: MatchConfig::new(1) }).unwrap();
/// game.apply(&dict, Command::Tick { elapsed_ms: 8_000 }).unwrap();
/// let timer = game.turn_timer().unwrap();
/// assert_eq!((timer.remaining_ms, timer.limit_ms), (22_000, TURN_TIME_MS));
/// ```
#[derive(Debug, Clone, Copy, PartialEq, Eq, Serialize, Deserialize)]
pub struct TurnTimer {
    /// 지금 턴을 가진 플레이어
    pub player: PlayerId,
    /// 그 턴의 남은 시간(ms)
    pub remaining_ms: u32,
    /// 턴 제한시간(ms). 항상 [`TURN_TIME_MS`]
    pub limit_ms: u32,
}

/// 규칙 엔진의 상태. `Idle`(대결 없음) → `InTurn`(대결 중) → `Ended`(끝남).
///
/// 사전은 소유하지 않고 [`GameState::apply`]의 인자로 받는다.
///
/// ```
/// use wordchain_core::test_support::FakeDictionary;
/// use wordchain_core::{Command, Event, GameState, HitCause, MatchConfig};
///
/// let dict = FakeDictionary::new()
///     .with_start_word("기차")
///     .with_start_word("녹차")
///     .with_nouns(["차표", "표지"]);
/// let mut game = GameState::new();
/// let events = game.apply(&dict, Command::StartMatch { config: MatchConfig::new(42) }).unwrap();
/// let Event::MatchStarted { first_player, .. } = events[0] else { unreachable!() };
///
/// // 선공이 30초 동안 잇지 못하면 상대의 공격 성공 → 새 라운드, 선공은 방금 타격을 입은 쪽
/// let events = game.apply(&dict, Command::Tick { elapsed_ms: 30_000 }).unwrap();
/// assert!(matches!(
///     events[0],
///     Event::AttackHit { defender, cause: HitCause::Timeout, .. } if defender == first_player
/// ));
/// assert!(matches!(
///     events[1],
///     Event::RoundReset { round: 2, first_player: next, .. } if next == first_player
/// ));
/// ```
#[derive(Debug, Clone, PartialEq, Eq, Default)]
pub struct GameState {
    phase: Phase,
}

#[derive(Debug, Clone, PartialEq, Eq, Default)]
enum Phase {
    /// 엔진을 만든 직후
    #[default]
    Idle,
    /// 대결 중
    InTurn(Box<MatchState>),
    /// 대결이 끝남
    Ended,
}

impl GameState {
    /// 대결이 없는 상태로 만든다.
    pub fn new() -> Self {
        GameState { phase: Phase::Idle }
    }

    /// 명령 하나를 적용하고 이벤트를 일어난 순서대로 돌려준다.
    ///
    /// `Err`이면 상태는 호출 전과 같다(원자성). 규칙상의 거절(`WordRejected`)과
    /// 무시(`CommandIgnored`)는 에러가 아니라 이벤트다.
    ///
    /// ```
    /// use wordchain_core::test_support::FakeDictionary;
    /// use wordchain_core::{Command, Event, GameState, MatchConfig, RejectReason};
    ///
    /// let dict = FakeDictionary::new().with_start_word("기차").with_nouns(["차표", "표지", "사과"]);
    /// let mut game = GameState::new();
    /// let events = game.apply(&dict, Command::StartMatch { config: MatchConfig::new(3) }).unwrap();
    /// let Event::MatchStarted { first_player: player, .. } = events[0] else { unreachable!() };
    ///
    /// // 첫 글자가 다른 단어는 거절되지만 턴은 넘어가지 않는다.
    /// let events = game.apply(&dict, Command::SubmitWord { player, word: "사과".into() }).unwrap();
    /// assert_eq!(
    ///     events,
    ///     vec![Event::WordRejected {
    ///         player,
    ///         reason: RejectReason::WrongStartChar,
    ///         word: Some("사과".into()),
    ///     }]
    /// );
    /// assert_eq!(game.turn_timer().unwrap().player, player);
    ///
    /// // 라운드의 첫 수는 한방단어일 수 없다(ADR-0025). `차비` 뒤로 이을 단어가 없다.
    /// let dict = dict.with_noun("차비");
    /// let events = game.apply(&dict, Command::SubmitWord { player, word: "차비".into() }).unwrap();
    /// assert!(matches!(
    ///     events[0],
    ///     Event::WordRejected { reason: RejectReason::DeadEndOnFirstMove, .. }
    /// ));
    /// ```
    pub fn apply(
        &mut self,
        dict: &dyn WordLookup,
        command: Command,
    ) -> Result<Vec<Event>, EngineError> {
        match command {
            Command::StartMatch { config } => {
                // 새 대결을 끝까지 만든 뒤에만 상태를 바꾼다(실패하면 이전 대결이 그대로 남는다).
                let (state, started) = MatchState::start(dict, &config)?;
                self.phase = Phase::InTurn(Box::new(state));
                Ok(vec![started])
            }
            Command::SubmitWord { player, word } => match &mut self.phase {
                Phase::InTurn(state) => state.submit(dict, player, &word),
                Phase::Idle | Phase::Ended => Ok(no_match(player)),
            },
            Command::GiveUpTurn { player } => {
                let outcome = match &mut self.phase {
                    Phase::InTurn(state) if state.current == player => {
                        state.fail_turn(dict, HitCause::GaveUp)?
                    }
                    Phase::InTurn(_) => return Ok(not_your_turn(player)),
                    Phase::Idle | Phase::Ended => return Ok(no_match(player)),
                };
                Ok(self.finish(outcome))
            }
            Command::Tick { elapsed_ms } => {
                let outcome = match &mut self.phase {
                    Phase::InTurn(state) => state.tick(dict, elapsed_ms)?,
                    Phase::Idle | Phase::Ended => return Ok(Vec::new()),
                };
                Ok(self.finish(outcome))
            }
            Command::Forfeit { player } => match &self.phase {
                Phase::InTurn(state) => {
                    let ended = Event::MatchEnded {
                        winner: Some(player.opponent()),
                        reason: MatchEndReason::Forfeit,
                        hits: state.hits,
                    };
                    self.phase = Phase::Ended;
                    Ok(vec![ended])
                }
                Phase::Idle | Phase::Ended => Ok(no_match(player)),
            },
        }
    }

    /// 지금 흐르고 있는 턴 타이머. 대결 중이 아니면 `None`.
    pub fn turn_timer(&self) -> Option<TurnTimer> {
        match &self.phase {
            Phase::InTurn(state) => Some(TurnTimer {
                player: state.current,
                remaining_ms: TURN_TIME_MS.saturating_sub(state.elapsed_ms),
                limit_ms: TURN_TIME_MS,
            }),
            Phase::Idle | Phase::Ended => None,
        }
    }

    /// 진행 중인 대결의 종목. 대결 중이 아니면 `None`. 엔진은 저장만 한다(P4).
    ///
    /// ```
    /// use wordchain_core::test_support::FakeDictionary;
    /// use wordchain_core::{BattleMode, Command, GameState, MatchConfig};
    ///
    /// let dict = FakeDictionary::new().with_start_word("기차").with_nouns(["차표", "표지"]);
    /// let mut game = GameState::new();
    /// assert_eq!(game.battle_mode(), None);
    /// game.apply(&dict, Command::StartMatch { config: MatchConfig::new(1) }).unwrap();
    /// assert_eq!(game.battle_mode(), Some(BattleMode::Tank));
    /// ```
    pub fn battle_mode(&self) -> Option<BattleMode> {
        match &self.phase {
            Phase::InTurn(state) => Some(state.battle_mode),
            Phase::Idle | Phase::Ended => None,
        }
    }

    /// 진행 중인 대결의 **읽기 전용 조회**. 대결 중이 아니면 `None`.
    ///
    /// AI 선수(`wordchain-ai`)가 단어를 고를 때 엔진과 **같은 판정 함수**를 쓰도록 내준다(ADR-0050 §1).
    /// 이 조회로는 상태를 바꿀 수 없다.
    ///
    /// ```
    /// use wordchain_core::test_support::FakeDictionary;
    /// use wordchain_core::{Command, GameState, MatchConfig};
    ///
    /// let dict = FakeDictionary::new().with_start_word("기차").with_nouns(["차표", "표지"]);
    /// let mut game = GameState::new();
    /// assert!(game.match_view().is_none());
    ///
    /// game.apply(&dict, Command::StartMatch { config: MatchConfig::new(1) }).unwrap();
    /// let view = game.match_view().unwrap();
    /// assert_eq!(view.next_chars(), &['차']);
    /// assert!(view.is_used("기차"));
    /// // `차표` 뒤에는 `표지` 하나를 이을 수 있고, `표지` 뒤에는 이을 단어가 없다(한방단어).
    /// assert_eq!(view.continuation_count("차표"), 1);
    /// assert!(view.is_dead_end("표지"));
    /// ```
    pub fn match_view(&self) -> Option<MatchView<'_>> {
        match &self.phase {
            Phase::InTurn(state) => Some(MatchView { state }),
            Phase::Idle | Phase::Ended => None,
        }
    }

    /// 턴 처리 결과를 반영한다: 대결이 끝났으면 `Ended`로 간다.
    fn finish(&mut self, outcome: Outcome) -> Vec<Event> {
        if outcome.ended {
            self.phase = Phase::Ended;
        }
        outcome.events
    }
}

/// 진행 중인 대결의 읽기 전용 조회 ([`GameState::match_view`]).
///
/// 단어 인자는 모두 **정규화된 표기**(`wordchain_hangul::normalize_word`의 결과)다.
/// 여기의 판정은 엔진이 `SubmitWord`·시작 단어 선택에 쓰는 것과 같은 함수다(`docs/architecture.md` §5.3~§5.5).
///
/// ```
/// use wordchain_core::test_support::{start_word_noun, FakeDictionary};
/// use wordchain_core::{Command, Difficulty, GameState, MatchConfig, WordLookup};
///
/// let dict = FakeDictionary::new()
///     .with_start_word("기차")
///     .with_start_word("차표")
///     .with_nouns(["표지", "지도", "차도", "도구", "구두"]);
/// let mut config = MatchConfig::new(1);
/// config.banned_words.push("표지".into());
/// let mut game = GameState::new();
/// game.apply(&dict, Command::StartMatch { config }).unwrap();
/// let view = game.match_view().unwrap();
///
/// // 금지어 `표지`는 허용 단어가 아니므로 `차표`는 한방단어다.
/// assert!(view.is_banned_word("표지"));
/// assert!(view.is_dead_end("차표"));
/// // 앱이 먼저 띄울 수 있는 단어(등급어·일반 명사·안전)인가 — 한방단어인지는 따로 본다.
/// let info = dict.lookup("차표").unwrap().unwrap();
/// assert!(view.is_app_shown_candidate("차표", &info, Difficulty::Beginner));
/// let info = dict.lookup("지도").unwrap().unwrap();
/// assert!(!view.is_app_shown_candidate("지도", &info, Difficulty::Advanced)); // 등급이 없다
/// ```
#[derive(Debug, Clone, Copy)]
pub struct MatchView<'a> {
    state: &'a MatchState,
}

impl<'a> MatchView<'a> {
    /// 지금 턴을 가진 플레이어.
    pub fn current_player(&self) -> PlayerId {
        self.state.current
    }

    /// 지금 단어를 내야 하는 자리(`docs/ffi-contract.md` §14.5의 이름).
    /// [`current_player`](Self::current_player)와 같다.
    pub fn turn_player(&self) -> PlayerId {
        self.state.current
    }

    /// 이번 대결의 규칙 옵션.
    pub fn rules(&self) -> &'a RuleOptions {
        &self.state.rules
    }

    /// 지금의 허용 첫 글자 목록(끝글자 → 정방향 → 역방향 순).
    pub fn next_chars(&self) -> &'a [char] {
        &self.state.next_chars
    }

    /// 이번 대결의 두음법칙 설정.
    pub fn dueum(&self) -> DueumOptions {
        self.state.dueum
    }

    /// 이번 대결의 허용 조건(대결 시작 때 고정).
    pub fn filter(&self) -> &'a WordFilter {
        &self.state.filter
    }

    /// 한방단어 허용 설정인가(`rules.allow_dead_end_words`).
    pub fn allows_dead_end_words(&self) -> bool {
        self.state.allow_dead_end_words
    }

    /// 금지어인가.
    pub fn is_banned_word(&self, word: &str) -> bool {
        self.state.banned_words.contains(word)
    }

    /// 이번 대결에서 이미 쓰인 단어인가(수락된 단어 + 모든 라운드의 시작 단어).
    pub fn is_used(&self, word: &str) -> bool {
        self.state.used.contains(word)
    }

    /// 이번 대결의 사용 단어 목록(표기 순).
    pub fn used_words(&self) -> impl Iterator<Item = &'a str> + 'a {
        self.state.used.iter().map(String::as_str)
    }

    /// 첫 글자가 `first`인 허용 단어 수(§5.4의 표: 금지어는 빼고, 이미 쓴 단어는 빼지 않는다).
    pub fn count_starting_with(&self, first: char) -> u32 {
        self.state.counts.get(&first).copied().unwrap_or(0)
    }

    /// 이 글자로 시작하는 허용 단어 수(`docs/ffi-contract.md` §14.5의 이름).
    /// [`count_starting_with`](Self::count_starting_with)와 같다.
    pub fn allowed_count_starting_with(&self, first: char) -> u32 {
        self.count_starting_with(first)
    }

    /// `word` 뒤에 **한방단어가 아닌 이을 단어**가 1개 이상 있는가 — 시작 단어 조건과 같은 기준이다
    /// (§5.5의 6, ADR-0025). 이미 쓴 단어는 빼지 않는다. 끝글자를 구할 수 없는 표기는 거짓이다.
    ///
    /// ```
    /// use wordchain_core::test_support::FakeDictionary;
    /// use wordchain_core::{Command, GameState, MatchConfig};
    ///
    /// let dict = FakeDictionary::new().with_start_word("기차").with_nouns(["차표", "표지"]);
    /// let mut game = GameState::new();
    /// game.apply(&dict, Command::StartMatch { config: MatchConfig::new(1) }).unwrap();
    /// let view = game.match_view().unwrap();
    /// // `기차` 뒤의 `차표`는 한방단어가 아니다(`표지`로 이을 수 있다).
    /// assert!(view.has_non_dead_end_continuation(&dict, "기차").unwrap());
    /// // `차표` 뒤의 이을 단어는 한방단어 `표지`뿐이다.
    /// assert!(!view.has_non_dead_end_continuation(&dict, "차표").unwrap());
    /// ```
    pub fn has_non_dead_end_continuation(
        &self,
        dict: &dyn WordLookup,
        word: &str,
    ) -> Result<bool, LookupError> {
        let Ok(last) = last_syllable(word) else {
            return Ok(false);
        };
        self.state
            .has_playable_first_move(dict, &next_chars(last, self.state.dueum))
    }

    /// `word` 뒤의 이을 단어 수(§5.4). 끝글자를 구할 수 없는 표기는 0이다.
    pub fn continuation_count(&self, word: &str) -> u32 {
        last_syllable(word).map_or(0, |last| {
            continuation_count(&self.state.counts, &next_chars(last, self.state.dueum))
        })
    }

    /// 한방단어인가: 이을 단어 수가 0 (§5.4).
    pub fn is_dead_end(&self, word: &str) -> bool {
        self.state.is_dead_end(word)
    }

    /// `word`가 "한방단어가 아닌 이을 단어"로 셀 수 있는 단어인가: 허용 단어이고 금지어가 아니고
    /// 한방단어가 아니다(§5.5의 6의 `v`). 이미 쓴 단어인지는 보지 않는다.
    pub fn is_playable_reply(&self, word: &str, info: &WordInfo) -> bool {
        self.state.is_playable_reply(word, info)
    }

    /// 앱이 **먼저 화면에 띄울 수 있는** 단어인가: 한국어기초사전에 실린 등급 `max` 이하의 일반어 일반 명사,
    /// 2음절 이상, 허용 단어, 허용 목록·원어 구분 규칙으로 풀린 단어가 아님, 금지어가 아님.
    ///
    /// 시작 단어 후보(§5.5의 2번, `max` = 중급)와 AI의 단어(ADR-0050 §5의 1~5번)가 같은 식을 쓴다.
    /// 이을 단어 수(한방단어)와 사용 여부는 따로 본다.
    pub fn is_app_shown_candidate(&self, word: &str, info: &WordInfo, max: Difficulty) -> bool {
        is_app_shown_candidate(word, info, &self.state.filter, max)
            && !self.state.banned_words.contains(word)
    }

    /// 지금까지의 타격 수(`hits[공격한 쪽]`).
    pub fn hits(&self) -> [u8; 2] {
        self.state.hits
    }

    /// 지금 라운드 번호(1부터).
    pub fn round(&self) -> u32 {
        self.state.round
    }

    /// 이번 라운드에서 수락된 단어가 아직 없는가(첫 수 — ADR-0025).
    pub fn is_first_move(&self) -> bool {
        self.state.first_move
    }

    /// 지금 차례의 제출이 이 라운드의 첫 수인가: 그 라운드에서 아직 수락된 단어가 없다
    /// (ADR-0025의 정의 그대로, `docs/ffi-contract.md` §14.5의 이름 — ADR-0063).
    /// 엔진이 `DeadEndOnFirstMove`를 판정할 때 보는 값과 같다. 거절·시간 흐름으로는 바뀌지 않는다.
    ///
    /// ```
    /// use wordchain_core::test_support::FakeDictionary;
    /// use wordchain_core::{Command, GameState, MatchConfig};
    ///
    /// let dict = FakeDictionary::new().with_start_word("기차").with_nouns(["차표", "표지"]);
    /// let mut game = GameState::new();
    /// game.apply(&dict, Command::StartMatch { config: MatchConfig::new(1) }).unwrap();
    /// assert!(game.match_view().unwrap().is_first_move_of_round());
    ///
    /// let player = game.turn_timer().unwrap().player;
    /// game.apply(&dict, Command::SubmitWord { player, word: "차표".into() }).unwrap();
    /// // `차표`가 수락됐으므로 다음 차례(`표지`를 낼 차례)는 첫 수가 아니다.
    /// assert!(!game.match_view().unwrap().is_first_move_of_round());
    /// ```
    pub fn is_first_move_of_round(&self) -> bool {
        self.state.first_move
    }
}

fn no_match(player: PlayerId) -> Vec<Event> {
    vec![Event::CommandIgnored {
        player,
        reason: IgnoreReason::NoMatchInProgress,
    }]
}

fn not_your_turn(player: PlayerId) -> Vec<Event> {
    vec![Event::CommandIgnored {
        player,
        reason: IgnoreReason::NotYourTurn,
    }]
}

/// 대결 중 명령 하나의 결과.
struct Outcome {
    events: Vec<Event>,
    /// 이 명령으로 대결이 끝났는가
    ended: bool,
}

impl Outcome {
    fn ongoing(events: Vec<Event>) -> Self {
        Outcome {
            events,
            ended: false,
        }
    }
}

/// 시작 단어 후보. 끝글자와 허용 첫 글자 목록을 대결 시작 때 미리 계산해 둔다.
#[derive(Debug, Clone, PartialEq, Eq)]
struct StartCandidate {
    word: String,
    /// 끝글자. "낼 수 있는 첫 수가 있는가"는 끝글자와 대결 설정에만 달려 있다 (§5.5의 6)
    last: char,
    next_chars: Vec<char>,
}

/// 시작 단어를 고른 결과. 사전 조회를 모두 끝낸 뒤에 [`MatchState::commit_start_pick`]으로
/// 한꺼번에 상태에 반영한다(원자성 — 조회가 실패하면 난수기의 위치도 그대로다).
struct StartPick {
    /// 고른 시작 단어. 후보가 하나도 남지 않았으면 `None`
    chosen: Option<StartCandidate>,
    /// 뽑기를 마친 뒤의 난수기
    rng: MatchRng,
    /// 이번에 새로 확인한 끝글자까지 담은 기억
    first_move_exists: BTreeMap<char, bool>,
}

/// 진행 중인 대결 하나의 상태 (§6.1의 `InTurn`).
#[derive(Debug, Clone, PartialEq, Eq)]
struct MatchState {
    battle_mode: BattleMode,
    hits_to_win: u8,
    /// 설정에서 받은 규칙 옵션 그대로(조회용)
    rules: RuleOptions,
    dueum: DueumOptions,
    allow_dead_end_words: bool,
    /// 대결 시작 때 고정된 허용 조건
    filter: WordFilter,
    /// 첫 글자 → 허용 단어 수 (금지어를 뺀 값, 이미 쓴 단어는 빼지 않는다 — §5.4)
    counts: BTreeMap<char, u32>,
    /// 정규화된 금지어
    banned_words: BTreeSet<String>,
    /// 이을 단어 수가 기준값 이상인 시작 단어 후보(표기 순)
    pool: Vec<StartCandidate>,
    /// 이을 단어 수가 1 이상인 시작 단어 후보(표기 순, `pool`을 포함한다)
    fallback: Vec<StartCandidate>,
    rng: MatchRng,
    /// 사용 단어 목록: 수락된 단어 + 모든 라운드의 시작 단어 (R4)
    used: BTreeSet<String>,
    hits: [u8; 2],
    round: u32,
    current: PlayerId,
    /// 이번 턴의 누적 시간. 항상 `TURN_TIME_MS` 미만
    elapsed_ms: u32,
    /// 이번 턴에 `TimerWarning`을 냈는가
    warned: bool,
    /// 현재 허용 첫 글자 목록
    next_chars: Vec<char>,
    /// 첫 수인가: 이번 라운드에서 수락된 단어가 아직 없다 (ADR-0025).
    /// 대결 시작·라운드 리셋에서 참, 단어 수락에서만 거짓이 된다
    first_move: bool,
    /// 끝글자 → 그 글자로 끝나는 시작 단어 뒤에 한방단어가 아닌 이을 단어가 있는가 (§5.5의 6).
    /// 뽑힌 끝글자만 확인해 대결 동안 기억한다. 거짓인 끝글자의 후보는 더 뽑히지 않는다
    first_move_exists: BTreeMap<char, bool>,
}

impl MatchState {
    /// `StartMatch`: 설정 검증 → 필터 → 첫 글자 표 → 시작 단어 후보 → 선공·시작 단어 (§5.4, §5.5, §7.2).
    fn start(
        dict: &dyn WordLookup,
        config: &MatchConfig,
    ) -> Result<(MatchState, Event), EngineError> {
        if !(MIN_HITS_TO_WIN..=MAX_HITS_TO_WIN).contains(&config.hits_to_win) {
            return Err(ConfigError::HitsToWinOutOfRange(config.hits_to_win).into());
        }

        // 1. 금지 카테고리 = 기본 안전 프리셋 ∪ 설정에서 추가한 카테고리
        let preset_ids: Vec<CategoryId> = SAFETY_PRESET
            .iter()
            .map(|id| CategoryId::new(*id))
            .collect();
        // 사전이 프리셋 id를 모르면 사전과 라이브러리가 맞지 않는 것이다 → Dictionary (안전 필터 없이 시작하지 않는다)
        let preset = dict.resolve_categories(&preset_ids)?;
        let extra =
            dict.resolve_categories(&config.banned_categories)
                .map_err(|error| match error {
                    LookupError::UnknownCategory(id) => {
                        EngineError::InvalidConfig(ConfigError::UnknownCategory(id))
                    }
                    other => EngineError::Dictionary(other),
                })?;
        let filter = WordFilter::new(&config.rules, preset.union(extra));

        // 2. 첫 글자 → 허용 단어 수
        let mut counts: BTreeMap<char, u32> = BTreeMap::new();
        for (first, count) in dict.count_allowed_by_first_char(&filter)? {
            let entry = counts.entry(first).or_insert(0);
            *entry = entry.saturating_add(count);
        }

        // 3. 금지어: 정규화하고, 완성형 한글이 아니거나 빈 항목은 버리고, 중복을 없앤다.
        //    허용 단어인 금지어는 첫 글자 표에서 뺀다(금지어는 허용 단어가 아니다).
        let banned_words: BTreeSet<String> = config
            .banned_words
            .iter()
            .map(|word| normalize(word))
            .filter(|word| !word.is_empty() && validate_hangul_syllables(word).is_ok())
            .collect();
        for word in &banned_words {
            let Some(info) = dict.lookup(word)? else {
                continue;
            };
            if !filter.allows(&info) {
                continue;
            }
            if let Ok(first) = first_syllable(word) {
                if let Some(count) = counts.get_mut(&first) {
                    *count = count.saturating_sub(1);
                }
            }
        }

        // 4. 시작 단어 후보
        let dueum = config.rules.dueum();
        let mut graded = dict.graded_words(Difficulty::Intermediate)?;
        // 사전이 표기 순으로 준다는 계약(§5.1)에 기대지 않고 한 번 더 정렬한다(결정론).
        graded.sort_by(|a, b| a.0.cmp(&b.0));
        graded.dedup_by(|a, b| a.0 == b.0);
        let mut pool = Vec::new();
        let mut fallback = Vec::new();
        for (word, info) in graded {
            if !is_app_shown_candidate(&word, &info, &filter, Difficulty::Intermediate)
                || banned_words.contains(&word)
            {
                continue;
            }
            let Ok(last) = last_syllable(&word) else {
                continue;
            };
            let next = next_chars(last, dueum);
            let continuations = continuation_count(&counts, &next);
            if continuations == 0 {
                continue; // 한방단어는 한방단어 허용 설정과 무관하게 제외 (ADR-0018)
            }
            let candidate = StartCandidate {
                word,
                last,
                next_chars: next,
            };
            if continuations >= START_WORD_MIN_CONTINUATIONS {
                pool.push(candidate.clone());
            }
            fallback.push(candidate);
        }

        // 5. 난수: 선공 → 첫 시작 단어 (§7.2의 뽑는 순서)
        let mut rng = MatchRng::from_seed(config.seed);
        let first_player = match rng.below(2) {
            Some(0) => PlayerId::P0,
            Some(_) => PlayerId::P1,
            None => return Err(EngineError::Internal),
        };

        let mut state = MatchState {
            battle_mode: config.battle_mode,
            hits_to_win: config.hits_to_win,
            rules: config.rules,
            dueum,
            allow_dead_end_words: config.rules.allow_dead_end_words,
            filter,
            counts,
            banned_words,
            pool,
            fallback,
            rng,
            used: BTreeSet::new(),
            hits: [0, 0],
            round: 1,
            current: first_player,
            elapsed_ms: 0,
            warned: false,
            next_chars: Vec::new(),
            first_move: true,
            first_move_exists: BTreeMap::new(),
        };
        let pick = state.pick_start_word(dict)?;
        let start = state
            .commit_start_pick(pick)
            .ok_or(EngineError::NoStartWord)?;
        state.begin_round(&start, first_player);

        let started = Event::MatchStarted {
            first_player,
            start_word: start.word,
            next_chars: start.next_chars,
            hits_to_win: config.hits_to_win,
        };
        Ok((state, started))
    }

    /// 시작 단어를 고른다 (§5.5의 4·6, §7.2). **상태를 바꾸지 않는다.**
    ///
    /// 사용 단어 목록에 없는 후보 가운데, 기준 이상인 후보가 남아 있으면 거기서, 없으면
    /// "이을 단어 1개 이상"인 후보에서 뽑는다. 뽑은 단어 뒤에 한방단어가 아닌 이을 단어가 없으면
    /// 같은 끝글자의 후보를 모두 빼고 다시 뽑는다(뽑을 때마다 난수를 한 번 쓴다).
    /// 후보가 하나도 남지 않으면 난수를 쓰지 않고 `chosen: None`.
    fn pick_start_word(&self, dict: &dyn WordLookup) -> Result<StartPick, EngineError> {
        let mut rng = self.rng.clone();
        let mut first_move_exists = self.first_move_exists.clone();
        loop {
            let mut eligible = self.eligible_candidates(&self.pool, &first_move_exists);
            if eligible.is_empty() {
                eligible = self.eligible_candidates(&self.fallback, &first_move_exists);
            }
            let Some(index) = rng.below(eligible.len()) else {
                return Ok(StartPick {
                    chosen: None,
                    rng,
                    first_move_exists,
                });
            };
            let candidate = *eligible.get(index).ok_or(EngineError::Internal)?;
            let exists = match first_move_exists.get(&candidate.last) {
                Some(known) => *known,
                None => {
                    let found = self.has_playable_first_move(dict, &candidate.next_chars)?;
                    first_move_exists.insert(candidate.last, found);
                    found
                }
            };
            if exists {
                return Ok(StartPick {
                    chosen: Some(candidate.clone()),
                    rng,
                    first_move_exists,
                });
            }
            // 거짓으로 기억된 끝글자의 후보는 다음 바퀴에서 빠진다 → 바퀴마다 후보가 줄어 반드시 끝난다.
        }
    }

    /// `list`(표기 순)에서 지금 뽑을 수 있는 후보: 사용 단어 목록에 없고,
    /// 끝글자가 "낼 수 있는 첫 수가 없다"로 기억되지 않은 것.
    fn eligible_candidates<'a>(
        &self,
        list: &'a [StartCandidate],
        first_move_exists: &BTreeMap<char, bool>,
    ) -> Vec<&'a StartCandidate> {
        list.iter()
            .filter(|candidate| {
                !self.used.contains(&candidate.word)
                    && first_move_exists.get(&candidate.last) != Some(&false)
            })
            .collect()
    }

    /// 허용 첫 글자가 `next`인 시작 단어 뒤에 **한방단어가 아닌 이을 단어**가 있는가 (§5.5의 6).
    ///
    /// 글자를 목록 순서대로, 쪽 단위로 읽다가 허용 단어이고 금지어가 아니고 이을 단어 수가
    /// 1 이상인 것을 처음 찾으면 멈춘다. 이미 쓴 단어는 빼지 않는다.
    fn has_playable_first_move(
        &self,
        dict: &dyn WordLookup,
        next: &[char],
    ) -> Result<bool, LookupError> {
        for &first in next {
            let mut offset = 0u32;
            loop {
                let page = dict.words_starting_with(first, offset, FIRST_MOVE_LOOKUP_PAGE)?;
                if page.is_empty() {
                    break;
                }
                let found = page
                    .iter()
                    .any(|(word, info)| self.is_playable_reply(word, info));
                if found {
                    return Ok(true);
                }
                // u32 범위를 넘는 목록은 없다. 넘치면 그 글자는 다 본 것으로 한다.
                let Some(next_offset) = offset.checked_add(FIRST_MOVE_LOOKUP_PAGE) else {
                    break;
                };
                offset = next_offset;
            }
        }
        Ok(false)
    }

    /// "한방단어가 아닌 이을 단어"로 셀 수 있는가: 허용 단어, 금지어 아님, 한방단어 아님 (§5.5의 6).
    fn is_playable_reply(&self, word: &str, info: &WordInfo) -> bool {
        self.filter.allows(info) && !self.banned_words.contains(word) && !self.is_dead_end(word)
    }

    /// 한방단어인가: 이을 단어 수가 0 (§5.4). 끝글자를 구할 수 없는 표기는 한방단어로 친다.
    fn is_dead_end(&self, word: &str) -> bool {
        last_syllable(word).map_or(true, |last| {
            continuation_count(&self.counts, &next_chars(last, self.dueum)) == 0
        })
    }

    /// 시작 단어 뽑기의 결과(난수기의 위치, 끝글자별 기억)를 상태에 반영하고 고른 단어를 돌려준다.
    fn commit_start_pick(&mut self, pick: StartPick) -> Option<StartCandidate> {
        self.rng = pick.rng;
        self.first_move_exists = pick.first_move_exists;
        pick.chosen
    }

    /// 새 라운드의 첫 턴을 연다: 시작 단어를 사용 단어 목록에 넣고 타이머를 0으로, 첫 수 상태로.
    fn begin_round(&mut self, start: &StartCandidate, first_player: PlayerId) {
        self.used.insert(start.word.clone());
        self.next_chars = start.next_chars.clone();
        self.first_move = true;
        self.begin_turn(first_player);
    }

    fn begin_turn(&mut self, player: PlayerId) {
        self.current = player;
        self.elapsed_ms = 0;
        self.warned = false;
    }

    /// `SubmitWord`: 판정 순서대로 먼저 걸린 사유 하나만 낸다 (§6.3).
    ///
    /// 상태는 수락될 때만, 사전 조회를 모두 끝낸 뒤에 바뀐다.
    fn submit(
        &mut self,
        dict: &dyn WordLookup,
        player: PlayerId,
        input: &str,
    ) -> Result<Vec<Event>, EngineError> {
        if player != self.current {
            return Ok(not_your_turn(player));
        }
        let reject = |reason: RejectReason, word: Option<String>| {
            Ok(vec![Event::WordRejected {
                player,
                reason,
                word,
            }])
        };

        // 1. InvalidInput — 장래에 추가될 hangul 에러도 받아들이지 않는 쪽으로 처리한다.
        let Ok(word) = normalize_word(input) else {
            return reject(RejectReason::InvalidInput, None);
        };
        // 2. TooShort (빈 입력 포함)
        let syllables = syllable_count(&word).map_err(|_| EngineError::Internal)?;
        if syllables < MIN_SYLLABLES {
            return reject(RejectReason::TooShort, None);
        }
        // 3. WrongStartChar — 단어를 실을지 정하려고 사전을 한 번 조회한다(ADR-0020).
        //    명사 뜻이 있는데 이번 대결에서 낼 수 없는 종류(끈 종류, 지명이 아닌 고유명사)면
        //    싣지 않는다(ADR-0024). 명사가 아닌 보통 말은 싣는다.
        let first = first_syllable(&word).map_err(|_| EngineError::Internal)?;
        if !self.next_chars.contains(&first) {
            let showable = !self.banned_words.contains(&word)
                && dict.lookup(&word)?.is_some_and(|info| {
                    let excluded_kind = info.has_noun() && !self.filter.kind_allowed(&info);
                    !self.filter.category_banned(&info) && !excluded_kind
                });
            return reject(RejectReason::WrongStartChar, showable.then_some(word));
        }
        // 4. AlreadyUsed — 사용 단어는 수락됐거나 시작 단어였으므로 보여 줘도 된다.
        if self.used.contains(&word) {
            return reject(RejectReason::AlreadyUsed, Some(word));
        }
        // 5. BannedWord
        if self.banned_words.contains(&word) {
            return reject(RejectReason::BannedWord, None);
        }
        // 6. NotInDictionary
        let Some(info) = dict.lookup(&word)? else {
            return reject(RejectReason::NotInDictionary, None);
        };
        // 7. NotNoun
        if !info.has_noun() {
            let showable = !self.filter.category_banned(&info);
            return reject(RejectReason::NotNoun, showable.then_some(word));
        }
        // 8. ExcludedWordKind
        if !self.filter.kind_allowed(&info) {
            return reject(RejectReason::ExcludedWordKind, None);
        }
        // 9. BannedCategory
        if self.filter.category_banned(&info) {
            return reject(RejectReason::BannedCategory, None);
        }
        // 10. DeadEndWord — 한방단어 금지 설정이면 첫 수든 아니든 이 사유다.
        // 11. DeadEndOnFirstMove — 허용 설정이어도 라운드의 첫 수로는 낼 수 없다 (ADR-0025).
        //     둘은 같은 값(이을 단어 수 0)을 보고 설정에 따라 갈린다. 사전을 더 조회하지 않는다.
        let last = last_syllable(&word).map_err(|_| EngineError::Internal)?;
        let next = next_chars(last, self.dueum);
        // `is_dead_end`와 같은 값이다(이을 단어 수 0). 수락 이벤트의 표시에도 쓴다(ADR-0063).
        let dead_end = continuation_count(&self.counts, &next) == 0;
        if dead_end {
            if !self.allow_dead_end_words {
                return reject(RejectReason::DeadEndWord, Some(word));
            }
            if self.first_move {
                return reject(RejectReason::DeadEndOnFirstMove, Some(word));
            }
        }

        // 수락
        self.used.insert(word.clone());
        self.next_chars = next.clone();
        self.first_move = false;
        let next_player = player.opponent();
        self.begin_turn(next_player);
        Ok(vec![Event::WordAccepted {
            player,
            word,
            next_chars: next,
            next_player,
            dead_end,
        }])
    }

    /// `Tick`: 누적 시간을 늘리고, 경고 또는 시간 초과를 처리한다 (§6.4).
    fn tick(&mut self, dict: &dyn WordLookup, elapsed_ms: u32) -> Result<Outcome, EngineError> {
        let elapsed = self.elapsed_ms.saturating_add(elapsed_ms);
        if elapsed >= TURN_TIME_MS {
            // 넘친 시간은 버린다. 한 번의 Tick은 턴 실패를 한 번만 일으킨다.
            return self.fail_turn(dict, HitCause::Timeout);
        }
        self.elapsed_ms = elapsed;
        let remaining_ms = TURN_TIME_MS - elapsed;
        if !self.warned && remaining_ms <= TIMER_WARNING_MS {
            self.warned = true;
            return Ok(Outcome::ongoing(vec![Event::TimerWarning {
                player: self.current,
                remaining_ms,
            }]));
        }
        Ok(Outcome::ongoing(Vec::new()))
    }

    /// 턴 실패(시간 초과 또는 '모르겠어요'): 타격 → 승리 또는 라운드 리셋 (§6.5).
    ///
    /// 새 시작 단어를 고르는 데 사전을 조회한다(§5.5의 6). 조회를 모두 끝낸 뒤에 상태를 바꾸므로
    /// `Err`이면 상태는 그대로다(점수·난수기 포함).
    fn fail_turn(
        &mut self,
        dict: &dyn WordLookup,
        cause: HitCause,
    ) -> Result<Outcome, EngineError> {
        let defender = self.current;
        let attacker = defender.opponent();
        let mut hits = self.hits;
        let attacker_hits = hits
            .get_mut(attacker.index())
            .ok_or(EngineError::Internal)?;
        *attacker_hits = attacker_hits.saturating_add(1);
        let reached = *attacker_hits >= self.hits_to_win;
        // 목표에 도달했으면 시작 단어를 고르지 않는다(난수도 쓰지 않는다).
        let pick = if reached {
            None
        } else {
            Some(self.pick_start_word(dict)?)
        };

        // 여기부터는 실패하지 않는다.
        self.hits = hits;
        let mut events = vec![Event::AttackHit {
            attacker,
            defender,
            hits,
            cause,
        }];
        let Some(pick) = pick else {
            events.push(Event::MatchEnded {
                winner: Some(attacker),
                reason: MatchEndReason::HitsReached,
                hits,
            });
            return Ok(Outcome {
                events,
                ended: true,
            });
        };
        match self.commit_start_pick(pick) {
            Some(start) => {
                self.round = self.round.saturating_add(1);
                // 선공은 방금 타격을 입은 쪽 (ADR-0008)
                self.begin_round(&start, defender);
                events.push(Event::RoundReset {
                    round: self.round,
                    first_player: defender,
                    start_word: start.word,
                    next_chars: start.next_chars,
                });
                Ok(Outcome::ongoing(events))
            }
            None => {
                events.push(Event::MatchEnded {
                    winner: None,
                    reason: MatchEndReason::NoStartWord,
                    hits,
                });
                Ok(Outcome {
                    events,
                    ended: true,
                })
            }
        }
    }
}

/// 이을 단어 수 = 허용 첫 글자 각각으로 시작하는 허용 단어 수의 합 (§5.4).
fn continuation_count(counts: &BTreeMap<char, u32>, next: &[char]) -> u32 {
    next.iter()
        .map(|c| counts.get(c).copied().unwrap_or(0))
        .fold(0u32, u32::saturating_add)
}

/// 앱이 먼저 띄우는 단어(시작 단어, AI의 단어)의 조건 가운데 단어 자체에 대한 것
/// (§5.5의 2번, ADR-0050 §5). 금지어·이을 단어 수는 따로 본다. 시작 단어는 `max` = 중급이다.
fn is_app_shown_candidate(
    word: &str,
    info: &WordInfo,
    filter: &WordFilter,
    max: Difficulty,
) -> bool {
    let graded = info.difficulty.is_some_and(|difficulty| difficulty <= max);
    // 사전이 잘못된 표기를 주더라도 앱이 띄우는 단어는 낼 수 있는 단어와 같은 형식이어야 한다.
    let well_formed = syllable_count(word).is_ok_and(|count| count >= MIN_SYLLABLES);
    graded
        && well_formed
        && info.sources.krdict
        && info.nouns.common
        && info.usage.general
        && filter.allows(info)
        && info.safe_without_allowlist
}
