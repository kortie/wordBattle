//! 카테고리 규칙과 수작업 목록 (`docs/categories.md`).
//!
//! 규칙 폴더(기본 `core/tools/dict-builder/lists/`)의 파일:
//!
//! | 파일 | 한 줄 형식 (탭 구분, `#` 뒤는 주석) |
//! |---|---|
//! | `definition_patterns.txt` | `규칙ID  카테고리[,카테고리]  조건 && 조건 …` |
//! | `domain_rules.txt` | `규칙ID  카테고리  any|all  분야|분야…` |
//! | `reference_rules.txt` | `규칙ID  관계말` (예: `방언`) — ‘X’의 관계말 꼴 뜻풀이에서 X의 안전 카테고리를 물려받음 |
//! | `denylist.txt` | `표기  카테고리[,카테고리]  [contains]` |
//! | `allowlist.txt` | `표기  카테고리[,카테고리] 또는 *` |
//!
//! 조건 문법: 그냥 문자열은 "뜻풀이에 있음", 앞에 `!`는 "없음", 앞에 `|`는 "있고, 바로 앞 글자가 한글 음절이 아님"(낱말 시작),
//! 앞에 `~`는 "이 패턴을 볼 때 뜻풀이에서 이 문자열이 나온 **자리만** 지우고 본다"(동음어·다른 뜻 낱말 제외. `!`와 달리
//! 같은 뜻풀이의 다른 자리에 진짜 키워드가 있으면 그대로 걸린다).
//! 이 파일들에는 부적절한 낱말이 들어가므로 **앱에 번들하지 않는다**(앱 DB에는 비트만 들어간다).

use std::collections::{BTreeMap, HashMap};
use std::fs;
use std::path::{Path, PathBuf};

use crate::error::{BuildError, IoContext, Result};
use crate::flags::category_bit;
use crate::headword::normalize_reference;
use crate::util::sha256_hex;

/// 규칙 파일 이름(고정 순서). manifest의 해시도 이 순서로 기록한다.
pub const RULE_FILES: [&str; 5] = [
    "definition_patterns.txt",
    "domain_rules.txt",
    "reference_rules.txt",
    "denylist.txt",
    "allowlist.txt",
];

/// 뜻풀이 조건 하나.
#[derive(Debug, Clone, PartialEq, Eq)]
pub struct Term {
    /// 찾을 문자열
    pub text: String,
    /// `true`면 "없어야 함"
    pub negate: bool,
    /// `true`면 바로 앞 글자가 한글 음절이 아니어야 함(낱말 시작)
    pub word_start: bool,
    /// `true`면 조건이 아니라 가림말: 다른 조건을 보기 전에 뜻풀이에서 이 문자열 자리를 지운다(`~문자열`)
    pub mask: bool,
}

/// 뜻풀이 패턴 규칙.
#[derive(Debug, Clone, PartialEq, Eq)]
pub struct DefinitionPattern {
    /// 규칙 ID (예: `P-PROF-01`)
    pub id: String,
    /// 부여할 카테고리 비트
    pub categories: u32,
    /// 모두 만족해야 하는 조건
    pub terms: Vec<Term>,
}

/// 전문 분야 규칙의 적용 방식.
#[derive(Debug, Clone, Copy, PartialEq, Eq)]
pub enum DomainMode {
    /// 뜻 하나라도 그 분야면 부여
    Any,
    /// 낼 수 있는 명사 뜻이 **모두** 그 분야일 때만 부여
    All,
}

/// 전문 분야 규칙.
#[derive(Debug, Clone, PartialEq, Eq)]
pub struct DomainRule {
    /// 규칙 ID
    pub id: String,
    /// 부여할 카테고리 비트
    pub categories: u32,
    /// 적용 방식
    pub mode: DomainMode,
    /// 분야 이름 목록
    pub domains: Vec<String>,
}

/// 참조어 상속 규칙(‘X’의 관계말).
#[derive(Debug, Clone, PartialEq, Eq)]
pub struct ReferenceRule {
    /// 규칙 ID
    pub id: String,
    /// 관계말 (예: `방언`, `북한어`, `옛말`, `준말`)
    pub relation: String,
}

/// 수작업 목록 한 줄.
#[derive(Debug, Clone, PartialEq, Eq)]
pub struct ListEntry {
    /// 정규화된 표기
    pub word: String,
    /// 카테고리 비트
    pub categories: u32,
    /// `true`면 이 표기를 **포함하는** 모든 단어에 적용(denylist 전용)
    pub contains: bool,
    /// 파일 안 줄 번호
    pub line: usize,
}

/// 불러온 규칙 전체.
#[derive(Debug, Clone, Default)]
pub struct Rules {
    /// 규칙 폴더
    pub dir: PathBuf,
    /// 뜻풀이 패턴
    pub patterns: Vec<DefinitionPattern>,
    /// 전문 분야 규칙
    pub domain_rules: Vec<DomainRule>,
    /// 참조어 상속 규칙
    pub reference_rules: Vec<ReferenceRule>,
    /// 금지 목록
    pub denylist: Vec<ListEntry>,
    /// 허용(구제) 목록
    pub allowlist: Vec<ListEntry>,
    /// 파일 이름 → SHA-256
    pub file_hashes: BTreeMap<String, String>,
    /// 빠른 거르기: 첫 긍정 조건의 앞 두 글자 → 패턴 번호
    bigram_index: HashMap<(char, char), Vec<usize>>,
    /// 첫 긍정 조건이 한 글자라 항상 검사하는 패턴 번호
    always_check: Vec<usize>,
}

fn rules_err(path: &Path, line: usize, message: impl Into<String>) -> BuildError {
    BuildError::Rules {
        path: path.to_path_buf(),
        line,
        message: message.into(),
    }
}

fn parse_categories(path: &Path, line: usize, s: &str) -> Result<u32> {
    let mut bits = 0u32;
    for name in s.split(',').map(str::trim).filter(|n| !n.is_empty()) {
        bits |= category_bit(name)
            .ok_or_else(|| rules_err(path, line, format!("모르는 카테고리: {name}")))?;
    }
    if bits == 0 {
        return Err(rules_err(path, line, "카테고리가 비어 있음"));
    }
    Ok(bits)
}

/// 주석·빈 줄을 뺀 (줄 번호, 탭으로 나눈 칸) 목록.
fn data_lines(text: &str) -> Vec<(usize, Vec<String>)> {
    text.lines()
        .enumerate()
        .filter_map(|(i, l)| {
            let content = match l.find('#') {
                Some(p) => &l[..p],
                None => l,
            };
            if content.trim().is_empty() {
                None
            } else {
                Some((
                    i + 1,
                    content
                        .split('\t')
                        .map(|c| c.trim().to_string())
                        .filter(|c| !c.is_empty())
                        .collect(),
                ))
            }
        })
        .collect()
}

fn parse_term(raw: &str) -> Option<Term> {
    let mut s = raw;
    let mut negate = false;
    let mut word_start = false;
    let mut mask = false;
    loop {
        if let Some(rest) = s.strip_prefix('~') {
            mask = true;
            s = rest;
        } else if let Some(rest) = s.strip_prefix('!') {
            negate = true;
            s = rest;
        } else if let Some(rest) = s.strip_prefix('|') {
            word_start = true;
            s = rest;
        } else {
            break;
        }
    }
    if s.is_empty() {
        None
    } else {
        Some(Term {
            text: s.to_string(),
            negate,
            word_start,
            mask,
        })
    }
}

impl Rules {
    /// 규칙 폴더에서 다섯 파일을 모두 읽는다. 파일이 없으면 에러다(빈 파일은 괜찮다).
    pub fn load(dir: &Path) -> Result<Rules> {
        let mut rules = Rules {
            dir: dir.to_path_buf(),
            ..Rules::default()
        };
        for name in RULE_FILES {
            let path = dir.join(name);
            let bytes = fs::read(&path).at(&path)?;
            rules
                .file_hashes
                .insert(name.to_string(), sha256_hex(&bytes));
            let text = String::from_utf8(bytes).map_err(|_| rules_err(&path, 0, "UTF-8이 아님"))?;
            match name {
                "definition_patterns.txt" => rules.patterns = parse_patterns(&path, &text)?,
                "domain_rules.txt" => rules.domain_rules = parse_domains(&path, &text)?,
                "reference_rules.txt" => rules.reference_rules = parse_references(&path, &text)?,
                "denylist.txt" => rules.denylist = parse_list(&path, &text, true)?,
                _ => rules.allowlist = parse_list(&path, &text, false)?,
            }
        }
        rules.build_index();
        Ok(rules)
    }

    /// 규칙 파일 해시 전체를 하나로 묶은 해시(manifest·meta용).
    pub fn combined_hash(&self) -> String {
        let joined: String = self
            .file_hashes
            .iter()
            .map(|(k, v)| format!("{k}={v}\n"))
            .collect();
        sha256_hex(joined.as_bytes())
    }

    /// 뜻풀이에 걸리는 패턴 규칙의 번호 목록.
    ///
    /// ```
    /// use dict_builder::rules::Rules;
    /// let rules = Rules::from_texts("P-T-01\thate\t낮잡아 이르는 && !자기를\n", "", "", "", "").unwrap();
    /// assert_eq!(rules.match_definition("남을 낮잡아 이르는 말."), vec![0]);
    /// assert!(rules.match_definition("자기를 낮잡아 이르는 말.").is_empty());
    /// ```
    pub fn match_definition(&self, def: &str) -> Vec<usize> {
        // 앞 두 글자 색인으로 후보만 고른 뒤 전체 조건을 확인한다(결과는 전체 검사와 같다).
        let mut candidate = vec![false; self.patterns.len()];
        for i in &self.always_check {
            if let Some(c) = candidate.get_mut(*i) {
                *c = true;
            }
        }
        let mut prev: Option<char> = None;
        for c in def.chars() {
            if let Some(p) = prev {
                if let Some(list) = self.bigram_index.get(&(p, c)) {
                    for i in list {
                        if let Some(slot) = candidate.get_mut(*i) {
                            *slot = true;
                        }
                    }
                }
            }
            prev = Some(c);
        }
        let mut hits = Vec::new();
        for (i, p) in self.patterns.iter().enumerate() {
            if candidate.get(i).copied().unwrap_or(false) && pattern_matches(p, def) {
                hits.push(i);
            }
        }
        hits
    }

    fn build_index(&mut self) {
        self.bigram_index.clear();
        self.always_check.clear();
        for (i, p) in self.patterns.iter().enumerate() {
            let first = p.terms.iter().find(|t| !t.negate && !t.mask);
            let mut chars = first.map(|t| t.text.chars()).into_iter().flatten();
            match (chars.next(), chars.next()) {
                (Some(a), Some(b)) => self.bigram_index.entry((a, b)).or_default().push(i),
                _ => self.always_check.push(i),
            }
        }
    }

    /// 뜻풀이가 "‘X’의 관계말" 꼴이면 (참조 규칙 번호, 정규화된 X) 목록을 돌려준다.
    ///
    /// ```
    /// use dict_builder::rules::Rules;
    /// let rules = Rules::from_texts("", "", "R-REF-01\t방언\nR-REF-02\t북한어\n", "", "").unwrap();
    /// let ids = |def: &str| -> Vec<(String, String)> {
    ///     rules.extract_references(def).into_iter()
    ///         .map(|(i, w)| (rules.reference_rules[i].id.clone(), w)).collect()
    /// };
    /// assert_eq!(ids("‘나무’의 방언"), vec![("R-REF-01".to_string(), "나무".to_string())]);
    /// assert_eq!(
    ///     ids("‘나무’나 ‘나무 집’의 북한어."),
    ///     vec![("R-REF-02".to_string(), "나무".to_string()), ("R-REF-02".to_string(), "나무집".to_string())]
    /// );
    /// assert!(rules.extract_references("나무로 지은 집.").is_empty());
    /// ```
    pub fn extract_references(&self, def: &str) -> Vec<(usize, String)> {
        let mut s = def.trim_start();
        let mut terms: Vec<&str> = Vec::new();
        while let Some(rest) = s.strip_prefix('‘') {
            let Some(end) = rest.find('’') else {
                return Vec::new();
            };
            terms.push(&rest[..end]);
            s = &rest[end + '’'.len_utf8()..];
            let mut joined = false;
            for sep in [
                ", ", ",", "·", " 또는 ", "또는 ", "이나 ", "나 ", "와 ", "과 ", " 및 ",
            ] {
                if let Some(r) = s.strip_prefix(sep) {
                    if r.starts_with('‘') {
                        s = r;
                        joined = true;
                        break;
                    }
                }
            }
            if !joined {
                break;
            }
        }
        if terms.is_empty() {
            return Vec::new();
        }
        let Some(rest) = s.strip_prefix("의 ") else {
            return Vec::new();
        };
        let Some(rule_idx) = self
            .reference_rules
            .iter()
            .position(|r| rest.starts_with(r.relation.as_str()))
        else {
            return Vec::new();
        };
        terms
            .into_iter()
            .filter_map(normalize_reference)
            .map(|n| (rule_idx, n))
            .collect()
    }

    /// 테스트·doctest용: 파일 대신 문자열에서 규칙을 만든다(인자 순서는 [`RULE_FILES`]와 같다).
    pub fn from_texts(
        patterns: &str,
        domains: &str,
        references: &str,
        denylist: &str,
        allowlist: &str,
    ) -> Result<Rules> {
        let p = Path::new("<memory>");
        let mut rules = Rules {
            dir: p.to_path_buf(),
            patterns: parse_patterns(p, patterns)?,
            domain_rules: parse_domains(p, domains)?,
            reference_rules: parse_references(p, references)?,
            denylist: parse_list(p, denylist, true)?,
            allowlist: parse_list(p, allowlist, false)?,
            file_hashes: BTreeMap::new(),
            bigram_index: HashMap::new(),
            always_check: Vec::new(),
        };
        rules.build_index();
        Ok(rules)
    }
}

/// 가림말(`~`)을 지운 뒤 나머지 조건을 모두 확인한다. 지운 자리에는 한글이 아닌 표시 글자(`□`)를 넣는다.
fn pattern_matches(p: &DefinitionPattern, def: &str) -> bool {
    let masks: Vec<&Term> = p.terms.iter().filter(|t| t.mask).collect();
    if masks.is_empty() {
        return p.terms.iter().all(|t| term_matches(t, def));
    }
    let mut masked = def.to_string();
    for m in &masks {
        if masked.contains(m.text.as_str()) {
            masked = masked.replace(m.text.as_str(), "□");
        }
    }
    p.terms
        .iter()
        .filter(|t| !t.mask)
        .all(|t| term_matches(t, &masked))
}

fn term_matches(t: &Term, def: &str) -> bool {
    let found = if t.word_start {
        def.match_indices(t.text.as_str()).any(|(i, _)| {
            def[..i]
                .chars()
                .next_back()
                .is_none_or(|c| !wordchain_hangul::is_hangul_syllable(c))
        })
    } else {
        def.contains(t.text.as_str())
    };
    found != t.negate
}

fn parse_patterns(path: &Path, text: &str) -> Result<Vec<DefinitionPattern>> {
    let mut out: Vec<DefinitionPattern> = Vec::new();
    for (line, cols) in data_lines(text) {
        if cols.len() != 3 {
            return Err(rules_err(
                path,
                line,
                "칸이 3개여야 함: 규칙ID, 카테고리, 조건",
            ));
        }
        let terms: Vec<Term> = cols[2]
            .split("&&")
            .filter_map(|t| parse_term(t.trim()))
            .collect();
        if terms.iter().any(|t| t.mask && (t.negate || t.word_start)) {
            return Err(rules_err(path, line, "가림말(~)에는 !·|를 붙일 수 없음"));
        }
        if terms.iter().all(|t| t.negate || t.mask) {
            return Err(rules_err(path, line, "긍정 조건이 하나 이상 있어야 함"));
        }
        if out.iter().any(|p| p.id == cols[0]) {
            return Err(rules_err(path, line, format!("규칙 ID 중복: {}", cols[0])));
        }
        out.push(DefinitionPattern {
            id: cols[0].clone(),
            categories: parse_categories(path, line, &cols[1])?,
            terms,
        });
    }
    Ok(out)
}

fn parse_domains(path: &Path, text: &str) -> Result<Vec<DomainRule>> {
    let mut out = Vec::new();
    for (line, cols) in data_lines(text) {
        if cols.len() != 4 {
            return Err(rules_err(
                path,
                line,
                "칸이 4개여야 함: 규칙ID, 카테고리, any|all, 분야",
            ));
        }
        let mode = match cols[2].as_str() {
            "any" => DomainMode::Any,
            "all" => DomainMode::All,
            other => {
                return Err(rules_err(
                    path,
                    line,
                    format!("any 또는 all이어야 함: {other}"),
                ))
            }
        };
        out.push(DomainRule {
            id: cols[0].clone(),
            categories: parse_categories(path, line, &cols[1])?,
            mode,
            domains: cols[3]
                .split('|')
                .map(|d| d.trim().to_string())
                .filter(|d| !d.is_empty())
                .collect(),
        });
    }
    Ok(out)
}

fn parse_references(path: &Path, text: &str) -> Result<Vec<ReferenceRule>> {
    let mut out: Vec<ReferenceRule> = Vec::new();
    for (line, cols) in data_lines(text) {
        if cols.len() != 2 {
            return Err(rules_err(path, line, "칸이 2개여야 함: 규칙ID, 관계말"));
        }
        out.push(ReferenceRule {
            id: cols[0].clone(),
            relation: cols[1].clone(),
        });
    }
    // 긴 관계말을 먼저 본다(예: "북한 속담"과 "북한어").
    out.sort_by(|a, b| {
        b.relation
            .chars()
            .count()
            .cmp(&a.relation.chars().count())
            .then_with(|| a.id.cmp(&b.id))
    });
    Ok(out)
}

fn parse_list(path: &Path, text: &str, is_deny: bool) -> Result<Vec<ListEntry>> {
    let mut out = Vec::new();
    for (line, cols) in data_lines(text) {
        if cols.len() < 2 || cols.len() > 3 {
            return Err(rules_err(
                path,
                line,
                "칸이 2~3개여야 함: 표기, 카테고리, [contains]",
            ));
        }
        let word = normalize_reference(&cols[0])
            .ok_or_else(|| rules_err(path, line, "완성형 한글 표기가 아님"))?;
        let contains = match cols.get(2).map(String::as_str) {
            None => false,
            Some("contains") if is_deny => true,
            Some(other) => return Err(rules_err(path, line, format!("알 수 없는 옵션: {other}"))),
        };
        out.push(ListEntry {
            word,
            categories: parse_categories(path, line, &cols[1])?,
            contains,
            line,
        });
    }
    Ok(out)
}

#[cfg(test)]
mod tests {
    use super::*;
    use crate::flags::{CAT_HATE, CAT_SAFETY_MASK, CAT_SUBSTANCE};

    #[test]
    fn word_start_term() {
        let r = Rules::from_texts("P-1\tsubstance\t|술을\n", "", "", "", "").unwrap();
        assert_eq!(r.patterns[0].categories, CAT_SUBSTANCE);
        assert_eq!(r.match_definition("술을 마시다."), vec![0]);
        assert_eq!(r.match_definition("저녁에 술을 마시다."), vec![0]);
        assert!(r.match_definition("기술을 익히다.").is_empty());
        // 한 곳은 낱말 안, 다른 곳은 낱말 시작
        assert_eq!(r.match_definition("기술을 쓰고 술을 마심"), vec![0]);
    }

    #[test]
    fn list_parsing_and_errors() {
        let r = Rules::from_texts(
            "",
            "",
            "",
            "가 나\thate,substance\n다라\t*\tcontains\n",
            "마바\t*\n",
        )
        .unwrap();
        assert_eq!(r.denylist[0].word, "가나");
        assert_eq!(r.denylist[0].categories, CAT_HATE | CAT_SUBSTANCE);
        assert!(r.denylist[1].contains);
        assert_eq!(r.denylist[1].categories, CAT_SAFETY_MASK);
        assert_eq!(r.allowlist[0].categories, CAT_SAFETY_MASK);
        assert!(Rules::from_texts("", "", "", "", "가나\t*\tcontains\n").is_err());
        assert!(Rules::from_texts("", "", "", "abc\thate\n", "").is_err());
        assert!(Rules::from_texts("P\tnope\t가\n", "", "", "", "").is_err());
        assert!(Rules::from_texts("P\thate\t!가\n", "", "", "", "").is_err());
    }

    #[test]
    fn reference_needs_relation() {
        let r = Rules::from_texts("", "", "R-1\t방언\n", "", "").unwrap();
        assert!(r
            .extract_references("‘나무’의 뜻을 더하는 접미사.")
            .is_empty());
        assert!(r.extract_references("‘나무’를 이르는 말").is_empty());
        assert_eq!(
            r.extract_references("‘나무01’의 방언<DR /> 제주 지역에서는 ‘낭’으로도 적는다."),
            vec![(0, "나무".to_string())]
        );
    }

    #[test]
    fn mask_term_hides_only_that_occurrence() {
        let r = Rules::from_texts("P-1\tsexual\t|성기 && ~성기게 && ~성기고\n", "", "", "", "")
            .unwrap();
        assert!(r.match_definition("올이 성기게 짠 천.").is_empty());
        assert!(r.match_definition("올이 성기고 거칠다.").is_empty());
        // 가림말과 진짜 키워드가 함께 있으면 걸린다(`!`와 다른 점)
        assert_eq!(r.match_definition("성기게 짠 천으로 성기를 가림."), vec![0]);
        assert!(Rules::from_texts("P\thate\t~가나\n", "", "", "", "").is_err());
        assert!(Rules::from_texts("P\thate\t가나 && ~!다\n", "", "", "", "").is_err());
    }

    #[test]
    fn comments_are_ignored() {
        let r =
            Rules::from_texts("# 설명\nP-1\thate\t낮잡아  # 끝 주석\n\n", "", "", "", "").unwrap();
        assert_eq!(r.patterns.len(), 1);
        assert_eq!(r.patterns[0].terms[0].text, "낮잡아");
    }
}
