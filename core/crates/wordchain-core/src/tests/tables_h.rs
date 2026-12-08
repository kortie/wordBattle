//! 예시 표 H(단어 종류 설정, 고유명사, 품사).

use super::*;
use crate::test_support::{dialect_noun, general_noun, person_name, place_noun, start_word_noun};
use crate::{NounKinds, RuleOptions, UsageKinds, WordInfo};

fn rules(edit: impl Fn(&mut RuleOptions)) -> RuleOptions {
    let mut rules = RuleOptions::default();
    edit(&mut rules);
    rules
}

/// 시작 단어 `start` 뒤에 현재 플레이어가 `word`를 냈을 때의 응답.
fn judge(dict: &FakeDictionary, rules: RuleOptions, start: &str, word: &str) -> Vec<Event> {
    let mut cfg = config();
    cfg.rules = rules;
    let mut g = Game::start(dict, &cfg, P0, start);
    let before = g.timer();
    let events = g.submit(P0, word);
    if matches!(events.as_slice(), [Event::WordRejected { .. }]) {
        assert_eq!(g.timer(), before, "거절돼도 턴 유지, 타이머 이어짐");
    }
    events
}

fn kind_dict() -> FakeDictionary {
    FakeDictionary::new()
        .with_start_word("걱정")
        .with_start_word("숙제")
        // `가방`·`다리`: 첫 수로 내는 가상의 말(`정가가`·`제다다` 등)이 한방단어가 아니게 — ADR-0025
        .with_nouns(["정원", "원숭이", "지구", "도시", "제비", "가방", "다리"])
        .with_word("정구지", dialect_noun())
        .with_word("제주도", place_noun())
        .with_word("제갈량", person_name())
}

fn usage(edit: impl Fn(&mut UsageKinds)) -> WordInfo {
    let mut info = general_noun();
    info.usage = UsageKinds::default();
    edit(&mut info.usage);
    info
}

fn nouns(common: bool, place: bool, other_proper: bool) -> WordInfo {
    let mut info = general_noun();
    info.nouns = NounKinds {
        common,
        place,
        other_proper,
    };
    info
}

// ───────────── H-가 ─────────────

#[test]
fn h1_h2_h3_dialect_switch() {
    let dict = kind_dict();
    let on = RuleOptions::default();
    let off = rules(|r| r.allow_dialect = false);
    // H1
    assert_eq!(
        judge(&dict, on, "걱정", "정구지"),
        accepted(P0, "정구지", &['지'])
    );
    // H2
    assert_eq!(
        judge(&dict, off, "걱정", "정구지"),
        rejected(P0, RejectReason::ExcludedWordKind, None)
    );
    // H3
    assert_eq!(
        judge(&dict, off, "걱정", "정원"),
        accepted(P0, "정원", &['원'])
    );
}

#[test]
fn h4_general_and_dialect_senses_together_are_allowed() {
    let dict = kind_dict().with_word(
        "정가가",
        usage(|u| {
            u.general = true;
            u.dialect = true;
        }),
    );
    let off = rules(|r| r.allow_dialect = false);
    assert!(is_accepted(&judge(&dict, off, "걱정", "정가가")));
}

#[test]
fn h5_h6_dialect_with_banned_category() {
    let mut info = dialect_noun();
    info.categories = FakeDictionary::new().category("profanity");
    let dict = kind_dict().with_word("정다다", info);
    // H5 방언 ON → 금지 카테고리
    assert_eq!(
        judge(&dict, RuleOptions::default(), "걱정", "정다다"),
        rejected(P0, RejectReason::BannedCategory, None)
    );
    // H6 방언 OFF → 판정 순서상 앞
    assert_eq!(
        judge(&dict, rules(|r| r.allow_dialect = false), "걱정", "정다다"),
        rejected(P0, RejectReason::ExcludedWordKind, None)
    );
}

#[test]
fn h7_kind_switches_are_independent() {
    let off_others = rules(|r| {
        r.allow_north_korean = false;
        r.allow_archaic = false;
        r.allow_opendict_only = false;
    });
    assert!(is_accepted(&judge(
        &kind_dict(),
        off_others,
        "걱정",
        "정구지"
    )));
}

#[test]
fn h8_h9_kind_switch_is_reflected_in_continuation_count() {
    // `구`로 이을 단어가 방언뿐이다.
    let dict = FakeDictionary::new()
        .with_start_word("걱정")
        .with_nouns(["정구", "정원", "원숭이"])
        .with_word("구가가", dialect_noun());
    // H8 방언 OFF + 한방단어 금지
    let strict = rules(|r| {
        r.allow_dialect = false;
        r.allow_dead_end_words = false;
    });
    assert_eq!(
        judge(&dict, strict, "걱정", "정구"),
        rejected(P0, RejectReason::DeadEndWord, Some("정구"))
    );
    // H9 방언 ON + 한방단어 금지
    let lenient = rules(|r| r.allow_dead_end_words = false);
    assert!(is_accepted(&judge(&dict, lenient, "걱정", "정구")));
}

/// 종류 스위치 4개를 번호로 다룬다: 0 방언, 1 북한어, 2 옛말, 3 우리말샘 전용.
fn set_switch(rules: &mut RuleOptions, index: usize, value: bool) {
    match index {
        0 => rules.allow_dialect = value,
        1 => rules.allow_north_korean = value,
        2 => rules.allow_archaic = value,
        _ => rules.allow_opendict_only = value,
    }
}

fn set_usage(usage: &mut UsageKinds, index: usize) {
    match index {
        0 => usage.dialect = true,
        1 => usage.north_korean = true,
        2 => usage.archaic = true,
        _ => usage.opendict_only = true,
    }
}

#[test]
fn north_korean_archaic_and_opendict_only_switches_work_like_dialect() {
    for index in 0..4 {
        let dict = kind_dict().with_word("정가가", usage(|u| set_usage(u, index)));
        // 기본(ON): 수락
        assert!(
            is_accepted(&judge(&dict, RuleOptions::default(), "걱정", "정가가")),
            "종류 {index} ON"
        );
        // 그 종류만 OFF: 거절, 일반어는 영향 없음
        let only_off = rules(|r| set_switch(r, index, false));
        assert_eq!(
            judge(&dict, only_off, "걱정", "정가가"),
            rejected(P0, RejectReason::ExcludedWordKind, None),
            "종류 {index} OFF"
        );
        assert!(is_accepted(&judge(&dict, only_off, "걱정", "정원")));
        // 다른 종류를 전부 꺼도 이 종류가 켜져 있으면 수락
        let only_on = rules(|r| {
            for other in 0..4 {
                set_switch(r, other, other == index);
            }
        });
        assert!(
            is_accepted(&judge(&dict, only_on, "걱정", "정가가")),
            "종류 {index}만 ON"
        );
    }
}

// ───────────── H-나 ─────────────

#[test]
fn h10_place_name_is_accepted() {
    assert_eq!(
        judge(&kind_dict(), RuleOptions::default(), "숙제", "제주도"),
        accepted(P0, "제주도", &['도'])
    );
}

#[test]
fn h11_h12_person_and_book_names_are_excluded() {
    let dict = kind_dict().with_word("제가가", person_name());
    for word in ["제갈량", "제가가"] {
        assert_eq!(
            judge(&dict, RuleOptions::default(), "숙제", word),
            rejected(P0, RejectReason::ExcludedWordKind, None)
        );
    }
}

#[test]
fn h13_h14_mixed_senses_with_a_playable_one_are_accepted() {
    let dict = kind_dict()
        .with_word("제가가", nouns(true, false, true)) // H13 일반 명사 + 인명
        .with_word("제다다", nouns(false, true, true)); // H14 지명 + 인명
    for word in ["제가가", "제다다"] {
        assert!(
            is_accepted(&judge(&dict, RuleOptions::default(), "숙제", word)),
            "{word}"
        );
    }
}

#[test]
fn h15_safety_filter_applies_to_place_names() {
    let mut info = place_noun();
    info.categories = FakeDictionary::new().category("violence");
    let dict = kind_dict().with_word("제가가", info);
    assert_eq!(
        judge(&dict, RuleOptions::default(), "숙제", "제가가"),
        rejected(P0, RejectReason::BannedCategory, None)
    );
}

#[test]
fn h16_place_names_follow_the_same_order() {
    // 숙제 → 제주도 → 도시 → … 다시 `제`로 돌아와 제주도를 내면 AlreadyUsed
    let dict = kind_dict().with_noun("시제");
    let mut g = Game::start(&dict, &config(), P0, "숙제");
    assert!(is_accepted(&g.submit(P0, "제주도")));
    assert!(is_accepted(&g.submit(P1, "도시")));
    assert!(is_accepted(&g.submit(P0, "시제")));
    assert_eq!(
        g.submit(P1, "제주도"),
        rejected(P1, RejectReason::AlreadyUsed, Some("제주도"))
    );
}

#[test]
fn h17_person_sense_plus_disabled_dialect_noun_sense() {
    // 인명 뜻과 방언 명사 뜻만 있는 표기
    let mut info = dialect_noun();
    info.nouns.other_proper = true;
    let dict = kind_dict().with_word("제가가", info);
    assert_eq!(
        judge(&dict, rules(|r| r.allow_dialect = false), "숙제", "제가가"),
        rejected(P0, RejectReason::ExcludedWordKind, None)
    );
    assert!(is_accepted(&judge(
        &dict,
        RuleOptions::default(),
        "숙제",
        "제가가"
    )));
}

// ───────────── H-다 ─────────────

#[test]
fn h18_h20_compound_pos_and_noun_with_dependent_noun_are_nouns() {
    // 사전이 복합 품사(관·명 등)와 "명사 + 의존 명사"를 `common`으로 알려 준다(architecture §5.6 D2).
    let dict = kind_dict().with_word("제가가", nouns(true, false, false));
    assert!(is_accepted(&judge(
        &dict,
        RuleOptions::default(),
        "숙제",
        "제가가"
    )));
}

#[test]
fn h19_dependent_noun_only_is_not_a_noun() {
    // 의존 명사 뜻만 있는 표기: 어느 명사 종류도 켜지지 않는다.
    let dict = kind_dict().with_word("제가가", nouns(false, false, false));
    assert_eq!(
        judge(&dict, RuleOptions::default(), "숙제", "제가가"),
        rejected(P0, RejectReason::NotNoun, Some("제가가"))
    );
}

#[test]
fn h21_non_noun_plus_person_sense_is_excluded_not_not_noun() {
    let dict = kind_dict().with_word("제가가", person_name());
    assert_eq!(
        reject_reason(&judge(&dict, RuleOptions::default(), "숙제", "제가가")),
        RejectReason::ExcludedWordKind
    );
}

#[test]
fn start_word_helper_is_a_general_common_noun() {
    let info = start_word_noun();
    assert!(info.nouns.common && info.usage.general && info.sources.krdict);
}
