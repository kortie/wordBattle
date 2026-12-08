// kid-safety 3차 재검토(2026-12-04) 회귀 시험.
//   #1 남은 시간 경고: 색만이 아니라 모양도(숫자 굵게·한 단계 크게 + 막대 테두리). 깜빡임 없음.
//   #2 '모르겠어요' 자리는 폭·키보드 높이로만 — 같은 폭·키보드에서 안내 있음/없음의 자리가 같다. 88dp 입력창은 글자 끝을 보인다.
//   #3 세로 고정 대기 배치는 최대 2초, 그 뒤에도 가로면 회전 안내 카드. "고정 요청"과 "실제로 세로"를 구분.
//   #4 6dp쯤 모자랄 때: 칸 사이 여백 → 안내 판 안쪽 여백 순으로 흡수, 문구 마지막 줄과 칩 글자는 온전, 글자 크기 그대로.
// 예시 단어는 평범한 일반어만 쓴다.
using System.Collections.Generic;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using WordChainBattle.Bridge;
using WordChainBattle.UI.Screens;
using WordChainBattle.Visual;

namespace WordChainBattle.Game.Tests
{
    [TestFixture]
    public sealed class KidSafety3Tests
    {
        private const float Eps = 0.01f;

        /// <summary>첫 글자 거절 안내: 여백 8 + 문구 두 줄 78 + 4 + 칩 줄 56.</summary>
        private const float WrongStartNotice = 8f + 78f + 4f + 56f;

        /// <summary>칩 없는 두 줄 안내.</summary>
        private const float PlainNotice = 8f + 78f;

        /// <summary>칩 없는 세 줄 안내(기준보다 긴 안내).</summary>
        private const float LongNotice = 8f + 117f;

        private static BattleLayout Compute(ScreenMetrics screen, float notice = 0f, bool showsChars = false, float turnWidth = 160f,
            System.Func<float, int> turnLines = null, bool awaiting = false)
        {
            return BattleLayout.Compute(new BattleLayoutRequest
            {
                Screen = screen,
                NoticeFullAt = notice > 0f ? _ => notice : (System.Func<float, float>)null,
                NoticeEssentialAt = notice > 0f ? _ => notice : (System.Func<float, float>)null,
                NoticeShowsChars = showsChars,
                WordLines = 1,
                TurnWidth = turnWidth,
                TurnLinesAt = turnLines,
                TimerCaptionWidth = 200f,
                NextCaptionWidth = 150f,
                NextCharCount = 2,
                GiveUpWidth = BattleLayout.DefaultGiveUpWidth,
                SubmitWidth = BattleLayout.DefaultSubmitWidth,
                AwaitingPortrait = awaiting,
            });
        }

        private static GameObject NewScreen(Harness h, out BattleScreen screen)
        {
            var go = new GameObject("BattleScreenTest");
            screen = go.AddComponent<BattleScreen>();
            screen.BuildForTests();
            screen.AttachForTests(h.Session);
            return go;
        }

        private static LayoutBox OnRoot(RectTransform root, RectTransform rt)
        {
            var corners = new Vector3[4];
            rt.GetWorldCorners(corners);
            var a = root.InverseTransformPoint(corners[0]);
            var b = root.InverseTransformPoint(corners[2]);
            var min = root.rect.min;
            return new LayoutBox(a.x - min.x, a.y - min.y, b.x - a.x, b.y - a.y);
        }

        private static void AssertWithin(LayoutBox outer, LayoutBox inner, string context)
        {
            Assert.That(inner.X, Is.GreaterThanOrEqualTo(outer.X - 0.5f), context + " " + inner + " in " + outer);
            Assert.That(inner.Y, Is.GreaterThanOrEqualTo(outer.Y - 0.5f), context + " " + inner + " in " + outer);
            Assert.That(inner.Right, Is.LessThanOrEqualTo(outer.Right + 0.5f), context + " " + inner + " in " + outer);
            Assert.That(inner.Top, Is.LessThanOrEqualTo(outer.Top + 0.5f), context + " " + inner + " in " + outer);
        }

        // ───────────────────────── #1 남은 시간 경고의 모양 ─────────────────────────

        [Test]
        public void T1_TimerLook_WarningChangesShape_NotOnlyColor()
        {
            var normal = TimerLook.For(false, UiSizes.MinTimerDigits);
            Assert.That(normal.DigitsBold, Is.False);
            Assert.That(normal.DigitsSize, Is.EqualTo(UiSizes.MinTimerDigits));
            Assert.That(normal.BarOutline, Is.False);

            var warning = TimerLook.For(true, UiSizes.MinTimerDigits);
            Assert.That(warning.DigitsBold, Is.True, "굵게");
            Assert.That(warning.DigitsSize, Is.EqualTo(UiSizes.MinTimerDigits + TimerLook.DigitsStep), "한 단계 크게");
            Assert.That(warning.BarOutline, Is.True, "막대 테두리");

            Assert.That(TimerLook.For(true, UiSizes.TimerDigits).DigitsSize, Is.EqualTo(UiSizes.TimerDigits + TimerLook.DigitsStep), "넓은 칸도 한 단계");
        }

        [Test]
        public void T1_TimerLook_IsSteady_NoBlink()
        {
            // 모양은 경고 상태 하나로만 정해진다(시간에 따라 켜졌다 꺼지지 않는다).
            var first = TimerLook.For(true, UiSizes.MinTimerDigits);
            for (var i = 0; i < 10; i++)
            {
                var again = TimerLook.For(true, UiSizes.MinTimerDigits);
                Assert.That(again.DigitsBold, Is.EqualTo(first.DigitsBold));
                Assert.That(again.DigitsSize, Is.EqualTo(first.DigitsSize));
                Assert.That(again.BarOutline, Is.EqualTo(first.BarOutline));
            }
        }

        [Test]
        public void T1_Screen_NarrowPortrait_WarningMakesDigitsBoldBiggerAndOutlinesBar()
        {
            var h = Harness.Playing();
            var go = NewScreen(h, out var screen);
            try
            {
                var metrics = new ScreenMetrics(360f, 640f, keyboard: 260f);
                screen.ShowForTests(metrics);
                Assert.That(screen.CurrentLayout.TimerCaptionVisible, Is.False, "좁은 세로: 문구 없음 — 그래서 모양이 필요하다");
                var digits = screen.TimerDigitsForTests;
                Assert.That(digits.fontStyle, Is.EqualTo(FontStyles.Normal), "보통 때 숫자는 보통 굵기");
                var normalSize = digits.fontSize;
                Assert.That(normalSize, Is.GreaterThanOrEqualTo(UiSizes.MinTimerDigits));
                Assert.That(screen.TimerOutlineShownForTests, Is.False);

                h.Engine.AutoAnswerTicks = false;
                h.Enqueue(Wire.Response(Wire.Timer(0, 5000), Wire.Warning(0, 5000)));
                h.Session.Update(0.1f);
                Assert.That(h.View.TimeRunningLow, Is.True);

                screen.ShowForTests(metrics);
                Assert.That(digits.fontStyle, Is.EqualTo(FontStyles.Bold), "경고: 굵게");
                Assert.That(digits.fontSize, Is.EqualTo(normalSize + TimerLook.DigitsStep).Within(Eps), "경고: 한 단계 크게");
                Assert.That(screen.TimerOutlineShownForTests, Is.True, "경고: 막대 테두리");

                // 다시 그려도 같은 모양(깜빡이지 않는다).
                screen.ShowForTests(metrics);
                Assert.That(digits.fontStyle, Is.EqualTo(FontStyles.Bold));
                Assert.That(screen.TimerOutlineShownForTests, Is.True);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        // ───────────────────────── #2 '모르겠어요' 자리 ─────────────────────────

        private static IEnumerable<TestCaseData> NarrowScreens()
        {
            foreach (var w in new[] { 360f, 392f, 411f })
            {
                foreach (var kb in new[] { 0f, 200f, 240f, 260f, 270f, 280f, 300f, 320f, 340f })
                {
                    var h = w < 400f ? 640f : 891f;
                    yield return new TestCaseData(w, h, kb).SetName($"T2_SameSlot_{w}x{h}_kb{kb}");
                }
            }
        }

        [TestCaseSource(nameof(NarrowScreens))]
        public void T2_GiveUpSlot_SameWithAndWithoutNotice(float w, float h, float kb)
        {
            var screen = new ScreenMetrics(w, h, keyboard: kb);
            var none = Compute(screen);
            var variants = new[]
            {
                ("두 줄 안내", Compute(screen, PlainNotice)),
                ("첫 글자 거절 안내", Compute(screen, WrongStartNotice, true)),
                ("세 줄 안내", Compute(screen, LongNotice)),
                ("긴 이름 + 첫 글자 거절 안내", Compute(screen, WrongStartNotice, true, 300f, x => x >= 300f ? 1 : 2)),
            };

            Assert.That(none.NarrowPortrait, Is.True);
            foreach (var (name, l) in variants)
            {
                var context = $"{w}x{h} kb{kb} {name}";
                Assert.That(l.GiveUpInInputRow, Is.EqualTo(none.GiveUpInInputRow), context + " 입력 줄/남은 시간 옆이 안내 유무로 바뀌지 않는다");
                Assert.That(l.GiveUp.IsEmpty, Is.False, context);
                if (none.GiveUpInInputRow)
                {
                    Assert.That(l.GiveUp, Is.EqualTo(none.GiveUp), context + " 입력 줄 안 같은 자리");
                }
                else
                {
                    Assert.That(l.GiveUp.X, Is.EqualTo(none.GiveUp.X).Within(Eps), context + " 남은 시간 옆 같은 열");
                    Assert.That(l.GiveUp.Width, Is.EqualTo(none.GiveUp.Width).Within(Eps), context);
                    Assert.That(l.GiveUp.Height, Is.EqualTo(none.GiveUp.Height).Within(Eps), context);
                    Assert.That(l.Timer.X, Is.EqualTo(l.GiveUp.X).Within(Eps), context + " 남은 시간과 한 열");
                }

                var boxes = ScreenLayoutTests.VisibleBoxes(l, true);
                ScreenLayoutTests.AssertNoOverlap(boxes, context);
            }
        }

        [TestCase(300f)]
        [TestCase(320f)]
        public void T2_Narrow360_HighKeyboard_AlwaysInInputRow(float kb)
        {
            var screen = new ScreenMetrics(360f, 640f, keyboard: kb);
            foreach (var l in new[] { Compute(screen), Compute(screen, PlainNotice), Compute(screen, WrongStartNotice, true) })
            {
                Assert.That(l.GiveUpInInputRow, Is.True, "kb" + kb);
                Assert.That(l.Input.Contains(l.GiveUp), Is.True);
            }
        }

        [Test]
        public void T2_Narrow360_LowKeyboard_BesideTimerEvenWithNotice()
        {
            var screen = new ScreenMetrics(360f, 640f, keyboard: 260f);
            foreach (var l in new[] { Compute(screen), Compute(screen, PlainNotice), Compute(screen, WrongStartNotice, true) })
            {
                Assert.That(l.GiveUpInInputRow, Is.False);
                Assert.That(l.InputField.Width, Is.GreaterThanOrEqualTo(BattleLayout.MinInputFieldWidth - Eps), "입력 글자 4자 이상");
            }
        }

        [Test]
        public void T2_Screen_Narrow88Field_ShowsEndOfTypedText()
        {
            var h = Harness.Playing();
            var go = NewScreen(h, out var screen);
            try
            {
                screen.ShowForTests(new ScreenMetrics(360f, 640f, keyboard: 320f));
                var l = screen.CurrentLayout;
                Assert.That(l.GiveUpInInputRow, Is.True);
                Assert.That(l.InputField.Width, Is.LessThan(BattleLayout.MinInputFieldWidth), "입력창 " + l.InputField);
                Assert.That(screen.InputKeepsEndForTests, Is.True);

                // 화면 크기는 그대로(돌리지 않음) — 입력창 지키기(InputTextKeeper)가 회전으로 보지 않게 지금 화면 크기를 쓴다.
                var sw = Screen.width;
                var sh = Screen.height;
                screen.FrameForTests(sw, sh, 0.016f);
                screen.EditInputForTests("기차놀이터", sw, sh);
                screen.FrameForTests(sw, sh, 0.016f);
                Assert.That(screen.InputShowsEndForTests, Is.True, "넘치면 글자 끝(커서 쪽)을 보인다");

                screen.EditInputForTests("차", sw, sh);
                screen.FrameForTests(sw, sh, 0.016f);
                Assert.That(screen.InputShowsEndForTests, Is.False, "넘치지 않으면 왼쪽부터");

                // 넓은 입력창(키보드 낮음 — '모르겠어요'가 남은 시간 옆)은 늘 왼쪽 맞춤.
                screen.EditInputForTests("기차놀이터", sw, sh);
                screen.FrameForTests(sw, sh, 0.016f);
                screen.ShowForTests(new ScreenMetrics(360f, 640f, keyboard: 260f));
                Assert.That(screen.InputKeepsEndForTests, Is.False);
                Assert.That(screen.InputShowsEndForTests, Is.False);
                Assert.That(screen.InputTextForTests, Is.EqualTo("기차놀이터"), "글자는 그대로");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        // ───────────────────────── #3 세로 고정 대기 최대 2초 ─────────────────────────

        [Test]
        public void T3_Wait_RequestedButLandscape_PendingAtMostTwoSeconds()
        {
            var wait = new PortraitLockWait();
            wait.Observe(ScreenShape.Landscape);
            Assert.That(wait.Pending, Is.False, "요청 전");

            wait.SetRequested(true);
            Assert.That(wait.LockRequested, Is.True);
            Assert.That(wait.IsPortrait, Is.False, "요청했다고 세로인 것은 아니다");
            Assert.That(wait.Pending, Is.True);

            Assert.That(wait.Advance(1.0f), Is.False);
            Assert.That(wait.Advance(0.99f), Is.False);
            Assert.That(wait.Pending, Is.True, "1.99초");
            Assert.That(wait.Advance(0.02f), Is.True, "2초 — 배치를 다시 해야 한다");
            Assert.That(wait.Pending, Is.False, "2초 뒤에는 대기 배치를 쓰지 않는다");
            Assert.That(wait.LockRequested, Is.True, "고정 요청은 그대로");
            Assert.That(wait.Advance(5f), Is.False, "더 지나도 바뀌지 않는다");
        }

        [Test]
        public void T3_Wait_PortraitResets_AndReleaseEnds()
        {
            var wait = new PortraitLockWait();
            wait.SetRequested(true);
            wait.Observe(ScreenShape.Landscape);
            wait.Advance(1.5f);
            wait.Observe(ScreenShape.Portrait);
            Assert.That(wait.IsPortrait, Is.True);
            Assert.That(wait.Pending, Is.False, "세로가 됐다");
            Assert.That(wait.WaitedSeconds, Is.EqualTo(0f));

            wait.Observe(ScreenShape.Landscape);
            Assert.That(wait.Pending, Is.True, "다시 가로 → 또 최대 2초 기다린다");

            wait.SetRequested(false);
            Assert.That(wait.Pending, Is.False, "고정을 풀면 대기도 끝");
        }

        [Test]
        public void T3_Layout_AfterWait_ShowsRotatePromptWithCloseKeyboard()
        {
            var screen = new ScreenMetrics(640f, 360f, keyboard: 180f);
            var pending = Compute(screen, awaiting: true);
            Assert.That(pending.Arrangement, Is.EqualTo(BattleArrangement.PortraitPending));
            Assert.That(pending.PromptVisible, Is.False);

            var after = Compute(screen, awaiting: false);
            Assert.That(after.Arrangement, Is.EqualTo(BattleArrangement.RotatePrompt));
            Assert.That(after.PromptVisible, Is.True);
            Assert.That(after.PromptMessage.Height, Is.GreaterThanOrEqualTo(BattleLayout.PromptMessageLine - Eps), "\"화면을 세로로 돌려 주세요\"");
            Assert.That(after.PromptButton.IsEmpty, Is.False, "\"키보드 닫기\"");
            Assert.That(after.Timer.IsEmpty, Is.False, "남은 시간은 옆에");
            Assert.That(after.AcceptsSubmit, Is.False);
        }

        [Test]
        public void T3_Screen_LockNotHonored_SwitchesToRotatePromptAfterTwoSeconds()
        {
            var h = Harness.Playing();
            var go = NewScreen(h, out var screen);
            try
            {
                var landscape = new ScreenMetrics(640f, 360f, keyboard: 180f);
                screen.RequestPortraitLockForTests(true);
                screen.ShowForTests(landscape);
                Assert.That(screen.CurrentLayout.Arrangement, Is.EqualTo(BattleArrangement.PortraitPending), "고정 요청 직후");
                Assert.That(screen.PortraitWaitForTests.LockRequested, Is.True);
                Assert.That(screen.PortraitWaitForTests.IsPortrait, Is.False);

                screen.AdvanceOrientationForTests(1.0f);
                screen.ShowForTests(landscape);
                Assert.That(screen.CurrentLayout.Arrangement, Is.EqualTo(BattleArrangement.PortraitPending), "1초");

                screen.AdvanceOrientationForTests(1.0f);
                screen.ShowForTests(landscape);
                Assert.That(screen.CurrentLayout.Arrangement, Is.EqualTo(BattleArrangement.RotatePrompt), "2초 뒤에도 가로 → 회전 안내");
                Assert.That(screen.PromptForTests.gameObject.activeSelf, Is.True);
                Assert.That(screen.PromptMessageForTests, Is.EqualTo(GameText.RotateToPortrait));
                Assert.That(screen.PromptCloseKeyboardShownForTests, Is.True, "키보드 닫기");

                screen.ShowForTests(new ScreenMetrics(360f, 640f, keyboard: 260f));
                Assert.That(screen.CurrentLayout.Arrangement, Is.EqualTo(BattleArrangement.Portrait));
                Assert.That(screen.PortraitWaitForTests.IsPortrait, Is.True, "실제로 세로");
                Assert.That(screen.PromptForTests.gameObject.activeSelf, Is.False);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        // ───────────────────────── #4 6dp 모자람 ─────────────────────────

        [Test]
        public void T4_Layout_SixShort_GapsFirstThenNoticePaddingOnly()
        {
            var screen = new ScreenMetrics(360f, 640f, keyboard: 320f);
            var l = Compute(screen, WrongStartNotice, true, 300f, x => x >= 300f ? 1 : 2);
            Assert.That(l.GiveUpInInputRow, Is.True);
            Assert.That(l.NoticeCompact, Is.False, "글자는 판 안에 온전하다");

            // 모자란 6dp: 안내 ↔ 단어 카드 사이 여백 6 → 2(4dp), 남는 2dp는 안내 판 안쪽 여백에서.
            Assert.That(l.WordPanel.Y - l.Notice.Top, Is.EqualTo(BattleLayout.MinCellGap).Within(Eps), "칸 사이 여백에서 먼저");
            Assert.That(l.NoticePaddingTrimmed, Is.EqualTo(2f).Within(Eps), "남는 것은 판 안쪽 여백");
            Assert.That(l.Notice.Height, Is.EqualTo(WrongStartNotice - 2f).Within(Eps));
            Assert.That(l.WordPanel.Top, Is.LessThanOrEqualTo(screen.Safe.Top - BattleLayout.PortraitTopMargin + Eps));
            Assert.That(l.Notice.Y, Is.GreaterThanOrEqualTo(l.Input.Top - Eps));
            ScreenLayoutTests.AssertNoOverlap(ScreenLayoutTests.VisibleBoxes(l, true), "360x640 kb320");
        }

        [Test]
        public void T4_Layout_TrimNeverExceedsNoticePadding()
        {
            for (var kb = 250f; kb <= 360f; kb += 1f)
            {
                var l = Compute(new ScreenMetrics(360f, 640f, keyboard: kb), WrongStartNotice, true, 300f, x => x >= 300f ? 1 : 2);
                Assert.That(l.NoticePaddingTrimmed, Is.LessThanOrEqualTo(2 * BattleLayout.NoticePaddingY + Eps), "kb" + kb);
                if (l.NoticePaddingTrimmed > 0f)
                {
                    Assert.That(l.NoticeCompact, Is.False, "kb" + kb);
                }
            }
        }

        [Test]
        public void T4_Screen_PaddingTrimmed_MessageLastLineAndChipGlyphsIntact()
        {
            var h = Harness.Playing(startWord: "기차", nextChars: new[] { "차" });
            h.Enqueue(Wire.Response(Wire.Timer(0, 12000), Wire.Rejected(0, RejectReason.WrongStartChar, "사과")));
            h.Session.Submit("사과");
            var go = NewScreen(h, out var screen);
            try
            {
                var checkedCount = 0;
                for (var kb = 262f; kb <= 360f; kb += 1f)
                {
                    screen.ShowForTests(new ScreenMetrics(360f, 640f, keyboard: kb));
                    var l = screen.CurrentLayout;
                    if (l.NoticePaddingTrimmed <= 0f || l.NoticeCompact)
                    {
                        continue;
                    }

                    checkedCount++;
                    var context = "kb" + kb + " trimmed " + l.NoticePaddingTrimmed;
                    var root = screen.RootForTests;
                    var panel = OnRoot(root, screen.NoticePanelForTests);

                    var messageLabel = screen.NoticeMessageLabelForTests;
                    Assert.That(messageLabel.fontSize, Is.EqualTo(UiSizes.Notice), context + " 문구 글자 크기 그대로");
                    var message = OnRoot(root, screen.NoticeMessageForTests);
                    AssertWithin(panel, message, context + " 문구(마지막 줄까지)");
                    Assert.That(message.Height, Is.GreaterThanOrEqualTo(Ui.PreferredHeight(messageLabel, message.Width) - 0.5f), context + " 문구 칸이 모든 줄을 담는다");

                    Assert.That(screen.NoticeCharsForTests.gameObject.activeInHierarchy, Is.True, context + " 칩");
                    foreach (var chip in screen.NoticeChipLabelsForTests)
                    {
                        if (!chip.transform.parent.gameObject.activeSelf)
                        {
                            continue;
                        }

                        Assert.That(chip.fontSize, Is.GreaterThanOrEqualTo(UiSizes.MinCoreWord), context + " 칩 글자 크기");
                        AssertWithin(panel, OnRoot(root, (RectTransform)chip.transform.parent), context + " 칩");
                    }
                }

                Assert.That(checkedCount, Is.GreaterThan(0), "안쪽 여백만 줄이는 경우가 시험 범위에 있다");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
