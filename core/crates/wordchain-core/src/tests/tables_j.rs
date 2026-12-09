//! 예시 표 J(라운드 첫 수의 한방단어 — ADR-0025)와 시작 단어의 "한방단어가 아닌 이을 단어 1개 이상"
//! 조건 (`docs/game-rules.md` §7.1·§8.3, `docs/architecture.md` §5.5의 6·§6.6의 9·§7.2).

use std::collections::{BTreeMap, BTreeSet};

use super::*;
use crate::test_support::dialect_noun;
use crate::{
    CategorySet, MatchEndReason, RuleOptions, WordFilter, WordLookup, FIRST_MOVE_LOOKUP_PAGE,
    SAFETY_PRESET,
};

/// 표 J의 "모두 OFF": 종류 스위치 네 개를 모두 끈다.
fn kinds_off(allow_dead_end_words: bool) -> MatchConfig {
    let mut cfg = config();
    cfg.rules = RuleOptions {
        allow_dead_end_words,
        allow_dialect: false,
        allow_north_korean: false,
        allow_archaic: false,
        allow_opendict_only: false,
        ..RuleOptions::default()
    };
    cfg
}

/// 표 J의 픽스처.
///
/// - 시작 단어 후보: `참새`(`[새]`), `새알`(`[알]`), `콩알`(`[알]`)
/// - `알루미늄`: 종류를 모두 끄면 한방단어(`늄`으로 시작하는 말은 방언뿐이다)
/// - `알밤` → `밤송이`·`밤톨`. `밤톨`은 한방단어
/// - `알새`: 이을 단어가 `새알` 하나뿐(J16)
/// - `알탄`: 금지 카테고리이면서 한방단어(J13)
fn j_dict() -> FakeDictionary {
    FakeDictionary::new()
        .with_start_word("참새")
        .with_start_word("새알")
        .with_start_word("콩알")
        .with_nouns(["알루미늄", "알밤", "밤송이", "밤톨", "알새"])
        .with_fillers('늄', 1, dialect_noun())
        .with_categorized_noun("알탄", "violence")
}

fn first_move_rejected(player: PlayerId) -> Vec<Event> {
    rejected(player, RejectReason::DeadEndOnFirstMove, Some("알루미늄"))
}

/// 시작 단어 `새알`, 선공 P0.
fn after_start(cfg: &MatchConfig) -> Game {
    Game::start(&j_dict(), cfg, P0, "새알")
}

// ───────────── 픽스처 확인 ─────────────

#[test]
fn fixture_assumptions_hold() {
    // 표 J의 "확인 필요": 참새·새알은 시작 단어 후보이고, 새알·알밤은 한방단어가 아니다.
    let firsts: BTreeSet<String> = (0..60)
        .map(|seed| {
            let mut cfg = kinds_off(true);
            cfg.seed = seed;
            Game::try_start(&j_dict(), &cfg).unwrap().start_word()
        })
        .collect();
    assert!(firsts.contains("참새") && firsts.contains("새알"));
    assert_eq!(FIRST_MOVE_LOOKUP_PAGE, 64);
}

// ───────────── 표 J ─────────────

#[test]
fn j1_j2_j3_dead_end_first_move_is_rejected_until_another_word_is_accepted() {
    let mut g = after_start(&kinds_off(true));
    // J1 — P0 턴 유지, 타이머 이어짐
    let before = g.state.clone();
    assert_eq!(g.submit(P0, "알루미늄"), first_move_rejected(P0));
    assert_eq!(g.state, before, "거절은 상태를 바꾸지 않는다");
    assert_eq!((g.current(), g.timer().remaining_ms), (P0, 30_000));
    // J2 — 8초 뒤에도 여전히 첫 수. 누적 8초 그대로
    assert_eq!(g.tick(8_000), vec![]);
    assert_eq!(g.submit(P0, "알루미늄"), first_move_rejected(P0));
    assert_eq!((g.current(), g.timer().remaining_ms), (P0, 22_000));
    // J3 — 다른 단어는 수락. 첫 수 상태가 끝난다
    assert_eq!(g.submit(P0, "알밤"), accepted(P0, "알밤", &['밤']));
    assert_eq!((g.current(), g.timer().remaining_ms), (P1, 30_000));
    // 첫 수 상태가 끝났으므로 P1은 한방단어를 낼 수 있다.
    assert_eq!(g.submit(P1, "밤톨"), accepted_dead_end(P1, "밤톨", &['톨']));
}

/// J4까지 진행: 시작 단어 `참새`, P0 `새알`, P1 `알루미늄`.
fn after_j4() -> Game {
    let mut g = Game::start(&j_dict(), &kinds_off(true), P0, "참새");
    assert_eq!(g.submit(P0, "새알"), accepted(P0, "새알", &['알']));
    // J4 — 둘째 수부터는 한방단어 허용
    assert_eq!(
        g.submit(P1, "알루미늄"),
        accepted_dead_end(P1, "알루미늄", &['늄', '윰'])
    );
    g
}

#[test]
fn j4_j5_j6_second_move_may_be_a_dead_end_and_used_word_wins_over_first_move() {
    let mut g = after_j4();
    // J5
    let events = g.give_up(P0);
    let (first, word, round) =
        expect_hit_then_reset(&events, &attack(P1, P0, [0, 1], HitCause::GaveUp));
    // 남은 후보는 `콩알`뿐이다(참새는 시작 단어로, 새알은 J4에서 쓰였다).
    assert_eq!((first, word.as_str(), round), (P0, "콩알", 2));
    // J6 — 새 라운드의 첫 수지만 4번(AlreadyUsed)이 11번보다 먼저다
    assert_eq!(
        g.submit(P0, "알루미늄"),
        rejected(P0, RejectReason::AlreadyUsed, Some("알루미늄"))
    );
}

/// J7의 상황: P1이 타격을 입어 `RoundReset(start_word: 새알, first_player: P1)`. `알루미늄`은 쓰이지 않았다.
fn after_reset_to_saeal() -> Game {
    let mut g = Game::find(&j_dict(), &kinds_off(true), |g| {
        if g.first_player() != P1 || g.start_word() != "콩알" {
            return false;
        }
        matches!(
            g.give_up(P1).as_slice(),
            [_, Event::RoundReset { start_word, .. }] if start_word == "새알"
        )
    });
    let events = g.give_up(P1);
    let (first, word, round) =
        expect_hit_then_reset(&events, &attack(P0, P1, [1, 0], HitCause::GaveUp));
    assert_eq!((first, word.as_str(), round), (P1, "새알", 2));
    g
}

#[test]
fn j7_j8_rule_applies_again_after_round_reset() {
    let mut g = after_reset_to_saeal();
    // J7
    assert_eq!(g.submit(P1, "알루미늄"), first_move_rejected(P1));
    assert_eq!(g.current(), P1);
    // J8 — P1이 `알밤`을 낸 뒤 P0의 둘째 수는 한방단어여도 된다
    assert_eq!(g.submit(P1, "알밤"), accepted(P1, "알밤", &['밤']));
    assert_eq!(g.submit(P0, "밤톨"), accepted_dead_end(P0, "밤톨", &['톨']));
}

#[test]
fn j9_forbidden_setting_keeps_dead_end_word_reason_on_first_move() {
    let mut g = after_start(&kinds_off(false));
    assert_eq!(
        g.submit(P0, "알루미늄"),
        rejected(P0, RejectReason::DeadEndWord, Some("알루미늄"))
    );
    assert_eq!(g.current(), P0);
}

#[test]
fn j10_forbidden_setting_rejects_dead_end_word_after_first_move_too() {
    let mut g = Game::start(&j_dict(), &kinds_off(false), P0, "참새");
    assert!(is_accepted(&g.submit(P0, "새알")));
    assert_eq!(
        g.submit(P1, "알루미늄"),
        rejected(P1, RejectReason::DeadEndWord, Some("알루미늄"))
    );
}

#[test]
fn j11_not_a_dead_end_when_kinds_are_on() {
    // 기본(모두 ON)에서는 `늄`으로 시작하는 방언 명사가 허용 단어다.
    let mut g = Game::start(&j_dict(), &config(), P0, "새알");
    assert_eq!(
        g.submit(P0, "알루미늄"),
        accepted(P0, "알루미늄", &['늄', '윰'])
    );
}

#[test]
fn j12_earlier_reasons_are_unchanged_and_first_move_state_remains() {
    let mut g = after_start(&kinds_off(true));
    assert_eq!(
        g.submit(P0, "알삐삐"),
        rejected(P0, RejectReason::NotInDictionary, None)
    );
    // 여전히 첫 수
    assert_eq!(g.submit(P0, "알루미늄"), first_move_rejected(P0));
}

#[test]
fn j13_banned_category_comes_before_first_move_rule() {
    for cfg in [kinds_off(true), config()] {
        let mut g = after_start(&cfg);
        assert_eq!(
            g.submit(P0, "알탄"),
            rejected(P0, RejectReason::BannedCategory, None)
        );
    }
}

#[test]
fn j14_other_players_submission_is_ignored_without_judging() {
    let mut g = after_start(&kinds_off(true));
    let before = g.state.clone();
    assert_eq!(
        g.submit(P1, "알루미늄"),
        vec![Event::CommandIgnored {
            player: P1,
            reason: crate::IgnoreReason::NotYourTurn,
        }]
    );
    assert_eq!(g.state, before);
    // 무시된 명령은 첫 수 상태를 바꾸지 않는다.
    assert_eq!(g.submit(P0, "알루미늄"), first_move_rejected(P0));
}

#[test]
fn j15_only_rejections_until_timeout_is_a_hit() {
    let mut g = after_start(&kinds_off(true));
    for _ in 0..3 {
        assert_eq!(g.submit(P0, "알루미늄"), first_move_rejected(P0));
    }
    let events = g.tick(30_000);
    let (first, _, round) =
        expect_hit_then_reset(&events, &attack(P1, P0, [0, 1], HitCause::Timeout));
    assert_eq!((first, round), (P0, 2));
    // 거절된 단어는 사용 단어 목록에 들어가지 않았다: 새 라운드의 시작 단어가 `콩알`이면 여전히 11번으로 거절된다.
    if matches!(events.as_slice(), [_, Event::RoundReset { start_word, .. }] if start_word == "콩알")
    {
        assert_eq!(g.submit(P0, "알루미늄"), first_move_rejected(P0));
    }
}

#[test]
fn j16_word_whose_only_continuation_is_already_used_is_not_a_dead_end() {
    // `알새`의 이을 단어는 `새알` 하나뿐이고, `새알`은 시작 단어로 이미 쓰였다.
    for cfg in [kinds_off(true), config()] {
        let mut g = after_start(&cfg);
        assert_eq!(g.submit(P0, "알새"), accepted(P0, "알새", &['새']));
        // 실제로는 이을 수 없다.
        assert_eq!(
            g.submit(P1, "새알"),
            rejected(P1, RejectReason::AlreadyUsed, Some("새알"))
        );
    }
}

// ───────────── 표 J: 시작 단어 (J17~J20) ─────────────

/// 대결을 끝까지 '모르겠어요'로만 진행하며 나온 시작 단어를 순서대로 모은다.
fn start_word_sequence(dict: &FakeDictionary, cfg: &MatchConfig) -> Vec<String> {
    let mut g = Game::try_start(dict, cfg).unwrap();
    let mut words = vec![g.start_word()];
    while g.state.turn_timer().is_some() {
        let player = g.current();
        for event in g.give_up(player) {
            if let Event::RoundReset { start_word, .. } = event {
                words.push(start_word);
            }
        }
    }
    words
}

fn with_seed(cfg: &MatchConfig, seed: u64) -> MatchConfig {
    let mut cfg = cfg.clone();
    cfg.seed = seed;
    cfg
}

/// `기차`의 이을 단어(`차표`·`차비`)는 전부 한방단어다. `가구`·`지구`는 `구두`(→ `두부`)가 있다.
fn j17_dict() -> FakeDictionary {
    FakeDictionary::new()
        .with_start_word("기차")
        .with_start_word("가구")
        .with_start_word("지구")
        .with_nouns(["차표", "차비", "구두", "두부"])
}

#[test]
fn j17_candidate_whose_continuations_are_all_dead_ends_is_never_a_start_word() {
    let mut cfg = config();
    cfg.hits_to_win = 9;
    for allow in [true, false] {
        cfg.rules.allow_dead_end_words = allow;
        let mut seen = BTreeSet::new();
        for seed in 0..60 {
            let words = start_word_sequence(&j17_dict(), &with_seed(&cfg, seed));
            // 가구·지구가 다 쓰이면 시작 단어가 없어 대결이 끝난다(기차로 넘어가지 않는다).
            assert_eq!(words.len(), 2, "seed {seed}: {words:?}");
            seen.extend(words);
        }
        assert_eq!(
            seen,
            ["가구", "지구"].iter().map(|w| w.to_string()).collect()
        );
    }
    // 이을 단어 하나가 한방단어가 아니게 되면 `기차`도 나온다.
    let dict = j17_dict().with_noun("표지");
    let seen: BTreeSet<String> = (0..60)
        .flat_map(|seed| start_word_sequence(&dict, &with_seed(&cfg, seed)))
        .collect();
    assert!(seen.contains("기차"));
}

#[test]
fn j17_only_bad_candidates_means_no_start_word() {
    // 대결 시작 때: 오류, 상태 불변
    let dict = FakeDictionary::new()
        .with_start_word("기차")
        .with_nouns(["차표", "차비"]);
    assert_eq!(
        Game::try_start(&dict, &config()).unwrap_err(),
        EngineError::NoStartWord
    );
    // 대결 중: 승자 없이 종료
    let dict = j17_dict();
    let mut cfg = config();
    cfg.banned_words = vec!["지구".into()];
    let mut g = Game::try_start(&dict, &cfg).unwrap();
    assert_eq!(g.start_word(), "가구");
    let first = g.current();
    assert!(matches!(
        g.give_up(first).as_slice(),
        [
            Event::AttackHit { .. },
            Event::MatchEnded {
                winner: None,
                reason: MatchEndReason::NoStartWord,
                ..
            }
        ]
    ));
}

#[test]
fn j17_banned_or_filtered_continuations_do_not_count() {
    // `차표`만 한방단어가 아니다(`표지`). 금지어로 만들면 `기차`는 시작 단어가 될 수 없다.
    let dict = FakeDictionary::new()
        .with_start_word("기차")
        .with_nouns(["차표", "차비", "표지"]);
    assert!(Game::try_start(&dict, &config()).is_ok());
    let mut cfg = config();
    cfg.banned_words = vec!["차표".into()];
    assert_eq!(
        Game::try_start(&dict, &cfg).unwrap_err(),
        EngineError::NoStartWord
    );
    // 한방단어가 아닌 이을 단어가 방언뿐이면 방언을 껐을 때 시작 단어가 될 수 없다.
    let dict = FakeDictionary::new()
        .with_start_word("기차")
        .with_nouns(["차비", "표지"])
        .with_word("차표", dialect_noun());
    assert!(Game::try_start(&dict, &config()).is_ok());
    let mut cfg = config();
    cfg.rules.allow_dialect = false;
    assert_eq!(
        Game::try_start(&dict, &cfg).unwrap_err(),
        EngineError::NoStartWord
    );
    // 금지 카테고리 단어도 세지 않는다.
    let dict = FakeDictionary::new()
        .with_start_word("기차")
        .with_nouns(["차비", "표지"])
        .with_categorized_noun("차표", "violence");
    assert_eq!(
        Game::try_start(&dict, &config()).unwrap_err(),
        EngineError::NoStartWord
    );
}

#[test]
fn j17_dueum_candidates_are_searched_in_order() {
    // 시작 단어 `능력`: `력`으로 시작하는 말은 없고 `역사`(→ `사과`)가 있다.
    let dict = FakeDictionary::new()
        .with_start_word("능력")
        .with_nouns(["역사", "사과"]);
    assert!(Game::try_start(&dict, &config()).is_ok());
    // 정방향을 끄면 `역`은 허용 첫 글자가 아니다 → 이을 단어가 없어 후보가 아니다.
    let mut cfg = config();
    cfg.rules.dueum_forward = false;
    assert_eq!(
        Game::try_start(&dict, &cfg).unwrap_err(),
        EngineError::NoStartWord
    );
}

#[test]
fn j18_same_seed_gives_the_same_sequence_even_with_redraws() {
    // 다시 뽑기가 일어나는 사전: 끝글자 `차`의 후보 3개는 모두 쓸 수 없다.
    let dict = j17_dict()
        .with_start_word("녹차")
        .with_start_word("마차")
        .with_start_word("나무")
        .with_noun("무지");
    let mut cfg = config();
    cfg.hits_to_win = 9;
    let mut sequences = BTreeSet::new();
    for seed in 0..40 {
        let cfg = with_seed(&cfg, seed);
        let a = start_word_sequence(&dict, &cfg);
        let b = start_word_sequence(&dict, &cfg);
        assert_eq!(a, b, "seed {seed}");
        assert_eq!(a.len(), 3, "가구·지구·나무가 한 번씩: {a:?}");
        assert!(a.iter().all(|w| !w.ends_with('차')), "{a:?}");
        sequences.insert(a);
    }
    assert!(sequences.len() > 1, "seed에 따라 순서가 달라진다");
}

#[test]
fn j19_one_non_dead_end_continuation_among_a_hundred_is_enough() {
    // `기차`의 이을 단어 100개 가운데 한방단어가 아닌 것은 `차표`(→ `표지`) 하나다.
    // `차표`는 표기 순으로 맨 끝이라 둘째 쪽에서야 찾는다.
    let dict = FakeDictionary::new()
        .with_start_word("기차")
        .with_filler_nouns('차', 99)
        .with_nouns(["차표", "표지"]);
    let position = dict
        .words()
        .filter(|w| w.starts_with('차'))
        .position(|w| w == "차표")
        .unwrap();
    assert!(position >= FIRST_MOVE_LOOKUP_PAGE as usize);
    let g = Game::try_start(&dict, &config()).unwrap();
    assert_eq!(g.start_word(), "기차");
    assert_eq!(g.dict.words_starting_with_calls(), 2, "찾은 쪽에서 멈춘다");
    // 그 하나가 없으면 후보가 아니다.
    let mut without = dict.clone();
    without.remove("표지");
    assert_eq!(
        Game::try_start(&without, &config()).unwrap_err(),
        EngineError::NoStartWord
    );
}

#[test]
fn j20_lowered_threshold_requires_the_same_condition() {
    // 기준 이상(100)인 후보는 `기차`뿐. 낮춘 기준의 후보 `가구`는 이을 단어가 `구두` 하나이고 한방단어다.
    // `나비`는 `비누`(→ `누나`)가 있다.
    let dict = FakeDictionary::new()
        .with_start_word("기차")
        .with_start_word("가구")
        .with_start_word("나비")
        .with_filler_nouns('차', 99)
        .with_nouns(["차표", "표지", "구두", "비누", "누나"]);
    let mut cfg = config();
    cfg.hits_to_win = 9;
    for seed in 0..40 {
        let words = start_word_sequence(&dict, &with_seed(&cfg, seed));
        assert_eq!(words, ["기차", "나비"], "seed {seed}");
    }
}

// ───────────── 첫 수 상태 ─────────────

#[test]
fn first_move_state_is_rearmed_by_a_new_start_match() {
    let mut g = after_start(&kinds_off(true));
    assert!(is_accepted(&g.submit(P0, "알밤")));
    // 같은 설정으로 다시 시작하면 다시 첫 수다.
    let config = g.config.clone();
    g.apply(Command::StartMatch { config });
    assert_eq!(g.current(), P0);
    assert_eq!(g.submit(P0, "알루미늄"), first_move_rejected(P0));
}

#[test]
fn tick_and_warning_do_not_end_the_first_move_state() {
    let mut g = after_start(&kinds_off(true));
    assert_eq!(g.tick(20_000), vec![]);
    assert!(matches!(
        g.tick(5_000).as_slice(),
        [Event::TimerWarning { .. }]
    ));
    assert_eq!(g.submit(P0, "알루미늄"), first_move_rejected(P0));
    assert_eq!(g.timer().remaining_ms, 5_000);
}

#[test]
fn first_move_dead_end_also_hit_by_earlier_reasons_gets_the_earlier_reason() {
    // 금지어(5번)
    let mut cfg = kinds_off(true);
    cfg.banned_words = vec!["알루미늄".into()];
    let mut g = after_start(&cfg);
    assert_eq!(
        g.submit(P0, "알루미늄"),
        rejected(P0, RejectReason::BannedWord, None)
    );
    // 끈 종류(8번): 방언으로만 실린 한방단어
    let dict = j_dict().with_word("알토톨", dialect_noun());
    let mut g = Game::start(&dict, &kinds_off(true), P0, "새알");
    assert_eq!(
        g.submit(P0, "알토톨"),
        rejected(P0, RejectReason::ExcludedWordKind, None)
    );
    // 방언을 켜면 같은 단어가 11번으로 거절된다.
    let mut cfg = kinds_off(true);
    cfg.rules.allow_dialect = true;
    let mut g = Game::start(&dict, &cfg, P0, "새알");
    assert_eq!(
        g.submit(P0, "알토톨"),
        rejected(P0, RejectReason::DeadEndOnFirstMove, Some("알토톨"))
    );
    // 첫 글자가 틀리면 3번
    let mut g = after_start(&kinds_off(true));
    assert_eq!(
        g.submit(P0, "밤톨"),
        rejected(P0, RejectReason::WrongStartChar, Some("밤톨"))
    );
}

// ───────────── 기억과 원자성 (§5.5의 6, §7.2) ─────────────

#[test]
fn last_char_result_is_remembered_for_the_match() {
    // 후보 셋의 끝글자가 모두 `차`다 → 사전 조회는 대결 시작 때 한 번뿐이다.
    let dict = FakeDictionary::new()
        .with_start_word("기차")
        .with_start_word("녹차")
        .with_start_word("마차")
        .with_nouns(["차표", "표지"]);
    let mut cfg = config();
    cfg.hits_to_win = 9;
    let mut g = Game::try_start(&dict, &cfg).unwrap();
    assert_eq!(g.dict.words_starting_with_calls(), 1);
    for _ in 0..2 {
        let player = g.current();
        assert!(matches!(
            g.give_up(player).as_slice(),
            [_, Event::RoundReset { .. }]
        ));
    }
    assert_eq!(g.dict.words_starting_with_calls(), 1);
}

/// 라운드 리셋에서 새 끝글자를 확인해야 하는 사전: 후보의 끝글자가 모두 다르다.
fn many_last_chars_dict() -> FakeDictionary {
    FakeDictionary::new()
        .with_start_word("기차")
        .with_start_word("가구")
        .with_start_word("나비")
        .with_start_word("사과")
        .with_nouns([
            "차표", "표지", "구두", "두부", "비누", "누나", "과자", "자리",
        ])
}

#[test]
fn lookup_failure_during_round_reset_leaves_state_and_rng_untouched() {
    for seed in 0..10 {
        let cfg = with_seed(&config(), seed);
        let mut g = Game::try_start(&many_last_chars_dict(), &cfg).unwrap();
        g.tick(3_000);
        let player = g.current();
        let before = g.state.clone();
        let mut reference = g.clone();

        g.dict.fail_words_starting_with(true);
        for command in [
            Command::GiveUpTurn { player },
            Command::Tick { elapsed_ms: 27_000 },
        ] {
            assert!(matches!(
                g.state.apply(&g.dict, command),
                Err(EngineError::Dictionary(_))
            ));
            assert_eq!(
                g.state, before,
                "seed {seed}: Err이면 상태가 호출 전과 같다"
            );
        }
        // 다른 명령은 이 조회를 쓰지 않는다.
        assert_eq!(g.tick(1_000), vec![]);
        reference.tick(1_000);

        // 사전이 돌아오면 실패가 없었던 대결과 똑같이 이어진다(난수기의 위치 포함).
        g.dict.fail_words_starting_with(false);
        for _ in 0..3 {
            if g.state.turn_timer().is_none() {
                break;
            }
            let player = g.current();
            assert_eq!(g.give_up(player), reference.give_up(player), "seed {seed}");
        }
        assert_eq!(g.state, reference.state);
    }
}

#[test]
fn lookup_failure_during_start_match_keeps_the_previous_match() {
    let dict = many_last_chars_dict();
    let mut g = Game::try_start(&dict, &config()).unwrap();
    g.tick(2_000);
    let before = g.state.clone();
    g.dict.fail_words_starting_with(true);
    assert!(matches!(
        g.state.apply(
            &g.dict,
            Command::StartMatch {
                config: with_seed(&config(), 7)
            }
        ),
        Err(EngineError::Dictionary(_))
    ));
    assert_eq!(g.state, before);

    let mut fresh = GameState::new();
    assert!(fresh
        .apply(&g.dict, Command::StartMatch { config: config() })
        .is_err());
    assert_eq!(fresh, GameState::new());
}

#[test]
fn match_point_hit_does_not_look_up_a_start_word() {
    // 목표에 도달하는 타격에서는 시작 단어를 고르지 않으므로 사전이 실패해도 대결이 끝난다.
    let mut cfg = config();
    cfg.hits_to_win = 1;
    let mut g = Game::try_start(&many_last_chars_dict(), &cfg).unwrap();
    g.dict.fail_words_starting_with(true);
    let player = g.current();
    assert!(matches!(
        g.give_up(player).as_slice(),
        [
            _,
            Event::MatchEnded {
                reason: MatchEndReason::HitsReached,
                ..
            }
        ]
    ));
}

// ───────────── 불변식 9 (§6.6) ─────────────

/// 대결 설정으로 만든 "첫 글자 → 허용 단어 수"(엔진과 따로 센다).
fn allowed_counts(dict: &FakeDictionary, cfg: &MatchConfig) -> BTreeMap<char, u32> {
    let preset = SAFETY_PRESET
        .iter()
        .fold(CategorySet::default(), |acc, id| {
            acc.union(dict.category(id))
        });
    let filter = WordFilter::new(&cfg.rules, preset);
    dict.count_allowed_by_first_char(&filter)
        .unwrap()
        .into_iter()
        .collect()
}

fn continuations(counts: &BTreeMap<char, u32>, next_chars: &[char]) -> u32 {
    next_chars
        .iter()
        .map(|c| counts.get(c).copied().unwrap_or(0))
        .sum()
}

/// 넉넉한 사전: 한방단어(`밤톨`·`차비`·`알루미늄` 등)와 그렇지 않은 단어가 섞여 있다.
fn invariant_dict() -> FakeDictionary {
    j_dict()
        .with_start_word("기차")
        .with_start_word("가구")
        .with_start_word("나비")
        .with_start_word("사과")
        .with_start_word("마차")
        .with_nouns([
            "차표", "차비", "표지", "지구", "구두", "두부", "부자", "비누", "누나", "과자", "자리",
            "리본", "이불", "송이", "차고", "고기", "기린", "새우", "우유", "유리", "알약",
        ])
}

#[test]
fn invariant_9_first_accepted_word_of_every_round_is_not_a_dead_end() {
    let dict = invariant_dict();
    let all_words: Vec<String> = dict.words().map(str::to_string).collect();
    let mut rounds_checked = 0;
    let mut dead_end_second_moves = 0;
    for (index, base) in [config(), kinds_off(true), kinds_off(false)]
        .into_iter()
        .enumerate()
    {
        for seed in 0..40u64 {
            let mut cfg = with_seed(&base, seed);
            cfg.hits_to_win = 4;
            let counts = allowed_counts(&dict, &cfg);
            let mut g = Game::try_start(&dict, &cfg).unwrap();
            let mut start_next = match &g.started {
                Event::MatchStarted { next_chars, .. } => next_chars.clone(),
                other => panic!("{other:?}"),
            };
            let mut first_move = true;
            let mut step = seed as usize + index;
            while g.state.turn_timer().is_some() {
                // 시작 단어에는 한방단어가 아닌 이을 단어가 1개 이상 있다.
                if first_move {
                    rounds_checked += 1;
                    let playable = all_words.iter().any(|w| {
                        let first = w.chars().next().unwrap();
                        let last = w.chars().last().unwrap();
                        start_next.contains(&first)
                            && dict.lookup(w).unwrap().is_some_and(|info| {
                                !info.categories.intersects(dict.category("violence"))
                                    && (info.usage.general || cfg.rules.allow_dialect)
                            })
                            && continuations(
                                &counts,
                                &wordchain_hangul::next_chars(last, cfg.rules.dueum()),
                            ) >= 1
                    });
                    assert!(
                        playable,
                        "seed {seed}: 낼 수 있는 첫 수가 없다 {start_next:?}"
                    );
                }
                // 사전의 단어를 돌아가며 내 본다. 몇 번에 한 번은 포기한다.
                let player = g.current();
                step += 1;
                let mut played = false;
                if !step.is_multiple_of(5) {
                    for offset in 0..all_words.len() {
                        let word = &all_words[(step * 7 + offset) % all_words.len()];
                        let events = g.submit(player, word);
                        if let [Event::WordAccepted { next_chars, .. }] = events.as_slice() {
                            let count = continuations(&counts, next_chars);
                            if first_move {
                                assert!(count >= 1, "seed {seed}: 첫 수 {word}가 한방단어다");
                            } else if count == 0 {
                                dead_end_second_moves += 1;
                            }
                            first_move = false;
                            played = true;
                            break;
                        }
                    }
                }
                if !played {
                    for event in g.give_up(player) {
                        if let Event::RoundReset { next_chars, .. } = event {
                            start_next = next_chars;
                            first_move = true;
                        }
                    }
                }
            }
        }
    }
    assert!(rounds_checked > 200);
    assert!(
        dead_end_second_moves > 0,
        "둘째 수 이후의 한방단어 수락도 지나갔어야 한다"
    );
}
