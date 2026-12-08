// 회전해도 대결이 그대로인가(ADR-0028 §6).
// 화면은 회전 때 요소를 새로 만들지 않고 BattleScreenLayout으로 위치만 다시 계산한다. 여기서는 그 계산과 세션을 함께 돌려,
// 회전(세로 → 가로 → 세로, 키보드 열림·닫힘)이 엔진에 tick 말고는 아무 명령도 보내지 않고
// 입력 글자·안내·확인 창·남은 시간·차례가 그대로인지 본다.
using System.Linq;
using NUnit.Framework;
using WordChainBattle.Bridge;
using WordChainBattle.Visual;

namespace WordChainBattle.Game.Tests
{
    [TestFixture]
    public sealed class RotationTests
    {
        private static readonly ScreenMetrics Portrait = new ScreenMetrics(360f, 640f);
        private static readonly ScreenMetrics PortraitKeyboard = new ScreenMetrics(360f, 640f, keyboard: 260f);
        private static readonly ScreenMetrics Landscape = new ScreenMetrics(640f, 360f);
        private static readonly ScreenMetrics LandscapeKeyboard = new ScreenMetrics(640f, 360f, keyboard: 180f);
        private static readonly ScreenMetrics FoldLandscapeKeyboard = new ScreenMetrics(751f, 475f, keyboard: 237.5f);

        private static readonly ScreenMetrics[] Cycle =
        {
            PortraitKeyboard, LandscapeKeyboard, FoldLandscapeKeyboard, Landscape, Portrait, PortraitKeyboard,
        };

        /// <summary>P0 차례, "기차" 다음, "사과"를 써서 거절당한 뒤 다시 "차" 까지 쓰고 있는 상태.</summary>
        private static Harness TypingAfterReject()
        {
            var h = Harness.Playing();
            h.Engine.AutoAnswerTicks = true;
            h.Enqueue(Wire.Response(Wire.Timer(0, 12000), Wire.Rejected(0, RejectReason.WrongStartChar, "사과")));
            h.Session.Submit("사과");
            h.Session.OnInputEdited("차");
            return h;
        }

        [Test]
        public void Rotation_SendsOnlyTicks_AndKeepsInputNoticeAndTurn()
        {
            var h = TypingAfterReject();
            var notice = h.View.Notice;
            var input = h.View.InputText;
            var player = h.View.CurrentPlayer;
            var word = h.View.CurrentWord;
            var before = h.CommandCount;

            foreach (var screen in Cycle)
            {
                // 화면이 하는 일: 크기가 바뀐 프레임에 배치를 다시 계산하고, 평소처럼 시간을 보낸다.
                var layout = BattleScreenLayout.Compute(h.View, screen, 120f, 1);
                h.Session.Update(0.1f);

                Assert.That(h.View.Phase, Is.EqualTo(BattlePhase.Playing), screen.ToString());
                Assert.That(h.View.InputText, Is.EqualTo(input), screen + " 입력 글자 그대로");
                Assert.That(h.View.Notice.Message, Is.EqualTo(notice.Message), screen + " 안내 그대로");
                Assert.That(h.View.Notice.Word, Is.EqualTo(notice.Word), screen.ToString());
                Assert.That(h.View.CurrentPlayer, Is.EqualTo(player), screen + " 차례 그대로");
                Assert.That(h.View.CurrentWord, Is.EqualTo(word), screen.ToString());
                Assert.That(h.View.Dialog, Is.EqualTo(BattleDialog.None), screen.ToString());

                // 누구 차례인지 보이는 자리(단어 칸의 차례 글줄)가 있다 — 회전 안내 배치만 예외(입력창이 안내 아래에서 기다린다).
                if (layout.Arrangement != BattleArrangement.RotatePrompt)
                {
                    Assert.That(layout.Turn.IsEmpty, Is.False, screen + " " + layout.Arrangement);
                }
            }

            var sent = h.CommandsSince(before);
            Assert.That(sent, Is.Not.Empty, "시간은 계속 흐른다(tick)");
            Assert.That(sent.All(c => c is TickCommand), Is.True, "회전으로 tick 말고 다른 명령이 가지 않는다: " +
                string.Join(", ", sent.Select(c => c.GetType().Name)));
        }

        [Test]
        public void Rotation_KeepsAnOpenDialog_AndItsTimerSlot()
        {
            var h = TypingAfterReject();
            h.Session.RequestGiveUp();
            Assert.That(h.View.Dialog, Is.EqualTo(BattleDialog.ConfirmGiveUp));
            var before = h.CommandCount;

            foreach (var screen in new[] { Portrait, Landscape, Portrait })
            {
                var layout = BattleScreenLayout.Compute(h.View, screen, 120f, 1);
                h.Session.Update(0.1f);
                Assert.That(h.View.Dialog, Is.EqualTo(BattleDialog.ConfirmGiveUp), screen + " 창은 닫히거나 눌린 것으로 처리되지 않는다");
                Assert.That(layout.Timer.IsEmpty, Is.False, screen + " 묻는 동안에도 남은 시간이 보인다");
                var region = DialogLayout.RegionAvoiding(screen.Safe, layout.Timer);
                Assert.That(region.Overlaps(layout.Timer), Is.False, screen.ToString());
            }

            Assert.That(h.CommandsSince(before).All(c => c is TickCommand), Is.True);
        }

        [Test]
        public void Rotation_TimerKeepsCountingFromTheEngineValue()
        {
            var h = Harness.Playing();
            h.Engine.AutoAnswerTicks = false;
            h.Enqueue(Wire.Response(Wire.Timer(0, 15000)));
            h.Session.Update(0.1f);
            Assert.That(h.View.RemainingMs, Is.EqualTo(15000L));

            BattleScreenLayout.Compute(h.View, Landscape, 0f, 1);
            BattleScreenLayout.Compute(h.View, Portrait, 0f, 1);
            Assert.That(h.View.RemainingMs, Is.EqualTo(15000L), "배치 계산은 시간을 건드리지 않는다(되돌리지도 멈추지도 않는다)");

            h.Enqueue(Wire.Response(Wire.Timer(0, 14900)));
            h.Session.Update(0.1f);
            Assert.That(h.View.RemainingMs, Is.EqualTo(14900L), "엔진 timer 값 그대로 이어진다");
        }

        [Test]
        public void Presenting_ExpandsTheStageInEveryArrangement()
        {
            var h = Harness.Started();
            Assert.That(BattleScreenLayout.IsPresenting(h.View.Phase), Is.True, "시작 연출");
            foreach (var screen in Cycle)
            {
                var layout = BattleScreenLayout.Compute(h.View, screen, 120f, 1);
                Assert.That(layout.StageVisible, Is.True, screen.ToString());
                Assert.That(layout.StageExpanded, Is.True, screen.ToString());
                Assert.That(layout.PromptVisible, Is.False, screen + " 연출은 가리지 않는다");
            }
        }

        [Test]
        public void NoNotice_IgnoresTheMeasuredNoticeHeight()
        {
            var h = Harness.Playing();
            if (h.View.Notice.Kind != NoticeKind.None)
            {
                return; // 시작 안내가 떠 있다 — 안내 높이를 쓰는 경우는 ScreenLayoutTests가 본다
            }

            var a = BattleScreenLayout.Compute(h.View, Portrait, 500f, 1);
            var b = BattleScreenLayout.Compute(h.View, Portrait, 0f, 1);
            Assert.That(a.Stage, Is.EqualTo(b.Stage));
        }
    }
}
