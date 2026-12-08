//! `dict-builder` 명령줄. 사용법은 `docs/dictionary-data.md` §10.5.

#![forbid(unsafe_code)]

use std::path::PathBuf;
use std::process::ExitCode;

use clap::{Parser, Subcommand};
use dict_builder::app::{build_app, AppOptions, AppSummary};
use dict_builder::staging::{self, DictStatus, StageOptions, StageSummary};
use dict_builder::util;

/// 국립국어원 사전 XML → 스테이징 SQLite → 앱 단어 DB
#[derive(Parser)]
#[command(name = "dict-builder", version)]
struct Cli {
    #[command(subcommand)]
    cmd: Cmd,
}

#[derive(clap::Args, Clone)]
struct StageArgs {
    /// 원본 폴더 (stdict/, opendict/, krdict/ 포함). 기본: core/data/raw/korean-dict-nikl-master
    #[arg(long)]
    raw: Option<PathBuf>,
    /// 스테이징 DB. 기본: core/data/staging/staging.db
    #[arg(long)]
    staging: Option<PathBuf>,
    /// 바뀌지 않은 사전도 모두 다시 적재
    #[arg(long)]
    force: bool,
    /// 작업 스레드 수 (0 = 자동, 최대 8)
    #[arg(long, default_value_t = 0)]
    threads: usize,
}

#[derive(clap::Args, Clone)]
struct AppArgs {
    /// 출력 폴더. 기본: core/data/build/dict
    #[arg(long)]
    out: Option<PathBuf>,
    /// 규칙·수작업 목록 폴더. 기본: core/tools/dict-builder/lists
    #[arg(long)]
    lists: Option<PathBuf>,
    /// 빌드 리포트 경로(앱 번들 밖). 기본: core/data/build/report/build_report.json
    #[arg(long)]
    report: Option<PathBuf>,
    /// 원본이 스테이징과 달라도 계속
    #[arg(long)]
    allow_stale: bool,
    /// 원본과 스테이징 비교(해시 계산)를 건너뜀
    #[arg(long)]
    skip_raw_check: bool,
    /// 사람 검토용 텍스트 파일 폴더(부적절한 단어 포함 — 저장소 밖 경로를 쓴다). 없으면 만들지 않음
    #[arg(long)]
    review_dir: Option<PathBuf>,
    /// 차이 리포트의 고정 비교 기준 DB. 기본: core/data/build/baseline/words.sqlite (없으면 직전 DB로 만든다)
    #[arg(long)]
    baseline: Option<PathBuf>,
    /// 빌드가 끝나면 새 DB를 기준 DB로 복사(검토를 마쳐 기준을 옮길 때만)
    #[arg(long)]
    update_baseline: bool,
}

#[derive(Subcommand)]
enum Cmd {
    /// 1단계: 원본 XML → 스테이징 DB (바뀐 사전만 다시 적재)
    Stage(StageArgs),
    /// 2단계: 스테이징 DB → words.sqlite + manifest.json + DATA_LICENSE.txt + 빌드 리포트
    App {
        #[command(flatten)]
        stage: StageArgs,
        #[command(flatten)]
        app: AppArgs,
    },
    /// stage + app 한 번에 (원본을 새로 받았을 때)
    All {
        #[command(flatten)]
        stage: StageArgs,
        #[command(flatten)]
        app: AppArgs,
    },
    /// 원본과 스테이징 비교만 (적재하지 않음)
    Status(StageArgs),
}

fn stage_opts(a: &StageArgs) -> StageOptions {
    StageOptions {
        raw_dir: a.raw.clone().unwrap_or_else(util::default_raw_dir),
        staging_path: a.staging.clone().unwrap_or_else(util::default_staging_path),
        force: a.force,
        threads: a.threads,
    }
}

fn app_opts(s: &StageArgs, a: &AppArgs) -> AppOptions {
    let so = stage_opts(s);
    AppOptions {
        staging_path: so.staging_path,
        out_dir: a.out.clone().unwrap_or_else(util::default_out_dir),
        lists_dir: a.lists.clone().unwrap_or_else(util::default_lists_dir),
        report_path: Some(a.report.clone().unwrap_or_else(util::default_report_path)),
        raw_dir: if a.skip_raw_check {
            None
        } else {
            Some(so.raw_dir)
        },
        allow_stale: a.allow_stale,
        threads: s.threads,
        review_dir: a.review_dir.clone(),
        baseline_path: Some(
            a.baseline
                .clone()
                .unwrap_or_else(util::default_baseline_path),
        ),
        update_baseline: a.update_baseline,
    }
}

fn print_stage(s: &StageSummary) {
    println!("[stage] 원본 해시 {} ms", s.hash_ms);
    for d in &s.dicts {
        println!(
            "[stage] {:<8} {} 파일 {:>3}개 {:>13} B  표제어 {:>9}  뜻 {:>9}  제어문자 {:>3}  {} ms{}",
            d.dict.as_str(),
            if d.loaded { "적재  " } else { "건너뜀" },
            d.files,
            d.bytes,
            d.entries,
            d.senses,
            d.control_chars,
            d.elapsed_ms,
            d.reason.as_deref().map(|r| format!("  ({r})")).unwrap_or_default()
        );
    }
    println!("[stage] 전체 {} ms", s.total_ms);
}

fn print_app(s: &AppSummary) {
    println!("[app] {}", s.raw_check);
    println!(
        "[app] {} ({} B, sha256 {})",
        s.db_path.display(),
        s.db_bytes,
        s.db_sha256
    );
    println!(
        "[app] 행 {}  명사(낼 수 있음) {}  기본 허용 {}",
        s.rows, s.playable, s.default_allowed
    );
    for (k, v) in &s.category_counts {
        println!("[app]   카테고리 {k:<12} {v}");
    }
    println!(
        "[app] 최대 음절 수 {} (낼 수 있는 명사 {}), 첫 글자 요약 표 {}행",
        s.max_syllables.0, s.max_syllables.1, s.summary_rows
    );
    if let Some(p) = &s.report_path {
        println!("[app] 리포트 {}", p.display());
    }
    for f in &s.review_files {
        println!("[app] 검토 파일 {}", f.display());
    }
    let t: Vec<String> = s
        .timings_ms
        .iter()
        .map(|(k, v)| format!("{k}={v}ms"))
        .collect();
    println!("[app] 시간 {}", t.join(" "));
}

fn run(cli: Cli) -> dict_builder::Result<()> {
    match cli.cmd {
        Cmd::Stage(a) => print_stage(&staging::stage(&stage_opts(&a))?),
        Cmd::App { stage, app } => print_app(&build_app(&app_opts(&stage, &app))?),
        Cmd::All { stage, app } => {
            print_stage(&staging::stage(&stage_opts(&stage))?);
            let mut o = app_opts(&stage, &app);
            o.raw_dir = None; // 방금 적재했으므로 다시 해시하지 않는다
            print_app(&build_app(&o)?);
        }
        Cmd::Status(a) => {
            let o = stage_opts(&a);
            for (d, st) in staging::status(&o.raw_dir, &o.staging_path, o.threads)? {
                match st {
                    DictStatus::Unchanged => println!("{:<8} 변경 없음", d.as_str()),
                    DictStatus::Changed(r) => println!("{:<8} 다시 적재 필요: {r}", d.as_str()),
                }
            }
        }
    }
    Ok(())
}

fn main() -> ExitCode {
    match run(Cli::parse()) {
        Ok(()) => ExitCode::SUCCESS,
        Err(e) => {
            eprintln!("오류: {e}");
            ExitCode::FAILURE
        }
    }
}
