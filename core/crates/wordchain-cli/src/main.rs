//! 끝말잇기 배틀 터미널 대결.
//!
//! ```text
//! cargo run -p wordchain-cli -- --seed 42          # 2인 핫시트 대결
//! cargo run -p wordchain-cli -- --seed 42 --json   # 원본 이벤트 기록(JSON)도 함께 출력
//! cargo run -p wordchain-cli -- --dict PATH        # 다른 위치의 사전 DB(words.sqlite)
//! cargo run -p wordchain-cli -- --demo             # 사전 DB 없이 내장 표본 사전으로
//! cargo run --release -p wordchain-cli -- simulate # AI끼리의 대결로 난이도 승률 확인 (ADR-0051)
//! ```
//!
//! 기본으로 실제 사전(SQLite, `wordchain-dict`)을 연다. 기본 위치는 `core` 폴더 기준
//! `data/build/dict/words.sqlite`다. 내장된 **시연용 표본 사전**은 `--demo`를 줄 때만 쓴다.

#![forbid(unsafe_code)]

mod demo_dict;
#[cfg(test)]
mod real_dict_tests;
mod render;
mod session;
mod simulate;

use std::io::{self, Write};
use std::path::{Path, PathBuf};
use std::process::ExitCode;
use std::time::Instant;

use clap::{Parser, Subcommand};
use wordchain_core::{MatchConfig, WordLookup, DEFAULT_HITS_TO_WIN};
use wordchain_dict::SqliteDictionary;

use crate::demo_dict::DemoDictionary;
use crate::session::{CliError, Clock, Session};
use crate::simulate::SimulateArgs;

/// 하위 명령. 주지 않으면 2인 대결이다.
#[derive(Debug, Subcommand)]
enum Mode {
    /// AI끼리 대결을 돌려 난이도 사이의 승률을 잰다 (ADR-0051)
    Simulate(SimulateArgs),
}

/// 끝말잇기 배틀 — 터미널 2인 대결
#[derive(Debug, Parser)]
#[command(
    name = "wordchain-cli",
    version,
    about,
    args_conflicts_with_subcommands = true
)]
struct Args {
    #[command(subcommand)]
    mode: Option<Mode>,

    /// 난수 seed (같은 seed면 같은 선공·시작 단어)
    #[arg(long, default_value_t = 42)]
    seed: u64,

    /// 사람이 읽는 안내와 함께 원본 이벤트 기록(JSON 한 줄씩)도 출력한다
    #[arg(long)]
    json: bool,

    /// 승리에 필요한 공격 성공 횟수 (1~9)
    #[arg(long, default_value_t = DEFAULT_HITS_TO_WIN)]
    hits_to_win: u8,

    /// 한방단어(이을 단어가 없는 단어)를 금지한다
    #[arg(long)]
    no_dead_end: bool,

    /// 사전 DB(words.sqlite) 경로 [기본값: core 폴더 기준 data/build/dict/words.sqlite]
    #[arg(long, value_name = "PATH", conflicts_with = "demo")]
    dict: Option<PathBuf>,

    /// 실제 사전 대신 내장된 시연용 표본 사전을 쓴다(국립국어원 사전의 판정이 아니다)
    #[arg(long)]
    demo: bool,
}

/// `--dict`를 주지 않았을 때의 사전 DB 위치(`core` 폴더 기준).
pub(crate) const DEFAULT_DICT_PATH: &str = "data/build/dict/words.sqlite";

/// 기본 사전 DB의 경로. `core` 폴더(이 크레이트의 두 단계 위)를 기준으로 하므로
/// 어느 폴더에서 실행해도 같은 파일을 가리킨다. 이 도구는 개발 PC에서만 쓴다(앱에 들어가지 않는다).
pub(crate) fn default_dict_path() -> PathBuf {
    Path::new(env!("CARGO_MANIFEST_DIR"))
        .join("../..")
        .join(DEFAULT_DICT_PATH)
}

/// 이번 실행에서 쓸 사전과, 첫 줄에 보여 줄 설명.
fn open_dictionary(args: &Args) -> Result<(Box<dyn WordLookup>, String), CliError> {
    if args.demo {
        let dict = DemoDictionary::new();
        let label = format!("시연용 사전: 단어 {}개 — 실제 사전이 아니에요", dict.len());
        return Ok((Box::new(dict), label));
    }
    let (dict, shown) = open_sqlite(args.dict.as_deref())?;
    Ok((Box::new(dict), format!("사전: {shown}")))
}

/// 실제 사전 DB를 연다. `path`가 없으면 기본 위치다. 함께 돌려주는 글은 화면에 보일 경로다.
fn open_sqlite(path: Option<&Path>) -> Result<(SqliteDictionary, String), CliError> {
    let resolved = path.map_or_else(default_dict_path, Path::to_path_buf);
    let dict = SqliteDictionary::open(&resolved).map_err(|source| CliError::DictOpen {
        path: resolved.display().to_string(),
        source,
    })?;
    let shown = path.map_or_else(
        || DEFAULT_DICT_PATH.to_string(),
        |p| p.display().to_string(),
    );
    Ok((dict, shown))
}

/// `simulate`: AI끼리의 대결을 돌려 결과를 쓴다. 걸린 시간은 표준 오류로만 쓴다
/// (표준 출력은 같은 인자면 글자 단위로 같아야 한다 — 표 M의 M5).
fn run_simulate(args: &SimulateArgs) -> Result<(), CliError> {
    let (dict, shown) = open_sqlite(args.dict.as_deref())?;
    let started = Instant::now();
    let outcome = simulate::simulate(&dict, &shown, args)?;
    let elapsed = started.elapsed();
    io::stdout().lock().write_all(outcome.text.as_bytes())?;
    eprintln!("걸린 시간: {:.1}초", elapsed.as_secs_f64());
    if args.check && !outcome.all_pass() {
        return Err(CliError::AcceptanceFailed);
    }
    Ok(())
}

/// 실제 시계. 시계는 CLI에서만 읽는다(엔진은 `Tick`으로만 시간을 안다).
struct WallClock(Instant);

impl Clock for WallClock {
    fn restart(&mut self) {
        self.0 = Instant::now();
    }

    fn elapsed_ms(&mut self) -> u32 {
        u32::try_from(self.0.elapsed().as_millis()).unwrap_or(u32::MAX)
    }
}

fn run(args: Args) -> Result<(), CliError> {
    if let Some(Mode::Simulate(simulate_args)) = &args.mode {
        return run_simulate(simulate_args);
    }
    let (dict, label) = open_dictionary(&args)?;
    let mut config = MatchConfig::new(args.seed);
    config.hits_to_win = args.hits_to_win;
    config.rules.allow_dead_end_words = !args.no_dead_end;

    let stdout = io::stdout();
    let mut out = stdout.lock();
    writeln!(out, "끝말잇기 배틀 ({label})")?;
    let stdin = io::stdin();
    let mut input = stdin.lock();
    let mut clock = WallClock(Instant::now());
    Session::new(dict.as_ref(), out, args.json).run(config, &mut input, &mut clock)
}

fn main() -> ExitCode {
    match run(Args::parse()) {
        Ok(()) => ExitCode::SUCCESS,
        Err(error) => {
            eprintln!("{error}");
            ExitCode::FAILURE
        }
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    fn args(list: &[&str]) -> Result<Args, clap::Error> {
        Args::try_parse_from(std::iter::once("wordchain-cli").chain(list.iter().copied()))
    }

    #[test]
    fn demo_flag_uses_the_sample_dictionary() {
        let (dict, label) = open_dictionary(&args(&["--demo"]).unwrap()).unwrap();
        assert!(label.contains("시연용 사전"));
        assert!(dict.lookup("기차").unwrap().is_some());
    }

    #[test]
    fn simulate_is_a_subcommand_with_its_own_options() {
        let parsed = args(&[
            "simulate",
            "--pair",
            "hard:easy",
            "--matches",
            "50",
            "--check",
        ])
        .unwrap();
        let Some(Mode::Simulate(simulate)) = parsed.mode else {
            panic!("simulate로 읽히지 않았다");
        };
        assert_eq!(simulate.matches, 50);
        assert!(simulate.check);
        // 하위 명령이 없으면 지금처럼 2인 대결이다.
        assert!(args(&["--seed", "7"]).unwrap().mode.is_none());
        // 2인 대결의 옵션과 섞어 쓸 수 없다.
        assert!(args(&["--demo", "simulate"]).is_err());
    }

    #[test]
    fn simulate_with_a_missing_dictionary_is_the_same_friendly_error() {
        let parsed = args(&["simulate", "--dict", "/no/such/dir/words.sqlite"]).unwrap();
        assert!(matches!(run(parsed), Err(CliError::DictOpen { .. })));
    }

    #[test]
    fn demo_and_dict_cannot_be_combined() {
        assert!(args(&["--demo", "--dict", "x.sqlite"]).is_err());
    }

    #[test]
    fn a_missing_dictionary_is_a_friendly_error_not_a_fallback_to_the_sample() {
        let parsed = args(&["--dict", "/no/such/dir/words.sqlite"]).unwrap();
        let Err(error) = open_dictionary(&parsed) else {
            panic!("없는 사전이 열렸다");
        };
        let message = error.to_string();
        assert!(matches!(error, CliError::DictOpen { .. }));
        assert!(message.contains("/no/such/dir/words.sqlite"), "{message}");
        assert!(message.contains("--demo"), "{message}");
    }

    #[test]
    fn default_dictionary_path_is_relative_to_the_core_folder() {
        let path = default_dict_path();
        assert!(path.ends_with(DEFAULT_DICT_PATH));
        // core 폴더에는 작업 공간의 Cargo.toml이 있다.
        let core = path.ancestors().nth(4).unwrap();
        assert!(core.join("Cargo.toml").is_file(), "{}", core.display());
    }
}
