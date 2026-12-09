//! 이벤트 (`docs/architecture.md` §4.2, `docs/ffi-contract.md` §5).

use serde::{Deserialize, Serialize};

use crate::config::PlayerId;

/// 명령을 적용한 결과로 생기는 이벤트.
///
/// JSON에서는 `"type"` 필드로 구분한다(내부 태그, snake_case). 값이 없을 수 있는 필드
/// (`word`, `winner`)는 생략하지 않고 `null`로 쓴다.
///
/// ```
/// use wordchain_core::{Event, PlayerId, RejectReason};
///
/// let event = Event::WordAccepted {
///     player: PlayerId::P0,
///     word: "능력".into(),
///     next_chars: vec!['력', '역'],
///     next_player: PlayerId::P1,
///     dead_end: false,
/// };
/// assert_eq!(
///     serde_json::to_string(&event).unwrap(),
///     r#"{"type":"word_accepted","player":0,"word":"능력","next_chars":["력","역"],"next_player":1,"dead_end":false}"#
/// );
///
/// let rejected = Event::WordRejected { player: PlayerId::P0, reason: RejectReason::BannedWord, word: None };
/// assert_eq!(
///     serde_json::to_string(&rejected).unwrap(),
///     r#"{"type":"word_rejected","player":0,"reason":"banned_word","word":null}"#
/// );
/// ```
#[derive(Debug, Clone, PartialEq, Eq, Serialize, Deserialize)]
#[serde(tag = "type", rename_all = "snake_case")]
pub enum Event {
    /// 대결이 시작됐다.
    MatchStarted {
        /// 첫 라운드의 선공(seed로 정해진다)
        first_player: PlayerId,
        /// 첫 라운드의 시작 단어
        start_word: String,
        /// 시작 단어를 이을 때 허용되는 첫 글자 목록
        next_chars: Vec<char>,
        /// 설정에서 받은 목표 횟수(화면 표시용)
        hits_to_win: u8,
    },
    /// 단어가 수락됐다. 턴이 상대에게 넘어가고 타이머가 0에서 시작한다.
    WordAccepted {
        /// 단어를 낸 플레이어
        player: PlayerId,
        /// 정규화된 표기
        word: String,
        /// 다음 단어의 허용 첫 글자 목록(끝글자 → 정방향 → 역방향 순)
        next_chars: Vec<char>,
        /// 다음 턴을 가진 플레이어
        next_player: PlayerId,
        /// 이 단어가 한방단어인가(이을 단어 수 0 — `MatchView::is_dead_end`와 같은 값, ADR-0063).
        /// 판정이 아니라 표시용이다: 참이면 다음 플레이어가 낼 수 있는 단어가 없다(예: `알루미늄` → `늄`·`윰`)
        dead_end: bool,
    },
    /// 단어가 거절됐다. 턴·타이머·점수·사용 단어 목록은 그대로다.
    WordRejected {
        /// 단어를 낸 플레이어
        player: PlayerId,
        /// 먼저 걸린 사유 하나
        reason: RejectReason,
        /// 정규화된 표기. 사전에 있고 금지어·금지 카테고리에 걸리지 않는 표기만 싣는다(ADR-0020).
        /// 이번 대결에서 끈 종류·지명이 아닌 고유명사인 명사도 싣지 않는다(ADR-0024)
        word: Option<String>,
    },
    /// 남은 시간이 경고 시점 이하로 처음 내려갔다(턴마다 한 번).
    TimerWarning {
        /// 턴을 가진 플레이어
        player: PlayerId,
        /// 그 시점의 실제 남은 시간(ms)
        remaining_ms: u32,
    },
    /// 공격이 성공했다(상대의 턴 실패). 바로 뒤에 `RoundReset` 또는 `MatchEnded`가 온다.
    AttackHit {
        /// 공격에 성공한 플레이어
        attacker: PlayerId,
        /// 턴에 실패해 타격을 입은 플레이어
        defender: PlayerId,
        /// 이 타격을 더한 뒤의 `[P0, P1]` 공격 성공 횟수
        hits: [u8; 2],
        /// 턴 실패의 원인
        cause: HitCause,
    },
    /// 새 라운드가 시작됐다. 사용 단어 목록은 유지된다(R4).
    RoundReset {
        /// 새 라운드 번호(2부터)
        round: u32,
        /// 새 라운드의 선공 = 방금 타격을 입은 플레이어
        first_player: PlayerId,
        /// 새 시작 단어
        start_word: String,
        /// 시작 단어를 이을 때 허용되는 첫 글자 목록
        next_chars: Vec<char>,
    },
    /// 대결이 끝났다.
    MatchEnded {
        /// 승자. `reason`이 `NoStartWord`일 때만 없다
        winner: Option<PlayerId>,
        /// 종료 원인
        reason: MatchEndReason,
        /// 최종 `[P0, P1]` 공격 성공 횟수
        hits: [u8; 2],
    },
    /// 명령의 형식은 맞지만 지금은 적용할 수 없어 상태를 바꾸지 않았다.
    CommandIgnored {
        /// 명령을 보낸 플레이어
        player: PlayerId,
        /// 무시한 이유
        reason: IgnoreReason,
    },
}

/// 단어 거절 사유. 선언 순서가 **판정 순서**이며 먼저 걸린 것 하나만 나온다 (ADR-0006, ADR-0016, ADR-0025).
///
/// ```
/// use wordchain_core::RejectReason;
///
/// assert_eq!(RejectReason::ALL.len(), 11);
/// assert!(RejectReason::WrongStartChar < RejectReason::AlreadyUsed);
/// assert_eq!(serde_json::to_string(&RejectReason::NotInDictionary).unwrap(), r#""not_in_dictionary""#);
/// // 한방단어 허용 설정에서 라운드의 첫 수로 낸 한방단어(예: `알루미늄`)
/// assert_eq!(
///     serde_json::to_string(&RejectReason::DeadEndOnFirstMove).unwrap(),
///     r#""dead_end_on_first_move""#
/// );
/// ```
#[derive(Debug, Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Serialize, Deserialize)]
#[serde(rename_all = "snake_case")]
pub enum RejectReason {
    /// 완성형 한글이 아닌 글자가 있다(예: `차표1`)
    InvalidInput,
    /// 2음절 미만(예: `차`)
    TooShort,
    /// 첫 글자가 허용 첫 글자 목록에 없다
    WrongStartChar,
    /// 이번 대결에서 이미 쓴 단어
    AlreadyUsed,
    /// 금지어
    BannedWord,
    /// 사전에 없다
    NotInDictionary,
    /// 명사 뜻이 없다(의존 명사 뜻만 있는 표기 포함)
    NotNoun,
    /// 이번 대결에서 쓰지 않는 종류(끈 종류, 지명이 아닌 고유명사)
    ExcludedWordKind,
    /// 금지 카테고리
    BannedCategory,
    /// 한방단어(금지 설정일 때만. 첫 수든 아니든 이 사유다)
    DeadEndWord,
    /// 한방단어 허용 설정에서 라운드의 첫 수로 낸 한방단어 (ADR-0025)
    DeadEndOnFirstMove,
}

impl RejectReason {
    /// 11종 전부, 판정 순서대로.
    pub const ALL: [RejectReason; 11] = [
        RejectReason::InvalidInput,
        RejectReason::TooShort,
        RejectReason::WrongStartChar,
        RejectReason::AlreadyUsed,
        RejectReason::BannedWord,
        RejectReason::NotInDictionary,
        RejectReason::NotNoun,
        RejectReason::ExcludedWordKind,
        RejectReason::BannedCategory,
        RejectReason::DeadEndWord,
        RejectReason::DeadEndOnFirstMove,
    ];
}

/// 턴 실패(타격)의 원인.
#[derive(Debug, Clone, Copy, PartialEq, Eq, Hash, Serialize, Deserialize)]
#[serde(rename_all = "snake_case")]
pub enum HitCause {
    /// 시간 초과
    Timeout,
    /// '모르겠어요'(턴 포기)
    GaveUp,
}

/// 대결 종료 원인.
#[derive(Debug, Clone, Copy, PartialEq, Eq, Hash, Serialize, Deserialize)]
#[serde(rename_all = "snake_case")]
pub enum MatchEndReason {
    /// 공격 성공 횟수가 목표에 도달
    HitsReached,
    /// 상대가 기권
    Forfeit,
    /// 새 시작 단어를 고를 수 없음(승자 없음)
    NoStartWord,
}

/// 명령을 무시한 이유.
#[derive(Debug, Clone, Copy, PartialEq, Eq, Hash, Serialize, Deserialize)]
#[serde(rename_all = "snake_case")]
pub enum IgnoreReason {
    /// 대결 중, 턴이 아닌 플레이어의 `SubmitWord`·`GiveUpTurn`
    NotYourTurn,
    /// 대결 시작 전이거나 끝난 뒤의 `SubmitWord`·`GiveUpTurn`·`Forfeit`
    NoMatchInProgress,
    /// AI가 앉은 자리의 `player`로 온 `SubmitWord`·`GiveUpTurn`·`Forfeit` (ABI 3, ADR-0050).
    /// 엔진의 `apply`는 이 값을 만들지 않는다 — AI를 운전하는 `wordchain-ai`의 `MatchDriver`가 만든다.
    AiControlled,
}
