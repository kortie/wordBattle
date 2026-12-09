//! 대결 설정과 코어 상수 (`docs/architecture.md` §4.1).

use serde::{Deserialize, Serialize};
use thiserror::Error;

/// 턴 제한시간. 30초 고정이며 설정으로 바꿀 수 없다 (ADR-0061 — ADR-0013의 20초를 대체).
pub const TURN_TIME_MS: u32 = 30_000;

/// 남은 시간이 이 값 이하로 처음 내려갈 때 [`Event::TimerWarning`](crate::Event::TimerWarning)을 낸다.
pub const TIMER_WARNING_MS: u32 = 5_000;

/// 시작 단어가 가져야 하는 "이을 단어 수"의 기준값 (ADR-0018).
///
/// 이 값 이상인 후보가 남아 있지 않으면 "이을 단어 1개 이상"으로 낮춰 고른다.
pub const START_WORD_MIN_CONTINUATIONS: u32 = 100;

/// 시작 단어의 "한방단어가 아닌 이을 단어"를 찾을 때
/// [`WordLookup::words_starting_with`](crate::WordLookup::words_starting_with)로 한 번에 읽는 단어 수 (ADR-0025).
pub const FIRST_MOVE_LOOKUP_PAGE: u32 = 64;

/// 기본 안전 프리셋 5종의 카테고리 id. 엔진이 항상 적용하며 끌 수 없다 (`CLAUDE.md` §6).
pub const SAFETY_PRESET: [&str; 5] = ["profanity", "sexual", "violence", "hate", "substance"];

/// `hits_to_win`의 최솟값.
pub const MIN_HITS_TO_WIN: u8 = 1;
/// `hits_to_win`의 최댓값.
pub const MAX_HITS_TO_WIN: u8 = 9;
/// `hits_to_win`의 화면 기본값 (R2: 공격 3회 성공 시 승리).
pub const DEFAULT_HITS_TO_WIN: u8 = 3;

/// 플레이어 번호가 0·1이 아닐 때의 에러.
#[derive(Debug, Clone, Copy, PartialEq, Eq, Error)]
#[error("플레이어 번호는 0 또는 1이어야 합니다 (받은 값: {0})")]
pub struct InvalidPlayerId(pub u8);

/// 플레이어 번호. 0 또는 1이다. 닉네임은 엔진이 받지 않는다.
///
/// JSON에서는 정수 `0`·`1`이며, 그 밖의 값은 읽는 단계에서 오류다.
///
/// ```
/// use wordchain_core::PlayerId;
///
/// assert_eq!(PlayerId::P0.opponent(), PlayerId::P1);
/// assert_eq!(PlayerId::try_from(1), Ok(PlayerId::P1));
/// assert!(PlayerId::try_from(2).is_err());
/// assert_eq!(PlayerId::P1.index(), 1);
/// ```
#[derive(Debug, Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Serialize, Deserialize)]
#[serde(try_from = "u8", into = "u8")]
pub struct PlayerId(u8);

impl PlayerId {
    /// 플레이어 0.
    pub const P0: PlayerId = PlayerId(0);
    /// 플레이어 1.
    pub const P1: PlayerId = PlayerId(1);

    /// 상대 플레이어.
    ///
    /// ```
    /// use wordchain_core::PlayerId;
    /// assert_eq!(PlayerId::P1.opponent(), PlayerId::P0);
    /// ```
    pub const fn opponent(self) -> PlayerId {
        PlayerId(1 - self.0)
    }

    /// `hits: [u8; 2]` 같은 배열의 위치(0 또는 1).
    ///
    /// ```
    /// use wordchain_core::PlayerId;
    /// let hits = [2u8, 1u8];
    /// assert_eq!(hits[PlayerId::P0.index()], 2);
    /// ```
    pub const fn index(self) -> usize {
        self.0 as usize
    }
}

impl TryFrom<u8> for PlayerId {
    type Error = InvalidPlayerId;

    fn try_from(value: u8) -> Result<Self, Self::Error> {
        match value {
            0 | 1 => Ok(PlayerId(value)),
            other => Err(InvalidPlayerId(other)),
        }
    }
}

impl From<PlayerId> for u8 {
    fn from(player: PlayerId) -> u8 {
        player.0
    }
}

/// 대결 종목. 엔진은 저장만 하고 규칙에는 영향을 주지 않는다(P4).
///
/// ```
/// use wordchain_core::{BattleMode, MatchConfig};
///
/// let mut config = MatchConfig::new(7);
/// config.battle_mode = BattleMode::TugOfWar;
/// assert_ne!(config.battle_mode, BattleMode::Tank);
/// ```
#[derive(Debug, Clone, Copy, PartialEq, Eq, Hash, Serialize, Deserialize)]
#[serde(rename_all = "snake_case")]
pub enum BattleMode {
    /// 탱크 대결
    Tank,
    /// 팔씨름
    ArmWrestling,
    /// 줄다리기
    TugOfWar,
    /// 로봇 권투
    RobotBoxing,
}

/// 금지 카테고리 식별자(snake_case 문자열). 유효한 값은 사전이 정한다(`docs/categories.md`).
///
/// ```
/// use wordchain_core::CategoryId;
///
/// let id = CategoryId::new("specialized");
/// assert_eq!(id.as_str(), "specialized");
/// ```
#[derive(Debug, Clone, PartialEq, Eq, PartialOrd, Ord, Hash, Serialize, Deserialize)]
#[serde(transparent)]
pub struct CategoryId(String);

impl CategoryId {
    /// 문자열로 카테고리 id를 만든다. 유효한지는 사전이 확인한다.
    pub fn new(id: impl Into<String>) -> Self {
        CategoryId(id.into())
    }

    /// id 문자열.
    pub fn as_str(&self) -> &str {
        &self.0
    }
}

/// 대결 설정. 대결 전에 정하고 대결 중에는 바뀌지 않는다.
///
/// 제한시간(30초 고정, ADR-0061)과 플레이어 목록은 설정이 아니다.
///
/// ```
/// use wordchain_core::{MatchConfig, RuleOptions};
///
/// let mut config = MatchConfig::new(42);
/// assert_eq!(config.hits_to_win, 3);
/// assert_eq!(config.rules, RuleOptions::default());
/// config.banned_words.push("사탕".into());
/// ```
#[derive(Debug, Clone, PartialEq, Eq, Serialize, Deserialize)]
pub struct MatchConfig {
    /// 대결 종목. 저장만 한다.
    pub battle_mode: BattleMode,
    /// 승리에 필요한 공격 성공 횟수. 1~9.
    pub hits_to_win: u8,
    /// 금지어. 엔진이 정규화하며, 완성형 한글이 아니거나 빈 항목은 버린다.
    pub banned_words: Vec<String>,
    /// **추가로** 금지할 카테고리. 기본 안전 프리셋은 엔진이 항상 더한다.
    pub banned_categories: Vec<CategoryId>,
    /// 규칙 옵션.
    pub rules: RuleOptions,
    /// 난수 seed. 첫 선공과 시작 단어 선택에만 쓰인다.
    pub seed: u64,
}

impl MatchConfig {
    /// 화면 기본값(탱크, 3회, 금지 없음, 기본 규칙)에 seed만 지정한 설정.
    pub fn new(seed: u64) -> Self {
        MatchConfig {
            battle_mode: BattleMode::Tank,
            hits_to_win: DEFAULT_HITS_TO_WIN,
            banned_words: Vec::new(),
            banned_categories: Vec::new(),
            rules: RuleOptions::default(),
            seed,
        }
    }
}

/// 규칙 옵션 (ADR-0003, ADR-0005, ADR-0010).
///
/// ```
/// use wordchain_core::RuleOptions;
/// use wordchain_hangul::next_chars;
///
/// let rules = RuleOptions::default();
/// assert!(rules.dueum_forward && !rules.dueum_reverse);
/// assert!(rules.allow_dead_end_words);
/// // "능력"의 끝글자 `력` 다음에는 `력`·`역`으로 시작할 수 있다.
/// assert_eq!(next_chars('력', rules.dueum()), vec!['력', '역']);
/// ```
#[derive(Debug, Clone, Copy, PartialEq, Eq, Hash, Serialize, Deserialize)]
pub struct RuleOptions {
    /// 두음법칙 정방향(력→역). 기본 켬.
    pub dueum_forward: bool,
    /// 두음법칙 역방향(역→력·녁). 기본 끔.
    pub dueum_reverse: bool,
    /// 한방단어 허용. 기본 허용. 끄면 한방단어는 `DeadEndWord`로 거절된다.
    pub allow_dead_end_words: bool,
    /// 방언 허용. 기본 허용.
    pub allow_dialect: bool,
    /// 북한어 허용. 기본 허용.
    pub allow_north_korean: bool,
    /// 옛말 허용. 기본 허용.
    pub allow_archaic: bool,
    /// 우리말샘에만 있는 일반어 허용. 기본 허용.
    pub allow_opendict_only: bool,
}

impl Default for RuleOptions {
    fn default() -> Self {
        RuleOptions {
            dueum_forward: true,
            dueum_reverse: false,
            allow_dead_end_words: true,
            allow_dialect: true,
            allow_north_korean: true,
            allow_archaic: true,
            allow_opendict_only: true,
        }
    }
}

impl RuleOptions {
    /// 두음법칙 설정을 한글 크레이트의 옵션으로 바꾼다.
    pub fn dueum(&self) -> wordchain_hangul::DueumOptions {
        wordchain_hangul::DueumOptions::new(self.dueum_forward, self.dueum_reverse)
    }
}
