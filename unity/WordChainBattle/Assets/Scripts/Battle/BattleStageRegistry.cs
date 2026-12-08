// BattleMode → 스테이지 연출 대응 (battle-mode 스킬 §3 — 한 곳).
//
// 지금은 프리팹 대신 코드로 스테이지를 만든다(아트 에셋이 아직 없다). 아트가 생기면 여기서
// Resources/Prefabs의 프리팹을 Instantiate하도록 바꾸면 되고, 다른 곳은 바뀌지 않는다.
using System;
using System.Collections.Generic;
using UnityEngine;
using WordChainBattle.Battle.Stages;
using WordChainBattle.Bridge;

namespace WordChainBattle.Battle
{
    /// <summary>대결 종목과 연출의 대응표.</summary>
    public static class BattleStageRegistry
    {
        private static readonly BattleMode[] Modes =
        {
            BattleMode.Tank,
            BattleMode.ArmWrestling,
            BattleMode.TugOfWar,
            BattleMode.RobotBoxing,
        };

        /// <summary>설정 화면에 보이는 순서(R1).</summary>
        public static IReadOnlyList<BattleMode> AllModes => Modes;

        /// <summary>연출이 준비된 종목인가. MVP는 탱크 대결만(CLAUDE.md §9).</summary>
        public static bool IsAvailable(BattleMode mode)
        {
            return mode == BattleMode.Tank;
        }

        /// <summary>
        /// <paramref name="parent"/> 안을 가득 채우는 스테이지를 만든다.
        /// </summary>
        /// <exception cref="NotSupportedException">아직 연출이 없는 종목.</exception>
        public static IBattleStage Create(BattleMode mode, RectTransform parent)
        {
            if (parent == null)
            {
                throw new ArgumentNullException(nameof(parent));
            }

            switch (mode)
            {
                case BattleMode.Tank:
                    return TankStage.Create(parent);
                default:
                    throw new NotSupportedException("battle stage is not ready: " + mode);
            }
        }
    }
}
