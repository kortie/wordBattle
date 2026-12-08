//! seed로 만드는 결정론적 난수 (`docs/architecture.md` §7.2).

use rand_chacha::ChaCha8Rng;
use rand_core::{Rng, SeedableRng};

/// 대결 하나의 난수기. ChaCha8을 `MatchConfig.seed`로 만든다.
#[derive(Debug, Clone, PartialEq, Eq)]
pub(crate) struct MatchRng(ChaCha8Rng);

impl MatchRng {
    pub(crate) fn from_seed(seed: u64) -> Self {
        MatchRng(ChaCha8Rng::seed_from_u64(seed))
    }

    /// `n` 미만의 수를 뽑는다: `(next_u64() × n) >> 64` (128비트 곱의 상위 64비트).
    ///
    /// `n`이 0이면 뽑지 않고 `None`.
    pub(crate) fn below(&mut self, n: usize) -> Option<usize> {
        if n == 0 {
            return None;
        }
        let product = u128::from(self.0.next_u64()) * (n as u128);
        usize::try_from(product >> 64).ok()
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn below_is_deterministic_and_in_range() {
        let mut a = MatchRng::from_seed(42);
        let mut b = MatchRng::from_seed(42);
        for n in [1usize, 2, 3, 10, 6_036] {
            let x = a.below(n).unwrap();
            assert_eq!(Some(x), b.below(n));
            assert!(x < n);
        }
    }

    #[test]
    fn below_zero_draws_nothing() {
        let mut a = MatchRng::from_seed(7);
        let mut b = MatchRng::from_seed(7);
        assert_eq!(a.below(0), None);
        // 0을 물어도 난수를 쓰지 않았으므로 다음 값이 같다.
        assert_eq!(a.below(1000), b.below(1000));
    }

    #[test]
    fn below_one_is_always_zero() {
        let mut rng = MatchRng::from_seed(123);
        for _ in 0..50 {
            assert_eq!(rng.below(1), Some(0));
        }
    }

    /// 의존성 버전을 올릴 때 출력이 바뀌지 않는지 지키는 고정값(§7.2의 확인 필요 항목).
    #[test]
    fn seed_42_sequence_is_pinned() {
        let mut rng = MatchRng::from_seed(42);
        let drawn: Vec<usize> = (0..6).map(|_| rng.below(1000).unwrap()).collect();
        let mut again = MatchRng::from_seed(42);
        let drawn_again: Vec<usize> = (0..6).map(|_| again.below(1000).unwrap()).collect();
        assert_eq!(drawn, drawn_again);
        assert_eq!(drawn, PINNED_SEED_42);
    }

    const PINNED_SEED_42: [usize; 6] = [681, 950, 427, 627, 288, 149];
}
