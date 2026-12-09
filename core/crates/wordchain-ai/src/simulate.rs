//! AI끼리의 대결을 돌려 승수를 센다 (ADR-0051, `docs/game-rules.md` 표 M).
//!
//! 벽시계를 쓰지 않는다: 운전기에 `tick`을 넣어 AI의 생각하는 시간까지 바로 건너간다.
//! 같은 사전·같은 표·같은 seed면 결과가 같다. `wordchain-cli simulate`와 수용 시험이 쓴다.

use wordchain_core::{EngineError, Event, MatchConfig, MatchEndReason, PlayerId, WordLookup};

use crate::driver::{DriverCommand, DriverError, DriverMatchConfig, DriverStats, MatchDriver};
use crate::params::{AiLevel, AiParamTable, MAX_THINK_MS};
use crate::player::AiSeat;

/// 대결 하나에서 AI가 둘 수 있는 수(단어 + 포기)의 상한. 끝나지 않는 대결을 잡는 안전장치다.
pub const MOVE_LIMIT: u32 = 10_000;

/// AI의 생각하는 시간을 한 번에 건너뛰는 `tick`의 길이.
const SKIP_MS: u32 = MAX_THINK_MS + 1;

/// 대결이 무효인 까닭. 수용 시험에서는 하나도 없어야 한다(표 M의 M4).
#[derive(Clone, Copy, PartialEq, Eq, Debug)]
pub enum Invalid {
    /// 시작 단어를 고를 수 없어 끝났다(`no_start_word`)
    NoStartWord,
    /// 수 상한([`MOVE_LIMIT`])에 닿았다
    MoveLimit,
    /// AI의 단어가 판정에서 거절됐다
    AiRejected,
}

/// 대결 하나의 결과.
#[derive(Clone, Copy, PartialEq, Eq, Debug)]
pub struct MatchReport {
    /// 승자. 무효 대결이면 뜻이 없다
    pub winner: Option<PlayerId>,
    /// 무효인 까닭. 유효한 대결이면 `None`
    pub invalid: Option<Invalid>,
    /// 최종 `[P0, P1]` 공격 성공 횟수
    pub hits: [u8; 2],
    /// 치른 판(라운드) 수
    pub rounds: u32,
    /// 자리별 AI 통계
    pub stats: [DriverStats; 2],
}

impl MatchReport {
    /// 수락된 단어 수(두 자리의 합).
    pub fn words(&self) -> u32 {
        let [a, b] = self.stats;
        a.ai_moves.saturating_add(b.ai_moves)
    }
}

/// 수용 시험의 대결 설정: 앱 기본값(3회, 정방향 ON·역방향 OFF, 종류 네 개 ON, 금지어 없음),
/// **한방단어 허용**(ADR-0057 — 앱은 늘 `allow_dead_end_words: true`를 보낸다. 라운드의 첫 수만
/// `DeadEndOnFirstMove`로 거절된다, ADR-0025). 어려움 이하의 AI는 이 설정에서도 한방단어를 내지 않고,
/// 전문가는 둘째 수부터 낸다(ADR-0063 — 이제 이 설정이 결과에 영향을 준다).
///
/// ```
/// use wordchain_ai::simulate::app_config;
///
/// let config = app_config(42);
/// assert_eq!((config.seed, config.hits_to_win), (42, 3));
/// assert!(config.rules.allow_dead_end_words);
/// ```
pub fn app_config(seed: u64) -> MatchConfig {
    let mut config = MatchConfig::new(seed);
    config.rules.allow_dead_end_words = true;
    config
}

/// `index`번째(0부터) 대결의 자리: 짝수 번째는 높은 난이도가 자리 0, 홀수 번째는 자리 1 (ADR-0051 §1).
///
/// ```
/// use wordchain_ai::simulate::seats_for;
/// use wordchain_ai::AiLevel;
/// use wordchain_core::PlayerId;
///
/// let [a, b] = seats_for(0, AiLevel::Hard, AiLevel::Easy);
/// assert_eq!((a.player, a.level, b.player, b.level), (PlayerId::P0, AiLevel::Hard, PlayerId::P1, AiLevel::Easy));
/// let [a, _] = seats_for(1, AiLevel::Hard, AiLevel::Easy);
/// assert_eq!((a.player, a.level), (PlayerId::P0, AiLevel::Easy));
/// ```
pub fn seats_for(index: u64, high: AiLevel, low: AiLevel) -> [AiSeat; 2] {
    let (first, second) = if index.is_multiple_of(2) {
        (high, low)
    } else {
        (low, high)
    };
    [
        AiSeat {
            player: PlayerId::P0,
            level: first,
        },
        AiSeat {
            player: PlayerId::P1,
            level: second,
        },
    ]
}

/// 두 자리 모두 AI인 대결 하나를 끝까지 돌린다.
///
/// `no_start_word`(시작할 때든 도중이든), 수 상한, AI 단어의 거절은 에러가 아니라 무효 대결로 센다.
/// 그 밖의 에러(사전 조회 실패 등)는 `Err`이다.
///
/// ```
/// use wordchain_ai::simulate::{app_config, run_match, seats_for};
/// use wordchain_ai::{AiLevel, AiParamTable};
/// use wordchain_core::test_support::FakeDictionary;
///
/// // 초급 등급어가 돌아가며 이어지는 작은 사전: `가구` → `구두` → `두부` → `부자` → `자가` → `가구`…
/// let dict = ["가구", "구두", "두부", "부자", "자가", "가두", "두가", "부가", "자두", "구부"]
///     .into_iter()
///     .fold(FakeDictionary::new(), |dict, word| dict.with_start_word(word));
/// let seats = seats_for(0, AiLevel::Hard, AiLevel::Easy);
/// let report = run_match(&dict, app_config(1), seats, AiParamTable::DEFAULT).unwrap();
/// let again = run_match(&dict, app_config(1), seats, AiParamTable::DEFAULT).unwrap();
/// assert_eq!(report, again); // 같은 seed → 같은 결과
/// ```
pub fn run_match(
    dict: &dyn WordLookup,
    config: MatchConfig,
    seats: [AiSeat; 2],
    table: AiParamTable,
) -> Result<MatchReport, DriverError> {
    let mut driver = MatchDriver::with_params(table);
    let mut report = MatchReport {
        winner: None,
        invalid: None,
        hits: [0, 0],
        rounds: 1,
        stats: [DriverStats::default(); 2],
    };
    let config = DriverMatchConfig::new(config, seats);
    match driver.apply(dict, DriverCommand::StartMatch { config }) {
        Ok(_) => {}
        Err(DriverError::Engine(EngineError::NoStartWord)) => {
            report.invalid = Some(Invalid::NoStartWord);
            report.rounds = 0;
            return Ok(report);
        }
        Err(other) => return Err(other),
    }

    let mut ended = false;
    let mut moves = 0u32;
    while !ended && moves < MOVE_LIMIT {
        // 생각하는 시간은 `SKIP_MS` 미만이므로 `tick` 한 번에 AI가 정확히 한 번 둔다.
        let events = driver.apply(
            dict,
            DriverCommand::Tick {
                elapsed_ms: SKIP_MS,
            },
        )?;
        moves = moves.saturating_add(1);
        for event in events {
            match event {
                Event::RoundReset { round, .. } => report.rounds = round,
                Event::MatchEnded {
                    winner,
                    reason,
                    hits,
                } => {
                    ended = true;
                    report.winner = winner;
                    report.hits = hits;
                    if reason == MatchEndReason::NoStartWord {
                        report.invalid = Some(Invalid::NoStartWord);
                    }
                }
                _ => {}
            }
        }
    }
    report.stats = [
        driver.stats_for(PlayerId::P0),
        driver.stats_for(PlayerId::P1),
    ];
    if !ended {
        report.invalid = Some(Invalid::MoveLimit);
    }
    if driver.stats().ai_rejected > 0 {
        report.invalid = Some(Invalid::AiRejected);
    }
    Ok(report)
}

/// 한 난이도의 집계.
#[derive(Clone, Copy, Default, PartialEq, Eq, Debug)]
pub struct LevelTally {
    /// 이긴 대결 수(무효 대결은 세지 않는다)
    pub wins: u32,
    /// AI 통계의 합(무효 대결 포함)
    pub stats: DriverStats,
}

impl LevelTally {
    /// 이 난이도가 턴에 실패한(포기한) 횟수 = 이 난이도가 진 판의 수.
    pub fn give_ups(&self) -> u32 {
        self.stats
            .ai_give_ups_by_chance
            .saturating_add(self.stats.ai_give_ups_no_candidate)
            .saturating_add(self.stats.ai_rejected)
    }
}

/// 한 짝(높은 난이도 대 낮은 난이도)의 집계.
#[derive(Clone, Copy, PartialEq, Eq, Debug)]
pub struct SeriesReport {
    /// 높은 난이도
    pub high: AiLevel,
    /// 낮은 난이도
    pub low: AiLevel,
    /// 돌린 대결 수 = `high.wins + low.wins + invalid()`
    pub matches: u32,
    /// 높은 난이도의 집계
    pub high_tally: LevelTally,
    /// 낮은 난이도의 집계
    pub low_tally: LevelTally,
    /// `no_start_word`로 끝난 대결 수
    pub no_start_word: u32,
    /// 수 상한에 닿은 대결 수
    pub move_limit: u32,
    /// AI의 단어가 거절된 대결 수
    pub ai_rejected: u32,
    /// 높은 난이도가 자리 0에 앉은 대결 수
    pub high_at_seat0: u32,
    /// 치른 판 수의 합
    pub rounds: u64,
    /// 수락된 단어 수의 합
    pub words: u64,
}

impl SeriesReport {
    /// 무효 대결 수.
    pub fn invalid(&self) -> u32 {
        self.no_start_word
            .saturating_add(self.move_limit)
            .saturating_add(self.ai_rejected)
    }
}

/// 한 짝을 `seeds`의 seed마다 한 대결씩 돌린다. 자리는 [`seats_for`]대로 번갈아 앉힌다.
///
/// ```
/// use wordchain_ai::simulate::run_series;
/// use wordchain_ai::{AiLevel, AiParamTable};
/// use wordchain_core::test_support::FakeDictionary;
///
/// let dict = ["가구", "구두", "두부", "부자", "자가", "가두", "두가", "부가", "자두", "구부"]
///     .into_iter()
///     .fold(FakeDictionary::new(), |dict, word| dict.with_start_word(word));
/// let report = run_series(&dict, AiLevel::Hard, AiLevel::Easy, 1..=10, AiParamTable::DEFAULT).unwrap();
/// assert_eq!(report.matches, 10);
/// assert_eq!(report.high_at_seat0, 5);
/// assert_eq!(report.high_tally.wins + report.low_tally.wins + report.invalid(), 10);
/// ```
pub fn run_series(
    dict: &dyn WordLookup,
    high: AiLevel,
    low: AiLevel,
    seeds: impl IntoIterator<Item = u64>,
    table: AiParamTable,
) -> Result<SeriesReport, DriverError> {
    let mut report = SeriesReport {
        high,
        low,
        matches: 0,
        high_tally: LevelTally::default(),
        low_tally: LevelTally::default(),
        no_start_word: 0,
        move_limit: 0,
        ai_rejected: 0,
        high_at_seat0: 0,
        rounds: 0,
        words: 0,
    };
    for (index, seed) in (0u64..).zip(seeds) {
        let seats = seats_for(index, high, low);
        let high_player = if index.is_multiple_of(2) {
            PlayerId::P0
        } else {
            PlayerId::P1
        };
        let outcome = run_match(dict, app_config(seed), seats, table)?;

        report.matches = report.matches.saturating_add(1);
        if high_player == PlayerId::P0 {
            report.high_at_seat0 = report.high_at_seat0.saturating_add(1);
        }
        report.rounds = report.rounds.saturating_add(u64::from(outcome.rounds));
        report.words = report.words.saturating_add(u64::from(outcome.words()));
        let [p0, p1] = outcome.stats;
        let (high_stats, low_stats) = if high_player == PlayerId::P0 {
            (p0, p1)
        } else {
            (p1, p0)
        };
        report.high_tally.stats = report.high_tally.stats.add(high_stats);
        report.low_tally.stats = report.low_tally.stats.add(low_stats);
        match (outcome.invalid, outcome.winner) {
            (Some(Invalid::NoStartWord), _) => {
                report.no_start_word = report.no_start_word.saturating_add(1);
            }
            (Some(Invalid::MoveLimit), _) => {
                report.move_limit = report.move_limit.saturating_add(1);
            }
            (Some(Invalid::AiRejected), _) => {
                report.ai_rejected = report.ai_rejected.saturating_add(1);
            }
            (None, Some(winner)) if winner == high_player => {
                report.high_tally.wins = report.high_tally.wins.saturating_add(1);
            }
            (None, Some(_)) => {
                report.low_tally.wins = report.low_tally.wins.saturating_add(1);
            }
            // 승자 없이 끝난 유효한 대결은 없다(승자가 없는 종료는 `no_start_word`뿐이다).
            (None, None) => return Err(EngineError::Internal.into()),
        }
    }
    Ok(report)
}
