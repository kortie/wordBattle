// 네이티브 플러그인의 가져오기 설정을 가져올 때마다 적용한다 (docs/ffi-contract.md §10, ADR-0023).
//
// .so와 그 .meta는 커밋하지 않는다. 그래서 가져오기 설정(대상 플랫폼·CPU, 에디터 전용 여부)이 저장소에 남지 않는다.
// Android용과 에디터용의 파일 이름이 같으므로(libwordchain_ffi.so) 설정이 겹치지 않게 여기서 고정한다.
//
//   Assets/Plugins/Android/libs/arm64-v8a/libwordchain_ffi.so → Android ARM64 전용
//   Assets/Plugins/Editor/<호스트>/libwordchain_ffi.so        → 에디터 전용(앱 빌드에 들어가지 않는다)
//
// Plugins/ 아래의 파일은 scripts/build-native.sh 가 만든다. 손으로 고치지 않는다.
using System;
using UnityEditor;

namespace WordChainBattle.Bridge.Editor
{
    internal sealed class WordChainPluginImporter : AssetPostprocessor
    {
        private const string LibraryFile = "/libwordchain_ffi.so";
        private const string AndroidFolder = "Assets/Plugins/Android/libs/arm64-v8a/";
        private const string EditorFolder = "Assets/Plugins/Editor/";

        private void OnPreprocessAsset()
        {
            if (!assetPath.EndsWith(LibraryFile, StringComparison.Ordinal))
            {
                return;
            }

            if (!(assetImporter is PluginImporter plugin))
            {
                return;
            }

            if (assetPath.StartsWith(AndroidFolder, StringComparison.Ordinal))
            {
                plugin.SetCompatibleWithAnyPlatform(false);
                plugin.SetCompatibleWithEditor(false);
                plugin.SetCompatibleWithPlatform(BuildTarget.Android, true);
                plugin.SetPlatformData(BuildTarget.Android, "CPU", "ARM64");
            }
            else if (assetPath.StartsWith(EditorFolder, StringComparison.Ordinal))
            {
                plugin.SetCompatibleWithAnyPlatform(false);
                plugin.SetCompatibleWithPlatform(BuildTarget.Android, false);
                plugin.SetCompatibleWithEditor(true);
                plugin.SetEditorData("OS", "Linux");
                plugin.SetEditorData("CPU", "x86_64");
            }
        }

        /// <summary>설정이 어긋나 보일 때 두 라이브러리를 다시 가져온다.</summary>
        [MenuItem("WordChain/Reimport Native Plugins")]
        private static void Reimport()
        {
            foreach (var guid in AssetDatabase.FindAssets("libwordchain_ffi", new[] { "Assets/Plugins" }))
            {
                AssetDatabase.ImportAsset(AssetDatabase.GUIDToAssetPath(guid), ImportAssetOptions.ForceUpdate);
            }
        }
    }
}
