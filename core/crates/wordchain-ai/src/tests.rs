//! AI 선수와 운전기의 단위 테스트. `docs/game-rules.md` 표 L(AI 상대)과
//! `docs/ffi-contract.md` §14.2~§14.4를 옮긴다.

use wordchain_core::test_support::{
    dialect_noun, general_noun, person_name, start_word_noun, FakeDictionary,
};
use wordchain_core::{
    Command, Difficulty, EngineError, Event, GameState, HitCause, IgnoreReason, MatchConfig,
    MatchEndReason, PlayerId, WordInfo, TURN_TIME_MS,
};

use crate::simulate::{app_config, run_match, run_series, seats_for, Invalid};
use crate::{
    AiLevel, AiParamTable, AiParams, AiSeat, DriverCommand, DriverError, DriverMatchConfig,
    DriverStats, MatchDriver, PickPolicy, MAX_THINK_MS,
};

const P0: PlayerId = PlayerId::P0;
const P1: PlayerId = PlayerId::P1;

/// AI만 낼 수 있게 표시한 단어: 고급 등급어. 시작 단어 후보(중급 이하)에는 들지 않는다.
fn ai_noun() -> WordInfo {
    let mut info = start_word_noun();
    info.difficulty = Some(Difficulty::Advanced);
    info
}

/// 표 L의 픽스처 사전.
///
/// - 시작 단어 후보(초급): `기차`, `나무`
/// - 사람만 낼 수 있는 말(등급 없음): `차표`·`차도`·`차고`·`차감`·`차장`, `지도` → `도구` → `구두` → `두부`
///   → `부자` → `자두` → `두부`…, `무지`, `기린`(한방), `수박`(한방)
/// - AI가 낼 수 있는 말(고급 등급어): `표지`(→ `지도`), `감초`(한방), `감수`(이을 단어가 한방 `수박`뿐),
///   `감기`(이을 단어가 쓴 단어 `기차`와 한방 `기린`뿐), `장미`(미 6개)·`장소`(소 5개)·`장차`(차 5개)·`장구`(구 1개)
/// - `고도`: 방언으로만 실린 등급어 — 사람은 낼 수 있고 AI는 내지 않는다
fn fixture() -> FakeDictionary {
    let mut graded_dialect = dialect_noun();
    graded_dialect.sources.krdict = true;
    graded_dialect.difficulty = Some(Difficulty::Beginner);
    let dict = FakeDictionary::new()
        .with_start_word("기차")
        .with_start_word("나무")
        .with_nouns(["차표", "차도", "차고", "차감", "차장"])
        .with_nouns(["지도", "도구", "구두", "두부", "부자", "자두", "무지"])
        .with_nouns(["기린", "수박"])
        .with_word("고도", graded_dialect)
        .with_filler_nouns('미', 6)
        .with_filler_nouns('소', 5);
    [
        "표지", "감초", "감수", "감기", "장미", "장소", "장차", "장구",
    ]
    .into_iter()
    .fold(dict, |dict, word| dict.with_word(word, ai_noun()))
}

/// 시험용 조절값: 고급까지, 무작위 1개, 하한 1, 생각하는 시간 3초 고정.
fn fixed(give_up_permille: u16) -> AiParams {
    AiParams {
        vocab_max: Difficulty::Advanced,
        pick: PickPolicy::Random,
        sample: 1,
        min_opponent_moves: 1,
        give_up_permille,
        think_ms_min: 3_000,
        think_ms_max: 3_000,
        dead_end_permille: 0,
    }
}

fn table_of(params: AiParams) -> AiParamTable {
    AiParamTable {
        easy: params,
        normal: params,
        hard: params,
        expert: params,
    }
}

fn normal_at(player: PlayerId) -> AiSeat {
    AiSeat {
        player,
        level: AiLevel::Normal,
    }
}

/// 사전 + 운전기.
struct Table {
    dict: FakeDictionary,
    driver: MatchDriver,
    started: Event,
}

impl Table {
    /// 선공과 시작 단어가 원하는 값이 되는 seed를 찾아 시작한다.
    fn start_with(
        dict: &FakeDictionary,
        params: AiParams,
        base: &MatchConfig,
        seats: &[AiSeat],
        first: PlayerId,
        word: &str,
    ) -> Table {
        for seed in 0..2_000 {
            let mut base = base.clone();
            base.seed = seed;
            let mut driver = MatchDriver::with_params(table_of(params));
            let config = DriverMatchConfig::new(base, seats);
            let mut events = driver
                .apply(dict, DriverCommand::StartMatch { config })
                .expect("StartMatch 실패");
            assert_eq!(events.len(), 1);
            let started = events.remove(0);
            let wanted = matches!(
                &started,
                Event::MatchStarted { first_player, start_word, .. }
                    if *first_player == first && start_word == word
            );
            if wanted {
                return Table {
                    dict: dict.clone(),
                    driver,
                    started,
                };
            }
        }
        panic!("조건에 맞는 seed를 찾지 못했다");
    }

    /// 표 L의 공통 조건: 앱 설정(한방단어 허용 — ADR-0057), P1이 AI(보통), 선공 P0, 시작 단어 `기차`.
    fn start(params: AiParams) -> Table {
        Table::start_with(
            &fixture(),
            params,
            &app_config(0),
            &[normal_at(P1)],
            P0,
            "기차",
        )
    }

    fn apply(&mut self, command: DriverCommand) -> Vec<Event> {
        self.driver.apply(&self.dict, command).expect("apply 실패")
    }

    fn submit(&mut self, player: PlayerId, word: &str) -> Vec<Event> {
        self.apply(DriverCommand::SubmitWord {
            player,
            word: word.into(),
        })
    }

    fn tick(&mut self, elapsed_ms: u32) -> Vec<Event> {
        self.apply(DriverCommand::Tick { elapsed_ms })
    }

    fn timer(&self) -> (PlayerId, u32) {
        let timer = self.driver.game().turn_timer().expect("대결 중이 아니다");
        (timer.player, timer.remaining_ms)
    }

    /// 사람(P0)이 `word`를 내고, AI가 생각하는 시간(3초)에 내놓는 이벤트를 돌려준다.
    fn ai_reply_to(&mut self, word: &str) -> Vec<Event> {
        assert!(
            matches!(
                self.submit(P0, word).as_slice(),
                [Event::WordAccepted { .. }]
            ),
            "사람의 단어 {word}가 수락되지 않았다"
        );
        self.tick(3_000)
    }
}

fn accepted(player: PlayerId, word: &str, next: char) -> Event {
    Event::WordAccepted {
        player,
        word: word.into(),
        next_chars: vec![next],
        next_player: player.opponent(),
        dead_end: false,
    }
}

/// 한방단어의 수락(`dead_end: true` — ADR-0063).
fn accepted_dead_end(player: PlayerId, word: &str, next: char) -> Event {
    Event::WordAccepted {
        player,
        word: word.into(),
        next_chars: vec![next],
        next_player: player.opponent(),
        dead_end: true,
    }
}

fn accepted_word(events: &[Event]) -> Option<&str> {
    match events {
        [Event::WordAccepted { word, .. }] => Some(word),
        _ => None,
    }
}

/// AI(P1)가 포기했을 때의 이벤트인가: `AttackHit(P0 → P1, gave_up)` + `RoundReset(선공 P1)`.
fn is_ai_give_up(events: &[Event], hits: [u8; 2]) -> bool {
    matches!(
        events,
        [
            Event::AttackHit { attacker, defender, hits: h, cause: HitCause::GaveUp },
            Event::RoundReset { first_player, .. },
        ] if *attacker == P0 && *defender == P1 && *h == hits && *first_player == P1
    )
}

// ───────────────────────── 표 L ─────────────────────────

#[test]
fn l1_match_started_looks_the_same_as_without_ai() {
    let t = Table::start(fixed(0));
    assert_eq!(
        t.started,
        Event::MatchStarted {
            first_player: P0,
            start_word: "기차".into(),
            next_chars: vec!['차'],
            hits_to_win: 3,
        }
    );
    assert!(t.driver.is_ai(P1) && !t.driver.is_ai(P0));
    assert_eq!(t.driver.seat_of(P1), Some(normal_at(P1)));
}

#[test]
fn l2_l3_l4_ai_moves_on_the_tick_that_reaches_think_time() {
    let mut t = Table::start(fixed(0));
    // L2: 사람의 단어. AI의 계획은 이벤트 없이 세워진다.
    assert_eq!(t.submit(P0, "차표"), vec![accepted(P0, "차표", '표')]);
    assert_eq!(t.timer(), (P1, TURN_TIME_MS));
    // L3: 2.9초 — 아직 생각하는 중.
    assert_eq!(t.tick(2_900), vec![]);
    assert_eq!(t.timer(), (P1, TURN_TIME_MS - 2_900));
    // L4: 0.25초 더 — 누적 3초에 낸 것으로 처리하고 남은 150ms는 버린다.
    assert_eq!(t.tick(250), vec![accepted(P1, "표지", '지')]);
    assert_eq!(t.timer(), (P0, TURN_TIME_MS));
    assert_eq!(
        t.driver.stats(),
        DriverStats {
            ai_moves: 1,
            ..DriverStats::default()
        }
    );
}

#[test]
fn l4_exactly_reaching_think_time_moves() {
    let mut t = Table::start(fixed(0));
    t.submit(P0, "차표");
    assert_eq!(t.tick(2_999), vec![]);
    assert_eq!(t.tick(1), vec![accepted(P1, "표지", '지')]);
}

#[test]
fn l5_ai_does_not_think_without_ticks() {
    let mut t = Table::start(fixed(0));
    t.submit(P0, "차표");
    // `tick`이 오지 않으면 아무 일도 없다. 0ms `tick`도 시간을 흘리지 않는다.
    for _ in 0..5 {
        assert_eq!(t.tick(0), vec![]);
    }
    assert_eq!(t.timer(), (P1, TURN_TIME_MS));
}

#[test]
fn l6_l14_outside_commands_for_the_ai_seat_are_ignored() {
    let mut t = Table::start(fixed(0));
    let ignored = vec![Event::CommandIgnored {
        player: P1,
        reason: IgnoreReason::AiControlled,
    }];
    // AI의 차례가 아닐 때도 `ai_controlled`다(`not_your_turn`보다 먼저).
    assert_eq!(t.submit(P1, "차표"), ignored);

    t.submit(P0, "차표");
    t.tick(1_000);
    let before: GameState = t.driver.game().clone();
    assert_eq!(t.submit(P1, "표지"), ignored); // L6
    assert_eq!(t.apply(DriverCommand::GiveUpTurn { player: P1 }), ignored);
    assert_eq!(t.apply(DriverCommand::Forfeit { player: P1 }), ignored); // L14
    assert_eq!(t.driver.game(), &before, "상태가 바뀌지 않는다");
    // 무시된 뒤에도 AI는 계획대로 둔다.
    assert_eq!(t.tick(2_000), vec![accepted(P1, "표지", '지')]);
}

#[test]
fn l7_human_submitting_on_the_ai_turn_is_not_your_turn() {
    let mut t = Table::start(fixed(0));
    t.submit(P0, "차표");
    assert_eq!(
        t.submit(P0, "표지"),
        vec![Event::CommandIgnored {
            player: P0,
            reason: IgnoreReason::NotYourTurn,
        }]
    );
}

#[test]
fn l8_one_long_tick_gives_exactly_one_ai_move_and_drops_the_rest() {
    let mut t = Table::start(fixed(0));
    t.submit(P0, "차표");
    assert_eq!(t.tick(30_000), vec![accepted(P1, "표지", '지')]);
    // 나머지 27초는 버려졌다: 사람의 턴에 시간 초과가 생기지 않는다.
    assert_eq!(t.timer(), (P0, TURN_TIME_MS));
}

#[test]
fn l9_ai_gives_up_by_chance_and_moves_first_next_round() {
    let mut t = Table::start(fixed(1_000));
    t.submit(P0, "차표");
    assert_eq!(t.tick(2_999), vec![]);
    let events = t.tick(1);
    assert!(is_ai_give_up(&events, [1, 0]), "{events:?}");
    assert!(matches!(
        &events[1],
        Event::RoundReset { round: 2, start_word, .. } if start_word == "나무"
    ));
    assert_eq!(t.timer(), (P1, TURN_TIME_MS));
    assert_eq!(t.driver.stats().ai_give_ups_by_chance, 1);
    assert_eq!(t.driver.stats_for(P1).ai_give_ups_by_chance, 1);
    assert_eq!(t.driver.stats_for(P0), DriverStats::default());
}

#[test]
fn l10_no_graded_word_means_give_up() {
    let mut t = Table::start(fixed(0));
    let events = t.ai_reply_to("차도"); // `도`로 시작하는 등급어가 없다
    assert!(is_ai_give_up(&events, [1, 0]), "{events:?}");
    assert_eq!(
        t.driver.stats(),
        DriverStats {
            ai_give_ups_no_candidate: 1,
            ..DriverStats::default()
        }
    );
}

#[test]
fn l11_dialect_only_word_is_playable_by_humans_but_not_by_ai() {
    let mut t = Table::start(fixed(0));
    let events = t.ai_reply_to("차고"); // `고도`(방언)뿐
    assert!(is_ai_give_up(&events, [1, 0]), "{events:?}");
    // 사람은 같은 단어를 낼 수 있다(방언 ON).
    let mut human = Table::start_with(&fixture(), fixed(0), &app_config(0), &[], P0, "기차");
    human.submit(P0, "차고");
    assert_eq!(human.submit(P1, "고도"), vec![accepted(P1, "고도", '도')]);
}

#[test]
fn l12_dead_end_words_and_words_that_leave_only_dead_ends_are_not_played() {
    let mut t = Table::start(fixed(0));
    // `감초`(한방), `감수`(이을 단어가 한방뿐), `감기`(이을 단어가 쓴 단어와 한방뿐)
    let events = t.ai_reply_to("차감");
    assert!(is_ai_give_up(&events, [1, 0]), "{events:?}");
    assert_eq!(t.driver.stats().ai_give_ups_no_candidate, 1);
}

/// 조건 7의 "남는다"는 이미 쓴 단어를 뺀 기준이다: `기차`를 쓰지 않은 대결이면 `감기`를 낸다.
#[test]
fn l12_unused_non_dead_end_reply_makes_the_word_playable() {
    let dict = fixture().with_noun("기구"); // `기구` → `구두`: 쓰이지 않은, 한방이 아닌 이을 단어
    let mut t = Table::start_with(
        &dict,
        fixed(0),
        &app_config(0),
        &[normal_at(P1)],
        P0,
        "기차",
    );
    assert_eq!(t.ai_reply_to("차감"), vec![accepted(P1, "감기", '기')]);
}

#[test]
fn l13_human_can_forfeit_during_the_ai_turn() {
    let mut t = Table::start(fixed(0));
    t.submit(P0, "차표");
    assert_eq!(
        t.apply(DriverCommand::Forfeit { player: P0 }),
        vec![Event::MatchEnded {
            winner: Some(P1),
            reason: MatchEndReason::Forfeit,
            hits: [0, 0],
        }]
    );
    // 끝난 뒤: `tick`은 아무 일도 없고, AI 자리로 온 명령은 `no_match_in_progress`가 먼저다.
    assert_eq!(t.tick(5_000), vec![]);
    assert_eq!(
        t.submit(P1, "표지"),
        vec![Event::CommandIgnored {
            player: P1,
            reason: IgnoreReason::NoMatchInProgress,
        }]
    );
}

#[test]
fn l15_same_seed_and_commands_give_the_same_events() {
    let params = AiParams {
        think_ms_min: 1_000,
        think_ms_max: 9_000,
        give_up_permille: 300,
        sample: 3,
        ..fixed(0)
    };
    let run = || {
        let mut t = Table::start_with(
            &fixture(),
            params,
            &app_config(0),
            &[normal_at(P0), normal_at(P1)],
            P0,
            "기차",
        );
        let mut log = vec![vec![t.started.clone()]];
        for _ in 0..400 {
            log.push(t.tick(250));
        }
        log
    };
    let first = run();
    assert_eq!(first, run());
    assert!(first.iter().flatten().count() > 3, "AI가 실제로 두었다");
}

#[test]
fn l16_ai_players_do_not_change_first_player_or_start_word() {
    let dict = fixture();
    for seed in 0..40 {
        let start = |seats: &[AiSeat]| {
            let config = DriverMatchConfig::new(app_config(seed), seats);
            MatchDriver::new()
                .apply(&dict, DriverCommand::StartMatch { config })
                .unwrap()
        };
        let plain = GameState::new()
            .apply(
                &dict,
                Command::StartMatch {
                    config: app_config(seed),
                },
            )
            .unwrap();
        assert_eq!(start(&[]), plain, "seed {seed}");
        assert_eq!(start(&[normal_at(P1)]), plain, "seed {seed}");
        assert_eq!(start(&[normal_at(P0), normal_at(P1)]), plain, "seed {seed}");
    }
}

/// AI가 있어도 같은 seed의 **시작 단어 순서**가 같다(AI의 난수는 별도 흐름).
#[test]
fn l16_round_reset_start_words_are_the_same_with_and_without_ai() {
    let mut ai = Table::start(fixed(1_000));
    let mut human = Table::start_with(&fixture(), fixed(0), &app_config(0), &[], P0, "기차");
    ai.submit(P0, "차표");
    human.submit(P0, "차표");
    let from_ai = ai.tick(3_000);
    let from_human = human.apply(DriverCommand::GiveUpTurn { player: P1 });
    assert_eq!(from_ai, from_human);
}

#[test]
fn l17_ai_giving_up_at_two_hits_ends_the_match() {
    let mut t = Table::start(fixed(1_000));
    t.submit(P0, "차표");
    assert!(is_ai_give_up(&t.tick(3_000), [1, 0]));
    // 2판: AI가 선공이고 다시 포기한다. 3판의 시작 단어가 남아 있지 않으면 대결이 거기서 끝난다 —
    // 그래서 시작 단어가 넉넉한 사전으로 본다.
    let dict = ["가구", "구두", "두부", "부자", "자가", "가두", "두가"]
        .into_iter()
        .fold(FakeDictionary::new(), |dict, word| {
            dict.with_start_word(word)
        });
    let mut t = Table::start_with(
        &dict,
        fixed(1_000),
        &app_config(0),
        &[normal_at(P1)],
        P1,
        "가구",
    );
    assert!(is_ai_give_up(&t.tick(3_000), [1, 0]));
    assert!(is_ai_give_up(&t.tick(3_000), [2, 0]));
    assert_eq!(
        t.tick(3_000),
        vec![
            Event::AttackHit {
                attacker: P0,
                defender: P1,
                hits: [3, 0],
                cause: HitCause::GaveUp,
            },
            Event::MatchEnded {
                winner: Some(P0),
                reason: MatchEndReason::HitsReached,
                hits: [3, 0],
            },
        ]
    );
    assert_eq!(t.tick(3_000), vec![]);
    assert_eq!(t.driver.stats().ai_give_ups_by_chance, 3);
}

#[test]
fn l18_duplicate_ai_seat_is_an_error_and_keeps_the_state() {
    let mut t = Table::start(fixed(0));
    t.submit(P0, "차표");
    let before = t.driver.game().clone();
    let config = DriverMatchConfig::new(app_config(9), [normal_at(P1), normal_at(P1)]);
    assert_eq!(
        t.driver
            .apply(&t.dict, DriverCommand::StartMatch { config }),
        Err(DriverError::DuplicateAiPlayer(P1))
    );
    // 원소가 3개여도 같다.
    let config = DriverMatchConfig::new(
        app_config(9),
        [
            normal_at(P0),
            normal_at(P1),
            AiSeat {
                player: P0,
                level: AiLevel::Hard,
            },
        ],
    );
    assert_eq!(
        t.driver
            .apply(&t.dict, DriverCommand::StartMatch { config }),
        Err(DriverError::DuplicateAiPlayer(P0))
    );
    assert_eq!(t.driver.game(), &before);
    // 이전 대결과 그 AI가 그대로다.
    assert_eq!(t.tick(3_000), vec![accepted(P1, "표지", '지')]);
}

// ───────────────────────── 운전기의 그 밖의 규칙 ─────────────────────────

#[test]
fn engine_errors_keep_the_previous_match_and_its_ai() {
    let mut t = Table::start(fixed(0));
    t.submit(P0, "차표");
    let mut bad = app_config(1);
    bad.hits_to_win = 0;
    let config = DriverMatchConfig::new(bad, [normal_at(P0)]);
    assert!(matches!(
        t.driver
            .apply(&t.dict, DriverCommand::StartMatch { config }),
        Err(DriverError::Engine(EngineError::InvalidConfig(_)))
    ));
    assert!(t.driver.is_ai(P1) && !t.driver.is_ai(P0));
    assert_eq!(t.tick(3_000), vec![accepted(P1, "표지", '지')]);
}

#[test]
fn a_new_match_makes_new_ai_players_and_resets_stats() {
    let mut t = Table::start(fixed(0));
    t.submit(P0, "차표");
    t.tick(3_000);
    assert_eq!(t.driver.stats().ai_moves, 1);
    // AI 없는 새 대결: 두 자리 모두 바깥 명령으로 둔다.
    let started = t.apply(DriverCommand::StartMatch {
        config: app_config(3).into(),
    });
    assert!(matches!(started.as_slice(), [Event::MatchStarted { .. }]));
    assert_eq!(t.driver.stats(), DriverStats::default());
    assert!(!t.driver.is_ai(P0) && !t.driver.is_ai(P1));
    let (player, _) = t.timer();
    assert!(matches!(
        t.apply(DriverCommand::GiveUpTurn { player }).as_slice(),
        [Event::AttackHit { .. }, ..]
    ));
}

#[test]
fn without_ai_the_driver_behaves_like_the_engine() {
    let dict = fixture();
    let mut driver = MatchDriver::new();
    let mut game = GameState::new();
    let commands = [
        Command::SubmitWord {
            player: P0,
            word: "차표".into(),
        },
        Command::StartMatch {
            config: app_config(5),
        },
        Command::Tick { elapsed_ms: 16_000 },
        Command::SubmitWord {
            player: P0,
            word: "차표".into(),
        },
        Command::SubmitWord {
            player: P1,
            word: "차표".into(),
        },
        Command::Tick { elapsed_ms: 30_000 },
        Command::GiveUpTurn { player: P0 },
        Command::GiveUpTurn { player: P1 },
        Command::Forfeit { player: P0 },
        Command::Tick { elapsed_ms: 1_000 },
    ];
    for command in commands {
        let expected = game.apply(&dict, command.clone());
        let actual = driver.apply(&dict, command.into());
        assert_eq!(actual, expected.map_err(DriverError::from));
        assert_eq!(driver.game(), &game);
    }
}

/// AI 차례에는 `timer_warning`도 시간 초과도 없다. 생각하는 시간은 15초 미만으로 잘린다.
#[test]
fn no_timer_warning_or_timeout_on_the_ai_turn() {
    let params = AiParams {
        think_ms_min: 60_000,
        think_ms_max: 60_000,
        ..fixed(0)
    };
    let mut t = Table::start_with(
        &fixture(),
        params,
        &app_config(0),
        &[normal_at(P1)],
        P0,
        "기차",
    );
    t.submit(P0, "차표");
    let mut spent = 0;
    loop {
        let events = t.tick(250);
        spent += 250;
        if events.is_empty() {
            assert!(spent < MAX_THINK_MS, "AI가 두지 않는다");
            continue;
        }
        assert_eq!(events, vec![accepted(P1, "표지", '지')]);
        break;
    }
    assert_eq!(spent, 15_000, "14,999ms에 닿는 tick에서 둔다");
}

/// 사람의 시간 초과로 판이 바뀌어도 선공은 타격을 입은 쪽(사람)이다 — AI는 두지 않는다.
#[test]
fn human_timeout_keeps_the_usual_events_and_ai_waits() {
    let mut t = Table::start(fixed(0));
    let events = t.tick(30_000);
    assert!(matches!(
        events.as_slice(),
        [
            Event::AttackHit { attacker, cause: HitCause::Timeout, .. },
            Event::RoundReset { first_player, .. },
        ] if *attacker == P1 && *first_player == P0
    ));
    assert_eq!(t.tick(10_000), vec![]);
    assert_eq!(t.timer(), (P0, 20_000));
}

/// 계획을 세우다 사전 조회가 실패하면 그 명령의 결과는 그대로 돌려주고, 다음 `tick`에서 다시 세운다.
/// 그때도 실패하면 그 `tick`이 에러이고 상태는 그대로다. 사전이 돌아오면 실패가 없었을 때와 똑같이 둔다.
#[test]
fn planning_failure_is_retried_on_the_next_tick() {
    let params = AiParams {
        think_ms_min: 1_000,
        think_ms_max: 9_000,
        ..fixed(0)
    };
    let seats = [normal_at(P1)];
    let mut ok = Table::start_with(&fixture(), params, &app_config(0), &seats, P0, "기차");
    let mut flaky = Table::start_with(&fixture(), params, &app_config(0), &seats, P0, "기차");

    ok.submit(P0, "차표");
    flaky.dict.fail_words_starting_with(true);
    assert_eq!(flaky.submit(P0, "차표"), vec![accepted(P0, "차표", '표')]);

    let before = flaky.driver.game().clone();
    let error = flaky
        .driver
        .apply(&flaky.dict, DriverCommand::Tick { elapsed_ms: 250 });
    assert!(matches!(
        error,
        Err(DriverError::Engine(EngineError::Dictionary(_)))
    ));
    assert_eq!(flaky.driver.game(), &before, "시간도 흐르지 않았다");

    flaky.dict.fail_words_starting_with(false);
    for step in 0..60 {
        assert_eq!(flaky.tick(250), ok.tick(250), "step {step}");
    }
    assert_eq!(ok.driver.stats().ai_moves, 1);
    assert_eq!(flaky.driver.stats(), ok.driver.stats());
}

/// AI의 단어가 거절되면(있어서는 안 되는 일) `word_rejected`를 싣지 않고 바로 포기하며 통계에 센다.
#[test]
fn rejected_ai_word_becomes_a_give_up_and_is_counted() {
    let mut t = Table::start(fixed(0));
    t.submit(P0, "차표");
    // 계획(`표지`)이 세워진 뒤에 사전이 바뀌어 그 단어가 사라졌다.
    t.dict.remove("표지");
    let events = t.tick(3_000);
    assert!(is_ai_give_up(&events, [1, 0]), "{events:?}");
    assert_eq!(
        t.driver.stats(),
        DriverStats {
            ai_rejected: 1,
            ..DriverStats::default()
        }
    );
}

// ───────────────────────── AI가 내는 단어의 조건 (ADR-0050 §5) ─────────────────────────

/// `기차` → 사람 `차장` → AI의 후보는 `장어` 하나뿐인 사전. `장어`의 정보만 바꿔 가며 본다.
/// (`장갑` → `갑부`가 있어 `장어`가 빠져도 `차장`은 한방단어가 아니다. `나무`는 2판의 시작 단어다.)
fn single_candidate(info: WordInfo) -> FakeDictionary {
    FakeDictionary::new()
        .with_start_word("기차")
        .with_start_word("나무")
        .with_nouns(["차장", "장갑", "갑부", "어부", "부자", "자두", "두부"])
        .with_nouns(["무지", "지도", "도구", "구두"])
        .with_word("장어", info)
}

fn reply_with(dict: &FakeDictionary, params: AiParams, base: &MatchConfig) -> Vec<Event> {
    let mut t = Table::start_with(dict, params, base, &[normal_at(P1)], P0, "기차");
    t.ai_reply_to("차장")
}

#[test]
fn a_graded_general_safe_noun_is_played() {
    let events = reply_with(&single_candidate(ai_noun()), fixed(0), &app_config(0));
    assert_eq!(events, vec![accepted(P1, "장어", '어')]);
}

#[test]
fn words_the_app_must_not_show_are_never_played() {
    let graded = |mut info: WordInfo| {
        info.sources.krdict = true;
        info.difficulty = Some(Difficulty::Beginner);
        info
    };
    let mut rescued = ai_noun();
    rescued.safe_without_allowlist = false;
    let mut not_in_krdict = ai_noun();
    not_in_krdict.sources.krdict = false;
    let violent = {
        let dict = FakeDictionary::new().with_categorized_noun("장어", "violence");
        graded(dict_info(&dict, "장어"))
    };
    let cases = [
        ("등급 없음", general_noun()),
        ("인명", graded(person_name())),
        ("방언으로만 실린 말", graded(dialect_noun())),
        ("허용 목록으로 풀린 말", rescued),
        ("기초사전에 없는 말", not_in_krdict),
        ("금지 카테고리", violent),
    ];
    for (label, info) in cases {
        let events = reply_with(&single_candidate(info), fixed(0), &app_config(0));
        assert!(is_ai_give_up(&events, [1, 0]), "{label}: {events:?}");
    }
}

fn dict_info(dict: &FakeDictionary, word: &str) -> WordInfo {
    use wordchain_core::WordLookup;
    dict.lookup(word).unwrap().unwrap()
}

#[test]
fn vocabulary_tier_bounds_the_words() {
    let dict = single_candidate(ai_noun()); // 고급
    let intermediate = AiParams {
        vocab_max: Difficulty::Intermediate,
        ..fixed(0)
    };
    let events = reply_with(&dict, intermediate, &app_config(0));
    assert!(is_ai_give_up(&events, [1, 0]), "{events:?}");
}

#[test]
fn banned_words_and_extra_banned_categories_are_never_played() {
    let dict = single_candidate(ai_noun());
    let mut banned = app_config(0);
    banned.banned_words.push("장 어".into());
    let events = reply_with(&dict, fixed(0), &banned);
    assert!(is_ai_give_up(&events, [1, 0]), "{events:?}");
}

#[test]
fn already_used_words_are_never_played() {
    // `표지`가 이미 쓰인 뒤에 다시 `표`로 시작해야 하는 차례.
    let dict = fixture().with_noun("지표");
    let mut t = Table::start_with(
        &dict,
        fixed(0),
        &app_config(0),
        &[normal_at(P1)],
        P0,
        "기차",
    );
    assert_eq!(t.ai_reply_to("차표"), vec![accepted(P1, "표지", '지')]);
    let events = t.ai_reply_to("지표");
    assert!(is_ai_give_up(&events, [1, 0]), "{events:?}");
}

// ───────────────────────── 한방단어 (ADR-0057: 앱은 늘 허용) ─────────────────────────

/// 고르는 방식 셋 × 하한(0 포함) — 한방단어를 다루는 방식을 모두 훑는 조절값.
fn every_policy() -> Vec<AiParams> {
    let mut list = Vec::new();
    for pick in [PickPolicy::Kind, PickPolicy::Random, PickPolicy::Aggressive] {
        for min_opponent_moves in [0, 1] {
            list.push(AiParams {
                pick,
                sample: 8,
                min_opponent_moves,
                ..fixed(0)
            });
        }
    }
    list
}

/// 한방단어 허용이든 금지든, 어떤 방식·하한(0이어도)이든 AI는 한방단어(`감초`)와
/// 한방단어만 남기는 단어(`감수`·`감기`)를 내지 않는다(ADR-0050 §5의 7). 공격형이 가장 "적게 남기는"
/// 단어로 한방단어를 고르는 일도 없다 — 후보 목록에 처음부터 들지 않는다.
#[test]
fn no_policy_plays_dead_end_words_whether_the_rules_allow_them_or_not() {
    for allow in [true, false] {
        let mut base = app_config(0);
        base.rules.allow_dead_end_words = allow;
        for params in every_policy() {
            let mut t = Table::start_with(&fixture(), params, &base, &[normal_at(P1)], P0, "기차");
            let events = t.ai_reply_to("차감");
            assert!(
                is_ai_give_up(&events, [1, 0]),
                "allow={allow} {params:?}: {events:?}"
            );
            assert_eq!(t.driver.stats().ai_rejected, 0);
        }
    }
}

/// 제품의 표는 세 난이도 모두 하한이 1 이상이다: 이을 단어가 0개인 단어는 하한으로도 걸러진다.
#[test]
fn product_levels_all_keep_at_least_one_opponent_move() {
    for level in AiLevel::ALL {
        assert!(
            AiParams::for_level(level).min_opponent_moves >= 1,
            "{level:?}"
        );
    }
}

/// 라운드의 첫 수가 AI의 차례일 때(직전에 포기해 선공이 됐다): 한방단어(`무박`)를 내려 하지 않는다.
/// 내면 `DeadEndOnFirstMove`로 거절돼 `ai_rejected`가 셌을 것이다.
#[test]
fn ai_moving_first_in_a_round_never_tries_a_dead_end_word() {
    let base = app_config(0);
    assert!(base.rules.allow_dead_end_words);
    for params in every_policy() {
        // `무박`뿐이면 포기한다.
        let only_dead_end = fixture().with_word("무박", ai_noun());
        let mut t = Table::start_with(&only_dead_end, params, &base, &[normal_at(P1)], P0, "기차");
        assert!(is_ai_give_up(&t.ai_reply_to("차도"), [1, 0])); // 2라운드: 시작 단어 `나무`, 선공 AI
        assert!(t.driver.game().match_view().unwrap().is_first_move());
        let events = t.tick(3_000);
        // 포기로 처리된다(픽스처에는 시작 단어가 둘뿐이라 그 뒤의 이벤트는 보지 않는다).
        assert!(
            matches!(
                events.first(),
                Some(Event::AttackHit {
                    hits: [2, 0],
                    cause: HitCause::GaveUp,
                    ..
                })
            ),
            "{params:?}: {events:?}"
        );
        assert_eq!(t.driver.stats().ai_rejected, 0);
        assert_eq!(t.driver.stats().ai_give_ups_no_candidate, 2);

        // 한방단어가 아닌 `무도`(→ `도구`)가 있으면 그것을 낸다 — 공격형이어도 `무박`이 아니다.
        let with_reply = only_dead_end.with_word("무도", ai_noun());
        let mut t = Table::start_with(&with_reply, params, &base, &[normal_at(P1)], P0, "기차");
        assert!(is_ai_give_up(&t.ai_reply_to("차도"), [1, 0]));
        assert_eq!(
            t.tick(3_000),
            vec![accepted(P1, "무도", '도')],
            "{params:?}"
        );
        assert_eq!(t.driver.stats().ai_rejected, 0);
    }
}

/// 사람은 첫 수가 아니면 한방단어를 낼 수 있다(ADR-0057·0025). AI는 이을 단어가 없으니 포기한다
/// (거절이나 시간 초과가 아니다).
#[test]
fn human_dead_end_word_is_accepted_and_the_ai_gives_up() {
    let dict = fixture().with_nouns(["지박", "차박"]); // `박`으로 시작하는 말이 없다
    let base = app_config(0);
    let mut t = Table::start_with(&dict, fixed(0), &base, &[normal_at(P1)], P0, "기차");
    // 라운드의 첫 수로는 사람도 한방단어를 낼 수 없다(턴은 그대로).
    assert!(matches!(
        t.submit(P0, "차박").as_slice(),
        [Event::WordRejected {
            reason: wordchain_core::RejectReason::DeadEndOnFirstMove,
            ..
        }]
    ));
    assert_eq!(t.ai_reply_to("차표"), vec![accepted(P1, "표지", '지')]);
    assert_eq!(
        t.submit(P0, "지박"),
        vec![accepted_dead_end(P0, "지박", '박')]
    );
    let events = t.tick(3_000);
    assert!(is_ai_give_up(&events, [1, 0]), "{events:?}");
    assert_eq!(
        t.driver.stats(),
        DriverStats {
            ai_moves: 1,
            ai_give_ups_no_candidate: 1,
            ..DriverStats::default()
        }
    );
}

/// 같은 사전이면 한방단어 허용 여부는 AI끼리의 대결 결과를 바꾸지 않는다(AI는 어느 쪽에서도 한방단어를 내지 않는다).
#[test]
fn ai_only_matches_do_not_depend_on_the_dead_end_setting() {
    let dict = fixture();
    for seed in 0..50 {
        let seats = seats_for(seed, AiLevel::Hard, AiLevel::Easy);
        let allowed = app_config(seed);
        let mut forbidden = allowed.clone();
        forbidden.rules.allow_dead_end_words = false;
        let table = table_of(fixed(100));
        assert_eq!(
            run_match(&dict, allowed, seats, table).unwrap(),
            run_match(&dict, forbidden, seats, table).unwrap(),
            "seed {seed}"
        );
    }
}

// ───────────────────────── 고르는 방식 ─────────────────────────

/// `차장` 뒤의 후보: `장구`(1) < `장차`(5 − 쓴 `차장` = 4) < `장소`(5) < `장미`(6).
fn pick_after_chajang(params: AiParams, base: &MatchConfig) -> Option<String> {
    let events = reply_with(&fixture(), params, base);
    accepted_word(&events).map(str::to_string)
}

#[test]
fn kind_leaves_the_most_and_aggressive_the_fewest() {
    let all = |pick| AiParams {
        pick,
        sample: 8,
        ..fixed(0)
    };
    let base = app_config(0);
    assert_eq!(
        pick_after_chajang(all(PickPolicy::Kind), &base).as_deref(),
        Some("장미")
    );
    assert_eq!(
        pick_after_chajang(all(PickPolicy::Aggressive), &base).as_deref(),
        Some("장구")
    );
}

#[test]
fn min_opponent_moves_counts_what_is_left_after_used_words() {
    let aggressive = |min_opponent_moves| AiParams {
        pick: PickPolicy::Aggressive,
        sample: 8,
        min_opponent_moves,
        ..fixed(0)
    };
    let base = app_config(0);
    // 하한 4: `장구`(1)가 빠지고 `장차`(4)가 가장 적다.
    assert_eq!(
        pick_after_chajang(aggressive(4), &base).as_deref(),
        Some("장차")
    );
    // 하한 5: 표의 값은 5지만 `차장`이 이미 쓰여 4개만 남는 `장차`도 빠진다.
    assert_eq!(
        pick_after_chajang(aggressive(5), &base).as_deref(),
        Some("장소")
    );
    assert_eq!(
        pick_after_chajang(aggressive(6), &base).as_deref(),
        Some("장미")
    );
    assert_eq!(pick_after_chajang(aggressive(7), &base), None);
}

#[test]
fn random_pick_stays_inside_the_candidates_and_varies_with_the_seed() {
    let dict = fixture();
    let mut seen = std::collections::BTreeSet::new();
    for seed in 0..200 {
        let mut driver = MatchDriver::with_params(table_of(fixed(0)));
        let config = DriverMatchConfig::new(app_config(seed), [normal_at(P1)]);
        let started = driver
            .apply(&dict, DriverCommand::StartMatch { config })
            .unwrap();
        let wanted = matches!(
            &started[0],
            Event::MatchStarted { first_player, start_word, .. }
                if *first_player == P0 && start_word == "기차"
        );
        if !wanted {
            continue;
        }
        driver
            .apply(
                &dict,
                DriverCommand::SubmitWord {
                    player: P0,
                    word: "차장".into(),
                },
            )
            .unwrap();
        let events = driver
            .apply(&dict, DriverCommand::Tick { elapsed_ms: 3_000 })
            .unwrap();
        seen.insert(
            accepted_word(&events)
                .expect("AI가 단어를 냈다")
                .to_string(),
        );
    }
    let all: std::collections::BTreeSet<String> = ["장구", "장미", "장소", "장차"]
        .into_iter()
        .map(str::to_string)
        .collect();
    assert_eq!(seen, all);
}

/// 표본 수 0은 1로 본다(낼 단어가 있는데 포기하지 않는다).
#[test]
fn zero_sample_is_treated_as_one() {
    let params = AiParams {
        sample: 0,
        ..fixed(0)
    };
    assert!(pick_after_chajang(params, &app_config(0)).is_some());
}

// ───────────────────────── JSON (ffi-contract §14.2~§14.4) ─────────────────────────

/// §14.2의 예시 JSON이 뜻하는 설정. 문서의 예시는 아직 `allow_dead_end_words: false`(ADR-0049 때의 값)다.
/// 문서가 ADR-0057에 맞춰 `true`로 바뀌면 예시 JSON과 이 함수를 함께 고친다(그때는 `app_config` 그대로다).
fn section_14_2_config(seed: u64) -> MatchConfig {
    let mut config = app_config(seed);
    config.rules.allow_dead_end_words = false;
    config
}

const SECTION_14_2: &str = r#"{
  "type": "start_match",
  "config": {
    "battle_mode": "tank",
    "hits_to_win": 3,
    "banned_words": [],
    "banned_categories": [],
    "rules": {
      "dueum_forward": true,
      "dueum_reverse": false,
      "allow_dead_end_words": false,
      "allow_dialect": true,
      "allow_north_korean": true,
      "allow_archaic": true,
      "allow_opendict_only": true
    },
    "seed": 42,
    "ai_players": [ { "player": 1, "level": "easy" } ]
  }
}"#;

#[test]
fn section_14_2_start_match_example_is_read() {
    let command: DriverCommand = serde_json::from_str(SECTION_14_2).unwrap();
    let expected = DriverCommand::StartMatch {
        config: DriverMatchConfig::new(
            section_14_2_config(42),
            [AiSeat {
                player: P1,
                level: AiLevel::Easy,
            }],
        ),
    };
    assert_eq!(command, expected);
    // 다시 쓴 JSON도 같은 값으로 읽힌다.
    let text = serde_json::to_string(&command).unwrap();
    assert_eq!(
        serde_json::from_str::<DriverCommand>(&text).unwrap(),
        expected
    );
}

fn start_match_json(seed: &str, ai_players: Option<&str>) -> String {
    let ai = ai_players.map_or(String::new(), |list| format!(r#","ai_players":{list}"#));
    format!(
        r#"{{"type":"start_match","config":{{"battle_mode":"tank","hits_to_win":3,"banned_words":[],"banned_categories":[],"rules":{{"dueum_forward":true,"dueum_reverse":false,"allow_dead_end_words":false,"allow_dialect":true,"allow_north_korean":true,"allow_archaic":true,"allow_opendict_only":true}},"seed":{seed}{ai}}}}}"#
    )
}

fn parsed_config(json: &str) -> DriverMatchConfig {
    match serde_json::from_str::<DriverCommand>(json).unwrap() {
        DriverCommand::StartMatch { config } => config,
        other => panic!("StartMatch가 아니다: {other:?}"),
    }
}

#[test]
fn ai_players_may_be_omitted_or_empty() {
    let omitted = parsed_config(&start_match_json("42", None));
    assert_eq!(omitted, DriverMatchConfig::from(section_14_2_config(42)));
    let empty = parsed_config(&start_match_json("42", Some("[]")));
    assert_eq!(empty, omitted);
    // ABI 2의 `start_match` JSON은 core의 명령으로도, 운전기의 명령으로도 같은 설정으로 읽힌다.
    let core: Command = serde_json::from_str(&start_match_json("42", None)).unwrap();
    assert_eq!(
        DriverCommand::from(core),
        DriverCommand::StartMatch { config: omitted }
    );
}

/// `flatten` + 내부 태그에서도 u64 seed의 경계값이 바뀌지 않고 읽힌다(§14.5의 확인 필요 항목).
#[test]
fn u64_seed_boundaries_survive_the_flattened_config() {
    for (text, value) in [
        ("18446744073709551615", u64::MAX),
        ("9007199254740993", 9_007_199_254_740_993),
        ("0", 0),
    ] {
        for ai in [None, Some(r#"[{"player":0,"level":"hard"}]"#)] {
            let config = parsed_config(&start_match_json(text, ai));
            assert_eq!(config.base.seed, value);
            let written = serde_json::to_string(&DriverCommand::StartMatch { config }).unwrap();
            assert!(written.contains(&format!(r#""seed":{text}"#)), "{written}");
        }
    }
}

#[test]
fn malformed_ai_players_are_rejected_at_read_time() {
    for bad in [
        r#"[{"player":1,"level":"master"}]"#,
        r#"[{"player":2,"level":"easy"}]"#,
        r#"[{"player":1,"level":"easy","think_ms":100}]"#,
        r#"[{"player":1}]"#,
        r#"{"player":1,"level":"easy"}"#,
    ] {
        let json = start_match_json("42", Some(bad));
        assert!(
            serde_json::from_str::<DriverCommand>(&json).is_err(),
            "{bad}"
        );
    }
    // 같은 자리가 두 번 나오는 것은 읽히고, 적용할 때 `DuplicateAiPlayer`다(→ `invalid_config`).
    let twice = r#"[{"player":1,"level":"easy"},{"player":1,"level":"hard"}]"#;
    assert_eq!(
        parsed_config(&start_match_json("42", Some(twice)))
            .ai_players
            .len(),
        2
    );
}

#[test]
fn other_commands_read_the_same_json_as_the_engine() {
    for json in [
        r#"{"type":"submit_word","player":0,"word":"기차"}"#,
        r#"{"type":"give_up_turn","player":1}"#,
        r#"{"type":"tick","elapsed_ms":250}"#,
        r#"{"type":"forfeit","player":0}"#,
    ] {
        let core: Command = serde_json::from_str(json).unwrap();
        let driver: DriverCommand = serde_json::from_str(json).unwrap();
        assert_eq!(driver, DriverCommand::from(core));
        assert_eq!(serde_json::to_string(&driver).unwrap(), json);
    }
    assert!(serde_json::from_str::<DriverCommand>(r#"{"type":"ai_move","player":1}"#).is_err());
}

/// §14.4의 예시: AI의 수는 `tick`의 응답에 기존 이벤트 모양으로 실린다.
#[test]
fn section_14_4_ai_move_is_an_ordinary_word_accepted_event() {
    let mut t = Table::start(fixed(0));
    t.submit(P0, "차표");
    let events = t.tick(3_000);
    assert_eq!(
        serde_json::to_string(&events).unwrap(),
        r#"[{"type":"word_accepted","player":1,"word":"표지","next_chars":["지"],"next_player":0,"dead_end":false}]"#
    );
    let timer = t.driver.game().turn_timer().unwrap();
    assert_eq!(
        serde_json::to_string(&timer).unwrap(),
        r#"{"player":0,"remaining_ms":30000,"limit_ms":30000}"#
    );
}

// ───────────────────────── 시뮬레이션 (ADR-0051, 표 M의 논리) ─────────────────────────

/// 초급 등급어끼리 돌아가며 이어지는 사전(실제 낱말이 아닌 것도 섞인 픽스처).
fn arena() -> FakeDictionary {
    [
        "가구", "가도", "가두", "가부", "가자", "구도", "구두", "구부", "구가", "구자", "도구",
        "도가", "도자", "도부", "도두", "두부", "두가", "두유", "두구", "두자", "부자", "부두",
        "부가", "부도", "부구", "자두", "자가", "자유", "자구", "자부", "유도", "유자", "유부",
        "유가", "유구",
    ]
    .into_iter()
    .fold(FakeDictionary::new(), |dict, word| {
        dict.with_start_word(word)
    })
}

#[test]
fn m5_same_arguments_give_the_same_report() {
    let dict = arena();
    let run = || {
        run_series(
            &dict,
            AiLevel::Hard,
            AiLevel::Easy,
            1..=30,
            AiParamTable::DEFAULT,
        )
        .unwrap()
    };
    let report = run();
    assert_eq!(report, run());
    assert_eq!(report.matches, 30);
    assert_eq!((report.high, report.low), (AiLevel::Hard, AiLevel::Easy));
}

#[test]
fn seats_alternate_and_every_match_is_counted_once() {
    let dict = arena();
    let report = run_series(
        &dict,
        AiLevel::Normal,
        AiLevel::Easy,
        101..=125,
        AiParamTable::DEFAULT,
    )
    .unwrap();
    assert_eq!(report.matches, 25);
    assert_eq!(report.high_at_seat0, 13, "짝수 번째(0부터)가 자리 0");
    assert_eq!(
        report.high_tally.wins + report.low_tally.wins + report.invalid(),
        25
    );
    assert_eq!(report.ai_rejected, 0);
    assert_eq!(report.move_limit, 0);
    // 판마다 누군가 한 번 포기한다: 포기 수의 합 = 끝난 판의 수.
    let give_ups = report.high_tally.give_ups() + report.low_tally.give_ups();
    assert!(u64::from(give_ups) >= report.rounds - u64::from(report.matches));
    assert!(u64::from(give_ups) <= report.rounds);
    assert_eq!(
        report.words,
        u64::from(report.high_tally.stats.ai_moves + report.low_tally.stats.ai_moves)
    );
    for (index, level) in [
        (0, AiLevel::Normal),
        (1, AiLevel::Easy),
        (2, AiLevel::Normal),
    ] {
        assert_eq!(
            seats_for(index, AiLevel::Normal, AiLevel::Easy)[0].level,
            level
        );
    }
}

#[test]
fn the_side_that_gives_up_less_wins_more() {
    let dict = arena();
    let base = AiParams {
        vocab_max: Difficulty::Beginner,
        ..fixed(0)
    };
    let table = AiParamTable {
        easy: AiParams {
            give_up_permille: 600,
            ..base
        },
        normal: base,
        hard: AiParams {
            give_up_permille: 50,
            ..base
        },
        expert: base,
    };
    let report = run_series(&dict, AiLevel::Hard, AiLevel::Easy, 1..=60, table).unwrap();
    assert_eq!(report.invalid(), 0, "{report:?}");
    assert!(report.high_tally.wins >= 50, "{report:?}");
    assert!(report.low_tally.give_ups() > report.high_tally.give_ups());
}

#[test]
fn running_out_of_start_words_is_an_invalid_match_not_a_win() {
    // 시작 단어가 `기차` 하나뿐: 첫 판이 끝나면 새 시작 단어가 없다.
    let dict = FakeDictionary::new()
        .with_start_word("기차")
        .with_nouns(["차표", "표지", "지도", "도구", "구도"]);
    let seats = seats_for(0, AiLevel::Hard, AiLevel::Easy);
    let report = run_match(&dict, app_config(1), seats, AiParamTable::DEFAULT).unwrap();
    assert_eq!(report.invalid, Some(Invalid::NoStartWord));
    assert_eq!(report.winner, None);

    let series = run_series(
        &dict,
        AiLevel::Hard,
        AiLevel::Easy,
        1..=4,
        AiParamTable::DEFAULT,
    )
    .unwrap();
    assert_eq!((series.no_start_word, series.invalid()), (4, 4));
    assert_eq!(series.high_tally.wins + series.low_tally.wins, 0);
}

#[test]
fn no_start_word_at_start_is_invalid_and_other_errors_propagate() {
    let empty = FakeDictionary::new().with_nouns(["차표", "표지"]);
    let seats = seats_for(0, AiLevel::Hard, AiLevel::Easy);
    let report = run_match(&empty, app_config(1), seats, AiParamTable::DEFAULT).unwrap();
    assert_eq!(report.invalid, Some(Invalid::NoStartWord));
    assert_eq!(report.rounds, 0);

    let failing = arena();
    failing.fail_lookups(true);
    assert!(matches!(
        run_match(&failing, app_config(1), seats, AiParamTable::DEFAULT),
        Err(DriverError::Engine(EngineError::Dictionary(_)))
    ));
}

/// 두 자리 모두 AI일 때 한 번의 `tick`에서 AI는 많아야 한 번 둔다(§14.4의 3).
#[test]
fn two_ai_seats_move_at_most_once_per_tick() {
    let dict = arena();
    let mut driver = MatchDriver::with_params(table_of(AiParams {
        vocab_max: Difficulty::Beginner,
        ..fixed(0)
    }));
    let config = DriverMatchConfig::new(app_config(4), [normal_at(P0), normal_at(P1)]);
    driver
        .apply(&dict, DriverCommand::StartMatch { config })
        .unwrap();
    for _ in 0..10 {
        let mover = driver.game().turn_timer().unwrap().player;
        let events = driver
            .apply(&dict, DriverCommand::Tick { elapsed_ms: 60_000 })
            .unwrap();
        assert!(
            matches!(events.as_slice(), [Event::WordAccepted { player, .. }] if *player == mover),
            "{events:?}"
        );
        let timer = driver.game().turn_timer().unwrap();
        assert_eq!(
            (timer.player, timer.remaining_ms),
            (mover.opponent(), TURN_TIME_MS)
        );
    }
}

// ───────────────────────── 전문가: 둘째 수부터 한방단어 (ADR-0063, 표 Q) ─────────────────────────

fn expert_at(player: PlayerId) -> AiSeat {
    AiSeat {
        player,
        level: AiLevel::Expert,
    }
}

/// 시험용 전문가 조절값: [`fixed`]에 한방단어를 고를 확률만 준다.
fn expert(dead_end_permille: u16) -> AiParams {
    AiParams {
        dead_end_permille,
        ..fixed(0)
    }
}

/// 표 Q2·Q4: `기차` → 사람 `차감` → AI의 둘째 수. 후보는 한방단어 `감초`와, 한방단어만 남기는 `감수`·`감기`.
fn expert_reply(params: AiParams, base: &MatchConfig) -> (Table, Vec<Event>) {
    let mut t = Table::start_with(&fixture(), params, base, &[expert_at(P1)], P0, "기차");
    let events = t.ai_reply_to("차감");
    (t, events)
}

#[test]
fn q2_expert_plays_a_dead_end_word_on_a_later_move() {
    let (t, events) = expert_reply(expert(1_000), &app_config(0));
    assert_eq!(events, vec![accepted_dead_end(P1, "감초", '초')]);
    let stats = t.driver.stats_for(P1);
    assert_eq!((stats.ai_moves, stats.ai_dead_end_moves), (1, 1));
    assert_eq!(stats.ai_rejected, 0);
}

#[test]
fn q3_the_hit_after_a_dead_end_word_is_counted() {
    let (mut t, _) = expert_reply(expert(1_000), &app_config(0));
    let events = t.apply(DriverCommand::GiveUpTurn { player: P0 });
    assert!(matches!(
        events.first(),
        Some(Event::AttackHit { attacker, defender, .. }) if *attacker == P1 && *defender == P0
    ));
    assert_eq!(t.driver.stats_for(P1).ai_dead_end_hits, 1);
    assert_eq!(t.driver.stats_for(P0), DriverStats::default());
}

#[test]
fn q4_zero_permille_or_hard_level_keeps_the_old_rule() {
    // 조절값 0: 한방단어를 고르지 않는다 — `감수`·`감기`도 조건 7로 빠지므로 포기한다.
    let (_, events) = expert_reply(expert(0), &app_config(0));
    assert!(is_ai_give_up(&events, [1, 0]), "{events:?}");
    // Q5: 제품의 어려움도 한방단어를 내지 않는다(표 L12).
    let hard = AiParams::for_level(AiLevel::Hard);
    let mut t = Table::start_with(
        &fixture(),
        AiParams {
            think_ms_min: 3_000,
            think_ms_max: 3_000,
            give_up_permille: 0,
            ..hard
        },
        &app_config(0),
        &[normal_at(P1)],
        P0,
        "기차",
    );
    assert!(is_ai_give_up(&t.ai_reply_to("차감"), [1, 0]));
}

#[test]
fn expert_does_not_play_dead_end_words_when_the_rules_forbid_them() {
    let mut forbidden = app_config(0);
    forbidden.rules.allow_dead_end_words = false;
    let (t, events) = expert_reply(expert(1_000), &forbidden);
    assert!(is_ai_give_up(&events, [1, 0]), "{events:?}");
    assert_eq!(t.driver.stats().ai_rejected, 0);
}

/// 표 Q1: 라운드의 첫 수에는 한방단어를 고르지 않는다(내면 `DeadEndOnFirstMove`로 거절됐을 것이다).
#[test]
fn q1_expert_never_plays_a_dead_end_word_as_the_first_move() {
    let base = app_config(0);
    // `무박`(한방)뿐이면 포기, `무도`(→ `도구`)가 있으면 그것을 낸다 — 확률 1000이어도.
    let only_dead_end = fixture().with_word("무박", ai_noun());
    let mut t = Table::start_with(
        &only_dead_end,
        expert(1_000),
        &base,
        &[expert_at(P1)],
        P0,
        "기차",
    );
    assert!(is_ai_give_up(&t.ai_reply_to("차도"), [1, 0])); // 2라운드: 시작 단어 `나무`, 선공 AI
    assert!(t
        .driver
        .game()
        .match_view()
        .unwrap()
        .is_first_move_of_round());
    let events = t.tick(3_000);
    assert!(
        matches!(
            events.first(),
            Some(Event::AttackHit {
                hits: [2, 0],
                cause: HitCause::GaveUp,
                ..
            })
        ),
        "{events:?}"
    );
    assert_eq!(t.driver.stats().ai_rejected, 0);
    assert_eq!(t.driver.stats().ai_dead_end_moves, 0);

    let with_reply = only_dead_end.with_word("무도", ai_noun());
    let mut t = Table::start_with(
        &with_reply,
        expert(1_000),
        &base,
        &[expert_at(P1)],
        P0,
        "기차",
    );
    assert!(is_ai_give_up(&t.ai_reply_to("차도"), [1, 0]));
    assert_eq!(t.tick(3_000), vec![accepted(P1, "무도", '도')]);
    assert_eq!(t.driver.stats().ai_rejected, 0);
}

/// 여러 seed에서 AI끼리(전문가 둘, 확률 1000) 대결해도 첫 수의 한방단어 거절이 한 번도 없다.
#[test]
fn expert_only_matches_never_have_a_rejected_ai_word() {
    // 초급 등급어가 돌아가며 이어지는 사전에 한방단어 `가박`·`구박`(`박`으로 시작하는 말이 없다)을 더한다.
    let dict = arena()
        .with_word("가박", start_word_noun())
        .with_word("구박", start_word_noun());
    let table = table_of(AiParams {
        vocab_max: Difficulty::Beginner,
        ..expert(1_000)
    });
    let mut dead_end_moves = 0;
    for seed in 0..60 {
        let seats = seats_for(seed, AiLevel::Expert, AiLevel::Expert);
        let report = run_match(&dict, app_config(seed), seats, table).unwrap();
        assert_ne!(report.invalid, Some(Invalid::AiRejected), "seed {seed}");
        let [a, b] = report.stats;
        assert_eq!(a.ai_rejected + b.ai_rejected, 0, "seed {seed}");
        dead_end_moves += a.ai_dead_end_moves + b.ai_dead_end_moves;
    }
    assert!(
        dead_end_moves > 0,
        "전문가가 한방단어를 한 번은 냈어야 한다"
    );
}

/// 표 Q8·Q9: 한방단어 후보도 안전 조건(1~6)을 지킨다 — 금지 카테고리·인명·방언 전용·허용 목록 구제·금지어·쓴 단어.
#[test]
fn q8_q9_dead_end_candidates_keep_the_safety_conditions() {
    // `차장` 뒤의 `장어`를 한방단어로 만든다(`어부`를 뺀 사전). `장갑` → `갑부`는 남아 `차장`은 한방단어가 아니다.
    let dict_with = |info: WordInfo| {
        FakeDictionary::new()
            .with_start_word("기차")
            .with_start_word("나무")
            .with_nouns(["차장", "장갑", "갑부", "부자", "자두", "두부"])
            .with_nouns(["무지", "지도", "도구", "구두"])
            .with_word("장어", info)
    };
    let reply = |dict: &FakeDictionary, base: &MatchConfig| {
        let mut t = Table::start_with(dict, expert(1_000), base, &[expert_at(P1)], P0, "기차");
        t.ai_reply_to("차장")
    };
    // 안전한 등급어면 한방단어로 낸다.
    assert_eq!(
        reply(&dict_with(ai_noun()), &app_config(0)),
        vec![accepted_dead_end(P1, "장어", '어')]
    );
    let graded = |mut info: WordInfo| {
        info.sources.krdict = true;
        info.difficulty = Some(Difficulty::Beginner);
        info
    };
    let mut rescued = ai_noun();
    rescued.safe_without_allowlist = false;
    // 추가 금지 카테고리(앱의 금속 막기와 같은 길 — 픽스처 사전이 아는 `military`로 본다)
    let extra = {
        let dict = FakeDictionary::new().with_categorized_noun("장어", "military");
        graded(dict_info(&dict, "장어"))
    };
    let mut extra_banned = app_config(0);
    extra_banned
        .banned_categories
        .push(wordchain_core::CategoryId::new("military"));
    let cases = [
        ("등급 없음", general_noun(), app_config(0)),
        ("인명", graded(person_name()), app_config(0)),
        ("방언으로만 실린 말", graded(dialect_noun()), app_config(0)),
        ("허용 목록으로 풀린 말", rescued, app_config(0)),
        ("추가 금지 카테고리", extra, extra_banned),
    ];
    for (label, info, base) in cases {
        let events = reply(&dict_with(info), &base);
        assert!(is_ai_give_up(&events, [1, 0]), "{label}: {events:?}");
    }
    let mut banned = app_config(0);
    banned.banned_words.push("장어".into());
    let events = reply(&dict_with(ai_noun()), &banned);
    assert!(is_ai_give_up(&events, [1, 0]), "금지어: {events:?}");
}

/// 표 Q10: 같은 seed·설정·명령 순서면 전문가의 단어·시점까지 같다.
#[test]
fn q10_expert_is_deterministic() {
    let run = || {
        let mut t = Table::start_with(
            &fixture(),
            AiParams::for_level(AiLevel::Expert),
            &app_config(0),
            &[expert_at(P1)],
            P0,
            "기차",
        );
        t.submit(P0, "차감");
        let mut log = Vec::new();
        for _ in 0..20 {
            log.push(t.tick(250));
        }
        log
    };
    assert_eq!(run(), run());
}

/// `"expert"`가 든 `ai_players`를 읽는다(ABI 4의 `start_match`).
#[test]
fn expert_seat_is_read_from_json() {
    let json = start_match_json("42", Some(r#"[{"player":1,"level":"expert"}]"#));
    assert_eq!(parsed_config(&json).ai_players, vec![expert_at(P1)]);
}

/// 표 Q6: 전문가 상대여도 사람이 라운드 첫 수로 한방단어를 내면 `DeadEndOnFirstMove`로 거절된다.

#[test]
fn q6_human_dead_end_first_move_is_rejected_vs_expert() {
    let dict = fixture().with_word("차박", ai_noun());
    let mut t = Table::start_with(
        &dict,
        expert(1_000),
        &app_config(0),
        &[expert_at(P1)],
        P0,
        "기차",
    );
    let events = t.submit(P0, "차박");
    assert!(
        matches!(
            events.as_slice(),
            [Event::WordRejected {
                reason: wordchain_core::RejectReason::DeadEndOnFirstMove,
                ..
            }]
        ),
        "{events:?}"
    );
    // 거절은 턴을 넘기지 않는다: 같은 사람이 이어서 평범한 단어를 낸다.
    assert!(matches!(
        t.submit(P0, "차도").as_slice(),
        [Event::WordAccepted { .. }]
    ));
}
