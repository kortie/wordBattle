// 시작 화면: 엔진 준비(ABI → 사전 → 엔진, 진행 표시와 함께 — ffi-contract §9.3), "시작하기", 자료 출처(크레딧).
// 실패하면 아이를 탓하지 않고 어른에게 알리는 문구를 보인다. 개발자용 자세한 내용은 로그에만(입력 단어는 없다).
// 배치는 TitleLayout(세로: 제목·상태 위, 버튼 아래 1/3 / 가로: 왼쪽 제목·상태, 오른쪽 버튼 — ADR-0028 §3). 회전하면 위치만 옮긴다.
// 동물 테마 장식(제안 ADR-0039 §4): 바탕 무늬(ScreenBase), "시작하기"·"다시 해 보기"의 귀, 남는 빈 곳의 마스코트(4초에 한 번 귀 까딱).
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using WordChainBattle.Game;
using WordChainBattle.Visual;

namespace WordChainBattle.UI.Screens
{
    public sealed class TitleScreen : ScreenBase
    {
        private TextMeshProUGUI _status;
        private RectTransform _progressFill;
        private GameObject _progressBar;
        private Button _startButton;
        private Button _retryButton;
        private RectTransform _credits;
        private bool _running;

        private TextMeshProUGUI _title;
        private RectTransform _buttons;
        private RectTransform _creditsCard;
        private RectTransform _creditsHeading;
        private ScrollRect _creditsScroll;
        private RectTransform _creditsContent;
        private TextMeshProUGUI _creditsBody;
        private RectTransform _creditsClose;
        private MascotView _mascot;

        /// <summary>마스코트(시험용).</summary>
        internal MascotView Mascot => _mascot;

        internal Button StartButton => _startButton;

        internal Button RetryButton => _retryButton;

        internal Button CreditsButton => _creditsButton;

        private Button _creditsButton;

        protected override void Build()
        {
            _title = Ui.MakeDisplayText("Title", Root, GameText.AppTitle, UiSizes.Title, UiColors.Primary); // 꾸밈 글꼴(ADR-0038)
            Ui.AutoSize(_title, UiSizes.MinCoreWord, UiSizes.Title);
            _title.textWrappingMode = TextWrappingModes.NoWrap;

            _status = Ui.MakeText("Status", Root, string.Empty, UiSizes.Body, UiColors.Text);
            _status.overflowMode = TextOverflowModes.Overflow;

            var bar = Ui.MakePanel("Progress", Root, UiColors.Disabled);
            var fill = Ui.MakePanel("Fill", bar.transform, UiColors.Primary);
            _progressFill = fill.rectTransform;
            _progressFill.anchorMin = Vector2.zero;
            _progressFill.anchorMax = new Vector2(0f, 1f);
            _progressFill.offsetMin = Vector2.zero;
            _progressFill.offsetMax = Vector2.zero;
            _progressBar = bar.gameObject;

            // 마스코트는 버튼보다 먼저(뒤 층) — 칸이 겹치지 않으니 층은 상관없지만 누름을 가리지 않게.
            _mascot = MascotView.Create("Mascot", Root, UiThemes.Current, animate: true);

            _buttons = Ui.Rect("Buttons", Root);
            Ui.Column(_buttons, UiSizes.Gap);

            // "시작하기"/"다시 해 보기"는 남는 높이를 받는다(88dp 이상). 예전에는 늘이기 설정 때문에 "시작하기"가 56dp로 작아지고
            // "자료 출처"가 120dp로 커졌다 — 주 버튼이 크게, 자료 출처는 64dp로 고정한다.
            _startButton = Ui.MakeButton("Start", _buttons, GameText.StartButton, UiColors.Good, () => SceneNames.Go(SceneNames.Setup), 36f);
            PrimarySize(_startButton);
            _retryButton = Ui.MakeButton("Retry", _buttons, GameText.RetryButton, UiColors.Accent, Retry);
            PrimarySize(_retryButton);
            var credits = Ui.MakeButton("Credits", _buttons, GameText.CreditsButton, UiColors.Secondary, () => _credits.gameObject.SetActive(true));
            Ui.Size(credits, -1, UiSizes.TouchHeight);
            _creditsButton = credits;
            Ui.SetEars(_startButton, UiThemes.Current);
            Ui.SetEars(_retryButton, UiThemes.Current);

            BuildCredits();
        }

        protected override void Relayout(ScreenMetrics metrics)
        {
            var layout = TitleLayout.Compute(metrics);
            Ui.SetBox(_title.rectTransform, layout.Title);
            Ui.SetBox(_status.rectTransform, layout.Status);
            Ui.SetBox((RectTransform)_progressBar.transform, layout.Progress);
            Ui.SetBox(_buttons, layout.Buttons);
            PlaceButtons(layout.Buttons);
            _mascot.gameObject.SetActive(!layout.Mascot.IsEmpty);
            if (!layout.Mascot.IsEmpty)
            {
                Ui.SetBox((RectTransform)_mascot.transform, layout.Mascot);
                _mascot.UpdateOutlines();
            }

            // 자료 출처 카드: 안전 영역 안 가장자리 16dp, 최대 920dp 폭. 본문은 스크롤(세로 360dp 폭에서도 글자를 줄이지 않는다).
            var safe = metrics.Safe;
            var cardW = Mathf.Min(920f, safe.Width - 32f);
            var cardH = Mathf.Min(576f, safe.Height - 32f);
            var card = new LayoutBox(safe.X + (safe.Width - cardW) / 2f, safe.Y + (safe.Height - cardH) / 2f, cardW, cardH);
            Ui.SetBox(_creditsCard, card);
            var pad = metrics.Shape == ScreenShape.Portrait ? 16f : 32f;
            const float headingH = 44f;
            Ui.SetTopLeft(_creditsHeading, pad, 16f, cardW - 2 * pad, headingH);
            var closeH = UiSizes.TouchHeight;
            Ui.SetBox(_creditsClose, new LayoutBox((cardW - 240f) / 2f, 16f, 240f, closeH));
            var bodyBottom = 16f + closeH + 12f;
            var bodyTop = cardH - 16f - headingH - 8f;
            var viewport = new LayoutBox(pad, bodyBottom, cardW - 2 * pad, Mathf.Max(0f, bodyTop - bodyBottom));
            Ui.SetBox((RectTransform)_creditsScroll.transform, viewport);
            var bodyH = Ui.PreferredHeight(_creditsBody, viewport.Width);
            Ui.SetTopLeft(_creditsBody.rectTransform, 0f, 0f, viewport.Width, bodyH);
            Ui.SetContentHeight(_creditsContent, bodyH);
        }

        private static void PrimarySize(Button button)
        {
            var element = Ui.Size(button, -1, UiSizes.BattleButton);
            element.flexibleHeight = 1f;
        }

        /// <summary>
        /// 버튼 줄의 칸을 바로 정한다(배치 그룹은 다음 프레임에 돌기 때문에 귀 배치·시험이 이번 배치의 크기를 보게).
        /// 그룹과 같은 결과: 주 버튼 = 칸 높이 - 자료 출처 64 - 사이 12, 자료 출처 64.
        /// </summary>
        private void PlaceButtons(LayoutBox buttons)
        {
            var creditsH = UiSizes.TouchHeight;
            var primaryH = buttons.Height - creditsH - UiSizes.Gap;
            foreach (var b in new[] { _startButton, _retryButton })
            {
                Ui.SetTopLeft((RectTransform)b.transform, 0f, 0f, buttons.Width, primaryH);
                Ui.RefreshEars(b);
            }

            Ui.SetTopLeft((RectTransform)_creditsButton.transform, 0f, primaryH + UiSizes.Gap, buttons.Width, creditsH);
        }

        /// <summary>시험용: 화면 값으로 배치한다(Awake·엔진 없이).</summary>
        internal void ShowForTests(ScreenMetrics metrics)
        {
            Relayout(metrics);
        }

        private void Start()
        {
            if (App.State.Engine.IsReady)
            {
                ShowReady();
            }
            else
            {
                StartCoroutine(RunStartup());
            }
        }

        private void Retry()
        {
            if (!_running)
            {
                StartCoroutine(RunStartup());
            }
        }

        private IEnumerator RunStartup()
        {
            _running = true;
            _status.text = GameText.Loading;
            _status.color = UiColors.Text;
            _progressBar.SetActive(true);
            SetProgress(0f);
            _startButton.gameObject.SetActive(false);
            _retryButton.gameObject.SetActive(false);

            var startup = new EngineStartup(new UnityStartupPlatform(), App.State.Engine);
            yield return startup.Run(SetProgress);

            _running = false;
            var result = startup.Result;
            if (result != null && result.Succeeded)
            {
                ShowReady();
                yield break;
            }

            // 개발자용 기록(경로·아이 입력 없음).
            Debug.LogWarning("[WordChain] startup failed: " + result?.Failure + " / " + result?.DictionaryFailure + " / " + result?.Detail);

            var message = result != null && result.Failure == StartupFailure.LibraryUnavailable
                ? GameText.StartupLibraryFailed
                : GameText.StartupDictionaryFailed;
            if (result != null && result.MaybeStorage)
            {
                message += "\n" + GameText.StartupStorageHint;
            }

            _status.text = message;
            _status.color = UiColors.Warning;
            _progressBar.SetActive(false);
            _retryButton.gameObject.SetActive(true);
        }

        private void ShowReady()
        {
            _status.text = string.Empty;
            _progressBar.SetActive(false);
            _retryButton.gameObject.SetActive(false);
            _startButton.gameObject.SetActive(true);
        }

        private void SetProgress(float progress)
        {
            _progressFill.anchorMax = new Vector2(Mathf.Clamp01(progress), 1f);
        }

        private void BuildCredits()
        {
            // 판은 불투명(UiColors.DialogPanel — 뒤의 제목·버튼이 비치지 않게). 크기·자리는 Relayout.
            var dim = Ui.MakeImage("Credits", Root, UiColors.Dim, null, true);
            Ui.Stretch(dim.rectTransform);
            _credits = dim.rectTransform;
            var panel = Ui.MakePanel("Panel", dim.transform, UiColors.DialogPanel);
            _creditsCard = panel.rectTransform;

            var heading = Ui.MakeText("Heading", panel.transform, GameText.CreditsTitle, UiSizes.Button, UiColors.Text, bold: true);
            _creditsHeading = heading.rectTransform;

            // 어른이 읽는 글(14dp 이상 — architecture.md §9.1의 예외). 주소는 눌리지 않는 글자(외부 링크 없음).
            // 글꼴 줄은 GameText.FontCredits(글꼴 파일 이름표의 저작권·버전, OFL.txt의 라이선스 이름).
            var lines = string.Join("\n", GameText.DictionaryCredits);
            if (GameText.FontCredits.Count > 0)
            {
                lines += "\n\n" + string.Join("\n", GameText.FontCredits);
            }

            _creditsScroll = Ui.MakeScroll("BodyScroll", panel.transform, out _creditsContent, UiColors.DialogPanel);
            _creditsBody = Ui.MakeText("Body", _creditsContent, lines, UiSizes.Credits, UiColors.Text, TextAlignmentOptions.TopLeft);
            _creditsBody.overflowMode = TextOverflowModes.Overflow;

            var close = Ui.MakeButton("Close", panel.transform, GameText.CloseButton, UiColors.Primary, () => _credits.gameObject.SetActive(false));
            _creditsClose = (RectTransform)close.transform;
            dim.gameObject.SetActive(false);
        }
    }
}
