// 화면 키보드 높이 거르기(순수 — UnityEngine을 쓰지 않는다, EditMode에서 그대로 시험한다).
//
// 실기기(갤럭시 폴드 바깥 화면) 문제 A: 키보드가 열린 채 화면을 돌리면 Unity의 TouchScreenKeyboard.visible이 거짓(또는 area가 옛 방향 값)이
// 되어 새 방향에서 "키보드 없음" 배치가 그려지고 입력 줄이 키보드에 가렸다. 입력창을 다시 누르면 정상으로 돌아왔다.
// 그래서 화면 크기가 바뀐 직후 잠깐(SettleSeconds) 동안은:
//   - 돌리기 전에 키보드가 열려 있었다면, 키보드가 안 보인다고 나와도 "열림"으로 보고(새 방향의 비율 값) 화면에 입력창을 다시 활성화하라고
//     알린다(RefocusRequested — 화면이 입력창 Focus()를 부르면 TMP가 키보드를 다시 열고 높이를 새로 알려 준다).
//   - 돌리기 전과 똑같은 픽셀 값이 오면 옛 방향 값으로 보고 새 방향의 비율 값을 쓴다.
// 그 뒤에는 잰 값을 그대로 쓴다(키보드를 닫으면 HideDelaySeconds 뒤 0).
using System;

namespace WordChainBattle.Visual
{
    /// <summary>키보드 높이(픽셀) 거르기. 매 프레임 <see cref="Update"/>를 부른다.</summary>
    public sealed class KeyboardHeightFilter
    {
        /// <summary>area가 0을 줄 때의 화면 높이 비율. 가로 0.5(실기기 확인), 세로 0.5(실기기: 1972px 중 약 1004px).</summary>
        public const float LandscapeFallbackRatio = 0.5f;

        public const float PortraitFallbackRatio = 0.5f;

        /// <summary>'완료'로 낸 뒤 키보드가 잠깐 닫혔다 다시 열려도 배치가 깜빡이지 않게 기다리는 시간.</summary>
        public const float HideDelaySeconds = 0.35f;

        /// <summary>화면 크기가 바뀐 뒤 키보드 상태를 다시 맞추는 시간.</summary>
        public const float SettleSeconds = 1.2f;

        /// <summary>회전 뒤 입력창을 다시 활성화하라고 알리는 간격(한 번에 안 열리는 기기를 위해 몇 번 더).</summary>
        public const float RefocusInterval = 0.3f;

        private float _pixels;
        private float _hiddenFor = float.MaxValue;
        private int _width;
        private int _height;
        private bool _hasSize;
        private float _settleLeft;
        private bool _restoring;
        private float _pixelsBeforeResize;
        private float _sinceRefocus;

        /// <summary>지금 키보드 높이(픽셀). 0이면 없음.</summary>
        public float Pixels => _pixels;

        /// <summary>회전 뒤 키보드를 되살리는 중이다(입력창을 다시 활성화해야 한다).</summary>
        public bool Restoring => _restoring;

        /// <summary>이번 프레임에 화면이 입력창을 다시 활성화해야 하는가(<see cref="Update"/>가 정한다).</summary>
        public bool RefocusRequested { get; private set; }

        /// <param name="measuredPixels">이번 프레임에 잰 키보드 높이(보이지 않으면 0, area가 0이면 0).</param>
        /// <param name="keyboardVisible">TouchScreenKeyboard.visible.</param>
        /// <param name="screenWidth">화면 폭(픽셀).</param>
        /// <param name="screenHeight">화면 높이(픽셀).</param>
        /// <param name="deltaSeconds">지난 프레임에서 흐른 시간.</param>
        public float Update(float measuredPixels, bool keyboardVisible, int screenWidth, int screenHeight, float deltaSeconds)
        {
            RefocusRequested = false;
            var resized = _hasSize && (screenWidth != _width || screenHeight != _height);
            if (resized)
            {
                _settleLeft = SettleSeconds;
                _pixelsBeforeResize = _pixels;
                _restoring = _pixels > 1f;
                _sinceRefocus = RefocusInterval; // 바로 한 번
            }

            _hasSize = true;
            _width = screenWidth;
            _height = screenHeight;

            var fallback = Math.Max(1, screenHeight) * (screenWidth >= screenHeight ? LandscapeFallbackRatio : PortraitFallbackRatio);
            var measured = keyboardVisible ? (measuredPixels >= 1f ? measuredPixels : fallback) : 0f;
            var settling = _settleLeft > 0f;
            if (settling)
            {
                _settleLeft -= Math.Max(0f, deltaSeconds);
                if (measured > 1f && Math.Abs(measured - _pixelsBeforeResize) < 2f && _pixelsBeforeResize > 1f)
                {
                    measured = fallback; // 옛 방향의 값이 남아 있다
                }
            }

            if (measured > 1f)
            {
                _hiddenFor = 0f;
                _pixels = measured;
                if (_restoring && !resized)
                {
                    _restoring = false; // 키보드가 새 방향에서 다시 보인다
                }
            }
            else if (_restoring && settling)
            {
                // 돌리기 전에 열려 있었다: 새 방향의 비율 값으로 "열림"을 유지하고 입력창을 다시 활성화하게 한다.
                _pixels = fallback;
                _hiddenFor = 0f;
                _sinceRefocus += Math.Max(0f, deltaSeconds);
                if (_sinceRefocus >= RefocusInterval)
                {
                    _sinceRefocus = 0f;
                    RefocusRequested = true;
                }
            }
            else
            {
                _restoring = false;
                _hiddenFor += Math.Max(0f, deltaSeconds);
                if (_hiddenFor >= HideDelaySeconds)
                {
                    _pixels = 0f;
                }
            }

            return _pixels;
        }

        /// <summary>키보드를 일부러 닫았다(확인 창, "키보드 닫기") — 되살리지 않는다.</summary>
        public void CancelRestore()
        {
            _restoring = false;
            _settleLeft = 0f;
        }
    }
}
