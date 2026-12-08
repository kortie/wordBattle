// 앱에 INTERNET 권한이 들어가지 않게 한다 (CLAUDE.md R6·§2.1-6: 오프라인, 런타임 네트워크 호출 없음).
//
// 왜 필요한가:
//   Bridge는 APK 안의 StreamingAssets(jar:file://)를 읽으려고 UnityWebRequest를 쓴다(docs/ffi-contract.md §9).
//   Unity의 Android 빌드는 스크립트가 네트워크 API(UnityEngine.Networking.UnityWebRequest, UnityEngine.Ping,
//   System.Net.Sockets, System.Net.WebRequest 등)를 참조하면 "Internet Access = Auto"여도
//   android.permission.INTERNET을 manifest에 넣는다. PlayerSettings.Android.forceInternetPermission = false 만으로는 막지 못한다.
//   APK 안의 파일을 읽는 데는 이 권한이 필요 없다.
//
// 하는 일 (Gradle 프로젝트가 만들어진 직후, Gradle이 돌기 전):
//   1. unityLibrary와 launcher의 AndroidManifest.xml에서 INTERNET 선언을 지운다.
//   2. launcher manifest에 <uses-permission android:name="android.permission.INTERNET" tools:node="remove"/>를 넣어
//      라이브러리(.aar)에서 병합돼 들어오는 선언도 지우게 한다.
//   3. manifest를 찾지 못하거나 고치지 못하면 빌드를 실패시킨다(권한이 든 APK가 조용히 나오지 않게).
//
// Development Build에서는 건드리지 않는다. 프로파일러·스크립트 디버거가 소켓을 쓰기 때문이다(경고만 남긴다).
// 배포용 APK는 반드시 Development Build를 끄고 만들고, `aapt dump permissions`로 확인한다(scripts/check-apk-permissions.sh).
using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build;
using UnityEngine;

namespace WordChainBattle.Bridge.Editor
{
    internal sealed class OfflineManifestPostprocessor : IPostGenerateGradleAndroidProject
    {
        private const string InternetPermission = "android.permission.INTERNET";
        private const string ManifestRelativePath = "src/main/AndroidManifest.xml";

        // 다른 후처리기가 권한을 다시 넣지 못하도록 가장 나중에 돈다.
        public int callbackOrder => int.MaxValue;

        /// <param name="path">Unity가 넘기는 unityLibrary 모듈 폴더.</param>
        public void OnPostGenerateGradleAndroidProject(string path)
        {
            if (EditorUserBuildSettings.development)
            {
                Debug.LogWarning("[WordChain] Development Build: INTERNET permission is left as is. Do not ship this APK.");
                return;
            }

            var libraryManifest = Path.Combine(path, ManifestRelativePath);
            var libraryDir = Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            var projectDir = Path.GetDirectoryName(libraryDir);
            if (string.IsNullOrEmpty(projectDir))
            {
                throw new BuildFailedException("[WordChain] cannot locate the Gradle project root from: " + path);
            }

            var launcherManifest = Path.Combine(Path.Combine(projectDir, "launcher"), ManifestRelativePath);

            var removed = Rewrite(libraryManifest, false) + Rewrite(launcherManifest, true);
            Debug.Log("[WordChain] offline manifest: removed " + removed + " INTERNET declaration(s), remove marker added to launcher manifest");
        }

        private static int Rewrite(string manifestPath, bool addRemoveMarker)
        {
            if (!File.Exists(manifestPath))
            {
                throw new BuildFailedException("[WordChain] AndroidManifest.xml not found: " + manifestPath
                    + " (cannot guarantee that the INTERNET permission is absent)");
            }

            try
            {
                var original = File.ReadAllText(manifestPath, Encoding.UTF8);
                var rewritten = AndroidManifestPermissionStripper.Strip(original, InternetPermission, addRemoveMarker, out var removed);
                if (AndroidManifestPermissionStripper.Declares(rewritten, InternetPermission))
                {
                    throw new InvalidOperationException("INTERNET declaration is still present");
                }

                File.WriteAllText(manifestPath, rewritten, new UTF8Encoding(false));
                return removed;
            }
            catch (BuildFailedException)
            {
                throw;
            }
            catch (Exception e)
            {
                throw new BuildFailedException("[WordChain] failed to strip the INTERNET permission from " + manifestPath + ": " + e.Message);
            }
        }
    }
}
