// 대결 화면. 흐름은 BattleSession(Game)이 갖고, 여기는 그 상태를 그리고 누름을 넘길 뿐이다.
//
// 배치는 BattleLayout(순수 함수, ADR-0028 §4·§5)이 화면 크기·안전 영역·키보드 높이·잰 글자 크기에서 계산한다. 이 화면은 그 사각형대로 위치만 옮긴다.
//   세로: ① 위 줄 [그만하기][1번 배지][2번 배지](모자라면 점수 한 줄) ② 무대 ③ 단어 카드(차례 글 + 이어야 할 단어, 선수 색 테두리)
//         ④ [이 글자로 시작해요 + 첫 글자 | 남은 시간] ⑤ 안내 ⑥ ['모르겠어요'][입력창][내기] → 키보드
//         좁은 폭(ADR-0036): ④ [첫 글자 | 남은 시간(숫자·막대, 문구 없음) 위 / '모르겠어요' 아래] ⑥ [입력창][내기]
//   가로: ① [그만하기][배지][배지][남은 시간] ② 무대 ③ 단어 줄 [차례 글 + 단어 | 첫 글자] ⑤ 안내 ⑥ [입력창][내기]['모르겠어요']
//         좁으면(키보드) 오른쪽 열 [차례 글 / 남은 시간], 왼쪽 [단어 | 첫 글자] 또는 [안내 | 첫 글자],
//         그것도 안 들어가면 "화면을 세로로 돌려 주세요"(차례 글 + 키보드 닫기 버튼, 남은 시간은 옆에).
//   칸끼리 겹치지 않는다(기기 점검 2026-12-04) — 접는 순서는 BattleLayout 머리말.
//   '모르겠어요'(아래)와 "그만하기"(위)는 서로 다른 구역(architecture.md §9.3). 누구 차례인지는 차례 글 + 테두리 색 + 배지 강조.
// 첫 글자가 틀렸을 때(WrongStartChar) 허용 첫 글자 칩은 안내 카드 안, 문구 바로 아래에 크게 보인다("아래 글자로" — kid-safety #2).
// 무대: 96dp보다 작으면 입력 중에는 접는다(투명하게 — 스테이지 연출 코루틴은 계속 돈다). 연출 중에는 펼치고 단어 칸·④·남은 시간을 숨긴다.
// 회전(ADR-0028 §6): 화면 요소를 새로 만들지 않고 Relayout에서 위치만 옮긴다. 세션에는 아무것도 알리지 않는다.
//   키보드가 열린 채 돌리면 ScreenBase가 키보드 높이를 새 방향 값으로 유지하고 RestoreKeyboardAfterResize를 불러 입력창을 다시 활성화한다(기기 점검 A).
//   그때 Android가 키보드를 새로 만들며 입력창 글자를 비우면 InputTextKeeper가 돌리기 전 글자를 되살린다(기기 점검 D2).
//   모든 칸은 배치 사각형(화면 좌표)을 Ui.SetBox로 그대로 놓는다 — 안내 판도(기기 점검 D1: 판 자체를 옮기지 않아 키보드 뒤에 그려졌다).
// 세로 고정(ADR-0035): 가로 좁은 배치가 키보드 위에 들어가지 않는 기기에서는 이 화면에 있는 동안 세로로 고정한다(BattleOrientation).
//   가로로 든 채 들어오면 세로로 선 뒤에 대결을 시작한다(그 전에는 Tick이 없다 — BattleStartGate). 떠날 때 회전 허용으로 되돌린다.
//   "고정을 요청함"과 "실제로 세로임"은 따로 본다(PortraitLockWait): 요청 뒤 가로로 그려지는 세로 고정 대기 배치는 최대 2초,
//   그 뒤에도 가로면(창 나눔 등) 회전 안내 카드("화면을 세로로 돌려 주세요" + "키보드 닫기")로 넘긴다(kid-safety 3차 #3).
// 남은 시간 경고(엔진 TimerWarning): 색에 더해 숫자를 굵게·한 단계 크게, 막대에 테두리(TimerLook — 깜빡이지 않는다, kid-safety 3차 #1).
// 글자 칸 높이는 한 줄 높이(글자 × 1.5, Ui.LineHeight) 이상, 넘침 모드는 Overflow(글자가 사라지지 않게).
// 시간: Update에서 session.Update(Time.unscaledDeltaTime) → Playing일 때만 tick. 앱이 뒤로 가면 OnApplicationPause로 멈춘다.
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using WordChainBattle.Battle;
using WordChainBattle.Game;
using WordChainBattle.Input;
using WordChainBattle.Visual;

namespace WordChainBattle.UI.Screens
{
    public sealed class BattleScreen : ScreenBase
    {
        /// <summary>안내 판의 다시 띄운 단어 줄 높이(40dp 글자).</summary>
        private const float NoticeWordHeight = 52f;

        /// <summary>안내 판의 첫 글자 칩 줄 높이(48dp 글자 + 위아래 4).</summary>
        private const float NoticeChipHeight = 56f;

        private const float NoticeChipSize = UiSizes.MinCoreWord;

        private const float NoticeTitleHeight = 42f;

        private const float NoticeMessageMin = 38f;

        private const float NoticeSpacing = 4f;

        private const float NoticePadY = BattleLayout.NoticePaddingY;

        /// <summary>안내 판 왼쪽 그림 배지 자리(배지 56 + 여백).</summary>
        private const float NoticeBadgeInset = 88f;

        private const float NoticeInset = 12f;

        /// <summary>단어 칸 테두리 두께(선수 색).</summary>
        private const float Border = 3f;

        /// <summary>배지 안 "1 / 3" 칸 폭(18dp).</summary>
        private const float BadgeCountWidth = 52f;

        private BattleSession _session;
        private readonly InputTextKeeper _inputKeeper = new InputTextKeeper();
        private readonly BattleOrientation _orientation = new BattleOrientation();
        private readonly PortraitLockWait _portraitWait = new PortraitLockWait();

        /// <summary>세로 고정을 요청했다(Screen.orientation). 실제로 세로인지는 <see cref="PortraitLockWait.IsPortrait"/>.</summary>
        private bool _lockRequested;
        private bool _startPending;
        private float _startWaited;
        private int _renderedRevision = -1;
        private int _renderedInputRevision = -1;
        private bool _leaving;

        // 위 줄
        private Button _forfeitButton;
        private readonly Image[] _badges = new Image[2];
        private readonly TextMeshProUGUI[] _badgeNames = new TextMeshProUGUI[2];
        private readonly RectTransform[] _pipRows = new RectTransform[2];
        private readonly List<Image>[] _pips = { new List<Image>(), new List<Image>() };
        private readonly TextMeshProUGUI[] _hitCounts = new TextMeshProUGUI[2];
        private bool _badgesCompact;

        // 무대
        private RectTransform _stageArea;
        private CanvasGroup _stageGroup;
        private TextMeshProUGUI _trail;
        private RectTransform _tankArea;

        // 단어 칸(③)과 첫 글자(④)
        private Image _wordBorder;
        private TextMeshProUGUI _turnLabel;
        private TextMeshProUGUI _currentWord;
        private Image _nextPanel;
        private RectTransform _nextGroup;
        private TextMeshProUGUI _nextCaption;
        private RectTransform _nextCharsRow;
        private readonly List<TextMeshProUGUI> _nextCharChips = new List<TextMeshProUGUI>();
        private float _nextChipSize = UiSizes.MinCoreWord;

        // 남은 시간
        private RectTransform _timerGroup;
        private TextMeshProUGUI _timerCaption;
        private TextMeshProUGUI _timerDigits;
        private RectTransform _timerTrack;
        private RectTransform _timerFill;
        private Image _timerFillImage;
        private Image _timerOutline;
        private float _timerDigitsBase = UiSizes.MinTimerDigits;
        private bool _timerSlot;
        private bool _timerCaptionSlot = true;

        // 안내
        private Image _noticePanel;
        private Image _noticeBadgeCircle;
        private TextMeshProUGUI _noticeBadge;
        private TextMeshProUGUI _noticeTitle;
        private TextMeshProUGUI _noticeMessage;
        private TextMeshProUGUI _noticeWord;
        private RectTransform _noticeCharsRow;
        private readonly List<TextMeshProUGUI> _noticeCharChips = new List<TextMeshProUGUI>();

        // 입력 줄
        private RectTransform _inputRow;
        private CanvasGroup _inputGroup;
        private WordInputBox _input;
        private Button _submitButton;
        private Button _giveUpButton;
        private CanvasGroup _giveUpGroup;

        // 회전 안내
        private Image _prompt;
        private TextMeshProUGUI _promptTurn;
        private TextMeshProUGUI _promptMessage;
        private Button _promptCloseKeyboard;

        // 창
        private DialogView _giveUpDialog;
        private DialogView _forfeitDialog;
        private DialogView _errorDialog;
        private readonly TextMeshProUGUI[] _forfeitNames = new TextMeshProUGUI[2];

        /// <summary>마지막으로 적용한 배치(테스트·디버그용으로 읽기만).</summary>
        public BattleLayout CurrentLayout { get; private set; }

        protected override bool UsesKeyboard => true;

        /// <summary>대결 화면은 테마 바탕색만 따르고 무늬·귀·마스코트는 두지 않는다(제안 ADR-0039 §4, 시험 T5).</summary>
        protected override bool ShowsDecor => false;

        protected override void Build()
        {
            BuildStage();
            BuildWordCard();
            BuildNextChars();
            BuildNotice();
            BuildInputRow();
            BuildTopBar();
            BuildPrompt();
            BuildDialogs();
            BuildTimer(); // 맨 마지막 = 맨 위 층(확인 창에도 가려지지 않는다 — 창은 남은 시간 칸을 피해 놓인다)
        }

        private void Start()
        {
            var engine = App.State.Engine.Engine;
            if (engine == null)
            {
                Leave(SceneNames.Title);
                return;
            }

            IBattleStage stage;
            try
            {
                stage = BattleStageRegistry.Create(App.State.Setup.BattleMode, _tankArea);
            }
            catch (System.NotSupportedException)
            {
                stage = BattleStageRegistry.Create(Bridge.BattleMode.Tank, _tankArea);
            }

            AttachSession(new BattleSession(engine, stage, App.State.Setup));
            _startPending = true;
            TryStartMatch(0f);
        }

        private void AttachSession(BattleSession session)
        {
            _session = session;
            for (var i = 0; i < 2; i++)
            {
                _badgeNames[i].text = _session.View.PlayerNames[i];
                _forfeitNames[i].text = _session.View.PlayerNames[i];
            }
        }

        /// <summary>세로 고정 중이면 화면이 세로로 선 뒤에 시작한다(시작 전에는 Tick이 가지 않는다 — ADR-0035 §1).</summary>
        private void TryStartMatch(float deltaSeconds)
        {
            _startWaited += deltaSeconds;
            if (!BattleStartGate.CanStart(_lockRequested, Metrics.Shape, _startWaited))
            {
                return;
            }

            _startPending = false;
            _session.Start(SeedSource.Next());
            Render();
            RequestRelayout();
        }

        private void Update()
        {
            if (_session == null || _leaving)
            {
                return;
            }

            // 세로 고정 대기(최대 2초)가 끝나면 배치를 다시 한다 → 아직 가로면 회전 안내 카드.
            if (_portraitWait.Advance(Time.unscaledDeltaTime))
            {
                RequestRelayout();
            }

            if (_startPending)
            {
                TryStartMatch(Time.unscaledDeltaTime);
                return;
            }

            _session.Update(Time.unscaledDeltaTime);
            Render();
        }

        protected override void LateUpdate()
        {
            base.LateUpdate();
            _inputKeeper.OnFrame(_input.Text, Screen.width, Screen.height, Time.unscaledDeltaTime);
        }

        private void OnDestroy()
        {
            ReleaseOrientation();
        }

        /// <summary>세로 고정을 건다/푼다(기기에서만 — 에디터는 Screen.orientation이 듣지 않아 회전 안내 배치를 그대로 쓴다).</summary>
        private void ApplyOrientation(ScreenMetrics metrics)
        {
            var wanted = _orientation.Update(metrics);
#if !UNITY_EDITOR
            if (wanted != _lockRequested)
            {
                _lockRequested = wanted;
                if (wanted)
                {
                    Screen.orientation = ScreenOrientation.Portrait;
                }
                else
                {
                    OrientationSetup.AllowRotation();
                }
            }
#else
            _ = wanted;
#endif
            _portraitWait.SetRequested(_lockRequested);
            _portraitWait.Observe(metrics.Shape);
        }

        private void ReleaseOrientation()
        {
            _portraitWait.SetRequested(false);
            if (_lockRequested)
            {
                _lockRequested = false;
                OrientationSetup.AllowRotation();
            }
        }

        private void OnApplicationPause(bool paused)
        {
            // 일시 정지는 OnApplicationPause로만 판단한다(OnApplicationFocus는 화면 키보드에도 불린다 — ffi-contract §4.4).
            _session?.SetAppPaused(paused);
        }

        // ───────────────────────── 누름 ─────────────────────────

        private void OnSubmit()
        {
            // 회전 안내·세로 고정 대기 중에는 내지 않는다(거절 안내가 카드에 가려진다 — K-2). 글자는 입력창에 그대로.
            if (!BattleScreenLayout.CanSubmit(CurrentLayout))
            {
                return;
            }

            _session?.Submit(_input.Text);
            _input.Focus();
        }

        private void OnInputEdited(string text)
        {
            OnInputEditedAt(text, Screen.width, Screen.height);
        }

        private void OnInputEditedAt(string text, int screenWidth, int screenHeight)
        {
            // 회전 직후 키보드가 비운 글자를 되살린다(기기 점검 D2). 판정이 아니다 — 고친 글자도 그대로 엔진이 판정한다.
            var kept = _inputKeeper.OnEdited(text, screenWidth, screenHeight);
            if (kept != text)
            {
                _input.SetTextSilently(kept);
            }

            _session?.OnInputEdited(kept);
        }

        /// <summary>회전 안내의 "키보드 닫기": 키보드만 내린다(세션에 알리지 않는다 — 시간은 계속 흐른다).</summary>
        private void OnCloseKeyboard()
        {
            ForgetKeyboardRestore();
            _input.Blur();
        }

        protected override void RestoreKeyboardAfterResize()
        {
            var view = _session?.View;
            if (view == null || !view.InputEnabled || BattleScreenLayout.HasDialog(view))
            {
                ForgetKeyboardRestore();
                return;
            }

            _input.Focus();
        }

        private void Leave(string scene)
        {
            _leaving = true;
            SceneNames.Go(scene);
        }

        // ───────────────────────── 시험용(EditMode) ─────────────────────────

        /// <summary>시험용: 엔진 없이 만든 세션을 붙인다(대결은 이미 시작된 상태로 본다).</summary>
        internal void AttachForTests(BattleSession session)
        {
            AttachSession(session);
            _startPending = false;
        }

        /// <summary>시험용: 지금 세션 상태를 그리고 <paramref name="metrics"/>로 배치한다(회전 = 다른 metrics로 다시 부르기).</summary>
        internal void ShowForTests(ScreenMetrics metrics)
        {
            Render();
            Relayout(metrics);
            Render();
        }

        /// <summary>시험용: 기기에서 세로 고정을 요청한 것처럼 둔다(에디터에서는 Screen.orientation이 듣지 않는다).</summary>
        internal void RequestPortraitLockForTests(bool requested)
        {
            _lockRequested = requested;
            _portraitWait.SetRequested(requested);
        }

        /// <summary>시험용: 프레임 시간을 보낸다(세로 고정 대기 2초).</summary>
        internal void AdvanceOrientationForTests(float deltaSeconds)
        {
            _portraitWait.Advance(deltaSeconds);
        }

        internal PortraitLockWait PortraitWaitForTests => _portraitWait;

        /// <summary>시험용 접근(읽기만).</summary>
        internal RectTransform RootForTests => Root;

        internal RectTransform NoticePanelForTests => _noticePanel.rectTransform;

        internal RectTransform NoticeCharsForTests => _noticeCharsRow;

        internal RectTransform NoticeMessageForTests => _noticeMessage.rectTransform;

        internal RectTransform NoticeWordForTests => _noticeWord.rectTransform;

        internal RectTransform InputRowForTests => _inputRow;

        internal RectTransform InputFieldForTests => _input.RectTransform;

        internal RectTransform SubmitForTests => (RectTransform)_submitButton.transform;

        internal RectTransform GiveUpForTests => (RectTransform)_giveUpButton.transform;

        internal RectTransform TimerForTests => _timerGroup;

        internal RectTransform TurnForTests => _turnLabel.rectTransform;

        internal bool TimerCaptionShownForTests => _timerCaption.gameObject.activeSelf;

        internal TextMeshProUGUI TimerDigitsForTests => _timerDigits;

        internal bool TimerOutlineShownForTests => _timerOutline.gameObject.activeSelf;

        internal RectTransform PromptForTests => _prompt.rectTransform;

        internal bool PromptCloseKeyboardShownForTests => _promptCloseKeyboard.gameObject.activeSelf;

        internal string PromptMessageForTests => _promptMessage.text;

        internal bool InputShowsEndForTests => _input.ShowingTextEnd;

        internal bool InputKeepsEndForTests => _input.KeepEndVisible;

        internal IReadOnlyList<TextMeshProUGUI> NoticeChipLabelsForTests => _noticeCharChips;

        internal TextMeshProUGUI NoticeMessageLabelForTests => _noticeMessage;

        internal string InputTextForTests => _input.Text;

        /// <summary>시험용: 입력창 글자가 바뀐 것처럼(TMP onValueChanged) 알린다. 화면 크기는 픽셀로 준다.</summary>
        internal void EditInputForTests(string text, int screenWidth, int screenHeight)
        {
            _input.SetTextSilently(text); // TMP는 알리기 전에 이미 글자를 바꿔 두었다
            OnInputEditedAt(text, screenWidth, screenHeight);
        }

        /// <summary>시험용: 프레임 끝(LateUpdate)처럼 입력창 지키기에 지금 글자와 화면 크기를 알린다.</summary>
        internal void FrameForTests(int screenWidth, int screenHeight, float deltaSeconds)
        {
            _inputKeeper.OnFrame(_input.Text, screenWidth, screenHeight, deltaSeconds);
        }

        // ───────────────────────── 그리기 ─────────────────────────

        private void Render()
        {
            var view = _session.View;

            switch (view.Phase)
            {
                case BattlePhase.Finished:
                    App.State.LastOutcome = _session.Outcome;
                    Leave(SceneNames.Result);
                    return;
                case BattlePhase.StartFailed:
                    App.State.PendingSetupNotice = GameText.NoStartWordSetup;
                    Leave(SceneNames.Setup);
                    return;
            }

            // 시간 표시는 매 프레임(엔진 timer 값).
            RenderTimer(view);

            if (view.InputRevision != _renderedInputRevision)
            {
                _renderedInputRevision = view.InputRevision;
                _input.SetTextSilently(view.InputText);
                _inputKeeper.Forget(view.InputText); // 세션이 일부러 바꾼 글자(낸 뒤 비움 등)는 되살리지 않는다
            }

            if (_session.Revision == _renderedRevision)
            {
                return;
            }

            _renderedRevision = _session.Revision;
            RequestRelayout(); // 안내 내용·단어 길이·연출 단계가 바뀌면 배치도 다시(같은 프레임의 LateUpdate)

            var playing = view.InputEnabled;
            _input.Interactable = playing;
            _submitButton.interactable = playing;
            _giveUpButton.interactable = playing;
            _forfeitButton.interactable = playing;

            var current = view.CurrentPlayer;
            var ending = view.Phase == BattlePhase.Ending;

            // 누구 차례인지: 글 + 테두리 색 + 배지 강조(색만으로 알리지 않는다).
            _turnLabel.text = ending ? GameText.MatchOverBanner : GameText.TurnOf(view.PlayerNames[current]);
            _turnLabel.color = ending ? UiColors.Text : UiColors.Player[current];
            _promptTurn.text = _turnLabel.text;
            _promptTurn.color = _turnLabel.color;
            _wordBorder.color = ending ? UiColors.Secondary : UiColors.Player[current];
            _currentWord.text = view.CurrentWord;

            for (var i = 0; i < 2; i++)
            {
                RenderBadge(i, view, active: i == current && !ending);
            }

            FillChips(_nextCharsRow, _nextCharChips, view.NextChars, _nextChipSize, NextChipsPerRow());
            RenderNotice(view, CurrentLayout);

            _giveUpDialog.Visible = view.Dialog == BattleDialog.ConfirmGiveUp;
            _forfeitDialog.Visible = view.Dialog == BattleDialog.ChooseForfeit;

            // 확인 창이 뜨면 키보드를 내린다(창의 버튼이 키보드에 가리지 않게). 회전 뒤 되살리기도 멈춘다.
            if (BattleScreenLayout.HasDialog(view))
            {
                ForgetKeyboardRestore();
                _input.Blur();
            }

            if (view.Phase == BattlePhase.Error)
            {
                if (view.EngineUnusable)
                {
                    App.State.Engine.Close(); // 시작 화면에서 다시 만든다
                }

                _errorDialog.Visible = true;
            }
        }

        private void RenderTimer(BattleViewState view)
        {
            // 대결이 끝나면(엔진 timer가 null) 숨긴다. 연출 중에도 숨긴다(배치가 칸을 비운다 — 기기 점검 G:
            // 연출 중 멈춘 "1초"가 "곧 끝나요"처럼 보였다). 보일 때는 늘 엔진 timer 값.
            var show = view.TimerVisible && _timerSlot;
            if (_timerGroup.gameObject.activeSelf != show)
            {
                _timerGroup.gameObject.SetActive(show);
            }

            if (!show)
            {
                return;
            }

            var seconds = (int)((System.Math.Max(0L, view.RemainingMs) + 999L) / 1000L);
            _timerDigits.text = view.LimitMs > 0 ? GameText.Seconds(seconds) : string.Empty;
            var ratio = view.LimitMs > 0 ? Mathf.Clamp01(view.RemainingMs / (float)view.LimitMs) : 0f;
            _timerFill.anchorMax = new Vector2(ratio, 1f);

            var low = view.TimeRunningLow;
            _timerCaption.gameObject.SetActive(_timerCaptionSlot);
            _timerCaption.text = low ? GameText.TimeRunningLow : GameText.RemainingTimeLabel;
            _timerCaption.color = low ? UiColors.Warning : UiColors.Text;
            _timerDigits.color = low ? UiColors.Warning : UiColors.Text;
            _timerFillImage.color = low ? UiColors.Warning : UiColors.Good;

            // 색만으로 알리지 않는다(kid-safety 3차 #1 — 좁은 세로는 문구가 없다): 숫자 굵게·한 단계 크게 + 막대 테두리. 깜빡이지 않는다.
            var look = TimerLook.For(low, _timerDigitsBase);
            var style = look.DigitsBold ? FontStyles.Bold : FontStyles.Normal;
            if (_timerDigits.fontStyle != style)
            {
                _timerDigits.fontStyle = style;
            }

            if (!Mathf.Approximately(_timerDigits.fontSize, look.DigitsSize))
            {
                _timerDigits.fontSize = look.DigitsSize;
            }

            if (_timerOutline.gameObject.activeSelf != look.BarOutline)
            {
                _timerOutline.gameObject.SetActive(look.BarOutline);
            }
        }

        /// <summary>
        /// 선수 배지: 이름 + 공격 성공 원 + "1 / 3". 차례인 쪽은 선수 색 바탕에 흰 글자(대비 5.2 이상).
        /// 성공은 채운 원, 아직은 속이 빈 고리 — 색이 아니라 모양으로도 다르다(kid-safety #7).
        /// </summary>
        private void RenderBadge(int player, BattleViewState view, bool active)
        {
            _badges[player].color = active ? UiColors.Player[player] : UiColors.Panel;
            _badgeNames[player].color = active ? UiColors.TextOnDark : UiColors.Player[player];
            _hitCounts[player].color = active ? UiColors.TextOnDark : UiColors.Text;

            var pips = _pips[player];
            var count = Mathf.Clamp(view.HitsToWin, 0, 9);
            while (pips.Count < count)
            {
                var pip = Ui.MakeImage("Pip" + pips.Count, _pipRows[player], UiColors.Disabled, ProceduralSprites.Ring);
                pips.Add(pip);
            }

            var hits = view.Hits.Count > player ? view.Hits[player] : 0;
            var on = active ? UiColors.TextOnDark : UiColors.Player[player];
            var off = active ? UiColors.TextOnDark : UiColors.Secondary;
            for (var k = 0; k < pips.Count; k++)
            {
                pips[k].gameObject.SetActive(k < count && !_badgesCompact);
                var filled = k < hits;
                pips[k].sprite = filled ? ProceduralSprites.Circle : ProceduralSprites.Ring;
                pips[k].color = filled ? on : off;
            }

            // 색 원만으로 알리지 않고 숫자로도("1 / 3", kid-safety #9).
            _hitCounts[player].text = view.HitsToWin > 0 ? GameText.HitCount(hits, view.HitsToWin) : string.Empty;
        }

        /// <summary>안내 판 내용 + 칸 안 배치. 배치가 아직 없으면(첫 프레임) 판을 숨긴다.</summary>
        private void RenderNotice(BattleViewState view, BattleLayout layout)
        {
            var notice = view.Notice;
            var show = notice.Kind != NoticeKind.None && layout != null && layout.NoticeVisible;
            if (_noticePanel.gameObject.activeSelf != show)
            {
                _noticePanel.gameObject.SetActive(show);
            }

            if (!show)
            {
                return;
            }

            var panel = layout.Notice;

            // 판 자체를 배치 사각형(화면 좌표 — 키보드 위)에 놓는다. 빠지면 판이 처음 자리(화면 가운데·키보드 뒤)에 남는다(기기 점검 D1).
            Ui.SetBox(_noticePanel.rectTransform, panel);
            var badge = HasNoticeBadge(notice, panel.Width);
            _noticeBadgeCircle.gameObject.SetActive(badge);
            _noticeBadge.text = notice.Icon == NoticeIcon.Hit ? "★" : "!";

            var title = NoticeTitle(view);
            _noticeTitle.color = notice.Player.HasValue ? UiColors.Player[notice.Player.Value] : UiColors.Primary;

            // 단어는 엔진이 실어 준 때만(notice.Word). 입력 문자열로 대신 띄우지 않는다(ADR-0020).
            var includeWord = layout.NoticeShowsWord;
            var parts = MeasureNoticeParts(view, panel.Width, includeWord, layout.NoticeChipsInside);
            var bodyX = badge ? NoticeBadgeInset : NoticeInset;
            var bodyW = Mathf.Max(0f, panel.Width - bodyX - (badge ? 16f : NoticeInset));

            // 위에서부터: 제목 → 문구 → 허용 첫 글자 칩("아래 글자로" — 문구 바로 아래) → 다시 띄운 단어(K-4).
            // 판이 글자보다 낮으면(NoticeCompact) 위아래 가운데를 맞추지 않고 위에서부터 둔다(문구가 먼저 보이게).
            // 판이 내용보다 조금 낮으면(안쪽 여백만 모자람 — BattleLayout.NoticePaddingTrimmed) 위아래 여백을 고르게 줄여 글자는 판 안에 온전히 둔다.
            var used = parts.Total;
            var content = used - 2 * NoticePadY;
            var y = panel.Height >= content ? (panel.Height + content) / 2f : panel.Height - NoticePadY;
            y = Place(_noticeTitle.rectTransform, title != null, parts.Title, bodyX, bodyW, y);
            _noticeTitle.text = title ?? string.Empty;
            y = Place(_noticeMessage.rectTransform, notice.Message.Length > 0, parts.Message, bodyX, bodyW, y);
            _noticeMessage.text = notice.Message;
            y = Place(_noticeCharsRow, parts.Chips > 0f, parts.Chips, bodyX, bodyW, y);
            if (parts.Chips > 0f)
            {
                FillChips(_noticeCharsRow, _noticeCharChips, view.NextChars, NoticeChipSize, NoticeChipsPerRow(view, bodyW));
            }

            Place(_noticeWord.rectTransform, parts.Word > 0f, parts.Word, bodyX, bodyW, y);
            _noticeWord.text = notice.Word ?? string.Empty;
        }

        /// <summary>안내 판 안 칩 줄의 한 줄 칩 수(글 폭 기준).</summary>
        private static int NoticeChipsPerRow(BattleViewState view, float bodyWidth)
        {
            return BattleLayout.ChipsPerRow(bodyWidth + BattleLayout.ChipInsetX, view.NextChars.Count, NoticeChipSize);
        }

        /// <summary>안내 판 안 한 줄을 위에서부터 놓는다. 다음 줄의 위 끝을 돌려준다.</summary>
        private static float Place(RectTransform rect, bool visible, float height, float x, float width, float top)
        {
            if (rect.gameObject.activeSelf != visible)
            {
                rect.gameObject.SetActive(visible);
            }

            if (!visible)
            {
                return top;
            }

            Ui.SetBox(rect, new LayoutBox(x, top - height, width, height));
            return top - height - NoticeSpacing;
        }

        private static bool HasNoticeBadge(BattleNotice notice, float panelWidth)
        {
            // 배지: 시작·차례 안내(Icon None)에는 띄우지 않는다(kid-safety #11). 판이 넓을 때만(좁으면 글을 넓게).
            return notice.Icon != NoticeIcon.None && panelWidth >= BattleLayout.NoticeBadgeMinWidth;
        }

        private static string NoticeTitle(BattleViewState view)
        {
            var notice = view.Notice;
            if (notice.Title == null)
            {
                return null;
            }

            // 이름과 제목을 나란히(조사를 붙이지 않는다).
            return notice.Player.HasValue ? view.PlayerNames[notice.Player.Value] + " " + notice.Title : notice.Title;
        }

        private readonly struct NoticeParts
        {
            public NoticeParts(float title, float message, float word, float chips)
            {
                Title = title;
                Message = message;
                Word = word;
                Chips = chips;
            }

            public float Title { get; }

            public float Message { get; }

            public float Word { get; }

            public float Chips { get; }

            public float Total
            {
                get
                {
                    var total = 2 * NoticePadY;
                    var count = 0;
                    foreach (var h in new[] { Title, Message, Word, Chips })
                    {
                        if (h > 0f)
                        {
                            total += h + (count > 0 ? NoticeSpacing : 0f);
                            count++;
                        }
                    }

                    return total;
                }
            }
        }

        /// <summary>안내 판 폭에서 각 줄 높이를 잰다(제목·문구는 실제 줄 수). includeWord가 거짓이면 다시 띄운 단어 줄을 접는다.</summary>
        private NoticeParts MeasureNoticeParts(BattleViewState view, float panelWidth, bool includeWord, bool includeChips = true)
        {
            var notice = view.Notice;
            if (notice.Kind == NoticeKind.None)
            {
                return new NoticeParts(0f, 0f, 0f, 0f);
            }

            var badge = HasNoticeBadge(notice, panelWidth);
            var bodyW = panelWidth - (badge ? NoticeBadgeInset + 16f : 2 * NoticeInset);
            var title = NoticeTitle(view);
            var titleH = 0f;
            if (title != null)
            {
                _noticeTitle.text = title;
                titleH = Mathf.Max(NoticeTitleHeight, Ui.PreferredHeight(_noticeTitle, bodyW));
            }

            var messageH = 0f;
            if (notice.Message.Length > 0)
            {
                _noticeMessage.text = notice.Message;
                messageH = Mathf.Max(NoticeMessageMin, Ui.PreferredHeight(_noticeMessage, bodyW));
            }

            var wordH = includeWord && notice.Word != null ? NoticeWordHeight : 0f;
            var chipsH = 0f;
            if (includeChips && notice.ShowNextChars && view.NextChars.Count > 0)
            {
                var per = NoticeChipsPerRow(view, bodyW);
                var rows = (view.NextChars.Count + per - 1) / per;
                chipsH = rows * NoticeChipHeight + (rows - 1) * BattleLayout.ChipRowGap;
            }
            return new NoticeParts(titleH, messageH, wordH, chipsH);
        }

        private float MeasureNotice(BattleViewState view, float panelWidth, bool includeWord)
        {
            return MeasureNoticeParts(view, panelWidth, includeWord).Total;
        }

        private void UpdateTrail(BattleViewState view, float width)
        {
            // 넘치면 오래된 단어부터 뺀다 — 가장 최근 단어는 늘 보인다(kid-safety #10).
            var prefix = view.Round > 0 ? GameText.RoundLabel(view.Round) : null;
            var available = Mathf.Max(0f, width - 8f);
            _trail.text = RecentWordsTrail.Build(prefix, view.RoundWords, available, s => Ui.PreferredWidth(_trail, s));
        }

        /// <summary>칩을 줄 단위로 놓는다(왼쪽 위부터, 한 줄 <paramref name="perRow"/>개 — 넘치면 다음 줄).</summary>
        private static void FillChips(RectTransform row, List<TextMeshProUGUI> chips, IReadOnlyList<string> chars, float size, int perRow)
        {
            while (chips.Count < chars.Count)
            {
                var chip = Ui.MakePanel("Chip" + chips.Count, row, UiColors.Chip);
                chip.raycastTarget = false;
                var label = Ui.MakeText("Char", chip.transform, string.Empty, size, UiColors.Primary, bold: true);
                Ui.Stretch(label.rectTransform);
                label.textWrappingMode = TextWrappingModes.NoWrap;
                label.overflowMode = TextOverflowModes.Overflow;
                chips.Add(label);
            }

            for (var i = 0; i < chips.Count; i++)
            {
                var visible = i < chars.Count;
                var chip = chips[i].transform.parent;
                chip.gameObject.SetActive(visible);
                chips[i].text = visible ? chars[i] : string.Empty;
                chips[i].fontSize = size;
                if (visible)
                {
                    var per = Mathf.Max(1, perRow);
                    var w = BattleLayout.ChipWidth(size);
                    var h = size + 8f;
                    Ui.SetTopLeft((RectTransform)chip, i % per * (w + BattleLayout.ChipGap), i / per * (h + BattleLayout.ChipRowGap), w, h);
                }
            }
        }

        // ───────────────────────── 배치 ─────────────────────────

        protected override void Relayout(ScreenMetrics metrics)
        {
            ApplyOrientation(metrics);
            var shape = metrics.Shape;
            var portrait = shape == ScreenShape.Portrait;
            var view = _session != null && !_startPending ? _session.View : null;

            BattleLayout layout;
            if (view != null)
            {
                layout = BattleScreenLayout.Compute(view, metrics, Measure(view));
            }
            else
            {
                layout = BattleLayout.Compute(new BattleLayoutRequest { Screen = metrics, WordLines = 1, AwaitingPortrait = _portraitWait.Pending });
            }

            CurrentLayout = layout;

            ApplyStage(layout, view);
            ApplyWord(layout);
            ApplyNextChars(layout, view);
            ApplyTimer(layout, view);
            if (view != null)
            {
                RenderNotice(view, layout);
            }
            else
            {
                _noticePanel.gameObject.SetActive(false);
            }

            ApplyInputRow(layout, portrait);
            ApplyTopBar(layout, view, portrait);
            ApplyPrompt(layout, metrics);

            // 확인 창: 안전 영역·키보드 위에서 남은 시간 칸을 피한 곳의 가운데(세로는 남은 시간이 위로 올라간다).
            var safe = metrics.Safe;
            var usable = new LayoutBox(safe.X, metrics.UsableBottom, safe.Width, safe.Top - metrics.UsableBottom);
            var region = DialogLayout.RegionAvoiding(usable, layout.Timer);
            _giveUpDialog.Arrange(shape, region);
            _forfeitDialog.Arrange(shape, region);
            _errorDialog.Arrange(shape, region);
        }

        /// <summary>배치 계산에 넘길 잰 값(폭 → 값 함수). 글자 칸 설정은 바꾸지 않는다.</summary>
        private BattleMeasures Measure(BattleViewState view)
        {
            var turnText = _turnLabel.text;
            var turnWidth = Ui.PreferredWidth(_turnLabel, turnText);
            var turnLine = UiSizes.TurnLabel * 1.45f;

            // 단어는 48dp로 잰다(그 아래로 줄이지 않고 두 줄로 — ADR-0028 §2). 지금 글자 크기의 폭을 비례로 바꾼다.
            var wordAtMin = _currentWord.fontSize > 0f
                ? Ui.PreferredWidth(_currentWord, _currentWord.text) * UiSizes.MinCoreWord / _currentWord.fontSize
                : 0f;

            return new BattleMeasures
            {
                NoticeFullAt = w => MeasureNotice(view, w, true),
                NoticeEssentialAt = w => MeasureNotice(view, w, false),
                WordLinesAt = w => wordAtMin <= w ? 1 : 2,
                TurnLinesAt = w =>
                {
                    if (turnWidth <= w || w <= 1f)
                    {
                        return 1;
                    }

                    var raw = _turnLabel.GetPreferredValues(turnText, w, 0f).y;
                    return Mathf.Max(1, Mathf.RoundToInt(raw / turnLine));
                },
                TurnWidth = turnWidth,
                TimerCaptionWidth = Mathf.Max(Ui.PreferredWidth(_timerCaption, GameText.RemainingTimeLabel),
                    Ui.PreferredWidth(_timerCaption, GameText.TimeRunningLow)),
                NextCaptionWidth = Ui.PreferredWidth(_nextCaption, GameText.NextCharsLabel),
                GiveUpWidth = PortraitButtonWidth(_giveUpButton, UiSizes.MinNoticeAndButton),
                SubmitWidth = PortraitButtonWidth(_submitButton, UiSizes.Button),
                AwaitingPortrait = _portraitWait.Pending,
            };
        }

        /// <summary>세로 버튼 폭(글자 <paramref name="fontSize"/>로 잰 폭 + 안쪽 여백 12 × 2 + 4, 대결 버튼 최소 64dp).</summary>
        private static float PortraitButtonWidth(Button button, float fontSize)
        {
            var label = Ui.LabelOf(button);
            var width = label.fontSize > 0f ? Ui.PreferredWidth(label, label.text) * fontSize / label.fontSize : 0f;
            return Mathf.Max(UiSizes.MinBattleButton, Mathf.Ceil(width) + 28f);
        }

        private void ApplyStage(BattleLayout layout, BattleViewState view)
        {
            // 접힌 무대도 객체는 켜 둔다(투명) — 타격이 오면 스테이지 코루틴이 바로 돌고, 이 프레임 끝에 펼친 칸에서 그린다.
            var box = layout.Stage.IsEmpty
                ? new LayoutBox(layout.Content.X, layout.Content.Y, layout.Content.Width, BattleLayout.StageMinHeight)
                : layout.Stage;
            Ui.SetBox(_stageArea, box);
            _stageGroup.alpha = layout.StageVisible ? 1f : 0f;

            // 무대는 늘 맨 아래 층(배경 바로 위). 연출 중 입력 줄 자리를 쓸 때는 입력 줄을 투명하게 한다(ApplyInputRow).
            if (_stageArea.GetSiblingIndex() != 1)
            {
                _stageArea.SetSiblingIndex(1);
            }

            var trailHeight = Ui.LineHeight(UiSizes.Small) + 1;
            var showTrail = layout.StageVisible && !layout.StageExpanded && box.Height >= BattleLayout.StageMinHeight + trailHeight;
            _trail.gameObject.SetActive(showTrail);
            Ui.Stretch(_tankArea, 0, 0, 0, showTrail ? trailHeight : 0);
            if (showTrail && view != null)
            {
                UpdateTrail(view, box.Width);
            }
        }

        private void ApplyWord(BattleLayout layout)
        {
            _wordBorder.gameObject.SetActive(layout.WordVisible);
            if (layout.WordVisible)
            {
                Ui.SetBox(_wordBorder.rectTransform, layout.WordPanel);
            }

            // 차례 글(24dp — kid-safety #6): 단어 칸과 따로 놓인다(가로 좁은 배치는 오른쪽 열). 칸이 비면 숨긴다(연출·회전 안내).
            var showTurn = !layout.Turn.IsEmpty;
            _turnLabel.gameObject.SetActive(showTurn);
            if (showTurn)
            {
                Ui.SetBox(_turnLabel.rectTransform, layout.Turn);
                _turnLabel.alignment = layout.Arrangement == BattleArrangement.LandscapeKeyboard
                    ? TextAlignmentOptions.Center
                    : TextAlignmentOptions.MidlineLeft;
            }

            var showWord = !layout.Word.IsEmpty;
            _currentWord.gameObject.SetActive(showWord);
            if (!showWord)
            {
                return;
            }

            Ui.SetBox(_currentWord.rectTransform, layout.Word);
            if (layout.Word.Height >= 2 * BattleLayout.WordLine - 1f)
            {
                // 두 줄 자리: 48dp 고정, 띄어쓰기에서 줄 바꿈.
                _currentWord.enableAutoSizing = false;
                _currentWord.fontSize = UiSizes.MinCoreWord;
                _currentWord.textWrappingMode = TextWrappingModes.Normal;
            }
            else
            {
                _currentWord.textWrappingMode = TextWrappingModes.NoWrap;
                Ui.AutoSize(_currentWord, UiSizes.MinCoreWord, UiSizes.CoreWord);
            }

            _currentWord.alignment = TextAlignmentOptions.MidlineLeft;
        }

        /// <summary>
        /// ④ 첫 글자 칸: 단어 칸이 보이든 말든 배치대로 둔다(연출 중 칩이 무대 위에 떠 있던 문제 — 기기 점검 D).
        /// [이 글자로 시작해요(18dp, 줄 수는 배치가 정함)] / [칩(48~56dp)] — 겹치지 않게 위에서부터(기기 점검 F).
        /// </summary>
        private void ApplyNextChars(BattleLayout layout, BattleViewState view)
        {
            var panel = !layout.NextPanel.IsEmpty
                ? layout.NextPanel
                : layout.Arrangement == BattleArrangement.LandscapeKeyboard ? layout.NextChars : LayoutBox.Empty;
            _nextPanel.gameObject.SetActive(!panel.IsEmpty);
            if (!panel.IsEmpty)
            {
                Ui.SetBox(_nextPanel.rectTransform, panel);
            }

            var box = layout.NextChars;
            _nextGroup.gameObject.SetActive(!box.IsEmpty);
            if (box.IsEmpty)
            {
                return;
            }

            Ui.SetBox(_nextGroup, box);
            var lines = Mathf.Max(1, layout.NextCaptionLines);
            var captionH = lines * BattleLayout.CaptionLine;
            _nextCaption.textWrappingMode = lines > 1 ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            Ui.TopBand(_nextCaption.rectTransform, 4f, captionH, 8f, 4f);

            var chipsTop = 4f + captionH + 2f;
            var available = box.Height - chipsTop - 4f;
            var count = view != null ? Mathf.Max(1, view.NextChars.Count) : 1;
            var per = Mathf.Max(1, Mathf.Min(layout.NextChipsPerRow, count));
            var rows = (count + per - 1) / per;
            var byHeight = Mathf.Floor((available - (rows - 1) * BattleLayout.ChipRowGap) / rows - 8f);
            var byWidth = Mathf.Floor((box.Width - BattleLayout.ChipInsetX - (per - 1) * BattleLayout.ChipGap) / per - 16f);
            _nextChipSize = Mathf.Clamp(Mathf.Min(byHeight, byWidth), UiSizes.MinCoreWord, UiSizes.NextChar);
            Ui.Stretch(_nextCharsRow, 8f, 4f, 4f, chipsTop);
            if (view != null)
            {
                FillChips(_nextCharsRow, _nextCharChips, view.NextChars, _nextChipSize, per);
            }
        }

        private int NextChipsPerRow()
        {
            return CurrentLayout != null ? CurrentLayout.NextChipsPerRow : 3;
        }

        private void ApplyTimer(BattleLayout layout, BattleViewState view)
        {
            _timerSlot = !layout.Timer.IsEmpty;
            if (!_timerSlot)
            {
                _timerGroup.gameObject.SetActive(false);
                return;
            }

            Ui.SetBox(_timerGroup, layout.Timer);
            _timerCaptionSlot = layout.TimerCaptionVisible;
            var inner = TimerLayout.Compute(layout.Timer.Width, layout.Timer.Height, layout.TimerCaptionVisible);
            _timerCaption.gameObject.SetActive(_timerCaptionSlot);
            if (_timerCaptionSlot)
            {
                Ui.SetBox(_timerCaption.rectTransform, inner.Caption);
            }

            Ui.SetBox(_timerDigits.rectTransform, inner.Digits);
            Ui.SetBox(_timerTrack, inner.Bar);
            Ui.SetBox(_timerOutline.rectTransform, TimerLook.OutlineAround(inner.Bar));
            _timerDigitsBase = inner.DigitsSize;
            _timerDigits.fontSize = TimerLook.For(view != null && view.TimeRunningLow, inner.DigitsSize).DigitsSize;
            if (view != null)
            {
                RenderTimer(view);
            }
        }

        private void ApplyInputRow(BattleLayout layout, bool portrait)
        {
            Ui.SetBox(_inputRow, layout.Input);

            // 연출 중 무대·안내가 입력 줄 자리를 쓸 때: 투명 + 누름 막기(객체는 그대로라 초점·키보드가 남는다).
            _inputGroup.alpha = layout.InputCovered ? 0f : 1f;
            _inputGroup.blocksRaycasts = !layout.InputCovered;

            // 칸은 배치가 준 사각형 그대로. 세로 ['모르겠어요'][입력창][내기], 좁은 폭은 [입력창][내기] + '모르겠어요'는 남은 시간 옆,
            // 가로 [입력창][내기]['모르겠어요'] (ADR-0028 §4·§5, ADR-0036). 객체는 그대로, 자리만 옮긴다.
            Ui.SetBox(_input.RectTransform, layout.InputField.RelativeTo(layout.Input));
            Ui.SetBox((RectTransform)_submitButton.transform, layout.Submit.RelativeTo(layout.Input));

            var showGiveUp = !layout.GiveUp.IsEmpty;
            if (_giveUpButton.gameObject.activeSelf != showGiveUp)
            {
                _giveUpButton.gameObject.SetActive(showGiveUp);
            }

            if (showGiveUp)
            {
                Ui.SetBox((RectTransform)_giveUpButton.transform, layout.GiveUp);
            }

            var giveUpCovered = layout.GiveUpInInputRow && layout.InputCovered;
            _giveUpGroup.alpha = giveUpCovered ? 0f : 1f;
            _giveUpGroup.blocksRaycasts = !giveUpCovered;

            var giveUpLabel = Ui.LabelOf(_giveUpButton);
            giveUpLabel.fontSize = portrait ? UiSizes.MinNoticeAndButton : UiSizes.Button;
            giveUpLabel.textWrappingMode = TextWrappingModes.NoWrap;
            var submitLabel = Ui.LabelOf(_submitButton);
            submitLabel.fontSize = portrait ? UiSizes.Button : 32f;
            _input.FontSize = portrait ? UiSizes.MinInputText : UiSizes.InputText;

            // 입력창이 글자 4자 칸보다 좁으면(360dp 세로에서 '모르겠어요'가 입력 줄에 있을 때 88dp) 친 글자의 끝(커서 쪽)을 보인다.
            _input.KeepEndVisible = layout.InputField.Width < BattleLayout.MinInputFieldWidth;
        }

        private void ApplyTopBar(BattleLayout layout, BattleViewState view, bool portrait)
        {
            _forfeitButton.gameObject.SetActive(layout.TopBarVisible);
            if (layout.TopBarVisible)
            {
                Ui.SetBox((RectTransform)_forfeitButton.transform, layout.Forfeit);
                Ui.LabelOf(_forfeitButton).fontSize = UiSizes.MinNoticeAndButton;
            }

            var visible = layout.BadgesVisible;
            var compact = layout.BadgesCompact;
            var compactChanged = compact != _badgesCompact;
            _badgesCompact = compact;
            for (var i = 0; i < 2; i++)
            {
                _badges[i].gameObject.SetActive(visible);
            }

            if (!visible)
            {
                return;
            }

            var boxes = new[] { layout.Badge0, layout.Badge1 };
            var nameH = Ui.LineHeight(UiSizes.Small);
            for (var i = 0; i < 2; i++)
            {
                var box = boxes[i];
                Ui.SetBox(_badges[i].rectTransform, box);
                var inner = new LayoutBox(0, 0, box.Width, box.Height).Inset(8f, 2f, 8f, 2f);

                if (compact)
                {
                    // 점수 한 줄(키보드 위가 좁을 때 — kid-safety #3): [이름 | 1 / 3]. 원은 숨긴다(숫자가 있다).
                    var lineY = inner.Y + (inner.Height - nameH) / 2f;
                    Ui.SetBox(_hitCounts[i].rectTransform, new LayoutBox(inner.Right - BadgeCountWidth, lineY, BadgeCountWidth, nameH));
                    Ui.SetBox(_badgeNames[i].rectTransform, new LayoutBox(inner.X, lineY, inner.Width - BadgeCountWidth - 4f, nameH));
                    _pipRows[i].gameObject.SetActive(false);
                    continue;
                }

                _pipRows[i].gameObject.SetActive(true);

                // [이름] / [원 … | 1 / 3] — 위아래 가운데.
                var contentH = nameH + nameH;
                var top = inner.Y + (inner.Height + contentH) / 2f;
                Ui.SetBox(_badgeNames[i].rectTransform, new LayoutBox(inner.X, top - nameH, inner.Width, nameH));
                var rowY = top - nameH - nameH;
                Ui.SetBox(_hitCounts[i].rectTransform, new LayoutBox(inner.Right - BadgeCountWidth, rowY, BadgeCountWidth, nameH));
                var pipsW = inner.Width - BadgeCountWidth - 4f;
                Ui.SetBox(_pipRows[i], new LayoutBox(inner.X, rowY, pipsW, nameH));

                // 원 크기: 칸에 맞춰(3개면 16dp까지, 많으면 작게). 숫자("1 / 3")가 옆에 따로 있다.
                var count = view != null ? Mathf.Clamp(view.HitsToWin, 0, 9) : 0;
                var gap = 3f;
                var size = count > 0 ? Mathf.Clamp(Mathf.Floor((pipsW - (count - 1) * gap) / count), 4f, portrait ? 14f : 18f) : 14f;
                _pipRows[i].GetComponent<HorizontalLayoutGroup>().spacing = gap;
                foreach (var pip in _pips[i])
                {
                    Ui.Size(pip, size, size);
                }
            }

            if (compactChanged && view != null)
            {
                var ending = view.Phase == BattlePhase.Ending;
                for (var i = 0; i < 2; i++)
                {
                    RenderBadge(i, view, active: i == view.CurrentPlayer && !ending);
                }
            }
        }

        /// <summary>회전 안내: [차례 글 / "세로로 돌려 주세요" / 키보드 닫기]. 남은 시간은 옆 칸에 그대로 보인다(kid-safety #4·#5).</summary>
        private void ApplyPrompt(BattleLayout layout, ScreenMetrics metrics)
        {
            _prompt.gameObject.SetActive(layout.PromptVisible);
            if (!layout.PromptVisible)
            {
                return;
            }

            Ui.SetBox(_prompt.rectTransform, layout.Prompt);
            Ui.SetBox(_promptTurn.rectTransform, layout.PromptTurn);
            Ui.SetBox(_promptMessage.rectTransform, layout.PromptMessage);

            // 키보드가 떠 있을 때만(키보드 없이도 좁은 화면이면 닫을 것이 없다).
            var showButton = metrics.KeyboardOpen && !layout.PromptButton.IsEmpty;
            _promptCloseKeyboard.gameObject.SetActive(showButton);
            if (showButton)
            {
                Ui.SetBox((RectTransform)_promptCloseKeyboard.transform, layout.PromptButton);
            }
        }

        // ───────────────────────── 만들기 ─────────────────────────

        private void BuildStage()
        {
            _stageArea = Ui.Rect("StageArea", Root);
            _stageGroup = _stageArea.gameObject.AddComponent<CanvasGroup>();
            _stageGroup.blocksRaycasts = false;
            _stageGroup.interactable = false;

            // 위 한 줄: "2번째 판   … → 기차 → 차표"(이번 판 단어). 무대가 넉넉할 때만. 넘치면 오래된 단어부터 뺀다(RecentWordsTrail).
            var trailHeight = Ui.LineHeight(UiSizes.Small) + 1;
            _trail = Ui.MakeText("Trail", _stageArea, string.Empty, UiSizes.Small, UiColors.Secondary);
            Ui.TopBand(_trail.rectTransform, 0, trailHeight);
            _trail.textWrappingMode = TextWrappingModes.NoWrap;
            _trail.overflowMode = TextOverflowModes.Overflow;

            // 탱크 자리는 맨 뒤에 만들어 단어 줄보다 위 층(효과 글자 "철퍽!"이 가려지지 않게). 효과 글자는 이 안에 머문다.
            _tankArea = Ui.Rect("TankArea", _stageArea);
            Ui.Stretch(_tankArea, 0, 0, 0, trailHeight);
        }

        private void BuildWordCard()
        {
            // 선수 색 테두리(바깥 판) + 흰 안쪽 판. 글자(차례·단어)는 판과 따로 Root에 둔다(배치가 칸을 따로 준다).
            _wordBorder = Ui.MakePanel("WordCard", Root, UiColors.Player[0]);
            _wordBorder.raycastTarget = false;
            var inner = Ui.MakePanel("Inner", _wordBorder.transform, UiColors.DialogPanel);
            inner.raycastTarget = false;
            Ui.Stretch(inner.rectTransform, Border, Border, Border, Border);

            _currentWord = Ui.MakeText("Word", Root, string.Empty, UiSizes.CoreWord, UiColors.Text, TextAlignmentOptions.MidlineLeft, bold: true);
            Ui.AutoSize(_currentWord, UiSizes.MinCoreWord, UiSizes.CoreWord);
            _currentWord.textWrappingMode = TextWrappingModes.NoWrap;
            _currentWord.raycastTarget = false;

            _turnLabel = Ui.MakeText("Turn", Root, string.Empty, UiSizes.TurnLabel, UiColors.Text, TextAlignmentOptions.MidlineLeft, bold: true);
            _turnLabel.textWrappingMode = TextWrappingModes.Normal;
            _turnLabel.raycastTarget = false;
        }

        private void BuildNextChars()
        {
            _nextPanel = Ui.MakePanel("NextPanel", Root, UiColors.Panel);
            _nextPanel.raycastTarget = false;

            _nextGroup = Ui.Rect("Next", Root);
            _nextCaption = Ui.MakeText("Caption", _nextGroup, GameText.NextCharsLabel, UiSizes.Small, UiColors.Secondary, TextAlignmentOptions.TopLeft);
            _nextCaption.textWrappingMode = TextWrappingModes.NoWrap;
            _nextCharsRow = Ui.Rect("Chars", _nextGroup); // 칩은 FillChips가 줄 단위로 놓는다(3개면 두 줄일 수 있다)
        }

        private void BuildNotice()
        {
            _noticePanel = Ui.MakePanel("Notice", Root, UiColors.NoticeBackground);
            _noticePanel.raycastTarget = false;

            _noticeBadgeCircle = Ui.MakeImage("Badge", _noticePanel.transform, UiColors.Accent, ProceduralSprites.Circle);
            Ui.Place(_noticeBadgeCircle.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(16, 0), new Vector2(56, 56));
            _noticeBadge = Ui.MakeText("Glyph", _noticeBadgeCircle.transform, "!", 32f, UiColors.TextOnDark, bold: true);
            Ui.Stretch(_noticeBadge.rectTransform);

            // 줄은 RenderNotice가 위에서부터 직접 놓는다(제목 → 문구 → 다시 띄운 단어 → 허용 첫 글자 칩).
            _noticeTitle = Ui.MakeText("Title", _noticePanel.transform, string.Empty, UiSizes.Button, UiColors.Primary, TextAlignmentOptions.MidlineLeft,
                bold: true);
            _noticeTitle.textWrappingMode = TextWrappingModes.Normal;

            // 문구 칸 높이는 실제 줄 수로 잰다(2줄이면 78 — "…"로 잘리지 않는다).
            _noticeMessage = Ui.MakeText("Message", _noticePanel.transform, string.Empty, UiSizes.Notice, UiColors.Text, TextAlignmentOptions.MidlineLeft);
            _noticeMessage.overflowMode = TextOverflowModes.Overflow;

            _noticeWord = Ui.MakeText("Word", _noticePanel.transform, string.Empty, UiSizes.NoticeWord, UiColors.Text, TextAlignmentOptions.MidlineLeft,
                bold: true);
            _noticeWord.textWrappingMode = TextWrappingModes.NoWrap;
            Ui.AutoSize(_noticeWord, UiSizes.MinNoticeAndButton, UiSizes.NoticeWord);

            _noticeCharsRow = Ui.Rect("Chars", _noticePanel.transform);
            _noticePanel.gameObject.SetActive(false);
        }

        private void BuildInputRow()
        {
            // 칸 자리는 배치(BattleLayout.InputField·Submit·GiveUp)가 정한다. '모르겠어요'는 좁은 폭에서 입력 줄을 떠나므로 Root에 둔다.
            var row = Ui.Rect("InputRow", Root);
            _inputRow = row;
            _inputGroup = row.gameObject.AddComponent<CanvasGroup>();

            _input = WordInputBox.Create(row, GameText.InputPlaceholder, UiSizes.InputText);
            _input.Edited += OnInputEdited;
            _input.Submitted += _ => OnSubmit();

            _submitButton = Ui.MakeButton("Submit", row, GameText.SubmitButton, UiColors.Good, OnSubmit, 32f);

            _giveUpButton = Ui.MakeButton("GiveUp", Root, GameText.GiveUpButton, UiColors.Accent, () => _session?.RequestGiveUp());
            _giveUpGroup = _giveUpButton.gameObject.AddComponent<CanvasGroup>();
        }

        private void BuildTopBar()
        {
            _forfeitButton = Ui.MakeButton("Forfeit", Root, GameText.ForfeitButton, UiColors.Secondary, () => _session?.RequestForfeit(),
                UiSizes.MinNoticeAndButton);
            Ui.LabelOf(_forfeitButton).textWrappingMode = TextWrappingModes.NoWrap;

            for (var i = 0; i < 2; i++)
            {
                var badge = Ui.MakePanel("Badge" + i, Root, UiColors.Panel);
                badge.raycastTarget = false;
                _badges[i] = badge;

                _badgeNames[i] = Ui.MakeText("Name", badge.transform, string.Empty, UiSizes.Small, UiColors.Player[i], TextAlignmentOptions.Left, bold: true);
                _badgeNames[i].textWrappingMode = TextWrappingModes.NoWrap;

                _pipRows[i] = Ui.Rect("Pips", badge.transform);
                var row = Ui.Row(_pipRows[i], 3);
                row.childForceExpandWidth = false;
                row.childForceExpandHeight = false;
                row.childControlWidth = true; // 원 크기는 LayoutElement(Ui.Size)로 정한다
                row.childControlHeight = true;
                row.childAlignment = TextAnchor.MiddleLeft;

                _hitCounts[i] = Ui.MakeText("HitCount", badge.transform, string.Empty, UiSizes.Small, UiColors.Text, TextAlignmentOptions.Right, bold: true);
                _hitCounts[i].textWrappingMode = TextWrappingModes.NoWrap;
            }
        }

        private void BuildPrompt()
        {
            // 가로 좁은 배치도 들어가지 않을 때만(BattleLayout.RotatePrompt). 시간은 계속 흐르므로 남은 시간 칸은 옆에 보인다.
            _prompt = Ui.MakePanel("RotatePrompt", Root, UiColors.NoticeBackground);
            _prompt.raycastTarget = true; // 아래에 깔린 입력 줄을 잘못 누르지 않게

            _promptTurn = Ui.MakeText("Turn", _prompt.transform, string.Empty, UiSizes.TurnLabel, UiColors.Text, bold: true);
            _promptTurn.textWrappingMode = TextWrappingModes.Normal;

            _promptMessage = Ui.MakeText("Message", _prompt.transform, GameText.RotateToPortrait, UiSizes.Notice, UiColors.Text, bold: true);
            _promptMessage.textWrappingMode = TextWrappingModes.Normal;

            _promptCloseKeyboard = Ui.MakeButton("CloseKeyboard", _prompt.transform, GameText.CloseKeyboardButton, UiColors.Primary, OnCloseKeyboard,
                UiSizes.MinNoticeAndButton);
            Ui.LabelOf(_promptCloseKeyboard).textWrappingMode = TextWrappingModes.NoWrap;
            _prompt.gameObject.SetActive(false);
        }

        private void BuildTimer()
        {
            var group = Ui.MakePanel("Timer", Root, UiColors.Panel);
            group.raycastTarget = false;
            _timerGroup = group.rectTransform;
            _timerGroup.gameObject.SetActive(false); // 첫 timer가 오면 보인다

            // 칸 안의 배치는 TimerLayout(넓으면 [문구·막대 | 숫자], 좁으면 [문구] / [막대 | 숫자]).
            // 칸 폭은 긴 문구("시간이 얼마 안 남았어요")가 한 줄에 들어가게 배치가 정한다(기기 점검 E).
            _timerCaption = Ui.MakeText("Caption", group.transform, GameText.RemainingTimeLabel, UiSizes.Small, UiColors.Text, TextAlignmentOptions.Left);
            _timerCaption.textWrappingMode = TextWrappingModes.NoWrap;

            // 숫자는 보통 굵기, 경고 때만 굵게·한 단계 크게(TimerLook — 모양으로도 알린다).
            _timerDigits = Ui.MakeText("Digits", group.transform, string.Empty, UiSizes.TimerDigits, UiColors.Text, TextAlignmentOptions.Right);
            _timerDigits.textWrappingMode = TextWrappingModes.NoWrap;

            // 막대 테두리(경고 때만, 막대 뒤 층). 진한 글자색 — 경고 색 막대와 구분된다.
            _timerOutline = Ui.MakePanel("TrackOutline", group.transform, UiColors.Text);
            _timerOutline.raycastTarget = false;
            _timerOutline.gameObject.SetActive(false);

            var track = Ui.MakePanel("Track", group.transform, UiColors.Disabled);
            track.raycastTarget = false;
            _timerTrack = track.rectTransform;
            _timerFillImage = Ui.MakePanel("Fill", track.transform, UiColors.Good);
            _timerFillImage.raycastTarget = false;
            _timerFill = _timerFillImage.rectTransform;
            _timerFill.anchorMin = Vector2.zero;
            _timerFill.anchorMax = Vector2.one;
            _timerFill.offsetMin = Vector2.zero;
            _timerFill.offsetMax = Vector2.zero;
        }

        private void BuildDialogs()
        {
            // '모르겠어요' 확인 — 묻는 동안에도 시간은 흐른다(남은 시간 칸은 창에 가려지지 않는다).
            // 문구는 game-rules.md §9.1 "이번 차례를 넘길까요? 넘기면 친구가 공격에 성공해요"를 제목·설명 두 줄로.
            _giveUpDialog = DialogView.Create(Root, "GiveUpDialog");
            _giveUpDialog.AddText("Title", GameText.GiveUpConfirmTitle, 30f, UiColors.Text, bold: true);
            _giveUpDialog.AddText("Note", GameText.GiveUpConfirmNote, UiSizes.Notice, UiColors.Text);
            _giveUpDialog.AddButton("No", GameText.GiveUpConfirmNo, UiColors.Primary, () => _session?.CancelDialog(), UiSizes.MinNoticeAndButton);
            _giveUpDialog.AddButton("Yes", GameText.GiveUpConfirmYes, UiColors.Accent, () => _session?.ConfirmGiveUp(), UiSizes.MinNoticeAndButton);

            // "그만하기" — 누가 그만하는지 고른다(그만한 쪽의 상대가 이긴다 — 엔진 기준. 화면은 승자를 보이지 않는다 — ADR-0027).
            _forfeitDialog = DialogView.Create(Root, "ForfeitDialog");
            _forfeitDialog.AddText("Title", GameText.ForfeitTitle, 30f, UiColors.Text, bold: true);
            _forfeitDialog.AddText("Note", GameText.ForfeitNote, UiSizes.Body, UiColors.Secondary);
            for (var i = 0; i < 2; i++)
            {
                var player = i;
                var button = _forfeitDialog.AddButton("Player" + player, string.Empty, UiColors.Player[player], () => _session?.ConfirmForfeit(player),
                    UiSizes.MinNoticeAndButton);
                _forfeitNames[player] = Ui.LabelOf(button);
            }

            _forfeitDialog.AddButton("Continue", GameText.ForfeitContinue, UiColors.Good, () => _session?.CancelDialog(), UiSizes.MinNoticeAndButton);

            // 엔진 오류(아이를 탓하지 않고 어른에게 알린다).
            _errorDialog = DialogView.Create(Root, "ErrorDialog");
            _errorDialog.AddText("Message", GameText.BattleError, UiSizes.Notice, UiColors.Text);
            _errorDialog.AddButton("Home", GameText.GoHome, UiColors.Primary, () => Leave(SceneNames.Title));
        }
    }
}
