// 시작·설정·결과 화면과 확인 창의 배치(순수 함수 — ADR-0028 §3).
//
// 칸을 줄여 글자가 사라지게 하지 않는다: 내용이 넘치면 스크롤 칸(Viewport)이 맡는다. 버튼 줄은 항상 보인다.
using System;
using System.Collections.Generic;

namespace WordChainBattle.Visual
{
    /// <summary>시작 화면: 세로 = 제목 → 상태 → 진행 막대 → 버튼(아래 1/3), 가로 = 왼쪽 제목·상태, 오른쪽 버튼.</summary>
    public readonly struct TitleLayout
    {
        public const float TitleHeight = 90f;
        public const float StatusHeight = 100f;
        public const float ProgressHeight = 20f;
        public const float ButtonsHeight = 2 * UiSizes.BattleButton + UiSizes.Gap;

        private TitleLayout(LayoutBox title, LayoutBox status, LayoutBox progress, LayoutBox buttons, LayoutBox mascot)
        {
            Title = title;
            Status = status;
            Progress = progress;
            Buttons = buttons;
            Mascot = mascot;
        }

        public LayoutBox Title { get; }

        public LayoutBox Status { get; }

        public LayoutBox Progress { get; }

        /// <summary>"시작하기"/"다시 해 보기"와 "자료 출처"(위아래로 쌓음).</summary>
        public LayoutBox Buttons { get; }

        /// <summary>
        /// 마스코트 칸(제안 ADR-0039 §4 — 남는 자리에 크게, 96~200dp). 다른 칸 사이의 빈 곳에서만 내주고 다른 칸을 옮기지 않는다.
        /// 자리가 모자라면 빈 칸.
        /// </summary>
        public LayoutBox Mascot { get; }

        /// <param name="decor">장식(마스코트 칸)을 내주는가. 꺼도 다른 칸은 같다(시험 T4).</param>
        public static TitleLayout Compute(ScreenMetrics screen, bool decor = true)
        {
            var safe = screen.Safe;
            if (screen.Shape == ScreenShape.Portrait)
            {
                var col = Math.Min(safe.Width - 48f, 480f);
                var x = safe.X + (safe.Width - col) / 2f;
                var buttonsY = safe.Y + Math.Max(24f, (safe.Height / 3f - ButtonsHeight) / 2f);
                var buttons = new LayoutBox(x, buttonsY, col, ButtonsHeight);
                var title = new LayoutBox(x, safe.Top - Math.Max(16f, safe.Height * 0.10f) - TitleHeight, col, TitleHeight);
                var status = new LayoutBox(x, title.Y - 8f - StatusHeight, col, StatusHeight);
                var progressW = Math.Min(480f, col);
                var progress = new LayoutBox(x + (col - progressW) / 2f, status.Y - 12f - ProgressHeight, progressW, ProgressHeight);
                // 마스코트: 진행 막대 아래와 버튼 위 사이의 빈 곳.
                var mascot = decor ? DecorLayout.MascotIn(new LayoutBox(x, buttons.Top, col, progress.Y - buttons.Top)) : LayoutBox.Empty;
                return new TitleLayout(title, status, progress, buttons, mascot);
            }

            // 가로: 왼쪽 55%에 제목·상태·막대(세로 가운데), 오른쪽에 버튼.
            var leftW = safe.Width * 0.55f - 36f;
            var leftX = safe.X + 24f;
            var stackH = TitleHeight + 8f + StatusHeight + 12f + ProgressHeight;
            var stackTop = safe.Top - Math.Max(8f, (safe.Height - stackH) / 2f);
            var t = new LayoutBox(leftX, stackTop - TitleHeight, leftW, TitleHeight);
            var s = new LayoutBox(leftX, t.Y - 8f - StatusHeight, leftW, StatusHeight);
            var pw = Math.Min(480f, leftW);
            var p = new LayoutBox(leftX + (leftW - pw) / 2f, s.Y - 12f - ProgressHeight, pw, ProgressHeight);
            var rightX = safe.X + safe.Width * 0.55f;
            var rightW = Math.Min(420f, safe.Width * 0.45f - 24f);
            var b = new LayoutBox(rightX + (safe.Width * 0.45f - 24f - rightW) / 2f, safe.Y + (safe.Height - ButtonsHeight) / 2f, rightW, ButtonsHeight);
            // 마스코트: 오른쪽 단의 버튼 위·아래, 왼쪽 단의 막대 아래 가운데 가장 넓은 빈 곳.
            var m = LayoutBox.Empty;
            if (decor)
            {
                var columnW = safe.Width * 0.45f - 24f;
                m = DecorLayout.LargestMascot(
                    new LayoutBox(rightX, b.Top, columnW, safe.Top - b.Top),
                    new LayoutBox(rightX, safe.Y, columnW, b.Y - safe.Y),
                    new LayoutBox(leftX, safe.Y, leftW, p.Y - safe.Y));
            }

            return new TitleLayout(t, s, p, b, m);
        }
    }

    /// <summary>설정 화면: 제목 → 어른 안내 → 스크롤 칸(쪽 내용) → 아래 고정 버튼 줄.</summary>
    public readonly struct SetupLayout
    {
        public const float HeaderHeight = 60f;
        public const float NavRowHeight = UiSizes.TouchHeight;

        private SetupLayout(LayoutBox header, LayoutBox note, LayoutBox viewport, LayoutBox navMain, LayoutBox navStart, bool navVisible,
            int columns, float columnGap, LayoutBox headerFace)
        {
            HeaderFace = headerFace;
            Header = header;
            Note = note;
            Viewport = viewport;
            NavMain = navMain;
            NavStart = navStart;
            NavVisible = navVisible;
            Columns = columns;
            ColumnGap = columnGap;
        }

        public LayoutBox Header { get; }

        /// <summary>어른 안내(또는 시작 단어를 못 고른 안내) 줄. 키보드가 떠 있으면 비어 있다.</summary>
        public LayoutBox Note { get; }

        /// <summary>쪽 내용을 담는 스크롤 칸.</summary>
        public LayoutBox Viewport { get; }

        /// <summary>[이전/처음으로][다음] 줄.</summary>
        public LayoutBox NavMain { get; }

        /// <summary>[대결 시작!]. 세로는 NavMain 아래 한 줄, 가로는 NavMain 오른쪽.</summary>
        public LayoutBox NavStart { get; }

        /// <summary>버튼 줄을 보이는가(금지어를 입력하느라 키보드가 떠 있으면 숨긴다 — 입력창이 키보드 위에 보이게).</summary>
        public bool NavVisible { get; }

        /// <summary>쪽 내용의 단 수(세로·좁은 가로 1, 가로 2).</summary>
        public int Columns { get; }

        public float ColumnGap { get; }

        /// <summary>
        /// 쪽 제목 옆의 작은 얼굴 칸(40dp — 제안 ADR-0039 §4). 제목 칸 왼쪽의 빈 여백에 자리가 될 때만(넓은 세로 화면). 키보드가 뜨면 빈 칸.
        /// 제목 칸을 줄이지 않으므로 제목 글자가 이 칸 때문에 줄어드는 일은 없다.
        /// </summary>
        public LayoutBox HeaderFace { get; }

        public static float Margin(ScreenMetrics screen)
        {
            return screen.Shape == ScreenShape.Portrait ? 12f : 24f;
        }

        public static float ContentWidth(ScreenMetrics screen)
        {
            var safe = screen.Safe;
            var w = safe.Width - 2 * Margin(screen);
            return screen.Shape == ScreenShape.Portrait ? Math.Min(w, BattleLayout.MaxColumnWidth) : w;
        }

        /// <param name="noteHeight">어른 안내 줄의 높이(재서 넘긴다, 숨기면 0).</param>
        /// <param name="decor">장식(제목 옆 얼굴)을 내주는가. 꺼도 다른 칸은 같다(시험 T4).</param>
        public static SetupLayout Compute(ScreenMetrics screen, float noteHeight, bool decor = true)
        {
            var safe = screen.Safe;
            var w = ContentWidth(screen);
            var x = safe.X + (safe.Width - w) / 2f;
            var header = new LayoutBox(x, safe.Top - 6f - HeaderHeight, w, HeaderHeight);
            var columns = screen.Shape == ScreenShape.Landscape && w >= 600f ? 2 : 1;
            const float columnGap = 24f;

            if (screen.KeyboardOpen)
            {
                var bottom = screen.UsableBottom + BattleLayout.TouchGap;
                var viewport = new LayoutBox(x, bottom, w, header.Y - 4f - bottom);
                return new SetupLayout(header, LayoutBox.Empty, viewport, LayoutBox.Empty, LayoutBox.Empty, false, columns, columnGap, LayoutBox.Empty);
            }

            // 제목 왼쪽 여백(안전 영역 안)에 40dp 얼굴 + 양쪽 8dp가 들어가면.
            var face = LayoutBox.Empty;
            var faceX = header.X - DecorLayout.Gap - DecorLayout.SmallFace;
            if (decor && faceX >= safe.X + DecorLayout.Gap)
            {
                face = new LayoutBox(faceX, header.Y + (header.Height - DecorLayout.SmallFace) / 2f, DecorLayout.SmallFace, DecorLayout.SmallFace);
            }

            var note = noteHeight > 0f ? new LayoutBox(x, header.Y - noteHeight, w, noteHeight) : LayoutBox.Empty;
            var noteBottom = noteHeight > 0f ? note.Y : header.Y;
            var navBottom = safe.Y + 12f;
            LayoutBox navMain;
            LayoutBox navStart;
            if (screen.Shape == ScreenShape.Portrait)
            {
                // 세 버튼을 한 줄에 두면 24dp 글자가 들어가지 않는다 → [이전][다음] / [대결 시작!] 두 줄.
                navStart = new LayoutBox(x, navBottom, w, NavRowHeight);
                navMain = new LayoutBox(x, navStart.Top + UiSizes.Gap, w, NavRowHeight);
            }
            else
            {
                var mainW = (w - UiSizes.Gap * 2) * 2f / 3f;
                navMain = new LayoutBox(x, navBottom, mainW, NavRowHeight + 8f);
                navStart = new LayoutBox(navMain.Right + UiSizes.Gap * 2, navBottom, w - mainW - UiSizes.Gap * 2, NavRowHeight + 8f);
            }

            var viewTop = noteBottom - 4f;
            var viewBottom = navMain.Top + UiSizes.Gap;
            return new SetupLayout(header, note, new LayoutBox(x, viewBottom, w, viewTop - viewBottom), navMain, navStart, true, columns, columnGap,
                face);
        }
    }

    /// <summary>
    /// 설정 1쪽 "누가 대결할까요?"의 내용 배치(스크롤 칸 안, <b>위에서부터</b> 좌표 — LayoutBox.Y는 칸 위에서 내려온 거리).
    /// 좁은 폭(세로)에서는 자리 카드를 낮게 [자리·이름 | 이름 바꾸기]로 만들어 세로 360×640dp에서 "대결 종목" 제목과
    /// 종목 버튼 첫 줄이 스크롤 없이 보이게 한다(기기 점검 C). 넘치는 나머지는 스크롤 단서(<see cref="ScrollHint"/>)가 알린다.
    /// </summary>
    public sealed class PlayersPageLayout
    {
        public const float TopPadding = 8f;
        public const float SectionGap = 24f;
        public const float ItemGap = 12f;
        public const float CardPadX = 16f;
        public const float CardPadY = 12f;
        public const float LabelHeight = 33f;
        public const float NameHeight = 60f;
        public const float TallCardHeight = 206f;
        public const float CompactCardHeight = 120f;
        public const float ChangeButtonWidth = 160f;

        /// <summary>자리 카드를 나란히 둘 최소 폭(카드 하나 240dp + 사이 36).</summary>
        public const float SideBySideWidth = 2 * 240f + 36f;

        /// <summary>종목 버튼 하나의 최소 폭. 모자라면 한 줄에 2개.</summary>
        public const float ModeButtonMinWidth = 180f;

        public const float ModeButtonMinHeight = 88f;

        /// <summary>테마 고르기 버튼 하나의 최소 폭. 셋이 한 줄에 이 폭으로 들어가지 않으면 한 줄에 하나씩(ADR-0040 §1).</summary>
        public const float ThemeButtonMinWidth = 200f;

        public bool SideBySide { get; private set; }

        public bool CompactCards { get; private set; }

        public float CardHeight { get; private set; }

        /// <summary>자리 카드 두 장(위에서부터 좌표).</summary>
        public LayoutBox[] Seats { get; } = new LayoutBox[2];

        /// <summary>카드 안(카드 왼쪽 위 기준): "1번 자리".</summary>
        public LayoutBox SeatLabel { get; private set; }

        /// <summary>카드 안: 고른 이름.</summary>
        public LayoutBox SeatName { get; private set; }

        /// <summary>카드 안: [이름 바꾸기].</summary>
        public LayoutBox SeatButton { get; private set; }

        public LayoutBox ModeHeader { get; private set; }

        /// <summary>종목 버튼 칸 전체.</summary>
        public LayoutBox Modes { get; private set; }

        /// <summary>종목 버튼들(<see cref="Modes"/> 안, 왼쪽 위 기준).</summary>
        public IReadOnlyList<LayoutBox> ModeButtons { get; private set; }

        public int ModesPerRow { get; private set; }

        /// <summary>"화면 꾸미기" 머리글(묶음이 없으면 빈 칸).</summary>
        public LayoutBox ThemeHeader { get; private set; }

        /// <summary>테마 버튼 칸 전체.</summary>
        public LayoutBox Themes { get; private set; }

        /// <summary>테마 버튼들(<see cref="Themes"/> 안, 왼쪽 위 기준).</summary>
        public IReadOnlyList<LayoutBox> ThemeButtons { get; private set; } = new LayoutBox[0];

        public int ThemesPerRow { get; private set; }

        public static int ThemePerRow(float width, int count)
        {
            var n = Math.Max(1, count);
            return (width - UiSizes.Gap * (n - 1)) / n >= ThemeButtonMinWidth ? n : 1;
        }

        /// <summary>내용 전체 높이.</summary>
        public float TotalHeight { get; private set; }

        public static int PerRow(float width, int count)
        {
            var n = Math.Max(1, count);
            return (width - UiSizes.Gap * (n - 1)) / n >= ModeButtonMinWidth ? n : Math.Min(2, n);
        }

        public static float ModeButtonWidth(float width, int count)
        {
            var perRow = PerRow(width, count);
            return (width - UiSizes.Gap * (perRow - 1)) / perRow;
        }

        /// <param name="width">스크롤 칸 폭.</param>
        /// <param name="headerHeight">"대결 종목" 제목 높이(잰 값).</param>
        /// <param name="modeButtonHeight">종목 버튼 높이(가장 긴 글 + 여백, 88dp 이상).</param>
        /// <param name="modeCount">종목 수.</param>
        /// <param name="themeHeaderHeight">"화면 꾸미기" 머리글 높이(잰 값).</param>
        /// <param name="themeButtonHeight">테마 버튼 높이(88dp 이상).</param>
        /// <param name="themeCount">테마 수(0이면 묶음 없음). 묶음은 종목 아래에 붙으므로 위의 칸은 묶음이 없을 때와 같다.</param>
        public static PlayersPageLayout Compute(float width, float headerHeight, float modeButtonHeight, int modeCount,
            float themeHeaderHeight = 0f, float themeButtonHeight = 0f, int themeCount = 0)
        {
            var l = new PlayersPageLayout();
            var y = TopPadding;
            l.SideBySide = width >= SideBySideWidth;
            l.CompactCards = !l.SideBySide;
            if (l.SideBySide)
            {
                var cardW = (width - 36f) / 2f;
                l.CardHeight = TallCardHeight;
                l.Seats[0] = new LayoutBox(0f, y, cardW, TallCardHeight);
                l.Seats[1] = new LayoutBox(cardW + 36f, y, cardW, TallCardHeight);
                l.SeatLabel = new LayoutBox(CardPadX, CardPadY, cardW - 2 * CardPadX, LabelHeight);
                l.SeatName = new LayoutBox(CardPadX, CardPadY + LabelHeight + 12f, cardW - 2 * CardPadX, NameHeight);
                l.SeatButton = new LayoutBox(CardPadX, TallCardHeight - CardPadY - UiSizes.TouchHeight, cardW - 2 * CardPadX, UiSizes.TouchHeight);
                y += TallCardHeight;
            }
            else
            {
                l.CardHeight = CompactCardHeight;
                l.Seats[0] = new LayoutBox(0f, y, width, CompactCardHeight);
                l.Seats[1] = new LayoutBox(0f, y + CompactCardHeight + ItemGap, width, CompactCardHeight);
                var textW = Math.Max(0f, width - 2 * CardPadX - ChangeButtonWidth - ItemGap);
                l.SeatLabel = new LayoutBox(CardPadX, CardPadY, textW, LabelHeight);
                l.SeatName = new LayoutBox(CardPadX, CardPadY + LabelHeight + 2f, textW, NameHeight);
                l.SeatButton = new LayoutBox(width - CardPadX - ChangeButtonWidth, (CompactCardHeight - UiSizes.TouchHeight) / 2f, ChangeButtonWidth,
                    UiSizes.TouchHeight);
                y += 2 * CompactCardHeight + ItemGap;
            }

            y += SectionGap;
            l.ModeHeader = new LayoutBox(0f, y, width, headerHeight);
            y += headerHeight + ItemGap;

            var perRow = PerRow(width, modeCount);
            var bw = ModeButtonWidth(width, modeCount);
            var bh = Math.Max(ModeButtonMinHeight, modeButtonHeight);
            var rows = (Math.Max(0, modeCount) + perRow - 1) / perRow;
            var buttons = new List<LayoutBox>();
            for (var i = 0; i < modeCount; i++)
            {
                buttons.Add(new LayoutBox(i % perRow * (bw + UiSizes.Gap), i / perRow * (bh + UiSizes.Gap), bw, bh));
            }

            var gridH = rows > 0 ? rows * bh + (rows - 1) * UiSizes.Gap : 0f;
            l.ModesPerRow = perRow;
            l.ModeButtons = buttons;
            l.Modes = new LayoutBox(0f, y, width, gridH);
            l.TotalHeight = y + gridH + ItemGap;
            if (themeCount <= 0)
            {
                return l;
            }

            // "화면 꾸미기": 종목 아래(ADR-0040 §1). 폭이 되면 한 줄, 아니면 한 줄에 하나씩.
            y += gridH + SectionGap;
            l.ThemeHeader = new LayoutBox(0f, y, width, themeHeaderHeight);
            y += themeHeaderHeight + ItemGap;
            var tPerRow = ThemePerRow(width, themeCount);
            var tw = (width - UiSizes.Gap * (tPerRow - 1)) / tPerRow;
            var th = Math.Max(ModeButtonMinHeight, themeButtonHeight);
            var tRows = (themeCount + tPerRow - 1) / tPerRow;
            var themes = new List<LayoutBox>();
            for (var i = 0; i < themeCount; i++)
            {
                themes.Add(new LayoutBox(i % tPerRow * (tw + UiSizes.Gap), i / tPerRow * (th + UiSizes.Gap), tw, th));
            }

            var tGridH = tRows * th + (tRows - 1) * UiSizes.Gap;
            l.ThemesPerRow = tPerRow;
            l.ThemeButtons = themes;
            l.Themes = new LayoutBox(0f, y, width, tGridH);
            l.TotalHeight = y + tGridH + ItemGap;
            return l;
        }
    }

    /// <summary>결과 화면: 세로 = 내용(스크롤) 위, 버튼 3개를 아래에 쌓음. 가로 = 왼쪽 내용, 오른쪽 버튼.</summary>
    public readonly struct ResultLayout
    {
        public const float ButtonHeight = 72f;
        public const int ButtonCount = 3;

        private ResultLayout(LayoutBox info, LayoutBox buttons)
        {
            Info = info;
            Buttons = buttons;
        }

        /// <summary>제목·까닭·점수·격려(스크롤 칸).</summary>
        public LayoutBox Info { get; }

        /// <summary>[한 번 더][설정 바꾸기][처음으로] — 어느 방향에서도 위아래로 쌓는다.</summary>
        public LayoutBox Buttons { get; }

        public static float ButtonsHeight => ButtonCount * ButtonHeight + (ButtonCount - 1) * UiSizes.Gap;

        public static ResultLayout Compute(ScreenMetrics screen)
        {
            var safe = screen.Safe;
            if (screen.Shape == ScreenShape.Portrait)
            {
                var w = Math.Min(safe.Width - 32f, BattleLayout.MaxColumnWidth);
                var x = safe.X + (safe.Width - w) / 2f;
                var buttons = new LayoutBox(x, safe.Y + 16f, w, ButtonsHeight);
                var infoBottom = buttons.Top + 16f;
                return new ResultLayout(new LayoutBox(x, infoBottom, w, safe.Top - 12f - infoBottom), buttons);
            }

            var infoW = safe.Width * 0.6f - 32f;
            var info = new LayoutBox(safe.X + 24f, safe.Y + 12f, infoW, safe.Height - 24f);
            var buttonsW = Math.Min(400f, safe.Width - info.Right - 24f - 24f);
            var buttonsX = info.Right + 24f + (safe.Width - info.Right - 24f - 24f - buttonsW) / 2f;
            var buttonsY = safe.Y + Math.Max(12f, (safe.Height - ButtonsHeight) / 2f);
            return new ResultLayout(info, new LayoutBox(buttonsX, buttonsY, buttonsW, ButtonsHeight));
        }
    }

    /// <summary>
    /// 확인 창: 가운데 카드. 세로는 폭 = 내용 열 − 32dp(최대 480), 버튼을 위아래로 쌓는다. 가로는 최대 480dp, 버튼을 나란히(간격 12dp 이상).
    /// </summary>
    public sealed class DialogLayout
    {
        public const float MaxCardWidth = 480f;
        public const float Padding = 24f;
        public const float TextGap = 8f;
        public const float ButtonsTopGap = 16f;

        /// <summary>버튼 사이 간격(ADR-0028 §3: 12dp 이상).</summary>
        public const float ButtonGap = 12f;

        public const float ButtonHeight = 72f;

        public LayoutBox Card { get; private set; }

        /// <summary>카드 안의 상대 좌표(위에서부터).</summary>
        public IReadOnlyList<LayoutBox> Texts { get; private set; }

        /// <summary>카드 안의 상대 좌표.</summary>
        public IReadOnlyList<LayoutBox> Buttons { get; private set; }

        public bool ButtonsStacked { get; private set; }

        public static float CardWidth(ScreenShape shape, LayoutBox region)
        {
            return Math.Max(0f, Math.Min(MaxCardWidth, region.Width - 32f));
        }

        public static float TextWidth(ScreenShape shape, LayoutBox region)
        {
            return CardWidth(shape, region) - 2 * Padding;
        }

        /// <summary>
        /// 창을 놓을 영역: <paramref name="content"/>에서 <paramref name="avoid"/>(남은 시간 칸 — 창에 가려지지 않게)의 위·아래 중 넓은 쪽.
        /// </summary>
        public static LayoutBox RegionAvoiding(LayoutBox content, LayoutBox avoid)
        {
            if (avoid.IsEmpty || !content.Overlaps(avoid))
            {
                return content;
            }

            var above = new LayoutBox(content.X, avoid.Top + ButtonGap, content.Width, content.Top - avoid.Top - ButtonGap);
            var below = new LayoutBox(content.X, content.Y, content.Width, avoid.Y - ButtonGap - content.Y);
            return above.Height >= below.Height ? above : below;
        }

        /// <param name="region">창을 놓을 영역(안전 영역·키보드 위).</param>
        /// <param name="textHeights">글 칸 높이(위에서부터, 카드 폭으로 잰 값).</param>
        public static DialogLayout Compute(ScreenShape shape, LayoutBox region, IReadOnlyList<float> textHeights, int buttonCount)
        {
            var cardW = CardWidth(shape, region);
            var stacked = shape == ScreenShape.Portrait && buttonCount > 1;
            var buttonsH = stacked ? buttonCount * ButtonHeight + (buttonCount - 1) * ButtonGap : (buttonCount > 0 ? ButtonHeight : 0f);
            var textsH = 0f;
            for (var i = 0; i < textHeights.Count; i++)
            {
                textsH += textHeights[i] + (i > 0 ? TextGap : 0f);
            }

            var cardH = Padding + textsH + ButtonsTopGap + buttonsH + Padding;
            cardH = Math.Min(cardH, Math.Max(0f, region.Height));
            var card = region.Centered(cardW, cardH);

            var texts = new List<LayoutBox>();
            var y = cardH - Padding;
            foreach (var h in textHeights)
            {
                texts.Add(new LayoutBox(Padding, y - h, cardW - 2 * Padding, h));
                y -= h + TextGap;
            }

            var buttons = new List<LayoutBox>();
            if (stacked)
            {
                for (var i = 0; i < buttonCount; i++)
                {
                    // 위에서부터 순서대로(첫 버튼이 맨 위).
                    var by = Padding + (buttonCount - 1 - i) * (ButtonHeight + ButtonGap);
                    buttons.Add(new LayoutBox(Padding, by, cardW - 2 * Padding, ButtonHeight));
                }
            }
            else if (buttonCount > 0)
            {
                var bw = (cardW - 2 * Padding - (buttonCount - 1) * ButtonGap) / buttonCount;
                for (var i = 0; i < buttonCount; i++)
                {
                    buttons.Add(new LayoutBox(Padding + i * (bw + ButtonGap), Padding, bw, ButtonHeight));
                }
            }

            return new DialogLayout { Card = card, Texts = texts, Buttons = buttons, ButtonsStacked = stacked };
        }
    }
}
