//! 2인 핫시트 대결 한 판을 입력·출력·시계에 대해 돌리는 루프.
//!
//! 시계는 여기(CLI)에서만 읽고, 잰 시간은 `Tick`으로 엔진에 넣는다. 엔진은 시계를 모른다.

use std::io::{BufRead, Write};

use serde::Serialize;
use thiserror::Error;
use wordchain_core::{Command, EngineError, Event, GameState, MatchConfig, TurnTimer, WordLookup};

use crate::render;

/// '모르겠어요'(턴 포기) 입력.
pub const GIVE_UP_INPUT: &str = "/모름";
/// "그만하기"(대결 기권) 입력.
pub const FORFEIT_INPUT: &str = "/그만";

/// CLI 실행 에러.
#[derive(Debug, Error)]
pub enum CliError {
    /// 엔진이 명령을 처리하지 못했다.
    #[error("엔진 오류: {0}")]
    Engine(#[from] EngineError),
    /// 터미널 입출력 실패.
    #[error("입출력 오류: {0}")]
    Io(#[from] std::io::Error),
    /// JSON으로 쓰지 못했다.
    #[error("JSON 오류: {0}")]
    Json(#[from] serde_json::Error),
    /// AI 운전기가 명령을 처리하지 못했다(`simulate`).
    #[error("AI 대결 오류: {0}")]
    Ai(#[from] wordchain_ai::DriverError),
    /// `simulate --check`: 수용 기준(ADR-0051)에 못 미치는 짝이 있다.
    #[error("수용 기준에 못 미치는 짝이 있어요 (짝마다 82.5% 이상, 무효 대결 0)")]
    AcceptanceFailed,
    /// 사전 DB를 열지 못했다.
    #[error("사전을 열 수 없어요: {path}\n  원인: {source}\n  사전 DB를 먼저 만들거나(dict-builder), --dict PATH로 위치를 알려 주세요. 시연용 표본 사전으로 해 보려면 --demo를 붙여요")]
    DictOpen {
        /// 열려던 경로
        path: String,
        /// `wordchain-dict`의 열기 에러
        #[source]
        source: wordchain_dict::DictOpenError,
    },
}

/// 턴 시간을 재는 시계. 실제 시계는 `main`에서만 만든다.
pub trait Clock {
    /// 지금부터 다시 잰다(입력을 기다리기 직전에 부른다).
    fn restart(&mut self);
    /// `restart` 뒤로 흐른 시간(ms).
    fn elapsed_ms(&mut self) -> u32;
}

/// `--json`으로 출력하는 원본 기록 한 줄. 모양은 FFI 응답(`docs/ffi-contract.md` §3)과 같고 `command`가 더 있다.
#[derive(Debug, Serialize)]
struct JsonRecord<'a> {
    command: &'a Command,
    ok: bool,
    events: &'a [Event],
    timer: Option<TurnTimer>,
}

/// 대결 한 판의 실행기.
pub struct Session<'a, W: Write> {
    dict: &'a dyn WordLookup,
    state: GameState,
    out: W,
    json: bool,
    /// 지금 이어야 할 첫 글자 목록(이벤트에서 받은 값을 그대로 보관한다)
    next_chars: Vec<char>,
}

impl<'a, W: Write> Session<'a, W> {
    /// 사전과 출력 대상을 정한다. `json`이 참이면 명령마다 원본 이벤트 기록(JSON 한 줄)도 쓴다.
    pub fn new(dict: &'a dyn WordLookup, out: W, json: bool) -> Self {
        Session {
            dict,
            state: GameState::new(),
            out,
            json,
            next_chars: Vec::new(),
        }
    }

    /// 대결을 시작해 끝날 때까지(또는 입력이 끝날 때까지) 돌린다.
    pub fn run(
        &mut self,
        config: MatchConfig,
        input: &mut dyn BufRead,
        clock: &mut dyn Clock,
    ) -> Result<(), CliError> {
        writeln!(
            self.out,
            "단어를 쓰고 엔터를 눌러요. 모르겠으면 {GIVE_UP_INPUT}, 그만하려면 {FORFEIT_INPUT}"
        )?;
        self.apply(Command::StartMatch { config })?;

        while let Some(timer) = self.state.turn_timer() {
            write!(self.out, "{}", render::prompt(&timer, &self.next_chars))?;
            self.out.flush()?;

            // 연출·안내를 읽는 시간은 재지 않는다: 입력을 기다리기 직전부터 잰다.
            clock.restart();
            let mut line = String::new();
            if input.read_line(&mut line)? == 0 {
                writeln!(self.out, "\n입력이 끝나서 대결을 마쳐요.")?;
                return Ok(());
            }
            let elapsed_ms = clock.elapsed_ms();

            // 입력하는 동안 흐른 시간을 먼저 넣는다. 시간 초과가 났다면 이 입력은 지난 턴의 것이므로 버린다.
            let events = self.apply(Command::Tick { elapsed_ms })?;
            if events.iter().any(|e| matches!(e, Event::AttackHit { .. })) {
                continue;
            }

            let player = timer.player;
            let text = line.trim();
            let command = if text == GIVE_UP_INPUT {
                Command::GiveUpTurn { player }
            } else if text == FORFEIT_INPUT {
                Command::Forfeit { player }
            } else {
                Command::SubmitWord {
                    player,
                    word: line.clone(),
                }
            };
            self.apply(command)?;
        }
        Ok(())
    }

    /// 명령 하나를 적용하고 결과를 출력한다.
    fn apply(&mut self, command: Command) -> Result<Vec<Event>, CliError> {
        let events = self.state.apply(self.dict, command.clone())?;
        for event in &events {
            match event {
                Event::MatchStarted { next_chars, .. }
                | Event::WordAccepted { next_chars, .. }
                | Event::RoundReset { next_chars, .. } => self.next_chars = next_chars.clone(),
                _ => {}
            }
            writeln!(self.out, "{}", render::describe(event))?;
        }
        if self.json {
            let record = JsonRecord {
                command: &command,
                ok: true,
                events: &events,
                timer: self.state.turn_timer(),
            };
            writeln!(self.out, "{}", serde_json::to_string(&record)?)?;
        }
        Ok(events)
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    use crate::demo_dict::DemoDictionary;
    use std::collections::VecDeque;
    use wordchain_core::PlayerId;

    /// 미리 적어 둔 시간을 차례로 돌려주는 시계.
    struct ScriptedClock(VecDeque<u32>);

    impl Clock for ScriptedClock {
        fn restart(&mut self) {}
        fn elapsed_ms(&mut self) -> u32 {
            self.0.pop_front().unwrap_or(100)
        }
    }

    fn run(input: &str, times: &[u32], json: bool, hits_to_win: u8) -> String {
        let dict = DemoDictionary::new();
        let mut out = Vec::new();
        let mut config = MatchConfig::new(42);
        config.hits_to_win = hits_to_win;
        let mut clock = ScriptedClock(times.iter().copied().collect());
        Session::new(&dict, &mut out, json)
            .run(config, &mut input.as_bytes(), &mut clock)
            .unwrap();
        String::from_utf8(out).unwrap()
    }

    fn json_events(output: &str) -> Vec<Event> {
        output
            .lines()
            .filter(|line| line.starts_with('{'))
            .flat_map(|line| {
                let value: serde_json::Value = serde_json::from_str(line).unwrap();
                assert_eq!(value["ok"], serde_json::json!(true));
                serde_json::from_value::<Vec<Event>>(value["events"].clone()).unwrap()
            })
            .collect()
    }

    #[test]
    fn giving_up_three_times_ends_the_match() {
        let output = run("/모름\n/모름\n/모름\n", &[], true, 3);
        let events = json_events(&output);
        assert!(matches!(events.first(), Some(Event::MatchStarted { .. })));
        assert!(matches!(
            events.last(),
            Some(Event::MatchEnded { winner: Some(_), hits, .. }) if hits.contains(&3)
        ));
        assert!(output.contains("대결 끝!"));
    }

    #[test]
    fn slow_input_times_out_and_the_late_word_is_discarded() {
        // 35초 뒤에 온 입력은 시간 초과(30초 — ADR-0061)로 버려지고, 그 뒤 기권으로 끝난다.
        let output = run("아무말\n/그만\n", &[35_000, 100], true, 3);
        let events = json_events(&output);
        assert!(events.iter().any(|e| matches!(e, Event::AttackHit { .. })));
        assert!(!events
            .iter()
            .any(|e| matches!(e, Event::WordRejected { .. })));
        assert!(matches!(
            events.last(),
            Some(Event::MatchEnded {
                reason: wordchain_core::MatchEndReason::Forfeit,
                ..
            })
        ));
        assert!(output.contains("시간이 다 됐어요."));
    }

    #[test]
    fn input_after_25_seconds_is_still_in_time() {
        // 25초는 예전 제한시간(20초)을 넘지만 30초 안이다: 입력이 판정된다(여기서는 영문이라 거절).
        let output = run("abc\n/그만\n", &[25_000, 100], true, 3);
        let events = json_events(&output);
        assert!(!events.iter().any(|e| matches!(e, Event::AttackHit { .. })));
        assert!(events
            .iter()
            .any(|e| matches!(e, Event::WordRejected { .. })));
    }

    #[test]
    fn rejected_input_keeps_the_turn_and_shows_a_kind_message() {
        let output = run("abc\n/그만\n", &[1_000, 1_000], false, 3);
        assert!(output.contains("한글로만 써 볼까요?"));
        assert!(
            !output.contains('{'),
            "--json이 없으면 원본 기록을 쓰지 않는다"
        );
        assert!(output.contains("대결을 그만했어요."));
    }

    #[test]
    fn end_of_input_stops_quietly() {
        let output = run("", &[], false, 3);
        assert!(output.contains("입력이 끝나서 대결을 마쳐요."));
    }

    #[test]
    fn a_word_can_be_accepted_through_the_loop() {
        // seed 42의 시작 단어에서 이을 수 있는 표본 단어를 찾아 낸다.
        let dict = DemoDictionary::new();
        let mut state = GameState::new();
        let events = state
            .apply(
                &dict,
                Command::StartMatch {
                    config: MatchConfig::new(42),
                },
            )
            .unwrap();
        let Event::MatchStarted {
            next_chars,
            first_player,
            ..
        } = &events[0]
        else {
            panic!("{events:?}")
        };
        let candidates = [
            "차표",
            "과자",
            "무지개",
            "교실",
            "다리",
            "유리",
            "방학",
            "자두",
            "비누",
            "이불",
            "거북이",
            "박수",
            "필통",
            "이름",
            "구두",
        ];
        let word = candidates
            .iter()
            .find(|w| next_chars.contains(&w.chars().next().unwrap()))
            .unwrap();
        let output = run(&format!("{word}\n/그만\n"), &[3_000, 500], true, 3);
        let events = json_events(&output);
        assert!(events.iter().any(|e| matches!(
            e,
            Event::WordAccepted { player, word: w, .. } if player == first_player && w == word
        )));
        assert!(output.contains(render::player_name(PlayerId::P0)));
    }
}
