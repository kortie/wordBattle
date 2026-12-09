//! 한 자리의 AI 선수 (ADR-0050 §3~§5, `docs/ffi-contract.md` §14.5).
//!
//! AI는 엔진의 읽기 전용 조회([`MatchView`])와 사전([`WordLookup`])만 본다. 판정은 다시 구현하지 않고
//! 엔진의 함수를 쓴다(`is_app_shown_candidate`, `is_dead_end`, `is_playable_reply`).

use std::collections::BTreeMap;

use serde::{Deserialize, Serialize};
use wordchain_core::{LookupError, MatchView, PlayerId, WordLookup, FIRST_MOVE_LOOKUP_PAGE};
use wordchain_hangul::{first_syllable, last_syllable, next_chars};

use crate::params::{AiLevel, AiParams, PickPolicy, MAX_THINK_MS};
use crate::rng::AiRng;

/// AI가 앉는 자리 하나. `start_match.config.ai_players`의 원소다(`docs/ffi-contract.md` §14.2).
///
/// ```
/// use wordchain_ai::{AiLevel, AiSeat};
/// use wordchain_core::PlayerId;
///
/// let seat: AiSeat = serde_json::from_str(r#"{"player":1,"level":"easy"}"#).unwrap();
/// assert_eq!(seat, AiSeat { player: PlayerId::P1, level: AiLevel::Easy });
/// // 모르는 필드·모르는 난이도·범위 밖의 자리는 읽는 단계에서 오류다.
/// assert!(serde_json::from_str::<AiSeat>(r#"{"player":1,"level":"easy","name":"x"}"#).is_err());
/// assert!(serde_json::from_str::<AiSeat>(r#"{"player":2,"level":"easy"}"#).is_err());
/// ```
#[derive(Clone, Copy, PartialEq, Eq, Debug, Serialize, Deserialize)]
#[serde(deny_unknown_fields)]
pub struct AiSeat {
    /// AI의 자리
    pub player: PlayerId,
    /// 난이도
    pub level: AiLevel,
}

/// AI가 포기한 까닭. 응답에는 실리지 않고 통계에만 쓰인다.
#[derive(Clone, Copy, PartialEq, Eq, Debug)]
pub enum GiveUpCause {
    /// 낼 단어가 있어도 확률로 포기했다
    Chance,
    /// 조건에 맞는 단어가 하나도 없었다
    NoCandidate,
}

/// AI가 이번 차례에 할 일.
#[derive(Clone, PartialEq, Eq, Debug)]
pub enum AiAction {
    /// 이 단어를 낸다(정규화된 표기)
    Submit(String),
    /// '모르겠어요'
    GiveUp(GiveUpCause),
}

/// 한 차례의 계획: 생각하는 시간과 할 일.
#[derive(Clone, PartialEq, Eq, Debug)]
pub struct AiPlan {
    /// 차례가 시작되고 이만큼 지난 `tick`에서 둔다. 항상 [`MAX_THINK_MS`] 이하
    pub think_ms: u32,
    /// 할 일
    pub action: AiAction,
}

/// AI가 낼 수 있는 단어 하나(대결 동안 바뀌지 않는 값만 담는다).
#[derive(Clone, PartialEq, Eq, Debug)]
struct Candidate {
    word: String,
    /// 끝글자
    last: char,
    /// 이 단어 뒤의 허용 첫 글자
    next: Vec<char>,
    /// 이 단어 뒤의 이을 단어 수(대결 시작 시점의 표 — 쓴 단어를 빼지 않은 값)
    continuations: u32,
    /// 이 단어 자신이 "이 단어 뒤의 이을 단어"에 들어가는가(예: `기러기` → `기`). 내고 나면 쓴 단어가 된다
    follows_itself: bool,
}

/// 끝글자 하나에 대해 "한방단어가 아닌 이을 단어"를 찾아 둔 기억.
///
/// 사전을 쪽 단위로 읽다가 **아직 쓰이지 않은** 것을 찾으면 멈추고, 다음에 이어서 읽는다.
#[derive(Clone, PartialEq, Eq, Debug, Default)]
struct ReplyScan {
    /// 지금까지 찾은 "한방단어가 아닌 이을 단어"
    found: Vec<String>,
    /// 다음에 읽을 허용 첫 글자의 위치
    char_index: usize,
    /// 그 글자에서 다음에 읽을 위치
    offset: u32,
    /// 끝까지 다 읽었는가
    done: bool,
}

/// 한 자리의 AI. 차례가 오면 "얼마 뒤에 무엇을 할지"([`AiPlan`])를 정한다.
///
/// - 난수는 대결 seed와 자리 번호로 만든 **AI 전용 흐름**이다(엔진의 난수와 섞이지 않는다).
/// - 같은 사전·설정·seed·호출 순서면 같은 계획이 나온다.
/// - AI가 내는 단어는 ADR-0050 §5의 조건을 모두 만족한다: 등급어, 일반어 일반 명사, 이번 대결의 허용 단어,
///   허용 목록으로 풀린 단어가 아님, 금지어·쓴 단어가 아님, 한방단어가 아님, 한방단어가 아닌 이을 단어를 남김.
/// - 예외는 하나다(ADR-0063): `dead_end_permille`이 0이 아닌 AI(전문가)는 **라운드의 첫 수가 아닌 차례**에
///   한방단어를 고를 수 있다. 그때도 앞의 여섯 조건(안전 기준)은 그대로이고, 한방단어 금지 설정에서는 고르지 않는다.
///
/// ```
/// use wordchain_ai::{AiAction, AiLevel, AiParams, AiPlayer, AiSeat, PickPolicy};
/// use wordchain_core::test_support::{start_word_noun, FakeDictionary};
/// use wordchain_core::{Command, Difficulty, GameState, MatchConfig};
///
/// // 시작 단어는 `기차`(초급)뿐이고, 그 뒤에 낼 수 있는 등급어는 `차표`(고급)뿐이다.
/// // `차도`는 등급이 없어 사람만 낼 수 있다. `표지` → `지도` → `도구` → `구도` → `도구`…로 이어진다.
/// let mut advanced = start_word_noun();
/// advanced.difficulty = Some(Difficulty::Advanced);
/// let dict = FakeDictionary::new()
///     .with_start_word("기차")
///     .with_word("차표", advanced)
///     .with_nouns(["차도", "표지", "지도", "도구", "구도"]);
/// let mut config = MatchConfig::new(3);
/// config.rules.allow_dead_end_words = false;
/// let mut game = GameState::new();
/// game.apply(&dict, Command::StartMatch { config }).unwrap();
/// let view = game.match_view().unwrap();
///
/// let params = AiParams {
///     vocab_max: Difficulty::Advanced,
///     pick: PickPolicy::Random,
///     sample: 1,
///     min_opponent_moves: 1,
///     give_up_permille: 0,
///     think_ms_min: 2_000,
///     think_ms_max: 4_000,
///     dead_end_permille: 0,
/// };
/// let seat = AiSeat { player: view.turn_player(), level: AiLevel::Hard };
/// let mut ai = AiPlayer::with_params(seat, params, 3);
/// let plan = ai.plan(&view, &dict).unwrap();
/// assert_eq!(plan.action, AiAction::Submit("차표".into()));
/// assert!((2_000..=4_000).contains(&plan.think_ms));
/// ```
#[derive(Clone, PartialEq, Eq, Debug)]
pub struct AiPlayer {
    seat: AiSeat,
    params: AiParams,
    rng: AiRng,
    /// 첫 글자 → 낼 수 있는 단어(표기 순). 첫 계획 때 한 번 읽는다
    pool: Option<BTreeMap<char, Vec<Candidate>>>,
    /// 첫 글자 → 조건 1~4·금지어를 만족하는 **한방단어**(표기 순). `dead_end_permille`이 0이면 늘 비어 있다
    dead_ends: BTreeMap<char, Vec<String>>,
    /// 끝글자 → 한방단어가 아닌 이을 단어의 기억
    replies: BTreeMap<char, ReplyScan>,
}

impl AiPlayer {
    /// 대결 seed와 자리에서 별도의 난수 흐름을 만든다. 조절값은 표([`AiParams::for_level`])의 것이다.
    pub fn new(seat: AiSeat, match_seed: u64) -> Self {
        AiPlayer::with_params(seat, AiParams::for_level(seat.level), match_seed)
    }

    /// 조절값을 직접 주고 만든다(조정·시험용). 제품은 [`AiPlayer::new`]를 쓴다.
    pub fn with_params(seat: AiSeat, params: AiParams, match_seed: u64) -> Self {
        AiPlayer {
            seat,
            params,
            rng: AiRng::new(match_seed, seat.player),
            pool: None,
            dead_ends: BTreeMap::new(),
            replies: BTreeMap::new(),
        }
    }

    /// 이 AI의 자리와 난이도.
    pub fn seat(&self) -> AiSeat {
        self.seat
    }

    /// 이 AI의 조절값.
    pub fn params(&self) -> AiParams {
        self.params
    }

    /// 이 자리의 차례가 시작됐을 때 한 번 부른다: 생각하는 시간과 할 일을 정한다.
    ///
    /// `Err`이면 난수기의 위치는 호출 전과 같다(다시 부르면 실패가 없었을 때와 같은 계획이 나온다).
    pub fn plan(
        &mut self,
        view: &MatchView<'_>,
        dict: &dyn WordLookup,
    ) -> Result<AiPlan, LookupError> {
        // 난수는 복사본으로 뽑고 끝까지 성공했을 때만 반영한다.
        let mut rng = self.rng.clone();
        let plan = self.plan_with(&mut rng, view, dict)?;
        self.rng = rng;
        Ok(plan)
    }

    /// 뽑는 순서(고정): 생각하는 시간 → 포기 여부 → (한방단어를 낼 수 있는 차례면) 한방단어 여부·고르기 → 후보 표본.
    ///
    /// `dead_end_permille`이 0이면 한방단어 단계에서 난수를 쓰지 않는다 — 쉬움·보통·어려움의 수는
    /// 전문가를 더하기 전과 같다.
    fn plan_with(
        &mut self,
        rng: &mut AiRng,
        view: &MatchView<'_>,
        dict: &dyn WordLookup,
    ) -> Result<AiPlan, LookupError> {
        let think_ms = self.draw_think_ms(rng);
        let give_up = |cause| AiPlan {
            think_ms,
            action: AiAction::GiveUp(cause),
        };
        if rng.chance_permille(self.params.give_up_permille) {
            return Ok(give_up(GiveUpCause::Chance));
        }
        self.ensure_pool(view, dict)?;

        // ADR-0063: 첫 수가 아닌 차례에는 한방단어를 고를 수 있다(조건 5·6 — 쓰지 않았고 첫 글자가 맞는 것).
        if let Some(word) = self.pick_dead_end(rng, view) {
            return Ok(AiPlan {
                think_ms,
                action: AiAction::Submit(word),
            });
        }

        // 쓴 단어를 첫 글자별로 센다(쓴 단어는 모두 허용 단어이므로 첫 글자 표에 들어 있다).
        let mut used_by_first: BTreeMap<char, u32> = BTreeMap::new();
        for word in view.used_words() {
            if let Ok(first) = first_syllable(word) {
                let count = used_by_first.entry(first).or_insert(0);
                *count = count.saturating_add(1);
            }
        }

        // 조건 5·6·8: 쓰지 않았고, 첫 글자가 허용 첫 글자이고, 상대에게 하한 이상을 남긴다.
        let min_moves = self.params.min_opponent_moves;
        let mut eligible: Vec<(&Candidate, u32)> = Vec::new();
        if let Some(pool) = &self.pool {
            for first in view.next_chars() {
                for candidate in pool.get(first).map_or(&[][..], Vec::as_slice) {
                    if view.is_used(&candidate.word) {
                        continue;
                    }
                    let moves = opponent_moves(candidate, &used_by_first);
                    if moves >= min_moves {
                        eligible.push((candidate, moves));
                    }
                }
            }
        }

        // 표본: 겹치지 않게 무작위로 뽑으면서 조건 7(한방단어가 아닌 이을 단어가 남는가)을 확인한다.
        let wanted = usize::from(self.params.sample.max(1));
        let mut chosen: Vec<(&Candidate, u32)> = Vec::new();
        let mut drawn = 0usize;
        while chosen.len() < wanted {
            let Some(offset) = rng.below(eligible.len().saturating_sub(drawn)) else {
                break;
            };
            eligible.swap(drawn, drawn.saturating_add(offset));
            let Some(&(candidate, moves)) = eligible.get(drawn) else {
                break;
            };
            drawn = drawn.saturating_add(1);
            if leaves_unused_reply(&mut self.replies, view, dict, candidate)? {
                chosen.push((candidate, moves));
            }
        }

        // 같은 값이면 먼저 뽑힌 것.
        let picked = match self.params.pick {
            PickPolicy::Random => chosen.first(),
            PickPolicy::Kind => chosen
                .iter()
                .reduce(|best, item| if item.1 > best.1 { item } else { best }),
            PickPolicy::Aggressive => {
                chosen
                    .iter()
                    .reduce(|best, item| if item.1 < best.1 { item } else { best })
            }
        };
        Ok(match picked {
            Some((candidate, _)) => AiPlan {
                think_ms,
                action: AiAction::Submit(candidate.word.clone()),
            },
            None => give_up(GiveUpCause::NoCandidate),
        })
    }

    /// 한방단어를 낼 차례면 하나를 고른다 (ADR-0063 §3).
    ///
    /// 조건: 조절값이 0이 아님, 한방단어 허용 설정, 라운드의 첫 수가 아님(엔진의 `DeadEndOnFirstMove`와 같은 정의),
    /// 조건 1~6을 만족하는 한방단어 후보가 1개 이상. 그다음 난수가 `dead_end_permille` 안이면 후보 가운데 무작위로 하나.
    /// 조건이 맞지 않으면 난수를 쓰지 않는다.
    fn pick_dead_end(&self, rng: &mut AiRng, view: &MatchView<'_>) -> Option<String> {
        if self.params.dead_end_permille == 0
            || !view.allows_dead_end_words()
            || view.is_first_move_of_round()
        {
            return None;
        }
        let candidates: Vec<&String> = view
            .next_chars()
            .iter()
            .filter_map(|first| self.dead_ends.get(first))
            .flatten()
            .filter(|word| !view.is_used(word))
            .collect();
        if candidates.is_empty() || !rng.chance_permille(self.params.dead_end_permille) {
            return None;
        }
        let index = rng.below(candidates.len())?;
        candidates.get(index).map(|word| (*word).clone())
    }

    /// 생각하는 시간을 범위 안에서 고르게 뽑는다. 항상 난수를 한 번 쓴다.
    fn draw_think_ms(&self, rng: &mut AiRng) -> u32 {
        let max = self.params.think_ms_max.min(MAX_THINK_MS);
        let min = self.params.think_ms_min.min(max);
        let span = usize::try_from(max - min).map_or(usize::MAX, |width| width.saturating_add(1));
        let extra = rng
            .below(span)
            .and_then(|extra| u32::try_from(extra).ok())
            .unwrap_or(0);
        min.saturating_add(extra).min(max)
    }

    /// 낼 수 있는 단어 목록을 처음 한 번 만든다(조건 1~4와 금지어, 한방단어 — 대결 동안 바뀌지 않는다).
    fn ensure_pool(
        &mut self,
        view: &MatchView<'_>,
        dict: &dyn WordLookup,
    ) -> Result<(), LookupError> {
        if self.pool.is_some() {
            return Ok(());
        }
        let vocab_max = self.params.vocab_max;
        let mut graded = dict.graded_words(vocab_max)?;
        // 사전이 표기 순으로 준다는 계약에 기대지 않고 한 번 더 정렬한다(결정론).
        graded.sort_by(|a, b| a.0.cmp(&b.0));
        graded.dedup_by(|a, b| a.0 == b.0);
        let dueum = view.dueum();
        let mut pool: BTreeMap<char, Vec<Candidate>> = BTreeMap::new();
        let mut dead_ends: BTreeMap<char, Vec<String>> = BTreeMap::new();
        let keep_dead_ends = self.params.dead_end_permille > 0;
        for (word, info) in graded {
            if !view.is_app_shown_candidate(&word, &info, vocab_max) {
                continue;
            }
            let (Ok(first), Ok(last)) = (first_syllable(&word), last_syllable(&word)) else {
                continue;
            };
            let next = next_chars(last, dueum);
            let continuations = view.continuation_count(&word);
            if continuations == 0 {
                // 한방단어 (조건 7의 앞부분). 전문가만 따로 모아 둔다 — 조건 1~4·금지어는 이미 걸렀다(ADR-0063 §3).
                if keep_dead_ends {
                    dead_ends.entry(first).or_default().push(word);
                }
                continue;
            }
            let follows_itself = next.contains(&first);
            pool.entry(first).or_default().push(Candidate {
                word,
                last,
                next,
                continuations,
                follows_itself,
            });
        }
        self.pool = Some(pool);
        self.dead_ends = dead_ends;
        Ok(())
    }
}

/// 이 단어를 냈을 때 상대에게 남는 이을 단어 수: 첫 글자 표의 값에서 이미 쓴 단어(와 이 단어 자신)를 뺀다.
fn opponent_moves(candidate: &Candidate, used_by_first: &BTreeMap<char, u32>) -> u32 {
    let used = candidate
        .next
        .iter()
        .map(|c| used_by_first.get(c).copied().unwrap_or(0))
        .fold(0u32, u32::saturating_add);
    candidate
        .continuations
        .saturating_sub(used)
        .saturating_sub(u32::from(candidate.follows_itself))
}

/// 조건 7의 뒷부분: 이 단어 뒤에 **아직 쓰이지 않은** "한방단어가 아닌 이을 단어"가 1개 이상 있는가.
///
/// 엔진의 시작 단어 조건(§5.5의 6)과 같은 판정([`MatchView::is_playable_reply`])을 쓰되,
/// 이미 쓴 단어와 이 단어 자신은 뺀다(상대가 실제로 낼 수 있는 단어여야 한다).
fn leaves_unused_reply(
    replies: &mut BTreeMap<char, ReplyScan>,
    view: &MatchView<'_>,
    dict: &dyn WordLookup,
    candidate: &Candidate,
) -> Result<bool, LookupError> {
    let scan = replies.entry(candidate.last).or_default();
    loop {
        let open = scan
            .found
            .iter()
            .any(|word| *word != candidate.word && !view.is_used(word));
        if open {
            return Ok(true);
        }
        if scan.done {
            return Ok(false);
        }
        let Some(&first) = candidate.next.get(scan.char_index) else {
            scan.done = true;
            continue;
        };
        let page = dict.words_starting_with(first, scan.offset, FIRST_MOVE_LOOKUP_PAGE)?;
        if page.is_empty() {
            scan.char_index = scan.char_index.saturating_add(1);
            scan.offset = 0;
            continue;
        }
        scan.found.extend(
            page.into_iter()
                .filter(|(word, info)| view.is_playable_reply(word, info))
                .map(|(word, _)| word),
        );
        match scan.offset.checked_add(FIRST_MOVE_LOOKUP_PAGE) {
            Some(offset) => scan.offset = offset,
            None => {
                // u32 범위를 넘는 목록은 없다. 넘치면 그 글자는 다 본 것으로 한다.
                scan.char_index = scan.char_index.saturating_add(1);
                scan.offset = 0;
            }
        }
    }
}
