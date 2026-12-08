//! 앱 단어 DB(`words.sqlite`)를 읽기 전용으로 열어 [`wordchain_core::WordLookup`]을 구현한다.
//!
//! - DB는 `dict-builder app`이 만든다. 형식은 `docs/dictionary-data.md` §9.2(스키마 v3).
//! - 열 때 `application_id`("WCDB")·`user_version`·필요한 표를 확인하고, 실패를 [`DictOpenError`]의
//!   두 가지(열 수 없음 / 스키마 버전 다름)로 구분한다(`docs/architecture.md` §5.7).
//! - 읽기 전용·`NO_MUTEX`로 연다. 파일에 쓰지 않고 보조 파일(`-journal`, `-wal`)도 만들지 않는다.
//! - 네트워크를 쓰지 않는다.
//! - 카테고리 id ↔ 비트 대응은 DB의 `meta.flags`에서 읽는다(하드코딩하지 않음, `docs/categories.md` §1).
//!
//! ```no_run
//! use std::path::Path;
//! use wordchain_core::{Command, GameState, MatchConfig, WordLookup};
//! use wordchain_dict::SqliteDictionary;
//!
//! let dict = SqliteDictionary::open(Path::new("words.sqlite"))?;
//! let info = dict.lookup("사과")?.expect("사전에 있는 단어");
//! assert!(info.has_noun());
//!
//! let mut game = GameState::new();
//! let events = game.apply(&dict, Command::StartMatch { config: MatchConfig::new(42) })?;
//! # Ok::<(), Box<dyn std::error::Error>>(())
//! ```

#![forbid(unsafe_code)]

use std::collections::BTreeMap;
use std::path::Path;

use rusqlite::{Connection, OpenFlags, OptionalExtension};
use thiserror::Error;
use wordchain_core::{
    CategoryId, CategorySet, Difficulty, LookupError, NounKinds, Sources, UsageKinds, WordFilter,
    WordInfo, WordLookup, SAFETY_PRESET,
};

/// 앱 DB의 `PRAGMA application_id` 값 (`'WCDB'`).
pub const APPLICATION_ID: i64 = 0x5743_4442;

/// 이 라이브러리가 읽을 수 있는 앱 DB 스키마 버전(`PRAGMA user_version`).
///
/// 3(2026-12-04): 첫 글자 인덱스(`idx_words_first`)를 뺀 판. 이 라이브러리는 그 인덱스를 쓰지 않는다
/// (조회 = 기본 키, 등급 단어 = `idx_words_graded`, 첫 글자별 수 = `first_char_summary`). 열·비트 의미는 2와 같다.
pub const SUPPORTED_SCHEMA_VERSION: i64 = 3;

// ---- 앱 DB 비트 배치 (docs/dictionary-data.md §9.2, 스키마 v3 — 비트는 v2와 같음) ----
const POS_NOUN_COMMON: u32 = 1;
const POS_NOUN_PLACE: u32 = 2;
const POS_NOUN_PROPER_OTHER: u32 = 4;
const POS_NOUN_MIXED: u32 = 16;

const USAGE_GENERAL: u32 = 1;
const USAGE_DIALECT: u32 = 2;
const USAGE_NORTH: u32 = 4;
const USAGE_ARCHAIC: u32 = 8;
const USAGE_OPENDICT_ONLY: u32 = 16;

const SOURCE_STDICT: u32 = 1;
const SOURCE_OPENDICT: u32 = 2;
const SOURCE_KRDICT: u32 = 4;

/// 열 때 있어야 하는 표.
const REQUIRED_TABLES: [&str; 3] = ["words", "first_char_summary", "meta"];

/// 사전 열기 실패. FFI는 `Open` → `dict_open_failed`, `SchemaMismatch` → `dict_schema_mismatch`로 바꾼다.
#[derive(Debug, Error)]
#[non_exhaustive]
pub enum DictOpenError {
    /// 열 수 없다: 파일 없음, 권한, SQLite 파일이 아님, `application_id`가 다름, 필요한 표·메타가 없음.
    #[error("사전 DB를 열 수 없습니다: {0}")]
    Open(String),
    /// 이 라이브러리가 모르는 스키마 버전(`PRAGMA user_version`).
    #[error("사전 DB 스키마 버전이 다릅니다 (파일 {found}, 지원 {supported})")]
    SchemaMismatch {
        /// 파일의 `user_version`
        found: i64,
        /// 이 라이브러리가 아는 버전
        supported: i64,
    },
}

impl From<rusqlite::Error> for DictOpenError {
    fn from(e: rusqlite::Error) -> Self {
        DictOpenError::Open(e.to_string())
    }
}

fn backend(e: impl std::fmt::Display) -> LookupError {
    LookupError::Backend(e.to_string())
}

/// SQLite 앱 DB로 만든 사전. `Send`이며(`Sync`는 아님) 한 스레드에서 쓴다.
#[derive(Debug)]
pub struct SqliteDictionary {
    conn: Connection,
    /// 카테고리 id(`profanity` 등) → 비트. `meta.flags.categories`에서 읽는다.
    categories: BTreeMap<String, u32>,
    /// `first_char_summary` 전체(첫 글자 코드포인트 순). 실 DB 36,707행, 약 0.7 MB.
    /// 대결 시작마다 표를 다시 읽지 않도록 열 때 한 번 읽는다.
    summary: Vec<SummaryRow>,
}

/// 첫 글자 요약 표 한 행.
#[derive(Debug, Clone, Copy)]
struct SummaryRow {
    first_char: char,
    pos_flags: u32,
    usage_flags: u32,
    categories: u32,
    word_count: u32,
}

impl SqliteDictionary {
    /// 앱 DB 파일을 읽기 전용으로 연다. 파일에 쓰지 않고 보조 파일도 만들지 않는다.
    ///
    /// 확인 순서: SQLite DB인가 → `application_id`가 [`APPLICATION_ID`]인가 →
    /// `user_version`이 [`SUPPORTED_SCHEMA_VERSION`]인가 → 필요한 표가 있는가 → `meta.flags`에
    /// 안전 프리셋 5종 카테고리가 있는가.
    ///
    /// ```
    /// use std::path::Path;
    /// use wordchain_dict::{DictOpenError, SqliteDictionary};
    ///
    /// // 없는 파일은 `Open` 실패다(새 파일을 만들지 않는다).
    /// let err = SqliteDictionary::open(Path::new("/없는/폴더/words.sqlite")).unwrap_err();
    /// assert!(matches!(err, DictOpenError::Open(_)));
    /// ```
    pub fn open(db_path: &Path) -> Result<Self, DictOpenError> {
        // `immutable=1`: 번들 DB는 바뀌지 않으므로 잠금·변경 감지를 하지 않는다.
        // 조회마다 드는 파일 잠금 시스템 호출이 없어져 단어 조회가 약 60 µs → 7 µs가 된다(개발 PC 실측).
        // 대신 열어 둔 동안 파일을 바꿔치면 안 된다(앱은 DB에 쓰지 않는다).
        let conn = Connection::open_with_flags(
            immutable_uri(db_path)?,
            OpenFlags::SQLITE_OPEN_READ_ONLY
                | OpenFlags::SQLITE_OPEN_NO_MUTEX
                | OpenFlags::SQLITE_OPEN_URI,
        )?;
        // 첫 읽기에서 "SQLite 파일이 아님"이 드러난다.
        let app_id: i64 = conn.pragma_query_value(None, "application_id", |r| r.get(0))?;
        if app_id != APPLICATION_ID {
            return Err(DictOpenError::Open(format!(
                "application_id가 다릅니다 (0x{app_id:08x}, 기대 0x{APPLICATION_ID:08x})"
            )));
        }
        let version: i64 = conn.pragma_query_value(None, "user_version", |r| r.get(0))?;
        if version != SUPPORTED_SCHEMA_VERSION {
            return Err(DictOpenError::SchemaMismatch {
                found: version,
                supported: SUPPORTED_SCHEMA_VERSION,
            });
        }
        for table in REQUIRED_TABLES {
            let found: Option<i64> = conn
                .query_row(
                    "SELECT 1 FROM sqlite_schema WHERE type = 'table' AND name = ?1",
                    [table],
                    |r| r.get(0),
                )
                .optional()?;
            if found.is_none() {
                return Err(DictOpenError::Open(format!(
                    "필요한 표가 없습니다: {table}"
                )));
            }
        }
        // 앱은 절대 쓰지 않는다(읽기 전용 연결 위에 한 번 더).
        conn.pragma_update(None, "query_only", true)?;
        let categories = read_categories(&conn)?;
        for id in SAFETY_PRESET {
            if !categories.contains_key(id) {
                return Err(DictOpenError::Open(format!(
                    "meta.flags에 안전 프리셋 카테고리가 없습니다: {id}"
                )));
            }
        }
        let summary = read_summary(&conn)?;
        Ok(SqliteDictionary {
            conn,
            categories,
            summary,
        })
    }

    /// 이 사전이 아는 카테고리 id와 비트(id 오름차순).
    pub fn category_ids(&self) -> impl Iterator<Item = (&str, u32)> {
        self.categories.iter().map(|(k, v)| (k.as_str(), *v))
    }
}

/// 첫 글자 요약 표를 첫 글자 코드포인트 순으로 읽는다.
fn read_summary(conn: &Connection) -> Result<Vec<SummaryRow>, DictOpenError> {
    let mut stmt = conn.prepare(
        "SELECT first_char, pos_flags, usage_flags, categories, word_count
           FROM first_char_summary ORDER BY first_char COLLATE BINARY",
    )?;
    let mut rows = stmt.query([])?;
    let mut out = Vec::new();
    while let Some(r) = rows.next()? {
        let first: String = r.get(0)?;
        let first_char = wordchain_hangul::first_syllable(&first).map_err(|e| {
            DictOpenError::Open(format!(
                "first_char_summary의 첫 글자가 잘못됐습니다({first}): {e}"
            ))
        })?;
        out.push(SummaryRow {
            first_char,
            pos_flags: r.get(1)?,
            usage_flags: r.get(2)?,
            categories: r.get(3)?,
            word_count: r.get(4)?,
        });
    }
    Ok(out)
}

/// 파일 경로를 SQLite URI(`file:...?immutable=1`)로 바꾼다. URI에서 뜻이 있는 `%`·`?`·`#`는 퍼센트 인코딩한다.
fn immutable_uri(path: &Path) -> Result<String, DictOpenError> {
    let raw = path
        .to_str()
        .ok_or_else(|| DictOpenError::Open(format!("UTF-8이 아닌 경로: {}", path.display())))?;
    let mut s = String::with_capacity(raw.len() + 24);
    s.push_str("file:");
    if cfg!(windows) {
        // `C:\dir\words.sqlite` → `file:/C:/dir/words.sqlite`
        if raw.as_bytes().get(1) == Some(&b':') {
            s.push('/');
        }
    }
    for ch in raw.chars() {
        match ch {
            '%' => s.push_str("%25"),
            '?' => s.push_str("%3F"),
            '#' => s.push_str("%23"),
            '\\' if cfg!(windows) => s.push('/'),
            c => s.push(c),
        }
    }
    s.push_str("?immutable=1");
    Ok(s)
}

/// `meta.flags`(JSON)의 `categories`(`{"1": "profanity: 비속어·욕설", ...}`)를 id → 비트로 읽는다.
fn read_categories(conn: &Connection) -> Result<BTreeMap<String, u32>, DictOpenError> {
    let flags: Option<String> = conn
        .query_row("SELECT value FROM meta WHERE key = 'flags'", [], |r| {
            r.get(0)
        })
        .optional()?;
    let flags = flags.ok_or_else(|| DictOpenError::Open("meta.flags가 없습니다".into()))?;
    let json: serde_json::Value = serde_json::from_str(&flags)
        .map_err(|e| DictOpenError::Open(format!("meta.flags JSON 오류: {e}")))?;
    let cats = json
        .get("categories")
        .and_then(|v| v.as_object())
        .ok_or_else(|| DictOpenError::Open("meta.flags.categories가 없습니다".into()))?;
    let mut map = BTreeMap::new();
    for (bit, label) in cats {
        let bit: u32 = bit
            .parse()
            .map_err(|_| DictOpenError::Open(format!("카테고리 비트가 숫자가 아닙니다: {bit}")))?;
        let label = label.as_str().ok_or_else(|| {
            DictOpenError::Open(format!("카테고리 {bit}의 이름이 문자열이 아닙니다"))
        })?;
        let id = label.split(':').next().unwrap_or_default().trim();
        if id.is_empty() || bit == 0 || !bit.is_power_of_two() {
            return Err(DictOpenError::Open(format!(
                "카테고리 항목이 잘못됐습니다: {bit}"
            )));
        }
        map.insert(id.to_owned(), bit);
    }
    Ok(map)
}

/// 앱 DB 한 행의 비트를 [`WordInfo`]로 바꾼다(`docs/architecture.md` §5.6 D2·D3).
///
/// - 품사: 일반 명사(1)·복합 품사 명사(16) → `common`, 지명(2) → `place`, 그 밖의 고유명사(4) → `other_proper`.
///   의존 명사(8)·비명사(32)는 아무것도 켜지 않는다.
/// - `difficulty`가 1~3이 아니면 `None`이 아니라 에러다(DB 손상).
///
/// ```
/// use wordchain_dict::word_info_from_bits;
///
/// // 서울: 지명, 일반어, 표준+우리말샘
/// let seoul = word_info_from_bits(2, 1, 3, 0, None, true).unwrap();
/// assert!(seoul.nouns.place && !seoul.nouns.common);
/// assert!(seoul.sources.stdict && seoul.sources.opendict && !seoul.sources.krdict);
///
/// // 사과: 일반 명사, 초급
/// let apple = word_info_from_bits(1, 1, 7, 0, Some(1), true).unwrap();
/// assert_eq!(apple.difficulty, Some(wordchain_core::Difficulty::Beginner));
///
/// // 의존 명사 뜻만 있는 표기는 명사 뜻이 없는 것으로 본다(`NotNoun`, ADR-0019).
/// assert!(!word_info_from_bits(8, 1, 1, 0, None, true).unwrap().has_noun());
/// ```
pub fn word_info_from_bits(
    pos_flags: u32,
    usage_flags: u32,
    source_flags: u32,
    categories: u32,
    difficulty: Option<i64>,
    safe_without_allowlist: bool,
) -> Result<WordInfo, LookupError> {
    let difficulty = match difficulty {
        None => None,
        Some(1) => Some(Difficulty::Beginner),
        Some(2) => Some(Difficulty::Intermediate),
        Some(3) => Some(Difficulty::Advanced),
        Some(other) => return Err(backend(format!("알 수 없는 난이도 값: {other}"))),
    };
    Ok(WordInfo {
        nouns: nouns_from_bits(pos_flags),
        usage: usage_from_bits(usage_flags),
        sources: Sources {
            stdict: source_flags & SOURCE_STDICT != 0,
            opendict: source_flags & SOURCE_OPENDICT != 0,
            krdict: source_flags & SOURCE_KRDICT != 0,
        },
        categories: CategorySet::from_bits(categories),
        difficulty,
        safe_without_allowlist,
    })
}

fn nouns_from_bits(pos: u32) -> NounKinds {
    NounKinds {
        common: pos & (POS_NOUN_COMMON | POS_NOUN_MIXED) != 0,
        place: pos & POS_NOUN_PLACE != 0,
        other_proper: pos & POS_NOUN_PROPER_OTHER != 0,
    }
}

fn usage_from_bits(usage: u32) -> UsageKinds {
    UsageKinds {
        general: usage & USAGE_GENERAL != 0,
        dialect: usage & USAGE_DIALECT != 0,
        north_korean: usage & USAGE_NORTH != 0,
        archaic: usage & USAGE_ARCHAIC != 0,
        opendict_only: usage & USAGE_OPENDICT_ONLY != 0,
    }
}

const WORD_COLUMNS: &str =
    "word, pos_flags, usage_flags, source_flags, categories, difficulty, safe_without_allowlist";

/// `words` 한 행의 열 값: 표기, pos, usage, source, categories, difficulty, safe_without_allowlist.
type RawWord = (String, u32, u32, u32, u32, Option<i64>, bool);

fn row_to_info(r: &rusqlite::Row<'_>) -> rusqlite::Result<RawWord> {
    Ok((
        r.get(0)?,
        r.get(1)?,
        r.get(2)?,
        r.get(3)?,
        r.get(4)?,
        r.get(5)?,
        r.get(6)?,
    ))
}

impl WordLookup for SqliteDictionary {
    /// 카테고리 id들의 비트 합집합. 빈 목록이면 빈 집합.
    fn resolve_categories(&self, ids: &[CategoryId]) -> Result<CategorySet, LookupError> {
        let mut set = CategorySet::default();
        for id in ids {
            let bit = self
                .categories
                .get(id.as_str())
                .ok_or_else(|| LookupError::UnknownCategory(id.as_str().to_owned()))?;
            set = set.union(CategorySet::from_bits(*bit));
        }
        Ok(set)
    }

    /// 정규화된 표기(`wordchain_hangul::normalize_word`의 결과)를 기본키로 찾는다.
    fn lookup(&self, word: &str) -> Result<Option<WordInfo>, LookupError> {
        let mut stmt = self
            .conn
            .prepare_cached(&format!("SELECT {WORD_COLUMNS} FROM words WHERE word = ?1"))
            .map_err(backend)?;
        let row = stmt
            .query_row([word], row_to_info)
            .optional()
            .map_err(backend)?;
        match row {
            None => Ok(None),
            Some((_, pos, usage, source, cats, diff, safe)) => {
                word_info_from_bits(pos, usage, source, cats, diff, safe).map(Some)
            }
        }
    }

    /// 첫 글자 요약 표(`first_char_summary`, 열 때 메모리에 올려 둔 것)만으로 센다.
    /// 결과는 첫 글자 오름차순이고 0인 글자는 뺀다. 전체 `words`를 센 값과 같다(테스트).
    fn count_allowed_by_first_char(
        &self,
        filter: &WordFilter,
    ) -> Result<Vec<(char, u32)>, LookupError> {
        let mut out: Vec<(char, u32)> = Vec::new();
        for row in &self.summary {
            let piece = WordInfo {
                nouns: nouns_from_bits(row.pos_flags),
                usage: usage_from_bits(row.usage_flags),
                categories: CategorySet::from_bits(row.categories),
                ..WordInfo::default()
            };
            if row.word_count == 0 || !filter.allows(&piece) {
                continue;
            }
            // 요약 표는 첫 글자 순으로 읽었으므로 같은 글자는 이어서 나온다.
            match out.last_mut() {
                Some((c, n)) if *c == row.first_char => {
                    *n = n
                        .checked_add(row.word_count)
                        .ok_or_else(|| backend("첫 글자별 단어 수가 u32를 넘었습니다"))?;
                }
                _ => out.push((row.first_char, row.word_count)),
            }
        }
        Ok(out)
    }

    /// 등급이 `max` 이하인 단어를 표기의 코드포인트 오름차순으로(SQLite BINARY 정렬 = UTF-8 바이트 순 = 코드포인트 순).
    fn graded_words(&self, max: Difficulty) -> Result<Vec<(String, WordInfo)>, LookupError> {
        let mut stmt = self
            .conn
            .prepare_cached(&format!(
                "SELECT {WORD_COLUMNS} FROM words
                  WHERE difficulty IS NOT NULL AND difficulty <= ?1
                  ORDER BY word COLLATE BINARY"
            ))
            .map_err(backend)?;
        let rows = stmt.query_map([max as i64], row_to_info).map_err(backend)?;
        let mut out = Vec::new();
        for r in rows {
            let (word, pos, usage, source, cats, diff, safe) = r.map_err(backend)?;
            out.push((
                word,
                word_info_from_bits(pos, usage, source, cats, diff, safe)?,
            ));
        }
        Ok(out)
    }

    /// 첫 글자가 `first`인 단어를 표기의 코드포인트 오름차순으로, `offset`번째부터 최대 `limit`개(필터 없음).
    ///
    /// 기본 키(`word`) 범위 조회다: `first` 이상, `first` 뒤에 U+10FFFF를 붙인 문자열 미만.
    /// 앱 DB의 표기는 모두 완성형 한글(U+D7A3 이하)이므로 이 범위가 정확히 "첫 글자가 `first`"와 같다.
    /// BINARY 정렬은 UTF-8 바이트 순 = 코드포인트 순이다. 첫 글자 인덱스는 쓰지 않는다(ADR-0026).
    fn words_starting_with(
        &self,
        first: char,
        offset: u32,
        limit: u32,
    ) -> Result<Vec<(String, WordInfo)>, LookupError> {
        if limit == 0 {
            return Ok(Vec::new());
        }
        let low = first.to_string();
        let high = format!("{first}{}", char::MAX);
        let mut stmt = self
            .conn
            .prepare_cached(&format!(
                "SELECT {WORD_COLUMNS} FROM words
                  WHERE word >= ?1 AND word < ?2
                  ORDER BY word COLLATE BINARY
                  LIMIT ?3 OFFSET ?4"
            ))
            .map_err(backend)?;
        let rows = stmt
            .query_map(
                rusqlite::params![low, high, i64::from(limit), i64::from(offset)],
                row_to_info,
            )
            .map_err(backend)?;
        let mut out = Vec::new();
        for r in rows {
            let (word, pos, usage, source, cats, diff, safe) = r.map_err(backend)?;
            out.push((
                word,
                word_info_from_bits(pos, usage, source, cats, diff, safe)?,
            ));
        }
        Ok(out)
    }
}
