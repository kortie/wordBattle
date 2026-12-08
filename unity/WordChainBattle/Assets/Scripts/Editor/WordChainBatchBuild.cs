// batchmode 빌드 진입점 (에디터를 띄우지 않고 기기 테스트용 APK를 만든다).
//
//   1단계 준비: Unity -batchmode -quit -projectPath unity/WordChainBattle -executeMethod WordChainBattle.EditorTools.WordChainBatchBuild.Prepare
//       TMP Essential Resources 가져오기 → 한글 글꼴 에셋(Dynamic) 만들기 → 꾸밈 글꼴(원주체) 정적 에셋 만들기 → 프로젝트 설정 → 장면 만들기
//   2단계 빌드: ... -executeMethod WordChainBattle.EditorTools.WordChainBatchBuild.BuildAndroid
//       Builds/wordchain.apk (배포용 설정, Development Build 끔 — 인터넷 권한 제거 후처리가 동작하는 조건)
//
// 입력 방식(Active Input Handling)을 바꾸면 에디터를 다시 켜야 적용되므로 두 단계를 따로 실행한다.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using WordChainBattle.Game;

namespace WordChainBattle.EditorTools
{
    public static class WordChainBatchBuild
    {
        private const string SourceFontPath = "Assets/Fonts/NotoSansKR/NotoSansKR-Regular.otf";
        private const string FontAssetPath = "Assets/Resources/Fonts/NotoSansKR SDF.asset";

        /// <summary>꾸밈 글꼴(원주체) 정적 에셋. 저장소에 넣지 않는다(.gitignore — 라이선스 문서 확보 전, ADR-0038 §4).</summary>
        public const string DisplayFontAssetPath = "Assets/Resources/Fonts/Wonju SDF.asset";
        private const string TmpEssentialsCheck = "Assets/TextMesh Pro/Resources/TMP Settings.asset";
        private const string ApplicationId = "com.example.wordchainbattle";
        private const string ApkPath = "Builds/wordchain.apk";

        public static void Prepare()
        {
            try
            {
                ImportTmpEssentials();
                CreateKoreanFontAsset();
                CreateDisplayFontAsset();
                PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, ApplicationId);
                WordChainMenu.ApplyProjectSettings();
                WordChainMenu.BuildScenes();
                AssetDatabase.SaveAssets();
                Debug.Log("[WordChain] batch prepare done");
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }

        public static void BuildAndroid()
        {
            try
            {
                if (!File.Exists(FontAssetPath))
                {
                    throw new InvalidOperationException("글꼴 에셋이 없습니다. Prepare를 먼저 실행하세요: " + FontAssetPath);
                }

                var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
                if (scenes.Length == 0)
                {
                    throw new InvalidOperationException("Build Settings에 장면이 없습니다. Prepare를 먼저 실행하세요.");
                }

                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
                EditorUserBuildSettings.development = false;
                EditorUserBuildSettings.buildAppBundle = false;
                Directory.CreateDirectory(Path.GetDirectoryName(ApkPath) ?? ".");

                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = scenes,
                    locationPathName = ApkPath,
                    target = BuildTarget.Android,
                    options = BuildOptions.None,
                });

                Debug.Log("[WordChain] build result: " + report.summary.result + ", size " + report.summary.totalSize + " B, " + report.summary.totalErrors + " error(s)");
                if (report.summary.result != BuildResult.Succeeded)
                {
                    EditorApplication.Exit(1);
                }
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }

        private static void ImportTmpEssentials()
        {
            if (File.Exists(TmpEssentialsCheck))
            {
                return;
            }

            var package = Path.GetFullPath("Packages/com.unity.ugui/Package Resources/TMP Essential Resources.unitypackage");
            if (!File.Exists(package))
            {
                throw new FileNotFoundException("TMP Essential Resources 패키지를 찾지 못했습니다", package);
            }

            AssetDatabase.ImportPackage(package, false);
            AssetDatabase.Refresh();
            Debug.Log("[WordChain] TMP Essential Resources imported");
        }

        private static void CreateKoreanFontAsset()
        {
            if (File.Exists(FontAssetPath))
            {
                return;
            }

            var font = AssetDatabase.LoadAssetAtPath<Font>(SourceFontPath);
            if (font == null)
            {
                throw new FileNotFoundException("원본 글꼴이 없습니다", SourceFontPath);
            }

            // 한글 11,172자를 미리 굽지 않고 쓰일 때 채운다(Dynamic). 여러 장 아틀라스 허용.
            var asset = TMP_FontAsset.CreateFontAsset(font, 90, 9, GlyphRenderMode.SDFAA, 2048, 2048, AtlasPopulationMode.Dynamic, true);
            if (asset == null)
            {
                throw new InvalidOperationException("TMP 글꼴 에셋을 만들지 못했습니다");
            }

            asset.name = Path.GetFileNameWithoutExtension(FontAssetPath);
            Directory.CreateDirectory(Path.GetDirectoryName(FontAssetPath) ?? ".");
            AssetDatabase.CreateAsset(asset, FontAssetPath);

            // 아틀라스 텍스처와 머티리얼을 같은 파일 안에 넣어야 다시 열었을 때 남아 있다.
            foreach (var texture in asset.atlasTextures)
            {
                texture.name = asset.name + " Atlas";
                AssetDatabase.AddObjectToAsset(texture, asset);
            }

            asset.material.name = asset.name + " Material";
            AssetDatabase.AddObjectToAsset(asset.material, asset);
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            Debug.Log("[WordChain] font asset created: " + FontAssetPath);
        }

        /// <summary>
        /// 원주체에서 TMP 정적(Static) 글꼴 에셋을 만든다(제안 ADR-0038 §2).
        /// 넣는 글자 = GameText.DisplayStrings의 글자 ∩ 외곽선 있는 글자 목록. 대체 글꼴 표 첫 칸에 Noto 에셋을 건다.
        /// Dynamic으로 만들지 않는다(외곽선 없는 글자가 빈칸으로 그려진다). 정적이라 원본 TTF를 참조하지 않는다(APK에 들어가지 않게).
        /// 원본이 없으면 건너뛴다 — 화면은 꾸밈 자리를 Noto Bold로 그린다. 글자 집합이 같으면 다시 만들지 않는다.
        /// </summary>
        public static void CreateDisplayFontAsset()
        {
            if (!File.Exists(DisplayFontCharset.SourceFontPath))
            {
                Debug.Log("[WordChain] display font source not found, skipped (display text falls back to Noto Bold): " + DisplayFontCharset.SourceFontPath);
                return;
            }

            if (!File.Exists(DisplayFontCharset.OutlinedListPath))
            {
                throw new FileNotFoundException("외곽선 있는 글자 목록이 없습니다", DisplayFontCharset.OutlinedListPath);
            }

            var outlined = DisplayFontCharset.ParseOutlinedList(File.ReadAllText(DisplayFontCharset.OutlinedListPath));
            var characters = DisplayFontCharset.AtlasCharacters(GameText.DisplayStrings, outlined);
            if (characters.Length == 0)
            {
                throw new InvalidOperationException("꾸밈 글꼴에 넣을 글자가 없습니다(GameText.DisplayStrings)");
            }

            var body = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath);
            if (body == null)
            {
                throw new FileNotFoundException("본문 글꼴 에셋(대체 글꼴)이 없습니다", FontAssetPath);
            }

            var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(DisplayFontAssetPath);
            if (existing != null && SameCharacters(existing, characters) && existing.atlasPopulationMode == AtlasPopulationMode.Static
                && existing.fallbackFontAssetTable != null && existing.fallbackFontAssetTable.Count > 0 && existing.fallbackFontAssetTable[0] == body)
            {
                Debug.Log("[WordChain] display font asset up to date (" + characters.Length + " chars)");
                return;
            }

            if (existing != null)
            {
                AssetDatabase.DeleteAsset(DisplayFontAssetPath);
            }

            var font = AssetDatabase.LoadAssetAtPath<Font>(DisplayFontCharset.SourceFontPath);
            if (font == null)
            {
                throw new FileNotFoundException("원주체를 글꼴로 읽지 못했습니다", DisplayFontCharset.SourceFontPath);
            }

            // 작은 아틀라스부터: 쓰는 글자가 적어 1024²면 충분하다. 다 들어가지 않으면 키운다(최대 2048² — ADR-0038 §5).
            TMP_FontAsset asset = null;
            foreach (var size in new[] { 512, 1024, 2048 })
            {
                asset = TMP_FontAsset.CreateFontAsset(font, 90, 9, GlyphRenderMode.SDFAA, size, size, AtlasPopulationMode.Dynamic, false);
                if (asset == null)
                {
                    throw new InvalidOperationException("원주체 TMP 글꼴 에셋을 만들지 못했습니다");
                }

                if (asset.TryAddCharacters(characters, out var missing) && string.IsNullOrEmpty(missing))
                {
                    break;
                }

                if (size == 2048)
                {
                    throw new InvalidOperationException("꾸밈 글꼴 글자가 2048² 아틀라스에 다 들어가지 않습니다. 빠진 글자 수: " + (missing ?? string.Empty).Length);
                }

                UnityEngine.Object.DestroyImmediate(asset.material);
                UnityEngine.Object.DestroyImmediate(asset);
                asset = null;
            }

            asset.atlasPopulationMode = AtlasPopulationMode.Static; // 원본 글꼴 참조를 끊는다(에디터에서 sourceFontFile = null)
            asset.fallbackFontAssetTable = new List<TMP_FontAsset> { body };
            asset.name = Path.GetFileNameWithoutExtension(DisplayFontAssetPath);
            Directory.CreateDirectory(Path.GetDirectoryName(DisplayFontAssetPath) ?? ".");
            AssetDatabase.CreateAsset(asset, DisplayFontAssetPath);
            foreach (var texture in asset.atlasTextures)
            {
                texture.name = asset.name + " Atlas";
                AssetDatabase.AddObjectToAsset(texture, asset);
            }

            asset.material.name = asset.name + " Material";
            AssetDatabase.AddObjectToAsset(asset.material, asset);
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            Debug.Log("[WordChain] display font asset created: " + DisplayFontAssetPath + " (" + characters.Length + " chars, atlas " +
                      asset.atlasWidth + "x" + asset.atlasHeight + ")");
        }

        private static bool SameCharacters(TMP_FontAsset asset, string characters)
        {
            var have = new HashSet<uint>(asset.characterTable.Select(c => c.unicode));
            var want = new HashSet<uint>(DisplayFontCharset.CodePoints(characters).Select(cp => (uint)cp));
            return have.SetEquals(want);
        }
    }
}
