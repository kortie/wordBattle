//! 앱 DB(`words.sqlite`)의 정수 비트 정의.
//!
//! 이 값들은 앱 DB 형식의 일부다. 바꾸면 [`crate::app::APP_SCHEMA_VERSION`]을 올리고
//! `docs/dictionary-data.md` §9.2, `docs/categories.md`를 함께 고친다.
//! 빈 비트에 **카테고리를 새로 더하는 것**은 형식 변경이 아니다(런타임은 카테고리 id를 `meta.flags`에서 읽는다).
//! 이때는 스키마 버전을 올리지 않고 문서만 고친다(예: `metal`, ADR-0058).

/// 사전 종류. 출처 비트(`source_flags`)의 값이기도 하다.
#[derive(Debug, Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash)]
pub enum Dict {
    /// 표준국어대사전 (`stdict/`)
    Stdict,
    /// 우리말샘 (`opendict/`)
    Opendict,
    /// 한국어기초사전 (`krdict/`)
    Krdict,
}

impl Dict {
    /// 세 사전(고정 순서).
    pub const ALL: [Dict; 3] = [Dict::Stdict, Dict::Opendict, Dict::Krdict];

    /// 원본 폴더 이름이자 스테이징 DB의 `dict` 값.
    ///
    /// ```
    /// use dict_builder::flags::Dict;
    /// assert_eq!(Dict::Opendict.as_str(), "opendict");
    /// ```
    pub fn as_str(self) -> &'static str {
        match self {
            Dict::Stdict => "stdict",
            Dict::Opendict => "opendict",
            Dict::Krdict => "krdict",
        }
    }

    /// 사람이 읽는 이름.
    pub fn korean_name(self) -> &'static str {
        match self {
            Dict::Stdict => "표준국어대사전",
            Dict::Opendict => "우리말샘",
            Dict::Krdict => "한국어기초사전",
        }
    }

    /// 문자열에서 사전 종류를 찾는다.
    ///
    /// ```
    /// use dict_builder::flags::Dict;
    /// assert_eq!(Dict::parse("krdict"), Some(Dict::Krdict));
    /// assert_eq!(Dict::parse("사과"), None);
    /// ```
    pub fn parse(s: &str) -> Option<Dict> {
        Dict::ALL.into_iter().find(|d| d.as_str() == s)
    }

    /// 출처 비트(`source_flags`): 표준 1 / 우리말샘 2 / 기초 4.
    pub fn source_bit(self) -> u32 {
        match self {
            Dict::Stdict => SOURCE_STDICT,
            Dict::Opendict => SOURCE_OPENDICT,
            Dict::Krdict => SOURCE_KRDICT,
        }
    }
}

// --- source_flags -----------------------------------------------------------

/// 출처: 표준국어대사전
pub const SOURCE_STDICT: u32 = 1;
/// 출처: 우리말샘
pub const SOURCE_OPENDICT: u32 = 2;
/// 출처: 한국어기초사전
pub const SOURCE_KRDICT: u32 = 4;

// --- pos_flags --------------------------------------------------------------

/// 일반 명사 뜻이 있다(고유명사 분야가 아닌 `명사`).
pub const POS_NOUN_COMMON: u32 = 1;
/// 지명 뜻이 있다(전문 분야 `지명`인 `명사`, ADR-0010에 따라 허용).
pub const POS_NOUN_PLACE: u32 = 2;
/// 허용하지 않는 고유명사 뜻이 있다(전문 분야 `인명`·`책명`·`고유명 일반`).
pub const POS_NOUN_PROPER_OTHER: u32 = 4;
/// 의존 명사 뜻이 있다. **명사로 보지 않는다**(사용자 결정 2026-12-04, `NotNoun` 대상).
pub const POS_NOUN_DEPENDENT: u32 = 8;
/// 우리말샘 복합 품사(`관·명` 등) 가운데 명사가 들어간 뜻이 있다. **명사로 인정한다**(사용자 결정 2026-12-04).
pub const POS_NOUN_MIXED: u32 = 16;
/// 명사가 아닌 품사의 뜻이 있다(`NotNoun` 안내용).
pub const POS_OTHER: u32 = 32;
/// 끝말잇기에 낼 수 있는 명사: 일반 명사, 지명, 명사 겸 다른 품사(복합 품사).
pub const POS_PLAYABLE: u32 = POS_NOUN_COMMON | POS_NOUN_PLACE | POS_NOUN_MIXED;
/// 사전에 명사로 실렸으나 "이번 대결에서 쓰지 않는 종류"로 안내할 명사(지명이 아닌 고유명사).
pub const POS_NOUN_RESTRICTED: u32 = POS_NOUN_PROPER_OTHER;

// --- usage_flags (어휘 구분) -------------------------------------------------

/// 일반어 뜻이 표준 또는 기초사전에 있다.
pub const USAGE_GENERAL: u32 = 1;
/// 우리말샘 방언 뜻
pub const USAGE_DIALECT: u32 = 2;
/// 우리말샘 북한어 뜻
pub const USAGE_NORTH: u32 = 4;
/// 우리말샘 옛말 뜻
pub const USAGE_ARCHAIC: u32 = 8;
/// 우리말샘에만 있는 일반어 뜻(표준·기초에 같은 기준의 일반어 뜻이 없음).
pub const USAGE_OPENDICT_ONLY: u32 = 16;
/// 모든 어휘 구분.
pub const USAGE_ALL: u32 =
    USAGE_GENERAL | USAGE_DIALECT | USAGE_NORTH | USAGE_ARCHAIC | USAGE_OPENDICT_ONLY;

// --- categories -------------------------------------------------------------

/// 비속어·욕설 (기본 안전 프리셋)
pub const CAT_PROFANITY: u32 = 1 << 0;
/// 성적 표현 (기본 안전 프리셋)
pub const CAT_SEXUAL: u32 = 1 << 1;
/// 폭력·범죄 (기본 안전 프리셋)
pub const CAT_VIOLENCE: u32 = 1 << 2;
/// 혐오·차별 (기본 안전 프리셋)
pub const CAT_HATE: u32 = 1 << 3;
/// 약물·음주·흡연 (기본 안전 프리셋)
pub const CAT_SUBSTANCE: u32 = 1 << 4;
/// 기본 안전 프리셋 5종 전체. 앱은 이 비트를 항상 금지한다(`CLAUDE.md` §6).
pub const CAT_SAFETY_MASK: u32 =
    CAT_PROFANITY | CAT_SEXUAL | CAT_VIOLENCE | CAT_HATE | CAT_SUBSTANCE;
/// 어려운 전문어 (선택 카테고리)
pub const CAT_SPECIALIZED: u32 = 1 << 8;
/// 종교 용어 (선택 카테고리)
pub const CAT_RELIGION: u32 = 1 << 9;
/// 군사·무기 (선택 카테고리)
pub const CAT_MILITARY: u32 = 1 << 10;
/// 금속 이름 (선택 카테고리, 앱 기본 금지·끌 수 있음 — ADR-0058): 금속 원소, `~늄·~슘·~륨` 꼴 원소 이름, 합금 이름.
pub const CAT_METAL: u32 = 1 << 11;
/// 의성어·의태어 (선택 카테고리, 앱 기본 허용·끌 수 있음 — ADR-0066). 명사 뜻이 있는 흉내말이 대상이다.
pub const CAT_MIMETIC: u32 = 1 << 12;
/// 원어 구분 규칙(B안)으로 풀 수 있는 패턴 비트: 안전 5종 + 금속 이름.
///
/// 금속 이름은 동형어가 흔한 말(예: 저금의 뜻이 있는 표기)이 붉은 금속의 옛 이름 하나 때문에 막히지 않도록
/// 안전 5종과 같은 방식으로 기초사전 원어와 비교한다(`docs/categories.md` §3.4).
pub const CAT_ORIGIN_SPLIT_MASK: u32 = CAT_SAFETY_MASK | CAT_METAL;

/// 카테고리 이름(규칙 파일에 쓰는 이름)과 비트.
pub const CATEGORIES: [(&str, u32, &str); 10] = [
    ("profanity", CAT_PROFANITY, "비속어·욕설"),
    ("sexual", CAT_SEXUAL, "성적 표현"),
    ("violence", CAT_VIOLENCE, "폭력·범죄"),
    ("hate", CAT_HATE, "혐오·차별"),
    ("substance", CAT_SUBSTANCE, "약물·음주·흡연"),
    ("specialized", CAT_SPECIALIZED, "어려운 전문어"),
    ("religion", CAT_RELIGION, "종교 용어"),
    ("military", CAT_MILITARY, "군사·무기"),
    ("metal", CAT_METAL, "금속 이름"),
    ("mimetic", CAT_MIMETIC, "의성어·의태어"),
];

/// 규칙 파일의 카테고리 이름을 비트로 바꾼다. `safety`는 안전 프리셋 5종 전체다.
///
/// ```
/// use dict_builder::flags::{category_bit, CAT_HATE, CAT_METAL, CAT_SAFETY_MASK};
/// assert_eq!(category_bit("hate"), Some(CAT_HATE));
/// assert_eq!(category_bit("safety"), Some(CAT_SAFETY_MASK));
/// // 마그네슘 같은 금속 이름. 안전 프리셋(`safety`)에는 들어가지 않는다.
/// assert_eq!(category_bit("metal"), Some(2048));
/// assert_eq!(CAT_METAL & CAT_SAFETY_MASK, 0);
/// assert_eq!(category_bit("사과"), None);
/// ```
pub fn category_bit(name: &str) -> Option<u32> {
    if name == "safety" || name == "*" {
        return Some(CAT_SAFETY_MASK);
    }
    CATEGORIES
        .iter()
        .find(|(n, _, _)| *n == name)
        .map(|(_, b, _)| *b)
}

/// 기초사전 어휘 등급 → `difficulty` 값(초급 1 / 중급 2 / 고급 3). `없음`이나 모르는 값은 `None`.
///
/// ```
/// use dict_builder::flags::difficulty_from_level;
/// assert_eq!(difficulty_from_level("초급"), Some(1));
/// assert_eq!(difficulty_from_level("없음"), None);
/// ```
pub fn difficulty_from_level(level: &str) -> Option<u8> {
    match level.trim() {
        "초급" => Some(1),
        "중급" => Some(2),
        "고급" => Some(3),
        _ => None,
    }
}
