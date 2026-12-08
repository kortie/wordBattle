// 거절 사유 11종의 양방향 매핑 (docs/ffi-contract.md §5.3, ADR-0006·0016·0025).
// C# 값 → JSON 문자열은 WordChainJson.ToWire, JSON 문자열 → C# 값은 word_rejected 이벤트를 읽어서 확인한다
// (문자열 → 값 변환 함수는 공개 API가 아니다).
using System;
using System.Linq;
using NUnit.Framework;

namespace WordChainBattle.Bridge.Tests
{
    [TestFixture]
    public sealed class RejectReasonMappingTests
    {
        /// <summary>§5.3 표의 순서(= 판정 순서)와 JSON 값.</summary>
        private static readonly (RejectReason Reason, string Wire)[] Section5_3Table =
        {
            (RejectReason.InvalidInput, "invalid_input"),
            (RejectReason.TooShort, "too_short"),
            (RejectReason.WrongStartChar, "wrong_start_char"),
            (RejectReason.AlreadyUsed, "already_used"),
            (RejectReason.BannedWord, "banned_word"),
            (RejectReason.NotInDictionary, "not_in_dictionary"),
            (RejectReason.NotNoun, "not_noun"),
            (RejectReason.ExcludedWordKind, "excluded_word_kind"),
            (RejectReason.BannedCategory, "banned_category"),
            (RejectReason.DeadEndWord, "dead_end_word"),
            (RejectReason.DeadEndOnFirstMove, "dead_end_on_first_move"),
        };

        [Test]
        public void Enum_HasExactlyElevenValues()
        {
            Assert.That(Enum.GetValues(typeof(RejectReason)).Length, Is.EqualTo(11));
        }

        [Test]
        public void Enum_DeclarationOrder_MatchesCheckOrder()
        {
            // RejectReason 주석: "선언 순서는 엔진의 판정 순서와 같다". §5.3 표의 위→아래와 비교한다.
            var declared = Enum.GetValues(typeof(RejectReason)).Cast<RejectReason>().OrderBy(r => (int)r).ToArray();
            var expected = Section5_3Table.Select(row => row.Reason).ToArray();

            Assert.That(declared, Is.EqualTo(expected));
        }

        [TestCase(RejectReason.InvalidInput, "invalid_input")]
        [TestCase(RejectReason.TooShort, "too_short")]
        [TestCase(RejectReason.WrongStartChar, "wrong_start_char")]
        [TestCase(RejectReason.AlreadyUsed, "already_used")]
        [TestCase(RejectReason.BannedWord, "banned_word")]
        [TestCase(RejectReason.NotInDictionary, "not_in_dictionary")]
        [TestCase(RejectReason.NotNoun, "not_noun")]
        [TestCase(RejectReason.ExcludedWordKind, "excluded_word_kind")]
        [TestCase(RejectReason.BannedCategory, "banned_category")]
        [TestCase(RejectReason.DeadEndWord, "dead_end_word")]
        [TestCase(RejectReason.DeadEndOnFirstMove, "dead_end_on_first_move")]
        public void ToWire_MatchesContract(RejectReason reason, string wire)
        {
            Assert.That(WordChainJson.ToWire(reason), Is.EqualTo(wire));
        }

        [TestCase("invalid_input", RejectReason.InvalidInput)]
        [TestCase("too_short", RejectReason.TooShort)]
        [TestCase("wrong_start_char", RejectReason.WrongStartChar)]
        [TestCase("already_used", RejectReason.AlreadyUsed)]
        [TestCase("banned_word", RejectReason.BannedWord)]
        [TestCase("not_in_dictionary", RejectReason.NotInDictionary)]
        [TestCase("not_noun", RejectReason.NotNoun)]
        [TestCase("excluded_word_kind", RejectReason.ExcludedWordKind)]
        [TestCase("banned_category", RejectReason.BannedCategory)]
        [TestCase("dead_end_word", RejectReason.DeadEndWord)]
        [TestCase("dead_end_on_first_move", RejectReason.DeadEndOnFirstMove)]
        public void FromWire_MatchesContract(string wire, RejectReason reason)
        {
            Assert.That(ParseReason(wire), Is.EqualTo(reason));
        }

        [Test]
        public void EveryEnumValue_RoundTrips()
        {
            foreach (RejectReason reason in Enum.GetValues(typeof(RejectReason)))
            {
                Assert.That(ParseReason(WordChainJson.ToWire(reason)), Is.EqualTo(reason), reason.ToString());
            }
        }

        [Test]
        public void WireValues_AreDistinctSnakeCase()
        {
            var wires = Enum.GetValues(typeof(RejectReason)).Cast<RejectReason>().Select(r => WordChainJson.ToWire(r)).ToArray();

            Assert.That(wires, Is.Unique);
            foreach (var wire in wires)
            {
                // §2: 필드 이름과 enum 값은 모두 snake_case
                Assert.That(wire, Does.Match("^[a-z]+(_[a-z]+)*$"), wire);
            }
        }

        [TestCase("dead_end", TestName = "Unknown_dead_end")]
        [TestCase("DeadEndOnFirstMove", TestName = "Unknown_PascalCase")]
        [TestCase("DEAD_END_WORD", TestName = "Unknown_UpperCase")]
        [TestCase("dead_end_on_first_move ", TestName = "Unknown_trailing_space")]
        [TestCase("", TestName = "Unknown_empty")]
        [TestCase("first_move_dead_end", TestName = "Unknown_reordered")]
        public void UnknownWireValue_Throws(string wire)
        {
            // §2: 모르는 enum 값 → C#은 예외. 대소문자·공백을 너그럽게 받지 않는다.
            Assert.Throws<WordChainProtocolException>(() => ParseReason(wire));
        }

        [Test]
        public void UnknownReason_InsideResponse_Throws()
        {
            // 새 라이브러리가 새 사유를 보내면(ABI가 달라야 하는 상황) 응답 전체를 거부한다.
            var json = ContractExamples.ResponseWith(
                "{\"type\":\"word_rejected\",\"player\":0,\"reason\":\"some_future_reason\",\"word\":null}");

            Assert.Throws<WordChainProtocolException>(() => WordChainJson.ParseResponse(json));
        }

        [Test]
        public void ToWire_UndefinedEnumValue_Throws()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => WordChainJson.ToWire((RejectReason)99));
        }

        // ───────────── BattleMode (§4.1) — 같은 성격의 매핑 ─────────────

        [TestCase(BattleMode.Tank, "tank")]
        [TestCase(BattleMode.ArmWrestling, "arm_wrestling")]
        [TestCase(BattleMode.TugOfWar, "tug_of_war")]
        [TestCase(BattleMode.RobotBoxing, "robot_boxing")]
        public void BattleMode_ToWire_MatchesContract(BattleMode mode, string wire)
        {
            Assert.That(WordChainJson.ToWire(mode), Is.EqualTo(wire));
        }

        [Test]
        public void BattleMode_HasFourValues()
        {
            Assert.That(Enum.GetValues(typeof(BattleMode)).Length, Is.EqualTo(4));
        }

        [Test]
        public void BattleMode_ToWire_UndefinedValue_Throws()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => WordChainJson.ToWire((BattleMode)99));
        }

        private static RejectReason ParseReason(string wire)
        {
            var json = "{\"type\":\"word_rejected\",\"player\":0,\"reason\":\"" + wire + "\",\"word\":null}";
            return ((WordRejectedEvent)WordChainJson.ParseEvent(json)).Reason;
        }
    }
}
