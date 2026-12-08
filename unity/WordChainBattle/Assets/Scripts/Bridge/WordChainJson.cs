// 명령 쓰기와 응답 읽기 (docs/ffi-contract.md §2, §2.1, §3~§6).
//
// - 브리지 전용 설정을 쓴다. 전역 기본 설정(JsonConvert.DefaultSettings)에 기대지 않는다.
// - 다형 이벤트는 "type" 값으로 구체 형을 고른다. 형 이름을 JSON에 싣는 기능(TypeNameHandling)은 쓰지 않는다.
// - DTO를 리플렉션으로 채우지 않고 필드를 하나씩 직접 읽고 쓴다. IL2CPP(AOT)의 코드 제거·제네릭 문제를 피하고,
//   "있어야 한다 / null 허용" 검사를 필드마다 분명히 하기 위해서다.
// - 여기에는 판정 로직이 없다. 문자열 ↔ 값의 대응뿐이다.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine.Scripting;

namespace WordChainBattle.Bridge
{
    /// <summary>계약의 JSON을 읽고 쓰는 곳. 브리지와 테스트(가짜 엔진 포함)가 같은 코드를 쓴다.</summary>
    public static class WordChainJson
    {
        private const int MaxDepth = 32;

        /// <summary>
        /// 브리지 전용 직렬화 설정. <c>JsonConvert.SerializeObject(command, WordChainJson.Settings)</c>나
        /// <c>DeserializeObject&lt;WordChainEvent&gt;(json, WordChainJson.Settings)</c>로도 쓸 수 있다.
        /// </summary>
        public static JsonSerializerSettings Settings => CreateSettings();

        private static JsonSerializerSettings CreateSettings()
        {
            return new JsonSerializerSettings
            {
                TypeNameHandling = TypeNameHandling.None,
                MetadataPropertyHandling = MetadataPropertyHandling.Ignore,
                DateParseHandling = DateParseHandling.None,
                FloatParseHandling = FloatParseHandling.Double,
                MissingMemberHandling = MissingMemberHandling.Ignore,
                NullValueHandling = NullValueHandling.Include,
                Formatting = Formatting.None,
                Culture = CultureInfo.InvariantCulture,
                MaxDepth = MaxDepth,
                Converters = new List<JsonConverter>
                {
                    new WordChainCommandConverter(),
                    new WordChainEventConverter(),
                },
            };
        }

        // ───────────── 명령 쓰기 (§4) ─────────────

        /// <summary>명령을 계약의 JSON으로 쓴다. 모든 필드를 쓴다(생략 없음).</summary>
        public static string SerializeCommand(WordChainCommand command)
        {
            if (command == null)
            {
                throw new ArgumentNullException(nameof(command));
            }

            using (var text = new StringWriter(CultureInfo.InvariantCulture))
            {
                using (var writer = new JsonTextWriter(text) { Formatting = Formatting.None })
                {
                    WriteCommand(writer, command);
                }

                return text.ToString();
            }
        }

        internal static void WriteCommand(JsonWriter writer, WordChainCommand command)
        {
            writer.WriteStartObject();
            writer.WritePropertyName("type");
            writer.WriteValue(command.Type);
            switch (command)
            {
                case StartMatchCommand start:
                    writer.WritePropertyName("config");
                    WriteConfig(writer, start.Config);
                    break;
                case SubmitWordCommand submit:
                    writer.WritePropertyName("player");
                    writer.WriteValue(submit.Player);
                    writer.WritePropertyName("word");
                    writer.WriteValue(submit.Word);
                    break;
                case GiveUpTurnCommand giveUp:
                    writer.WritePropertyName("player");
                    writer.WriteValue(giveUp.Player);
                    break;
                case TickCommand tick:
                    writer.WritePropertyName("elapsed_ms");
                    writer.WriteValue(tick.ElapsedMs);
                    break;
                case ForfeitCommand forfeit:
                    writer.WritePropertyName("player");
                    writer.WriteValue(forfeit.Player);
                    break;
                default:
                    throw new ArgumentException("unknown command type: " + command.GetType().Name, nameof(command));
            }

            writer.WriteEndObject();
        }

        private static void WriteConfig(JsonWriter writer, MatchConfig config)
        {
            var rules = config.Rules ?? throw new ArgumentException("MatchConfig.Rules is null");
            writer.WriteStartObject();
            writer.WritePropertyName("battle_mode");
            writer.WriteValue(ToWire(config.BattleMode));
            writer.WritePropertyName("hits_to_win");
            writer.WriteValue((int)config.HitsToWin);
            writer.WritePropertyName("banned_words");
            WriteStrings(writer, config.BannedWords, "banned_words");
            writer.WritePropertyName("banned_categories");
            WriteStrings(writer, config.BannedCategories, "banned_categories");
            writer.WritePropertyName("rules");
            writer.WriteStartObject();
            writer.WritePropertyName("dueum_forward");
            writer.WriteValue(rules.DueumForward);
            writer.WritePropertyName("dueum_reverse");
            writer.WriteValue(rules.DueumReverse);
            writer.WritePropertyName("allow_dead_end_words");
            writer.WriteValue(rules.AllowDeadEndWords);
            writer.WritePropertyName("allow_dialect");
            writer.WriteValue(rules.AllowDialect);
            writer.WritePropertyName("allow_north_korean");
            writer.WriteValue(rules.AllowNorthKorean);
            writer.WritePropertyName("allow_archaic");
            writer.WriteValue(rules.AllowArchaic);
            writer.WritePropertyName("allow_opendict_only");
            writer.WriteValue(rules.AllowOpendictOnly);
            writer.WriteEndObject();
            writer.WritePropertyName("seed");
            // ulong 그대로 쓴다. double을 거치지 않는다(§2 "숫자 범위").
            writer.WriteValue(config.Seed);
            writer.WriteEndObject();
        }

        private static void WriteStrings(JsonWriter writer, IEnumerable<string> items, string field)
        {
            writer.WriteStartArray();
            foreach (var item in items)
            {
                if (item == null)
                {
                    throw new ArgumentException(field + " contains null");
                }

                writer.WriteValue(item);
            }

            writer.WriteEndArray();
        }

        // ───────────── 응답 읽기 (§3, §6) ─────────────

        /// <summary>
        /// <c>wc_engine_apply</c>의 응답을 읽는다. <c>ok:false</c>면 예외를 올린다
        /// (<see cref="NoStartWordException"/> 또는 <see cref="WordChainEngineException"/>).
        /// </summary>
        public static EngineResponse ParseResponse(string json)
        {
            var root = AsObject(Load(json), "response");
            if (!ReadBool(root, "ok"))
            {
                throw ErrorFrom(root);
            }

            var eventTokens = AsArray(Require(root, "events"), "events");
            var events = new List<WordChainEvent>(eventTokens.Count);
            foreach (var token in eventTokens)
            {
                events.Add(EventFromToken(token));
            }

            return new EngineResponse(events.AsReadOnly(), ReadTimer(root));
        }

        /// <summary>
        /// 오류 응답(§6)을 예외로 바꾼다(올리지 않고 돌려준다). <c>wc_engine_new</c>의 <c>*out_error</c>에도 쓴다.
        /// </summary>
        public static WordChainEngineException ParseError(string json)
        {
            var root = AsObject(Load(json), "response");
            if (ReadBool(root, "ok"))
            {
                throw new WordChainProtocolException("expected an error response but ok is true");
            }

            return ErrorFrom(root);
        }

        /// <summary>이벤트 하나를 읽는다. 모르는 <c>type</c>은 예외다(조용히 무시하지 않는다).</summary>
        public static WordChainEvent ParseEvent(string json)
        {
            return EventFromToken(Load(json));
        }

        private static WordChainEngineException ErrorFrom(JObject root)
        {
            var error = AsObject(Require(root, "error"), "error");
            // code는 문자열로 둔다. 모르는 값이어도 일반 오류로 다룬다(§2의 예외 규칙).
            var code = ReadString(error, "code");
            var message = ReadString(error, "message");
            if (code == WordChainErrorCodes.NoStartWord)
            {
                return new NoStartWordException(message);
            }

            return new WordChainEngineException(code, message);
        }

        private static TurnTimer ReadTimer(JObject root)
        {
            var token = Require(root, "timer");
            if (token.Type == JTokenType.Null)
            {
                return null;
            }

            var timer = AsObject(token, "timer");
            return new TurnTimer(
                ReadPlayer(timer, "player"),
                ReadInteger(timer, "remaining_ms", 0, uint.MaxValue),
                ReadInteger(timer, "limit_ms", 0, uint.MaxValue));
        }

        internal static WordChainEvent EventFromToken(JToken token)
        {
            var e = AsObject(token, "event");
            var type = ReadString(e, "type");
            switch (type)
            {
                case "match_started":
                    return new MatchStartedEvent(
                        ReadPlayer(e, "first_player"),
                        ReadString(e, "start_word"),
                        ReadStrings(e, "next_chars"),
                        (int)ReadInteger(e, "hits_to_win", 0, byte.MaxValue));
                case "word_accepted":
                    return new WordAcceptedEvent(
                        ReadPlayer(e, "player"),
                        ReadString(e, "word"),
                        ReadStrings(e, "next_chars"),
                        ReadPlayer(e, "next_player"));
                case "word_rejected":
                    return new WordRejectedEvent(
                        ReadPlayer(e, "player"),
                        RejectReasonFromWire(ReadString(e, "reason")),
                        ReadStringOrNull(e, "word"));
                case "timer_warning":
                    return new TimerWarningEvent(
                        ReadPlayer(e, "player"),
                        ReadInteger(e, "remaining_ms", 0, uint.MaxValue));
                case "attack_hit":
                    return new AttackHitEvent(
                        ReadPlayer(e, "attacker"),
                        ReadPlayer(e, "defender"),
                        ReadHits(e),
                        HitCauseFromWire(ReadString(e, "cause")));
                case "round_reset":
                    return new RoundResetEvent(
                        ReadInteger(e, "round", 0, uint.MaxValue),
                        ReadPlayer(e, "first_player"),
                        ReadString(e, "start_word"),
                        ReadStrings(e, "next_chars"));
                case "match_ended":
                    return new MatchEndedEvent(
                        ReadPlayerOrNull(e, "winner"),
                        MatchEndReasonFromWire(ReadString(e, "reason")),
                        ReadHits(e));
                case "command_ignored":
                    return new CommandIgnoredEvent(
                        ReadPlayer(e, "player"),
                        IgnoreReasonFromWire(ReadString(e, "reason")));
                default:
                    throw new WordChainProtocolException("unknown event type: " + type);
            }
        }

        // ───────────── 읽기 도우미: "있어야 한다" / "null 허용"을 필드마다 검사한다 (§2.1) ─────────────

        private static JToken Load(string json)
        {
            if (json == null)
            {
                throw new ArgumentNullException(nameof(json));
            }

            try
            {
                using (var reader = new JsonTextReader(new StringReader(json)))
                {
                    // 문자열을 날짜로 추측하지 않는다(§2.1).
                    reader.DateParseHandling = DateParseHandling.None;
                    reader.FloatParseHandling = FloatParseHandling.Double;
                    reader.MaxDepth = MaxDepth;
                    var token = JToken.ReadFrom(reader);
                    while (reader.Read())
                    {
                        if (reader.TokenType != JsonToken.Comment)
                        {
                            throw new WordChainProtocolException("unexpected content after the JSON value");
                        }
                    }

                    return token;
                }
            }
            catch (JsonException e)
            {
                // 원문 문구에는 값이 섞일 수 있으므로 싣지 않는다(§6.4). 형 이름만 남긴다.
                throw new WordChainProtocolException("not valid JSON (" + e.GetType().Name + ")");
            }
        }

        private static JObject AsObject(JToken token, string what)
        {
            return token as JObject ?? throw new WordChainProtocolException(what + " must be an object");
        }

        private static JArray AsArray(JToken token, string what)
        {
            return token as JArray ?? throw new WordChainProtocolException(what + " must be an array");
        }

        private static JToken Require(JObject obj, string name)
        {
            return obj.TryGetValue(name, StringComparison.Ordinal, out var token)
                ? token
                : throw new WordChainProtocolException("missing field: " + name);
        }

        private static bool ReadBool(JObject obj, string name)
        {
            var token = Require(obj, name);
            if (token.Type != JTokenType.Boolean)
            {
                throw new WordChainProtocolException(name + " must be a boolean");
            }

            return (bool)token;
        }

        private static string ReadString(JObject obj, string name)
        {
            var token = Require(obj, name);
            if (token.Type != JTokenType.String)
            {
                throw new WordChainProtocolException(name + " must be a string");
            }

            return (string)token;
        }

        private static string ReadStringOrNull(JObject obj, string name)
        {
            var token = Require(obj, name);
            if (token.Type == JTokenType.Null)
            {
                return null;
            }

            if (token.Type != JTokenType.String)
            {
                throw new WordChainProtocolException(name + " must be a string or null");
            }

            return (string)token;
        }

        private static long IntegerOf(JToken token, string name, long min, long max)
        {
            // 정수 토큰만 받는다(부동소수·문자열 금지). long에 담기지 않는 값은 BigInteger로 오므로 여기서 걸린다.
            if (token.Type != JTokenType.Integer || !(((JValue)token).Value is long value))
            {
                throw new WordChainProtocolException(name + " must be an integer");
            }

            if (value < min || value > max)
            {
                throw new WordChainProtocolException(name + " is out of range");
            }

            return value;
        }

        private static long ReadInteger(JObject obj, string name, long min, long max)
        {
            return IntegerOf(Require(obj, name), name, min, max);
        }

        private static int ReadPlayer(JObject obj, string name)
        {
            return (int)ReadInteger(obj, name, 0, 1);
        }

        private static int? ReadPlayerOrNull(JObject obj, string name)
        {
            var token = Require(obj, name);
            if (token.Type == JTokenType.Null)
            {
                return null;
            }

            return (int)IntegerOf(token, name, 0, 1);
        }

        private static IReadOnlyList<string> ReadStrings(JObject obj, string name)
        {
            var array = AsArray(Require(obj, name), name);
            var items = new string[array.Count];
            for (var i = 0; i < items.Length; i++)
            {
                if (array[i].Type != JTokenType.String)
                {
                    throw new WordChainProtocolException(name + " must contain only strings");
                }

                items[i] = (string)array[i];
            }

            return items;
        }

        private static int[] ReadHits(JObject obj)
        {
            // 정수 배열로 읽는다. 바이트 배열 형으로 두면 base64 문자열로 다뤄진다(§2.1).
            var array = AsArray(Require(obj, "hits"), "hits");
            if (array.Count != 2)
            {
                throw new WordChainProtocolException("hits must have exactly 2 items");
            }

            return new[]
            {
                (int)IntegerOf(array[0], "hits", 0, byte.MaxValue),
                (int)IntegerOf(array[1], "hits", 0, byte.MaxValue),
            };
        }

        // ───────────── enum ↔ snake_case 문자열. 정수 값은 받지 않는다 (§2.1) ─────────────

        /// <summary>종목의 JSON 값.</summary>
        public static string ToWire(BattleMode mode)
        {
            switch (mode)
            {
                case BattleMode.Tank: return "tank";
                case BattleMode.ArmWrestling: return "arm_wrestling";
                case BattleMode.TugOfWar: return "tug_of_war";
                case BattleMode.RobotBoxing: return "robot_boxing";
                default: throw new ArgumentOutOfRangeException(nameof(mode));
            }
        }

        /// <summary>거절 사유의 JSON 값.</summary>
        public static string ToWire(RejectReason reason)
        {
            switch (reason)
            {
                case RejectReason.InvalidInput: return "invalid_input";
                case RejectReason.TooShort: return "too_short";
                case RejectReason.WrongStartChar: return "wrong_start_char";
                case RejectReason.AlreadyUsed: return "already_used";
                case RejectReason.BannedWord: return "banned_word";
                case RejectReason.NotInDictionary: return "not_in_dictionary";
                case RejectReason.NotNoun: return "not_noun";
                case RejectReason.ExcludedWordKind: return "excluded_word_kind";
                case RejectReason.BannedCategory: return "banned_category";
                case RejectReason.DeadEndWord: return "dead_end_word";
                case RejectReason.DeadEndOnFirstMove: return "dead_end_on_first_move";
                default: throw new ArgumentOutOfRangeException(nameof(reason));
            }
        }

        private static RejectReason RejectReasonFromWire(string value)
        {
            switch (value)
            {
                case "invalid_input": return RejectReason.InvalidInput;
                case "too_short": return RejectReason.TooShort;
                case "wrong_start_char": return RejectReason.WrongStartChar;
                case "already_used": return RejectReason.AlreadyUsed;
                case "banned_word": return RejectReason.BannedWord;
                case "not_in_dictionary": return RejectReason.NotInDictionary;
                case "not_noun": return RejectReason.NotNoun;
                case "excluded_word_kind": return RejectReason.ExcludedWordKind;
                case "banned_category": return RejectReason.BannedCategory;
                case "dead_end_word": return RejectReason.DeadEndWord;
                case "dead_end_on_first_move": return RejectReason.DeadEndOnFirstMove;
                default: throw new WordChainProtocolException("unknown reject reason: " + value);
            }
        }

        private static HitCause HitCauseFromWire(string value)
        {
            switch (value)
            {
                case "timeout": return HitCause.Timeout;
                case "gave_up": return HitCause.GaveUp;
                default: throw new WordChainProtocolException("unknown hit cause: " + value);
            }
        }

        private static MatchEndReason MatchEndReasonFromWire(string value)
        {
            switch (value)
            {
                case "hits_reached": return MatchEndReason.HitsReached;
                case "forfeit": return MatchEndReason.Forfeit;
                case "no_start_word": return MatchEndReason.NoStartWord;
                default: throw new WordChainProtocolException("unknown match end reason: " + value);
            }
        }

        private static IgnoreReason IgnoreReasonFromWire(string value)
        {
            switch (value)
            {
                case "not_your_turn": return IgnoreReason.NotYourTurn;
                case "no_match_in_progress": return IgnoreReason.NoMatchInProgress;
                default: throw new WordChainProtocolException("unknown ignore reason: " + value);
            }
        }
    }

    /// <summary>명령을 계약의 JSON으로 쓰는 변환기(쓰기 전용).</summary>
    [Preserve]
    public sealed class WordChainCommandConverter : JsonConverter
    {
        public override bool CanRead => false;

        public override bool CanConvert(Type objectType)
        {
            return typeof(WordChainCommand).IsAssignableFrom(objectType);
        }

        public override void WriteJson(JsonWriter writer, object value, JsonSerializer serializer)
        {
            WordChainJson.WriteCommand(writer, (WordChainCommand)value);
        }

        public override object ReadJson(JsonReader reader, Type objectType, object existingValue, JsonSerializer serializer)
        {
            throw new NotSupportedException("commands are only written by the bridge");
        }
    }

    /// <summary>이벤트를 <c>type</c> 값으로 구체 형에 읽는 변환기(읽기 전용). 모르는 <c>type</c>은 예외다.</summary>
    [Preserve]
    public sealed class WordChainEventConverter : JsonConverter
    {
        public override bool CanWrite => false;

        public override bool CanConvert(Type objectType)
        {
            return typeof(WordChainEvent).IsAssignableFrom(objectType);
        }

        public override object ReadJson(JsonReader reader, Type objectType, object existingValue, JsonSerializer serializer)
        {
            // 문자열을 날짜로 추측하지 않는다. 호출자가 다른 설정의 reader를 넘겨도 같다.
            reader.DateParseHandling = DateParseHandling.None;
            var parsed = WordChainJson.EventFromToken(JToken.Load(reader));
            if (!objectType.IsInstanceOfType(parsed))
            {
                throw new WordChainProtocolException(
                    "expected " + objectType.Name + " but the event type is " + parsed.Type);
            }

            return parsed;
        }

        public override void WriteJson(JsonWriter writer, object value, JsonSerializer serializer)
        {
            throw new NotSupportedException("events are only read by the bridge");
        }
    }
}
