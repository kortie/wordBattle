// 화면 조작 → 엔진에 보내는 명령.
// 근거: ffi-contract §4.3(give_up_turn), §4.4(tick, "Unity가 지킬 것" 1~6), §4.5(forfeit), architecture.md §6.4·§9.3, ADR-0008.
using System.Linq;
using NUnit.Framework;
using WordChainBattle.Bridge;

namespace WordChainBattle.Game.Tests
{
    [TestFixture]
    public sealed class BattleSessionCommandTests
    {
        // ───────────── tick ─────────────

        [Test]
        public void Tick_EachPlayingFrameSendsItsElapsedMilliseconds()
        {
            var h = Harness.Playing();
            var before = h.CommandCount;

            h.Session.Update(0.1f);
            h.Session.Update(0.05f);

            Assert.That(h.TicksSince(before).Select(t => t.ElapsedMs), Is.EqualTo(new[] { 100u, 50u }));
        }

        [Test]
        public void Tick_FrameOver250ms_IsCappedAt250()
        {
            // §4.4의 3: 한 프레임이 250ms를 넘으면 250ms만.
            var h = Harness.Playing();
            var before = h.CommandCount;

            h.Session.Update(3.0f);

            Assert.That(h.TicksSince(before).Single().ElapsedMs, Is.EqualTo(250u));
        }

        [TestCase(0f)]
        [TestCase(-0.5f)]
        [TestCase(float.NaN)]
        [TestCase(float.NegativeInfinity)]
        public void Tick_ZeroNegativeOrNaNFrame_SendsNothing(float delta)
        {
            var h = Harness.Playing();
            var before = h.CommandCount;

            h.Session.Update(delta);

            Assert.That(h.TicksSince(before), Is.Empty);
        }

        [Test]
        public void Tick_NegativeFrameDoesNotEatIntoLaterTime()
        {
            var h = Harness.Playing();
            var before = h.CommandCount;

            h.Session.Update(-1f);
            h.Session.Update(0.1f);

            Assert.That(h.TicksSince(before).Single().ElapsedMs, Is.EqualTo(100u));
        }

        [Test]
        public void Tick_NotSentBeforeStartOrDuringIntro()
        {
            var h = new Harness();
            h.Session.Update(0.1f);
            Assert.That(h.Engine.Received, Is.Empty, "대결 시작 전");

            h.Enqueue(Wire.Response(Wire.Timer(0, 20000), Wire.MatchStarted(0, "기차", new[] { "차" })));
            h.Session.Start(7);
            var before = h.CommandCount;
            h.Session.Update(Harness.IntroSeconds / 2);
            h.Session.Update(Harness.IntroSeconds / 2);

            Assert.That(h.TicksSince(before), Is.Empty, "§4.4의 4: 대결 시작 연출 동안 tick 없음");

            h.Session.Update(0.1f);
            Assert.That(h.TicksSince(before).Single().ElapsedMs, Is.EqualTo(100u));
        }

        [Test]
        public void Tick_NotSentWhenStartFailed()
        {
            var h = new Harness();
            h.Engine.EnqueueError(WordChainErrorCodes.NoStartWord);
            h.Session.Start(1);
            var before = h.CommandCount;

            h.Session.Update(0.1f);

            Assert.That(h.CommandsSince(before), Is.Empty);
        }

        [Test]
        public void Tick_ContinuesWhileGiveUpConfirmationIsOpen()
        {
            var h = Harness.Playing();
            h.Session.RequestGiveUp();
            Assert.That(h.View.Dialog, Is.EqualTo(BattleDialog.ConfirmGiveUp));
            var before = h.CommandCount;

            h.Session.Update(0.1f);

            Assert.That(h.TicksSince(before).Single().ElapsedMs, Is.EqualTo(100u), "§4.4의 5: 한 번 더 묻는 동안에도 시간은 흐른다");
        }

        [Test]
        public void Tick_ContinuesWhileForfeitChoiceIsOpen()
        {
            var h = Harness.Playing();
            h.Session.RequestForfeit();
            Assert.That(h.View.Dialog, Is.EqualTo(BattleDialog.ChooseForfeit));
            var before = h.CommandCount;

            h.Session.Update(0.1f);

            Assert.That(h.TicksSince(before).Single().ElapsedMs, Is.EqualTo(100u));
        }

        [Test]
        public void Tick_NotSentWhileAppIsPaused_AndFirstFrameAfterResumeIsDropped()
        {
            // §4.4의 4: 앱이 뒤로 가 있는 동안 보내지 않고, 돌아온 뒤 첫 프레임의 경과 시간은 버린다.
            var h = Harness.Playing();
            var before = h.CommandCount;

            h.Session.SetAppPaused(true);
            h.Session.Update(0.1f);
            h.Session.Update(0.1f);
            Assert.That(h.TicksSince(before), Is.Empty, "뒤로 가 있는 동안");

            h.Session.SetAppPaused(false);
            h.Session.Update(0.2f);
            Assert.That(h.TicksSince(before), Is.Empty, "돌아온 뒤 첫 프레임");

            h.Session.Update(0.1f);
            Assert.That(h.TicksSince(before).Single().ElapsedMs, Is.EqualTo(100u));
        }

        [Test]
        public void Tick_SubMillisecondRemainderCarriesToTheNextTick()
        {
            var h = Harness.Playing();
            var before = h.CommandCount;

            h.Session.Update(0.0004f);
            h.Session.Update(0.0004f);
            h.Session.Update(0.0004f);

            var ticks = h.TicksSince(before);
            Assert.That(ticks.Select(t => t.ElapsedMs).Sum(t => (long)t), Is.EqualTo(1L), "0.4ms × 3 = 1.2ms → 1ms 보냄");
        }

        [Test]
        public void Tick_ElapsedMsIsAlwaysWithinTheContractRange()
        {
            // §4.4: elapsed_ms는 0 ~ 2^32−1의 정수. 음수가 나갈 수 없다(uint).
            var h = Harness.Playing();
            var before = h.CommandCount;
            foreach (var d in new[] { 0.016f, float.PositiveInfinity, float.MaxValue, 1e-7f, 0.2501f })
            {
                h.Session.Update(d);
            }

            Assert.That(h.TicksSince(before).All(t => t.ElapsedMs <= 250u), Is.True);
        }

        [Test]
        public void EngineError_StopsTheMatch_NoMoreTicks()
        {
            // ffi-contract §6.3: internal_error면 그 엔진을 더 쓸 수 없다. 오류 뒤에 tick을 계속 보내지 않는다.
            var h = Harness.Playing();
            h.Engine.AutoAnswerTicks = false;
            h.Engine.EnqueueError(WordChainErrorCodes.InternalError);
            h.Session.Update(0.1f);
            var before = h.CommandCount;

            h.Session.Update(0.1f);
            h.Session.Submit("차표");

            Assert.That(h.View.Phase, Is.EqualTo(BattlePhase.Error));
            Assert.That(h.View.EngineUnusable, Is.True);
            Assert.That(h.CommandsSince(before), Is.Empty);
        }

        // ───────────── '모르겠어요' (give_up_turn) ─────────────

        [Test]
        public void GiveUp_AsksFirstAndThenSendsGiveUpTurnForTheCurrentPlayer()
        {
            var h = Harness.Playing(firstPlayer: 1);
            var before = h.CommandCount;

            h.Session.RequestGiveUp();
            Assert.That(h.CommandsSince(before), Is.Empty, "한 번 더 묻는 동안은 보내지 않는다");

            h.Enqueue(Wire.Response(Wire.Timer(1, 20000), Wire.Hit(0, 1, 1, 0, "gave_up"), Wire.Reset(2, 1, "녹차", new[] { "차" })));
            h.Session.ConfirmGiveUp();

            var cmd = h.CommandsSince(before).Single();
            Assert.That(cmd, Is.InstanceOf<GiveUpTurnCommand>());
            Assert.That(((GiveUpTurnCommand)cmd).Player, Is.EqualTo(1));
        }

        [Test]
        public void GiveUp_Cancelled_SendsNothing()
        {
            var h = Harness.Playing();
            var before = h.CommandCount;

            h.Session.RequestGiveUp();
            h.Session.CancelDialog();
            h.Session.ConfirmGiveUp();

            Assert.That(h.CommandsSince(before), Is.Empty);
            Assert.That(h.View.Dialog, Is.EqualTo(BattleDialog.None));
        }

        [Test]
        public void GiveUp_ConfirmationLeftOpenAcrossATimeout_DoesNotGiveUpTheNextRound()
        {
            // 묻는 동안 시간이 다 돼 타격·라운드 리셋이 지나갔다면, 늦게 누른 "네"가 새 라운드 선공의 턴을 포기시키면 안 된다
            // (game-rules §8.1: 턴 실패는 시간 초과 또는 그 턴의 '모르겠어요'뿐).
            var h = Harness.Playing();
            h.Engine.AutoAnswerTicks = false;
            h.Session.RequestGiveUp();
            h.Enqueue(Wire.Response(Wire.Timer(0, 20000), Wire.Hit(1, 0, 0, 1, "timeout"), Wire.Reset(2, 0, "녹차", new[] { "차" })));
            h.Session.Update(0.1f);
            h.Session.Update(Harness.HitSeconds);
            Assert.That(h.View.Phase, Is.EqualTo(BattlePhase.Playing));
            var before = h.CommandCount;

            h.Session.ConfirmGiveUp();

            Assert.That(h.CommandsSince(before).OfType<GiveUpTurnCommand>(), Is.Empty);
        }

        [Test]
        public void GiveUp_ConfirmationLeftOpenAcrossAnAcceptedWord_DoesNotGiveUpTheOpponentsTurn()
        {
            var h = Harness.Playing();
            h.Session.RequestGiveUp();
            h.Enqueue(Wire.Response(Wire.Timer(1, 20000), Wire.Accepted(0, "차표", new[] { "표" }, 1)));
            h.Session.Submit("차표");
            var before = h.CommandCount;

            h.Session.ConfirmGiveUp();

            Assert.That(h.CommandsSince(before).OfType<GiveUpTurnCommand>(), Is.Empty);
        }

        // ───────────── "그만하기" (forfeit) ─────────────

        [TestCase(0, 0)]
        [TestCase(0, 1)]
        [TestCase(1, 0)]
        [TestCase(1, 1)]
        public void Forfeit_SendsForfeitForTheChosenPlayerWhoeverTurnItIs(int currentPlayer, int chosen)
        {
            // §4.5: 어느 쪽 턴이든 보낼 수 있다. 누가 그만하는지는 고른 선수다(지금 턴의 선수가 아니라).
            var h = Harness.Playing(firstPlayer: currentPlayer);
            var before = h.CommandCount;
            h.Session.RequestForfeit();
            Assert.That(h.CommandsSince(before), Is.Empty, "누가 그만하는지 고르기 전에는 보내지 않는다");
            h.Enqueue(Wire.Response(null, Wire.Ended(1 - chosen, "forfeit", 0, 0)));

            h.Session.ConfirmForfeit(chosen);

            var cmd = h.CommandsSince(before).Single();
            Assert.That(cmd, Is.InstanceOf<ForfeitCommand>());
            Assert.That(((ForfeitCommand)cmd).Player, Is.EqualTo(chosen));
        }

        [Test]
        public void Forfeit_Continue_SendsNothing()
        {
            var h = Harness.Playing();
            var before = h.CommandCount;

            h.Session.RequestForfeit();
            h.Session.CancelDialog();
            h.Session.ConfirmForfeit(0);

            Assert.That(h.CommandsSince(before), Is.Empty);
        }

        [Test]
        public void GiveUpAndForfeit_AreDifferentCommands()
        {
            // ADR-0008: '모르겠어요' = 이번 턴만, "그만하기" = 대결 전체.
            var h = Harness.Playing();
            h.Enqueue(Wire.Response(Wire.Timer(0, 20000), Wire.Hit(1, 0, 0, 1, "gave_up"), Wire.Reset(2, 0, "녹차", new[] { "차" })));
            h.Session.RequestGiveUp();
            h.Session.ConfirmGiveUp();
            h.Session.Update(Harness.HitSeconds);
            h.Enqueue(Wire.Response(null, Wire.Ended(1, "forfeit", 0, 1)));
            h.Session.RequestForfeit();
            h.Session.ConfirmForfeit(0);

            var types = h.Engine.Received.Where(c => !(c is TickCommand)).Select(c => c.Type).ToArray();
            Assert.That(types, Is.EqualTo(new[] { "start_match", "give_up_turn", "forfeit" }));
        }

        // ───────────── submit_word ─────────────

        [Test]
        public void Submit_EmptyText_SendsNothing()
        {
            var h = Harness.Playing();
            var before = h.CommandCount;

            h.Session.Submit(string.Empty);
            h.Session.Submit(null);

            Assert.That(h.CommandsSince(before), Is.Empty);
        }

        [Test]
        public void Submit_DuringIntro_SendsNothing()
        {
            var h = Harness.Started();
            var before = h.CommandCount;

            h.Session.Submit("차표");

            Assert.That(h.CommandsSince(before), Is.Empty);
        }
    }
}
