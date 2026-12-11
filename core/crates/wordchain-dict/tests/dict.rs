//! `SqliteDictionary` 테스트. 작은 픽스처(`tests/fixtures/words.tsv`, 직접 작성)로 빌더와 **같은 코드**
//! (`dict_builder::app::write_app_db`)를 써서 앱 DB를 만든다. 실제 원본 데이터는 쓰지 않는다.
//!
//! 실제 앱 DB(`core/data/build/dict/words.sqlite`)가 있으면 조회 시간 측정 테스트도 돈다(없으면 건너뜀).
//! 시간은 `cargo test -p wordchain-dict --release -- --nocapture`로 본다.

#![allow(clippy::unwrap_used, clippy::expect_used, clippy::panic)]

use std::collections::BTreeMap;
use std::fs;
use std::path::{Path, PathBuf};
use std::time::Instant;

use dict_builder::app::{flag_definitions, write_app_db, WordRow};
use rusqlite::Connection;
use wordchain_core::{
    CategoryId, CategorySet, Command, Difficulty, Event, GameState, LookupError, MatchConfig,
    RuleOptions, WordFilter, WordInfo, WordLookup, SAFETY_PRESET,
};
use wordchain_dict::{
    word_info_from_bits, DictOpenError, SqliteDictionary, SUPPORTED_SCHEMA_VERSION,
};

fn work_dir(name: &str) -> PathBuf {
    let dir = Path::new(env!("CARGO_TARGET_TMPDIR"))
        .join("wordchain-dict")
        .join(name);
    let _ = fs::remove_dir_all(&dir);
    fs::create_dir_all(&dir).unwrap();
    dir
}

fn fixture_rows() -> Vec<WordRow> {
    let text =
        fs::read_to_string(Path::new(env!("CARGO_MANIFEST_DIR")).join("tests/fixtures/words.tsv"))
            .unwrap();
    let mut rows: Vec<WordRow> = text
        .lines()
        .filter(|l| !l.starts_with('#') && !l.trim().is_empty())
        .map(|l| {
            let f: Vec<&str> = l.split('\t').collect();
            assert_eq!(f.len(), 7, "픽스처 열 수: {l}");
            WordRow {
                word: f[0].to_owned(),
                pos_flags: f[1].parse().unwrap(),
                usage_flags: f[2].parse().unwrap(),
                source_flags: f[3].parse().unwrap(),
                categories: f[4].parse().unwrap(),
                difficulty: if f[5] == "-" {
                    None
                } else {
                    Some(f[5].parse().unwrap())
                },
                safe_without_allowlist: f[6] == "1",
            }
        })
        .collect();
    rows.sort_by(|a, b| a.word.cmp(&b.word));
    rows
}

/// 픽스처로 앱 DB를 만들고 경로를 돌려준다.
fn build_fixture_db(name: &str) -> PathBuf {
    let dir = work_dir(name);
    let path = dir.join("words.sqlite");
    let mut meta = BTreeMap::new();
    meta.insert("flags".to_owned(), flag_definitions().to_string());
    meta.insert(
        "schema_version".to_owned(),
        SUPPORTED_SCHEMA_VERSION.to_string(),
    );
    write_app_db(&path, &fixture_rows(), &meta).unwrap();
    path
}

fn ids(names: &[&str]) -> Vec<CategoryId> {
    names.iter().map(|n| CategoryId::new(*n)).collect()
}

fn filter(dict: &SqliteDictionary, rules: &RuleOptions, extra: &[&str]) -> WordFilter {
    let banned = dict
        .resolve_categories(&ids(&SAFETY_PRESET))
        .unwrap()
        .union(dict.resolve_categories(&ids(extra)).unwrap());
    WordFilter::new(rules, banned)
}

/// 전체 `words`를 읽어 §5.3의 식으로 센 기준값(요약 표와 비교용).
fn brute_force_counts(path: &Path, filter: &WordFilter) -> Vec<(char, u32)> {
    let conn =
        Connection::open_with_flags(path, rusqlite::OpenFlags::SQLITE_OPEN_READ_ONLY).unwrap();
    let mut stmt = conn
        .prepare("SELECT word, pos_flags, usage_flags, source_flags, categories, difficulty, safe_without_allowlist FROM words")
        .unwrap();
    let mut counts: BTreeMap<char, u32> = BTreeMap::new();
    let mut rows = stmt.query([]).unwrap();
    while let Some(r) = rows.next().unwrap() {
        let word: String = r.get(0).unwrap();
        let info = word_info_from_bits(
            r.get(1).unwrap(),
            r.get(2).unwrap(),
            r.get(3).unwrap(),
            r.get(4).unwrap(),
            r.get(5).unwrap(),
            r.get(6).unwrap(),
        )
        .unwrap();
        if filter.allows(&info) {
            *counts
                .entry(wordchain_hangul::first_syllable(&word).unwrap())
                .or_insert(0) += 1;
        }
    }
    counts.into_iter().collect()
}

fn filter_variants(dict: &SqliteDictionary) -> Vec<WordFilter> {
    let all_off = RuleOptions {
        allow_dialect: false,
        allow_north_korean: false,
        allow_archaic: false,
        allow_opendict_only: false,
        ..RuleOptions::default()
    };
    let only_dialect = RuleOptions {
        allow_north_korean: false,
        allow_archaic: false,
        allow_opendict_only: false,
        ..RuleOptions::default()
    };
    vec![
        filter(dict, &RuleOptions::default(), &[]),
        filter(dict, &all_off, &[]),
        filter(dict, &only_dialect, &["military", "religion"]),
        filter(dict, &RuleOptions::default(), &["specialized"]),
        // 안전 프리셋까지 뺀 필터(코어는 이렇게 만들지 않지만, 요약 표가 카테고리를 바르게 묶었는지 본다)
        WordFilter::new(&RuleOptions::default(), CategorySet::default()),
    ]
}

#[test]
fn sqlite_dictionary_is_send() {
    fn assert_send<T: Send>() {}
    assert_send::<SqliteDictionary>();
}

#[test]
fn resolve_categories_uses_meta_flags() {
    let dict = SqliteDictionary::open(&build_fixture_db("resolve")).unwrap();
    assert_eq!(
        dict.resolve_categories(&[]).unwrap(),
        CategorySet::default()
    );
    assert_eq!(
        dict.resolve_categories(&ids(&SAFETY_PRESET))
            .unwrap()
            .bits(),
        31
    );
    assert_eq!(
        dict.resolve_categories(&ids(&["military"])).unwrap().bits(),
        1024
    );
    assert_eq!(
        dict.resolve_categories(&ids(&["specialized", "religion"]))
            .unwrap()
            .bits(),
        256 | 512
    );
    assert_eq!(
        dict.resolve_categories(&ids(&["hate", "없는분류"])),
        Err(LookupError::UnknownCategory("없는분류".into()))
    );
    // 금속 이름(ADR-0058): 앱이 기본으로 보내는 선택 카테고리
    assert_eq!(
        dict.resolve_categories(&ids(&["metal"])).unwrap().bits(),
        2048
    );
    let all: Vec<&str> = dict.category_ids().map(|(id, _)| id).collect();
    assert_eq!(all.len(), 10);
    assert!(all.contains(&"metal"));
    // 의성어·의태어(ADR-0066): 기본 허용인 선택 카테고리
    assert!(all.contains(&"mimetic"));
    for id in SAFETY_PRESET {
        assert!(all.contains(&id));
    }
}

#[test]
fn lookup_maps_bits_to_word_info() {
    let dict = SqliteDictionary::open(&build_fixture_db("lookup")).unwrap();

    let apple = dict.lookup("사과").unwrap().unwrap();
    assert!(apple.nouns.common && !apple.nouns.place && !apple.nouns.other_proper);
    assert!(apple.usage.general && !apple.usage.dialect);
    assert!(apple.sources.stdict && apple.sources.opendict && apple.sources.krdict);
    assert_eq!(apple.difficulty, Some(Difficulty::Beginner));
    assert!(apple.safe_without_allowlist);

    let seoul = dict.lookup("서울").unwrap().unwrap();
    assert!(seoul.nouns.place && !seoul.nouns.common);
    assert_eq!(seoul.difficulty, None);

    // 인명: 명사 뜻은 있지만 낼 수 있는 뜻은 없다 → ExcludedWordKind 쪽
    let person = dict.lookup("세종대왕").unwrap().unwrap();
    assert!(person.has_noun() && person.nouns.other_proper && !person.nouns.common);
    let default_filter = filter(&dict, &RuleOptions::default(), &[]);
    assert!(!default_filter.kind_allowed(&person));

    // 복합 품사 명사(17 = 일반 명사 + 복합) → common
    assert!(dict.lookup("새해").unwrap().unwrap().nouns.common);

    // 의존 명사·비명사 → 명사 뜻 없음(NotNoun)
    assert!(!dict.lookup("가량").unwrap().unwrap().has_noun());
    assert!(!dict.lookup("차갑다").unwrap().unwrap().has_noun());

    // 어휘 구분
    assert!(dict.lookup("정구지").unwrap().unwrap().usage.dialect);
    assert!(dict.lookup("력사").unwrap().unwrap().usage.north_korean);
    assert!(dict.lookup("녀름").unwrap().unwrap().usage.archaic);
    assert!(
        dict.lookup("깜짝잔치")
            .unwrap()
            .unwrap()
            .usage
            .opendict_only
    );

    // 안전 카테고리
    let bad = dict.lookup("가짜욕말").unwrap().unwrap();
    assert!(default_filter.category_banned(&bad));
    assert!(!bad.safe_without_allowlist);
    // allowlist로 구제된 말: 입력은 허용, 시작 단어 풀에서는 빠짐
    let rescued = dict.lookup("가나다").unwrap().unwrap();
    assert!(default_filter.allows(&rescued) && !rescued.safe_without_allowlist);

    // 선택 카테고리는 기본 허용, 추가하면 금지
    let tank = dict.lookup("전차").unwrap().unwrap();
    assert!(default_filter.allows(&tank));
    assert!(filter(&dict, &RuleOptions::default(), &["military"]).category_banned(&tank));

    // 금속 이름: 엔진 기본값은 허용, 앱처럼 "metal"을 보내면 금지(ADR-0058)
    let magnesium = dict.lookup("마그네슘").unwrap().unwrap();
    assert!(default_filter.allows(&magnesium));
    let app_default = filter(&dict, &RuleOptions::default(), &["metal"]);
    assert!(app_default.category_banned(&magnesium));
    assert!(!app_default.category_banned(&tank) && !app_default.category_banned(&apple));
    assert!(
        magnesium.safe_without_allowlist,
        "metal은 안전 5종 기준과 무관"
    );

    // 없는 단어
    assert_eq!(dict.lookup("차삐삐").unwrap(), None);
    assert_eq!(dict.lookup("").unwrap(), None);
}

#[test]
fn words_keys_match_normalize_word() {
    let path = build_fixture_db("normalize");
    let conn = Connection::open(&path).unwrap();
    let mut stmt = conn.prepare("SELECT word FROM words").unwrap();
    let words: Vec<String> = stmt
        .query_map([], |r| r.get(0))
        .unwrap()
        .map(Result::unwrap)
        .collect();
    assert_eq!(words.len(), fixture_rows().len());
    let dict = SqliteDictionary::open(&path).unwrap();
    for w in &words {
        assert_eq!(&wordchain_hangul::normalize_word(w).unwrap(), w);
        // 사용자가 공백을 섞어 쳐도 정규화하면 같은 키로 찾힌다.
        let typed = format!(" {w} ");
        let key = wordchain_hangul::normalize_word(&typed).unwrap();
        assert!(dict.lookup(&key).unwrap().is_some(), "{w}");
    }
}

#[test]
fn count_allowed_by_first_char_matches_full_scan() {
    let path = build_fixture_db("count");
    let dict = SqliteDictionary::open(&path).unwrap();
    for f in filter_variants(&dict) {
        let got = dict.count_allowed_by_first_char(&f).unwrap();
        assert_eq!(got, brute_force_counts(&path, &f), "{f:?}");
        assert!(got.windows(2).all(|w| w[0].0 < w[1].0), "첫 글자 오름차순");
        assert!(got.iter().all(|(_, n)| *n > 0));
    }
    // 기본 설정의 값 하나를 직접 확인: `기`로 시작하는 허용 단어 = 기차, 기린, 기러기, 기사
    let default = filter(&dict, &RuleOptions::default(), &[]);
    let got = dict.count_allowed_by_first_char(&default).unwrap();
    assert!(got.contains(&('기', 4)));
    // `가`: 가짜욕말(비속어)·가량(의존 명사)은 빠지고 가나다(구제됨)만 남는다.
    assert!(got.contains(&('가', 1)));
    // 같은 사전·같은 인자면 같은 결과(결정론)
    assert_eq!(got, dict.count_allowed_by_first_char(&default).unwrap());
}

#[test]
fn graded_words_are_sorted_and_unfiltered() {
    let dict = SqliteDictionary::open(&build_fixture_db("graded")).unwrap();
    let beginner = dict.graded_words(Difficulty::Beginner).unwrap();
    let words: Vec<&str> = beginner.iter().map(|(w, _)| w.as_str()).collect();
    let mut sorted = words.clone();
    sorted.sort_unstable();
    assert_eq!(words, sorted);
    assert!(beginner
        .iter()
        .all(|(_, i)| i.difficulty == Some(Difficulty::Beginner)));
    // 필터를 적용하지 않는다(구제된 말도 나온다 — 판정은 core)
    assert!(words.contains(&"가나다"));

    let inter = dict.graded_words(Difficulty::Intermediate).unwrap();
    assert!(inter.iter().any(|(w, _)| w == "차표"));
    assert!(inter
        .iter()
        .all(|(_, i)| i.difficulty <= Some(Difficulty::Intermediate)));
    let all = dict.graded_words(Difficulty::Advanced).unwrap();
    assert!(all.iter().any(|(w, _)| w == "화학식"));
    let expected = fixture_rows()
        .iter()
        .filter(|r| r.difficulty.is_some())
        .count();
    assert_eq!(all.len(), expected);
}

/// `words_starting_with`: 첫 글자가 같은 단어만, 코드포인트 오름차순, offset·limit 쪽 나눔, 필터 없음.
#[test]
fn words_starting_with_pages_in_codepoint_order() {
    let dict = SqliteDictionary::open(&build_fixture_db("starts-with")).unwrap();
    let words = |first: char, offset: u32, limit: u32| -> Vec<String> {
        dict.words_starting_with(first, offset, limit)
            .unwrap()
            .into_iter()
            .map(|(w, _)| w)
            .collect()
    };
    // 기러기(러) < 기린(린) < 기사(사) < 기차(차)
    assert_eq!(words('기', 0, 10), ["기러기", "기린", "기사", "기차"]);
    assert_eq!(words('기', 1, 2), ["기린", "기사"]);
    assert_eq!(words('기', 3, 5), ["기차"]);
    assert!(words('기', 4, 5).is_empty());
    assert!(words('기', 0, 0).is_empty());
    assert!(words('뷁', 0, 10).is_empty());
    // 필터 없음: 구제된 말·비명사도 나온다
    assert!(words('가', 0, 10).contains(&"가나다".to_string()));
    assert!(words('차', 0, 10).contains(&"차갑다".to_string()));
    // 모든 첫 글자에서 전수와 같다(WordInfo 포함)
    let rows = fixture_rows();
    for r in &rows {
        let first = wordchain_hangul::first_syllable(&r.word).unwrap();
        let mut expected: Vec<&str> = rows
            .iter()
            .filter(|x| wordchain_hangul::first_syllable(&x.word).unwrap() == first)
            .map(|x| x.word.as_str())
            .collect();
        expected.sort_unstable();
        let got = dict.words_starting_with(first, 0, 1000).unwrap();
        let got_words: Vec<&str> = got.iter().map(|(w, _)| w.as_str()).collect();
        assert_eq!(got_words, expected, "{first}");
        for (w, info) in &got {
            assert_eq!(Some(info), dict.lookup(w).unwrap().as_ref());
        }
    }
}

#[test]
fn start_match_runs_on_fixture_dictionary() {
    let dict = SqliteDictionary::open(&build_fixture_db("start")).unwrap();
    for seed in 0..20 {
        let mut game = GameState::new();
        let events = game
            .apply(
                &dict,
                Command::StartMatch {
                    config: MatchConfig::new(seed),
                },
            )
            .unwrap();
        let Event::MatchStarted { start_word, .. } = &events[0] else {
            panic!("{events:?}");
        };
        let info = dict.lookup(start_word).unwrap().unwrap();
        assert!(info.safe_without_allowlist, "{start_word}");
        assert!(info.difficulty <= Some(Difficulty::Intermediate));
        assert_ne!(start_word, "가나다");
    }
}

#[test]
fn opens_path_with_uri_special_characters() {
    let src = build_fixture_db("uri-src");
    let dir = work_dir("uri").join("사전 #1 ?100% 폴더");
    fs::create_dir_all(&dir).unwrap();
    let dst = dir.join("words.sqlite");
    fs::copy(src, &dst).unwrap();
    let dict = SqliteDictionary::open(&dst).unwrap();
    assert!(dict.lookup("기차").unwrap().is_some());
    // 같은 폴더에 다른 파일이 생기지 않는다(URI를 잘못 풀면 엉뚱한 새 파일이 생긴다).
    assert_eq!(fs::read_dir(&dir).unwrap().count(), 1);
}

#[test]
fn graded_words_query_uses_partial_index() {
    let path = build_fixture_db("graded-plan");
    let conn = Connection::open(&path).unwrap();
    let plan: String = conn
        .prepare(
            "EXPLAIN QUERY PLAN SELECT word, pos_flags, usage_flags, source_flags, categories, difficulty, safe_without_allowlist
               FROM words WHERE difficulty IS NOT NULL AND difficulty <= 2 ORDER BY word COLLATE BINARY",
        )
        .unwrap()
        .query_map([], |r| r.get::<_, String>(3))
        .unwrap()
        .map(Result::unwrap)
        .collect::<Vec<_>>()
        .join(" / ");
    assert!(plan.contains("idx_words_graded"), "{plan}");
    assert!(
        !plan.contains("TEMP B-TREE"),
        "정렬 없이 인덱스 순서로 읽어야 한다: {plan}"
    );
}

// ---------- 열기 실패 ----------

fn copy_db(name: &str) -> PathBuf {
    let src = build_fixture_db(&format!("{name}-src"));
    let dir = work_dir(name);
    let dst = dir.join("words.sqlite");
    fs::copy(src, &dst).unwrap();
    dst
}

#[test]
fn open_rejects_missing_or_non_sqlite_file() {
    let dir = work_dir("open-missing");
    let missing = dir.join("nothing.sqlite");
    assert!(matches!(
        SqliteDictionary::open(&missing),
        Err(DictOpenError::Open(_))
    ));
    assert!(!missing.exists(), "없는 파일을 새로 만들면 안 된다");

    let text = dir.join("text.sqlite");
    fs::write(&text, "사전이 아닌 그냥 글자 파일입니다. ".repeat(200)).unwrap();
    assert!(matches!(
        SqliteDictionary::open(&text),
        Err(DictOpenError::Open(_))
    ));
}

#[test]
fn open_rejects_wrong_application_id() {
    let path = copy_db("open-appid");
    Connection::open(&path)
        .unwrap()
        .pragma_update(None, "application_id", 0x1234_5678_i64)
        .unwrap();
    let err = SqliteDictionary::open(&path).unwrap_err();
    assert!(
        matches!(err, DictOpenError::Open(ref m) if m.contains("application_id")),
        "{err}"
    );
}

#[test]
fn open_rejects_other_schema_version() {
    let path = copy_db("open-version");
    Connection::open(&path)
        .unwrap()
        .pragma_update(None, "user_version", 1_i64)
        .unwrap();
    match SqliteDictionary::open(&path) {
        Err(DictOpenError::SchemaMismatch { found, supported }) => {
            assert_eq!((found, supported), (1, SUPPORTED_SCHEMA_VERSION));
        }
        other => panic!("{other:?}"),
    }
}

#[test]
fn open_rejects_missing_table_or_flags() {
    let path = copy_db("open-table");
    Connection::open(&path)
        .unwrap()
        .execute_batch("DROP TABLE first_char_summary;")
        .unwrap();
    let err = SqliteDictionary::open(&path).unwrap_err();
    assert!(
        matches!(err, DictOpenError::Open(ref m) if m.contains("first_char_summary")),
        "{err}"
    );

    let path = copy_db("open-flags");
    Connection::open(&path)
        .unwrap()
        .execute_batch("DELETE FROM meta WHERE key = 'flags';")
        .unwrap();
    assert!(matches!(
        SqliteDictionary::open(&path),
        Err(DictOpenError::Open(_))
    ));

    // 안전 프리셋 id가 빠진 meta.flags
    let path = copy_db("open-preset");
    Connection::open(&path)
        .unwrap()
        .execute(
            "UPDATE meta SET value = ?1 WHERE key = 'flags'",
            [r#"{"categories":{"1":"profanity: x","256":"specialized: y"}}"#],
        )
        .unwrap();
    let err = SqliteDictionary::open(&path).unwrap_err();
    assert!(
        matches!(err, DictOpenError::Open(ref m) if m.contains("sexual")),
        "{err}"
    );
}

#[test]
fn open_and_queries_do_not_touch_the_file() {
    let path = copy_db("read-only");
    let before = fs::read(&path).unwrap();
    {
        let dict = SqliteDictionary::open(&path).unwrap();
        let f = filter(&dict, &RuleOptions::default(), &[]);
        dict.lookup("사과").unwrap();
        dict.count_allowed_by_first_char(&f).unwrap();
        dict.graded_words(Difficulty::Advanced).unwrap();
        let mut game = GameState::new();
        game.apply(
            &dict,
            Command::StartMatch {
                config: MatchConfig::new(1),
            },
        )
        .unwrap();
        // 열려 있는 동안에도 보조 파일이 없다.
        let names: Vec<_> = fs::read_dir(path.parent().unwrap())
            .unwrap()
            .map(|e| e.unwrap().file_name())
            .collect();
        assert_eq!(names.len(), 1, "{names:?}");
    }
    assert_eq!(
        fs::read(&path).unwrap(),
        before,
        "파일 내용이 바뀌면 안 된다"
    );
}

/// dict-builder의 XML 픽스처로 전체 파이프라인(stage → app)을 돌린 DB도 열리고, 요약 표가 전수와 같다.
#[test]
fn opens_db_built_by_dict_builder_pipeline() {
    let fixtures =
        Path::new(env!("CARGO_MANIFEST_DIR")).join("../../tools/dict-builder/tests/fixtures");
    let dir = work_dir("pipeline");
    copy_dir(&fixtures.join("raw"), &dir.join("raw"));
    copy_dir(&fixtures.join("lists"), &dir.join("lists"));
    let staging = dir.join("staging").join("staging.db");
    dict_builder::staging::stage(&dict_builder::staging::StageOptions {
        raw_dir: dir.join("raw"),
        staging_path: staging.clone(),
        force: true,
        threads: 2,
    })
    .unwrap();
    dict_builder::app::build_app(&dict_builder::app::AppOptions {
        staging_path: staging,
        out_dir: dir.join("out"),
        lists_dir: dir.join("lists"),
        report_path: None,
        raw_dir: Some(dir.join("raw")),
        allow_stale: false,
        threads: 2,
        review_dir: None,
        baseline_path: None,
        update_baseline: false,
    })
    .unwrap();
    let path = dir.join("out").join("words.sqlite");
    let dict = SqliteDictionary::open(&path).unwrap();
    for f in filter_variants(&dict) {
        assert_eq!(
            dict.count_allowed_by_first_char(&f).unwrap(),
            brute_force_counts(&path, &f)
        );
    }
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

// ---------- 실제 앱 DB (있을 때만) ----------

fn real_db() -> Option<PathBuf> {
    let p = Path::new(env!("CARGO_MANIFEST_DIR")).join("../../data/build/dict/words.sqlite");
    if p.exists() {
        Some(p)
    } else {
        eprintln!("[건너뜀] 실제 앱 DB가 없습니다: {}", p.display());
        None
    }
}

fn ms(t: Instant) -> f64 {
    t.elapsed().as_secs_f64() * 1000.0
}

/// `words_starting_with` 호출 수를 세는 감싸개(실 DB 측정용).
struct CountingDict<'a> {
    inner: &'a SqliteDictionary,
    calls: std::cell::Cell<u32>,
}

impl WordLookup for CountingDict<'_> {
    fn resolve_categories(&self, ids: &[CategoryId]) -> Result<CategorySet, LookupError> {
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
        self.inner.graded_words(max)
    }
    fn words_starting_with(
        &self,
        first: char,
        offset: u32,
        limit: u32,
    ) -> Result<Vec<(String, WordInfo)>, LookupError> {
        self.calls.set(self.calls.get() + 1);
        self.inner.words_starting_with(first, offset, limit)
    }
}

/// 조회·대결 시작 준비 시간을 잰다(개발 PC). 시간은 출력만 하고, 정확성만 확인한다.
#[test]
fn real_db_timings() {
    let Some(path) = real_db() else { return };
    let mode = if cfg!(debug_assertions) {
        "debug"
    } else {
        "release"
    };

    let t = Instant::now();
    let dict = SqliteDictionary::open(&path).unwrap();
    eprintln!("[{mode}] open: {:.2} ms", ms(t));

    let default = filter(&dict, &RuleOptions::default(), &[]);

    // 요약 표 = 전수 계산 (실데이터)
    let t = Instant::now();
    let counts = dict.count_allowed_by_first_char(&default).unwrap();
    let count_ms = ms(t);
    let t = Instant::now();
    let brute = brute_force_counts(&path, &default);
    eprintln!(
        "[{mode}] count_allowed_by_first_char: {count_ms:.2} ms ({}글자, 합 {}), 전수 계산 {:.0} ms",
        counts.len(),
        counts.iter().map(|(_, n)| u64::from(*n)).sum::<u64>(),
        ms(t)
    );
    assert_eq!(counts, brute);
    let all_off = filter(
        &dict,
        &RuleOptions {
            allow_dialect: false,
            allow_north_korean: false,
            allow_archaic: false,
            allow_opendict_only: false,
            ..RuleOptions::default()
        },
        &["specialized", "religion", "military"],
    );
    assert_eq!(
        dict.count_allowed_by_first_char(&all_off).unwrap(),
        brute_force_counts(&path, &all_off)
    );

    // 단어 조회: 고정 순서로 뽑은 표본(있는 단어) + 없는 단어
    let graded = dict.graded_words(Difficulty::Advanced).unwrap();
    let sample: Vec<&str> = graded.iter().step_by(13).map(|(w, _)| w.as_str()).collect();
    // 1회차는 페이지를 처음 읽는 비용(파일 읽기)을 포함하고, 2회차는 SQLite 페이지 캐시에 올라온 뒤다.
    for pass in 1..=2 {
        let t = Instant::now();
        for w in &sample {
            assert!(dict.lookup(w).unwrap().is_some());
        }
        let hit_us = ms(t) * 1000.0 / sample.len() as f64;
        let misses: Vec<String> = sample.iter().map(|w| format!("{w}뷁")).collect();
        let t = Instant::now();
        for w in &misses {
            assert!(dict.lookup(w).unwrap().is_none());
        }
        let miss_us = ms(t) * 1000.0 / misses.len() as f64;
        eprintln!(
            "[{mode}] lookup {pass}회차: 있음 평균 {hit_us:.1} µs, 없음 평균 {miss_us:.1} µs (각 {}회)",
            sample.len()
        );
    }

    let t = Instant::now();
    let inter = dict.graded_words(Difficulty::Intermediate).unwrap();
    eprintln!(
        "[{mode}] graded_words(중급 이하): {:.2} ms ({}개)",
        ms(t),
        inter.len()
    );
    let words: Vec<&str> = inter.iter().map(|(w, _)| w.as_str()).collect();
    assert!(words.windows(2).all(|w| w[0] < w[1]));

    // 대결 시작 준비 전체(StartMatch = 카테고리 해석 + 요약 표 + 등급 단어 + 후보 계산 + 시작 단어 선택)
    let mut times = Vec::new();
    for seed in 0..10_u64 {
        let mut game = GameState::new();
        let t = Instant::now();
        let events = game
            .apply(
                &dict,
                Command::StartMatch {
                    config: MatchConfig::new(seed),
                },
            )
            .unwrap();
        times.push(ms(t));
        let Event::MatchStarted { start_word, .. } = &events[0] else {
            panic!("{events:?}");
        };
        let info = dict.lookup(start_word).unwrap().unwrap();
        assert!(info.safe_without_allowlist && default.allows(&info));
    }
    let mut sorted = times.clone();
    sorted.sort_by(f64::total_cmp);
    eprintln!(
        "[{mode}] StartMatch: 첫 {:.1} ms, 중앙값 {:.1} ms, 최대 {:.1} ms (10회)",
        times[0],
        sorted[sorted.len() / 2],
        sorted[sorted.len() - 1]
    );

    // 끝글자 확인(한방단어가 아닌 이을 단어가 있는가)에서 일어나는 `words_starting_with` 호출 수
    let counting = CountingDict {
        inner: &dict,
        calls: std::cell::Cell::new(0),
    };
    let mut per_match = Vec::new();
    for seed in 0..10_u64 {
        counting.calls.set(0);
        let mut game = GameState::new();
        game.apply(
            &counting,
            Command::StartMatch {
                config: MatchConfig::new(seed),
            },
        )
        .unwrap();
        per_match.push(counting.calls.get());
    }
    eprintln!("[{mode}] StartMatch 한 번의 words_starting_with 호출 수(seed 0..10): {per_match:?}");

    // 시작 단어 후보(기본 설정) 가운데 "한방단어가 아닌 이을 단어" 조건에서 떨어지는 수(전수)
    let dueum = RuleOptions::default().dueum();
    let count_map: BTreeMap<char, u32> = counts.iter().copied().collect();
    let conts = |next: &[char]| -> u32 {
        next.iter()
            .map(|c| count_map.get(c).copied().unwrap_or(0))
            .sum()
    };
    let is_dead_end = |w: &str| -> bool {
        wordchain_hangul::last_syllable(w).map_or(true, |l| {
            conts(&wordchain_hangul::next_chars(l, dueum)) == 0
        })
    };
    let mut memo: BTreeMap<char, bool> = BTreeMap::new();
    let (mut candidates, mut dropped, mut pool, mut pool_dropped) = (0u32, 0u32, 0u32, 0u32);
    for (w, info) in &inter {
        let ok = info.sources.krdict
            && info.nouns.common
            && info.usage.general
            && info.safe_without_allowlist
            && default.allows(info)
            && wordchain_hangul::syllable_count(w).is_ok_and(|n| n >= 2);
        if !ok {
            continue;
        }
        let last = wordchain_hangul::last_syllable(w).unwrap();
        let next = wordchain_hangul::next_chars(last, dueum);
        let c = conts(&next);
        if c == 0 {
            continue;
        }
        candidates += 1;
        let in_pool = c >= wordchain_core::START_WORD_MIN_CONTINUATIONS;
        pool += u32::from(in_pool);
        let exists = *memo.entry(last).or_insert_with(|| {
            next.iter().any(|&f| {
                let mut offset = 0;
                loop {
                    let page = dict.words_starting_with(f, offset, 256).unwrap();
                    if page.is_empty() {
                        return false;
                    }
                    if page
                        .iter()
                        .any(|(x, i)| default.allows(i) && !is_dead_end(x))
                    {
                        return true;
                    }
                    offset += 256;
                }
            })
        });
        if !exists {
            dropped += 1;
            pool_dropped += u32::from(in_pool);
        }
    }
    eprintln!(
        "[{mode}] 시작 단어 후보 {candidates}개(기준 이상 {pool}개) 중 새 조건에서 떨어지는 수 {dropped}개(기준 이상 중 {pool_dropped}개), 끝글자 {}종 확인",
        memo.len()
    );
}

/// 실제 DB의 모든 키가 `normalize_word`의 결과와 같다(D1).
#[test]
fn real_db_keys_are_normalized() {
    let Some(path) = real_db() else { return };
    let conn =
        Connection::open_with_flags(&path, rusqlite::OpenFlags::SQLITE_OPEN_READ_ONLY).unwrap();
    let mut stmt = conn.prepare("SELECT word FROM words").unwrap();
    let mut rows = stmt.query([]).unwrap();
    let mut n = 0_u32;
    while let Some(r) = rows.next().unwrap() {
        let w: String = r.get(0).unwrap();
        assert_eq!(wordchain_hangul::normalize_word(&w).unwrap(), w);
        n += 1;
    }
    assert!(n > 0);
    // 빈 집합 확인(실 DB에서도)
    let dict = SqliteDictionary::open(&path).unwrap();
    assert_eq!(
        dict.resolve_categories(&[]).unwrap(),
        CategorySet::default()
    );
    let _: Option<WordInfo> = dict.lookup("사과").unwrap();
}
