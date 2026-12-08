//! 사람 검토용 텍스트 파일(`app --review-dir DIR`).
//!
//! **부적절한 단어와 뜻풀이가 그대로 들어가므로 저장소·앱 번들에 넣지 않는다.** 세션 임시 폴더 같은 저장소 밖 경로에 쓴다.
//! kid-safety-reviewer 검토 권고(2026-12-04) #4·#7·#8과 "기초사전 뜻 자체에 걸린 말", 원어 구분 규칙(B안) 결과를 낸다.

use std::collections::BTreeMap;
use std::fmt::Write as _;
use std::fs;
use std::path::{Path, PathBuf};

use rusqlite::Connection;

use crate::app::{WordAgg, WordRow};
use crate::error::{IoContext, Result};
use crate::flags::*;
use crate::report::{
    category_names, chain_reduction_lost, keyword_headword_check, origin_split_lifted, sample,
};

/// 뜻풀이를 줄여 보여 줄 최대 글자 수
const DEF_CHARS: usize = 90;

/// #8 표본: (비트, 목표 수). 앞의 비트일수록 우선한다.
const CHAIN_SAMPLE_QUOTA: [(u32, usize); 5] = [
    (CAT_PROFANITY, 60),
    (CAT_SEXUAL, 50),
    (CAT_VIOLENCE, 30),
    (CAT_HATE, 30),
    (CAT_SUBSTANCE, 30),
];

fn short(s: &str) -> String {
    let one_line: String = s
        .chars()
        .map(|c| if c == '\n' || c == '\t' { ' ' } else { c })
        .collect();
    if one_line.chars().count() > DEF_CHARS {
        let mut t: String = one_line.chars().take(DEF_CHARS).collect();
        t.push('…');
        t
    } else {
        one_line
    }
}

fn names_or_dash(bits: u32) -> String {
    let n = category_names(bits & CAT_SAFETY_MASK);
    if n.is_empty() {
        "-".to_string()
    } else {
        n
    }
}

fn level(d: Option<u8>) -> &'static str {
    match d {
        Some(1) => "초급",
        Some(2) => "중급",
        Some(3) => "고급",
        _ => "-",
    }
}

struct Defs<'c> {
    conn: &'c Connection,
}

impl Defs<'_> {
    /// 사전·뜻 ID로 뜻풀이
    fn sense(&self, dict: &str, sense_id: &str) -> Result<Option<String>> {
        let mut stmt = self
            .conn
            .prepare_cached("SELECT definition FROM sense WHERE dict = ?1 AND sense_id = ?2")?;
        let mut rows = stmt.query([dict, sense_id])?;
        match rows.next()? {
            Some(r) => Ok(r.get::<_, Option<String>>(0)?.map(|d| short(&d))),
            None => Ok(None),
        }
    }

    /// 표기의 뜻(사전, 품사, 뜻풀이) 최대 `n`개
    fn of_word(&self, word: &str, n: usize) -> Result<Vec<String>> {
        let mut stmt = self.conn.prepare_cached(
            "SELECT e.dict, s.pos, s.definition FROM entry e JOIN sense s ON s.dict = e.dict AND s.entry_id = e.entry_id
             WHERE e.norm = ?1 ORDER BY e.dict, s.sense_id",
        )?;
        let mut rows = stmt.query([word])?;
        let mut out = Vec::new();
        while let Some(r) = rows.next()? {
            if out.len() >= n {
                break;
            }
            let d: String = r.get(0)?;
            let p: Option<String> = r.get(1)?;
            let def: Option<String> = r.get(2)?;
            out.push(format!(
                "{d}/{}: {}",
                p.unwrap_or_else(|| "-".into()),
                short(&def.unwrap_or_default())
            ));
        }
        Ok(out)
    }
}

/// 안전 비트에 관한 근거 줄들(패턴 근거는 뜻풀이 포함). `only_dict`가 있으면 그 사전 근거만.
fn hit_lines(defs: &Defs<'_>, a: &WordAgg, only_dict: Option<&str>) -> Result<Vec<String>> {
    let mut out = Vec::new();
    let mut seen: Vec<(String, String, String)> = Vec::new();
    for h in &a.hits {
        if h.categories & CAT_SAFETY_MASK == 0 {
            continue;
        }
        if let Some(d) = only_dict {
            if h.dict != d {
                continue;
            }
        }
        let key = (h.rule_id.clone(), h.dict.clone(), h.detail.clone());
        if seen.contains(&key) {
            continue;
        }
        seen.push(key);
        let def = if h.dict.is_empty() {
            None
        } else {
            defs.sense(&h.dict, &h.detail)?
        };
        out.push(match def {
            Some(d) => format!(
                "    {} [{}] {}:{} — {}",
                h.rule_id,
                names_or_dash(h.categories),
                h.dict,
                h.detail,
                d
            ),
            None => format!(
                "    {} [{}] {}",
                h.rule_id,
                names_or_dash(h.categories),
                h.detail
            ),
        });
    }
    Ok(out)
}

fn header(title: &str, purpose: &str, count: usize) -> String {
    format!(
        "# {title}\n# {purpose}\n# 수: {count}\n# 이 파일에는 부적절한 단어·뜻풀이가 들어 있다. 저장소·앱 번들에 넣지 말 것(dict-builder app --review-dir 산출물).\n\n"
    )
}

fn write(dir: &Path, name: &str, text: &str, files: &mut Vec<PathBuf>) -> Result<()> {
    let p = dir.join(name);
    fs::write(&p, text).at(&p)?;
    files.push(p);
    Ok(())
}

/// 검토용 텍스트 파일을 모두 쓰고 경로 목록을 돌려준다.
pub fn write_review_files(
    dir: &Path,
    conn: &Connection,
    map: &BTreeMap<String, WordAgg>,
    rows: &[WordRow],
    rules: &crate::rules::Rules,
    baseline: Option<&BTreeMap<String, WordRow>>,
) -> Result<Vec<PathBuf>> {
    fs::create_dir_all(dir).at(dir)?;
    let defs = Defs { conn };
    let mut files = vec![write_keyword_file(dir, map, rules)?];
    let row_of: BTreeMap<&str, &WordRow> = rows.iter().map(|r| (r.word.as_str(), r)).collect();

    // --- 기초사전 뜻 자체에 걸린 초급·중급 일반어 ---
    {
        let mut body = String::new();
        let mut n = 0usize;
        for r in rows.iter().filter(|r| {
            r.is_playable()
                && r.usage_flags & USAGE_GENERAL != 0
                && matches!(r.difficulty, Some(1) | Some(2))
                && r.categories & CAT_SAFETY_MASK != 0
        }) {
            let Some(a) = map.get(&r.word) else { continue };
            let kr = hit_lines(&defs, a, Some(Dict::Krdict.as_str()))?;
            if kr.is_empty() {
                continue;
            }
            n += 1;
            let _ = writeln!(
                body,
                "{}\t{}\t차단 비트: {}",
                r.word,
                level(r.difficulty),
                names_or_dash(r.categories)
            );
            for l in kr {
                let _ = writeln!(body, "{l}");
            }
            let others: Vec<String> = hit_lines(&defs, a, None)?
                .into_iter()
                .filter(|l| !l.contains(" krdict:"))
                .collect();
            if !others.is_empty() {
                let _ = writeln!(body, "  (다른 근거)");
                for l in others {
                    let _ = writeln!(body, "{l}");
                }
            }
            body.push('\n');
        }
        let text = header(
            "기초사전 뜻 자체가 안전 패턴에 걸린 초급·중급 일반어 (allowlist 적용 뒤에도 막힌 것)",
            "검토 요청: 기초사전 뜻풀이에 패턴 낱말이 들어 있어 막힌 생활어가 있는지. 풀 것은 allowlist 후보로 표시",
            n,
        ) + &body;
        write(dir, "review_krdict_sense_hit.txt", &text, &mut files)?;
    }

    // --- #7 명사 뜻은 깨끗하고 동사·구 뜻에서만 걸림 (allowlist 적용 전 기준) ---
    {
        let mut all = String::new();
        let mut proposal = String::new();
        let (mut n, mut np) = (0usize, 0usize);
        for r in rows.iter().filter(|r| r.is_playable()) {
            let Some(a) = map.get(&r.word) else { continue };
            if a.categories_raw & CAT_SAFETY_MASK == 0
                || a.bits_deny & CAT_SAFETY_MASK != 0
                || a.bits_pattern & CAT_SAFETY_MASK == 0
                || a.bits_pattern_from_playable != 0
            {
                continue;
            }
            n += 1;
            let state = if r.categories & CAT_SAFETY_MASK == 0 {
                "현재 허용(allowlist 또는 B안)"
            } else {
                "현재 차단"
            };
            let mut block = format!(
                "{}\t{}\t출처 {}\t전체 비트: {}\t{}\n",
                r.word,
                level(r.difficulty),
                r.source_flags,
                names_or_dash(a.categories_raw),
                state
            );
            for l in hit_lines(&defs, a, None)? {
                let _ = writeln!(block, "{l}");
            }
            let _ = writeln!(block, "  (이 표기의 뜻 일부)");
            for d in defs.of_word(&r.word, 4)? {
                let _ = writeln!(block, "    {d}");
            }
            block.push('\n');
            all.push_str(&block);
            // 생활어 제안: 기초사전에 실린 말(학습용 기초 어휘)이고 아직 막혀 있는 것. 제안만, 풀지 않는다.
            if r.source_flags & SOURCE_KRDICT != 0 && r.categories & CAT_SAFETY_MASK != 0 {
                np += 1;
                proposal.push_str(&block);
            }
        }
        let text = header(
            "명사 뜻은 깨끗하고 동사·구 등 다른 뜻에서만 안전 패턴에 걸린 낼 수 있는 명사 (검토 권고 #7)",
            "allowlist·B안 적용 전 기준. 실제 욕설 감탄사·낮춤 지시어도 섞여 있으므로 일괄 해제 금지",
            n,
        ) + &all;
        write(dir, "review_nonnoun_only_hits.txt", &text, &mut files)?;
        let text = header(
            "#7 가운데 생활어로 보이는 것 — allowlist 제안 (아직 풀지 않음)",
            "기준(기계적): 한국어기초사전에 실린 말이고 현재 막혀 있음. kid-safety-reviewer가 한 줄씩 판단한다",
            np,
        ) + &proposal;
        write(
            dir,
            "review_nonnoun_only_everyday_proposal.txt",
            &text,
            &mut files,
        )?;
    }

    // --- #8 참조어 상속 축소로 풀린 단어, 잃은 비트별 층화 표본 ---
    {
        let lost: Vec<(&str, u32)> = rows
            .iter()
            .filter_map(|r| {
                map.get(&r.word)
                    .map(|a| (r.word.as_str(), chain_reduction_lost(a)))
            })
            .filter(|(_, b)| *b != 0)
            .collect();
        let mut groups: Vec<Vec<&str>> = vec![Vec::new(); CHAIN_SAMPLE_QUOTA.len()];
        for (w, b) in &lost {
            if let Some(i) = CHAIN_SAMPLE_QUOTA.iter().position(|(bit, _)| b & bit != 0) {
                if let Some(g) = groups.get_mut(i) {
                    g.push(w);
                }
            }
        }
        let mut quotas: Vec<usize> = CHAIN_SAMPLE_QUOTA.iter().map(|(_, q)| *q).collect();
        let mut spare = 0usize;
        for (q, g) in quotas.iter_mut().zip(&groups) {
            if g.len() < *q {
                spare += *q - g.len();
                *q = g.len();
            }
        }
        for (q, g) in quotas.iter_mut().zip(&groups) {
            let more = spare.min(g.len() - *q);
            *q += more;
            spare -= more;
        }
        let mut body = String::new();
        let mut total = 0usize;
        for ((bit, _), (q, g)) in CHAIN_SAMPLE_QUOTA.iter().zip(quotas.iter().zip(&groups)) {
            let picked = sample(g.iter().copied(), *q);
            let _ = writeln!(
                body,
                "## 잃은 비트(우선순위 기준): {} — 전체 {}개 중 {}개\n",
                category_names(*bit),
                g.len(),
                picked.len()
            );
            for w in picked {
                total += 1;
                let Some(a) = map.get(&w) else { continue };
                let r = row_of.get(w.as_str());
                let _ = writeln!(
                    body,
                    "{}\t{}\t잃은 비트: {}\t현재 비트: {}\t낼 수 있는 명사: {}",
                    w,
                    level(r.and_then(|r| r.difficulty)),
                    names_or_dash(chain_reduction_lost(a)),
                    names_or_dash(a.categories),
                    if r.is_some_and(|r| r.is_playable()) {
                        "예"
                    } else {
                        "아니오"
                    }
                );
                for (_, t) in &a.refs {
                    let kind = map.get(t).map_or("참조어 없음", |ta| {
                        if ta.own_senses == 0 {
                            "순수 변이형"
                        } else {
                            "자기 뜻 있음(연쇄 끊김)"
                        }
                    });
                    let tb = map.get(t).map_or(0, |ta| ta.categories_raw_unlimited);
                    let _ = writeln!(
                        body,
                        "    참조어 {t} ({kind}, 축소 전 비트: {})",
                        names_or_dash(tb)
                    );
                }
                for d in defs.of_word(w.as_str(), 3)? {
                    let _ = writeln!(body, "    {d}");
                }
                body.push('\n');
            }
        }
        let text = header(
            "참조어 상속 축소(순수 변이형만 연쇄)로 안전 비트를 잃은 행의 층화 표본 (검토 권고 #8)",
            &format!(
                "allowlist·B안 없이 비교. 비트를 잃은 행 전체 {}개. profanity·sexual을 먼저, 표본은 표기 SHA-256 순(결정적)",
                lost.len()
            ),
            total,
        ) + &body;
        write(dir, "review_chain_reduction_sample.txt", &text, &mut files)?;
    }

    // --- B안으로 풀린 단어 ---
    {
        let mut body = String::new();
        let mut n = 0usize;
        for r in rows {
            let Some(a) = map.get(&r.word) else { continue };
            let lifted = origin_split_lifted(a);
            if lifted == 0 {
                continue;
            }
            n += 1;
            let _ = writeln!(
                body,
                "{}\t{}\t뺀 비트: {}\t현재 비트: {}\t기초 원어: {}",
                r.word,
                level(r.difficulty),
                names_or_dash(lifted),
                names_or_dash(r.categories),
                a.krdict_noun_origins
                    .iter()
                    .cloned()
                    .collect::<Vec<_>>()
                    .join(",")
            );
            for ps in &a.pattern_senses {
                if ps.categories & lifted == 0 {
                    continue;
                }
                let def = defs
                    .sense(ps.dict.as_str(), &ps.sense_id)?
                    .unwrap_or_default();
                let _ = writeln!(
                    body,
                    "    {}:{} 원어 {} — {}",
                    ps.dict.as_str(),
                    ps.sense_id,
                    ps.origin.as_deref().unwrap_or("-"),
                    def
                );
            }
            body.push('\n');
        }
        let text = header(
            "원어 구분 규칙(B안)으로 안전 비트가 빠진 행",
            "기초사전 원어와 다른 동형어 뜻에서만 걸린 비트. 차단에 쓰지 않고 review_hit에 B-ORIGIN으로 기록",
            n,
        ) + &body;
        write(dir, "review_origin_split_freed.txt", &text, &mut files)?;
    }

    files.push(write_d11_file(dir, &defs, map, rows)?);
    if let Some(base) = baseline {
        files.push(write_freed_since_baseline_file(
            dir, &defs, map, rows, base,
        )?);
    }
    files.push(write_chain_origin_file(dir, &defs, map, rows)?);
    Ok(files)
}

/// 안전 비트 우선순위 키(profanity → sexual → violence → hate → substance 순으로 앞에 둔다).
fn priority(bits: u32) -> usize {
    CHAIN_SAMPLE_QUOTA
        .iter()
        .position(|(b, _)| bits & b != 0)
        .unwrap_or(CHAIN_SAMPLE_QUOTA.len())
}

/// 참조어 상속으로 받은 비트 가운데, 참조어의 **allowlist로 뺀 비트**에서 온 것(D11). 순수 변이형을 거친 경우도 따라간다.
pub fn d11_bits(map: &BTreeMap<String, WordAgg>, word: &str) -> u32 {
    fn go(map: &BTreeMap<String, WordAgg>, word: &str, depth: u32) -> u32 {
        let Some(a) = map.get(word) else { return 0 };
        if depth > 32 {
            return 0;
        }
        let mut out = 0u32;
        for h in a.hits.iter().filter(|h| h.rule_id.starts_with("R-REF")) {
            let Some(t) = h.detail.strip_prefix("참조어:") else {
                continue;
            };
            let Some(ta) = map.get(t) else { continue };
            let mut carry = ta.bits_allowed & CAT_SAFETY_MASK;
            if ta.own_senses == 0 {
                carry |= go(map, t, depth + 1);
            }
            out |= h.categories & carry;
        }
        out
    }
    go(map, word, 0)
}

/// D11 반영으로 다시 막힌 변이형: 최종 안전 비트가 전부 "참조어의 allowlist 비트 상속"에서 온 행.
fn write_d11_file(
    dir: &Path,
    defs: &Defs<'_>,
    map: &BTreeMap<String, WordAgg>,
    rows: &[WordRow],
) -> Result<PathBuf> {
    let mut list: Vec<(&WordRow, u32)> = rows
        .iter()
        .filter_map(|r| {
            let cats = r.categories & CAT_SAFETY_MASK;
            if cats == 0 {
                return None;
            }
            let d = d11_bits(map, &r.word);
            (cats & !d == 0).then_some((r, cats))
        })
        .collect();
    list.sort_by_key(|(r, c)| {
        (
            r.source_flags & SOURCE_KRDICT == 0,
            priority(*c),
            r.word.clone(),
        )
    });
    let krdict = list
        .iter()
        .filter(|(r, _)| r.source_flags & SOURCE_KRDICT != 0)
        .count();
    let mut body = String::new();
    for (r, cats) in &list {
        let Some(a) = map.get(&r.word) else { continue };
        let _ = writeln!(
            body,
            "{}	{}	기초사전: {}	어휘 구분 비트: {}	낼 수 있는 명사: {}	비트: {}",
            r.word,
            level(r.difficulty),
            if r.source_flags & SOURCE_KRDICT != 0 {
                "예"
            } else {
                "아니오"
            },
            r.usage_flags,
            if r.is_playable() { "예" } else { "아니오" },
            names_or_dash(*cats)
        );
        for h in a.hits.iter().filter(|h| h.rule_id.starts_with("R-REF")) {
            let t = h.detail.trim_start_matches("참조어:");
            let ta = map.get(t);
            let _ = writeln!(
                body,
                "    {} [{}] 참조어 {} (참조어의 allowlist 비트: {})",
                h.rule_id,
                names_or_dash(h.categories),
                t,
                names_or_dash(ta.map_or(0, |x| x.bits_allowed))
            );
        }
        for d in defs.of_word(&r.word, 3)? {
            let _ = writeln!(body, "    {d}");
        }
        body.push('\n');
    }
    let text = header(
        "D11: allowlist로 뺀 비트를 변이형에 물려주어 다시 막힌 행",
        &format!(
            "최종 안전 비트가 모두 '참조어의 allowlist 비트'에서 온 행. 기초사전에 실린 것 {krdict}개를 앞에 둔다(구제하려면 줄마다 allowlist 검토)"
        ),
        list.len(),
    ) + &body;
    let p = dir.join("review_d11_reblocked_variants.txt");
    fs::write(&p, text).at(&p)?;
    Ok(p)
}

/// 기준 DB(v1 등) 대비 안전 비트가 풀린 행 가운데, 그 행 자신에 대한 사람 결정(allowlist)이나 B안이 아닌 이유로 풀린 것
/// (참조어 쪽 변화·패턴 가림말 등). 참조어와 참조어의 걸린 뜻을 함께 적는다(2차 검토 #5).
fn write_freed_since_baseline_file(
    dir: &Path,
    defs: &Defs<'_>,
    map: &BTreeMap<String, WordAgg>,
    rows: &[WordRow],
    base: &BTreeMap<String, WordRow>,
) -> Result<PathBuf> {
    let mut list: Vec<(&WordRow, u32)> = rows
        .iter()
        .filter_map(|r| {
            let b = base.get(&r.word)?.categories & CAT_SAFETY_MASK;
            if b == 0 || r.categories & CAT_SAFETY_MASK != 0 {
                return None;
            }
            let a = map.get(&r.word)?;
            if a.bits_allowed & CAT_SAFETY_MASK != 0 || origin_split_lifted(a) != 0 {
                return None;
            }
            Some((r, b))
        })
        .collect();
    list.sort_by_key(|(r, b)| (priority(*b), r.word.clone()));
    let mut body = String::new();
    for (r, b) in &list {
        let Some(a) = map.get(&r.word) else { continue };
        let kind = if a.own_senses == 0 {
            "순수 변이형"
        } else if a.refs.is_empty() {
            "참조 뜻 없음"
        } else {
            "변이형 뜻 있음"
        };
        let _ = writeln!(
            body,
            "{}	{}	기준 DB 비트: {}	{}	기초사전: {}",
            r.word,
            level(r.difficulty),
            names_or_dash(*b),
            kind,
            if r.source_flags & SOURCE_KRDICT != 0 {
                "예"
            } else {
                "아니오"
            }
        );
        for (_, t) in &a.refs {
            let Some(ta) = map.get(t) else {
                let _ = writeln!(body, "    참조어 {t} (DB에 없음)");
                continue;
            };
            let _ = writeln!(
                body,
                "    참조어 {t}: 현재 비트 {}, allowlist 비트 {}, B안 비트 {}",
                names_or_dash(ta.categories),
                names_or_dash(ta.bits_allowed),
                names_or_dash(ta.bits_origin_split)
            );
            for l in hit_lines(defs, ta, None)?.into_iter().take(6) {
                let _ = writeln!(body, "    {l}");
            }
        }
        for d in defs.of_word(&r.word, 3)? {
            let _ = writeln!(body, "    {d}");
        }
        body.push('\n');
    }
    let text = header(
        "기준 DB 대비 안전 비트가 풀린 행 중 자기 allowlist·B안이 아닌 것 (2차 검토 #5)",
        "참조어 쪽 변화, 패턴 가림말(~), 상속 축소 등으로 풀린 행. profanity·sexual 먼저",
        list.len(),
    ) + &body;
    let p = dir.join("review_freed_since_baseline.txt");
    fs::write(&p, text).at(&p)?;
    Ok(p)
}

/// 참조 사슬(이 행 → … → 출발점)과 출발점 표기
type ChainSource = (Vec<String>, String);

/// 상속 축소로 잃은 비트의 출발점 찾기: 참조어를 제한 없이 따라가며(너비 우선) 잃은 비트를 직접 근거로 가진 표기와 경로.
fn chain_sources(map: &BTreeMap<String, WordAgg>, word: &str, lost: u32) -> Vec<ChainSource> {
    let mut out = Vec::new();
    let mut seen: Vec<String> = vec![word.to_string()];
    let mut queue: std::collections::VecDeque<Vec<String>> = std::collections::VecDeque::new();
    queue.push_back(vec![word.to_string()]);
    while let Some(path) = queue.pop_front() {
        if out.len() >= 8 || path.len() > 33 {
            break;
        }
        let Some(last) = path.last() else { continue };
        let Some(a) = map.get(last) else { continue };
        for (_, t) in &a.refs {
            if seen.contains(t) {
                continue;
            }
            seen.push(t.clone());
            let Some(ta) = map.get(t) else { continue };
            let mut p2 = path.clone();
            p2.push(t.clone());
            if (ta.bits_pattern | ta.bits_domain | ta.bits_deny) & lost != 0 {
                out.push((p2.clone(), t.clone()));
            }
            queue.push_back(p2);
        }
    }
    out
}

/// 상속 축소로 풀린 행 가운데 사슬 출발점이 P-PROF·P-SEX 직접 적중이거나 denylist인 것 전부(2차 검토 #6).
fn write_chain_origin_file(
    dir: &Path,
    defs: &Defs<'_>,
    map: &BTreeMap<String, WordAgg>,
    rows: &[WordRow],
) -> Result<PathBuf> {
    let mut body = String::new();
    let mut n = 0usize;
    let mut items: Vec<(&WordRow, u32, Vec<ChainSource>)> = Vec::new();
    for r in rows {
        let Some(a) = map.get(&r.word) else { continue };
        let lost = chain_reduction_lost(a);
        if lost == 0 {
            continue;
        }
        let srcs: Vec<ChainSource> = chain_sources(map, &r.word, lost)
            .into_iter()
            .filter(|(_, s)| {
                map.get(s).is_some_and(|sa| {
                    sa.hits.iter().any(|h| {
                        h.categories & lost != 0
                            && (h.rule_id.starts_with("P-PROF")
                                || h.rule_id.starts_with("P-SEX")
                                || h.rule_id.starts_with("DENY"))
                    })
                })
            })
            .collect();
        if !srcs.is_empty() {
            items.push((r, lost, srcs));
        }
    }
    items.sort_by_key(|(r, l, _)| (priority(*l), r.word.clone()));
    for (r, lost, srcs) in &items {
        n += 1;
        let _ = writeln!(
            body,
            "{}	{}	잃은 비트: {}	현재 비트: {}	낼 수 있는 명사: {}",
            r.word,
            level(r.difficulty),
            names_or_dash(*lost),
            names_or_dash(r.categories),
            if r.is_playable() { "예" } else { "아니오" }
        );
        for (path, src) in srcs {
            let _ = writeln!(body, "    사슬: {}", path.join(" → "));
            if let Some(sa) = map.get(src) {
                for l in hit_lines(defs, sa, None)?
                    .into_iter()
                    .filter(|l| l.contains("P-PROF") || l.contains("P-SEX") || l.contains("DENY"))
                    .take(4)
                {
                    let _ = writeln!(body, "    {l}");
                }
            }
        }
        for d in defs.of_word(&r.word, 3)? {
            let _ = writeln!(body, "    {d}");
        }
        body.push('\n');
    }
    let text = header(
        "참조어 상속 축소로 풀린 행 중 사슬 출발점이 P-PROF·P-SEX 직접 적중 또는 denylist인 것 전부 (2차 검토 #6)",
        "allowlist·B안 없는 비교 계산 기준. 사슬은 이 행 → 참조어 → … → 출발점(최대 8개). profanity·sexual 먼저",
        n,
    ) + &body;
    let p = dir.join("review_chain_reduction_prof_sex_origin.txt");
    fs::write(&p, text).at(&p)?;
    Ok(p)
}

/// 패턴 키워드 점검(#4) 파일을 쓴다.
fn write_keyword_file(
    dir: &Path,
    map: &BTreeMap<String, WordAgg>,
    rules: &crate::rules::Rules,
) -> Result<PathBuf> {
    fs::create_dir_all(dir).at(dir)?;
    let list = keyword_headword_check(map, rules);
    let mut body = String::new();
    for k in &list {
        let cur = map.get(&k.word).map_or(0, |a| a.categories);
        let _ = writeln!(
            body,
            "{}\t{}\t없는 비트: {}\t현재 비트: {}",
            k.word,
            k.rule_id,
            names_or_dash(k.missing),
            names_or_dash(cur)
        );
    }
    let text = header(
        "패턴 키워드 자체가 표제어인데 그 패턴의 비트가 없는 경우 (검토 권고 #4)",
        "검토 후 막아야 할 말만 denylist에 넣는다(자동으로 막지 않음). 조사를 기계적으로 떼므로 엉뚱한 후보도 섞인다",
        list.len(),
    ) + &body;
    let p = dir.join("review_keyword_headwords.txt");
    fs::write(&p, text).at(&p)?;
    Ok(p)
}
