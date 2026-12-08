// §11 "사전 복사"(Unity EditMode, 임시 폴더): 중단 뒤 다시 실행, 해시 불일치, manifest 변경.
// 근거: docs/ffi-contract.md §9.1~§9.5. http(s) 주소 거부는 BundledAssetUrlTests에 있다.
// 실제 사전 DB(수십 MB) 대신 SQLite 머리말과 application_id "WCDB"만 갖춘 작은 가짜 파일을 쓴다(§9.4의 표식).
using System;
using System.Collections;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using NUnit.Framework;

namespace WordChainBattle.Bridge.Tests
{
    [TestFixture]
    public sealed class DictionaryInstallerTests
    {
        private const string DbFile = "words.sqlite";

        private string _root;
        private string _bundleFolder;
        private string _deviceFolder;
        private int _closeCalls;

        [SetUp]
        public void SetUp()
        {
            _root = Path.Combine(Path.GetTempPath(), "wc-dict-test-" + Guid.NewGuid().ToString("N"));
            _bundleFolder = Path.Combine(_root, "bundle");
            _deviceFolder = Path.Combine(_root, "persistent", DictionaryPaths.FolderName);
            Directory.CreateDirectory(_bundleFolder);
            _closeCalls = 0;
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_root))
            {
                Directory.Delete(_root, true);
            }
        }

        // ───────────── 기본 흐름 (§9.2, §9.3) ─────────────

        [Test]
        public void FirstRun_CopiesDatabaseAndWritesManifestLast()
        {
            var db = WriteBundle(MakeWordChainDb(4096, 1));

            var result = NewInstaller().RunToCompletion();

            Assert.That(result.Succeeded, Is.True, result.Detail);
            Assert.That(result.Copied, Is.True);
            Assert.That(result.Failure, Is.EqualTo(DictionaryInstallFailure.None));
            Assert.That(result.DbPath, Is.EqualTo(Path.Combine(_deviceFolder, DbFile)));
            Assert.That(File.ReadAllBytes(result.DbPath), Is.EqualTo(db));
            Assert.That(File.ReadAllText(DeviceManifestPath, Encoding.UTF8), Is.EqualTo(File.ReadAllText(BundleManifestPath, Encoding.UTF8)));
            AssertNoTempFiles();
            Assert.That(_closeCalls, Is.EqualTo(1), "복사가 필요하면 엔진을 먼저 닫게 한다(§9.3의 1)");
        }

        [Test]
        public void SecondRun_UpToDate_DoesNotCopyOrCloseEngine()
        {
            WriteBundle(MakeWordChainDb(4096, 1));
            NewInstaller().RunToCompletion();
            var stamp = new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            File.SetLastWriteTimeUtc(Path.Combine(_deviceFolder, DbFile), stamp);
            _closeCalls = 0;

            var result = NewInstaller().RunToCompletion();

            Assert.That(result.Succeeded, Is.True, result.Detail);
            Assert.That(result.Copied, Is.False);
            Assert.That(result.DbPath, Is.EqualTo(Path.Combine(_deviceFolder, DbFile)));
            Assert.That(_closeCalls, Is.EqualTo(0), "복사하지 않으면 열린 엔진을 닫을 이유가 없다");
            Assert.That(File.GetLastWriteTimeUtc(Path.Combine(_deviceFolder, DbFile)), Is.EqualTo(stamp), "파일을 다시 쓰지 않았다");
        }

        [Test]
        public void Progress_ReachesOne_WhenCopying()
        {
            WriteBundle(MakeWordChainDb(4096, 1));
            var last = -1f;

            var installer = NewInstaller();
            Drain(installer.Run(p => last = p));

            Assert.That(installer.Result.Succeeded, Is.True, installer.Result.Detail);
            Assert.That(last, Is.EqualTo(1f));
        }

        // ───────────── manifest 변경 (§9.2의 3) ─────────────

        [Test]
        public void BundleChanged_RecopiesAndClosesEngineBeforeTouchingFiles()
        {
            WriteBundle(MakeWordChainDb(4096, 1));
            NewInstaller().RunToCompletion();

            var newDb = WriteBundle(MakeWordChainDb(4096, 2)); // 같은 크기, 다른 내용 → SHA-256만 다르다
            _closeCalls = 0;
            var deviceManifestExistedAtClose = false;
            var deviceDbExistedAtClose = false;
            var installer = new DictionaryInstaller(new FolderDictionary(_bundleFolder), _deviceFolder, () =>
            {
                _closeCalls++;
                deviceManifestExistedAtClose = File.Exists(DeviceManifestPath);
                deviceDbExistedAtClose = File.Exists(Path.Combine(_deviceFolder, DbFile));
            });

            var result = installer.RunToCompletion();

            Assert.That(result.Succeeded, Is.True, result.Detail);
            Assert.That(result.Copied, Is.True);
            Assert.That(File.ReadAllBytes(result.DbPath), Is.EqualTo(newDb));
            Assert.That(_closeCalls, Is.EqualTo(1));
            // §9.3의 1: 엔진을 닫는 것이 파일을 건드리기 "전"이다
            Assert.That(deviceManifestExistedAtClose, Is.True);
            Assert.That(deviceDbExistedAtClose, Is.True);
            Assert.That(File.ReadAllText(DeviceManifestPath, Encoding.UTF8), Is.EqualTo(File.ReadAllText(BundleManifestPath, Encoding.UTF8)));
        }

        [Test]
        public void DeviceDbSizeDiffers_Recopies()
        {
            WriteBundle(MakeWordChainDb(4096, 1));
            NewInstaller().RunToCompletion();
            using (var s = new FileStream(Path.Combine(_deviceFolder, DbFile), FileMode.Open))
            {
                s.SetLength(100);
            }

            var result = NewInstaller().RunToCompletion();

            Assert.That(result.Succeeded, Is.True, result.Detail);
            Assert.That(result.Copied, Is.True);
            Assert.That(new FileInfo(result.DbPath).Length, Is.EqualTo(4096));
        }

        [Test]
        public void DeviceManifestShaDiffers_Recopies()
        {
            WriteBundle(MakeWordChainDb(4096, 1));
            NewInstaller().RunToCompletion();
            File.WriteAllText(DeviceManifestPath, ManifestJson(DbFile, 4096, new string('0', 64)));

            var result = NewInstaller().RunToCompletion();

            Assert.That(result.Copied, Is.True);
            Assert.That(result.Succeeded, Is.True, result.Detail);
        }

        [Test]
        public void DeviceManifestCorrupt_Recopies()
        {
            WriteBundle(MakeWordChainDb(4096, 1));
            NewInstaller().RunToCompletion();
            File.WriteAllText(DeviceManifestPath, "{not json");

            var result = NewInstaller().RunToCompletion();

            Assert.That(result.Copied, Is.True);
            Assert.That(result.Succeeded, Is.True, result.Detail);
        }

        // ───────────── 중단 뒤 다시 실행 (§9.3) ─────────────

        [Test]
        public void InterruptedDuringCopy_NextRunRecopiesAndCleansTemp()
        {
            var db = WriteBundle(MakeWordChainDb(8192, 3));

            // 1회차: 반쯤 쓰다가 프로세스가 죽은 것처럼 코루틴을 버린다.
            var interrupted = new DictionaryInstaller(new HalfWrittenThenStopBundle(_bundleFolder), _deviceFolder, () => _closeCalls++);
            var run = interrupted.Run();
            var guard = 0;
            while (run.MoveNext() && !HalfWrittenThenStopBundle.ReachedStop && guard++ < 1000)
            {
            }

            Assert.That(HalfWrittenThenStopBundle.ReachedStop, Is.True, "테스트 준비: 복사 도중에 멈춰야 한다");
            Assert.That(File.Exists(DeviceManifestPath), Is.False, "manifest는 먼저 지워지고 마지막에 쓰인다 — 중단 시 없어야 한다");
            Assert.That(File.Exists(Path.Combine(_deviceFolder, DbFile)), Is.False, "완성되지 않은 DB가 정식 이름으로 있으면 안 된다");

            // 2회차: 정상 번들로 다시 실행
            var result = NewInstaller().RunToCompletion();

            Assert.That(result.Succeeded, Is.True, result.Detail);
            Assert.That(result.Copied, Is.True);
            Assert.That(File.ReadAllBytes(result.DbPath), Is.EqualTo(db));
            AssertNoTempFiles();
        }

        [Test]
        public void InterruptedAfterManifestDeleted_DbPresentButNoManifest_Recopies()
        {
            // §9.3의 2: manifest를 지운 직후 꺼졌다 → 다음 실행에서 다시 복사
            var db = WriteBundle(MakeWordChainDb(4096, 4));
            NewInstaller().RunToCompletion();
            File.Delete(DeviceManifestPath);
            File.WriteAllBytes(Path.Combine(_deviceFolder, DbFile + ".tmp"), new byte[] { 1, 2, 3 });

            var result = NewInstaller().RunToCompletion();

            Assert.That(result.Copied, Is.True);
            Assert.That(result.Succeeded, Is.True, result.Detail);
            Assert.That(File.ReadAllBytes(result.DbPath), Is.EqualTo(db));
            AssertNoTempFiles();
        }

        [Test]
        public void CopyFails_ReportsCopyFailed_AndLeavesNoTemp()
        {
            WriteBundle(MakeWordChainDb(4096, 5));
            var installer = new DictionaryInstaller(new FailingCopyBundle(_bundleFolder), _deviceFolder, () => _closeCalls++);

            var result = installer.RunToCompletion();

            Assert.That(result.Succeeded, Is.False);
            Assert.That(result.Failure, Is.EqualTo(DictionaryInstallFailure.CopyFailed));
            Assert.That(result.DbPath, Is.Null);
            Assert.That(File.Exists(DeviceManifestPath), Is.False);
            AssertNoTempFiles();
        }

        // ───────────── 검증 실패 (§9.3의 5, §9.4) ─────────────

        [Test]
        public void HashMismatch_FailsAndLeavesNothingUsable()
        {
            var db = MakeWordChainDb(4096, 6);
            File.WriteAllBytes(Path.Combine(_bundleFolder, DbFile), db);
            File.WriteAllText(BundleManifestPath, ManifestJson(DbFile, db.Length, new string('a', 64)));

            var result = NewInstaller().RunToCompletion();

            Assert.That(result.Succeeded, Is.False);
            Assert.That(result.Failure, Is.EqualTo(DictionaryInstallFailure.HashMismatch));
            Assert.That(result.DbPath, Is.Null);
            Assert.That(File.Exists(Path.Combine(_deviceFolder, DbFile)), Is.False);
            Assert.That(File.Exists(DeviceManifestPath), Is.False);
            AssertNoTempFiles();
        }

        [Test]
        public void HashMismatch_ThenFixedBundle_Succeeds()
        {
            var db = MakeWordChainDb(4096, 6);
            File.WriteAllBytes(Path.Combine(_bundleFolder, DbFile), db);
            File.WriteAllText(BundleManifestPath, ManifestJson(DbFile, db.Length, new string('a', 64)));
            NewInstaller().RunToCompletion();

            WriteBundle(db);
            var result = NewInstaller().RunToCompletion();

            Assert.That(result.Succeeded, Is.True, result.Detail);
            Assert.That(result.Copied, Is.True);
        }

        [Test]
        public void SizeMismatch_Fails()
        {
            var db = MakeWordChainDb(4096, 7);
            File.WriteAllBytes(Path.Combine(_bundleFolder, DbFile), db);
            File.WriteAllText(BundleManifestPath, ManifestJson(DbFile, db.Length + 1, Sha256Hex(db)));

            var result = NewInstaller().RunToCompletion();

            Assert.That(result.Failure, Is.EqualTo(DictionaryInstallFailure.SizeMismatch));
            Assert.That(File.Exists(Path.Combine(_deviceFolder, DbFile)), Is.False);
            AssertNoTempFiles();
        }

        [Test]
        public void NotAWordChainDatabase_Fails()
        {
            // 크기·해시는 맞지만 application_id가 "WCDB"가 아니다(§9.4의 1)
            var db = MakeSqliteDb(4096, 0x12345678);
            WriteBundle(db);

            var result = NewInstaller().RunToCompletion();

            Assert.That(result.Failure, Is.EqualTo(DictionaryInstallFailure.NotWordChainDatabase));
            Assert.That(File.Exists(Path.Combine(_deviceFolder, DbFile)), Is.False);
            Assert.That(File.Exists(DeviceManifestPath), Is.False);
            AssertNoTempFiles();
        }

        [Test]
        public void BundleManifestMissing_FailsWithoutClosingEngine()
        {
            var result = NewInstaller().RunToCompletion();

            Assert.That(result.Failure, Is.EqualTo(DictionaryInstallFailure.BundleManifestUnreadable));
            Assert.That(_closeCalls, Is.EqualTo(0));
            Assert.That(Directory.Exists(_deviceFolder), Is.False, "기기 쪽 폴더를 건드리지 않는다");
        }

        [Test]
        public void BundleManifestInvalid_Fails()
        {
            File.WriteAllText(BundleManifestPath, "{\"db\":{\"file\":\"words.sqlite\"}}");

            var result = NewInstaller().RunToCompletion();

            Assert.That(result.Failure, Is.EqualTo(DictionaryInstallFailure.BundleManifestInvalid));
            Assert.That(_closeCalls, Is.EqualTo(0));
        }

        [Test]
        public void BundleManifestPointsOutsideFolder_IsInvalid()
        {
            // db.file에 경로가 섞이면 기기 폴더 밖에 쓰게 된다. 받지 않는다.
            var db = MakeWordChainDb(4096, 8);
            File.WriteAllText(BundleManifestPath, ManifestJson("../escape.sqlite", db.Length, Sha256Hex(db)));

            var result = NewInstaller().RunToCompletion();

            Assert.That(result.Failure, Is.EqualTo(DictionaryInstallFailure.BundleManifestInvalid));
            Assert.That(File.Exists(Path.Combine(_root, "persistent", "escape.sqlite")), Is.False);
        }

        [Test]
        public void BundleDbMissing_FailsAsCopyFailed()
        {
            var db = MakeWordChainDb(4096, 9);
            File.WriteAllText(BundleManifestPath, ManifestJson(DbFile, db.Length, Sha256Hex(db)));

            var result = NewInstaller().RunToCompletion();

            Assert.That(result.Failure, Is.EqualTo(DictionaryInstallFailure.CopyFailed));
            AssertNoTempFiles();
        }

        // ───────────── 생성자 (§9.3의 1: closeEngineBeforeCopy는 필수) ─────────────

        [Test]
        public void Constructor_RequiresCloseEngineCallback()
        {
            Assert.Throws<ArgumentNullException>(() => new DictionaryInstaller(new FolderDictionary(_bundleFolder), _deviceFolder, null));
        }

        [Test]
        public void Constructor_RequiresBundleAndFolder()
        {
            Assert.Throws<ArgumentNullException>(() => new DictionaryInstaller(null, _deviceFolder, () => { }));
            Assert.Throws<ArgumentNullException>(() => new DictionaryInstaller(new FolderDictionary(_bundleFolder), null, () => { }));
            Assert.Throws<ArgumentNullException>(() => new FolderDictionary(null));
        }

        [Test]
        public void Result_IsNullBeforeRun()
        {
            Assert.That(NewInstaller().Result, Is.Null);
        }

        // ───────────── 에디터 (§9.5) ─────────────

        [Test]
        public void ResolveInEditor_ReturnsBundledPathWithoutCopying()
        {
            var streamingAssets = Path.Combine(_root, "StreamingAssets");
            var dictFolder = Path.Combine(streamingAssets, DictionaryPaths.FolderName);
            Directory.CreateDirectory(dictFolder);
            var db = MakeWordChainDb(4096, 10);
            File.WriteAllBytes(Path.Combine(dictFolder, DbFile), db);
            File.WriteAllText(Path.Combine(dictFolder, DictionaryPaths.ManifestFileName), ManifestJson(DbFile, db.Length, Sha256Hex(db)));

            var result = DictionaryInstaller.ResolveInEditor(streamingAssets);

            Assert.That(result.Succeeded, Is.True, result.Detail);
            Assert.That(result.Copied, Is.False);
            Assert.That(result.DbPath, Is.EqualTo(Path.GetFullPath(Path.Combine(dictFolder, DbFile))));
            Assert.That(Path.IsPathRooted(result.DbPath), Is.True, "§1.4: 절대 경로");
        }

        [Test]
        public void ResolveInEditor_MissingManifest_Fails()
        {
            var result = DictionaryInstaller.ResolveInEditor(Path.Combine(_root, "NoStreamingAssets"));

            Assert.That(result.Failure, Is.EqualTo(DictionaryInstallFailure.BundleManifestUnreadable));
        }

        [Test]
        public void ResolveInEditor_MissingDb_Fails()
        {
            var streamingAssets = Path.Combine(_root, "StreamingAssets");
            var dictFolder = Path.Combine(streamingAssets, DictionaryPaths.FolderName);
            Directory.CreateDirectory(dictFolder);
            File.WriteAllText(Path.Combine(dictFolder, DictionaryPaths.ManifestFileName), ManifestJson(DbFile, 4096, new string('b', 64)));

            var result = DictionaryInstaller.ResolveInEditor(streamingAssets);

            Assert.That(result.Succeeded, Is.False);
            Assert.That(result.Failure, Is.EqualTo(DictionaryInstallFailure.CopyFailed));
        }

        // ───────────── 머리말 검사 (§9.4) ─────────────

        [Test]
        public void ApplicationId_IsWCDB()
        {
            Assert.That(DictionaryInstaller.WordChainApplicationId, Is.EqualTo(0x57434442u));
            Assert.That(Encoding.ASCII.GetString(new byte[] { 0x57, 0x43, 0x44, 0x42 }), Is.EqualTo("WCDB"));
        }

        [Test]
        public void HasWordChainHeader_Cases()
        {
            var good = Path.Combine(_root, "good.sqlite");
            var otherApp = Path.Combine(_root, "other.sqlite");
            var notSqlite = Path.Combine(_root, "text.sqlite");
            var tooShort = Path.Combine(_root, "short.sqlite");
            File.WriteAllBytes(good, MakeWordChainDb(100, 0));
            File.WriteAllBytes(otherApp, MakeSqliteDb(4096, 0));
            var text = new byte[4096];
            Encoding.ASCII.GetBytes("this is not sqlite").CopyTo(text, 0);
            text[68] = 0x57;
            text[69] = 0x43;
            text[70] = 0x44;
            text[71] = 0x42;
            File.WriteAllBytes(notSqlite, text);
            File.WriteAllBytes(tooShort, new byte[99]);

            Assert.That(DictionaryInstaller.HasWordChainHeader(good), Is.True);
            Assert.That(DictionaryInstaller.HasWordChainHeader(otherApp), Is.False);
            Assert.That(DictionaryInstaller.HasWordChainHeader(notSqlite), Is.False);
            Assert.That(DictionaryInstaller.HasWordChainHeader(tooShort), Is.False);
        }

        [Test]
        public void DeviceFolder_IsPersistentDataPathSlashDict()
        {
            // §9.1: persistentDataPath/dict/
            Assert.That(DictionaryPaths.DeviceFolder("/data/user/0/app/files"), Is.EqualTo(Path.Combine("/data/user/0/app/files", "dict")));
            Assert.That(DictionaryPaths.FolderName, Is.EqualTo("dict"));
            Assert.That(DictionaryPaths.ManifestFileName, Is.EqualTo("manifest.json"));
        }

        // ───────────── 도우미 ─────────────

        private string BundleManifestPath => Path.Combine(_bundleFolder, DictionaryPaths.ManifestFileName);

        private string DeviceManifestPath => Path.Combine(_deviceFolder, DictionaryPaths.ManifestFileName);

        private DictionaryInstaller NewInstaller()
        {
            return new DictionaryInstaller(new FolderDictionary(_bundleFolder), _deviceFolder, () => _closeCalls++);
        }

        /// <summary>번들 폴더에 DB와 그에 맞는 manifest를 쓴다.</summary>
        private byte[] WriteBundle(byte[] db)
        {
            File.WriteAllBytes(Path.Combine(_bundleFolder, DbFile), db);
            File.WriteAllText(BundleManifestPath, ManifestJson(DbFile, db.Length, Sha256Hex(db)), new UTF8Encoding(false));
            return db;
        }

        private void AssertNoTempFiles()
        {
            if (!Directory.Exists(_deviceFolder))
            {
                return;
            }

            Assert.That(Directory.GetFiles(_deviceFolder, "*.tmp"), Is.Empty);
        }

        internal static string ManifestJson(string file, long bytes, string sha256)
        {
            // dict-builder의 manifest에서 브리지가 쓰는 세 값(§9.1)과, 무시돼야 할 다른 필드 하나
            return "{\"builder\":\"test\",\"db\":{\"bytes\":" + bytes + ",\"file\":\"" + file + "\",\"sha256\":\"" + sha256 + "\"}}";
        }

        internal static byte[] MakeWordChainDb(int size, byte fill)
        {
            return MakeSqliteDb(size, DictionaryInstaller.WordChainApplicationId, fill);
        }

        internal static byte[] MakeSqliteDb(int size, uint applicationId, byte fill = 0)
        {
            var bytes = new byte[size];
            for (var i = 100; i < size; i++)
            {
                bytes[i] = (byte)(fill + i);
            }

            Encoding.ASCII.GetBytes("SQLite format 3\0").CopyTo(bytes, 0);
            bytes[68] = (byte)(applicationId >> 24);
            bytes[69] = (byte)(applicationId >> 16);
            bytes[70] = (byte)(applicationId >> 8);
            bytes[71] = (byte)applicationId;
            return bytes;
        }

        internal static string Sha256Hex(byte[] data)
        {
            using (var sha = SHA256.Create())
            {
                var hex = new StringBuilder(64);
                foreach (var b in sha.ComputeHash(data))
                {
                    hex.Append(b.ToString("x2"));
                }

                return hex.ToString();
            }
        }

        private static void Drain(IEnumerator routine)
        {
            var guard = 0;
            while (routine.MoveNext())
            {
                if (++guard > 100000)
                {
                    Assert.Fail("coroutine did not finish");
                }
            }
        }

        /// <summary>DB의 절반을 쓰고 멈춘다(그 뒤로는 테스트가 코루틴을 버린다 — 프로세스 종료 흉내).</summary>
        private sealed class HalfWrittenThenStopBundle : IBundledDictionary
        {
            private readonly FolderDictionary _inner;
            private readonly string _folder;

            public HalfWrittenThenStopBundle(string folder)
            {
                _inner = new FolderDictionary(folder);
                _folder = folder;
                ReachedStop = false;
            }

            public static bool ReachedStop { get; private set; }

            public IEnumerator ReadManifest(BundleReadResult result)
            {
                return _inner.ReadManifest(result);
            }

            public IEnumerator CopyDatabase(string dbFile, string destinationPath, Action<float> progress, BundleReadResult result)
            {
                var all = File.ReadAllBytes(Path.Combine(_folder, dbFile));
                using (var s = new FileStream(destinationPath, FileMode.Create, FileAccess.Write))
                {
                    s.Write(all, 0, all.Length / 2);
                }

                ReachedStop = true;
                yield return null;

                // 여기에 닿으면 테스트가 코루틴을 버리지 않은 것이다.
                result.SetFailure("should have been interrupted");
            }
        }

        /// <summary>일부를 쓰다가 실패를 알린다(저장 공간 부족 흉내).</summary>
        private sealed class FailingCopyBundle : IBundledDictionary
        {
            private readonly FolderDictionary _inner;

            public FailingCopyBundle(string folder)
            {
                _inner = new FolderDictionary(folder);
            }

            public IEnumerator ReadManifest(BundleReadResult result)
            {
                return _inner.ReadManifest(result);
            }

            public IEnumerator CopyDatabase(string dbFile, string destinationPath, Action<float> progress, BundleReadResult result)
            {
                File.WriteAllBytes(destinationPath, new byte[] { 1, 2, 3, 4 });
                result.SetFailure("disk full (simulated)");
                yield break;
            }
        }
    }
}
