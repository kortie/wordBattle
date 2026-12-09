//! 예시 표 I(시작 단어)와 시작 단어 선택 규칙 (`docs/architecture.md` §5.5, §7.2).

use std::collections::BTreeSet;

use super::*;
use crate::test_support::{dialect_noun, place_noun, start_word_noun};
use crate::{CategoryId, Difficulty, MatchEndReason, START_WORD_MIN_CONTINUATIONS};

const SEEDS: u64 = 60;

/// seed 0..SEEDS로 시작했을 때 나온 첫 시작 단어의 집합.
fn start_words(dict: &FakeDictionary, cfg: &MatchConfig) -> BTreeSet<String> {
    (0..SEEDS)
        .map(|seed| {
            let mut cfg = cfg.clone();
            cfg.seed = seed;
            Game::try_start(dict, &cfg).unwrap().start_word()
        })
        .collect()
}

fn set(words: &[&str]) -> BTreeSet<String> {
    words.iter().map(|w| w.to_string()).collect()
}

/// `기차`(이을 단어 100개)와 `가구`(이을 단어 100개)가 후보인 사전.
fn two_pool_dict() -> FakeDictionary {
    FakeDictionary::new()
        .with_start_word("기차")
        .with_start_word("가구")
        .with_filler_nouns('차', 100)
        .with_filler_nouns('구', 100)
}

#[test]
fn threshold_constant_is_one_hundred() {
    assert_eq!(START_WORD_MIN_CONTINUATIONS, 100);
}

#[test]
fn i1_start_word_is_a_graded_general_noun_with_enough_continuations() {
    // `가구`는 이을 단어가 99개라 기준(100)에 못 미친다.
    let dict = FakeDictionary::new()
        .with_start_word("기차")
        .with_start_word("가구")
        .with_filler_nouns('차', 100)
        .with_filler_nouns('구', 99);
    assert_eq!(start_words(&dict, &config()), set(&["기차"]));
    // 둘 다 100개면 둘 다 나온다.
    assert_eq!(
        start_words(&two_pool_dict(), &config()),
        set(&["가구", "기차"])
    );
}

#[test]
fn intermediate_is_a_candidate_but_advanced_and_ungraded_are_not() {
    let graded = |d: Option<Difficulty>| {
        let mut info = start_word_noun();
        info.difficulty = d;
        info
    };
    let dict = FakeDictionary::new()
        .with_word("기차", graded(Some(Difficulty::Beginner)))
        .with_word("마차", graded(Some(Difficulty::Intermediate)))
        .with_word("세차", graded(Some(Difficulty::Advanced)))
        .with_word("풍차", graded(None))
        .with_filler_nouns('차', 100);
    assert_eq!(start_words(&dict, &config()), set(&["기차", "마차"]));
}

#[test]
fn candidates_must_be_krdict_general_common_nouns() {
    let mut not_krdict = start_word_noun();
    not_krdict.sources.krdict = false;
    let mut dialect = dialect_noun();
    dialect.sources.krdict = true;
    dialect.difficulty = Some(Difficulty::Beginner);
    let mut place = place_noun();
    place.sources.krdict = true;
    place.difficulty = Some(Difficulty::Beginner);
    let mut rescued = start_word_noun();
    rescued.safe_without_allowlist = false; // 허용 목록으로 구제된 단어

    let dict = FakeDictionary::new()
        .with_start_word("기차")
        .with_word("마차", not_krdict)
        .with_word("세차", dialect)
        .with_word("풍차", place)
        .with_word("홍차", rescued)
        .with_filler_nouns('차', 100);
    assert_eq!(start_words(&dict, &config()), set(&["기차"]));

    // 구제된 단어도 아이가 내는 것은 된다.
    let dict = dict.with_noun("차홍");
    let mut g = Game::try_start(&dict, &config()).unwrap();
    let p = g.current();
    assert!(is_accepted(&g.submit(p, "차홍")));
    assert!(is_accepted(&g.submit(p.opponent(), "홍차")));
}

#[test]
fn i2_same_seed_gives_the_same_start_word_sequence() {
    let mut dict = two_pool_dict();
    for word in [
        "녹차", "마차", "세차", "풍차", "홍차", "도구", "야구", "입구",
    ] {
        dict = dict.with_start_word(word);
    }
    let run = |seed: u64| {
        let mut cfg = config();
        cfg.seed = seed;
        cfg.hits_to_win = 9;
        let mut g = Game::try_start(&dict, &cfg).unwrap();
        let mut log = vec![g.started.clone()];
        for i in 0..8 {
            let p = g.current();
            if i % 3 == 0 {
                g.play_any();
                log.extend(g.tick(30_000));
            } else {
                log.extend(g.give_up(p));
            }
        }
        log
    };
    assert_eq!(run(7), run(7));
    assert_eq!(run(123_456_789), run(123_456_789));
    // seed가 다르면 (이 픽스처에서는) 순서가 달라진다.
    let distinct: BTreeSet<String> = (0..20).map(|s| format!("{:?}", run(s))).collect();
    assert!(distinct.len() > 1);
}

#[test]
fn first_player_is_chosen_by_seed() {
    let firsts: BTreeSet<PlayerId> = (0..SEEDS)
        .map(|seed| {
            let mut cfg = config();
            cfg.seed = seed;
            Game::try_start(&base_dict(), &cfg).unwrap().first_player()
        })
        .collect();
    assert_eq!(firsts.len(), 2, "seed에 따라 두 플레이어 모두 선공이 된다");
}

#[test]
fn i3_dead_end_words_are_never_start_words() {
    // 초급이지만 이을 단어가 0개인 `라듐`
    let dict = base_dict().with_start_word("라듐");
    assert_eq!(start_words(&dict, &config()), set(&["기차"]));
    // 그 단어뿐이면 시작할 수 없다(한방단어 허용 설정과 무관).
    let only = FakeDictionary::new()
        .with_start_word("라듐")
        .with_noun("차표");
    assert_eq!(
        Game::try_start(&only, &config()).unwrap_err(),
        EngineError::NoStartWord
    );
}

#[test]
fn i4_safety_preset_words_are_never_start_words() {
    for category in crate::SAFETY_PRESET {
        let mut bad = start_word_noun();
        bad.categories = FakeDictionary::new().category(category);
        // 허용 목록과 무관하게, 안전 프리셋에 걸리면 후보가 아니다.
        bad.safe_without_allowlist = true;
        let dict = base_dict().with_word("마차", bad);
        let edits: [fn(&mut MatchConfig); 4] = [
            |_: &mut MatchConfig| {},
            |c: &mut MatchConfig| c.rules.allow_dead_end_words = false,
            |c: &mut MatchConfig| c.rules.allow_dialect = false,
            |c: &mut MatchConfig| c.banned_categories = vec![CategoryId::new("religion")],
        ];
        for edit in edits {
            let mut cfg = config();
            edit(&mut cfg);
            assert_eq!(start_words(&dict, &cfg), set(&["기차"]), "{category}");
        }
    }
}

#[test]
fn i5_banned_words_are_never_start_words() {
    let dict = base_dict().with_start_word("마차");
    assert_eq!(start_words(&dict, &config()), set(&["기차", "마차"]));
    let mut cfg = config();
    cfg.banned_words = vec![" 마 차 ".into()];
    assert_eq!(start_words(&dict, &cfg), set(&["기차"]));
}

#[test]
fn i6_added_banned_category_words_are_never_start_words() {
    let mut special = start_word_noun();
    special.categories = FakeDictionary::new().category("specialized");
    let dict = base_dict().with_word("마차", special);
    assert_eq!(start_words(&dict, &config()), set(&["기차", "마차"]));
    let mut cfg = config();
    cfg.banned_categories = vec![CategoryId::new("specialized")];
    assert_eq!(start_words(&dict, &cfg), set(&["기차"]));
}

#[test]
fn i7_kind_switches_are_reflected_in_continuation_count() {
    // `차`로 시작하는 단어: 일반어 60 + 방언 60. `구`로 시작하는 단어: 일반어 100.
    let dict = FakeDictionary::new()
        .with_start_word("기차")
        .with_start_word("가구")
        .with_filler_nouns('차', 60)
        .with_fillers('차', 60, dialect_noun())
        .with_filler_nouns('구', 100);
    assert_eq!(start_words(&dict, &config()), set(&["가구", "기차"]));
    let mut cfg = config();
    cfg.rules.allow_dialect = false;
    assert_eq!(start_words(&dict, &cfg), set(&["가구"]));
}

#[test]
fn banned_words_are_subtracted_from_continuation_count() {
    // `차` 단어 100개 중 하나를 금지어로 → 99개 → `기차`는 기준 미달
    let dict = two_pool_dict();
    let banned = dict
        .words()
        .find(|w| w.starts_with('차'))
        .unwrap()
        .to_string();
    let mut cfg = config();
    cfg.banned_words = vec![banned.clone(), banned.clone()]; // 중복은 한 번만 뺀다
    assert_eq!(start_words(&dict, &cfg), set(&["가구"]));
    // 사전에 없는 금지어, 허용 단어가 아닌 금지어는 수를 줄이지 않는다.
    let dict = two_pool_dict().with_categorized_noun("차나쁨", "violence");
    cfg.banned_words = vec!["차삐삐".into(), "차나쁨".into()];
    assert_eq!(start_words(&dict, &cfg), set(&["가구", "기차"]));
}

#[test]
fn dueum_candidates_are_included_in_continuation_count() {
    // `재능`→(능), `능력`→(력, 역): 역 단어 100개
    let dict = FakeDictionary::new()
        .with_start_word("능력")
        .with_start_word("가구")
        .with_filler_nouns('역', 100)
        .with_filler_nouns('구', 100);
    assert_eq!(start_words(&dict, &config()), set(&["가구", "능력"]));
    let mut cfg = config();
    cfg.rules.dueum_forward = false;
    assert_eq!(start_words(&dict, &cfg), set(&["가구"]));
}

#[test]
fn i8_round_reset_never_reuses_used_words() {
    // 후보: 기차, 차기, 녹차. 플레이어가 `차기`를 내면 그 단어는 시작 단어로 나오지 않는다.
    let dict = FakeDictionary::new()
        .with_start_word("기차")
        .with_start_word("차기")
        .with_start_word("녹차");
    let mut checked = 0;
    for seed in 0..SEEDS {
        let mut cfg = config();
        cfg.seed = seed;
        let mut g = Game::try_start(&dict, &cfg).unwrap();
        if g.start_word() != "기차" {
            continue;
        }
        let p = g.current();
        assert!(is_accepted(&g.submit(p, "차기")));
        let events = g.give_up(p.opponent());
        assert!(
            matches!(events.as_slice(), [_, Event::RoundReset { start_word, .. }] if start_word == "녹차"),
            "seed {seed}: {events:?}"
        );
        checked += 1;
    }
    assert!(checked >= 5);
}

#[test]
fn i9_i11_fallback_then_no_start_word_ends_without_winner() {
    // `기차`만 기준 이상(차 100개). `가구`는 이을 단어 3개.
    let dict = FakeDictionary::new()
        .with_start_word("기차")
        .with_start_word("가구")
        .with_filler_nouns('차', 100)
        .with_filler_nouns('구', 3);
    for seed in 0..10 {
        let mut cfg = config();
        cfg.seed = seed;
        let mut g = Game::try_start(&dict, &cfg).unwrap();
        assert_eq!(
            g.start_word(),
            "기차",
            "기준 이상인 후보가 있으면 거기서만 고른다"
        );
        let first = g.current();
        // I9: 기준 이상인 후보가 모두 쓰였다 → 이을 단어 1개 이상인 후보에서
        let events = g.give_up(first);
        assert!(
            matches!(events.as_slice(), [_, Event::RoundReset { start_word, round: 2, .. }] if start_word == "가구")
        );
        // I11: 후보가 하나도 남지 않았다 → 승자 없이 종료
        let events = g.give_up(first);
        let mut hits = [0u8; 2];
        hits[first.opponent().index()] = 2;
        assert_eq!(
            events,
            vec![
                attack(first.opponent(), first, hits, HitCause::GaveUp),
                Event::MatchEnded {
                    winner: None,
                    reason: MatchEndReason::NoStartWord,
                    hits,
                },
            ]
        );
        assert_eq!(g.state.turn_timer(), None);
    }
}

#[test]
fn hits_reached_wins_even_when_no_start_word_is_left() {
    // 마지막 타격으로 목표에 도달하면 시작 단어를 고르지 않는다.
    let dict = FakeDictionary::new()
        .with_start_word("기차")
        .with_nouns(["차표", "표지"]);
    let mut cfg = config();
    cfg.hits_to_win = 1;
    let mut g = Game::try_start(&dict, &cfg).unwrap();
    let first = g.current();
    assert!(matches!(
        g.give_up(first).as_slice(),
        [_, Event::MatchEnded { winner: Some(w), reason: MatchEndReason::HitsReached, .. }] if *w == first.opponent()
    ));
}

#[test]
fn i10_no_candidate_at_start_is_an_error_and_keeps_state() {
    // 후보가 하나도 없는 설정: 유일한 후보를 금지어로
    let dict = base_dict();
    let mut cfg = config();
    cfg.banned_words = vec!["기차".into()];
    let mut state = GameState::new();
    assert_eq!(
        state.apply(
            &dict,
            Command::StartMatch {
                config: cfg.clone()
            }
        ),
        Err(EngineError::NoStartWord)
    );
    assert_eq!(state, GameState::new());

    // 진행 중이던 대결이 있으면 그대로 이어진다.
    let mut g = Game::start(&dict, &config(), P0, "기차");
    g.tick(1_000);
    let before = g.state.clone();
    assert_eq!(
        g.state.apply(&g.dict, Command::StartMatch { config: cfg }),
        Err(EngineError::NoStartWord)
    );
    assert_eq!(g.state, before);
    assert!(is_accepted(&g.submit(P0, "차표")));

    // 사전에 등급 단어가 아예 없어도 같은 오류
    let empty = FakeDictionary::new().with_noun("차표");
    assert_eq!(
        Game::try_start(&empty, &config()).unwrap_err(),
        EngineError::NoStartWord
    );
}

/// 고정 seed의 기대값: 의존성(rand_chacha)이나 선택 절차가 바뀌면 이 테스트가 알려 준다(§7.2).
#[test]
fn seed_42_is_pinned() {
    let mut dict = two_pool_dict();
    for word in [
        "녹차", "마차", "세차", "풍차", "홍차", "도구", "야구", "입구",
    ] {
        dict = dict.with_start_word(word);
    }
    let mut cfg = MatchConfig::new(42);
    cfg.hits_to_win = 9;
    let mut g = Game::try_start(&dict, &cfg).unwrap();
    let mut seen = vec![format!("{}:{}", g.first_player().index(), g.start_word())];
    for _ in 0..4 {
        let p = g.current();
        match g.give_up(p).as_slice() {
            [_, Event::RoundReset { start_word, .. }] => seen.push(start_word.clone()),
            other => panic!("{other:?}"),
        }
    }
    assert_eq!(seen, PINNED_SEED_42);
}

const PINNED_SEED_42: [&str; 5] = ["1:홍차", "도구", "야구", "녹차", "가구"];
