// 에디터 메뉴: 장면 만들기와 프로젝트 설정.
//
// 화면 요소와 탱크 연출은 모두 코드(ScreenBase.Build, TankStage.Create)로 만든다. 그래서 장면에는
// 카메라와 화면 컴포넌트 하나만 있으면 되고, 이 메뉴가 그것을 만든다(장면 파일을 손으로 고치지 않는다).
//
//   Tools/WordChain/Build Scenes           : Assets/Scenes/{Title,Setup,Battle,Result}.unity + Build Settings 순서
//   Tools/WordChain/Apply Project Settings : 세로로 시작 + 가로 허용(ADR-0028), Android IL2CPP arm64(ADR-0015), 인터넷 권한 강제 끔, 입력 = 예전 Input Manager
using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using WordChainBattle.UI;
using WordChainBattle.UI.Screens;
using WordChainBattle.Visual;

namespace WordChainBattle.EditorTools
{
    public static class WordChainMenu
    {
        private const string SceneFolder = "Assets/Scenes";

        [MenuItem("Tools/WordChain/Build Scenes")]
        public static void BuildScenes()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            Directory.CreateDirectory(SceneFolder);

            var entries = new EditorBuildSettingsScene[SceneNames.All.Length];
            for (var i = 0; i < SceneNames.All.Length; i++)
            {
                var name = SceneNames.All[i];
                var path = SceneFolder + "/" + name + ".unity";
                CreateScene(name, path, ScreenTypeOf(name));
                entries[i] = new EditorBuildSettingsScene(path, true);
            }

            EditorBuildSettings.scenes = entries;
            AssetDatabase.Refresh();
            EditorSceneManager.OpenScene(SceneFolder + "/" + SceneNames.Title + ".unity");
            Debug.Log("[WordChain] scenes built: " + string.Join(", ", SceneNames.All));
        }

        /// <summary>
        /// 기기 회전 잠금 따르기(ProjectSettings.asset의 useOSAutorotation). Unity 6000.6의 PlayerSettings에 공개 속성이 없어
        /// 설정 파일을 직렬화 객체로 연다. 못 찾으면 경고만 남긴다(지금 값은 1 — 2026-12-04 확인).
        /// </summary>
        private static void SetOsAutorotation(bool value)
        {
            var assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if (assets == null || assets.Length == 0)
            {
                Debug.LogWarning("[WordChain] ProjectSettings.asset not found (useOSAutorotation unchanged)");
                return;
            }

            var settings = new SerializedObject(assets[0]);
            var property = settings.FindProperty("useOSAutorotation");
            if (property == null)
            {
                Debug.LogWarning("[WordChain] useOSAutorotation not found (unchanged)");
                return;
            }

            property.boolValue = value;
            settings.ApplyModifiedPropertiesWithoutUndo();
        }

        [MenuItem("Tools/WordChain/Apply Project Settings")]
        public static void ApplyProjectSettings()
        {
            PlayerSettings.productName = "끝말잇기 배틀";
            // ADR-0028 §1: 세로로 시작(기본 방향 = 세로), 세로·가로 왼쪽·가로 오른쪽으로 돈다(거꾸로 세로는 없음).
            // 앱이 뜨면 OrientationSetup(UI/AppRoot.cs)이 Screen.orientation = AutoRotation으로 바꾼다.
            // 기기의 회전 잠금을 따른다(useOSAutorotation). 대결 중 회전은 장면을 다시 불러오지 않는다(Unity 액티비티가 configChanges 처리).
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.allowedAutorotateToPortrait = true;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            SetOsAutorotation(true);

            // ADR-0015: arm64-v8a만. 네이티브 라이브러리는 IL2CPP + ARM64.
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;

            // 오프라인 앱: 인터넷 권한을 억지로 넣지 않는다(CLAUDE.md §2.1-6).
            PlayerSettings.Android.forceInternetPermission = false;

            // 한글 줄 바꿈을 띄어쓰기 단위로(단어 중간에서 끊지 않게). 실행 중에도 KoreanFont가 한 번 더 켠다.
            if (TMPro.TMP_Settings.instance != null)
            {
                TMPro.TMP_Settings.useModernHangulLineBreakingRules = true;
                EditorUtility.SetDirty(TMPro.TMP_Settings.instance);
            }

            var inputChanged = SetLegacyInputHandling();
            AssetDatabase.SaveAssets();
            Debug.Log("[WordChain] project settings applied" + (inputChanged ? " (input handling changed: restart the editor)" : string.Empty));
        }

        private static Type ScreenTypeOf(string sceneName)
        {
            switch (sceneName)
            {
                case SceneNames.Title:
                    return typeof(TitleScreen);
                case SceneNames.Setup:
                    return typeof(SetupScreen);
                case SceneNames.Battle:
                    return typeof(BattleScreen);
                case SceneNames.Result:
                    return typeof(ResultScreen);
                default:
                    throw new ArgumentOutOfRangeException(nameof(sceneName), sceneName, null);
            }
        }

        private static void CreateScene(string name, string path, Type screenType)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var cameraObject = new GameObject("Main Camera");
            cameraObject.tag = "MainCamera";
            var camera = cameraObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = UiColors.Background;
            camera.orthographic = true;
            cameraObject.transform.position = new Vector3(0f, 0f, -10f);

            // 화면 컴포넌트. 실제 UI는 Play 때 Awake에서 코드로 만든다.
            var screen = new GameObject(name + "Screen");
            screen.AddComponent(screenType);

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, path))
            {
                Debug.LogError("[WordChain] could not save scene " + path);
            }
        }

        /// <summary>
        /// Player Settings의 Active Input Handling을 "Input Manager (Old)"(0)로 둔다.
        /// 이미 0(예전) 또는 2(둘 다)면 그대로 둔다. 바꾸면 에디터를 다시 켜야 적용된다.
        /// </summary>
        private static bool SetLegacyInputHandling()
        {
            var assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if (assets == null || assets.Length == 0)
            {
                Debug.LogWarning("[WordChain] ProjectSettings.asset not found; set Active Input Handling to 'Input Manager (Old)' or 'Both' by hand");
                return false;
            }

            var settings = new SerializedObject(assets[0]);
            var property = settings.FindProperty("activeInputHandler");
            if (property == null)
            {
                Debug.LogWarning("[WordChain] activeInputHandler not found; set Active Input Handling to 'Input Manager (Old)' or 'Both' by hand");
                return false;
            }

            if (property.intValue == 0 || property.intValue == 2)
            {
                return false;
            }

            property.intValue = 0;
            settings.ApplyModifiedPropertiesWithoutUndo();
            return true;
        }
    }
}
