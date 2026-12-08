//! 테스트용 메모리 가짜 사전 (`docs/architecture.md` §10).
//!
//! cargo feature `test-support`를 켜야 공개된다. `wordchain-ffi`·`wordchain-cli`의 테스트가
//! 개발 의존성으로 켠다. 앱 빌드에는 들어가지 않는다.

use std::cell::Cell;
use std::collections::BTreeMap;

use crate::config::CategoryId;
use crate::lookup::{
    CategorySet, Difficulty, LookupError, NounKinds, Sources, UsageKinds, WordFilter, WordInfo,
    WordLookup,
};

/// 가짜 사전이 아는 카테고리 id(안전 프리셋 5종 + 추가 3종). 비트는 선언 순서대로 0번부터다.
///
/// 비트 배치는 가짜 사전만의 것이다(실제 사전 DB의 배치와 같을 필요가 없다).
pub const FAKE_CATEGORIES: [&str; 8] = [
    "profanity",
    "sexual",
    "violence",
    "hate",
    "substance",
    "specialized",
    "religion",
    "military",
];

/// 채움 단어를 만드는 데 쓰는 음절(서로 다른 20개).
const FILLER_SYLLABLES: [char; 20] = [
    '가', '거', '고', '구', '다', '더', '도', '두', '마', '머', '모', '무', '바', '버', '보', '부',
    '자', '저', '조', '주',
];

/// 표준·기초의 일반어 일반 명사(등급 없음, 금지 카테고리 없음).
///
/// ```
/// use wordchain_core::test_support::general_noun;
/// let info = general_noun();
/// assert!(info.nouns.common && info.usage.general && info.safe_without_allowlist);
/// assert_eq!(info.difficulty, None);
/// ```
pub fn general_noun() -> WordInfo {
    WordInfo {
        nouns: NounKinds {
            common: true,
            ..NounKinds::default()
        },
        usage: UsageKinds {
            general: true,
            ..UsageKinds::default()
        },
        sources: Sources {
            stdict: true,
            opendict: true,
            krdict: false,
        },
        categories: CategorySet::default(),
        difficulty: None,
        safe_without_allowlist: true,
    }
}

/// 시작 단어 후보가 되는 단어: 기초사전에 실린 초급 일반어 일반 명사.
///
/// ```
/// use wordchain_core::test_support::start_word_noun;
/// use wordchain_core::Difficulty;
/// let info = start_word_noun();
/// assert!(info.sources.krdict);
/// assert_eq!(info.difficulty, Some(Difficulty::Beginner));
/// ```
pub fn start_word_noun() -> WordInfo {
    let mut info = general_noun();
    info.sources.krdict = true;
    info.difficulty = Some(Difficulty::Beginner);
    info
}

/// 명사 뜻이 없는 등재어(예: `차갑다`).
pub fn non_noun() -> WordInfo {
    WordInfo {
        nouns: NounKinds::default(),
        usage: UsageKinds::default(),
        sources: Sources {
            stdict: true,
            opendict: true,
            krdict: false,
        },
        categories: CategorySet::default(),
        difficulty: None,
        safe_without_allowlist: true,
    }
}

/// 방언으로만 실린 일반 명사(예: `정구지`).
pub fn dialect_noun() -> WordInfo {
    let mut info = general_noun();
    info.usage = UsageKinds {
        dialect: true,
        ..UsageKinds::default()
    };
    info.sources = Sources {
        stdict: false,
        opendict: true,
        krdict: false,
    };
    info
}

/// 지명(예: `제주도`).
pub fn place_noun() -> WordInfo {
    let mut info = general_noun();
    info.nouns = NounKinds {
        place: true,
        ..NounKinds::default()
    };
    info
}

/// 지명이 아닌 고유명사로만 실린 표기(예: 인명 `제갈량`).
///
/// 낼 수 있는 명사 뜻이 없으므로 어휘 구분(`usage`)은 모두 거짓이다.
pub fn person_name() -> WordInfo {
    let mut info = general_noun();
    info.nouns = NounKinds {
        other_proper: true,
        ..NounKinds::default()
    };
    info.usage = UsageKinds::default();
    info
}

/// 메모리 안의 가짜 사전.
///
/// - 단어는 `wordchain_hangul::normalize`로 정규화한 표기를 키로 넣는다.
/// - [`FakeDictionary::fail_lookups`]로 사전 조회 실패(`LookupError::Backend`)를 흉내 낼 수 있다.
///
/// ```
/// use wordchain_core::test_support::{non_noun, FakeDictionary};
/// use wordchain_core::{RuleOptions, WordFilter, WordLookup};
///
/// let dict = FakeDictionary::new()
///     .with_start_word("기차")
///     .with_nouns(["차표", "차고"])
///     .with_word("차갑다", non_noun());
///
/// let filter = WordFilter::new(&RuleOptions::default(), dict.category("profanity"));
/// // `차`로 시작하는 허용 단어는 차표·차고 2개(차갑다는 명사가 아니다)
/// assert_eq!(dict.count_allowed_by_first_char(&filter).unwrap(), vec![('기', 1), ('차', 2)]);
/// ```
#[derive(Debug, Clone, Default)]
pub struct FakeDictionary {
    words: BTreeMap<String, WordInfo>,
    categories: BTreeMap<String, u32>,
    failing: Cell<bool>,
    /// `words_starting_with`가 불린 횟수
    starts_with_calls: Cell<u32>,
    /// 참이면 `words_starting_with`만 실패한다
    failing_starts_with: Cell<bool>,
}

impl FakeDictionary {
    /// 단어가 없고 [`FAKE_CATEGORIES`]를 아는 사전.
    pub fn new() -> Self {
        let categories = FAKE_CATEGORIES
            .iter()
            .enumerate()
            .map(|(bit, id)| ((*id).to_string(), 1u32 << bit))
            .collect();
        FakeDictionary {
            words: BTreeMap::new(),
            categories,
            failing: Cell::new(false),
            starts_with_calls: Cell::new(0),
            failing_starts_with: Cell::new(false),
        }
    }

    /// 카테고리를 하나도 모르는 사전(안전 프리셋 id도 모른다 — 사전과 라이브러리가 맞지 않는 경우).
    pub fn without_categories() -> Self {
        FakeDictionary::default()
    }

    /// 단어 하나를 넣는다(같은 표기가 있으면 바꾼다).
    pub fn insert(&mut self, word: &str, info: WordInfo) {
        self.words.insert(wordchain_hangul::normalize(word), info);
    }

    /// 단어 하나를 지운다.
    pub fn remove(&mut self, word: &str) {
        self.words.remove(&wordchain_hangul::normalize(word));
    }

    /// 단어 하나를 넣은 사전을 돌려준다.
    pub fn with_word(mut self, word: &str, info: WordInfo) -> Self {
        self.insert(word, info);
        self
    }

    /// 일반어 일반 명사([`general_noun`]) 하나를 넣는다.
    pub fn with_noun(self, word: &str) -> Self {
        self.with_word(word, general_noun())
    }

    /// 일반어 일반 명사 여러 개를 넣는다.
    pub fn with_nouns<'a>(mut self, words: impl IntoIterator<Item = &'a str>) -> Self {
        for word in words {
            self.insert(word, general_noun());
        }
        self
    }

    /// 시작 단어 후보([`start_word_noun`]) 하나를 넣는다.
    pub fn with_start_word(self, word: &str) -> Self {
        self.with_word(word, start_word_noun())
    }

    /// 금지 카테고리에 속한 일반 명사 하나를 넣는다. `category`는 [`FAKE_CATEGORIES`]의 id.
    ///
    /// 모르는 id면 카테고리 없이 넣는다.
    pub fn with_categorized_noun(self, word: &str, category: &str) -> Self {
        let mut info = general_noun();
        info.categories = self.category(category);
        info.safe_without_allowlist = !info
            .categories
            .intersects(self.categories_of(&crate::SAFETY_PRESET));
        self.with_word(word, info)
    }

    /// `first`로 시작하는 서로 다른 채움 명사([`general_noun`]) `count`개를 넣는다.
    ///
    /// 이을 단어 수를 채우는 데 쓴다. 표기는 `first` + 정해진 음절 2~3개로 만든 가상의 말이다.
    ///
    /// ```
    /// use wordchain_core::test_support::FakeDictionary;
    /// let dict = FakeDictionary::new().with_filler_nouns('차', 120);
    /// assert_eq!(dict.len(), 120);
    /// ```
    pub fn with_filler_nouns(self, first: char, count: usize) -> Self {
        self.with_fillers(first, count, general_noun())
    }

    /// `first`로 시작하고 아직 사전에 없는 채움 단어 `count`개를 `info`로 넣는다(글자당 최대 8,400개).
    ///
    /// ```
    /// use wordchain_core::test_support::{dialect_noun, FakeDictionary};
    /// let dict = FakeDictionary::new()
    ///     .with_filler_nouns('차', 60)
    ///     .with_fillers('차', 60, dialect_noun());
    /// assert_eq!(dict.len(), 120);
    /// ```
    pub fn with_fillers(mut self, first: char, count: usize, info: WordInfo) -> Self {
        let two = FILLER_SYLLABLES.iter().flat_map(|a| {
            FILLER_SYLLABLES
                .iter()
                .map(move |b| format!("{first}{a}{b}"))
        });
        let three = FILLER_SYLLABLES.iter().flat_map(|a| {
            FILLER_SYLLABLES.iter().flat_map(move |b| {
                FILLER_SYLLABLES
                    .iter()
                    .map(move |c| format!("{first}{a}{b}{c}"))
            })
        });
        let fresh: Vec<String> = two
            .chain(three)
            .filter(|word| !self.words.contains_key(word))
            .take(count)
            .collect();
        for word in fresh {
            self.words.insert(word, info);
        }
        self
    }

    /// 사전의 모든 표기(코드포인트 오름차순).
    pub fn words(&self) -> impl Iterator<Item = &str> {
        self.words.keys().map(String::as_str)
    }

    /// 카테고리 id 하나의 집합. 모르는 id면 빈 집합.
    pub fn category(&self, id: &str) -> CategorySet {
        CategorySet::from_bits(self.categories.get(id).copied().unwrap_or(0))
    }

    /// 단어 수.
    pub fn len(&self) -> usize {
        self.words.len()
    }

    /// 단어가 하나도 없는가.
    pub fn is_empty(&self) -> bool {
        self.words.is_empty()
    }

    /// 참으로 두면 그 뒤의 모든 조회가 `LookupError::Backend`로 실패한다.
    pub fn fail_lookups(&self, failing: bool) {
        self.failing.set(failing);
    }

    /// 참으로 두면 그 뒤의 `words_starting_with`만 `LookupError::Backend`로 실패한다
    /// (시작 단어를 고르는 도중의 사전 실패를 흉내 낸다).
    pub fn fail_words_starting_with(&self, failing: bool) {
        self.failing_starts_with.set(failing);
    }

    /// 지금까지 `words_starting_with`가 불린 횟수(실패한 호출은 세지 않는다).
    pub fn words_starting_with_calls(&self) -> u32 {
        self.starts_with_calls.get()
    }

    fn categories_of(&self, ids: &[&str]) -> CategorySet {
        ids.iter().fold(CategorySet::default(), |acc, id| {
            acc.union(self.category(id))
        })
    }

    fn check_backend(&self) -> Result<(), LookupError> {
        if self.failing.get() {
            Err(LookupError::Backend("fake dictionary failure".to_string()))
        } else {
            Ok(())
        }
    }
}

impl WordLookup for FakeDictionary {
    fn resolve_categories(&self, ids: &[CategoryId]) -> Result<CategorySet, LookupError> {
        self.check_backend()?;
        let mut set = CategorySet::default();
        for id in ids {
            match self.categories.get(id.as_str()) {
                Some(bits) => set = set.union(CategorySet::from_bits(*bits)),
                None => return Err(LookupError::UnknownCategory(id.as_str().to_string())),
            }
        }
        Ok(set)
    }

    fn lookup(&self, word: &str) -> Result<Option<WordInfo>, LookupError> {
        self.check_backend()?;
        Ok(self.words.get(word).copied())
    }

    fn count_allowed_by_first_char(
        &self,
        filter: &WordFilter,
    ) -> Result<Vec<(char, u32)>, LookupError> {
        self.check_backend()?;
        let mut counts: BTreeMap<char, u32> = BTreeMap::new();
        for (word, info) in &self.words {
            if !filter.allows(info) {
                continue;
            }
            if let Some(first) = word.chars().next() {
                let count = counts.entry(first).or_insert(0);
                *count = count.saturating_add(1);
            }
        }
        Ok(counts.into_iter().collect())
    }

    fn graded_words(&self, max: Difficulty) -> Result<Vec<(String, WordInfo)>, LookupError> {
        self.check_backend()?;
        Ok(self
            .words
            .iter()
            .filter(|(_, info)| info.difficulty.is_some_and(|d| d <= max))
            .map(|(word, info)| (word.clone(), *info))
            .collect())
    }

    fn words_starting_with(
        &self,
        first: char,
        offset: u32,
        limit: u32,
    ) -> Result<Vec<(String, WordInfo)>, LookupError> {
        self.check_backend()?;
        if self.failing_starts_with.get() {
            return Err(LookupError::Backend(
                "fake dictionary failure (words_starting_with)".to_string(),
            ));
        }
        self.starts_with_calls
            .set(self.starts_with_calls.get().saturating_add(1));
        Ok(self
            .words
            .iter()
            .filter(|(word, _)| word.starts_with(first))
            .skip(usize::try_from(offset).unwrap_or(usize::MAX))
            .take(usize::try_from(limit).unwrap_or(usize::MAX))
            .map(|(word, info)| (word.clone(), *info))
            .collect())
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    use crate::config::RuleOptions;

    #[test]
    fn filler_nouns_are_distinct_and_start_with_first() {
        let dict = FakeDictionary::new().with_filler_nouns('차', 450);
        assert_eq!(dict.len(), 450);
        assert!(dict.words.keys().all(|w| w.starts_with('차')));
        let filter = WordFilter::new(&RuleOptions::default(), CategorySet::default());
        assert_eq!(
            dict.count_allowed_by_first_char(&filter).unwrap(),
            vec![('차', 450)]
        );
    }

    #[test]
    fn resolve_categories_unions_and_rejects_unknown() {
        let dict = FakeDictionary::new();
        let set = dict
            .resolve_categories(&[CategoryId::new("profanity"), CategoryId::new("military")])
            .unwrap();
        assert_eq!(set.bits(), 0b1000_0001);
        assert_eq!(
            dict.resolve_categories(&[CategoryId::new("nope")]),
            Err(LookupError::UnknownCategory("nope".into()))
        );
    }

    #[test]
    fn graded_words_are_sorted_and_respect_max() {
        let mut advanced = start_word_noun();
        advanced.difficulty = Some(Difficulty::Advanced);
        let dict = FakeDictionary::new()
            .with_start_word("사과")
            .with_start_word("기차")
            .with_word("철학", advanced)
            .with_noun("차표");
        let words: Vec<String> = dict
            .graded_words(Difficulty::Intermediate)
            .unwrap()
            .into_iter()
            .map(|(w, _)| w)
            .collect();
        assert_eq!(words, vec!["기차", "사과"]);
    }

    #[test]
    fn failing_dictionary_returns_backend_error() {
        let dict = FakeDictionary::new().with_noun("기차");
        dict.fail_lookups(true);
        assert!(matches!(dict.lookup("기차"), Err(LookupError::Backend(_))));
        dict.fail_lookups(false);
        assert!(dict.lookup("기차").unwrap().is_some());
    }

    #[test]
    fn categorized_noun_in_safety_preset_is_not_safe_without_allowlist() {
        let dict = FakeDictionary::new()
            .with_categorized_noun("차돌", "violence")
            .with_categorized_noun("차원", "specialized");
        assert!(!dict.lookup("차돌").unwrap().unwrap().safe_without_allowlist);
        assert!(dict.lookup("차원").unwrap().unwrap().safe_without_allowlist);
    }
}
