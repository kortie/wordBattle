// §9.2의 1번(R6 — 런타임 네트워크 호출 없음): UnityWebRequest는 StreamingAssets 아래의 APK 내부 주소만 읽는다.
// "http(s) 주소를 넘기면 읽지 않고 실패하는지"(§11 "사전 복사")와 manifest 읽기 규칙(§9.1).
// 여기의 테스트는 네트워크 요청을 만들지 않는다: 주소가 허용 범위 밖이면 요청을 만들기 전에 끝나야 한다.
using System.Collections;
using System.IO;
using NUnit.Framework;

namespace WordChainBattle.Bridge.Tests
{
    [TestFixture]
    public sealed class BundledAssetUrlTests
    {
        private const string ManifestRelative = "dict/manifest.json";

        // ───────────── 허용되는 뿌리 ─────────────

        [Test]
        public void AndroidJarUrl_IsAllowed()
        {
            const string root = "jar:file:///data/app/com.example-1/base.apk!/assets";

            Assert.That(BundledAssetUrl.TryCreate(root, ManifestRelative, out var url, out var error), Is.True, error);
            Assert.That(url, Is.EqualTo(root + "/dict/manifest.json"));
            Assert.That(error, Is.Null);
        }

        [Test]
        public void LocalAbsoluteFolder_BecomesFileUrl()
        {
            var root = Path.Combine(Path.GetTempPath(), "StreamingAssets");

            Assert.That(BundledAssetUrl.TryCreate(root, ManifestRelative, out var url, out var error), Is.True, error);
            Assert.That(url, Does.StartWith("file://"));
            Assert.That(url, Does.EndWith("/dict/manifest.json"));
        }

        [Test]
        public void TrailingSlashOnRoot_IsNotDoubled()
        {
            Assert.That(BundledAssetUrl.TryCreate("jar:file:///x/base.apk!/assets/", ManifestRelative, out var url, out _), Is.True);
            Assert.That(url, Is.EqualTo("jar:file:///x/base.apk!/assets/dict/manifest.json"));
        }

        // ───────────── 거부되는 뿌리: 기기 밖을 가리키는 주소 ─────────────

        [TestCase("http://example.com/assets", TestName = "Root_http")]
        [TestCase("https://example.com/assets", TestName = "Root_https")]
        [TestCase("HTTPS://example.com/assets", TestName = "Root_HTTPS_upper")]
        [TestCase("ftp://example.com/assets", TestName = "Root_ftp")]
        [TestCase("content://com.example/assets", TestName = "Root_content")]
        [TestCase("jar:http://example.com/a.apk!/assets", TestName = "Root_jar_http")]
        [TestCase("relative/StreamingAssets", TestName = "Root_relative_path")]
        [TestCase("", TestName = "Root_empty")]
        [TestCase(null, TestName = "Root_null")]
        public void NonDeviceRoot_IsRejected(string root)
        {
            Assert.That(BundledAssetUrl.TryCreate(root, ManifestRelative, out var url, out var error), Is.False);
            Assert.That(url, Is.Null);
            Assert.That(error, Is.Not.Null.And.Not.Empty);
        }

        // ───────────── 거부되는 상대 경로: StreamingAssets 밖으로 나가는 것 ─────────────

        [TestCase("../secret", TestName = "Rel_parent")]
        [TestCase("dict/../../secret", TestName = "Rel_nested_parent")]
        [TestCase("./dict/manifest.json", TestName = "Rel_dot")]
        [TestCase("/etc/passwd", TestName = "Rel_absolute")]
        [TestCase("dict\\manifest.json", TestName = "Rel_backslash")]
        [TestCase("dict//manifest.json", TestName = "Rel_empty_segment")]
        [TestCase("https://example.com/x", TestName = "Rel_url")]
        [TestCase("dict/manifest.json?x=1", TestName = "Rel_query")]
        [TestCase("dict/manifest.json#x", TestName = "Rel_fragment")]
        [TestCase("dict/%2e%2e/x", TestName = "Rel_percent")]
        [TestCase("", TestName = "Rel_empty")]
        [TestCase(null, TestName = "Rel_null")]
        public void UnsafeRelativePath_IsRejected(string relative)
        {
            Assert.That(BundledAssetUrl.TryCreate("jar:file:///x/base.apk!/assets", relative, out var url, out _), Is.False);
            Assert.That(url, Is.Null);
        }

        // ───────────── StreamingAssetsDictionary / DictionaryInstaller.ForAndroid는 http(s)를 읽지 않는다 ─────────────

        [TestCase("http://example.com/assets")]
        [TestCase("https://example.com/assets")]
        public void StreamingAssetsDictionary_ReadManifest_HttpRoot_FailsWithoutRequest(string root)
        {
            var bundle = new StreamingAssetsDictionary(root);
            var result = new BundleReadResult();

            var steps = CountSteps(bundle.ReadManifest(result));

            // 기다리는 지점이 하나도 없어야 한다 = 요청을 보내지 않았다
            Assert.That(steps, Is.EqualTo(0));
            Assert.That(result.Done, Is.True);
            Assert.That(result.Succeeded, Is.False);
            Assert.That(result.Text, Is.Null);
        }

        [TestCase("http://example.com/assets")]
        [TestCase("https://example.com/assets")]
        public void StreamingAssetsDictionary_CopyDatabase_HttpRoot_FailsWithoutRequest(string root)
        {
            var bundle = new StreamingAssetsDictionary(root);
            var result = new BundleReadResult();
            var destination = Path.Combine(Path.GetTempPath(), "wc-should-not-exist-" + System.Guid.NewGuid().ToString("N"));

            var steps = CountSteps(bundle.CopyDatabase("words.sqlite", destination, null, result));

            Assert.That(steps, Is.EqualTo(0));
            Assert.That(result.Succeeded, Is.False);
            Assert.That(File.Exists(destination), Is.False);
        }

        [TestCase("http://example.com/assets")]
        [TestCase("https://example.com/assets")]
        public void ForAndroid_HttpRoot_FailsBeforeTouchingDevice(string root)
        {
            var persistent = Path.Combine(Path.GetTempPath(), "wc-dict-http-" + System.Guid.NewGuid().ToString("N"));
            var closed = 0;
            try
            {
                var installer = DictionaryInstaller.ForAndroid(root, persistent, () => closed++);

                var steps = CountSteps(installer.Run());

                Assert.That(steps, Is.EqualTo(0));
                Assert.That(installer.Result, Is.Not.Null);
                Assert.That(installer.Result.Succeeded, Is.False);
                Assert.That(installer.Result.Failure, Is.EqualTo(DictionaryInstallFailure.BundleManifestUnreadable));
                Assert.That(closed, Is.EqualTo(0));
                Assert.That(Directory.Exists(persistent), Is.False);
            }
            finally
            {
                if (Directory.Exists(persistent))
                {
                    Directory.Delete(persistent, true);
                }
            }
        }

        // ───────────── manifest 읽기 (§9.1: db.file, db.bytes, db.sha256) ─────────────

        [Test]
        public void Manifest_ValidValues_AreRead()
        {
            var sha = new string('c', 64);
            var text = DictionaryInstallerTests.ManifestJson("words.sqlite", 14340096, sha);

            Assert.That(DictionaryManifest.TryParse(text, out var m), Is.True);
            Assert.That(m.DbFile, Is.EqualTo("words.sqlite"));
            Assert.That(m.DbBytes, Is.EqualTo(14340096L));
            Assert.That(m.DbSha256, Is.EqualTo(sha));
            Assert.That(m.RawText, Is.EqualTo(text));
        }

        [Test]
        public void Manifest_UnknownFieldsAndDateLikeValues_AreIgnored()
        {
            // dict-builder의 실제 manifest에는 build_time_utc 등 다른 필드가 있다
            var text = "{\"build_time_utc\":\"2026-12-04T07:27:35Z\",\"counts\":{\"rows\":1},\"db\":{\"bytes\":10,\"file\":\"words.sqlite\",\"sha256\":\""
                + new string('d', 64) + "\"}}";

            Assert.That(DictionaryManifest.TryParse(text, out var m), Is.True);
            Assert.That(m.RawText, Is.EqualTo(text), "기기 쪽 manifest는 원문을 그대로 쓴다");
        }

        [TestCase(null, TestName = "Manifest_null")]
        [TestCase("", TestName = "Manifest_empty")]
        [TestCase("{not json", TestName = "Manifest_not_json")]
        [TestCase("[]", TestName = "Manifest_array")]
        [TestCase("{}", TestName = "Manifest_no_db")]
        [TestCase("{\"db\":{\"bytes\":10,\"sha256\":\"dddddddddddddddddddddddddddddddddddddddddddddddddddddddddddddddd\"}}", TestName = "Manifest_no_file")]
        [TestCase("{\"db\":{\"file\":\"words.sqlite\",\"sha256\":\"dddddddddddddddddddddddddddddddddddddddddddddddddddddddddddddddd\"}}", TestName = "Manifest_no_bytes")]
        [TestCase("{\"db\":{\"file\":\"words.sqlite\",\"bytes\":10}}", TestName = "Manifest_no_sha")]
        [TestCase("{\"db\":{\"file\":\"words.sqlite\",\"bytes\":\"10\",\"sha256\":\"dddddddddddddddddddddddddddddddddddddddddddddddddddddddddddddddd\"}}", TestName = "Manifest_bytes_string")]
        [TestCase("{\"db\":{\"file\":\"words.sqlite\",\"bytes\":0,\"sha256\":\"dddddddddddddddddddddddddddddddddddddddddddddddddddddddddddddddd\"}}", TestName = "Manifest_bytes_zero")]
        [TestCase("{\"db\":{\"file\":\"words.sqlite\",\"bytes\":-5,\"sha256\":\"dddddddddddddddddddddddddddddddddddddddddddddddddddddddddddddddd\"}}", TestName = "Manifest_bytes_negative")]
        [TestCase("{\"db\":{\"file\":\"words.sqlite\",\"bytes\":10,\"sha256\":\"ddd\"}}", TestName = "Manifest_sha_short")]
        [TestCase("{\"db\":{\"file\":\"words.sqlite\",\"bytes\":10,\"sha256\":\"zzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzz\"}}", TestName = "Manifest_sha_not_hex")]
        [TestCase("{\"db\":{\"file\":\"dict/words.sqlite\",\"bytes\":10,\"sha256\":\"dddddddddddddddddddddddddddddddddddddddddddddddddddddddddddddddd\"}}", TestName = "Manifest_file_with_slash")]
        [TestCase("{\"db\":{\"file\":\"..\",\"bytes\":10,\"sha256\":\"dddddddddddddddddddddddddddddddddddddddddddddddddddddddddddddddd\"}}", TestName = "Manifest_file_dotdot")]
        [TestCase("{\"db\":{\"file\":\"C:words.sqlite\",\"bytes\":10,\"sha256\":\"dddddddddddddddddddddddddddddddddddddddddddddddddddddddddddddddd\"}}", TestName = "Manifest_file_colon")]
        public void Manifest_Invalid_IsRejected(string text)
        {
            Assert.That(DictionaryManifest.TryParse(text, out var m), Is.False);
            Assert.That(m, Is.Null);
        }

        private static int CountSteps(IEnumerator routine)
        {
            var steps = 0;
            while (routine.MoveNext())
            {
                steps++;
                if (steps > 1000)
                {
                    Assert.Fail("coroutine did not finish");
                }
            }

            return steps;
        }
    }
}
