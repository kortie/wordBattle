// §11 "C# 읽기": docs/ffi-contract.md §5의 이벤트 예시 22개와 §5.9의 응답 예시를 C# 타입으로 읽는다.
// 기대값은 문서의 예시 값이다(구현의 동작에서 가져오지 않는다).
using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using NUnit.Framework;

namespace WordChainBattle.Bridge.Tests
{
    [TestFixture]
    public sealed class EventParsingTests
    {
        private static IEnumerable<TestCaseData> Section5Examples()
        {
            var examples = ContractExamples.AllSection5Events;
            for (var i = 0; i < examples.Count; i++)
            {
                yield return new TestCaseData(examples[i]).SetName("Section5Example_" + (i + 1).ToString("00"));
            }
        }

        [Test]
        public void Section5_HasExactly22Examples()
        {
            // §5.1(1) + §5.2(1) + §5.3(12: 사유 11종, wrong_start_char 둘) + §5.4(1) + §5.5(1) + §5.6(1) + §5.7(3) + §5.8(2)
            Assert.That(ContractExamples.AllSection5Events.Count, Is.EqualTo(22));
        }

        [TestCaseSource(nameof(Section5Examples))]
        public void Section5_EveryExample_ParsesAndKeepsType(string json)
        {
            var parsed = WordChainJson.ParseEvent(json);

            Assert.That(parsed, Is.Not.Null);
            var expectedType = (string)Newtonsoft.Json.Linq.JObject.Parse(json)["type"];
            Assert.That(parsed.Type, Is.EqualTo(expectedType));
        }

        [TestCaseSource(nameof(Section5Examples))]
        public void Section5_EveryExample_ParsesInsideAResponse(string json)
        {
            // 같은 예시를 응답(§3)에 넣어도 같은 결과
            var response = WordChainJson.ParseResponse(ContractExamples.ResponseWith(json));

            Assert.That(response.Events.Count, Is.EqualTo(1));
            Assert.That(response.Timer, Is.Null);
        }

        [TestCaseSource(nameof(Section5Examples))]
        public void Section5_EveryExample_ParsesThroughSerializerSettings(string json)
        {
            // WordChainJson.Settings 경로(공개 API로 문서화돼 있다)도 같은 형을 고른다.
            var viaSettings = JsonConvert.DeserializeObject<WordChainEvent>(json, WordChainJson.Settings);
            var direct = WordChainJson.ParseEvent(json);

            Assert.That(viaSettings, Is.Not.Null);
            Assert.That(viaSettings.GetType(), Is.EqualTo(direct.GetType()));
        }

        // ───────────── §5.1 ─────────────

        [Test]
        public void MatchStarted_Section5_1()
        {
            var e = (MatchStartedEvent)WordChainJson.ParseEvent(ContractExamples.MatchStarted);

            Assert.That(e.Type, Is.EqualTo("match_started"));
            Assert.That(e.FirstPlayer, Is.EqualTo(0));
            Assert.That(e.StartWord, Is.EqualTo("기차"));
            Assert.That(e.NextChars, Is.EqualTo(new[] { "차" }));
            Assert.That(e.HitsToWin, Is.EqualTo(3));
        }

        // ───────────── §5.2 ─────────────

        [Test]
        public void WordAccepted_Section5_2_KeepsDueumCandidateOrder()
        {
            var e = (WordAcceptedEvent)WordChainJson.ParseEvent(ContractExamples.WordAccepted);

            Assert.That(e.Type, Is.EqualTo("word_accepted"));
            Assert.That(e.Player, Is.EqualTo(0));
            Assert.That(e.Word, Is.EqualTo("능력"));
            // 순서: 끝글자 → 정방향(§5.1). C#은 순서를 바꾸지 않는다.
            Assert.That(e.NextChars, Is.EqualTo(new[] { "력", "역" }));
            Assert.That(e.NextPlayer, Is.EqualTo(1));
        }

        // ───────────── §5.3 (12개) ─────────────

        [TestCase(ContractExamples.RejectedInvalidInput, RejectReason.InvalidInput, null)]
        [TestCase(ContractExamples.RejectedTooShort, RejectReason.TooShort, null)]
        [TestCase(ContractExamples.RejectedWrongStartCharWithWord, RejectReason.WrongStartChar, "사과")]
        [TestCase(ContractExamples.RejectedWrongStartCharNull, RejectReason.WrongStartChar, null)]
        [TestCase(ContractExamples.RejectedAlreadyUsed, RejectReason.AlreadyUsed, "차표")]
        [TestCase(ContractExamples.RejectedBannedWord, RejectReason.BannedWord, null)]
        [TestCase(ContractExamples.RejectedNotInDictionary, RejectReason.NotInDictionary, null)]
        [TestCase(ContractExamples.RejectedNotNoun, RejectReason.NotNoun, "차갑다")]
        [TestCase(ContractExamples.RejectedExcludedWordKind, RejectReason.ExcludedWordKind, null)]
        [TestCase(ContractExamples.RejectedBannedCategory, RejectReason.BannedCategory, null)]
        [TestCase(ContractExamples.RejectedDeadEndWord, RejectReason.DeadEndWord, "차륜")]
        [TestCase(ContractExamples.RejectedDeadEndOnFirstMove, RejectReason.DeadEndOnFirstMove, "알루미늄")]
        public void WordRejected_Section5_3(string json, RejectReason expectedReason, string expectedWord)
        {
            var e = (WordRejectedEvent)WordChainJson.ParseEvent(json);

            Assert.That(e.Type, Is.EqualTo("word_rejected"));
            Assert.That(e.Player, Is.EqualTo(0));
            Assert.That(e.Reason, Is.EqualTo(expectedReason));
            // null은 null 그대로 온다(빈 문자열로 바뀌지 않는다 — ADR-0020: Unity가 대신 띄우지 않게).
            Assert.That(e.Word, Is.EqualTo(expectedWord));
        }

        // ───────────── §5.4 ─────────────

        [Test]
        public void TimerWarning_Section5_4()
        {
            var e = (TimerWarningEvent)WordChainJson.ParseEvent(ContractExamples.TimerWarning);

            Assert.That(e.Type, Is.EqualTo("timer_warning"));
            Assert.That(e.Player, Is.EqualTo(0));
            Assert.That(e.RemainingMs, Is.EqualTo(5000L));
        }

        // ───────────── §5.5 ─────────────

        [Test]
        public void AttackHit_Section5_5()
        {
            var e = (AttackHitEvent)WordChainJson.ParseEvent(ContractExamples.AttackHit);

            Assert.That(e.Type, Is.EqualTo("attack_hit"));
            Assert.That(e.Attacker, Is.EqualTo(0));
            Assert.That(e.Defender, Is.EqualTo(1));
            Assert.That(e.Hits, Is.EqualTo(new[] { 1, 0 }));
            Assert.That(e.Cause, Is.EqualTo(HitCause.Timeout));
        }

        [Test]
        public void AttackHit_GaveUpCause_Section5_5()
        {
            var e = (AttackHitEvent)WordChainJson.ParseEvent(
                "{\"type\":\"attack_hit\",\"attacker\":1,\"defender\":0,\"hits\":[0,1],\"cause\":\"gave_up\"}");

            Assert.That(e.Cause, Is.EqualTo(HitCause.GaveUp));
            Assert.That(e.Hits, Is.EqualTo(new[] { 0, 1 }));
        }

        // ───────────── §5.6 ─────────────

        [Test]
        public void RoundReset_Section5_6()
        {
            var e = (RoundResetEvent)WordChainJson.ParseEvent(ContractExamples.RoundReset);

            Assert.That(e.Type, Is.EqualTo("round_reset"));
            Assert.That(e.Round, Is.EqualTo(2L));
            Assert.That(e.FirstPlayer, Is.EqualTo(1));
            Assert.That(e.StartWord, Is.EqualTo("녹차"));
            Assert.That(e.NextChars, Is.EqualTo(new[] { "차" }));
        }

        // ───────────── §5.7 (3개) ─────────────

        [Test]
        public void MatchEnded_HitsReached_Section5_7()
        {
            var e = (MatchEndedEvent)WordChainJson.ParseEvent(ContractExamples.MatchEndedHitsReached);

            Assert.That(e.Type, Is.EqualTo("match_ended"));
            Assert.That(e.Winner, Is.EqualTo(0));
            Assert.That(e.Reason, Is.EqualTo(MatchEndReason.HitsReached));
            Assert.That(e.Hits, Is.EqualTo(new[] { 3, 1 }));
        }

        [Test]
        public void MatchEnded_Forfeit_Section5_7()
        {
            var e = (MatchEndedEvent)WordChainJson.ParseEvent(ContractExamples.MatchEndedForfeit);

            Assert.That(e.Winner, Is.EqualTo(0));
            Assert.That(e.Reason, Is.EqualTo(MatchEndReason.Forfeit));
            Assert.That(e.Hits, Is.EqualTo(new[] { 1, 2 }));
        }

        [Test]
        public void MatchEnded_NoStartWord_WinnerIsNull_Section5_7()
        {
            var e = (MatchEndedEvent)WordChainJson.ParseEvent(ContractExamples.MatchEndedNoStartWord);

            Assert.That(e.Winner.HasValue, Is.False);
            Assert.That(e.Reason, Is.EqualTo(MatchEndReason.NoStartWord));
            Assert.That(e.Hits, Is.EqualTo(new[] { 1, 1 }));
        }

        // ───────────── §5.8 (2개) ─────────────

        [Test]
        public void CommandIgnored_NotYourTurn_Section5_8()
        {
            var e = (CommandIgnoredEvent)WordChainJson.ParseEvent(ContractExamples.IgnoredNotYourTurn);

            Assert.That(e.Type, Is.EqualTo("command_ignored"));
            Assert.That(e.Player, Is.EqualTo(0));
            Assert.That(e.Reason, Is.EqualTo(IgnoreReason.NotYourTurn));
        }

        [Test]
        public void CommandIgnored_NoMatchInProgress_Section5_8()
        {
            var e = (CommandIgnoredEvent)WordChainJson.ParseEvent(ContractExamples.IgnoredNoMatchInProgress);

            Assert.That(e.Player, Is.EqualTo(1));
            Assert.That(e.Reason, Is.EqualTo(IgnoreReason.NoMatchInProgress));
        }

        // ───────────── §3, §5.9 응답 ─────────────

        [Test]
        public void Section3_SuccessResponse()
        {
            var r = WordChainJson.ParseResponse(ContractExamples.Section3Success);

            Assert.That(r.Events.Count, Is.EqualTo(1));
            var e = (WordAcceptedEvent)r.Events[0];
            Assert.That(e.Word, Is.EqualTo("차표"));
            Assert.That(e.NextChars, Is.EqualTo(new[] { "표" }));
            Assert.That(e.NextPlayer, Is.EqualTo(1));
            AssertTimer(r.Timer, 1, 20000, 20000);
        }

        [Test]
        public void Section5_9_MatchStart()
        {
            var r = WordChainJson.ParseResponse(ContractExamples.ResponseMatchStart);

            Assert.That(r.Events.Count, Is.EqualTo(1));
            Assert.That(r.Events[0], Is.InstanceOf<MatchStartedEvent>());
            AssertTimer(r.Timer, 0, 20000, 20000);
        }

        [Test]
        public void Section5_9_TimeOnly_HasEmptyEventList()
        {
            var r = WordChainJson.ParseResponse(ContractExamples.ResponseTimeOnly);

            Assert.That(r.Events, Is.Not.Null);
            Assert.That(r.Events.Count, Is.EqualTo(0));
            AssertTimer(r.Timer, 0, 12000, 20000);
        }

        [Test]
        public void Section5_9_Accepted_TimerMovesToOpponent()
        {
            var r = WordChainJson.ParseResponse(ContractExamples.ResponseAccepted);

            var e = (WordAcceptedEvent)r.Events[0];
            Assert.That(e.NextChars, Is.EqualTo(new[] { "력", "역" }));
            AssertTimer(r.Timer, 1, 20000, 20000);
        }

        [Test]
        public void Section5_9_Rejected_TimerStaysWithSamePlayer()
        {
            var r = WordChainJson.ParseResponse(ContractExamples.ResponseRejected);

            var e = (WordRejectedEvent)r.Events[0];
            Assert.That(e.Reason, Is.EqualTo(RejectReason.WrongStartChar));
            Assert.That(e.Word, Is.EqualTo("사과"));
            AssertTimer(r.Timer, 0, 9000, 20000);
        }

        [Test]
        public void Section5_9_RejectedHidden_WordIsNull()
        {
            var r = WordChainJson.ParseResponse(ContractExamples.ResponseRejectedHidden);

            var e = (WordRejectedEvent)r.Events[0];
            Assert.That(e.Player, Is.EqualTo(1));
            Assert.That(e.Reason, Is.EqualTo(RejectReason.ExcludedWordKind));
            Assert.That(e.Word, Is.Null);
            AssertTimer(r.Timer, 1, 15500, 20000);
        }

        [Test]
        public void Section5_9_NotYourTurn()
        {
            var r = WordChainJson.ParseResponse(ContractExamples.ResponseNotYourTurn);

            var e = (CommandIgnoredEvent)r.Events[0];
            Assert.That(e.Player, Is.EqualTo(0));
            Assert.That(e.Reason, Is.EqualTo(IgnoreReason.NotYourTurn));
            AssertTimer(r.Timer, 1, 15500, 20000);
        }

        [Test]
        public void Section5_9_TimeoutThenRoundReset_KeepsEventOrder()
        {
            var r = WordChainJson.ParseResponse(ContractExamples.ResponseTimeoutRoundReset);

            Assert.That(r.Events.Count, Is.EqualTo(2));
            var hit = (AttackHitEvent)r.Events[0];
            var reset = (RoundResetEvent)r.Events[1];
            Assert.That(hit.Cause, Is.EqualTo(HitCause.Timeout));
            Assert.That(hit.Hits, Is.EqualTo(new[] { 1, 0 }));
            // 새 라운드의 선공 = 방금 타격을 입은 쪽(ADR-0008)
            Assert.That(reset.FirstPlayer, Is.EqualTo(hit.Defender));
            Assert.That(reset.Round, Is.EqualTo(2L));
            Assert.That(reset.StartWord, Is.EqualTo("녹차"));
            AssertTimer(r.Timer, 1, 20000, 20000);
        }

        [Test]
        public void Section5_9_GaveUpThenMatchEnded_TimerIsNull()
        {
            var r = WordChainJson.ParseResponse(ContractExamples.ResponseGaveUpMatchEnded);

            Assert.That(r.Events.Count, Is.EqualTo(2));
            var hit = (AttackHitEvent)r.Events[0];
            var end = (MatchEndedEvent)r.Events[1];
            Assert.That(hit.Cause, Is.EqualTo(HitCause.GaveUp));
            Assert.That(hit.Hits, Is.EqualTo(new[] { 3, 0 }));
            Assert.That(end.Winner, Is.EqualTo(0));
            Assert.That(end.Reason, Is.EqualTo(MatchEndReason.HitsReached));
            Assert.That(end.Hits, Is.EqualTo(new[] { 3, 0 }));
            Assert.That(r.Timer, Is.Null);
        }

        [Test]
        public void Section5_9_TickAfterEnd()
        {
            var r = WordChainJson.ParseResponse(ContractExamples.ResponseTickAfterEnd);

            Assert.That(r.Events.Count, Is.EqualTo(0));
            Assert.That(r.Timer, Is.Null);
        }

        [Test]
        public void Section5_9_HasNineExamples_AllParse()
        {
            Assert.That(ContractExamples.AllSection59Responses.Count, Is.EqualTo(9));
            foreach (var json in ContractExamples.AllSection59Responses)
            {
                Assert.That(() => WordChainJson.ParseResponse(json), Throws.Nothing, json);
            }
        }

        // ───────────── §2, §2.1 읽기 규칙 ─────────────

        [Test]
        public void UnknownEventType_Throws()
        {
            // §2: 모르는 type → C#은 예외(조용히 무시하지 않는다)
            Assert.Throws<WordChainProtocolException>(
                () => WordChainJson.ParseEvent("{\"type\":\"turn_failed\",\"player\":0}"));
        }

        [Test]
        public void UnknownEventTypeInsideResponse_Throws()
        {
            Assert.Throws<WordChainProtocolException>(
                () => WordChainJson.ParseResponse(ContractExamples.ResponseWith("{\"type\":\"turn_failed\",\"player\":0}")));
        }

        [Test]
        public void UnknownEventType_ThroughSerializerSettings_Throws()
        {
            var ex = Assert.Catch<Exception>(
                () => JsonConvert.DeserializeObject<WordChainEvent>("{\"type\":\"turn_failed\"}", WordChainJson.Settings));
            Assert.That(IsOrWraps<WordChainProtocolException>(ex), Is.True, ex.ToString());
        }

        [Test]
        public void SerializerSettings_WrongConcreteType_Throws()
        {
            var ex = Assert.Catch<Exception>(
                () => JsonConvert.DeserializeObject<MatchStartedEvent>(ContractExamples.WordAccepted, WordChainJson.Settings));
            Assert.That(IsOrWraps<WordChainProtocolException>(ex), Is.True, ex.ToString());
        }

        [TestCase("{\"type\":\"attack_hit\",\"attacker\":0,\"defender\":1,\"hits\":[1,0],\"cause\":\"time_out\"}")]
        [TestCase("{\"type\":\"match_ended\",\"winner\":0,\"reason\":\"surrender\",\"hits\":[1,0]}")]
        [TestCase("{\"type\":\"command_ignored\",\"player\":0,\"reason\":\"busy\"}")]
        public void UnknownEnumValues_Throw(string json)
        {
            Assert.Throws<WordChainProtocolException>(() => WordChainJson.ParseEvent(json));
        }

        [TestCase("{\"type\":\"word_rejected\",\"player\":0,\"reason\":0,\"word\":null}")]
        [TestCase("{\"type\":\"attack_hit\",\"attacker\":0,\"defender\":1,\"hits\":[1,0],\"cause\":0}")]
        [TestCase("{\"type\":\"match_ended\",\"winner\":0,\"reason\":1,\"hits\":[1,0]}")]
        [TestCase("{\"type\":\"command_ignored\",\"player\":0,\"reason\":0}")]
        public void EnumAsInteger_Throws(string json)
        {
            // §2.1: enum은 문자열로만 읽는다. 정수 값은 받지 않는다.
            Assert.Throws<WordChainProtocolException>(() => WordChainJson.ParseEvent(json));
        }

        [TestCase("{\"type\":\"word_rejected\",\"player\":0,\"reason\":\"too_short\"}", TestName = "MissingNullableField_word")]
        [TestCase("{\"type\":\"match_ended\",\"reason\":\"no_start_word\",\"hits\":[1,1]}", TestName = "MissingNullableField_winner")]
        [TestCase("{\"type\":\"match_started\",\"first_player\":0,\"start_word\":\"기차\",\"next_chars\":[\"차\"]}", TestName = "MissingField_hits_to_win")]
        [TestCase("{\"type\":\"word_accepted\",\"player\":0,\"word\":\"능력\",\"next_chars\":[\"력\",\"역\"]}", TestName = "MissingField_next_player")]
        [TestCase("{\"type\":\"attack_hit\",\"attacker\":0,\"defender\":1,\"hits\":[1,0]}", TestName = "MissingField_cause")]
        [TestCase("{\"type\":\"round_reset\",\"first_player\":1,\"start_word\":\"녹차\",\"next_chars\":[\"차\"]}", TestName = "MissingField_round")]
        [TestCase("{\"player\":0,\"remaining_ms\":5000}", TestName = "MissingField_type")]
        public void MissingField_Throws(string json)
        {
            // §2 "값이 없을 수 있는 필드는 항상 있고 값이 null이다", §2.1 "있어야 한다" 검사
            Assert.Throws<WordChainProtocolException>(() => WordChainJson.ParseEvent(json));
        }

        [TestCase("{\"type\":\"word_accepted\",\"player\":null,\"word\":\"능력\",\"next_chars\":[\"력\"],\"next_player\":1}", TestName = "NullNotAllowed_player")]
        [TestCase("{\"type\":\"word_accepted\",\"player\":0,\"word\":null,\"next_chars\":[\"력\"],\"next_player\":1}", TestName = "NullNotAllowed_accepted_word")]
        [TestCase("{\"type\":\"match_started\",\"first_player\":0,\"start_word\":null,\"next_chars\":[\"차\"],\"hits_to_win\":3}", TestName = "NullNotAllowed_start_word")]
        [TestCase("{\"type\":\"match_started\",\"first_player\":0,\"start_word\":\"기차\",\"next_chars\":null,\"hits_to_win\":3}", TestName = "NullNotAllowed_next_chars")]
        [TestCase("{\"type\":\"word_rejected\",\"player\":0,\"reason\":null,\"word\":null}", TestName = "NullNotAllowed_reason")]
        [TestCase("{\"type\":\"attack_hit\",\"attacker\":0,\"defender\":1,\"hits\":null,\"cause\":\"timeout\"}", TestName = "NullNotAllowed_hits")]
        [TestCase("{\"type\":null}", TestName = "NullNotAllowed_type")]
        public void NullInNonNullableField_Throws(string json)
        {
            // §2.1: winner·word(거절)·timer만 null 허용
            Assert.Throws<WordChainProtocolException>(() => WordChainJson.ParseEvent(json));
        }

        [TestCase("{\"type\":\"command_ignored\",\"player\":2,\"reason\":\"not_your_turn\"}", TestName = "Player_2")]
        [TestCase("{\"type\":\"command_ignored\",\"player\":-1,\"reason\":\"not_your_turn\"}", TestName = "Player_minus1")]
        [TestCase("{\"type\":\"command_ignored\",\"player\":\"0\",\"reason\":\"not_your_turn\"}", TestName = "Player_string")]
        [TestCase("{\"type\":\"command_ignored\",\"player\":0.0,\"reason\":\"not_your_turn\"}", TestName = "Player_float")]
        [TestCase("{\"type\":\"match_ended\",\"winner\":2,\"reason\":\"hits_reached\",\"hits\":[3,0]}", TestName = "Winner_2")]
        public void PlayerOutOfRangeOrWrongType_Throws(string json)
        {
            // §2: 플레이어는 정수 0 또는 1
            Assert.Throws<WordChainProtocolException>(() => WordChainJson.ParseEvent(json));
        }

        [TestCase("{\"type\":\"timer_warning\",\"player\":0,\"remaining_ms\":5000.0}", TestName = "Time_float")]
        [TestCase("{\"type\":\"timer_warning\",\"player\":0,\"remaining_ms\":\"5000\"}", TestName = "Time_string")]
        [TestCase("{\"type\":\"timer_warning\",\"player\":0,\"remaining_ms\":-1}", TestName = "Time_negative")]
        public void TimeNotANonNegativeInteger_Throws(string json)
        {
            // §2: 시간은 정수 밀리초. 부동소수 금지
            Assert.Throws<WordChainProtocolException>(() => WordChainJson.ParseEvent(json));
        }

        [TestCase("{\"type\":\"attack_hit\",\"attacker\":0,\"defender\":1,\"hits\":[1],\"cause\":\"timeout\"}", TestName = "Hits_one_item")]
        [TestCase("{\"type\":\"attack_hit\",\"attacker\":0,\"defender\":1,\"hits\":[1,0,0],\"cause\":\"timeout\"}", TestName = "Hits_three_items")]
        [TestCase("{\"type\":\"attack_hit\",\"attacker\":0,\"defender\":1,\"hits\":\"AQA=\",\"cause\":\"timeout\"}", TestName = "Hits_base64")]
        [TestCase("{\"type\":\"attack_hit\",\"attacker\":0,\"defender\":1,\"hits\":[1.0,0],\"cause\":\"timeout\"}", TestName = "Hits_float")]
        public void HitsNotAnIntegerPair_Throws(string json)
        {
            // §2.1: hits는 정수 배열(int[]). 바이트 배열(base64)로 다루지 않는다. §5: 항상 [P0, P1]
            Assert.Throws<WordChainProtocolException>(() => WordChainJson.ParseEvent(json));
        }

        [Test]
        public void NextChars_MustBeStrings()
        {
            // §2.1: next_chars는 문자열 배열
            Assert.Throws<WordChainProtocolException>(() => WordChainJson.ParseEvent(
                "{\"type\":\"match_started\",\"first_player\":0,\"start_word\":\"기차\",\"next_chars\":[52264],\"hits_to_win\":3}"));
        }

        [Test]
        public void UnknownFields_AreIgnored()
        {
            // §2: 모르는 필드는 무시한다(필드 추가는 ABI를 올리지 않는다 — §7)
            var e = (TimerWarningEvent)WordChainJson.ParseEvent(
                "{\"type\":\"timer_warning\",\"player\":1,\"remaining_ms\":4200,\"future_field\":{\"a\":[1,2]}}");

            Assert.That(e.Player, Is.EqualTo(1));
            Assert.That(e.RemainingMs, Is.EqualTo(4200L));
        }

        [Test]
        public void UnknownFieldInResponse_IsIgnored()
        {
            var r = WordChainJson.ParseResponse("{\"ok\":true,\"events\":[],\"timer\":null,\"extra\":1}");

            Assert.That(r.Events.Count, Is.EqualTo(0));
        }

        [Test]
        public void DateLikeString_IsNotConverted()
        {
            // §2.1: 날짜 추측을 끈다(문자열을 날짜로 바꾸지 않는다)
            const string dateLike = "2026-12-04T00:00:00Z";
            var e = (MatchStartedEvent)WordChainJson.ParseEvent(
                "{\"type\":\"match_started\",\"first_player\":0,\"start_word\":\"" + dateLike + "\",\"next_chars\":[\"차\"],\"hits_to_win\":3}");

            Assert.That(e.StartWord, Is.EqualTo(dateLike));
        }

        [Test]
        public void DateLikeString_ThroughSerializerSettings_IsNotConverted()
        {
            const string dateLike = "2026-12-04T00:00:00Z";
            var e = (WordRejectedEvent)JsonConvert.DeserializeObject<WordChainEvent>(
                "{\"type\":\"word_rejected\",\"player\":0,\"reason\":\"already_used\",\"word\":\"" + dateLike + "\"}",
                WordChainJson.Settings);

            Assert.That(e.Word, Is.EqualTo(dateLike));
        }

        [TestCase("{\"ok\":true,\"events\":[]}", TestName = "Response_missing_timer")]
        [TestCase("{\"ok\":true,\"timer\":null}", TestName = "Response_missing_events")]
        [TestCase("{\"events\":[],\"timer\":null}", TestName = "Response_missing_ok")]
        [TestCase("{\"ok\":\"true\",\"events\":[],\"timer\":null}", TestName = "Response_ok_string")]
        [TestCase("{\"ok\":true,\"events\":{},\"timer\":null}", TestName = "Response_events_object")]
        [TestCase("{\"ok\":true,\"events\":[],\"timer\":{\"player\":0,\"remaining_ms\":1000}}", TestName = "Response_timer_missing_limit")]
        [TestCase("[]", TestName = "Response_not_object")]
        [TestCase("{\"ok\":true,\"events\":[],\"timer\":null}{}", TestName = "Response_trailing_content")]
        [TestCase("{\"ok\":true,\"events\":[", TestName = "Response_truncated")]
        [TestCase("", TestName = "Response_empty")]
        public void MalformedResponse_Throws(string json)
        {
            Assert.Throws<WordChainProtocolException>(() => WordChainJson.ParseResponse(json));
        }

        [Test]
        public void NullResponse_ThrowsArgumentNull()
        {
            Assert.Throws<ArgumentNullException>(() => WordChainJson.ParseResponse(null));
        }

        private static void AssertTimer(TurnTimer timer, int player, long remainingMs, long limitMs)
        {
            Assert.That(timer, Is.Not.Null);
            Assert.That(timer.Player, Is.EqualTo(player));
            Assert.That(timer.RemainingMs, Is.EqualTo(remainingMs));
            Assert.That(timer.LimitMs, Is.EqualTo(limitMs));
        }

        private static bool IsOrWraps<T>(Exception ex)
            where T : Exception
        {
            for (var e = ex; e != null; e = e.InnerException)
            {
                if (e is T)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
