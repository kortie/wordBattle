// 실기기 점검 2차(2026-12-04, 갤럭시 폴드 바깥 화면 — 세로 475×751dp, 가로 751×475dp, 세로 키보드 약 382dp, 가로 키보드 약 226dp)의 회귀 시험.
//   D1: 첫 글자 거절 안내 카드가 키보드(세로)·버튼(가로) 뒤에 그려졌다 → 배치 칸이 실제 RectTransform에 놓이는지 화면 좌표로 본다.
//   D2: 키보드를 연 채 돌리면 입력창 글자가 지워졌다 → InputTextKeeper.
//   D3: 세로 키보드 + 안내 없음에서 위쪽이 비었다 → 점수 한 줄이 위 여백을 쓴다.
//   D4: 설정 1쪽 스크롤 막대가 자리 카드 오른쪽을 가렸다 → 내용 폭에서 막대 띠를 뺀다.
//   K-A(ADR-0036): 좁은 세로(칸 폭 420dp 미만)는 입력 줄 [입력][내기], '모르겠어요'는 남은 시간 옆, 남은 시간 설명 글 숨김.
//   K-B(ADR-0035): 가로 키보드 배치가 안 들어가는 기기는 대결 화면 세로 고정(계산 기준), 폴드는 고정 없음.
//   K-C: 선수 이름 목록. K-3·K-4·K-5·K-6: 안내 카드 순서, 작은 화면 안내, 회전 안내 줄이는 순서.
// 예시 단어는 평범한 일반어만 쓴다.
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using WordChainBattle.Bridge;
using WordChainBattle.UI.Screens;
using WordChainBattle.Visual;

namespace WordChainBattle.Game.Tests
{
    [TestFixture]
    public sealed class DeviceCheck2Tests
    {
        private const float Eps = 0.01f;

        /// <summary>폴드 바깥 화면 세로 키보드(1004px / 2.625).</summary>
        private const float FoldPortraitKeyboard = 382f;

        /// <summary>폴드 바깥 화면 가로 키보드(1248px 중 위 끝 655px → 593px / 2.625).</summary>
        private const float FoldLandscapeKeyboard = 226f;

        /// <summary>첫 글자 거절 안내: 문구 두 줄(78) + 칩 줄(56) + 여백.</summary>
        private const float WrongStartNotice = 8f + 78f + 4f + 56f;

        /// <summary>문구 세 줄(117) + 칩 줄(56) + 여백(K-5).</summary>
        private const float ThreeLineNotice = 8f + 117f + 4f + 56f;

        private static BattleLayout Compute(ScreenMetrics screen, float notice = 0f, bool showsChars = false, int chips = 2,
            float turnWidth = 160f, bool presenting = false, bool locked = false, System.Func<float, int> turnLines = null)
        {
            return BattleLayout.Compute(new BattleLayoutRequest
            {
                Screen = screen,
                Presenting = presenting,
                NoticeFullAt = notice > 0f ? _ => notice : (System.Func<float, float>)null,
                NoticeEssentialAt = notice > 0f ? _ => notice : (System.Func<float, float>)null,
                NoticeShowsChars = showsChars,
                WordLines = 1,
                TurnWidth = turnWidth,
                TurnLinesAt = turnLines,
                TimerCaptionWidth = 200f,
                NextCaptionWidth = 150f,
                NextCharCount = chips,
                GiveUpWidth = BattleLayout.DefaultGiveUpWidth,
                SubmitWidth = BattleLayout.DefaultSubmitWidth,
                AwaitingPortrait = locked,
            });
        }

        private static void AssertNoOverlapInside(ScreenMetrics screen, BattleLayout l, string context)
        {
            var boxes = ScreenLayoutTests.VisibleBoxes(l, true);
            ScreenLayoutTests.AssertNoOverlap(boxes, context);
            foreach (var (name, box) in boxes)
            {
                ScreenLayoutTests.AssertInside(screen.Safe, box, context + " " + name);
            }
        }

        private static void AssertInputRow(BattleLayout l, string context)
        {
            Assert.That(l.InputField.Width, Is.GreaterThanOrEqualTo(BattleLayout.MinInputFieldWidth - Eps), context + " 입력칸 " + l.InputField);
            Assert.That(l.Submit.Width, Is.GreaterThanOrEqualTo(UiSizes.MinTouch - Eps), context + " 내기");
            Assert.That(l.Input.Contains(l.InputField), Is.True, context);
            Assert.That(l.Input.Contains(l.Submit), Is.True, context);
            Assert.That(l.InputField.Overlaps(l.Submit), Is.False, context);
            if (!l.GiveUp.IsEmpty)
            {
                Assert.That(l.GiveUp.Width, Is.GreaterThanOrEqualTo(UiSizes.MinTouch - Eps), context + " 모르겠어요");
                Assert.That(l.GiveUp.Height, Is.GreaterThanOrEqualTo(UiSizes.MinTouch - Eps), context + " 모르겠어요");
                Assert.That(l.GiveUp.Overlaps(l.InputField) || l.GiveUp.Overlaps(l.Submit), Is.False, context);
            }
        }

        // ───────────────────────── D1·K-4: 실제 RectTransform ─────────────────────────

        private static LayoutBox OnRoot(RectTransform root, RectTransform rt)
        {
            var corners = new Vector3[4];
            rt.GetWorldCorners(corners);
            var a = root.InverseTransformPoint(corners[0]);
            var b = root.InverseTransformPoint(corners[2]);
            var min = root.rect.min;
            return new LayoutBox(a.x - min.x, a.y - min.y, b.x - a.x, b.y - a.y);
        }

        private static void AssertSameBox(LayoutBox expected, LayoutBox actual, string context)
        {
            Assert.That(actual.X, Is.EqualTo(expected.X).Within(0.5f), context + " x " + actual + " / " + expected);
            Assert.That(actual.Y, Is.EqualTo(expected.Y).Within(0.5f), context + " y " + actual + " / " + expected);
            Assert.That(actual.Width, Is.EqualTo(expected.Width).Within(0.5f), context + " w " + actual + " / " + expected);
            Assert.That(actual.Height, Is.EqualTo(expected.Height).Within(0.5f), context + " h " + actual + " / " + expected);
        }

        private static (BattleScreen Screen, GameObject Go, Harness H) WrongStartScreen()
        {
            var h = Harness.Playing(startWord: "기차", nextChars: new[] { "차" });
            h.Enqueue(Wire.Response(Wire.Timer(0, 12000), Wire.Rejected(0, RejectReason.WrongStartChar, "사과")));
            h.Session.Submit("사과");
            var go = new GameObject("BattleScreenTest");
            var screen = go.AddComponent<BattleScreen>();
            screen.BuildForTests();
            screen.AttachForTests(h.Session);
            return (screen, go, h);
        }

        private static IEnumerable<TestCaseData> D1Screens()
        {
            yield return new TestCaseData(475f, 751f, FoldPortraitKeyboard).SetName("D1_Fold_Portrait_kb382");
            yield return new TestCaseData(751f, 475f, FoldLandscapeKeyboard).SetName("D1_Fold_Landscape_kb226");
            yield return new TestCaseData(751f, 475f, 475f * 0.5f).SetName("D1_Fold_Landscape_kb237");
            yield return new TestCaseData(360f, 640f, 260f).SetName("D1_Small_Portrait_kb260");
        }

        [TestCaseSource(nameof(D1Screens))]
        public void D1_WrongStartNotice_RectTransformsMatchLayoutAndStayAboveInputRow(float w, float h, float kb)
        {
            var (screen, go, _) = WrongStartScreen();
            try
            {
                var metrics = new ScreenMetrics(w, h, keyboard: kb);
                screen.ShowForTests(metrics);
                var l = screen.CurrentLayout;
                var context = $"{w}x{h} kb{kb}";
                Assert.That(l.NoticeVisible, Is.True, context);
                var root = screen.RootForTests;

                var notice = OnRoot(root, screen.NoticePanelForTests);
                AssertSameBox(l.Notice, notice, context + " 안내 판 = 배치 칸");
                var input = OnRoot(root, screen.InputRowForTests);
                AssertSameBox(l.Input, input, context + " 입력 줄 = 배치 칸");
                Assert.That(notice.Y, Is.GreaterThanOrEqualTo(input.Top - Eps), context + " 안내는 입력 줄(키보드) 위");

                var field = OnRoot(root, screen.InputFieldForTests);
                var submit = OnRoot(root, screen.SubmitForTests);
                Assert.That(notice.Overlaps(field) || notice.Overlaps(submit), Is.False, context + " 안내가 입력칸·내기 뒤에 있지 않다");
                if (screen.GiveUpForTests.gameObject.activeInHierarchy)
                {
                    var giveUp = OnRoot(root, screen.GiveUpForTests);
                    AssertSameBox(l.GiveUp, giveUp, context + " 모르겠어요 = 배치 칸");
                    Assert.That(notice.Overlaps(giveUp), Is.False, context + " 안내가 모르겠어요 뒤에 있지 않다");
                }

                // 칩: 안내 안에 있으면 안내 판 안 + 입력 줄 위, 아니면 첫 글자 칸.
                if (l.NoticeChipsInside && screen.NoticeCharsForTests.gameObject.activeInHierarchy)
                {
                    var chips = OnRoot(root, screen.NoticeCharsForTests);
                    Assert.That(chips.Y, Is.GreaterThanOrEqualTo(input.Top - Eps), context + " 칩은 입력 줄 위 " + chips);
                    Assert.That(chips.Y, Is.GreaterThanOrEqualTo(notice.Y - 0.5f), context + " 칩은 안내 판 안 " + chips);
                    Assert.That(chips.Top, Is.LessThanOrEqualTo(notice.Top + 0.5f), context + " 칩은 안내 판 안 " + chips);

                    // K-4: 문구 → 칩 → 다시 띄운 단어(위에서 아래로).
                    var message = OnRoot(root, screen.NoticeMessageForTests);
                    Assert.That(message.Y, Is.GreaterThanOrEqualTo(chips.Top - 0.5f), context + " 문구가 칩 위");
                    if (screen.NoticeWordForTests.gameObject.activeInHierarchy)
                    {
                        var word = OnRoot(root, screen.NoticeWordForTests);
                        Assert.That(word.Top, Is.LessThanOrEqualTo(chips.Y + 0.5f), context + " 단어가 칩 아래");
                    }
                }
                else
                {
                    Assert.That(l.NextChars.IsEmpty, Is.False, context + " 칩이 안내 밖이면 첫 글자 칸에 보인다");
                }
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void K4_NoticeOrder_MessageThenChipsThenWord()
        {
            var (screen, go, _) = WrongStartScreen();
            try
            {
                screen.ShowForTests(new ScreenMetrics(600f, 960f));
                var root = screen.RootForTests;
                Assert.That(screen.NoticeCharsForTests.gameObject.activeInHierarchy, Is.True, "칩 줄");
                Assert.That(screen.NoticeWordForTests.gameObject.activeInHierarchy, Is.True, "다시 띄운 단어(사과)");
                var message = OnRoot(root, screen.NoticeMessageForTests);
                var chips = OnRoot(root, screen.NoticeCharsForTests);
                var word = OnRoot(root, screen.NoticeWordForTests);
                Assert.That(message.Y, Is.GreaterThanOrEqualTo(chips.Top - 0.5f), "문구 → 칩");
                Assert.That(chips.Y, Is.GreaterThanOrEqualTo(word.Top - 0.5f), "칩 → 단어");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        // ───────────────────────── D2: 회전 때 입력창 글자 ─────────────────────────

        [Test]
        public void D2_Keeper_ClearedAfterResize_RestoresText()
        {
            var k = new InputTextKeeper();
            k.OnFrame("사과", 1247, 1972, 0.016f);
            k.OnFrame("사과", 1972, 1247, 0.016f);
            Assert.That(k.OnEdited("", 1972, 1247), Is.EqualTo("사과"));
        }

        [Test]
        public void D2_Keeper_ClearedInSameFrameAsResize_RestoresText()
        {
            var k = new InputTextKeeper();
            k.OnFrame("사과", 1247, 1972, 0.016f);
            Assert.That(k.OnEdited("", 1972, 1247), Is.EqualTo("사과"), "키보드가 LateUpdate보다 먼저 비운 경우");
        }

        [Test]
        public void D2_Keeper_KeepsComposingSyllable()
        {
            var k = new InputTextKeeper();
            k.OnFrame("나무", 1247, 1972, 0.016f);
            k.OnEdited("나뭇", 1247, 1972); // 조합 중 글자
            k.OnFrame("나뭇", 1247, 1972, 0.016f);
            Assert.That(k.OnEdited("", 1972, 1247), Is.EqualTo("나뭇"));
        }

        [Test]
        public void D2_Keeper_NewLetterOnEmptiedKeyboard_IsAppended()
        {
            var k = new InputTextKeeper();
            k.OnFrame("사과", 1247, 1972, 0.016f);
            k.OnFrame("사과", 1972, 1247, 0.016f);
            Assert.That(k.OnEdited("ㄱ", 1972, 1247), Is.EqualTo("사과ㄱ"));
        }

        [Test]
        public void D2_Keeper_ContinuedTypingAndDeleting_AreKept()
        {
            var k = new InputTextKeeper();
            k.OnFrame("사과", 1247, 1972, 0.016f);
            k.OnFrame("사과", 1972, 1247, 0.016f);
            Assert.That(k.OnEdited("사과나", 1972, 1247), Is.EqualTo("사과나"), "이어 쓰기");
            Assert.That(k.OnEdited("사과", 1972, 1247), Is.EqualTo("사과"), "지우기");
            Assert.That(k.OnEdited("사", 1972, 1247), Is.EqualTo("사"), "지우기");
        }

        [Test]
        public void D2_Keeper_NoResize_ClearingIsKept()
        {
            var k = new InputTextKeeper();
            k.OnFrame("사과", 1247, 1972, 0.016f);
            Assert.That(k.OnEdited("", 1247, 1972), Is.EqualTo(""), "돌리지 않았으면 아이가 지운 것");
        }

        [Test]
        public void D2_Keeper_AfterWindow_ClearingIsKept()
        {
            var k = new InputTextKeeper();
            k.OnFrame("사과", 1247, 1972, 0.016f);
            k.OnFrame("사과", 1972, 1247, 0.016f);
            k.OnFrame("사과", 1972, 1247, InputTextKeeper.WindowSeconds + 0.1f);
            Assert.That(k.OnEdited("", 1972, 1247), Is.EqualTo(""));
        }

        [Test]
        public void D2_Keeper_Forget_DoesNotRestoreSessionClear()
        {
            var k = new InputTextKeeper();
            k.OnFrame("사과", 1247, 1972, 0.016f);
            k.OnFrame("사과", 1972, 1247, 0.016f);
            k.Forget("");
            Assert.That(k.OnEdited("", 1972, 1247), Is.EqualTo(""), "낸 뒤 세션이 비운 글자는 되살리지 않는다");
        }

        [Test]
        public void D2_Screen_RotateWithKeyboard_KeepsInputTextInFieldAndSession()
        {
            var h = Harness.Playing();
            var go = new GameObject("BattleScreenTest");
            try
            {
                var screen = go.AddComponent<BattleScreen>();
                screen.BuildForTests();
                screen.AttachForTests(h.Session);
                screen.ShowForTests(new ScreenMetrics(475f, 751f, keyboard: FoldPortraitKeyboard));
                screen.FrameForTests(1247, 1972, 0.016f);
                screen.EditInputForTests("차표", 1247, 1972);
                screen.FrameForTests(1247, 1972, 0.016f);

                // 돌림: 배치가 바뀌고, 다시 만든 화면 키보드의 빈 글자가 입력창에 들어온다.
                screen.ShowForTests(new ScreenMetrics(751f, 475f, keyboard: FoldLandscapeKeyboard));
                screen.EditInputForTests("", 1972, 1247);

                Assert.That(screen.InputTextForTests, Is.EqualTo("차표"), "입력창");
                Assert.That(h.View.InputText, Is.EqualTo("차표"), "세션");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        // ───────────────────────── D3: 세로 키보드 점수 한 줄 ─────────────────────────

        [TestCase(0f)]
        [TestCase(24f)]
        [TestCase(27.4f)]
        [TestCase(32f)]
        public void D3_FoldPortraitKeyboard_NoNotice_ShowsScoreLine(float safeTop)
        {
            var screen = new ScreenMetrics(475f, 751f, safeTop: safeTop, keyboard: FoldPortraitKeyboard);
            var l = Compute(screen);
            var context = "475x751 kb382 top" + safeTop;
            AssertNoOverlapInside(screen, l, context);
            Assert.That(l.TopBarVisible || l.BadgesVisible, Is.True, context + " 점수가 보인다");
            if (!l.TopBarVisible)
            {
                Assert.That(l.Badge0.Height, Is.GreaterThanOrEqualTo(BattleLayout.ScoreLineMin - Eps), context);
                Assert.That(l.Badge0.Top, Is.LessThanOrEqualTo(screen.Safe.Top + Eps), context);
            }
        }

        // ───────────────────────── D4: 스크롤 막대 ─────────────────────────

        [TestCase(336f)]
        [TestCase(451f)]
        [TestCase(600f)]
        public void D4_ScrollContent_StaysLeftOfScrollBar(float viewport)
        {
            var content = ScrollHint.ContentWidth(viewport);
            Assert.That(content, Is.LessThanOrEqualTo(viewport - ScrollHint.TrackInset - 2f), "카드 오른쪽 끝과 막대 사이 틈");
            Assert.That(content, Is.GreaterThan(viewport - 20f), "카드를 지나치게 줄이지 않는다");
        }

        // ───────────────────────── K-A: 좁은 세로 입력 줄 ─────────────────────────

        [TestCase(360f, 640f, 260f)]
        [TestCase(360f, 640f, 0f)]
        [TestCase(475f, 751f, FoldPortraitKeyboard)]
        [TestCase(475f, 751f, 0f)]
        [TestCase(411f, 891f, 300f)]
        public void KA_InputFieldIsWideEnough(float w, float h, float kb)
        {
            var screen = new ScreenMetrics(w, h, keyboard: kb);
            foreach (var chips in new[] { 1, 2, 3 })
            {
                var l = Compute(screen, chips: chips);
                var context = $"{w}x{h} kb{kb} chips{chips}";
                AssertNoOverlapInside(screen, l, context);
                AssertInputRow(l, context);
                Assert.That(l.GiveUp.IsEmpty, Is.False, context + " 입력 중 '모르겠어요'는 늘 보인다");
            }
        }

        [Test]
        public void KA_Narrow360_GiveUpBesideTimer_CaptionHidden()
        {
            var screen = new ScreenMetrics(360f, 640f, keyboard: 260f);
            var l = Compute(screen);
            Assert.That(l.NarrowPortrait, Is.True);
            Assert.That(l.TimerCaptionVisible, Is.False, "좁은 세로는 남은 시간 설명 글 없이 색·숫자·막대");
            Assert.That(l.GiveUpInInputRow, Is.False, "'모르겠어요'는 남은 시간 옆");
            Assert.That(l.Input.Contains(l.GiveUp), Is.False);
            Assert.That(l.Timer.Width, Is.GreaterThanOrEqualTo(BattleLayout.CompactTimerWidth - Eps));
            Assert.That(l.Timer.Height, Is.GreaterThanOrEqualTo(UiSizes.MinTimerDigits * 1.5f - Eps), "숫자 40dp가 들어간다");
        }

        [Test]
        public void KA_Wide_KeepsCaptionAndGiveUpInInputRow()
        {
            var screen = new ScreenMetrics(600f, 960f);
            var l = Compute(screen);
            Assert.That(l.NarrowPortrait, Is.False);
            Assert.That(l.TimerCaptionVisible, Is.True);
            Assert.That(l.GiveUpInInputRow, Is.True);
            Assert.That(l.Input.Contains(l.GiveUp), Is.True);
        }

        [Test]
        public void KA_NarrowRule_ColumnUnder420OrFieldUnder176()
        {
            Assert.That(BattleLayout.IsNarrowPortrait(419f, 148f, 84f), Is.True, "420dp 미만");
            Assert.That(BattleLayout.IsNarrowPortrait(451f, 148f, 84f), Is.False, "폴드 세로 칸(451dp)");
            Assert.That(BattleLayout.IsNarrowPortrait(440f, 200f, 84f), Is.True, "버튼이 넓어 입력칸이 176dp 미만");
        }

        [Test]
        public void KA_At360_OneRowOfChipsTimerGiveUpDoesNotFit_SoStacksAndWrapsChips()
        {
            // 최소 크기: 칩 48dp(칸 64), 숫자 40dp(칸 104), 버튼 64dp(문구가 들어가는 폭 148).
            var colW = BattleLayout.PortraitColumnWidth(new ScreenMetrics(360f, 640f));
            var leftForChips = colW - (BattleLayout.CompactTimerWidth + BattleLayout.InputRowGap + BattleLayout.DefaultGiveUpWidth) - BattleLayout.Gap;
            Assert.That(leftForChips, Is.LessThan(BattleLayout.ChipsWidth(2)), "한 줄 [칩 | 숫자·막대 | 모르겠어요]에는 칩 2개도 안 들어간다");

            var l = Compute(new ScreenMetrics(360f, 640f, keyboard: 260f), chips: 3);
            Assert.That(l.NextChipsPerRow, Is.LessThan(3), "칩 3개(역방향 두음법칙)는 두 줄");
            Assert.That(l.NextChars.Height, Is.GreaterThanOrEqualTo(2 * UiSizes.MinCoreWord), "두 줄이 들어갈 높이");
            Assert.That(l.GiveUp.Y, Is.GreaterThanOrEqualTo(l.NextPanel.Y - Eps), "'모르겠어요'는 ④ 줄 띠 안");
            Assert.That(l.Timer.Y, Is.GreaterThanOrEqualTo(l.GiveUp.Top - Eps), "남은 시간은 '모르겠어요' 위");
        }

        [TestCase(360f, 640f, 260f)]
        [TestCase(475f, 751f, FoldPortraitKeyboard)]
        public void KA_Presenting_HidesGiveUp(float w, float h, float kb)
        {
            var l = Compute(new ScreenMetrics(w, h, keyboard: kb), presenting: true);
            if (l.NarrowPortrait)
            {
                Assert.That(l.GiveUp.IsEmpty, Is.True, "좁은 세로: 연출 중 남은 시간 옆 '모르겠어요' 숨김");
            }
            else
            {
                // 넓은 화면은 입력 줄 안에 그대로(누를 수 없게 — BattleScreen이 연출 중 interactable을 끈다), 입력 줄이 가려지면 함께 가려진다.
                Assert.That(l.GiveUpInInputRow && l.Input.Contains(l.GiveUp), Is.True, "넓은 화면: 입력 줄 안");
            }

            Assert.That(l.Timer.IsEmpty, Is.True);
        }

        // ───────────────────────── K-B: 세로 고정(계산 기준) ─────────────────────────

        [Test]
        public void KB_Fold_IsNotLocked()
        {
            Assert.That(BattleOrientation.ShouldLockPortrait(751f, 475f, FoldLandscapeKeyboard), Is.False, "폴드 바깥 화면은 가로 키보드 배치가 들어간다");
            Assert.That(BattleOrientation.ShouldLockPortrait(751f, 475f, 475f * 0.5f), Is.False, "잰 값이 없을 때(짧은 변의 절반)도");
        }

        [Test]
        public void KB_SmallPhone_IsLocked()
        {
            Assert.That(BattleOrientation.ShouldLockPortrait(640f, 360f, 180f), Is.True);
            Assert.That(BattleOrientation.ShouldLockPortrait(360f, 640f, 180f), Is.True, "긴 변·짧은 변 순서와 무관");
        }

        [Test]
        public void KB_Rule_IsRoomAboveKeyboardNotFixedShortSide()
        {
            // 같은 짧은 변(475)이라도 키보드가 높아 위가 좁으면 고정, 낮으면 고정 없음.
            Assert.That(BattleOrientation.ShouldLockPortrait(751f, 475f, 475f - 260f), Is.False);
            Assert.That(BattleOrientation.ShouldLockPortrait(751f, 475f, 475f - 200f), Is.True);

            // 짧은 변 400dp라도 위가 넉넉하면 고정 없음(고정 400dp 기준이 아니다).
            Assert.That(BattleOrientation.ShouldLockPortrait(800f, 400f, 140f), Is.False);
        }

        [Test]
        public void KB_Orientation_RemembersLandscapeKeyboardAndResetsOnFold()
        {
            var o = new BattleOrientation();
            o.Update(new ScreenMetrics(751f, 475f));
            Assert.That(o.LandscapeKeyboard, Is.EqualTo(475f * KeyboardHeightFilter.LandscapeFallbackRatio).Within(Eps), "잰 값 없음 → 짧은 변 절반");
            Assert.That(o.LockPortrait, Is.False);

            o.Update(new ScreenMetrics(751f, 475f, keyboard: FoldLandscapeKeyboard));
            Assert.That(o.LandscapeKeyboard, Is.EqualTo(FoldLandscapeKeyboard).Within(Eps));
            o.Update(new ScreenMetrics(475f, 751f, keyboard: FoldPortraitKeyboard));
            Assert.That(o.LandscapeKeyboard, Is.EqualTo(FoldLandscapeKeyboard).Within(Eps), "세로로 돌려도 가로에서 잰 값은 기억");
            Assert.That(o.LockPortrait, Is.False);

            o.Update(new ScreenMetrics(360f, 640f));
            Assert.That(o.LandscapeKeyboard, Is.EqualTo(180f).Within(Eps), "짧은 변이 바뀌면(폴드) 잰 값을 버린다");
            Assert.That(o.LockPortrait, Is.True);
        }

        [Test]
        public void KB_StartGate_WaitsForPortraitWhileLocked()
        {
            Assert.That(BattleStartGate.CanStart(false, ScreenShape.Landscape, 0f), Is.True, "고정 없음 → 바로");
            Assert.That(BattleStartGate.CanStart(true, ScreenShape.Portrait, 0f), Is.True, "이미 세로 → 바로");
            Assert.That(BattleStartGate.CanStart(true, ScreenShape.Landscape, 0.5f), Is.False, "세로로 서는 중 → 시작(=Tick) 미룸");
            Assert.That(BattleStartGate.CanStart(true, ScreenShape.Landscape, BattleStartGate.MaxWaitSeconds), Is.True, "고정이 안 들으면 기다리다 시작");
        }

        [Test]
        public void KB_BeforeStart_SessionSendsNoTick()
        {
            var h = new Harness();
            h.Session.Update(1f);
            h.Session.Update(1f);
            Assert.That(h.Ticks, Is.Empty, "대결 시작 전에는 시간을 쓰지 않는다");
        }

        [TestCase(640f, 360f, 180f)]
        [TestCase(640f, 360f, 0f)]
        public void KB_Locked_NeverShowsRotatePrompt_KeepsTurnAndTimer(float w, float h, float kb)
        {
            var screen = new ScreenMetrics(w, h, keyboard: kb);
            var l = Compute(screen, locked: true);
            var context = $"{w}x{h} kb{kb} locked";
            Assert.That(l.PromptVisible, Is.False, context + " 회전 안내 카드 없음");
            AssertNoOverlapInside(screen, l, context);
            if (kb > 0f)
            {
                Assert.That(l.Arrangement, Is.EqualTo(BattleArrangement.PortraitPending), context);
                Assert.That(l.AcceptsSubmit, Is.False, context + " 세로로 서는 중에는 내지 않는다");
                Assert.That(l.Turn.IsEmpty, Is.False, context);
                Assert.That(l.Timer.IsEmpty, Is.False, context);
            }
        }

        [Test]
        public void K2_RotatePrompt_BlocksSubmit()
        {
            var l = Compute(new ScreenMetrics(640f, 360f, keyboard: 180f));
            Assert.That(l.Arrangement, Is.EqualTo(BattleArrangement.RotatePrompt));
            Assert.That(l.AcceptsSubmit, Is.False);
            Assert.That(BattleScreenLayout.CanSubmit(l), Is.False);
            Assert.That(BattleScreenLayout.CanSubmit(Compute(new ScreenMetrics(475f, 751f, keyboard: FoldPortraitKeyboard))), Is.True);
        }

        // ───────────────────────── K-C: 선수 이름 ─────────────────────────

        [Test]
        public void KC_PlayerNames_SameIndicesNoColorWords()
        {
            // 6번은 "토끼" → "수달"(제안 ADR-0039 §6 — 테마 동물은 닉네임에 넣지 않는다). 번호는 그대로.
            var expected = new[] { "1번 선수", "2번 선수", "고래", "병아리", "거북이", "딸기", "수달", "포도", "펭귄", "다람쥐" };
            Assert.That(GameText.PlayerNameOptions, Is.EqualTo(expected), "저장된 번호가 같은 동물·과일을 가리킨다");
            foreach (var color in new[] { "파란", "노란", "빨간", "초록", "보라", "분홍" })
            {
                Assert.That(GameText.PlayerNameOptions.Any(n => n.Contains(color)), Is.False, color);
            }
        }

        // ───────────────────────── K-3: 360×640 작은 화면 첫 글자 거절 ─────────────────────────

        [TestCase(260f, 160f)]
        [TestCase(260f, 300f)]
        [TestCase(300f, 160f)]
        [TestCase(300f, 300f)]
        [TestCase(320f, 160f)]
        [TestCase(320f, 300f)]
        public void K3_Small_WrongStart_ChipsAboveInputRow_NoticeNotShrunk(float kb, float turnWidth)
        {
            var screen = new ScreenMetrics(360f, 640f, keyboard: kb);
            // 긴 이름(300dp): 좁으면 두 줄.
            var l = Compute(screen, WrongStartNotice, true, chips: 2, turnWidth: turnWidth, turnLines: w => w >= turnWidth ? 1 : 2);
            var context = $"360x640 kb{kb} turn{turnWidth}";
            AssertNoOverlapInside(screen, l, context);
            Assert.That(l.NoticeVisible, Is.True, context);
            if (kb <= 260f)
            {
                AssertInputRow(l, context); // 입력칸 176dp 이상(K-A)
            }
            else
            {
                // 키보드가 화면의 절반 가까이: '모르겠어요'가 남은 시간 옆에 들어갈 높이가 없어 늘 입력 줄이다(안내 유무와 무관 — kid-safety 3차 #2).
                // 입력칸은 좁아지고(88dp) 화면이 친 글자의 끝을 보인다.
                Assert.That(l.GiveUpInInputRow, Is.True, context);
                Assert.That(l.InputField.Width, Is.GreaterThanOrEqualTo(UiSizes.MinTouch - Eps), context);
            }

            if (kb >= 320f && turnWidth > 210f)
            {
                // 차례 글 두 줄 + 키보드 320dp: 6dp 모자람 → 칸 사이 여백에서 먼저, 남는 것은 안내 판 안쪽 여백에서만(kid-safety 3차 #4).
                Assert.That(l.NoticeCompact, Is.False, context + " 글자는 판 안에 온전하다");
                Assert.That(l.NoticePaddingTrimmed, Is.LessThanOrEqualTo(2 * BattleLayout.NoticePaddingY + Eps), context);
                Assert.That(l.Notice.Height, Is.GreaterThanOrEqualTo(WrongStartNotice - 2 * BattleLayout.NoticePaddingY - Eps), context);
            }
            else
            {
                Assert.That(l.NoticeCompact, Is.False, context + " 안내(문구 + 칩)는 줄이지 않는다");
                Assert.That(l.Notice.Height, Is.GreaterThanOrEqualTo(WrongStartNotice - Eps), context);
            }

            Assert.That(l.Notice.Y, Is.GreaterThanOrEqualTo(l.Input.Top - Eps), context + " 칩(안내 아래쪽)이 입력 줄과 겹치지 않는다");
            Assert.That(l.Turn.IsEmpty, Is.False, context + " 차례 글");
            Assert.That(l.Timer.IsEmpty, Is.False, context + " 남은 시간");
            Assert.That(l.GiveUp.IsEmpty, Is.False, context + " 모르겠어요");
        }

        // ───────────────────────── K-5: 가로 키보드 + 세 줄 안내 ─────────────────────────

        [TestCase(FoldLandscapeKeyboard)]
        [TestCase(237.5f)]
        public void K5_FoldLandscape_ThreeLineNotice(float kb)
        {
            var screen = new ScreenMetrics(751f, 475f, keyboard: kb);
            var l = Compute(screen, ThreeLineNotice, true);
            var context = "751x475 kb" + kb;
            Assert.That(l.PromptVisible, Is.False, context);
            AssertNoOverlapInside(screen, l, context);
            AssertInputRow(l, context);
            Assert.That(l.NoticeVisible, Is.True, context);
            Assert.That(l.Notice.Y, Is.GreaterThanOrEqualTo(l.Input.Top - Eps), context);
            var chipsVisible = !l.NextChars.IsEmpty || (l.NoticeChipsInside && !l.NoticeCompact);
            Assert.That(chipsVisible, Is.True, context + " 허용 첫 글자가 보인다");
            Assert.That(l.Turn.IsEmpty, Is.False, context);
            Assert.That(l.Timer.IsEmpty, Is.False, context);
        }

        // ───────────────────────── K-6: 회전 안내 카드 줄이는 순서 ─────────────────────────

        [Test]
        public void K6_PromptParts_ShrinkTurnThenButtonThenMessage()
        {
            const float turn = 36f;
            var full = BattleLayout.PromptParts(200f, turn, true);
            Assert.That(full.Turn, Is.EqualTo(turn));
            Assert.That(full.Button, Is.EqualTo(UiSizes.TouchHeight));
            Assert.That(full.Message, Is.GreaterThanOrEqualTo(BattleLayout.PromptMessageLine));

            var noTurn = BattleLayout.PromptParts(120f, turn, true);
            Assert.That(noTurn.Turn, Is.EqualTo(0f), "1) 차례 글부터");
            Assert.That(noTurn.Button, Is.EqualTo(UiSizes.TouchHeight), "버튼은 아직 그대로");
            Assert.That(noTurn.Message, Is.GreaterThanOrEqualTo(BattleLayout.PromptMessageLine));

            var smallerButton = BattleLayout.PromptParts(100f, turn, true);
            Assert.That(smallerButton.Button, Is.LessThan(UiSizes.TouchHeight), "2) 버튼 높이");
            Assert.That(smallerButton.Button, Is.GreaterThanOrEqualTo(BattleLayout.PromptButtonMin));
            Assert.That(smallerButton.Message, Is.GreaterThanOrEqualTo(BattleLayout.PromptMessageLine - Eps), "문구는 그대로");

            var smallerMessage = BattleLayout.PromptParts(80f, turn, true);
            Assert.That(smallerMessage.Button, Is.EqualTo(BattleLayout.PromptButtonMin), "버튼은 48dp에서 멈춘다");
            Assert.That(smallerMessage.Message, Is.LessThan(BattleLayout.PromptMessageLine), "3) 마지막에 문구");
            Assert.That(smallerMessage.Message, Is.GreaterThan(0f));
        }
    }
}
