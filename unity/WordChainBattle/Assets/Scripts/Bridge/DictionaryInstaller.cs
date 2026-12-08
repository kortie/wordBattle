// Android에서 사전 DB를 준비하는 절차 (docs/ffi-contract.md §9.2, §9.3).
//
// StreamingAssets는 APK 안이라 SQLite가 직접 열 수 없다. 첫 실행 때(그리고 번들된 사전이 바뀌었을 때)
// persistentDataPath/dict/ 로 복사하고, 그 실제 경로를 WordChainBridge.Open에 넘긴다.
//
// 엔진은 사전 파일을 immutable로 연다(wordchain-dict). 그래서 엔진이 열려 있는 동안에는 기기 쪽 파일을 건드리지 않는다:
// 복사가 필요하면 먼저 엔진을 닫게 하고(closeEngineBeforeCopy), 옛 파일은 제자리에서 덮어쓰지 않고 지운 뒤 새로 만든다.
//
// 중간에 꺼져도 깨진 DB를 쓰지 않게: 기기 쪽 manifest를 가장 먼저 지우고 가장 마지막에 쓴다.
// "이름 바꾸기가 기존 파일을 대체한다"에 기대지 않는다(대상을 먼저 지운다).
using System;
using System.Collections;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace WordChainBattle.Bridge
{
    /// <summary>사전 준비가 실패한 이유. 안내 문구는 화면 설계가 정한다(아이를 탓하지 않고 어른에게 알리도록).</summary>
    public enum DictionaryInstallFailure
    {
        None,

        /// <summary>번들의 manifest를 읽지 못했다(주소가 허용 범위 밖인 경우 포함).</summary>
        BundleManifestUnreadable,

        /// <summary>번들의 manifest에 필요한 값(db.file, db.bytes, db.sha256)이 없다.</summary>
        BundleManifestInvalid,

        /// <summary>번들의 DB를 기기로 쓰지 못했다(저장 공간 부족 등).</summary>
        CopyFailed,

        /// <summary>복사한 파일의 크기가 manifest와 다르다.</summary>
        SizeMismatch,

        /// <summary>복사한 파일의 SHA-256이 manifest와 다르다.</summary>
        HashMismatch,

        /// <summary>복사한 파일이 이 앱의 사전 DB가 아니다(SQLite 머리말·application_id "WCDB").</summary>
        NotWordChainDatabase,

        /// <summary>기기 쪽 파일을 지우거나 이름을 바꾸거나 쓰지 못했다.</summary>
        IoError,
    }

    /// <summary>사전 준비의 결과.</summary>
    public sealed class DictionaryInstallResult
    {
        private DictionaryInstallResult(string dbPath, bool copied, DictionaryInstallFailure failure, string detail)
        {
            DbPath = dbPath;
            Copied = copied;
            Failure = failure;
            Detail = detail;
        }

        public bool Succeeded => Failure == DictionaryInstallFailure.None;

        /// <summary>성공했을 때 <see cref="WordChainBridge.Open"/>에 넘길 실제 파일 경로.</summary>
        public string DbPath { get; }

        /// <summary>이번 실행에서 복사했는가(거짓이면 이미 있던 파일을 그대로 쓴다).</summary>
        public bool Copied { get; }

        public DictionaryInstallFailure Failure { get; }

        /// <summary>개발자용 설명. 아이에게 보여 주지 않는다.</summary>
        public string Detail { get; }

        internal static DictionaryInstallResult Ok(string dbPath, bool copied)
        {
            return new DictionaryInstallResult(dbPath, copied, DictionaryInstallFailure.None, null);
        }

        internal static DictionaryInstallResult Fail(DictionaryInstallFailure failure, string detail)
        {
            return new DictionaryInstallResult(null, false, failure, detail);
        }
    }

    /// <summary>
    /// 번들된 사전을 기기 폴더에 준비한다. 시작 화면에서 진행 표시와 함께 코루틴으로 돌린다.
    /// </summary>
    /// <example>
    /// <code>
    /// var installer = DictionaryInstaller.ForAndroid(
    ///     Application.streamingAssetsPath, Application.persistentDataPath, () => engine?.Dispose());
    /// yield return installer.Run(progress => bar.value = progress);
    /// if (installer.Result.Succeeded) { engine = WordChainBridge.Open(installer.Result.DbPath); }
    /// </code>
    /// </example>
    public sealed class DictionaryInstaller
    {
        /// <summary>SQLite 머리말 68번 바이트의 application_id: "WCDB"(§9.4).</summary>
        public const uint WordChainApplicationId = 0x57434442;

        private const string TempSuffix = ".tmp";
        private const int HashChunkBytes = 1 << 20;

        private readonly IBundledDictionary _bundle;
        private readonly string _deviceFolder;
        private readonly Action _closeEngineBeforeCopy;

        /// <param name="bundle">번들 읽는 방법</param>
        /// <param name="deviceFolder">기기 쪽 사전 폴더(<c>persistentDataPath/dict</c>)</param>
        /// <param name="closeEngineBeforeCopy">
        /// 복사가 필요할 때, 기기 쪽 파일을 건드리기 <b>전에</b> 불린다. 열려 있는 엔진이 있으면 여기서
        /// <c>Dispose</c>한다(§9.3의 1). <b>생략할 수 없다</b>: 엔진은 사전 파일을 "바뀌지 않는 파일"로 열기 때문에
        /// (SQLite <c>immutable</c>), 열려 있는 동안 파일을 바꾸면 안 된다. 열린 엔진이 없으면 빈 동작을 넘긴다.
        /// </param>
        public DictionaryInstaller(IBundledDictionary bundle, string deviceFolder, Action closeEngineBeforeCopy)
        {
            _bundle = bundle ?? throw new ArgumentNullException(nameof(bundle));
            _deviceFolder = deviceFolder ?? throw new ArgumentNullException(nameof(deviceFolder));
            _closeEngineBeforeCopy = closeEngineBeforeCopy ?? throw new ArgumentNullException(nameof(closeEngineBeforeCopy));
        }

        /// <summary><see cref="Run"/>이 끝난 뒤의 결과. 끝나기 전에는 <c>null</c>.</summary>
        public DictionaryInstallResult Result { get; private set; }

        /// <summary>Android용: APK 안의 번들을 <c>persistentDataPath/dict</c>로 준비한다.</summary>
        public static DictionaryInstaller ForAndroid(string streamingAssetsPath, string persistentDataPath, Action closeEngineBeforeCopy)
        {
            return new DictionaryInstaller(
                new StreamingAssetsDictionary(streamingAssetsPath),
                DictionaryPaths.DeviceFolder(persistentDataPath),
                closeEngineBeforeCopy);
        }

        /// <summary>
        /// 에디터(개발 PC)용: StreamingAssets가 실제 폴더이므로 복사 없이 그 안의 DB 경로를 돌려준다(§9.5).
        /// </summary>
        public static DictionaryInstallResult ResolveInEditor(string streamingAssetsPath)
        {
            var folder = Path.Combine(streamingAssetsPath, DictionaryPaths.FolderName);
            string text;
            try
            {
                text = File.ReadAllText(Path.Combine(folder, DictionaryPaths.ManifestFileName), Encoding.UTF8);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                return DictionaryInstallResult.Fail(
                    DictionaryInstallFailure.BundleManifestUnreadable,
                    "StreamingAssets/dict/manifest.json is missing — rebuild the dictionary (/dict-db-rebuild)");
            }

            if (!DictionaryManifest.TryParse(text, out var manifest))
            {
                return DictionaryInstallResult.Fail(DictionaryInstallFailure.BundleManifestInvalid, "bundled manifest is invalid");
            }

            var dbPath = Path.Combine(folder, manifest.DbFile);
            return File.Exists(dbPath)
                ? DictionaryInstallResult.Ok(Path.GetFullPath(dbPath), false)
                : DictionaryInstallResult.Fail(DictionaryInstallFailure.CopyFailed, "bundled dictionary file is missing");
        }

        /// <summary>
        /// 절차 전체(§9.2 → 필요하면 §9.3). 끝나면 <see cref="Result"/>가 채워진다. 예외를 밖으로 올리지 않는다.
        /// </summary>
        /// <param name="progress">복사 진행(0~1). 복사하지 않으면 불리지 않을 수 있다.</param>
        public IEnumerator Run(Action<float> progress = null)
        {
            Result = null;

            // §9.2-1: 번들 manifest
            var read = new BundleReadResult();
            var step = _bundle.ReadManifest(read);
            while (step.MoveNext())
            {
                yield return step.Current;
            }

            if (!read.Succeeded)
            {
                Result = DictionaryInstallResult.Fail(DictionaryInstallFailure.BundleManifestUnreadable, read.Error);
                yield break;
            }

            if (!DictionaryManifest.TryParse(read.Text, out var bundled))
            {
                Result = DictionaryInstallResult.Fail(DictionaryInstallFailure.BundleManifestInvalid, "bundled manifest is invalid");
                yield break;
            }

            var dbPath = Path.Combine(_deviceFolder, bundled.DbFile);
            var dbTemp = dbPath + TempSuffix;
            var manifestPath = Path.Combine(_deviceFolder, DictionaryPaths.ManifestFileName);
            var manifestTemp = manifestPath + TempSuffix;

            // §9.2-2,3: 기기 쪽 manifest와 파일 크기만 본다(실행할 때마다 전체 해시를 계산하지 않는다).
            if (IsUpToDate(bundled, manifestPath, dbPath))
            {
                Result = DictionaryInstallResult.Ok(dbPath, false);
                yield break;
            }

            // §9.3-1~3
            var failure = Guard(() =>
            {
                _closeEngineBeforeCopy();
                Directory.CreateDirectory(_deviceFolder);
                // manifest를 먼저 지운다. 이 뒤로 중단되면 다음 실행에서 다시 복사하게 된다.
                File.Delete(manifestPath);
                File.Delete(manifestTemp);
                // 옛 DB와 남은 임시 파일을 지운다(필요한 빈 공간이 DB 1개 분량으로 준다).
                File.Delete(dbPath);
                File.Delete(dbTemp);
            });
            if (failure != null)
            {
                Result = failure;
                yield break;
            }

            // §9.3-4: 임시 파일에 바로 쓴다.
            var copy = new BundleReadResult();
            step = _bundle.CopyDatabase(bundled.DbFile, dbTemp, progress, copy);
            while (step.MoveNext())
            {
                yield return step.Current;
            }

            if (!copy.Succeeded)
            {
                TryDelete(dbTemp);
                Result = DictionaryInstallResult.Fail(DictionaryInstallFailure.CopyFailed, copy.Error);
                yield break;
            }

            // §9.3-5: 크기와 SHA-256(파일을 흘려 읽으며 계산). 큰 파일이므로 조금씩 나눠 한다.
            long actualBytes = -1;
            failure = Guard(() => actualBytes = new FileInfo(dbTemp).Length);
            if (failure == null && actualBytes != bundled.DbBytes)
            {
                failure = DictionaryInstallResult.Fail(DictionaryInstallFailure.SizeMismatch, "copied size differs from the manifest");
            }

            string actualSha = null;
            if (failure == null)
            {
                FileHasher hasher = null;
                failure = Guard(() => hasher = new FileHasher(dbTemp));
                while (failure == null && actualSha == null)
                {
                    failure = Guard(() => actualSha = hasher.Step(HashChunkBytes * 4));
                    if (failure == null && actualSha == null)
                    {
                        yield return null;
                    }
                }

                hasher?.Dispose();
            }

            if (failure == null && !string.Equals(actualSha, bundled.DbSha256, StringComparison.Ordinal))
            {
                failure = DictionaryInstallResult.Fail(DictionaryInstallFailure.HashMismatch, "copied SHA-256 differs from the manifest");
            }

            // 이 앱의 사전 DB인가(머리말만 본다). 스키마 버전과 표는 엔진이 열 때 확인한다(§9.4).
            if (failure == null)
            {
                var isWordChainDb = false;
                failure = Guard(() => isWordChainDb = HasWordChainHeader(dbTemp));
                if (failure == null && !isWordChainDb)
                {
                    failure = DictionaryInstallResult.Fail(DictionaryInstallFailure.NotWordChainDatabase, "copied file is not a WCDB SQLite database");
                }
            }

            if (failure != null)
            {
                TryDelete(dbTemp);
                Result = failure;
                yield break;
            }

            // §9.3-6,7: 디스크에 내려 쓰고 이름을 바꾼다. manifest는 마지막에 쓴다.
            failure = Guard(() =>
            {
                FlushToDisk(dbTemp);
                File.Move(dbTemp, dbPath);

                var bytes = new UTF8Encoding(false).GetBytes(bundled.RawText);
                using (var stream = new FileStream(manifestTemp, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    stream.Write(bytes, 0, bytes.Length);
                    stream.Flush(true);
                }

                File.Move(manifestTemp, manifestPath);
            });
            Result = failure ?? DictionaryInstallResult.Ok(dbPath, true);
        }

        /// <summary>
        /// <see cref="Run"/>을 끝까지 돌린다. <see cref="FolderDictionary"/>처럼 기다리는 지점이 없는 번들 전용이다
        /// (EditMode 테스트용). <c>UnityWebRequest</c>를 쓰는 번들에는 쓰지 않는다.
        /// </summary>
        public DictionaryInstallResult RunToCompletion()
        {
            var run = Run();
            while (run.MoveNext())
            {
            }

            return Result;
        }

        /// <summary>복사하지 않아도 되는가(§9.2의 3).</summary>
        private static bool IsUpToDate(DictionaryManifest bundled, string manifestPath, string dbPath)
        {
            try
            {
                if (!File.Exists(manifestPath) || !File.Exists(dbPath))
                {
                    return false;
                }

                if (!DictionaryManifest.TryParse(File.ReadAllText(manifestPath, Encoding.UTF8), out var device))
                {
                    return false;
                }

                return string.Equals(device.DbSha256, bundled.DbSha256, StringComparison.Ordinal)
                    && new FileInfo(dbPath).Length == bundled.DbBytes;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                // 읽지 못하면 다시 복사한다.
                return false;
            }
        }

        /// <summary>SQLite 머리말(100바이트)의 표식과 application_id를 본다.</summary>
        public static bool HasWordChainHeader(string path)
        {
            var header = new byte[100];
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                var total = 0;
                while (total < header.Length)
                {
                    var n = stream.Read(header, total, header.Length - total);
                    if (n <= 0)
                    {
                        return false;
                    }

                    total += n;
                }
            }

            var magic = Encoding.ASCII.GetBytes("SQLite format 3\0");
            for (var i = 0; i < magic.Length; i++)
            {
                if (header[i] != magic[i])
                {
                    return false;
                }
            }

            // 68~71번 바이트, 빅 엔디언
            var applicationId = ((uint)header[68] << 24) | ((uint)header[69] << 16) | ((uint)header[70] << 8) | header[71];
            return applicationId == WordChainApplicationId;
        }

        private static void FlushToDisk(string path)
        {
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                stream.Flush(true);
            }
        }

        private static DictionaryInstallResult Guard(Action action)
        {
            try
            {
                action();
                return null;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is CryptographicException)
            {
                // 경로가 들어 있을 수 있는 원문 대신 형 이름만 남긴다.
                return DictionaryInstallResult.Fail(DictionaryInstallFailure.IoError, e.GetType().Name);
            }
        }

        private static void TryDelete(string path)
        {
            try
            {
                File.Delete(path);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                // 남아도 다음 복사 때 지운다.
            }
        }

        /// <summary>파일을 조금씩 읽으며 SHA-256을 계산한다.</summary>
        private sealed class FileHasher : IDisposable
        {
            private readonly FileStream _stream;
            private readonly SHA256 _sha = SHA256.Create();
            private readonly byte[] _buffer = new byte[HashChunkBytes];

            internal FileHasher(string path)
            {
                _stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            }

            /// <summary>최대 <paramref name="maxBytes"/>만큼 더 읽는다. 끝났으면 소문자 16진수 해시, 아니면 <c>null</c>.</summary>
            internal string Step(int maxBytes)
            {
                var done = 0;
                while (done < maxBytes)
                {
                    var n = _stream.Read(_buffer, 0, _buffer.Length);
                    if (n <= 0)
                    {
                        _sha.TransformFinalBlock(_buffer, 0, 0);
                        var hex = new StringBuilder(64);
                        foreach (var b in _sha.Hash)
                        {
                            hex.Append(b.ToString("x2"));
                        }

                        return hex.ToString();
                    }

                    _sha.TransformBlock(_buffer, 0, n, null, 0);
                    done += n;
                }

                return null;
            }

            public void Dispose()
            {
                _stream.Dispose();
                _sha.Dispose();
            }
        }
    }
}
