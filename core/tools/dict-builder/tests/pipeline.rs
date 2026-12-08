//! 고정 픽스처(`tests/fixtures/`, 직접 작성한 가상 항목)로 2단계 파이프라인 전체를 확인한다.
//! 실제 원본 데이터는 쓰지 않는다.

// 테스트 보조 함수(#[test] 밖)에도 clippy.toml의 테스트 허용을 똑같이 적용한다.
#![allow(clippy::unwrap_used, clippy::expect_used, clippy::panic)]

use std::fs;
use std::path::{Path, PathBuf};

use dict_builder::app::{build_app, read_app_db, AppOptions, WordRow, NOTICES};
use dict_builder::flags::*;
use dict_builder::staging::{stage, StageOptions};
use rusqlite::Connection;

fn fixtures() -> PathBuf {
    Path::new(env!("CARGO_MANIFEST_DIR"))
        .join("tests")
        .join("fixtures")
}

fn copy_dir(from: &Path, to: &Path) {
    fs::create_dir_all(to).unwrap();
    for e in fs::read_dir(from).unwrap() {
        let e = e.unwrap();
        let p = e.path();
        if p.is_dir() {
            copy_dir(&p, &to.join(e.file_name()));
        } else {
            fs::copy(&p, to.join(e.file_name())).unwrap();
        }
    }
}

/// 테스트마다 따로 쓰는 작업 폴더(원본·목록 사본 포함).
struct Work {
    root: PathBuf,
}

impl Work {
    fn new(name: &str) -> Work {
        let root = Path::new(env!("CARGO_TARGET_TMPDIR"))
            .join("dict-builder")
            .join(name);
        let _ = fs::remove_dir_all(&root);
        copy_dir(&fixtures().join("raw"), &root.join("raw"));
        copy_dir(&fixtures().join("lists"), &root.join("lists"));
        Work { root }
    }
    fn raw(&self) -> PathBuf {
        self.root.join("raw")
    }
    fn staging(&self) -> PathBuf {
        self.root.join("staging").join("staging.db")
    }
    fn stage_opts(&self, force: bool) -> StageOptions {
        StageOptions {
            raw_dir: self.raw(),
            staging_path: self.staging(),
            force,
            threads: 2,
        }
    }
    fn app_opts(&self, out: &str) -> AppOptions {
        AppOptions {
            staging_path: self.staging(),
            out_dir: self.root.join(out),
            lists_dir: self.root.join("lists"),
            report_path: Some(self.root.join(format!("{out}-report.json"))),
            raw_dir: Some(self.raw()),
            allow_stale: false,
            threads: 2,
            review_dir: Some(self.root.join(format!("{out}-review"))),
            baseline_path: Some(self.root.join(format!("{out}-baseline.sqlite"))),
            update_baseline: false,
        }
    }
    fn rows(&self, out: &str) -> std::collections::BTreeMap<String, WordRow> {
        read_app_db(&self.root.join(out).join("words.sqlite"))
            .unwrap()
            .unwrap()
    }
    fn report(&self, out: &str) -> serde_json::Value {
        let text = fs::read_to_string(self.root.join(format!("{out}-report.json"))).unwrap();
        serde_json::from_str(&text).unwrap()
    }
}

fn built(name: &str) -> (Work, std::collections::BTreeMap<String, WordRow>) {
    let w = Work::new(name);
    stage(&w.stage_opts(false)).unwrap();
    build_app(&w.app_opts("out")).unwrap();
    let rows = w.rows("out");
    (w, rows)
}

#[test]
fn normalization_and_symbol_removal() {
    let (_w, rows) = built("normalize");
    assert!(rows.contains_key("나무집"), "붙임표·동형어 번호 제거");
    assert!(rows.contains_key("윗몸일으키기"), "^ 제거");
    assert!(
        rows.contains_key("새마을길"),
        "우리말샘 3자리 동형어 번호 제거"
    );
    assert!(rows.contains_key("반짝이"));
    assert!(!rows.contains_key("가"), "1음절 제외");
    assert!(
        !rows
            .keys()
            .any(|k| k.contains('·') || k.contains('-') || k.contains('^')),
        "기호가 남은 표기 없음"
    );
    // 구 단위 항목("나무 집")은 단어 행을 만들지 않지만, 같은 표기의 단어 항목은 남는다.
    assert_eq!(rows["나무집"].pos_flags, POS_NOUN_COMMON);
    // 모든 표기는 2음절 이상 완성형 한글
    for k in rows.keys() {
        assert_eq!(wordchain_hangul::normalize_word(k).unwrap(), *k);
        assert!(wordchain_hangul::syllable_count(k).unwrap() >= 2);
    }
}

#[test]
fn noun_place_proper_and_non_noun() {
    let (_w, rows) = built("pos");
    assert_eq!(rows["한강"].pos_flags, POS_NOUN_PLACE);
    assert!(rows["한강"].is_playable());
    assert_eq!(
        rows["홍길동"].pos_flags, POS_NOUN_PROPER_OTHER,
        "인명은 플래그로 구분해 넣는다"
    );
    assert!(!rows["홍길동"].is_playable());
    assert_eq!(
        rows["달리다"].pos_flags, POS_OTHER,
        "NotNoun 안내용 비명사 행"
    );
    assert!(!rows["달리다"].is_playable());
    assert_eq!(rows["달리다"].source_flags, SOURCE_STDICT | SOURCE_KRDICT);
    assert_eq!(
        rows["따위"].pos_flags, POS_NOUN_DEPENDENT,
        "의존 명사는 명사가 아님"
    );
    assert!(!rows["따위"].is_playable());
    assert_eq!(
        rows["반짝이"].pos_flags, POS_NOUN_MIXED,
        "복합 품사는 명사로 인정"
    );
    assert!(rows["반짝이"].is_playable());
}

#[test]
fn source_and_usage_merge() {
    let (_w, rows) = built("merge");
    let apple = &rows["사과"];
    assert_eq!(
        apple.source_flags,
        SOURCE_STDICT | SOURCE_OPENDICT | SOURCE_KRDICT
    );
    assert_eq!(apple.usage_flags, USAGE_GENERAL | USAGE_DIALECT);
    assert_eq!(apple.difficulty, Some(1));
    assert_eq!(rows["학교"].source_flags, SOURCE_KRDICT);
    assert_eq!(rows["학교"].difficulty, Some(2));
    assert_eq!(rows["교실"].difficulty, Some(3));
    assert_eq!(rows["뚝딱새"].source_flags, SOURCE_OPENDICT);
    // 우리말샘 일반어 뜻 + 동형어 방언 뜻(뚝딱새002)
    assert_eq!(
        rows["뚝딱새"].usage_flags,
        USAGE_OPENDICT_ONLY | USAGE_DIALECT
    );
    assert_eq!(rows["낭구"].usage_flags, USAGE_DIALECT);
    assert_eq!(rows["새마을길"].usage_flags, USAGE_NORTH);
    assert_eq!(rows["몰개"].usage_flags, USAGE_ARCHAIC);
    assert_eq!(rows["나무"].source_flags, SOURCE_STDICT | SOURCE_KRDICT);
    assert_eq!(rows["나무"].difficulty, Some(1));
    // 전문 분야 all 규칙: 명사 뜻이 모두 화학
    assert_eq!(rows["염화물"].categories, CAT_SPECIALIZED);
    assert!(
        rows["염화물"].is_default_allowed(),
        "선택 카테고리는 기본 허용에 영향 없음"
    );
}

#[test]
fn dialect_inherits_reference_category() {
    let (w, rows) = built("inherit");
    assert_eq!(
        rows["꽥꽥이"].categories & CAT_SAFETY_MASK,
        CAT_PROFANITY,
        "뜻풀이 패턴"
    );
    assert_eq!(
        rows["꽥꽥"].categories & CAT_SAFETY_MASK,
        CAT_PROFANITY,
        "방언 → 참조어 상속"
    );
    assert_eq!(
        rows["꽥꽥꽥"].categories & CAT_SAFETY_MASK,
        CAT_PROFANITY,
        "상속의 상속(고정점)"
    );
    assert_eq!(
        rows["꿀꿀이"].categories & CAT_SAFETY_MASK,
        CAT_PROFANITY,
        "준말 → 상속"
    );
    assert_eq!(rows["낭구"].categories, 0, "참조어가 안전하면 상속 없음");
    // 뚝딱새: 자기 뜻(일반어) + 동형어 방언 뜻(‘꽥꽥이’의 방언) → 합집합으로 상속
    assert_eq!(
        rows["뚝딱새"].categories & CAT_SAFETY_MASK,
        CAT_PROFANITY,
        "동형어 합집합 + 한 단계 상속"
    );
    // 뚝따새 → 뚝딱새: 뚝딱새는 자기 뜻이 있으므로 상속받은 비트를 더 넘기지 않는다
    assert_eq!(
        rows["뚝따새"].categories, 0,
        "자기 뜻이 있는 말을 거쳐서는 상속이 번지지 않음"
    );
    assert!(!rows["꽥꽥"].is_default_allowed());

    // 3단계 순수 변이형 사슬(3차 검토 #2): 꽥똘이 → 꽥돌 → 꽥돌이 → 꽥꽥이.
    // 꽥돌이는 표준 뜻풀이 "‘꽥꽥이01「1」’의 센말."(뜻 번호 붙은 참조)만 있고, 꽥돌은 방언 뜻만 있다.
    // 중간어가 모두 순수 변이형이므로 끝까지 이어진다.
    for (w, why) in [
        (
            "꽥돌이",
            "뜻 번호(「1」)가 붙은 표준 참조도 참조어로 잡는다",
        ),
        ("꽥돌", "순수 변이형(꽥돌이)을 거쳐 2단계"),
        ("꽥똘이", "순수 변이형 두 개(꽥돌, 꽥돌이)를 거쳐 3단계"),
    ] {
        assert_eq!(
            rows[w].categories & CAT_SAFETY_MASK,
            CAT_PROFANITY,
            "{w}: {why}"
        );
    }

    // 근거가 스테이징 review_hit에 남는다
    let conn = Connection::open(w.staging()).unwrap();
    let rule: String = conn
        .query_row(
            "SELECT rule_id FROM review_hit WHERE word='꽥꽥'",
            [],
            |r| r.get(0),
        )
        .unwrap();
    assert_eq!(rule, "R-REF-DIALECT");
    let detail: String = conn
        .query_row(
            "SELECT detail FROM review_hit WHERE word='꽥꽥'",
            [],
            |r| r.get(0),
        )
        .unwrap();
    assert_eq!(detail, "참조어:꽥꽥이");

    let rep = w.report("out");
    // 꽥꽥, 꽥꽥꽥, 꿀꿀이, 꽥돌이, 꽥돌, 꽥똘이, 뚝딱새(자기 뜻은 깨끗하고 동형어 방언 뜻으로만 상속)
    assert_eq!(rep["suspects"]["reference_only"]["count"], 7);
}

#[test]
fn allowlist_and_denylist() {
    let w = Work::new("lists");
    // 원래 단어를 구제해도 그 방언은 계속 상속받는다(D11, 2026-12-04 2차 검토 사용자 결정). denylist는 비트를 더한다.
    fs::write(w.root.join("lists/allowlist.txt"), "꽥꽥이\t*\n").unwrap();
    fs::write(
        w.root.join("lists/denylist.txt"),
        "뚝딱새\tviolence\n나무\tsubstance\tcontains\n",
    )
    .unwrap();
    stage(&w.stage_opts(false)).unwrap();
    build_app(&w.app_opts("out")).unwrap();
    let rows = w.rows("out");
    assert_eq!(rows["꽥꽥이"].categories, 0);
    assert_ne!(
        rows["꽥꽥"].categories & CAT_SAFETY_MASK,
        0,
        "allowlist로 뺀 비트도 변이형에는 물려준다(D11)"
    );
    assert_ne!(
        rows["꿀꿀이"].categories & CAT_SAFETY_MASK,
        0,
        "준말도 변이형이라 물려받는다(D11)"
    );
    // 뚝딱새에는 ‘꽥꽥이’의 방언인 동형어 뜻도 있어 구제된 꽥꽥이의 비트를 물려받는다(D11)
    assert_eq!(rows["뚝딱새"].categories, CAT_VIOLENCE | CAT_PROFANITY);
    assert_eq!(rows["나무"].categories, CAT_SUBSTANCE);
    assert_eq!(rows["나무집"].categories, CAT_SUBSTANCE, "contains");
    assert_eq!(
        rows["낭구"].categories, CAT_SUBSTANCE,
        "denylist 비트도 방언이 상속"
    );
}

#[test]
fn homonyms_are_unioned() {
    let w = Work::new("homonym");
    // 사과02(용서) 뜻에만 걸리는 패턴 → 표기 '사과' 전체가 걸림(합집합)
    fs::write(
        w.root.join("lists/definition_patterns.txt"),
        "P-T-X\thate\t용서를 빎\n",
    )
    .unwrap();
    stage(&w.stage_opts(false)).unwrap();
    build_app(&w.app_opts("out")).unwrap();
    let rows = w.rows("out");
    assert_eq!(rows["사과"].categories, CAT_HATE);
    // 방언 '사과003'은 자기 자신을 가리키므로 상속 대상이 아니다(자기 참조 무시)
    let rep = w.report("out");
    assert_eq!(
        rep["suspects"]["homonym_union_some_sense_clean"]["count"],
        1
    );
}

#[test]
fn incremental_stage_skips_unchanged() {
    let w = Work::new("incremental");
    let first = stage(&w.stage_opts(false)).unwrap();
    assert!(first.dicts.iter().all(|d| d.loaded));

    let second = stage(&w.stage_opts(false)).unwrap();
    assert!(
        second.dicts.iter().all(|d| !d.loaded),
        "해시가 같으면 건너뜀"
    );
    assert_eq!(second.dicts[0].entries, first.dicts[0].entries);

    // 기초사전 파일 한 바이트 변경 → 기초만 다시 적재
    let p = w.raw().join("krdict/001.xml");
    let mut data = fs::read(&p).unwrap();
    data.extend_from_slice(b"<!-- changed -->\n");
    fs::write(&p, data).unwrap();
    let third = stage(&w.stage_opts(false)).unwrap();
    let loaded: Vec<&str> = third
        .dicts
        .iter()
        .filter(|d| d.loaded)
        .map(|d| d.dict.as_str())
        .collect();
    assert_eq!(loaded, vec!["krdict"]);

    // 파일 추가 → 그 사전 다시 적재
    fs::copy(
        w.raw().join("opendict/001.xml"),
        w.raw().join("opendict/002.xml"),
    )
    .unwrap();
    let fourth = stage(&w.stage_opts(false)).unwrap();
    let loaded: Vec<&str> = fourth
        .dicts
        .iter()
        .filter(|d| d.loaded)
        .map(|d| d.dict.as_str())
        .collect();
    assert_eq!(loaded, vec!["opendict"]);

    // 규칙 버전이 다르게 기록돼 있으면 다시 적재
    let conn = Connection::open(w.staging()).unwrap();
    conn.execute(
        "UPDATE source_file SET rules_version=0 WHERE dict='stdict'",
        [],
    )
    .unwrap();
    drop(conn);
    let fifth = stage(&w.stage_opts(false)).unwrap();
    let loaded: Vec<&str> = fifth
        .dicts
        .iter()
        .filter(|d| d.loaded)
        .map(|d| d.dict.as_str())
        .collect();
    assert_eq!(loaded, vec!["stdict"]);

    // --force 는 전부
    let sixth = stage(&w.stage_opts(true)).unwrap();
    assert!(sixth.dicts.iter().all(|d| d.loaded));
}

#[test]
fn app_refuses_stale_staging() {
    let w = Work::new("stale");
    stage(&w.stage_opts(false)).unwrap();
    let p = w.raw().join("stdict/001.xml");
    let mut data = fs::read(&p).unwrap();
    data.extend_from_slice(b"\n");
    fs::write(&p, data).unwrap();
    assert!(build_app(&w.app_opts("out")).is_err());
    let mut o = w.app_opts("out");
    o.allow_stale = true;
    assert!(build_app(&o).is_ok());
}

#[test]
fn deterministic_output() {
    let w = Work::new("determinism");
    stage(&w.stage_opts(false)).unwrap();
    build_app(&w.app_opts("a")).unwrap();
    build_app(&w.app_opts("b")).unwrap();
    // 같은 폴더에 다시(이전 DB가 있는 상태)
    build_app(&w.app_opts("a")).unwrap();
    let a = fs::read(w.root.join("a/words.sqlite")).unwrap();
    let b = fs::read(w.root.join("b/words.sqlite")).unwrap();
    assert_eq!(a, b, "앱 DB 바이트 동일");

    // 스테이징을 --force로 다시 만들어도 같다
    stage(&w.stage_opts(true)).unwrap();
    build_app(&w.app_opts("c")).unwrap();
    assert_eq!(a, fs::read(w.root.join("c/words.sqlite")).unwrap());

    // manifest는 빌드 시각만 다르다
    let ma: serde_json::Value =
        serde_json::from_slice(&fs::read(w.root.join("a/manifest.json")).unwrap()).unwrap();
    let mut mb: serde_json::Value =
        serde_json::from_slice(&fs::read(w.root.join("b/manifest.json")).unwrap()).unwrap();
    mb["build_time_utc"] = ma["build_time_utc"].clone();
    assert_eq!(ma, mb);

    // DB 안에 시각 문자열이 없다
    let conn = Connection::open(w.root.join("a/words.sqlite")).unwrap();
    let keys: Vec<String> = conn
        .prepare("SELECT key FROM meta ORDER BY key")
        .unwrap()
        .query_map([], |r| r.get(0))
        .unwrap()
        .map(|r| r.unwrap())
        .collect();
    assert!(!keys
        .iter()
        .any(|k| k.contains("time") || k.contains("built")));
}

#[test]
fn control_chars_removed_and_reported() {
    let (w, rows) = built("control");
    assert!(rows.contains_key("사과"));
    let conn = Connection::open(w.staging()).unwrap();
    let (path, byte, line): (String, i64, i64) = conn
        .query_row("SELECT path, byte, line FROM control_char", [], |r| {
            Ok((r.get(0)?, r.get(1)?, r.get(2)?))
        })
        .unwrap();
    assert_eq!(path, "krdict/001.xml");
    assert_eq!(byte, 8);
    let text = fs::read(w.raw().join("krdict/001.xml")).unwrap();
    let real_line = text[..text.iter().position(|b| *b == 8).unwrap()]
        .iter()
        .filter(|b| **b == b'\n')
        .count()
        + 1;
    assert_eq!(line as usize, real_line);
    let rep = w.report("out");
    assert_eq!(rep["control_chars_removed"].as_array().unwrap().len(), 1);
    assert_eq!(rep["control_chars_removed"][0]["byte"], "0x08");
    // 엔티티(&amp;)는 풀려서 저장된다
    let def: String = conn
        .query_row(
            "SELECT s.definition FROM sense s JOIN entry e USING(dict, entry_id) WHERE e.dict='krdict' AND e.norm='나무'",
            [],
            |r| r.get(0),
        )
        .unwrap();
    assert!(def.contains(" & "));
}

#[test]
fn no_examples_in_staging_and_no_definitions_in_app() {
    let (w, _rows) = built("noexamples");
    let staging = fs::read(w.staging()).unwrap();
    let marker = "픽스처예문표지문자열".as_bytes();
    assert!(
        !staging.windows(marker.len()).any(|x| x == marker),
        "예문은 스테이징에도 없음"
    );
    let app = fs::read(w.root.join("out/words.sqlite")).unwrap();
    let def = "줄기가 단단한".as_bytes();
    assert!(
        !app.windows(def.len()).any(|x| x == def),
        "앱 DB에 뜻풀이 없음"
    );
}

#[test]
fn license_and_meta() {
    let (w, _rows) = built("license");
    let lic = fs::read_to_string(w.root.join("out/DATA_LICENSE.txt")).unwrap();
    assert_eq!(lic, NOTICES);
    assert!(lic.contains("CC BY-SA 2.0 KR"));
    let conn = Connection::open(w.root.join("out/words.sqlite")).unwrap();
    let attribution: String = conn
        .query_row("SELECT value FROM meta WHERE key='attribution'", [], |r| {
            r.get(0)
        })
        .unwrap();
    assert_eq!(attribution, NOTICES);
    let uv: i64 = conn
        .query_row("PRAGMA user_version", [], |r| r.get(0))
        .unwrap();
    assert_eq!(uv, dict_builder::app::APP_SCHEMA_VERSION);
    // 계산 열과 덮개 인덱스
    let (f, l, n): (String, String, i64) = conn
        .query_row(
            "SELECT first_char, last_char, syllables FROM words WHERE word='윗몸일으키기'",
            [],
            |r| Ok((r.get(0)?, r.get(1)?, r.get(2)?)),
        )
        .unwrap();
    assert_eq!(f, "윗");
    assert_eq!(l, "기");
    assert_eq!(n, 6);
    // 스키마 3: 첫 글자 목록은 기본 키 범위 조회로 얻는다(idx_words_first 없음)
    let plan: String = conn
        .query_row(
            "EXPLAIN QUERY PLAN SELECT word FROM words WHERE word >= '사' AND word < '삭'",
            [],
            |r| r.get(3),
        )
        .unwrap();
    assert!(plan.contains("PRIMARY KEY"), "{plan}");
    let idx: i64 = conn
        .query_row(
            "SELECT count(*) FROM sqlite_schema WHERE type='index' AND name='idx_words_first'",
            [],
            |r| r.get(0),
        )
        .unwrap();
    assert_eq!(idx, 0);
}

#[test]
fn report_diff_from_previous() {
    let w = Work::new("diff");
    stage(&w.stage_opts(false)).unwrap();
    build_app(&w.app_opts("out")).unwrap();
    assert!(w.report("out")["diff_from_previous"].is_null());
    fs::write(w.root.join("lists/denylist.txt"), "학교\thate\n").unwrap();
    build_app(&w.app_opts("out")).unwrap();
    let d = &w.report("out")["diff_from_previous"];
    assert_eq!(d["categories_changed"], 1);
    assert_eq!(d["newly_safety_flagged"]["count"], 1);
    assert_eq!(d["added"]["count"], 0);
    assert_eq!(d["per_category_added_removed"]["hate"]["added"], 1);
    // 같은 규칙으로 다시 빌드: 직전 비교는 0이지만, 기준 DB(첫 빌드에서 만들어짐) 비교는 차이를 유지한다
    build_app(&w.app_opts("out")).unwrap();
    let r = w.report("out");
    assert_eq!(r["diff_from_previous"]["categories_changed"], 0);
    assert_eq!(r["diff_from_previous"]["identical_to_current"], true);
    assert_eq!(r["diff_from_baseline"]["categories_changed"], 1);
    assert_eq!(
        r["diff_from_baseline"]["baseline"]["seeded_from_previous_this_run"],
        false
    );
    let start = &w.report("out")["start_word_candidates"];
    assert!(
        start["beginner_or_intermediate"]["candidates"]
            .as_u64()
            .unwrap()
            >= 2
    );
}

#[test]
fn real_rule_files_parse() {
    let rules = dict_builder::rules::Rules::load(&dict_builder::util::default_lists_dir()).unwrap();
    assert!(rules.patterns.len() > 100);
    assert!(rules.reference_rules.iter().any(|r| r.relation == "방언"));
    for (_, bit, _) in &CATEGORIES[..5] {
        assert!(
            rules.patterns.iter().any(|p| p.categories & bit != 0),
            "안전 카테고리마다 패턴이 하나 이상"
        );
    }
    assert!(
        rules.patterns.iter().any(|p| p.categories == CAT_METAL),
        "금속 이름 패턴(P-METAL-*, ADR-0058)"
    );
    assert!(rules.denylist.iter().any(|d| d.categories == CAT_METAL));
}

/// 원본 사본에 원어 정보를 넣는다(사과01 沙果, 사과02 `second`, 기초 사과 `kr`).
fn set_origins(w: &Work, second: &str, kr: Option<&str>) {
    let p = w.raw().join("stdict/001.xml");
    let s = fs::read_to_string(&p).unwrap();
    let s = s
        .replace(
            "<word><![CDATA[사과01]]></word>",
            "<word><![CDATA[사과01]]></word><original_language_info><original_language>沙果</original_language></original_language_info>",
        )
        .replace(
            "<word><![CDATA[사과02]]></word>",
            &format!("<word><![CDATA[사과02]]></word><original_language_info><original_language>{second}</original_language></original_language_info>"),
        );
    fs::write(&p, s).unwrap();
    if let Some(kr) = kr {
        let p = w.raw().join("krdict/001.xml");
        let s = fs::read_to_string(&p).unwrap().replacen(
            "<feat att=\"vocabularyLevel\" val=\"초급\" />",
            &format!("<feat att=\"vocabularyLevel\" val=\"초급\" />\n<feat att=\"origin\" val=\"{kr}\" />"),
            1,
        );
        fs::write(&p, s).unwrap();
    }
    // 사과02(용서) 뜻에만 걸리는 패턴
    fs::write(
        w.root.join("lists/definition_patterns.txt"),
        "P-T-X\thate\t용서를 빎\n",
    )
    .unwrap();
}

#[test]
fn origin_split_rule_lifts_bits_from_other_origin_homonym() {
    let w = Work::new("origin_split");
    set_origins(&w, "謝過", Some("沙果"));
    stage(&w.stage_opts(false)).unwrap();
    build_app(&w.app_opts("out")).unwrap();
    let rows = w.rows("out");
    assert_eq!(
        rows["사과"].categories & CAT_SAFETY_MASK,
        0,
        "기초 원어(沙果)와 다른 동형어(謝過) 뜻의 비트는 차단에 쓰지 않음"
    );
    assert!(
        !rows["사과"].safe_without_allowlist,
        "B안으로 풀린 단어는 시작 단어·AI 풀에서 빠진다"
    );
    let conn = Connection::open(w.staging()).unwrap();
    let n: i64 = conn
        .query_row(
            "SELECT COUNT(*) FROM review_hit WHERE word='사과' AND rule_id='B-ORIGIN'",
            [],
            |r| r.get(0),
        )
        .unwrap();
    assert_eq!(n, 1, "검토 기록으로 남음");
    let rep = w.report("out");
    assert_eq!(rep["origin_split_rule"]["rows_fully_unblocked"]["count"], 1);
    let text = fs::read_to_string(w.root.join("out-review/review_origin_split_freed.txt")).unwrap();
    assert!(text.contains("謝過"));
}

#[test]
fn origin_split_rule_keeps_union_when_same_or_unknown_origin() {
    // 원어가 같으면 합집합 그대로(기초사전의 대체 표기 `/` 가운데 하나와 같아도 같은 원어)
    let w = Work::new("origin_same");
    set_origins(&w, "沙果", Some("砂果/沙果"));
    stage(&w.stage_opts(false)).unwrap();
    build_app(&w.app_opts("out")).unwrap();
    assert_eq!(w.rows("out")["사과"].categories, CAT_HATE);

    // 기초사전 표제어에 원어 정보가 없으면 합집합 그대로
    let w = Work::new("origin_unknown");
    set_origins(&w, "謝過", None);
    stage(&w.stage_opts(false)).unwrap();
    build_app(&w.app_opts("out")).unwrap();
    assert_eq!(w.rows("out")["사과"].categories, CAT_HATE);
}

#[test]
fn safe_without_allowlist_marks_rescued_words() {
    let w = Work::new("safe_flag");
    fs::write(w.root.join("lists/allowlist.txt"), "꽥꽥이\tprofanity\n").unwrap();
    stage(&w.stage_opts(false)).unwrap();
    build_app(&w.app_opts("out")).unwrap();
    let rows = w.rows("out");
    assert_eq!(rows["꽥꽥이"].categories, 0, "입력은 허용");
    assert!(
        !rows["꽥꽥이"].safe_without_allowlist,
        "앱이 먼저 내지는 않음"
    );
    assert!(
        !rows["꽥꽥"].safe_without_allowlist,
        "구제된 말의 방언도 allowlist 없이 계산하면 막힘"
    );
    assert_eq!(
        rows["꽥꽥"].categories & CAT_PROFANITY,
        CAT_PROFANITY,
        "D11: 구제된 말의 방언은 다시 막힘"
    );
    assert!(rows["나무"].safe_without_allowlist);
    for r in rows.values() {
        if r.categories & CAT_SAFETY_MASK != 0 {
            assert!(
                !r.safe_without_allowlist,
                "{}: 막힌 단어는 항상 거짓",
                r.word
            );
        }
    }
}

#[test]
fn app_db_is_not_wal_and_leaves_no_side_files() {
    let (w, _rows) = built("nowal");
    let db = w.root.join("out/words.sqlite");
    let bytes = fs::read(&db).unwrap();
    assert_eq!(&bytes[..16], b"SQLite format 3\0");
    assert_eq!(
        (bytes[18], bytes[19]),
        (1, 1),
        "파일 머리의 쓰기/읽기 형식 1 = 롤백 저널(WAL이면 2)"
    );
    let conn =
        Connection::open_with_flags(&db, rusqlite::OpenFlags::SQLITE_OPEN_READ_ONLY).unwrap();
    let mode: String = conn
        .query_row("PRAGMA journal_mode", [], |r| r.get(0))
        .unwrap();
    assert_eq!(mode, "delete");
    let _: i64 = conn
        .query_row("SELECT COUNT(*) FROM words", [], |r| r.get(0))
        .unwrap();
    drop(conn);
    for suffix in ["-wal", "-shm", "-journal"] {
        let side = w.root.join(format!("out/words.sqlite{suffix}"));
        assert!(!side.exists(), "보조 파일 없음: {}", side.display());
    }
}

#[test]
fn first_char_summary_matches_full_count() {
    let (w, rows) = built("summary");
    let conn = Connection::open(w.root.join("out/words.sqlite")).unwrap();
    let read = |sql: &str| -> Vec<(String, i64, i64, i64, i64)> {
        conn.prepare(sql)
            .unwrap()
            .query_map([], |r| {
                Ok((r.get(0)?, r.get(1)?, r.get(2)?, r.get(3)?, r.get(4)?))
            })
            .unwrap()
            .map(|r| r.unwrap())
            .collect()
    };
    let summary = read(
        "SELECT first_char, pos_flags, usage_flags, categories, word_count FROM first_char_summary ORDER BY 1,2,3,4",
    );
    let full = read(
        "SELECT first_char, pos_flags, usage_flags, categories, COUNT(*) FROM words GROUP BY 1,2,3,4 ORDER BY 1,2,3,4",
    );
    assert!(!summary.is_empty());
    assert_eq!(summary, full, "요약 표 = 전체 행을 묶어 센 값");
    let total: i64 = summary.iter().map(|x| x.4).sum();
    assert_eq!(total as usize, rows.len());

    // 기본 허용 식(낼 수 있는 명사 + 안전 5종 통과)으로 센 값도 같다
    let by_rows = rows.values().filter(|r| r.is_default_allowed()).count() as i64;
    let by_summary: i64 = summary
        .iter()
        .filter(|x| {
            (x.1 as u32) & POS_PLAYABLE != 0
                && (x.2 as u32) & USAGE_ALL != 0
                && (x.3 as u32) & CAT_SAFETY_MASK == 0
        })
        .map(|x| x.4)
        .sum();
    assert_eq!(by_rows, by_summary);
}

#[test]
fn max_syllables_in_meta_and_review_files() {
    let (w, rows) = built("maxsyl");
    let max = rows
        .keys()
        .map(|k| wordchain_hangul::syllable_count(k).unwrap())
        .max()
        .unwrap();
    let conn = Connection::open(w.root.join("out/words.sqlite")).unwrap();
    let v: String = conn
        .query_row(
            "SELECT value FROM meta WHERE key='max_syllables'",
            [],
            |r| r.get(0),
        )
        .unwrap();
    assert_eq!(v, max.to_string());
    assert_eq!(w.report("out")["max_syllables"]["all"], max);
    for f in [
        "review_keyword_headwords.txt",
        "review_krdict_sense_hit.txt",
        "review_nonnoun_only_hits.txt",
        "review_nonnoun_only_everyday_proposal.txt",
        "review_chain_reduction_sample.txt",
        "review_origin_split_freed.txt",
    ] {
        assert!(w.root.join("out-review").join(f).exists(), "{f}");
    }
}

#[test]
fn origin_split_rule_does_not_free_pattern_keyword_headword() {
    // 2차 안전 검토 #2: 표기 자체가 안전 패턴의 키워드이면 B안으로 풀지 않는다.
    let w = Work::new("origin_split_guard");
    set_origins(&w, "謝過", Some("沙果"));
    fs::write(
        w.root.join("lists/definition_patterns.txt"),
        "P-T-X\thate\t용서를 빎\nP-T-KW\thate\t|사과를 하\n",
    )
    .unwrap();
    stage(&w.stage_opts(false)).unwrap();
    build_app(&w.app_opts("out")).unwrap();
    assert_eq!(
        w.rows("out")["사과"].categories & CAT_SAFETY_MASK,
        CAT_HATE,
        "키워드 표제어는 원어가 달라도 풀리지 않음"
    );
    let conn = Connection::open(w.staging()).unwrap();
    let n: i64 = conn
        .query_row(
            "SELECT COUNT(*) FROM review_hit WHERE word='사과' AND rule_id='B-ORIGIN-GUARD'",
            [],
            |r| r.get(0),
        )
        .unwrap();
    assert_eq!(n, 1);
}

/// 금속 이름(`metal`, ADR-0058): 선택 카테고리지만 안전 5종처럼 원어 구분 규칙(B안)으로 동형어 비트를 나눈다.
/// 픽스처의 `사과02`(용서) 뜻을 금속 뜻 대신으로 쓴다.
fn set_metal_pattern(w: &Work) {
    fs::write(
        w.root.join("lists/definition_patterns.txt"),
        "P-T-M\tmetal\t용서를 빎\n",
    )
    .unwrap();
}

#[test]
fn metal_category_uses_origin_split_rule() {
    // 기초사전 원어(沙果)와 다른 동형어(謝過) 뜻에서만 걸리면 metal 비트를 차단에 쓰지 않는다.
    let w = Work::new("metal_origin_split");
    set_origins(&w, "謝過", Some("沙果"));
    set_metal_pattern(&w);
    stage(&w.stage_opts(false)).unwrap();
    build_app(&w.app_opts("out")).unwrap();
    let rows = w.rows("out");
    assert_eq!(rows["사과"].categories & CAT_METAL, 0);
    assert!(
        rows["사과"].safe_without_allowlist,
        "metal은 안전 5종이 아니므로 시작 단어 기준(safe_without_allowlist)에 영향 없음"
    );

    // 기초사전 원어 정보가 없으면 합집합 그대로(막음)
    let w = Work::new("metal_origin_unknown");
    set_origins(&w, "謝過", None);
    set_metal_pattern(&w);
    stage(&w.stage_opts(false)).unwrap();
    build_app(&w.app_opts("out")).unwrap();
    let rows = w.rows("out");
    assert_eq!(rows["사과"].categories, CAT_METAL);
    assert!(rows["사과"].safe_without_allowlist);
    let rep = w.report("out");
    assert_eq!(rep["origin_split_rule"]["rows_fully_unblocked"]["count"], 0);
}

#[test]
fn metal_denylist_and_allowlist() {
    let w = Work::new("metal_lists");
    fs::write(w.root.join("lists/denylist.txt"), "나무\tmetal\n").unwrap();
    fs::write(w.root.join("lists/allowlist.txt"), "나무\tmetal\n").unwrap();
    stage(&w.stage_opts(false)).unwrap();
    build_app(&w.app_opts("out")).unwrap();
    assert_eq!(
        w.rows("out")["나무"].categories & CAT_METAL,
        0,
        "allowlist가 나중"
    );

    let w = Work::new("metal_deny_only");
    fs::write(w.root.join("lists/denylist.txt"), "나무\tmetal\n").unwrap();
    stage(&w.stage_opts(false)).unwrap();
    build_app(&w.app_opts("out")).unwrap();
    let rows = w.rows("out");
    assert_eq!(rows["나무"].categories, CAT_METAL);
    assert!(
        rows["나무"].safe_without_allowlist,
        "metal 비트만 있으면 안전 5종 기준으로는 깨끗하다"
    );
    let manifest: serde_json::Value =
        serde_json::from_str(&fs::read_to_string(w.root.join("out/manifest.json")).unwrap())
            .unwrap();
    assert_eq!(manifest["counts"]["categories"]["metal"], 1);
    assert_eq!(manifest["flags"]["categories"]["2048"], "metal: 금속 이름");
}
