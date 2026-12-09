//! 끝말잇기 배틀의 경험치와 레벨 (ADR-0064).
//!
//! - **규칙은 여기 한 곳**: 어떤 종료가 경험치를 주는가, 낱말 점수·승리 점수 표, 레벨 곡선.
//!   Kotlin은 계산하지 않고 이 값을 그린다(`CLAUDE.md` §2.1·§5).
//! - 순수 함수다: 시계·난수·파일·네트워크를 쓰지 않고 **저장하지 않는다**. 누적 경험치는 부르는 쪽이 넘겨주고 돌려받는다.
//! - 정수 계산만 쓴다(부동소수 없음). 넘침은 자르고(saturating) 패닉하지 않는다.
//!
//! | 항목 | 값 |
//! |---|---|
//! | 받는 조건 | 대결이 `hits_reached`로 끝났을 때만. 그만하기·연결 끊김·시작 단어 없음은 0 |
//! | 낱말 점수 | 내가 낸 단어가 수락된 수 × 2, 10개까지(최대 20) |
//! | 승리 점수 | 이겼을 때만: 쉬움 10, 보통 20, 어려움 35, 전문가 50, 가까운 친구 20 |
//! | 레벨 | 1부터 99까지, 내려가지 않는다. 다음 레벨까지 `min(40 + 20 × (n − 1), 400)` |
//! | 누적 상한 | 1,000,000 (넘는 값은 잘라서 계산한다) |
//!
//! ```
//! use wordchain_progress::{apply_result, EndKind, MatchResult, Opponent};
//!
//! // 누적 120에서 어려움 AI를 낱말 6개(예: `기차` → `차표` …)로 이기면 35 + 12 = 47을 받는다.
//! let applied = apply_result(
//!     120,
//!     MatchResult { opponent: Opponent::AiHard, end: EndKind::HitsReached, won: true, accepted_words: 6 },
//! );
//! assert_eq!(applied.gained, 47);
//! assert_eq!(applied.progress.total_xp, 167);
//! assert_eq!((applied.progress.level, applied.progress.level_xp, applied.progress.level_xp_needed), (3, 67, 80));
//! assert!(!applied.leveled_up);
//! ```

#![forbid(unsafe_code)]

#[cfg(test)]
mod tests;

/// 최고 레벨. 이 뒤로도 경험치는 쌓이지만 레벨·막대는 그대로다.
pub const MAX_LEVEL: u8 = 99;

/// 누적 경험치의 상한. 넘는 값은 이 값으로 자른다(저장 값이 손으로 고쳐졌어도 오류가 아니다).
pub const MAX_TOTAL_XP: u32 = 1_000_000;

/// 수락된 단어 하나의 낱말 점수.
pub const XP_PER_WORD: u32 = 2;

/// 낱말 점수로 세는 단어 수의 상한(이보다 많이 내도 이만큼만 센다).
pub const MAX_COUNTED_WORDS: u32 = 10;

/// 레벨 1 → 2에 필요한 경험치.
const FIRST_LEVEL_NEED: u32 = 40;
/// 레벨이 하나 오를 때마다 늘어나는 필요 경험치.
const NEED_STEP: u32 = 20;
/// 한 레벨에 필요한 경험치의 상한.
const MAX_LEVEL_NEED: u32 = 400;

/// 대결 상대. JSON 값은 [`Opponent::wire_name`]이다(`"ai_easy"` 등).
///
/// ```
/// use wordchain_progress::Opponent;
///
/// assert_eq!(Opponent::from_wire_name("ai_expert"), Some(Opponent::AiExpert));
/// assert_eq!(Opponent::Nearby.wire_name(), "nearby");
/// assert_eq!(Opponent::from_wire_name("hard"), None);
/// ```
#[derive(Clone, Copy, PartialEq, Eq, Debug)]
pub enum Opponent {
    /// AI 쉬움
    AiEasy,
    /// AI 보통
    AiNormal,
    /// AI 어려움
    AiHard,
    /// AI 전문가 (ADR-0063)
    AiExpert,
    /// 가까운 친구(BLE)
    Nearby,
}

impl Opponent {
    /// 다섯 가지 전부.
    pub const ALL: [Opponent; 5] = [
        Opponent::AiEasy,
        Opponent::AiNormal,
        Opponent::AiHard,
        Opponent::AiExpert,
        Opponent::Nearby,
    ];

    /// JSON에서 쓰는 이름(snake_case).
    pub const fn wire_name(self) -> &'static str {
        match self {
            Opponent::AiEasy => "ai_easy",
            Opponent::AiNormal => "ai_normal",
            Opponent::AiHard => "ai_hard",
            Opponent::AiExpert => "ai_expert",
            Opponent::Nearby => "nearby",
        }
    }

    /// JSON 이름으로 찾는다. 모르는 이름이면 `None`(FFI는 `invalid_command`로 돌려준다).
    pub fn from_wire_name(name: &str) -> Option<Opponent> {
        Opponent::ALL
            .into_iter()
            .find(|opponent| opponent.wire_name() == name)
    }
}

/// 대결이 끝난 까닭. JSON 값은 [`EndKind::wire_name`]이다.
///
/// ```
/// use wordchain_progress::EndKind;
///
/// assert_eq!(EndKind::from_wire_name("hits_reached"), Some(EndKind::HitsReached));
/// assert_eq!(EndKind::Disconnected.wire_name(), "disconnected");
/// ```
#[derive(Clone, Copy, PartialEq, Eq, Debug)]
pub enum EndKind {
    /// 풍선 셋이 터져서 끝남 — 경험치를 받는 유일한 종료
    HitsReached,
    /// 그만하기
    Forfeit,
    /// 새 시작 단어를 고를 수 없음
    NoStartWord,
    /// BLE 연결이 끊김
    Disconnected,
}

impl EndKind {
    /// 네 가지 전부.
    pub const ALL: [EndKind; 4] = [
        EndKind::HitsReached,
        EndKind::Forfeit,
        EndKind::NoStartWord,
        EndKind::Disconnected,
    ];

    /// JSON에서 쓰는 이름(snake_case).
    pub const fn wire_name(self) -> &'static str {
        match self {
            EndKind::HitsReached => "hits_reached",
            EndKind::Forfeit => "forfeit",
            EndKind::NoStartWord => "no_start_word",
            EndKind::Disconnected => "disconnected",
        }
    }

    /// JSON 이름으로 찾는다. 모르는 이름이면 `None`.
    pub fn from_wire_name(name: &str) -> Option<EndKind> {
        EndKind::ALL.into_iter().find(|end| end.wire_name() == name)
    }
}

/// 이 기기에서 본 대결 하나의 결과. JSON의 `result` 객체와 필드 이름이 같다.
#[derive(Clone, Copy, PartialEq, Eq, Debug)]
pub struct MatchResult {
    /// 상대
    pub opponent: Opponent,
    /// 끝난 까닭
    pub end: EndKind,
    /// 내가 이겼는가. `end`가 [`EndKind::HitsReached`]가 아니면 쓰지 않는다
    pub won: bool,
    /// 내가 낸 단어 가운데 수락된 수. [`MAX_COUNTED_WORDS`]를 넘는 값은 그만큼으로 센다
    pub accepted_words: u32,
}

/// 누적 경험치에서 얻은 레벨과 막대 값.
#[derive(Clone, Copy, PartialEq, Eq, Debug)]
pub struct Progress {
    /// 0..=[`MAX_TOTAL_XP`]로 자른 누적 경험치
    pub total_xp: u32,
    /// 1..=[`MAX_LEVEL`]
    pub level: u8,
    /// 이 레벨에서 쌓은 경험치(최고 레벨이면 0)
    pub level_xp: u32,
    /// 다음 레벨까지 필요한 전체량(최고 레벨이면 0)
    pub level_xp_needed: u32,
    /// 최고 레벨인가
    pub max_level: bool,
}

/// 대결 결과 하나를 더한 결과.
#[derive(Clone, Copy, PartialEq, Eq, Debug)]
pub struct Applied {
    /// 실제로 더해진 경험치(상한에서 잘린 뒤의 값)
    pub gained: u32,
    /// 레벨이 올랐는가
    pub leveled_up: bool,
    /// 더한 뒤의 레벨과 막대
    pub progress: Progress,
}

/// 요청 JSON `{"total_xp": …, "result": {…} | null}`과 같은 모양.
///
/// `total_xp`는 손으로 고친 저장 값도 받도록 `u64`로 두고 [`MAX_TOTAL_XP`]로 자른다.
/// `result`가 `None`이면 "지금 레벨만 알려 달라"는 요청이다.
#[derive(Clone, Copy, PartialEq, Eq, Debug)]
pub struct ProgressRequest {
    /// 저장해 둔 누적 경험치(0 이상)
    pub total_xp: u64,
    /// 방금 끝난 대결. 없으면 `None`
    pub result: Option<MatchResult>,
}

/// 성공 응답 JSON `{"ok":true,"gained":…,"leveled_up":…,"total_xp":…,"level":…,"level_xp":…,"level_xp_needed":…,"max_level":…}`과
/// 필드 이름·순서가 같다. `ok`는 늘 `true`다(오류 응답은 FFI가 만든다).
#[derive(Clone, Copy, PartialEq, Eq, Debug)]
pub struct ProgressResponse {
    /// 늘 `true`
    pub ok: bool,
    /// 실제로 더해진 경험치
    pub gained: u32,
    /// 레벨이 올랐는가
    pub leveled_up: bool,
    /// 더한 뒤의 누적 경험치(부르는 쪽이 이 값을 저장한다)
    pub total_xp: u32,
    /// 레벨
    pub level: u8,
    /// 이 레벨에서 쌓은 경험치
    pub level_xp: u32,
    /// 다음 레벨까지 필요한 전체량
    pub level_xp_needed: u32,
    /// 최고 레벨인가
    pub max_level: bool,
}

/// 상대별 승리 점수(이겼을 때만 더한다).
///
/// ```
/// use wordchain_progress::{win_xp, Opponent};
///
/// assert_eq!(win_xp(Opponent::AiEasy), 10);
/// assert_eq!(win_xp(Opponent::AiExpert), 50);
/// assert_eq!(win_xp(Opponent::Nearby), win_xp(Opponent::AiNormal));
/// ```
pub const fn win_xp(opponent: Opponent) -> u32 {
    match opponent {
        Opponent::AiEasy => 10,
        Opponent::AiNormal => 20,
        Opponent::AiHard => 35,
        Opponent::AiExpert => 50,
        Opponent::Nearby => 20,
    }
}

/// 대결 하나에서 받는 경험치(상한으로 자르기 전): `hits_reached`가 아니면 0,
/// 아니면 낱말 점수(수락된 단어 × 2, 10개까지) + 이겼을 때의 승리 점수. 잃는 경험치는 없다.
///
/// ```
/// use wordchain_progress::{xp_of, EndKind, MatchResult, Opponent};
///
/// let lost = MatchResult { opponent: Opponent::AiNormal, end: EndKind::HitsReached, won: false, accepted_words: 6 };
/// assert_eq!(xp_of(lost), 12); // 져도 낸 낱말만큼(예: `사과`·`과자` … 6개)
/// let quit = MatchResult { end: EndKind::Forfeit, ..lost };
/// assert_eq!(xp_of(quit), 0); // 그만하기는 0
/// ```
pub fn xp_of(result: MatchResult) -> u32 {
    if result.end != EndKind::HitsReached {
        return 0;
    }
    let words = result.accepted_words.min(MAX_COUNTED_WORDS);
    let word_xp = words.saturating_mul(XP_PER_WORD);
    let win = if result.won {
        win_xp(result.opponent)
    } else {
        0
    };
    word_xp.saturating_add(win)
}

/// 레벨 `level`에서 다음 레벨로 가는 데 필요한 경험치: `min(40 + 20 × (level − 1), 400)`.
/// 최고 레벨이거나 범위 밖(0)이면 0.
///
/// ```
/// use wordchain_progress::xp_for_next_level;
///
/// assert_eq!(xp_for_next_level(1), 40);
/// assert_eq!(xp_for_next_level(10), 220);
/// assert_eq!(xp_for_next_level(19), 400);
/// assert_eq!(xp_for_next_level(99), 0);
/// ```
pub fn xp_for_next_level(level: u8) -> u32 {
    if level == 0 || level >= MAX_LEVEL {
        return 0;
    }
    let steps = u32::from(level).saturating_sub(1);
    FIRST_LEVEL_NEED
        .saturating_add(NEED_STEP.saturating_mul(steps))
        .min(MAX_LEVEL_NEED)
}

/// 레벨 `level`에 닿는 누적 경험치. 0 이하는 0, [`MAX_LEVEL`]을 넘는 값은 최고 레벨의 값.
///
/// ```
/// use wordchain_progress::xp_to_reach;
///
/// assert_eq!(xp_to_reach(1), 0);
/// assert_eq!(xp_to_reach(3), 100);
/// assert_eq!(xp_to_reach(99), 35_780);
/// ```
pub fn xp_to_reach(level: u8) -> u32 {
    (1..level.min(MAX_LEVEL))
        .map(xp_for_next_level)
        .fold(0u32, u32::saturating_add)
}

/// 누적 경험치 → 레벨과 막대 값. 예: 120 → 레벨 3, 20 / 80.
///
/// ```
/// use wordchain_progress::{progress_of, MAX_TOTAL_XP};
///
/// let p = progress_of(120);
/// assert_eq!((p.level, p.level_xp, p.level_xp_needed, p.max_level), (3, 20, 80, false));
/// // 손으로 고친 큰 값은 잘라서 계산한다.
/// let top = progress_of(5_000_000);
/// assert_eq!((top.total_xp, top.level, top.max_level), (MAX_TOTAL_XP, 99, true));
/// ```
pub fn progress_of(total_xp: u32) -> Progress {
    let total_xp = total_xp.min(MAX_TOTAL_XP);
    let mut level: u8 = 1;
    let mut reached: u32 = 0;
    while level < MAX_LEVEL {
        let need = xp_for_next_level(level);
        let next = reached.saturating_add(need);
        if total_xp < next {
            return Progress {
                total_xp,
                level,
                level_xp: total_xp.saturating_sub(reached),
                level_xp_needed: need,
                max_level: false,
            };
        }
        reached = next;
        level = level.saturating_add(1);
    }
    Progress {
        total_xp,
        level: MAX_LEVEL,
        level_xp: 0,
        level_xp_needed: 0,
        max_level: true,
    }
}

/// 대결 결과 하나를 더한다. 예: 120 + (어려움에게 승리, 낱말 6개 = 35 + 12) → 167.
///
/// 앞의 누적은 먼저 [`MAX_TOTAL_XP`]로 자르고, 더한 값도 상한에서 멈춘다. `gained`는 실제로 더해진 값이다.
///
/// ```
/// use wordchain_progress::{apply_result, EndKind, MatchResult, Opponent};
///
/// // 누적 20에서 쉬움을 낱말 5개로 이기면 20을 받아 레벨 2가 된다.
/// let win = MatchResult { opponent: Opponent::AiEasy, end: EndKind::HitsReached, won: true, accepted_words: 5 };
/// let applied = apply_result(20, win);
/// assert_eq!((applied.gained, applied.progress.level, applied.leveled_up), (20, 2, true));
///
/// // 상한 근처: 계산은 70이지만 남은 만큼(10)만 더한다.
/// let expert = MatchResult { opponent: Opponent::AiExpert, accepted_words: 10, ..win };
/// let applied = apply_result(999_990, expert);
/// assert_eq!((applied.gained, applied.progress.total_xp), (10, 1_000_000));
/// ```
pub fn apply_result(total_xp: u32, result: MatchResult) -> Applied {
    let before = progress_of(total_xp);
    let after = progress_of(before.total_xp.saturating_add(xp_of(result)));
    Applied {
        gained: after.total_xp.saturating_sub(before.total_xp),
        leveled_up: after.level > before.level,
        progress: after,
    }
}

/// 요청 하나를 처리한다(JSON 요청·응답과 같은 모양 — `wc_progress_apply`가 감싼다).
///
/// ```
/// use wordchain_progress::{apply_request, ProgressRequest};
///
/// // {"total_xp":167,"result":null} → 지금 레벨만
/// let response = apply_request(&ProgressRequest { total_xp: 167, result: None });
/// assert_eq!((response.ok, response.gained, response.level, response.level_xp), (true, 0, 3, 67));
/// ```
pub fn apply_request(request: &ProgressRequest) -> ProgressResponse {
    let clamped = u32::try_from(request.total_xp)
        .unwrap_or(MAX_TOTAL_XP)
        .min(MAX_TOTAL_XP);
    let applied = match request.result {
        Some(result) => apply_result(clamped, result),
        None => Applied {
            gained: 0,
            leveled_up: false,
            progress: progress_of(clamped),
        },
    };
    let progress = applied.progress;
    ProgressResponse {
        ok: true,
        gained: applied.gained,
        leveled_up: applied.leveled_up,
        total_xp: progress.total_xp,
        level: progress.level,
        level_xp: progress.level_xp,
        level_xp_needed: progress.level_xp_needed,
        max_level: progress.max_level,
    }
}
