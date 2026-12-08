//! 원본 XML 스트리밍 파서 (`quick-xml`). 사전별 구조는 `docs/dictionary-data.md` §3.
//!
//! 읽는 필드는 필드 매핑 표(§3.4)에 있는 것뿐이다. **예문(`example_info`, `SenseExample`),
//! 대역어(`Equivalent`), 미디어, 발음, 활용형은 읽지 않는다**(저작권·용량).

use std::path::Path;

use quick_xml::events::{BytesStart, Event};
use quick_xml::Reader;

use crate::error::{BuildError, Result};
use crate::flags::Dict;

/// 파싱한 표제어 하나.
#[derive(Debug, Clone, Default, PartialEq, Eq)]
pub struct ParsedEntry {
    /// 표제어 ID. 표준 `target_code`, 우리말샘은 표기 원형(동형어 번호 포함), 기초 `LexicalEntry@val`.
    pub entry_id: String,
    /// 표기 원형(기호·동형어 번호 포함)
    pub raw_word: String,
    /// 구성 단위(단어/어휘/구/속담/관용구 …)
    pub word_unit: Option<String>,
    /// 고유어/한자어/외래어/혼종어
    pub word_type: Option<String>,
    /// 원어(여러 개면 `+`로 이음)
    pub orig_lang: Option<String>,
    /// 기초사전 `homonym_number`
    pub homonym_attr: Option<u32>,
    /// 기초사전 어휘 등급(초급/중급/고급/없음)
    pub vocab_level: Option<String>,
    /// 기초사전 의미 범주
    pub sem_cat: Option<String>,
    /// 뜻 목록
    pub senses: Vec<ParsedSense>,
}

/// 파싱한 뜻 하나.
#[derive(Debug, Clone, Default, PartialEq, Eq)]
pub struct ParsedSense {
    /// 뜻 ID. 표준 `sense_code`, 우리말샘 `target_code`, 기초 `Sense@val`(표제어 안 순번).
    pub sense_id: String,
    /// 품사
    pub pos: Option<String>,
    /// 어휘 구분(일반어/방언/북한어/옛말)
    pub sense_type: Option<String>,
    /// 전문 분야(0~n개)
    pub cats: Vec<String>,
    /// 방언 지역(우리말샘)
    pub regions: Vec<String>,
    /// 뜻풀이(카테고리 판정용, 앱 DB에는 넣지 않음)
    pub definition: Option<String>,
}

/// 파일 하나를 파싱한 결과.
#[derive(Debug, Clone, Default, PartialEq, Eq)]
pub struct ParsedFile {
    /// 파일 안 원본 기준일(`lastBuildDate` / `creationDate`)
    pub build_date: Option<String>,
    /// XML 항목 수(표준 item, 우리말샘 item, 기초 LexicalEntry)
    pub item_count: u64,
    /// 표제어 목록(파일 순서)
    pub entries: Vec<ParsedEntry>,
}

/// 원본 XML 바이트(제어 문자를 지운 뒤)를 사전 형식에 맞게 파싱한다.
pub fn parse_dict_xml(dict: Dict, bytes: &[u8], path: &Path) -> Result<ParsedFile> {
    match dict {
        Dict::Stdict => {
            let mut h = StdictHandler::default();
            drive(bytes, path, &mut h)?;
            Ok(h.out)
        }
        Dict::Opendict => {
            let mut h = OpendictHandler::default();
            drive(bytes, path, &mut h)?;
            Ok(h.out)
        }
        Dict::Krdict => {
            let mut h = KrdictHandler::default();
            drive(bytes, path, &mut h)?;
            Ok(h.out)
        }
    }
}

// --- 공통 이벤트 구동기 -------------------------------------------------------

/// 요소 이벤트 처리기. `stack`은 항상 **조상 요소 이름**(현재 요소 제외)이다.
trait Handler {
    fn start(&mut self, stack: &[String], name: &str, e: &BytesStart<'_>);
    fn end(&mut self, stack: &[String], name: &str, text: &str);
    fn empty(&mut self, stack: &[String], name: &str, e: &BytesStart<'_>);
}

fn drive(bytes: &[u8], path: &Path, h: &mut impl Handler) -> Result<()> {
    let mut reader = Reader::from_reader(bytes);
    let mut buf: Vec<u8> = Vec::with_capacity(4096);
    let mut stack: Vec<String> = Vec::with_capacity(16);
    let mut text = String::new();
    loop {
        let ev = match reader.read_event_into(&mut buf) {
            Ok(ev) => ev,
            Err(e) => {
                return Err(BuildError::Xml {
                    path: path.to_path_buf(),
                    position: reader.error_position(),
                    message: e.to_string(),
                })
            }
        };
        match ev {
            Event::Start(e) => {
                let name = e.local_name().as_ref().to_string();
                h.start(&stack, &name, &e);
                stack.push(name);
                text.clear();
            }
            Event::End(_) => {
                let name = stack.pop().unwrap_or_default();
                h.end(&stack, &name, &text);
                text.clear();
            }
            Event::Empty(e) => {
                let name = e.local_name().as_ref().to_string();
                h.start(&stack, &name, &e);
                h.empty(&stack, &name, &e);
                h.end(&stack, &name, "");
            }
            Event::Text(t) => text.push_str(&t.xml10_content()),
            Event::CData(t) => text.push_str(&t.into_inner()),
            Event::GeneralRef(r) => {
                if let Ok(Some(c)) = r.resolve_char_ref() {
                    text.push(c);
                } else {
                    let name = r.into_inner();
                    match name.as_ref() {
                        "amp" => text.push('&'),
                        "lt" => text.push('<'),
                        "gt" => text.push('>'),
                        "apos" => text.push('\''),
                        "quot" => text.push('"'),
                        other => {
                            text.push('&');
                            text.push_str(other);
                            text.push(';');
                        }
                    }
                }
            }
            Event::Eof => break,
            _ => {}
        }
        buf.clear();
    }
    Ok(())
}

/// 속성 값을 읽는다(엔티티 해석 실패 시 원문).
fn attr(e: &BytesStart<'_>, key: &str) -> Option<String> {
    for a in e.attributes().flatten() {
        if a.key.as_ref() == key {
            return Some(
                match a.normalized_value(quick_xml::XmlVersion::Implicit1_0) {
                    Ok(v) => v.into_owned(),
                    Err(_) => a.value.into_owned(),
                },
            );
        }
    }
    None
}

fn parent(stack: &[String]) -> &str {
    stack.last().map(String::as_str).unwrap_or("")
}

fn grandparent(stack: &[String]) -> &str {
    if stack.len() >= 2 {
        stack[stack.len() - 2].as_str()
    } else {
        ""
    }
}

fn non_empty(text: &str) -> Option<String> {
    let t = text.trim();
    if t.is_empty() {
        None
    } else {
        Some(t.to_string())
    }
}

fn push_joined(slot: &mut Option<String>, value: &str) {
    let v = value.trim();
    if v.is_empty() {
        return;
    }
    match slot {
        Some(s) => {
            s.push('+');
            s.push_str(v);
        }
        None => *slot = Some(v.to_string()),
    }
}

// --- 표준국어대사전 -----------------------------------------------------------

#[derive(Default)]
struct StdictHandler {
    out: ParsedFile,
    entry: Option<ParsedEntry>,
    pos: Option<String>,
    sense: Option<ParsedSense>,
}

impl Handler for StdictHandler {
    fn start(&mut self, _stack: &[String], name: &str, _e: &BytesStart<'_>) {
        match name {
            "item" => self.entry = Some(ParsedEntry::default()),
            "pos_info" => self.pos = None,
            "sense_info" => {
                self.sense = Some(ParsedSense {
                    pos: self.pos.clone(),
                    ..ParsedSense::default()
                })
            }
            _ => {}
        }
    }

    fn end(&mut self, stack: &[String], name: &str, text: &str) {
        let p = parent(stack);
        match (p, name) {
            ("channel", "lastBuildDate") => self.out.build_date = non_empty(text),
            ("item", "target_code") => {
                if let Some(en) = self.entry.as_mut() {
                    en.entry_id = text.trim().to_string();
                }
            }
            ("word_info", "word") => {
                if let Some(en) = self.entry.as_mut() {
                    en.raw_word = text.trim().to_string();
                }
            }
            ("word_info", "word_unit") => {
                if let Some(en) = self.entry.as_mut() {
                    en.word_unit = non_empty(text);
                }
            }
            ("word_info", "word_type") => {
                if let Some(en) = self.entry.as_mut() {
                    en.word_type = non_empty(text);
                }
            }
            ("original_language_info", "original_language")
                if grandparent(stack) == "word_info" =>
            {
                if let Some(en) = self.entry.as_mut() {
                    push_joined(&mut en.orig_lang, text);
                }
            }
            ("pos_info", "pos") => self.pos = non_empty(text),
            ("sense_info", "sense_code") => {
                if let Some(s) = self.sense.as_mut() {
                    s.sense_id = text.trim().to_string();
                }
            }
            ("sense_info", "type") => {
                if let Some(s) = self.sense.as_mut() {
                    s.sense_type = non_empty(text);
                }
            }
            ("sense_info", "definition") => {
                if let Some(s) = self.sense.as_mut() {
                    s.definition = non_empty(text);
                }
            }
            ("cat_info", "cat") if grandparent(stack) == "sense_info" => {
                if let (Some(s), Some(c)) = (self.sense.as_mut(), non_empty(text)) {
                    s.cats.push(c);
                }
            }
            (_, "sense_info") => {
                if let (Some(s), Some(en)) = (self.sense.take(), self.entry.as_mut()) {
                    en.senses.push(s);
                }
            }
            (_, "item") => {
                if let Some(en) = self.entry.take() {
                    self.out.item_count += 1;
                    self.out.entries.push(en);
                }
            }
            _ => {}
        }
    }

    fn empty(&mut self, _stack: &[String], _name: &str, _e: &BytesStart<'_>) {}
}

// --- 우리말샘 ------------------------------------------------------------------

#[derive(Default)]
struct OpendictHandler {
    out: ParsedFile,
    entry: Option<ParsedEntry>,
    sense: Option<ParsedSense>,
}

impl Handler for OpendictHandler {
    fn start(&mut self, _stack: &[String], name: &str, _e: &BytesStart<'_>) {
        if name == "item" {
            self.entry = Some(ParsedEntry::default());
            self.sense = Some(ParsedSense::default());
        }
    }

    fn end(&mut self, stack: &[String], name: &str, text: &str) {
        let p = parent(stack);
        match (p, name) {
            ("channel", "lastBuildDate") => self.out.build_date = non_empty(text),
            ("item", "target_code") => {
                if let Some(s) = self.sense.as_mut() {
                    s.sense_id = text.trim().to_string();
                }
            }
            ("wordInfo", "word") => {
                if let Some(en) = self.entry.as_mut() {
                    en.raw_word = text.trim().to_string();
                    en.entry_id = en.raw_word.clone();
                }
            }
            ("wordInfo", "word_unit") => {
                if let Some(en) = self.entry.as_mut() {
                    en.word_unit = non_empty(text);
                }
            }
            ("wordInfo", "word_type") => {
                if let Some(en) = self.entry.as_mut() {
                    en.word_type = non_empty(text);
                }
            }
            ("original_language_info", "original_language") if grandparent(stack) == "wordInfo" => {
                if let Some(en) = self.entry.as_mut() {
                    push_joined(&mut en.orig_lang, text);
                }
            }
            ("senseInfo", "pos") => {
                if let Some(s) = self.sense.as_mut() {
                    s.pos = non_empty(text);
                }
            }
            ("senseInfo", "type") => {
                if let Some(s) = self.sense.as_mut() {
                    s.sense_type = non_empty(text);
                }
            }
            ("senseInfo", "definition") => {
                if let Some(s) = self.sense.as_mut() {
                    s.definition = non_empty(text);
                }
            }
            ("cat_info", "cat") if grandparent(stack) == "senseInfo" => {
                if let (Some(s), Some(c)) = (self.sense.as_mut(), non_empty(text)) {
                    s.cats.push(c);
                }
            }
            ("region_info", "region") if grandparent(stack) == "senseInfo" => {
                if let (Some(s), Some(c)) = (self.sense.as_mut(), non_empty(text)) {
                    s.regions.push(c);
                }
            }
            (_, "item") => {
                if let (Some(mut en), Some(s)) = (self.entry.take(), self.sense.take()) {
                    en.senses.push(s);
                    self.out.item_count += 1;
                    self.out.entries.push(en);
                }
            }
            _ => {}
        }
    }

    fn empty(&mut self, _stack: &[String], _name: &str, _e: &BytesStart<'_>) {}
}

// --- 한국어기초사전 (LMF) -------------------------------------------------------

#[derive(Default)]
struct KrdictHandler {
    out: ParsedFile,
    entry: Option<ParsedEntry>,
    entry_pos: Option<String>,
    sense: Option<ParsedSense>,
}

impl Handler for KrdictHandler {
    fn start(&mut self, _stack: &[String], name: &str, e: &BytesStart<'_>) {
        match name {
            "LexicalEntry" => {
                self.entry = Some(ParsedEntry {
                    entry_id: attr(e, "val").unwrap_or_default(),
                    ..ParsedEntry::default()
                });
                self.entry_pos = None;
            }
            "Sense" => {
                self.sense = Some(ParsedSense {
                    sense_id: attr(e, "val").unwrap_or_default(),
                    sense_type: Some("일반어".to_string()),
                    ..ParsedSense::default()
                })
            }
            _ => {}
        }
    }

    fn empty(&mut self, stack: &[String], name: &str, e: &BytesStart<'_>) {
        if name != "feat" {
            return;
        }
        let (Some(att), Some(val)) = (attr(e, "att"), attr(e, "val")) else {
            return;
        };
        match (parent(stack), att.as_str()) {
            ("GlobalInformation", "creationDate") => self.out.build_date = non_empty(&val),
            ("LexicalEntry", key) => {
                if let Some(en) = self.entry.as_mut() {
                    match key {
                        "homonym_number" => en.homonym_attr = val.trim().parse().ok(),
                        "lexicalUnit" => en.word_unit = non_empty(&val),
                        "partOfSpeech" => self.entry_pos = non_empty(&val),
                        "vocabularyLevel" => en.vocab_level = non_empty(&val),
                        "semanticCategory" => en.sem_cat = non_empty(&val),
                        "origin" => push_joined(&mut en.orig_lang, &val),
                        _ => {}
                    }
                }
            }
            ("Lemma", "writtenForm") => {
                if let Some(en) = self.entry.as_mut() {
                    if en.raw_word.is_empty() {
                        en.raw_word = val.trim().to_string();
                    }
                }
            }
            ("Sense", "definition") => {
                if let Some(s) = self.sense.as_mut() {
                    s.definition = non_empty(&val);
                }
            }
            _ => {}
        }
    }

    fn end(&mut self, _stack: &[String], name: &str, _text: &str) {
        match name {
            "Sense" => {
                if let (Some(s), Some(en)) = (self.sense.take(), self.entry.as_mut()) {
                    en.senses.push(s);
                }
            }
            "LexicalEntry" => {
                if let Some(mut en) = self.entry.take() {
                    for s in &mut en.senses {
                        s.pos = self.entry_pos.clone();
                    }
                    self.out.item_count += 1;
                    self.out.entries.push(en);
                }
            }
            _ => {}
        }
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn stdict_minimal() {
        let xml = r#"<?xml version="1.0" encoding="UTF-8"?>
<channel><lastBuildDate>20260101 00:00:00</lastBuildDate>
<item><target_code>10</target_code><word_info><word><![CDATA[나무-집01]]></word>
<word_unit>단어</word_unit><word_type>혼종어</word_type>
<pos_info><pos>명사</pos><comm_pattern_info><sense_info><sense_code>100</sense_code><type>일반어</type>
<definition><![CDATA[나무로 지은 집.]]></definition><cat_info><cat>건설</cat></cat_info>
<example_info><example><![CDATA[예문은 읽지 않는다]]></example></example_info>
</sense_info></comm_pattern_info></pos_info></word_info></item></channel>"#;
        let out = parse_dict_xml(Dict::Stdict, xml.as_bytes(), Path::new("t.xml")).unwrap();
        assert_eq!(out.build_date.as_deref(), Some("20260101 00:00:00"));
        assert_eq!(out.item_count, 1);
        let e = &out.entries[0];
        assert_eq!(e.entry_id, "10");
        assert_eq!(e.raw_word, "나무-집01");
        assert_eq!(e.senses.len(), 1);
        assert_eq!(e.senses[0].pos.as_deref(), Some("명사"));
        assert_eq!(e.senses[0].cats, vec!["건설".to_string()]);
        assert_eq!(e.senses[0].definition.as_deref(), Some("나무로 지은 집."));
    }

    #[test]
    fn entity_and_char_refs_in_text() {
        let xml = r#"<channel><item><target_code>1</target_code><word_info><word>가&amp;나&#xAC00;</word></word_info></item></channel>"#;
        let out = parse_dict_xml(Dict::Stdict, xml.as_bytes(), Path::new("t.xml")).unwrap();
        assert_eq!(out.entries[0].raw_word, "가&나가");
    }

    #[test]
    fn broken_xml_is_error() {
        let xml = "<channel><item></channel>";
        assert!(parse_dict_xml(Dict::Stdict, xml.as_bytes(), Path::new("t.xml")).is_err());
    }
}
