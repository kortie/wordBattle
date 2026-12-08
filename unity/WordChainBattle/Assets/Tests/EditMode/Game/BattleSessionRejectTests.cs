// 거절(word_rejected) → 안내·단어 재표시·입력창·턴·타이머.
// 근거: game-rules §6(재입력·타이머 이어짐), §9 표(문구·다시 표시·입력창), ffi-contract §5.3(word 조건),
//       architecture.md §9.4(원칙 3·6·8), ADR-0004, ADR-0014, ADR-0020, ADR-0021, ADR-0024, ADR-0025.
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using WordChainBattle.Bridge;

namespace WordChainBattle.Game.Tests
{
    [TestFixture]
    public sealed class BattleSessionRejectTests
    {
        /// <summary>
        /// game-rules §9 표, 한 행씩: 문구(그대로), "낸 단어를 따로 다시 표시", 입력창.
        /// redisplay: "표시" 또는 "엔진이 단어를 실어 준 때만" = true, "표시 안 함" = false.
        /// </summary>
        internal static readonly (RejectReason Reason, string Message, bool Redisplay, bool ClearInput)[] Section9 =
        {
            (RejectReason.InvalidInput, "한글로만 써 볼까요? 숫자, 영어, 기호는 쓸 수 없어요", false, false),
            (RejectReason.TooShort, "두 글자 이상인 단어를 써 주세요", false, false),
            (RejectReason.WrongStartChar, "첫 글자가 달라요. 아래 글자로 시작해 볼까요?", true, false),
            (RejectReason.AlreadyUsed, "아까 나온 단어예요. 다른 단어를 찾아봐요", true, false),
            (RejectReason.BannedWord, "이번 대결에서는 쓸 수 없는 단어예요. 다른 단어를 찾아봐요", false, true),
            (RejectReason.NotInDictionary, "아쉬워요! 사전에 없는 단어예요", false, false),
            (RejectReason.NotNoun, "이름을 나타내는 말이 아니에요. 다른 단어를 찾아봐요", true, false),
            (RejectReason.ExcludedWordKind, "이번 대결에서는 쓸 수 없는 단어예요. 다른 단어를 찾아봐요", false, true),
            (RejectReason.BannedCategory, "이번 대결에서는 쓸 수 없는 단어예요. 다른 단어를 찾아봐요", false, true),
            (RejectReason.DeadEndWord, "이 단어 다음에는 이을 단어가 없어요. 다른 단어를 찾아봐요", true, false),
            (RejectReason.DeadEndOnFirstMove, "이 단어 다음에는 이을 단어가 없어요. 처음에는 친구가 이을 수 있는 단어를 내 봐요", true, false),
        };

        /// <summary>ffi-contract §5.3: 엔진이 word를 싣는 사유와 그 예시 표기. 나머지 사유는 항상 null.</summary>
        private static readonly Dictionary<RejectReason, string> ContractWord = new Dictionary<RejectReason, string>
        {
            { RejectReason.WrongStartChar, "사과" },
            { RejectReason.AlreadyUsed, "차표" },
            { RejectReason.NotNoun, "차갑다" },
            { RejectReason.DeadEndWord, "차륜" },
            { RejectReason.DeadEndOnFirstMove, "알루미늄" },
        };

        private static IEnumerable<TestCaseData> AllReasons()
        {
            foreach (var row in Section9)
            {
                yield return new TestCaseData(row.Reason).SetName("Reject_" + row.Reason);
            }
        }

        private static (RejectReason Reason, string Message, bool Redisplay, bool ClearInput) Row(RejectReason reason)
        {
            return Section9.Single(r => r.Reason == reason);
        }

        /// <summary>P0 턴, 8초를 쓴 뒤(남은 12초) <paramref name="typed"/>를 내서 거절당한 상태.</summary>
        private static Harness RejectedAfter8Seconds(RejectReason reason, string engineWord, string typed)
        {
            var h = Harness.Playing();
            h.Engine.AutoAnswerTicks = false;
            h.Enqueue(Wire.Response(Wire.Timer(0, 12000)));
            h.Session.Update(0.1f);
            h.Enqueue(Wire.Response(Wire.Timer(0, 12000), Wire.Rejected(0, reason, engineWord)));
            h.Session.Submit(typed);
            return h;
        }

        [Test]
        public void Section9Table_CoversEveryRejectReason()
        {
            var reasons = (RejectReason[])System.Enum.GetValues(typeof(RejectReason));
            Assert.That(Section9.Select(r => r.Reason), Is.EquivalentTo(reasons), "사유 11종(ffi-contract §5.3)");
            Assert.That(reasons.Length, Is.EqualTo(11));
        }

        [TestCaseSource(nameof(AllReasons))]
        public void Reject_ShowsSection9MessageAndKeepsTurnAndTimer(RejectReason reason)
        {
            var row = Row(reason);
            ContractWord.TryGetValue(reason, out var engineWord);
            var h = RejectedAfter8Seconds(reason, engineWord, "사과");

            // 문구
            Assert.That(h.View.Notice.Kind, Is.EqualTo(NoticeKind.Rejected));
            Assert.That(h.View.Notice.Reason, Is.EqualTo(reason));
            Assert.That(h.View.Notice.Message, Is.EqualTo(row.Message), "game-rules §9 문구 그대로");

            // 턴·타이머는 그대로(ADR-0004): C#이 20초로 되돌리지 않는다.
            Assert.That(h.View.Phase, Is.EqualTo(BattlePhase.Playing));
            Assert.That(h.View.InputEnabled, Is.True, "재입력 허용");
            Assert.That(h.View.CurrentPlayer, Is.EqualTo(0));
            Assert.That(h.View.RemainingMs, Is.EqualTo(12000L), "20초 중 8초 쓰고 거절 → 남은 12초");
            Assert.That(h.View.CurrentWord, Is.EqualTo("기차"));
            Assert.That(h.View.NextChars, Is.EqualTo(new[] { "차" }));
            Assert.That(h.View.RoundWords, Is.EqualTo(new[] { "기차" }), "거절된 단어는 이어 온 단어 목록에 들어가지 않는다");
            Assert.That(h.View.Hits, Is.EqualTo(new[] { 0, 0 }), "거절은 실패가 아니다(game-rules §8.1)");
            Assert.That(h.Stage.Calls.Count, Is.EqualTo(1), "거절에는 연출 호출이 없다");
        }

        [TestCaseSource(nameof(AllReasons))]
        public void Reject_WordIsRedisplayedOnlyWhenTheEngineSentItAndTheReasonAllows(RejectReason reason)
        {
            var row = Row(reason);
            ContractWord.TryGetValue(reason, out var engineWord);
            var h = RejectedAfter8Seconds(reason, engineWord, "사과");

            if (row.Redisplay && engineWord != null)
            {
                Assert.That(h.View.Notice.Word, Is.EqualTo(engineWord), "엔진이 실어 준 표기(입력 문자열이 아니라)");
            }
            else
            {
                Assert.That(h.View.Notice.Word, Is.Null);
            }
        }

        [TestCaseSource(nameof(AllReasons))]
        public void Reject_NullWord_IsNeverReplacedByTheTypedText(RejectReason reason)
        {
            // ADR-0020: word가 null이면 따로 띄우지 않고, 입력 문자열로 대신 띄우지도 않는다.
            var h = RejectedAfter8Seconds(reason, null, "사과");

            Assert.That(h.View.Notice.Word, Is.Null);
        }

        [TestCaseSource(nameof(AllReasons))]
        public void Reject_InputBoxIsClearedOnlyForTheThreeHiddenReasons(RejectReason reason)
        {
            var row = Row(reason);
            var h = RejectedAfter8Seconds(reason, null, "사과");

            Assert.That(h.View.InputText, Is.EqualTo(row.ClearInput ? string.Empty : "사과"));
        }

        [TestCaseSource(nameof(AllReasons))]
        public void Reject_TimerKeepsRunning_TicksContinueAfterRejection(RejectReason reason)
        {
            var h = RejectedAfter8Seconds(reason, null, "사과");
            h.Engine.AutoAnswerTicks = true;
            var before = h.CommandCount;

            h.Session.Update(0.1f);

            var ticks = h.TicksSince(before);
            Assert.That(ticks.Count, Is.EqualTo(1), "안내가 떠 있어도 tick을 계속 보낸다(architecture.md §6.4)");
            Assert.That(ticks[0].ElapsedMs, Is.EqualTo(100u));
        }

        [Test]
        public void Reject_WrongStartChar_ShowsAllowedFirstLettersFromEngine()
        {
            var h = Harness.Playing(startWord: "능력", nextChars: new[] { "력", "역" });
            h.Enqueue(Wire.Response(Wire.Timer(0, 9000), Wire.Rejected(0, RejectReason.WrongStartChar, "사과")));

            h.Session.Submit("사과");

            Assert.That(h.View.Notice.ShowNextChars, Is.True, "§9: 허용 첫 글자 목록을 큰 글씨로");
            Assert.That(h.View.NextChars, Is.EqualTo(new[] { "력", "역" }));
        }

        [Test]
        public void Reject_WrongStartCharWithNullWord_KeepsMessageNextCharsAndInput()
        {
            // ADR-0024: 끈 종류·인명 표기를 첫 글자만 틀리게 내면 word는 null, 문구·글자 목록·입력창은 그대로.
            var h = Harness.Playing();
            h.Enqueue(Wire.Response(Wire.Timer(0, 9000), Wire.Rejected(0, RejectReason.WrongStartChar, null)));

            h.Session.Submit("서울");

            Assert.That(h.View.Notice.Message, Is.EqualTo(Row(RejectReason.WrongStartChar).Message));
            Assert.That(h.View.Notice.ShowNextChars, Is.True);
            Assert.That(h.View.Notice.Word, Is.Null);
            Assert.That(h.View.InputText, Is.EqualTo("서울"));
        }

        [TestCase(RejectReason.InvalidInput)]
        [TestCase(RejectReason.TooShort)]
        [TestCase(RejectReason.BannedWord)]
        [TestCase(RejectReason.NotInDictionary)]
        [TestCase(RejectReason.ExcludedWordKind)]
        [TestCase(RejectReason.BannedCategory)]
        public void Reject_ReasonMarkedNotShown_DoesNotShowWordEvenIfEngineSentOne(RejectReason reason)
        {
            // §9 표의 "표시 안 함" 사유. 계약상 엔진은 null을 보내지만, 싣고 와도 화면에 띄우지 않는다.
            var h = RejectedAfter8Seconds(reason, "나쁜말", "나쁜말");

            Assert.That(h.View.Notice.Word, Is.Null);
        }

        [TestCase(RejectReason.BannedWord)]
        [TestCase(RejectReason.ExcludedWordKind)]
        [TestCase(RejectReason.BannedCategory)]
        public void Reject_HiddenReasons_LeaveTheSubmittedTextNowhereOnScreen(RejectReason reason)
        {
            // ADR-0014·0016·0021, architecture.md §9.4의 3: 그 문자열을 화면 어디에도 남기지 않는다.
            var setup = new MatchSetup();
            setup.AddBannedWords("차멀미");
            var h = Harness.Playing(setup: setup);
            h.Enqueue(Wire.Response(Wire.Timer(0, 15000), Wire.Rejected(0, reason, null)));

            h.Session.Submit("차멀미");

            foreach (var s in h.VisibleStrings())
            {
                Assert.That(s ?? string.Empty, Does.Not.Contain("차멀미"));
            }

            Assert.That(h.View.Notice.Message, Is.EqualTo("이번 대결에서는 쓸 수 없는 단어예요. 다른 단어를 찾아봐요"), "ADR-0021 통일 문구");
        }

        [Test]
        public void Reject_HiddenReasons_CannotBeToldApartByTheChild()
        {
            // ADR-0021: 세 사유의 문구·그림·단어 표시·입력창 처리가 같아야 아이가 가려낼 수 없다.
            var notices = new[] { RejectReason.BannedWord, RejectReason.ExcludedWordKind, RejectReason.BannedCategory }
                .Select(r => RejectedAfter8Seconds(r, null, "아무말").View)
                .Select(v => (v.Notice.Message, v.Notice.Icon, v.Notice.Word, v.Notice.ShowNextChars, v.InputText))
                .Distinct()
                .ToList();

            Assert.That(notices.Count, Is.EqualTo(1));
        }

        [Test]
        public void Reject_DeadEndOnFirstMove_ShowsWordAndKeepsInput()
        {
            // 표 J1 / ADR-0025 결정 7: dead_end_word와 같다 — 표기를 싣고 입력창의 글자는 남긴다.
            var h = Harness.Playing(startWord: "새알", nextChars: new[] { "알" });
            h.Enqueue("{\"ok\":true,\"events\":[{\"type\":\"word_rejected\",\"player\":0,\"reason\":\"dead_end_on_first_move\",\"word\":\"알루미늄\"}],\"timer\":{\"player\":0,\"remaining_ms\":20000,\"limit_ms\":20000}}");

            h.Session.Submit("알루미늄");

            Assert.That(h.View.Notice.Reason, Is.EqualTo(RejectReason.DeadEndOnFirstMove));
            Assert.That(h.View.Notice.Message, Is.EqualTo(Row(RejectReason.DeadEndOnFirstMove).Message));
            Assert.That(h.View.Notice.Word, Is.EqualTo("알루미늄"));
            Assert.That(h.View.InputText, Is.EqualTo("알루미늄"));
            Assert.That(h.View.CurrentPlayer, Is.EqualTo(0));
        }

        [Test]
        public void Reject_Repeated_TableD_TimeIsNotRegainedAndTurnStays()
        {
            // 표 D7~D9: 남은 1초에서 거절 3번 → 시간을 벌지 못하고 경고도 유지된다. 다음 tick에서 시간 초과는 엔진이 알려 준다.
            var h = Harness.Playing();
            h.Engine.AutoAnswerTicks = false;
            h.Enqueue(Wire.Response(Wire.Timer(0, 1000), Wire.Warning(0, 1000)));
            h.Session.Update(0.1f);
            var before = h.CommandCount;

            for (var i = 0; i < 3; i++)
            {
                h.Enqueue(Wire.Response(Wire.Timer(0, 1000), Wire.Rejected(0, RejectReason.NotInDictionary, null)));
                h.Session.Submit("차꾸꾸");
                Assert.That(h.View.RemainingMs, Is.EqualTo(1000L), "거절 " + (i + 1) + "번째");
                Assert.That(h.View.CurrentPlayer, Is.EqualTo(0));
                Assert.That(h.View.TimeRunningLow, Is.True, "거절로 경고 상태가 풀리지 않는다");
                Assert.That(h.View.Phase, Is.EqualTo(BattlePhase.Playing));
            }

            var sent = h.CommandsSince(before);
            Assert.That(sent.Count, Is.EqualTo(3));
            Assert.That(sent.All(c => c is SubmitWordCommand s && s.Player == 0 && s.Word == "차꾸꾸"), Is.True,
                "거절 뒤 C#이 턴 포기·다른 명령을 스스로 보내지 않는다");

            // D9: 시간 초과 판정은 엔진(attack_hit)으로만 안다.
            h.Enqueue(Wire.Response(Wire.Timer(0, 20000), Wire.Hit(1, 0, 0, 1, "timeout"), Wire.Reset(2, 0, "녹차", new[] { "차" })));
            h.Session.Update(0.1f);
            Assert.That(h.View.Hits, Is.EqualTo(new[] { 0, 1 }));
        }

        [Test]
        public void Reject_DoesNotResetTheSubMillisecondCarryOfTheClock()
        {
            // 타이머가 이어서 흐른다: 거절 사이에도 시계의 나머지(ms 미만)를 버리지 않는다(ffi-contract §4.4의 1).
            var h = Harness.Playing();
            var before = h.CommandCount;
            h.Session.Update(0.0006f);
            Assert.That(h.TicksSince(before), Is.Empty);
            h.Enqueue(Wire.Response(Wire.Timer(0, 20000), Wire.Rejected(0, RejectReason.NotInDictionary, null)));
            h.Session.Submit("차꾸꾸");
            var afterReject = h.CommandCount;

            h.Session.Update(0.0006f);

            var ticks = h.TicksSince(afterReject);
            Assert.That(ticks.Count, Is.EqualTo(1));
            Assert.That(ticks[0].ElapsedMs, Is.EqualTo(1u), "0.6ms + 0.6ms = 1ms (나머지 0.2ms)");
        }

        [Test]
        public void Reject_NoticeStaysUntilTheNextInputStarts()
        {
            // architecture.md §9.4의 8: 시간이 지났다고 사라지지 않고, 다음 입력을 시작하면 사라진다.
            var h = RejectedAfter8Seconds(RejectReason.NotInDictionary, null, "차꾸꾸");
            h.Engine.AutoAnswerTicks = true;

            for (var i = 0; i < 20; i++)
            {
                h.Session.Update(0.25f);
            }

            Assert.That(h.View.Notice.Kind, Is.EqualTo(NoticeKind.Rejected));

            h.Session.OnInputEdited("차꾸꾸");
            Assert.That(h.View.Notice.Kind, Is.EqualTo(NoticeKind.Rejected), "같은 글자 그대로면 입력을 시작한 것이 아니다");

            h.Session.OnInputEdited("차꾸");
            Assert.That(h.View.Notice.Kind, Is.EqualTo(NoticeKind.None));
            Assert.That(h.View.InputText, Is.EqualTo("차꾸"));
        }

        [Test]
        public void Reject_RemainingTimeKeepsFallingWhileTheNoticeIsShown()
        {
            // game-rules §9 / architecture.md §9.4의 6: 안내가 떠 있어도 남은 시간 표시는 계속 줄어든다(엔진 timer 값으로).
            var h = RejectedAfter8Seconds(RejectReason.TooShort, null, "차");
            h.Enqueue(Wire.Response(Wire.Timer(0, 11000)));
            h.Enqueue(Wire.Response(Wire.Timer(0, 9000)));

            h.Session.Update(0.1f);
            Assert.That(h.View.RemainingMs, Is.EqualTo(11000L));
            h.Session.Update(0.1f);
            Assert.That(h.View.RemainingMs, Is.EqualTo(9000L));
            Assert.That(h.View.Notice.Kind, Is.EqualTo(NoticeKind.Rejected));
            Assert.That(h.View.Notice.Reason, Is.EqualTo(RejectReason.TooShort));
        }

        [Test]
        public void Reject_NoticeDisappearsWhenTheTurnPasses()
        {
            var h = RejectedAfter8Seconds(RejectReason.NotInDictionary, null, "차꾸꾸");
            h.Enqueue(Wire.Response(Wire.Timer(1, 20000), Wire.Accepted(0, "차표", new[] { "표" }, 1)));

            h.Session.Submit("차표");

            Assert.That(h.View.Notice.Kind, Is.EqualTo(NoticeKind.None));
        }

        [Test]
        public void Reject_ResubmitAfterRejection_IsSentForTheSamePlayer()
        {
            var h = RejectedAfter8Seconds(RejectReason.WrongStartChar, "사과", "사과");
            var before = h.CommandCount;
            h.Enqueue(Wire.Response(Wire.Timer(1, 20000), Wire.Accepted(0, "차표", new[] { "표" }, 1)));

            h.Session.Submit("차표");

            var submit = (SubmitWordCommand)h.CommandsSince(before).Single();
            Assert.That(submit.Player, Is.EqualTo(0));
            Assert.That(submit.Word, Is.EqualTo("차표"));
        }
    }
}
