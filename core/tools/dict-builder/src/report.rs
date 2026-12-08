//! 빌드 리포트(JSON). **부적절한 단어 표본이 들어가므로 앱 번들·저장소에 넣지 않는다**
//! (기본 경로 `core/data/build/report/`, gitignore됨). kid-safety-reviewer 검토 입력이다.

use std::collections::{BTreeMap, HashMap};

use rusqlite::Connection;
use serde_json::{json, Map, Value};
use wordchain_hangul::{first_syllable, last_syllable, next_chars, DueumOptions};

use crate::app::{WordAgg, WordRow};
use crate::error::Result;
use crate::flags::*;
use crate::rules::Rules;
use crate::util::sha256_hex;

/// 리포트 목록 하나에 넣는 최대 단어 수.
pub const LIST_CAP: usize = 2000;
/// 카테고리별 표본 수.
pub const SAMPLE_SIZE: usize = 20;
/// 시작 단어 후보의 "이을 단어 수" 구간 기준.
pub const FOLLOW_THRESHOLDS: [usize; 7] = [1, 10, 30, 100, 300, 1000, 3000];

/// 리포트 입력.
pub struct ReportInput<'a> {
    /// 스테이징 DB
    pub conn: &'a Connection,
    /// 표기별 집계
    pub map: &'a BTreeMap<String, WordAgg>,
    /// 앱 DB 행
    pub rows: &'a [WordRow],
    /// 이전 앱 DB(있으면, 이번 빌드가 덮어쓴 출력 폴더의 DB)
    pub previous: Option<&'a BTreeMap<String, WordRow>>,
    /// 이전 앱 DB 파일의 SHA-256
    pub previous_sha256: Option<&'a str>,
    /// 고정 비교 기준 DB(있으면)
    pub baseline: Option<&'a BTreeMap<String, WordRow>>,
    /// 기준 DB 정보(경로, 해시, 규칙 해시) 또는 null
    pub baseline_info: &'a Value,
    /// 규칙
    pub rules: &'a Rules,
    /// manifest 내용
    pub manifest: &'a Value,
    /// 단계별 시간
    pub timings_ms: &'a BTreeMap<String, u128>,
    /// 원본 검사 메모
    pub raw_check: &'a str,
}

/// 결정론적 "무작위" 표본: 표기의 SHA-256 순으로 앞에서 `n`개.
pub fn sample<'a>(words: impl Iterator<Item = &'a str>, n: usize) -> Vec<String> {
    let mut keyed: Vec<(String, &str)> = words.map(|w| (sha256_hex(w.as_bytes()), w)).collect();
    keyed.sort();
    keyed
        .into_iter()
        .take(n)
        .map(|(_, w)| w.to_string())
        .collect()
}

fn capped(words: &[&str]) -> Value {
    json!({
        "count": words.len(),
        "words": words.iter().take(LIST_CAP).collect::<Vec<_>>(),
        "truncated": words.len() > LIST_CAP,
    })
}

fn count_by<F: Fn(&WordRow) -> u32>(rows: &[&WordRow], f: F) -> Map<String, Value> {
    let mut m: BTreeMap<u32, usize> = BTreeMap::new();
    for r in rows {
        *m.entry(f(r)).or_default() += 1;
    }
    m.into_iter()
        .map(|(k, v)| (k.to_string(), json!(v)))
        .collect()
}

fn cat_names(bits: u32) -> String {
    CATEGORIES
        .iter()
        .filter(|(_, b, _)| bits & b != 0)
        .map(|(id, _, _)| *id)
        .collect::<Vec<_>>()
        .join(",")
}

/// 리포트를 만든다.
pub fn build_report(inp: ReportInput<'_>) -> Result<Value> {
    let rows = inp.rows;
    let all: Vec<&WordRow> = rows.iter().collect();
    let playable: Vec<&WordRow> = rows.iter().filter(|r| r.is_playable()).collect();

    // --- 사전별 (스테이징) ---
    let mut per_dict = Map::new();
    {
        let mut stmt = inp.conn.prepare(
            "SELECT dict, COUNT(*), SUM(bytes), SUM(item_count), SUM(entry_count), SUM(sense_count),
                    SUM(duplicate_senses), SUM(control_chars_removed), MIN(source_build_date), MAX(source_build_date)
             FROM source_file GROUP BY dict ORDER BY dict",
        )?;
        let it = stmt.query_map([], |r| {
            Ok((
                r.get::<_, String>(0)?,
                json!({
                    "files": r.get::<_, i64>(1)?,
                    "bytes": r.get::<_, i64>(2)?,
                    "items": r.get::<_, i64>(3)?,
                    "entries": r.get::<_, i64>(4)?,
                    "senses": r.get::<_, i64>(5)?,
                    "duplicate_senses": r.get::<_, i64>(6)?,
                    "control_chars_removed": r.get::<_, i64>(7)?,
                    "source_build_date_min": r.get::<_, Option<String>>(8)?,
                    "source_build_date_max": r.get::<_, Option<String>>(9)?,
                }),
            ))
        })?;
        for x in it {
            let (d, mut v) = x?;
            if let (Some(dict), Some(obj)) = (Dict::parse(&d), v.as_object_mut()) {
                let bit = dict.source_bit();
                obj.insert(
                    "app_rows".into(),
                    json!(all.iter().filter(|r| r.source_flags & bit != 0).count()),
                );
                obj.insert(
                    "app_playable_nouns".into(),
                    json!(playable
                        .iter()
                        .filter(|r| r.source_flags & bit != 0)
                        .count()),
                );
            }
            per_dict.insert(d, v);
        }
    }

    // --- 제어 문자 위치 ---
    let mut ctrl = Vec::new();
    {
        let mut stmt = inp.conn.prepare(
            "SELECT path, byte_offset, line, byte FROM control_char ORDER BY path, byte_offset",
        )?;
        let it = stmt.query_map([], |r| {
            Ok(json!({
                "path": r.get::<_, String>(0)?,
                "byte_offset": r.get::<_, i64>(1)?,
                "line": r.get::<_, i64>(2)?,
                "byte": format!("0x{:02X}", r.get::<_, i64>(3)?),
            }))
        })?;
        for x in it {
            ctrl.push(x?);
        }
    }

    // --- 품사 ---
    let mut pos_bits = Map::new();
    for (bit, name) in [
        (POS_NOUN_COMMON, "noun_common"),
        (POS_NOUN_PLACE, "noun_place"),
        (POS_NOUN_PROPER_OTHER, "noun_proper_other"),
        (POS_NOUN_DEPENDENT, "noun_dependent"),
        (POS_NOUN_MIXED, "noun_mixed_pos"),
        (POS_OTHER, "other_pos"),
    ] {
        pos_bits.insert(
            name.into(),
            json!(all.iter().filter(|r| r.pos_flags & bit != 0).count()),
        );
    }
    let not_noun_only = all
        .iter()
        .filter(|r| r.pos_flags & (POS_PLAYABLE | POS_NOUN_PROPER_OTHER) == 0)
        .count();
    let proper_other_only = all
        .iter()
        .filter(|r| r.pos_flags & POS_PLAYABLE == 0 && r.pos_flags & POS_NOUN_PROPER_OTHER != 0)
        .count();
    let place_only = all
        .iter()
        .filter(|r| r.pos_flags & POS_PLAYABLE == POS_NOUN_PLACE)
        .count();

    // --- 어휘 구분 ---
    let mut usage_bits = Map::new();
    for (bit, name) in [
        (USAGE_GENERAL, "general"),
        (USAGE_DIALECT, "dialect"),
        (USAGE_NORTH, "north_korean"),
        (USAGE_ARCHAIC, "archaic"),
        (USAGE_OPENDICT_ONLY, "opendict_only_general"),
    ] {
        usage_bits.insert(
            name.into(),
            json!(playable.iter().filter(|r| r.usage_flags & bit != 0).count()),
        );
    }

    // --- 카테고리 ---
    let mut categories = Map::new();
    for (id, bit, name) in CATEGORIES {
        let words: Vec<&str> = all
            .iter()
            .filter(|r| r.categories & bit != 0)
            .map(|r| r.word.as_str())
            .collect();
        let play_n = playable.iter().filter(|r| r.categories & bit != 0).count();
        categories.insert(
            id.into(),
            json!({
                "name": name,
                "bit": bit,
                "rows": words.len(),
                "playable_nouns": play_n,
                "sample": sample(words.iter().copied(), SAMPLE_SIZE),
            }),
        );
    }

    // --- 규칙별 적중 단어 수(앱 DB 행 기준) ---
    let mut rule_words: BTreeMap<String, usize> = BTreeMap::new();
    for r in rows {
        if let Some(a) = inp.map.get(&r.word) {
            let mut ids: Vec<&str> = a.hits.iter().map(|h| h.rule_id.as_str()).collect();
            ids.sort_unstable();
            ids.dedup();
            for id in ids {
                *rule_words.entry(id.to_string()).or_default() += 1;
            }
        }
    }

    // --- 오분류 의심 ---
    let mut ref_only = Vec::new();
    let mut homonym_union = Vec::new();
    let mut non_noun_sense_only = Vec::new();
    let mut allow_rescued = Vec::new();
    for r in &playable {
        let Some(a) = inp.map.get(&r.word) else {
            continue;
        };
        let safety = r.categories & CAT_SAFETY_MASK;
        if a.bits_allowed & CAT_SAFETY_MASK != 0 {
            allow_rescued.push(r.word.as_str());
        }
        if safety == 0 {
            continue;
        }
        let direct = (a.bits_pattern | a.bits_domain | a.bits_deny) & CAT_SAFETY_MASK;
        if direct == 0 && a.bits_ref != 0 {
            ref_only.push(r.word.as_str());
        }
        if a.bits_deny & CAT_SAFETY_MASK == 0 && a.bits_pattern & CAT_SAFETY_MASK != 0 {
            if a.bits_pattern_from_playable == 0 {
                non_noun_sense_only.push(r.word.as_str());
            } else if a.play_senses_safety_hit < a.play_senses_count() {
                homonym_union.push(r.word.as_str());
            }
        }
    }

    // --- 시작 단어 후보 ---
    let start = start_candidates(rows);

    // --- 원어 구분 규칙(B안)으로 풀린 단어 ---
    let mut origin_lifted: Vec<&str> = Vec::new();
    let mut origin_freed: Vec<&str> = Vec::new();
    for r in rows {
        let Some(a) = inp.map.get(&r.word) else {
            continue;
        };
        if origin_split_lifted(a) != 0 {
            origin_lifted.push(r.word.as_str());
            if r.categories & CAT_SAFETY_MASK == 0 {
                origin_freed.push(r.word.as_str());
            }
        }
    }

    // --- 참조어 상속 축소(순수 변이형만 연쇄)로 풀린 단어 ---
    let chain_lifted: Vec<&str> = rows
        .iter()
        .filter(|r| {
            inp.map
                .get(&r.word)
                .is_some_and(|a| chain_reduction_lost(a) != 0)
        })
        .map(|r| r.word.as_str())
        .collect();

    // --- 패턴 키워드 자체가 표제어인데 그 비트가 없음(검토 #4) ---
    let keyword_missing = keyword_headword_check(inp.map, inp.rules);
    let keyword_words: Vec<String> = keyword_missing
        .iter()
        .map(|k| format!("{}\t{}\t{}", k.word, k.rule_id, cat_names(k.missing)))
        .collect();

    // --- 등급별 차단 비율(기초 일반어, 낼 수 있는 명사) ---
    let mut level_blocked = Map::new();
    for (lv, name) in [(1u8, "beginner"), (2, "intermediate"), (3, "advanced")] {
        let set: Vec<&&WordRow> = playable
            .iter()
            .filter(|r| r.difficulty == Some(lv) && r.usage_flags & USAGE_GENERAL != 0)
            .collect();
        let blocked = set
            .iter()
            .filter(|r| r.categories & CAT_SAFETY_MASK != 0)
            .count();
        let not_safe_raw = set.iter().filter(|r| !r.safe_without_allowlist).count();
        level_blocked.insert(
            name.into(),
            json!({
                "total": set.len(),
                "blocked": blocked,
                "blocked_ratio": if set.is_empty() { 0.0 } else { blocked as f64 / set.len() as f64 },
                "not_safe_without_allowlist": not_safe_raw,
            }),
        );
    }
    let (max_all, max_play) = crate::app::max_syllables(rows);
    let longest: Vec<&str> = rows
        .iter()
        .filter(|r| wordchain_hangul::syllable_count(&r.word).unwrap_or(0) == max_all)
        .map(|r| r.word.as_str())
        .collect();

    // --- 이전 DB와 차이 ---
    let cur_sha = inp.manifest["db"]["sha256"].as_str();
    let diff = match inp.previous {
        None => json!(null),
        Some(prev) => {
            let mut d = diff_report(prev, rows);
            if let Some(o) = d.as_object_mut() {
                o.insert("previous_sha256".into(), json!(inp.previous_sha256));
                o.insert(
                    "identical_to_current".into(),
                    json!(inp.previous_sha256.is_some() && inp.previous_sha256 == cur_sha),
                );
                o.insert("note".into(), json!("직전 빌드(같은 출력 폴더)와의 차이. 같은 규칙으로 다시 빌드하면 0이다 — 검토 기준은 diff_from_baseline"));
            }
            d
        }
    };
    let diff_baseline = match inp.baseline {
        None => json!(null),
        Some(base) => {
            let mut d = diff_report(base, rows);
            if let Some(o) = d.as_object_mut() {
                o.insert("baseline".into(), inp.baseline_info.clone());
            }
            d
        }
    };

    let source_combos = count_by(&playable, |r| r.source_flags);
    let usage_combos = count_by(&playable, |r| r.usage_flags);
    let difficulty: Map<String, Value> = {
        let mut m: BTreeMap<String, usize> = BTreeMap::new();
        for r in &playable {
            let k = r.difficulty.map_or("none".to_string(), |d| d.to_string());
            *m.entry(k).or_default() += 1;
        }
        m.into_iter().map(|(k, v)| (k, json!(v))).collect()
    };

    Ok(json!({
        "note": "부적절한 단어 표본이 들어 있다. 앱 번들·저장소에 넣지 말 것.",
        "manifest": inp.manifest,
        "raw_check": inp.raw_check,
        "timings_ms": inp.timings_ms,
        "dicts": per_dict,
        "control_chars_removed": ctrl,
        "rows": {
            "total": rows.len(),
            "playable_nouns": playable.len(),
            "default_allowed": rows.iter().filter(|r| r.is_default_allowed()).count(),
            "not_noun_only": not_noun_only,
            "proper_other_only": proper_other_only,
            "place_only": place_only,
            "pos_bits": pos_bits,
        },
        "source_combinations_playable": source_combos,
        "usage_bits_playable": usage_bits,
        "usage_combinations_playable": usage_combos,
        "difficulty_playable": difficulty,
        "categories": categories,
        "rule_hits_words": rule_words,
        "rules_loaded": {
            "definition_patterns": inp.rules.patterns.len(),
            "domain_rules": inp.rules.domain_rules.len(),
            "reference_rules": inp.rules.reference_rules.len(),
            "denylist": inp.rules.denylist.len(),
            "allowlist": inp.rules.allowlist.len(),
        },
        "suspects": {
            "reference_only": capped(&ref_only),
            "homonym_union_some_sense_clean": capped(&homonym_union),
            "hit_only_in_non_noun_or_phrase_sense": capped(&non_noun_sense_only),
            "allowlist_rescued": capped(&allow_rescued),
        },
        "start_word_candidates": start,
        "level_blocked_general": level_blocked,
        "max_syllables": { "all": max_all, "playable_nouns": max_play, "longest_rows": capped(&longest) },
        "safe_without_allowlist": {
            "rows_false": rows.iter().filter(|r| !r.safe_without_allowlist).count(),
            "default_allowed_but_false": rows.iter().filter(|r| r.is_default_allowed() && !r.safe_without_allowlist).count(),
        },
        "origin_split_rule": {
            "definition": "원어 구분 규칙(B안): 기초사전 명사 표기에서 기초사전 원어와 다른 동형어 뜻에서만 생긴 안전 비트를 차단에 쓰지 않음",
            "rows_with_bits_lifted": capped(&origin_lifted),
            "rows_fully_unblocked": capped(&origin_freed),
        },
        "reference_chain_reduction": {
            "definition": "allowlist·B안 없이, 참조어 상속을 제한 없이 연쇄했을 때보다 안전 비트가 줄어든 행",
            "rows_with_bits_lost": chain_lifted.len(),
        },
        "keyword_headwords_missing_bit": {
            "count": keyword_words.len(),
            "entries": keyword_words.iter().take(LIST_CAP).collect::<Vec<_>>(),
        },
        "diff_from_previous": diff,
        "diff_from_baseline": diff_baseline,
    }))
}

/// 시작 단어 후보(기초 초급·중급, 일반어, 안전 프리셋 통과) 수와 "이을 단어 수" 분포.
///
/// 이을 단어 수 = 기본 설정 허용 단어 가운데 `next_chars(끝 글자)`(두음법칙 기본값: 정방향 ON) 로 시작하는 단어 수.
pub fn start_candidates(rows: &[WordRow]) -> Value {
    let mut by_first: HashMap<char, usize> = HashMap::new();
    for r in rows.iter().filter(|r| r.is_default_allowed()) {
        if let Ok(c) = first_syllable(&r.word) {
            *by_first.entry(c).or_default() += 1;
        }
    }
    let opts = DueumOptions::default();
    let mut out = Map::new();
    for (key, levels) in [
        ("beginner", vec![1u8]),
        ("intermediate", vec![2u8]),
        ("beginner_or_intermediate", vec![1u8, 2u8]),
    ] {
        let graded_general: Vec<&WordRow> = rows
            .iter()
            .filter(|r| {
                r.is_default_allowed()
                    && r.usage_flags & USAGE_GENERAL != 0
                    && r.difficulty.is_some_and(|d| levels.contains(&d))
            })
            .collect();
        let cands: Vec<&WordRow> = graded_general
            .iter()
            .copied()
            .filter(|r| r.safe_without_allowlist)
            .collect();
        let excluded_by_safe = graded_general.len() - cands.len();
        let follow: Vec<usize> = cands
            .iter()
            .map(|r| {
                last_syllable(&r.word)
                    .map(|c| {
                        next_chars(c, opts)
                            .iter()
                            .map(|n| by_first.get(n).copied().unwrap_or(0))
                            .sum()
                    })
                    .unwrap_or(0)
            })
            .collect();
        let mut dist = Map::new();
        for t in FOLLOW_THRESHOLDS {
            dist.insert(
                format!(">={t}"),
                json!(follow.iter().filter(|f| **f >= t).count()),
            );
        }
        let mut sorted = follow.clone();
        sorted.sort_unstable();
        let pct = |p: usize| -> usize {
            if sorted.is_empty() {
                0
            } else {
                sorted[(sorted.len() - 1) * p / 100]
            }
        };
        out.insert(
            key.into(),
            json!({
                "candidates": cands.len(),
                "excluded_by_safe_without_allowlist": excluded_by_safe,
                "follow_count_at_least": dist,
                "follow_count_percentiles": {"p10": pct(10), "p25": pct(25), "p50": pct(50), "p75": pct(75), "p90": pct(90)},
            }),
        );
    }
    out.insert(
        "definition".into(),
        json!("기초 등급(초급/중급) + 일반어 + 기본 허용(안전 프리셋 통과) + safe_without_allowlist. 이을 단어 수는 기본 허용 단어 중 두음법칙 정방향 기본값의 다음 글자로 시작하는 수"),
    );
    Value::Object(out)
}

/// 이전 앱 DB와의 차이.
pub fn diff_report(prev: &BTreeMap<String, WordRow>, rows: &[WordRow]) -> Value {
    let cur: BTreeMap<&str, &WordRow> = rows.iter().map(|r| (r.word.as_str(), r)).collect();
    let added: Vec<&str> = cur
        .keys()
        .filter(|w| !prev.contains_key(**w))
        .copied()
        .collect();
    let removed: Vec<&str> = prev
        .keys()
        .filter(|w| !cur.contains_key(w.as_str()))
        .map(String::as_str)
        .collect();
    let mut cat_changed = 0usize;
    let mut flags_changed = 0usize;
    let mut newly_safety: Vec<&str> = Vec::new();
    let mut safety_cleared: Vec<&str> = Vec::new();
    let mut per_cat: BTreeMap<String, (i64, i64)> = BTreeMap::new();
    for (w, r) in &cur {
        let Some(p) = prev.get(*w) else { continue };
        if p.categories != r.categories {
            cat_changed += 1;
            for (id, bit, _) in CATEGORIES {
                let e = per_cat.entry(id.to_string()).or_default();
                if r.categories & bit != 0 && p.categories & bit == 0 {
                    e.0 += 1;
                } else if r.categories & bit == 0 && p.categories & bit != 0 {
                    e.1 += 1;
                }
            }
        }
        if (p.pos_flags, p.usage_flags, p.source_flags, p.difficulty)
            != (r.pos_flags, r.usage_flags, r.source_flags, r.difficulty)
        {
            flags_changed += 1;
        }
        let (ps, rs) = (
            p.categories & CAT_SAFETY_MASK,
            r.categories & CAT_SAFETY_MASK,
        );
        if ps == 0 && rs != 0 {
            newly_safety.push(w);
        } else if ps != 0 && rs == 0 {
            safety_cleared.push(w);
        }
    }
    let added_safety: Vec<&str> = added
        .iter()
        .filter(|w| {
            cur.get(**w)
                .is_some_and(|r| r.categories & CAT_SAFETY_MASK != 0)
        })
        .copied()
        .collect();
    json!({
        "previous_rows": prev.len(),
        "current_rows": rows.len(),
        "added": capped(&added),
        "removed": capped(&removed),
        "added_with_safety_category": capped(&added_safety),
        "categories_changed": cat_changed,
        "other_flags_changed": flags_changed,
        "per_category_added_removed": per_cat.into_iter().map(|(k, (a, r))| (k, json!({"added": a, "removed": r}))).collect::<Map<String, Value>>(),
        "newly_safety_flagged": capped(&newly_safety),
        "safety_cleared": capped(&safety_cleared),
        "category_names_of_newly_flagged_sample": newly_safety.iter().take(50).map(|w| json!([w, cur.get(w).map(|r| cat_names(r.categories))])).collect::<Vec<_>>(),
    })
}

/// 원어 구분 규칙으로 실제로 빠진 안전 비트(allowlist로도 뺀 비트·상속으로 다시 받은 비트 제외).
pub fn origin_split_lifted(a: &WordAgg) -> u32 {
    a.bits_origin_split & !a.categories & !a.bits_allowed & CAT_SAFETY_MASK
}

/// 참조어 상속 축소로 잃은 안전 비트(allowlist·B안 없는 비교 계산 기준).
pub fn chain_reduction_lost(a: &WordAgg) -> u32 {
    a.categories_raw_unlimited & !a.categories_raw & CAT_SAFETY_MASK
}

/// 패턴 키워드 점검 결과 한 줄.
#[derive(Debug, Clone, PartialEq, Eq)]
pub struct KeywordMissing {
    /// 키워드와 같은 표제어(앱 DB 행)
    pub word: String,
    /// 키워드를 가진 패턴 규칙 ID
    pub rule_id: String,
    /// 그 표제어에 없는 패턴 비트(안전 5종)
    pub missing: u32,
}

/// 조사·어미로 보고 떼어 볼 끝말(긴 것부터).
const KEYWORD_SUFFIXES: [&str; 19] = [
    "으로", "에서", "에게", "하는", "하여", "하게", "하고", "한", "을", "를", "이", "가", "은",
    "는", "의", "에", "로", "과", "와",
];

/// 패턴 조건 문자열에서 표제어 후보 낱말을 뽑는다: 괄호 안(한자 등)을 버리고, 공백으로 나누고,
/// 한글 음절만 남긴 뒤, 그대로와 끝 조사를 뗀 형태를 후보로 낸다.
///
/// ```
/// use dict_builder::report::keyword_candidates;
/// let c = keyword_candidates("고문(拷問)을 하다");
/// assert!(c.contains(&"고문".to_string()));
/// assert!(keyword_candidates("술을").contains(&"술".to_string()));
/// ```
pub fn keyword_candidates(term: &str) -> Vec<String> {
    let mut cleaned = String::new();
    let mut depth = 0usize;
    for c in term.chars() {
        match c {
            '(' | '（' => depth += 1,
            ')' | '）' => depth = depth.saturating_sub(1),
            _ if depth == 0 => cleaned.push(c),
            _ => {}
        }
    }
    let mut out: Vec<String> = Vec::new();
    for tok in cleaned.split_whitespace() {
        let t: String = tok
            .chars()
            .filter(|c| wordchain_hangul::is_hangul_syllable(*c))
            .collect();
        if t.is_empty() {
            continue;
        }
        if !out.contains(&t) {
            out.push(t.clone());
        }
        for suf in KEYWORD_SUFFIXES {
            if let Some(stem) = t.strip_suffix(suf) {
                if !stem.is_empty() && !out.iter().any(|o| o == stem) {
                    out.push(stem.to_string());
                }
            }
        }
    }
    out
}

/// 패턴 키워드 자체가 앱 DB 표제어(2음절 이상)인데 그 패턴의 안전 비트를 갖지 않는 경우(검토 권고 #4).
/// 뜻풀이에 그 말이 들어간 **다른** 단어는 잡히지만, 그 말 자체는 뜻풀이가 중립이면 빠지는 구멍을 찾는다.
/// 결과는 사람이 검토해 denylist에 넣을지 정한다(자동으로 막지 않는다).
pub fn keyword_headword_check(
    map: &BTreeMap<String, WordAgg>,
    rules: &Rules,
) -> Vec<KeywordMissing> {
    let mut out: BTreeMap<(String, String), u32> = BTreeMap::new();
    for p in &rules.patterns {
        let safety = p.categories & CAT_SAFETY_MASK;
        if safety == 0 {
            continue;
        }
        for t in p.terms.iter().filter(|t| !t.negate && !t.mask) {
            for cand in keyword_candidates(&t.text) {
                let Some(a) = map.get(&cand) else { continue };
                if !(a.has_word_unit && a.syllables >= 2) {
                    continue;
                }
                let missing = safety & !a.categories;
                if missing != 0 {
                    *out.entry((cand, p.id.clone())).or_default() |= missing;
                }
            }
        }
    }
    out.into_iter()
        .map(|((word, rule_id), missing)| KeywordMissing {
            word,
            rule_id,
            missing,
        })
        .collect()
}

/// 카테고리 비트를 이름 목록으로(쉼표 구분).
pub fn category_names(bits: u32) -> String {
    cat_names(bits)
}
