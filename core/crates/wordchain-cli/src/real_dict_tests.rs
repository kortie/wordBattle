//! 실제 사전 DB(`core/data/build/dict/words.sqlite`)로 하는 확인.
//!
//! `docs/game-rules.md` 예시 표가 "실제 단어가 이렇게 실려 있다"고 가정한 곳(표 E의 `늄`·`윰`, 표 H의
//! `정구지`·`제갈량`·`제주도` 등)이 실제 DB에서도 문서대로 판정되는지 본다.
//!
//! - **DB 파일이 없거나 열 수 없으면(스키마 버전이 다른 경우 포함) 건너뛴다.** DB는 커밋하지 않는 빌드
//!   산출물이고, 다시 빌드하는 동안에는 버전이 맞지 않을 수 있다.
//! - 지금 실제 DB에서 문서와 **다르게** 판정되는 가정은 `#[ignore]` 테스트로 따로 두었다(문서의 기대를
//!   그대로 단언한다). `cargo test -p wordchain-cli -- --ignored`로 돌리면 어긋난 곳이 드러난다.
//!   사전이나 예시 단어가 고쳐지면 `#[ignore]`를 뗀다.

use std::collections::VecDeque;

use wordchain_core::{
    CategorySet, Command, Difficulty, EngineError, Event, GameState, HitCause, LookupError,
    MatchConfig, PlayerId, RejectReason, RuleOptions, WordFilter, WordInfo, WordLookup,
    SAFETY_PRESET,
};
use wordchain_dict::SqliteDictionary;

use crate::default_dict_path;
use crate::session::{Clock, Session};

/// 실제 사전을 연다. 없거나 열 수 없으면 이유를 적고 `None`(테스트는 건너뛴다).
fn real_dict() -> Option<SqliteDictionary> {
    let path = default_dict_path();
    if !path.is_file() {
        eprintln!("건너뜀: 실제 사전 DB가 없다 ({})", path.display());
        return None;
    }
    match SqliteDictionary::open(&path) {
        Ok(dict) => Some(dict),
        Err(error) => {
            eprintln!("건너뜀: 실제 사전 DB를 열 수 없다 — {error}");
            None
        }
    }
}

/// 시작 단어 후보를 정해 둔 단어들로 좁힌 사전. 판정(`lookup`·이을 단어 수)은 실제 사전 그대로다.
struct Pinned<'a> {
    inner: &'a SqliteDictionary,
    starts: Vec<String>,
}

impl WordLookup for Pinned<'_> {
    fn resolve_categories(
        &self,
        ids: &[wordchain_core::CategoryId],
    ) -> Result<CategorySet, LookupError> {
        self.inner.resolve_categories(ids)
    }
    fn lookup(&self, word: &str) -> Result<Option<WordInfo>, LookupError> {
        self.inner.lookup(word)
    }
    fn count_allowed_by_first_char(
        &self,
        filter: &WordFilter,
    ) -> Result<Vec<(char, u32)>, LookupError> {
        self.inner.count_allowed_by_first_char(filter)
    }
    fn graded_words(&self, max: Difficulty) -> Result<Vec<(String, WordInfo)>, LookupError> {
        let mut words = self.inner.graded_words(max)?;
        words.retain(|(word, _)| self.starts.contains(word));
        Ok(words)
    }
    fn words_starting_with(
        &self,
        first: char,
        offset: u32,
        limit: u32,
    ) -> Result<Vec<(String, WordInfo)>, LookupError> {
        self.inner.words_starting_with(first, offset, limit)
    }
}

/// 실제 사전 위에서 도는 대결 하나.
struct Game<'a> {
    dict: Pinned<'a>,
    state: GameState,
    start_word: String,
}

impl<'a> Game<'a> {
    /// 시작 단어가 `start`인 대결. `start`가 시작 단어 조건(ADR-0018)에 맞지 않으면 `None`.
    fn try_with_start(
        inner: &'a SqliteDictionary,
        rules: RuleOptions,
        start: &str,
    ) -> Option<Self> {
        let dict = Pinned {
            inner,
            starts: vec![start.to_string()],
        };
        let mut config = MatchConfig::new(42);
        config.rules = rules;
        let mut state = GameState::new();
        match state.apply(&dict, Command::StartMatch { config }) {
            Ok(events) => {
                assert!(
                    matches!(events.as_slice(), [Event::MatchStarted { start_word, .. }] if start_word == start)
                );
                Some(Game {
                    dict,
                    state,
                    start_word: start.to_string(),
                })
            }
            Err(EngineError::NoStartWord) => None,
            Err(other) => panic!("StartMatch 실패: {other}"),
        }
    }

    /// 시작 단어가 `start`인 대결(문서 예시의 "앞 단어"가 시작 단어 조건에 맞을 때).
    fn with_start(inner: &'a SqliteDictionary, rules: RuleOptions, start: &str) -> Self {
        Self::try_with_start(inner, rules, start)
            .unwrap_or_else(|| panic!("{start}은(는) 실제 사전에서 시작 단어 후보가 아니다"))
    }

    /// 앞 단어 `prev`가 **방금 수락된** 상태의 대결. `prev`의 첫 글자로 끝나는 시작 단어를
    /// 실제 사전의 초급·중급 단어에서 찾아 시작하고, `prev`를 내서 수락시킨다.
    fn after(inner: &'a SqliteDictionary, rules: RuleOptions, prev: &str) -> (Self, Vec<char>) {
        let first = prev.chars().next().unwrap();
        let graded = inner.graded_words(Difficulty::Intermediate).unwrap();
        for (start, _) in graded {
            if !start.ends_with(first) || start == prev {
                continue;
            }
            let Some(mut game) = Self::try_with_start(inner, rules, &start) else {
                continue;
            };
            match game.submit(prev).as_slice() {
                [Event::WordAccepted { next_chars, .. }] => {
                    let next_chars = next_chars.clone();
                    return (game, next_chars);
                }
                other => {
                    panic!("앞 단어 {prev}이(가) 수락되지 않았다(시작 단어 {start}): {other:?}")
                }
            }
        }
        panic!("{prev} 앞에 놓을 시작 단어를 찾지 못했다");
    }

    fn current(&self) -> PlayerId {
        self.state.turn_timer().unwrap().player
    }

    /// 지금 턴인 선수가 단어를 낸다.
    fn submit(&mut self, word: &str) -> Vec<Event> {
        let player = self.current();
        self.state
            .apply(
                &self.dict,
                Command::SubmitWord {
                    player,
                    word: word.to_string(),
                },
            )
            .unwrap()
    }

    fn assert_accepted(&mut self, word: &str, expected_next: &[char]) {
        match self.submit(word).as_slice() {
            [Event::WordAccepted {
                word: w,
                next_chars,
                ..
            }] => {
                assert_eq!(w, word);
                assert_eq!(next_chars, expected_next, "{word}");
            }
            other => panic!("{word}: 수락을 기대했다 — {other:?}"),
        }
    }

    fn assert_rejected(&mut self, input: &str, reason: RejectReason, word: Option<&str>) {
        let player = self.current();
        assert_eq!(
            self.submit(input),
            vec![Event::WordRejected {
                player,
                reason,
                word: word.map(str::to_string),
            }],
            "{input}"
        );
    }
}

fn default_filter(dict: &SqliteDictionary, rules: &RuleOptions) -> WordFilter {
    let preset: Vec<_> = SAFETY_PRESET
        .iter()
        .map(|id| wordchain_core::CategoryId::new(*id))
        .collect();
    WordFilter::new(rules, dict.resolve_categories(&preset).unwrap())
}

/// 첫 글자 `first`로 시작하는 허용 단어 수.
fn allowed_count(dict: &SqliteDictionary, rules: &RuleOptions, first: char) -> u32 {
    dict.count_allowed_by_first_char(&default_filter(dict, rules))
        .unwrap()
        .into_iter()
        .find(|(c, _)| *c == first)
        .map_or(0, |(_, n)| n)
}

fn rules_with(change: impl FnOnce(&mut RuleOptions)) -> RuleOptions {
    let mut rules = RuleOptions::default();
    change(&mut rules);
    rules
}

// ---------------------------------------------------------------------------------------------
// 문서대로 판정되는 것
// ---------------------------------------------------------------------------------------------

/// 예시 표 공통 가정: 예시 단어는 명사(일반어)로 등재돼 있고 금지 카테고리가 아니다.
/// (`요리`는 아래 `doc_assumption_c16_yori_is_an_allowed_noun`에서 따로 본다)
#[test]
fn example_words_are_allowed_general_nouns() {
    let Some(dict) = real_dict() else { return };
    let filter = default_filter(&dict, &RuleOptions::default());
    let words = [
        "기차",
        "차표",
        "표지",
        "차고",
        "고기",
        "기린",
        "사과",
        "사탕",
        "지구",
        "구두",
        "인사",
        "능력",
        "역사",
        "소녀",
        "여우",
        "나라",
        "나비",
        "라면",
        "나이",
        "리본",
        "바나나",
        "지역",
        "이불",
        "새알",
        "알루미늄",
        "알밤",
        "녹차",
        "걱정",
        "정원",
        "숙제",
    ];
    for word in words {
        let info = dict
            .lookup(word)
            .unwrap()
            .unwrap_or_else(|| panic!("{word}: 사전에 없다"));
        assert!(info.nouns.common, "{word}: 일반 명사 뜻이 없다");
        assert!(info.usage.general, "{word}: 일반어가 아니다");
        assert!(
            filter.allows(&info),
            "{word}: 기본 설정에서 허용되지 않는다"
        );
    }
}

/// 표 B: `차갑다`는 명사가 아닌 등재어, `차꾸꾸`·`차삐삐`는 사전에 없는 말.
#[test]
fn table_b_non_noun_and_missing_words() {
    let Some(dict) = real_dict() else { return };
    let cold = dict
        .lookup("차갑다")
        .unwrap()
        .expect("차갑다는 사전에 있다");
    assert!(!cold.has_noun());
    assert_eq!(dict.lookup("차꾸꾸").unwrap(), None);
    assert_eq!(dict.lookup("차삐삐").unwrap(), None);

    let mut g = Game::with_start(&dict, RuleOptions::default(), "기차");
    g.assert_rejected("사", RejectReason::TooShort, None);
    g.assert_rejected("사과", RejectReason::WrongStartChar, Some("사과"));
    g.assert_rejected("차삐삐", RejectReason::NotInDictionary, None);
    g.assert_rejected("차갑다", RejectReason::NotNoun, Some("차갑다"));
    g.assert_accepted("차고", &['고']);
    assert_eq!(g.start_word, "기차");
}

/// 표 A·G의 흐름: 기차 → 차표 → 표지, 그리고 다시 낸 단어는 `AlreadyUsed`.
#[test]
fn table_a_basic_flow() {
    let Some(dict) = real_dict() else { return };
    let mut g = Game::with_start(&dict, RuleOptions::default(), "기차");
    // A4·A5: 공백은 지우고 판정한다
    assert!(matches!(
        g.submit(" 차 표\t").as_slice(),
        [Event::WordAccepted { word, .. }] if word == "차표"
    ));
    g.assert_accepted("표지", &['지']);
    g.assert_accepted("지구", &['구']);
    g.assert_accepted("구두", &['두']);
    g.assert_rejected("기차", RejectReason::WrongStartChar, Some("기차"));
}

/// 표 C의 한 행: (설정, 앞 단어, next_chars, 입력, 수락되면 그 뒤 next_chars / 첫 글자 거절이면 `None`)
type DueumCase = (
    RuleOptions,
    &'static str,
    &'static [char],
    &'static str,
    Option<&'static [char]>,
);

/// 표 C(두음법칙): 실제 단어로 C1~C6, C8, C10~C15, C17.
#[test]
fn table_c_dueum_with_real_words() {
    let Some(dict) = real_dict() else { return };
    let on_off = RuleOptions::default();
    let off_off = rules_with(|r| r.dueum_forward = false);
    let off_on = rules_with(|r| {
        r.dueum_forward = false;
        r.dueum_reverse = true;
    });
    let on_on = rules_with(|r| r.dueum_reverse = true);

    // (설정, 앞 단어, next_chars, 입력, 수락되면 Some(그 뒤 next_chars) / 첫 글자 거절이면 None)
    let cases: [DueumCase; 14] = [
        (on_off, "능력", &['력', '역'], "역사", Some(&['사'])), // C1
        (on_off, "소녀", &['녀', '여'], "여우", Some(&['우'])), // C2
        (on_off, "나라", &['라', '나'], "나비", Some(&['비'])), // C3
        (on_off, "나라", &['라', '나'], "라면", Some(&['면'])), // C4
        (on_off, "나이", &['이'], "리본", None),                // C5
        (on_off, "바나나", &['나'], "라면", None),              // C6
        (off_off, "능력", &['력'], "역사", None),               // C8
        (off_on, "나이", &['이', '리', '니'], "리본", Some(&['본'])), // C10
        (off_on, "바나나", &['나', '라'], "라면", Some(&['면'])), // C11
        (off_on, "능력", &['력'], "역사", None),                // C12
        (off_on, "지역", &['역', '력', '녁'], "역사", Some(&['사'])), // C13
        (on_on, "능력", &['력', '역'], "역사", Some(&['사'])),  // C14
        (on_on, "지역", &['역', '력', '녁'], "역사", Some(&['사'])), // C15
        (on_on, "바나나", &['나', '라'], "라면", Some(&['면'])), // C17
    ];
    for (rules, prev, expected_next, input, outcome) in cases {
        let (mut g, next_chars) = Game::after(&dict, rules, prev);
        assert_eq!(next_chars, expected_next, "{prev}");
        match outcome {
            Some(after) => g.assert_accepted(input, after),
            None => g.assert_rejected(input, RejectReason::WrongStartChar, Some(input)),
        }
    }
}

/// 표 E(한방단어): `늄`·`윰`으로 시작하는 **표준·기초사전 일반어**는 없다.
/// 방언·북한어·우리말샘 전용을 끈 대결에서는 `알루미늄`이 문서대로 한방단어다(E1~E4).
/// 표 E의 전제대로 `새알`이 수락된 뒤의 **둘째 수**로 낸다. 첫 수로 내면 표 J의 J1이다(ADR-0025).
/// 문서의 시작 단어 `참새`는 실제 DB에서 고급 등급이라 시작 단어 후보가 아니다. 그래서 `새`로 끝나는
/// 초급·중급 시작 단어를 실제 사전에서 찾아 쓴다(`Game::after`).
#[test]
fn table_e_aluminium_is_a_dead_end_when_extra_kinds_are_off() {
    let Some(dict) = real_dict() else { return };
    let strict = rules_with(|r| {
        r.allow_dialect = false;
        r.allow_north_korean = false;
        r.allow_archaic = false;
        r.allow_opendict_only = false;
    });
    assert_eq!(allowed_count(&dict, &strict, '늄'), 0);
    assert_eq!(allowed_count(&dict, &strict, '윰'), 0);

    // J1·J3: 시작 단어 `새알` 바로 뒤(첫 수)에는 허용 설정이어도 낼 수 없다. 다른 단어는 수락
    let mut g = Game::with_start(&dict, strict, "새알");
    g.assert_rejected(
        "알루미늄",
        RejectReason::DeadEndOnFirstMove,
        Some("알루미늄"),
    );
    g.assert_accepted("알밤", &['밤']);

    // E1·E2: 허용(기본)이면 둘째 수로는 수락되고, 상대가 잇지 못하면 공격 성공
    let (mut g, next_chars) = Game::after(&dict, strict, "새알");
    assert_eq!(next_chars, ['알']);
    // 수락 이벤트가 한방단어임을 알린다(ADR-0063 — `dead_end: true`)
    assert!(matches!(
        g.submit("알루미늄").as_slice(),
        [Event::WordAccepted { word, next_chars, dead_end: true, .. }]
            if word == "알루미늄" && next_chars == &['늄', '윰']
    ));
    let events = g
        .state
        .apply(&g.dict, Command::Tick { elapsed_ms: 30_000 })
        .unwrap();
    assert!(matches!(
        events.first(),
        Some(Event::AttackHit {
            cause: HitCause::Timeout,
            ..
        })
    ));

    // E3·E4: 금지면 DeadEndWord, 다른 단어는 수락
    let mut no_dead_end = strict;
    no_dead_end.allow_dead_end_words = false;
    let (mut g, _) = Game::after(&dict, no_dead_end, "새알");
    g.assert_rejected("알루미늄", RejectReason::DeadEndWord, Some("알루미늄"));
    g.assert_accepted("알밤", &['밤']);
    // J9: 금지 설정이면 첫 수에서도 사유는 DeadEndWord다
    let mut g = Game::with_start(&dict, no_dead_end, "새알");
    g.assert_rejected("알루미늄", RejectReason::DeadEndWord, Some("알루미늄"));
}

/// 표 E5·E6: 북한어를 끈 대결에서는 `력`으로 시작하는 허용 단어가 없다.
/// 정방향 ON이면 `역`으로 이을 수 있어 한방단어가 아니고(E5), OFF면 한방단어다(E6).
#[test]
fn table_e5_e6_dueum_decides_dead_end_when_north_korean_is_off() {
    let Some(dict) = real_dict() else { return };
    let base = rules_with(|r| {
        r.allow_north_korean = false;
        r.allow_dead_end_words = false;
    });
    assert_eq!(allowed_count(&dict, &base, '력'), 0);
    assert!(allowed_count(&dict, &base, '역') > 0);

    let (_, next_chars) = Game::after(&dict, base, "능력"); // E5: 수락
    assert_eq!(next_chars, ['력', '역']);

    let forward_off = rules_with(|r| {
        r.allow_north_korean = false;
        r.allow_dead_end_words = false;
        r.dueum_forward = false;
    });
    // E6: `능`으로 끝나는 시작 단어 뒤에서 능력을 내면 DeadEndWord
    let graded = dict.graded_words(Difficulty::Intermediate).unwrap();
    let mut game = graded
        .iter()
        .filter(|(w, _)| w.ends_with('능'))
        .find_map(|(w, _)| Game::try_with_start(&dict, forward_off, w))
        .expect("능으로 끝나는 시작 단어");
    game.assert_rejected("능력", RejectReason::DeadEndWord, Some("능력"));
}

/// 표 H-가: `정구지`는 방언으로만 실린 명사다(H1~H3, H7).
#[test]
fn table_h_jeongguji_is_a_dialect_only_noun() {
    let Some(dict) = real_dict() else { return };
    let info = dict
        .lookup("정구지")
        .unwrap()
        .expect("정구지는 사전에 있다");
    assert!(info.nouns.common);
    assert!(info.usage.dialect);
    assert!(!info.usage.general && !info.usage.north_korean && !info.usage.archaic);
    assert!(!info.usage.opendict_only);

    // H1: 방언 ON(기본)
    let mut g = Game::with_start(&dict, RuleOptions::default(), "걱정");
    g.assert_accepted("정구지", &['지']);
    // H2·H3: 방언 OFF
    let dialect_off = rules_with(|r| r.allow_dialect = false);
    let mut g = Game::with_start(&dict, dialect_off, "걱정");
    g.assert_rejected("정구지", RejectReason::ExcludedWordKind, None);
    g.assert_accepted("정원", &['원']);
    // H7: 북한어 OFF, 방언 ON
    let north_off = rules_with(|r| r.allow_north_korean = false);
    let mut g = Game::with_start(&dict, north_off, "걱정");
    g.assert_accepted("정구지", &['지']);
}

/// 표 H-나: `제주도`는 지명, `제갈량`은 인명으로만 실린 표기다(H10, H11, H16).
#[test]
fn table_h_place_is_accepted_and_person_name_is_excluded() {
    let Some(dict) = real_dict() else { return };
    let place = dict
        .lookup("제주도")
        .unwrap()
        .expect("제주도는 사전에 있다");
    assert!(place.nouns.place);
    let person = dict
        .lookup("제갈량")
        .unwrap()
        .expect("제갈량은 사전에 있다");
    assert!(person.nouns.other_proper && !person.nouns.common && !person.nouns.place);

    let mut g = Game::with_start(&dict, RuleOptions::default(), "숙제");
    g.assert_rejected("제갈량", RejectReason::ExcludedWordKind, None); // H11
    g.assert_accepted("제주도", &['도']); // H10
}

/// ADR-0024를 실제 단어로: 첫 글자가 틀렸을 때 인명과 끈 종류의 단어는 싣지 않는다.
#[test]
fn adr_0024_wrong_start_char_hides_excluded_kinds_with_real_words() {
    let Some(dict) = real_dict() else { return };
    // 기본 설정: 인명은 숨기고, 방언(켜져 있음)·지명·명사가 아닌 말은 싣는다
    let mut g = Game::with_start(&dict, RuleOptions::default(), "기차");
    g.assert_rejected("제갈량", RejectReason::WrongStartChar, None);
    g.assert_rejected("정구지", RejectReason::WrongStartChar, Some("정구지"));
    g.assert_rejected("제주도", RejectReason::WrongStartChar, Some("제주도"));
    g.assert_rejected("넉넉하다", RejectReason::WrongStartChar, Some("넉넉하다"));
    // 방언 OFF: 정구지도 숨긴다
    let dialect_off = rules_with(|r| r.allow_dialect = false);
    let mut g = Game::with_start(&dict, dialect_off, "기차");
    g.assert_rejected("정구지", RejectReason::WrongStartChar, None);
    g.assert_rejected("제갈량", RejectReason::WrongStartChar, None);
    g.assert_rejected("제주도", RejectReason::WrongStartChar, Some("제주도"));
}

/// 미리 적어 둔 시간을 차례로 돌려주는 시계.
struct ScriptedClock(VecDeque<u32>);

impl Clock for ScriptedClock {
    fn restart(&mut self) {}
    fn elapsed_ms(&mut self) -> u32 {
        self.0.pop_front().unwrap_or(100)
    }
}

/// `--seed 42`로 실제 사전에서 한 판이 돈다: 시작 단어가 조건에 맞고, 거절 뒤에도 턴이 유지되고, 기권으로 끝난다.
#[test]
fn seed_42_session_runs_on_the_real_dictionary() {
    let Some(dict) = real_dict() else { return };
    let mut out = Vec::new();
    let mut clock = ScriptedClock(VecDeque::new());
    Session::new(&dict, &mut out, true)
        .run(
            MatchConfig::new(42),
            &mut "1\n가\n/모름\n/그만\n".as_bytes(),
            &mut clock,
        )
        .unwrap();
    let output = String::from_utf8(out).unwrap();
    let events: Vec<Event> = output
        .lines()
        .filter(|line| line.starts_with('{'))
        .flat_map(|line| {
            let value: serde_json::Value = serde_json::from_str(line).unwrap();
            serde_json::from_value::<Vec<Event>>(value["events"].clone()).unwrap()
        })
        .collect();

    let Some(Event::MatchStarted {
        start_word,
        next_chars,
        ..
    }) = events.first()
    else {
        panic!("{events:?}")
    };
    // 시작 단어(ADR-0018): 초급·중급의 일반어 일반 명사, 허용 목록 없이도 안전, 이을 단어 100개 이상
    let info = dict.lookup(start_word).unwrap().unwrap();
    assert!(info.nouns.common && info.usage.general && info.safe_without_allowlist);
    assert!(matches!(
        info.difficulty,
        Some(Difficulty::Beginner | Difficulty::Intermediate)
    ));
    let rules = RuleOptions::default();
    let continuations: u32 = next_chars
        .iter()
        .map(|c| allowed_count(&dict, &rules, *c))
        .sum();
    assert!(continuations >= 100, "{start_word}: {continuations}");

    let reasons: Vec<RejectReason> = events
        .iter()
        .filter_map(|e| match e {
            Event::WordRejected { reason, .. } => Some(*reason),
            _ => None,
        })
        .collect();
    assert_eq!(
        reasons,
        [RejectReason::InvalidInput, RejectReason::TooShort]
    );
    assert!(events.iter().any(|e| matches!(
        e,
        Event::AttackHit {
            cause: HitCause::GaveUp,
            ..
        }
    )));
    assert!(matches!(events.last(), Some(Event::MatchEnded { .. })));
}

// ---------------------------------------------------------------------------------------------
// 지금 실제 DB에서 문서의 가정과 다르게 판정되는 것 (2026-12-04 확인, 보고됨).
// 문서의 기대를 그대로 단언하므로 지금은 실패한다 → `#[ignore]`.
// ---------------------------------------------------------------------------------------------

/// 표 E의 가정 "`늄`·`윰`으로 시작하는 허용 단어는 없다"는 **기본 설정에서** 맞지 않는다:
/// 우리말샘에 `늄남비` 등 북한어 7개, `윰라대왕`(방언)·`윰차`(우리말샘 전용)가 있다.
#[test]
#[ignore = "실제 DB가 문서 가정과 다르다: 기본 설정에서 늄·윰으로 시작하는 허용 단어가 있다"]
fn doc_assumption_no_allowed_word_starts_with_nyum_or_yum_by_default() {
    let Some(dict) = real_dict() else { return };
    let rules = RuleOptions::default();
    assert_eq!(allowed_count(&dict, &rules, '늄'), 0);
    assert_eq!(allowed_count(&dict, &rules, '윰'), 0);
    let no_dead_end = rules_with(|r| r.allow_dead_end_words = false);
    let mut g = Game::with_start(&dict, no_dead_end, "새알");
    g.assert_rejected("알루미늄", RejectReason::DeadEndWord, Some("알루미늄")); // E3
}

/// 표 C7: `력사`는 "사전에 없는 말"이라고 가정했지만 우리말샘에 북한어 명사로 실려 있다.
/// 기본 설정(북한어 ON)에서는 수락된다.
#[test]
#[ignore = "실제 DB가 문서 가정과 다르다: 력사는 북한어 명사로 등재돼 있다"]
fn doc_assumption_c7_ryeoksa_is_not_in_the_dictionary() {
    let Some(dict) = real_dict() else { return };
    assert_eq!(dict.lookup("력사").unwrap(), None);
    let (mut g, _) = Game::after(&dict, RuleOptions::default(), "능력");
    g.assert_rejected("력사", RejectReason::NotInDictionary, None);
}

/// 표 E6의 가정 "`력`으로 시작하는 허용 단어가 없다"는 **기본 설정에서** 맞지 않는다(북한어 명사가 있다).
#[test]
#[ignore = "실제 DB가 문서 가정과 다르다: 기본 설정에서 력으로 시작하는 허용 단어(북한어)가 있다"]
fn doc_assumption_e6_no_allowed_word_starts_with_ryeok_by_default() {
    let Some(dict) = real_dict() else { return };
    assert_eq!(allowed_count(&dict, &RuleOptions::default(), '력'), 0);
}

/// 표 C16: `요리`는 금지 카테고리가 아닌 일반 명사다. 예전 DB에서는 안전 프리셋 카테고리에 걸려
/// `#[ignore]`였고, v4 DB에서 문서대로 판정돼 다시 켰다(2026-12-04).
#[test]
fn doc_assumption_c16_yori_is_an_allowed_noun() {
    let Some(dict) = real_dict() else { return };
    let on_on = rules_with(|r| r.dueum_reverse = true);
    let (mut g, next_chars) = Game::after(&dict, on_on, "요리");
    assert_eq!(next_chars, ['리', '이']);
    g.assert_accepted("이불", &['불']);
}
