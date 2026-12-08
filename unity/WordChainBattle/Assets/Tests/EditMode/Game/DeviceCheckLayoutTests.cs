// 실기기 점검(2026-12-04, 갤럭시 폴드 바깥 화면 — 세로 475×751dp, 가로 751×475dp)에서 나온 문제의 회귀 시험.
//   A: 키보드가 열린 채 돌리면 키보드를 못 알아채 입력 줄이 가렸다 → KeyboardHeightFilter.
//   B: 세로 키보드(약 382dp)에서 단어 카드가 "이 글자로 시작해요" 줄과 겹쳤다 → 겹침 없는 접기 순서.
//   C: 설정 1쪽(360×640)에서 "대결 종목" 제목이 반쯤 잘리고 종목 버튼이 안 보였다 → 제목은 칸 안, 버튼이 보이기 시작, 스크롤 단서.
//   kid-safety #1: 가로 751×475 키보드 + 첫 글자 거절 안내에서 허용 첫 글자가 어디에도 없었다 → 안내 카드 안의 칩은 늘 보인다.
//   kid-safety #10: 이번 판 단어 줄은 오래된 단어부터 뺀다.
// 예시 단어는 평범한 일반어만 쓴다.
using System.Collections.Generic;
using NUnit.Framework;
using WordChainBattle.Visual;

namespace WordChainBattle.Game.Tests
{
    [TestFixture]
    public sealed class DeviceCheckLayoutTests
    {
        private const float Eps = 0.01f;

        /// <summary>폴드 바깥 화면 세로 키보드: 1972px 중 1004px(2.625배) ≈ 382dp.</summary>
        private const float FoldPortraitKeyboard = 382f;

        /// <summary>첫 글자 거절 안내: 문구 두 줄(78) + 칩 줄(56) + 여백 — BattleScreen.MeasureNotice와 같은 셈.</summary>
        private const float WrongStartNotice = 8f + 78f + 4f + 56f;

        /// <summary>같은 안내에 다시 띄운 단어 줄(52)까지.</summary>
        private const float WrongStartNoticeWithWord = WrongStartNotice + 4f + 52f;

        private static BattleLayout Compute(ScreenMetrics screen, float full, float essential, bool showsChars, float turnWidth = 160f)
        {
            return BattleLayout.Compute(new BattleLayoutRequest
            {
                Screen = screen,
                NoticeFullAt = full > 0f ? _ => full : (System.Func<float, float>)null,
                NoticeEssentialAt = essential > 0f ? _ => essential : (System.Func<float, float>)null,
                NoticeShowsChars = showsChars,
                WordLines = 1,
                TurnWidth = turnWidth,
                TimerCaptionWidth = 200f, // "시간이 얼마 안 남았어요"(18dp) 정도
                NextCaptionWidth = 150f,
            });
        }

        private static void AssertAllowedCharsVisible(BattleLayout l, string context)
        {
            var inRow = !l.NextChars.IsEmpty;
            var inNotice = l.NoticeVisible && !l.NoticeCompact;
            Assert.That(inRow || inNotice, Is.True, context + " 허용 첫 글자가 어딘가에 보인다");
        }

        private static void AssertTypingEssentials(ScreenMetrics screen, BattleLayout l, string context)
        {
            var boxes = ScreenLayoutTests.VisibleBoxes(l, true);
            ScreenLayoutTests.AssertNoOverlap(boxes, context);
            foreach (var (name, box) in boxes)
            {
                ScreenLayoutTests.AssertInside(screen.Safe, box, context + " " + name);
            }

            Assert.That(l.PromptVisible, Is.False, context);
            Assert.That(l.Turn.IsEmpty, Is.False, context + " 차례 글");
            Assert.That(l.Timer.IsEmpty, Is.False, context + " 남은 시간");
            Assert.That(l.Input.Y, Is.EqualTo(screen.UsableBottom + BattleLayout.TouchGap).Within(Eps), context + " 입력 줄은 키보드 바로 위");
        }

        // ───────────────────────── B: 세로 키보드 ─────────────────────────

        [TestCase(0f)]
        [TestCase(24f)]
        public void FoldPortraitKeyboard_NoNotice_NothingOverlapsAndScoreStays(float safeTop)
        {
            var screen = new ScreenMetrics(475f, 751f, safeTop: safeTop, keyboard: FoldPortraitKeyboard);
            var l = Compute(screen, 0f, 0f, false);
            var context = "475x751 kb382 top" + safeTop;
            AssertTypingEssentials(screen, l, context);
            Assert.That(l.NextChars.IsEmpty, Is.False, context + " ④ 줄");
            Assert.That(l.WordPanel.Overlaps(l.NextPanel), Is.False, context + " 단어 카드와 ④ 줄(기기 점검 B)");
            Assert.That(l.Word.IsEmpty, Is.False, context + " 안내가 없으면 단어도 보인다");

            // kid-safety #3: 위 줄이 안 들어가면 점수 한 줄(그만하기는 숨김).
            if (!l.TopBarVisible)
            {
                Assert.That(l.BadgesVisible && l.BadgesCompact, Is.True, context + " 점수 한 줄");
                Assert.That(l.Badge0.Height, Is.GreaterThanOrEqualTo(BattleLayout.ScoreLine - Eps), context);
            }
        }

        [TestCase(0f, false)]
        [TestCase(0f, true)]
        [TestCase(24f, false)]
        [TestCase(24f, true)]
        public void FoldPortraitKeyboard_WrongStartChar_KeepsChipsTurnAndTimer(float safeTop, bool withWord)
        {
            var screen = new ScreenMetrics(475f, 751f, safeTop: safeTop, keyboard: FoldPortraitKeyboard);
            var full = withWord ? WrongStartNoticeWithWord : WrongStartNotice;
            var l = Compute(screen, full, WrongStartNotice, true);
            var context = $"475x751 kb382 top{safeTop} word{withWord}";
            AssertTypingEssentials(screen, l, context);
            Assert.That(l.NoticeVisible, Is.True, context);
            Assert.That(l.NoticeCompact, Is.False, context + " 안내(문구 + 칩)는 줄이지 않는다");
            Assert.That(l.Notice.Height, Is.GreaterThanOrEqualTo(WrongStartNotice - Eps), context);
            AssertAllowedCharsVisible(l, context);
            if (withWord)
            {
                Assert.That(l.NoticeShowsWord, Is.False, context + " 다시 띄운 단어 줄을 먼저 접는다(kid-safety #1)");
            }
        }

        // ───────────────────────── kid-safety #1: 가로 키보드 + 첫 글자 거절 ─────────────────────────

        [TestCase(false)]
        [TestCase(true)]
        public void FoldLandscapeKeyboard_WrongStartChar_ChipsStayInsideTheNotice(bool withWord)
        {
            var screen = new ScreenMetrics(751f, 475f, keyboard: 237.5f);
            var full = withWord ? WrongStartNoticeWithWord : WrongStartNotice;
            var l = Compute(screen, full, WrongStartNotice, true);
            var context = "751x475 kb237.5 word" + withWord + " → " + l.Arrangement;
            Assert.That(l.Arrangement, Is.EqualTo(BattleArrangement.LandscapeKeyboard), context);
            AssertTypingEssentials(screen, l, context);
            Assert.That(l.NoticeVisible, Is.True, context);
            Assert.That(l.NoticeCompact, Is.False, context + " 칩이 잘리지 않는다");
            Assert.That(l.Notice.Height, Is.GreaterThanOrEqualTo(WrongStartNotice - Eps), context);
            Assert.That(l.Input.Height, Is.GreaterThanOrEqualTo(UiSizes.MinBattleButton), context);
            if (withWord)
            {
                Assert.That(l.NoticeShowsWord, Is.False, context + " 단어 줄을 먼저 접는다");
            }
        }

        [Test]
        public void FoldLandscapeKeyboard_LongTurnLabel_StillFits()
        {
            // 긴 닉네임("○○○○ 차례예요")도 오른쪽 열에서 줄을 바꿔 들어간다.
            var screen = new ScreenMetrics(751f, 475f, keyboard: 237.5f);
            var l = Compute(screen, WrongStartNotice, WrongStartNotice, true, turnWidth: 320f);
            AssertTypingEssentials(screen, l, "long turn");
            AssertAllowedCharsVisible(l, "long turn");
        }

        // ───────────────────────── D·G: 연출 중 ─────────────────────────

        [Test]
        public void Presenting_HidesChipsWordAndTimer_ButKeepsTheNotice()
        {
            foreach (var screen in new[]
                     {
                         new ScreenMetrics(751f, 475f), new ScreenMetrics(751f, 475f, keyboard: 237.5f),
                         new ScreenMetrics(475f, 751f, keyboard: FoldPortraitKeyboard), new ScreenMetrics(360f, 640f, keyboard: 260f),
                     })
            {
                var l = BattleLayout.Compute(new BattleLayoutRequest { Screen = screen, Presenting = true, NoticeHeight = 120f, WordLines = 1 });
                var context = screen.ToString();
                Assert.That(l.NextChars.IsEmpty && l.NextPanel.IsEmpty, Is.True, context + " 칩이 무대 위에 뜨지 않는다");
                Assert.That(l.WordVisible, Is.False, context);
                Assert.That(l.Timer.IsEmpty, Is.True, context + " 멈춘 시간을 보이지 않는다");
                Assert.That(l.NoticeVisible, Is.True, context + " 안내는 보인다");
                Assert.That(l.Stage.Overlaps(l.Notice), Is.False, context);
            }
        }

        // ───────────────────────── C: 설정 1쪽 360×640 ─────────────────────────

        [Test]
        public void SetupPlayersPage_360x640_HeaderFitsAndModesPeek()
        {
            var screen = new ScreenMetrics(360f, 640f);
            var setup = SetupLayout.Compute(screen, 0f);
            var viewport = setup.Viewport;
            Assert.That(setup.NavVisible, Is.True);
            Assert.That(viewport.Y, Is.GreaterThanOrEqualTo(setup.NavMain.Top - Eps), "내용 칸은 아래 버튼 위에서 끝난다");
            Assert.That(viewport.Y, Is.GreaterThanOrEqualTo(setup.NavStart.Top - Eps));

            // "대결 종목"(22dp 굵게 → 36dp), 종목 버튼 4개(88dp).
            var page = PlayersPageLayout.Compute(viewport.Width, 36f, PlayersPageLayout.ModeButtonMinHeight, 4);
            Assert.That(page.CompactCards, Is.True, "좁은 폭은 낮은 자리 카드");
            Assert.That(page.ModeHeader.Y + page.ModeHeader.Height, Is.LessThanOrEqualTo(viewport.Height + Eps),
                "제목이 첫 화면 안에 다 보인다(반쯤 잘리지 않는다)");
            var peek = viewport.Height - page.Modes.Y;
            Assert.That(peek, Is.GreaterThanOrEqualTo(24f), "종목 버튼이 첫 화면에서 보이기 시작한다");

            for (var i = 0; i < page.ModeButtons.Count; i++)
            {
                Assert.That(page.ModeButtons[i].Width, Is.GreaterThanOrEqualTo(UiSizes.MinTouch), "종목 버튼 " + i);
                Assert.That(page.ModeButtons[i].Height, Is.GreaterThanOrEqualTo(UiSizes.TouchHeight), "종목 버튼 " + i);
            }

            for (var i = 0; i < 2; i++)
            {
                var card = new LayoutBox(0f, 0f, page.Seats[i].Width, page.Seats[i].Height);
                foreach (var part in new[] { page.SeatLabel, page.SeatName, page.SeatButton })
                {
                    Assert.That(card.Contains(part), Is.True, "자리 카드 " + i + " " + part);
                }

                Assert.That(page.SeatButton.Height, Is.GreaterThanOrEqualTo(UiSizes.TouchHeight));
                Assert.That(page.SeatButton.Overlaps(page.SeatName), Is.False);
            }

            // 내용이 칸보다 길다 → 스크롤 단서(막대 + 아래 흐림)가 보인다. 맨 아래에서는 흐림이 사라진다.
            Assert.That(page.TotalHeight, Is.GreaterThan(viewport.Height));
            var top = ScrollHintState.Compute(viewport.Height, page.TotalHeight, 0f);
            Assert.That(top.Overflows, Is.True);
            Assert.That(top.MoreBelow, Is.True);
            var bottom = ScrollHintState.Compute(viewport.Height, page.TotalHeight, page.TotalHeight - viewport.Height);
            Assert.That(bottom.MoreBelow, Is.False);
            Assert.That(bottom.ScrolledRatio, Is.EqualTo(1f).Within(1e-4));
            Assert.That(ScrollHintState.Compute(400f, 300f, 0f).Overflows, Is.False, "다 들어가면 단서 없음");
        }

        [Test]
        public void SetupPlayersPage_WideIsSideBySideAndNothingOverlaps()
        {
            foreach (var width in new[] { 328f, 451f, 568f, 900f })
            {
                var page = PlayersPageLayout.Compute(width, 36f, 100f, 4);
                var boxes = new List<(string, LayoutBox)>
                {
                    ("Seat0", page.Seats[0]), ("Seat1", page.Seats[1]), ("Header", page.ModeHeader), ("Modes", page.Modes),
                };
                ScreenLayoutTests.AssertNoOverlap(boxes, "w" + width);
                Assert.That(page.SideBySide, Is.EqualTo(width >= PlayersPageLayout.SideBySideWidth), "w" + width);
                Assert.That(page.TotalHeight, Is.GreaterThanOrEqualTo(page.Modes.Y + page.Modes.Height - Eps), "w" + width);
            }
        }

        // ───────────────────────── A: 회전 중 키보드 ─────────────────────────

        [Test]
        public void KeyboardFilter_RotationWithKeyboardOpen_StaysOpenAndAsksToRefocus()
        {
            var f = new KeyboardHeightFilter();
            const int pw = 1247, ph = 1972; // 세로(픽셀)
            Assert.That(f.Update(1004f, true, pw, ph, 0.016f), Is.EqualTo(1004f));

            // 돌린 첫 프레임: Unity가 키보드를 "안 보임"으로 알린다 → 새 방향 비율 값으로 열림 유지 + 입력창 다시 활성화.
            var px = f.Update(0f, false, ph, pw, 0.016f);
            Assert.That(px, Is.EqualTo(pw * KeyboardHeightFilter.LandscapeFallbackRatio).Within(0.5f));
            Assert.That(f.RefocusRequested, Is.True, "입력창을 다시 활성화해 키보드를 다시 연다");
            Assert.That(f.Restoring, Is.True);

            // 기다리는 동안에도 열림 유지, 간격마다 다시 요청.
            var asked = 0;
            for (var t = 0f; t < 0.9f; t += 0.1f)
            {
                Assert.That(f.Update(0f, false, ph, pw, 0.1f), Is.GreaterThan(0f));
                asked += f.RefocusRequested ? 1 : 0;
            }

            Assert.That(asked, Is.GreaterThanOrEqualTo(2));

            // 키보드가 새 방향에서 다시 보이면 그 값.
            Assert.That(f.Update(600f, true, ph, pw, 0.016f), Is.EqualTo(600f));
            Assert.That(f.Restoring, Is.False);
        }

        [Test]
        public void KeyboardFilter_StaleHeightAfterRotation_UsesTheNewOrientation()
        {
            var f = new KeyboardHeightFilter();
            f.Update(600f, true, 1972, 1247, 0.016f); // 가로
            var px = f.Update(600f, true, 1247, 1972, 0.016f); // 세로로 돌렸는데 옛 값
            Assert.That(px, Is.EqualTo(1972 * KeyboardHeightFilter.PortraitFallbackRatio).Within(0.5f));
            Assert.That(f.Update(1004f, true, 1247, 1972, 0.016f), Is.EqualTo(1004f), "새 값이 오면 그 값");
        }

        [Test]
        public void KeyboardFilter_ClosedOnPurpose_IsNotRestored()
        {
            var f = new KeyboardHeightFilter();
            f.Update(1004f, true, 1247, 1972, 0.016f);
            f.Update(0f, false, 1972, 1247, 0.016f);
            f.CancelRestore(); // "키보드 닫기"
            for (var i = 0; i < 10; i++)
            {
                f.Update(0f, false, 1972, 1247, 0.1f);
                Assert.That(f.RefocusRequested, Is.False);
            }

            Assert.That(f.Pixels, Is.EqualTo(0f), "잠깐 뒤 키보드 없음 배치");
        }

        [Test]
        public void KeyboardFilter_RotationWithoutKeyboard_DoesNothing()
        {
            var f = new KeyboardHeightFilter();
            f.Update(0f, false, 1247, 1972, 0.016f);
            f.Update(0f, false, 1972, 1247, 0.016f);
            Assert.That(f.RefocusRequested, Is.False);
            Assert.That(f.Pixels, Is.EqualTo(0f));
        }

        [Test]
        public void KeyboardFilter_GivesUpAfterTheSettleWindow()
        {
            var f = new KeyboardHeightFilter();
            f.Update(1004f, true, 1247, 1972, 0.016f);
            for (var t = 0f; t < KeyboardHeightFilter.SettleSeconds + KeyboardHeightFilter.HideDelaySeconds + 0.5f; t += 0.1f)
            {
                f.Update(0f, false, 1972, 1247, 0.1f);
            }

            Assert.That(f.Pixels, Is.EqualTo(0f), "끝내 안 열리면 키보드 없음 배치로");
            Assert.That(f.Restoring, Is.False);
        }

        // ───────────────────────── kid-safety #10: 최근 단어 줄 ─────────────────────────

        [Test]
        public void RecentWordsTrail_DropsTheOldestAndKeepsTheLatest()
        {
            var words = new[] { "기차", "차표", "표지", "지도", "도토리", "리본" };
            float Measure(string s) => s.Length * 10f;

            var wide = RecentWordsTrail.Build("2번째 판", words, 1000f, Measure);
            Assert.That(wide, Does.StartWith("2번째 판"));
            Assert.That(wide, Does.EndWith("리본"));
            Assert.That(wide, Does.Contain("기차"));

            var narrow = RecentWordsTrail.Build("2번째 판", words, 200f, Measure);
            Assert.That(narrow, Does.EndWith("도토리 → 리본"), narrow);
            Assert.That(narrow, Does.Contain(RecentWordsTrail.Ellipsis));
            Assert.That(narrow, Does.Not.Contain("기차"));
            Assert.That(Measure(narrow), Is.LessThanOrEqualTo(200f));

            var tiny = RecentWordsTrail.Build("2번째 판", words, 40f, Measure);
            Assert.That(tiny, Does.EndWith("리본"), "가장 최근 단어는 늘 남는다");
            Assert.That(tiny, Does.Not.StartWith("2번째 판"), "모자라면 판 표시를 뺀다");

            Assert.That(RecentWordsTrail.Build("1번째 판", new string[0], 200f, Measure), Is.EqualTo("1번째 판"));
        }

        // ───────────────────────── 문구 ─────────────────────────

        [Test]
        public void Wording_PlaceholderIsShortAndCloseKeyboardExists()
        {
            Assert.That(GameText.InputPlaceholder, Is.EqualTo("단어를 써요"));
            Assert.That(GameText.CloseKeyboardButton, Is.EqualTo("키보드 닫기"));
        }
    }
}
