//! 경험치·레벨 단위 시험. ADR-0064 §1·§2의 표와 예시 표 R을 옮긴다.

use super::*;

fn result(opponent: Opponent, end: EndKind, won: bool, accepted_words: u32) -> MatchResult {
    MatchResult {
        opponent,
        end,
        won,
        accepted_words,
    }
}

/// 표 R: (번호, 누적, 결과, (받는 경험치, 뒤의 누적, 레벨, 이 레벨에서 쌓은 양, 필요한 양, 레벨업))
type Row = (
    &'static str,
    u32,
    MatchResult,
    (u32, u32, u8, u32, u32, bool),
);

fn table_r() -> Vec<Row> {
    use EndKind::*;
    use Opponent::*;
    vec![
        (
            "R1",
            0,
            result(AiEasy, HitsReached, true, 5),
            (20, 20, 1, 20, 40, false),
        ),
        (
            "R2",
            20,
            result(AiEasy, HitsReached, true, 5),
            (20, 40, 2, 0, 60, true),
        ),
        (
            "R3",
            120,
            result(AiHard, HitsReached, true, 6),
            (47, 167, 3, 67, 80, false),
        ),
        (
            "R4",
            170,
            result(AiEasy, HitsReached, true, 4),
            (18, 188, 4, 8, 100, true),
        ),
        (
            "R5",
            100,
            result(AiNormal, HitsReached, false, 6),
            (12, 112, 3, 12, 80, false),
        ),
        (
            "R6",
            100,
            result(AiHard, HitsReached, false, 0),
            (0, 100, 3, 0, 80, false),
        ),
        (
            "R7",
            100,
            result(AiExpert, HitsReached, true, 14),
            (70, 170, 3, 70, 80, false),
        ),
        (
            "R8",
            100,
            result(AiNormal, Forfeit, true, 8),
            (0, 100, 3, 0, 80, false),
        ),
        (
            "R9",
            100,
            result(Nearby, Disconnected, true, 8),
            (0, 100, 3, 0, 80, false),
        ),
        (
            "R10",
            100,
            result(Nearby, HitsReached, true, 3),
            (26, 126, 3, 26, 80, false),
        ),
        (
            "R11",
            100,
            result(Nearby, HitsReached, false, 3),
            (6, 106, 3, 6, 80, false),
        ),
        (
            "R12",
            100,
            result(AiEasy, NoStartWord, false, 0),
            (0, 100, 3, 0, 80, false),
        ),
        (
            "R13",
            35_760,
            result(AiHard, HitsReached, true, 5),
            (45, 35_805, 99, 0, 0, true),
        ),
        (
            "R14",
            999_990,
            result(AiExpert, HitsReached, true, 10),
            (10, 1_000_000, 99, 0, 0, false),
        ),
    ]
}

#[test]
fn table_r_apply_result() {
    for (label, before, result, expected) in table_r() {
        let applied = apply_result(before, result);
        let p = applied.progress;
        assert_eq!(
            (
                applied.gained,
                p.total_xp,
                p.level,
                p.level_xp,
                p.level_xp_needed,
                applied.leveled_up
            ),
            expected,
            "{label}"
        );
        assert_eq!(p.max_level, p.level == MAX_LEVEL, "{label}");
        // 요청 모양으로 불러도 같다.
        let response = apply_request(&ProgressRequest {
            total_xp: u64::from(before),
            result: Some(result),
        });
        assert_eq!(
            (
                response.gained,
                response.total_xp,
                response.level,
                response.leveled_up
            ),
            (expected.0, expected.1, expected.2, expected.5),
            "{label}"
        );
    }
}

#[test]
fn r15_hand_edited_total_is_clamped_not_an_error() {
    let response = apply_request(&ProgressRequest {
        total_xp: 5_000_000,
        result: None,
    });
    assert_eq!(
        response,
        ProgressResponse {
            ok: true,
            gained: 0,
            leveled_up: false,
            total_xp: 1_000_000,
            level: 99,
            level_xp: 0,
            level_xp_needed: 0,
            max_level: true,
        }
    );
    let huge = apply_request(&ProgressRequest {
        total_xp: u64::MAX,
        result: Some(result(Opponent::AiExpert, EndKind::HitsReached, true, 10)),
    });
    assert_eq!((huge.total_xp, huge.gained), (MAX_TOTAL_XP, 0));
}

#[test]
fn adr_json_examples_have_the_same_values() {
    // {"total_xp":120,"result":{"opponent":"ai_hard","end":"hits_reached","won":true,"accepted_words":6}}
    let request = ProgressRequest {
        total_xp: 120,
        result: Some(result(Opponent::AiHard, EndKind::HitsReached, true, 6)),
    };
    // {"ok":true,"gained":47,"leveled_up":false,"total_xp":167,"level":3,"level_xp":67,"level_xp_needed":80,"max_level":false}
    let expected = ProgressResponse {
        ok: true,
        gained: 47,
        leveled_up: false,
        total_xp: 167,
        level: 3,
        level_xp: 67,
        level_xp_needed: 80,
        max_level: false,
    };
    assert_eq!(apply_request(&request), expected);
    // {"total_xp":167,"result":null} → {"ok":true,"gained":0, …같은 레벨}
    let again = apply_request(&ProgressRequest {
        total_xp: 167,
        result: None,
    });
    assert_eq!(
        again,
        ProgressResponse {
            gained: 0,
            ..expected
        }
    );
}

#[test]
fn level_boundaries() {
    for (total, level) in [
        (0, 1),
        (39, 1),
        (40, 2),
        (99, 2),
        (100, 3),
        (179, 3),
        (180, 4),
        (280, 5),
        (1_080, 10),
        (3_779, 18),
        (3_780, 19),
        (4_180, 20),
        (35_779, 98),
        (35_780, 99),
        (35_781, 99),
        (MAX_TOTAL_XP, 99),
        (u32::MAX, 99),
    ] {
        assert_eq!(progress_of(total).level, level, "{total}");
    }
}

#[test]
fn level_table_matches_the_adr() {
    // (레벨, 그 레벨에 닿는 누적, 다음 레벨까지)
    for (level, reached_at, need) in [
        (1u8, 0u32, 40u32),
        (2, 40, 60),
        (3, 100, 80),
        (4, 180, 100),
        (5, 280, 120),
        (10, 1_080, 220),
        (19, 3_780, 400),
        (20, 4_180, 400),
    ] {
        assert_eq!(xp_to_reach(level), reached_at, "레벨 {level}");
        assert_eq!(xp_for_next_level(level), need, "레벨 {level}");
        let p = progress_of(reached_at);
        assert_eq!((p.level, p.level_xp, p.level_xp_needed), (level, 0, need));
    }
    assert_eq!(xp_to_reach(MAX_LEVEL), 35_780);
    assert_eq!(xp_for_next_level(MAX_LEVEL), 0);
    // 곡선의 합이 표와 같다: need(1) + … + need(98) = 35,780
    let sum: u32 = (1..MAX_LEVEL).map(xp_for_next_level).sum();
    assert_eq!(sum, 35_780);
    assert_eq!(xp_to_reach(0), 0);
    assert_eq!(xp_to_reach(200), xp_to_reach(MAX_LEVEL));
    assert_eq!(xp_for_next_level(0), 0);
}

#[test]
fn need_grows_by_20_and_stops_at_400() {
    assert_eq!(xp_for_next_level(18), 380);
    assert_eq!(xp_for_next_level(19), 400);
    assert_eq!(xp_for_next_level(98), 400);
    for level in 1..18 {
        assert_eq!(
            xp_for_next_level(level + 1) - xp_for_next_level(level),
            20,
            "{level}"
        );
    }
}

#[test]
fn win_points_by_opponent() {
    assert_eq!(win_xp(Opponent::AiEasy), 10);
    assert_eq!(win_xp(Opponent::AiNormal), 20);
    assert_eq!(win_xp(Opponent::AiHard), 35);
    assert_eq!(win_xp(Opponent::AiExpert), 50);
    assert_eq!(win_xp(Opponent::Nearby), 20);
}

#[test]
fn word_points_are_two_each_up_to_ten_words() {
    let gained = |words| xp_of(result(Opponent::AiEasy, EndKind::HitsReached, false, words));
    assert_eq!(gained(0), 0);
    assert_eq!(gained(1), 2);
    assert_eq!(gained(10), 20);
    assert_eq!(gained(11), 20);
    assert_eq!(gained(u32::MAX), 20);
}

#[test]
fn only_hits_reached_gives_xp_whatever_won_says() {
    for end in [
        EndKind::Forfeit,
        EndKind::NoStartWord,
        EndKind::Disconnected,
    ] {
        for won in [true, false] {
            for opponent in Opponent::ALL {
                assert_eq!(xp_of(result(opponent, end, won, 10)), 0, "{end:?}");
            }
        }
    }
}

/// 임의 입력 속성 시험(결정론적 목록): 잃는 경험치가 없고 레벨이 내려가지 않는다.
#[test]
fn losing_never_takes_xp_away_and_levels_never_go_down() {
    let totals = [
        0u32,
        1,
        39,
        40,
        99,
        100,
        3_779,
        35_779,
        35_780,
        999_950,
        999_999,
        1_000_000,
        4_000_000,
        u32::MAX,
    ];
    for total in totals {
        for opponent in Opponent::ALL {
            for end in EndKind::ALL {
                for won in [true, false] {
                    for words in [0, 1, 5, 10, 50] {
                        let before = progress_of(total);
                        let applied = apply_result(total, result(opponent, end, won, words));
                        let after = applied.progress;
                        assert!(after.total_xp >= before.total_xp);
                        assert!(after.level >= before.level);
                        assert_eq!(after.total_xp - before.total_xp, applied.gained);
                        assert_eq!(applied.leveled_up, after.level > before.level);
                        assert!(after.total_xp <= MAX_TOTAL_XP);
                        assert!(applied.gained <= 70);
                    }
                }
            }
        }
    }
}

#[test]
fn progress_bar_values_are_consistent() {
    for total in (0..40_000).step_by(37) {
        let p = progress_of(total);
        assert!((1..=MAX_LEVEL).contains(&p.level));
        if p.max_level {
            assert_eq!((p.level_xp, p.level_xp_needed), (0, 0));
        } else {
            assert!(p.level_xp < p.level_xp_needed, "{total}: {p:?}");
            assert_eq!(xp_to_reach(p.level) + p.level_xp, total);
        }
    }
}

#[test]
fn wire_names_match_the_adr_json() {
    let opponents = [
        (Opponent::AiEasy, "ai_easy"),
        (Opponent::AiNormal, "ai_normal"),
        (Opponent::AiHard, "ai_hard"),
        (Opponent::AiExpert, "ai_expert"),
        (Opponent::Nearby, "nearby"),
    ];
    assert_eq!(opponents.len(), Opponent::ALL.len());
    for (opponent, name) in opponents {
        assert_eq!(opponent.wire_name(), name);
        assert_eq!(Opponent::from_wire_name(name), Some(opponent));
    }
    let ends = [
        (EndKind::HitsReached, "hits_reached"),
        (EndKind::Forfeit, "forfeit"),
        (EndKind::NoStartWord, "no_start_word"),
        (EndKind::Disconnected, "disconnected"),
    ];
    assert_eq!(ends.len(), EndKind::ALL.len());
    for (end, name) in ends {
        assert_eq!(end.wire_name(), name);
        assert_eq!(EndKind::from_wire_name(name), Some(end));
    }
    for unknown in ["ai_master", "AI_EASY", "", "easy", "hard"] {
        assert_eq!(Opponent::from_wire_name(unknown), None, "{unknown}");
    }
    for unknown in ["hits", "Forfeit", "timeout", ""] {
        assert_eq!(EndKind::from_wire_name(unknown), None, "{unknown}");
    }
}
