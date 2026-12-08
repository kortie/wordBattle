//! 2단계 `app`: 스테이징 DB → 앱 DB(`words.sqlite`) + `manifest.json` + `DATA_LICENSE.txt` + 빌드 리포트.
//!
//! 병합 규칙은 `docs/dictionary-data.md` §9.3, 카테고리 규칙은 `docs/categories.md`가 기준이다.
//! 같은 입력(스테이징 내용 + 규칙 파일)이면 `words.sqlite`는 **바이트 단위로 같다**:
//! 행은 표기 순으로 정렬해 넣고, DB 안에는 빌드 시각을 넣지 않으며, 마지막에 `VACUUM INTO`로 새 파일을 쓴다.

use std::collections::{BTreeMap, BTreeSet, HashMap};
use std::fs;
use std::path::{Path, PathBuf};
use std::time::Instant;

use rusqlite::{params, Connection, OpenFlags};
use serde_json::{json, Value};

use crate::error::{BuildError, IoContext, Result};
use crate::flags::*;
use crate::report;
use crate::rules::{DomainMode, Rules};
use crate::staging::{self, DictStatus, STAGE_RULES_VERSION};
use crate::util::{now_utc_rfc3339, sha256_hex};

/// 앱 DB 스키마 버전(`PRAGMA user_version`, `meta.schema_version`). 열·비트 의미가 바뀌면 올린다.
///
/// - 1: 첫 판(2026-12-04)
/// - 2: `words.safe_without_allowlist` 열과 `first_char_summary` 표 추가(2026-12-04, architecture §5.6 D9·D13)
/// - 3: 인덱스 `idx_words_first` 제거(2026-12-04, D10·D17 — 런타임 조회는 기본 키·`idx_words_graded`·요약 표만 쓰고,
///   측정에서 조회·대결 시작·첫 글자 범위 조회가 나빠지지 않았다. DB 약 13 MB 감소)
pub const APP_SCHEMA_VERSION: i64 = 3;

/// 앱 DB의 `PRAGMA application_id` ("WCDB").
pub const APP_APPLICATION_ID: i64 = 0x5743_4442;

/// 앱 DB 파일 이름
pub const DB_FILE: &str = "words.sqlite";
/// manifest 파일 이름
pub const MANIFEST_FILE: &str = "manifest.json";
/// 라이선스 고지 파일 이름
pub const LICENSE_FILE: &str = "DATA_LICENSE.txt";

/// 라이선스 고지 원문. 루트 `THIRD_PARTY_NOTICES.md`를 컴파일 때 그대로 넣는다(내용이 항상 같도록).
pub const NOTICES: &str = include_str!("../../../../THIRD_PARTY_NOTICES.md");

/// 앱 DB 스키마. `first_char`·`last_char`·`syllables`는 저장하지 않는 계산 열이다.
///
/// `first_char_summary`는 `words`를 `(첫 글자, pos_flags, usage_flags, categories)`로 묶은 행 수다.
/// 런타임은 대결 시작 때 이 표만 읽어 "첫 글자 → 허용 단어 수"를 만든다(architecture §5.4 추천안 (가)).
pub const APP_SCHEMA: &str = "
CREATE TABLE words (
  word         TEXT NOT NULL PRIMARY KEY,  -- NFC 정규화 표기 (2음절 이상 완성형 한글)
  pos_flags    INTEGER NOT NULL,           -- 품사 비트 (docs/dictionary-data.md §9.2)
  usage_flags  INTEGER NOT NULL,           -- 어휘 구분 비트
  source_flags INTEGER NOT NULL,           -- 출처 비트: 표준 1 / 우리말샘 2 / 기초 4
  categories   INTEGER NOT NULL,           -- 카테고리 비트 (docs/categories.md)
  difficulty   INTEGER,                    -- 기초사전 등급: 초급 1 / 중급 2 / 고급 3
  safe_without_allowlist INTEGER NOT NULL, -- 1: allowlist·원어 구분 규칙 적용 전에도 안전 5종 비트가 0 (시작 단어·AI 풀 조건)
  first_char   TEXT GENERATED ALWAYS AS (substr(word, 1, 1)) VIRTUAL,
  last_char    TEXT GENERATED ALWAYS AS (substr(word, -1, 1)) VIRTUAL,
  syllables    INTEGER GENERATED ALWAYS AS (length(word)) VIRTUAL
) WITHOUT ROWID;
-- 첫 글자로 시작하는 단어 목록은 기본 키 범위 조회(word >= '가' AND word < '각')로 얻는다. 첫 글자 인덱스는 두지 않는다(스키마 3).
-- 등급 단어(시작 단어 후보) 전용 부분 덮개 인덱스: 기초사전 등급이 있는 약 2.6만 행만, 표기 순.
-- 런타임 graded_words가 표 전체(13 MB)를 훑지 않게 한다(wordchain-dict, 실측 235 ms → 약 10 ms).
CREATE INDEX idx_words_graded ON words(word, difficulty, pos_flags, usage_flags, source_flags, categories, safe_without_allowlist)
  WHERE difficulty IS NOT NULL;
CREATE TABLE first_char_summary (
  first_char   TEXT NOT NULL,              -- 첫 음절 (wordchain_hangul::first_syllable)
  pos_flags    INTEGER NOT NULL,
  usage_flags  INTEGER NOT NULL,
  categories   INTEGER NOT NULL,
  word_count   INTEGER NOT NULL,           -- 이 조합의 words 행 수
  PRIMARY KEY (first_char, pos_flags, usage_flags, categories)
) WITHOUT ROWID;
CREATE TABLE meta (key TEXT NOT NULL PRIMARY KEY, value TEXT NOT NULL) WITHOUT ROWID;
";

/// `app` 옵션.
#[derive(Debug, Clone)]
pub struct AppOptions {
    /// 스테이징 DB
    pub staging_path: PathBuf,
    /// 출력 폴더(`words.sqlite`, `manifest.json`, `DATA_LICENSE.txt`)
    pub out_dir: PathBuf,
    /// 규칙·수작업 목록 폴더
    pub lists_dir: PathBuf,
    /// 빌드 리포트 경로(앱 번들 밖). `None`이면 만들지 않는다.
    pub report_path: Option<PathBuf>,
    /// 낡은 스테이징 검사용 원본 폴더. `None`이거나 폴더가 없으면 검사하지 않는다.
    pub raw_dir: Option<PathBuf>,
    /// 원본과 스테이징이 달라도 계속
    pub allow_stale: bool,
    /// 해시 계산 스레드 수(0이면 자동)
    pub threads: usize,
    /// 사람 검토용 텍스트 파일을 쓸 폴더(저장소 밖 권장). `None`이면 쓰지 않는다.
    pub review_dir: Option<PathBuf>,
    /// 차이 리포트의 고정 비교 기준 DB(`diff_from_baseline`). 빌드가 덮어쓰지 않는다.
    /// 파일이 없고 출력 폴더에 이전 DB가 있으면, 덮어쓰기 전에 그 이전 DB를 여기로 복사해 기준으로 삼는다.
    /// `None`이면 기준 비교를 하지 않는다.
    pub baseline_path: Option<PathBuf>,
    /// `true`면 빌드가 끝난 뒤 새 DB를 기준 DB로 복사한다(검토가 끝나 기준을 옮길 때만).
    pub update_baseline: bool,
}

/// 앱 DB 한 행.
#[derive(Debug, Clone, PartialEq, Eq)]
pub struct WordRow {
    /// 정규화 표기
    pub word: String,
    /// 품사 비트
    pub pos_flags: u32,
    /// 어휘 구분 비트
    pub usage_flags: u32,
    /// 출처 비트
    pub source_flags: u32,
    /// 카테고리 비트
    pub categories: u32,
    /// 난이도
    pub difficulty: Option<u8>,
    /// allowlist·원어 구분 규칙(B안)으로 풀리기 **전에도** 안전 5종 비트가 0이었는가
    /// (시작 단어·AI 단어 풀은 이 값이 참인 단어만 쓴다, architecture §5.5).
    pub safe_without_allowlist: bool,
}

impl WordRow {
    /// 낼 수 있는 명사(일반 명사·지명·복합 품사 명사)인지
    pub fn is_playable(&self) -> bool {
        self.pos_flags & POS_PLAYABLE != 0
    }

    /// 기본 설정(어휘 구분 스위치 모두 ON, 안전 프리셋 적용)에서 허용되는지
    pub fn is_default_allowed(&self) -> bool {
        self.is_playable()
            && self.usage_flags & USAGE_ALL != 0
            && self.categories & CAT_SAFETY_MASK == 0
    }
}

/// 카테고리 판정 근거 하나(스테이징 `review_hit`에 기록).
#[derive(Debug, Clone, PartialEq, Eq, PartialOrd, Ord)]
pub struct Hit {
    /// 부여한(ALLOW면 뺀) 카테고리 비트
    pub categories: u32,
    /// 규칙 ID (`P-…`, `D-…`, `R-REF-…`, `DENY`, `DENY-CONTAINS`, `ALLOW`)
    pub rule_id: String,
    /// 근거가 된 사전 (`stdict` 등, 목록·상속이면 빈 문자열)
    pub dict: String,
    /// 근거가 된 뜻 ID 또는 상세(참조어, 목록 줄 번호)
    pub detail: String,
}

/// 뜻풀이 패턴에 걸린 뜻 하나(원어 구분 규칙 판정용).
#[derive(Debug, Clone, PartialEq, Eq)]
pub struct PatternSense {
    /// 사전
    pub dict: Dict,
    /// 뜻 ID
    pub sense_id: String,
    /// 그 뜻이 속한 표제어의 원어(정규화, [`normalize_origin`]). 없으면 `None`
    pub origin: Option<String>,
    /// 그 뜻에서 걸린 패턴 비트의 합
    pub categories: u32,
}

/// 원어 표기를 비교용으로 정규화한다: 공백, 구분 기호(`+`·`-`·`^`·`·`·`|`), 표지(`←`·`▽`·`▼`)를 빼고 소문자로 바꾼다.
/// 빈 값이거나, 문자 참조·태그(`&`, `<`)가 들어 있어 비교를 믿을 수 없으면 `None`(원어 정보 없음으로 취급 → 합집합 유지).
/// 대체 표기는 `/`로 이어진 채 남는다([`origin_alternatives`]로 나눈다).
///
/// 표준국어대사전은 `市內+bus`, 한국어기초사전은 `市內bus`처럼 적으므로 기호를 빼고 비교한다.
///
/// ```
/// use dict_builder::app::normalize_origin;
/// assert_eq!(normalize_origin("市內+bus").as_deref(), Some("市內bus"));
/// assert_eq!(normalize_origin(" 歌手 ").as_deref(), Some("歌手"));
/// assert_eq!(normalize_origin("▼←White shirt").as_deref(), Some("whiteshirt"));
/// assert_eq!(normalize_origin("開<equ>&#x9396;</equ>"), None);
/// assert_eq!(normalize_origin(" + "), None);
/// ```
pub fn normalize_origin(raw: &str) -> Option<String> {
    if raw.contains('&') || raw.contains('<') {
        return None;
    }
    let n: String = raw
        .chars()
        .filter(|c| {
            !c.is_whitespace() && !matches!(c, '+' | '-' | '^' | '·' | '|' | '←' | '▽' | '▼')
        })
        .flat_map(char::to_lowercase)
        .collect();
    if n.split('/').all(str::is_empty) {
        None
    } else {
        Some(n)
    }
}

/// 정규화한 원어의 대체 표기들(`伽倻/伽耶/加耶` → 세 개).
///
/// ```
/// use dict_builder::app::origin_alternatives;
/// assert_eq!(origin_alternatives("伽倻/伽耶").collect::<Vec<_>>(), vec!["伽倻", "伽耶"]);
/// ```
pub fn origin_alternatives(origin: &str) -> impl Iterator<Item = &str> {
    origin.split('/').filter(|s| !s.is_empty())
}

/// 표기 하나에 모은 정보.
#[derive(Debug, Default, Clone)]
pub struct WordAgg {
    /// 단어 단위(단어/어휘) 표제어가 있다
    pub has_word_unit: bool,
    /// 음절 수
    pub syllables: u32,
    /// 품사 비트
    pub pos: u32,
    play_usage: u32,
    play_source: u32,
    all_usage: u32,
    all_source: u32,
    /// 난이도(기초 등급 최솟값)
    pub difficulty: Option<u8>,
    play_senses: u32,
    /// 자기 뜻풀이로 안전 패턴에 걸린 명사 뜻의 수
    pub play_senses_safety_hit: u32,
    domain_all_matched: Vec<u32>,
    /// 뜻풀이 패턴으로 받은 비트
    pub bits_pattern: u32,
    /// 낼 수 있는 명사가 아닌 뜻에서만 받은 안전 비트 확인용
    pub bits_pattern_from_playable: u32,
    /// 전문 분야 규칙으로 받은 비트
    pub bits_domain: u32,
    /// denylist로 받은 비트
    pub bits_deny: u32,
    /// 참조어 상속으로 받은 비트
    pub bits_ref: u32,
    /// allowlist로 뺀 비트
    pub bits_allowed: u32,
    /// 최종 카테고리 비트
    pub categories: u32,
    /// 참조어(규칙 번호, 정규화 표기)
    pub refs: Vec<(usize, String)>,
    /// 참조어 정의("‘X’의 방언" 등)가 아닌 자기 뜻의 수. 0이면 순수 변이형이다.
    pub own_senses: u32,
    /// 판정 근거
    pub hits: Vec<Hit>,
    /// 기초사전의 낼 수 있는 명사 뜻이 있다
    pub has_krdict_noun: bool,
    /// 기초사전 명사 표제어 가운데 원어 정보가 없는 것이 있다
    pub krdict_noun_without_origin: bool,
    /// 기초사전 명사 표제어의 원어(정규화, 대체 표기는 나눠 넣음) 집합
    pub krdict_noun_origins: BTreeSet<String>,
    /// 뜻풀이 패턴에 걸린 뜻들
    pub pattern_senses: Vec<PatternSense>,
    /// 원어 구분 규칙(B안)을 적용한 뒤에도 차단에 쓰는 패턴 비트
    pub bits_pattern_kept: u32,
    /// 원어 구분 규칙(B안)으로 차단에 쓰지 않게 된 안전 비트(검토 기록용)
    pub bits_origin_split: u32,
    /// allowlist·B안 없이 계산한 안전 비트(패턴 전부 + 분야 + denylist + 순수 변이형 상속)
    pub categories_raw: u32,
    /// 위와 같되 참조어 상속을 제한 없이 연쇄했을 때의 안전 비트(축소 전 규칙, 검토 비교용)
    pub categories_raw_unlimited: u32,
}

impl WordAgg {
    /// allowlist·원어 구분 규칙 전에도 안전 5종 비트가 0인가
    pub fn safe_without_allowlist(&self) -> bool {
        self.categories_raw & CAT_SAFETY_MASK == 0
    }

    /// 낼 수 있는 명사 뜻의 수
    pub fn play_senses_count(&self) -> u32 {
        self.play_senses
    }

    fn final_usage(&self) -> u32 {
        let u = if self.pos & POS_PLAYABLE != 0 {
            self.play_usage
        } else {
            self.all_usage
        };
        if u & USAGE_GENERAL != 0 {
            u & !USAGE_OPENDICT_ONLY
        } else {
            u
        }
    }

    fn final_source(&self) -> u32 {
        if self.pos & POS_PLAYABLE != 0 {
            self.play_source
        } else {
            self.all_source
        }
    }
}

/// 뜻 하나의 품사 비트.
///
/// ```
/// use dict_builder::app::classify_pos;
/// use dict_builder::flags::*;
/// assert_eq!(classify_pos(Some("명사"), &[]), POS_NOUN_COMMON);
/// assert_eq!(classify_pos(Some("명사"), &["지명"]), POS_NOUN_PLACE);
/// assert_eq!(classify_pos(Some("명사"), &["지명", "인명"]), POS_NOUN_PROPER_OTHER);
/// assert_eq!(classify_pos(Some("관·명"), &[]), POS_NOUN_MIXED);
/// assert_eq!(classify_pos(Some("의존 명사"), &[]), POS_NOUN_DEPENDENT);
/// assert_eq!(classify_pos(Some("동사"), &[]), POS_OTHER);
/// ```
pub fn classify_pos(pos: Option<&str>, cats: &[&str]) -> u32 {
    let Some(pos) = pos.map(str::trim) else {
        return POS_OTHER;
    };
    match pos {
        "명사" => {
            if cats
                .iter()
                .any(|c| matches!(*c, "인명" | "책명" | "고유명 일반"))
            {
                POS_NOUN_PROPER_OTHER
            } else if cats.contains(&"지명") {
                POS_NOUN_PLACE
            } else {
                POS_NOUN_COMMON
            }
        }
        "의존 명사" => POS_NOUN_DEPENDENT,
        p if p.contains('·') => {
            let parts: Vec<&str> = p.split('·').map(str::trim).collect();
            if parts.contains(&"명") {
                POS_NOUN_MIXED
            } else if parts.contains(&"의명") {
                POS_NOUN_DEPENDENT
            } else {
                POS_OTHER
            }
        }
        _ => POS_OTHER,
    }
}

/// 뜻 하나의 어휘 구분 비트(우리말샘 일반어는 일단 [`USAGE_OPENDICT_ONLY`]로 두고, 표 최종 단계에서 정리).
pub fn sense_usage(dict: Dict, sense_type: Option<&str>) -> u32 {
    match dict {
        Dict::Stdict | Dict::Krdict => USAGE_GENERAL,
        Dict::Opendict => match sense_type.map(str::trim) {
            Some("방언") => USAGE_DIALECT,
            Some("북한어") => USAGE_NORTH,
            Some("옛말") => USAGE_ARCHAIC,
            _ => USAGE_OPENDICT_ONLY,
        },
    }
}

fn is_word_unit(unit: Option<&str>) -> bool {
    match unit.map(str::trim) {
        None => true,
        Some(u) => u == "단어" || u == "어휘",
    }
}

/// 스테이징의 뜻 한 줄.
#[derive(Debug, Clone)]
pub struct SenseRow {
    /// 정규화 표기
    pub norm: String,
    /// 음절 수
    pub syllables: u32,
    /// 사전
    pub dict: Dict,
    /// 구성 단위
    pub word_unit: Option<String>,
    /// 기초사전 등급
    pub vocab_level: Option<String>,
    /// 뜻 ID
    pub sense_id: String,
    /// 품사
    pub pos: Option<String>,
    /// 어휘 구분
    pub sense_type: Option<String>,
    /// 전문 분야(`|`로 이음)
    pub cats: Option<String>,
    /// 뜻풀이
    pub definition: Option<String>,
    /// 이 뜻이 속한 표제어의 원어(정규화). 우리말샘 뜻은 같은 번호의 표준 뜻이 속한 표제어의 원어를 쓴다
    /// (우리말샘은 동형어가 한 항목으로 묶여 항목 원어를 믿을 수 없다).
    pub origin: Option<String>,
}

/// 뜻을 표기별로 모으고 카테고리를 판정한다. 결과는 표기 순으로 정렬된 맵이다.
pub fn aggregate(
    rows: impl Iterator<Item = Result<SenseRow>>,
    rules: &Rules,
) -> Result<BTreeMap<String, WordAgg>> {
    let mut map: HashMap<String, WordAgg> = HashMap::new();
    let mut batch: Vec<SenseRow> = Vec::with_capacity(BATCH);
    for row in rows {
        batch.push(row?);
        if batch.len() >= BATCH {
            absorb_batch(&mut map, std::mem::take(&mut batch), rules)?;
        }
    }
    absorb_batch(&mut map, batch, rules)?;
    finish(map, rules)
}

const BATCH: usize = 65_536;

/// 뜻풀이 분석 결과: (패턴 번호들, 참조어들)
type DefAnalysis = (Vec<usize>, Vec<(usize, String)>);

/// 뜻풀이 분석(패턴·참조어)은 스레드로 나눠 하고, 합치기는 한 스레드에서 순서대로 한다(결과는 순서와 무관).
fn absorb_batch(
    map: &mut HashMap<String, WordAgg>,
    batch: Vec<SenseRow>,
    rules: &Rules,
) -> Result<()> {
    if batch.is_empty() {
        return Ok(());
    }
    let workers = std::thread::available_parallelism()
        .map(|n| n.get())
        .unwrap_or(4)
        .clamp(1, 16);
    let chunk = batch.len().div_ceil(workers);
    let analysis: Vec<DefAnalysis> = std::thread::scope(|s| {
        let handles: Vec<_> = batch
            .chunks(chunk)
            .map(|part| {
                s.spawn(move || {
                    part.iter()
                        .map(|row| match row.definition.as_deref() {
                            Some(def) => {
                                (rules.match_definition(def), rules.extract_references(def))
                            }
                            None => (Vec::new(), Vec::new()),
                        })
                        .collect::<Vec<DefAnalysis>>()
                })
            })
            .collect();
        let mut out = Vec::with_capacity(batch.len());
        for h in handles {
            match h.join() {
                Ok(v) => out.extend(v),
                Err(_) => return Err(BuildError::Worker("뜻풀이 분석 스레드 실패".to_string())),
            }
        }
        Ok(out)
    })?;
    for (row, (pattern_hits, refs)) in batch.into_iter().zip(analysis) {
        absorb_row(map, row, pattern_hits, refs, rules);
    }
    Ok(())
}

fn absorb_row(
    map: &mut HashMap<String, WordAgg>,
    row: SenseRow,
    pattern_hits: Vec<usize>,
    refs: Vec<(usize, String)>,
    rules: &Rules,
) {
    let all_rule_count = rules.domain_rules.len();
    {
        let agg = map.entry(row.norm.clone()).or_default();
        agg.syllables = row.syllables;
        let cats: Vec<&str> = row
            .cats
            .as_deref()
            .map(|c| c.split('|').filter(|x| !x.is_empty()).collect())
            .unwrap_or_default();
        let word_unit = is_word_unit(row.word_unit.as_deref());
        let pos_bit = classify_pos(row.pos.as_deref(), &cats);
        let playable = word_unit && pos_bit & POS_PLAYABLE != 0;

        if word_unit {
            agg.has_word_unit = true;
            agg.pos |= pos_bit;
            let u = sense_usage(row.dict, row.sense_type.as_deref());
            agg.all_usage |= u;
            agg.all_source |= row.dict.source_bit();
            if playable {
                agg.play_usage |= u;
                agg.play_source |= row.dict.source_bit();
                agg.play_senses += 1;
                if row.dict == Dict::Krdict {
                    if let Some(d) = row.vocab_level.as_deref().and_then(difficulty_from_level) {
                        agg.difficulty = Some(agg.difficulty.map_or(d, |old| old.min(d)));
                    }
                    agg.has_krdict_noun = true;
                    match &row.origin {
                        Some(o) => {
                            for alt in origin_alternatives(o) {
                                agg.krdict_noun_origins.insert(alt.to_string());
                            }
                        }
                        None => agg.krdict_noun_without_origin = true,
                    }
                }
            }
            // 전문 분야 규칙
            if agg.domain_all_matched.len() < all_rule_count {
                agg.domain_all_matched.resize(all_rule_count, 0);
            }
            for (i, dr) in rules.domain_rules.iter().enumerate() {
                let matched = cats.iter().any(|c| dr.domains.iter().any(|d| d == c));
                match dr.mode {
                    DomainMode::Any if matched => {
                        if agg.bits_domain & dr.categories != dr.categories {
                            agg.hits.push(Hit {
                                categories: dr.categories,
                                rule_id: dr.id.clone(),
                                dict: row.dict.as_str().to_string(),
                                detail: row.sense_id.clone(),
                            });
                        }
                        agg.bits_domain |= dr.categories;
                    }
                    DomainMode::All if matched && playable => {
                        if let Some(slot) = agg.domain_all_matched.get_mut(i) {
                            *slot += 1;
                        }
                    }
                    _ => {}
                }
            }
        }

        // 뜻풀이 패턴과 참조어: 모든 단위·품사의 뜻에 적용(recall 우선, 동형어 합집합)
        {
            let mut sense_safety = 0u32;
            let mut sense_all = 0u32;
            for idx in pattern_hits {
                if let Some(p) = rules.patterns.get(idx) {
                    agg.bits_pattern |= p.categories;
                    sense_all |= p.categories;
                    sense_safety |= p.categories & CAT_SAFETY_MASK;
                    agg.hits.push(Hit {
                        categories: p.categories,
                        rule_id: p.id.clone(),
                        dict: row.dict.as_str().to_string(),
                        detail: row.sense_id.clone(),
                    });
                }
            }
            if sense_all != 0 {
                agg.pattern_senses.push(PatternSense {
                    dict: row.dict,
                    sense_id: row.sense_id.clone(),
                    origin: row.origin.clone(),
                    categories: sense_all,
                });
            }
            if playable {
                agg.bits_pattern_from_playable |= sense_safety;
                if sense_safety != 0 {
                    agg.play_senses_safety_hit += 1;
                }
            }
            if refs.is_empty() {
                agg.own_senses += 1;
            }
            for r in refs {
                if r.1 != row.norm && !agg.refs.contains(&r) {
                    agg.refs.push(r);
                }
            }
        }
    }
}

fn finish(mut map: HashMap<String, WordAgg>, rules: &Rules) -> Result<BTreeMap<String, WordAgg>> {
    // 전문 분야 all 규칙 확정
    for agg in map.values_mut() {
        if agg.play_senses == 0 {
            continue;
        }
        for (i, dr) in rules.domain_rules.iter().enumerate() {
            if dr.mode == DomainMode::All
                && agg.domain_all_matched.get(i).copied() == Some(agg.play_senses)
            {
                agg.bits_domain |= dr.categories;
                agg.hits.push(Hit {
                    categories: dr.categories,
                    rule_id: dr.id.clone(),
                    dict: String::new(),
                    detail: format!("명사 뜻 {}개 모두", agg.play_senses),
                });
            }
        }
        agg.domain_all_matched = Vec::new();
    }
    let guard = keyword_guard_bits(rules);
    for (word, agg) in map.iter_mut() {
        apply_origin_split(agg, guard.get(word).copied().unwrap_or(0));
    }

    let mut sorted: BTreeMap<String, WordAgg> = map.into_iter().collect();
    resolve_categories(&mut sorted, rules);
    Ok(sorted)
}

/// 원어 구분 규칙(B안, 사용자 결정 2026-12-04 · ADR-0022): 한국어기초사전에 명사로 실린 표기라면,
/// 기초사전 표제어와 **원어가 다른** 동형어 뜻에서만 생긴 안전 비트는 차단에 쓰지 않고 검토 기록(`B-ORIGIN`)으로만 남긴다.
/// 금속 이름 비트(`metal`, ADR-0058)도 같은 방식으로 나눈다([`CAT_ORIGIN_SPLIT_MASK`]). 다른 선택 카테고리 비트는 나누지 않는다.
///
/// 적용 조건(하나라도 어긋나면 기존 합집합 규칙):
/// - 표기에 기초사전의 낼 수 있는 명사 뜻이 있고, 그 기초사전 명사 표제어가 **모두** 원어 정보를 갖는다.
/// - 걸린 뜻이 기초사전 뜻이 아니고, 그 뜻의 원어 정보가 있으며, 기초사전 원어 어느 것과도 다르다.
///
/// 원어 정보가 없는 뜻(고유어, 우리말샘 전용 뜻 등)은 언제나 차단에 쓴다(recall 우선).
///
/// `keyword_bits`: 이 표기가 안전 패턴의 키워드 자체일 때 그 패턴의 안전 비트([`keyword_guard_bits`]).
/// 이 비트는 B안으로 풀지 않는다(2026-12-04 2차 안전 검토 #2 — 키워드 표제어는 자기 뜻풀이가 중립이라
/// 동형어 비트가 빠지면 그대로 통과하는 구멍이 있었다). 막아 둔 비트는 `B-ORIGIN-GUARD` 근거로 남긴다.
pub fn apply_origin_split(agg: &mut WordAgg, keyword_bits: u32) {
    let applies = agg.has_krdict_noun
        && !agg.krdict_noun_without_origin
        && !agg.krdict_noun_origins.is_empty();
    let mut kept = 0u32;
    let mut demoted = 0u32;
    for ps in &agg.pattern_senses {
        let demote = applies
            && ps.dict != Dict::Krdict
            && ps.origin.as_ref().is_some_and(|o| {
                !origin_alternatives(o).any(|alt| agg.krdict_noun_origins.contains(alt))
            });
        if demote {
            demoted |= ps.categories & CAT_ORIGIN_SPLIT_MASK;
            kept |= ps.categories & !CAT_ORIGIN_SPLIT_MASK;
        } else {
            kept |= ps.categories;
        }
    }
    let guarded = demoted & !kept & keyword_bits & CAT_SAFETY_MASK;
    if guarded != 0 {
        kept |= guarded;
        agg.hits.push(Hit {
            categories: guarded,
            rule_id: "B-ORIGIN-GUARD".to_string(),
            dict: String::new(),
            detail: "패턴 키워드 자체인 표제어라 원어 구분 규칙으로 풀지 않음".to_string(),
        });
    }
    agg.bits_pattern_kept = kept;
    agg.bits_origin_split = demoted & !kept;
    if agg.bits_origin_split != 0 {
        let origins: Vec<&str> = agg.krdict_noun_origins.iter().map(String::as_str).collect();
        agg.hits.push(Hit {
            categories: agg.bits_origin_split,
            rule_id: "B-ORIGIN".to_string(),
            dict: String::new(),
            detail: format!(
                "기초사전 원어 {}와 다른 동형어 뜻에서만 걸림",
                origins.join(",")
            ),
        });
    }
}

/// 안전 패턴의 키워드 자체인 표기 → 그 패턴들의 안전 비트. 키워드는 [`crate::report::keyword_candidates`]로 뽑는다
/// (괄호 안을 버리고 끝 조사를 뗀 낱말. 가림말 `~`·부정 조건 `!`은 쓰지 않는다).
///
/// ```
/// use dict_builder::app::keyword_guard_bits;
/// use dict_builder::rules::Rules;
/// let rules = Rules::from_texts("P-1\tviolence\t|시체 && ~시체(詩體)\n", "", "", "", "").unwrap();
/// assert_eq!(keyword_guard_bits(&rules).get("시체"), Some(&4));
/// ```
pub fn keyword_guard_bits(rules: &Rules) -> HashMap<String, u32> {
    let mut out: HashMap<String, u32> = HashMap::new();
    for p in &rules.patterns {
        let safety = p.categories & CAT_SAFETY_MASK;
        if safety == 0 {
            continue;
        }
        for t in p.terms.iter().filter(|t| !t.negate && !t.mask) {
            for cand in crate::report::keyword_candidates(&t.text) {
                *out.entry(cand).or_default() |= safety;
            }
        }
    }
    out
}

/// 빌드 검사(2차 안전 검토 #2): B안으로 실제로 풀린 비트가 그 표기의 패턴 키워드 비트와 겹치면 빌드를 멈춘다.
/// [`apply_origin_split`]의 가드가 있으므로 정상이면 항상 통과한다(가드가 깨졌을 때의 안전망).
pub fn check_origin_split_keyword_guard(
    map: &BTreeMap<String, WordAgg>,
    rules: &Rules,
) -> Result<()> {
    let guard = keyword_guard_bits(rules);
    let bad: Vec<&str> = map
        .iter()
        .filter(|(w, a)| {
            let lifted = a.bits_origin_split & !a.categories & CAT_SAFETY_MASK;
            lifted & guard.get(*w).copied().unwrap_or(0) != 0
        })
        .map(|(w, _)| w.as_str())
        .collect();
    if bad.is_empty() {
        Ok(())
    } else {
        // 단어 문자열은 오류 메시지(터미널·로그)에 내지 않는다. 수만 알리고 스테이징 review_hit으로 찾게 한다.
        Err(BuildError::Invalid(format!(
            "원어 구분 규칙으로 패턴 키워드 표제어 {}개가 풀렸다(검토 #2 빌드 검사). review_word.bits_origin_split를 확인할 것",
            bad.len()
        )))
    }
}

/// denylist 비트를 `bits_deny`에 더한다(정확 일치·포함). 모든 계산 방식에 공통이다.
fn apply_denylist(map: &mut BTreeMap<String, WordAgg>, rules: &Rules) {
    for d in rules.denylist.iter().filter(|d| !d.contains) {
        let agg = map.entry(d.word.clone()).or_default();
        agg.bits_deny |= d.categories;
        agg.hits.push(Hit {
            categories: d.categories,
            rule_id: "DENY".to_string(),
            dict: String::new(),
            detail: format!("denylist.txt:{}", d.line),
        });
    }
    let contains: Vec<_> = rules.denylist.iter().filter(|d| d.contains).collect();
    if !contains.is_empty() {
        for (word, agg) in map.iter_mut() {
            for d in &contains {
                if word.contains(d.word.as_str()) {
                    agg.bits_deny |= d.categories;
                    agg.hits.push(Hit {
                        categories: d.categories,
                        rule_id: "DENY-CONTAINS".to_string(),
                        dict: String::new(),
                        detail: format!("denylist.txt:{}", d.line),
                    });
                }
            }
        }
    }
}

/// 참조어 상속 한 벌의 입력.
struct InheritInput<'a> {
    /// 참조어가 있는 표기
    keys: &'a [String],
    /// 상속 전 표기별 안전 비트(이미 가진 비트는 다시 받지 않는다)
    base: &'a HashMap<String, u32>,
    /// 표기 X가 물려주는 직접 근거 비트
    direct: &'a HashMap<String, u32>,
    /// 표기별로 받지 않는 비트(allowlist)
    refuse: &'a HashMap<String, u32>,
    /// `true`면 자기 뜻이 있는 말을 거쳐서도 연쇄(축소 전 규칙, 비교용)
    unlimited: bool,
    /// 근거(`Hit`)를 기록할지
    record: bool,
}

/// 참조어 상속을 고정점까지(최대 32회) 계산해 표기별 (받은 비트, 근거)를 돌려준다. `map`은 바꾸지 않는다.
fn inherit(
    map: &BTreeMap<String, WordAgg>,
    rules: &Rules,
    inp: &InheritInput<'_>,
) -> HashMap<String, (u32, Vec<Hit>)> {
    let mut acc: HashMap<String, (u32, Vec<Hit>)> = HashMap::new();
    for _round in 0..32 {
        let mut changes: Vec<(String, u32, Vec<Hit>)> = Vec::new();
        for key in inp.keys {
            let Some(agg) = map.get(key) else { continue };
            let have = inp.base.get(key).copied().unwrap_or(0)
                | acc.get(key).map_or(0, |x| x.0)
                | inp.refuse.get(key).copied().unwrap_or(0);
            let mut add = 0u32;
            let mut hits = Vec::new();
            for (rule_idx, target) in &agg.refs {
                if target == key {
                    continue;
                }
                let Some(t) = map.get(target) else { continue };
                let mut passable = inp.direct.get(target).copied().unwrap_or(0);
                if inp.unlimited || t.own_senses == 0 {
                    passable |= acc.get(target).map_or(0, |x| x.0);
                }
                let inherited = passable & CAT_SAFETY_MASK & !have & !add;
                if inherited != 0 {
                    add |= inherited;
                    if inp.record {
                        let rid = rules
                            .reference_rules
                            .get(*rule_idx)
                            .map(|r| r.id.clone())
                            .unwrap_or_else(|| "R-REF".to_string());
                        hits.push(Hit {
                            categories: inherited,
                            rule_id: rid,
                            dict: String::new(),
                            detail: format!("참조어:{target}"),
                        });
                    }
                }
            }
            if add != 0 {
                changes.push((key.clone(), add, hits));
            }
        }
        if changes.is_empty() {
            break;
        }
        for (key, add, hits) in changes {
            let e = acc.entry(key).or_default();
            e.0 |= add;
            e.1.extend(hits);
        }
    }
    acc
}

/// 최종 카테고리와 비교용 안전 비트를 정한다(`docs/categories.md` §4).
///
/// 최종: `(B안 뒤 패턴 | 분야 | denylist) − allowlist` + 참조어 상속(순수 변이형만 연쇄, 받는 쪽의 allowlist 비트는 받지 않음).
/// 참조어가 물려주는 직접 근거에는 B안으로 뺀 비트와 **참조어 자신의 allowlist로 뺀 비트도** 넣는다
/// (‘X’의 방언이 어느 동형어를 가리키는지 모르므로 recall 우선, D11).
///
/// 비교용 두 가지(allowlist·B안 없음): `categories_raw`(순수 변이형만 연쇄) → `safe_without_allowlist`,
/// `categories_raw_unlimited`(제한 없는 연쇄) → 상속 축소로 풀린 단어 검토.
fn resolve_categories(map: &mut BTreeMap<String, WordAgg>, rules: &Rules) {
    apply_denylist(map, rules);

    let mut allowed: HashMap<String, u32> = HashMap::new();
    let mut allowed_line: HashMap<String, usize> = HashMap::new();
    for a in &rules.allowlist {
        if map.contains_key(&a.word) {
            *allowed.entry(a.word.clone()).or_default() |= a.categories;
            allowed_line.entry(a.word.clone()).or_insert(a.line);
        }
    }
    let keys: Vec<String> = map
        .iter()
        .filter(|(_, a)| !a.refs.is_empty())
        .map(|(k, _)| k.clone())
        .collect();

    // 직접 근거(allowlist·B안 없음)
    let mut direct_raw: HashMap<String, u32> = HashMap::new();
    for (w, a) in map.iter() {
        let d = (a.bits_pattern | a.bits_domain | a.bits_deny) & CAT_SAFETY_MASK;
        if d != 0 {
            direct_raw.insert(w.clone(), d);
        }
    }

    // --- 최종 ---
    let mut base_final: HashMap<String, u32> = HashMap::new();
    let mut direct_final: HashMap<String, u32> = HashMap::new();
    for (w, a) in map.iter_mut() {
        let al = allowed.get(w).copied().unwrap_or(0);
        let pre = a.bits_pattern_kept | a.bits_domain | a.bits_deny;
        a.bits_allowed = al;
        a.categories = pre & !al;
        let removed = pre & al;
        if removed != 0 {
            a.hits.push(Hit {
                categories: removed,
                rule_id: "ALLOW".to_string(),
                dict: String::new(),
                detail: format!(
                    "allowlist.txt:{}",
                    allowed_line.get(w).copied().unwrap_or(0)
                ),
            });
        }
        if a.categories & CAT_SAFETY_MASK != 0 {
            base_final.insert(w.clone(), a.categories & CAT_SAFETY_MASK);
        }
        // allowlist로 뺀 비트도 변이형에게는 물려준다(2026-12-04 2차 검토 D11 사용자 결정): 사람이 확인한 것은
        // 이 표기 하나이고, "‘X’의 방언"이 X의 어느 뜻을 가리키는지는 확인하지 않았으므로 막는다(ADR-0022).
        let d = direct_raw.get(w).copied().unwrap_or(0);
        if d != 0 {
            direct_final.insert(w.clone(), d);
        }
    }
    let fin = inherit(
        map,
        rules,
        &InheritInput {
            keys: &keys,
            base: &base_final,
            direct: &direct_final,
            refuse: &allowed,
            unlimited: false,
            record: true,
        },
    );
    drop(base_final);
    drop(direct_final);
    let no_refuse: HashMap<String, u32> = HashMap::new();
    let raw = inherit(
        map,
        rules,
        &InheritInput {
            keys: &keys,
            base: &direct_raw,
            direct: &direct_raw,
            refuse: &no_refuse,
            unlimited: false,
            record: false,
        },
    );
    let unlimited = inherit(
        map,
        rules,
        &InheritInput {
            keys: &keys,
            base: &direct_raw,
            direct: &direct_raw,
            refuse: &no_refuse,
            unlimited: true,
            record: false,
        },
    );
    for (w, a) in map.iter_mut() {
        let base = direct_raw.get(w).copied().unwrap_or(0);
        a.categories_raw = base | raw.get(w).map_or(0, |x| x.0);
        a.categories_raw_unlimited = base | unlimited.get(w).map_or(0, |x| x.0);
        a.bits_ref = 0;
    }
    for (w, (add, hits)) in fin {
        if let Some(a) = map.get_mut(&w) {
            a.bits_ref |= add;
            a.categories |= add;
            a.hits.extend(hits);
        }
    }
}

/// 모은 정보를 앱 DB 행으로 바꾼다(단어 단위 표제어 + 2음절 이상만, 표기 순).
pub fn to_rows(map: &BTreeMap<String, WordAgg>) -> Vec<WordRow> {
    map.iter()
        .filter(|(_, a)| a.has_word_unit && a.syllables >= 2)
        .map(|(w, a)| WordRow {
            word: w.clone(),
            pos_flags: a.pos,
            usage_flags: a.final_usage(),
            source_flags: a.final_source(),
            categories: a.categories,
            difficulty: if a.pos & POS_PLAYABLE != 0 {
                a.difficulty
            } else {
                None
            },
            safe_without_allowlist: a.safe_without_allowlist(),
        })
        .collect()
}

/// 첫 글자 요약 키: (첫 음절, pos_flags, usage_flags, categories)
pub type SummaryKey = (char, u32, u32, u32);

/// `first_char_summary` 표 내용: `words`를 (첫 음절, pos_flags, usage_flags, categories)로 묶은 행 수.
///
/// ```
/// use dict_builder::app::{first_char_summary, WordRow};
/// let row = |w: &str, cats: u32| WordRow {
///     word: w.to_string(), pos_flags: 1, usage_flags: 1, source_flags: 1,
///     categories: cats, difficulty: None, safe_without_allowlist: cats == 0,
/// };
/// let s = first_char_summary(&[row("사과", 0), row("사람", 0), row("사슴", 8)]).unwrap();
/// assert_eq!(s.get(&('사', 1, 1, 0)), Some(&2));
/// assert_eq!(s.get(&('사', 1, 1, 8)), Some(&1));
/// ```
pub fn first_char_summary(rows: &[WordRow]) -> Result<BTreeMap<SummaryKey, u32>> {
    let mut out: BTreeMap<SummaryKey, u32> = BTreeMap::new();
    for r in rows {
        let c = wordchain_hangul::first_syllable(&r.word)
            .map_err(|e| BuildError::Invalid(format!("첫 음절을 구할 수 없음({}): {e}", r.word)))?;
        *out.entry((c, r.pos_flags, r.usage_flags, r.categories))
            .or_default() += 1;
    }
    Ok(out)
}

/// 가장 긴 표기의 음절 수: (전체 행, 낼 수 있는 명사 행).
pub fn max_syllables(rows: &[WordRow]) -> (usize, usize) {
    let len = |r: &&WordRow| wordchain_hangul::syllable_count(&r.word).unwrap_or(0);
    let all = rows.iter().map(|r| len(&r)).max().unwrap_or(0);
    let playable = rows
        .iter()
        .filter(|r| r.is_playable())
        .map(|r| len(&r))
        .max()
        .unwrap_or(0);
    (all, playable)
}

/// 스테이징에서 뜻을 읽어 모은다. 표제어 표를 먼저 메모리에 올린 뒤 뜻 표를 차례로 훑는다
/// (색인을 따라가는 조인보다 순차 읽기가 빠르다).
fn aggregate_from_staging(conn: &Connection, rules: &Rules) -> Result<BTreeMap<String, WordAgg>> {
    struct EntryInfo {
        norm: String,
        syllables: u32,
        word_unit: Option<String>,
        vocab_level: Option<String>,
        origin: Option<String>,
    }
    let mut entries: HashMap<(String, String), EntryInfo> = HashMap::new();
    {
        let mut stmt = conn.prepare(
            "SELECT dict, entry_id, norm, syllables, word_unit, vocab_level, orig_lang FROM entry WHERE norm IS NOT NULL",
        )?;
        let mut rows = stmt.query([])?;
        while let Some(r) = rows.next()? {
            let syl: Option<i64> = r.get(3)?;
            entries.insert(
                (r.get(0)?, r.get(1)?),
                EntryInfo {
                    norm: r.get(2)?,
                    syllables: syl.and_then(|v| u32::try_from(v).ok()).unwrap_or(0),
                    word_unit: r.get(4)?,
                    vocab_level: r.get(5)?,
                    origin: r
                        .get::<_, Option<String>>(6)?
                        .as_deref()
                        .and_then(normalize_origin),
                },
            );
        }
    }
    // 표준 뜻 ID → 그 뜻이 속한 표준 표제어의 원어. 우리말샘 뜻은 같은 번호의 표준 뜻으로 원어를 찾는다.
    let mut stdict_sense_origin: HashMap<String, String> = HashMap::new();
    {
        let mut stmt = conn.prepare(
            "SELECT s.sense_id, e.orig_lang FROM sense s JOIN entry e ON e.dict = s.dict AND e.entry_id = s.entry_id
             WHERE s.dict = 'stdict' AND e.orig_lang IS NOT NULL",
        )?;
        let mut rows = stmt.query([])?;
        while let Some(r) = rows.next()? {
            let raw: String = r.get(1)?;
            if let Some(o) = normalize_origin(&raw) {
                stdict_sense_origin.insert(r.get(0)?, o);
            }
        }
    }
    let mut stmt = conn
        .prepare("SELECT dict, entry_id, sense_id, pos, sense_type, cats, definition FROM sense")?;
    let mut rows = stmt.query([])?;
    let mut map: HashMap<String, WordAgg> = HashMap::new();
    let mut batch: Vec<SenseRow> = Vec::with_capacity(BATCH);
    while let Some(r) = rows.next()? {
        let dict_s: String = r.get(0)?;
        let entry_id: String = r.get(1)?;
        let key = (dict_s, entry_id);
        let Some(e) = entries.get(&key) else { continue };
        let dict = Dict::parse(&key.0)
            .ok_or_else(|| BuildError::Invalid(format!("스테이징에 모르는 사전 값: {}", key.0)))?;
        let sense_id: String = r.get(2)?;
        let origin = match dict {
            Dict::Stdict | Dict::Krdict => e.origin.clone(),
            Dict::Opendict => stdict_sense_origin.get(&sense_id).cloned(),
        };
        batch.push(SenseRow {
            norm: e.norm.clone(),
            syllables: e.syllables,
            dict,
            word_unit: e.word_unit.clone(),
            vocab_level: e.vocab_level.clone(),
            sense_id,
            pos: r.get(3)?,
            sense_type: r.get(4)?,
            cats: r.get(5)?,
            definition: r.get(6)?,
            origin,
        });
        if batch.len() >= BATCH {
            absorb_batch(&mut map, std::mem::take(&mut batch), rules)?;
        }
    }
    absorb_batch(&mut map, batch, rules)?;
    finish(map, rules)
}

/// 스테이징의 원본 파일 요약: (원본 해시 묶음, 사전별 기준일 목록).
fn source_summary(conn: &Connection) -> Result<(String, BTreeMap<String, Vec<String>>)> {
    let mut stmt = conn
        .prepare("SELECT path, sha256, dict, source_build_date FROM source_file ORDER BY path")?;
    let rows: Vec<(String, String, String, Option<String>)> = stmt
        .query_map([], |r| Ok((r.get(0)?, r.get(1)?, r.get(2)?, r.get(3)?)))?
        .collect::<std::result::Result<_, _>>()?;
    let joined: String = rows
        .iter()
        .map(|(p, h, _, _)| format!("{p}={h}\n"))
        .collect();
    let mut dates: BTreeMap<String, BTreeSet<String>> = BTreeMap::new();
    for (_, _, d, date) in &rows {
        let set = dates.entry(d.clone()).or_default();
        if let Some(date) = date {
            set.insert(date.clone());
        }
    }
    Ok((
        sha256_hex(joined.as_bytes()),
        dates
            .into_iter()
            .map(|(k, v)| (k, v.into_iter().collect()))
            .collect(),
    ))
}

/// 비트 의미 설명(meta·manifest에 넣는 고정 JSON).
pub fn flag_definitions() -> Value {
    json!({
        "pos_flags": {
            "1": "일반 명사", "2": "지명(고유명사 중 허용)", "4": "인명·책명 등 비허용 고유명사",
            "8": "의존 명사", "16": "우리말샘 복합 품사(명사 포함)", "32": "명사가 아닌 품사"
        },
        "usage_flags": {
            "1": "일반어(표준·기초)", "2": "방언", "4": "북한어", "8": "옛말", "16": "우리말샘에만 있는 일반어"
        },
        "source_flags": { "1": "표준국어대사전", "2": "우리말샘", "4": "한국어기초사전" },
        "categories": CATEGORIES.iter().map(|(id, bit, name)| (bit.to_string(), json!(format!("{id}: {name}")))).collect::<serde_json::Map<String, Value>>(),
        "safety_mask": CAT_SAFETY_MASK,
        "difficulty": { "1": "초급", "2": "중급", "3": "고급" },
        "safe_without_allowlist": "1이면 allowlist·원어 구분 규칙(B안) 적용 전에도 안전 5종 비트가 0. 시작 단어·AI 단어 풀은 1인 단어만 쓴다",
        "first_char_summary": "words를 (first_char, pos_flags, usage_flags, categories)로 묶은 행 수(word_count)"
    })
}

/// 앱 DB를 `path`에 결정론적으로 쓴다(기존 파일은 바꿔치기).
///
/// 저널 방식은 롤백 저널(기본값)이다. WAL로 만들지 않는다(architecture §5.6 D10) — 앱이 읽기 전용으로 열 때
/// `-wal`·`-shm` 보조 파일이 생기지 않게 하기 위해서다. 파일 머리(18·19번째 바이트)가 1이어야 한다(테스트로 고정).
pub fn write_app_db(path: &Path, rows: &[WordRow], meta: &BTreeMap<String, String>) -> Result<()> {
    let mut mem = Connection::open_in_memory()?;
    mem.execute_batch(APP_SCHEMA)?;
    mem.pragma_update(None, "user_version", APP_SCHEMA_VERSION)?;
    mem.pragma_update(None, "application_id", APP_APPLICATION_ID)?;
    {
        let tx = mem.transaction()?;
        {
            let mut ins = tx.prepare(
                "INSERT INTO words(word, pos_flags, usage_flags, source_flags, categories, difficulty, safe_without_allowlist)
                 VALUES (?1,?2,?3,?4,?5,?6,?7)",
            )?;
            for r in rows {
                ins.execute(params![
                    r.word,
                    r.pos_flags,
                    r.usage_flags,
                    r.source_flags,
                    r.categories,
                    r.difficulty,
                    r.safe_without_allowlist
                ])?;
            }
            let mut ins_sum = tx.prepare(
                "INSERT INTO first_char_summary(first_char, pos_flags, usage_flags, categories, word_count)
                 VALUES (?1,?2,?3,?4,?5)",
            )?;
            for ((c, pos, usage, cats), n) in first_char_summary(rows)? {
                ins_sum.execute(params![c.to_string(), pos, usage, cats, n])?;
            }
            let mut ins_meta = tx.prepare("INSERT INTO meta(key, value) VALUES (?1, ?2)")?;
            for (k, v) in meta {
                ins_meta.execute(params![k, v])?;
            }
        }
        tx.commit()?;
    }
    mem.execute_batch("ANALYZE;")?;
    let tmp = path.with_extension("sqlite.tmp");
    if tmp.exists() {
        fs::remove_file(&tmp).at(&tmp)?;
    }
    let tmp_str = tmp
        .to_str()
        .ok_or_else(|| BuildError::Invalid(format!("UTF-8이 아닌 경로: {}", tmp.display())))?;
    mem.execute("VACUUM INTO ?1", [tmp_str])?;
    drop(mem);
    fs::rename(&tmp, path).at(path)?;
    Ok(())
}

/// 이전 앱 DB를 읽는다(차이 리포트용). 없으면 `None`.
pub fn read_app_db(path: &Path) -> Result<Option<BTreeMap<String, WordRow>>> {
    if !path.exists() {
        return Ok(None);
    }
    let conn = Connection::open_with_flags(path, OpenFlags::SQLITE_OPEN_READ_ONLY)?;
    // 스키마 1(이전 판)에는 safe_without_allowlist 열이 없다 → 차이 리포트를 위해 1로 읽는다.
    let mut stmt = match conn.prepare(
        "SELECT word, pos_flags, usage_flags, source_flags, categories, difficulty, safe_without_allowlist FROM words",
    ) {
        Ok(s) => s,
        Err(_) => conn.prepare(
            "SELECT word, pos_flags, usage_flags, source_flags, categories, difficulty, 1 FROM words",
        )?,
    };
    let rows = stmt.query_map([], |r| {
        let d: Option<i64> = r.get(5)?;
        Ok(WordRow {
            word: r.get(0)?,
            pos_flags: r.get(1)?,
            usage_flags: r.get(2)?,
            source_flags: r.get(3)?,
            categories: r.get(4)?,
            difficulty: d.and_then(|v| u8::try_from(v).ok()),
            safe_without_allowlist: r.get(6)?,
        })
    })?;
    let mut map = BTreeMap::new();
    for r in rows {
        let r = r?;
        map.insert(r.word.clone(), r);
    }
    Ok(Some(map))
}

/// `app` 결과 요약.
#[derive(Debug, Clone)]
pub struct AppSummary {
    /// 앱 DB 경로
    pub db_path: PathBuf,
    /// 앱 DB 크기(바이트)
    pub db_bytes: u64,
    /// 앱 DB SHA-256
    pub db_sha256: String,
    /// 전체 행 수
    pub rows: usize,
    /// 낼 수 있는 명사 행 수
    pub playable: usize,
    /// 기본 설정 허용 단어 수
    pub default_allowed: usize,
    /// 카테고리 이름 → 행 수
    pub category_counts: BTreeMap<String, usize>,
    /// 가장 긴 표기의 음절 수 (전체, 낼 수 있는 명사)
    pub max_syllables: (usize, usize),
    /// `first_char_summary` 행 수
    pub summary_rows: usize,
    /// 검토용 텍스트 파일 목록
    pub review_files: Vec<PathBuf>,
    /// 리포트 경로
    pub report_path: Option<PathBuf>,
    /// 원본 검사 결과 메모
    pub raw_check: String,
    /// 단계별 시간(ms)
    pub timings_ms: BTreeMap<String, u128>,
}

/// 2단계 전체.
pub fn build_app(opts: &AppOptions) -> Result<AppSummary> {
    let t0 = Instant::now();
    let mut timings: BTreeMap<String, u128> = BTreeMap::new();
    if !opts.staging_path.exists() {
        return Err(BuildError::EmptyStaging(opts.staging_path.clone()));
    }
    let mut conn = staging::open_staging(&opts.staging_path)?;
    let staged_files: i64 = conn.query_row("SELECT COUNT(*) FROM source_file", [], |r| r.get(0))?;
    if staged_files == 0 {
        return Err(BuildError::EmptyStaging(opts.staging_path.clone()));
    }

    // 낡은 스테이징 검사
    let raw_check = match &opts.raw_dir {
        Some(raw) if raw.is_dir() => {
            let scanned = staging::scan_raw(raw, opts.threads)?;
            let st = staging::compare_with_staging(&conn, &scanned)?;
            let changed: Vec<String> = st
                .iter()
                .filter(|(_, s)| *s != DictStatus::Unchanged)
                .map(|(d, _)| d.as_str().to_string())
                .collect();
            if changed.is_empty() {
                "원본과 스테이징 일치".to_string()
            } else if opts.allow_stale {
                format!(
                    "경고: 원본과 다름({}) — --allow-stale로 계속",
                    changed.join(",")
                )
            } else {
                return Err(BuildError::StaleStaging {
                    dicts: changed.join(","),
                });
            }
        }
        Some(raw) => format!("원본 폴더 없음({}) — 검사 생략", raw.display()),
        None => "원본 검사 생략".to_string(),
    };
    timings.insert("raw_check".into(), t0.elapsed().as_millis());

    let rules = Rules::load(&opts.lists_dir)?;
    let t = Instant::now();
    let map = aggregate_from_staging(&conn, &rules)?;
    check_origin_split_keyword_guard(&map, &rules)?;
    let rows = to_rows(&map);
    timings.insert("read_aggregate_rules".into(), t.elapsed().as_millis());

    // 이전 DB(차이 리포트)
    fs::create_dir_all(&opts.out_dir).at(&opts.out_dir)?;
    let db_path = opts.out_dir.join(DB_FILE);
    // 이전 DB를 읽지 못하면(형식이 다르거나 손상) 차이 리포트 없이 진행한다.
    let previous = read_app_db(&db_path).unwrap_or_default();
    let previous_sha = if db_path.exists() {
        Some(sha256_hex(&fs::read(&db_path).at(&db_path)?))
    } else {
        None
    };
    // 고정 비교 기준 DB. 같은 규칙으로 두 번 빌드하면 diff_from_previous는 0이 되므로(2차 검토 #5),
    // 덮어쓰이지 않는 기준 파일과 따로 비교한다.
    let mut baseline_seeded = false;
    if let Some(bp) = &opts.baseline_path {
        if !bp.exists() && db_path.exists() {
            if let Some(dir) = bp.parent() {
                fs::create_dir_all(dir).at(dir)?;
            }
            fs::copy(&db_path, bp).at(bp)?;
            baseline_seeded = true;
        }
    }
    let baseline = match &opts.baseline_path {
        Some(bp) => read_app_db(bp).unwrap_or_default(),
        None => None,
    };
    let baseline_info = match (&opts.baseline_path, &baseline) {
        (Some(bp), Some(_)) => {
            let meta_rules: Option<String> =
                Connection::open_with_flags(bp, OpenFlags::SQLITE_OPEN_READ_ONLY)
                    .ok()
                    .and_then(|c| {
                        c.query_row("SELECT value FROM meta WHERE key='rules_sha256'", [], |r| {
                            r.get(0)
                        })
                        .ok()
                    });
            json!({
                "path": bp.display().to_string(),
                "sha256": sha256_hex(&fs::read(bp).at(bp)?),
                "rules_sha256": meta_rules,
                "seeded_from_previous_this_run": baseline_seeded,
            })
        }
        _ => json!(null),
    };

    // meta (빌드 시각 없음)
    let (source_sha, build_dates) = source_summary(&conn)?;
    let mut meta: BTreeMap<String, String> = BTreeMap::new();
    meta.insert("schema_version".into(), APP_SCHEMA_VERSION.to_string());
    meta.insert("format".into(), "wordchain-words-sqlite".into());
    meta.insert(
        "source".into(),
        "국립국어원 「표준국어대사전」「우리말샘」「한국어기초사전」".into(),
    );
    meta.insert(
        "source_via".into(),
        "https://github.com/spellcheck-ko/korean-dict-nikl".into(),
    );
    meta.insert(
        "source_build_dates".into(),
        serde_json::to_string(&build_dates)?,
    );
    meta.insert("source_sha256".into(), source_sha.clone());
    meta.insert("rules_sha256".into(), rules.combined_hash());
    meta.insert(
        "stage_rules_version".into(),
        STAGE_RULES_VERSION.to_string(),
    );
    meta.insert("license".into(), "CC BY-SA 2.0 KR".into());
    meta.insert(
        "license_url".into(),
        "https://creativecommons.org/licenses/by-sa/2.0/kr/".into(),
    );
    meta.insert("attribution".into(), NOTICES.to_string());
    meta.insert("word_count".into(), rows.len().to_string());
    let max_syl = max_syllables(&rows);
    meta.insert("max_syllables".into(), max_syl.0.to_string());
    meta.insert("max_syllables_playable".into(), max_syl.1.to_string());
    let summary_rows = first_char_summary(&rows)?.len();
    meta.insert("first_char_summary_rows".into(), summary_rows.to_string());
    meta.insert("flags".into(), serde_json::to_string(&flag_definitions())?);

    let t = Instant::now();
    write_app_db(&db_path, &rows, &meta)?;
    timings.insert("write_db".into(), t.elapsed().as_millis());
    let db_bytes_vec = fs::read(&db_path).at(&db_path)?;
    let db_sha256 = sha256_hex(&db_bytes_vec);
    let db_bytes = u64::try_from(db_bytes_vec.len()).unwrap_or(u64::MAX);
    drop(db_bytes_vec);

    let license_path = opts.out_dir.join(LICENSE_FILE);
    fs::write(&license_path, NOTICES).at(&license_path)?;

    // 통계
    let playable = rows.iter().filter(|r| r.is_playable()).count();
    let default_allowed = rows.iter().filter(|r| r.is_default_allowed()).count();
    let mut category_counts = BTreeMap::new();
    for (id, bit, _) in CATEGORIES {
        category_counts.insert(
            id.to_string(),
            rows.iter().filter(|r| r.categories & bit != 0).count(),
        );
    }

    let build_time = now_utc_rfc3339();
    let manifest = json!({
        "format": "wordchain-words-sqlite",
        "schema_version": APP_SCHEMA_VERSION,
        "build_time_utc": build_time,
        "builder": format!("dict-builder {}", env!("CARGO_PKG_VERSION")),
        "db": { "file": DB_FILE, "bytes": db_bytes, "sha256": db_sha256 },
        "license_file": LICENSE_FILE,
        "license": "CC BY-SA 2.0 KR",
        "license_url": "https://creativecommons.org/licenses/by-sa/2.0/kr/",
        "source": meta.get("source"),
        "source_via": meta.get("source_via"),
        "source_build_dates": build_dates,
        "source_sha256": source_sha,
        "stage_rules_version": STAGE_RULES_VERSION,
        "rules_sha256": rules.combined_hash(),
        "rules_files": rules.file_hashes,
        "max_syllables": { "all": max_syl.0, "playable_nouns": max_syl.1 },
        "first_char_summary_rows": summary_rows,
        "counts": {
            "rows": rows.len(),
            "safe_without_allowlist": rows.iter().filter(|r| r.safe_without_allowlist).count(),
            "playable_nouns": playable,
            "default_allowed": default_allowed,
            "categories": category_counts,
        },
        "flags": flag_definitions(),
    });
    let manifest_path = opts.out_dir.join(MANIFEST_FILE);
    fs::write(&manifest_path, serde_json::to_string_pretty(&manifest)?).at(&manifest_path)?;

    // 스테이징에 검토용 표 기록
    let t = Instant::now();
    write_review_tables(&mut conn, &map)?;
    timings.insert("write_review_tables".into(), t.elapsed().as_millis());

    timings.insert("total".into(), t0.elapsed().as_millis());
    let report_path = match &opts.report_path {
        Some(p) => {
            let rep = report::build_report(report::ReportInput {
                conn: &conn,
                map: &map,
                rows: &rows,
                previous: previous.as_ref(),
                previous_sha256: previous_sha.as_deref(),
                baseline: baseline.as_ref(),
                baseline_info: &baseline_info,
                rules: &rules,
                manifest: &manifest,
                timings_ms: &timings,
                raw_check: &raw_check,
            })?;
            if let Some(dir) = p.parent() {
                if !dir.as_os_str().is_empty() {
                    fs::create_dir_all(dir).at(dir)?;
                }
            }
            fs::write(p, serde_json::to_string_pretty(&rep)?).at(p)?;
            Some(p.clone())
        }
        None => None,
    };
    if opts.update_baseline {
        if let Some(bp) = &opts.baseline_path {
            if let Some(dir) = bp.parent() {
                fs::create_dir_all(dir).at(dir)?;
            }
            fs::copy(&db_path, bp).at(bp)?;
        }
    }
    let review_files = match &opts.review_dir {
        Some(dir) => {
            crate::review::write_review_files(dir, &conn, &map, &rows, &rules, baseline.as_ref())?
        }
        None => Vec::new(),
    };

    Ok(AppSummary {
        db_path,
        db_bytes,
        db_sha256,
        rows: rows.len(),
        playable,
        default_allowed,
        category_counts,
        max_syllables: max_syl,
        summary_rows,
        review_files,
        report_path,
        raw_check,
        timings_ms: timings,
    })
}

/// 스테이징 DB에 `review_word`(앱 DB 행 + 근거 비트)와 `review_hit`(단어별 규칙 적중)을 다시 쓴다.
fn write_review_tables(conn: &mut Connection, map: &BTreeMap<String, WordAgg>) -> Result<()> {
    let tx = conn.transaction()?;
    tx.execute_batch(
        "DROP TABLE IF EXISTS review_word; DROP TABLE IF EXISTS review_hit;
         CREATE TABLE review_word (
           word TEXT PRIMARY KEY, in_app INTEGER NOT NULL,
           pos_flags INTEGER NOT NULL, usage_flags INTEGER NOT NULL, source_flags INTEGER NOT NULL,
           categories INTEGER NOT NULL, difficulty INTEGER,
           bits_pattern INTEGER NOT NULL, bits_domain INTEGER NOT NULL, bits_deny INTEGER NOT NULL,
           bits_ref INTEGER NOT NULL, bits_allowed INTEGER NOT NULL,
           playable_senses INTEGER NOT NULL, playable_senses_safety_hit INTEGER NOT NULL,
           bits_origin_split INTEGER NOT NULL, categories_raw INTEGER NOT NULL,
           categories_raw_unlimited INTEGER NOT NULL, safe_without_allowlist INTEGER NOT NULL);
         CREATE TABLE review_hit (
           word TEXT NOT NULL, categories INTEGER NOT NULL, rule_id TEXT NOT NULL,
           dict TEXT NOT NULL, detail TEXT NOT NULL);",
    )?;
    {
        let mut ins_w = tx.prepare(
            "INSERT INTO review_word VALUES (?1,?2,?3,?4,?5,?6,?7,?8,?9,?10,?11,?12,?13,?14,?15,?16,?17,?18)",
        )?;
        let mut ins_h = tx.prepare("INSERT INTO review_hit VALUES (?1,?2,?3,?4,?5)")?;
        for (w, a) in map {
            let in_app = a.has_word_unit && a.syllables >= 2;
            let interesting = in_app || a.categories != 0 || !a.hits.is_empty();
            if !interesting {
                continue;
            }
            ins_w.execute(params![
                w,
                in_app,
                a.pos,
                a.final_usage(),
                a.final_source(),
                a.categories,
                a.difficulty,
                a.bits_pattern,
                a.bits_domain,
                a.bits_deny,
                a.bits_ref,
                a.bits_allowed,
                a.play_senses,
                a.play_senses_safety_hit,
                a.bits_origin_split,
                a.categories_raw,
                a.categories_raw_unlimited,
                a.safe_without_allowlist()
            ])?;
            for h in &a.hits {
                ins_h.execute(params![w, h.categories, h.rule_id, h.dict, h.detail])?;
            }
        }
    }
    tx.execute_batch("CREATE INDEX idx_review_hit_word ON review_hit(word); CREATE INDEX idx_review_hit_rule ON review_hit(rule_id);")?;
    tx.commit()?;
    Ok(())
}

/// 단어 하나의 자세한 판정 정보(사람 검토용).
pub fn describe(map: &BTreeMap<String, WordAgg>, word: &str) -> Option<String> {
    let a = map.get(word)?;
    Some(format!(
        "{word}: pos={} usage={} source={} cats={} refs={:?} hits={}",
        a.pos,
        a.final_usage(),
        a.final_source(),
        a.categories,
        a.refs,
        a.hits.len()
    ))
}
