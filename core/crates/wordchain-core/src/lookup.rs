//! 사전 접근 trait과 단어 정보 (`docs/architecture.md` §5).
//!
//! core는 사전 DB의 형식을 모른다. `wordchain-dict`(SQLite)와 테스트용 가짜 사전이
//! [`WordLookup`]을 구현하고, core는 이 trait으로만 묻는다.

use thiserror::Error;

use crate::config::{CategoryId, RuleOptions};

/// core가 사전에 묻는 모든 것.
///
/// - 모든 메서드는 순수 조회다. 같은 사전·같은 인자면 같은 결과를 **같은 순서**로 돌려줘야 한다(결정론).
/// - 객체 안전하다(`&dyn WordLookup`).
///
/// ```
/// use wordchain_core::test_support::FakeDictionary;
/// use wordchain_core::WordLookup;
///
/// let dict = FakeDictionary::new().with_noun("기차");
/// let lookup: &dyn WordLookup = &dict;
/// assert!(lookup.lookup("기차").unwrap().unwrap().has_noun());
/// assert_eq!(lookup.lookup("차삐삐").unwrap(), None);
/// ```
pub trait WordLookup {
    /// 카테고리 id들을 사전의 카테고리 집합(합집합)으로 바꾼다. 모르는 id가 있으면
    /// [`LookupError::UnknownCategory`].
    fn resolve_categories(&self, ids: &[CategoryId]) -> Result<CategorySet, LookupError>;

    /// 정규화된 표기 하나를 찾는다. 사전 DB에 없으면 `Ok(None)`.
    fn lookup(&self, word: &str) -> Result<Option<WordInfo>, LookupError>;

    /// `filter.allows(info)`가 참인 단어의 수를 첫 글자별로 센다(0인 글자는 생략 가능).
    ///
    /// 금지어·이미 쓴 단어는 고려하지 않는다. 대결 시작 때 한 번 부른다.
    fn count_allowed_by_first_char(
        &self,
        filter: &WordFilter,
    ) -> Result<Vec<(char, u32)>, LookupError>;

    /// 난이도 등급이 `max` 이하(더 쉬움)인 단어 전부를 **표기의 코드포인트 오름차순**으로 돌려준다.
    ///
    /// 필터를 적용하지 않는다(판정은 core가 한다). 대결 시작 때 한 번 부른다.
    fn graded_words(&self, max: Difficulty) -> Result<Vec<(String, WordInfo)>, LookupError>;

    /// 첫 글자가 `first`인 단어를 **표기의 코드포인트 오름차순**으로 늘어놓았을 때,
    /// `offset`번째(0부터)부터 최대 `limit`개를 돌려준다. 남은 것이 `limit`보다 적으면 있는 만큼,
    /// 없으면 빈 Vec.
    ///
    /// 필터를 적용하지 않는다(판정은 core가 한다). 시작 단어를 고를 때만 부른다
    /// (`docs/architecture.md` §5.5의 6, ADR-0025).
    ///
    /// ```
    /// use wordchain_core::test_support::FakeDictionary;
    /// use wordchain_core::WordLookup;
    ///
    /// let dict = FakeDictionary::new().with_nouns(["알밤", "알루미늄", "알약", "새알"]);
    /// let words = |offset, limit| -> Vec<String> {
    ///     let page = dict.words_starting_with('알', offset, limit).unwrap();
    ///     page.into_iter().map(|(word, _)| word).collect()
    /// };
    /// assert_eq!(words(0, 2), ["알루미늄", "알밤"]);
    /// assert_eq!(words(2, 2), ["알약"]);
    /// assert!(words(3, 2).is_empty());
    /// ```
    fn words_starting_with(
        &self,
        first: char,
        offset: u32,
        limit: u32,
    ) -> Result<Vec<(String, WordInfo)>, LookupError>;
}

/// 사전 조회 에러.
#[derive(Debug, Clone, PartialEq, Eq, Error)]
pub enum LookupError {
    /// 사전이 모르는 카테고리 id.
    #[error("unknown category id: {0}")]
    UnknownCategory(String),
    /// DB 읽기 실패 등. core는 내용을 해석하지 않는다.
    #[error("dictionary backend error: {0}")]
    Backend(String),
}

/// 한 표기(단어)에 대해 사전이 알려 주는 정보. 뜻 단위가 아니라 표기 단위다.
///
/// ```
/// use wordchain_core::{NounKinds, UsageKinds, WordInfo};
///
/// // 인명으로만 실린 표기: 명사 뜻은 있지만(`NotNoun` 아님) 낼 수 있는 뜻은 없다.
/// let person = WordInfo {
///     nouns: NounKinds { other_proper: true, ..NounKinds::default() },
///     ..WordInfo::default()
/// };
/// assert!(person.has_noun());
///
/// // 명사 뜻이 없는 표기(예: `차갑다`)
/// assert!(!WordInfo::default().has_noun());
/// # let _ = UsageKinds::default();
/// ```
#[derive(Debug, Clone, Copy, PartialEq, Eq, Default)]
pub struct WordInfo {
    /// 품사·지명 여부
    pub nouns: NounKinds,
    /// 어휘 구분(낼 수 있는 명사 뜻만으로 계산한 것)
    pub usage: UsageKinds,
    /// 출처
    pub sources: Sources,
    /// 카테고리(허용 목록 적용 뒤)
    pub categories: CategorySet,
    /// 기초사전의 어휘 등급. 없으면 `None`
    pub difficulty: Option<Difficulty>,
    /// 허용 목록(allowlist)으로 구제되기 **전에도** 안전 프리셋 5종에 걸리지 않았는가.
    /// 거짓이면 아이가 내는 것은 되지만 앱이 먼저 띄우지는 않는다(시작 단어 후보에서 뺀다).
    pub safe_without_allowlist: bool,
}

impl WordInfo {
    /// 명사 뜻이 하나라도 있는가. 거짓이면 `NotNoun`.
    pub fn has_noun(&self) -> bool {
        self.nouns.common || self.nouns.place || self.nouns.other_proper
    }
}

/// 이 표기에 어떤 **명사 뜻**이 있는가 (ADR-0010, ADR-0019).
#[derive(Debug, Clone, Copy, PartialEq, Eq, Default)]
pub struct NounKinds {
    /// 일반 명사 뜻(명사가 들어간 복합 품사 포함). 의존 명사는 포함하지 않는다
    pub common: bool,
    /// 지명 뜻
    pub place: bool,
    /// 지명이 아닌 고유명사 뜻(인명·책명 등)
    pub other_proper: bool,
}

/// **낼 수 있는 명사 뜻**(일반 명사·지명)의 어휘 구분. 한 표기에 여러 개가 참일 수 있다.
#[derive(Debug, Clone, Copy, PartialEq, Eq, Default)]
pub struct UsageKinds {
    /// 표준·기초의 일반어
    pub general: bool,
    /// 방언
    pub dialect: bool,
    /// 북한어
    pub north_korean: bool,
    /// 옛말
    pub archaic: bool,
    /// 우리말샘에만 있는 일반어
    pub opendict_only: bool,
}

/// 표기가 실린 사전.
#[derive(Debug, Clone, Copy, PartialEq, Eq, Default)]
pub struct Sources {
    /// 표준국어대사전
    pub stdict: bool,
    /// 우리말샘
    pub opendict: bool,
    /// 한국어기초사전
    pub krdict: bool,
}

/// 한국어기초사전의 어휘 등급. 작을수록 쉽다.
///
/// ```
/// use wordchain_core::Difficulty;
/// assert!(Difficulty::Beginner < Difficulty::Intermediate);
/// assert!(Difficulty::Intermediate < Difficulty::Advanced);
/// ```
#[derive(Debug, Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash)]
pub enum Difficulty {
    /// 초급
    Beginner = 1,
    /// 중급
    Intermediate = 2,
    /// 고급
    Advanced = 3,
}

/// 사전이 해석한 카테고리 집합. 비트 배치는 사전 DB 형식의 것이고 core는 합집합·교집합 검사만 한다.
///
/// ```
/// use wordchain_core::CategorySet;
///
/// let a = CategorySet::from_bits(0b0011);
/// let b = CategorySet::from_bits(0b0100);
/// assert!(!a.intersects(b));
/// assert!(a.union(b).intersects(b));
/// assert_eq!(a.union(b).bits(), 0b0111);
/// assert_eq!(CategorySet::default().bits(), 0);
/// ```
#[derive(Debug, Clone, Copy, PartialEq, Eq, Hash, Default)]
pub struct CategorySet(u32);

impl CategorySet {
    /// 비트로 만든다.
    pub const fn from_bits(bits: u32) -> Self {
        CategorySet(bits)
    }

    /// 비트 값.
    pub const fn bits(self) -> u32 {
        self.0
    }

    /// 합집합.
    pub const fn union(self, other: Self) -> Self {
        CategorySet(self.0 | other.0)
    }

    /// 공통 원소가 있는가.
    pub const fn intersects(self, other: Self) -> bool {
        self.0 & other.0 != 0
    }
}

/// 대결 시작 때 고정되는 허용 조건. 이 타입의 함수들이 "허용 단어"의 유일한 정의다(§5.3).
///
/// ```
/// use wordchain_core::{CategorySet, NounKinds, RuleOptions, UsageKinds, WordFilter, WordInfo};
///
/// let dialect_noun = WordInfo {
///     nouns: NounKinds { common: true, ..NounKinds::default() },
///     usage: UsageKinds { dialect: true, ..UsageKinds::default() },
///     ..WordInfo::default()
/// };
///
/// // 기본 설정: 방언(예: `정구지`)도 허용
/// let filter = WordFilter::new(&RuleOptions::default(), CategorySet::default());
/// assert!(filter.allows(&dialect_noun));
///
/// // 방언을 끄면 낼 수 있는 명사 뜻이 없다 → ExcludedWordKind
/// let rules = RuleOptions { allow_dialect: false, ..RuleOptions::default() };
/// let filter = WordFilter::new(&rules, CategorySet::default());
/// assert!(!filter.kind_allowed(&dialect_noun));
/// ```
#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub struct WordFilter {
    /// 방언 허용
    pub allow_dialect: bool,
    /// 북한어 허용
    pub allow_north_korean: bool,
    /// 옛말 허용
    pub allow_archaic: bool,
    /// 우리말샘에만 있는 일반어 허용
    pub allow_opendict_only: bool,
    /// 기본 안전 프리셋 ∪ 설정에서 추가한 카테고리
    pub banned_categories: CategorySet,
}

impl WordFilter {
    /// 규칙 옵션의 종류 스위치 4개와 금지 카테고리 집합으로 필터를 만든다.
    pub fn new(rules: &RuleOptions, banned_categories: CategorySet) -> Self {
        WordFilter {
            allow_dialect: rules.allow_dialect,
            allow_north_korean: rules.allow_north_korean,
            allow_archaic: rules.allow_archaic,
            allow_opendict_only: rules.allow_opendict_only,
            banned_categories,
        }
    }

    /// 이번 대결에서 낼 수 있는 명사 뜻이 있는가. 거짓이면(명사 뜻은 있는데) `ExcludedWordKind`.
    pub fn kind_allowed(&self, info: &WordInfo) -> bool {
        let playable = info.nouns.common || info.nouns.place;
        let u = &info.usage;
        let enabled = u.general
            || (self.allow_dialect && u.dialect)
            || (self.allow_north_korean && u.north_korean)
            || (self.allow_archaic && u.archaic)
            || (self.allow_opendict_only && u.opendict_only);
        playable && enabled
    }

    /// 금지 카테고리에 걸리는가. 참이면 `BannedCategory`.
    pub fn category_banned(&self, info: &WordInfo) -> bool {
        info.categories.intersects(self.banned_categories)
    }

    /// 허용 단어인가(금지어·이미 쓴 단어는 따로 본다).
    pub fn allows(&self, info: &WordInfo) -> bool {
        self.kind_allowed(info) && !self.category_banned(info)
    }
}
