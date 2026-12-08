//! AI 전용 난수 (ADR-0050 §3).
//!
//! 엔진의 난수기(`MatchConfig.seed`로 만든 ChaCha8의 흐름 0 — 첫 선공과 시작 단어)와 **같은 seed,
//! 다른 흐름(stream)** 을 쓴다. 자리 0의 AI는 흐름 1, 자리 1의 AI는 흐름 2다. 그래서 AI가 있든 없든
//! 같은 seed의 선공·시작 단어 순서는 같다.

use rand_chacha::ChaCha8Rng;
use rand_core::{Rng, SeedableRng};
use wordchain_core::PlayerId;

use crate::params::PERMILLE_MAX;

/// 한 자리의 AI가 쓰는 난수기.
#[derive(Debug, Clone, PartialEq, Eq)]
pub(crate) struct AiRng(ChaCha8Rng);

impl AiRng {
    /// 대결 seed와 자리 번호로 만든다.
    pub(crate) fn new(seed: u64, seat: PlayerId) -> Self {
        let mut rng = ChaCha8Rng::seed_from_u64(seed);
        rng.set_stream(u64::from(u8::from(seat)) + 1);
        AiRng(rng)
    }

    /// `n` 미만의 수를 뽑는다(엔진과 같은 방식: 128비트 곱의 상위 64비트). `n`이 0이면 뽑지 않고 `None`.
    pub(crate) fn below(&mut self, n: usize) -> Option<usize> {
        if n == 0 {
            return None;
        }
        let product = u128::from(self.0.next_u64()) * (n as u128);
        usize::try_from(product >> 64).ok()
    }

    /// 천분율 `permille`의 확률로 참. 항상 난수를 한 번 쓴다.
    pub(crate) fn chance_permille(&mut self, permille: u16) -> bool {
        self.below(usize::from(PERMILLE_MAX))
            .is_some_and(|roll| roll < usize::from(permille))
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn same_seed_and_seat_give_the_same_sequence() {
        let mut a = AiRng::new(42, PlayerId::P1);
        let mut b = AiRng::new(42, PlayerId::P1);
        for _ in 0..20 {
            assert_eq!(a.below(1_000), b.below(1_000));
        }
    }

    #[test]
    fn seats_use_different_streams() {
        let mut a = AiRng::new(42, PlayerId::P0);
        let mut b = AiRng::new(42, PlayerId::P1);
        let xs: Vec<_> = (0..8).map(|_| a.below(1_000_000)).collect();
        let ys: Vec<_> = (0..8).map(|_| b.below(1_000_000)).collect();
        assert_ne!(xs, ys);
    }

    #[test]
    fn ai_stream_differs_from_the_engine_stream() {
        // 엔진은 같은 seed의 흐름 0을 쓴다.
        let mut engine = ChaCha8Rng::seed_from_u64(42);
        let mut ai = AiRng::new(42, PlayerId::P0);
        let xs: Vec<u64> = (0..4).map(|_| engine.next_u64()).collect();
        let ys: Vec<u64> = (0..4).map(|_| ai.0.next_u64()).collect();
        assert_ne!(xs, ys);
    }

    #[test]
    fn chance_bounds() {
        let mut rng = AiRng::new(1, PlayerId::P0);
        assert!((0..200).all(|_| !rng.chance_permille(0)));
        assert!((0..200).all(|_| rng.chance_permille(1_000)));
        assert_eq!(rng.below(0), None);
    }

    /// 의존성 버전을 올릴 때 AI의 수가 바뀌지 않는지 지키는 고정값.
    #[test]
    fn seed_42_seat_1_sequence_is_pinned() {
        let mut rng = AiRng::new(42, PlayerId::P1);
        let drawn: Vec<usize> = (0..6).filter_map(|_| rng.below(1_000)).collect();
        assert_eq!(drawn, PINNED);
    }

    const PINNED: [usize; 6] = [183, 294, 514, 120, 274, 470];
}
