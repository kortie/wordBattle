// 동물 테마 장식(작업 단위 2d·2e·2f — 제안 ADR-0039·0040, architecture.md §9.7) 시험.
//   T1 무늬 대비, T3 귀 배치·360dp 주 버튼 글 한 줄, T4 장식 켜고 꺼도 다른 칸 같음·겹침 없음, T5 대결 화면 장식 없음,
//   T6 장식은 누를 수 없음·그림 수·스프라이트 재사용, T7 결과 화면 마스코트는 어느 종료에서도 같음, T8 테마 이름에 말을 붙이지 않음,
//   T9 닉네임과 테마 이름 안 겹침, T10 얼굴 규칙, P3 테마는 대결 설정 JSON에 없음, P4~P7 테마 고르기.
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using WordChainBattle.Bridge;
using WordChainBattle.UI.Screens;
using WordChainBattle.Visual;

namespace WordChainBattle.Game.Tests
{
    [TestFixture]
    public sealed class AnimalThemeTests
    {
        private const float Eps = 0.01f;
        private readonly List<GameObject> _made = new List<GameObject>();

        private static IEnumerable<UiTheme> Themes => UiThemes.All;

        [TearDown]
        public void TearDown()
        {
            foreach (var go in _made)
            {
                if (go != null)
                {
                    Object.DestroyImmediate(go);
                }
            }

            _made.Clear();
            UiThemes.Current = null;
        }

        private GameObject Track(GameObject go)
        {
            _made.Add(go);
            return go;
        }

        private static IEnumerable<ScreenMetrics> Screens(bool keyboard = false)
        {
            return ScreenLayoutTests.AllScreens(keyboard);
        }

        private static string Ctx(ScreenMetrics s, UiTheme t = null)
        {
            return $"{s.Width}x{s.Height} kb{s.Keyboard}" + (t != null ? " " + t.Id : string.Empty);
        }

        // ───────────────────────── T1 무늬 ─────────────────────────

        [Test]
        public void T1_PatternContrastAgainstBackground_IsAtMost115()
        {
            foreach (var theme in Themes)
            {
                var tint = UiThemes.PatternTint;
                var motif = Color.Lerp(theme.Background, new Color(tint.r, tint.g, tint.b, 1f), tint.a);
                var contrast = UiThemeTests.Contrast(theme.Background, motif);
                Assert.That(contrast, Is.LessThanOrEqualTo(1.15), theme.Id + " 무늬 대비 " + contrast);
            }
        }

        [Test]
        public void T1_RabbitBackgroundIsMint_PinkOnlyInEarsAndCheeks()
        {
            Assert.That(ColorUtility.ToHtmlStringRGB(UiThemes.Rabbit.Background), Is.EqualTo("EAFBF1"));
            foreach (var part in MascotSpec.For(UiThemeId.Rabbit))
            {
                if (part.Color == MascotColor.Inner)
                {
                    Assert.That(part.Kind, Is.EqualTo(MascotPartKind.Cheek), part.Name + "만 분홍이어야 한다");
                }

                if (!part.Inner.IsEmpty)
                {
                    Assert.That(part.Kind, Is.EqualTo(MascotPartKind.Ear), part.Name + " 안쪽 분홍은 귀에만");
                }
            }
        }

        // ───────────────────────── T3 귀 ─────────────────────────

        private static IEnumerable<TestCaseData> EarCases()
        {
            foreach (var kind in new[] { UiEarKind.Floppy, UiEarKind.Long, UiEarKind.Big })
            {
                foreach (var w in new[] { 120f, 200f, 312f, 420f, 600f })
                {
                    foreach (var h in new[] { 48f, 64f, 71f, 72f, 88f, 112f })
                    {
                        yield return new TestCaseData(kind, w, h);
                    }
                }
            }
        }

        [TestCaseSource(nameof(EarCases))]
        public void T3_Ears_StayInsideButtonBox_AndNeverTouchTheLabel(UiEarKind kind, float w, float h)
        {
            var l = ButtonEarLayout.Compute(kind, w, h);
            var button = new LayoutBox(0f, 0f, w, h);
            Assert.That(l.Button, Is.EqualTo(button), "터치 영역은 버튼 칸 그대로");
            if (h < ButtonEarLayout.MinButtonHeight)
            {
                Assert.That(l.HasEars, Is.False, "72dp 미만은 귀 없음");
                return;
            }

            Assert.That(l.HasEars, Is.True);
            ScreenLayoutTests.AssertInside(button, l.Body, "몸통");
            ScreenLayoutTests.AssertInside(button, l.LeftEar, "왼쪽 귀");
            ScreenLayoutTests.AssertInside(button, l.RightEar, "오른쪽 귀");
            ScreenLayoutTests.AssertInside(l.Body, l.Label, "글 칸");
            Assert.That(l.LeftEar.Overlaps(l.Label), Is.False, "왼쪽 귀 ↔ 글");
            Assert.That(l.RightEar.Overlaps(l.Label), Is.False, "오른쪽 귀 ↔ 글");
            Assert.That(l.LeftEar.Overlaps(l.RightEar), Is.False, "귀끼리");
            Assert.That(l.Body.Height, Is.GreaterThanOrEqualTo(ButtonEarLayout.MinBodyHeight - Eps));
        }

        [Test]
        public void T3_EarsDropFirst_WhenTheLabelWouldNotFitOnOneLine()
        {
            var fits = ButtonEarLayout.Compute(UiEarKind.Big, 200f, 88f, 100f);
            Assert.That(fits.HasEars, Is.True);
            var tooLong = ButtonEarLayout.Compute(UiEarKind.Big, 200f, 88f, 190f);
            Assert.That(tooLong.HasEars, Is.False);
            Assert.That(tooLong.Body, Is.EqualTo(new LayoutBox(0f, 0f, 200f, 88f)), "귀가 빠지면 지금 버튼과 같다");
            Assert.That(ButtonEarLayout.Compute(null, 200f, 88f).HasEars, Is.False);
        }

        /// <summary>360dp 폭에서 가장 긴 주 버튼 글이 귀를 단 채 같은 크기로 한 줄에 들어간다.</summary>
        [Test]
        public void T3_At360dp_PrimaryLabelsKeepSizeOnOneLineWithEars()
        {
            var screen = new ScreenMetrics(360f, 640f);
            foreach (var theme in Themes)
            {
                UiThemes.Current = theme;
                var title = Track(new GameObject("Title")).AddComponent<TitleScreen>();
                title.BuildForTests();
                title.ShowForTests(screen);
                title.RetryButton.gameObject.SetActive(true);
                AssertEarsKeepLabel(title.StartButton, 36f, theme + " 시작하기");
                AssertEarsKeepLabel(title.RetryButton, UiSizes.Button, theme + " 다시 해 보기");

                var result = Track(new GameObject("Result")).AddComponent<ResultScreen>();
                result.BuildForTests(new MatchOutcome(0, MatchEndReason.HitsReached, new[] { 3, 1 }, 3, new[] { "1번 선수", "2번 선수" }));
                result.ShowForTests(screen);
                AssertEarsKeepLabel(result.AgainButton, 32f, theme + " 한 번 더");
            }
        }

        private static void AssertEarsKeepLabel(Button button, float size, string ctx)
        {
            var sticker = button.GetComponent<StickerButton>();
            var label = Ui.LabelOf(button);
            Assert.That(sticker.EarLayout.HasEars, Is.True, ctx + ": 귀가 있어야 한다");
            Assert.That(sticker.EarViews.Count, Is.EqualTo(2), ctx);
            Assert.That(label.fontSize, Is.EqualTo(size), ctx + ": 글자 크기 그대로");
            Assert.That(Ui.PreferredWidth(label, label.text), Is.LessThanOrEqualTo(sticker.EarLayout.Label.Width + Eps), ctx + ": 한 줄");
            Assert.That(label.rectTransform.rect.width, Is.EqualTo(sticker.EarLayout.Label.Width).Within(0.5f), ctx + ": 글 칸 폭");
        }

        [Test]
        public void T3_EarsChangeWithTheme_AndPuppyHasOneInnerColoredEar()
        {
            var root = Track(new GameObject("Root", typeof(RectTransform)));
            var button = Ui.MakeButton("B", root.transform, "시작하기", UiColors.Good, null, 36f);
            Ui.SetBox((RectTransform)button.transform, new LayoutBox(0f, 0f, 312f, 112f));
            var sticker = button.GetComponent<StickerButton>();
            Ui.SetEars(button, UiThemes.Puppy);
            Assert.That(sticker.EarViews.Count, Is.EqualTo(2));
            var colors = sticker.EarViews.Select(e => e.Find("Fur").GetComponent<Image>().color).ToList();
            Assert.That(colors, Has.Member(UiThemes.Puppy.DecorFur));
            Assert.That(colors, Has.Member(UiThemes.Puppy.DecorInner));

            Ui.SetEars(button, UiThemes.Elephant);
            Assert.That(sticker.EarViews.Count, Is.EqualTo(2));
            Assert.That(sticker.EarViews.All(e => e.Find("Inner") != null), Is.True, "코끼리 귀 안쪽");
            Assert.That(button.GetComponentsInChildren<DecorTag>(true).Length, Is.EqualTo(2));

            Ui.SetEars(button, null);
            Assert.That(sticker.EarViews.Count, Is.EqualTo(0));
            Assert.That(button.GetComponentsInChildren<DecorTag>(true).Length, Is.EqualTo(0));
        }

        // ───────────────────────── T4 장식 칸 ─────────────────────────

        [Test]
        public void T4_Title_DecorDoesNotMoveOtherBoxes_AndMascotTouchesNothing()
        {
            var shown = 0;
            foreach (var screen in Screens())
            {
                var on = TitleLayout.Compute(screen, true);
                var off = TitleLayout.Compute(screen, false);
                Assert.That(on.Title, Is.EqualTo(off.Title), Ctx(screen));
                Assert.That(on.Status, Is.EqualTo(off.Status), Ctx(screen));
                Assert.That(on.Progress, Is.EqualTo(off.Progress), Ctx(screen));
                Assert.That(on.Buttons, Is.EqualTo(off.Buttons), Ctx(screen));
                Assert.That(off.Mascot.IsEmpty, Is.True);
                if (on.Mascot.IsEmpty)
                {
                    continue;
                }

                shown++;
                AssertMascotSize(on.Mascot, Ctx(screen));
                ScreenLayoutTests.AssertInside(screen.Safe, on.Mascot, Ctx(screen));
                foreach (var other in new[] { on.Title, on.Status, on.Progress, on.Buttons })
                {
                    Assert.That(Gap(on.Mascot, other), Is.GreaterThanOrEqualTo(DecorLayout.Gap - Eps), Ctx(screen) + " " + other);
                }
            }

            Assert.That(shown, Is.GreaterThan(0), "마스코트가 한 화면에도 없다");
        }

        [Test]
        public void T4_Setup_DecorDoesNotMoveOtherBoxes_AndKeyboardHidesTheFace()
        {
            foreach (var keyboard in new[] { false, true })
            {
                foreach (var screen in Screens(keyboard))
                {
                    foreach (var noteH in new[] { 0f, 33f, 99f })
                    {
                        var on = SetupLayout.Compute(screen, noteH, true);
                        var off = SetupLayout.Compute(screen, noteH, false);
                        var ctx = Ctx(screen) + " n" + noteH;
                        Assert.That(on.Header, Is.EqualTo(off.Header), ctx);
                        Assert.That(on.Note, Is.EqualTo(off.Note), ctx);
                        Assert.That(on.Viewport, Is.EqualTo(off.Viewport), ctx);
                        Assert.That(on.NavMain, Is.EqualTo(off.NavMain), ctx);
                        Assert.That(on.NavStart, Is.EqualTo(off.NavStart), ctx);
                        Assert.That(off.HeaderFace.IsEmpty, Is.True, ctx);
                        if (keyboard)
                        {
                            Assert.That(on.HeaderFace.IsEmpty, Is.True, ctx + ": 키보드가 뜨면 얼굴 없음");
                        }

                        if (on.HeaderFace.IsEmpty)
                        {
                            continue;
                        }

                        Assert.That(on.HeaderFace.Width, Is.EqualTo(DecorLayout.SmallFace).Within(Eps));
                        ScreenLayoutTests.AssertInside(screen.Safe, on.HeaderFace, ctx);
                        foreach (var other in new[] { on.Header, on.Note, on.Viewport, on.NavMain, on.NavStart })
                        {
                            Assert.That(on.HeaderFace.Overlaps(other), Is.False, ctx + " " + other);
                        }
                    }
                }
            }
        }

        [Test]
        public void T4_Result_DecorDoesNotMoveOtherBoxes()
        {
            foreach (var w in new[] { 328f, 500f, 736f })
            {
                foreach (var viewport in new[] { 300f, 500f, 900f })
                {
                    var on = ResultInfoLayout.Compute(w, viewport, 84f, 48f, 80f, 42f, true);
                    var off = ResultInfoLayout.Compute(w, viewport, 84f, 48f, 80f, 42f, false);
                    Assert.That(on.Headline, Is.EqualTo(off.Headline));
                    Assert.That(on.Reason, Is.EqualTo(off.Reason));
                    Assert.That(on.Cards[0], Is.EqualTo(off.Cards[0]));
                    Assert.That(on.Cards[1], Is.EqualTo(off.Cards[1]));
                    Assert.That(on.Encourage, Is.EqualTo(off.Encourage));
                    Assert.That(off.Mascot.IsEmpty, Is.True);
                    if (!on.Mascot.IsEmpty)
                    {
                        AssertMascotSize(on.Mascot, w + "x" + viewport);
                        ScreenLayoutTests.AssertInside(new LayoutBox(0f, 0f, w, viewport), on.Mascot, w + "x" + viewport);
                    }
                }
            }
        }

        [Test]
        public void T4_ScreensShowPatternExceptBattle_AndThemeChangeRepaintsIt()
        {
            UiThemes.Current = UiThemes.Rabbit;
            var setup = Track(new GameObject("Setup")).AddComponent<SetupScreen>();
            setup.BuildForTests(new MatchSetup(), new MemoryPrefs());
            Assert.That(setup.PatternImage, Is.Not.Null);
            Assert.That(setup.PatternImage.sprite, Is.SameAs(ProceduralSprites.PatternTile(UiPatternKind.Carrot)));
            Assert.That(setup.PatternImage.type, Is.EqualTo(Image.Type.Tiled));
            Assert.That(setup.PatternImage.raycastTarget, Is.False);
            Assert.That(setup.BackgroundImage.color, Is.EqualTo(UiThemes.Rabbit.Background));

            setup.SelectThemeForTests(UiThemes.Elephant);
            Assert.That(setup.PatternImage.sprite, Is.SameAs(ProceduralSprites.PatternTile(UiPatternKind.Droplet)));
            Assert.That(setup.BackgroundImage.color, Is.EqualTo(UiThemes.Elephant.Background));
            foreach (var hint in setup.GetComponentsInChildren<ScrollHint>(true).Where(h => h.FollowsTheme))
            {
                Assert.That(hint.FadeColor, Is.EqualTo(UiThemes.Elephant.Background));
            }
        }

        private static void AssertMascotSize(LayoutBox box, string ctx)
        {
            Assert.That(box.Width, Is.EqualTo(box.Height).Within(Eps), ctx + " 정사각형");
            Assert.That(box.Width, Is.InRange(DecorLayout.MascotMin - Eps, DecorLayout.MascotMax + Eps), ctx);
        }

        /// <summary>두 칸 사이 거리(겹치면 음수).</summary>
        private static float Gap(LayoutBox a, LayoutBox b)
        {
            var dx = Mathf.Max(b.X - a.Right, a.X - b.Right);
            var dy = Mathf.Max(b.Y - a.Top, a.Y - b.Top);
            return Mathf.Max(dx, dy);
        }

        // ───────────────────────── T5·P7 대결 화면 ─────────────────────────

        [Test]
        public void T5_P7_BattleScreen_HasBackgroundColorOnly_AndNoThemeChoice()
        {
            foreach (var theme in Themes)
            {
                UiThemes.Current = theme;
                var h = Harness.Playing(startWord: "기차", nextChars: new[] { "차" });
                var battle = Track(new GameObject("Battle")).AddComponent<BattleScreen>();
                battle.BuildForTests();
                battle.AttachForTests(h.Session);
                battle.ShowForTests(new ScreenMetrics(475f, 751f));

                Assert.That(battle.GetComponentsInChildren<DecorTag>(true), Is.Empty, theme.Id + ": 대결 화면 장식 없음");
                Assert.That(battle.GetComponentsInChildren<MascotView>(true), Is.Empty);
                Assert.That(battle.PatternImage, Is.Null);
                Assert.That(battle.BackgroundImage.color, Is.EqualTo(theme.Background));
                foreach (var sticker in battle.GetComponentsInChildren<StickerButton>(true))
                {
                    Assert.That(sticker.EarTheme, Is.Null, sticker.name + " 귀 없음");
                }

                foreach (var text in battle.GetComponentsInChildren<TMP_Text>(true))
                {
                    Assert.That(text.text, Does.Not.Contain(GameText.ThemePickerHeader), "대결 중 테마 바꾸기 없음");
                    foreach (var t in Themes)
                    {
                        Assert.That(text.text, Does.Not.Contain(GameText.ThemeName(t.Id)), text.name);
                    }
                }

                foreach (var button in battle.GetComponentsInChildren<Button>(true))
                {
                    Assert.That(button.name, Does.Not.StartWith("Theme"));
                }
            }
        }

        // ───────────────────────── T6 장식은 누를 수 없음 ─────────────────────────

        [Test]
        public void T6_DecorIsNeverTouchable_AndMascotsStayCheap()
        {
            foreach (var theme in Themes)
            {
                UiThemes.Current = theme;
                var roots = new List<Component>();
                var title = Track(new GameObject("Title")).AddComponent<TitleScreen>();
                title.BuildForTests();
                title.ShowForTests(new ScreenMetrics(800f, 1280f));
                roots.Add(title);
                var setup = Track(new GameObject("Setup")).AddComponent<SetupScreen>();
                setup.BuildForTests(new MatchSetup(), new MemoryPrefs());
                setup.ShowPageForTests(0, new ScreenMetrics(800f, 1280f));
                roots.Add(setup);
                var result = Track(new GameObject("Result")).AddComponent<ResultScreen>();
                result.BuildForTests(new MatchOutcome(1, MatchEndReason.HitsReached, new[] { 1, 3 }, 3, new[] { "1번 선수", "2번 선수" }));
                result.ShowForTests(new ScreenMetrics(800f, 1280f));
                roots.Add(result);

                foreach (var root in roots)
                {
                    var decor = root.GetComponentsInChildren<DecorTag>(true);
                    Assert.That(decor, Is.Not.Empty, root.name);
                    foreach (var tag in decor)
                    {
                        foreach (var g in tag.GetComponentsInChildren<Graphic>(true))
                        {
                            Assert.That(g.raycastTarget, Is.False, root.name + "/" + tag.name + "/" + g.name);
                        }
                    }

                    foreach (var mascot in root.GetComponentsInChildren<MascotView>(true))
                    {
                        Assert.That(mascot.Images.Count, Is.EqualTo(MascotSpec.ImageCount(mascot.Theme.Id))); // 테마 버튼 얼굴은 그 버튼의 테마
                        Assert.That(mascot.Images.Count, Is.LessThanOrEqualTo(16), "마스코트 그림 16장 이하");
                    }
                }
            }

            Assert.That(ProceduralSprites.PatternTile(UiPatternKind.PawPrint), Is.SameAs(ProceduralSprites.PatternTile(UiPatternKind.PawPrint)));
            Assert.That(ProceduralSprites.Motif(UiPatternKind.Carrot), Is.SameAs(ProceduralSprites.Motif(UiPatternKind.Carrot)));
            Assert.That(ProceduralSprites.Smile, Is.SameAs(ProceduralSprites.Smile));
            Assert.That(ProceduralSprites.Trunk, Is.SameAs(ProceduralSprites.Trunk));
        }

        [Test]
        public void T6_IdleMotion_IsOnceEvery4SecondsFor03Seconds()
        {
            Assert.That(MascotIdle.PeriodSeconds, Is.EqualTo(4f));
            Assert.That(MascotIdle.DurationSeconds, Is.EqualTo(0.3f));
            Assert.That(MascotIdle.Sample(0.5f), Is.EqualTo(0f), "움직임 사이는 가만히");
            Assert.That(MascotIdle.Sample(3.9f), Is.EqualTo(0f));
            Assert.That(Mathf.Abs(MascotIdle.Sample(0.15f)), Is.GreaterThan(0f), "0.3초 안에 한 번 까딱");
        }

        // ───────────────────────── T7 결과 화면 ─────────────────────────

        private static IEnumerable<MatchOutcome> AllOutcomes()
        {
            var names = new[] { "1번 선수", "2번 선수" };
            yield return new MatchOutcome(0, MatchEndReason.HitsReached, new[] { 3, 2 }, 3, names);
            yield return new MatchOutcome(1, MatchEndReason.HitsReached, new[] { 0, 3 }, 3, names);
            yield return new MatchOutcome(1, MatchEndReason.Forfeit, new[] { 1, 0 }, 3, names);
            yield return new MatchOutcome(null, MatchEndReason.NoStartWord, new[] { 2, 2 }, 3, names);
        }

        [Test]
        public void T7_ResultMascot_IsIdenticalForEveryOutcome_AndKeepsAwayFromWinnerAndScores()
        {
            var shownSomewhere = false;
            foreach (var theme in Themes)
            {
                UiThemes.Current = theme;
                foreach (var screen in Screens())
                {
                    LayoutBox? first = null;
                    var firstImages = -1;
                    foreach (var outcome in AllOutcomes())
                    {
                        var result = Track(new GameObject("Result")).AddComponent<ResultScreen>();
                        result.BuildForTests(outcome);
                        result.ShowForTests(screen);
                        var l = result.InfoLayout;
                        var ctx = Ctx(screen, theme) + " " + outcome.Reason + " w" + outcome.Winner;
                        var mascot = result.Mascot;
                        Assert.That(mascot.gameObject.activeSelf, Is.EqualTo(!l.Mascot.IsEmpty), ctx);
                        Assert.That(mascot.Theme, Is.SameAs(theme), ctx);
                        Assert.That(mascot.GetComponent<MascotIdle>(), Is.Not.Null, ctx);
                        if (first == null)
                        {
                            first = l.Mascot;
                            firstImages = mascot.Images.Count;
                        }
                        else
                        {
                            Assert.That(l.Mascot, Is.EqualTo(first.Value), ctx + ": 자리·크기가 종료마다 같아야 한다");
                            Assert.That(mascot.Images.Count, Is.EqualTo(firstImages), ctx);
                        }

                        if (l.Mascot.IsEmpty)
                        {
                            continue;
                        }

                        shownSomewhere = true;
                        var rt = (RectTransform)mascot.transform;
                        Assert.That(rt.sizeDelta.x, Is.EqualTo(l.Mascot.Width).Within(Eps), ctx);
                        foreach (var other in new[] { l.Headline, l.Reason, l.Cards[0], l.Cards[1], l.Encourage })
                        {
                            Assert.That(Gap(l.Mascot, other), Is.GreaterThanOrEqualTo(DecorLayout.Gap - Eps), ctx + " " + other);
                        }
                    }
                }
            }

            Assert.That(shownSomewhere, Is.True, "결과 화면 마스코트가 한 화면에도 없다");
        }

        // ───────────────────────── T8·T9 이름 ─────────────────────────

        private static IEnumerable<string> ThemeAndPlannedNames()
        {
            return Themes.Select(t => GameText.ThemeName(t.Id)).Concat(GameText.PlannedThemeNames);
        }

        [Test]
        public void T8_TextsMentioningAThemeName_AreExactlyTheName()
        {
            var names = ThemeAndPlannedNames().ToList();
            foreach (var field in typeof(GameText).GetFields(BindingFlags.Public | BindingFlags.Static))
            {
                var values = new List<string>();
                if (field.FieldType == typeof(string))
                {
                    values.Add((string)field.GetValue(null));
                }
                else if (field.GetValue(null) is IEnumerable<string> list && field.Name != nameof(GameText.PlannedThemeNames))
                {
                    values.AddRange(list);
                }

                foreach (var value in values.Where(v => v != null))
                {
                    foreach (var name in names)
                    {
                        if (value.Contains(name))
                        {
                            Assert.That(value, Is.EqualTo(name), field.Name + ": 테마 이름에 말을 붙이지 않는다");
                        }
                    }
                }
            }

            // 설정 화면에 보이는 글자도.
            UiThemes.Current = UiThemes.Puppy;
            var setup = Track(new GameObject("Setup")).AddComponent<SetupScreen>();
            setup.BuildForTests(new MatchSetup(), new MemoryPrefs());
            setup.ShowPageForTests(0, new ScreenMetrics(475f, 751f));
            foreach (var text in setup.GetComponentsInChildren<TMP_Text>(true))
            {
                foreach (var name in names.Where(n => text.text.Contains(n)))
                {
                    Assert.That(text.text, Is.EqualTo(name), text.name);
                }
            }
        }

        [Test]
        public void T9_NicknamesNeverMatchThemeNames()
        {
            var names = ThemeAndPlannedNames().ToList();
            Assert.That(names, Does.Contain("고양이"));
            Assert.That(GameText.PlayerNameOptions.Intersect(names), Is.Empty);
            Assert.That(GameText.PlayerNameOptions[6], Is.EqualTo("수달"), "토끼 → 수달, 같은 자리");
        }

        // ───────────────────────── T10 얼굴 ─────────────────────────

        [Test]
        public void T10_EveryFace_HasDotEyesAndASmile_AndNothingCoversTheEyes()
        {
            foreach (var theme in Themes)
            {
                var parts = MascotSpec.For(theme.Id);
                var eyes = parts.Where(p => p.Kind == MascotPartKind.Eye).ToList();
                Assert.That(eyes.Count, Is.EqualTo(2), theme.Id + " 눈 둘");
                Assert.That(eyes.All(e => e.Shape == MascotShape.Circle && e.Color == MascotColor.Ink), Is.True, "점 눈");
                var mouth = parts.Where(p => p.Kind == MascotPartKind.Mouth).ToList();
                Assert.That(mouth.Count, Is.EqualTo(1), theme.Id + " 입 하나");
                Assert.That(mouth[0].Shape, Is.EqualTo(MascotShape.Smile), "웃는 입");
                foreach (var part in parts.Where(p => p.Kind != MascotPartKind.Face && p.Kind != MascotPartKind.Eye))
                {
                    foreach (var eye in eyes)
                    {
                        Assert.That(part.Box.Overlaps(eye.Box), Is.False, theme.Id + " " + part.Name + "이(가) 눈을 덮는다");
                    }
                }

                var trunk = parts.Where(p => p.Kind == MascotPartKind.Trunk).ToList();
                if (theme.Id == UiThemeId.Elephant)
                {
                    Assert.That(trunk.Count, Is.EqualTo(1));
                    Assert.That(trunk[0].Box.Overlaps(mouth[0].Box), Is.False, "코와 입은 떨어져 있다");
                }
                else
                {
                    Assert.That(trunk, Is.Empty);
                }
            }
        }

        // ───────────────────────── P3~P6 테마 고르기 ─────────────────────────

        [Test]
        public void P3_MatchConfigJson_IsByteIdenticalForEveryTheme()
        {
            var setup = new MatchSetup();
            setup.AddBannedWords("사과, 바나나");
            UiThemes.Current = UiThemes.Puppy;
            var expected = WordChainJson.SerializeCommand(new StartMatchCommand(setup.ToMatchConfig(42UL)));
            var screen = Track(new GameObject("Setup")).AddComponent<SetupScreen>();
            screen.BuildForTests(setup, new MemoryPrefs());
            screen.ShowPageForTests(0, new ScreenMetrics(475f, 751f));
            foreach (var theme in Themes)
            {
                screen.SelectThemeForTests(theme);
                var json = WordChainJson.SerializeCommand(new StartMatchCommand(setup.ToMatchConfig(42UL)));
                Assert.That(json, Is.EqualTo(expected), theme.Id.ToString());
                Assert.That(json, Does.Not.Contain("theme"));
            }
        }

        [Test]
        public void P4_ThemeButtons_AreBigWith24dpText_AndFaceNeverTouchesText()
        {
            foreach (var screen in Screens())
            {
                foreach (var theme in Themes)
                {
                    UiThemes.Current = theme;
                    var setup = Track(new GameObject("Setup")).AddComponent<SetupScreen>();
                    setup.BuildForTests(new MatchSetup(), new MemoryPrefs());
                    setup.ShowPageForTests(0, screen);
                    var ctx = Ctx(screen, theme);
                    Assert.That(setup.ThemeButtons.Count, Is.EqualTo(3), ctx);
                    foreach (var item in setup.ThemeButtons)
                    {
                        var rect = ((RectTransform)item.Button.transform).rect;
                        Assert.That(rect.height, Is.GreaterThanOrEqualTo(PlayersPageLayout.ModeButtonMinHeight - Eps), ctx);
                        Assert.That(item.Name.fontSize, Is.EqualTo(24f), ctx);
                        Assert.That(item.Selected.fontSize, Is.EqualTo(24f), ctx);
                        Assert.That(Ui.RoleOf(item.Name), Is.EqualTo(FontRole.Body), "Noto");
                        var l = item.Layout;
                        Assert.That(l.Name.Overlaps(l.Selected), Is.False, ctx);
                        if (l.HasFace)
                        {
                            Assert.That(l.Face.Overlaps(l.Name), Is.False, ctx + " 얼굴 ↔ 이름");
                            Assert.That(l.Face.Overlaps(l.Selected), Is.False, ctx + " 얼굴 ↔ 골랐어요");
                        }

                        Assert.That(Ui.PreferredWidth(item.Name, item.Name.text), Is.LessThanOrEqualTo(l.Name.Width + Eps), ctx + " 이름 한 줄");
                        Assert.That(Ui.PreferredWidth(item.Selected, item.Selected.text), Is.LessThanOrEqualTo(l.Selected.Width + Eps), ctx);
                        var box = new LayoutBox(0f, 0f, rect.width, rect.height);
                        ScreenLayoutTests.AssertInside(box, l.Name, ctx);
                        ScreenLayoutTests.AssertInside(box, l.Selected, ctx);
                        ScreenLayoutTests.AssertInside(box, l.Face, ctx);
                    }
                }
            }
        }

        [Test]
        public void P4_ThemeSectionIsAppended_ExistingPageBoxesUnchanged()
        {
            foreach (var width in new[] { 300f, 340f, 600f, 900f })
            {
                var without = PlayersPageLayout.Compute(width, 36f, 88f, 4);
                var with = PlayersPageLayout.Compute(width, 36f, 88f, 4, 36f, ThemeButtonLayout.ButtonHeight, 3);
                Assert.That(with.Seats[0], Is.EqualTo(without.Seats[0]));
                Assert.That(with.Seats[1], Is.EqualTo(without.Seats[1]));
                Assert.That(with.ModeHeader, Is.EqualTo(without.ModeHeader));
                Assert.That(with.Modes, Is.EqualTo(without.Modes));
                Assert.That(with.ThemeHeader.Y, Is.GreaterThanOrEqualTo(without.Modes.Top + Eps));
                Assert.That(with.Themes.Y, Is.GreaterThanOrEqualTo(with.ThemeHeader.Top - Eps));
                Assert.That(with.TotalHeight, Is.GreaterThan(without.TotalHeight));
                Assert.That(with.ThemesPerRow, Is.EqualTo((width - 2 * UiSizes.Gap) / 3f >= PlayersPageLayout.ThemeButtonMinWidth ? 3 : 1));
                foreach (var b in with.ThemeButtons)
                {
                    ScreenLayoutTests.AssertInside(new LayoutBox(0f, 0f, with.Themes.Width, with.Themes.Height), b, width + " 테마 버튼");
                }
            }
        }

        [Test]
        public void P5_P6_SelectingATheme_ShowsSelectedOnlyThere_SavesIt_AndKeepsTheSetup()
        {
            var setup = new MatchSetup();
            setup.AddBannedWords("사과");
            setup.CyclePlayerName(1);
            var nameBefore = setup.PlayerName(1);
            var prefs = new MemoryPrefs();
            UiThemes.Current = UiThemes.Puppy;
            var screen = Track(new GameObject("Setup")).AddComponent<SetupScreen>();
            screen.BuildForTests(setup, prefs);
            screen.ShowPageForTests(0, new ScreenMetrics(600f, 960f));
            foreach (var theme in Themes)
            {
                screen.SelectThemeForTests(theme);
                Assert.That(UiThemes.Current, Is.SameAs(theme));
                Assert.That(prefs.Values[UiThemePrefs.Key], Is.EqualTo((int)theme.Id), "바로 저장");
                Assert.That(screen.CurrentPage, Is.EqualTo(0), "쪽 그대로");
                Assert.That(setup.BannedWords, Is.EqualTo(new[] { "사과" }));
                Assert.That(setup.PlayerName(1), Is.EqualTo(nameBefore));
                foreach (var item in screen.ThemeButtons)
                {
                    var selected = item.Theme == theme;
                    Assert.That(item.Selected.gameObject.activeSelf, Is.EqualTo(selected), item.Theme.Id + " 골랐어요");
                    Assert.That(item.Selected.text, Is.EqualTo(GameText.ThemeSelected));
                    Assert.That(item.Name.text, Is.EqualTo(GameText.ThemeName(item.Theme.Id)));
                    Assert.That(item.Face.Theme, Is.SameAs(item.Theme), "버튼 얼굴은 그 테마");
                }

                Assert.That(screen.HeaderFace.Theme, Is.SameAs(theme));
                Assert.That(screen.StartButton.GetComponent<StickerButton>().EarTheme, Is.SameAs(theme));
            }
        }

        [Test]
        public void P_PickerStrings()
        {
            Assert.That(GameText.ThemePickerHeader, Is.EqualTo("화면 꾸미기"));
            Assert.That(GameText.ThemeSelected, Is.EqualTo("골랐어요"));
            Assert.That(GameText.ThemeName(UiThemeId.Puppy), Is.EqualTo("강아지"));
            Assert.That(GameText.ThemeName(UiThemeId.Rabbit), Is.EqualTo("토끼"));
            Assert.That(GameText.ThemeName(UiThemeId.Elephant), Is.EqualTo("코끼리"));
        }

        internal sealed class MemoryPrefs : IIntPrefs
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
    }
}
