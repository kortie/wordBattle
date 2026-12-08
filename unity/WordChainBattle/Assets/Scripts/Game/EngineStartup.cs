// 앱 시작 때 엔진을 준비하는 순서 (docs/ffi-contract.md §1.2, §7, §9).
//
//   1. ABI 확인(wc_abi_version) — "시작할 때 가장 먼저 부른다"(§1.2). 라이브러리 없음·함수 없음·버전 다름은 모두 같은 실패(§7).
//   2. 사전 준비(DictionaryInstaller, closeEngineBeforeCopy = 열린 엔진 닫기 — §9.3의 1)
//   3. 엔진 생성(WordChainBridge.Open — 안에서 ABI를 한 번 더 확인한다)
//   - 엔진 생성이 dict_open_failed / dict_schema_mismatch면 기기 쪽 사전을 지우고 한 번 더 복사해 시도한다(§6.1).
//
// 플랫폼 의존(Application 경로, UnityWebRequest, 네이티브 호출)은 IStartupPlatform 뒤에 있다. EditMode 테스트는 가짜 플랫폼을 쓴다.
using System;
using System.Collections;
using WordChainBattle.Bridge;

namespace WordChainBattle.Game
{
    /// <summary>열려 있는 엔진 하나를 들고 있는 곳. 장면이 바뀌어도 유지된다.</summary>
    public sealed class EngineHost
    {
        public IWordChainEngine Engine { get; private set; }

        public bool IsReady => Engine != null;

        /// <summary>새 엔진을 넣는다(있던 엔진은 닫는다).</summary>
        public void Set(IWordChainEngine engine)
        {
            if (ReferenceEquals(engine, Engine))
            {
                return;
            }

            Close();
            Engine = engine;
        }

        /// <summary>엔진을 닫는다(사전 DB도 닫힌다). 없으면 아무 일도 하지 않는다.</summary>
        public void Close()
        {
            var engine = Engine;
            Engine = null;
            engine?.Dispose();
        }
    }

    /// <summary>사전 준비 결과(플랫폼이 채운다).</summary>
    public sealed class DictionaryPrepareResult
    {
        private DictionaryPrepareResult(string dbPath, DictionaryInstallFailure failure, string detail)
        {
            DbPath = dbPath;
            Failure = failure;
            Detail = detail;
        }

        public bool Succeeded => Failure == DictionaryInstallFailure.None;

        public string DbPath { get; }

        public DictionaryInstallFailure Failure { get; }

        /// <summary>개발자용. 아이에게 보여 주지 않는다.</summary>
        public string Detail { get; }

        public static DictionaryPrepareResult Ok(string dbPath)
        {
            return new DictionaryPrepareResult(dbPath ?? throw new ArgumentNullException(nameof(dbPath)), DictionaryInstallFailure.None, null);
        }

        public static DictionaryPrepareResult Fail(DictionaryInstallFailure failure, string detail)
        {
            if (failure == DictionaryInstallFailure.None)
            {
                throw new ArgumentException("failure must not be None", nameof(failure));
            }

            return new DictionaryPrepareResult(null, failure, detail);
        }
    }

    /// <summary>코루틴의 결과를 받는 상자.</summary>
    public sealed class DictionaryPrepareBox
    {
        public DictionaryPrepareResult Result { get; set; }
    }

    /// <summary>시작 절차의 플랫폼 쪽(실기기·에디터·테스트 가짜).</summary>
    public interface IStartupPlatform
    {
        /// <summary>네이티브 라이브러리의 ABI를 확인한다.</summary>
        /// <exception cref="WordChainLibraryException">라이브러리를 쓸 수 없다.</exception>
        void EnsureLibraryCompatible();

        /// <summary>
        /// 사전 DB를 준비한다(필요하면 복사). 기기 쪽 파일을 건드리기 전에 <paramref name="closeEngineBeforeCopy"/>를 부른다.
        /// 끝나면 <paramref name="box"/>에 결과를 넣는다. 예외를 밖으로 올리지 않는다.
        /// </summary>
        IEnumerator PrepareDictionary(Action closeEngineBeforeCopy, Action<float> progress, DictionaryPrepareBox box);

        /// <summary>기기 쪽 사전 복사본을 잊게 한다(다음 준비에서 다시 복사). 엔진이 닫힌 뒤에만 부른다.</summary>
        void ForgetDeviceDictionary();

        /// <summary>엔진을 만든다.</summary>
        /// <exception cref="WordChainLibraryException">라이브러리를 쓸 수 없다.</exception>
        /// <exception cref="WordChainEngineException">사전을 열 수 없다 등.</exception>
        IWordChainEngine OpenEngine(string dbPath);
    }

    /// <summary>시작 실패의 종류(화면 문구를 고르는 데 쓴다).</summary>
    public enum StartupFailure
    {
        None,

        /// <summary>네이티브 라이브러리 없음·함수 없음·ABI 버전 다름.</summary>
        LibraryUnavailable,

        /// <summary>사전을 준비하거나 열 수 없다.</summary>
        DictionaryUnavailable,
    }

    /// <summary>시작 절차의 결과.</summary>
    public sealed class StartupResult
    {
        public StartupResult(StartupFailure failure, DictionaryInstallFailure dictionaryFailure, string detail)
        {
            Failure = failure;
            DictionaryFailure = dictionaryFailure;
            Detail = detail;
        }

        public bool Succeeded => Failure == StartupFailure.None;

        public StartupFailure Failure { get; }

        /// <summary>사전 준비가 실패했을 때 그 이유(아니면 None).</summary>
        public DictionaryInstallFailure DictionaryFailure { get; }

        /// <summary>개발자용.</summary>
        public string Detail { get; }

        /// <summary>저장 공간을 의심할 만한 실패인가(복사·쓰기 실패).</summary>
        public bool MaybeStorage =>
            DictionaryFailure == DictionaryInstallFailure.CopyFailed || DictionaryFailure == DictionaryInstallFailure.IoError;
    }

    /// <summary>엔진 준비 절차. Title 화면이 코루틴으로 돌린다.</summary>
    public sealed class EngineStartup
    {
        private readonly IStartupPlatform _platform;
        private readonly EngineHost _host;

        public EngineStartup(IStartupPlatform platform, EngineHost host)
        {
            _platform = platform ?? throw new ArgumentNullException(nameof(platform));
            _host = host ?? throw new ArgumentNullException(nameof(host));
        }

        /// <summary>끝난 뒤의 결과. 끝나기 전에는 null.</summary>
        public StartupResult Result { get; private set; }

        /// <summary>절차 전체. 성공하면 엔진이 <see cref="EngineHost"/>에 들어간다. 예외를 밖으로 올리지 않는다.</summary>
        public IEnumerator Run(Action<float> progress = null)
        {
            Result = null;

            // 1. ABI
            var libraryError = TryEnsureLibrary();
            if (libraryError != null)
            {
                Result = libraryError;
                yield break;
            }

            for (var attempt = 0; attempt < 2; attempt++)
            {
                // 2. 사전 준비(복사가 필요하면 열린 엔진을 먼저 닫는다)
                var box = new DictionaryPrepareBox();
                var step = _platform.PrepareDictionary(_host.Close, progress, box);
                while (step.MoveNext())
                {
                    yield return step.Current;
                }

                var prepared = box.Result;
                if (prepared == null || !prepared.Succeeded)
                {
                    Result = new StartupResult(
                        StartupFailure.DictionaryUnavailable,
                        prepared?.Failure ?? DictionaryInstallFailure.BundleManifestUnreadable,
                        prepared?.Detail ?? "dictionary preparation returned no result");
                    yield break;
                }

                // 3. 엔진
                var open = TryOpen(prepared.DbPath, out var retry);
                if (open == null)
                {
                    Result = new StartupResult(StartupFailure.None, DictionaryInstallFailure.None, null);
                    yield break;
                }

                if (!retry || attempt == 1)
                {
                    Result = open;
                    yield break;
                }

                // dict_open_failed / dict_schema_mismatch: 기기 쪽 사전을 다시 복사해 한 번 더(§6.1).
                _host.Close();
                _platform.ForgetDeviceDictionary();
            }
        }

        private StartupResult TryEnsureLibrary()
        {
            try
            {
                _platform.EnsureLibraryCompatible();
                return null;
            }
            catch (WordChainLibraryException e)
            {
                return new StartupResult(StartupFailure.LibraryUnavailable, DictionaryInstallFailure.None, e.Message);
            }
        }

        /// <summary>성공이면 null. 실패면 결과와 "다시 복사해 볼 만한가".</summary>
        private StartupResult TryOpen(string dbPath, out bool retry)
        {
            retry = false;
            try
            {
                _host.Set(_platform.OpenEngine(dbPath));
                return null;
            }
            catch (WordChainLibraryException e)
            {
                return new StartupResult(StartupFailure.LibraryUnavailable, DictionaryInstallFailure.None, e.Message);
            }
            catch (WordChainEngineException e)
            {
                retry = e.Code == WordChainErrorCodes.DictOpenFailed || e.Code == WordChainErrorCodes.DictSchemaMismatch;
                return new StartupResult(StartupFailure.DictionaryUnavailable, DictionaryInstallFailure.None, "engine open failed: " + e.Code);
            }
            catch (WordChainProtocolException e)
            {
                return new StartupResult(StartupFailure.LibraryUnavailable, DictionaryInstallFailure.None, e.Message);
            }
        }
    }

    /// <summary>앱 전체에서 장면을 넘어 유지되는 상태(엔진, 설정, 마지막 결과).</summary>
    public sealed class AppState
    {
        public EngineHost Engine { get; } = new EngineHost();

        /// <summary>대결 설정. 앱이 켜져 있는 동안만 유지한다(금지어를 기기에 저장하지 않는다).</summary>
        public MatchSetup Setup { get; } = new MatchSetup();

        /// <summary>마지막 대결 결과(결과 화면이 읽는다).</summary>
        public MatchOutcome LastOutcome { get; set; }

        /// <summary>설정 화면에 띄울 안내(예: 시작 단어를 고르지 못함). 보여 준 뒤 비운다.</summary>
        public string PendingSetupNotice { get; set; }
    }
}
