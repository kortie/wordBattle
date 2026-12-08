// 색 토큰과 동물 테마(작업 단위 2a — ADR-0032 §1 대비 검사, 제안 ADR-0039 T1·T2, 제안 ADR-0040 P1·P2).
// 대비는 WCAG 2의 상대 휘도(sRGB 값)로 계산한다. 흰 글자 × 색 버튼도 4.5:1 — 큰 글자 3:1 예외를 쓰지 않는다(kid-safety 2026-12-07).
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using WordChainBattle.Visual;

namespace WordChainBattle.Game.Tests
{
    [TestFixture]
    public sealed class UiThemeTests
    {
        private const double MinContrast = 4.5;

        [TearDown]
        public void ResetTheme()
        {
            UiThemes.Current = null;
        }

        // ───────────── 대비 ─────────────

        private static double Channel(float c)
        {
            return c <= 0.04045 ? c / 12.92 : System.Math.Pow((c + 0.055) / 1.055, 2.4);
        }

        internal static double Luminance(Color c)
        {
            return 0.2126 * Channel(c.r) + 0.7152 * Channel(c.g) + 0.0722 * Channel(c.b);
        }

        internal static double Contrast(Color a, Color b)
        {
            var la = Luminance(a);
            var lb = Luminance(b);
            return (System.Math.Max(la, lb) + 0.05) / (System.Math.Min(la, lb) + 0.05);
        }

        /// <summary>반투명 색을 바탕 위에 얹은 색.</summary>
        private static Color Over(Color top, Color bottom)
        {
            var a = top.a;
            return new Color(top.r * a + bottom.r * (1 - a), top.g * a + bottom.g * (1 - a), top.b * a + bottom.b * (1 - a), 1f);
        }

        /// <summary>화면 바탕 위에 직접 놓이는 글자색(ADR-0039 §3의 1).</summary>
        private static IEnumerable<(string, Color)> TextOnPage()
        {
            yield return ("Text", UiColors.Text);
            yield return ("Primary", UiColors.Primary);
            yield return ("Secondary", UiColors.Secondary);
            yield return ("Good", UiColors.Good);
            yield return ("Warning", UiColors.Warning);
            yield return ("Player0", UiColors.Player[0]);
            yield return ("Player1", UiColors.Player[1]);
        }

        /// <summary>(글자색, 바탕색) 짝 — 테마와 무관한 것.</summary>
        private static IEnumerable<TestCaseData> FixedPairs()
        {
            foreach (var (name, color) in TextOnPage())
            {
                yield return new TestCaseData(color, UiColors.Panel).SetName("Contrast_" + name + "_on_Panel");
                yield return new TestCaseData(color, UiColors.DialogPanel).SetName("Contrast_" + name + "_on_DialogPanel");
                yield return new TestCaseData(color, UiColors.NoticeBackground).SetName("Contrast_" + name + "_on_Notice");
            }

            yield return new TestCaseData(UiColors.Text, UiColors.Chip).SetName("Contrast_Text_on_Chip");
            yield return new TestCaseData(UiColors.Primary, UiColors.Chip).SetName("Contrast_Primary_on_Chip");
            yield return new TestCaseData(UiColors.Text, UiColors.Sunny).SetName("Contrast_Text_on_Sunny");
            yield return new TestCaseData(UiColors.Text, UiColors.Disabled).SetName("Contrast_Text_on_Disabled");
            yield return new TestCaseData(UiColors.DisabledText, UiColors.Disabled).SetName("Contrast_DisabledText_on_Disabled");

            // 흰 글자 × 색 버튼·배지(4.5:1, 큰 글자 예외 없음).
            yield return new TestCaseData(UiColors.TextOnDark, UiColors.Primary).SetName("Contrast_White_on_Primary");
            yield return new TestCaseData(UiColors.TextOnDark, UiColors.Secondary).SetName("Contrast_White_on_Secondary");
            yield return new TestCaseData(UiColors.TextOnDark, UiColors.Accent).SetName("Contrast_White_on_Accent");
            yield return new TestCaseData(UiColors.TextOnDark, UiColors.Good).SetName("Contrast_White_on_Good");
            yield return new TestCaseData(UiColors.TextOnDark, UiColors.Warning).SetName("Contrast_White_on_Warning");
            yield return new TestCaseData(UiColors.TextOnDark, UiColors.Player[0]).SetName("Contrast_White_on_Player0");
            yield return new TestCaseData(UiColors.TextOnDark, UiColors.Player[1]).SetName("Contrast_White_on_Player1");
        }

        [TestCaseSource(nameof(FixedPairs))]
        public void FixedColorPairs_HaveContrastAtLeast4_5(Color text, Color background)
        {
            Assert.That(Contrast(text, background), Is.GreaterThanOrEqualTo(MinContrast));
        }

        [Test]
        public void T1_EveryTheme_TextOnBackground_HasContrastAtLeast4_5_AndPatternIsNotDarker()
        {
            foreach (var theme in UiThemes.All)
            {
                foreach (var (name, color) in TextOnPage())
                {
                    var ratio = Contrast(color, theme.Background);
                    Assert.That(ratio, Is.GreaterThanOrEqualTo(MinContrast), theme.Id + " / " + name + " = " + ratio.ToString("F2"));
                }

                var pattern = Over(UiThemes.PatternTint, theme.Background);
                Assert.That(Luminance(pattern), Is.GreaterThanOrEqualTo(Luminance(theme.Background)), theme.Id + " pattern darker than background");
            }
        }

        [Test]
        public void T1_BackgroundFollowsCurrentTheme_OtherColorsDoNot()
        {
            var primary = UiColors.Primary;
            foreach (var theme in UiThemes.All)
            {
                UiThemes.Current = theme;
                Assert.That(UiColors.Background, Is.EqualTo(theme.Background), theme.Id.ToString());
                Assert.That(UiColors.Primary, Is.EqualTo(primary));
            }
        }

        [Test]
        public void T1_DefaultTheme_IsPuppyCream()
        {
            UiThemes.Current = null;
            Assert.That(UiThemes.Current, Is.SameAs(UiThemes.Puppy));
            Assert.That(UiColors.Background, Is.EqualTo(UiColors.Hex(0xFFF4DC)));
        }

        [Test]
        public void T2_DecorColorsArePastel()
        {
            foreach (var theme in UiThemes.All)
            {
                foreach (var (name, color) in new[] { ("Fur", theme.DecorFur), ("Inner", theme.DecorInner) })
                {
                    Color.RGBToHSV(color, out _, out var s, out var v);
                    Assert.That(s, Is.LessThanOrEqualTo(0.45f + 1e-4f), theme.Id + " " + name + " saturation");
                    Assert.That(v, Is.GreaterThanOrEqualTo(0.75f - 1e-4f), theme.Id + " " + name + " value");
                }
            }
        }

        [Test]
        public void T2_ThemeHasNoFunctionalColorOrSizeMembers()
        {
            var members = typeof(UiTheme).GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Select(p => (p.Name, p.PropertyType))
                .Concat(typeof(UiTheme).GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
                    .Where(f => !f.Name.Contains("k__BackingField"))
                    .Select(f => (f.Name, f.FieldType)))
                .ToList();

            var colors = members.Where(m => m.Item2 == typeof(Color)).Select(m => m.Item1).OrderBy(n => n).ToArray();
            Assert.That(colors, Is.EqualTo(new[] { "Background", "DecorFur", "DecorInner" }), "테마가 바꿀 수 있는 색은 바탕·장식 둘뿐");
            Assert.That(members.Where(m => m.Item2 == typeof(float) || m.Item2 == typeof(int) || m.Item2 == typeof(Color[])), Is.Empty,
                "크기·선수 색 같은 항목이 테마에 없다");
        }

        // ───────────── 저장(ADR-0040 §3) ─────────────

        private sealed class MemoryPrefs : IIntPrefs
        {
            public readonly Dictionary<string, int> Values = new Dictionary<string, int>();

            public bool TryGet(string key, out int value)
            {
                return Values.TryGetValue(key, out value);
            }

            public void Set(string key, int value)
            {
                Values[key] = value;
            }
        }

        [Test]
        public void P1_NothingSaved_IsPuppy()
        {
            Assert.That(UiThemePrefs.Load(new MemoryPrefs()), Is.SameAs(UiThemes.Puppy));
            Assert.That(UiThemePrefs.Load(null), Is.SameAs(UiThemes.Puppy));
        }

        [Test]
        public void P1_SaveThenLoad_RoundTrips()
        {
            foreach (var theme in UiThemes.All)
            {
                var prefs = new MemoryPrefs();
                UiThemePrefs.Save(prefs, theme);
                Assert.That(prefs.Values[UiThemePrefs.Key], Is.EqualTo((int)theme.Id));
                Assert.That(UiThemePrefs.Load(prefs), Is.SameAs(theme));
            }
        }

        [TestCase(-1)]
        [TestCase(-100)]
        [TestCase(3)]
        [TestCase(int.MaxValue)]
        [TestCase(int.MinValue)]
        public void P1_OutOfRangeIndex_IsPuppyWithoutException(int index)
        {
            var prefs = new MemoryPrefs();
            prefs.Values[UiThemePrefs.Key] = index;
            Assert.That(UiThemePrefs.Load(prefs), Is.SameAs(UiThemes.Puppy));
            Assert.That(UiThemes.FromIndex(index), Is.SameAs(UiThemes.Puppy));
        }

        [Test]
        public void P1_KeyIsFixed()
        {
            Assert.That(UiThemePrefs.Key, Is.EqualTo("wordchain.ui.themeIndex"));
        }

        [Test]
        public void P2_IndexToThemeMappingIsFixed()
        {
            Assert.That(UiThemes.All.Count, Is.EqualTo(3));
            Assert.That(UiThemes.All[0], Is.SameAs(UiThemes.Puppy));
            Assert.That(UiThemes.All[1], Is.SameAs(UiThemes.Rabbit));
            Assert.That(UiThemes.All[2], Is.SameAs(UiThemes.Elephant));
            Assert.That((int)UiThemeId.Puppy, Is.EqualTo(0));
            Assert.That((int)UiThemeId.Rabbit, Is.EqualTo(1));
            Assert.That((int)UiThemeId.Elephant, Is.EqualTo(2));
            for (var i = 0; i < UiThemes.All.Count; i++)
            {
                Assert.That((int)UiThemes.All[i].Id, Is.EqualTo(i));
                Assert.That(UiThemes.FromIndex(i), Is.SameAs(UiThemes.All[i]));
            }

            Assert.That(UiThemes.Default, Is.SameAs(UiThemes.Puppy));
        }
    }
}
