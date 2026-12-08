//! 설정 검증, 에러와 원자성, 금지어 정규화, 불변식(`docs/architecture.md` §4.3, §6.6).

use super::*;
use crate::{
    BattleMode, CategoryId, ConfigError, IgnoreReason, LookupError, MatchEndReason, SAFETY_PRESET,
};

fn start_with(dict: &FakeDictionary, edit: impl Fn(&mut MatchConfig)) -> Result<Game, EngineError> {
    let mut cfg = config();
    edit(&mut cfg);
    Game::try_start(dict, &cfg)
}

// ───────────── hits_to_win ─────────────

#[test]
fn hits_to_win_must_be_one_to_nine() {
    for bad in [0u8, 10, 11, 100, 255] {
        assert_eq!(
            start_with(&base_dict(), |c| c.hits_to_win = bad).unwrap_err(),
            EngineError::InvalidConfig(ConfigError::HitsToWinOutOfRange(bad))
        );
    }
    for good in 1u8..=9 {
        let g = start_with(&base_dict(), |c| c.hits_to_win = good).unwrap();
        assert!(
            matches!(g.started, Event::MatchStarted { hits_to_win, .. } if hits_to_win == good)
        );
    }
}

#[test]
fn hits_to_win_one_ends_on_first_failure() {
    let mut g = start_with(&base_dict(), |c| c.hits_to_win = 1).unwrap();
    let p = g.current();
    let mut hits = [0u8; 2];
    hits[p.opponent().index()] = 1;
    assert_eq!(
        g.tick(20_000),
        vec![
            attack(p.opponent(), p, hits, HitCause::Timeout),
            Event::MatchEnded {
                winner: Some(p.opponent()),
                reason: MatchEndReason::HitsReached,
                hits
            },
        ]
    );
}

#[test]
fn hits_to_win_nine_needs_nine_hits() {
    let mut dict = base_dict().with_filler_nouns('차', 30);
    for word in [
        "녹차", "마차", "세차", "풍차", "홍차", "주차", "하차", "승차", "정차",
    ] {
        dict = dict.with_start_word(word);
    }
    let mut g = start_with(&dict, |c| c.hits_to_win = 9).unwrap();
    let mut hit_count = 0;
    loop {
        let events = g.hit(P1);
        hit_count += 1;
        match events.as_slice() {
            [Event::AttackHit { hits, .. }, Event::RoundReset { round, .. }] => {
                assert_eq!(*hits, [hit_count, 0]);
                assert_eq!(*round, u32::from(hit_count) + 1);
            }
            [Event::AttackHit { hits, .. }, Event::MatchEnded { winner, reason, .. }] => {
                assert_eq!(*hits, [9, 0]);
                assert_eq!((*winner, *reason), (Some(P0), MatchEndReason::HitsReached));
                break;
            }
            other => panic!("{other:?}"),
        }
    }
    assert_eq!(hit_count, 9);
}

// ───────────── 카테고리 ─────────────

#[test]
fn unknown_banned_category_is_invalid_config() {
    let err = start_with(&base_dict(), |c| {
        c.banned_categories = vec![CategoryId::new("religion"), CategoryId::new("nope")]
    })
    .unwrap_err();
    assert_eq!(
        err,
        EngineError::InvalidConfig(ConfigError::UnknownCategory("nope".into()))
    );
}

#[test]
fn safety_preset_may_be_listed_explicitly() {
    let g = start_with(&base_dict(), |c| {
        c.banned_categories = SAFETY_PRESET
            .iter()
            .map(|id| CategoryId::new(*id))
            .collect()
    });
    assert!(g.is_ok());
}

#[test]
fn dictionary_without_safety_preset_is_a_dictionary_error() {
    // 사전이 안전 프리셋 id를 모른다 → 안전 필터 없이 시작하지 않는다.
    let mut dict = FakeDictionary::without_categories();
    dict.insert("기차", crate::test_support::start_word_noun());
    dict.insert("차표", crate::test_support::general_noun());
    assert_eq!(
        Game::try_start(&dict, &config()).unwrap_err(),
        EngineError::Dictionary(LookupError::UnknownCategory("profanity".into()))
    );
}

#[test]
fn safety_preset_is_always_applied() {
    for category in SAFETY_PRESET {
        let dict = base_dict().with_categorized_noun("차가가", category);
        let mut g = Game::start(&dict, &config(), P0, "기차");
        assert_eq!(
            g.submit(P0, "차가가"),
            rejected(P0, RejectReason::BannedCategory, None),
            "{category}"
        );
    }
    // 프리셋이 아닌 카테고리는 추가했을 때만 금지된다. (`가지`: 첫 수 `차가가`가 한방단어가 아니게 — ADR-0025)
    let dict = base_dict()
        .with_noun("가지")
        .with_categorized_noun("차가가", "military");
    let mut g = Game::start(&dict, &config(), P0, "기차");
    assert!(is_accepted(&g.submit(P0, "차가가")));
    let mut cfg = config();
    cfg.banned_categories = vec![CategoryId::new("military")];
    let mut g = Game::start(&dict, &cfg, P0, "기차");
    assert_eq!(
        g.submit(P0, "차가가"),
        rejected(P0, RejectReason::BannedCategory, None)
    );
}

// ───────────── 사전 오류와 원자성 ─────────────

#[test]
fn dictionary_failure_at_start_keeps_state() {
    let dict = base_dict();
    dict.fail_lookups(true);
    let mut state = GameState::new();
    let result = state.apply(&dict, Command::StartMatch { config: config() });
    assert!(matches!(
        result,
        Err(EngineError::Dictionary(LookupError::Backend(_)))
    ));
    assert_eq!(state, GameState::new());
}

#[test]
fn dictionary_failure_during_submit_keeps_state() {
    let mut g = Game::start(&base_dict(), &config(), P0, "기차");
    g.tick(3_000);
    let before = g.state.clone();
    g.dict.fail_lookups(true);
    // 6번(사전 조회)에서 실패, 그리고 WrongStartChar의 단어 조회에서 실패
    for word in ["차표", "사과"] {
        let result = g.state.apply(
            &g.dict,
            Command::SubmitWord {
                player: P0,
                word: word.into(),
            },
        );
        assert!(matches!(
            result,
            Err(EngineError::Dictionary(LookupError::Backend(_)))
        ));
        assert_eq!(g.state, before);
    }
    // 사전을 조회하지 않는 경로는 사전이 고장 나도 동작한다.
    assert_eq!(
        g.submit(P0, "차1"),
        rejected(P0, RejectReason::InvalidInput, None)
    );
    assert_eq!(
        g.submit(P0, "차"),
        rejected(P0, RejectReason::TooShort, None)
    );
    assert_eq!(g.state, before);
}

#[test]
fn timer_and_turn_failure_do_not_touch_the_dictionary() {
    let mut g = Game::start(&base_dict().with_start_word("녹차"), &config(), P0, "기차");
    g.dict.fail_lookups(true);
    assert_eq!(g.tick(1_000), vec![]);
    assert_eq!(g.give_up(P1).len(), 1, "무시");
    assert!(matches!(
        g.give_up(P0).as_slice(),
        [Event::AttackHit { .. }, Event::RoundReset { .. }]
    ));
    assert!(matches!(
        g.tick(20_000).as_slice(),
        [Event::AttackHit { .. }, _]
    ));
    assert_eq!(g.forfeit(P0).len(), 1);
}

// ───────────── 금지어 정규화 ─────────────

#[test]
fn banned_words_are_normalized_and_junk_entries_are_dropped() {
    let mut cfg = config();
    cfg.banned_words = vec![
        " 차 표 ".into(),                          // 공백
        "\u{110E}\u{1161}\u{1100}\u{1169}".into(), // NFD `차고`
        "abc".into(),                              // 완성형 한글이 아님 → 버림
        "차1".into(),                              // 버림
        "".into(),                                 // 빈 항목 → 버림
        "   ".into(),
        "차표".into(), // 중복
    ];
    // `차비`는 첫 수로 내므로 한방단어가 아니어야 한다(`비누`) — ADR-0025
    let dict = base_dict().with_nouns(["차비", "비누"]);
    let mut g = Game::start(&dict, &cfg, P0, "기차");
    assert_eq!(
        g.submit(P0, "차표"),
        rejected(P0, RejectReason::BannedWord, None)
    );
    assert_eq!(
        g.submit(P0, "차고"),
        rejected(P0, RejectReason::BannedWord, None)
    );
    assert_eq!(
        g.submit(P0, "차 고"),
        rejected(P0, RejectReason::BannedWord, None)
    );
    // 버려진 항목은 다른 사유에 영향을 주지 않는다.
    assert_eq!(
        g.submit(P0, "차1"),
        rejected(P0, RejectReason::InvalidInput, None)
    );
    assert!(is_accepted(&g.submit(P0, "차비")));
}

// ───────────── 그 밖의 전이 ─────────────

#[test]
fn battle_mode_is_stored_but_does_not_affect_rules() {
    let modes = [
        BattleMode::Tank,
        BattleMode::ArmWrestling,
        BattleMode::TugOfWar,
        BattleMode::RobotBoxing,
    ];
    let mut logs = Vec::new();
    for mode in modes {
        let mut g = start_with(&base_dict().with_start_word("녹차"), |c| {
            c.battle_mode = mode
        })
        .unwrap();
        assert_eq!(g.state.battle_mode(), Some(mode));
        let p = g.current();
        let mut log = vec![g.started.clone()];
        log.extend(g.submit(p, "차표"));
        log.extend(g.tick(20_000));
        log.extend(g.forfeit(p));
        assert_eq!(g.state.battle_mode(), None);
        logs.push(log);
    }
    assert!(logs.windows(2).all(|w| w[0] == w[1]));
}

#[test]
fn not_your_turn_submit_is_not_judged_and_carries_no_word() {
    let mut g = Game::start(&base_dict(), &config(), P0, "기차");
    let before = g.state.clone();
    g.dict.fail_lookups(true); // 판정했다면 사전 오류가 났을 것이다
    for word in ["차표", "1", ""] {
        assert_eq!(
            g.submit(P1, word),
            vec![Event::CommandIgnored {
                player: P1,
                reason: IgnoreReason::NotYourTurn
            }]
        );
    }
    assert_eq!(g.state, before);
}

/// 불변식(§6.6): 정해진 규칙으로 만든 긴 명령 열을 여러 seed로 돌려 확인한다.
#[test]
fn invariants_hold_over_scripted_matches() {
    let mut dict = base_dict().with_filler_nouns('차', 40);
    for word in ["녹차", "마차", "세차", "풍차"] {
        dict = dict.with_start_word(word);
    }
    let words: Vec<String> = dict.words().map(str::to_string).collect();

    for seed in 0..40u64 {
        let mut cfg = config();
        cfg.seed = seed;
        cfg.hits_to_win = 1 + (seed % 4) as u8;
        cfg.rules.allow_dead_end_words = seed % 2 == 0;
        let mut g = Game::try_start(&dict, &cfg).unwrap();
        let mut used = vec![g.start_word()];
        let mut attack_count = 0u32;
        let mut ended = false;
        // 간단한 선형 합동 수열로 명령을 고른다(테스트 안에서만 쓰는 결정론적 수열).
        let mut x = seed.wrapping_mul(6_364_136_223_846_793_005).wrapping_add(1);
        for _ in 0..400 {
            x = x
                .wrapping_mul(6_364_136_223_846_793_005)
                .wrapping_add(1_442_695_040_888_963_407);
            let pick = (x >> 33) as usize;
            let player = if pick.is_multiple_of(2) { P0 } else { P1 };
            let command = match pick % 7 {
                0..=2 => Command::SubmitWord {
                    player,
                    word: words[(pick / 7) % words.len()].clone(),
                },
                3 | 4 => Command::Tick {
                    elapsed_ms: ((pick / 7) % 9_000) as u32,
                },
                5 => Command::GiveUpTurn { player },
                _ if pick % 97 == 6 => Command::Forfeit { player },
                _ => Command::Tick { elapsed_ms: 0 },
            };
            let before = g.state.clone();
            let events = g.apply(command.clone());

            // 2. AttackHit은 한 번의 apply에 최대 1개
            let hits_in_response = events
                .iter()
                .filter(|e| matches!(e, Event::AttackHit { .. }))
                .count();
            assert!(hits_in_response <= 1);
            for (i, event) in events.iter().enumerate() {
                match event {
                    // 1. 거절·무시는 상태를 바꾸지 않는다
                    Event::WordRejected { .. } | Event::CommandIgnored { .. } => {
                        assert_eq!(g.state, before);
                        assert_eq!(events.len(), 1);
                    }
                    // 3. AttackHit 뒤에는 RoundReset 또는 MatchEnded
                    Event::AttackHit { hits, .. } => {
                        attack_count += 1;
                        assert!(matches!(
                            events.get(i + 1),
                            Some(Event::RoundReset { .. } | Event::MatchEnded { .. })
                        ));
                        // 5. hits의 합 = AttackHit 수, 목표를 넘지 않는다
                        assert_eq!(u32::from(hits[0]) + u32::from(hits[1]), attack_count);
                        assert!(hits.iter().all(|h| *h <= cfg.hits_to_win));
                    }
                    // 6. 사용 단어 목록에 같은 표기가 두 번 들어가지 않는다
                    Event::WordAccepted { word, .. } => {
                        assert!(!used.contains(word), "{word} 재사용");
                        used.push(word.clone());
                    }
                    Event::RoundReset { start_word, .. } => {
                        assert!(!used.contains(start_word), "{start_word} 재사용");
                        used.push(start_word.clone());
                    }
                    Event::MatchEnded { .. } => {
                        assert!(!ended);
                        ended = true;
                    }
                    Event::TimerWarning { .. } | Event::MatchStarted { .. } => {}
                }
            }
            // 4. MatchEnded 뒤에는 어떤 명령도 상태를 바꾸지 않는다
            if ended && !matches!(events.last(), Some(Event::MatchEnded { .. })) {
                assert_eq!(g.state, before);
                assert_eq!(g.state.turn_timer(), None);
            }
            // 타이머는 항상 1..=20000
            if let Some(timer) = g.state.turn_timer() {
                assert!(timer.remaining_ms >= 1 && timer.remaining_ms <= 20_000);
                assert_eq!(timer.limit_ms, 20_000);
            }
        }
    }
}
