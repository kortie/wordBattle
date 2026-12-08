// 네이티브 라이브러리(Plugins/Editor/linux-x86_64/libwordchain_ffi.so)와 사전 DB(StreamingAssets/dict/)가 있어야 하는 테스트.
// 둘 중 하나라도 없으면 Ignore 한다(.so·DB는 커밋하지 않는다 — ADR-0023. ./scripts/build-native.sh editor, /dict-db-rebuild).
// 실행: Test Runner에서 Category "Native"만, 또는 -testCategory "Native".
//
// 기대값은 docs/ffi-contract.md(§3, §4, §5, §6, §7)와 docs/game-rules.md(시간 규칙, ADR-0004·0008·0013)에서 가져온다.
// 시작 단어는 seed와 사전에 따라 달라지므로 특정 단어를 기대하지 않는다(사전 내용에 기대는 판정은 rust 쪽 테스트 몫).
using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace WordChainBattle.Bridge.Tests
{
    [TestFixture]
    [Category("Native")]
    public sealed class NativeBridgeTests
    {
        private const long TurnLimitMs = 20000; // ADR-0013. 응답의 limit_ms와 비교하는 기대값

        private string _dbPath;
        private string _tempRoot;

        [OneTimeSetUp]
        public void RequireNativeLibraryAndDictionary()
        {
            if (Application.platform != RuntimePlatform.LinuxEditor)
            {
                Assert.Ignore("에디터용 네이티브 라이브러리는 우선 Linux만 지원한다(ffi-contract.md §10).");
            }

            var lib = Path.Combine(Application.dataPath, "Plugins", "Editor", "linux-x86_64", "libwordchain_ffi.so");
            if (!File.Exists(lib))
            {
                Assert.Ignore("네이티브 라이브러리가 없다: " + lib + " — ./scripts/build-native.sh editor");
            }

            var dict = DictionaryInstaller.ResolveInEditor(Application.streamingAssetsPath);
            if (!dict.Succeeded)
            {
                Assert.Ignore("사전 DB가 없다(" + dict.Failure + ") — /dict-db-rebuild");
            }

            _dbPath = dict.DbPath;
        }

        [SetUp]
        public void SetUp()
        {
            _tempRoot = Path.Combine(Path.GetTempPath(), "wc-native-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempRoot);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_tempRoot))
            {
                Directory.Delete(_tempRoot, true);
            }
        }

        // ───────────── §7 ABI 버전 ─────────────

        [Test]
        public void AbiVersion_LibraryMatchesExpectedTwo()
        {
            // §11 "ABI 버전": wc_abi_version()이 2이고 C#의 기대값도 2. 다르면 EnsureCompatible이 WordChainLibraryException.
            Assert.That(WordChainBridge.ExpectedAbiVersion, Is.EqualTo(2u));
            Assert.DoesNotThrow(WordChainBridge.EnsureCompatible);
        }

        // ───────────── §6.1 wc_engine_new 오류 ─────────────

        [Test]
        public void Open_MissingFile_IsDictOpenFailed()
        {
            var ex = Assert.Throws<WordChainEngineException>(() => WordChainBridge.Open(Path.Combine(_tempRoot, "missing.sqlite")));
            Assert.That(ex.Code, Is.EqualTo(WordChainErrorCodes.DictOpenFailed));
        }

        [Test]
        public void Open_NotSqliteFile_IsDictOpenFailed()
        {
            var path = Path.Combine(_tempRoot, "not-sqlite.sqlite");
            File.WriteAllText(path, "this is not a database");

            var ex = Assert.Throws<WordChainEngineException>(() => WordChainBridge.Open(path));
            Assert.That(ex.Code, Is.EqualTo(WordChainErrorCodes.DictOpenFailed));
        }

        [Test]
        public void Open_PathWithUriCharacters_Works()
        {
            // §9.4: 경로의 %·?·#는 엔진이 퍼센트 인코딩한다. 호출자는 평범한 절대 경로를 넘긴다.
            var folder = Path.Combine(_tempRoot, "a%20b?c#d 사전");
            Directory.CreateDirectory(folder);
            var copy = Path.Combine(folder, "words.sqlite");
            File.Copy(_dbPath, copy);

            using (var engine = WordChainBridge.Open(copy))
            {
                var r = engine.Apply(new TickCommand(0));
                Assert.That(r.Timer, Is.Null);
            }
        }

        // ───────────── 대결 전 (§4.4, §5.8) ─────────────

        [Test]
        public void BeforeMatch_TickHasNoEventsAndNullTimer()
        {
            using (var engine = Open())
            {
                var r = engine.Apply(new TickCommand(100));

                Assert.That(r.Events.Count, Is.EqualTo(0));
                Assert.That(r.Timer, Is.Null);
            }
        }

        [Test]
        public void BeforeMatch_SubmitGiveUpForfeit_AreIgnoredNoMatchInProgress()
        {
            using (var engine = Open())
            {
                AssertIgnored(engine.Apply(new SubmitWordCommand(0, "기차")), 0, IgnoreReason.NoMatchInProgress);
                AssertIgnored(engine.Apply(new GiveUpTurnCommand(1)), 1, IgnoreReason.NoMatchInProgress);
                AssertIgnored(engine.Apply(new ForfeitCommand(0)), 0, IgnoreReason.NoMatchInProgress);
            }
        }

        // ───────────── §4.1 start_match, §5.1 ─────────────

        [Test]
        public void StartMatch_EmitsMatchStartedAndFullTimer()
        {
            using (var engine = Open())
            {
                var r = engine.Apply(new StartMatchCommand(new MatchConfig { Seed = 42 }));

                Assert.That(r.Events.Count, Is.EqualTo(1));
                var started = (MatchStartedEvent)r.Events[0];
                Assert.That(started.HitsToWin, Is.EqualTo(3));
                Assert.That(started.FirstPlayer, Is.InRange(0, 1));
                Assert.That(started.StartWord.Length, Is.GreaterThanOrEqualTo(2), "2글자 이상");
                Assert.That(started.NextChars.Count, Is.InRange(1, 3));
                // §5.1: 순서는 끝글자 → 정방향 → 역방향
                Assert.That(started.NextChars[0], Is.EqualTo(started.StartWord.Substring(started.StartWord.Length - 1)));
                Assert.That(r.Timer, Is.Not.Null);
                Assert.That(r.Timer.Player, Is.EqualTo(started.FirstPlayer));
                Assert.That(r.Timer.RemainingMs, Is.EqualTo(TurnLimitMs));
                Assert.That(r.Timer.LimitMs, Is.EqualTo(TurnLimitMs));
            }
        }

        [Test]
        public void StartMatch_HitsToWinIsEchoed()
        {
            using (var engine = Open())
            {
                var r = engine.Apply(new StartMatchCommand(new MatchConfig { HitsToWin = 1, Seed = 1 }));

                Assert.That(((MatchStartedEvent)r.Events[0]).HitsToWin, Is.EqualTo(1));
            }
        }

        [TestCase(18446744073709551615UL)]
        [TestCase(9007199254740993UL)]
        [TestCase(0UL)]
        public void StartMatch_SeedBoundaries_AreAccepted(ulong seed)
        {
            // §4.1 seed 경계(u64 최댓값, 2^53+1): invalid_command가 아니다
            using (var engine = Open())
            {
                var r = engine.Apply(new StartMatchCommand(new MatchConfig { Seed = seed }));

                Assert.That(r.Events[0], Is.InstanceOf<MatchStartedEvent>());
            }
        }

        [Test]
        public void SameSeed_SameMatchStarted()
        {
            // 결정론(CLAUDE.md §2.1의 2): 같은 사전·설정·seed → 같은 이벤트
            using (var a = Open())
            using (var b = Open())
            {
                var ea = (MatchStartedEvent)a.Apply(new StartMatchCommand(new MatchConfig { Seed = 9007199254740993UL })).Events[0];
                var eb = (MatchStartedEvent)b.Apply(new StartMatchCommand(new MatchConfig { Seed = 9007199254740993UL })).Events[0];

                Assert.That(eb.FirstPlayer, Is.EqualTo(ea.FirstPlayer));
                Assert.That(eb.StartWord, Is.EqualTo(ea.StartWord));
                Assert.That(eb.NextChars, Is.EqualTo(ea.NextChars));
            }
        }

        [TestCase((byte)0)]
        [TestCase((byte)10)]
        [TestCase((byte)255)]
        public void StartMatch_HitsToWinOutOfRange_IsInvalidConfig(byte hits)
        {
            // §4.1: 0과 10~255 → invalid_config
            using (var engine = Open())
            {
                var ex = Assert.Throws<WordChainEngineException>(
                    () => engine.Apply(new StartMatchCommand(new MatchConfig { HitsToWin = hits })));
                Assert.That(ex.Code, Is.EqualTo(WordChainErrorCodes.InvalidConfig));
                // §6: ok:false면 상태 불변 — 여전히 대결 전
                Assert.That(engine.Apply(new TickCommand(0)).Timer, Is.Null);
            }
        }

        [Test]
        public void StartMatch_UnknownCategory_IsInvalidConfig()
        {
            using (var engine = Open())
            {
                var config = new MatchConfig();
                config.BannedCategories.Add("not_a_category");

                var ex = Assert.Throws<WordChainEngineException>(() => engine.Apply(new StartMatchCommand(config)));
                Assert.That(ex.Code, Is.EqualTo(WordChainErrorCodes.InvalidConfig));
            }
        }

        [Test]
        public void StartMatch_AllKnownCategories_AreAccepted()
        {
            // §4.1: 2026-12-04 현재 유효한 id 8개(기본 프리셋 5종을 적어도 된다)
            using (var engine = Open())
            {
                var config = new MatchConfig();
                config.BannedCategories.AddRange(new[]
                {
                    "profanity", "sexual", "violence", "hate", "substance", "specialized", "religion", "military",
                });

                var r = engine.Apply(new StartMatchCommand(config));
                Assert.That(r.Events[0], Is.InstanceOf<MatchStartedEvent>());
            }
        }

        [Test]
        public void FailedStartMatch_KeepsRunningMatch()
        {
            // §4.1: 실패하면 진행 중이던 대결이 그대로 이어진다
            using (var engine = Open())
            {
                engine.Apply(new StartMatchCommand(new MatchConfig { Seed = 7 }));
                var before = engine.Apply(new TickCommand(3000)).Timer;

                Assert.Throws<WordChainEngineException>(
                    () => engine.Apply(new StartMatchCommand(new MatchConfig { HitsToWin = 0 })));

                var after = engine.Apply(new TickCommand(0)).Timer;
                Assert.That(after, Is.Not.Null);
                Assert.That(after.Player, Is.EqualTo(before.Player));
                Assert.That(after.RemainingMs, Is.EqualTo(before.RemainingMs));
            }
        }

        // ───────────── 거절과 타이머 (ADR-0004, §5.3) ─────────────

        [Test]
        public void Reject_KeepsTurnAndTimerContinues()
        {
            // 20초 중 8초 쓰고 거절 → 남은 12초(타이머 리셋 없음)
            using (var engine = Open())
            {
                var p = StartAndGetFirstPlayer(engine, 42);
                var t = engine.Apply(new TickCommand(8000));
                Assert.That(t.Timer.RemainingMs, Is.EqualTo(12000L));

                var r = engine.Apply(new SubmitWordCommand(p, "abc"));

                var rejected = (WordRejectedEvent)r.Events.Single();
                Assert.That(rejected.Player, Is.EqualTo(p));
                Assert.That(rejected.Reason, Is.EqualTo(RejectReason.InvalidInput));
                Assert.That(rejected.Word, Is.Null, "§5.3: invalid_input의 word는 항상 null");
                Assert.That(r.Timer.Player, Is.EqualTo(p), "턴이 넘어가지 않는다");
                Assert.That(r.Timer.RemainingMs, Is.EqualTo(12000L), "타이머는 리셋되지 않는다");
            }
        }

        [TestCase("abc", RejectReason.InvalidInput, TestName = "Reject_latin")]
        [TestCase("기차1", RejectReason.InvalidInput, TestName = "Reject_digit")]
        [TestCase("ㄱㅏ", RejectReason.InvalidInput, TestName = "Reject_jamo")]
        [TestCase("\u0000", RejectReason.InvalidInput, TestName = "Reject_nul")]
        [TestCase("가", RejectReason.TooShort, TestName = "Reject_one_syllable")]
        [TestCase("  가  ", RejectReason.TooShort, TestName = "Reject_one_syllable_with_spaces")]
        [TestCase("", RejectReason.TooShort, TestName = "Reject_empty")]
        public void Reject_InputShapeReasons_WordIsNull(string input, RejectReason expected)
        {
            // §5.3 순서 1·2번은 사전·대결 상태와 무관하다. word는 null.
            using (var engine = Open())
            {
                var p = StartAndGetFirstPlayer(engine, 42);

                var rejected = (WordRejectedEvent)engine.Apply(new SubmitWordCommand(p, input)).Events.Single();

                Assert.That(rejected.Reason, Is.EqualTo(expected));
                Assert.That(rejected.Word, Is.Null);
            }
        }

        [Test]
        public void RepeatedRejects_DoNotBuyTime_ThenTimeoutAtExactlyTwentySeconds()
        {
            // game-rules.md D7~D9: 거절을 반복해도 시간이 늘지 않고, 누적이 정확히 20초인 tick에서 시간 초과
            using (var engine = Open())
            {
                var p = StartAndGetFirstPlayer(engine, 42);
                var other = 1 - p;

                engine.Apply(new TickCommand(19000));
                for (var i = 0; i < 3; i++)
                {
                    var r = engine.Apply(new SubmitWordCommand(p, "abc"));
                    Assert.That(r.Events.Single(), Is.InstanceOf<WordRejectedEvent>());
                    Assert.That(r.Timer.RemainingMs, Is.EqualTo(1000L));
                }

                var almost = engine.Apply(new TickCommand(999));
                Assert.That(almost.Events, Is.Empty, "19,999ms: 아직 시간 초과가 아니다");
                Assert.That(almost.Timer.RemainingMs, Is.EqualTo(1L));

                var timeout = engine.Apply(new TickCommand(1));
                Assert.That(timeout.Events.Count, Is.EqualTo(2));
                var hit = (AttackHitEvent)timeout.Events[0];
                Assert.That(hit.Cause, Is.EqualTo(HitCause.Timeout));
                Assert.That(hit.Defender, Is.EqualTo(p));
                Assert.That(hit.Attacker, Is.EqualTo(other));
                Assert.That(hit.Hits[other], Is.EqualTo(1));
                Assert.That(hit.Hits[p], Is.EqualTo(0));
                var reset = (RoundResetEvent)timeout.Events[1];
                Assert.That(reset.Round, Is.EqualTo(2L));
                Assert.That(reset.FirstPlayer, Is.EqualTo(p), "새 라운드의 선공은 방금 타격을 입은 쪽(ADR-0008)");
                Assert.That(timeout.Timer.Player, Is.EqualTo(p));
                Assert.That(timeout.Timer.RemainingMs, Is.EqualTo(TurnLimitMs));
            }
        }

        // ───────────── timer_warning (§5.4) ─────────────

        [Test]
        public void TimerWarning_AtFiveSecondsRemaining_OncePerTurn()
        {
            using (var engine = Open())
            {
                var p = StartAndGetFirstPlayer(engine, 42);

                Assert.That(engine.Apply(new TickCommand(14999)).Events, Is.Empty, "남은 5,001ms: 아직 경고 아님");

                var w = engine.Apply(new TickCommand(1));
                var warning = (TimerWarningEvent)w.Events.Single();
                Assert.That(warning.Player, Is.EqualTo(p));
                Assert.That(warning.RemainingMs, Is.EqualTo(5000L), "5000ms 이하로 처음 내려간 tick");

                Assert.That(engine.Apply(new TickCommand(1000)).Events, Is.Empty, "턴마다 한 번");
            }
        }

        [Test]
        public void TimerWarning_NotEmittedWhenSameTickTimesOut()
        {
            // §5.4: 같은 tick에서 시간 초과가 되면 경고는 나오지 않는다
            using (var engine = Open())
            {
                StartAndGetFirstPlayer(engine, 42);

                var r = engine.Apply(new TickCommand(20000));

                Assert.That(r.Events.OfType<TimerWarningEvent>(), Is.Empty);
                Assert.That(r.Events[0], Is.InstanceOf<AttackHitEvent>());
            }
        }

        // ───────────── 차례·기권·종료 (§4.3, §4.5, §5.7, §5.8) ─────────────

        [Test]
        public void NotYourTurn_IsIgnoredAndStateUnchanged()
        {
            using (var engine = Open())
            {
                var p = StartAndGetFirstPlayer(engine, 42);
                engine.Apply(new TickCommand(4500));

                var r = engine.Apply(new SubmitWordCommand(1 - p, "기차"));
                AssertIgnored(r, 1 - p, IgnoreReason.NotYourTurn);
                Assert.That(r.Timer.Player, Is.EqualTo(p));
                Assert.That(r.Timer.RemainingMs, Is.EqualTo(15500L));

                AssertIgnored(engine.Apply(new GiveUpTurnCommand(1 - p)), 1 - p, IgnoreReason.NotYourTurn);
            }
        }

        [Test]
        public void GiveUpThreeTimes_EndsMatch_ThenCommandsAreIgnored()
        {
            // R2: 공격 3회 성공 → MatchEnded. 그 뒤 명령은 무시(§5.8), tick은 이벤트 없음·timer null(§4.4)
            using (var engine = Open())
            {
                var p = StartAndGetFirstPlayer(engine, 42);
                var other = 1 - p;

                for (var round = 1; round <= 2; round++)
                {
                    var r = engine.Apply(new GiveUpTurnCommand(p));
                    var hit = (AttackHitEvent)r.Events[0];
                    Assert.That(hit.Cause, Is.EqualTo(HitCause.GaveUp));
                    Assert.That(hit.Hits[other], Is.EqualTo(round));
                    Assert.That(((RoundResetEvent)r.Events[1]).FirstPlayer, Is.EqualTo(p));
                }

                var last = engine.Apply(new GiveUpTurnCommand(p));
                Assert.That(last.Events.Count, Is.EqualTo(2));
                Assert.That(((AttackHitEvent)last.Events[0]).Hits[other], Is.EqualTo(3));
                var end = (MatchEndedEvent)last.Events[1];
                Assert.That(end.Winner, Is.EqualTo(other));
                Assert.That(end.Reason, Is.EqualTo(MatchEndReason.HitsReached));
                Assert.That(end.Hits[other], Is.EqualTo(3));
                Assert.That(last.Timer, Is.Null);

                var tick = engine.Apply(new TickCommand(20000));
                Assert.That(tick.Events, Is.Empty);
                Assert.That(tick.Timer, Is.Null);
                AssertIgnored(engine.Apply(new SubmitWordCommand(p, "기차")), p, IgnoreReason.NoMatchInProgress);
                AssertIgnored(engine.Apply(new GiveUpTurnCommand(p)), p, IgnoreReason.NoMatchInProgress);
                AssertIgnored(engine.Apply(new ForfeitCommand(other)), other, IgnoreReason.NoMatchInProgress);
            }
        }

        [Test]
        public void Forfeit_EndsMatchWithOpponentWinning_NoAttackHit()
        {
            using (var engine = Open())
            {
                var p = StartAndGetFirstPlayer(engine, 42);
                engine.Apply(new GiveUpTurnCommand(p)); // hits[1-p] = 1

                // 턴이 아닌 쪽도 기권할 수 있다(§4.5)
                var r = engine.Apply(new ForfeitCommand(1 - p));

                var end = (MatchEndedEvent)r.Events.Single();
                Assert.That(end.Reason, Is.EqualTo(MatchEndReason.Forfeit));
                Assert.That(end.Winner, Is.EqualTo(p));
                Assert.That(end.Hits[1 - p], Is.EqualTo(1), "기권으로 늘어나지 않는다");
                Assert.That(end.Hits[p], Is.EqualTo(0));
                Assert.That(r.Timer, Is.Null);
            }
        }

        [Test]
        public void StartMatch_DuringMatch_ReplacesIt()
        {
            // §4.1: 진행 중이던 대결은 버려진다(그 대결의 match_ended는 나오지 않는다)
            using (var engine = Open())
            {
                var p = StartAndGetFirstPlayer(engine, 42);
                engine.Apply(new GiveUpTurnCommand(p));

                var r = engine.Apply(new StartMatchCommand(new MatchConfig { Seed = 43 }));

                Assert.That(r.Events.Count, Is.EqualTo(1));
                Assert.That(r.Events[0], Is.InstanceOf<MatchStartedEvent>());
                Assert.That(r.Timer.RemainingMs, Is.EqualTo(TurnLimitMs));
            }
        }

        // ───────────── 핸들 수명 (§1.3, §8.1) ─────────────

        [Test]
        public void AfterDispose_ApplyThrowsObjectDisposed_AndDisposeIsIdempotent()
        {
            var engine = Open();
            engine.Dispose();

            Assert.Throws<ObjectDisposedException>(() => engine.Apply(new TickCommand(0)));
            Assert.DoesNotThrow(() => engine.Dispose());
        }

        [Test]
        public void Open_NullPath_ThrowsArgumentNull()
        {
            Assert.Throws<ArgumentNullException>(() => WordChainBridge.Open(null));
        }

        // ───────────── 도우미 ─────────────

        private WordChainBridge Open()
        {
            return WordChainBridge.Open(_dbPath);
        }

        private static int StartAndGetFirstPlayer(IWordChainEngine engine, ulong seed)
        {
            var r = engine.Apply(new StartMatchCommand(new MatchConfig { Seed = seed }));
            return ((MatchStartedEvent)r.Events[0]).FirstPlayer;
        }

        private static void AssertIgnored(EngineResponse r, int player, IgnoreReason reason)
        {
            var ignored = (CommandIgnoredEvent)r.Events.Single();
            Assert.That(ignored.Player, Is.EqualTo(player));
            Assert.That(ignored.Reason, Is.EqualTo(reason));
        }
    }
}
