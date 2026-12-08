// 꾸밈 글꼴(원주체) — 작업 단위 2c, 제안 ADR-0038의 시험 F1~F6.
// 글꼴 파일·에셋은 저장소에 없다(.gitignore). 없으면 F2·F3·F5의 원주체 부분은 건너뛰고(F6이 대신 확인), 나머지는 그대로 돈다.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using WordChainBattle.Bridge;
using WordChainBattle.UI.Screens;
using WordChainBattle.Visual;

namespace WordChainBattle.Game.Tests
{
    [TestFixture]
    public sealed class DisplayFontTests
    {
        private static HashSet<int> Outlined()
        {
            Assert.That(File.Exists(DisplayFontCharset.OutlinedListPath), "외곽선 있는 글자 목록이 있어야 한다: " + DisplayFontCharset.OutlinedListPath);
            return DisplayFontCharset.ParseOutlinedList(File.ReadAllText(DisplayFontCharset.OutlinedListPath));
        }

        private static TMP_FontAsset WonjuAssetOrIgnore()
        {
            var asset = Resources.Load<TMP_FontAsset>(KoreanFont.DisplayResourcePath);
            if (asset == null)
            {
                Assert.Ignore("원주체 에셋이 없다(Prepare를 실행하지 않았거나 글꼴 파일이 없다) — F6이 대신 확인한다");
            }

            return asset;
        }

        [TearDown]
        public void TearDown()
        {
            KoreanFont.SimulateMissingDisplayFont = false;
        }

        // ───────────── F1: 문구의 글자 ─────────────

        [Test]
        public void F1_OutlinedList_HasExpectedShape()
        {
            var set = Outlined();
            var hangul = set.Count(cp => cp >= 0xAC00 && cp <= 0xD7A3);
            Assert.That(hangul, Is.EqualTo(2350), "외곽선 있는 한글 2,350자(KS X 1001 완성형)");
            for (var cp = 0x21; cp <= 0x7E; cp++)
            {
                Assert.That(set.Contains(cp), "ASCII " + (char)cp);
            }
        }

        [Test]
        public void F1_EveryDisplayStringChar_IsOutlined_AndHangulOrPrintableAscii()
        {
            var outlined = Outlined();
            Assert.That(GameText.DisplayStrings, Is.Not.Empty);
            foreach (var s in GameText.DisplayStrings)
            {
                Assert.That(string.IsNullOrWhiteSpace(s), Is.False, "빈 문구");
                foreach (var cp in DisplayFontCharset.CodePoints(s))
                {
                    var shown = char.ConvertFromUtf32(cp) + " (U+" + cp.ToString("X4") + ") in \"" + s + "\"";
                    Assert.That(DisplayFontCharset.IsAllowedDisplayChar(cp), Is.True,
                        "한글 음절·인쇄 가능한 ASCII 밖의 글자가 든 문구는 Noto로 둔다: " + shown);
                    if (cp != ' ')
                    {
                        Assert.That(outlined.Contains(cp), Is.True, "원주체에 외곽선이 없는 글자 — 문구를 바꾸거나 목록에서 뺀다: " + shown);
                    }
                }
            }
        }

        [TestCase("끝말잇기…", false)]
        [TestCase("이름·종목", false)]
        [TestCase("두음법칙 (력 → 역)", false)]
        [TestCase("A–B", false)]
        [TestCase("\U0001F4D6 사전", false)]
        [TestCase("준비, 시작!", true)]
        [TestCase("누가 대결할까요?", true)]
        public void F1_AllowedCharRule(string text, bool allowed)
        {
            Assert.That(DisplayFontCharset.CodePoints(text).All(DisplayFontCharset.IsAllowedDisplayChar), Is.EqualTo(allowed));
        }

        [Test]
        public void F1_DisplayStrings_HaveNoDuplicates_AndAreFixedTexts()
        {
            Assert.That(GameText.DisplayStrings.Distinct().Count(), Is.EqualTo(GameText.DisplayStrings.Count));
            // 닉네임은 꾸밈 글꼴에 쓰지 않는다(이어 붙인 글에 들어간다 — ADR-0038 §1의 2).
            foreach (var name in GameText.PlayerNameOptions)
            {
                Assert.That(GameText.DisplayStrings, Has.No.Member(name));
            }
        }

        [Test]
        public void F1_AtlasCharacters_IsIntersection()
        {
            var outlined = new HashSet<int> { '가', '나', '!' };
            Assert.That(DisplayFontCharset.AtlasCharacters(new[] { "가 다!", "나가" }, outlined), Is.EqualTo("!가나"));
        }

        // ───────────── 크레딧 ─────────────

        [Test]
        public void FontCredits_Wonju_HasNoWebAddress_AndConfirmedFactsOnly()
        {
            Assert.That(GameText.FontCredits, Is.SupersetOf(GameText.WonjuFontCredits), "원주체 줄이 크레딧에 실린다");
            foreach (var line in GameText.WonjuFontCredits)
            {
                Assert.That(line.IndexOf("http", StringComparison.OrdinalIgnoreCase), Is.EqualTo(-1), line);
                Assert.That(line.IndexOf("www", StringComparison.OrdinalIgnoreCase), Is.EqualTo(-1), line);
                Assert.That(line.IndexOf("OFL", StringComparison.OrdinalIgnoreCase), Is.EqualTo(-1), "라이선스 이름은 문서 확보 전에 적지 않는다: " + line);
                Assert.That(line.IndexOf("License", StringComparison.OrdinalIgnoreCase), Is.EqualTo(-1), "라이선스 이름은 문서 확보 전에 적지 않는다: " + line);
            }

            Assert.That(string.Join("\n", GameText.FontCredits).IndexOf("tlabfont", StringComparison.OrdinalIgnoreCase), Is.EqualTo(-1), "제작사 주소 없음");
            Assert.That(GameText.WonjuFontCredits, Has.Some.Contains("원주체"));
            Assert.That(GameText.WonjuFontCredits, Has.Some.Contains("Copyright © 2026 Wonju City Government"));
            Assert.That(GameText.WonjuFontCredits, Has.Some.Contains("Tlab Inc."));
            Assert.That(GameText.WonjuFontCredits, Has.Some.Contains("(주)티랩"));
        }

        // ───────────── F2: 정적 에셋 ─────────────

        [Test]
        public void F2_WonjuAsset_IsStatic_HasExactlyNeededChars_AndNotoFallback()
        {
            var asset = WonjuAssetOrIgnore();
            Assert.That(asset.atlasPopulationMode, Is.EqualTo(AtlasPopulationMode.Static), "Dynamic 금지(빈 글리프가 빈칸으로 그려진다)");
            Assert.That(asset.sourceFontFile, Is.Null, "정적 에셋은 원본 TTF를 참조하지 않는다(APK에 들어가지 않게)");

            var outlined = Outlined();
            var want = DisplayFontCharset.AtlasCharacters(GameText.DisplayStrings, outlined);
            var have = new HashSet<int>(asset.characterTable.Select(c => (int)c.unicode));
            foreach (var cp in DisplayFontCharset.CodePoints(want))
            {
                Assert.That(have.Contains(cp), "에셋에 없는 글자: " + char.ConvertFromUtf32(cp) + " — Prepare를 다시 실행한다");
            }

            foreach (var cp in have)
            {
                Assert.That(outlined.Contains(cp), "외곽선 목록 밖의 글자가 에셋에 있다: U+" + cp.ToString("X4"));
            }

            Assert.That(asset.fallbackFontAssetTable, Is.Not.Null.And.Not.Empty);
            Assert.That(asset.fallbackFontAssetTable[0], Is.SameAs(KoreanFont.Get()), "대체 글꼴 첫 칸은 Noto");
            Assert.That(asset.atlasWidth, Is.LessThanOrEqualTo(2048));
            Assert.That(asset.atlasHeight, Is.LessThanOrEqualTo(2048));
        }

        // ───────────── F3: 목록과 글꼴 파일이 맞는가 ─────────────

        [Test]
        public void F3_OutlinedList_MatchesFontFile()
        {
            if (!File.Exists(DisplayFontCharset.SourceFontPath))
            {
                Assert.Ignore("원주체 파일이 없다: " + DisplayFontCharset.SourceFontPath);
            }

            var font = TrueTypeGlyphs.Load(File.ReadAllBytes(DisplayFontCharset.SourceFontPath));
            var outlined = Outlined();
            foreach (var cp in outlined)
            {
                Assert.That(font.HasOutline(cp), "목록에 있는데 글꼴에 외곽선이 없다: U+" + cp.ToString("X4"));
            }

            // 목록 밖의 한글 표본: cmap에는 있어도 외곽선이 없다(빈 글리프).
            var samples = Enumerable.Range(0xAC00, 11172).Where(cp => !outlined.Contains(cp)).Where((_, i) => i % 97 == 0).ToList();
            Assert.That(samples.Count, Is.GreaterThan(50));
            foreach (var cp in samples)
            {
                Assert.That(font.HasOutline(cp), Is.False, "목록 밖인데 외곽선이 있다: U+" + cp.ToString("X4"));
            }
        }

        // ───────────── F4: 화면의 글자 칸 ─────────────

        private static IEnumerable<TestCaseData> Screens()
        {
            yield return new TestCaseData("Title").SetName("F4_Title");
            yield return new TestCaseData("Setup").SetName("F4_Setup");
            yield return new TestCaseData("Battle").SetName("F4_Battle");
            yield return new TestCaseData("ResultWin").SetName("F4_Result_Win");
            yield return new TestCaseData("ResultForfeit").SetName("F4_Result_Forfeit");
        }

        private static GameObject BuildScreen(string which)
        {
            var go = new GameObject("F4_" + which);
            switch (which)
            {
                case "Title":
                    go.AddComponent<TitleScreen>().BuildForTests();
                    break;
                case "Setup":
                    go.AddComponent<SetupScreen>().BuildForTests();
                    break;
                case "Battle":
                    var h = Harness.Playing(startWord: "기차", nextChars: new[] { "차" });
                    var battle = go.AddComponent<BattleScreen>();
                    battle.BuildForTests();
                    battle.AttachForTests(h.Session);
                    battle.ShowForTests(new ScreenMetrics(475f, 751f));
                    break;
                case "ResultWin":
                    go.AddComponent<ResultScreen>().BuildForTests(new MatchOutcome(0, MatchEndReason.HitsReached, new[] { 0, 3 }, 3,
                        new[] { "고래", "딸기" }));
                    break;
                case "ResultForfeit":
                    go.AddComponent<ResultScreen>().BuildForTests(new MatchOutcome(1, MatchEndReason.Forfeit, new[] { 1, 0 }, 3,
                        new[] { "1번 선수", "2번 선수" }));
                    break;
            }

            return go;
        }

        private static void AssertLabels(GameObject go, bool expectDisplayFont)
        {
            var labels = go.GetComponentsInChildren<TextMeshProUGUI>(true);
            Assert.That(labels, Is.Not.Empty);
            foreach (var label in labels)
            {
                var path = label.transform.parent != null ? label.transform.parent.name + "/" + label.name : label.name;
                if (Ui.RoleOf(label) == FontRole.Display)
                {
                    // 쪽 제목처럼 Start에서 글을 넣는 칸은 시험에서 비어 있다.
                    Assert.That(label.text.Length == 0 || GameText.DisplayStrings.Contains(label.text), Is.True,
                        path + ": 꾸밈 글꼴 칸의 글은 GameText.DisplayStrings에 있어야 한다 — \"" + label.text + "\"");
                    Assert.That(label.fontSize, Is.GreaterThanOrEqualTo(KoreanFont.DisplayMinSize), path + ": 꾸밈 글꼴은 32dp 이상");
                    if (label.enableAutoSizing)
                    {
                        Assert.That(label.fontSizeMin, Is.GreaterThanOrEqualTo(KoreanFont.DisplayMinSize), path + ": 자동 크기도 32dp 아래로 줄지 않는다");
                    }

                    if (expectDisplayFont)
                    {
                        Assert.That(label.font, Is.SameAs(KoreanFont.Display), path);
                        Assert.That(label.fontStyle & FontStyles.Bold, Is.Not.EqualTo(FontStyles.Bold), path + ": 가짜 굵게 없음");
                    }
                    else
                    {
                        Assert.That(label.font, Is.SameAs(KoreanFont.Get()), path + ": 꾸밈 글꼴이 없으면 Noto");
                        Assert.That(label.fontStyle & FontStyles.Bold, Is.EqualTo(FontStyles.Bold), path + ": 꾸밈 글꼴이 없으면 Noto Bold");
                    }
                }
                else
                {
                    Assert.That(label.font, Is.SameAs(KoreanFont.Get()), path + ": 단어·입력·안내·닉네임·버튼 칸은 Noto");
                }
            }
        }

        [TestCaseSource(nameof(Screens))]
        public void F4_EveryLabel_FollowsFontRoleRules(string which)
        {
            var go = BuildScreen(which);
            try
            {
                AssertLabels(go, KoreanFont.HasDisplayFont);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void F4_ExpectedDisplayAndBodyLabels()
        {
            var title = BuildScreen("Title");
            var battle = BuildScreen("Battle");
            var setup = BuildScreen("Setup");
            try
            {
                var appTitle = title.GetComponentsInChildren<TextMeshProUGUI>(true).Single(l => l.text == GameText.AppTitle);
                Assert.That(Ui.RoleOf(appTitle), Is.EqualTo(FontRole.Display), "앱 제목은 꾸밈 글꼴");
                var header = setup.GetComponentsInChildren<TextMeshProUGUI>(true).First(l => l.name == "Header" && l.transform.parent.name.EndsWith("Canvas"));
                Assert.That(Ui.RoleOf(header), Is.EqualTo(FontRole.Display), "설정 쪽 제목은 꾸밈 글꼴");

                // kid-safety 2026-12-07: 대결 화면의 버튼('내기', '모르겠어요')은 Noto Bold. 대결 화면에는 꾸밈 글꼴 칸이 없다.
                foreach (var label in battle.GetComponentsInChildren<TextMeshProUGUI>(true))
                {
                    Assert.That(Ui.RoleOf(label), Is.EqualTo(FontRole.Body), label.name + " \"" + label.text + "\"");
                }

                foreach (var text in new[] { GameText.SubmitButton, GameText.GiveUpButton })
                {
                    var label = battle.GetComponentsInChildren<TextMeshProUGUI>(true).First(l => l.text == text);
                    Assert.That(label.fontStyle & FontStyles.Bold, Is.EqualTo(FontStyles.Bold), text);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(title);
                UnityEngine.Object.DestroyImmediate(battle);
                UnityEngine.Object.DestroyImmediate(setup);
            }
        }

        [Test]
        public void F4_SmallDisplayRequest_FallsBackToNotoBold()
        {
            var go = new GameObject("Small", typeof(RectTransform));
            try
            {
                var label = Ui.MakeDisplayText("T", go.transform, GameText.AppTitle, 24f, UiColors.Text);
                Assert.That(Ui.RoleOf(label), Is.EqualTo(FontRole.Body));
                Assert.That(label.font, Is.SameAs(KoreanFont.Get()));
                Assert.That(label.fontStyle & FontStyles.Bold, Is.EqualTo(FontStyles.Bold));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        // ───────────── F5: 줄 높이 ─────────────

        [Test]
        public void F5_DisplayLineHeight_FitsLineHeightFactor()
        {
            var asset = WonjuAssetOrIgnore();
            var face = asset.faceInfo;
            var ratio = face.lineHeight / face.pointSize;
            var extent = (face.ascentLine - face.descentLine) / face.pointSize;
            Assert.That(ratio, Is.LessThanOrEqualTo(Ui.LineHeightFactor), "줄 높이 / 글자 크기 = " + ratio);
            Assert.That(extent, Is.LessThanOrEqualTo(Ui.LineHeightFactor), "(오름 - 내림) / 글자 크기 = " + extent);
        }

        // ───────────── F6: 에셋이 없을 때 ─────────────

        [Test]
        public void F6_MissingDisplayFont_DrawsWithNotoBold_WithoutException()
        {
            KoreanFont.SimulateMissingDisplayFont = true;
            Assert.That(KoreanFont.HasDisplayFont, Is.False);
            Assert.That(KoreanFont.Display, Is.SameAs(KoreanFont.Get()));
            foreach (var which in new[] { "Title", "Setup", "ResultWin" })
            {
                GameObject go = null;
                Assert.DoesNotThrow(() => go = BuildScreen(which), which);
                try
                {
                    AssertLabels(go, false);
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(go);
                }
            }
        }
    }

    /// <summary>
    /// TrueType 글꼴 파일에서 "이 글자의 글리프에 외곽선이 있는가"만 읽는 작은 해석기(시험 F3 전용).
    /// cmap(format 4·12) → 글리프 번호, loca → glyf 길이 &gt; 0이면 외곽선이 있다.
    /// </summary>
    internal sealed class TrueTypeGlyphs
    {
        private readonly Dictionary<int, int> _cmap = new Dictionary<int, int>();
        private uint[] _offsets;

        public static TrueTypeGlyphs Load(byte[] data)
        {
            var font = new TrueTypeGlyphs();
            var tables = new Dictionary<string, (int Offset, int Length)>();
            var numTables = U16(data, 4);
            for (var i = 0; i < numTables; i++)
            {
                var rec = 12 + i * 16;
                var tag = System.Text.Encoding.ASCII.GetString(data, rec, 4);
                tables[tag] = ((int)U32(data, rec + 8), (int)U32(data, rec + 12));
            }

            var head = tables["head"].Offset;
            var longLoca = (short)U16(data, head + 50) == 1;
            var numGlyphs = U16(data, tables["maxp"].Offset + 4);
            var loca = tables["loca"].Offset;
            font._offsets = new uint[numGlyphs + 1];
            for (var g = 0; g <= numGlyphs; g++)
            {
                font._offsets[g] = longLoca ? U32(data, loca + g * 4) : (uint)U16(data, loca + g * 2) * 2;
            }

            var cmap = tables["cmap"].Offset;
            var count = U16(data, cmap + 2);
            int? best4 = null, best12 = null;
            for (var i = 0; i < count; i++)
            {
                var rec = cmap + 4 + i * 8;
                var sub = cmap + (int)U32(data, rec + 4);
                var format = U16(data, sub);
                if (format == 12)
                {
                    best12 = sub;
                }
                else if (format == 4)
                {
                    best4 = best4 ?? sub;
                }
            }

            if (best4.HasValue)
            {
                font.ReadFormat4(data, best4.Value);
            }

            if (best12.HasValue)
            {
                font.ReadFormat12(data, best12.Value);
            }

            return font;
        }

        public bool HasOutline(int codePoint)
        {
            if (!_cmap.TryGetValue(codePoint, out var glyph) || glyph <= 0 || glyph + 1 >= _offsets.Length)
            {
                return false;
            }

            return _offsets[glyph + 1] > _offsets[glyph];
        }

        private void ReadFormat4(byte[] d, int sub)
        {
            var segX2 = U16(d, sub + 6);
            var ends = sub + 14;
            var starts = ends + segX2 + 2;
            var deltas = starts + segX2;
            var rangeOffsets = deltas + segX2;
            for (var s = 0; s < segX2 / 2; s++)
            {
                int end = U16(d, ends + s * 2), start = U16(d, starts + s * 2);
                var delta = (short)U16(d, deltas + s * 2);
                var ro = U16(d, rangeOffsets + s * 2);
                for (var c = start; c <= end && c != 0xFFFF; c++)
                {
                    int glyph;
                    if (ro == 0)
                    {
                        glyph = (c + delta) & 0xFFFF;
                    }
                    else
                    {
                        var addr = rangeOffsets + s * 2 + ro + (c - start) * 2;
                        glyph = U16(d, addr);
                        if (glyph != 0)
                        {
                            glyph = (glyph + delta) & 0xFFFF;
                        }
                    }

                    _cmap[c] = glyph;
                }
            }
        }

        private void ReadFormat12(byte[] d, int sub)
        {
            var groups = U32(d, sub + 12);
            for (var i = 0; i < groups; i++)
            {
                var g = sub + 16 + (int)i * 12;
                var start = U32(d, g);
                var end = U32(d, g + 4);
                var glyph = U32(d, g + 8);
                for (var c = start; c <= end; c++)
                {
                    _cmap[(int)c] = (int)(glyph + (c - start));
                }
            }
        }

        private static int U16(byte[] d, int o)
        {
            return (d[o] << 8) | d[o + 1];
        }

        private static uint U32(byte[] d, int o)
        {
            return ((uint)d[o] << 24) | ((uint)d[o + 1] << 16) | ((uint)d[o + 2] << 8) | d[o + 3];
        }
    }
}
