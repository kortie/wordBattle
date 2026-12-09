//! 읽기 전용 조회 [`MatchView`](crate::MatchView) — AI 선수가 엔진과 같은 판정을 쓰도록 내주는 값 (ADR-0050 §1).

use super::*;
use crate::test_support::{dialect_noun, person_name, start_word_noun};
use crate::{Difficulty, WordLookup};

/// `기차` → `차표`(→ `표지` → `지도`) / `차비`(한방) 가 있는 사전. `표지`는 초급 등급어다.
fn dict() -> FakeDictionary {
    FakeDictionary::new()
        .with_start_word("기차")
        .with_start_word("표지")
        .with_nouns(["차표", "차비", "지도"])
        .with_noun("도구")
}

fn no_dead_end() -> MatchConfig {
    let mut cfg = MatchConfig::new(0);
    cfg.rules.allow_dead_end_words = false;
    cfg
}

#[test]
fn there_is_no_view_outside_a_match() {
    let dict = dict();
    let mut state = GameState::new();
    assert!(state.match_view().is_none());
    state
        .apply(
            &dict,
            Command::StartMatch {
                config: MatchConfig::new(1),
            },
        )
        .unwrap();
    assert!(state.match_view().is_some());
    state.apply(&dict, Command::Forfeit { player: P0 }).unwrap();
    assert!(state.match_view().is_none());
}

#[test]
fn view_reports_turn_chars_and_used_words() {
    let mut g = Game::start(&dict(), &no_dead_end(), P0, "기차");
    {
        let view = g.state.match_view().unwrap();
        assert_eq!(view.current_player(), P0);
        assert_eq!(view.next_chars(), &['차']);
        assert!(view.is_first_move());
        assert_eq!(view.round(), 1);
        assert_eq!(view.hits(), [0, 0]);
        assert!(!view.allows_dead_end_words());
        assert_eq!(view.used_words().collect::<Vec<_>>(), vec!["기차"]);
        assert!(view.is_used("기차") && !view.is_used("차표"));
    }
    g.submit(P0, "차표");
    let view = g.state.match_view().unwrap();
    assert_eq!(view.current_player(), P1);
    assert_eq!(view.next_chars(), &['표']);
    assert!(!view.is_first_move());
    assert_eq!(view.used_words().collect::<Vec<_>>(), vec!["기차", "차표"]);
}

#[test]
fn view_counts_match_what_the_engine_judges() {
    let mut g = Game::start(&dict(), &no_dead_end(), P0, "기차");
    let view = g.state.match_view().unwrap();
    assert_eq!(view.count_starting_with('차'), 2);
    assert_eq!(view.count_starting_with('힣'), 0);
    assert_eq!(view.continuation_count("기차"), 2);
    assert_eq!(view.continuation_count("차표"), 1);
    assert_eq!(view.continuation_count("차비"), 0);
    assert!(view.is_dead_end("차비") && !view.is_dead_end("차표"));
    // 끝글자를 구할 수 없는 표기는 이을 단어가 없는 것으로 친다.
    assert_eq!(view.continuation_count(""), 0);
    assert!(view.is_dead_end("abc"));

    // 엔진의 판정과 같다: 한방단어 금지 설정에서 `차비`는 거절, `차표`는 수락.
    assert!(matches!(
        g.submit(P0, "차비").as_slice(),
        [Event::WordRejected {
            reason: RejectReason::DeadEndWord,
            ..
        }]
    ));
    assert!(matches!(
        g.submit(P0, "차표").as_slice(),
        [Event::WordAccepted { .. }]
    ));
}

#[test]
fn used_words_are_not_subtracted_from_the_counts() {
    let mut g = Game::start(&dict(), &no_dead_end(), P0, "기차");
    g.submit(P0, "차표");
    let view = g.state.match_view().unwrap();
    // `차표`를 쓴 뒤에도 `차`의 수는 그대로다(§5.4 — 대결 시작 시점 기준).
    assert_eq!(view.count_starting_with('차'), 2);
}

#[test]
fn banned_words_are_visible_and_leave_the_counts() {
    let mut cfg = no_dead_end();
    cfg.banned_words.push(" 지 도 ".into());
    let g = Game::start(&dict(), &cfg, P0, "기차");
    let view = g.state.match_view().unwrap();
    assert!(view.is_banned_word("지도"));
    assert!(!view.is_banned_word("차표"));
    assert_eq!(view.count_starting_with('지'), 0);
    // `표지` 뒤에 이을 단어가 금지어뿐이라 `표지`는 한방단어가 됐다.
    assert!(view.is_dead_end("표지"));
}

#[test]
fn playable_reply_is_allowed_not_banned_and_not_a_dead_end() {
    let dict = dict()
        .with_word("차례", dialect_noun())
        .with_noun("차도")
        .with_noun("례식")
        .with_noun("식구")
        .with_noun("구두")
        .with_noun("두부");
    let mut cfg = no_dead_end();
    cfg.rules.allow_dialect = false;
    cfg.banned_words.push("차표".into());
    let g = Game::start(&dict, &cfg, P0, "기차");
    let view = g.state.match_view().unwrap();
    let info = |word: &str| dict.lookup(word).unwrap().unwrap();

    assert!(!view.is_playable_reply("차표", &info("차표")), "금지어");
    assert!(!view.is_playable_reply("차비", &info("차비")), "한방단어");
    assert!(!view.is_playable_reply("차례", &info("차례")), "끈 종류");
    assert!(view.is_playable_reply("차도", &info("차도")));
    assert!(view.is_playable_reply("식구", &info("식구")));
    assert!(!view.filter().allow_dialect);
    assert_eq!(view.dueum(), cfg.rules.dueum());
}

#[test]
fn app_shown_candidate_uses_the_start_word_conditions_with_a_grade_bound() {
    let mut advanced = start_word_noun();
    advanced.difficulty = Some(Difficulty::Advanced);
    let mut rescued = start_word_noun();
    rescued.safe_without_allowlist = false;
    let mut graded_name = person_name();
    graded_name.sources.krdict = true;
    graded_name.difficulty = Some(Difficulty::Beginner);
    let mut graded_dialect = dialect_noun();
    graded_dialect.sources.krdict = true;
    graded_dialect.difficulty = Some(Difficulty::Beginner);
    let mut one_syllable = start_word_noun();
    one_syllable.difficulty = Some(Difficulty::Beginner);

    let dict = dict()
        .with_word("차원", advanced)
        .with_word("차돌", rescued)
        .with_word("차씨", graded_name)
        .with_word("차반", graded_dialect)
        .with_word("차", one_syllable)
        .with_start_word("차고")
        .with_start_word("차림");
    let mut cfg = no_dead_end();
    cfg.banned_words.push("차림".into());
    let g = Game::start(&dict, &cfg, P0, "기차");
    let view = g.state.match_view().unwrap();
    let shown = |word: &str, max: Difficulty| {
        view.is_app_shown_candidate(word, &dict.lookup(word).unwrap().unwrap(), max)
    };

    assert!(shown("차고", Difficulty::Beginner));
    assert!(!shown("차원", Difficulty::Intermediate), "등급이 범위 밖");
    assert!(shown("차원", Difficulty::Advanced));
    assert!(!shown("차표", Difficulty::Advanced), "등급 없음");
    assert!(
        !shown("차돌", Difficulty::Advanced),
        "허용 목록으로 풀린 단어"
    );
    assert!(!shown("차씨", Difficulty::Advanced), "인명");
    assert!(!shown("차반", Difficulty::Advanced), "방언으로만 실린 단어");
    assert!(!shown("차", Difficulty::Advanced), "1음절");
    assert!(!shown("차림", Difficulty::Advanced), "금지어");
}

/// `docs/ffi-contract.md` §14.5의 이름: `turn_player`, `rules`, `allowed_count_starting_with`.
#[test]
fn contract_names_report_the_same_values() {
    let cfg = no_dead_end();
    let g = Game::start(&dict(), &cfg, P0, "기차");
    let view = g.state.match_view().unwrap();
    assert_eq!(view.turn_player(), view.current_player());
    assert_eq!(view.rules(), &cfg.rules);
    assert_eq!(
        view.allowed_count_starting_with('차'),
        view.count_starting_with('차')
    );
}

/// "한방단어가 아닌 이을 단어가 1개 이상 있는가" — 시작 단어 조건과 같은 기준(ADR-0025). 쓴 단어를 빼지 않는다.
#[test]
fn non_dead_end_continuation_matches_the_start_word_condition() {
    // `차표` → `표지` → `지도` → `도구`(한방). `차비`는 한방.
    let dict = dict();
    let mut g = Game::start(&dict, &no_dead_end(), P0, "기차");
    {
        let view = g.state.match_view().unwrap();
        let has = |word: &str| view.has_non_dead_end_continuation(&dict, word).unwrap();
        assert!(has("기차"), "차표가 있다");
        assert!(has("차표"), "표지 뒤에 지도가 있다");
        assert!(!has("지도"), "이을 단어가 한방단어(도구)뿐");
        assert!(!has("도구"), "이을 단어가 없다");
        assert!(!has("abc"), "끝글자를 구할 수 없다");
    }
    // 이미 쓴 단어도 센다(대결 시작 시점 기준).
    g.submit(P0, "차표");
    let view = g.state.match_view().unwrap();
    assert!(view.has_non_dead_end_continuation(&dict, "기차").unwrap());

    dict.fail_words_starting_with(true);
    assert!(view.has_non_dead_end_continuation(&dict, "기차").is_err());
}

/// 조회는 상태를 바꾸지 않는다: 조회 전후의 상태가 같고, 뒤따르는 이벤트도 같다.
#[test]
fn reading_the_view_does_not_change_the_state() {
    let mut a = Game::start(&dict(), &no_dead_end(), P0, "기차");
    let mut b = a.clone();
    {
        let view = a.state.match_view().unwrap();
        let _ = (
            view.continuation_count("차표"),
            view.is_dead_end("차비"),
            view.used_words().count(),
        );
    }
    assert_eq!(a.state, b.state);
    assert_eq!(a.submit(P0, "차표"), b.submit(P0, "차표"));
    assert_eq!(a.give_up(P1), b.give_up(P1));
}

// ───────── ADR-0063: 라운드의 첫 수 조회, 수락 이벤트의 한방단어 표시 ─────────

/// 한방단어 허용(앱 설정). `기차` → `차표` → `표지` → `지도`, `차비`·`지구`는 한방단어.
fn app_rules() -> MatchConfig {
    let mut cfg = MatchConfig::new(0);
    cfg.rules.allow_dead_end_words = true;
    cfg
}

#[test]
fn is_first_move_of_round_follows_the_engine_definition() {
    let dict = dict().with_start_word("녹차");
    let mut g = Game::start(&dict, &app_rules(), P0, "기차");
    let first = |g: &Game| g.state.match_view().unwrap().is_first_move_of_round();
    // 시작 직후 참
    assert!(first(&g));
    // 거절 뒤에도 참(한방단어 `차비`는 첫 수라 거절된다)
    assert_eq!(
        g.submit(P0, "차비"),
        rejected(P0, RejectReason::DeadEndOnFirstMove, Some("차비"))
    );
    assert!(first(&g));
    // 시간이 흘러도 참
    g.tick(8_000);
    assert!(first(&g));
    // 수락 뒤 거짓
    assert!(is_accepted(&g.submit(P0, "차표")));
    assert!(!first(&g));
    // 라운드 리셋 뒤 다시 참
    let events = g.give_up(P1);
    assert!(matches!(events.as_slice(), [_, Event::RoundReset { .. }]));
    assert!(first(&g));
    // `is_first_move`와 같은 값이다
    let view = g.state.match_view().unwrap();
    assert_eq!(view.is_first_move_of_round(), view.is_first_move());
}

#[test]
fn word_accepted_marks_dead_end_words() {
    let dict = dict().with_noun("지구");
    let mut g = Game::start(&dict, &app_rules(), P0, "기차");
    // 이을 단어가 있는 단어는 `dead_end: false`
    assert_eq!(g.submit(P0, "차표"), accepted(P0, "차표", &['표']));
    assert_eq!(g.submit(P1, "표지"), accepted(P1, "표지", &['지']));
    // 둘째 수부터는 한방단어를 낼 수 있고, 수락 이벤트에 `dead_end: true`가 실린다
    assert_eq!(
        g.submit(P0, "지구"),
        vec![Event::WordAccepted {
            player: P0,
            word: "지구".into(),
            next_chars: vec!['구'],
            next_player: P1,
            dead_end: true,
        }]
    );
    assert_eq!(
        serde_json::to_value(accepted_dead_end(P0, "지구", &['구'])).unwrap(),
        serde_json::json!([{
            "type": "word_accepted", "player": 0, "word": "지구",
            "next_chars": ["구"], "next_player": 1, "dead_end": true
        }])
    );
}

#[test]
fn dead_end_mark_uses_the_same_value_as_the_view() {
    // 이미 쓴 단어는 빼지 않는다: `표지` 뒤의 `지도`를 써도 `표지`는 한방단어가 아니다.
    let dict = dict().with_start_word("녹차");
    let mut g = Game::start(&dict, &app_rules(), P0, "기차");
    assert!(is_accepted(&g.submit(P0, "차표")));
    let view_says = g.state.match_view().unwrap().is_dead_end("표지");
    let events = g.submit(P1, "표지");
    assert!(matches!(
        events.as_slice(),
        [Event::WordAccepted { dead_end, .. }] if *dead_end == view_says && !dead_end
    ));
}
