// 이벤트 → 화면 상태 (BattleSession / BattleViewState).
// 근거: architecture.md P1·§6.4(Unity는 규칙 값을 계산하지 않는다), ffi-contract §3(timer), §5.1~§5.8, game-rules §8.
using System.Linq;
using NUnit.Framework;
using WordChainBattle.Bridge;

namespace WordChainBattle.Game.Tests
{
    [TestFixture]
    public sealed class BattleSessionEventTests
    {
        // ───────────── match_started (§5.1) ─────────────

        [Test]
        public void MatchStarted_ViewTakesFirstPlayerStartWordNextCharsAndHitsToWinFromEvent()
        {
            // 일부러 규칙으로는 나올 수 없는 next_chars("기차" → ["차","뷁"])와 hits_to_win 5를 준다: C#이 계산하지 않고 그대로 쓰는지.
            var h = Harness.Started(firstPlayer: 1, startWord: "기차", nextChars: new[] { "차", "뷁" }, hitsToWin: 5);

            Assert.That(h.View.Phase, Is.EqualTo(BattlePhase.Intro));
            Assert.That(h.View.CurrentPlayer, Is.EqualTo(1));
            Assert.That(h.View.CurrentWord, Is.EqualTo("기차"));
            Assert.That(h.View.NextChars, Is.EqualTo(new[] { "차", "뷁" }));
            Assert.That(h.View.HitsToWin, Is.EqualTo(5));
            Assert.That(h.View.Hits, Is.EqualTo(new[] { 0, 0 }));
            Assert.That(h.View.Round, Is.EqualTo(1L));
            Assert.That(h.View.RemainingMs, Is.EqualTo(20000L));
            Assert.That(h.View.LimitMs, Is.EqualTo(20000L));
            Assert.That(h.Stage.Calls, Is.EqualTo(new[] { "started:Second:5" }));
        }

        [Test]
        public void MatchStarted_SendsStartMatchWithTheGivenSeedAndSetupConfig()
        {
            var setup = new MatchSetup();
            setup.AddBannedWords("사탕");
            var h = new Harness(setup);
            h.Enqueue(Wire.Response(Wire.Timer(0, 20000), Wire.MatchStarted(0, "기차", new[] { "차" })));

            h.Session.Start(18446744073709551615UL);

            var start = (StartMatchCommand)h.Engine.Received.Single();
            Assert.That(start.Config.Seed, Is.EqualTo(18446744073709551615UL));
            Assert.That(start.Config.BannedWords, Is.EqualTo(new[] { "사탕" }));
        }

        [Test]
        public void MatchStarted_InputIsDisabledDuringIntroAndEnabledAfterIt()
        {
            var h = Harness.Started();
            Assert.That(h.View.InputEnabled, Is.False, "ffi-contract §4.4의 6: 연출 중에는 입력을 받지 않는다");

            h.Session.Update(Harness.IntroSeconds);

            Assert.That(h.View.Phase, Is.EqualTo(BattlePhase.Playing));
            Assert.That(h.View.InputEnabled, Is.True);
        }

        [Test]
        public void StartMatch_NoStartWordError_IsNotAProgramErrorButAStartFailedState()
        {
            // ffi-contract §6.1: no_start_word는 설정 화면으로 돌아가 안내한다.
            var h = new Harness();
            h.Engine.EnqueueError(WordChainErrorCodes.NoStartWord);

            h.Session.Start(1);

            Assert.That(h.View.Phase, Is.EqualTo(BattlePhase.StartFailed));
            Assert.That(h.View.InputEnabled, Is.False);
        }

        // ───────────── word_accepted (§5.2) ─────────────

        [Test]
        public void WordAccepted_NextCharsAndNextPlayerComeOnlyFromTheEvent()
        {
            var h = Harness.Playing();
            var before = h.CommandCount;
            // 엔진이 정규화한 표기("차표")와 규칙으로 계산할 수 없는 목록(["뷁","똠"])을 돌려준다.
            h.Enqueue(Wire.Response(Wire.Timer(1, 20000), Wire.Accepted(0, "차표", new[] { "뷁", "똠" }, 1)));

            h.Session.Submit(" 차 표 ");

            var submit = (SubmitWordCommand)h.CommandsSince(before).Single();
            Assert.That(submit.Player, Is.EqualTo(0));
            Assert.That(submit.Word, Is.EqualTo(" 차 표 "), "정규화는 엔진이 한다(ffi-contract §4.2) — C#은 입력 그대로 보낸다");
            Assert.That(h.View.NextChars, Is.EqualTo(new[] { "뷁", "똠" }));
            Assert.That(h.View.CurrentPlayer, Is.EqualTo(1));
            Assert.That(h.View.CurrentWord, Is.EqualTo("차표"), "화면에는 엔진의 정규화된 표기(§5.2)");
            Assert.That(h.View.RoundWords, Is.EqualTo(new[] { "기차", "차표" }));
            Assert.That(h.View.InputText, Is.EqualTo(string.Empty), "턴이 넘어가면 입력창은 비워진다");
        }

        [Test]
        public void WordAccepted_ContractExample_DueumCandidatesAreShownAsGiven()
        {
            // ffi-contract §5.9 "수락(두음법칙 후보 2개)".
            var h = Harness.Playing(startWord: "가능", nextChars: new[] { "능" });
            h.Enqueue("{\"ok\":true,\"events\":[{\"type\":\"word_accepted\",\"player\":0,\"word\":\"능력\",\"next_chars\":[\"력\",\"역\"],\"next_player\":1}],\"timer\":{\"player\":1,\"remaining_ms\":20000,\"limit_ms\":20000}}");

            h.Session.Submit("능력");

            Assert.That(h.View.NextChars, Is.EqualTo(new[] { "력", "역" }));
            Assert.That(h.View.CurrentPlayer, Is.EqualTo(1));
            Assert.That(h.View.RemainingMs, Is.EqualTo(20000L));
        }

        [Test]
        public void WordAccepted_NextSubmitIsSentForTheNewCurrentPlayer()
        {
            var h = Harness.Playing();
            h.Enqueue(Wire.Response(Wire.Timer(1, 20000), Wire.Accepted(0, "차표", new[] { "표" }, 1)));
            h.Session.Submit("차표");
            var before = h.CommandCount;
            h.Enqueue(Wire.Response(Wire.Timer(0, 20000), Wire.Accepted(1, "표범", new[] { "범" }, 0)));

            h.Session.Submit("표범");

            Assert.That(((SubmitWordCommand)h.CommandsSince(before).Single()).Player, Is.EqualTo(1));
            Assert.That(h.View.CurrentPlayer, Is.EqualTo(0));
        }

        // ───────────── timer (§3) / timer_warning (§5.4) ─────────────

        [Test]
        public void Timer_RemainingAndLimitComeFromTheResponseTimer_NoBuiltIn20Seconds()
        {
            // limit_ms를 20000이 아닌 값으로 준다: C#이 20초를 따로 갖지 않는다(ADR-0013, architecture.md §6.4).
            var h = Harness.Playing(limitMs: 25000);
            Assert.That(h.View.LimitMs, Is.EqualTo(25000L));
            Assert.That(h.View.RemainingMs, Is.EqualTo(25000L));

            h.Engine.AutoAnswerTicks = false;
            h.Enqueue(Wire.Response(Wire.Timer(0, 17000, 25000)));
            h.Session.Update(0.1f);

            Assert.That(h.View.RemainingMs, Is.EqualTo(17000L), "남은 시간은 C#이 빼서 구하지 않고 엔진 값 그대로");
            Assert.That(h.View.LimitMs, Is.EqualTo(25000L));
        }

        [Test]
        public void Timer_PlayerInResponseTimerIsTheCurrentPlayer()
        {
            var h = Harness.Playing();
            h.Engine.AutoAnswerTicks = false;
            h.Enqueue(Wire.Response(Wire.Timer(0, 12000)));

            h.Session.Update(0.1f);

            Assert.That(h.View.CurrentPlayer, Is.EqualTo(0));
            Assert.That(h.View.RemainingMs, Is.EqualTo(12000L));
        }

        [Test]
        public void TimerWarning_ForCurrentPlayer_SetsWarningState()
        {
            var h = Harness.Playing();
            Assert.That(h.View.TimeRunningLow, Is.False);
            h.Engine.AutoAnswerTicks = false;
            h.Enqueue(Wire.Response(Wire.Timer(0, 5000), Wire.Warning(0, 5000)));

            h.Session.Update(0.1f);

            Assert.That(h.View.TimeRunningLow, Is.True);
            Assert.That(h.View.RemainingMs, Is.EqualTo(5000L));
        }

        [Test]
        public void TimerWarning_IsNotTriggeredByTheRemainingTimeAlone()
        {
            // 경고 시점은 엔진 상수다(ffi-contract §5.4 대안표: Unity가 remaining_ms로 판단하지 않는다).
            var h = Harness.Playing();
            h.Engine.AutoAnswerTicks = false;
            h.Enqueue(Wire.Response(Wire.Timer(0, 1000)));

            h.Session.Update(0.1f);

            Assert.That(h.View.TimeRunningLow, Is.False);
        }

        [Test]
        public void TimerWarning_IsClearedWhenTheTurnPasses()
        {
            var h = Harness.Playing();
            h.Engine.AutoAnswerTicks = false;
            h.Enqueue(Wire.Response(Wire.Timer(0, 4000), Wire.Warning(0, 4000)));
            h.Session.Update(0.1f);
            h.Enqueue(Wire.Response(Wire.Timer(1, 20000), Wire.Accepted(0, "차표", new[] { "표" }, 1)));

            h.Session.Submit("차표");

            Assert.That(h.View.TimeRunningLow, Is.False);
        }

        // ───────────── attack_hit (§5.5) / round_reset (§5.6) ─────────────

        [Test]
        public void AttackHit_HitsAreTakenFromTheEvent()
        {
            var h = Harness.Playing();
            h.Engine.AutoAnswerTicks = false;
            // ffi-contract §5.9 "시간 초과 → 타격 → 라운드 리셋"과 같은 모양(공격자는 상대, 선공은 방금 맞은 쪽).
            h.Enqueue(Wire.Response(Wire.Timer(0, 20000),
                Wire.Hit(1, 0, 0, 1, "timeout"),
                Wire.Reset(2, 0, "녹차", new[] { "차" })));

            h.Session.Update(0.1f);

            Assert.That(h.View.Hits, Is.EqualTo(new[] { 0, 1 }));
            Assert.That(h.View.Phase, Is.EqualTo(BattlePhase.HitPause));
            Assert.That(h.View.InputEnabled, Is.False);
            Assert.That(h.View.Notice.Kind, Is.EqualTo(NoticeKind.Hit));
            Assert.That(h.View.Notice.Message, Is.EqualTo("시간이 다 됐어요"), "architecture.md §9.5: 시간 초과 안내");
            Assert.That(h.Stage.Calls.Last(), Is.EqualTo("hit:Second:0,1"));
        }

        [Test]
        public void AttackHit_GaveUp_UsesTheGiveUpMessage()
        {
            var h = Harness.Playing();
            h.Enqueue(Wire.Response(Wire.Timer(0, 20000),
                Wire.Hit(1, 0, 0, 1, "gave_up"),
                Wire.Reset(2, 0, "녹차", new[] { "차" })));
            h.Session.RequestGiveUp();

            h.Session.ConfirmGiveUp();

            Assert.That(h.View.Notice.Message, Is.EqualTo("다음에 다시 도전해요"), "architecture.md §9.5: 턴 포기 안내");
        }

        [Test]
        public void RoundReset_AfterHitPause_ViewShowsNewRoundFromEvent()
        {
            var h = Harness.Playing(firstPlayer: 1);
            h.Engine.AutoAnswerTicks = false;
            h.Enqueue(Wire.Response(Wire.Timer(1, 4000), Wire.Warning(1, 4000)));
            h.Session.Update(0.1f);
            Assert.That(h.View.TimeRunningLow, Is.True);
            h.Enqueue("{\"ok\":true,\"events\":[{\"type\":\"attack_hit\",\"attacker\":0,\"defender\":1,\"hits\":[1,0],\"cause\":\"timeout\"},{\"type\":\"round_reset\",\"round\":2,\"first_player\":1,\"start_word\":\"녹차\",\"next_chars\":[\"차\"]}],\"timer\":{\"player\":1,\"remaining_ms\":20000,\"limit_ms\":20000}}");
            h.Session.Update(0.1f);

            h.Session.Update(Harness.HitSeconds);

            Assert.That(h.View.Phase, Is.EqualTo(BattlePhase.Playing));
            Assert.That(h.View.Round, Is.EqualTo(2L));
            Assert.That(h.View.CurrentPlayer, Is.EqualTo(1), "선공 = 방금 타격을 입은 쪽(first_player 값 그대로)");
            Assert.That(h.View.CurrentWord, Is.EqualTo("녹차"));
            Assert.That(h.View.NextChars, Is.EqualTo(new[] { "차" }));
            Assert.That(h.View.RoundWords, Is.EqualTo(new[] { "녹차" }));
            Assert.That(h.View.Hits, Is.EqualTo(new[] { 1, 0 }));
            Assert.That(h.View.RemainingMs, Is.EqualTo(20000L));
            Assert.That(h.View.TimeRunningLow, Is.False);
            Assert.That(h.View.InputEnabled, Is.True);
            Assert.That(h.Stage.Calls, Is.EqualTo(new[] { "started:Second:3", "hit:First:1,0", "reset" }));
        }

        [Test]
        public void RoundReset_UsesFirstPlayerFromEventEvenIfItDiffersFromTheDefender()
        {
            // 선공을 C#이 "맞은 쪽"으로 계산하지 않는지(값은 엔진이 정한다).
            var h = Harness.Playing(firstPlayer: 0);
            h.Engine.AutoAnswerTicks = false;
            h.Enqueue(Wire.Response(Wire.Timer(1, 20000), Wire.Hit(1, 0, 0, 1, "timeout"), Wire.Reset(2, 1, "녹차", new[] { "차" })));
            h.Session.Update(0.1f);

            h.Session.Update(Harness.HitSeconds);

            Assert.That(h.View.CurrentPlayer, Is.EqualTo(1));
        }

        [Test]
        public void HitPause_DoesNotSendTicksAndIgnoresInput()
        {
            var h = Harness.Playing();
            h.Engine.AutoAnswerTicks = false;
            h.Enqueue(Wire.Response(Wire.Timer(0, 20000), Wire.Hit(1, 0, 0, 1, "timeout"), Wire.Reset(2, 0, "녹차", new[] { "차" })));
            h.Session.Update(0.1f);
            var before = h.CommandCount;

            h.Session.Update(0.5f);
            h.Session.Submit("차표");
            h.Session.RequestGiveUp();
            h.Session.ConfirmGiveUp();
            h.Session.RequestForfeit();
            h.Session.ConfirmForfeit(0);
            h.Session.Update(0.5f);

            Assert.That(h.CommandsSince(before), Is.Empty, "ffi-contract §4.4의 4·6: 타격 연출 중에는 tick도 입력도 보내지 않는다");
        }

        // ───────────── match_ended (§5.7) ─────────────

        [Test]
        public void MatchEnded_HitsReached_AfterHitPause()
        {
            var h = Harness.Playing();
            // ffi-contract §5.9 "'모르겠어요' → 세 번째 타격 → 대결 종료".
            h.Enqueue("{\"ok\":true,\"events\":[{\"type\":\"attack_hit\",\"attacker\":0,\"defender\":1,\"hits\":[3,0],\"cause\":\"gave_up\"},{\"type\":\"match_ended\",\"winner\":0,\"reason\":\"hits_reached\",\"hits\":[3,0]}],\"timer\":null}");
            h.Session.RequestGiveUp();
            h.Session.ConfirmGiveUp();
            Assert.That(h.View.Hits, Is.EqualTo(new[] { 3, 0 }));

            h.Session.Update(Harness.HitSeconds);

            Assert.That(h.View.Phase, Is.EqualTo(BattlePhase.Ending));
            Assert.That(h.Session.Outcome, Is.Not.Null);
            Assert.That(h.Session.Outcome.Winner, Is.EqualTo(0));
            Assert.That(h.Session.Outcome.Reason, Is.EqualTo(MatchEndReason.HitsReached));
            Assert.That(h.Session.Outcome.Hits, Is.EqualTo(new[] { 3, 0 }));
            Assert.That(h.Stage.Calls.Last(), Is.EqualTo("ended:First"));
            Assert.That(h.Session.Outcome.ShownWinner, Is.EqualTo(0), "ADR-0027: hits_reached에서는 지금처럼 승자를 보여 준다(회귀)");
            Assert.That(h.View.Notice.Player, Is.Null, "대결 화면의 종료 안내에는 이름을 붙이지 않는다(kid-safety #6 — 이름은 결과 화면에서만)");
            Assert.That(GameText.ResultTitle(h.Session.Outcome), Is.EqualTo("1번 선수 승리!"));

            h.Session.Update(Harness.EndingSeconds);
            Assert.That(h.View.Phase, Is.EqualTo(BattlePhase.Finished));
        }

        [Test]
        public void MatchEnded_NoStartWord_HasNoWinner()
        {
            var h = Harness.Playing();
            h.Engine.AutoAnswerTicks = false;
            h.Enqueue(Wire.Response(null,
                Wire.Hit(1, 0, 1, 1, "timeout"),
                "{\"type\":\"match_ended\",\"winner\":null,\"reason\":\"no_start_word\",\"hits\":[1,1]}"));
            h.Session.Update(0.1f);

            h.Session.Update(Harness.HitSeconds);

            Assert.That(h.View.Phase, Is.EqualTo(BattlePhase.Ending));
            Assert.That(h.Session.Outcome.Winner, Is.Null);
            Assert.That(h.Session.Outcome.Reason, Is.EqualTo(MatchEndReason.NoStartWord));
            Assert.That(h.Session.Outcome.Hits, Is.EqualTo(new[] { 1, 1 }));
            Assert.That(h.View.Notice.Player, Is.Null, "승자가 없으면 이름을 붙여 보여 줄 선수도 없다");
            Assert.That(h.Stage.Calls.Any(c => c.StartsWith("ended:")), Is.False, "승패 연출을 하지 않는다(§5.7 — 승패 없이 끝났다는 화면)");

            h.Session.Update(Harness.EndingSeconds);
            Assert.That(h.View.Phase, Is.EqualTo(BattlePhase.Finished));
        }

        [Test]
        public void MatchEnded_Forfeit_HitsUnchangedAndWinnerIsOpponent()
        {
            var h = Harness.Playing();
            h.Enqueue(Wire.Response(null, Wire.Ended(0, "forfeit", 1, 2)));
            h.Session.RequestForfeit();

            h.Session.ConfirmForfeit(1);

            Assert.That(h.View.Phase, Is.EqualTo(BattlePhase.Ending));
            Assert.That(h.Session.Outcome.Winner, Is.EqualTo(0));
            Assert.That(h.Session.Outcome.Reason, Is.EqualTo(MatchEndReason.Forfeit));
            Assert.That(h.Session.Outcome.Hits, Is.EqualTo(new[] { 1, 2 }));
            Assert.That(h.View.Hits, Is.EqualTo(new[] { 1, 2 }));
            Assert.That(h.Stage.Calls.Any(c => c.StartsWith("hit:")), Is.False, "기권에는 타격 연출이 없다(§4.5)");

            // ADR-0027: 엔진의 winner(0)는 기록용으로 남고, 화면에는 승자를 보이지 않는다.
            Assert.That(h.Session.Outcome.ShownWinner, Is.Null, "ADR-0027 결정 2: forfeit이면 화면의 승자가 없다");
            Assert.That(h.Stage.Calls.Any(c => c.StartsWith("ended:")), Is.False, "ADR-0027 결정 2: 승리·패배 연출을 하지 않는다");
            Assert.That(h.Stage.Calls.Last(), Is.EqualTo("reset"), "ADR-0027 결정 2: no_start_word와 같이 승자 없는 종료(둘 다 대기 자세)");
            Assert.That(h.View.Notice.Player, Is.Null);
            Assert.That(GameText.ResultTitle(h.Session.Outcome), Is.EqualTo("대결 끝!"));
            Assert.That(GameText.ResultTitle(h.Session.Outcome), Does.Not.Contain("승리"));
            Assert.That(GameText.ResultReason(h.Session.Outcome), Is.EqualTo("그만하기로 대결이 끝났어요"), "game-rules §9.1, ADR-0027");
        }

        [TestCase(0)]
        [TestCase(1)]
        public void MatchEnded_Forfeit_ScreenIsTheSameWhicheverPlayerWasChosen(int chosen)
        {
            // ADR-0027 예시 표 1·2행: 누구를 골랐는지에 따라 화면이 달라지지 않는다. 엔진의 winner는 고른 쪽의 상대.
            var h = Harness.Playing();
            h.Enqueue(Wire.Response(null, Wire.Ended(1 - chosen, "forfeit", 1, 2)));
            h.Session.RequestForfeit();

            h.Session.ConfirmForfeit(chosen);

            var outcome = h.Session.Outcome;
            Assert.That(outcome.Winner, Is.EqualTo(1 - chosen), "엔진 값은 그대로 보관(ADR-0027 결정 1)");
            Assert.That(outcome.ShownWinner, Is.Null);
            Assert.That(GameText.ResultTitle(outcome), Is.EqualTo("대결 끝!"));
            Assert.That(GameText.ResultReason(outcome), Is.EqualTo("그만하기로 대결이 끝났어요"));
            Assert.That(outcome.Hits, Is.EqualTo(new[] { 1, 2 }), "ADR-0027 결정 3: 양쪽 점수는 기권 시점 값 그대로");
            Assert.That(h.View.Hits, Is.EqualTo(new[] { 1, 2 }));
            Assert.That(h.Stage.Calls, Is.EqualTo(new[] { "started:First:3", "reset" }));
            Assert.That(h.View.Notice.Player, Is.Null);
            foreach (var name in outcome.PlayerNames)
            {
                Assert.That(GameText.ResultTitle(outcome), Does.Not.Contain(name), "제목에 어느 선수 이름도 붙지 않는다");
                Assert.That(GameText.ResultReason(outcome), Does.Not.Contain(name));
            }
        }

        // ───────────── 남은 시간 표시 (architecture.md §9.5) ─────────────

        [Test]
        public void Timer_VisibleWhilePlaying()
        {
            var h = Harness.Playing();

            Assert.That(h.View.TimerVisible, Is.True);
            Assert.That(h.View.RemainingMs, Is.EqualTo(20000L));
        }

        [Test]
        public void Timer_HiddenAfterMatchEnded()
        {
            var h = Harness.Playing();
            h.Enqueue(Wire.Response(null, Wire.Ended(0, "forfeit", 0, 0)));
            h.Session.RequestForfeit();

            h.Session.ConfirmForfeit(1);

            Assert.That(h.View.TimerVisible, Is.False, "architecture.md §9.5: 대결이 끝나면 타이머를 숨긴다");
            h.Session.Update(Harness.EndingSeconds);
            Assert.That(h.View.Phase, Is.EqualTo(BattlePhase.Finished));
            Assert.That(h.View.TimerVisible, Is.False);
        }

        [Test]
        public void Timer_DuringHitPause_StaysVisibleAtThePreviousValue_ThenUpdatesAfterIt()
        {
            var h = Harness.Playing();
            h.Engine.AutoAnswerTicks = false;
            h.Enqueue(Wire.Response(Wire.Timer(0, 7000)));
            h.Session.Update(0.1f);
            Assert.That(h.View.RemainingMs, Is.EqualTo(7000L));
            // 같은 응답의 timer는 새 라운드 선공(1)의 20초.
            h.Enqueue(Wire.Response(Wire.Timer(1, 20000), Wire.Hit(0, 1, 1, 0, "gave_up"), Wire.Reset(2, 1, "녹차", new[] { "차" })));
            h.Session.RequestGiveUp();
            h.Session.ConfirmGiveUp();

            Assert.That(h.View.Phase, Is.EqualTo(BattlePhase.HitPause));
            Assert.That(h.View.TimerVisible, Is.True, "architecture.md §9.5: 연출 중에는 직전 값에서 멈춘 채로 보인다");
            Assert.That(h.View.RemainingMs, Is.EqualTo(7000L));
            Assert.That(h.View.CurrentPlayer, Is.EqualTo(0), "새 라운드 값은 연출 뒤에");
            h.Session.Update(Harness.HitSeconds / 2);
            Assert.That(h.View.RemainingMs, Is.EqualTo(7000L));

            h.Session.Update(Harness.HitSeconds);

            Assert.That(h.View.Phase, Is.EqualTo(BattlePhase.Playing));
            Assert.That(h.View.TimerVisible, Is.True);
            Assert.That(h.View.RemainingMs, Is.EqualTo(20000L), "새 timer가 오면 갱신한다");
            Assert.That(h.View.CurrentPlayer, Is.EqualTo(1));
        }

        [Test]
        public void Timer_HitThenMatchEnded_VisibleDuringHitPause_HiddenAfterIt()
        {
            var h = Harness.Playing();
            h.Engine.AutoAnswerTicks = false;
            h.Enqueue(Wire.Response(Wire.Timer(0, 9000)));
            h.Session.Update(0.1f);
            h.Enqueue(Wire.Response(null, Wire.Hit(1, 0, 0, 3, "timeout"), Wire.Ended(1, "hits_reached", 0, 3)));
            h.Session.Update(0.1f);

            Assert.That(h.View.Phase, Is.EqualTo(BattlePhase.HitPause));
            Assert.That(h.View.TimerVisible, Is.True, "타격 연출 중에는 직전 값에서 멈춘 채로 보인다");
            Assert.That(h.View.RemainingMs, Is.EqualTo(9000L));

            h.Session.Update(Harness.HitSeconds);

            Assert.That(h.View.Phase, Is.EqualTo(BattlePhase.Ending));
            Assert.That(h.View.TimerVisible, Is.False, "대결이 끝나면 타이머를 숨긴다");
        }

        // ───────────── 시작·차례 안내의 그림 기호 (kid-safety #11) ─────────────

        [Test]
        public void StartNotice_HasNoIcon()
        {
            var h = Harness.Started();

            Assert.That(h.View.Notice.Kind, Is.EqualTo(NoticeKind.MatchStart));
            Assert.That(h.View.Notice.Icon, Is.EqualTo(NoticeIcon.None));
        }

        [Test]
        public void TurnNotice_HasNoIcon()
        {
            var h = Harness.Playing();
            h.Enqueue(Wire.Response(Wire.Timer(0, 15500), Wire.Ignored(1, "not_your_turn")));

            h.Session.Submit("역사");

            Assert.That(h.View.Notice.Kind, Is.EqualTo(NoticeKind.NotYourTurn));
            Assert.That(h.View.Notice.Icon, Is.EqualTo(NoticeIcon.None));
        }

        [Test]
        public void AfterMatchEnded_NoCommandsAreSent()
        {
            var h = Harness.Playing();
            h.Enqueue(Wire.Response(null, Wire.Ended(1, "forfeit", 0, 0)));
            h.Session.RequestForfeit();
            h.Session.ConfirmForfeit(0);
            var before = h.CommandCount;

            foreach (var _ in Enumerable.Range(0, 3))
            {
                h.Session.Update(0.1f);
                h.Session.Submit("차표");
                h.Session.RequestGiveUp();
                h.Session.ConfirmGiveUp();
                h.Session.RequestForfeit();
                h.Session.ConfirmForfeit(1);
            }

            h.Session.Update(Harness.EndingSeconds);
            h.Session.Update(0.1f);
            h.Session.Submit("차표");

            Assert.That(h.View.Phase, Is.EqualTo(BattlePhase.Finished));
            Assert.That(h.CommandsSince(before), Is.Empty);
        }

        // ───────────── command_ignored (§5.8) ─────────────

        [Test]
        public void CommandIgnored_NotYourTurn_ShowsTurnNoticeWithoutTheWord()
        {
            var h = Harness.Playing();
            // §5.9 "차례가 아닌 입력(상태 불변)".
            h.Enqueue(Wire.Response(Wire.Timer(0, 15500), Wire.Ignored(1, "not_your_turn")));

            h.Session.Submit("역사");

            Assert.That(h.View.Notice.Kind, Is.EqualTo(NoticeKind.NotYourTurn));
            Assert.That(h.View.Notice.Message, Is.EqualTo("지금은 친구 차례예요"), "architecture.md §9.4의 10");
            Assert.That(h.View.Notice.Word, Is.Null);
            Assert.That(h.View.Notice.Reason, Is.Null, "거절 문구가 아니다");
            Assert.That(h.View.CurrentPlayer, Is.EqualTo(0));
        }
    }
}
