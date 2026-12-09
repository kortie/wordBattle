//! 예시 표 D(타이머·재입력), E(한방단어).

use super::*;
use crate::{RuleOptions, TIMER_WARNING_MS, TURN_TIME_MS};

fn timer_dict() -> FakeDictionary {
    base_dict().with_start_word("녹차")
}

fn timer_game() -> Game {
    Game::start(&timer_dict(), &config(), P0, "기차")
}

fn remaining(g: &Game) -> u32 {
    g.timer().remaining_ms
}

// ───────────── 표 D (제한시간 30초 — ADR-0061) ─────────────

#[test]
fn constants_are_fixed() {
    assert_eq!(TURN_TIME_MS, 30_000);
    assert_eq!(TIMER_WARNING_MS, 5_000);
}

/// 새 턴의 타이머(P0 또는 P1, 30초 남음).
fn fresh_timer(player: PlayerId) -> TurnTimer {
    TurnTimer {
        player,
        remaining_ms: 30_000,
        limit_ms: 30_000,
    }
}

/// D1~D5를 진행한 상태를 돌려준다.
fn after_d5() -> Game {
    let mut g = timer_game();
    assert_eq!(g.timer(), fresh_timer(P0));
    // D1 — 8초 경과: 누적 8초 / 남은 22초
    assert_eq!(g.tick(8_000), vec![]);
    assert_eq!(remaining(&g), 22_000);
    // D2 — 거절돼도 P0 턴 유지, 타이머 리셋 없음
    assert_eq!(
        g.submit(P0, "차꾸꾸"),
        rejected(P0, RejectReason::NotInDictionary, None)
    );
    assert_eq!((g.current(), remaining(&g)), (P0, 22_000));
    // D3 — 3초 경과: 11초 / 19초
    assert_eq!(g.tick(3_000), vec![]);
    assert_eq!(remaining(&g), 19_000);
    // D4
    assert_eq!(
        g.submit(P0, "사과"),
        rejected(P0, RejectReason::WrongStartChar, Some("사과"))
    );
    assert_eq!((g.current(), remaining(&g)), (P0, 19_000));
    // D5 — 14초 경과: 25초 / 5초, 경고
    assert_eq!(
        g.tick(14_000),
        vec![Event::TimerWarning {
            player: P0,
            remaining_ms: 5_000
        }]
    );
    assert_eq!(remaining(&g), 5_000);
    g
}

#[test]
fn d1_to_d5_then_d6a_accept_resets_timer_for_opponent() {
    let mut g = after_d5();
    assert_eq!(g.submit(P0, "차표"), accepted(P0, "차표", &['표']));
    assert_eq!(g.timer(), fresh_timer(P1));
}

#[test]
fn d6b_timeout_at_exactly_thirty_seconds() {
    let mut g = after_d5();
    assert_eq!(g.tick(4_999), vec![]);
    assert_eq!(remaining(&g), 1);
    let events = g.tick(1);
    let (first, word, round) =
        expect_hit_then_reset(&events, &attack(P1, P0, [0, 1], HitCause::Timeout));
    assert_eq!((first, word.as_str(), round), (P0, "녹차", 2));
    assert_eq!(g.timer(), fresh_timer(P0));
}

#[test]
fn d6c_overflowing_tick_fails_once_and_discards_the_rest() {
    let mut g = after_d5();
    let events = g.tick(45_000);
    assert_eq!(events.len(), 2, "시간 초과는 한 번만");
    let (first, _, _) = expect_hit_then_reset(&events, &attack(P1, P0, [0, 1], HitCause::Timeout));
    assert_eq!(first, P0);
    // 넘친 시간은 다음 턴으로 넘어가지 않는다.
    assert_eq!(remaining(&g), 30_000);
}

#[test]
fn d7_d8_d9_warning_once_and_rejections_do_not_buy_time() {
    let mut g = timer_game();
    // D7
    assert_eq!(
        g.tick(29_000),
        vec![Event::TimerWarning {
            player: P0,
            remaining_ms: 1_000
        }]
    );
    // D8
    for _ in 0..3 {
        assert_eq!(
            g.submit(P0, "차꾸꾸"),
            rejected(P0, RejectReason::NotInDictionary, None)
        );
        assert_eq!(remaining(&g), 1_000);
    }
    assert_eq!(g.tick(500), vec![], "경고는 턴마다 한 번");
    // D9 — 누적 정확히 30초
    let events = g.tick(500);
    expect_hit_then_reset(&events, &attack(P1, P0, [0, 1], HitCause::Timeout));
    assert_eq!(remaining(&g), 30_000);
}

#[test]
fn time_limit_is_the_same_under_any_rule_options() {
    let variants = [
        RuleOptions::default(),
        RuleOptions {
            dueum_forward: false,
            dueum_reverse: true,
            ..RuleOptions::default()
        },
        RuleOptions {
            allow_dead_end_words: false,
            ..RuleOptions::default()
        },
        RuleOptions {
            allow_dialect: false,
            allow_north_korean: false,
            allow_archaic: false,
            allow_opendict_only: false,
            ..RuleOptions::default()
        },
    ];
    for rules in variants {
        let mut cfg = config();
        cfg.rules = rules;
        let mut g = Game::try_start(&timer_dict(), &cfg).unwrap();
        let p = g.current();
        assert_eq!(g.timer().limit_ms, 30_000);
        assert_eq!(g.tick(24_999), vec![]);
        assert_eq!(
            g.tick(1),
            vec![Event::TimerWarning {
                player: p,
                remaining_ms: 5_000
            }]
        );
        assert_eq!(g.tick(4_999), vec![]);
        assert!(matches!(g.tick(1).as_slice(), [Event::AttackHit { .. }, _]));
    }
}

#[test]
fn warning_reports_actual_remaining_and_is_skipped_on_timeout() {
    // 한 번에 큰 Tick: 남은 시간이 5초보다 작게 보고된다.
    let mut g = timer_game();
    assert_eq!(
        g.tick(27_000),
        vec![Event::TimerWarning {
            player: P0,
            remaining_ms: 3_000
        }]
    );
    // 같은 Tick에서 시간 초과가 되면 경고는 없다.
    let mut g = timer_game();
    let events = g.tick(30_000);
    assert!(!events
        .iter()
        .any(|e| matches!(e, Event::TimerWarning { .. })));
    assert!(matches!(
        events.as_slice(),
        [Event::AttackHit { .. }, Event::RoundReset { .. }]
    ));
}

#[test]
fn warning_flag_resets_on_next_turn() {
    let mut g = timer_game();
    assert_eq!(g.tick(26_000).len(), 1);
    assert!(is_accepted(&g.submit(P0, "차표")));
    assert_eq!(g.tick(24_000), vec![]);
    assert_eq!(
        g.tick(2_000),
        vec![Event::TimerWarning {
            player: P1,
            remaining_ms: 4_000
        }]
    );
}

#[test]
fn tick_zero_changes_nothing_and_huge_tick_does_not_overflow() {
    let mut g = timer_game();
    g.tick(1_234);
    let before = g.state.clone();
    assert_eq!(g.tick(0), vec![]);
    assert_eq!(g.state, before);

    g.tick(10_000);
    let events = g.tick(u32::MAX);
    assert_eq!(events.len(), 2);
    assert_eq!(remaining(&g), 30_000);
}

#[test]
fn submit_processed_before_timeout_is_valid() {
    let mut g = timer_game();
    g.tick(29_999);
    assert!(is_accepted(&g.submit(P0, "차표")));
    assert_eq!(g.tick(1), vec![]);
}

/// 20초가 지나도 아직 시간 초과가 아니다(예전 제한시간의 회귀 — ADR-0061).
#[test]
fn twenty_seconds_is_no_longer_a_timeout() {
    let mut g = timer_game();
    assert_eq!(g.tick(20_000), vec![]);
    assert_eq!((g.current(), remaining(&g)), (P0, 10_000));
}

// ───────────── 표 E ─────────────

fn dead_end_config(allow: bool) -> MatchConfig {
    let mut cfg = config();
    cfg.rules.allow_dead_end_words = allow;
    cfg
}

fn table_e_dict() -> FakeDictionary {
    FakeDictionary::new()
        .with_start_word("새알")
        .with_start_word("참새")
        .with_start_word("기차")
        .with_nouns(["알루미늄", "알밤", "밤송이", "차표", "표지"])
}

#[test]
fn e1_e2_dead_end_word_allowed_by_default() {
    // 표 E의 `새알`은 "앞 단어"다. 한방단어는 라운드의 둘째 수부터 낼 수 있으므로(ADR-0025, 표 J)
    // 시작 단어 `참새` 뒤에 P1이 `새알`을 낸 다음 P0이 `알루미늄`을 낸다.
    let mut g = Game::start(&table_e_dict(), &dead_end_config(true), P1, "참새");
    assert_eq!(g.submit(P1, "새알"), accepted(P1, "새알", &['알']));
    assert_eq!(
        g.submit(P0, "알루미늄"),
        accepted_dead_end(P0, "알루미늄", &['늄', '윰'])
    );
    assert_eq!(g.current(), P1);
    let events = g.tick(30_000);
    let (first, word, _) =
        expect_hit_then_reset(&events, &attack(P0, P1, [1, 0], HitCause::Timeout));
    assert_eq!((first, word.as_str()), (P1, "기차"));
}

#[test]
fn e1_as_the_first_move_of_a_round_is_rejected() {
    // 같은 단어를 시작 단어 `새알` 바로 뒤(첫 수)에 내면 허용 설정이어도 거절된다(표 J의 J1).
    let mut g = Game::start(&table_e_dict(), &dead_end_config(true), P0, "새알");
    assert_eq!(
        g.submit(P0, "알루미늄"),
        rejected(P0, RejectReason::DeadEndOnFirstMove, Some("알루미늄"))
    );
}

#[test]
fn e3_e4_dead_end_word_rejected_when_forbidden() {
    let mut g = Game::start(&table_e_dict(), &dead_end_config(false), P0, "새알");
    g.tick(3_000);
    assert_eq!(
        g.submit(P0, "알루미늄"),
        rejected(P0, RejectReason::DeadEndWord, Some("알루미늄"))
    );
    assert_eq!(
        g.timer(),
        TurnTimer {
            player: P0,
            remaining_ms: 27_000,
            limit_ms: 30_000
        }
    );
    assert_eq!(g.submit(P0, "알밤"), accepted(P0, "알밤", &['밤']));
}

fn e5_dict() -> FakeDictionary {
    FakeDictionary::new()
        .with_start_word("재능")
        // `능선`·`선물`: 정방향 OFF에서도 시작 단어 `재능` 뒤에 한방단어가 아닌 이을 단어가 있게 — ADR-0025
        .with_nouns(["능력", "역사", "능선", "선물"])
}

#[test]
fn e5_dueum_candidates_count_as_continuations() {
    let mut g = Game::try_start(&e5_dict(), &dead_end_config(false)).unwrap();
    let p = g.current();
    assert_eq!(g.submit(p, "능력"), accepted(p, "능력", &['력', '역']));
}

#[test]
fn e6_without_forward_dueum_the_same_word_is_a_dead_end() {
    let mut cfg = dead_end_config(false);
    cfg.rules.dueum_forward = false;
    let mut g = Game::try_start(&e5_dict(), &cfg).unwrap();
    let p = g.current();
    assert_eq!(
        g.submit(p, "능력"),
        rejected(p, RejectReason::DeadEndWord, Some("능력"))
    );
}

#[test]
fn e7_already_used_words_still_count_as_continuations() {
    // `고`로 이을 허용 단어는 `고기` 하나뿐이고 이미 시작 단어로 쓰였다.
    let dict = FakeDictionary::new()
        .with_start_word("고기")
        .with_nouns(["기차", "차고"]);
    let mut g = Game::try_start(&dict, &dead_end_config(false)).unwrap();
    let p = g.current();
    assert!(is_accepted(&g.submit(p, "기차")));
    assert_eq!(
        g.submit(p.opponent(), "차고"),
        accepted(p.opponent(), "차고", &['고'])
    );
    // 실제로는 이을 수 없다(고기는 이미 사용).
    assert_eq!(
        g.submit(p, "고기"),
        rejected(p, RejectReason::AlreadyUsed, Some("고기"))
    );
}

#[test]
fn e8_banned_words_and_categories_do_not_count_as_continuations() {
    // `돌`로 이을 단어: 돌멩이(금지어로 만들 단어), 돌가가(안전 프리셋), 돌다다(추가 금지 카테고리로 만들 단어)
    let dict = base_dict()
        .with_nouns(["차돌", "돌멩이"])
        .with_categorized_noun("돌가가", "violence")
        .with_categorized_noun("돌다다", "specialized");

    // 금지어도 추가 카테고리도 없으면 이을 단어가 2개 → 수락
    let mut g = Game::start(&dict, &dead_end_config(false), P0, "기차");
    assert_eq!(g.submit(P0, "차돌"), accepted(P0, "차돌", &['돌']));

    // 금지어만: 돌다다가 남는다 → 수락
    let mut cfg = dead_end_config(false);
    cfg.banned_words = vec!["돌 멩 이".into(), "돌멩이".into()]; // 중복·공백은 정규화된다
    let mut g = Game::start(&dict, &cfg, P0, "기차");
    assert!(is_accepted(&g.submit(P0, "차돌")));

    // 금지어 + 추가 금지 카테고리: 이을 단어가 모두 금지 → 한방단어
    cfg.banned_categories = vec![crate::CategoryId::new("specialized")];
    let mut g = Game::start(&dict, &cfg, P0, "기차");
    assert_eq!(
        g.submit(P0, "차돌"),
        rejected(P0, RejectReason::DeadEndWord, Some("차돌"))
    );

    // 한방단어 허용이면 같은 설정에서 사유가 달라진다: 첫 수로는 `DeadEndOnFirstMove`(ADR-0025),
    cfg.rules.allow_dead_end_words = true;
    let mut g = Game::start(&dict, &cfg, P0, "기차");
    assert_eq!(
        g.submit(P0, "차돌"),
        rejected(P0, RejectReason::DeadEndOnFirstMove, Some("차돌"))
    );
    // 둘째 수부터는 수락된다: 끝글자가 같은 `고차돌`을 P1이 둘째 수로 낸다.
    let dict = dict.with_noun("고차돌");
    let mut g = Game::start(&dict, &cfg, P0, "기차");
    assert!(is_accepted(&g.submit(P0, "차고")));
    assert_eq!(
        g.submit(P1, "고차돌"),
        accepted_dead_end(P1, "고차돌", &['돌'])
    );
}

#[test]
fn dead_end_judgement_is_fixed_at_match_start() {
    // 같은 단어의 판정은 대결 내내 같다: 이을 단어가 대결 중에 쓰여도 한방단어가 되지 않는다.
    let dict = FakeDictionary::new()
        .with_start_word("고기")
        .with_start_word("기고")
        .with_nouns(["기차", "차고"]);
    let mut g = Game::start(&dict, &dead_end_config(false), P0, "기고");
    // 고기(유일한 `고` 단어)를 P0이 쓴다 → 기차 → 차고(끝글자 `고`)는 여전히 수락
    assert!(is_accepted(&g.submit(P0, "고기")));
    assert!(is_accepted(&g.submit(P1, "기차")));
    assert!(is_accepted(&g.submit(P0, "차고")));
}
