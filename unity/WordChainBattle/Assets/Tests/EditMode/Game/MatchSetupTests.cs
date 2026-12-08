// MatchSetup → start_match JSON (ffi-contract §4.1).
// 근거: ffi-contract §4.1 표와 목록, ADR-0003(두음 기본값), ADR-0005(한방단어 기본 허용), ADR-0010(종류 기본 허용),
//       ADR-0013(제한시간 필드 없음), CLAUDE.md §6·architecture.md §9.5(안전 프리셋은 끌 수 없다), categories.md §1, P6(이름 안 보냄).
using System;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using WordChainBattle.Bridge;

namespace WordChainBattle.Game.Tests
{
    [TestFixture]
    public sealed class MatchSetupTests
    {
        private static readonly string[] SafetyPresetIds = { "profanity", "sexual", "violence", "hate", "substance" };
        private static readonly string[] OptionalIds = { "specialized", "religion", "military" };

        private static JObject ConfigJson(MatchSetup setup, ulong seed = 42)
        {
            var json = WordChainJson.SerializeCommand(new StartMatchCommand(setup.ToMatchConfig(seed)));
            var root = JObject.Parse(json);
            Assert.That((string)root["type"], Is.EqualTo("start_match"));
            return (JObject)root["config"];
        }

        // ───────────── 기본값 ─────────────

        [Test]
        public void Defaults_RuleOptionsMatchTheContractScreenDefaults()
        {
            var rules = (JObject)ConfigJson(new MatchSetup())["rules"];

            Assert.That((bool)rules["dueum_forward"], Is.True, "정방향 ON(ADR-0003)");
            Assert.That((bool)rules["dueum_reverse"], Is.False, "역방향 OFF(ADR-0003)");
            Assert.That((bool)rules["allow_dead_end_words"], Is.True, "한방단어 기본 허용(ADR-0005)");
            Assert.That((bool)rules["allow_dialect"], Is.True);
            Assert.That((bool)rules["allow_north_korean"], Is.True);
            Assert.That((bool)rules["allow_archaic"], Is.True);
            Assert.That((bool)rules["allow_opendict_only"], Is.True);
        }

        [Test]
        public void Defaults_HitsToWinIs3AndModeIsTank()
        {
            var config = ConfigJson(new MatchSetup());

            Assert.That((int)config["hits_to_win"], Is.EqualTo(3), "R2");
            Assert.That((string)config["battle_mode"], Is.EqualTo("tank"));
            Assert.That(config["banned_words"], Is.InstanceOf<JArray>());
            Assert.That(((JArray)config["banned_words"]).Count, Is.EqualTo(0));
        }

        [Test]
        public void Defaults_MatchTheContractExampleShape()
        {
            // §4.1 seed 경계 예시 1과 같은 설정(기본값 + u64 최댓값 seed)은 문서의 JSON과 값이 같다.
            var expected = JObject.Parse("{\"battle_mode\":\"tank\",\"hits_to_win\":3,\"banned_words\":[],\"banned_categories\":[],\"rules\":{\"dueum_forward\":true,\"dueum_reverse\":false,\"allow_dead_end_words\":true,\"allow_dialect\":true,\"allow_north_korean\":true,\"allow_archaic\":true,\"allow_opendict_only\":true},\"seed\":18446744073709551615}");
            var actual = ConfigJson(new MatchSetup(), ulong.MaxValue);

            Assert.That(JToken.DeepEquals(Normalize(actual), Normalize(expected)), Is.True,
                "기본 설정의 JSON이 §4.1 예시와 다르다: " + actual.ToString(Newtonsoft.Json.Formatting.None));
        }

        // ───────────── 필드 ─────────────

        [Test]
        public void Config_HasExactlyTheContractFields_NoTimeLimitNoPlayers()
        {
            var config = ConfigJson(new MatchSetup());

            Assert.That(config.Properties().Select(p => p.Name),
                Is.EquivalentTo(new[] { "battle_mode", "hits_to_win", "banned_words", "banned_categories", "rules", "seed" }),
                "§4.1: 제한시간 필드 없음(ADR-0013), 플레이어·닉네임 필드 없음");
            Assert.That(((JObject)config["rules"]).Properties().Select(p => p.Name),
                Is.EquivalentTo(new[]
                {
                    "dueum_forward", "dueum_reverse", "allow_dead_end_words", "allow_dialect", "allow_north_korean", "allow_archaic",
                    "allow_opendict_only",
                }));
        }

        [Test]
        public void Config_NoTimeRelatedValueAnywhere()
        {
            var json = WordChainJson.SerializeCommand(new StartMatchCommand(new MatchSetup().ToMatchConfig(1)));

            Assert.That(json, Does.Not.Contain("time").IgnoreCase);
            Assert.That(json, Does.Not.Contain("limit").IgnoreCase);
            Assert.That(json, Does.Not.Contain("20000"));
        }

        [Test]
        public void Config_PlayerNamesAreNotSent()
        {
            // architecture.md §9.5 / P6: 이름은 기기 안에만 있고 엔진으로 넘어가지 않는다.
            var setup = new MatchSetup();
            Assert.That(setup.TrySetPlayerName(0, 2), Is.True);
            var json = WordChainJson.SerializeCommand(new StartMatchCommand(setup.ToMatchConfig(1)));

            Assert.That(json, Does.Not.Contain(setup.PlayerName(0)));
            Assert.That(json, Does.Not.Contain(setup.PlayerName(1)));
        }

        [Test]
        public void Config_SeedIsPassedWithoutLoss()
        {
            Assert.That((ulong)ConfigJson(new MatchSetup(), 9007199254740993UL)["seed"], Is.EqualTo(9007199254740993UL));
            Assert.That((ulong)ConfigJson(new MatchSetup(), ulong.MaxValue)["seed"], Is.EqualTo(ulong.MaxValue));
        }

        [Test]
        public void Config_RuleOptionsChangedOnSetupAreSerialized()
        {
            var setup = new MatchSetup
            {
                DueumForward = false,
                DueumReverse = true,
                AllowDeadEndWords = false,
                AllowDialect = false,
                AllowNorthKorean = false,
                AllowArchaic = false,
                AllowOpendictOnly = false,
            };
            var rules = (JObject)ConfigJson(setup)["rules"];

            Assert.That((bool)rules["dueum_forward"], Is.False);
            Assert.That((bool)rules["dueum_reverse"], Is.True);
            Assert.That((bool)rules["allow_dead_end_words"], Is.False);
            Assert.That((bool)rules["allow_dialect"], Is.False);
            Assert.That((bool)rules["allow_north_korean"], Is.False);
            Assert.That((bool)rules["allow_archaic"], Is.False);
            Assert.That((bool)rules["allow_opendict_only"], Is.False);
        }

        // ───────────── 금지어 ─────────────

        [Test]
        public void BannedWords_AreSerializedInOrder()
        {
            var setup = new MatchSetup();
            setup.AddBannedWords("차표, 사탕");
            setup.AddBannedWords("기차");

            Assert.That(((JArray)ConfigJson(setup)["banned_words"]).Select(t => (string)t), Is.EqualTo(new[] { "차표", "사탕", "기차" }));
        }

        [Test]
        public void BannedWords_AreNotNormalizedByCSharp()
        {
            // §4.1: "엔진이 정규화한다". NFD(자모 분리)와 글자 사이 공백은 그대로 넘긴다.
            const string nfd = "기차"; // 기차(NFD)
            var setup = new MatchSetup();
            setup.AddBannedWords(nfd);
            setup.AddBannedWords("사 탕");

            var words = ((JArray)ConfigJson(setup)["banned_words"]).Select(t => (string)t).ToArray();
            Assert.That(words, Is.EqualTo(new[] { nfd, "사 탕" }));
        }

        [Test]
        public void BannedWords_EmptyPiecesAreNotSent()
        {
            var setup = new MatchSetup();
            setup.AddBannedWords(" , ,\n");

            Assert.That(((JArray)ConfigJson(setup)["banned_words"]).Count, Is.EqualTo(0));
        }

        [Test]
        public void BannedWords_RemoveAndClear()
        {
            var setup = new MatchSetup();
            setup.AddBannedWords("차표,사탕");
            setup.RemoveLastBannedWord();
            Assert.That(((JArray)ConfigJson(setup)["banned_words"]).Select(t => (string)t), Is.EqualTo(new[] { "차표" }));

            setup.ClearBannedWords();
            Assert.That(((JArray)ConfigJson(setup)["banned_words"]).Count, Is.EqualTo(0));
        }

        // ───────────── 카테고리 ─────────────

        [Test]
        public void Categories_CatalogMatchesCategoriesDoc()
        {
            Assert.That(CategoryCatalog.SafetyPreset, Is.EquivalentTo(SafetyPresetIds), "CLAUDE.md §6 / ffi-contract §4.1의 기본 안전 프리셋 5종");
            Assert.That(CategoryCatalog.Optional, Is.EquivalentTo(OptionalIds));
        }

        [Test]
        public void Categories_OptionalCategoryIsSerializedAndCanBeRemovedAgain()
        {
            var setup = new MatchSetup();
            setup.SetExtraCategoryBanned("specialized", true);
            setup.SetExtraCategoryBanned("military", true);
            setup.SetExtraCategoryBanned("military", true);
            Assert.That(((JArray)ConfigJson(setup)["banned_categories"]).Select(t => (string)t), Is.EquivalentTo(new[] { "specialized", "military" }));

            setup.SetExtraCategoryBanned("specialized", false);
            Assert.That(((JArray)ConfigJson(setup)["banned_categories"]).Select(t => (string)t), Is.EqualTo(new[] { "military" }));
        }

        [Test]
        public void Categories_AllSerializedIdsAreValidContractIds()
        {
            var setup = new MatchSetup();
            foreach (var id in OptionalIds)
            {
                setup.SetExtraCategoryBanned(id, true);
            }

            var ids = ((JArray)ConfigJson(setup)["banned_categories"]).Select(t => (string)t);
            Assert.That(ids, Is.SubsetOf(SafetyPresetIds.Concat(OptionalIds)), "모르는 id는 invalid_config(§4.1)");
        }

        [TestCase("profanity")]
        [TestCase("sexual")]
        [TestCase("violence")]
        [TestCase("hate")]
        [TestCase("substance")]
        public void Categories_SafetyPresetCannotBeTurnedOff(string presetId)
        {
            // 기본 안전 프리셋은 끌 수 없다(CLAUDE.md §6, architecture.md §9.5). 설정 모델에도 끄는 길이 없어야 한다.
            var setup = new MatchSetup();

            Assert.Throws<ArgumentException>(() => setup.SetExtraCategoryBanned(presetId, false));
        }

        [Test]
        public void Categories_SafetyPresetHasNoSwitchInTheConfig()
        {
            // 계약에는 프리셋을 끄는 필드가 없다(§4.1). 엔진이 항상 적용하므로 banned_categories에 적지 않아도 된다.
            // → JSON 어디에도 프리셋을 켜고 끄는 값이 없고, 적는다면 다섯 개를 모두 적는다.
            var config = ConfigJson(new MatchSetup());
            var all = config.ToString(Newtonsoft.Json.Formatting.None);

            Assert.That(all, Does.Not.Contain("preset").IgnoreCase);
            Assert.That(all, Does.Not.Contain("safety").IgnoreCase);
            var listed = ((JArray)config["banned_categories"]).Select(t => (string)t).Intersect(SafetyPresetIds).Count();
            Assert.That(listed == 0 || listed == SafetyPresetIds.Length, Is.True, "일부만 적으면 나머지를 끈 것처럼 읽힌다");

            var rules = typeof(RuleOptions).GetProperties().Select(p => p.Name.ToLowerInvariant());
            Assert.That(rules.Any(n => n.Contains("profan") || n.Contains("safety") || n.Contains("preset")), Is.False);
        }

        [Test]
        public void Categories_UnknownIdIsRejectedBySetup()
        {
            var setup = new MatchSetup();

            Assert.Throws<ArgumentException>(() => setup.SetExtraCategoryBanned("politics", true));
        }

        // ───────────── 종목 ─────────────

        [Test]
        public void BattleMode_IsStoredOnly_TankIsSelectable()
        {
            var setup = new MatchSetup();

            Assert.That(setup.TrySetBattleMode(BattleMode.Tank), Is.True);
            Assert.That((string)ConfigJson(setup)["battle_mode"], Is.EqualTo("tank"));
        }

        private static JToken Normalize(JToken token)
        {
            // 숫자 형(정수/큰 정수) 차이를 없애고 비교한다.
            return JToken.Parse(token.ToString(Newtonsoft.Json.Formatting.None));
        }
    }
}
