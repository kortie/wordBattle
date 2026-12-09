//! 이벤트를 사람이 읽는 한국어 문장으로 바꾼다.
//!
//! 거절 안내 문구는 `docs/game-rules.md` §9의 표를 따른다. 낸 단어는 엔진이 실어 준 때만 다시 보여 준다.

use wordchain_core::{
    Event, HitCause, IgnoreReason, MatchEndReason, PlayerId, RejectReason, TurnTimer,
};

/// 플레이어의 표시 이름. 닉네임 입력은 받지 않는다.
pub fn player_name(player: PlayerId) -> &'static str {
    if player == PlayerId::P0 {
        "1번 선수"
    } else {
        "2번 선수"
    }
}

/// 허용 첫 글자 목록을 `차 / 역`처럼 쓴다(글자를 문장 속에 끼워 넣지 않는다).
pub fn chars_text(chars: &[char]) -> String {
    chars
        .iter()
        .map(char::to_string)
        .collect::<Vec<_>>()
        .join(" / ")
}

/// 거절 사유별 안내 문구.
pub fn reject_message(reason: RejectReason) -> &'static str {
    match reason {
        RejectReason::InvalidInput => "한글로만 써 볼까요? 숫자, 영어, 기호는 쓸 수 없어요",
        RejectReason::TooShort => "두 글자 이상인 단어를 써 주세요",
        RejectReason::WrongStartChar => "첫 글자가 달라요. 아래 글자로 시작해 볼까요?",
        RejectReason::AlreadyUsed => "아까 나온 단어예요. 다른 단어를 찾아봐요",
        RejectReason::NotInDictionary => "아쉬워요! 사전에 없는 단어예요",
        RejectReason::NotNoun => "이름을 나타내는 말이 아니에요. 다른 단어를 찾아봐요",
        RejectReason::BannedWord
        | RejectReason::ExcludedWordKind
        | RejectReason::BannedCategory => {
            "이번 대결에서는 쓸 수 없는 단어예요. 다른 단어를 찾아봐요"
        }
        RejectReason::DeadEndWord => "이 단어 다음에는 이을 단어가 없어요. 다른 단어를 찾아봐요",
        RejectReason::DeadEndOnFirstMove => {
            "이 단어 다음에는 이을 단어가 없어요. 처음에는 상대가 이을 수 있는 단어를 내 봐요"
        }
    }
}

/// 수락된 단어가 한방단어일 때(`word_accepted.dead_end`) 다음 선수에게 보이는 안내 (ADR-0063 남은 결정 3).
/// 앱 문구는 `docs/game-rules.md` §9와 `kid-safety-reviewer` 검토로 정한다 — 이 줄은 CLI용이다.
pub const DEAD_END_HINT: &str = "이 글자로 시작하는 낱말이 없어요. '모르겠어요'(/모름)를 눌러요";

fn score(hits: [u8; 2]) -> String {
    format!(
        "{} {} : {} {}",
        player_name(PlayerId::P0),
        hits[0],
        hits[1],
        player_name(PlayerId::P1)
    )
}

/// 이벤트 하나를 한 줄(또는 여러 줄)의 안내로 바꾼다.
pub fn describe(event: &Event) -> String {
    match event {
        Event::MatchStarted {
            first_player,
            start_word,
            next_chars,
            hits_to_win,
        } => format!(
            "대결 시작! 먼저 {hits_to_win}번 공격에 성공하면 이겨요.\n시작 단어: {start_word}\n먼저 하는 선수: {}\n첫 글자: {}",
            player_name(*first_player),
            chars_text(next_chars)
        ),
        Event::WordAccepted {
            player,
            word,
            next_chars,
            next_player,
            dead_end,
        } => {
            let mut text = format!(
                "좋아요! {}: {word}\n다음 차례: {}\n첫 글자: {}",
                player_name(*player),
                player_name(*next_player),
                chars_text(next_chars)
            );
            if *dead_end {
                text.push('\n');
                text.push_str(DEAD_END_HINT);
            }
            text
        }
        Event::WordRejected { reason, word, .. } => match word {
            Some(word) => format!("{}\n낸 단어: {word}", reject_message(*reason)),
            None => reject_message(*reason).to_string(),
        },
        Event::TimerWarning { remaining_ms, .. } => {
            format!("서둘러요! 남은 시간 {}", seconds_text(*remaining_ms))
        }
        Event::AttackHit {
            attacker,
            hits,
            cause,
            ..
        } => {
            let why = match cause {
                HitCause::Timeout => "시간이 다 됐어요.",
                HitCause::GaveUp => "다음에 다시 도전해요.",
            };
            format!(
                "{why} {}의 공격 성공!\n점수: {}",
                player_name(*attacker),
                score(*hits)
            )
        }
        Event::RoundReset {
            round,
            first_player,
            start_word,
            next_chars,
        } => format!(
            "{round}라운드 시작!\n시작 단어: {start_word}\n먼저 하는 선수: {}\n첫 글자: {}",
            player_name(*first_player),
            chars_text(next_chars)
        ),
        Event::MatchEnded {
            winner,
            reason,
            hits,
        } => {
            let headline = match (winner, reason) {
                (Some(winner), MatchEndReason::Forfeit) => {
                    format!("대결을 그만했어요. {}의 승리!", player_name(*winner))
                }
                (Some(winner), _) => format!("대결 끝! {}의 승리!", player_name(*winner)),
                (None, _) => "새 시작 단어가 없어서 대결을 여기서 마쳐요.".to_string(),
            };
            format!("{headline}\n최종 점수: {}", score(*hits))
        }
        Event::CommandIgnored { reason, .. } => match reason {
            IgnoreReason::NotYourTurn => "지금은 친구 차례예요".to_string(),
            IgnoreReason::NoMatchInProgress => "지금은 진행 중인 대결이 없어요".to_string(),
            IgnoreReason::AiControlled => "그 자리는 컴퓨터가 두고 있어요".to_string(),
        },
    }
}

/// 밀리초를 `12.3초`처럼 쓴다(정수 연산만 쓴다).
pub fn seconds_text(ms: u32) -> String {
    format!("{}.{}초", ms / 1_000, (ms % 1_000) / 100)
}

/// 입력 줄 앞에 보여 주는 안내.
pub fn prompt(timer: &TurnTimer, next_chars: &[char]) -> String {
    format!(
        "[{}] 남은 시간 {} | 첫 글자: {} > ",
        player_name(timer.player),
        seconds_text(timer.remaining_ms),
        chars_text(next_chars)
    )
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn hidden_reasons_share_one_message() {
        let message = reject_message(RejectReason::BannedWord);
        assert_eq!(message, reject_message(RejectReason::ExcludedWordKind));
        assert_eq!(message, reject_message(RejectReason::BannedCategory));
    }

    #[test]
    fn rejected_word_is_shown_only_when_the_engine_carries_it() {
        let shown = describe(&Event::WordRejected {
            player: PlayerId::P0,
            reason: RejectReason::WrongStartChar,
            word: Some("사과".into()),
        });
        assert!(shown.contains("사과"));
        let hidden = describe(&Event::WordRejected {
            player: PlayerId::P0,
            reason: RejectReason::WrongStartChar,
            word: None,
        });
        assert_eq!(hidden, reject_message(RejectReason::WrongStartChar));
    }

    #[test]
    fn dead_end_acceptance_adds_the_hint_line() {
        let event = |dead_end| Event::WordAccepted {
            player: PlayerId::P0,
            word: "알루미늄".into(),
            next_chars: vec!['늄', '윰'],
            next_player: PlayerId::P1,
            dead_end,
        };
        assert!(describe(&event(true)).ends_with(DEAD_END_HINT));
        assert!(!describe(&event(false)).contains(DEAD_END_HINT));
        assert!(describe(&event(false)).contains("늄 / 윰"));
    }

    #[test]
    fn messages_do_not_blame() {
        for reason in RejectReason::ALL {
            let message = reject_message(reason);
            for banned in ["틀렸", "잘못", "안 돼"] {
                assert!(!message.contains(banned), "{message}");
            }
        }
    }

    #[test]
    fn seconds_and_chars_formatting() {
        assert_eq!(seconds_text(12_345), "12.3초");
        assert_eq!(seconds_text(30_000), "30.0초");
        assert_eq!(chars_text(&['력', '역']), "력 / 역");
    }
}
