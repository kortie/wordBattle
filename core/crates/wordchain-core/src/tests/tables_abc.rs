//! 예시 표 A(기본 흐름·정규화), B(판정 순서), C(두음법칙).

use super::*;
use crate::test_support::{dialect_noun, start_word_noun};
use crate::RuleOptions;

fn after_a1() -> Game {
    Game::start(&base_dict(), &config(), P0, "기차")
}

// ───────────── 표 A ─────────────

#[test]
fn a1_match_started() {
    let g = after_a1();
    assert_eq!(
        g.started,
        Event::MatchStarted {
            first_player: P0,
            start_word: "기차".into(),
            next_chars: vec!['차'],
            hits_to_win: 3,
        }
    );
    assert_eq!(g.current(), P0);
}

#[test]
fn a2_a3_basic_chain() {
    let mut g = after_a1();
    assert_eq!(g.submit(P0, "차표"), accepted(P0, "차표", &['표']));
    assert_eq!(g.current(), P1);
    assert_eq!(g.submit(P1, "표지"), accepted(P1, "표지", &['지']));
    assert_eq!(g.current(), P0);
}

#[test]
fn a4_inner_space_is_removed() {
    assert_eq!(
        after_a1().submit(P0, "차 표"),
        accepted(P0, "차표", &['표'])
    );
}

#[test]
fn a5_surrounding_whitespace_is_removed() {
    assert_eq!(
        after_a1().submit(P0, "  차표\t"),
        accepted(P0, "차표", &['표'])
    );
    // 전각 공백도 공백이다.
    assert_eq!(
        after_a1().submit(P0, "\u{3000}차\u{3000}표"),
        accepted(P0, "차표", &['표'])
    );
}

#[test]
fn a6_nfd_input_is_composed() {
    // 차(ᄎ+ᅡ) 표(ᄑ+ᅭ) — 자모가 분리된 입력
    let nfd = "\u{110E}\u{1161}\u{1111}\u{116D}";
    assert_eq!(after_a1().submit(P0, nfd), accepted(P0, "차표", &['표']));
}

#[test]
fn a7_a8_a9_invalid_input() {
    for input in ["차표1", "ㅊ표", "cha", "차표!", "차-표"] {
        assert_eq!(
            after_a1().submit(P0, input),
            rejected(P0, RejectReason::InvalidInput, None),
            "입력: {input}"
        );
    }
}

#[test]
fn a10_a11_too_short() {
    for input in ["차", "  ", "", "\t"] {
        assert_eq!(
            after_a1().submit(P0, input),
            rejected(P0, RejectReason::TooShort, None),
            "입력: {input:?}"
        );
    }
}

// ───────────── 표 B ─────────────

/// 앞 단어 `기차`(허용 첫 글자 `[차]`), 사용 단어 `{기차, 사과}`, 금지어 `{차표, 사탕, 차꾸꾸}`, P0의 턴.
fn table_b_game(rules: RuleOptions, extra_banned: &[&str]) -> Game {
    let dict = base_dict()
        .with_start_word("사과")
        // `자리`: 시작 단어 `사과` 뒤에 한방단어가 아닌 이을 단어(`과자`)가 있게 — ADR-0025
        .with_nouns(["과자", "자리"])
        // B9: 금지 카테고리 명사 (가상의 말)
        .with_categorized_noun("차가가", "violence")
        // B10: 금지 카테고리 + 한방단어 (`늄`·`윰`으로 시작하는 단어 없음)
        .with_categorized_noun("차가늄", "violence")
        // B12·B13: 방언으로만 실린 명사
        .with_word("차다다", {
            let mut info = dialect_noun();
            info.categories = FakeDictionary::new().category("violence");
            info
        })
        .with_word("차도도", dialect_noun());
    let mut cfg = config();
    cfg.rules = rules;
    cfg.banned_words = ["차표", "사탕", "차꾸꾸"]
        .iter()
        .chain(extra_banned)
        .map(|w| w.to_string())
        .collect();
    // 1라운드 시작 단어 `사과`, 선공 P0 → P0이 턴을 포기 → 2라운드 시작 단어 `기차`, 선공 P0
    let mut g = Game::start(&dict, &cfg, P0, "사과");
    let events = g.give_up(P0);
    let (first, word, round) =
        expect_hit_then_reset(&events, &attack(P1, P0, [0, 1], HitCause::GaveUp));
    assert_eq!((first, word.as_str(), round), (P0, "기차", 2));
    g
}

#[test]
fn b1_to_b11_first_matching_reason_only() {
    for allow_dead_end in [true, false] {
        let rules = RuleOptions {
            allow_dead_end_words: allow_dead_end,
            ..RuleOptions::default()
        };
        let mut g = table_b_game(rules, &[]);
        let before = g.state.clone();
        g.tick(2_500);
        let timer = g.timer();

        // B1 한글 아님 + 짧음
        assert_eq!(
            g.submit(P0, "1"),
            rejected(P0, RejectReason::InvalidInput, None)
        );
        // B2 짧음 + 첫 글자 다름
        assert_eq!(
            g.submit(P0, "사"),
            rejected(P0, RejectReason::TooShort, None)
        );
        // B3 첫 글자 다름 + 이미 쓴 단어 (사전에 있고 금지에 걸리지 않으므로 단어를 싣는다)
        assert_eq!(
            g.submit(P0, "사과"),
            rejected(P0, RejectReason::WrongStartChar, Some("사과"))
        );
        // B4 첫 글자 다름 + 금지어 (금지어이므로 단어를 싣지 않는다 — ADR-0020)
        assert_eq!(
            g.submit(P0, "사탕"),
            rejected(P0, RejectReason::WrongStartChar, None)
        );
        // B5 금지어(사전에 있음)
        assert_eq!(
            g.submit(P0, "차표"),
            rejected(P0, RejectReason::BannedWord, None)
        );
        // B6 금지어 + 사전에 없음
        assert_eq!(
            g.submit(P0, "차꾸꾸"),
            rejected(P0, RejectReason::BannedWord, None)
        );
        // B7 사전에 없음
        assert_eq!(
            g.submit(P0, "차삐삐"),
            rejected(P0, RejectReason::NotInDictionary, None)
        );
        // B8 사전에 있으나 명사 아님
        assert_eq!(
            g.submit(P0, "차갑다"),
            rejected(P0, RejectReason::NotNoun, Some("차갑다"))
        );
        // B9 금지 카테고리 명사
        assert_eq!(
            g.submit(P0, "차가가"),
            rejected(P0, RejectReason::BannedCategory, None)
        );
        // B10 (한방단어 금지 설정이어도) 금지 카테고리가 DeadEndWord보다 앞
        assert_eq!(
            g.submit(P0, "차가늄"),
            rejected(P0, RejectReason::BannedCategory, None)
        );
        // 이미 쓴 단어(시작 단어)
        assert_eq!(
            g.submit(P0, "기차"),
            rejected(P0, RejectReason::WrongStartChar, Some("기차"))
        );

        // 거절은 상태를 바꾸지 않았다: 턴·타이머 그대로
        assert_eq!(g.timer(), timer);
        let mut expected = before.clone();
        expected
            .apply(&g.dict, Command::Tick { elapsed_ms: 2_500 })
            .unwrap();
        assert_eq!(g.state, expected);

        // B11 올바른 단어
        assert_eq!(g.submit(P0, "차고"), accepted(P0, "차고", &['고']));
    }
}

#[test]
fn b12_excluded_word_kind_comes_before_banned_category() {
    let rules = RuleOptions {
        allow_dialect: false,
        ..RuleOptions::default()
    };
    let mut g = table_b_game(rules, &[]);
    assert_eq!(
        g.submit(P0, "차다다"),
        rejected(P0, RejectReason::ExcludedWordKind, None)
    );
    // 방언을 켜면 같은 단어는 금지 카테고리로 거절된다.
    let mut g = table_b_game(RuleOptions::default(), &[]);
    assert_eq!(
        g.submit(P0, "차다다"),
        rejected(P0, RejectReason::BannedCategory, None)
    );
}

#[test]
fn b13_banned_word_comes_before_excluded_word_kind() {
    let rules = RuleOptions {
        allow_dialect: false,
        ..RuleOptions::default()
    };
    let mut g = table_b_game(rules, &["차도도"]);
    assert_eq!(
        g.submit(P0, "차도도"),
        rejected(P0, RejectReason::BannedWord, None)
    );
    let mut g = table_b_game(rules, &[]);
    assert_eq!(
        g.submit(P0, "차도도"),
        rejected(P0, RejectReason::ExcludedWordKind, None)
    );
}

/// 거절 사유 11종이 판정 순서대로 하나씩 벗겨지는지: 한 단어가 걸리는 조건을 앞에서부터 하나씩 없앤다.
#[test]
fn eleven_reasons_in_order() {
    assert_eq!(
        RejectReason::ALL,
        [
            RejectReason::InvalidInput,
            RejectReason::TooShort,
            RejectReason::WrongStartChar,
            RejectReason::AlreadyUsed,
            RejectReason::BannedWord,
            RejectReason::NotInDictionary,
            RejectReason::NotNoun,
            RejectReason::ExcludedWordKind,
            RejectReason::BannedCategory,
            RejectReason::DeadEndWord,
            RejectReason::DeadEndOnFirstMove,
        ]
    );

    // 각 단계의 (사전, 설정, 입력) → 기대 사유
    let violence = FakeDictionary::new().category("violence");
    let strict = RuleOptions {
        allow_dead_end_words: false,
        allow_dialect: false,
        ..RuleOptions::default()
    };
    let judge = |dict: FakeDictionary, banned: &[&str], input: &str| {
        let mut cfg = config();
        cfg.rules = strict;
        cfg.banned_words = banned.iter().map(|w| w.to_string()).collect();
        let mut g = Game::start(&dict, &cfg, P0, "기차");
        g.submit(P0, input)
    };
    let dict = || base_dict();

    // 1. 한글 아님 (+ 나머지 전부)
    assert_eq!(
        reject_reason(&judge(dict(), &[], "차1")),
        RejectReason::InvalidInput
    );
    // 2. 짧음 + 첫 글자 다름
    assert_eq!(
        reject_reason(&judge(dict(), &[], "늄")),
        RejectReason::TooShort
    );
    // 3. 첫 글자 다름 + 금지어 (첫 글자 다름 + 이미 씀은 B3)
    assert_eq!(
        judge(dict(), &["사탕"], "사탕"),
        rejected(P0, RejectReason::WrongStartChar, None)
    );
    // 4. 이미 씀 + 금지어 → 금지어는 시작 단어가 될 수 없으므로 수락된 단어로 확인한다.
    {
        let mut g = Game::start(&dict().with_noun("고차"), &config(), P0, "기차");
        assert!(is_accepted(&g.submit(P0, "차고")));
        assert!(is_accepted(&g.submit(P1, "고차")));
        assert_eq!(
            g.submit(P0, "차고"),
            rejected(P0, RejectReason::AlreadyUsed, Some("차고"))
        );
    }
    // 5. 금지어 + 사전에 없음
    assert_eq!(
        judge(dict(), &["차늄"], "차늄"),
        rejected(P0, RejectReason::BannedWord, None)
    );
    // 6. 사전에 없음
    assert_eq!(
        judge(dict(), &[], "차늄"),
        rejected(P0, RejectReason::NotInDictionary, None)
    );
    // 7. 명사 아님 + 금지 카테고리 + 한방단어
    let mut bad_non_noun = non_noun();
    bad_non_noun.categories = violence;
    assert_eq!(
        judge(dict().with_word("차늄", bad_non_noun), &[], "차늄"),
        rejected(P0, RejectReason::NotNoun, None)
    );
    // 8. 끈 종류(방언) + 금지 카테고리 + 한방단어
    let mut bad_dialect = dialect_noun();
    bad_dialect.categories = violence;
    assert_eq!(
        judge(dict().with_word("차늄", bad_dialect), &[], "차늄"),
        rejected(P0, RejectReason::ExcludedWordKind, None)
    );
    // 9. 금지 카테고리 + 한방단어
    assert_eq!(
        judge(
            dict().with_categorized_noun("차늄", "violence"),
            &[],
            "차늄"
        ),
        rejected(P0, RejectReason::BannedCategory, None)
    );
    // 10. 한방단어
    assert_eq!(
        judge(dict().with_noun("차늄"), &[], "차늄"),
        rejected(P0, RejectReason::DeadEndWord, Some("차늄"))
    );
    // 0. 아무것도 걸리지 않음
    assert!(is_accepted(&judge(dict(), &[], "차고")));
}

// ───────────── 표 C ─────────────

enum Expect {
    Accept,
    Reject(RejectReason),
}

fn dueum_dict() -> FakeDictionary {
    FakeDictionary::new().with_nouns([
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
        "기차",
        "차표",
        "지역",
        "요리",
        "이불",
    ])
}

/// "앞 단어"가 수락된 직후 상대가 "입력"을 낸다.
fn check_c(
    row: &str,
    forward: bool,
    reverse: bool,
    prev: &str,
    next_chars: &[char],
    input: &str,
    expect: Expect,
) {
    // 앞 단어를 낼 수 있게, 앞 단어의 첫 글자로 끝나는 가상의 시작 단어를 둔다.
    let first = prev.chars().next().unwrap();
    let start = format!("가{first}");
    // 앞 단어는 라운드의 첫 수이므로 한방단어가 아니어야 한다(ADR-0025): 앞 단어의 끝글자로
    // 시작하는 가상의 말을 하나 둔다. 표 C의 입력 단어가 아니므로 기대 결과는 바뀌지 않는다.
    let last = prev.chars().last().unwrap();
    let dict = dueum_dict()
        .with_word(&start, start_word_noun())
        .with_filler_nouns(last, 1);
    let mut cfg = config();
    cfg.rules.dueum_forward = forward;
    cfg.rules.dueum_reverse = reverse;
    let mut g = Game::try_start(&dict, &cfg).unwrap();
    assert_eq!(g.start_word(), start, "{row}");
    let p = g.current();
    assert_eq!(g.submit(p, prev), accepted(p, prev, next_chars), "{row}");
    let q = p.opponent();
    let events = g.submit(q, input);
    match expect {
        Expect::Accept => assert!(is_accepted(&events), "{row}: {events:?}"),
        Expect::Reject(reason) => {
            assert_eq!(reject_reason(&events), reason, "{row}");
            assert_eq!(g.current(), q, "{row}: 거절돼도 턴 유지");
        }
    }
}

#[test]
fn c1_to_c18_dueum_rule_combinations() {
    use Expect::{Accept, Reject};
    use RejectReason::{NotInDictionary, WrongStartChar};
    let (on, off) = (true, false);

    check_c("C1", on, off, "능력", &['력', '역'], "역사", Accept);
    check_c("C2", on, off, "소녀", &['녀', '여'], "여우", Accept);
    check_c("C3", on, off, "나라", &['라', '나'], "나비", Accept);
    check_c("C4", on, off, "나라", &['라', '나'], "라면", Accept);
    check_c(
        "C5",
        on,
        off,
        "나이",
        &['이'],
        "리본",
        Reject(WrongStartChar),
    );
    check_c(
        "C6",
        on,
        off,
        "바나나",
        &['나'],
        "라면",
        Reject(WrongStartChar),
    );
    check_c(
        "C7",
        on,
        off,
        "능력",
        &['력', '역'],
        "력사",
        Reject(NotInDictionary),
    );
    check_c(
        "C8",
        off,
        off,
        "능력",
        &['력'],
        "역사",
        Reject(WrongStartChar),
    );
    check_c("C9", off, off, "기차", &['차'], "차표", Accept);
    check_c("C10", off, on, "나이", &['이', '리', '니'], "리본", Accept);
    check_c("C11", off, on, "바나나", &['나', '라'], "라면", Accept);
    check_c(
        "C12",
        off,
        on,
        "능력",
        &['력'],
        "역사",
        Reject(WrongStartChar),
    );
    check_c("C13", off, on, "지역", &['역', '력', '녁'], "역사", Accept);
    check_c("C14", on, on, "능력", &['력', '역'], "역사", Accept);
    check_c("C15", on, on, "지역", &['역', '력', '녁'], "역사", Accept);
    check_c("C16", on, on, "요리", &['리', '이'], "이불", Accept);
    check_c("C17", on, on, "바나나", &['나', '라'], "라면", Accept);
    check_c("C18", on, on, "기차", &['차'], "차표", Accept);
}

#[test]
fn dueum_applies_to_start_word_too() {
    // 시작 단어 `능력`의 끝글자에도 같은 규칙을 적용한다.
    let dict = FakeDictionary::new()
        .with_start_word("능력")
        .with_nouns(["역사", "사과"]);
    let g = Game::try_start(&dict, &config()).unwrap();
    assert!(matches!(
        &g.started,
        Event::MatchStarted { start_word, next_chars, .. }
            if start_word == "능력" && next_chars == &vec!['력', '역']
    ));
}
