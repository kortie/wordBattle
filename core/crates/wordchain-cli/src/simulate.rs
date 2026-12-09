//! `wordchain-cli simulate` — AI끼리의 대결로 난이도 사이의 승률을 잰다 (ADR-0051, `docs/game-rules.md` 표 M).
//!
//! ```text
//! cargo run --release -p wordchain-cli -- simulate                       # 네 짝, seed 1..=1000
//! cargo run --release -p wordchain-cli -- simulate --seeds confirm        # 확인하는 목록 100001..=101000
//! cargo run --release -p wordchain-cli -- simulate --pair hard:easy --matches 200 --seed-from 5001
//! cargo run --release -p wordchain-cli -- simulate --set easy.give_up_permille=500   # 조정할 때만
//! ```
//!
//! 결과(표준 출력)는 같은 인자면 글자 단위로 같다. 걸린 시간은 표준 오류로만 쓴다(시계는 CLI에서만 읽는다).

use std::cell::RefCell;
use std::collections::{BTreeMap, HashMap};
use std::fmt::Write as _;
use std::path::PathBuf;

use clap::{Args, ValueEnum};
use wordchain_ai::simulate::{run_series, LevelTally, SeriesReport};
use wordchain_ai::{AiLevel, AiParamTable, AiParams, PickPolicy};
use wordchain_core::{
    CategoryId, CategorySet, Difficulty, LookupError, WordFilter, WordInfo, WordLookup,
};

/// 맞추는 목록의 첫 seed (`1..=1000`).
pub const TUNE_SEED_FROM: u64 = 1;
/// 확인하는 목록의 첫 seed (`100_001..=101_000`). 조절값을 맞출 때 쓰지 않는다.
pub const CONFIRM_SEED_FROM: u64 = 100_001;
/// 수용 기준: 1,000대결 가운데 높은 난이도의 승수(관측 82.5% — 95% 신뢰 하한이 약 80%).
pub const REQUIRED_WINS_PER_1000: u64 = 825;

/// 수용 시험의 네 짝(높은 난이도, 낮은 난이도). 전문가 대 어려움은 ADR-0063 §5의 새 필수 짝이다.
/// 전문가 대 보통·쉬움은 참고 짝이라 기본 목록에 없다(`--pair expert:normal`로 돌린다).
pub const ACCEPTANCE_PAIRS: [(AiLevel, AiLevel); 4] = [
    (AiLevel::Normal, AiLevel::Easy),
    (AiLevel::Hard, AiLevel::Normal),
    (AiLevel::Hard, AiLevel::Easy),
    (AiLevel::Expert, AiLevel::Hard),
];

/// 고정 seed 목록.
#[derive(Debug, Clone, Copy, PartialEq, Eq, ValueEnum)]
pub enum SeedList {
    /// 맞추는 목록: 1부터
    Tune,
    /// 확인하는 목록: 100001부터
    Confirm,
}

impl SeedList {
    fn first(self) -> u64 {
        match self {
            SeedList::Tune => TUNE_SEED_FROM,
            SeedList::Confirm => CONFIRM_SEED_FROM,
        }
    }
}

/// AI끼리 대결을 돌려 난이도 사이의 승률을 잰다 (ADR-0051)
#[derive(Debug, Args)]
pub struct SimulateArgs {
    /// 사전 DB(words.sqlite) 경로 [기본값: core 폴더 기준 data/build/dict/words.sqlite]
    #[arg(long, value_name = "PATH")]
    pub dict: Option<PathBuf>,

    /// 붙일 짝 "높은난이도:낮은난이도" (여러 번 줄 수 있다) [기본값: normal:easy, hard:normal, hard:easy, expert:hard]
    #[arg(long = "pair", value_name = "HIGH:LOW", value_parser = parse_pair)]
    pub pairs: Vec<(AiLevel, AiLevel)>,

    /// 짝마다 돌릴 대결 수
    #[arg(long, default_value_t = 1_000)]
    pub matches: u32,

    /// 고정 seed 목록: tune = 1부터, confirm = 100001부터
    #[arg(long, value_enum, default_value_t = SeedList::Tune, conflicts_with = "seed_from")]
    pub seeds: SeedList,

    /// 첫 seed를 직접 준다(거기서부터 --matches개)
    #[arg(long, value_name = "SEED")]
    pub seed_from: Option<u64>,

    /// 조절값을 바꿔 돌린다(조정할 때만): 난이도.항목=값, 예) easy.give_up_permille=500
    /// 항목: vocab_max(beginner|intermediate|advanced), pick(kind|random|aggressive), sample,
    /// min_opponent_moves, give_up_permille, think_ms_min, think_ms_max, dead_end_permille
    #[arg(long = "set", value_name = "LEVEL.FIELD=VALUE", value_parser = parse_override)]
    pub overrides: Vec<Override>,

    /// 수용 기준(짝마다 82.5% 이상, 무효 0)에 못 미치는 짝이 있으면 실패로 끝낸다
    #[arg(long)]
    pub check: bool,
}

impl SimulateArgs {
    /// 이번 실행의 조절값 표: 제품의 표에 `--set`을 순서대로 얹는다.
    pub fn table(&self) -> AiParamTable {
        let mut table = AiParamTable::DEFAULT;
        for change in &self.overrides {
            change.apply(&mut table);
        }
        table
    }

    /// 이번 실행의 짝.
    pub fn pair_list(&self) -> Vec<(AiLevel, AiLevel)> {
        if self.pairs.is_empty() {
            ACCEPTANCE_PAIRS.to_vec()
        } else {
            self.pairs.clone()
        }
    }

    /// 이번 실행의 첫 seed.
    pub fn first_seed(&self) -> u64 {
        self.seed_from.unwrap_or_else(|| self.seeds.first())
    }
}

/// `--set`으로 바꾸는 조절값 하나.
#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub struct Override {
    level: AiLevel,
    change: Change,
}

#[derive(Debug, Clone, Copy, PartialEq, Eq)]
enum Change {
    VocabMax(Difficulty),
    Pick(PickPolicy),
    Sample(u8),
    MinOpponentMoves(u32),
    GiveUpPermille(u16),
    ThinkMsMin(u32),
    ThinkMsMax(u32),
    DeadEndPermille(u16),
}

impl Override {
    fn apply(&self, table: &mut AiParamTable) {
        let params = table.get_mut(self.level);
        match self.change {
            Change::VocabMax(value) => params.vocab_max = value,
            Change::Pick(value) => params.pick = value,
            Change::Sample(value) => params.sample = value,
            Change::MinOpponentMoves(value) => params.min_opponent_moves = value,
            Change::GiveUpPermille(value) => params.give_up_permille = value,
            Change::ThinkMsMin(value) => params.think_ms_min = value,
            Change::ThinkMsMax(value) => params.think_ms_max = value,
            Change::DeadEndPermille(value) => params.dead_end_permille = value,
        }
    }
}

fn parse_level(name: &str) -> Result<AiLevel, String> {
    AiLevel::from_name(name)
        .ok_or_else(|| format!("모르는 난이도 `{name}` (easy, normal, hard, expert 가운데 하나)"))
}

fn parse_pair(text: &str) -> Result<(AiLevel, AiLevel), String> {
    let (high, low) = text.split_once(':').ok_or_else(|| {
        format!("`{text}`: 높은난이도:낮은난이도 꼴이어야 해요 (예: normal:easy)")
    })?;
    Ok((parse_level(high)?, parse_level(low)?))
}

fn parse_number<T: std::str::FromStr>(field: &str, value: &str) -> Result<T, String> {
    value
        .parse()
        .map_err(|_| format!("`{field}`의 값 `{value}`를 수로 읽을 수 없어요"))
}

fn parse_permille(field: &str, value: &str) -> Result<u16, String> {
    let permille: u16 = parse_number(field, value)?;
    if permille > 1_000 {
        return Err(format!("{field}은 0~1000이어야 해요 (받은 값: {permille})"));
    }
    Ok(permille)
}

fn parse_override(text: &str) -> Result<Override, String> {
    let shape =
        || format!("`{text}`: 난이도.항목=값 꼴이어야 해요 (예: easy.give_up_permille=500)");
    let (target, value) = text.split_once('=').ok_or_else(shape)?;
    let (level, field) = target.split_once('.').ok_or_else(shape)?;
    let level = parse_level(level)?;
    let change = match field {
        "vocab_max" => Change::VocabMax(match value {
            "beginner" => Difficulty::Beginner,
            "intermediate" => Difficulty::Intermediate,
            "advanced" => Difficulty::Advanced,
            other => {
                return Err(format!(
                    "모르는 등급 `{other}` (beginner, intermediate, advanced)"
                ))
            }
        }),
        "pick" => Change::Pick(match value {
            "kind" => PickPolicy::Kind,
            "random" => PickPolicy::Random,
            "aggressive" => PickPolicy::Aggressive,
            other => return Err(format!("모르는 방식 `{other}` (kind, random, aggressive)")),
        }),
        "sample" => Change::Sample(parse_number(field, value)?),
        "min_opponent_moves" => Change::MinOpponentMoves(parse_number(field, value)?),
        "give_up_permille" => Change::GiveUpPermille(parse_permille(field, value)?),
        "dead_end_permille" => Change::DeadEndPermille(parse_permille(field, value)?),
        "think_ms_min" => Change::ThinkMsMin(parse_number(field, value)?),
        "think_ms_max" => Change::ThinkMsMax(parse_number(field, value)?),
        other => return Err(format!("모르는 항목 `{other}`")),
    };
    Ok(Override { level, change })
}

/// 사전 조회 결과를 기억해 두는 껍데기. 시뮬레이션은 같은 사전에 같은 것을 수천 번 묻는다.
///
/// 판정은 바뀌지 않는다: 안쪽 사전이 준 값을 그대로 돌려준다(실패한 조회는 기억하지 않는다).
pub struct CachedLookup<'a> {
    inner: &'a dyn WordLookup,
    words: RefCell<HashMap<String, Option<WordInfo>>>,
    counts: RefCell<Vec<(WordFilter, FirstCharCounts)>>,
    graded: RefCell<BTreeMap<Difficulty, WordList>>,
    /// (첫 글자, offset, limit) → 그 쪽의 단어
    pages: RefCell<HashMap<(char, u32, u32), WordList>>,
}

/// 사전이 돌려주는 단어 목록.
type WordList = Vec<(String, WordInfo)>;
/// 첫 글자별 허용 단어 수.
type FirstCharCounts = Vec<(char, u32)>;

impl<'a> CachedLookup<'a> {
    /// 안쪽 사전을 감싼다.
    pub fn new(inner: &'a dyn WordLookup) -> Self {
        CachedLookup {
            inner,
            words: RefCell::new(HashMap::new()),
            counts: RefCell::new(Vec::new()),
            graded: RefCell::new(BTreeMap::new()),
            pages: RefCell::new(HashMap::new()),
        }
    }
}

impl WordLookup for CachedLookup<'_> {
    fn resolve_categories(&self, ids: &[CategoryId]) -> Result<CategorySet, LookupError> {
        self.inner.resolve_categories(ids)
    }

    fn lookup(&self, word: &str) -> Result<Option<WordInfo>, LookupError> {
        if let Some(known) = self.words.borrow().get(word) {
            return Ok(*known);
        }
        let info = self.inner.lookup(word)?;
        self.words.borrow_mut().insert(word.to_string(), info);
        Ok(info)
    }

    fn count_allowed_by_first_char(
        &self,
        filter: &WordFilter,
    ) -> Result<Vec<(char, u32)>, LookupError> {
        let known = self
            .counts
            .borrow()
            .iter()
            .find(|(key, _)| key == filter)
            .map(|(_, counts)| counts.clone());
        if let Some(counts) = known {
            return Ok(counts);
        }
        let counts = self.inner.count_allowed_by_first_char(filter)?;
        self.counts.borrow_mut().push((*filter, counts.clone()));
        Ok(counts)
    }

    fn graded_words(&self, max: Difficulty) -> Result<Vec<(String, WordInfo)>, LookupError> {
        if let Some(known) = self.graded.borrow().get(&max) {
            return Ok(known.clone());
        }
        let words = self.inner.graded_words(max)?;
        self.graded.borrow_mut().insert(max, words.clone());
        Ok(words)
    }

    fn words_starting_with(
        &self,
        first: char,
        offset: u32,
        limit: u32,
    ) -> Result<Vec<(String, WordInfo)>, LookupError> {
        let key = (first, offset, limit);
        if let Some(known) = self.pages.borrow().get(&key) {
            return Ok(known.clone());
        }
        let page = self.inner.words_starting_with(first, offset, limit)?;
        self.pages.borrow_mut().insert(key, page.clone());
        Ok(page)
    }
}

/// 한 짝이 수용 기준을 넘었는가: 승수 ≥ 82.5%(1,000대결이면 825승), 무효 0.
pub fn passes(report: &SeriesReport) -> bool {
    let wins = u64::from(report.high_tally.wins);
    report.invalid() == 0
        && report.matches > 0
        && wins.saturating_mul(1_000)
            >= REQUIRED_WINS_PER_1000.saturating_mul(u64::from(report.matches))
}

/// 네 짝(또는 준 짝)을 돌린 결과.
pub struct Outcome {
    /// 표준 출력에 쓸 글(같은 인자면 글자 단위로 같다)
    pub text: String,
    /// 짝마다의 집계
    pub reports: Vec<SeriesReport>,
}

impl Outcome {
    /// 기준이 있는 짝(서로 다른 난이도)이 모두 기준을 넘었는가.
    pub fn all_pass(&self) -> bool {
        self.reports
            .iter()
            .filter(|report| report.high != report.low)
            .all(passes)
    }
}

/// 시뮬레이션을 돌리고 결과 글을 만든다. 시계를 읽지 않는다.
pub fn simulate(
    dict: &dyn WordLookup,
    dict_label: &str,
    args: &SimulateArgs,
) -> Result<Outcome, wordchain_ai::DriverError> {
    let table = args.table();
    let first = args.first_seed();
    let last = first.saturating_add(u64::from(args.matches).saturating_sub(1));
    let cached = CachedLookup::new(dict);

    let mut text = String::new();
    // String에 쓰는 것은 실패하지 않는다.
    let _ = writeln!(
        text,
        "AI 시뮬레이션 — 사전: {dict_label}, seed {first}..={last}, 짝마다 {}대결, 자리 교대",
        args.matches
    );
    let _ = writeln!(
        text,
        "조절값 표{}:",
        if args.overrides.is_empty() {
            ""
        } else {
            " (--set 적용)"
        }
    );
    for level in AiLevel::ALL {
        let _ = writeln!(
            text,
            "  {:<7} {}",
            level.name(),
            describe_params(&table.get(level))
        );
    }

    let mut reports = Vec::new();
    for (high, low) in args.pair_list() {
        let seeds = (0..args.matches).map(|index| first.saturating_add(u64::from(index)));
        let report = run_series(&cached, high, low, seeds, table)?;
        text.push_str(&describe_series(&report));
        reports.push(report);
    }
    Ok(Outcome { text, reports })
}

fn describe_params(params: &AiParams) -> String {
    let vocab = match params.vocab_max {
        Difficulty::Beginner => "beginner",
        Difficulty::Intermediate => "intermediate",
        Difficulty::Advanced => "advanced",
    };
    let pick = match params.pick {
        PickPolicy::Kind => "kind",
        PickPolicy::Random => "random",
        PickPolicy::Aggressive => "aggressive",
    };
    format!(
        "vocab_max={vocab} pick={pick} sample={} min_opponent_moves={} give_up_permille={} think_ms={}..={} dead_end_permille={}",
        params.sample,
        params.min_opponent_moves,
        params.give_up_permille,
        params.think_ms_min,
        params.think_ms_max,
        params.dead_end_permille
    )
}

/// 표시용 비율(소수 한 자리). 판정에는 쓰지 않는다 — 판정은 정수 계산([`passes`])이다.
fn ratio(part: u64, whole: u64) -> f64 {
    if whole == 0 {
        0.0
    } else {
        part as f64 / whole as f64
    }
}

/// 윌슨 구간의 95% 아래 끝(표시용).
fn wilson_lower_bound(wins: u32, matches: u32) -> f64 {
    if matches == 0 {
        return 0.0;
    }
    let z = 1.96_f64;
    let n = f64::from(matches);
    let p = f64::from(wins) / n;
    let centre = p + z * z / (2.0 * n);
    let spread = z * (p * (1.0 - p) / n + z * z / (4.0 * n * n)).sqrt();
    (centre - spread) / (1.0 + z * z / n)
}

fn describe_series(report: &SeriesReport) -> String {
    let (high, low) = (report.high.name(), report.low.name());
    let matches = u64::from(report.matches);
    let mut text = String::new();
    let _ = writeln!(
        text,
        "[{high} 대 {low}] {high} {}승 / {low} {}승 / 무효 {} (시작 단어 없음 {}, 수 상한 {}, AI 단어 거절 {})",
        report.high_tally.wins,
        report.low_tally.wins,
        report.invalid(),
        report.no_start_word,
        report.move_limit,
        report.ai_rejected
    );
    let verdict = if report.high == report.low {
        "기준 없음(자리 치우침을 보는 참고값)"
    } else if passes(report) {
        "통과"
    } else {
        "미달"
    };
    let _ = writeln!(
        text,
        "  {high}의 승률 {:.1}% (95% 하한 {:.1}%) — 기준 {:.1}% 이상·무효 0: {verdict}",
        100.0 * ratio(u64::from(report.high_tally.wins), matches),
        100.0 * wilson_lower_bound(report.high_tally.wins, report.matches),
        REQUIRED_WINS_PER_1000 as f64 / 10.0
    );
    let _ = writeln!(
        text,
        "  대결당 평균 {:.2}판, 평균 {:.2}수(수락된 단어) — {high}가 자리 0에 앉은 대결 {}",
        ratio(report.rounds, matches),
        ratio(report.words, matches),
        report.high_at_seat0
    );
    for (name, tally) in [(high, &report.high_tally), (low, &report.low_tally)] {
        text.push_str(&describe_tally(name, tally, report.rounds));
    }
    text
}

fn describe_tally(name: &str, tally: &LevelTally, rounds: u64) -> String {
    let stats = tally.stats;
    let turns = u64::from(stats.ai_moves).saturating_add(u64::from(tally.give_ups()));
    let mut text = format!(
        "  {name:<7} 단어 {}, 확률 포기 {}, 후보 없음 포기 {} (차례의 {:.1}%), 판당 평균 {:.2}번 받아침\n",
        stats.ai_moves,
        stats.ai_give_ups_by_chance,
        stats.ai_give_ups_no_candidate,
        100.0 * ratio(u64::from(stats.ai_give_ups_no_candidate), turns),
        ratio(u64::from(stats.ai_moves), rounds)
    );
    // ADR-0063 §4·§5: 한방단어로 낸 수와 그 뒤의 타격 수(한방단어를 내지 않는 난이도는 줄을 쓰지 않는다)
    if stats.ai_dead_end_moves > 0 || stats.ai_dead_end_hits > 0 {
        let _ = writeln!(
            text,
            "  {name:<7} 한방단어로 낸 수 {}, 그로 인한 타격 {}",
            stats.ai_dead_end_moves, stats.ai_dead_end_hits
        );
    }
    text
}

#[cfg(test)]
mod tests {
    use clap::Parser;

    use super::*;
    use crate::demo_dict::DemoDictionary;

    #[derive(Debug, Parser)]
    struct Harness {
        #[command(flatten)]
        args: SimulateArgs,
    }

    fn args(list: &[&str]) -> Result<SimulateArgs, clap::Error> {
        Harness::try_parse_from(std::iter::once("simulate").chain(list.iter().copied()))
            .map(|harness| harness.args)
    }

    #[test]
    fn defaults_are_the_acceptance_test() {
        let parsed = args(&[]).unwrap();
        assert_eq!(parsed.pair_list(), ACCEPTANCE_PAIRS.to_vec());
        assert_eq!(parsed.matches, 1_000);
        assert_eq!(parsed.first_seed(), 1);
        assert_eq!(parsed.table(), AiParamTable::DEFAULT);
        assert!(!parsed.check);
    }

    #[test]
    fn seed_lists_and_explicit_first_seed() {
        assert_eq!(args(&["--seeds", "confirm"]).unwrap().first_seed(), 100_001);
        assert_eq!(args(&["--seeds", "tune"]).unwrap().first_seed(), 1);
        assert_eq!(args(&["--seed-from", "77"]).unwrap().first_seed(), 77);
        assert!(args(&["--seeds", "confirm", "--seed-from", "77"]).is_err());
    }

    #[test]
    fn pairs_are_read_in_order() {
        let parsed = args(&["--pair", "hard:easy", "--pair", "normal:normal"]).unwrap();
        assert_eq!(
            parsed.pair_list(),
            vec![
                (AiLevel::Hard, AiLevel::Easy),
                (AiLevel::Normal, AiLevel::Normal)
            ]
        );
        assert!(args(&["--pair", "hard"]).is_err());
        assert!(args(&["--pair", "hard:master"]).is_err());
        assert_eq!(
            args(&["--pair", "expert:hard"]).unwrap().pair_list(),
            vec![(AiLevel::Expert, AiLevel::Hard)]
        );
    }

    #[test]
    fn set_overrides_change_only_the_named_value() {
        let parsed = args(&[
            "--set",
            "easy.give_up_permille=500",
            "--set",
            "hard.pick=random",
            "--set",
            "normal.vocab_max=advanced",
            "--set",
            "hard.sample=4",
            "--set",
            "easy.min_opponent_moves=50",
            "--set",
            "normal.think_ms_min=100",
            "--set",
            "normal.think_ms_max=200",
            "--set",
            "expert.dead_end_permille=250",
        ])
        .unwrap();
        let table = parsed.table();
        let mut expected = AiParamTable::DEFAULT;
        expected.easy.give_up_permille = 500;
        expected.easy.min_opponent_moves = 50;
        expected.hard.pick = PickPolicy::Random;
        expected.hard.sample = 4;
        expected.normal.vocab_max = Difficulty::Advanced;
        expected.normal.think_ms_min = 100;
        expected.normal.think_ms_max = 200;
        expected.expert.dead_end_permille = 250;
        assert_eq!(table, expected);
    }

    #[test]
    fn malformed_overrides_are_rejected() {
        for bad in [
            "easy.give_up_permille",
            "give_up_permille=3",
            "easy.give_up_permille=1001",
            "easy.give_up=0.5",
            "easy.pick=nice",
            "easy.vocab_max=expert",
            "master.sample=3",
            "expert.dead_end_permille=1001",
            "easy.sample=many",
        ] {
            assert!(args(&["--set", bad]).is_err(), "{bad}");
        }
    }

    /// 표 M의 M5: 같은 인자로 두 번 돌리면 출력이 글자 단위로 같다.
    #[test]
    fn same_arguments_give_the_same_text() {
        let dict = DemoDictionary::new();
        let parsed = args(&["--matches", "12", "--seed-from", "5"]).unwrap();
        let first = simulate(&dict, "시연용", &parsed).unwrap();
        let second = simulate(&dict, "시연용", &parsed).unwrap();
        assert_eq!(first.text, second.text);
        assert_eq!(first.reports, second.reports);
        assert_eq!(first.reports.len(), 4);
        assert!(first.text.contains("[expert 대 hard]"), "{}", first.text);
        assert!(first.text.contains("seed 5..=16"), "{}", first.text);
        assert!(first.text.contains("[normal 대 easy]"), "{}", first.text);
        for report in &first.reports {
            assert_eq!(report.matches, 12);
            assert_eq!(report.high_at_seat0, 6);
            assert_eq!(report.ai_rejected, 0);
        }
    }

    #[test]
    fn the_cache_returns_what_the_dictionary_returns() {
        let dict = DemoDictionary::new();
        let cached = CachedLookup::new(&dict);
        let filter = WordFilter::new(
            &wordchain_core::RuleOptions::default(),
            CategorySet::default(),
        );
        for _ in 0..2 {
            assert_eq!(cached.lookup("기차").unwrap(), dict.lookup("기차").unwrap());
            assert_eq!(cached.lookup("없는말").unwrap(), None);
            assert_eq!(
                cached.count_allowed_by_first_char(&filter).unwrap(),
                dict.count_allowed_by_first_char(&filter).unwrap()
            );
            assert_eq!(
                cached.graded_words(Difficulty::Intermediate).unwrap(),
                dict.graded_words(Difficulty::Intermediate).unwrap()
            );
            assert_eq!(
                cached.words_starting_with('차', 0, 64).unwrap(),
                dict.words_starting_with('차', 0, 64).unwrap()
            );
        }
    }

    #[test]
    fn pass_needs_825_per_1000_and_no_invalid_match() {
        let report = |wins: u32, matches: u32, no_start_word: u32| SeriesReport {
            high: AiLevel::Hard,
            low: AiLevel::Easy,
            matches,
            high_tally: LevelTally {
                wins,
                ..LevelTally::default()
            },
            low_tally: LevelTally::default(),
            no_start_word,
            move_limit: 0,
            ai_rejected: 0,
            high_at_seat0: matches / 2,
            rounds: 0,
            words: 0,
        };
        assert!(passes(&report(825, 1_000, 0)));
        assert!(!passes(&report(824, 1_000, 0)));
        assert!(!passes(&report(999, 1_000, 1)));
        assert!(passes(&report(165, 200, 0)));
        assert!(!passes(&report(164, 200, 0)));
        assert!(!passes(&report(0, 0, 0)));
    }

    #[test]
    fn wilson_lower_bound_of_825_in_1000_is_about_80_percent() {
        let bound = wilson_lower_bound(825, 1_000);
        assert!((0.800..0.802).contains(&bound), "{bound}");
        assert_eq!(wilson_lower_bound(0, 0), 0.0);
    }

    // ───────── 실제 사전으로 하는 난이도 순서 확인 (ADR-0051, 표 M) ─────────
    //
    // 실제 사전 DB는 커밋하지 않는 빌드 산출물이다(ADR-0023). 없거나 열 수 없으면 건너뛴다.
    // 결과는 결정론이다: 사전 DB나 조절값 표(`AiParamTable::DEFAULT`)가 바뀌면 승수가 달라진다.

    /// 실제 사전으로 기본 네 짝을 돌리고 짝마다 기준(82.5% 이상, 무효 0)을 넘는지 본다.
    /// 사전이 없으면 건너뛴다.
    fn assert_ordering_on_real_dict(matches: &str, seed_from: u64) {
        let path = crate::default_dict_path();
        let dict = match wordchain_dict::SqliteDictionary::open(&path) {
            Ok(dict) => dict,
            Err(error) => {
                eprintln!(
                    "건너뜀: 실제 사전 DB를 열 수 없다 ({}) — {error}",
                    path.display()
                );
                return;
            }
        };
        let seed = seed_from.to_string();
        let parsed = args(&["--matches", matches, "--seed-from", &seed]).unwrap();
        let outcome = simulate(&dict, "실제 사전", &parsed).unwrap();
        assert_eq!(outcome.reports.len(), ACCEPTANCE_PAIRS.len());
        for report in &outcome.reports {
            assert_eq!(report.invalid(), 0, "무효 대결이 있다\n{}", outcome.text);
            assert!(passes(report), "기준에 못 미친다\n{}", outcome.text);
        }
        assert!(outcome.all_pass());
    }

    /// 늘 도는 작은 확인: 짝마다 30대결(디버그 빌드에서 10초 안팎).
    #[test]
    fn real_dict_higher_level_wins_smoke() {
        assert_ordering_on_real_dict("30", TUNE_SEED_FROM);
    }

    /// 짝마다 200대결, 두 seed 목록의 앞부분.
    /// 디버그 빌드에서 2분쯤 걸려 평소에는 돌리지 않는다:
    /// `cargo test --release -p wordchain-cli -- --ignored real_dict_higher_level_wins_200`
    #[test]
    #[ignore = "느리다(디버그 빌드에서 약 2분). --release -- --ignored 로 돌린다"]
    fn real_dict_higher_level_wins_200_matches_per_pair() {
        assert_ordering_on_real_dict("200", TUNE_SEED_FROM);
        assert_ordering_on_real_dict("200", CONFIRM_SEED_FROM);
    }

    /// 수용 시험 전체(표 M의 M1~M4): 짝마다 1,000대결, seed 목록 둘, 825승 이상, 무효 0.
    /// 출시 조건 점검에서 반드시 돌린다:
    /// `cargo test --release -p wordchain-cli -- --ignored real_dict_acceptance`
    #[test]
    #[ignore = "느리다(릴리스 빌드에서 몇 분). 출시 조건 점검에서 --release -- --ignored 로 돌린다"]
    fn real_dict_acceptance_1000_matches_on_both_seed_lists() {
        assert_ordering_on_real_dict("1000", TUNE_SEED_FROM);
        assert_ordering_on_real_dict("1000", CONFIRM_SEED_FROM);
    }
}
