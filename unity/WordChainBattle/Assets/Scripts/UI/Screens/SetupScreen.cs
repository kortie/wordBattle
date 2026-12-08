// 설정 화면: 한 화면에 한 가지 일만 — 3쪽으로 나눴다.
//   1쪽 "누가 대결할까요?": 선수 이름(목록에서 고르기, 자유 입력 없음), 종목(탱크만 활성).
//   2쪽 "단어 규칙"(어른용): 두음 정/역, 한방단어 허용, 방언·북한어·옛말·우리말샘 전용.
//   3쪽 "금지 설정"(어른용): 기본 안전 프리셋 5종(항상 막힘, 끌 수 없음 — 표시만), 선택 카테고리 추가, 금지어 입력.
// 버튼 글자는 모두 24dp 이상(UiSizes.MinNoticeAndButton — kid-safety #10).
// 배치(ADR-0028 §3): SetupLayout이 [제목][어른 안내][스크롤 칸][아래 버튼 줄]을 나눈다. 쪽 내용은 스크롤 칸 안에 위에서부터 쌓는다
//   — 가로(폭 600dp 이상)는 2단, 세로는 1단(3쪽은 금지어 입력을 맨 위에). 칸 높이는 글자를 재서 정한다(넘치면 스크롤, 글자를 줄이지 않는다).
//   금지어를 입력하느라 키보드가 뜨면 버튼 줄·안내를 숨기고 스크롤 칸을 키보드 위로 줄인다. 회전하면 위치만 옮긴다.
// 화면 꾸미기(ADR-0040): 1쪽 맨 아래 [강아지][토끼][코끼리]. 누르면 바로 바뀌고 기기에 저장한다(앱 전체, 대결 설정과 무관 — start_match에 넣지 않는다).
//   테마를 바꿔도 입력한 값·쪽은 그대로(요소를 다시 만들지 않고 색·무늬·귀·얼굴만 바꾼다). 대결 중에는 바꿀 수 없다(대결 화면에 없다).
// 제한시간 설정은 없다(20초 고정, ADR-0013). 금지어 목록은 기본으로 접어 둔다(대결 화면에는 어디에도 나오지 않는다 — ADR-0014).
using System;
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
    public sealed class SetupScreen : ScreenBase
    {
        private const int PageCount = 3;

        /// <summary>설정 화면의 작은 버튼 글자(켜고 끄기, 종목, 목록 버튼). 24dp 이상.</summary>
        private const float SmallButtonText = UiSizes.MinNoticeAndButton;

        private readonly List<Action> _refreshers = new List<Action>();
        private readonly RectTransform[] _pages = new RectTransform[PageCount];
        private readonly List<Section>[] _sections = { new List<Section>(), new List<Section>(), new List<Section>() };

        /// <summary>묶음 대신 직접 배치하는 쪽(폭 → 내용 높이). 1쪽은 PlayersPageLayout을 쓴다.</summary>
        private readonly Func<float, float>[] _customPages = new Func<float, float>[PageCount];
        private ScrollRect _scroll;
        private RectTransform _content;
        private RectTransform _navMain;
        private RectTransform _navStart;
        private bool _keyboardWasOpen;
        private TextMeshProUGUI _header;
        private TextMeshProUGUI _adultNote;
        private TextMeshProUGUI _setupNotice;
        private Button _prev;
        private Button _next;
        private Button _start;
        private WordInputBox _bannedInput;
        private TextMeshProUGUI _bannedCount;
        private TextMeshProUGUI _bannedList;
        private Button _toggleList;
        private bool _listVisible;
        private int _page;
        private MascotView _headerFace;
        private readonly List<ThemeButton> _themeButtons = new List<ThemeButton>();
        private MatchSetup _setupOverride;
        private IIntPrefs _prefsOverride;

        private MatchSetup Setup => _setupOverride ?? App.State.Setup;

        /// <summary>테마 고르기 버튼 하나(시험용).</summary>
        internal sealed class ThemeButton
        {
            public UiTheme Theme;
            public Button Button;
            public MascotView Face;
            public TextMeshProUGUI Name;
            public TextMeshProUGUI Selected;
            public ThemeButtonLayout Layout;
        }

        internal IReadOnlyList<ThemeButton> ThemeButtons => _themeButtons;

        internal MascotView HeaderFace => _headerFace;

        internal Button StartButton => _start;

        internal int CurrentPage => _page;

        /// <summary>시험용: 앱 뿌리 없이 설정 값과 저장소를 넣어 만든다.</summary>
        internal void BuildForTests(MatchSetup setup, IIntPrefs prefs)
        {
            _setupOverride = setup;
            _prefsOverride = prefs;
            BuildForTests();
        }

        /// <summary>시험용: 쪽을 보이고 화면 값으로 배치한다.</summary>
        internal void ShowPageForTests(int page, ScreenMetrics metrics)
        {
            ShowPage(page);
            Relayout(metrics);
        }

        /// <summary>시험용: 테마 버튼을 누른 것과 같다.</summary>
        internal void SelectThemeForTests(UiTheme theme)
        {
            SelectTheme(theme);
        }

        protected override bool UsesKeyboard => true;

        protected override void Build()
        {
            // 칸 높이는 한 줄 높이(글자 × 1.5) 이상: 제목 40dp → 60.
            // 쪽 제목은 꾸밈 글꼴(고정 문구 셋 가운데 하나 — GameText.DisplayStrings). 32dp 아래로 줄이지 않는다(kid-safety 2026-12-07).
            _header = Ui.MakeDisplayText("Header", Root, string.Empty, 40f, UiColors.Primary);
            _header.textWrappingMode = TextWrappingModes.NoWrap;
            Ui.AutoSize(_header, KoreanFont.DisplayMinSize, 40f);

            _adultNote = Ui.MakeText("AdultNote", Root, GameText.AdultOnlyNote, UiSizes.Body, UiColors.Secondary);

            // 쪽 제목 옆 작은 얼굴(40dp, 움직이지 않음). 자리가 될 때만 보인다(SetupLayout.HeaderFace).
            _headerFace = MascotView.Create("HeaderFace", Root, UiThemes.Current, animate: false);

            _scroll = Ui.MakeScroll("Pages", Root, out _content);
            for (var i = 0; i < PageCount; i++)
            {
                _pages[i] = Ui.Rect("Page" + i, _content);
                Ui.SetTopLeft(_pages[i], 0, 0, 0, 0);
            }

            BuildPlayersPage(0, _pages[0]);
            BuildRulesPage(1, _pages[1]);
            BuildBansPage(2, _pages[2]);

            _navMain = Ui.Rect("Nav", Root);
            Ui.Row(_navMain, UiSizes.Gap * 2);
            _prev = Ui.MakeButton("Prev", _navMain, GameText.PrevButton, UiColors.Secondary, () => ShowPage(_page - 1));
            _next = Ui.MakeButton("Next", _navMain, GameText.NextButton, UiColors.Primary, () => ShowPage(_page + 1));
            _navStart = Ui.Rect("NavStart", Root);
            Ui.Row(_navStart, 0);
            _start = Ui.MakeButton("Start", _navStart, GameText.StartBattleButton, UiColors.Good, StartBattle, 32f);
            Ui.SetEars(_start, UiThemes.Current); // 버튼 칸이 72dp 이상일 때만 보인다(세로 64dp 줄에서는 없음)

            // 시작 단어를 고르지 못해 돌아온 경우 등의 안내(어른용 안내 줄 자리에 크게 — 보이는 동안 그 줄을 가린다).
            _setupNotice = Ui.MakeText("SetupNotice", Root, string.Empty, UiSizes.Notice, UiColors.Warning, bold: true);
        }

        private void Start()
        {
            var notice = App.State.PendingSetupNotice;
            App.State.PendingSetupNotice = null;
            _setupNotice.text = notice ?? string.Empty;
            ShowPage(string.IsNullOrEmpty(notice) ? 0 : 2);
        }

        private void ShowPage(int page)
        {
            _page = Mathf.Clamp(page, 0, PageCount - 1);
            for (var i = 0; i < PageCount; i++)
            {
                _pages[i].gameObject.SetActive(i == _page);
            }

            _header.text = _page == 0 ? GameText.SetupPlayersTitle : _page == 1 ? GameText.SetupRulesTitle : GameText.SetupBansTitle;
            _adultNote.gameObject.SetActive(_page > 0 && string.IsNullOrEmpty(_setupNotice.text));

            // "이전"은 첫 쪽에서 "처음으로"가 된다.
            Ui.LabelOf(_prev).text = _page == 0 ? GameText.GoHome : GameText.PrevButton;
            _prev.onClick.RemoveAllListeners();
            if (_page == 0)
            {
                _prev.onClick.AddListener(() => SceneNames.Go(SceneNames.Title));
            }
            else
            {
                _prev.onClick.AddListener(() => ShowPage(_page - 1));
            }

            _next.gameObject.SetActive(_page < PageCount - 1);
            RefreshAll();
            _scroll.verticalNormalizedPosition = 1f;
            _content.anchoredPosition = Vector2.zero;
        }

        private void StartBattle()
        {
            PlayerNamePrefs.Save(Setup);
            SceneNames.Go(SceneNames.Battle);
        }

        private void RefreshAll()
        {
            foreach (var refresh in _refreshers)
            {
                refresh();
            }

            RequestRelayout(); // 글이 바뀌면(골랐어요·목록 보기) 칸 높이도 다시 잰다
        }

        // ───────────────────────── 배치 ─────────────────────────

        protected override void Relayout(ScreenMetrics metrics)
        {
            var note = !string.IsNullOrEmpty(_setupNotice.text) ? _setupNotice : _page > 0 ? _adultNote : null;
            var width = SetupLayout.ContentWidth(metrics);
            var noteHeight = note != null ? Ui.PreferredHeight(note, width) : 0f;
            var layout = SetupLayout.Compute(metrics, noteHeight);

            Ui.SetBox(_header.rectTransform, layout.Header);
            _adultNote.gameObject.SetActive(note == _adultNote && !layout.Note.IsEmpty);
            _setupNotice.gameObject.SetActive(note == _setupNotice && !layout.Note.IsEmpty);
            if (note != null && !layout.Note.IsEmpty)
            {
                Ui.SetBox(note.rectTransform, layout.Note);
            }

            _navMain.gameObject.SetActive(layout.NavVisible);
            _navStart.gameObject.SetActive(layout.NavVisible);
            if (layout.NavVisible)
            {
                Ui.SetBox(_navMain, layout.NavMain);
                Ui.SetBox(_navStart, layout.NavStart);
                // 줄 배치 그룹과 같은 결과(버튼 하나가 줄을 채운다)를 바로 넣어 귀 배치가 이번 크기를 보게 한다.
                Ui.SetTopLeft((RectTransform)_start.transform, 0f, 0f, layout.NavStart.Width, layout.NavStart.Height);
                Ui.RefreshEars(_start);
            }

            _headerFace.gameObject.SetActive(!layout.HeaderFace.IsEmpty);
            if (!layout.HeaderFace.IsEmpty)
            {
                Ui.SetBox((RectTransform)_headerFace.transform, layout.HeaderFace);
                _headerFace.UpdateOutlines();
            }

            Ui.SetBox((RectTransform)_scroll.transform, layout.Viewport);
            // 내용 폭은 스크롤 막대 자리를 뺀다(막대가 자리 카드 오른쪽 끝을 덮었다 — 기기 점검 D4).
            var pageWidth = ScrollHint.ContentWidth(layout.Viewport.Width);
            var height = ArrangePage(_page, pageWidth, layout.Columns, layout.ColumnGap, metrics.Shape == ScreenShape.Portrait);
            Ui.SetContentHeight(_content, height);

            // 키보드가 막 떴다: 입력창(3쪽 맨 위 — 세로는 금지어 묶음이 먼저, 가로는 오른쪽 단 맨 위)이 보이게 맨 위로.
            if (metrics.KeyboardOpen && !_keyboardWasOpen)
            {
                _scroll.verticalNormalizedPosition = 1f;
                _content.anchoredPosition = Vector2.zero;
            }

            _keyboardWasOpen = metrics.KeyboardOpen;
        }

        /// <summary>쪽의 묶음들을 위에서부터 쌓는다. 2단이면 묶음마다 정한 단(왼쪽·오른쪽·가득)에, 1단이면 세로 순서대로.</summary>
        private float ArrangePage(int page, float width, int columns, float gap, bool portrait)
        {
            if (_customPages[page] != null)
            {
                var height = _customPages[page](width);
                Ui.SetTopLeft(_pages[page], 0f, 0f, width, height);
                return height;
            }

            var sections = _sections[page];
            var columnW = columns == 2 ? (width - gap) / 2f : width;
            var columnY = new float[2];
            var order = new List<Section>(sections);
            if (portrait || columns == 1)
            {
                order.Sort((a, b) => a.PortraitOrder.CompareTo(b.PortraitOrder));
            }

            const float top = 8f;
            columnY[0] = top;
            columnY[1] = top;
            foreach (var section in order)
            {
                float x;
                float w;
                float y;
                var spans = columns == 1 || section.Column < 0;
                if (spans)
                {
                    x = 0f;
                    w = width;
                    y = Mathf.Max(columnY[0], columnY[1]);
                }
                else
                {
                    x = section.Column * (columnW + gap);
                    w = columnW;
                    y = columnY[section.Column];
                }

                for (var i = 0; i < section.Items.Count; i++)
                {
                    var item = section.Items[i];
                    var h = item.Height(w);
                    Ui.SetTopLeft(item.Rect, x, y, w, h);
                    item.Arrange?.Invoke(w);
                    y += h + section.Spacing;
                }

                y += UiSizes.Gap * 2 - section.Spacing;
                if (spans)
                {
                    columnY[0] = y;
                    columnY[1] = y;
                }
                else
                {
                    columnY[section.Column] = y;
                }
            }

            var total = Mathf.Max(columnY[0], columnY[1]);
            Ui.SetTopLeft(_pages[page], 0f, 0f, width, total);
            return total;
        }

        /// <summary>회전 뒤 키보드가 사라졌다 — 금지어 입력창(3쪽에만 있다)을 다시 활성화한다(기기 점검 A).</summary>
        protected override void RestoreKeyboardAfterResize()
        {
            if (_page == 2)
            {
                _bannedInput.Focus();
            }
        }

        // ───────────────────────── 1쪽: 선수와 종목 ─────────────────────────

        // 배치는 PlayersPageLayout(순수 함수 — 세로 360×640dp 시험). 좁은 폭에서는 자리 카드를 낮게 [자리·이름 | 이름 바꾸기].

        private void BuildPlayersPage(int index, RectTransform page)
        {
            var cards = new RectTransform[2];
            var labels = new TextMeshProUGUI[2];
            var names = new TextMeshProUGUI[2];
            var changes = new Button[2];
            for (var player = 0; player < 2; player++)
            {
                var seat = player;
                var card = Ui.MakePanel("Seat" + seat, page, UiColors.Panel);
                cards[seat] = card.rectTransform;

                labels[seat] = Ui.MakeText("Label", card.transform, GameText.Seat(seat), UiSizes.Body, UiColors.Secondary, TextAlignmentOptions.Left);
                names[seat] = Ui.MakeText("Name", card.transform, string.Empty, 40f, UiColors.Player[seat], TextAlignmentOptions.Left, bold: true);
                names[seat].textWrappingMode = TextWrappingModes.NoWrap;
                Ui.AutoSize(names[seat], UiSizes.MinNoticeAndButton, 40f); // 좁은 카드에서 "1번 선수"·"병아리"가 들어가게(24dp 이상)
                changes[seat] = Ui.MakeButton("Change", card.transform, GameText.ChangeNameButton, UiColors.Primary, () =>
                {
                    Setup.CyclePlayerName(seat);
                    RefreshAll();
                }, SmallButtonText);

                _refreshers.Add(() => names[seat].text = Setup.PlayerName(seat));
            }

            var modeHeader = Ui.MakeText("ModeHeader", page, GameText.BattleModeHeader, UiSizes.Body, UiColors.Text, TextAlignmentOptions.Left, bold: true);

            // 종목 버튼 4개: 폭이 되면 한 줄, 아니면 2×2. 높이는 가장 긴 글(두 줄) + 여백, 88dp 이상.
            // 고른 종목은 색과 함께 "골랐어요" 글자로도 보인다. 준비 안 된 종목은 회색 바탕에 진한 글자(UiColors.Text — 대비 9.9).
            var modes = Ui.Rect("Modes", page);
            var modeButtons = new List<Button>();
            foreach (var mode in BattleStageRegistry.AllModes)
            {
                var value = mode;
                var available = BattleStageRegistry.IsAvailable(value);
                var button = Ui.MakeButton("Mode" + value, modes, string.Empty, UiColors.Secondary, () =>
                {
                    Setup.TrySetBattleMode(value);
                    RefreshAll();
                }, SmallButtonText);
                button.interactable = available;
                modeButtons.Add(button);
                var text = Ui.LabelOf(button);
                if (!available)
                {
                    // Button의 disabledColor가 바탕(targetGraphic)만 흐리게 한다. 글자는 진한 색 그대로.
                    text.color = UiColors.Text;
                }

                _refreshers.Add(() =>
                {
                    var selected = Setup.BattleMode == value;
                    Ui.SetButtonColor(button, selected ? UiColors.Good : available ? UiColors.Secondary : UiColors.Disabled);
                    text.text = !available
                        ? GameText.ModeName(value) + "\n" + GameText.ModeComingSoon
                        : selected ? GameText.ModeName(value) + "\n" + GameText.ModeSelected : GameText.ModeName(value);
                });
            }

            // 화면 꾸미기(ADR-0040 §1): 종목 아래. 버튼 안 [작은 얼굴 | 이름 / "골랐어요"] — 얼굴 칸과 글자 칸은 겹치지 않는다.
            var themeHeader = Ui.MakeText("ThemeHeader", page, GameText.ThemePickerHeader, UiSizes.Body, UiColors.Text, TextAlignmentOptions.Left, bold: true);
            var themes = Ui.Rect("Themes", page);
            foreach (var theme in UiThemes.All)
            {
                var value = theme;
                var button = Ui.MakeButton("Theme" + value.Id, themes, string.Empty, UiColors.Secondary, () => SelectTheme(value), ThemeButtonLayout.TextSize);
                Ui.LabelOf(button).gameObject.SetActive(false); // 글은 이름·"골랐어요" 두 칸으로 따로 둔다
                var face = button.GetComponent<StickerButton>().Face;
                var item = new ThemeButton
                {
                    Theme = value,
                    Button = button,
                    Face = MascotView.Create("Face", face, value, animate: false),
                    Name = Ui.MakeText("Name", face, GameText.ThemeName(value.Id), ThemeButtonLayout.TextSize, UiColors.TextOnDark, TextAlignmentOptions.Left, bold: true),
                    Selected = Ui.MakeText("Selected", face, GameText.ThemeSelected, ThemeButtonLayout.TextSize, UiColors.TextOnDark, TextAlignmentOptions.Left, bold: true),
                };
                item.Name.textWrappingMode = TextWrappingModes.NoWrap;
                item.Selected.textWrappingMode = TextWrappingModes.NoWrap;
                _themeButtons.Add(item);
                _refreshers.Add(() =>
                {
                    var selected = UiThemes.Current == value;
                    Ui.SetButtonColor(button, selected ? UiColors.Good : UiColors.Secondary);
                    item.Selected.gameObject.SetActive(selected);
                });
            }

            _customPages[index] = width =>
            {
                var textW = PlayersPageLayout.ModeButtonWidth(width, modeButtons.Count) - 24f;
                var buttonH = PlayersPageLayout.ModeButtonMinHeight;
                foreach (var button in modeButtons)
                {
                    buttonH = Mathf.Max(buttonH, Ui.PreferredHeight(Ui.LabelOf(button), textW) + 16f);
                }

                var l = PlayersPageLayout.Compute(width, Mathf.Max(36f, Ui.PreferredHeight(modeHeader, width)), buttonH, modeButtons.Count,
                    Mathf.Max(36f, Ui.PreferredHeight(themeHeader, width)), ThemeButtonLayout.ButtonHeight, _themeButtons.Count);
                for (var i = 0; i < 2; i++)
                {
                    SetTop(cards[i], l.Seats[i]);
                    SetTop(labels[i].rectTransform, l.SeatLabel);
                    SetTop(names[i].rectTransform, l.SeatName);
                    SetTop((RectTransform)changes[i].transform, l.SeatButton);
                }

                SetTop(modeHeader.rectTransform, l.ModeHeader);
                SetTop(modes, l.Modes);
                for (var i = 0; i < modeButtons.Count; i++)
                {
                    SetTop((RectTransform)modeButtons[i].transform, l.ModeButtons[i]);
                }

                SetTop(themeHeader.rectTransform, l.ThemeHeader);
                SetTop(themes, l.Themes);
                var themeTextW = 0f;
                foreach (var t in _themeButtons)
                {
                    themeTextW = Mathf.Max(themeTextW, Ui.PreferredWidth(t.Name, t.Name.text), Ui.PreferredWidth(t.Selected, t.Selected.text));
                }

                for (var i = 0; i < _themeButtons.Count; i++)
                {
                    var box = l.ThemeButtons[i];
                    SetTop((RectTransform)_themeButtons[i].Button.transform, box);
                    PlaceThemeButton(_themeButtons[i], box.Width, box.Height, Mathf.Ceil(themeTextW) + 2f);
                }

                return l.TotalHeight;
            };
        }

        /// <summary>테마 버튼 안: ThemeButtonLayout(버튼 칸 기준)을 몸통(턱 위) 기준으로 옮겨 놓는다.</summary>
        private static void PlaceThemeButton(ThemeButton item, float width, float height, float textWidth)
        {
            var l = ThemeButtonLayout.Compute(width, height, textWidth);
            item.Layout = l;
            item.Face.gameObject.SetActive(l.HasFace);
            if (l.HasFace)
            {
                PlaceInFace((RectTransform)item.Face.transform, l.Face);
                item.Face.UpdateOutlines();
            }

            PlaceInFace(item.Name.rectTransform, l.Name);
            PlaceInFace(item.Selected.rectTransform, l.Selected);
        }

        /// <summary>버튼 칸 기준 상자 → 몸통 기준(몸통은 버튼 칸에서 턱만큼 위).</summary>
        private static void PlaceInFace(RectTransform rect, LayoutBox box)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.zero;
            rect.pivot = Vector2.zero;
            rect.anchoredPosition = new Vector2(box.X, box.Y - StickerButton.Lip);
            rect.sizeDelta = new Vector2(box.Width, box.Height);
        }

        /// <summary>테마를 고른다: 바로 바꾸고 기기에 저장한다(대결 설정은 건드리지 않는다 — 시험 P3·P6).</summary>
        private void SelectTheme(UiTheme theme)
        {
            if (theme == null)
            {
                return;
            }

            UiThemes.Current = theme;
            UiThemePrefs.Save(_prefsOverride ?? new PlayerPrefsIntPrefs(), theme);
            RefreshTheme();
            RefreshAll();
        }

        protected override void OnThemeChanged(UiTheme theme)
        {
            _headerFace.SetTheme(theme);
            Ui.SetEars(_start, theme);
        }

        /// <summary>위에서부터 좌표(LayoutBox.Y = 위에서 내려온 거리)로 놓는다.</summary>
        private static void SetTop(RectTransform rect, LayoutBox box)
        {
            Ui.SetTopLeft(rect, box.X, box.Y, box.Width, box.Height);
        }

        // ───────────────────────── 2쪽: 단어 규칙 ─────────────────────────

        private void BuildRulesPage(int index, RectTransform page)
        {
            // 긴 줄("한방단어 허용 (뒤에 이을 단어가 없는 말)  :  켜짐")은 좁은 폭에서 두세 줄 — 줄 높이는 재서 정한다.
            var left = NewSection(index, page, GameText.RulesHeader, 0, 0);
            ToggleRow(left, page, GameText.RuleDueumForward, () => Setup.DueumForward, v => Setup.DueumForward = v);
            ToggleRow(left, page, GameText.RuleDueumReverse, () => Setup.DueumReverse, v => Setup.DueumReverse = v);
            ToggleRow(left, page, GameText.RuleAllowDeadEnd, () => Setup.AllowDeadEndWords, v => Setup.AllowDeadEndWords = v);

            var right = NewSection(index, page, GameText.WordKindsHeader, 1, 1);
            ToggleRow(right, page, GameText.KindDialect, () => Setup.AllowDialect, v => Setup.AllowDialect = v);
            ToggleRow(right, page, GameText.KindNorthKorean, () => Setup.AllowNorthKorean, v => Setup.AllowNorthKorean = v);
            ToggleRow(right, page, GameText.KindArchaic, () => Setup.AllowArchaic, v => Setup.AllowArchaic = v);
            ToggleRow(right, page, GameText.KindOpendictOnly, () => Setup.AllowOpendictOnly, v => Setup.AllowOpendictOnly = v);
        }

        // ───────────────────────── 3쪽: 금지 설정 ─────────────────────────

        private void BuildBansPage(int index, RectTransform page)
        {
            // 세로에서는 금지어 입력 묶음이 먼저(키보드가 떠도 입력창이 맨 위에 보이게), 가로에서는 오른쪽 단.
            var left = NewSection(index, page, GameText.SafetyHeader, 0, 1, UiSizes.MinGap);

            // 기본 안전 프리셋 5종: 누를 수 없는 표시 한 판(버튼이 아니다 — 끌 수 없다). 상태는 글자 "막음"으로도 보인다.
            var names = new List<string>();
            foreach (var id in CategoryCatalog.SafetyPreset)
            {
                names.Add(GameText.CategoryName(id));
            }

            var locked = Ui.MakePanel("SafetyPreset", page, UiColors.Disabled);
            locked.raycastTarget = false;
            var lockedText = Ui.MakeText("Label", locked.transform, string.Join(" · ", names) + "  :  " + GameText.Blocked, UiSizes.Body, UiColors.Text);
            Ui.Stretch(lockedText.rectTransform, 12, 4, 12, 4);
            left.Add(locked.rectTransform, w => Mathf.Max(80f, Ui.PreferredHeight(lockedText, w - 24f) + 8f));

            var extraHeader = Ui.MakeText("ExtraHeader", page, GameText.ExtraCategoriesHeader, UiSizes.Body, UiColors.Text, bold: true);
            left.Add(extraHeader.rectTransform, w => Mathf.Max(36f, Ui.PreferredHeight(extraHeader, w)));
            foreach (var id in CategoryCatalog.Optional)
            {
                var category = id;
                ToggleRow(left, page, GameText.CategoryName(category), () => Setup.IsExtraCategoryBanned(category),
                    v => Setup.SetExtraCategoryBanned(category, v), GameText.Blocked, GameText.Allowed, 56f);
            }

            // 금지어: 머리 → [입력 | 넣기] → [금지어 3개 | 목록 보기] → [마지막 지우기 | 모두 지우기] → 목록.
            // 버튼 글자 24dp가 한 줄에 들어가게 한 줄에 버튼을 두 개까지만 둔다.
            var right = NewSection(index, page, GameText.BannedWordsHeader, 1, 0);
            var inputRow = Ui.Rect("InputRow", page);
            var row = Ui.Row(inputRow, UiSizes.Gap);
            row.childForceExpandWidth = false;

            _bannedInput = WordInputBox.Create(inputRow, GameText.BannedWordsPlaceholder, UiSizes.MinInputText, 200);
            Ui.Size(_bannedInput, -1, 72, 1f);
            _bannedInput.Submitted += _ => AddBannedWords();
            var add = Ui.MakeButton("Add", inputRow, GameText.AddButton, UiColors.Primary, AddBannedWords);
            Ui.Size(add, 120, 72);
            right.Add(inputRow, _ => 72f);

            var countRow = Ui.Rect("CountRow", page);
            var countLayout = Ui.Row(countRow, UiSizes.Gap);
            countLayout.childForceExpandWidth = false;
            _bannedCount = Ui.MakeText("Count", countRow, string.Empty, UiSizes.Body, UiColors.Text, TextAlignmentOptions.Left);
            Ui.Size(_bannedCount, -1, UiSizes.TouchHeight, 1f);
            _toggleList = Ui.MakeButton("Toggle", countRow, GameText.ShowListButton, UiColors.Secondary, () =>
            {
                _listVisible = !_listVisible;
                RefreshAll();
            }, SmallButtonText);
            Ui.Size(_toggleList, 170, UiSizes.TouchHeight);
            right.Add(countRow, _ => UiSizes.TouchHeight);

            var buttons = Ui.Rect("ListButtons", page);
            Ui.Row(buttons, UiSizes.Gap);
            Ui.MakeButton("RemoveLast", buttons, GameText.RemoveLastButton, UiColors.Secondary, () =>
            {
                Setup.RemoveLastBannedWord();
                RefreshAll();
            }, SmallButtonText);
            Ui.MakeButton("ClearAll", buttons, GameText.ClearAllButton, UiColors.Warning, () =>
            {
                Setup.ClearBannedWords();
                RefreshAll();
            }, SmallButtonText);
            right.Add(buttons, _ => UiSizes.TouchHeight);

            // 목록은 스크롤 칸 안이라 길어도 줄이지 않는다(글자 높이만큼 칸을 키운다). 접혀 있으면 빈 줄 하나.
            _bannedList = Ui.MakeText("List", page, string.Empty, UiSizes.Body, UiColors.Text, TextAlignmentOptions.TopLeft);
            right.Add(_bannedList.rectTransform, w => _listVisible ? Ui.PreferredHeight(_bannedList, w) : 0f);

            _refreshers.Add(() =>
            {
                _bannedCount.text = GameText.BannedWordCount(Setup.BannedWords.Count);
                _bannedList.text = _listVisible ? string.Join(", ", Setup.BannedWords) : string.Empty;
                Ui.LabelOf(_toggleList).text = _listVisible ? GameText.HideListButton : GameText.ShowListButton;
            });
        }

        private void AddBannedWords()
        {
            Setup.AddBannedWords(_bannedInput.Text);
            _bannedInput.SetTextSilently(string.Empty);
            RefreshAll();
        }

        // ───────────────────────── 도우미 ─────────────────────────

        /// <summary>머리글이 있는 묶음. <paramref name="column"/>: 2단일 때의 단(0 왼쪽, 1 오른쪽), <paramref name="portraitOrder"/>: 1단 순서.</summary>
        private Section NewSection(int index, RectTransform page, string header, int column, int portraitOrder, float spacing = UiSizes.Gap)
        {
            var section = new Section(column, portraitOrder, spacing);
            var title = Ui.MakeText("Header", page, header, UiSizes.Body, UiColors.Text, bold: true);
            section.Add(title.rectTransform, w => Mathf.Max(36f, Ui.PreferredHeight(title, w)));
            _sections[index].Add(section);
            return section;
        }

        /// <summary>켜고 끄는 버튼 한 줄. 글자로 상태를 보인다("켜짐/꺼짐", 색만으로 구분하지 않는다). 높이는 글 줄 수 + 여백(최소 <paramref name="minHeight"/>).</summary>
        private void ToggleRow(Section section, RectTransform page, string label, Func<bool> get, Action<bool> set,
            string onText = GameText.On, string offText = GameText.Off, float minHeight = UiSizes.TouchHeight)
        {
            var button = Ui.MakeButton("Toggle", page, string.Empty, UiColors.Secondary, null, SmallButtonText);
            var text = Ui.LabelOf(button);
            button.onClick.AddListener(() =>
            {
                set(!get());
                RefreshAll();
            });
            _refreshers.Add(() =>
            {
                var on = get();
                // ": 켜짐"은 줄이 바뀌어도 한 덩어리로(띄어쓰기 대신 줄 바꿈 없는 공백 U+00A0).
                text.text = label + "  :\u00A0" + (on ? onText : offText);
                Ui.SetButtonColor(button, on ? UiColors.Primary : UiColors.Secondary);
            });
            section.Add((RectTransform)button.transform, w => Mathf.Max(Mathf.Max(minHeight, UiSizes.MinTouch), Ui.PreferredHeight(text, w - 24f) + 16f));
        }

        /// <summary>쪽 안의 묶음: 위에서부터 쌓는 칸들.</summary>
        private sealed class Section
        {
            public Section(int column, int portraitOrder, float spacing)
            {
                Column = column;
                PortraitOrder = portraitOrder;
                Spacing = spacing;
            }

            /// <summary>2단일 때 0(왼쪽)·1(오른쪽), -1이면 두 단에 걸친다.</summary>
            public int Column { get; }

            public int PortraitOrder { get; }

            public float Spacing { get; }

            public List<Item> Items { get; } = new List<Item>();

            public void Add(RectTransform rect, Func<float, float> height, Action<float> arrange = null)
            {
                Items.Add(new Item { Rect = rect, Height = height, Arrange = arrange });
            }
        }

        private sealed class Item
        {
            public RectTransform Rect;
            public Func<float, float> Height;
            public Action<float> Arrange;
        }
    }
}
