//! 예시 표 F(공격 성공·'모르겠어요'·선공·승리·기권), G(라운드 리셋 후 재사용 금지).

use super::*;
use crate::{IgnoreReason, MatchEndReason};

/// 시작 단어 후보가 넉넉한 사전: `~차`로 끝나는 초급 단어 6개 + `차`로 시작하는 채움 명사 150개.
fn long_dict() -> FakeDictionary {
    let mut dict = base_dict().with_filler_nouns('차', 150);
    for word in ["녹차", "마차", "세차", "풍차", "홍차"] {
        dict = dict.with_start_word(word);
    }
    dict
}

fn long_game(first: PlayerId) -> Game {
    Game::find(&long_dict(), &config(), |g| g.first_player() == first)
}

/// `hits`가 될 때까지 타격을 쌓는다.
fn game_with_hits(hits: [u8; 2]) -> Game {
    let mut g = long_game(P0);
    for _ in 0..hits[0] {
        g.hit(P1);
    }
    for _ in 0..hits[1] {
        g.hit(P0);
    }
    g
}

/// 지금 턴이 `player`가 되게 한다.
fn make_turn_of(g: &mut Game, player: PlayerId) {
    if g.current() != player {
        g.play_any();
    }
    assert_eq!(g.current(), player);
}

fn ended(winner: Option<PlayerId>, reason: MatchEndReason, hits: [u8; 2]) -> Event {
    Event::MatchEnded {
        winner,
        reason,
        hits,
    }
}

fn ignored(player: PlayerId, reason: IgnoreReason) -> Vec<Event> {
    vec![Event::CommandIgnored { player, reason }]
}

// ───────────── F-가 ─────────────

#[test]
fn f1_f2_rejections_are_not_failures_then_timeout_hits() {
    let mut g = long_game(P0);
    g.play_any(); // P0이 냄 → P1의 턴
    for word in ["차삐삐", "1", "사과"] {
        let events = g.submit(P1, word);
        assert!(matches!(events.as_slice(), [Event::WordRejected { .. }]));
        assert_eq!(g.current(), P1);
    }
    let events = g.tick(30_000);
    let (first, _, round) =
        expect_hit_then_reset(&events, &attack(P0, P1, [1, 0], HitCause::Timeout));
    assert_eq!((first, round), (P1, 2));
}

#[test]
fn f3_third_hit_ends_the_match_without_round_reset() {
    let mut g = game_with_hits([2, 0]);
    make_turn_of(&mut g, P1);
    assert_eq!(
        g.tick(30_000),
        vec![
            attack(P0, P1, [3, 0], HitCause::Timeout),
            ended(Some(P0), MatchEndReason::HitsReached, [3, 0]),
        ]
    );
    assert_eq!(g.state.turn_timer(), None);
}

#[test]
fn f4_two_two_then_p0_times_out() {
    let mut g = game_with_hits([2, 2]);
    make_turn_of(&mut g, P0);
    assert_eq!(
        g.tick(30_000),
        vec![
            attack(P1, P0, [2, 3], HitCause::Timeout),
            ended(Some(P1), MatchEndReason::HitsReached, [2, 3]),
        ]
    );
}

// ───────────── F-나 ─────────────

#[test]
fn f5_give_up_is_an_immediate_turn_failure() {
    let mut g = long_game(P0);
    g.play_any();
    assert_eq!(g.tick(5_000), vec![]);
    let events = g.give_up(P1);
    let (first, _, _) = expect_hit_then_reset(&events, &attack(P0, P1, [1, 0], HitCause::GaveUp));
    assert_eq!(first, P1);
    assert_eq!(g.timer().remaining_ms, 30_000, "남은 25초는 버린다");
}

#[test]
fn f6_give_up_after_rejections() {
    let mut g = long_game(P0);
    g.play_any();
    for word in ["차삐삐", "ㅊ"] {
        assert!(matches!(
            g.submit(P1, word).as_slice(),
            [Event::WordRejected { .. }]
        ));
    }
    let events = g.give_up(P1);
    expect_hit_then_reset(&events, &attack(P0, P1, [1, 0], HitCause::GaveUp));
}

#[test]
fn f7_give_up_against_a_dead_end_word() {
    // 한방단어는 라운드의 둘째 수부터 낼 수 있다(ADR-0025): 시작 단어 `참새` → P1 `새알` → P0 `알루미늄`
    let dict = FakeDictionary::new()
        .with_start_word("참새")
        .with_start_word("기차")
        .with_nouns(["새알", "알루미늄", "알밤", "밤송이", "차표", "표지"]);
    let mut g = Game::start(&dict, &config(), P1, "참새");
    assert!(is_accepted(&g.submit(P1, "새알")));
    assert!(is_accepted(&g.submit(P0, "알루미늄")));
    let events = g.give_up(P1);
    expect_hit_then_reset(&events, &attack(P0, P1, [1, 0], HitCause::GaveUp));
}

#[test]
fn f8_give_up_on_match_point() {
    let mut g = game_with_hits([2, 0]);
    make_turn_of(&mut g, P1);
    assert_eq!(
        g.give_up(P1),
        vec![
            attack(P0, P1, [3, 0], HitCause::GaveUp),
            ended(Some(P0), MatchEndReason::HitsReached, [3, 0]),
        ]
    );
}

#[test]
fn f9_give_up_by_the_other_player_is_ignored() {
    let mut g = long_game(P0);
    g.play_any();
    g.tick(4_000);
    let before = g.state.clone();
    assert_eq!(g.give_up(P0), ignored(P0, IgnoreReason::NotYourTurn));
    assert_eq!(g.state, before);
    assert_eq!(
        g.timer(),
        TurnTimer {
            player: P1,
            remaining_ms: 26_000,
            limit_ms: 30_000
        }
    );
}

#[test]
fn f10_f11_failing_on_the_start_word_is_also_a_hit() {
    // 새 라운드의 선공 P1이 시작 단어를 잇지 못한다.
    for give_up in [true, false] {
        let mut g = game_with_hits([1, 0]);
        assert_eq!(g.current(), P1, "리셋 후 선공은 타격을 입은 쪽");
        let (events, cause) = if give_up {
            (g.give_up(P1), HitCause::GaveUp)
        } else {
            (g.tick(30_000), HitCause::Timeout)
        };
        expect_hit_then_reset(&events, &attack(P0, P1, [2, 0], cause));
    }
}

// ───────────── F-다 ─────────────

fn f12_dict() -> FakeDictionary {
    base_dict().with_start_word("녹차").with_start_word("마차")
}

/// F12: 이 seed에서는 선공 P0·시작 단어 기차, 2라운드 시작 단어 녹차.
fn f12_game() -> Game {
    Game::find(&f12_dict(), &config(), |g| {
        if g.first_player() != P0 || g.start_word() != "기차" {
            return false;
        }
        g.submit(P0, "차표");
        matches!(
            g.tick(30_000).as_slice(),
            [_, Event::RoundReset { start_word, .. }] if start_word == "녹차"
        )
    })
}

#[test]
fn f12_to_f16_first_player_after_reset_is_the_one_who_was_hit() {
    let mut g = f12_game();
    // F12
    assert_eq!(
        g.started,
        Event::MatchStarted {
            first_player: P0,
            start_word: "기차".into(),
            next_chars: vec!['차'],
            hits_to_win: 3
        }
    );
    // F13
    assert_eq!(g.submit(P0, "차표"), accepted(P0, "차표", &['표']));
    assert_eq!(
        g.tick(30_000),
        vec![
            attack(P0, P1, [1, 0], HitCause::Timeout),
            Event::RoundReset {
                round: 2,
                first_player: P1,
                start_word: "녹차".into(),
                next_chars: vec!['차'],
            },
        ]
    );
    // F14 — 단어 판정 없음, WordRejected 아님, 상태 변화 없음
    let before = g.state.clone();
    assert_eq!(g.submit(P0, "차고"), ignored(P0, IgnoreReason::NotYourTurn));
    assert_eq!(g.state, before);
    // F15
    assert_eq!(g.submit(P1, "차고"), accepted(P1, "차고", &['고']));
    // F16
    assert_eq!(
        g.give_up(P0),
        vec![
            attack(P1, P0, [1, 1], HitCause::GaveUp),
            Event::RoundReset {
                round: 3,
                first_player: P0,
                start_word: "마차".into(),
                next_chars: vec!['차'],
            },
        ]
    );
}

#[test]
fn f17_same_config_and_seed_start_the_same_way() {
    let g = f12_game();
    let again = Game::try_start(&g.dict, &g.config).unwrap();
    assert_eq!(again.started, g.started);
    assert_eq!(again.state, g.state);
}

#[test]
fn f18_same_player_hit_twice_in_a_row_keeps_going_first() {
    let mut g = game_with_hits([1, 0]);
    assert_eq!(g.current(), P1);
    let events = g.tick(30_000);
    let (first, _, round) =
        expect_hit_then_reset(&events, &attack(P0, P1, [2, 0], HitCause::Timeout));
    assert_eq!((first, round), (P1, 3));
}

// ───────────── F-라 ─────────────

#[test]
fn f19_forfeit_ends_the_match_without_a_hit() {
    for turn in [P0, P1] {
        let mut g = game_with_hits([1, 2]);
        make_turn_of(&mut g, turn);
        assert_eq!(
            g.forfeit(P1),
            vec![ended(Some(P0), MatchEndReason::Forfeit, [1, 2])]
        );
        assert_eq!(g.state.turn_timer(), None);
    }
    // P0이 기권하면 P1이 이긴다.
    let mut g = long_game(P0);
    assert_eq!(
        g.forfeit(P0),
        vec![ended(Some(P1), MatchEndReason::Forfeit, [0, 0])]
    );
}

#[test]
fn f20_f21_commands_after_the_match_are_ignored() {
    let mut g = long_game(P0);
    g.forfeit(P1);
    let before = g.state.clone();
    assert_eq!(
        g.submit(P0, "차표"),
        ignored(P0, IgnoreReason::NoMatchInProgress)
    );
    assert_eq!(g.give_up(P1), ignored(P1, IgnoreReason::NoMatchInProgress));
    assert_eq!(g.forfeit(P0), ignored(P0, IgnoreReason::NoMatchInProgress));
    assert_eq!(g.tick(5_000), vec![]);
    assert_eq!(g.state, before);
    assert_eq!(g.state.turn_timer(), None);
}

#[test]
fn commands_before_any_match_are_ignored() {
    let dict = base_dict();
    let mut state = GameState::new();
    assert_eq!(state.turn_timer(), None);
    assert_eq!(state.battle_mode(), None);
    let cases = [
        Command::SubmitWord {
            player: P1,
            word: "차표".into(),
        },
        Command::GiveUpTurn { player: P1 },
        Command::Forfeit { player: P1 },
    ];
    for command in cases {
        assert_eq!(
            state.apply(&dict, command).unwrap(),
            ignored(P1, IgnoreReason::NoMatchInProgress)
        );
    }
    assert_eq!(
        state
            .apply(&dict, Command::Tick { elapsed_ms: 100 })
            .unwrap(),
        vec![]
    );
    assert_eq!(state, GameState::new());
}

#[test]
fn f22_start_match_replaces_the_previous_match() {
    // 끝난 뒤
    let mut g = game_with_hits([1, 1]);
    g.forfeit(P0);
    let cfg = g.config.clone();
    let events = g.apply(Command::StartMatch { config: cfg });
    assert_eq!(
        events,
        vec![g.started.clone()],
        "MatchStarted 하나, 같은 seed면 같은 시작"
    );
    assert_eq!(g.timer().remaining_ms, 30_000);

    // 대결 중: 이전 대결의 MatchEnded는 나오지 않고, 사용 단어·성공 횟수가 초기화된다.
    let mut g = Game::start(&base_dict().with_start_word("녹차"), &config(), P0, "기차");
    assert!(is_accepted(&g.submit(P0, "차표")));
    g.hit(P1);
    let cfg = g.config.clone();
    let events = g.apply(Command::StartMatch { config: cfg });
    assert_eq!(events, vec![g.started.clone()]);
    assert_eq!(
        g.submit(P0, "차표"),
        accepted(P0, "차표", &['표']),
        "사용 단어 목록이 비워졌다"
    );
    assert_eq!(
        g.tick(30_000)[0],
        attack(P0, P1, [1, 0], HitCause::Timeout),
        "성공 횟수가 초기화됐다"
    );
}

// ───────────── 표 G ─────────────

#[test]
fn g1_to_g9_used_words_survive_round_reset() {
    let dict = base_dict().with_start_word("녹차");
    // G1
    let mut g = Game::start(&dict, &config(), P0, "기차");
    // G2, G3
    assert_eq!(g.submit(P0, "차표"), accepted(P0, "차표", &['표']));
    assert_eq!(g.submit(P1, "표지"), accepted(P1, "표지", &['지']));
    // G4
    assert_eq!(
        g.tick(30_000),
        vec![
            attack(P1, P0, [0, 1], HitCause::Timeout),
            Event::RoundReset {
                round: 2,
                first_player: P0,
                start_word: "녹차".into(),
                next_chars: vec!['차'],
            },
        ]
    );
    // G5
    assert_eq!(
        g.submit(P0, "차표"),
        rejected(P0, RejectReason::AlreadyUsed, Some("차표"))
    );
    // G6, G7
    assert_eq!(g.submit(P0, "차고"), accepted(P0, "차고", &['고']));
    assert_eq!(g.submit(P1, "고기"), accepted(P1, "고기", &['기']));
    // G8 — 시작 단어도 사용 단어
    assert_eq!(
        g.submit(P0, "기차"),
        rejected(P0, RejectReason::AlreadyUsed, Some("기차"))
    );
    // G9
    assert_eq!(g.submit(P0, "기린"), accepted(P0, "기린", &['린', '인']));
}

#[test]
fn current_round_start_word_is_also_used() {
    // 시작 단어 `기기`는 자기 끝글자로 시작하지만, 사용 단어이므로 다시 낼 수 없다.
    let dict = FakeDictionary::new()
        .with_start_word("기기")
        .with_noun("기차");
    let mut g = Game::try_start(&dict, &config()).unwrap();
    let p = g.current();
    assert_eq!(
        g.submit(p, "기기"),
        rejected(p, RejectReason::AlreadyUsed, Some("기기"))
    );
}
