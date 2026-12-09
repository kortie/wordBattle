//! 규칙 엔진 단위 테스트. `docs/game-rules.md`의 예시 표 A~J를 그대로 옮긴다.

mod contract;
mod engine_misc;
mod null_word;
mod start_word;
mod tables_abc;
mod tables_def;
mod tables_fg;
mod tables_h;
mod tables_j;
mod view;

use crate::test_support::{non_noun, FakeDictionary};
use crate::{
    Command, EngineError, Event, GameState, HitCause, MatchConfig, PlayerId, RejectReason,
    TurnTimer,
};

pub(crate) const P0: PlayerId = PlayerId::P0;
pub(crate) const P1: PlayerId = PlayerId::P1;

/// seed를 찾을 때 훑는 범위.
const SEED_SEARCH: u64 = 2_000;

/// 사전 + 엔진 상태를 묶은 테스트 도우미.
#[derive(Debug, Clone)]
pub(crate) struct Game {
    pub dict: FakeDictionary,
    pub state: GameState,
    pub config: MatchConfig,
    /// `StartMatch`의 `MatchStarted` 이벤트
    pub started: Event,
}

impl Game {
    /// 주어진 seed 그대로 시작한다.
    pub fn try_start(dict: &FakeDictionary, config: &MatchConfig) -> Result<Game, EngineError> {
        let mut state = GameState::new();
        let mut events = state.apply(
            dict,
            Command::StartMatch {
                config: config.clone(),
            },
        )?;
        assert_eq!(events.len(), 1, "StartMatch는 MatchStarted 하나만 낸다");
        let started = events.remove(0);
        assert!(matches!(started, Event::MatchStarted { .. }));
        Ok(Game {
            dict: dict.clone(),
            state,
            config: config.clone(),
            started,
        })
    }

    /// `script`가 참을 돌려주는 seed를 찾아, 그 seed로 **새로 시작한** 대결을 돌려준다.
    /// (예시 표의 "이 seed에서는 선공 P0, 시작 단어 기차"를 만든다.)
    pub fn find(
        dict: &FakeDictionary,
        config: &MatchConfig,
        script: impl Fn(&mut Game) -> bool,
    ) -> Game {
        for seed in 0..SEED_SEARCH {
            let mut config = config.clone();
            config.seed = seed;
            let fresh = Game::try_start(dict, &config).expect("StartMatch 실패");
            let mut trial = fresh.clone();
            if script(&mut trial) {
                return fresh;
            }
        }
        panic!("조건에 맞는 seed를 찾지 못했다");
    }

    /// 선공과 시작 단어가 원하는 값인 대결을 시작한다.
    pub fn start(dict: &FakeDictionary, config: &MatchConfig, first: PlayerId, word: &str) -> Game {
        Game::find(dict, config, |g| {
            g.first_player() == first && g.start_word() == word
        })
    }

    pub fn first_player(&self) -> PlayerId {
        match &self.started {
            Event::MatchStarted { first_player, .. } => *first_player,
            other => panic!("MatchStarted가 아니다: {other:?}"),
        }
    }

    pub fn start_word(&self) -> String {
        match &self.started {
            Event::MatchStarted { start_word, .. } => start_word.clone(),
            other => panic!("MatchStarted가 아니다: {other:?}"),
        }
    }

    pub fn apply(&mut self, command: Command) -> Vec<Event> {
        self.state.apply(&self.dict, command).expect("apply 실패")
    }

    pub fn submit(&mut self, player: PlayerId, word: &str) -> Vec<Event> {
        self.apply(Command::SubmitWord {
            player,
            word: word.to_string(),
        })
    }

    pub fn tick(&mut self, elapsed_ms: u32) -> Vec<Event> {
        self.apply(Command::Tick { elapsed_ms })
    }

    pub fn give_up(&mut self, player: PlayerId) -> Vec<Event> {
        self.apply(Command::GiveUpTurn { player })
    }

    pub fn forfeit(&mut self, player: PlayerId) -> Vec<Event> {
        self.apply(Command::Forfeit { player })
    }

    pub fn timer(&self) -> TurnTimer {
        self.state.turn_timer().expect("대결 중이 아니다")
    }

    pub fn current(&self) -> PlayerId {
        self.timer().player
    }

    /// 지금 턴을 가진 플레이어가 사전의 아무 단어나 하나 내서 수락시킨다.
    pub fn play_any(&mut self) -> String {
        let player = self.current();
        let words: Vec<String> = self.dict.words().map(str::to_string).collect();
        for word in words {
            let events = self.submit(player, &word);
            if matches!(events.as_slice(), [Event::WordAccepted { .. }]) {
                return word;
            }
        }
        panic!("낼 수 있는 단어가 없다");
    }

    /// `defender`가 '모르겠어요'로 타격을 입게 한다. `defender`의 턴이 아니면 상대가 먼저 한 단어를 낸다.
    pub fn hit(&mut self, defender: PlayerId) -> Vec<Event> {
        if self.current() != defender {
            self.play_any();
        }
        assert_eq!(self.current(), defender);
        self.give_up(defender)
    }
}

/// 여러 표가 같이 쓰는 작은 사전. 시작 단어 후보는 `기차` 하나다.
pub(crate) fn base_dict() -> FakeDictionary {
    FakeDictionary::new()
        .with_start_word("기차")
        .with_nouns([
            "차표", "표지", "차고", "고기", "기린", "사과", "사탕", "지구", "구두", "인사", "알밤",
        ])
        .with_word("차갑다", non_noun())
}

pub(crate) fn config() -> MatchConfig {
    MatchConfig::new(0)
}

/// 한방단어가 아닌 단어의 수락(`dead_end: false`).
pub(crate) fn accepted(player: PlayerId, word: &str, next_chars: &[char]) -> Vec<Event> {
    vec![Event::WordAccepted {
        player,
        word: word.to_string(),
        next_chars: next_chars.to_vec(),
        next_player: player.opponent(),
        dead_end: false,
    }]
}

/// 한방단어의 수락(`dead_end: true` — ADR-0063). 라운드의 둘째 수부터만 나온다.
pub(crate) fn accepted_dead_end(player: PlayerId, word: &str, next_chars: &[char]) -> Vec<Event> {
    vec![Event::WordAccepted {
        player,
        word: word.to_string(),
        next_chars: next_chars.to_vec(),
        next_player: player.opponent(),
        dead_end: true,
    }]
}

pub(crate) fn rejected(player: PlayerId, reason: RejectReason, word: Option<&str>) -> Vec<Event> {
    vec![Event::WordRejected {
        player,
        reason,
        word: word.map(str::to_string),
    }]
}

/// 이벤트 하나짜리 응답에서 거절 사유를 꺼낸다.
pub(crate) fn reject_reason(events: &[Event]) -> RejectReason {
    match events {
        [Event::WordRejected { reason, .. }] => *reason,
        other => panic!("WordRejected 하나가 아니다: {other:?}"),
    }
}

pub(crate) fn is_accepted(events: &[Event]) -> bool {
    matches!(events, [Event::WordAccepted { .. }])
}

pub(crate) fn attack(
    attacker: PlayerId,
    defender: PlayerId,
    hits: [u8; 2],
    cause: HitCause,
) -> Event {
    Event::AttackHit {
        attacker,
        defender,
        hits,
        cause,
    }
}

/// `[AttackHit, RoundReset]` 응답을 확인하고 RoundReset의 (선공, 시작 단어, 라운드)를 돌려준다.
pub(crate) fn expect_hit_then_reset(events: &[Event], hit: &Event) -> (PlayerId, String, u32) {
    match events {
        [first, Event::RoundReset {
            round,
            first_player,
            start_word,
            ..
        }] => {
            assert_eq!(first, hit);
            (*first_player, start_word.clone(), *round)
        }
        other => panic!("[AttackHit, RoundReset]이 아니다: {other:?}"),
    }
}
