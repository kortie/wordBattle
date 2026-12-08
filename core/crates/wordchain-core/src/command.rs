//! 명령 (`docs/architecture.md` §4.2, `docs/ffi-contract.md` §4).

use serde::{Deserialize, Serialize};

use crate::config::{MatchConfig, PlayerId};

/// 엔진에 보내는 명령.
///
/// JSON에서는 `"type"` 필드로 구분한다(내부 태그, snake_case).
///
/// ```
/// use wordchain_core::{Command, PlayerId};
///
/// let command: Command =
///     serde_json::from_str(r#"{"type":"submit_word","player":0,"word":"기차"}"#).unwrap();
/// assert_eq!(command, Command::SubmitWord { player: PlayerId::P0, word: "기차".into() });
/// ```
#[derive(Debug, Clone, PartialEq, Eq, Serialize, Deserialize)]
#[serde(tag = "type", rename_all = "snake_case")]
pub enum Command {
    /// 새 대결을 시작한다. 어느 상태에서든 보낼 수 있고 진행 중이던 대결은 버려진다.
    StartMatch {
        /// 대결 설정
        config: MatchConfig,
    },
    /// 단어를 낸다. `word`는 입력 그대로이며 엔진이 정규화한다.
    SubmitWord {
        /// 단어를 낸 플레이어
        player: PlayerId,
        /// 입력한 그대로의 문자열
        word: String,
    },
    /// '모르겠어요' — 이번 턴을 포기한다. 즉시 턴 실패(상대의 공격 성공)다.
    GiveUpTurn {
        /// 턴을 포기하는 플레이어
        player: PlayerId,
    },
    /// 시간이 흘렀음을 알린다. 엔진은 시계를 읽지 않는다.
    Tick {
        /// 지난번 `Tick` 뒤로 흐른 시간(ms)
        elapsed_ms: u32,
    },
    /// "그만하기" — 대결 전체를 기권한다.
    Forfeit {
        /// 기권하는 플레이어
        player: PlayerId,
    },
}
