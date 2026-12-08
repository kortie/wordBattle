// 앱에 번들된 사전(StreamingAssets/dict/)을 읽는 방법 (docs/ffi-contract.md §9.1, §9.2).
//
// UnityWebRequest는 Application.streamingAssetsPath 아래의 APK 내부 주소를 읽는 데만 쓴다.
// http://·https:// 주소는 금지다(런타임 네트워크 호출 없음 — R6). 주소 검사는 BundledAssetUrl이 한다.
using System;
using System.Collections;
using System.IO;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine.Networking;

namespace WordChainBattle.Bridge
{
    /// <summary>번들·기기 쪽 파일 이름(§9.1).</summary>
    public static class DictionaryPaths
    {
        /// <summary>StreamingAssets와 persistentDataPath 아래의 사전 폴더 이름.</summary>
        public const string FolderName = "dict";

        public const string ManifestFileName = "manifest.json";

        /// <summary>기기 쪽 사전 폴더(<c>persistentDataPath/dict</c>).</summary>
        public static string DeviceFolder(string persistentDataPath)
        {
            return Path.Combine(persistentDataPath, FolderName);
        }
    }

    /// <summary><c>manifest.json</c>에서 브리지가 쓰는 값 세 개(§9.1).</summary>
    public sealed class DictionaryManifest
    {
        private DictionaryManifest(string rawText, string dbFile, long dbBytes, string dbSha256)
        {
            RawText = rawText;
            DbFile = dbFile;
            DbBytes = dbBytes;
            DbSha256 = dbSha256;
        }

        /// <summary>읽은 원문. 기기 쪽 manifest는 이 원문을 그대로 쓴다.</summary>
        public string RawText { get; }

        /// <summary>사전 DB의 파일 이름(<c>db.file</c>). 폴더 구분자가 없는 이름이다.</summary>
        public string DbFile { get; }

        /// <summary>바이트 수(<c>db.bytes</c>).</summary>
        public long DbBytes { get; }

        /// <summary>SHA-256, 소문자 16진수 64자(<c>db.sha256</c>).</summary>
        public string DbSha256 { get; }

        /// <summary>읽는다. 필요한 값이 없거나 형이 다르면 <c>false</c>.</summary>
        public static bool TryParse(string text, out DictionaryManifest manifest)
        {
            manifest = null;
            if (string.IsNullOrEmpty(text))
            {
                return false;
            }

            try
            {
                JToken root;
                using (var reader = new JsonTextReader(new StringReader(text)))
                {
                    reader.DateParseHandling = DateParseHandling.None;
                    root = JToken.ReadFrom(reader);
                }

                var db = (root as JObject)?["db"] as JObject;
                var file = db?["file"];
                var bytes = db?["bytes"];
                var sha = db?["sha256"];
                if (file == null || file.Type != JTokenType.String
                    || bytes == null || bytes.Type != JTokenType.Integer || !(((JValue)bytes).Value is long size)
                    || sha == null || sha.Type != JTokenType.String)
                {
                    return false;
                }

                var name = (string)file;
                var hash = ((string)sha).ToLowerInvariant();
                if (!IsPlainFileName(name) || size <= 0 || !IsSha256Hex(hash))
                {
                    return false;
                }

                manifest = new DictionaryManifest(text, name, size, hash);
                return true;
            }
            catch (JsonException)
            {
                return false;
            }
        }

        private static bool IsPlainFileName(string name)
        {
            return name.Length > 0
                && name != "." && name != ".."
                && name.IndexOfAny(new[] { '/', '\\', ':', '\0' }) < 0;
        }

        private static bool IsSha256Hex(string value)
        {
            if (value.Length != 64)
            {
                return false;
            }

            foreach (var c in value)
            {
                if (!((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f')))
                {
                    return false;
                }
            }

            return true;
        }
    }

    /// <summary>번들 읽기 한 번의 결과. 코루틴이 채운다.</summary>
    public sealed class BundleReadResult
    {
        /// <summary>끝났는가.</summary>
        public bool Done { get; private set; }

        public bool Succeeded { get; private set; }

        /// <summary>읽은 글(글을 읽는 작업일 때).</summary>
        public string Text { get; private set; }

        /// <summary>개발자용 실패 내용. 아이에게 보여 주지 않는다.</summary>
        public string Error { get; private set; }

        public void SetSuccess(string text = null)
        {
            Done = true;
            Succeeded = true;
            Text = text;
        }

        public void SetFailure(string error)
        {
            Done = true;
            Succeeded = false;
            Error = error;
        }
    }

    /// <summary>앱에 번들된 사전 폴더(<c>StreamingAssets/dict/</c>)를 읽는 방법.</summary>
    public interface IBundledDictionary
    {
        /// <summary><c>manifest.json</c>의 글을 읽는다.</summary>
        IEnumerator ReadManifest(BundleReadResult result);

        /// <summary>
        /// 사전 DB를 <paramref name="destinationPath"/>에 <b>파일로 바로</b> 쓴다(전체를 메모리에 올리지 않는다).
        /// </summary>
        IEnumerator CopyDatabase(string dbFile, string destinationPath, Action<float> progress, BundleReadResult result);
    }

    /// <summary>
    /// StreamingAssets 아래의 주소를 만들고 검사한다. <b>http(s)를 비롯해 기기 밖을 가리키는 주소는 만들지 않는다.</b>
    /// </summary>
    public static class BundledAssetUrl
    {
        /// <summary>
        /// <paramref name="streamingAssetsPath"/>(<c>Application.streamingAssetsPath</c>) 아래의 파일 주소를 만든다.
        /// 허용하는 뿌리는 둘뿐이다: Android의 <c>jar:file://…</c>(APK 안)과 실제 폴더 경로(에디터).
        /// </summary>
        public static bool TryCreate(string streamingAssetsPath, string relativePath, out string url, out string error)
        {
            url = null;
            if (string.IsNullOrEmpty(streamingAssetsPath))
            {
                error = "streamingAssetsPath is empty";
                return false;
            }

            if (string.IsNullOrEmpty(relativePath)
                || relativePath.StartsWith("/", StringComparison.Ordinal)
                || relativePath.IndexOfAny(new[] { '\\', ':', '?', '#', '%', '\0' }) >= 0
                || ContainsParentSegment(relativePath))
            {
                error = "relative path is not a plain path inside StreamingAssets";
                return false;
            }

            string root;
            if (streamingAssetsPath.StartsWith("jar:file://", StringComparison.Ordinal))
            {
                root = streamingAssetsPath;
            }
            else if (streamingAssetsPath.StartsWith("file://", StringComparison.Ordinal))
            {
                root = streamingAssetsPath;
            }
            else if (streamingAssetsPath.IndexOf("://", StringComparison.Ordinal) < 0 && Path.IsPathRooted(streamingAssetsPath))
            {
                root = "file://" + streamingAssetsPath.Replace('\\', '/');
            }
            else
            {
                // http://, https://, ftp:// 등. 읽지 않는다.
                error = "only APK-internal (jar:file://) or local file addresses are allowed";
                return false;
            }

            url = root.TrimEnd('/') + "/" + relativePath;
            error = null;
            return true;
        }

        private static bool ContainsParentSegment(string relativePath)
        {
            foreach (var segment in relativePath.Split('/'))
            {
                if (segment == ".." || segment == "." || segment.Length == 0)
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>
    /// Android의 번들(APK 안, <c>jar:file://…</c>)을 <c>UnityWebRequest</c>로 읽는다. 기기 안의 파일 읽기이며 네트워크 호출이 아니다.
    /// </summary>
    public sealed class StreamingAssetsDictionary : IBundledDictionary
    {
        private readonly string _streamingAssetsPath;

        /// <param name="streamingAssetsPath"><c>Application.streamingAssetsPath</c></param>
        public StreamingAssetsDictionary(string streamingAssetsPath)
        {
            _streamingAssetsPath = streamingAssetsPath;
        }

        public IEnumerator ReadManifest(BundleReadResult result)
        {
            var relative = DictionaryPaths.FolderName + "/" + DictionaryPaths.ManifestFileName;
            if (!BundledAssetUrl.TryCreate(_streamingAssetsPath, relative, out var url, out var error))
            {
                // 주소가 허용 범위 밖이면 요청을 만들지도 않는다.
                result.SetFailure(error);
                yield break;
            }

            using (var request = UnityWebRequest.Get(url))
            {
                yield return request.SendWebRequest();
                if (request.result != UnityWebRequest.Result.Success)
                {
                    result.SetFailure("bundled manifest could not be read: " + request.error);
                    yield break;
                }

                result.SetSuccess(Encoding.UTF8.GetString(request.downloadHandler.data));
            }
        }

        public IEnumerator CopyDatabase(string dbFile, string destinationPath, Action<float> progress, BundleReadResult result)
        {
            var relative = DictionaryPaths.FolderName + "/" + dbFile;
            if (!BundledAssetUrl.TryCreate(_streamingAssetsPath, relative, out var url, out var error))
            {
                result.SetFailure(error);
                yield break;
            }

            using (var request = new UnityWebRequest(url, UnityWebRequest.kHttpVerbGET))
            {
                // 받은 내용을 파일에 바로 쓴다. 중간에 실패하면 만든 파일을 지운다.
                request.downloadHandler = new DownloadHandlerFile(destinationPath) { removeFileOnAbort = true };
                var operation = request.SendWebRequest();
                while (!operation.isDone)
                {
                    progress?.Invoke(request.downloadProgress);
                    yield return null;
                }

                if (request.result != UnityWebRequest.Result.Success)
                {
                    result.SetFailure("bundled dictionary could not be copied: " + request.error);
                    yield break;
                }
            }

            progress?.Invoke(1f);
            result.SetSuccess();
        }
    }

    /// <summary>
    /// 실제 폴더에 있는 번들을 읽는다. 에디터(§9.5)와 복사 절차의 EditMode 테스트(임시 폴더)에서 쓴다.
    /// 코루틴은 한 번에 끝난다(기다리는 지점이 없다).
    /// </summary>
    public sealed class FolderDictionary : IBundledDictionary
    {
        private readonly string _folder;

        /// <param name="folder"><c>manifest.json</c>과 사전 DB가 있는 폴더</param>
        public FolderDictionary(string folder)
        {
            _folder = folder ?? throw new ArgumentNullException(nameof(folder));
        }

        public IEnumerator ReadManifest(BundleReadResult result)
        {
            try
            {
                result.SetSuccess(File.ReadAllText(Path.Combine(_folder, DictionaryPaths.ManifestFileName), Encoding.UTF8));
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                result.SetFailure("bundled manifest could not be read: " + e.GetType().Name);
            }

            yield break;
        }

        public IEnumerator CopyDatabase(string dbFile, string destinationPath, Action<float> progress, BundleReadResult result)
        {
            try
            {
                using (var source = new FileStream(Path.Combine(_folder, dbFile), FileMode.Open, FileAccess.Read, FileShare.Read))
                using (var destination = new FileStream(destinationPath, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    source.CopyTo(destination, 1 << 20);
                }

                progress?.Invoke(1f);
                result.SetSuccess();
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                result.SetFailure("bundled dictionary could not be copied: " + e.GetType().Name);
            }

            yield break;
        }
    }
}
