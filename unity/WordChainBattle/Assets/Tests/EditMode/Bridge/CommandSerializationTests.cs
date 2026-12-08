// §11 "C# 쓰기": docs/ffi-contract.md §4의 명령을 C#으로 쓴 결과가 예시와 같은 JSON 값인지. seed 경계값 2개.
// 비교는 문자열이 아니라 JSON 값으로 한다(§11 끝: 공백·키 순서는 계약이 아니다).
using System;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace WordChainBattle.Bridge.Tests
{
    [TestFixture]
    public sealed class CommandSerializationTests
    {
        [Test]
        public void StartMatch_Section4_1()
        {
            var config = new MatchConfig
            {
                BattleMode = BattleMode.Tank,
                HitsToWin = 3,
                Seed = 42,
            };
            config.BannedWords.Add("차표");
            config.BannedWords.Add("사탕");
            config.BannedCategories.Add("specialized");

            AssertSameJsonValue(WordChainJson.SerializeCommand(new StartMatchCommand(config)), ContractExamples.StartMatch);
        }

        [Test]
        public void MatchConfig_Defaults_AreScreenDefaults()
        {
            // §4.1 표의 "화면 기본값": hits 3, 정방향 ON, 역방향 OFF, 한방단어 허용, 네 종류 모두 허용
            var config = new MatchConfig();

            Assert.That(config.BattleMode, Is.EqualTo(BattleMode.Tank));
            Assert.That(config.HitsToWin, Is.EqualTo((byte)3));
            Assert.That(config.BannedWords, Is.Empty);
            Assert.That(config.BannedCategories, Is.Empty);
            Assert.That(config.Rules.DueumForward, Is.True);
            Assert.That(config.Rules.DueumReverse, Is.False);
            Assert.That(config.Rules.AllowDeadEndWords, Is.True);
            Assert.That(config.Rules.AllowDialect, Is.True);
            Assert.That(config.Rules.AllowNorthKorean, Is.True);
            Assert.That(config.Rules.AllowArchaic, Is.True);
            Assert.That(config.Rules.AllowOpendictOnly, Is.True);
        }

        [Test]
        public void StartMatch_SeedU64Max_Section4_1()
        {
            var json = WordChainJson.SerializeCommand(new StartMatchCommand(new MatchConfig { Seed = ulong.MaxValue }));

            AssertSameJsonValue(json, ContractExamples.StartMatchSeedU64Max);
            // double을 거치면 1.8446744073709552E+19가 된다. 정수 그대로 쓰였는지 원문으로도 확인한다.
            Assert.That(json, Does.Contain("\"seed\":18446744073709551615"));
        }

        [Test]
        public void StartMatch_Seed2Pow53Plus1_Section4_1()
        {
            var json = WordChainJson.SerializeCommand(new StartMatchCommand(new MatchConfig { Seed = 9007199254740993UL }));

            AssertSameJsonValue(json, ContractExamples.StartMatchSeed2Pow53Plus1);
            // double로는 9007199254740992가 된다.
            Assert.That(json, Does.Contain("\"seed\":9007199254740993"));
        }

        [Test]
        public void StartMatch_WritesEveryField()
        {
            // §2: 이 계약(ABI 2)의 필드는 모두 필수다. 기본값이어도 생략하지 않는다.
            var json = JObject.Parse(WordChainJson.SerializeCommand(new StartMatchCommand(new MatchConfig())));
            var config = (JObject)json["config"];
            var rules = (JObject)config["rules"];

            Assert.That(PropertyNames(json), Is.EquivalentTo(new[] { "type", "config" }));
            Assert.That(
                PropertyNames(config),
                Is.EquivalentTo(new[] { "battle_mode", "hits_to_win", "banned_words", "banned_categories", "rules", "seed" }));
            Assert.That(
                PropertyNames(rules),
                Is.EquivalentTo(new[]
                {
                    "dueum_forward", "dueum_reverse", "allow_dead_end_words", "allow_dialect",
                    "allow_north_korean", "allow_archaic", "allow_opendict_only",
                }));
        }

        [TestCase(BattleMode.Tank, "tank")]
        [TestCase(BattleMode.ArmWrestling, "arm_wrestling")]
        [TestCase(BattleMode.TugOfWar, "tug_of_war")]
        [TestCase(BattleMode.RobotBoxing, "robot_boxing")]
        public void StartMatch_BattleModeIsSnakeCaseString(BattleMode mode, string wire)
        {
            var json = JObject.Parse(WordChainJson.SerializeCommand(new StartMatchCommand(new MatchConfig { BattleMode = mode })));

            Assert.That(json["config"]["battle_mode"].Type, Is.EqualTo(JTokenType.String));
            Assert.That((string)json["config"]["battle_mode"], Is.EqualTo(wire));
        }

        [Test]
        public void StartMatch_FlippedRules_AreWrittenAsGiven()
        {
            var config = new MatchConfig
            {
                HitsToWin = 9,
                Rules = new RuleOptions
                {
                    DueumForward = false,
                    DueumReverse = true,
                    AllowDeadEndWords = false,
                    AllowDialect = false,
                    AllowNorthKorean = false,
                    AllowArchaic = false,
                    AllowOpendictOnly = false,
                },
            };
            var rules = JObject.Parse(WordChainJson.SerializeCommand(new StartMatchCommand(config)))["config"]["rules"];

            Assert.That((bool)rules["dueum_forward"], Is.False);
            Assert.That((bool)rules["dueum_reverse"], Is.True);
            Assert.That((bool)rules["allow_dead_end_words"], Is.False);
            Assert.That((bool)rules["allow_dialect"], Is.False);
            Assert.That((bool)rules["allow_north_korean"], Is.False);
            Assert.That((bool)rules["allow_archaic"], Is.False);
            Assert.That((bool)rules["allow_opendict_only"], Is.False);
        }

        [Test]
        public void StartMatch_HitsToWinIsAnInteger_NotBase64()
        {
            // HitsToWin은 byte. 바이트 배열처럼 base64로 쓰이면 안 된다(§2.1과 같은 위험).
            var token = JObject.Parse(WordChainJson.SerializeCommand(new StartMatchCommand(new MatchConfig { HitsToWin = 255 })))["config"]["hits_to_win"];

            Assert.That(token.Type, Is.EqualTo(JTokenType.Integer));
            Assert.That((int)token, Is.EqualTo(255));
        }

        [Test]
        public void SubmitWord_Section4_2_SendsInputAsIs()
        {
            // §2 "단어": 명령의 word는 입력 그대로 보낸다(정규화는 Rust가 한다 — Unity는 하지 않는다)
            AssertSameJsonValue(WordChainJson.SerializeCommand(new SubmitWordCommand(0, " 차 표 ")), ContractExamples.SubmitWord);
        }

        [Test]
        public void SubmitWord_NfdInput_IsNotNormalizedByCSharp()
        {
            // NFD(자모 분리) "기차" — 소스에 이스케이프로 적는다(에디터가 NFC로 바꿀 수 있다).
            const string nfd = "기차";
            var json = JObject.Parse(WordChainJson.SerializeCommand(new SubmitWordCommand(1, nfd)));

            Assert.That((string)json["word"], Is.EqualTo(nfd));
            Assert.That((string)json["word"], Is.Not.EqualTo("기차"));
        }

        [Test]
        public void SubmitWord_ControlCharacters_AreEscapedNotDropped()
        {
            // NUL·줄바꿈 등은 JSON 이스케이프로 그대로 전달된다(판정은 엔진 — invalid_input). 브리지가 지우지 않는다.
            const string raw = "차\u0000표\n";
            var json = WordChainJson.SerializeCommand(new SubmitWordCommand(0, raw));

            Assert.That(json.IndexOf('\0'), Is.LessThan(0), "명령 JSON에 날 NUL이 있으면 C 문자열이 잘린다(§2 인코딩)");
            Assert.That((string)JObject.Parse(json)["word"], Is.EqualTo(raw));
        }

        [Test]
        public void GiveUpTurn_Section4_3()
        {
            AssertSameJsonValue(WordChainJson.SerializeCommand(new GiveUpTurnCommand(1)), ContractExamples.GiveUpTurn);
        }

        [Test]
        public void Tick_Section4_4()
        {
            AssertSameJsonValue(WordChainJson.SerializeCommand(new TickCommand(100)), ContractExamples.Tick);
        }

        [TestCase(0u)]
        [TestCase(20000u)]
        [TestCase(4294967295u)]
        public void Tick_ElapsedRange_0To2Pow32Minus1(uint elapsed)
        {
            // §4.4: elapsed_ms는 0 ~ 2^32−1의 정수
            var json = WordChainJson.SerializeCommand(new TickCommand(elapsed));

            AssertSameJsonValue(json, "{\"type\":\"tick\",\"elapsed_ms\":" + elapsed + "}");
        }

        [Test]
        public void Forfeit_Section4_5()
        {
            AssertSameJsonValue(WordChainJson.SerializeCommand(new ForfeitCommand(1)), ContractExamples.Forfeit);
        }

        [TestCase(-1)]
        [TestCase(2)]
        public void PlayerOutsideZeroOne_IsRejectedBeforeSending(int player)
        {
            // §2: 플레이어는 0 또는 1. 브리지는 보내기 전에 막는다(엔진이면 invalid_command).
            Assert.Throws<ArgumentOutOfRangeException>(() => new SubmitWordCommand(player, "기차"));
            Assert.Throws<ArgumentOutOfRangeException>(() => new GiveUpTurnCommand(player));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ForfeitCommand(player));
        }

        [Test]
        public void NullArguments_AreRejected()
        {
            Assert.Throws<ArgumentNullException>(() => new SubmitWordCommand(0, null));
            Assert.Throws<ArgumentNullException>(() => new StartMatchCommand(null));
            Assert.Throws<ArgumentNullException>(() => WordChainJson.SerializeCommand(null));
        }

        [Test]
        public void NullBannedWord_IsRejected()
        {
            var config = new MatchConfig();
            config.BannedWords.Add(null);

            Assert.Throws<ArgumentException>(() => WordChainJson.SerializeCommand(new StartMatchCommand(config)));
        }

        [Test]
        public void CommandTypes_MatchContract()
        {
            Assert.That(new StartMatchCommand(new MatchConfig()).Type, Is.EqualTo("start_match"));
            Assert.That(new SubmitWordCommand(0, "기차").Type, Is.EqualTo("submit_word"));
            Assert.That(new GiveUpTurnCommand(0).Type, Is.EqualTo("give_up_turn"));
            Assert.That(new TickCommand(0).Type, Is.EqualTo("tick"));
            Assert.That(new ForfeitCommand(0).Type, Is.EqualTo("forfeit"));
        }

        [Test]
        public void SerializerSettings_ProduceSameJsonValue()
        {
            // WordChainJson.Settings 경로(JsonConvert.SerializeObject)도 같은 값을 쓴다
            var config = new MatchConfig { Seed = ulong.MaxValue };
            var command = new StartMatchCommand(config);

            AssertSameJsonValue(JsonConvert.SerializeObject(command, WordChainJson.Settings), WordChainJson.SerializeCommand(command));
            AssertSameJsonValue(
                JsonConvert.SerializeObject(new SubmitWordCommand(0, " 차 표 "), WordChainJson.Settings),
                ContractExamples.SubmitWord);
        }

        private static void AssertSameJsonValue(string actual, string expected)
        {
            var a = Parse(actual);
            var e = Parse(expected);
            Assert.That(JToken.DeepEquals(a, e), Is.True, "actual:   " + actual + "\nexpected: " + expected);
        }

        private static JToken Parse(string json)
        {
            // 날짜 추측을 끄고 읽는다(비교 자체가 값을 바꾸지 않게).
            using (var reader = new JsonTextReader(new System.IO.StringReader(json)) { DateParseHandling = DateParseHandling.None })
            {
                return JToken.ReadFrom(reader);
            }
        }

        private static string[] PropertyNames(JObject obj)
        {
            var names = new System.Collections.Generic.List<string>();
            foreach (var p in obj.Properties())
            {
                names.Add(p.Name);
            }

            return names.ToArray();
        }
    }
}
