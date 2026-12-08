// 게임 흐름 테스트의 공용 도구: 계약 JSON(ffi-contract §3, §5) 만들기, 연출 기록용 가짜 스테이지, 세션 준비.
// 기대값은 docs/game-rules.md, docs/architecture.md, docs/ffi-contract.md와 ADR에서 가져온다(구현 동작을 기대값으로 삼지 않는다).
// 응답은 FakeWordChainEngine.EnqueueJson으로 넣어 실제 브리지와 같은 JSON 읽기를 거치게 한다.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using WordChainBattle.Battle;
using WordChainBattle.Bridge;

namespace WordChainBattle.Game.Tests
{
    /// <summary>계약 JSON 조각(ffi-contract §3 응답, §5 이벤트).</summary>
    internal static class Wire
    {
        /// <summary>ffi-contract §5.3 표의 reason 값(판정 순서대로). C# 구현의 변환표가 아니라 계약에서 옮겼다.</summary>
        public static readonly IReadOnlyDictionary<RejectReason, string> ReasonNames = new Dictionary<RejectReason, string>
        {
            { RejectReason.InvalidInput, "invalid_input" },
            { RejectReason.TooShort, "too_short" },
            { RejectReason.WrongStartChar, "wrong_start_char" },
            { RejectReason.AlreadyUsed, "already_used" },
            { RejectReason.BannedWord, "banned_word" },
            { RejectReason.NotInDictionary, "not_in_dictionary" },
            { RejectReason.NotNoun, "not_noun" },
            { RejectReason.ExcludedWordKind, "excluded_word_kind" },
            { RejectReason.BannedCategory, "banned_category" },
            { RejectReason.DeadEndWord, "dead_end_word" },
            { RejectReason.DeadEndOnFirstMove, "dead_end_on_first_move" },
        };

        public static string Str(string s)
        {
            if (s == null)
            {
                return "null";
            }

            var sb = new StringBuilder("\"");
            foreach (var c in s)
            {
                switch (c)
                {
                    case '"':
                        sb.Append("\\\"");
                        break;
                    case '\\':
                        sb.Append("\\\\");
                        break;
                    default:
                        if (c < 0x20)
                        {
                            sb.Append("\\u").Append(((int)c).ToString("x4"));
                        }
                        else
                        {
                            sb.Append(c);
                        }

                        break;
                }
            }

            return sb.Append('"').ToString();
        }

        public static string Chars(params string[] chars)
        {
            return "[" + string.Join(",", chars.Select(Str)) + "]";
        }

        public static string Timer(int player, long remainingMs, long limitMs = 20000)
        {
            return "{\"player\":" + player + ",\"remaining_ms\":" + remainingMs + ",\"limit_ms\":" + limitMs + "}";
        }

        /// <summary>성공 응답(§3). timer가 null이면 "timer":null.</summary>
        public static string Response(string timer, params string[] events)
        {
            return "{\"ok\":true,\"events\":[" + string.Join(",", events) + "],\"timer\":" + (timer ?? "null") + "}";
        }

        public static string MatchStarted(int firstPlayer, string startWord, string[] nextChars, int hitsToWin = 3)
        {
            return "{\"type\":\"match_started\",\"first_player\":" + firstPlayer + ",\"start_word\":" + Str(startWord)
                + ",\"next_chars\":" + Chars(nextChars) + ",\"hits_to_win\":" + hitsToWin + "}";
        }

        public static string Accepted(int player, string word, string[] nextChars, int nextPlayer)
        {
            return "{\"type\":\"word_accepted\",\"player\":" + player + ",\"word\":" + Str(word) + ",\"next_chars\":" + Chars(nextChars)
                + ",\"next_player\":" + nextPlayer + "}";
        }

        public static string Rejected(int player, RejectReason reason, string word)
        {
            return "{\"type\":\"word_rejected\",\"player\":" + player + ",\"reason\":\"" + ReasonNames[reason] + "\",\"word\":" + Str(word) + "}";
        }

        public static string Warning(int player, long remainingMs)
        {
            return "{\"type\":\"timer_warning\",\"player\":" + player + ",\"remaining_ms\":" + remainingMs + "}";
        }

        public static string Hit(int attacker, int defender, int hits0, int hits1, string cause)
        {
            return "{\"type\":\"attack_hit\",\"attacker\":" + attacker + ",\"defender\":" + defender + ",\"hits\":[" + hits0 + "," + hits1
                + "],\"cause\":\"" + cause + "\"}";
        }

        public static string Reset(long round, int firstPlayer, string startWord, string[] nextChars)
        {
            return "{\"type\":\"round_reset\",\"round\":" + round + ",\"first_player\":" + firstPlayer + ",\"start_word\":" + Str(startWord)
                + ",\"next_chars\":" + Chars(nextChars) + "}";
        }

        public static string Ended(int? winner, string reason, int hits0, int hits1)
        {
            return "{\"type\":\"match_ended\",\"winner\":" + (winner.HasValue ? winner.Value.ToString() : "null") + ",\"reason\":\"" + reason
                + "\",\"hits\":[" + hits0 + "," + hits1 + "]}";
        }

        public static string Ignored(int player, string reason)
        {
            return "{\"type\":\"command_ignored\",\"player\":" + player + ",\"reason\":\"" + reason + "\"}";
        }
    }

    /// <summary>스테이지가 받은 호출을 순서대로 적는다.</summary>
    internal sealed class SpyStage : IBattleStage
    {
        public readonly List<string> Calls = new List<string>();

        public void OnMatchStarted(PlayerSlot first, int hitsToWin)
        {
            Calls.Add("started:" + first + ":" + hitsToWin);
        }

        public void OnAttackHit(PlayerSlot attacker, IReadOnlyList<int> hits)
        {
            Calls.Add("hit:" + attacker + ":" + string.Join(",", hits));
        }

        public void OnRoundReset()
        {
            Calls.Add("reset");
        }

        public void OnMatchEnded(PlayerSlot winner)
        {
            Calls.Add("ended:" + winner);
        }
    }

    /// <summary>가짜 엔진 + 세션 한 벌. 연출 시간은 1초·2초·3초로 고정한다.</summary>
    internal sealed class Harness
    {
        public const float IntroSeconds = 1f;
        public const float HitSeconds = 2f;
        public const float EndingSeconds = 3f;

        public Harness(MatchSetup setup = null)
        {
            Engine = new FakeWordChainEngine();
            Stage = new SpyStage();
            Setup = setup ?? new MatchSetup();
            Session = new BattleSession(Engine, Stage, Setup,
                new BattleTiming { IntroSeconds = IntroSeconds, HitSeconds = HitSeconds, EndingSeconds = EndingSeconds });
        }

        public FakeWordChainEngine Engine { get; }

        public SpyStage Stage { get; }

        public MatchSetup Setup { get; }

        public BattleSession Session { get; }

        public BattleViewState View => Session.View;

        /// <summary>대결을 시작하고 시작 연출을 넘겨 Playing으로 만든다(ffi-contract §5.9의 "대결 시작" 응답이 기본).</summary>
        public static Harness Playing(int firstPlayer = 0, string startWord = "기차", string[] nextChars = null, int hitsToWin = 3,
            long limitMs = 20000, MatchSetup setup = null)
        {
            var h = Started(firstPlayer, startWord, nextChars, hitsToWin, limitMs, setup);
            h.Session.Update(IntroSeconds);
            if (h.View.Phase != BattlePhase.Playing)
            {
                throw new InvalidOperationException("test setup: intro did not end (phase " + h.View.Phase + ")");
            }

            return h;
        }

        /// <summary>대결을 시작만 한다(시작 연출 중).</summary>
        public static Harness Started(int firstPlayer = 0, string startWord = "기차", string[] nextChars = null, int hitsToWin = 3,
            long limitMs = 20000, MatchSetup setup = null)
        {
            var h = new Harness(setup);
            h.Engine.EnqueueJson(Wire.Response(Wire.Timer(firstPlayer, limitMs, limitMs),
                Wire.MatchStarted(firstPlayer, startWord, nextChars ?? new[] { "차" }, hitsToWin)));
            h.Session.Start(42);
            return h;
        }

        public void Enqueue(string responseJson)
        {
            Engine.EnqueueJson(responseJson);
        }

        public int CommandCount => Engine.Received.Count;

        public IReadOnlyList<WordChainCommand> CommandsSince(int index)
        {
            return Engine.Received.Skip(index).ToList();
        }

        public List<TickCommand> Ticks => Engine.Received.OfType<TickCommand>().ToList();

        public List<TickCommand> TicksSince(int index)
        {
            return Engine.Received.Skip(index).OfType<TickCommand>().ToList();
        }

        /// <summary>아이에게 보일 수 있는 화면 상태의 글자 전부(ADR-0014·0020: 숨길 단어가 어디에도 없어야 한다).</summary>
        public IEnumerable<string> VisibleStrings()
        {
            var v = View;
            yield return v.InputText;
            yield return v.CurrentWord;
            foreach (var s in v.NextChars)
            {
                yield return s;
            }

            foreach (var s in v.RoundWords)
            {
                yield return s;
            }

            foreach (var s in v.PlayerNames)
            {
                yield return s;
            }

            yield return v.Notice.Title;
            yield return v.Notice.Message;
            yield return v.Notice.Word;
        }
    }

    /// <summary>저장소의 docs/ 폴더를 찾는다(Unity의 작업 폴더 = 프로젝트 폴더, 또는 이 소스 파일 위치에서 위로).</summary>
    internal static class Docs
    {
        public static string Find(string relative, [CallerFilePath] string sourceFile = "")
        {
            var starts = new List<string>();
            try
            {
                starts.Add(Directory.GetCurrentDirectory());
            }
            catch (Exception)
            {
                // 무시
            }

            if (!string.IsNullOrEmpty(sourceFile))
            {
                try
                {
                    starts.Add(Path.GetDirectoryName(Path.GetFullPath(sourceFile)));
                }
                catch (Exception)
                {
                    // 무시
                }
            }

            foreach (var start in starts)
            {
                var dir = start;
                for (var i = 0; i < 10 && !string.IsNullOrEmpty(dir); i++)
                {
                    var candidate = Path.Combine(dir, relative);
                    if (File.Exists(candidate))
                    {
                        return candidate;
                    }

                    dir = Path.GetDirectoryName(dir);
                }
            }

            return null;
        }
    }
}
