//! JSON 계약 테스트 (`docs/ffi-contract.md` §11).
//!
//! 계약 문서의 JSON 예시를 **문서에서 그대로 읽어** `Command`/`Event`로 읽고, 다시 쓴 값이 같은지 본다.
//! 비교는 문자열이 아니라 JSON 값으로 한다(공백·키 순서는 계약이 아니다).

use serde_json::{json, Value};

use super::*;
use crate::{
    BattleMode, CategoryId, IgnoreReason, MatchEndReason, RuleOptions, TIMER_WARNING_MS,
    TURN_TIME_MS,
};

/// 계약 문서 원문(컴파일할 때 포함한다. 실행 중 파일을 읽지 않는다).
const CONTRACT: &str = include_str!("../../../../../docs/ffi-contract.md");

/// `start` 제목부터 `end` 제목 전까지의 본문.
fn section(start: &str, end: &str) -> &'static str {
    let from = CONTRACT
        .find(start)
        .unwrap_or_else(|| panic!("절이 없다: {start}"));
    let len = CONTRACT[from..]
        .find(end)
        .unwrap_or_else(|| panic!("절이 없다: {end}"));
    &CONTRACT[from..from + len]
}

/// 본문의 ```json 블록을 JSON 값으로 읽는다.
fn json_blocks(text: &str) -> Vec<Value> {
    let mut blocks = Vec::new();
    let mut rest = text;
    while let Some(open) = rest.find("```json\n") {
        let body = &rest[open + "```json\n".len()..];
        let close = body.find("```").expect("닫히지 않은 json 블록");
        blocks.push(serde_json::from_str(&body[..close]).expect("예시가 JSON이 아니다"));
        rest = &body[close + 3..];
    }
    blocks
}

fn round_trip_command(example: &Value) -> Command {
    let command: Command = serde_json::from_value(example.clone())
        .unwrap_or_else(|e| panic!("명령 예시를 읽지 못했다: {example} ({e})"));
    assert_eq!(&serde_json::to_value(&command).unwrap(), example);
    // 문자열로 쓰고 다시 읽어도 같다(u64 seed가 double을 거치지 않는지 포함).
    let text = serde_json::to_string(&command).unwrap();
    assert_eq!(serde_json::from_str::<Command>(&text).unwrap(), command);
    command
}

fn round_trip_event(example: &Value) -> Event {
    let event: Event = serde_json::from_value(example.clone())
        .unwrap_or_else(|e| panic!("이벤트 예시를 읽지 못했다: {example} ({e})"));
    assert_eq!(&serde_json::to_value(&event).unwrap(), example);
    event
}

#[test]
fn every_command_example_in_the_contract_round_trips() {
    let examples = json_blocks(section("\n## 4. 명령", "\n## 5. 이벤트"));
    assert_eq!(
        examples.len(),
        7,
        "§4의 예시 수가 바뀌었다 — 테스트를 함께 갱신한다"
    );
    let commands: Vec<Command> = examples.iter().map(round_trip_command).collect();

    // §4.1 start_match
    assert_eq!(
        commands[0],
        Command::StartMatch {
            config: MatchConfig {
                battle_mode: BattleMode::Tank,
                hits_to_win: 3,
                banned_words: vec!["차표".into(), "사탕".into()],
                banned_categories: vec![CategoryId::new("specialized")],
                rules: RuleOptions::default(),
                seed: 42,
            }
        }
    );
    // seed 경계 예시 2개: u64 최댓값, 2^53+1
    let seeds: Vec<u64> = commands[1..3]
        .iter()
        .map(|c| match c {
            Command::StartMatch { config } => config.seed,
            other => panic!("{other:?}"),
        })
        .collect();
    assert_eq!(seeds, vec![u64::MAX, 9_007_199_254_740_993]);
    // §4.2~§4.5
    assert_eq!(
        commands[3..],
        [
            Command::SubmitWord {
                player: P0,
                word: " 차 표 ".into()
            },
            Command::GiveUpTurn { player: P1 },
            Command::Tick { elapsed_ms: 100 },
            Command::Forfeit { player: P1 },
        ]
    );
}

#[test]
fn seed_boundaries_are_written_as_exact_integers() {
    for seed in [u64::MAX, 9_007_199_254_740_993, 0] {
        let text = serde_json::to_string(&Command::StartMatch {
            config: MatchConfig::new(seed),
        })
        .unwrap();
        assert!(text.contains(&format!("\"seed\":{seed}}}")), "{text}");
    }
}

#[test]
fn every_event_example_in_the_contract_round_trips() {
    let examples = json_blocks(section("\n## 5. 이벤트", "\n### 5.9 응답 전체 예시"));
    assert_eq!(
        examples.len(),
        22,
        "§5.1~§5.8의 예시 수가 바뀌었다 — 테스트를 함께 갱신한다"
    );
    let events: Vec<Event> = examples.iter().map(round_trip_event).collect();

    let reject = |reason, word: Option<&str>| Event::WordRejected {
        player: P0,
        reason,
        word: word.map(str::to_string),
    };
    let expected = vec![
        Event::MatchStarted {
            first_player: P0,
            start_word: "기차".into(),
            next_chars: vec!['차'],
            hits_to_win: 3,
        },
        Event::WordAccepted {
            player: P0,
            word: "능력".into(),
            next_chars: vec!['력', '역'],
            next_player: P1,
            dead_end: false,
        },
        reject(RejectReason::InvalidInput, None),
        reject(RejectReason::TooShort, None),
        reject(RejectReason::WrongStartChar, Some("사과")),
        reject(RejectReason::WrongStartChar, None),
        reject(RejectReason::AlreadyUsed, Some("차표")),
        reject(RejectReason::BannedWord, None),
        reject(RejectReason::NotInDictionary, None),
        reject(RejectReason::NotNoun, Some("차갑다")),
        reject(RejectReason::ExcludedWordKind, None),
        reject(RejectReason::BannedCategory, None),
        reject(RejectReason::DeadEndWord, Some("차륜")),
        reject(RejectReason::DeadEndOnFirstMove, Some("알루미늄")),
        Event::TimerWarning {
            player: P0,
            remaining_ms: 5_000,
        },
        attack(P0, P1, [1, 0], HitCause::Timeout),
        Event::RoundReset {
            round: 2,
            first_player: P1,
            start_word: "녹차".into(),
            next_chars: vec!['차'],
        },
        Event::MatchEnded {
            winner: Some(P0),
            reason: MatchEndReason::HitsReached,
            hits: [3, 1],
        },
        Event::MatchEnded {
            winner: Some(P0),
            reason: MatchEndReason::Forfeit,
            hits: [1, 2],
        },
        Event::MatchEnded {
            winner: None,
            reason: MatchEndReason::NoStartWord,
            hits: [1, 1],
        },
        Event::CommandIgnored {
            player: P0,
            reason: IgnoreReason::NotYourTurn,
        },
        Event::CommandIgnored {
            player: P1,
            reason: IgnoreReason::NoMatchInProgress,
        },
    ];
    assert_eq!(events, expected);

    // 거절 사유 11종이 예시에 모두 있다.
    for reason in RejectReason::ALL {
        assert!(events
            .iter()
            .any(|e| matches!(e, Event::WordRejected { reason: r, .. } if *r == reason)));
    }
}

#[test]
fn response_examples_events_and_timer_round_trip() {
    // §3과 §5.9의 응답 예시: `events`는 Event 목록으로, `timer`는 TurnTimer 또는 null로 읽고 쓴다.
    let mut responses = json_blocks(section("\n## 3. 응답 형식", "\n### 3.1"));
    responses.extend(json_blocks(section(
        "\n### 5.9 응답 전체 예시",
        "\n## 6. 오류 응답",
    )));
    let ok: Vec<&Value> = responses
        .iter()
        .filter(|r| r["ok"] == json!(true))
        .collect();
    assert_eq!(
        ok.len(),
        10,
        "응답 예시 수가 바뀌었다 — 테스트를 함께 갱신한다"
    );
    for response in ok {
        let events: Vec<Event> = serde_json::from_value(response["events"].clone()).unwrap();
        assert_eq!(serde_json::to_value(&events).unwrap(), response["events"]);
        let timer: Option<TurnTimer> = serde_json::from_value(response["timer"].clone()).unwrap();
        assert_eq!(serde_json::to_value(timer).unwrap(), response["timer"]);
        if let Some(timer) = timer {
            assert_eq!(timer.limit_ms, TURN_TIME_MS);
        }
    }
}

#[test]
fn engine_output_matches_the_contract_shapes() {
    // 실제 엔진이 낸 이벤트·타이머를 쓴 JSON이 §5.9의 예시와 같은 값이다.
    let dict = base_dict().with_start_word("녹차");
    let mut g = Game::start(&dict, &config(), P0, "기차");
    assert_eq!(
        serde_json::to_value(&g.started).unwrap(),
        json!({"type":"match_started","first_player":0,"start_word":"기차","next_chars":["차"],"hits_to_win":3})
    );
    assert_eq!(
        serde_json::to_value(g.state.turn_timer()).unwrap(),
        json!({"player":0,"remaining_ms":30000,"limit_ms":30000})
    );
    g.tick(11_000);
    assert_eq!(
        serde_json::to_value(g.submit(P0, "사과")).unwrap(),
        json!([{"type":"word_rejected","player":0,"reason":"wrong_start_char","word":"사과"}])
    );
    assert_eq!(
        serde_json::to_value(g.state.turn_timer()).unwrap(),
        json!({"player":0,"remaining_ms":19000,"limit_ms":30000})
    );
    assert_eq!(
        serde_json::to_value(g.submit(P0, "차삐삐")).unwrap(),
        json!([{"type":"word_rejected","player":0,"reason":"not_in_dictionary","word":null}])
    );
    assert_eq!(
        serde_json::to_value(g.submit(P1, "차표")).unwrap(),
        json!([{"type":"command_ignored","player":1,"reason":"not_your_turn"}])
    );
    assert_eq!(
        serde_json::to_value(g.submit(P0, "차표")).unwrap(),
        json!([{"type":"word_accepted","player":0,"word":"차표","next_chars":["표"],"next_player":1,"dead_end":false}])
    );
    assert_eq!(
        serde_json::to_value(g.tick(30_000)).unwrap(),
        json!([
            {"type":"attack_hit","attacker":0,"defender":1,"hits":[1,0],"cause":"timeout"},
            {"type":"round_reset","round":2,"first_player":1,"start_word":"녹차","next_chars":["차"]}
        ])
    );
    assert_eq!(
        serde_json::to_value(g.forfeit(P1)).unwrap(),
        json!([{"type":"match_ended","winner":0,"reason":"forfeit","hits":[1,0]}])
    );
    assert_eq!(
        serde_json::to_value(g.state.turn_timer()).unwrap(),
        Value::Null
    );
    assert_eq!(serde_json::to_value(g.tick(100)).unwrap(), json!([]));
    assert_eq!(TIMER_WARNING_MS, 5_000);
}

#[test]
fn enum_values_are_snake_case_strings() {
    let modes: Vec<Value> = [
        BattleMode::Tank,
        BattleMode::ArmWrestling,
        BattleMode::TugOfWar,
        BattleMode::RobotBoxing,
    ]
    .iter()
    .map(|m| serde_json::to_value(m).unwrap())
    .collect();
    assert_eq!(
        modes,
        vec![
            json!("tank"),
            json!("arm_wrestling"),
            json!("tug_of_war"),
            json!("robot_boxing")
        ]
    );
    let reasons: Vec<Value> = RejectReason::ALL
        .iter()
        .map(|r| serde_json::to_value(r).unwrap())
        .collect();
    assert_eq!(
        reasons,
        vec![
            json!("invalid_input"),
            json!("too_short"),
            json!("wrong_start_char"),
            json!("already_used"),
            json!("banned_word"),
            json!("not_in_dictionary"),
            json!("not_noun"),
            json!("excluded_word_kind"),
            json!("banned_category"),
            json!("dead_end_word"),
            json!("dead_end_on_first_move"),
        ]
    );
    assert_eq!(
        serde_json::to_value(HitCause::GaveUp).unwrap(),
        json!("gave_up")
    );
}

/// `docs/ffi-contract.md` §14.3의 예시(ABI 3). core의 `apply`는 이 값을 만들지 않는다(운전기가 만든다).
#[test]
fn section_14_3_ai_controlled_example_matches() {
    let event = Event::CommandIgnored {
        player: P1,
        reason: IgnoreReason::AiControlled,
    };
    let text = r#"{"type":"command_ignored","player":1,"reason":"ai_controlled"}"#;
    assert_eq!(serde_json::to_string(&event).unwrap(), text);
    assert_eq!(serde_json::from_str::<Event>(text).unwrap(), event);
}

#[test]
fn malformed_commands_are_rejected_at_read_time() {
    let bad = [
        // 플레이어가 0·1이 아님
        r#"{"type":"submit_word","player":2,"word":"기차"}"#,
        r#"{"type":"give_up_turn","player":-1}"#,
        r#"{"type":"forfeit","player":"0"}"#,
        // 모르는 type
        r#"{"type":"pause"}"#,
        r#"{"player":0,"word":"기차"}"#,
        // 빠진 필드
        r#"{"type":"submit_word","player":0}"#,
        r#"{"type":"tick"}"#,
        // 숫자가 형의 범위 밖·정수가 아님
        r#"{"type":"tick","elapsed_ms":-1}"#,
        r#"{"type":"tick","elapsed_ms":4294967296}"#,
        r#"{"type":"tick","elapsed_ms":1.5}"#,
        // 정수 enum
        r#"{"type":"start_match","config":{"battle_mode":0,"hits_to_win":3,"banned_words":[],"banned_categories":[],"rules":{"dueum_forward":true,"dueum_reverse":false,"allow_dead_end_words":true,"allow_dialect":true,"allow_north_korean":true,"allow_archaic":true,"allow_opendict_only":true},"seed":1}}"#,
    ];
    for text in bad {
        assert!(serde_json::from_str::<Command>(text).is_err(), "{text}");
    }

    // start_match: 필드 하나라도 빠지면 오류(기본값으로 채우지 않는다), hits_to_win 256·음수는 형 오류
    let full = json!({"type":"start_match","config":{"battle_mode":"tank","hits_to_win":3,"banned_words":[],"banned_categories":[],"rules":{"dueum_forward":true,"dueum_reverse":false,"allow_dead_end_words":true,"allow_dialect":true,"allow_north_korean":true,"allow_archaic":true,"allow_opendict_only":true},"seed":1}});
    assert!(serde_json::from_value::<Command>(full.clone()).is_ok());
    for key in [
        "battle_mode",
        "hits_to_win",
        "banned_words",
        "banned_categories",
        "rules",
        "seed",
    ] {
        let mut broken = full.clone();
        broken["config"].as_object_mut().unwrap().remove(key);
        assert!(
            serde_json::from_value::<Command>(broken).is_err(),
            "{key} 없음"
        );
    }
    for key in [
        "dueum_forward",
        "dueum_reverse",
        "allow_dead_end_words",
        "allow_dialect",
        "allow_north_korean",
        "allow_archaic",
        "allow_opendict_only",
    ] {
        let mut broken = full.clone();
        broken["config"]["rules"]
            .as_object_mut()
            .unwrap()
            .remove(key);
        assert!(
            serde_json::from_value::<Command>(broken).is_err(),
            "rules.{key} 없음"
        );
    }
    for bad_hits in [json!(256), json!(-1), json!(2.5), json!("3")] {
        let mut broken = full.clone();
        broken["config"]["hits_to_win"] = bad_hits;
        assert!(serde_json::from_value::<Command>(broken).is_err());
    }
    let mut unknown_mode = full.clone();
    unknown_mode["config"]["battle_mode"] = json!("chess");
    assert!(serde_json::from_value::<Command>(unknown_mode).is_err());
    // hits_to_win 0·10은 읽히고(u8), 엔진이 invalid_config로 거절한다.
    let mut zero = full.clone();
    zero["config"]["hits_to_win"] = json!(0);
    assert!(serde_json::from_value::<Command>(zero).is_ok());
}

#[test]
fn unknown_fields_are_ignored() {
    let command: Command = serde_json::from_str(
        r#"{"type":"submit_word","player":1,"word":"기차","client_time":123,"extra":{"a":1}}"#,
    )
    .unwrap();
    assert_eq!(
        command,
        Command::SubmitWord {
            player: P1,
            word: "기차".into()
        }
    );
}
