//! 1단계 `stage`: 원본 XML → 스테이징 SQLite (`docs/dictionary-data.md` §9.1, §10).
//!
//! - 원본 파일마다 크기·SHA-256·규칙 버전을 `source_file`에 기록한다.
//! - **사전 단위**로 비교해, 파일이 하나라도 바뀌었거나(추가·삭제 포함) 규칙 버전이 다르면 그 사전만 지우고 다시 적재한다.
//! - 예문·대역어·미디어는 읽지도 저장하지도 않는다. 뜻풀이는 카테고리 판정용으로 저장한다.

use std::collections::{BTreeMap, HashMap};
use std::fs;
use std::path::{Path, PathBuf};
use std::sync::atomic::{AtomicUsize, Ordering};
use std::sync::{mpsc, Mutex};
use std::time::Instant;

use rusqlite::{params, Connection, OptionalExtension};

use crate::error::{BuildError, IoContext, Result};
use crate::flags::Dict;
use crate::headword::normalize_headword;
use crate::parse::{parse_dict_xml, ParsedFile};
use crate::sanitize::{strip_xml_control_chars, RemovedControlChar};
use crate::util::{now_utc_rfc3339, sha256_hex};

/// 파서·정규화 규칙 버전. 파싱하는 필드, 표제어 기호 제거, 정규화 방식이 바뀌면 올린다.
/// 올리면 원본이 같아도 다음 `stage`에서 모든 사전을 다시 적재한다.
pub const STAGE_RULES_VERSION: i64 = 1;

/// 스테이징 DB 스키마 버전(테이블 구조). 다르면 스테이징 DB를 새로 만든다.
pub const STAGING_SCHEMA_VERSION: i64 = 1;

const STAGING_SCHEMA: &str = "
CREATE TABLE IF NOT EXISTS stage_meta (key TEXT PRIMARY KEY, value TEXT NOT NULL);
CREATE TABLE IF NOT EXISTS source_file (
  path TEXT PRIMARY KEY,            -- 원본 폴더 기준 상대 경로 (예: stdict/100000.xml)
  dict TEXT NOT NULL,               -- stdict | opendict | krdict
  bytes INTEGER NOT NULL,
  sha256 TEXT NOT NULL,
  source_build_date TEXT,           -- lastBuildDate / creationDate
  item_count INTEGER NOT NULL,
  entry_count INTEGER NOT NULL,     -- 새로 들어간 표제어 행 수
  sense_count INTEGER NOT NULL,     -- 새로 들어간 뜻 행 수
  duplicate_senses INTEGER NOT NULL,-- 뜻 ID가 겹쳐 버린 행 수
  control_chars_removed INTEGER NOT NULL,
  rules_version INTEGER NOT NULL,
  staged_at TEXT NOT NULL);
CREATE TABLE IF NOT EXISTS control_char (
  path TEXT NOT NULL, dict TEXT NOT NULL,
  byte_offset INTEGER NOT NULL, line INTEGER NOT NULL, byte INTEGER NOT NULL,
  PRIMARY KEY (path, byte_offset));
CREATE TABLE IF NOT EXISTS entry (
  dict TEXT NOT NULL, entry_id TEXT NOT NULL, source_path TEXT NOT NULL,
  raw_word TEXT NOT NULL,           -- 기호·동형어 번호 포함 원형
  norm TEXT,                        -- 정규화 표기 (완성형 한글이 아니면 NULL)
  norm_error TEXT,
  syllables INTEGER,
  homonym INTEGER,
  word_unit TEXT, word_type TEXT, orig_lang TEXT,
  vocab_level TEXT, sem_cat TEXT,   -- 기초사전 전용
  PRIMARY KEY (dict, entry_id));
CREATE TABLE IF NOT EXISTS sense (
  dict TEXT NOT NULL, sense_id TEXT NOT NULL, entry_id TEXT NOT NULL,
  pos TEXT, sense_type TEXT,
  cats TEXT,                        -- 전문 분야, '|'로 이음
  regions TEXT,                     -- 방언 지역, '|'로 이음
  definition TEXT,                  -- 뜻풀이 (앱 DB에는 넣지 않음)
  PRIMARY KEY (dict, sense_id));
";

const STAGING_INDEXES: &str = "
CREATE INDEX IF NOT EXISTS idx_entry_norm ON entry(norm);
CREATE INDEX IF NOT EXISTS idx_sense_entry ON sense(dict, entry_id);
";

/// `stage` 옵션.
#[derive(Debug, Clone)]
pub struct StageOptions {
    /// 원본 폴더(`stdict/`·`opendict/`·`krdict/`를 담은 폴더)
    pub raw_dir: PathBuf,
    /// 스테이징 DB 경로
    pub staging_path: PathBuf,
    /// 바뀌지 않은 사전도 모두 다시 적재
    pub force: bool,
    /// 해시·파싱 작업 스레드 수(0이면 자동)
    pub threads: usize,
}

/// 원본 파일 하나의 정보.
#[derive(Debug, Clone, PartialEq, Eq)]
pub struct SourceFileInfo {
    /// 사전 종류
    pub dict: Dict,
    /// 원본 폴더 기준 상대 경로(`/` 구분)
    pub rel_path: String,
    /// 절대 경로
    pub abs_path: PathBuf,
    /// 크기(바이트)
    pub bytes: u64,
    /// SHA-256(16진수)
    pub sha256: String,
}

/// 사전 하나의 적재 판단.
#[derive(Debug, Clone, PartialEq, Eq)]
pub enum DictStatus {
    /// 스테이징과 같다(건너뜀)
    Unchanged,
    /// 다시 적재해야 한다(이유)
    Changed(String),
}

/// 사전 하나의 `stage` 결과.
#[derive(Debug, Clone)]
pub struct DictStageResult {
    /// 사전
    pub dict: Dict,
    /// 다시 적재했으면 `true`, 건너뛰었으면 `false`
    pub loaded: bool,
    /// 적재 이유(건너뛰었으면 `None`)
    pub reason: Option<String>,
    /// 파일 수
    pub files: usize,
    /// 파일 크기 합
    pub bytes: u64,
    /// 들어간 표제어 행 수(건너뛰었으면 기존 값)
    pub entries: u64,
    /// 들어간 뜻 행 수(건너뛰었으면 기존 값)
    pub senses: u64,
    /// 지운 제어 문자 수
    pub control_chars: u64,
    /// 적재 시간(ms)
    pub elapsed_ms: u128,
}

/// `stage` 전체 결과.
#[derive(Debug, Clone)]
pub struct StageSummary {
    /// 사전별 결과(표준, 우리말샘, 기초 순)
    pub dicts: Vec<DictStageResult>,
    /// 원본 해시 계산 시간(ms)
    pub hash_ms: u128,
    /// 전체 시간(ms)
    pub total_ms: u128,
}

fn thread_count(requested: usize) -> usize {
    if requested > 0 {
        return requested;
    }
    std::thread::available_parallelism()
        .map(|n| n.get())
        .unwrap_or(4)
        .clamp(1, 8)
}

/// 스테이징 DB를 열고 스키마를 만든다. 스키마 버전이 다르면 모든 테이블을 지우고 새로 만든다.
pub fn open_staging(path: &Path) -> Result<Connection> {
    if let Some(dir) = path.parent() {
        if !dir.as_os_str().is_empty() {
            fs::create_dir_all(dir).at(dir)?;
        }
    }
    let conn = Connection::open(path)?;
    conn.execute_batch(
        "PRAGMA synchronous=OFF; PRAGMA temp_store=MEMORY; PRAGMA cache_size=-262144;",
    )?;
    let version: i64 = conn.query_row("PRAGMA user_version", [], |r| r.get(0))?;
    if version != STAGING_SCHEMA_VERSION {
        conn.execute_batch(
            "DROP TABLE IF EXISTS stage_meta; DROP TABLE IF EXISTS source_file;
             DROP TABLE IF EXISTS control_char; DROP TABLE IF EXISTS entry; DROP TABLE IF EXISTS sense;
             DROP TABLE IF EXISTS review_word; DROP TABLE IF EXISTS review_hit;",
        )?;
        conn.execute_batch(STAGING_SCHEMA)?;
        conn.execute_batch(STAGING_INDEXES)?;
        conn.pragma_update(None, "user_version", STAGING_SCHEMA_VERSION)?;
    } else {
        conn.execute_batch(STAGING_SCHEMA)?;
    }
    Ok(conn)
}

/// 원본 폴더의 XML 파일 목록을 사전별로 모은다(해시 없이). 사전 폴더가 없거나 XML이 없으면 에러.
pub fn list_raw_files(raw_dir: &Path) -> Result<Vec<(Dict, String, PathBuf)>> {
    let mut out = Vec::new();
    for dict in Dict::ALL {
        let dir = raw_dir.join(dict.as_str());
        if !dir.is_dir() {
            return Err(BuildError::MissingDict(dir));
        }
        let mut names: Vec<String> = Vec::new();
        for ent in fs::read_dir(&dir).at(&dir)? {
            let ent = ent.at(&dir)?;
            let name = ent.file_name().to_string_lossy().into_owned();
            if name.ends_with(".xml") && ent.path().is_file() {
                names.push(name);
            }
        }
        if names.is_empty() {
            return Err(BuildError::MissingDict(dir));
        }
        names.sort();
        for n in names {
            out.push((dict, format!("{}/{}", dict.as_str(), n), dir.join(&n)));
        }
    }
    Ok(out)
}

/// 파일 하나의 (크기, SHA-256) 계산 결과.
type HashResult = Result<(u64, String)>;

/// 원본 파일을 모두 읽어 크기·SHA-256을 계산한다(병렬).
pub fn scan_raw(raw_dir: &Path, threads: usize) -> Result<Vec<SourceFileInfo>> {
    let files = list_raw_files(raw_dir)?;
    let results: Mutex<Vec<Option<HashResult>>> =
        Mutex::new((0..files.len()).map(|_| None).collect());
    let next = AtomicUsize::new(0);
    std::thread::scope(|s| {
        for _ in 0..thread_count(threads).min(files.len().max(1)) {
            s.spawn(|| loop {
                let i = next.fetch_add(1, Ordering::SeqCst);
                let Some((_, _, path)) = files.get(i) else {
                    break;
                };
                let r = fs::read(path)
                    .at(path)
                    .map(|b| (u64::try_from(b.len()).unwrap_or(u64::MAX), sha256_hex(&b)));
                if let Ok(mut guard) = results.lock() {
                    if let Some(slot) = guard.get_mut(i) {
                        *slot = Some(r);
                    }
                }
            });
        }
    });
    let results = results
        .into_inner()
        .map_err(|_| BuildError::Worker("해시 결과 잠금 실패".to_string()))?;
    let mut out = Vec::with_capacity(files.len());
    for ((dict, rel, abs), r) in files.into_iter().zip(results) {
        let (bytes, sha256) =
            r.ok_or_else(|| BuildError::Worker(format!("해시 누락: {rel}")))??;
        out.push(SourceFileInfo {
            dict,
            rel_path: rel,
            abs_path: abs,
            bytes,
            sha256,
        });
    }
    Ok(out)
}

/// 스테이징에 기록된 정보와 현재 원본을 사전별로 비교한다.
pub fn compare_with_staging(
    conn: &Connection,
    scanned: &[SourceFileInfo],
) -> Result<Vec<(Dict, DictStatus)>> {
    let mut out = Vec::new();
    for dict in Dict::ALL {
        let mut stmt = conn.prepare(
            "SELECT path, bytes, sha256, rules_version FROM source_file WHERE dict=?1 ORDER BY path",
        )?;
        let stored: Vec<(String, i64, String, i64)> = stmt
            .query_map([dict.as_str()], |r| {
                Ok((r.get(0)?, r.get(1)?, r.get(2)?, r.get(3)?))
            })?
            .collect::<std::result::Result<_, _>>()?;
        let current: Vec<&SourceFileInfo> = scanned.iter().filter(|f| f.dict == dict).collect();
        let status = if stored.is_empty() {
            DictStatus::Changed("스테이징에 없음".to_string())
        } else if stored.iter().any(|s| s.3 != STAGE_RULES_VERSION) {
            DictStatus::Changed(format!(
                "파서·정규화 규칙 버전 변경(→ {STAGE_RULES_VERSION})"
            ))
        } else if stored.len() != current.len()
            || stored
                .iter()
                .zip(current.iter())
                .any(|(s, c)| s.0 != c.rel_path)
        {
            DictStatus::Changed("파일 목록 변경".to_string())
        } else if let Some((s, _)) = stored
            .iter()
            .zip(current.iter())
            .find(|(s, c)| u64::try_from(s.1).ok() != Some(c.bytes) || s.2 != c.sha256)
        {
            DictStatus::Changed(format!("파일 내용 변경: {}", s.0))
        } else {
            DictStatus::Unchanged
        };
        out.push((dict, status));
    }
    Ok(out)
}

struct FileResult {
    parsed: ParsedFile,
    removed: Vec<RemovedControlChar>,
    bytes: u64,
    sha256: String,
}

fn read_and_parse(dict: Dict, path: &Path) -> Result<FileResult> {
    let mut data = fs::read(path).at(path)?;
    let bytes = u64::try_from(data.len()).unwrap_or(u64::MAX);
    let sha256 = sha256_hex(&data);
    let removed = strip_xml_control_chars(&mut data);
    let parsed = parse_dict_xml(dict, &data, path)?;
    Ok(FileResult {
        parsed,
        removed,
        bytes,
        sha256,
    })
}

/// 1단계 전체: 원본을 훑어 바뀐 사전만 스테이징에 다시 적재한다.
pub fn stage(opts: &StageOptions) -> Result<StageSummary> {
    let t0 = Instant::now();
    let mut conn = open_staging(&opts.staging_path)?;
    let scanned = scan_raw(&opts.raw_dir, opts.threads)?;
    let hash_ms = t0.elapsed().as_millis();
    let statuses = compare_with_staging(&conn, &scanned)?;

    let mut results = Vec::new();
    let any_load = opts.force || statuses.iter().any(|(_, s)| *s != DictStatus::Unchanged);
    if any_load {
        // 대량 적재 중에는 인덱스를 지웠다가 끝에 다시 만든다.
        conn.execute_batch(
            "DROP INDEX IF EXISTS idx_entry_norm; DROP INDEX IF EXISTS idx_sense_entry;",
        )?;
    }
    for (dict, status) in statuses {
        let files: Vec<&SourceFileInfo> = scanned.iter().filter(|f| f.dict == dict).collect();
        let reason = match (&status, opts.force) {
            (DictStatus::Changed(r), _) => Some(r.clone()),
            (DictStatus::Unchanged, true) => Some("--force".to_string()),
            (DictStatus::Unchanged, false) => None,
        };
        let t = Instant::now();
        if let Some(reason) = reason {
            let (entries, senses, ctrl) = load_dict(&mut conn, dict, &files, opts.threads)?;
            results.push(DictStageResult {
                dict,
                loaded: true,
                reason: Some(reason),
                files: files.len(),
                bytes: files.iter().map(|f| f.bytes).sum(),
                entries,
                senses,
                control_chars: ctrl,
                elapsed_ms: t.elapsed().as_millis(),
            });
        } else {
            let (entries, senses, ctrl): (i64, i64, i64) = conn.query_row(
                "SELECT COALESCE(SUM(entry_count),0), COALESCE(SUM(sense_count),0),
                        COALESCE(SUM(control_chars_removed),0) FROM source_file WHERE dict=?1",
                [dict.as_str()],
                |r| Ok((r.get(0)?, r.get(1)?, r.get(2)?)),
            )?;
            results.push(DictStageResult {
                dict,
                loaded: false,
                reason: None,
                files: files.len(),
                bytes: files.iter().map(|f| f.bytes).sum(),
                entries: u64::try_from(entries).unwrap_or(0),
                senses: u64::try_from(senses).unwrap_or(0),
                control_chars: u64::try_from(ctrl).unwrap_or(0),
                elapsed_ms: t.elapsed().as_millis(),
            });
        }
    }
    conn.execute_batch(STAGING_INDEXES)?;
    if any_load {
        conn.execute_batch("ANALYZE;")?;
    }
    let tx = conn.transaction()?;
    for (k, v) in [
        ("stage_rules_version", STAGE_RULES_VERSION.to_string()),
        (
            "normalizer",
            "strip_markers(동형어 번호, '-', '^') + wordchain_hangul::normalize_word".to_string(),
        ),
        ("last_stage_at", now_utc_rfc3339()),
    ] {
        tx.execute(
            "INSERT INTO stage_meta(key, value) VALUES (?1, ?2)
             ON CONFLICT(key) DO UPDATE SET value=excluded.value",
            params![k, v],
        )?;
    }
    tx.commit()?;
    Ok(StageSummary {
        dicts: results,
        hash_ms,
        total_ms: t0.elapsed().as_millis(),
    })
}

/// 사전 하나를 지우고 다시 적재한다. 반환: (표제어 행, 뜻 행, 지운 제어 문자 수).
fn load_dict(
    conn: &mut Connection,
    dict: Dict,
    files: &[&SourceFileInfo],
    threads: usize,
) -> Result<(u64, u64, u64)> {
    let tx = conn.transaction()?;
    for table in ["sense", "entry", "source_file", "control_char"] {
        tx.execute(
            &format!("DELETE FROM {table} WHERE dict=?1"),
            [dict.as_str()],
        )?;
    }
    let staged_at = now_utc_rfc3339();
    let mut totals = (0u64, 0u64, 0u64);
    let mut writer = DictWriter::new(dict);
    let next = AtomicUsize::new(0);
    let workers = thread_count(threads).min(files.len().max(1));
    let (sender, receiver) = mpsc::sync_channel::<(usize, Result<FileResult>)>(workers);

    std::thread::scope(|s| -> Result<()> {
        // 수신기를 이 클로저로 옮겨, 에러로 일찍 끝나도 작업자가 send에서 멈추지 않게 한다.
        let receiver = receiver;
        for _ in 0..workers {
            let sender = sender.clone();
            let next = &next;
            s.spawn(move || loop {
                let i = next.fetch_add(1, Ordering::SeqCst);
                let Some(f) = files.get(i) else {
                    break;
                };
                if sender.send((i, read_and_parse(dict, &f.abs_path))).is_err() {
                    break;
                }
            });
        }
        drop(sender);
        // 파일 순서대로 적재한다(기초사전 중복 ID 번호 매기기가 결정론적이도록).
        let mut pending: BTreeMap<usize, Result<FileResult>> = BTreeMap::new();
        let mut want = 0usize;
        for (i, r) in receiver.iter() {
            pending.insert(i, r);
            while let Some(r) = pending.remove(&want) {
                let f = files
                    .get(want)
                    .ok_or_else(|| BuildError::Worker("파일 번호 오류".to_string()))?;
                let fr = match r {
                    Ok(fr) => fr,
                    Err(e) => {
                        // 남은 작업자가 멈추도록 번호를 끝으로 보낸다.
                        next.store(usize::MAX / 2, Ordering::SeqCst);
                        return Err(e);
                    }
                };
                let (e, se, c) = writer.write_file(&tx, f, fr, &staged_at)?;
                totals.0 += e;
                totals.1 += se;
                totals.2 += c;
                want += 1;
            }
        }
        if want != files.len() {
            return Err(BuildError::Worker(format!(
                "{} 파일 {}개 중 {}개만 처리됨",
                dict.as_str(),
                files.len(),
                want
            )));
        }
        Ok(())
    })?;
    tx.commit()?;
    Ok(totals)
}

struct DictWriter {
    dict: Dict,
    seen_ids: HashMap<String, u32>,
}

impl DictWriter {
    fn new(dict: Dict) -> Self {
        Self {
            dict,
            seen_ids: HashMap::new(),
        }
    }

    fn write_file(
        &mut self,
        tx: &rusqlite::Transaction<'_>,
        f: &SourceFileInfo,
        fr: FileResult,
        staged_at: &str,
    ) -> Result<(u64, u64, u64)> {
        let dict = self.dict;
        let mut ins_entry = tx.prepare_cached(
            "INSERT OR IGNORE INTO entry(dict, entry_id, source_path, raw_word, norm, norm_error,
               syllables, homonym, word_unit, word_type, orig_lang, vocab_level, sem_cat)
             VALUES (?1,?2,?3,?4,?5,?6,?7,?8,?9,?10,?11,?12,?13)",
        )?;
        let mut ins_sense = tx.prepare_cached(
            "INSERT OR IGNORE INTO sense(dict, sense_id, entry_id, pos, sense_type, cats, regions, definition)
             VALUES (?1,?2,?3,?4,?5,?6,?7,?8)",
        )?;
        let mut entries = 0u64;
        let mut senses = 0u64;
        let mut dups = 0u64;
        for en in fr.parsed.entries {
            let mut entry_id = en.entry_id.clone();
            if dict == Dict::Krdict {
                // 속담·관용구 하위 항목이 같은 id를 쓴다 → 두 번째부터 `~n`을 붙인다.
                let n = self.seen_ids.entry(en.entry_id.clone()).or_insert(0);
                if *n > 0 {
                    entry_id = format!("{}~{}", en.entry_id, n);
                }
                *n += 1;
            }
            if entry_id.is_empty() {
                entry_id = format!("{}#{}", f.rel_path, entries + dups);
            }
            let hw = normalize_headword(&en.raw_word, dict);
            let homonym = if dict == Dict::Krdict {
                en.homonym_attr
            } else {
                hw.homonym
            };
            entries += u64::try_from(ins_entry.execute(params![
                dict.as_str(),
                entry_id,
                f.rel_path,
                en.raw_word,
                hw.norm,
                hw.error,
                hw.syllables,
                homonym,
                en.word_unit,
                en.word_type,
                en.orig_lang,
                en.vocab_level,
                en.sem_cat
            ])?)
            .unwrap_or(0);
            for (i, s) in en.senses.into_iter().enumerate() {
                let sense_id = match (dict, s.sense_id.is_empty()) {
                    (_, true) => format!("{entry_id}#{i}"),
                    (Dict::Krdict, false) => format!("{entry_id}/{}", s.sense_id),
                    _ => s.sense_id,
                };
                let cats = if s.cats.is_empty() {
                    None
                } else {
                    Some(s.cats.join("|"))
                };
                let regions = if s.regions.is_empty() {
                    None
                } else {
                    Some(s.regions.join("|"))
                };
                let n = ins_sense.execute(params![
                    dict.as_str(),
                    sense_id,
                    entry_id,
                    s.pos,
                    s.sense_type,
                    cats,
                    regions,
                    s.definition
                ])?;
                if n == 0 {
                    dups += 1;
                } else {
                    senses += 1;
                }
            }
        }
        let mut ins_ctrl = tx.prepare_cached(
            "INSERT OR IGNORE INTO control_char(path, dict, byte_offset, line, byte) VALUES (?1,?2,?3,?4,?5)",
        )?;
        for r in &fr.removed {
            ins_ctrl.execute(params![
                f.rel_path,
                dict.as_str(),
                i64::try_from(r.byte_offset).unwrap_or(i64::MAX),
                i64::try_from(r.line).unwrap_or(i64::MAX),
                i64::from(r.byte)
            ])?;
        }
        let ctrl = u64::try_from(fr.removed.len()).unwrap_or(0);
        tx.execute(
            "INSERT INTO source_file(path, dict, bytes, sha256, source_build_date, item_count,
               entry_count, sense_count, duplicate_senses, control_chars_removed, rules_version, staged_at)
             VALUES (?1,?2,?3,?4,?5,?6,?7,?8,?9,?10,?11,?12)",
            params![
                f.rel_path,
                dict.as_str(),
                i64::try_from(fr.bytes).unwrap_or(i64::MAX),
                fr.sha256,
                fr.parsed.build_date,
                i64::try_from(fr.parsed.item_count).unwrap_or(i64::MAX),
                i64::try_from(entries).unwrap_or(i64::MAX),
                i64::try_from(senses).unwrap_or(i64::MAX),
                i64::try_from(dups).unwrap_or(i64::MAX),
                i64::try_from(ctrl).unwrap_or(i64::MAX),
                STAGE_RULES_VERSION,
                staged_at
            ],
        )?;
        Ok((entries, senses, ctrl))
    }
}

/// 원본과 스테이징을 비교만 한다(`status` 명령, `app`의 낡은 스테이징 검사).
pub fn status(
    raw_dir: &Path,
    staging_path: &Path,
    threads: usize,
) -> Result<Vec<(Dict, DictStatus)>> {
    let conn = open_staging(staging_path)?;
    let scanned = scan_raw(raw_dir, threads)?;
    compare_with_staging(&conn, &scanned)
}

/// 스테이징 메타 값 하나를 읽는다.
pub fn stage_meta(conn: &Connection, key: &str) -> Result<Option<String>> {
    Ok(conn
        .query_row("SELECT value FROM stage_meta WHERE key=?1", [key], |r| {
            r.get(0)
        })
        .optional()?)
}
