// GameText: 화면 문구.
// 근거: game-rules §9 표(문구 그대로 — 그림 문자만 뺀다), architecture.md §9.4(원칙 1·2·4·7·10), §9.5, ADR-0021, ADR-0025, CLAUDE.md §6.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;
using WordChainBattle.Bridge;

namespace WordChainBattle.Game.Tests
{
    [TestFixture]
    public sealed class GameTextTests
    {
        private static readonly RejectReason[] HiddenReasons = { RejectReason.BannedWord, RejectReason.ExcludedWordKind, RejectReason.BannedCategory };

        private static IEnumerable<TestCaseData> AllReasons()
        {
            foreach (RejectReason r in Enum.GetValues(typeof(RejectReason)))
            {
                yield return new TestCaseData(r).SetName("Text_" + r);
            }
        }

        // ───────────── 모든 사유에 문구 ─────────────

        [TestCaseSource(nameof(AllReasons))]
        public void EveryReason_HasANonEmptyMessageAndAnIcon(RejectReason reason)
        {
            var entry = GameText.Reject(reason);

            Assert.That(entry.Reason, Is.EqualTo(reason));
            Assert.That(entry.Message, Is.Not.Null.And.Not.Empty);
            Assert.That(entry.Icon, Is.Not.EqualTo(NoticeIcon.None), "architecture.md §9.4의 7: 색만으로 구분하지 않는다(그림 기호 + 글)");
        }

        [Test]
        public void RejectTable_HasExactlyElevenRows()
        {
            Assert.That(GameText.AllRejectEntries.Select(e => e.Reason), Is.EquivalentTo(Enum.GetValues(typeof(RejectReason)).Cast<RejectReason>()));
            Assert.That(GameText.AllRejectEntries.Count(), Is.EqualTo(11));
        }

        // ───────────── §9 문구 그대로 ─────────────

        [TestCaseSource(nameof(AllReasons))]
        public void Message_MatchesSection9Verbatim(RejectReason reason)
        {
            var expected = BattleSessionRejectTests.Section9.Single(r => r.Reason == reason).Message;

            Assert.That(GameText.Reject(reason).Message, Is.EqualTo(expected));
        }

        [Test]
        public void Message_MatchesTheTableInDocsGameRules()
        {
            // 문서가 바뀌면 이 테스트가 알려 준다(위 테스트의 표는 문서를 옮긴 것).
            var path = Docs.Find(Path.Combine("docs", "game-rules.md"));
            if (path == null)
            {
                Assert.Ignore("docs/game-rules.md를 찾지 못했다(저장소 밖에서 실행)");
            }

            var table = ParseSection9(File.ReadAllLines(path, Encoding.UTF8));
            Assert.That(table.Keys, Is.EquivalentTo(Enum.GetValues(typeof(RejectReason)).Cast<RejectReason>()),
                "game-rules §9 표의 사유 목록이 RejectReason과 다르다");
            foreach (var pair in table)
            {
                Assert.That(StripEmoji(GameText.Reject(pair.Key).Message), Is.EqualTo(pair.Value), pair.Key.ToString());
            }
        }

        [Test]
        public void Messages_ContainNoEmoji()
        {
            // 그림 문자는 일부러 뺐다(글꼴에 없다). 남아 있으면 네모로 보인다.
            foreach (var entry in GameText.AllRejectEntries)
            {
                Assert.That(StripEmoji(entry.Message), Is.EqualTo(entry.Message), entry.Reason.ToString());
            }
        }

        // ───────────── 숨김 사유 3종 (ADR-0021) ─────────────

        [Test]
        public void HiddenReasons_ShareOneMessage()
        {
            var messages = HiddenReasons.Select(r => GameText.Reject(r).Message).Distinct().ToList();

            Assert.That(messages, Is.EqualTo(new[] { "이번 대결에서는 쓸 수 없는 단어예요. 다른 단어를 찾아봐요" }));
            Assert.That(GameText.HiddenWordMessage, Is.EqualTo(messages[0]));
        }

        [Test]
        public void HiddenReasons_ShareIconAndHandling()
        {
            var rows = HiddenReasons.Select(GameText.Reject)
                .Select(e => (e.Icon, e.MayRedisplayWord, e.ClearInput, e.ShowNextChars))
                .Distinct()
                .ToList();

            Assert.That(rows.Count, Is.EqualTo(1), "그림 기호로도 사유를 가려낼 수 없어야 한다(ADR-0021)");
            Assert.That(rows[0].MayRedisplayWord, Is.False);
            Assert.That(rows[0].ClearInput, Is.True);
        }

        [Test]
        public void OtherReasons_EachHaveTheirOwnMessage()
        {
            // architecture.md §9.4의 1: 사유마다 다른 문구(숨김 3종 제외).
            var others = Enum.GetValues(typeof(RejectReason)).Cast<RejectReason>().Except(HiddenReasons).ToList();
            var messages = others.Select(r => GameText.Reject(r).Message).ToList();

            Assert.That(messages.Distinct().Count(), Is.EqualTo(others.Count));
            Assert.That(messages, Has.None.EqualTo(GameText.HiddenWordMessage));
        }

        [Test]
        public void DeadEndOnFirstMove_FinalizedMessage()
        {
            // ADR-0025, game-rules §9(2026-12-04 확정): 첫 문장은 DeadEndWord와 같고 둘째 문장으로 구분한다. "한방단어"라는 말은 쓰지 않는다.
            var first = GameText.Reject(RejectReason.DeadEndOnFirstMove).Message;
            var deadEnd = GameText.Reject(RejectReason.DeadEndWord).Message;

            Assert.That(first, Is.EqualTo("이 단어 다음에는 이을 단어가 없어요. 처음에는 친구가 이을 수 있는 단어를 내 봐요"));
            Assert.That(first.Split('.')[0], Is.EqualTo(deadEnd.Split('.')[0]));
            Assert.That(first, Does.Not.Contain("한방"));
            Assert.That(deadEnd, Does.Not.Contain("한방"));
        }

        [Test]
        public void ReasonFlags_MatchSection9Columns()
        {
            foreach (var row in BattleSessionRejectTests.Section9)
            {
                var entry = GameText.Reject(row.Reason);
                Assert.That(entry.MayRedisplayWord, Is.EqualTo(row.Redisplay), row.Reason + " 다시 표시");
                Assert.That(entry.ClearInput, Is.EqualTo(row.ClearInput), row.Reason + " 입력창");
                Assert.That(entry.ShowNextChars, Is.EqualTo(row.Reason == RejectReason.WrongStartChar), row.Reason + " 허용 첫 글자 목록");
            }
        }

        // ───────────── 비난하지 않는 말 (architecture.md §9.4의 2, CLAUDE.md §6) ─────────────

        [Test]
        public void NoBlamingWordsInAnyScreenText()
        {
            var blaming = new[] { "틀렸", "틀린", "잘못", "안 돼", "안돼" };
            foreach (var (name, text) in AllScreenTexts())
            {
                foreach (var word in blaming)
                {
                    Assert.That(text, Does.Not.Contain(word), name);
                }
            }
        }

        [Test]
        public void NoRuleNumbersInScreenText()
        {
            // ADR-0013 / architecture.md §6.4: 20초는 엔진 timer 값으로만 보여 준다.
            foreach (var (name, text) in AllScreenTexts())
            {
                Assert.That(text, Does.Not.Contain("20초"), name);
            }
        }

        [Test]
        public void RejectMessages_DoNotEmbedWordsOrLetters()
        {
            // architecture.md §9.4의 4: 단어·글자를 문장 속에 끼워 넣지 않는다 — 자리 표시자가 없어야 한다.
            foreach (var entry in GameText.AllRejectEntries)
            {
                Assert.That(entry.Message, Does.Not.Contain("{"), entry.Reason.ToString());
                Assert.That(entry.Message, Does.Not.Contain("%"), entry.Reason.ToString());
            }
        }

        // ───────────── 그 밖의 문구 ─────────────

        [Test]
        public void TurnNoticeAndHitMessages_MatchArchitectureDoc()
        {
            Assert.That(GameText.NotYourTurn, Is.EqualTo("지금은 친구 차례예요"), "architecture.md §9.4의 10");
            Assert.That(GameText.HitByTimeout, Is.EqualTo("시간이 다 됐어요"), "architecture.md §9.5");
            Assert.That(GameText.HitByGiveUp, Is.EqualTo("다음에 다시 도전해요"), "architecture.md §9.5");
        }

        // ───────────── '모르겠어요' 확인 창 (game-rules §9.1) ─────────────

        [Test]
        public void GiveUpConfirmFull_MatchesSection9_1Verbatim()
        {
            Assert.That(GameText.GiveUpConfirmFull, Is.EqualTo("이번 차례를 넘길까요? 넘기면 친구가 공격에 성공해요"));
            Assert.That(GameText.GiveUpConfirmTitle + " " + GameText.GiveUpConfirmNote, Is.EqualTo(GameText.GiveUpConfirmFull),
                "화면의 두 줄(제목·설명)을 이으면 §9.1 문구와 같아야 한다");
        }

        [Test]
        public void OtherNotices_MatchTheTableInDocsGameRules9_1()
        {
            // 문서가 바뀌면 이 테스트가 알려 준다.
            var path = Docs.Find(Path.Combine("docs", "game-rules.md"));
            if (path == null)
            {
                Assert.Ignore("docs/game-rules.md를 찾지 못했다(저장소 밖에서 실행)");
            }

            var rows = ParseSection9_1(File.ReadAllLines(path, Encoding.UTF8));
            var giveUp = rows.Where(r => r.When.Contains("모르겠어요")).Select(r => r.Text).ToList();
            var forfeit = rows.Where(r => r.When.Contains("forfeit")).Select(r => r.Text).ToList();

            Assert.That(giveUp, Is.EqualTo(new[] { GameText.GiveUpConfirmFull }), "game-rules §9.1 '모르겠어요' 확인 창");
            Assert.That(forfeit, Is.EqualTo(new[] { GameText.ResultByForfeit }), "game-rules §9.1 그만하기 결과 화면");
        }

        // ───────────── 결과 화면 (ADR-0027, game-rules §9.1) ─────────────

        private static MatchOutcome Outcome(int? winner, MatchEndReason reason, int hits0, int hits1)
        {
            return new MatchOutcome(winner, reason, new[] { hits0, hits1 }, 3, new[] { "1번 선수", "2번 선수" });
        }

        [TestCase(0, "1번 선수 승리!")]
        [TestCase(1, "2번 선수 승리!")]
        public void Result_HitsReached_ShowsTheWinner(int winner, string title)
        {
            var outcome = Outcome(winner, MatchEndReason.HitsReached, winner == 0 ? 3 : 1, winner == 1 ? 3 : 1);

            Assert.That(outcome.ShownWinner, Is.EqualTo(winner), "ADR-0027: hits_reached에서는 지금처럼 승자를 보여 준다");
            Assert.That(GameText.ResultTitle(outcome), Is.EqualTo(title));
            Assert.That(GameText.ResultReason(outcome), Is.Empty);
        }

        [TestCase(0)]
        [TestCase(1)]
        public void Result_Forfeit_ShowsNoWinnerWhoeverTheEngineWinnerIs(int engineWinner)
        {
            var outcome = Outcome(engineWinner, MatchEndReason.Forfeit, 1, 2);

            Assert.That(outcome.ShownWinner, Is.Null, "ADR-0027 결정 2");
            Assert.That(outcome.Winner, Is.EqualTo(engineWinner), "엔진 값은 기록용으로 남는다(ADR-0027 결정 1)");
            Assert.That(GameText.ResultTitle(outcome), Is.EqualTo("대결 끝!"));
            Assert.That(GameText.ResultReason(outcome), Is.EqualTo("그만하기로 대결이 끝났어요"));
            Assert.That(GameText.ResultTitle(outcome) + GameText.ResultReason(outcome), Does.Not.Contain("승리"));
            Assert.That(GameText.ResultTitle(outcome) + GameText.ResultReason(outcome), Does.Not.Contain("선수"));
        }

        [Test]
        public void Result_NoStartWord_ShowsNoWinner()
        {
            var outcome = Outcome(null, MatchEndReason.NoStartWord, 1, 1);

            Assert.That(outcome.ShownWinner, Is.Null);
            Assert.That(GameText.ResultTitle(outcome), Is.EqualTo("대결 끝!"));
            Assert.That(GameText.ResultReason(outcome), Is.EqualTo("새로 시작할 단어가 없어서 여기까지 했어요"));
        }

        [Test]
        public void Result_ForfeitAndNoStartWord_HaveDifferentReasons()
        {
            // ADR-0027 예시 표 4행: no_start_word는 "승패 없이 끝났다는 화면(문구는 다르다)".
            Assert.That(GameText.ResultReason(Outcome(0, MatchEndReason.Forfeit, 0, 0)),
                Is.Not.EqualTo(GameText.ResultReason(Outcome(null, MatchEndReason.NoStartWord, 0, 0))));
        }

        [Test]
        public void ScreenTextScan_CoversTheNewMessages()
        {
            // 비난하는 말·규칙 숫자 검사가 새 문구까지 보고 있는지(이 목록이 빠지면 위 검사가 헛돈다).
            var texts = AllScreenTexts().Select(t => t.Text).ToList();
            foreach (var expected in new[]
                     {
                         GameText.ModeSelected, GameText.GiveUpConfirmFull, GameText.GiveUpConfirmTitle, GameText.GiveUpConfirmNote,
                         GameText.ResultByForfeit, GameText.ResultNoStartWord, GameText.ResultNoWinnerTitle, GameText.MatchOverBanner,
                         "1번 선수 승리!",
                     })
            {
                Assert.That(texts, Has.Member(expected));
            }
        }

        [Test]
        public void PlayerNames_DefaultsAreSeatNumbersAndChosenFromAList()
        {
            // CLAUDE.md §6: 자유 입력 없이 "1번·2번 선수" 또는 목록의 닉네임.
            Assert.That(GameText.PlayerNameOptions[0], Is.EqualTo("1번 선수"));
            Assert.That(GameText.PlayerNameOptions[1], Is.EqualTo("2번 선수"));
            Assert.That(GameText.PlayerNameOptions.Distinct().Count(), Is.EqualTo(GameText.PlayerNameOptions.Count));
            var setup = new MatchSetup();
            Assert.That(setup.PlayerNames(), Is.EqualTo(new[] { "1번 선수", "2번 선수" }));
        }

        [Test]
        public void TurnOf_PutsNoParticleAfterTheName()
        {
            // architecture.md §9.4의 4(조사가 어긋나지 않게): 이름 뒤에 바로 붙는 조사가 없어야 한다.
            Assert.That(GameText.TurnOf("고래"), Is.EqualTo("고래 차례예요"));
        }

        // ───────────── 도우미 ─────────────

        private static IEnumerable<(string Name, string Text)> AllScreenTexts()
        {
            foreach (var field in typeof(GameText).GetFields(BindingFlags.Public | BindingFlags.Static))
            {
                if (field.FieldType == typeof(string))
                {
                    yield return (field.Name, (string)field.GetValue(null));
                }
                else if (typeof(IEnumerable<string>).IsAssignableFrom(field.FieldType))
                {
                    var i = 0;
                    foreach (var s in (IEnumerable<string>)field.GetValue(null))
                    {
                        yield return (field.Name + "[" + i++ + "]", s);
                    }
                }
            }

            foreach (var entry in GameText.AllRejectEntries)
            {
                yield return ("Reject." + entry.Reason, entry.Message);
            }

            yield return ("ModeSelected", GameText.ModeSelected);
            yield return ("GiveUpConfirmFull", GameText.GiveUpConfirmFull);
            var names = new[] { "1번 선수", "2번 선수" };
            foreach (MatchEndReason reason in Enum.GetValues(typeof(MatchEndReason)))
            {
                foreach (var winner in new int?[] { 0, 1, null })
                {
                    var outcome = new MatchOutcome(winner, reason, new[] { 1, 2 }, 3, names);
                    yield return ("ResultTitle." + reason + "." + winner, GameText.ResultTitle(outcome));
                    yield return ("ResultReason." + reason + "." + winner, GameText.ResultReason(outcome));
                }
            }

            yield return ("TurnOf", GameText.TurnOf("가"));
            yield return ("RoundLabel", GameText.RoundLabel(2));
            yield return ("Seconds", GameText.Seconds(5));
        }

        /// <summary>game-rules §9의 첫 표: "| `Reason` | 문구 | 다시 표시 | 입력창 |".</summary>
        private static Dictionary<RejectReason, string> ParseSection9(string[] lines)
        {
            var result = new Dictionary<RejectReason, string>();
            var inSection = false;
            var row = new Regex(@"^\|\s*`(\w+)`\s*\|\s*(.*?)\s*\|");
            foreach (var line in lines)
            {
                if (line.StartsWith("## "))
                {
                    if (inSection)
                    {
                        break;
                    }

                    inSection = line.StartsWith("## 9.");
                    continue;
                }

                if (!inSection)
                {
                    continue;
                }

                var m = row.Match(line);
                if (!m.Success || !Enum.TryParse(m.Groups[1].Value, out RejectReason reason) || result.ContainsKey(reason))
                {
                    continue;
                }

                var cell = m.Groups[2].Value.Replace("**", string.Empty);
                // 문구 뒤의 괄호 주석(예: "(허용 첫 글자 목록을 큰 글씨로)")은 문구가 아니다.
                cell = Regex.Replace(cell, @"\s*\([^)]*\)\s*$", string.Empty);
                result[reason] = StripEmoji(cell);
            }

            return result;
        }

        /// <summary>game-rules §9.1 표: "| 때 | **문구** | 함께 지킬 것 | 근거 |". 굵은 글씨 안이 문구다.</summary>
        private static List<(string When, string Text)> ParseSection9_1(string[] lines)
        {
            var result = new List<(string, string)>();
            var inSection = false;
            var row = new Regex(@"^\|\s*(.*?)\s*\|\s*\*\*(.+?)\*\*\s*\|");
            foreach (var line in lines)
            {
                if (line.StartsWith("#"))
                {
                    if (inSection)
                    {
                        break;
                    }

                    inSection = line.StartsWith("### 9.1");
                    continue;
                }

                if (!inSection)
                {
                    continue;
                }

                var m = row.Match(line);
                if (m.Success)
                {
                    result.Add((m.Groups[1].Value, StripEmoji(m.Groups[2].Value)));
                }
            }

            return result;
        }

        /// <summary>그림 문자(이모지)와 그 이음 문자를 빼고 공백을 정리한다.</summary>
        private static string StripEmoji(string s)
        {
            var sb = new StringBuilder();
            foreach (var c in s)
            {
                if (char.IsSurrogate(c) || c == '️' || c == '‍')
                {
                    continue;
                }

                var cat = CharUnicodeInfo.GetUnicodeCategory(c);
                if (cat == UnicodeCategory.OtherSymbol)
                {
                    continue;
                }

                sb.Append(c);
            }

            return Regex.Replace(sb.ToString(), @"\s+", " ").Trim();
        }
    }
}
