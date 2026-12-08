// 대결 종목 연출의 얼굴 (CLAUDE.md §5, battle-mode 스킬 §2).
//
// - 종목은 "연출"일 뿐이다. 승패·타격 수는 Rust 이벤트 값으로만 정해진다.
// - 스테이지는 엔진을 부르지 않는다. 이벤트 → BattleSession(Game) → IBattleStage 단방향이다.
// - 같은 값으로 두 번 불려도 화면 결과가 같아야 한다(idempotent).
using System;
using System.Collections.Generic;

namespace WordChainBattle.Battle
{
    /// <summary>
    /// 플레이어 자리. 엔진의 플레이어 번호(0, 1)와 같다. 화면에는 "1번 선수"(= <see cref="First"/>)처럼 1부터 보인다.
    /// </summary>
    public enum PlayerSlot
    {
        First = 0,
        Second = 1,
    }

    /// <summary><see cref="PlayerSlot"/> ↔ 엔진 플레이어 번호.</summary>
    public static class PlayerSlots
    {
        /// <summary>엔진의 플레이어 번호(0 또는 1)를 자리로 바꾼다.</summary>
        public static PlayerSlot FromIndex(int player)
        {
            switch (player)
            {
                case 0:
                    return PlayerSlot.First;
                case 1:
                    return PlayerSlot.Second;
                default:
                    throw new ArgumentOutOfRangeException(nameof(player), player, "player must be 0 or 1");
            }
        }

        /// <summary>엔진의 플레이어 번호(0 또는 1).</summary>
        public static int Index(this PlayerSlot slot)
        {
            return slot == PlayerSlot.First ? 0 : 1;
        }

        /// <summary>상대 자리.</summary>
        public static PlayerSlot Other(this PlayerSlot slot)
        {
            return slot == PlayerSlot.First ? PlayerSlot.Second : PlayerSlot.First;
        }
    }

    /// <summary>
    /// 대결 종목 연출. 종목 하나 = 이 인터페이스의 구현 하나(battle-mode 스킬 §5).
    /// </summary>
    /// <remarks>
    /// <para><b>hits의 뜻</b>(docs/ffi-contract.md §5): <c>hits[i]</c>는 <b>i번 플레이어의 공격 성공 횟수</b>다
    /// (받은 타격 수가 아니다). i번 플레이어가 입은 타격 수는 <c>hits[1 - i]</c>다.</para>
    /// <para>연출 시간 동안 시간을 멈추고 입력을 막는 것은 BattleSession이 한다(Tick을 보내지 않는다 — ffi-contract §4.4).
    /// 스테이지는 그 시간 안에 끝나는 연출만 하면 된다.</para>
    /// </remarks>
    public interface IBattleStage
    {
        /// <summary>대결 시작. 초기 자세, 게이지 0.</summary>
        /// <param name="first">첫 라운드의 선공</param>
        /// <param name="hitsToWin">승리에 필요한 공격 성공 횟수(엔진 이벤트 값). 3이 아닐 수 있다.</param>
        void OnMatchStarted(PlayerSlot first, int hitsToWin);

        /// <summary>공격 성공. <paramref name="hits"/>는 이 타격을 더한 뒤의 [0번, 1번] 공격 성공 횟수다.</summary>
        void OnAttackHit(PlayerSlot attacker, IReadOnlyList<int> hits);

        /// <summary>다음 라운드 대기 자세로. 누적 상태(얼룩 등)는 유지한다.</summary>
        void OnRoundReset();

        /// <summary>승리/패배 연출. 패자 연출은 넘어짐·풍선 터짐 수준까지만(CLAUDE.md §6).</summary>
        void OnMatchEnded(PlayerSlot winner);
    }

    /// <summary>아무것도 그리지 않는 스테이지. 연출 없이 흐름만 시험할 때 쓴다.</summary>
    public sealed class NullBattleStage : IBattleStage
    {
        public void OnMatchStarted(PlayerSlot first, int hitsToWin)
        {
        }

        public void OnAttackHit(PlayerSlot attacker, IReadOnlyList<int> hits)
        {
        }

        public void OnRoundReset()
        {
        }

        public void OnMatchEnded(PlayerSlot winner)
        {
        }
    }
}
