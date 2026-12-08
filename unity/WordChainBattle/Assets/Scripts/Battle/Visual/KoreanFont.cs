// 한글 글꼴 두 가지(ADR-0032 §3, 제안 ADR-0038).
//
// - 본문 글꼴(Body): Noto Sans KR, TMP Dynamic 에셋(Assets/Resources/Fonts/NotoSansKR SDF.asset). 단어·입력·안내·닉네임·숫자·버튼.
//   완성형 11,172자가 다 보여야 한다(architecture.md §9.2).
// - 꾸밈 글꼴(Display): 원주체 Regular, TMP **Static** 에셋(Assets/Resources/Fonts/Wonju SDF.asset — WordChainBatchBuild.Prepare가 만든다).
//   외곽선 있는 글자 가운데 꾸밈 문구(GameText.DisplayStrings)의 글자만 담고 Noto를 대체 글꼴로 건다.
//   Dynamic으로 만들지 않는다: 이 글꼴은 외곽선 없는 글자도 "있다"고 답해서 대체 글꼴로 넘어가지 않고 빈칸이 된다.
//   kid-safety 검토(2026-12-07)로 지금은 32dp 이상의 제목·결과 문구에만 쓴다(버튼은 Noto Bold).
//   에셋이 없으면(글꼴 파일을 받지 않은 PC, 라이선스 확인 실패) 꾸밈 자리는 Noto Bold로 그린다.
// 글꼴 파일은 저장소에 넣지 않는다(unity/WordChainBattle/README.md, .gitignore).
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace WordChainBattle.Visual
{
    /// <summary>글자 칸의 글꼴 역할.</summary>
    public enum FontRole
    {
        /// <summary>Noto Sans KR — 실행 중에 만든 글, 단어·입력·안내·닉네임·숫자, 버튼.</summary>
        Body,

        /// <summary>꾸밈 글꼴(원주체) — 코드에 적힌 고정 문구(GameText.DisplayStrings)만, 32dp 이상.</summary>
        Display,
    }

    /// <summary>모든 TMP 글자가 쓰는 한글 글꼴.</summary>
    public static class KoreanFont
    {
        /// <summary>본문 글꼴 Resources 경로(확장자 없음).</summary>
        public const string ResourcePath = "Fonts/NotoSansKR SDF";

        /// <summary>꾸밈 글꼴 Resources 경로(확장자 없음).</summary>
        public const string DisplayResourcePath = "Fonts/Wonju SDF";

        /// <summary>꾸밈 글꼴을 쓰는 가장 작은 글자 크기(dp). 이보다 작으면 본문 글꼴(굵게)로 그린다(kid-safety 2026-12-07).</summary>
        public const float DisplayMinSize = 32f;

        private static TMP_FontAsset _font;
        private static TMP_FontAsset _display;
        private static bool _displayLoaded;
        private static bool _warned;

        /// <summary>
        /// 시험용: 참이면 꾸밈 글꼴 에셋이 없는 것처럼 동작한다(F6). 시험이 끝나면 거짓으로 되돌린다.
        /// </summary>
        public static bool SimulateMissingDisplayFont { get; set; }

        /// <summary>본문 글꼴(Noto). 준비되지 않았으면 TMP 기본 글꼴(한글 없음).</summary>
        public static TMP_FontAsset Get()
        {
            ApplyHangulLineBreaking();
            if (_font != null)
            {
                return _font;
            }

            _font = Resources.Load<TMP_FontAsset>(ResourcePath);
            if (_font == null)
            {
                if (!_warned)
                {
                    _warned = true;
                    Debug.LogWarning(
                        "[WordChain] Korean font asset is missing: Assets/Resources/" + ResourcePath +
                        ".asset — see unity/WordChainBattle/README.md (Hangul will render as boxes).");
                }

                return TMP_Settings.defaultFontAsset;
            }

            return _font;
        }

        /// <summary>꾸밈 글꼴 에셋이 있는가.</summary>
        public static bool HasDisplayFont => LoadDisplay() != null;

        /// <summary>꾸밈 글꼴. 에셋이 없으면 본문 글꼴(이때 글자는 굵게 그린다 — <see cref="StyleFor"/>).</summary>
        public static TMP_FontAsset Display => LoadDisplay() ?? Get();

        /// <summary>역할의 글꼴.</summary>
        public static TMP_FontAsset For(FontRole role)
        {
            return role == FontRole.Display ? Display : Get();
        }

        /// <summary>
        /// 역할의 글자 모양. 꾸밈 글꼴은 굵기가 하나라 가짜 굵게를 쓰지 않는다(ADR-0038 §1의 3).
        /// 꾸밈 글꼴이 없을 때의 꾸밈 자리는 Noto Bold.
        /// </summary>
        public static FontStyles StyleFor(FontRole role, bool bold)
        {
            if (role == FontRole.Display)
            {
                return HasDisplayFont ? FontStyles.Normal : FontStyles.Bold;
            }

            return bold ? FontStyles.Bold : FontStyles.Normal;
        }

        private static TMP_FontAsset LoadDisplay()
        {
            if (SimulateMissingDisplayFont)
            {
                return null;
            }

            if (!_displayLoaded)
            {
                _displayLoaded = true;
                _display = Resources.Load<TMP_FontAsset>(DisplayResourcePath);
                if (_display != null)
                {
                    EnsureBodyFallback(_display);
                }
            }

            return _display;
        }

        /// <summary>대체 글꼴 표 첫 칸이 본문 글꼴이 아니면 메모리에서만 맞춘다(에셋은 Prepare가 맞게 만든다 — 시험 F2).</summary>
        private static void EnsureBodyFallback(TMP_FontAsset display)
        {
            var body = Get();
            if (body == null || body == display)
            {
                return;
            }

            if (display.fallbackFontAssetTable == null)
            {
                display.fallbackFontAssetTable = new List<TMP_FontAsset>();
            }

            if (display.fallbackFontAssetTable.Count == 0 || display.fallbackFontAssetTable[0] != body)
            {
                display.fallbackFontAssetTable.Remove(body);
                display.fallbackFontAssetTable.Insert(0, body);
            }
        }

        private static bool _lineBreakingApplied;

        /// <summary>
        /// 한글을 띄어쓰기 단위로 줄 바꾼다(TMP 기본은 한글 음절마다 줄을 바꿀 수 있어 "꺼\n짐"처럼 단어 중간에서 끊긴다).
        /// TMP Settings 에셋 값이지만 장면을 새로 만들지 않은 빌드에서도 맞게 실행 중에 한 번 켠다(에디터는 WordChainMenu.ApplyProjectSettings가 저장).
        /// 띄어쓰기 없이 칸보다 긴 한 단어는 TMP가 그래도 음절에서 끊는다.
        /// </summary>
        public static void ApplyHangulLineBreaking()
        {
            if (_lineBreakingApplied)
            {
                return;
            }

            _lineBreakingApplied = true;
            if (TMP_Settings.instance != null)
            {
                TMP_Settings.useModernHangulLineBreakingRules = true;
            }
        }
    }
}
