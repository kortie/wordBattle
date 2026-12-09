//! 계약 왕복 테스트: 명령 JSON → C 함수 → 응답 JSON (`docs/ffi-contract.md` §11 "응답 쓰기").
//!
//! 가짜 사전(`FakeDictionary`)으로 돈다. 비교는 문자열이 아니라 JSON 값으로 한다.
#![allow(clippy::unwrap_used, clippy::expect_used, clippy::panic)]

mod common;

use common::{contract_examples, small_dictionary, start_match, start_with, Engine};
use serde_json::{json, Value};
use wordchain_ffi::{wc_abi_version, WC_ABI_VERSION};

fn full_response_examples() -> Vec<Value> {
    let examples = contract_examples("\n### 5.9 응답 전체 예시", "\n## 6. 오류 응답");
    assert_eq!(examples.len(), 9, "§5.9의 예시 수가 바뀌었다");
    examples
}

#[test]
fn abi_version_is_4() {
    assert_eq!(wc_abi_version(), 4);
    assert_eq!(WC_ABI_VERSION, 4);
}

/// §15.2의 예시 둘: `"expert"`가 든 `start_match`와 `dead_end`가 든 `word_accepted`.
fn section_15_2_examples() -> Vec<Value> {
    let examples = contract_examples("\n### 15.2 `\"expert\"`", "\n### 15.3");
    assert_eq!(examples.len(), 2, "§15.2의 예시 수가 바뀌었다");
    examples
}

/// §15.2: `"expert"` 자리가 든 `start_match` 예시가 그대로 읽혀 대결이 시작되고,
/// 첫 선공·시작 단어는 같은 seed의 ABI 3 예시(쉬움)와 같다(회귀).
#[test]
fn start_match_with_an_expert_seat_is_accepted() {
    let example = section_15_2_examples()[0].clone();
    assert_eq!(
        example["config"]["ai_players"],
        json!([{"player":1,"level":"expert"}])
    );
    assert_eq!(example["config"]["banned_categories"], json!(["metal"]));
    // 가짜 사전(`FAKE_CATEGORIES`)은 `metal`을 모른다. 카테고리만 빼고 나머지는 예시 그대로 보낸다
    // (`metal`의 해석은 사전 시험의 몫이다).
    let mut expert = example.clone();
    expert["config"]["banned_categories"] = json!([]);
    let mut easy = expert.clone();
    easy["config"]["ai_players"] = json!([{"player":1,"level":"easy"}]);

    let first = Engine::new(ai_dictionary()).send(&expert);
    let second = Engine::new(ai_dictionary()).send(&easy);
    assert_eq!(first["ok"], true, "{first}");
    assert_eq!(first["events"][0]["type"], "match_started");
    assert_eq!(first, second);

    // ABI 3의 예시(§14.2, 쉬움)도 그대로 된다.
    let abi3 = Engine::new(ai_dictionary()).send(&ai_start_match_example());
    assert_eq!(abi3["ok"], true, "{abi3}");

    // 네 난이도가 모두 읽히고, 모르는 값은 여전히 invalid_command다.
    for level in ["easy", "normal", "hard", "expert"] {
        let mut command = expert.clone();
        command["config"]["ai_players"][0]["level"] = json!(level);
        assert_eq!(
            Engine::new(ai_dictionary()).send(&command)["ok"],
            true,
            "{level}"
        );
    }
    for level in ["Expert", "master", ""] {
        let mut command = expert.clone();
        command["config"]["ai_players"][0]["level"] = json!(level);
        let response = Engine::new(ai_dictionary()).send(&command);
        assert_eq!(common::error_code(&response), "invalid_command", "{level}");
    }
}

/// §15.2: `word_accepted.dead_end` 예시를 코어 이벤트로 읽고 쓰면 글자 그대로 같은 값이다.
#[test]
fn word_accepted_dead_end_example_round_trips() {
    let example = section_15_2_examples()[1].clone();
    assert_eq!(example["dead_end"], true);
    let event: wordchain_core::Event = serde_json::from_value(example.clone()).unwrap();
    assert_eq!(serde_json::to_value(&event).unwrap(), example);
}

/// §15.2: 이을 단어가 없는 끝글자로 수락된 단어는 `dead_end: true`다(사람의 단어도 싣는다).
#[test]
fn a_word_with_no_continuation_is_accepted_with_dead_end_true() {
    // 작은 사전: `차표`(이을 말 `표범`이 있다) → `표범`(`범`으로 시작하는 말이 없다 — 한방단어).
    // 첫 수에는 한방단어를 낼 수 없으므로(ADR-0057) 둘째 수에서 낸다.
    let engine = Engine::new(small_dictionary());
    start_with(&engine, &start_match(0), 0, "기차");
    let first = engine.apply(r#"{"type":"submit_word","player":0,"word":"차표"}"#);
    assert_eq!(first["events"][0]["type"], "word_accepted", "{first}");
    assert_eq!(first["events"][0]["dead_end"], false, "{first}");
    let second = engine.apply(r#"{"type":"submit_word","player":1,"word":"표범"}"#);
    assert_eq!(
        second["events"],
        json!([{"type":"word_accepted","player":1,"word":"표범","next_chars":["범"],"next_player":0,"dead_end":true}]),
        "{second}"
    );
}

/// §14.2: `ai_players`가 없거나 `[]`이면 ABI 2와 같은 응답이다(같은 seed → 같은 선공·시작 단어).
#[test]
fn ai_players_absent_or_empty_behaves_like_abi_2() {
    let without = start_match(0);
    let mut with_empty = without.clone();
    with_empty["config"]["ai_players"] = json!([]);

    let first = Engine::new(small_dictionary()).send(&without);
    let second = Engine::new(small_dictionary()).send(&with_empty);
    assert_eq!(first["ok"], true, "{first}");
    assert_eq!(first, second);
}

/// §14.2의 `start_match` 예시(자리 1에 쉬움 AI, 한방단어 금지).
fn ai_start_match_example() -> Value {
    let examples = contract_examples("\n### 14.2 `start_match`", "\n### 14.3");
    assert_eq!(examples.len(), 1, "§14.2의 예시 수가 바뀌었다");
    let example = examples[0].clone();
    assert_eq!(
        example["config"]["ai_players"],
        json!([{"player":1,"level":"easy"}])
    );
    example
}

/// AI(쉬움 — 초급 등급어만 낸다)가 둘 수 있는 사전. 모두 초급 등급어이고 돌아가며 이어진다:
/// `기차` → `차표` → `표지` → `지도` → `도구` → `구두` → `두부` → `부자` → `자기` → `기차`.
/// `차`로 시작하는 등급어는 `차표` 하나뿐이다. 쉬움 AI는 상대에게 이을 단어를 100개 이상 남기는 단어만 내므로
/// (`wordchain-ai`의 조절값), `표`로 시작하는 등급 없는 명사를 채워 둔다 — AI는 등급 없는 말을 내지 않는다.
/// `차`로 시작하는 말도 채운다: 이을 단어가 100개 이상인 후보가 있으면 시작 단어는 그 가운데에서만 나온다(ADR-0018).
fn ai_dictionary() -> wordchain_core::test_support::FakeDictionary {
    [
        "기차", "차표", "표지", "지도", "도구", "구두", "두부", "부자", "자기",
    ]
    .into_iter()
    .fold(
        wordchain_core::test_support::FakeDictionary::new(),
        |dict, word| dict.with_start_word(word),
    )
    .with_filler_nouns('표', 120)
    .with_filler_nouns('차', 120)
}

/// `tick` 250ms를 이벤트가 나올 때까지 보낸다. 돌려주는 것은 이벤트가 실린 응답.
/// 그 전의 응답은 모두 "이벤트 없음 + `player`의 타이머"여야 한다(AI 차례에는 `timer_warning`이 없다 — §14.4).
fn tick_until_events(engine: &Engine, player: u64) -> Value {
    // 생각하는 시간은 15초 미만이다. 250ms × 60 = 15초 안에 둔다.
    for _ in 0..60 {
        let response = engine.apply(r#"{"type":"tick","elapsed_ms":250}"#);
        assert_eq!(response["ok"], true, "{response}");
        if response["events"] != json!([]) {
            return response;
        }
        assert_eq!(response["timer"]["player"], player, "{response}");
    }
    panic!("AI가 15초 안에 두지 않았다");
}

/// §14.2: 예시가 그대로 읽혀 대결이 시작된다. 첫 선공·시작 단어는 `ai_players`가 없을 때와 같다(규칙 5).
#[test]
fn start_match_with_an_ai_seat_starts_like_the_same_seed_without_ai() {
    let with_ai = ai_start_match_example();
    let mut without_ai = with_ai.clone();
    without_ai["config"]
        .as_object_mut()
        .unwrap()
        .remove("ai_players");

    let first = Engine::new(ai_dictionary()).send(&with_ai);
    let second = Engine::new(ai_dictionary()).send(&without_ai);
    assert_eq!(first["ok"], true, "{first}");
    assert_eq!(first["events"].as_array().unwrap().len(), 1, "{first}");
    assert_eq!(first["events"][0]["type"], "match_started");
    assert_eq!(first["timer"]["remaining_ms"], 30000);
    // 이벤트의 모양도 같다 — 어느 자리가 AI인지는 싣지 않는다.
    assert_eq!(first, second);
}

/// §14.3: AI 자리의 `player`로 온 세 명령은 그 자리의 차례이든 아니든 `ai_controlled`이고 상태가 바뀌지 않는다.
#[test]
fn outside_commands_for_the_ai_seat_are_ignored_as_ai_controlled() {
    let examples = contract_examples("\n### 14.3 `command_ignored`", "\n### 14.4");
    assert_eq!(examples.len(), 1, "§14.3의 예시 수가 바뀌었다");
    let ignored = json!([examples[0].clone()]);
    assert_eq!(examples[0]["reason"], "ai_controlled");

    let commands = [
        r#"{"type":"submit_word","player":1,"word":"차표"}"#,
        r#"{"type":"give_up_turn","player":1}"#,
        r#"{"type":"forfeit","player":1}"#,
    ];
    for first_player in [0, 1] {
        let engine = Engine::new(ai_dictionary());
        // 대결 전에는 no_match_in_progress가 먼저다.
        let before_match = engine.apply(commands[0]);
        assert_eq!(
            before_match["events"],
            json!([{"type":"command_ignored","player":1,"reason":"no_match_in_progress"}])
        );

        start_with(&engine, &ai_start_match_example(), first_player, "기차");
        let before = engine.timer();
        for command in commands {
            let response = engine.apply(command);
            assert_eq!(response["ok"], true, "{response}");
            assert_eq!(response["events"], ignored, "{command}");
            assert_eq!(response["timer"], before, "{command}");
        }
        // 사람의 자리로 온 명령은 평소대로다(기권 → 대결 종료).
        let response = engine.apply(r#"{"type":"forfeit","player":0}"#);
        assert_eq!(
            response["events"],
            json!([{"type":"match_ended","winner":1,"reason":"forfeit","hits":[0,0]}])
        );
    }
}

/// §14.4: AI의 수는 `tick`의 응답에 기존 이벤트로 실린다. 두 예시와 맞춘다.
#[test]
fn the_ai_move_arrives_in_a_tick_response_and_matches_the_documented_examples() {
    let examples = contract_examples("\n### 14.4 AI의 수", "\n### 14.5");
    assert_eq!(examples.len(), 2, "§14.4의 예시 수가 바뀌었다");

    // 선공이 AI(자리 1)이고 시작 단어가 `기차`인 seed들을 돌린다. AI는 `차표`를 내거나(낼 수 있는 유일한 말) 확률로 포기한다.
    let mut moved = None;
    let mut gave_up = None;
    for seed in 0..2_000u64 {
        if moved.is_some() && gave_up.is_some() {
            break;
        }
        let engine = Engine::new(ai_dictionary());
        let mut command = ai_start_match_example();
        command["config"]["seed"] = seed.into();
        let started = engine.send(&command);
        assert_eq!(started["ok"], true, "{started}");
        if started["events"][0]["first_player"] != 1 || started["events"][0]["start_word"] != "기차"
        {
            continue;
        }
        let response = tick_until_events(&engine, 1);
        match response["events"][0]["type"].as_str().unwrap() {
            "word_accepted" => {
                // 사람이 받아칠 차례가 됐다. 사람의 차례는 ABI 2와 같다: 시간이 흐르기만 한다.
                let next = engine.apply(r#"{"type":"tick","elapsed_ms":250}"#);
                assert_eq!(
                    next,
                    json!({"ok":true,"events":[],"timer":{"player":0,"remaining_ms":29750,"limit_ms":30000}})
                );
                moved.get_or_insert(response);
            }
            "attack_hit" => {
                gave_up.get_or_insert(response);
            }
            other => panic!("AI의 tick에서 나올 수 없는 이벤트: {other}"),
        }
    }

    // 첫 예시: AI가 `차표`를 냈다. 글자 단위로 같다.
    assert_eq!(moved.expect("AI가 단어를 낸 seed가 없다"), examples[0]);

    // 둘째 예시: AI가 포기했다. 새 시작 단어만 사전에 따라 다르다(예시는 `나무`).
    let gave_up = gave_up.expect("AI가 포기한 seed가 없다");
    let mut expected = examples[1].clone();
    let reset = &gave_up["events"][1];
    assert_ne!(reset["start_word"], "기차", "쓴 단어는 다시 나오지 않는다");
    expected["events"][1]["start_word"] = reset["start_word"].clone();
    expected["events"][1]["next_chars"] = reset["next_chars"].clone();
    assert_eq!(gave_up, expected);
}

/// §14.4: 한 번의 `tick`에서 AI는 많아야 한 번 둔다. 두 자리 모두 AI이면 바깥에서 오는 것은 `tick`뿐이다(§14.2의 4).
#[test]
fn two_ai_seats_play_one_move_per_tick() {
    let mut command = ai_start_match_example();
    command["config"]["ai_players"] =
        json!([{"player":0,"level":"hard"},{"player":1,"level":"normal"}]);
    let engine = Engine::new(ai_dictionary());
    let started = engine.send(&command);
    assert_eq!(started["ok"], true, "{started}");
    let first_player = started["events"][0]["first_player"].clone();

    // 넉넉한 시간을 한 번에 줘도 한 수뿐이다(나머지 시간은 버린다).
    let response = engine.apply(r#"{"type":"tick","elapsed_ms":15000}"#);
    let events = response["events"].as_array().unwrap();
    match events[0]["type"].as_str().unwrap() {
        "word_accepted" => {
            assert_eq!(events.len(), 1, "{response}");
            assert_eq!(events[0]["player"], first_player);
        }
        "attack_hit" => {
            assert_eq!(events.len(), 2, "{response}");
            assert_eq!(events[0]["defender"], first_player);
            assert_eq!(events[1]["type"], "round_reset");
        }
        other => panic!("AI의 tick에서 나올 수 없는 이벤트: {other}"),
    }
    assert_eq!(response["timer"]["remaining_ms"], 30000, "{response}");

    // 두 자리 모두 바깥 명령을 받지 않는다.
    for player in [0, 1] {
        let response = engine.send(&json!({"type":"forfeit","player":player}));
        assert_eq!(
            response["events"],
            json!([{"type":"command_ignored","player":player,"reason":"ai_controlled"}])
        );
    }
}

/// §14.2의 규칙 2·3과 §14.9 "`ai_players` 읽기": 잘못된 `ai_players`의 오류 `code`. 진행 중인 대결은 그대로다.
#[test]
fn bad_ai_players_are_reported_with_the_documented_codes() {
    let engine = Engine::new(ai_dictionary());
    start_with(&engine, &ai_start_match_example(), 0, "기차");
    engine.apply(r#"{"type":"tick","elapsed_ms":1000}"#);
    let before = engine.timer();

    let cases = [
        (
            "같은 자리 두 번",
            json!([{"player":1,"level":"easy"},{"player":1,"level":"hard"}]),
            "invalid_config",
        ),
        (
            "원소 3개",
            json!([{"player":0,"level":"easy"},{"player":1,"level":"easy"},{"player":0,"level":"easy"}]),
            "invalid_config",
        ),
        (
            "모르는 level",
            json!([{"player":1,"level":"godlike"}]),
            "invalid_command",
        ),
        (
            "범위 밖의 player",
            json!([{"player":2,"level":"easy"}]),
            "invalid_command",
        ),
        (
            "원소의 모르는 필드",
            json!([{"player":1,"level":"easy","name":"x"}]),
            "invalid_command",
        ),
        ("빠진 level", json!([{"player":1}]), "invalid_command"),
        (
            "배열이 아님",
            json!({"player":1,"level":"easy"}),
            "invalid_command",
        ),
        ("null", Value::Null, "invalid_command"),
    ];
    for (name, ai_players, code) in cases {
        let mut command = ai_start_match_example();
        command["config"]["ai_players"] = ai_players;
        let response = engine.send(&command);
        assert_eq!(common::error_code(&response), code, "{name}");
        assert_eq!(engine.timer(), before, "{name}: 오류 뒤에 상태가 바뀌었다");
    }

    // 오류가 엔진을 못 쓰게 만들지 않는다: 두 자리(서로 다른 자리)는 된다.
    let mut command = ai_start_match_example();
    command["config"]["ai_players"] =
        json!([{"player":0,"level":"normal"},{"player":1,"level":"hard"}]);
    assert_eq!(engine.send(&command)["ok"], true);
}

/// §14.5의 확인 항목: `#[serde(flatten)]` + 내부 태그 열거형 + u64 `seed`.
/// §4.1의 경계 예시 둘이 값이 바뀌지 않고 읽히고, `ai_players`가 없으면 빈 목록이 된다.
#[test]
fn flatten_with_an_internally_tagged_enum_keeps_u64_seeds_exact() {
    use serde::Deserialize;
    use wordchain_core::MatchConfig;

    #[derive(Deserialize)]
    #[serde(deny_unknown_fields)]
    struct Seat {
        player: u8,
        level: String,
    }
    #[derive(Deserialize)]
    struct Config {
        #[serde(flatten)]
        base: MatchConfig,
        #[serde(default)]
        ai_players: Vec<Seat>,
    }
    #[derive(Deserialize)]
    #[serde(tag = "type", rename_all = "snake_case")]
    enum Wire {
        StartMatch { config: Config },
    }

    let examples = contract_examples("\n### 4.1 `start_match`", "\n### 4.2");
    let seeds: Vec<u64> = examples
        .iter()
        .map(|example| {
            let Wire::StartMatch { config } =
                serde_json::from_str(&example.to_string()).expect("읽기");
            assert!(config.ai_players.is_empty());
            config.base.seed
        })
        .collect();
    assert_eq!(seeds, [42, u64::MAX, 9_007_199_254_740_993]);

    // §14.2의 예시: 자리와 난이도가 읽힌다.
    let with_ai = &contract_examples("\n### 14.2 `start_match`", "\n### 14.3")[0];
    let Wire::StartMatch { config } = serde_json::from_str(&with_ai.to_string()).expect("읽기");
    assert_eq!(config.base.seed, 42);
    assert_eq!(config.ai_players.len(), 1);
    assert_eq!(
        (
            config.ai_players[0].player,
            config.ai_players[0].level.as_str()
        ),
        (1, "easy")
    );

    // 원소의 모르는 필드는 오류다(deny_unknown_fields는 flatten이 없는 안쪽 형에만 건다).
    let mut bad = with_ai.clone();
    bad["config"]["ai_players"][0]["extra"] = json!(1);
    assert!(serde_json::from_str::<Wire>(&bad.to_string()).is_err());
}

#[test]
fn every_command_example_in_the_contract_is_accepted() {
    // §4의 명령 예시 7개를 문서에서 읽어 그대로 보낸다. 어느 것도 오류 응답이 되지 않는다.
    let examples = contract_examples("\n## 4. 명령", "\n## 5. 이벤트");
    assert_eq!(examples.len(), 7, "§4의 예시 수가 바뀌었다");
    let engine = Engine::new(small_dictionary());
    for example in &examples {
        let response = engine.send(example);
        assert_eq!(response["ok"], true, "{example} → {response}");
        assert!(response["events"].is_array(), "{response}");
        // timer 필드는 항상 있다(값이 null일 수 있다).
        assert!(
            response.as_object().unwrap().contains_key("timer"),
            "{response}"
        );
    }
}

#[test]
fn a_match_from_start_to_tick_matches_the_documented_responses() {
    let examples = full_response_examples();
    let engine = Engine::new(small_dictionary());

    // 엔진을 만든 직후에는 대결이 없다.
    assert_eq!(engine.timer(), Value::Null);

    // §5.9 "대결 시작" 예시와 같은 값
    let started = start_with(&engine, &start_match(0), 0, "기차");
    assert_eq!(started, examples[0]);

    // §5.9 "시간만 흐름" 예시와 같은 값
    let ticked = engine.apply(r#"{"type":"tick","elapsed_ms":8000}"#);
    assert_eq!(ticked, examples[1]);
}

#[test]
fn accepted_word_hands_the_turn_over_and_restarts_the_timer() {
    let engine = Engine::new(small_dictionary());
    start_with(&engine, &start_match(0), 0, "기차");
    engine.apply(r#"{"type":"tick","elapsed_ms":8000}"#);

    // 입력 그대로 보낸다. 정규화는 엔진이 한다.
    let response = engine.apply(r#"{"type":"submit_word","player":0,"word":" 차 표 "}"#);
    assert_eq!(
        response,
        json!({
            "ok": true,
            "events": [{"type":"word_accepted","player":0,"word":"차표","next_chars":["표"],"next_player":1,"dead_end":false}],
            "timer": {"player":1,"remaining_ms":30000,"limit_ms":30000}
        })
    );
}

#[test]
fn rejected_word_keeps_the_turn_and_the_timer() {
    let examples = full_response_examples();
    let engine = Engine::new(small_dictionary());
    start_with(&engine, &start_match(0), 0, "기차");
    engine.apply(r#"{"type":"tick","elapsed_ms":11000}"#);

    // §5.9 "거절" 예시와 같은 값: 사전에 있는 단어라서 표기가 실린다.
    let response = engine.apply(r#"{"type":"submit_word","player":0,"word":"사과"}"#);
    assert_eq!(response, examples[3]);
}

#[test]
fn rejection_without_a_word_passes_null_through_and_never_echoes_the_input() {
    let mut config = start_match(0);
    config["config"]["banned_words"] = json!(["차표"]);
    let engine = Engine::new(small_dictionary());
    start_with(&engine, &config, 0, "기차");

    // 금지어: 사유는 banned_word, word는 null. 응답 원문 어디에도 입력이 없다.
    let text = engine.apply_text(r#"{"type":"submit_word","player":0,"word":"차표"}"#);
    assert!(text.contains(r#""word":null"#), "{text}");
    assert!(!text.contains("차표"), "{text}");
    let response: Value = serde_json::from_str(&text).unwrap();
    assert_eq!(
        response["events"],
        json!([{"type":"word_rejected","player":0,"reason":"banned_word","word":null}])
    );

    // 사전에 없는 말: 항상 null
    let text = engine.apply_text(r#"{"type":"submit_word","player":0,"word":"차삐삐"}"#);
    assert!(text.contains(r#""word":null"#), "{text}");
    assert!(!text.contains("차삐삐"), "{text}");
    let response: Value = serde_json::from_str(&text).unwrap();
    assert_eq!(response["events"][0]["reason"], "not_in_dictionary");

    // 완성형 한글이 아닌 입력
    let text = engine.apply_text(r#"{"type":"submit_word","player":0,"word":"cha1"}"#);
    assert!(text.contains(r#""word":null"#), "{text}");
    assert!(!text.contains("cha1"), "{text}");
}

#[test]
fn out_of_turn_input_is_ignored_with_ok_true() {
    let engine = Engine::new(small_dictionary());
    start_with(&engine, &start_match(0), 0, "기차");
    let before = engine.timer();

    let response = engine.apply(r#"{"type":"submit_word","player":1,"word":"차표"}"#);
    assert_eq!(
        response["events"],
        json!([{"type":"command_ignored","player":1,"reason":"not_your_turn"}])
    );
    assert_eq!(response["ok"], true);
    assert_eq!(response["timer"], before);
}

#[test]
fn commands_before_any_match_are_ignored_and_timer_is_null() {
    let engine = Engine::new(small_dictionary());
    let response = engine.apply(r#"{"type":"give_up_turn","player":1}"#);
    assert_eq!(
        response,
        json!({
            "ok": true,
            "events": [{"type":"command_ignored","player":1,"reason":"no_match_in_progress"}],
            "timer": null
        })
    );
}

#[test]
fn timeout_gives_a_hit_and_resets_the_round_in_one_response() {
    let examples = full_response_examples();
    let engine = Engine::new(small_dictionary());
    // 선공이 1이면 §5.9 "시간 초과 → 타격 → 라운드 리셋" 예시와 같은 값이 된다.
    start_with(&engine, &start_match(0), 1, "기차");

    let warned = engine.apply(r#"{"type":"tick","elapsed_ms":25000}"#);
    assert_eq!(
        warned["events"],
        json!([{"type":"timer_warning","player":1,"remaining_ms":5000}])
    );

    let response = engine.apply(r#"{"type":"tick","elapsed_ms":5000}"#);
    assert_eq!(response, examples[6]);
}

#[test]
fn give_up_on_the_last_hit_ends_the_match_and_later_ticks_have_null_timer() {
    let examples = full_response_examples();
    let mut config = start_match(0);
    config["config"]["hits_to_win"] = json!(1);
    let engine = Engine::new(small_dictionary());
    start_with(&engine, &config, 1, "기차");

    let response = engine.apply(r#"{"type":"give_up_turn","player":1}"#);
    assert_eq!(
        response,
        json!({
            "ok": true,
            "events": [
                {"type":"attack_hit","attacker":0,"defender":1,"hits":[1,0],"cause":"gave_up"},
                {"type":"match_ended","winner":0,"reason":"hits_reached","hits":[1,0]}
            ],
            "timer": null
        })
    );

    // §5.9 "대결이 끝난 뒤의 tick" 예시와 같은 값
    let after = engine.apply(r#"{"type":"tick","elapsed_ms":100}"#);
    assert_eq!(after, examples[8]);
}

#[test]
fn forfeit_ends_the_match_without_a_hit() {
    let engine = Engine::new(small_dictionary());
    start_with(&engine, &start_match(0), 0, "기차");
    let response = engine.apply(r#"{"type":"forfeit","player":1}"#);
    assert_eq!(
        response,
        json!({
            "ok": true,
            "events": [{"type":"match_ended","winner":0,"reason":"forfeit","hits":[0,0]}],
            "timer": null
        })
    );
}

#[test]
fn seed_boundary_values_are_read_without_passing_through_double() {
    // §4.1의 경계 예시(u64 최댓값, 2^53+1)를 그대로 보낸다. 같은 seed는 같은 이벤트를 낸다.
    let examples = contract_examples("\n### 4.1 `start_match`", "\n### 4.2");
    assert_eq!(examples.len(), 3);
    for example in &examples[1..] {
        let first = Engine::new(small_dictionary()).send(example);
        let second = Engine::new(small_dictionary()).send(example);
        assert_eq!(first["ok"], true, "{first}");
        assert_eq!(first, second);
    }
    // 2^53+1과 2^53은 다른 seed로 읽힌다(값이 뭉개지면 u64 범위 검사에서 드러난다).
    let too_big = r#"{"type":"start_match","config":{"battle_mode":"tank","hits_to_win":3,"banned_words":[],"banned_categories":[],"rules":{"dueum_forward":true,"dueum_reverse":false,"allow_dead_end_words":true,"allow_dialect":true,"allow_north_korean":true,"allow_archaic":true,"allow_opendict_only":true},"seed":18446744073709551616}}"#;
    let response = Engine::new(small_dictionary()).apply(too_big);
    assert_eq!(common::error_code(&response), "invalid_command");
}
