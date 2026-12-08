// EngineStartup: 앱 시작 때 엔진 준비 순서.
// 근거: ffi-contract §1.2(wc_abi_version을 가장 먼저), §7(라이브러리 없음·함수 없음·버전 다름은 같은 실패),
//       §9.2~§9.3(사전 준비, 파일을 건드리기 전에 엔진을 닫는다), §6.1(dict_open_failed / dict_schema_mismatch → 다시 복사해 한 번 더).
using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using WordChainBattle.Bridge;

namespace WordChainBattle.Game.Tests
{
    [TestFixture]
    public sealed class EngineStartupTests
    {
        private const string DbPath = "/device/files/dict/words.sqlite";

        /// <summary>호출을 순서대로 적는 가짜 플랫폼.</summary>
        private sealed class FakePlatform : IStartupPlatform
        {
            public readonly List<string> Log = new List<string>();
            public readonly Queue<Func<DictionaryPrepareResult>> Prepares = new Queue<Func<DictionaryPrepareResult>>();
            public readonly Queue<Func<IWordChainEngine>> Opens = new Queue<Func<IWordChainEngine>>();
            public Exception AbiError;
            public bool CloseBeforeCopy = true;
            public EngineHost Host;

            public void EnsureLibraryCompatible()
            {
                Log.Add("abi");
                if (AbiError != null)
                {
                    throw AbiError;
                }
            }

            public IEnumerator PrepareDictionary(Action closeEngineBeforeCopy, Action<float> progress, DictionaryPrepareBox box)
            {
                Log.Add("prepare");
                if (closeEngineBeforeCopy == null)
                {
                    throw new ArgumentNullException(nameof(closeEngineBeforeCopy));
                }

                if (CloseBeforeCopy)
                {
                    closeEngineBeforeCopy();
                    Log.Add("closed-before-copy:" + (Host != null && Host.IsReady ? "engine-still-open" : "ok"));
                }

                progress?.Invoke(0.5f);
                yield return null;
                box.Result = Prepares.Count > 0 ? Prepares.Dequeue().Invoke() : DictionaryPrepareResult.Ok(DbPath);
            }

            public void ForgetDeviceDictionary()
            {
                Log.Add("forget:" + (Host != null && Host.IsReady ? "engine-open" : "engine-closed"));
            }

            public IWordChainEngine OpenEngine(string dbPath)
            {
                Log.Add("open:" + dbPath);
                return Opens.Count > 0 ? Opens.Dequeue().Invoke() : new FakeWordChainEngine();
            }
        }

        private static (StartupResult Result, int Frames) RunToEnd(EngineStartup startup)
        {
            var frames = 0;
            var it = startup.Run();
            while (it.MoveNext())
            {
                frames++;
                Assert.That(frames, Is.LessThan(1000), "Run이 끝나지 않는다");
            }

            return (startup.Result, frames);
        }

        private static (FakePlatform Platform, EngineHost Host, EngineStartup Startup) Make()
        {
            var host = new EngineHost();
            var platform = new FakePlatform { Host = host };
            return (platform, host, new EngineStartup(platform, host));
        }

        // ───────────── 순서 ─────────────

        [Test]
        public void Success_OrderIsAbiThenDictionaryThenOpen()
        {
            var (platform, host, startup) = Make();
            var engine = new FakeWordChainEngine();
            platform.Opens.Enqueue(() => engine);

            var (result, _) = RunToEnd(startup);

            Assert.That(platform.Log, Is.EqualTo(new[] { "abi", "prepare", "closed-before-copy:ok", "open:" + DbPath }));
            Assert.That(result.Succeeded, Is.True);
            Assert.That(result.Failure, Is.EqualTo(StartupFailure.None));
            Assert.That(host.Engine, Is.SameAs(engine));
        }

        [Test]
        public void Engine_IsOpenedWithThePreparedPath()
        {
            var (platform, _, startup) = Make();
            platform.Prepares.Enqueue(() => DictionaryPrepareResult.Ok("/other/place/words.sqlite"));

            RunToEnd(startup);

            Assert.That(platform.Log, Does.Contain("open:/other/place/words.sqlite"));
        }

        [Test]
        public void ResultIsNullUntilTheProcedureEnds()
        {
            var (_, _, startup) = Make();
            var it = startup.Run();

            Assert.That(startup.Result, Is.Null);
            while (it.MoveNext())
            {
            }

            Assert.That(startup.Result, Is.Not.Null);
        }

        // ───────────── ABI ─────────────

        [Test]
        public void AbiFailure_StopsBeforeTouchingTheDictionary()
        {
            // §7: 다르면 엔진을 만들지 않고 오류 화면. 사전 복사도 하지 않는다(§1.2: 가장 먼저 부른다).
            var (platform, host, startup) = Make();
            platform.AbiError = new WordChainLibraryException("abi version mismatch");

            var (result, _) = RunToEnd(startup);

            Assert.That(platform.Log, Is.EqualTo(new[] { "abi" }));
            Assert.That(result.Failure, Is.EqualTo(StartupFailure.LibraryUnavailable));
            Assert.That(host.IsReady, Is.False);
        }

        // ───────────── 사전 준비 ─────────────

        [TestCase(DictionaryInstallFailure.CopyFailed, true)]
        [TestCase(DictionaryInstallFailure.IoError, true)]
        [TestCase(DictionaryInstallFailure.HashMismatch, false)]
        [TestCase(DictionaryInstallFailure.SizeMismatch, false)]
        [TestCase(DictionaryInstallFailure.BundleManifestUnreadable, false)]
        [TestCase(DictionaryInstallFailure.NotWordChainDatabase, false)]
        public void DictionaryPreparationFailure_DoesNotOpenTheEngine(DictionaryInstallFailure failure, bool maybeStorage)
        {
            var (platform, host, startup) = Make();
            platform.Prepares.Enqueue(() => DictionaryPrepareResult.Fail(failure, "detail"));

            var (result, _) = RunToEnd(startup);

            Assert.That(platform.Log, Is.EqualTo(new[] { "abi", "prepare", "closed-before-copy:ok" }));
            Assert.That(result.Failure, Is.EqualTo(StartupFailure.DictionaryUnavailable));
            Assert.That(result.DictionaryFailure, Is.EqualTo(failure));
            Assert.That(result.MaybeStorage, Is.EqualTo(maybeStorage), "§9.3: 저장 공간 부족은 쓰기 실패로 판단");
            Assert.That(host.IsReady, Is.False);
        }

        [Test]
        public void DictionaryPreparationWithoutResult_IsAFailure()
        {
            var (platform, host, startup) = Make();
            platform.Prepares.Enqueue(() => null);

            var (result, _) = RunToEnd(startup);

            Assert.That(result.Failure, Is.EqualTo(StartupFailure.DictionaryUnavailable));
            Assert.That(host.IsReady, Is.False);
            Assert.That(platform.Log, Has.None.StartsWith("open:"));
        }

        [Test]
        public void OpenEngine_IsClosedBeforeTheDictionaryIsTouched()
        {
            // §9.3의 1: 엔진이 열려 있으면 먼저 닫는다(건너뛸 수 없다).
            var (platform, host, startup) = Make();
            var old = new FakeWordChainEngine();
            host.Set(old);

            RunToEnd(startup);

            Assert.That(platform.Log[2], Is.EqualTo("closed-before-copy:ok"));
            Assert.That(old.IsDisposed, Is.True);
            Assert.That(host.Engine, Is.Not.SameAs(old));
        }

        // ───────────── 열기 실패 → 한 번 더 ─────────────

        [TestCase(WordChainErrorCodes.DictOpenFailed)]
        [TestCase(WordChainErrorCodes.DictSchemaMismatch)]
        public void OpenFailsWithDictError_ForgetsDeviceCopyAndRetriesOnce_ThenSucceeds(string code)
        {
            var (platform, host, startup) = Make();
            var engine = new FakeWordChainEngine();
            platform.Opens.Enqueue(() => throw new WordChainEngineException(code, "x"));
            platform.Opens.Enqueue(() => engine);

            var (result, _) = RunToEnd(startup);

            Assert.That(platform.Log, Is.EqualTo(new[]
            {
                "abi", "prepare", "closed-before-copy:ok", "open:" + DbPath,
                "forget:engine-closed",
                "prepare", "closed-before-copy:ok", "open:" + DbPath,
            }));
            Assert.That(result.Succeeded, Is.True);
            Assert.That(host.Engine, Is.SameAs(engine));
        }

        [TestCase(WordChainErrorCodes.DictOpenFailed)]
        [TestCase(WordChainErrorCodes.DictSchemaMismatch)]
        public void OpenFailsTwice_RetriesOnlyOnce(string code)
        {
            var (platform, host, startup) = Make();
            platform.Opens.Enqueue(() => throw new WordChainEngineException(code, "x"));
            platform.Opens.Enqueue(() => throw new WordChainEngineException(code, "x"));
            platform.Opens.Enqueue(() => new FakeWordChainEngine());

            var (result, _) = RunToEnd(startup);

            Assert.That(platform.Log.FindAll(l => l.StartsWith("open:")).Count, Is.EqualTo(2));
            Assert.That(platform.Log.FindAll(l => l.StartsWith("forget:")).Count, Is.EqualTo(1));
            Assert.That(result.Failure, Is.EqualTo(StartupFailure.DictionaryUnavailable));
            Assert.That(host.IsReady, Is.False);
        }

        [TestCase(WordChainErrorCodes.InternalError)]
        [TestCase(WordChainErrorCodes.DictError)]
        [TestCase(WordChainErrorCodes.InvalidUtf8)]
        [TestCase("some_future_code")]
        public void OpenFailsWithOtherCode_DoesNotRetry(string code)
        {
            var (platform, host, startup) = Make();
            platform.Opens.Enqueue(() => throw new WordChainEngineException(code, "x"));

            var (result, _) = RunToEnd(startup);

            Assert.That(platform.Log, Is.EqualTo(new[] { "abi", "prepare", "closed-before-copy:ok", "open:" + DbPath }));
            Assert.That(result.Succeeded, Is.False);
            Assert.That(host.IsReady, Is.False);
        }

        [Test]
        public void OpenFailsWithLibraryError_IsLibraryUnavailableWithoutRetry()
        {
            // §7: wc_engine_new가 없는 등 라이브러리 문제는 ABI 불일치와 같은 경로.
            var (platform, _, startup) = Make();
            platform.Opens.Enqueue(() => throw new WordChainLibraryException("no wc_engine_new"));

            var (result, _) = RunToEnd(startup);

            Assert.That(result.Failure, Is.EqualTo(StartupFailure.LibraryUnavailable));
            Assert.That(platform.Log, Has.None.StartsWith("forget:"));
        }

        [Test]
        public void OpenFailsWithProtocolError_DoesNotThrowOutOfRun()
        {
            var (platform, host, startup) = Make();
            platform.Opens.Enqueue(() => throw new WordChainProtocolException("bad json"));

            StartupResult result = null;
            Assert.DoesNotThrow(() => result = RunToEnd(startup).Result);

            Assert.That(result.Succeeded, Is.False);
            Assert.That(host.IsReady, Is.False);
        }

        // ───────────── EngineHost ─────────────

        [Test]
        public void EngineHost_SetReplacesAndDisposesThePreviousEngine()
        {
            var host = new EngineHost();
            var a = new FakeWordChainEngine();
            var b = new FakeWordChainEngine();

            host.Set(a);
            host.Set(a);
            Assert.That(a.IsDisposed, Is.False, "같은 엔진을 다시 넣어도 닫지 않는다");

            host.Set(b);
            Assert.That(a.IsDisposed, Is.True);
            Assert.That(host.Engine, Is.SameAs(b));

            host.Close();
            Assert.That(b.IsDisposed, Is.True);
            Assert.That(host.IsReady, Is.False);
            Assert.DoesNotThrow(() => host.Close());
        }
    }
}
