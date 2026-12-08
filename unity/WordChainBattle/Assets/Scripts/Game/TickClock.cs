// tick에 보낼 경과 시간 계산 (docs/ffi-contract.md §4.4 "Unity가 지킬 것").
//
// 1. 프레임 사이의 실제 경과 시간(Time.unscaledDeltaTime)을 받는다. 밀리초 미만의 나머지는 다음으로 넘긴다.
// 3. 한 프레임이 250ms를 넘으면 250ms만 센다(기기가 잠깐 멈춘 시간을 아이의 턴에서 깎지 않는다). 엔진은 이 상한을 모른다.
// 4. 앱이 돌아온 뒤 첫 프레임의 경과 시간은 버린다.
// 시간 초과 판정은 하지 않는다(엔진이 attack_hit으로 알려 준다).
using System;

namespace WordChainBattle.Game
{
    /// <summary>프레임 시간 → tick의 elapsed_ms.</summary>
    public sealed class TickClock
    {
        /// <summary>한 프레임에서 셀 수 있는 최대 시간(ms, 계약 §13의 6 추천안).</summary>
        public const double MaxFrameMs = 250.0;

        private double _carryMs;
        private bool _dropNextFrame;

        /// <summary>
        /// 이번 프레임에 보낼 밀리초. 0이면 보내지 않아도 된다.
        /// </summary>
        /// <param name="unscaledDeltaSeconds">Time.unscaledDeltaTime</param>
        public uint Consume(float unscaledDeltaSeconds)
        {
            if (_dropNextFrame)
            {
                _dropNextFrame = false;
                return 0;
            }

            if (float.IsNaN(unscaledDeltaSeconds) || unscaledDeltaSeconds <= 0f)
            {
                return 0;
            }

            var ms = Math.Min(unscaledDeltaSeconds * 1000.0, MaxFrameMs);
            _carryMs += ms;
            var whole = Math.Floor(_carryMs);
            _carryMs -= whole;
            return (uint)whole;
        }

        /// <summary>다음 프레임의 경과 시간을 버린다(OnApplicationPause(false) 뒤).</summary>
        public void DropNextFrame()
        {
            _dropNextFrame = true;
        }

        /// <summary>쌓인 나머지를 버린다.</summary>
        public void Reset()
        {
            _carryMs = 0;
            _dropNextFrame = false;
        }
    }
}
