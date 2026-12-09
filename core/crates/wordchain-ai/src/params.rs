//! 난이도와 조절값 표 (ADR-0050 §4, `docs/ffi-contract.md` §14.5).
//!
//! 세기를 정하는 숫자는 **이 파일의 [`AiParamTable::DEFAULT`] 한 곳**에만 있다.
//! 값은 ADR-0050 §4의 초기 제안값 그대로이고, ADR-0051의 시뮬레이션(`wordchain-cli simulate`)에서
//! 수용 기준을 넘는 것을 확인했다(아래 [`AiParamTable::DEFAULT`]의 기록).

use serde::{Deserialize, Serialize};
use wordchain_core::Difficulty;

/// 생각하는 시간의 상한(ms) — 15초 미만의 고정 상한이다(ADR-0061: 제한시간이 30초가 돼도 값은 그대로).
/// 턴 제한시간에서 경고 시점(남은 5초)을 뺀 값(25초)보다 작으므로 AI 차례에는
/// `timer_warning`도 시간 초과도 없다(`docs/ffi-contract.md` §14.4).
pub const MAX_THINK_MS: u32 = 14_999;

/// 천분율의 최댓값(= 100%).
pub(crate) const PERMILLE_MAX: u16 = 1_000;

/// AI 난이도. JSON에서는 `"easy"` / `"normal"` / `"hard"` / `"expert"`(ADR-0063).
///
/// ```
/// use wordchain_ai::AiLevel;
///
/// assert_eq!(serde_json::to_string(&AiLevel::Easy).unwrap(), r#""easy""#);
/// assert_eq!(AiLevel::from_name("hard"), Some(AiLevel::Hard));
/// assert_eq!(AiLevel::Normal.name(), "normal");
/// assert!(AiLevel::Easy < AiLevel::Normal && AiLevel::Normal < AiLevel::Hard);
/// // 전문가는 어려움 위의 네 번째 단계다. 둘째 수부터 한방단어(예: `알루미늄`)도 낸다.
/// assert_eq!(serde_json::from_str::<AiLevel>(r#""expert""#).unwrap(), AiLevel::Expert);
/// assert!(AiLevel::Hard < AiLevel::Expert);
/// ```
#[derive(Clone, Copy, PartialEq, Eq, PartialOrd, Ord, Hash, Debug, Serialize, Deserialize)]
#[serde(rename_all = "snake_case")]
pub enum AiLevel {
    /// 쉬움
    Easy,
    /// 보통
    Normal,
    /// 어려움
    Hard,
    /// 전문가 — 라운드의 둘째 수부터 한방단어도 낸다 (ADR-0063)
    Expert,
}

impl AiLevel {
    /// 네 난이도 전부, 약한 것부터.
    pub const ALL: [AiLevel; 4] = [
        AiLevel::Easy,
        AiLevel::Normal,
        AiLevel::Hard,
        AiLevel::Expert,
    ];

    /// JSON·명령줄에서 쓰는 이름.
    pub const fn name(self) -> &'static str {
        match self {
            AiLevel::Easy => "easy",
            AiLevel::Normal => "normal",
            AiLevel::Hard => "hard",
            AiLevel::Expert => "expert",
        }
    }

    /// 이름으로 찾는다. 모르는 이름이면 `None`.
    pub fn from_name(name: &str) -> Option<AiLevel> {
        AiLevel::ALL.into_iter().find(|level| level.name() == name)
    }
}

/// 후보 표본 가운데에서 고르는 방식.
#[derive(Clone, Copy, PartialEq, Eq, Debug)]
pub enum PickPolicy {
    /// 친절: 상대가 이을 단어가 **많은** 쪽
    Kind,
    /// 무작위: 처음 뽑힌 것
    Random,
    /// 공격: 상대가 이을 단어가 **적은** 쪽
    Aggressive,
}

/// 한 난이도의 조절값. 값은 [`AiParamTable`]에만 있다(JSON으로 오가지 않는다).
///
/// ```
/// use wordchain_ai::{AiLevel, AiParams, PickPolicy, MAX_THINK_MS};
/// use wordchain_core::Difficulty;
///
/// let easy = AiParams::for_level(AiLevel::Easy);
/// // 쉬움은 초급 단어만 내고, 아이가 잇기 쉬운 단어(예: `기차` → 차로 시작하는 말이 많다)를 고른다.
/// assert_eq!(easy.vocab_max, Difficulty::Beginner);
/// assert_eq!(easy.pick, PickPolicy::Kind);
/// assert!(easy.think_ms_max <= MAX_THINK_MS);
/// ```
#[derive(Clone, Copy, PartialEq, Eq, Debug)]
pub struct AiParams {
    /// 한국어기초사전 등급의 상한(초급 / 중급 / 고급). AI는 등급이 있는 단어만 낸다
    pub vocab_max: Difficulty,
    /// 표본 가운데에서 고르는 방식
    pub pick: PickPolicy,
    /// 후보 표본 수. 조건에 맞는 후보에서 무작위로 이만큼 뽑아 비교한다(0은 1로 본다)
    pub sample: u8,
    /// 상대에게 남기는 이을 단어 수의 하한(이미 쓴 단어를 뺀 수). 이보다 적게 남기는 단어는 내지 않는다
    pub min_opponent_moves: u32,
    /// 차례마다 낼 단어가 있어도 포기할 확률(천분율 — 부동소수를 쓰지 않는다)
    pub give_up_permille: u16,
    /// 생각하는 시간의 하한(ms)
    pub think_ms_min: u32,
    /// 생각하는 시간의 상한(ms). [`MAX_THINK_MS`]를 넘는 값은 그 값으로 자른다
    pub think_ms_max: u32,
    /// 라운드의 첫 수가 아닌 차례에 한방단어 후보가 있을 때 그것을 고를 확률(천분율, ADR-0063).
    /// 0이면 한방단어를 내지 않는다. 한방단어 금지 설정(`allow_dead_end_words: false`)에서는 값과 무관하게 내지 않는다
    pub dead_end_permille: u16,
}

impl AiParams {
    /// 난이도의 조절값([`AiParamTable::DEFAULT`]의 값).
    pub const fn for_level(level: AiLevel) -> AiParams {
        AiParamTable::DEFAULT.get(level)
    }
}

/// 난이도별 조절값 표. 제품은 [`AiParamTable::DEFAULT`]만 쓴다. 다른 값은 조정(`simulate --set`)과 시험용이다.
///
/// ```
/// use wordchain_ai::{AiLevel, AiParamTable};
///
/// let table = AiParamTable::DEFAULT;
/// // 높은 난이도일수록 덜 포기한다.
/// assert!(table.get(AiLevel::Easy).give_up_permille > table.get(AiLevel::Normal).give_up_permille);
/// assert!(table.get(AiLevel::Normal).give_up_permille > table.get(AiLevel::Hard).give_up_permille);
/// ```
#[derive(Clone, Copy, PartialEq, Eq, Debug)]
pub struct AiParamTable {
    /// 쉬움
    pub easy: AiParams,
    /// 보통
    pub normal: AiParams,
    /// 어려움
    pub hard: AiParams,
    /// 전문가 (ADR-0063)
    pub expert: AiParams,
}

impl AiParamTable {
    /// 제품이 쓰는 표. **조절값을 바꿀 곳은 여기뿐이다.**
    ///
    /// 바꾸면 `cargo run --release -p wordchain-cli -- simulate`를 seed 목록 둘(`--seeds tune`,
    /// `--seeds confirm`)로 다시 돌린다(ADR-0051·0063: 네 짝 모두 825승 이상, 무효 0).
    ///
    /// 2026-12-07, 사전 DB 스키마 3으로 잰 값(짝마다 1,000대결, 높은 난이도의 승수 — 무효는 모두 0):
    ///
    /// | 짝 | seed 1..=1000 | seed 100001..=101000 |
    /// |---|---|---|
    /// | 보통 대 쉬움 | 944 | 943 |
    /// | 어려움 대 보통 | 989 | 987 |
    /// | 어려움 대 쉬움 | 999 | 1000 |
    ///
    /// 같은 날 한방단어 **허용**(ADR-0057, 앱 설정)으로 다시 잰 값도 위와 같다: 어려움 이하의 AI는 어느 설정에서도
    /// 한방단어를 내지 않으므로(ADR-0050 §5의 7) 그 세 짝은 이 설정에 따라 달라지지 않는다.
    ///
    /// **전문가**(ADR-0063): 초기 제안값(`sample` 32, `give_up_permille` 20, `dead_end_permille` 400)으로는
    /// 전문가 대 어려움이 749승(seed 1..=1000)이라 기준에 못 미쳤다. ADR의 순서대로 맞췄다:
    /// `dead_end_permille`을 700·1000으로 올려도 753·755승(한방단어 후보가 드물다 — 대결당 0.1~0.3수)이라
    /// 400 그대로 두고, `give_up_permille` 20 → 0(778승), `sample` 32 → 128로 올렸다.
    /// 2026-12-09, 같은 사전 DB(앱 설정: 한방단어 허용, 금지 카테고리 없음)로 잰 값:
    ///
    /// | 짝 | seed 1..=1000 | seed 100001..=101000 |
    /// |---|---|---|
    /// | 전문가 대 어려움 | 879 | 881 |
    ///
    /// 전문가가 한방단어로 낸 수는 대결당 0.11수, 그 뒤의 타격도 대결당 0.11번이다(ADR-0063 §4의 위쪽 한계
    /// "평균 절반 이하" 안).
    pub const DEFAULT: AiParamTable = AiParamTable {
        easy: AiParams {
            vocab_max: Difficulty::Beginner,
            pick: PickPolicy::Kind,
            sample: 8,
            min_opponent_moves: 100,
            give_up_permille: 450,
            think_ms_min: 2_500,
            think_ms_max: 5_000,
            dead_end_permille: 0,
        },
        normal: AiParams {
            vocab_max: Difficulty::Intermediate,
            pick: PickPolicy::Random,
            sample: 1,
            min_opponent_moves: 10,
            give_up_permille: 180,
            think_ms_min: 2_000,
            think_ms_max: 4_000,
            dead_end_permille: 0,
        },
        hard: AiParams {
            vocab_max: Difficulty::Advanced,
            pick: PickPolicy::Aggressive,
            sample: 16,
            min_opponent_moves: 1,
            give_up_permille: 60,
            think_ms_min: 1_500,
            think_ms_max: 3_000,
            dead_end_permille: 0,
        },
        expert: AiParams {
            vocab_max: Difficulty::Advanced,
            pick: PickPolicy::Aggressive,
            sample: 128,
            min_opponent_moves: 1,
            give_up_permille: 0,
            think_ms_min: 1_500,
            think_ms_max: 3_000,
            dead_end_permille: 400,
        },
    };

    /// 한 난이도의 조절값.
    pub const fn get(&self, level: AiLevel) -> AiParams {
        match level {
            AiLevel::Easy => self.easy,
            AiLevel::Normal => self.normal,
            AiLevel::Hard => self.hard,
            AiLevel::Expert => self.expert,
        }
    }

    /// 한 난이도의 조절값을 고친다(조정·시험용).
    pub fn get_mut(&mut self, level: AiLevel) -> &mut AiParams {
        match level {
            AiLevel::Easy => &mut self.easy,
            AiLevel::Normal => &mut self.normal,
            AiLevel::Hard => &mut self.hard,
            AiLevel::Expert => &mut self.expert,
        }
    }
}

impl Default for AiParamTable {
    fn default() -> Self {
        AiParamTable::DEFAULT
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn default_table_is_within_bounds() {
        for level in AiLevel::ALL {
            let params = AiParams::for_level(level);
            assert!(params.think_ms_min <= params.think_ms_max, "{level:?}");
            assert!(params.think_ms_max <= MAX_THINK_MS, "{level:?}");
            assert!(params.give_up_permille <= PERMILLE_MAX, "{level:?}");
            assert!(params.dead_end_permille <= PERMILLE_MAX, "{level:?}");
            assert!(params.sample >= 1, "{level:?}");
            assert!(params.min_opponent_moves >= 1, "{level:?}");
        }
    }

    /// ADR-0051 §3: 쉬움은 초급 단어만, 친절하게, 5초 안에.
    #[test]
    fn easy_keeps_the_child_friendly_guards() {
        let easy = AiParams::for_level(AiLevel::Easy);
        assert_eq!(easy.vocab_max, Difficulty::Beginner);
        assert_eq!(easy.pick, PickPolicy::Kind);
        assert!(easy.min_opponent_moves >= 100);
        assert!(easy.think_ms_max <= 5_000);
    }

    #[test]
    fn vocabulary_widens_with_the_level() {
        let grade = |level| AiParams::for_level(level).vocab_max;
        assert!(grade(AiLevel::Easy) <= grade(AiLevel::Normal));
        assert!(grade(AiLevel::Normal) <= grade(AiLevel::Hard));
        assert!(grade(AiLevel::Hard) <= grade(AiLevel::Expert));
    }

    #[test]
    fn level_names_round_trip() {
        for level in AiLevel::ALL {
            assert_eq!(AiLevel::from_name(level.name()), Some(level));
            assert_eq!(
                serde_json::to_string(&level).unwrap(),
                format!("\"{}\"", level.name())
            );
        }
        // ADR-0063: `expert`는 이제 아는 이름이다. 모르는 이름은 여전히 오류다.
        assert_eq!(AiLevel::from_name("expert"), Some(AiLevel::Expert));
        assert_eq!(
            serde_json::from_str::<AiLevel>(r#""expert""#).unwrap(),
            AiLevel::Expert
        );
        assert_eq!(AiLevel::from_name("master"), None);
        assert!(serde_json::from_str::<AiLevel>(r#""master""#).is_err());
        assert!(serde_json::from_str::<AiLevel>(r#""Expert""#).is_err());
    }

    #[test]
    fn four_levels_in_order() {
        assert_eq!(AiLevel::ALL.len(), 4);
        assert!(AiLevel::ALL.windows(2).all(|pair| pair[0] < pair[1]));
        assert_eq!(AiLevel::ALL[3], AiLevel::Expert);
    }

    /// ADR-0063 §4: 한방단어를 고르는 조절값은 전문가만 0이 아니다. 전문가의 나머지 값은 어려움보다 약하지 않다.
    #[test]
    fn only_expert_plays_dead_end_words() {
        for level in [AiLevel::Easy, AiLevel::Normal, AiLevel::Hard] {
            assert_eq!(AiParams::for_level(level).dead_end_permille, 0, "{level:?}");
        }
        let hard = AiParams::for_level(AiLevel::Hard);
        let expert = AiParams::for_level(AiLevel::Expert);
        assert!(expert.dead_end_permille > 0);
        assert_eq!(expert.vocab_max, Difficulty::Advanced);
        assert_eq!(expert.pick, PickPolicy::Aggressive);
        assert!(expert.sample >= hard.sample);
        assert!(expert.give_up_permille <= hard.give_up_permille);
        assert_eq!(expert.min_opponent_moves, 1);
        assert_eq!(
            (expert.think_ms_min, expert.think_ms_max),
            (hard.think_ms_min, hard.think_ms_max)
        );
    }

    #[test]
    fn table_can_be_adjusted_for_tuning() {
        let mut table = AiParamTable::default();
        table.get_mut(AiLevel::Normal).give_up_permille = 0;
        assert_eq!(table.get(AiLevel::Normal).give_up_permille, 0);
        assert_eq!(
            table.get(AiLevel::Easy),
            AiParamTable::DEFAULT.get(AiLevel::Easy)
        );
    }
}
