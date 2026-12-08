//! 시연용 내장 사전.
//!
//! `--demo`를 줄 때만 쓰는 **작은 표본**이다(사전 DB 없이 CLI를 돌려 보는 용도, 실제 사전은 `wordchain-dict`).
//! 국립국어원 사전의 판정이 아니며, 여기 없는 말은 모두 "사전에 없는 단어"로 거절된다.

use std::collections::BTreeMap;

use wordchain_core::{
    CategoryId, CategorySet, Difficulty, LookupError, NounKinds, Sources, UsageKinds, WordFilter,
    WordInfo, WordLookup,
};

/// 시연용 사전이 아는 카테고리 id(비트는 순서대로 0번부터). 단어에는 카테고리가 붙어 있지 않다.
const CATEGORIES: [&str; 8] = [
    "profanity",
    "sexual",
    "violence",
    "hate",
    "substance",
    "specialized",
    "religion",
    "military",
];

/// 라운드 시작 단어 후보(초급 일반어로 취급한다).
const START_WORDS: &[&str] = &[
    "기차",
    "사과",
    "나무",
    "학교",
    "바다",
    "우유",
    "가방",
    "모자",
    "나비",
    "고양이",
    "자전거",
    "수박",
    "연필",
    "요리",
    "지구",
    "친구",
];

/// 그 밖의 명사.
const WORDS: &[&str] = &[
    "차표",
    "표지",
    "구두",
    "두부",
    "부모",
    "자두",
    "두유",
    "유리",
    "리본",
    "이불",
    "불고기",
    "기린",
    "인사",
    "과자",
    "거북이",
    "이름",
    "음악",
    "악기",
    "도시",
    "시장",
    "장미",
    "미소",
    "소리",
    "이야기",
    "기차역",
    "역사",
    "사자",
    "자리",
    "더위",
    "위로",
    "로봇",
    "무지개",
    "개미",
    "미술",
    "술래",
    "내일",
    "일기",
    "기름",
    "음식",
    "식물",
    "물고기",
    "물감",
    "감자",
    "자동차",
    "차고",
    "고기",
    "고래",
    "이마",
    "마음",
    "음료수",
    "박수",
    "수영",
    "영화",
    "화가",
    "방학",
    "교실",
    "실내화",
    "화분",
    "분수",
    "수건",
    "건물",
    "물병",
    "병원",
    "원숭이",
    "이사",
    "사탕",
    "탕수육",
    "육지",
    "지도",
    "도토리",
    "토끼",
    "이웃",
    "웃음",
    "성공",
    "공책",
    "책상",
    "상자",
    "자연",
    "필통",
    "통조림",
    "다리",
    "바나나",
    "비누",
    "누나",
    "나라",
    "라면",
    "하늘",
    "바람",
    "우산",
    "산책",
    "책가방",
    "방울",
    "울타리",
    "유치원",
    "스키",
    "키위",
    "위치",
    "치마",
    "마차",
    "차례",
    "예절",
    "절약",
    "약속",
    "속도",
    "도서관",
    "관심",
    "심장",
    "장난감",
    "감기",
    "기분",
    "분필",
    "여우",
    "우주",
    "주사위",
    "위성",
    "소녀",
    "여름",
    "녹차",
    "홍차",
    "풍차",
    "김밥",
    "밥상",
    "상추",
    "추석",
    "석양",
    "양말",
    "양파",
    "파도",
    "도마",
    "마늘",
    "아기",
    "기억",
    "오리",
    "오이",
    "이모",
    "모래",
    "내복",
    "복숭아",
    "아침",
    "침대",
    "대문",
    "문제",
    "제비",
    "비행기",
    "기타",
    "타조",
    "조개",
    "개구리",
    "이빨",
    "빨래",
    "용기",
    "구름",
];

/// 메모리 안의 시연용 사전.
#[derive(Debug, Clone)]
pub struct DemoDictionary {
    words: BTreeMap<String, WordInfo>,
}

impl DemoDictionary {
    /// 내장 표본으로 사전을 만든다.
    pub fn new() -> Self {
        let noun = WordInfo {
            nouns: NounKinds {
                common: true,
                ..NounKinds::default()
            },
            usage: UsageKinds {
                general: true,
                ..UsageKinds::default()
            },
            sources: Sources {
                stdict: true,
                opendict: true,
                krdict: false,
            },
            categories: CategorySet::default(),
            difficulty: None,
            safe_without_allowlist: true,
        };
        let mut start = noun;
        start.sources.krdict = true;
        start.difficulty = Some(Difficulty::Beginner);

        let mut words = BTreeMap::new();
        for word in WORDS {
            words.insert(word.to_string(), noun);
        }
        for word in START_WORDS {
            words.insert(word.to_string(), start);
        }
        DemoDictionary { words }
    }

    /// 단어 수.
    pub fn len(&self) -> usize {
        self.words.len()
    }
}

impl Default for DemoDictionary {
    fn default() -> Self {
        DemoDictionary::new()
    }
}

impl WordLookup for DemoDictionary {
    fn resolve_categories(&self, ids: &[CategoryId]) -> Result<CategorySet, LookupError> {
        let mut set = CategorySet::default();
        for id in ids {
            match CATEGORIES.iter().position(|known| *known == id.as_str()) {
                Some(bit) => set = set.union(CategorySet::from_bits(1u32 << bit)),
                None => return Err(LookupError::UnknownCategory(id.as_str().to_string())),
            }
        }
        Ok(set)
    }

    fn lookup(&self, word: &str) -> Result<Option<WordInfo>, LookupError> {
        Ok(self.words.get(word).copied())
    }

    fn count_allowed_by_first_char(
        &self,
        filter: &WordFilter,
    ) -> Result<Vec<(char, u32)>, LookupError> {
        let mut counts: BTreeMap<char, u32> = BTreeMap::new();
        for (word, info) in &self.words {
            if !filter.allows(info) {
                continue;
            }
            if let Some(first) = word.chars().next() {
                let count = counts.entry(first).or_insert(0);
                *count = count.saturating_add(1);
            }
        }
        Ok(counts.into_iter().collect())
    }

    fn graded_words(&self, max: Difficulty) -> Result<Vec<(String, WordInfo)>, LookupError> {
        Ok(self
            .words
            .iter()
            .filter(|(_, info)| info.difficulty.is_some_and(|d| d <= max))
            .map(|(word, info)| (word.clone(), *info))
            .collect())
    }

    fn words_starting_with(
        &self,
        first: char,
        offset: u32,
        limit: u32,
    ) -> Result<Vec<(String, WordInfo)>, LookupError> {
        Ok(self
            .words
            .iter()
            .filter(|(word, _)| word.starts_with(first))
            .skip(usize::try_from(offset).unwrap_or(usize::MAX))
            .take(usize::try_from(limit).unwrap_or(usize::MAX))
            .map(|(word, info)| (word.clone(), *info))
            .collect())
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    use wordchain_core::{Command, Event, GameState, MatchConfig};

    #[test]
    fn sample_has_no_duplicates() {
        assert_eq!(DemoDictionary::new().len(), WORDS.len() + START_WORDS.len());
    }

    #[test]
    fn every_seed_can_start_a_match() {
        let dict = DemoDictionary::new();
        for seed in 0..50 {
            let mut game = GameState::new();
            let events = game
                .apply(
                    &dict,
                    Command::StartMatch {
                        config: MatchConfig::new(seed),
                    },
                )
                .unwrap();
            assert!(matches!(events.as_slice(), [Event::MatchStarted { .. }]));
        }
    }

    #[test]
    fn every_sample_word_is_a_playable_word() {
        // 표본의 모든 단어는 (첫 글자만 맞으면) 엔진이 받아 주는 형식이어야 한다:
        // 첫 글자가 틀린 상태로 내면 WrongStartChar이고 단어가 실린다(사전에 있고 금지가 아니다).
        let dict = DemoDictionary::new();
        let mut game = GameState::new();
        let events = game
            .apply(
                &dict,
                Command::StartMatch {
                    config: MatchConfig::new(1),
                },
            )
            .unwrap();
        let Event::MatchStarted {
            first_player,
            next_chars,
            ..
        } = &events[0]
        else {
            panic!("{events:?}")
        };
        for word in WORDS.iter().chain(START_WORDS.iter()) {
            let first = word.chars().next().unwrap();
            if next_chars.contains(&first) {
                continue;
            }
            let events = game
                .apply(
                    &dict,
                    Command::SubmitWord {
                        player: *first_player,
                        word: word.to_string(),
                    },
                )
                .unwrap();
            assert!(
                matches!(
                    events.as_slice(),
                    [Event::WordRejected { word: Some(shown), .. }] if shown == word
                ),
                "{word}: {events:?}"
            );
        }
    }
}
