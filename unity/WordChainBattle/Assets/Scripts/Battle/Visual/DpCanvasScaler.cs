// "UI 1단위 = 1dp"가 되게 캔버스 배율을 맞춘다 (docs/architecture.md §9: 화면 밀도가 달라도 물리적 크기 유지).
//
// - 기기: 배율 = Screen.dpi / 160. 그래서 48dp 글자는 어느 기기에서나 같은 실제 크기다.
// - 화면이 설계 최소 크기보다 작으면 넘치지 않게 그만큼 줄인다. 설계 최소는 방향마다 다르다(ADR-0028 §2):
//   세로 360×640dp, 가로 640×360dp(세로 최소를 돌린 크기). 배치는 이 크기까지 화면 크기에서 계산한다(Layout/*.cs).
//   예전 기준(가로 960×600dp)에서는 폴드 바깥 화면(약 751×475dp)이 0.78배로 줄어 작은 칸의 글자가 사라졌다(2026-12-04 실기기).
// - 에디터: 모니터 dpi(약 96)로 계산하면 Game 뷰가 실제 기기와 달라 보이므로, 에디터에서는 "설계 최소 크기에 맞춤"만 쓴다
//   (Game 뷰는 그 방향의 가장 작은 배치로 보인다).
// - CanvasScaler와 함께 쓰지 않는다(둘 다 scaleFactor를 바꾼다).
using System;
using UnityEngine;

namespace WordChainBattle.Visual
{
    /// <summary>캔버스 배율을 dp 기준으로 맞춘다.</summary>
    [RequireComponent(typeof(Canvas))]
    [DisallowMultipleComponent]
    public sealed class DpCanvasScaler : MonoBehaviour
    {
        /// <summary>Android의 기준 밀도(1dp = 1/160인치).</summary>
        public const float DpPerInch = 160f;

        /// <summary>세로 설계 최소 화면(dp, ADR-0028).</summary>
        public const float PortraitMinWidthDp = 360f;

        public const float PortraitMinHeightDp = 640f;

        /// <summary>가로 설계 최소 화면(dp) = 세로 최소를 돌린 크기.</summary>
        public const float LandscapeMinWidthDp = 640f;

        public const float LandscapeMinHeightDp = 360f;

        private Canvas _canvas;

        /// <summary>배율 계산. 방향은 "폭 ≥ 높이면 가로". dpi를 모르면(0) "설계 최소 크기에 맞춤"을 쓴다.</summary>
        public static float ComputeScale(float dpi, int screenWidth, int screenHeight, bool fitOnly)
        {
            var landscape = screenWidth >= screenHeight;
            var minW = landscape ? LandscapeMinWidthDp : PortraitMinWidthDp;
            var minH = landscape ? LandscapeMinHeightDp : PortraitMinHeightDp;
            var fit = Math.Min(screenWidth / minW, screenHeight / minH);
            if (fitOnly || dpi <= 1f)
            {
                return Math.Max(0.05f, fit);
            }

            var physical = dpi / DpPerInch;
            return Math.Max(0.05f, Math.Min(physical, fit));
        }

        /// <summary>지금 화면의 배율(<see cref="ComputeScale"/>와 같은 값 — 배치 계산이 캔버스 크기를 미리 안다).</summary>
        public static float CurrentScale()
        {
#if UNITY_EDITOR
            const bool fitOnly = true;
#else
            const bool fitOnly = false;
#endif
            return ComputeScale(Screen.dpi, Screen.width, Screen.height, fitOnly);
        }

        private void Awake()
        {
            _canvas = GetComponent<Canvas>();
            Apply();
        }

        private void Update()
        {
            Apply();
        }

        private void Apply()
        {
            var scale = CurrentScale();
            if (!Mathf.Approximately(_canvas.scaleFactor, scale))
            {
                _canvas.scaleFactor = scale;
            }
        }
    }
}
