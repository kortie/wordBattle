//! 단어 비표시(ADR-0020, `docs/architecture.md` §6.3 "단어를 싣는 조건", `docs/ffi-contract.md` §5.3).
//!
//! 금지어·금지 카테고리 단어·사전에 없는 말은 **어떤 사유로 거절돼도** `word`가 `None`이어야 한다.
//! 이번 대결에서 끈 종류의 단어와 지명이 아닌 고유명사(인명 등)도 마찬가지다(ADR-0024, 2026-12-04 사용자 결정):
//! 명사 뜻이 있는데 `kind_allowed`가 거짓이면 `WrongStartChar`에서도 싣지 않는다.

use super::*;
use crate::test_support::{dialect_noun, person_name, place_noun};
use crate::{CategoryId, UsageKinds, WordInfo};

/// 어휘 구분 하나로만 실린 일반 명사(방언·북한어·옛말·우리말샘 전용).
fn noun_with_usage(usage: UsageKinds) -> WordInfo {
    let mut info = dialect_noun();
    info.usage = usage;
    info
}

fn dict() -> FakeDictionary {
    let categories = FakeDictionary::new();
    let mut bad_non_noun = non_noun();
    bad_non_noun.categories = categories.category("profanity");
    let mut extra_non_noun = non_noun();
    extra_non_noun.categories = categories.category("religion");
    base_dict()
        // 금지 카테고리(안전 프리셋) 명사: 첫 글자가 맞는 것과 틀린 것
        .with_categorized_noun("차가가", "profanity")
        .with_categorized_noun("사가가", "sexual")
        // 추가 금지 카테고리 명사
        .with_categorized_noun("사다다", "religion")
        // 금지 카테고리이면서 명사가 아닌 말
        .with_word("차거거", bad_non_noun)
        .with_word("차더더", extra_non_noun)
        .with_word("사거거", bad_non_noun)
        // 끈 종류·인명
        .with_word("차도도", dialect_noun())
        .with_word("차모모", person_name())
        .with_word("사모모", person_name())
        .with_word("사도도", dialect_noun())
        // 첫 글자가 틀린, 명사가 아닌 보통 말과 지명
        .with_word("사랑하다", non_noun())
        .with_word("사모아", place_noun())
}

fn game(dead_end_allowed: bool) -> Game {
    let mut cfg = config();
    cfg.banned_words = vec![
        "차표".into(),
        "사탕".into(),
        "차꾸꾸".into(),
        "사꾸꾸".into(),
    ];
    cfg.banned_categories = vec![CategoryId::new("religion")];
    cfg.rules.allow_dialect = false;
    cfg.rules.allow_dead_end_words = dead_end_allowed;
    Game::start(&dict(), &cfg, P0, "기차")
}

#[test]
fn invalid_input_and_too_short_never_carry_a_word() {
    let mut g = game(true);
    for input in ["차표1", "cha", "ㅊ", "차", "", "사"] {
        match g.submit(P0, input).as_slice() {
            [Event::WordRejected { word, reason, .. }] => {
                assert!(matches!(
                    reason,
                    RejectReason::InvalidInput | RejectReason::TooShort
                ));
                assert_eq!(*word, None, "{input}");
            }
            other => panic!("{other:?}"),
        }
    }
}

#[test]
fn wrong_start_char_carries_the_word_only_when_it_is_safe_to_show() {
    let mut g = game(true);
    let wrong = |g: &mut Game, input: &str, word: Option<&str>| {
        assert_eq!(
            g.submit(P0, input),
            rejected(P0, RejectReason::WrongStartChar, word),
            "{input}"
        );
    };
    // 사전에 있고 금지에 걸리지 않는다 → 싣는다
    wrong(&mut g, "사과", Some("사과"));
    wrong(&mut g, " 사 과 ", Some("사과"));
    // 금지어(사전에 있음 / 없음)
    wrong(&mut g, "사탕", None);
    wrong(&mut g, "사꾸꾸", None);
    // 사전에 없는 말
    wrong(&mut g, "사삐삐", None);
    // 금지 카테고리(안전 프리셋 / 추가 카테고리)
    wrong(&mut g, "사가가", None);
    wrong(&mut g, "사다다", None);
    // 금지 카테고리이면서 명사가 아닌 말
    wrong(&mut g, "사거거", None);
    // ADR-0024: 끈 종류(방언)·지명이 아닌 고유명사(인명) → 싣지 않는다
    wrong(&mut g, "사도도", None);
    wrong(&mut g, "사모모", None);
    // 명사가 아닌 보통 말, 지명은 지금처럼 싣는다
    wrong(&mut g, "사랑하다", Some("사랑하다"));
    wrong(&mut g, "사모아", Some("사모아"));
}

/// ADR-0024: 종류 스위치 4개 각각 — 켜져 있으면 싣고, 끄면 싣지 않는다.
#[test]
fn wrong_start_char_hides_each_word_kind_only_while_it_is_switched_off() {
    let d = UsageKinds::default();
    let kinds = [
        ("사방방", UsageKinds { dialect: true, ..d }),
        (
            "사북북",
            UsageKinds {
                north_korean: true,
                ..d
            },
        ),
        ("사옛옛", UsageKinds { archaic: true, ..d }),
        (
            "사샘샘",
            UsageKinds {
                opendict_only: true,
                ..d
            },
        ),
    ];
    let mut dict = base_dict();
    for (word, usage) in kinds {
        dict = dict.with_word(word, noun_with_usage(usage));
    }
    // 여러 종류의 뜻이 있는 표기: 하나라도 켜져 있으면 낼 수 있는 단어다
    let mixed = UsageKinds {
        dialect: true,
        north_korean: true,
        ..d
    };
    dict = dict.with_word("사섞섞", noun_with_usage(mixed));

    // 기본 설정(모두 허용): 전부 싣는다
    let mut g = Game::start(&dict, &config(), P0, "기차");
    for word in ["사방방", "사북북", "사옛옛", "사샘샘", "사섞섞"] {
        assert_eq!(
            g.submit(P0, word),
            rejected(P0, RejectReason::WrongStartChar, Some(word)),
            "{word}"
        );
    }

    // 하나씩 끈다: 끈 종류만 숨는다
    for (i, (off_word, _)) in kinds.iter().enumerate() {
        let mut cfg = config();
        match i {
            0 => cfg.rules.allow_dialect = false,
            1 => cfg.rules.allow_north_korean = false,
            2 => cfg.rules.allow_archaic = false,
            _ => cfg.rules.allow_opendict_only = false,
        }
        let mut g = Game::start(&dict, &cfg, P0, "기차");
        for (word, _) in kinds {
            let expected = (word != *off_word).then_some(word);
            assert_eq!(
                g.submit(P0, word),
                rejected(P0, RejectReason::WrongStartChar, expected),
                "{word} (끈 종류: {off_word})"
            );
        }
        // 방언+북한어 표기는 둘 중 하나만 꺼서는 숨지 않는다
        assert_eq!(
            g.submit(P0, "사섞섞"),
            rejected(P0, RejectReason::WrongStartChar, Some("사섞섞"))
        );
    }
}

/// ADR-0024: 인명 등 지명이 아닌 고유명사만 있는 표기는 설정과 무관하게 싣지 않는다.
#[test]
fn wrong_start_char_never_carries_a_non_place_proper_noun() {
    let dict = base_dict()
        .with_word("사모모", person_name())
        .with_word("사모아", place_noun());
    let mut g = Game::start(&dict, &config(), P0, "기차");
    assert_eq!(
        g.submit(P0, "사모모"),
        rejected(P0, RejectReason::WrongStartChar, None)
    );
    assert_eq!(
        g.submit(P0, "사모아"),
        rejected(P0, RejectReason::WrongStartChar, Some("사모아"))
    );
}

#[test]
fn not_noun_carries_the_word_only_when_not_in_a_banned_category() {
    let mut g = game(true);
    assert_eq!(
        g.submit(P0, "차갑다"),
        rejected(P0, RejectReason::NotNoun, Some("차갑다"))
    );
    assert_eq!(
        g.submit(P0, "차거거"),
        rejected(P0, RejectReason::NotNoun, None)
    );
    assert_eq!(
        g.submit(P0, "차더더"),
        rejected(P0, RejectReason::NotNoun, None)
    );
}

#[test]
fn banned_word_not_in_dictionary_excluded_kind_and_banned_category_are_always_null() {
    let mut g = game(true);
    let cases = [
        ("차표", RejectReason::BannedWord),
        ("차꾸꾸", RejectReason::BannedWord),
        ("차삐삐", RejectReason::NotInDictionary),
        ("차도도", RejectReason::ExcludedWordKind),
        ("차모모", RejectReason::ExcludedWordKind),
        ("차가가", RejectReason::BannedCategory),
    ];
    for (input, reason) in cases {
        assert_eq!(g.submit(P0, input), rejected(P0, reason, None), "{input}");
    }
}

#[test]
fn already_used_and_dead_end_carry_the_word() {
    let dict = dict().with_nouns(["차늄", "기고"]);
    let mut g = Game::start(&dict, &game(false).config, P0, "기차");
    assert_eq!(
        g.submit(P0, "차늄"),
        rejected(P0, RejectReason::DeadEndWord, Some("차늄"))
    );
    assert!(is_accepted(&g.submit(P0, "차고")));
    assert!(is_accepted(&g.submit(P1, "고기")));
    assert!(is_accepted(&g.submit(P0, "기고")));
    assert_eq!(
        g.submit(P1, "고기"),
        rejected(P1, RejectReason::AlreadyUsed, Some("고기"))
    );
}

/// 모든 사유에 걸쳐: 금지어·금지 카테고리 단어·사전에 없는 말·끈 종류·인명은 어떤 입력 상황에서도 이벤트에 실리지 않는다.
#[test]
fn hidden_words_never_appear_in_any_event() {
    let hidden = [
        "차표",
        "사탕",
        "차꾸꾸",
        "사꾸꾸", // 금지어
        "차가가",
        "사가가",
        "사다다",
        "차거거",
        "차더더",
        "사거거", // 금지 카테고리
        "차삐삐",
        "사삐삐", // 사전에 없음
        "차도도",
        "차모모",
        "사모모",
        "사도도", // 끈 종류·인명(ADR-0024: WrongStartChar에서도 숨긴다)
    ];
    for dead_end_allowed in [true, false] {
        let mut g = game(dead_end_allowed);
        for round in 0..3 {
            for input in hidden {
                let player = g.current();
                for event in g.submit(player, input) {
                    match event {
                        Event::WordRejected { word, reason, .. } => {
                            assert_eq!(word, None, "{input} / {reason:?} / round {round}");
                        }
                        other => panic!("숨겨야 할 단어가 거절되지 않았다: {input} → {other:?}"),
                    }
                }
            }
            // 다른 앞 글자 상황으로 넘어간다: 차고(고) → 고기(기) → …
            let player = g.current();
            let next = ["차고", "고기", "기린"][round];
            assert!(is_accepted(&g.submit(player, next)), "{next}");
        }
    }
}
