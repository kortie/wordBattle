// 화면 배치(순수 함수) 시험 — ADR-0028 §2~§5, architecture.md §9.6.
// 세로 360×640·475×751·600×960·800×1280dp, 가로 640×360·751×475·960×600·1280×800dp에서
// 키보드 있음/없음 × 연출 있음/없음 × 안내 높이 × 단어 줄 수를 모두 돌려 본다.
// 확인: 칸끼리 겹치지 않음(예외 없음 — 자리가 모자라면 덜 중요한 줄을 접는다. 회전 안내·연출이 입력 줄 자리를 쓸 때는 입력 줄이 숨는다),
//       입력 줄은 키보드 바로 위, 최소 크기, 96dp 규칙, 안전 영역 안, 640×360 키보드는 회전 안내.
// 기기 점검(2026-12-04, 갤럭시 폴드 바깥 화면) 회귀: 세로 475×751 키보드 382dp, 가로 751×475 키보드 + 첫 글자 거절 안내, 설정 1쪽 360×640.
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using WordChainBattle.Visual;

namespace WordChainBattle.Game.Tests
{
    [TestFixture]
    public sealed class ScreenLayoutTests
    {
        private const float Eps = 0.01f;

        /// <summary>세로 기준 화면과 그 화면의 가정 키보드 높이(dp).</summary>
        internal static readonly (float W, float H, float Keyboard)[] PortraitScreens =
        {
            (360f, 640f, 260f),
            (475f, 751f, 290f),
            (600f, 960f, 320f),
            (800f, 1280f, 350f),
        };

        /// <summary>가로 기준 화면. 키보드는 화면 높이의 절반(실기기 가로 비율).</summary>
        internal static readonly (float W, float H, float Keyboard)[] LandscapeScreens =
        {
            (640f, 360f, 180f),
            (751f, 475f, 237.5f),
            (960f, 600f, 300f),
            (1280f, 800f, 400f),
        };

        private static readonly float[] NoticeHeights = { 0f, 120f, 198f };

        internal static IEnumerable<ScreenMetrics> AllScreens(bool withKeyboard)
        {
            foreach (var s in PortraitScreens.Concat(LandscapeScreens))
            {
                yield return new ScreenMetrics(s.W, s.H, keyboard: withKeyboard ? s.Keyboard : 0f);
            }
        }

        private static IEnumerable<TestCaseData> BattleCases()
        {
            foreach (var s in PortraitScreens.Concat(LandscapeScreens))
            {
                foreach (var keyboard in new[] { false, true })
                {
                    foreach (var presenting in new[] { false, true })
                    {
                        foreach (var dialog in new[] { false, true })
                        {
                            foreach (var notice in NoticeHeights)
                            {
                                foreach (var lines in s.W < s.H ? new[] { 1, 2 } : new[] { 1 })
                                {
                                    var name = $"Battle_{s.W}x{s.H}_kb{(keyboard ? 1 : 0)}_pres{(presenting ? 1 : 0)}_dlg{(dialog ? 1 : 0)}_n{notice}_l{lines}";
                                    yield return new TestCaseData(s.W, s.H, keyboard ? s.Keyboard : 0f, presenting, dialog, notice, lines).SetName(name);
                                }
                            }
                        }
                    }
                }
            }
        }

        private static BattleLayout Battle(ScreenMetrics screen, bool presenting = false, bool dialog = false, float notice = 0f, int lines = 1)
        {
            return BattleLayout.Compute(new BattleLayoutRequest
            {
                Screen = screen,
                Presenting = presenting,
                DialogOpen = dialog,
                NoticeHeight = notice,
                WordLines = lines,
            });
        }

        /// <summary>보이는 칸들(겹침 검사용). 단어 칸 안에 놓인 글(차례·단어·첫 글자)은 단어 칸 하나로 센다.</summary>
        internal static List<(string Name, LayoutBox Box)> VisibleBoxes(BattleLayout l, bool includeTimer)
        {
            var list = new List<(string, LayoutBox)>();
            if (l.TopBarVisible)
            {
                list.Add(("Forfeit", l.Forfeit));
            }

            if (l.BadgesVisible)
            {
                list.Add(("Badge0", l.Badge0));
                list.Add(("Badge1", l.Badge1));
            }

            if (l.StageVisible)
            {
                list.Add(("Stage", l.Stage));
            }

            if (l.WordVisible)
            {
                list.Add(("Word", l.WordPanel));
            }

            if (!l.Turn.IsEmpty && !(l.WordVisible && l.WordPanel.Contains(l.Turn)))
            {
                list.Add(("Turn", l.Turn));
            }

            if (!l.NextPanel.IsEmpty)
            {
                list.Add(("NextPanel", l.NextPanel));
            }
            else if (!l.NextChars.IsEmpty && !(l.WordVisible && l.WordPanel.Contains(l.NextChars)))
            {
                list.Add(("NextChars", l.NextChars));
            }

            if (includeTimer && !l.Timer.IsEmpty)
            {
                list.Add(("Timer", l.Timer));
            }

            if (l.NoticeVisible)
            {
                list.Add(("Notice", l.Notice));
            }

            if (!l.GiveUp.IsEmpty && !l.Input.Contains(l.GiveUp))
            {
                list.Add(("GiveUp", l.GiveUp));
            }

            if (l.PromptVisible)
            {
                list.Add(("Prompt", l.Prompt));
            }
            else if (!l.InputCovered)
            {
                list.Add(("Input", l.Input));
            }

            return list;
        }

        internal static void AssertNoOverlap(IList<(string Name, LayoutBox Box)> boxes, string context)
        {
            for (var i = 0; i < boxes.Count; i++)
            {
                for (var j = i + 1; j < boxes.Count; j++)
                {
                    Assert.That(boxes[i].Box.Overlaps(boxes[j].Box), Is.False,
                        $"{context}: {boxes[i].Name} {boxes[i].Box} ↔ {boxes[j].Name} {boxes[j].Box}");
                }
            }
        }

        internal static void AssertInside(LayoutBox outer, LayoutBox inner, string context)
        {
            if (inner.IsEmpty)
            {
                return; // 숨긴 칸
            }

            Assert.That(inner.X, Is.GreaterThanOrEqualTo(outer.X - Eps), context + " 왼쪽 " + inner);
            Assert.That(inner.Y, Is.GreaterThanOrEqualTo(outer.Y - Eps), context + " 아래 " + inner);
            Assert.That(inner.Right, Is.LessThanOrEqualTo(outer.Right + Eps), context + " 오른쪽 " + inner);
            Assert.That(inner.Top, Is.LessThanOrEqualTo(outer.Top + Eps), context + " 위 " + inner);
        }

        // ───────────────────────── 대결 화면 ─────────────────────────

        [TestCaseSource(nameof(BattleCases))]
        public void Battle_BoxesDoNotOverlapAndStayInsideTheSafeArea(float w, float h, float keyboard, bool presenting, bool dialog, float notice, int lines)
        {
            var screen = new ScreenMetrics(w, h, keyboard: keyboard);
            var l = Battle(screen, presenting, dialog, notice, lines);
            var context = $"{w}x{h} kb{keyboard} pres{presenting} dlg{dialog} n{notice} l{lines} → {l.Arrangement}";

            // 확인 창이 뜨면 남은 시간 칸은 위 오른쪽으로 옮겨 다른 칸 위에 뜬다(창의 덮개가 나머지를 가린다).
            var timerChecked = !dialog;
            var boxes = VisibleBoxes(l, timerChecked);
            AssertNoOverlap(boxes, context);
            foreach (var (name, box) in boxes)
            {
                AssertInside(screen.Safe, box, context + " " + name);
            }

            AssertInside(screen.Safe, l.Timer, context + " Timer");
        }

        [TestCaseSource(nameof(BattleCases))]
        public void Battle_MinimumSizesAndStageRule(float w, float h, float keyboard, bool presenting, bool dialog, float notice, int lines)
        {
            var screen = new ScreenMetrics(w, h, keyboard: keyboard);
            var l = Battle(screen, presenting, dialog, notice, lines);
            var context = $"{w}x{h} kb{keyboard} pres{presenting} → {l.Arrangement}";

            // 입력 줄: 대결 버튼 최소 64dp, 키보드가 있으면 키보드 바로 위(8dp), 없으면 안전 영역 안.
            Assert.That(l.Input.Height, Is.GreaterThanOrEqualTo(UiSizes.MinBattleButton), context);
            if (screen.KeyboardOpen)
            {
                Assert.That(l.Input.Y, Is.EqualTo(screen.UsableBottom + BattleLayout.TouchGap).Within(Eps), context + " 키보드 바로 위");
            }
            else
            {
                Assert.That(l.Input.Y, Is.GreaterThanOrEqualTo(screen.Safe.Y), context);
            }

            // 남은 시간은 입력 중에는 늘 보인다(좁은 칸 176dp 이상, 숫자 40dp가 들어갈 높이). 연출 중에는 숨긴다(기기 점검 G).
            if (presenting)
            {
                Assert.That(l.Timer.IsEmpty, Is.True, context + " 연출 중 남은 시간 숨김");
            }
            else
            {
                // 좁은 세로(ADR-0036)는 설명 글 없이 색·숫자·막대만 — 칸은 CompactTimerWidth 이상.
                var minTimerW = l.TimerCaptionVisible ? BattleLayout.NarrowTimerWidth : BattleLayout.CompactTimerWidth;
                Assert.That(l.Timer.Width, Is.GreaterThanOrEqualTo(minTimerW - Eps), context + " Timer " + l.Timer);
                Assert.That(l.Timer.Height, Is.GreaterThanOrEqualTo(UiSizes.MinTimerDigits * 1.5f), context + " Timer " + l.Timer);
            }

            if (l.TopBarVisible)
            {
                Assert.That(l.Forfeit.Height, Is.GreaterThanOrEqualTo(UiSizes.MinTouch), context);
                Assert.That(l.Badge0.Width, Is.GreaterThan(60f), context + " 배지");
                Assert.That(l.Badge1.Width, Is.EqualTo(l.Badge0.Width).Within(Eps), context + " 두 배지는 같은 폭");
            }

            // 96dp 규칙: 보이는 무대는 96dp 이상. 연출 중에는 무대를 펼친다.
            if (l.StageVisible)
            {
                Assert.That(l.Stage.Height, Is.GreaterThanOrEqualTo(BattleLayout.StageMinHeight - Eps), context + " Stage " + l.Stage);
            }

            if (presenting)
            {
                Assert.That(l.StageVisible && l.StageExpanded, Is.True, context + " 연출 중 무대 펼침");
                Assert.That(l.Stage.Height, Is.GreaterThanOrEqualTo(BattleLayout.StagePresentMin - Eps), context + " 연출 무대 " + l.Stage);
                Assert.That(l.PromptVisible, Is.False, context + " 연출 중에는 회전 안내로 가리지 않는다");
                Assert.That(l.WordVisible, Is.False, context);
                Assert.That(l.NextChars.IsEmpty, Is.True, context + " 연출 중 첫 글자 칸 숨김(무대 위에 뜨지 않게 — 기기 점검 D)");
                Assert.That(l.NoticeVisible, Is.EqualTo(notice > 0f), context + " 연출 중에도 안내는 보인다(kid-safety #9)");
            }
            else if (l.Arrangement != BattleArrangement.RotatePrompt)
            {
                // 누구 차례인지·허용 첫 글자는 늘 보인다(겹침 없이).
                Assert.That(l.Turn.IsEmpty, Is.False, context + " 차례 글");
                Assert.That(l.Turn.Height, Is.GreaterThanOrEqualTo(BattleLayout.TurnStrip - Eps), context + " 차례 글 24dp 한 줄");
                Assert.That(l.NextChars.IsEmpty, Is.False, context + " 첫 글자");
                if (!l.Word.IsEmpty)
                {
                    Assert.That(l.WordPanel.Contains(l.Word), Is.True, context + " 단어 글 칸은 단어 칸 안");
                    Assert.That(l.Word.Overlaps(l.Turn), Is.False, context + " 단어와 차례 글");
                }
            }
        }

        [Test]
        public void Battle_PortraitBaseline360x640_HasEverythingWithoutKeyboard()
        {
            var l = Battle(new ScreenMetrics(360f, 640f));
            Assert.That(l.Arrangement, Is.EqualTo(BattleArrangement.Portrait));
            Assert.That(l.TopBarVisible, Is.True);
            Assert.That(l.StageVisible, Is.True);
            Assert.That(l.Word.IsEmpty, Is.False, "넉넉하면 단어를 접지 않는다");

            // ADR-0028 §4 순서: 위 줄 → 무대 → 단어 카드 → 첫 글자·남은 시간 → 안내 → 입력 줄(아래).
            Assert.That(l.TopBar.Y, Is.GreaterThanOrEqualTo(l.Stage.Top));
            Assert.That(l.Stage.Y, Is.GreaterThanOrEqualTo(l.WordPanel.Top));
            Assert.That(l.WordPanel.Y, Is.GreaterThanOrEqualTo(l.NextPanel.Top));
            Assert.That(l.NextPanel.Y, Is.GreaterThanOrEqualTo(l.Notice.Top));
            Assert.That(l.Notice.Y, Is.GreaterThanOrEqualTo(l.Input.Top));
            // 남은 시간은 첫 글자와 같은 줄(④) 띠 안에 있다. 좁은 세로는 그 띠에서 '모르겠어요' 위에 쌓인다(ADR-0036).
            Assert.That(l.Timer.Y, Is.GreaterThanOrEqualTo(l.NextPanel.Y - Eps), "남은 시간은 첫 글자와 같은 줄");
            Assert.That(l.Timer.Top, Is.LessThanOrEqualTo(l.NextPanel.Top + Eps), "남은 시간은 첫 글자와 같은 줄");
        }

        [Test]
        public void Battle_PortraitWithKeyboard_CollapsesSmallStageAndExpandsItForHits()
        {
            var typing = Battle(new ScreenMetrics(360f, 640f, keyboard: 260f), notice: 120f);
            Assert.That(typing.StageVisible, Is.False, "키보드 위가 좁으면 무대(96dp 미만)를 접는다");
            Assert.That(typing.WordVisible, Is.True);

            var hit = Battle(new ScreenMetrics(360f, 640f, keyboard: 260f), presenting: true, notice: 120f);
            Assert.That(hit.StageVisible, Is.True);
            Assert.That(hit.StageExpanded, Is.True);
            Assert.That(hit.Stage.Height, Is.GreaterThanOrEqualTo(BattleLayout.StagePresentMin));
        }

        [Test]
        public void Battle_Landscape640x360WithKeyboard_AsksToRotate()
        {
            var screen = new ScreenMetrics(640f, 360f, keyboard: 180f);
            var l = Battle(screen, notice: 120f);
            Assert.That(l.Arrangement, Is.EqualTo(BattleArrangement.RotatePrompt));
            Assert.That(l.PromptVisible, Is.True);
            Assert.That(l.Prompt.Contains(l.Input), Is.True, "입력 줄은 자리를 지키고(초점·키보드 유지) 안내가 통째로 덮는다");
            Assert.That(l.Prompt.Overlaps(l.Timer), Is.False, "남은 시간은 안내 옆에 보인다(시간은 계속 흐른다)");
            Assert.That(GameText.RotateToPortrait, Is.EqualTo("화면을 세로로 돌려 주세요"));

            // 안내 카드 안: 차례 글 → 문구 → 키보드 닫기 버튼(kid-safety #4·#5). 상대 좌표.
            var card = new LayoutBox(0f, 0f, l.Prompt.Width, l.Prompt.Height);
            foreach (var (name, box) in new[] { ("Turn", l.PromptTurn), ("Message", l.PromptMessage), ("Button", l.PromptButton) })
            {
                Assert.That(box.IsEmpty, Is.False, name);
                Assert.That(card.Contains(box), Is.True, name + " " + box + " in " + card);
            }

            Assert.That(l.PromptTurn.Overlaps(l.PromptMessage), Is.False);
            Assert.That(l.PromptMessage.Overlaps(l.PromptButton), Is.False);
            Assert.That(l.PromptTurn.Overlaps(l.PromptButton), Is.False);
            Assert.That(l.PromptButton.Height, Is.GreaterThanOrEqualTo(UiSizes.MinTouch), "키보드 닫기 버튼은 누르기 쉬운 크기");
            Assert.That(l.PromptMessage.Height, Is.GreaterThanOrEqualTo((float)System.Math.Ceiling(UiSizes.Notice * 1.5f)), "문구 한 줄 이상");
            Assert.That(GameText.CloseKeyboardButton, Is.EqualTo("키보드 닫기"));

            var hit = Battle(screen, presenting: true);
            Assert.That(hit.PromptVisible, Is.False, "타격 연출은 가림 없이 보인다");
            Assert.That(hit.StageVisible, Is.True);
        }

        [Test]
        public void Battle_LongNoticeIsCappedSoTheTurnStaysVisible()
        {
            foreach (var screen in new[] { new ScreenMetrics(360f, 640f, keyboard: 260f), new ScreenMetrics(640f, 360f), new ScreenMetrics(751f, 475f, keyboard: 237.5f) })
            {
                var l = Battle(screen, notice: 400f);
                var context = screen + " " + l.Arrangement;
                Assert.That(l.Notice.Height, Is.LessThan(400f), context + " 안내 칸은 줄어든다(화면이 덜 중요한 줄을 접는다)");
                Assert.That(l.Notice.Height, Is.GreaterThanOrEqualTo(BattleLayout.CompactNoticeMin), context + " 그래도 안내 한 줄 이상");
                Assert.That(l.Turn.IsEmpty, Is.False, context + " 차례 글");
                Assert.That(l.Turn.Overlaps(l.Notice), Is.False, context);
                Assert.That(l.Timer.Overlaps(l.Notice), Is.False, context + " 남은 시간은 가리지 않는다");
            }
        }

        [Test]
        public void Battle_FoldOuterLandscapeWithKeyboard_UsesTheKeyboardArrangement()
        {
            // 실기기에서 확인한 가로 키보드 배치(약 751×475dp, 키보드 = 화면 절반).
            var l = Battle(new ScreenMetrics(751f, 475f, keyboard: 237.5f), notice: 120f);
            Assert.That(l.Arrangement, Is.EqualTo(BattleArrangement.LandscapeKeyboard));
            Assert.That(l.TopBarVisible, Is.False);
            Assert.That(l.Turn.Y, Is.GreaterThanOrEqualTo(l.Timer.Top - Eps), "오른쪽 열: 차례 글 아래에 남은 시간");
            Assert.That(l.Turn.X, Is.GreaterThanOrEqualTo(l.Notice.Right), "차례 글은 안내 오른쪽");
            Assert.That(l.NextChars.IsEmpty, Is.False, "첫 글자 칸은 남는다");
            Assert.That(l.Notice.Y, Is.EqualTo(l.Input.Top + BattleLayout.TouchGap).Within(Eps), "안내는 입력 줄 바로 위");

            var plain = Battle(new ScreenMetrics(751f, 475f, keyboard: 237.5f));
            Assert.That(plain.WordVisible, Is.True, "안내가 없으면 단어 칸");
            Assert.That(plain.Word.IsEmpty, Is.False);
        }

        [Test]
        public void Battle_LandscapeWithoutKeyboard_KeepsTheCurrentArrangement()
        {
            foreach (var s in LandscapeScreens)
            {
                var l = Battle(new ScreenMetrics(s.W, s.H), notice: 120f);
                var context = s.W + "x" + s.H;
                Assert.That(l.Arrangement, Is.EqualTo(BattleArrangement.Landscape), context);
                Assert.That(l.Notice.Y, Is.GreaterThanOrEqualTo(l.Input.Top), context + " 안내는 입력 줄 위");
                Assert.That(l.WordPanel.Y, Is.GreaterThanOrEqualTo(l.Notice.Top - Eps), context + " 단어 줄은 안내 위");
            }

            var big = Battle(new ScreenMetrics(1280f, 800f));
            Assert.That(big.TopBarVisible, Is.True);
            Assert.That(big.Input.Height, Is.EqualTo(BattleLayout.LandscapeInputRow));
            Assert.That(big.Timer.Width, Is.EqualTo(BattleLayout.WideTimerWidth), "넓은 화면은 넓은 남은 시간 칸");
            Assert.That(big.Timer.Y, Is.EqualTo(big.TopBar.Y).Within(Eps), "가로에서 남은 시간은 위 줄 오른쪽");
        }

        [Test]
        public void Battle_SafeAreaInsetsAreRespected()
        {
            // 카메라 구멍·제스처 막대(위 24dp, 아래 16dp, 가로는 왼쪽 32dp).
            var portrait = new ScreenMetrics(360f, 640f, 0f, 16f, 0f, 24f);
            var landscape = new ScreenMetrics(751f, 475f, 32f, 0f, 0f, 0f);
            foreach (var screen in new[] { portrait, landscape })
            {
                var l = Battle(screen, notice: 120f);
                foreach (var (name, box) in VisibleBoxes(l, true))
                {
                    AssertInside(screen.Safe, box, screen + " " + name);
                }
            }
        }

        [Test]
        public void Battle_SameInputGivesTheSameLayout()
        {
            var a = Battle(new ScreenMetrics(475f, 751f, keyboard: 290f), notice: 120f, lines: 2);
            var b = Battle(new ScreenMetrics(475f, 751f, keyboard: 290f), notice: 120f, lines: 2);
            Assert.That(b.Input, Is.EqualTo(a.Input));
            Assert.That(b.WordPanel, Is.EqualTo(a.WordPanel));
            Assert.That(b.Stage, Is.EqualTo(a.Stage));
            Assert.That(b.Timer, Is.EqualTo(a.Timer));
        }

        [Test]
        public void TimerLayout_CaptionAndDigitsDoNotOverlap()
        {
            foreach (var (w, h) in new[] { (176f, 84f), (176f, 96f), (320f, 76f), (176f, 76f) })
            {
                var t = TimerLayout.Compute(w, h);
                var context = w + "x" + h;
                Assert.That(t.Caption.Overlaps(t.Digits), Is.False, context);
                Assert.That(t.Bar.Overlaps(t.Digits), Is.False, context);
                Assert.That(t.DigitsSize, Is.GreaterThanOrEqualTo(UiSizes.MinTimerDigits), context);
                AssertInside(new LayoutBox(0f, 0f, w, h), t.Caption, context);
                AssertInside(new LayoutBox(0f, 0f, w, h), t.Digits, context);
            }
        }

        // ───────────────────────── 배율 ─────────────────────────

        [Test]
        public void DpCanvasScaler_UsesThePhysicalScaleUnlessTheScreenIsSmallerThanTheMinimum()
        {
            // 1080×2400px, 420dpi(2.625) → 세로 411×914dp: 최소(360×640)보다 크므로 물리 배율 그대로.
            Assert.That(DpCanvasScaler.ComputeScale(420f, 1080, 2400, false), Is.EqualTo(2.625f).Within(1e-4));
            // 돌리면 914×411dp: 가로 최소 640×360보다 크다 → 같은 배율(회전해도 글자 크기가 그대로).
            Assert.That(DpCanvasScaler.ComputeScale(420f, 2400, 1080, false), Is.EqualTo(2.625f).Within(1e-4));
            // 폴드 바깥 화면(904px 폭, 420dpi → 344dp)은 세로 최소 360dp 폭에 맞춰 조금 줄인다.
            Assert.That(DpCanvasScaler.ComputeScale(420f, 904, 2316, false), Is.EqualTo(904f / 360f).Within(1e-4));
            // 에디터(맞춤만): 방향마다 그 방향의 최소 크기에 맞춘다.
            Assert.That(DpCanvasScaler.ComputeScale(96f, 720, 1280, true), Is.EqualTo(2f).Within(1e-4));
            Assert.That(DpCanvasScaler.ComputeScale(96f, 1280, 720, true), Is.EqualTo(2f).Within(1e-4));
        }

        [Test]
        public void ScreenMetrics_FromPixels_ConvertsToDpAndClampsTheKeyboard()
        {
            var m = ScreenMetrics.FromPixels(1080f, 2400f, 0f, 63f, 1080f, 2271f, 900f, 2.625f);
            Assert.That(m.Shape, Is.EqualTo(ScreenShape.Portrait));
            Assert.That(m.Width, Is.EqualTo(1080f / 2.625f).Within(0.01));
            Assert.That(m.SafeBottom, Is.EqualTo(63f / 2.625f).Within(0.01));
            Assert.That(m.SafeTop, Is.EqualTo((2400f - 2271f - 63f) / 2.625f).Within(0.01));
            Assert.That(m.Keyboard, Is.EqualTo(900f / 2.625f).Within(0.01));

            var huge = ScreenMetrics.FromPixels(1080f, 2400f, 0f, 0f, 1080f, 2400f, 5000f, 2.625f);
            Assert.That(huge.Keyboard, Is.LessThanOrEqualTo(2400f * 0.7f / 2.625f + 0.01f), "키보드 높이는 화면의 70%까지만 믿는다");
        }

        // ───────────────────────── 시작·설정·결과·확인 창 ─────────────────────────

        [Test]
        public void Title_BoxesDoNotOverlapInBothShapes()
        {
            foreach (var screen in AllScreens(false))
            {
                var l = TitleLayout.Compute(screen);
                var boxes = new List<(string, LayoutBox)>
                {
                    ("Title", l.Title), ("Status", l.Status), ("Progress", l.Progress), ("Buttons", l.Buttons),
                };
                AssertNoOverlap(boxes, screen.ToString());
                foreach (var (name, box) in boxes)
                {
                    AssertInside(screen.Safe, box, screen + " " + name);
                }

                Assert.That(l.Buttons.Width, Is.GreaterThanOrEqualTo(240f), screen + " 버튼 폭");
            }
        }

        [Test]
        public void Setup_BoxesDoNotOverlap_AndTheKeyboardHidesTheNavRow()
        {
            foreach (var keyboard in new[] { false, true })
            {
                foreach (var screen in AllScreens(keyboard))
                {
                    var l = SetupLayout.Compute(screen, 33f);
                    var context = screen.ToString();
                    var boxes = new List<(string, LayoutBox)> { ("Header", l.Header), ("Viewport", l.Viewport) };
                    if (!l.Note.IsEmpty)
                    {
                        boxes.Add(("Note", l.Note));
                    }

                    if (l.NavVisible)
                    {
                        boxes.Add(("NavMain", l.NavMain));
                        boxes.Add(("NavStart", l.NavStart));
                        Assert.That(l.NavMain.Height, Is.GreaterThanOrEqualTo(UiSizes.TouchHeight), context);
                        Assert.That(l.NavStart.Height, Is.GreaterThanOrEqualTo(UiSizes.TouchHeight), context);
                    }

                    AssertNoOverlap(boxes, context);
                    foreach (var (name, box) in boxes)
                    {
                        AssertInside(screen.Safe, box, context + " " + name);
                    }

                    Assert.That(l.Viewport.Height, Is.GreaterThan(UiSizes.TouchHeight), context + " 스크롤 칸");
                    if (screen.KeyboardOpen)
                    {
                        Assert.That(l.NavVisible, Is.False, context);
                        Assert.That(l.Viewport.Y, Is.GreaterThanOrEqualTo(screen.UsableBottom), context + " 키보드 위");
                    }

                    // 2단은 가로이고 내용 폭 600dp 이상일 때만(640×360dp는 592dp라 1단).
                    var twoColumns = screen.Shape == ScreenShape.Landscape && SetupLayout.ContentWidth(screen) >= 600f;
                    Assert.That(l.Columns, Is.EqualTo(twoColumns ? 2 : 1), context);
                }
            }
        }

        [Test]
        public void Result_BoxesDoNotOverlap_AndButtonsFit()
        {
            foreach (var screen in AllScreens(false))
            {
                var l = ResultLayout.Compute(screen);
                Assert.That(l.Info.Overlaps(l.Buttons), Is.False, screen.ToString());
                AssertInside(screen.Safe, l.Info, screen + " Info");
                AssertInside(screen.Safe, l.Buttons, screen + " Buttons");
                Assert.That(l.Info.Height, Is.GreaterThan(100f), screen + " 내용 칸");
            }
        }

        [Test]
        public void Dialog_ButtonsHaveGapsAndFitInTheRegion()
        {
            // '그만하기' 창: 제목(30dp 한 줄) + 설명(두 줄) + 버튼 3개. '모르겠어요' 창: 글 2개 + 버튼 2개.
            var texts = new[] { 45f, 66f };
            foreach (var screen in AllScreens(false))
            {
                var battle = Battle(screen, dialog: true);
                var region = DialogLayout.RegionAvoiding(screen.Safe, battle.Timer);
                Assert.That(region.Overlaps(battle.Timer), Is.False, screen + " 창은 남은 시간 칸을 가리지 않는다");

                foreach (var buttons in new[] { 1, 2, 3 })
                {
                    var l = DialogLayout.Compute(screen.Shape, region, texts, buttons);
                    var context = screen + " buttons " + buttons;
                    AssertInside(region, l.Card, context);
                    Assert.That(l.ButtonsStacked, Is.EqualTo(screen.Shape == ScreenShape.Portrait && buttons > 1), context);

                    var card = new LayoutBox(0f, 0f, l.Card.Width, l.Card.Height);
                    for (var i = 0; i < l.Buttons.Count; i++)
                    {
                        AssertInside(card, l.Buttons[i], context + " button " + i);
                        Assert.That(l.Buttons[i].Height, Is.GreaterThanOrEqualTo(UiSizes.MinBattleButton), context);
                        foreach (var t in l.Texts)
                        {
                            Assert.That(l.Buttons[i].Overlaps(t), Is.False, context + " 글과 버튼");
                        }

                        if (i > 0)
                        {
                            var a = l.Buttons[i - 1];
                            var b = l.Buttons[i];
                            var gap = l.ButtonsStacked ? a.Y - b.Top : b.X - a.Right;
                            Assert.That(gap, Is.GreaterThanOrEqualTo(DialogLayout.ButtonGap - Eps), context + " 버튼 사이 12dp 이상");
                        }
                    }

                    if (l.ButtonsStacked)
                    {
                        Assert.That(l.Buttons[0].Y, Is.GreaterThan(l.Buttons[1].Y), "첫 버튼이 맨 위");
                    }
                }
            }
        }
    }
}
