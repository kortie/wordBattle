// 동물 테마(제안 ADR-0039·0040). 테마가 바꾸는 것은 바탕색·무늬·장식 색 둘·귀·얼굴뿐이다.
// 기능 색(버튼·선수·경고·글자)과 크기는 테마에 넣지 않는다 — 구조로 막는다(UiColors, UiSizes가 맡는다).
// 무늬·귀·얼굴을 그리는 일은 ProceduralSprites(도형), MascotView(얼굴), ButtonEarLayout(귀 배치)가 맡는다.
// 테마는 엔진에 보내지 않는다(MatchConfig·명령과 무관 — ADR-0040 §2).
using System.Collections.Generic;
using UnityEngine;

namespace WordChainBattle.Visual
{
    /// <summary>테마 번호. 저장 값이므로 뜻을 바꾸지 않는다(0 강아지, 1 토끼, 2 코끼리). 더하면 뒤에 붙인다.</summary>
    public enum UiThemeId
    {
        Puppy = 0,
        Rabbit = 1,
        Elephant = 2,
    }

    /// <summary>배경 무늬의 모양.</summary>
    public enum UiPatternKind
    {
        PawPrint,
        Carrot,
        Droplet,
    }

    /// <summary>귀 모양.</summary>
    public enum UiEarKind
    {
        /// <summary>처진 귀(강아지).</summary>
        Floppy,

        /// <summary>위로 선 긴 귀(토끼).</summary>
        Long,

        /// <summary>양옆의 큰 귀(코끼리).</summary>
        Big,
    }

    /// <summary>테마 하나의 값. 기능 색·선수 색·크기 항목은 없다(시험 T2가 확인).</summary>
    public sealed class UiTheme
    {
        public UiTheme(UiThemeId id, Color background, UiPatternKind pattern, Color decorFur, Color decorInner, UiEarKind ears)
        {
            Id = id;
            Background = background;
            Pattern = pattern;
            DecorFur = decorFur;
            DecorInner = decorInner;
            Ears = ears;
        }

        public UiThemeId Id { get; }

        /// <summary>화면 바탕색.</summary>
        public Color Background { get; }

        public UiPatternKind Pattern { get; }

        /// <summary>장식 색(털). 파스텔 — 위에 글자를 놓지 않는다.</summary>
        public Color DecorFur { get; }

        /// <summary>장식 색(귀 안쪽·볼). 파스텔 — 위에 글자를 놓지 않는다.</summary>
        public Color DecorInner { get; }

        public UiEarKind Ears { get; }
    }

    /// <summary>테마 목록과 현재 테마(앱 전체에 하나 — ADR-0040).</summary>
    public static class UiThemes
    {
        /// <summary>무늬 색: 흰색 반투명. 바탕보다 밝아서 무늬 위의 글자 대비가 바탕 위보다 낮아지지 않는다(ADR-0039 §3의 2).</summary>
        public static readonly Color PatternTint = new Color(1f, 1f, 1f, 0.55f);

        public static readonly UiTheme Puppy = new UiTheme(UiThemeId.Puppy, UiColors.Hex(0xFFF4DC), UiPatternKind.PawPrint,
            UiColors.Hex(0xE8CFAE), UiColors.Hex(0xD9B38C), UiEarKind.Floppy);

        /// <summary>토끼: 바탕은 연한 민트(분홍 바탕을 쓰지 않는다 — 분홍은 귀 안쪽·볼에만, kid-safety 2026-12-07).</summary>
        public static readonly UiTheme Rabbit = new UiTheme(UiThemeId.Rabbit, UiColors.Hex(0xEAFBF1), UiPatternKind.Carrot,
            UiColors.Hex(0xFFFFFF), UiColors.Hex(0xFFC4D2), UiEarKind.Long);

        public static readonly UiTheme Elephant = new UiTheme(UiThemeId.Elephant, UiColors.Hex(0xF3F4FC), UiPatternKind.Droplet,
            UiColors.Hex(0xC9CEDF), UiColors.Hex(0xF6C9D3), UiEarKind.Big);

        /// <summary>번호 순서(목록 번호 = <see cref="UiThemeId"/> 값).</summary>
        public static readonly IReadOnlyList<UiTheme> All = new[] { Puppy, Rabbit, Elephant };

        /// <summary>기본 테마: 강아지(ADR-0039 §2).</summary>
        public static UiTheme Default => Puppy;

        private static UiTheme _current;

        /// <summary>현재 테마. 앱 뿌리가 저장값을 읽어 정한다. 정하지 않았으면 기본값.</summary>
        public static UiTheme Current
        {
            get => _current ?? Default;
            set => _current = value ?? Default;
        }

        /// <summary>목록 번호 → 테마. 범위 밖(음수 포함)이면 기본값(예외 없음 — ADR-0040 §3).</summary>
        public static UiTheme FromIndex(int index)
        {
            return index >= 0 && index < All.Count ? All[index] : Default;
        }
    }

    /// <summary>정수 하나를 키로 저장하는 곳(시험에서 PlayerPrefs 대신 메모리를 쓴다).</summary>
    public interface IIntPrefs
    {
        bool TryGet(string key, out int value);

        void Set(string key, int value);
    }

    /// <summary>기기 안의 PlayerPrefs. 어디로도 보내지 않는다.</summary>
    public sealed class PlayerPrefsIntPrefs : IIntPrefs
    {
        public bool TryGet(string key, out int value)
        {
            if (PlayerPrefs.HasKey(key))
            {
                value = PlayerPrefs.GetInt(key);
                return true;
            }

            value = 0;
            return false;
        }

        public void Set(string key, int value)
        {
            PlayerPrefs.SetInt(key, value);
            PlayerPrefs.Save();
        }
    }

    /// <summary>테마 저장 도우미: 목록 번호 하나(ADR-0040 §3). 고른 즉시 저장한다.</summary>
    public static class UiThemePrefs
    {
        public const string Key = "wordchain.ui.themeIndex";

        /// <summary>저장된 테마. 없거나 범위 밖이면 기본값.</summary>
        public static UiTheme Load(IIntPrefs prefs)
        {
            return prefs != null && prefs.TryGet(Key, out var index) ? UiThemes.FromIndex(index) : UiThemes.Default;
        }

        public static void Save(IIntPrefs prefs, UiTheme theme)
        {
            prefs?.Set(Key, (int)(theme ?? UiThemes.Default).Id);
        }
    }
}
