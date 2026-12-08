// 장면을 넘어 살아 있는 앱 뿌리: 엔진, 설정, 마지막 결과, EventSystem.
// 어느 장면에서 Play를 눌러도 AppRoot.Ensure()로 생긴다. 엔진이 없으면 화면이 Title로 보낸다.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using WordChainBattle.Bridge;
using WordChainBattle.Game;
using WordChainBattle.Visual;

namespace WordChainBattle.UI
{
    /// <summary>장면 이름(Tools/WordChain/Build Scenes가 같은 이름으로 만든다).</summary>
    public static class SceneNames
    {
        public const string Title = "Title";
        public const string Setup = "Setup";
        public const string Battle = "Battle";
        public const string Result = "Result";

        /// <summary>빌드 순서(첫 번째가 시작 장면).</summary>
        public static readonly string[] All = { Title, Setup, Battle, Result };

        public static void Go(string scene)
        {
            SceneManager.LoadScene(scene);
        }
    }

    /// <summary>앱 뿌리(싱글턴, DontDestroyOnLoad).</summary>
    public sealed class AppRoot : MonoBehaviour
    {
        private static AppRoot _instance;

        public AppState State { get; private set; }

        /// <summary>없으면 만든다.</summary>
        public static AppRoot Ensure()
        {
            if (_instance == null)
            {
                var go = new GameObject("AppRoot");
                _instance = go.AddComponent<AppRoot>(); // Awake가 바로 돈다
            }

            return _instance;
        }

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }

            _instance = this;
            DontDestroyOnLoad(gameObject);
            State = new AppState();
            PlayerNamePrefs.Load(State.Setup);
            UiThemes.Current = UiThemePrefs.Load(new PlayerPrefsIntPrefs()); // 앱 전체 테마(ADR-0040). 고르는 곳은 설정 1쪽 "화면 꾸미기"
            Ui.EnsureEventSystem(transform);
        }

        private void OnApplicationQuit()
        {
            State?.Engine.Close();
        }

        private void OnDestroy()
        {
            if (_instance == this)
            {
                State?.Engine.Close();
                _instance = null;
            }
        }
    }

    /// <summary>선수 이름(목록 번호)을 기기 안에만 저장한다. 엔진·네트워크로 보내지 않는다.</summary>
    public static class PlayerNamePrefs
    {
        private const string KeyPrefix = "wordchain.player";
        private const string KeySuffix = ".nameIndex";

        public static void Load(MatchSetup setup)
        {
            for (var player = 0; player < 2; player++)
            {
                var index = PlayerPrefs.GetInt(KeyPrefix + player + KeySuffix, player);
                setup.TrySetPlayerName(player, index);
            }
        }

        public static void Save(MatchSetup setup)
        {
            for (var player = 0; player < 2; player++)
            {
                PlayerPrefs.SetInt(KeyPrefix + player + KeySuffix, setup.PlayerNameIndex(player));
            }

            PlayerPrefs.Save();
        }
    }

    /// <summary>대결 seed(u64). 규칙이 아니다(architecture.md §7.3). 개인정보를 쓰지 않는다.</summary>
    public static class SeedSource
    {
        public static ulong Next()
        {
            return BitConverter.ToUInt64(Guid.NewGuid().ToByteArray(), 0);
        }
    }

    /// <summary>실제 플랫폼의 시작 절차: 브리지(ABI·엔진)와 사전 설치기.</summary>
    public sealed class UnityStartupPlatform : IStartupPlatform
    {
        public void EnsureLibraryCompatible()
        {
            WordChainBridge.EnsureCompatible();
        }

        public IEnumerator PrepareDictionary(Action closeEngineBeforeCopy, Action<float> progress, DictionaryPrepareBox box)
        {
#if UNITY_EDITOR
            // 에디터: StreamingAssets가 실제 폴더라 복사하지 않는다(ffi-contract §9.5).
            box.Result = Convert(DictionaryInstaller.ResolveInEditor(Application.streamingAssetsPath));
            yield break;
#else
            var installer = DictionaryInstaller.ForAndroid(Application.streamingAssetsPath, Application.persistentDataPath, closeEngineBeforeCopy);
            var run = installer.Run(progress);
            while (run.MoveNext())
            {
                yield return run.Current;
            }

            box.Result = Convert(installer.Result);
#endif
        }

        public void ForgetDeviceDictionary()
        {
#if !UNITY_EDITOR
            // 기기 쪽 manifest만 지우면 다음 준비에서 다시 복사한다(§9.2의 3). 엔진은 이미 닫혀 있다.
            try
            {
                File.Delete(Path.Combine(DictionaryPaths.DeviceFolder(Application.persistentDataPath), DictionaryPaths.ManifestFileName));
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning("[WordChain] could not reset the device dictionary: " + e.GetType().Name);
            }
#endif
        }

        public IWordChainEngine OpenEngine(string dbPath)
        {
            return WordChainBridge.Open(dbPath);
        }

        private static DictionaryPrepareResult Convert(DictionaryInstallResult result)
        {
            if (result == null)
            {
                return DictionaryPrepareResult.Fail(DictionaryInstallFailure.BundleManifestUnreadable, "installer returned no result");
            }

            return result.Succeeded
                ? DictionaryPrepareResult.Ok(result.DbPath)
                : DictionaryPrepareResult.Fail(result.Failure, result.Detail);
        }
    }

    /// <summary>
    /// 화면 하나의 공통 뼈대: 캔버스(dp 배율)와 바탕, 화면 크기·안전 영역·키보드를 보고 배치를 다시 하는 고리.
    /// </summary>
    /// <remarks>
    /// 회전·창 크기 변경(ADR-0028 §6): 장면을 다시 불러오지 않는다(Android 액티비티는 방향 변경을 스스로 처리 — Unity 기본
    /// configChanges). 화면 요소도 새로 만들지 않고, 크기가 바뀐 그 프레임의 LateUpdate에서 <see cref="Relayout"/>으로 위치만 옮긴다.
    /// 그래서 입력창의 글자·초점, 떠 있던 안내·확인 창, 대결 흐름(BattleSession)은 그대로다.
    /// </remarks>
    public abstract class ScreenBase : MonoBehaviour
    {
        private readonly KeyboardTracker _keyboard = new KeyboardTracker();
        private ScreenMetrics _metrics;
        private bool _hasLayout;
        private bool _relayoutRequested;

        protected AppRoot App { get; private set; }

        protected RectTransform Root { get; private set; }

        /// <summary>마지막으로 배치에 쓴 화면 값(dp).</summary>
        protected ScreenMetrics Metrics => _metrics;

        /// <summary>화면 키보드 높이를 배치에 넣는가(입력창이 있는 화면만).</summary>
        protected virtual bool UsesKeyboard => false;

        /// <summary>
        /// 바탕 무늬 등 테마 장식을 그리는가(제안 ADR-0039 §4). 대결 화면은 바탕색만 바꾸고 장식을 두지 않는다(false).
        /// </summary>
        protected virtual bool ShowsDecor => true;

        private Image _background;
        private Image _pattern;

        /// <summary>바탕(시험용).</summary>
        internal Image BackgroundImage => _background;

        /// <summary>바탕 무늬(장식이 없는 화면은 null, 시험용).</summary>
        internal Image PatternImage => _pattern;

        protected virtual void Awake()
        {
            App = AppRoot.Ensure();
            BuildRoot();
            UpdateLayout(0f, true);
        }

        private void BuildRoot()
        {
            Root = Ui.MakeCanvas(GetType().Name + "Canvas", transform);
            _background = Ui.MakeImage("Background", Root, UiColors.Background, null, true);
            Ui.Stretch(_background.rectTransform);
            if (ShowsDecor)
            {
                // 바탕 무늬: 바탕색 위에 흰색 반투명으로 깐 작은 무늬(대비 1.15:1 이하 — 시험 T1). 누를 수 없다.
                _pattern = Ui.MakeImage("Pattern", Root, UiThemes.PatternTint, ProceduralSprites.PatternTile(UiThemes.Current.Pattern));
                _pattern.type = Image.Type.Tiled;
                Ui.Stretch(_pattern.rectTransform);
                DecorTag.Mark(_pattern.gameObject);
            }

            Build();
        }

        /// <summary>
        /// 테마가 바뀌었다(설정 1쪽 "화면 꾸미기"). 바탕색·무늬·스크롤 띠 색을 다시 칠하고 <see cref="OnThemeChanged"/>를 부른다.
        /// 요소를 다시 만들지 않으므로 입력한 값·쪽·스크롤 위치는 그대로다.
        /// </summary>
        protected void RefreshTheme()
        {
            var theme = UiThemes.Current;
            if (_background != null)
            {
                _background.color = theme.Background;
            }

            if (_pattern != null)
            {
                _pattern.sprite = ProceduralSprites.PatternTile(theme.Pattern);
            }

            foreach (var hint in Root.GetComponentsInChildren<ScrollHint>(true))
            {
                if (hint.FollowsTheme)
                {
                    hint.SetFadeColor(theme.Background);
                }
            }

            OnThemeChanged(theme);
        }

        /// <summary>테마 장식(귀·마스코트)을 새 테마로 바꾼다.</summary>
        protected virtual void OnThemeChanged(UiTheme theme)
        {
        }

        protected virtual void LateUpdate()
        {
            UpdateLayout(Time.unscaledDeltaTime, false);
        }

        /// <summary>
        /// EditMode 시험용: 앱 뿌리(엔진·설정) 없이 캔버스와 화면 요소만 만든다(Awake는 EditMode에서 불리지 않는다).
        /// 배치 사각형이 실제 RectTransform에 어떻게 놓이는지 보는 시험에 쓴다(기기 점검 D1).
        /// </summary>
        internal void BuildForTests()
        {
            BuildRoot();
        }

        /// <summary>화면 요소를 만든다(Awake에서 한 번).</summary>
        protected abstract void Build();

        /// <summary>화면 값에서 배치를 다시 한다. 요소를 만들거나 지우지 않고 위치·크기·보임만 바꾼다.</summary>
        protected abstract void Relayout(ScreenMetrics metrics);

        /// <summary>내용(글 길이 등)이 바뀌어 이번 프레임 끝에 배치를 다시 해야 한다.</summary>
        protected void RequestRelayout()
        {
            _relayoutRequested = true;
        }

        private void UpdateLayout(float deltaSeconds, bool force)
        {
            var metrics = ReadMetrics(deltaSeconds);
            if (!force && _hasLayout && !_relayoutRequested && metrics.Equals(_metrics))
            {
                return;
            }

            _metrics = metrics;
            _hasLayout = true;
            _relayoutRequested = false;
            Relayout(metrics);
        }

        private ScreenMetrics ReadMetrics(float deltaSeconds)
        {
            var scale = DpCanvasScaler.CurrentScale();
            var safe = Screen.safeArea;
            var keyboard = 0f;
            if (UsesKeyboard)
            {
                keyboard = _keyboard.Update(deltaSeconds);
                if (_keyboard.RefocusRequested)
                {
                    RestoreKeyboardAfterResize();
                }
            }

            return ScreenMetrics.FromPixels(Screen.width, Screen.height, safe.x, safe.y, safe.width, safe.height, keyboard, scale);
        }

        /// <summary>
        /// 키보드가 열린 채 화면이 돌았는데 새 방향에서 키보드가 안 보인다고 나온다(기기 점검 A). 입력창을 다시 활성화해
        /// 키보드를 다시 열고 높이를 새로 받게 한다. 그동안 배치는 새 방향의 비율 값으로 "키보드 있음"을 유지한다.
        /// </summary>
        protected virtual void RestoreKeyboardAfterResize()
        {
        }

        /// <summary>키보드를 일부러 닫는다(확인 창, "키보드 닫기") — 회전 뒤 되살리기를 멈춘다.</summary>
        protected void ForgetKeyboardRestore()
        {
            _keyboard.CancelRestore();
        }
    }

    /// <summary>
    /// 화면 키보드 높이(픽셀). 거르는 규칙은 <see cref="KeyboardHeightFilter"/>(순수, EditMode 시험): area가 0이면 화면 높이의 비율,
    /// '완료' 뒤 잠깐 닫힘은 기다렸다가 0, 회전 직후에는 키보드 상태를 다시 맞춘다.
    /// </summary>
    public sealed class KeyboardTracker
    {
        private readonly KeyboardHeightFilter _filter = new KeyboardHeightFilter();

        /// <summary>이번 프레임에 입력창을 다시 활성화해야 한다(회전 뒤 키보드 되살리기).</summary>
        public bool RefocusRequested => _filter.RefocusRequested;

        public float Update(float deltaSeconds)
        {
            var visible = TouchScreenKeyboard.isSupported && TouchScreenKeyboard.visible;
            var area = visible ? TouchScreenKeyboard.area.height : 0f;
            return _filter.Update(area, visible, Screen.width, Screen.height, deltaSeconds);
        }

        public void CancelRestore()
        {
            _filter.CancelRestore();
        }
    }

    /// <summary>
    /// 확인 창: 덮개(뒤의 누름을 막는다) + 가운데 카드(글 → 버튼). 크기·버튼 방향은 <see cref="DialogLayout"/>이 화면에서 계산한다.
    /// 회전해도 창 객체는 그대로이고 <see cref="Arrange"/>로 자리만 옮긴다(떠 있던 창이 닫히거나 눌린 것으로 처리되지 않는다).
    /// </summary>
    public sealed class DialogView
    {
        private readonly List<TextMeshProUGUI> _texts = new List<TextMeshProUGUI>();
        private readonly List<Button> _buttons = new List<Button>();

        private DialogView(RectTransform dim, RectTransform card)
        {
            Dim = dim;
            Card = card;
        }

        public RectTransform Dim { get; }

        public RectTransform Card { get; }

        public bool Visible
        {
            get => Dim.gameObject.activeSelf;
            set
            {
                if (Dim.gameObject.activeSelf != value)
                {
                    Dim.gameObject.SetActive(value);
                }
            }
        }

        public static DialogView Create(Transform root, string name)
        {
            var dim = Ui.MakeImage(name, root, UiColors.Dim, null, true);
            Ui.Stretch(dim.rectTransform);
            var card = Ui.MakePanel("Panel", dim.transform, UiColors.DialogPanel);
            dim.gameObject.SetActive(false);
            return new DialogView(dim.rectTransform, card.rectTransform);
        }

        public TextMeshProUGUI AddText(string name, string text, float size, Color color, bool bold = false)
        {
            var label = Ui.MakeText(name, Card, text, size, color, bold: bold);
            _texts.Add(label);
            return label;
        }

        public Button AddButton(string name, string label, Color background, Action onClick, float fontSize = UiSizes.Button)
        {
            var button = Ui.MakeButton(name, Card, label, background, onClick, fontSize);
            _buttons.Add(button);
            return button;
        }

        /// <summary><paramref name="region"/>(안전 영역·키보드 위, 남은 시간 칸을 뺀 곳) 가운데에 놓는다.</summary>
        public void Arrange(ScreenShape shape, LayoutBox region)
        {
            var width = DialogLayout.TextWidth(shape, region);
            var heights = new List<float>();
            foreach (var text in _texts)
            {
                heights.Add(Ui.PreferredHeight(text, width));
            }

            var layout = DialogLayout.Compute(shape, region, heights, _buttons.Count);
            Ui.SetBox(Card, layout.Card);
            for (var i = 0; i < _texts.Count; i++)
            {
                Ui.SetBox(_texts[i].rectTransform, layout.Texts[i]);
            }

            for (var i = 0; i < _buttons.Count; i++)
            {
                Ui.SetBox((RectTransform)_buttons[i].transform, layout.Buttons[i]);
            }
        }
    }

    /// <summary>
    /// 화면 방향(ADR-0028 §1): 세로로 시작하고, 세로·가로 왼쪽·가로 오른쪽으로 돌 수 있다(거꾸로 세로는 없음).
    /// 프로젝트 설정(Tools/WordChain/Apply Project Settings)은 기본 방향을 세로로 두고, 앱이 뜨면 여기서 자동 회전을 켠다.
    /// 기기의 회전 잠금은 프로젝트 설정의 useOSAutorotation(켬)으로 따른다.
    /// </summary>
    public static class OrientationSetup
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Apply()
        {
            AllowRotation();
        }

        /// <summary>
        /// 세로·가로 왼쪽·가로 오른쪽 회전을 허용한다(앱 시작, 그리고 대결 화면이 세로 고정을 풀 때 — ADR-0035). 에디터에서는 아무 일도 하지 않는다.
        /// </summary>
        public static void AllowRotation()
        {
#if !UNITY_EDITOR
            Screen.autorotateToPortrait = true;
            Screen.autorotateToLandscapeLeft = true;
            Screen.autorotateToLandscapeRight = true;
            Screen.autorotateToPortraitUpsideDown = false;
            Screen.orientation = ScreenOrientation.AutoRotation;
#endif
        }
    }
}
