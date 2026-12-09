//! 대결 운전기 (ADR-0050 §1·§3, `docs/ffi-contract.md` §14.3~§14.5).
//!
//! `GameState`와 자리별 AI를 든다. 바깥에서 보면 `GameState::apply`와 모양이 같고,
//! AI의 수는 `tick`의 응답에 기존 이벤트로 실린다.

use serde::{Deserialize, Serialize};
use thiserror::Error;
use wordchain_core::{
    Command, EngineError, Event, GameState, IgnoreReason, LookupError, MatchConfig, PlayerId,
    WordLookup, TURN_TIME_MS,
};

use crate::params::AiParamTable;
use crate::player::{AiAction, AiPlan, AiPlayer, AiSeat, GiveUpCause};

/// `start_match`의 `config`를 읽는 형: core의 [`MatchConfig`]에 `ai_players`를 얹는다
/// (`docs/ffi-contract.md` §14.2). `ai_players`는 생략할 수 있다(없으면 두 자리 모두 바깥 명령으로 둔다).
///
/// ```
/// use wordchain_ai::{AiLevel, AiSeat, DriverMatchConfig};
/// use wordchain_core::PlayerId;
///
/// let json = r#"{
///   "battle_mode": "tank", "hits_to_win": 3, "banned_words": [], "banned_categories": [],
///   "rules": {
///     "dueum_forward": true, "dueum_reverse": false, "allow_dead_end_words": false,
///     "allow_dialect": true, "allow_north_korean": true, "allow_archaic": true,
///     "allow_opendict_only": true
///   },
///   "seed": 42,
///   "ai_players": [ { "player": 1, "level": "easy" } ]
/// }"#;
/// let config: DriverMatchConfig = serde_json::from_str(json).unwrap();
/// assert_eq!(config.base.seed, 42);
/// assert_eq!(config.ai_players, vec![AiSeat { player: PlayerId::P1, level: AiLevel::Easy }]);
/// ```
#[derive(Clone, PartialEq, Eq, Debug, Serialize, Deserialize)]
pub struct DriverMatchConfig {
    /// core가 읽는 설정
    #[serde(flatten)]
    pub base: MatchConfig,
    /// AI가 앉는 자리(0~2개, 같은 자리는 한 번만)
    #[serde(default)]
    pub ai_players: Vec<AiSeat>,
}

impl DriverMatchConfig {
    /// 설정과 AI 자리로 만든다.
    pub fn new(base: MatchConfig, ai_players: impl Into<Vec<AiSeat>>) -> Self {
        DriverMatchConfig {
            base,
            ai_players: ai_players.into(),
        }
    }
}

impl From<MatchConfig> for DriverMatchConfig {
    /// AI가 없는 대결.
    fn from(base: MatchConfig) -> Self {
        DriverMatchConfig::new(base, Vec::new())
    }
}

/// 바깥에서 오는 명령. core의 [`Command`]와 같되 `StartMatch`가 [`DriverMatchConfig`]를 싣는다.
///
/// JSON 모양은 core의 명령과 같다(내부 태그 `"type"`). ABI 2의 명령 JSON은 모두 그대로 읽힌다.
///
/// ```
/// use wordchain_ai::DriverCommand;
/// use wordchain_core::PlayerId;
///
/// let command: DriverCommand =
///     serde_json::from_str(r#"{"type":"submit_word","player":0,"word":"기차"}"#).unwrap();
/// assert_eq!(command, DriverCommand::SubmitWord { player: PlayerId::P0, word: "기차".into() });
/// ```
#[derive(Clone, PartialEq, Eq, Debug, Serialize, Deserialize)]
#[serde(tag = "type", rename_all = "snake_case")]
pub enum DriverCommand {
    /// 새 대결을 시작한다. AI는 대결마다 새로 만들어진다.
    StartMatch {
        /// 대결 설정 + AI 자리
        config: DriverMatchConfig,
    },
    /// 단어를 낸다.
    SubmitWord {
        /// 단어를 낸 플레이어
        player: PlayerId,
        /// 입력한 그대로의 문자열
        word: String,
    },
    /// '모르겠어요'.
    GiveUpTurn {
        /// 턴을 포기하는 플레이어
        player: PlayerId,
    },
    /// 시간이 흘렀음을 알린다. AI의 수도 여기서 나온다.
    Tick {
        /// 지난번 `Tick` 뒤로 흐른 시간(ms)
        elapsed_ms: u32,
    },
    /// "그만하기".
    Forfeit {
        /// 기권하는 플레이어
        player: PlayerId,
    },
}

impl From<Command> for DriverCommand {
    /// core의 명령을 그대로 옮긴다(`StartMatch`는 AI 없는 대결).
    fn from(command: Command) -> Self {
        match command {
            Command::StartMatch { config } => DriverCommand::StartMatch {
                config: config.into(),
            },
            Command::SubmitWord { player, word } => DriverCommand::SubmitWord { player, word },
            Command::GiveUpTurn { player } => DriverCommand::GiveUpTurn { player },
            Command::Tick { elapsed_ms } => DriverCommand::Tick { elapsed_ms },
            Command::Forfeit { player } => DriverCommand::Forfeit { player },
        }
    }
}

/// AI가 둔 수의 통계. 응답에는 실리지 않는다(시험·`simulate`용).
#[derive(Clone, Copy, Default, PartialEq, Eq, Debug)]
pub struct DriverStats {
    /// 수락된 AI의 단어 수
    pub ai_moves: u32,
    /// 확률로 포기한 횟수
    pub ai_give_ups_by_chance: u32,
    /// 낼 단어가 없어 포기한 횟수
    pub ai_give_ups_no_candidate: u32,
    /// AI의 단어가 판정에서 거절된 횟수. **0이어야 한다**
    pub ai_rejected: u32,
    /// 수락된 AI의 단어 가운데 한방단어(`word_accepted.dead_end`)의 수 (ADR-0063, `simulate` 출력용)
    pub ai_dead_end_moves: u32,
    /// AI가 한방단어를 낸 바로 뒤에 상대가 턴에 실패해 이 AI가 얻은 타격 수 (ADR-0063, `simulate` 출력용)
    pub ai_dead_end_hits: u32,
}

impl DriverStats {
    /// 두 통계의 합.
    pub(crate) fn add(self, other: DriverStats) -> DriverStats {
        DriverStats {
            ai_moves: self.ai_moves.saturating_add(other.ai_moves),
            ai_give_ups_by_chance: self
                .ai_give_ups_by_chance
                .saturating_add(other.ai_give_ups_by_chance),
            ai_give_ups_no_candidate: self
                .ai_give_ups_no_candidate
                .saturating_add(other.ai_give_ups_no_candidate),
            ai_rejected: self.ai_rejected.saturating_add(other.ai_rejected),
            ai_dead_end_moves: self
                .ai_dead_end_moves
                .saturating_add(other.ai_dead_end_moves),
            ai_dead_end_hits: self.ai_dead_end_hits.saturating_add(other.ai_dead_end_hits),
        }
    }
}

/// [`MatchDriver::apply`]의 에러. `Err`이면 상태는 호출 전과 같다.
///
/// FFI의 오류 `code`: `Engine(e)`는 `e`의 것 그대로, `DuplicateAiPlayer`는 `invalid_config`
/// (`docs/ffi-contract.md` §14.2의 2).
#[derive(Debug, Clone, PartialEq, Eq, Error)]
pub enum DriverError {
    /// 규칙 엔진의 에러
    #[error(transparent)]
    Engine(#[from] EngineError),
    /// `ai_players`에 같은 자리가 두 번 나왔다
    #[error("ai_players lists player {} more than once", u8::from(*.0))]
    DuplicateAiPlayer(PlayerId),
}

impl From<LookupError> for DriverError {
    fn from(error: LookupError) -> Self {
        DriverError::Engine(EngineError::Dictionary(error))
    }
}

/// `GameState`와 자리별 AI를 든다. `wordchain-ffi`의 엔진 핸들과 `wordchain-cli`가 쓴다.
///
/// - AI 차례의 누적 시간이 계획의 생각하는 시간에 닿는 `tick`에서 AI의 명령을 엔진에 준다.
///   그 `tick`의 남은 시간은 버리고, 한 번의 `tick`에서 AI는 많아야 한 번 둔다.
/// - AI 자리의 `player`로 온 `SubmitWord`·`GiveUpTurn`·`Forfeit`은 `CommandIgnored(ai_controlled)`다.
///
/// ```
/// use wordchain_ai::{AiLevel, AiSeat, DriverCommand, DriverMatchConfig, MatchDriver};
/// use wordchain_core::test_support::FakeDictionary;
/// use wordchain_core::{Event, IgnoreReason, MatchConfig, PlayerId};
///
/// // 초급 등급어 `기차`·`차표`·`표지`·`지도`·`도구`·`구두`·`두부`·`부자`·`자기`가 돌아가며 이어진다.
/// let dict = ["기차", "차표", "표지", "지도", "도구", "구두", "두부", "부자", "자기"]
///     .into_iter()
///     .fold(FakeDictionary::new(), |dict, word| dict.with_start_word(word));
/// let mut base = MatchConfig::new(7);
/// base.rules.allow_dead_end_words = true; // 앱은 늘 한방단어 허용(ADR-0057) — 어려움 이하의 AI는 그래도 한방단어를 내지 않는다
/// let seats = [
///     AiSeat { player: PlayerId::P0, level: AiLevel::Hard },
///     AiSeat { player: PlayerId::P1, level: AiLevel::Hard },
/// ];
///
/// let mut driver = MatchDriver::new();
/// let config = DriverMatchConfig::new(base, seats);
/// let started = driver.apply(&dict, DriverCommand::StartMatch { config }).unwrap();
/// assert!(matches!(started[0], Event::MatchStarted { .. }));
///
/// // 클라이언트는 `tick`만 보낸다. 생각하는 시간(15초 미만 — 제한시간 30초와 무관한 상한)에 닿는 `tick`에서 AI의 수가 나온다.
/// let events = driver.apply(&dict, DriverCommand::Tick { elapsed_ms: 15_000 }).unwrap();
/// assert!(matches!(events[0], Event::WordAccepted { .. } | Event::AttackHit { .. }));
///
/// // AI 자리로 온 바깥 명령은 무시된다.
/// let events = driver.apply(&dict, DriverCommand::Forfeit { player: PlayerId::P0 }).unwrap();
/// assert_eq!(
///     events,
///     vec![Event::CommandIgnored { player: PlayerId::P0, reason: IgnoreReason::AiControlled }]
/// );
/// ```
#[derive(Debug, Clone)]
pub struct MatchDriver {
    game: GameState,
    table: AiParamTable,
    /// 자리별 AI. 사람이 두는 자리는 `None`
    players: [Option<AiPlayer>; 2],
    /// 지금 차례(AI 자리)의 계획. 차례가 AI 자리로 넘어온 순간에 세운다
    plan: Option<(PlayerId, AiPlan)>,
    /// 자리별 통계(이번 대결)
    stats: [DriverStats; 2],
    /// 방금 한방단어를 내서 상대의 응답을 기다리는 AI 자리(타격이 나면 `ai_dead_end_hits`로 센다)
    dead_end_by: Option<PlayerId>,
}

impl Default for MatchDriver {
    fn default() -> Self {
        MatchDriver::new()
    }
}

impl MatchDriver {
    /// 대결이 없는 상태로 만든다. AI의 조절값은 제품의 표([`AiParamTable::DEFAULT`])다.
    pub fn new() -> Self {
        MatchDriver::with_params(AiParamTable::DEFAULT)
    }

    /// 조절값 표를 직접 주고 만든다(조정·시험용). 제품은 [`MatchDriver::new`]를 쓴다.
    pub fn with_params(table: AiParamTable) -> Self {
        MatchDriver {
            game: GameState::new(),
            table,
            players: [None, None],
            plan: None,
            stats: [DriverStats::default(); 2],
            dead_end_by: None,
        }
    }

    /// 명령 하나를 적용하고 이벤트를 일어난 순서대로 돌려준다. 이벤트의 모양은 `GameState::apply`와 같다.
    ///
    /// `Err`이면 상태는 호출 전과 같다.
    pub fn apply(
        &mut self,
        dict: &dyn WordLookup,
        command: DriverCommand,
    ) -> Result<Vec<Event>, DriverError> {
        match command {
            DriverCommand::StartMatch { config } => self.start_match(dict, config),
            DriverCommand::SubmitWord { player, word } => {
                self.outside(dict, player, Command::SubmitWord { player, word })
            }
            DriverCommand::GiveUpTurn { player } => {
                self.outside(dict, player, Command::GiveUpTurn { player })
            }
            DriverCommand::Forfeit { player } => {
                self.outside(dict, player, Command::Forfeit { player })
            }
            DriverCommand::Tick { elapsed_ms } => self.tick(dict, elapsed_ms),
        }
    }

    /// 규칙 엔진의 상태(응답의 `timer`를 만들 값 — `GameState::turn_timer`).
    pub fn game(&self) -> &GameState {
        &self.game
    }

    /// 이번 대결의 AI 통계(두 자리의 합).
    pub fn stats(&self) -> DriverStats {
        let [a, b] = self.stats;
        a.add(b)
    }

    /// 이번 대결의 한 자리의 AI 통계. 사람이 두는 자리는 모두 0이다.
    pub fn stats_for(&self, player: PlayerId) -> DriverStats {
        self.stats.get(player.index()).copied().unwrap_or_default()
    }

    /// 이 자리에 AI가 앉아 있는가.
    pub fn is_ai(&self, player: PlayerId) -> bool {
        self.seat_of(player).is_some()
    }

    /// 이 자리의 AI. 사람이 두는 자리면 `None`.
    pub fn seat_of(&self, player: PlayerId) -> Option<AiSeat> {
        self.players
            .get(player.index())
            .and_then(Option::as_ref)
            .map(AiPlayer::seat)
    }

    fn start_match(
        &mut self,
        dict: &dyn WordLookup,
        config: DriverMatchConfig,
    ) -> Result<Vec<Event>, DriverError> {
        let mut players: [Option<AiPlayer>; 2] = [None, None];
        for seat in &config.ai_players {
            let slot = players
                .get_mut(seat.player.index())
                .ok_or(EngineError::Internal)?;
            if slot.is_some() {
                return Err(DriverError::DuplicateAiPlayer(seat.player));
            }
            *slot = Some(AiPlayer::with_params(
                *seat,
                self.table.get(seat.level),
                config.base.seed,
            ));
        }
        // 엔진이 새 대결을 받아들인 뒤에만 AI를 바꾼다(실패하면 이전 대결과 그 AI가 그대로 남는다).
        let events = self.game.apply(
            dict,
            Command::StartMatch {
                config: config.base,
            },
        )?;
        self.players = players;
        self.plan = None;
        self.stats = [DriverStats::default(); 2];
        self.dead_end_by = None;
        self.plan_quietly(dict);
        Ok(events)
    }

    /// 바깥에서 온 `SubmitWord`·`GiveUpTurn`·`Forfeit`.
    /// 먼저 걸린 것 하나: `no_match_in_progress` → `ai_controlled` → `not_your_turn`.
    fn outside(
        &mut self,
        dict: &dyn WordLookup,
        player: PlayerId,
        command: Command,
    ) -> Result<Vec<Event>, DriverError> {
        if self.game.match_view().is_some() && self.is_ai(player) {
            return Ok(vec![Event::CommandIgnored {
                player,
                reason: IgnoreReason::AiControlled,
            }]);
        }
        let events = self.game.apply(dict, command)?;
        self.note_dead_end_hits(&events);
        self.plan_quietly(dict);
        Ok(events)
    }

    fn tick(&mut self, dict: &dyn WordLookup, elapsed_ms: u32) -> Result<Vec<Event>, DriverError> {
        let turn = self.game.turn_timer();
        let ai_turn = turn.filter(|timer| self.is_ai(timer.player));
        let Some(timer) = ai_turn else {
            // 사람의 차례이거나 대결 중이 아니다: 그대로 엔진에 준다(시간 초과로 차례가 AI에게 올 수 있다).
            let events = self.game.apply(dict, Command::Tick { elapsed_ms })?;
            self.note_dead_end_hits(&events);
            self.plan_quietly(dict);
            return Ok(events);
        };
        let player = timer.player;

        // 계획이 없으면(차례가 넘어올 때 사전 조회가 실패했다) 여기서 다시 세운다. 또 실패하면 에러다.
        self.refresh_plan(dict)?;
        let Some((_, plan)) = self.plan.clone() else {
            return Err(EngineError::Internal.into());
        };
        let spent = TURN_TIME_MS.saturating_sub(timer.remaining_ms);
        let need = plan.think_ms.saturating_sub(spent);
        if elapsed_ms < need {
            // 아직 생각하는 중이다. 누적 시간은 15초 미만이라 경고도 시간 초과도 나지 않는다.
            return Ok(self.game.apply(dict, Command::Tick { elapsed_ms })?);
        }

        // 생각하는 시간에 닿았다: AI의 명령을 준다. 이 `tick`의 나머지 시간은 버린다.
        // `Tick(need)`는 따로 주지 않는다 — 이 차례는 바로 아래 명령으로 끝나고 타이머가 0으로 돌아가므로
        // 결과가 같고, 아래 명령이 실패했을 때 상태가 호출 전과 같게 남는다.
        let (events, stats) = match plan.action {
            AiAction::Submit(word) => {
                let events = self
                    .game
                    .apply(dict, Command::SubmitWord { player, word })?;
                let accepted = events.iter().find_map(|event| match event {
                    Event::WordAccepted { dead_end, .. } => Some(*dead_end),
                    _ => None,
                });
                if let Some(dead_end) = accepted {
                    let moved = DriverStats {
                        ai_moves: 1,
                        ai_dead_end_moves: u32::from(dead_end),
                        ..DriverStats::default()
                    };
                    (events, moved)
                } else {
                    // 있어서는 안 되는 일: AI의 단어가 거절됐다. 거절 이벤트는 싣지 않고 바로 포기한다.
                    let rejected = DriverStats {
                        ai_rejected: 1,
                        ..DriverStats::default()
                    };
                    let events = self.game.apply(dict, Command::GiveUpTurn { player })?;
                    (events, rejected)
                }
            }
            AiAction::GiveUp(cause) => {
                let events = self.game.apply(dict, Command::GiveUpTurn { player })?;
                let gave_up = match cause {
                    GiveUpCause::Chance => DriverStats {
                        ai_give_ups_by_chance: 1,
                        ..DriverStats::default()
                    },
                    GiveUpCause::NoCandidate => DriverStats {
                        ai_give_ups_no_candidate: 1,
                        ..DriverStats::default()
                    },
                };
                (events, gave_up)
            }
        };
        if let Some(slot) = self.stats.get_mut(player.index()) {
            *slot = slot.add(stats);
        }
        self.note_dead_end_hits(&events);
        self.plan = None;
        self.plan_quietly(dict);
        Ok(events)
    }

    /// 이벤트를 보고 "한방단어 뒤의 타격"을 센다: AI가 한방단어를 내면 그 자리를 기억하고,
    /// 다음 타격의 공격자가 그 자리면 `ai_dead_end_hits`를 하나 올린다. 다른 수락·타격이 나오면 잊는다.
    fn note_dead_end_hits(&mut self, events: &[Event]) {
        for event in events {
            match event {
                Event::WordAccepted {
                    player, dead_end, ..
                } => {
                    self.dead_end_by = (*dead_end && self.is_ai(*player)).then_some(*player);
                }
                Event::AttackHit { attacker, .. } => {
                    if self.dead_end_by == Some(*attacker) {
                        if let Some(slot) = self.stats.get_mut(attacker.index()) {
                            slot.ai_dead_end_hits = slot.ai_dead_end_hits.saturating_add(1);
                        }
                    }
                    self.dead_end_by = None;
                }
                Event::MatchEnded { .. } | Event::RoundReset { .. } => self.dead_end_by = None,
                _ => {}
            }
        }
    }

    /// 지금 차례가 AI 자리이고 계획이 없으면 세운다. 차례가 AI 자리가 아니면 계획을 지운다.
    fn refresh_plan(&mut self, dict: &dyn WordLookup) -> Result<(), LookupError> {
        let Some(view) = self.game.match_view() else {
            self.plan = None;
            return Ok(());
        };
        let player = view.turn_player();
        if matches!(&self.plan, Some((planned, _)) if *planned == player) {
            return Ok(());
        }
        self.plan = None;
        let ai = self
            .players
            .get_mut(player.index())
            .and_then(Option::as_mut);
        if let Some(ai) = ai {
            let plan = ai.plan(&view, dict)?;
            self.plan = Some((player, plan));
        }
        Ok(())
    }

    /// 명령이 이미 적용된 뒤에 계획을 세운다. 사전 조회가 실패하면 명령의 결과는 그대로 돌려주고
    /// 다음 `tick`에서 다시 세운다(그때도 실패하면 그 `tick`이 에러다).
    fn plan_quietly(&mut self, dict: &dyn WordLookup) {
        if self.refresh_plan(dict).is_err() {
            self.plan = None;
        }
    }
}
