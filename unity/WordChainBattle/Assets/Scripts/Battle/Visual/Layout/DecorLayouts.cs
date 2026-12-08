// 동물 테마 장식의 배치(순수 함수 — 제안 ADR-0039 §5, 시험 T3·T4·T7, ADR-0040 P4).
//
// 규칙:
//   1. 장식은 자기 칸 안에만 그린다. 귀는 버튼 칸 안쪽(몸통을 위로 14dp, 코끼리는 양옆 10dp 들인 자리)에 둔다 — 터치 영역은 그대로.
//   2. 장식 칸은 남는 자리에서만 내준다. 다른 칸을 옮기거나 줄이지 않는다(장식을 켜고 꺼도 다른 칸이 같다).
//   3. 자리가 모자라면 장식이 가장 먼저 사라진다: 귀 — 버튼 칸 72dp 미만이거나 귀 때문에 글이 한 줄에 안 들어가면 없음.
//      마스코트 — 96×96dp 미만이면 없음, 최대 200dp. 쪽 제목 옆 얼굴 — 40dp.
//   4. 글자 칸과 겹치지 않는다.
using System;
using System.Collections.Generic;

namespace WordChainBattle.Visual
{
    /// <summary>장식 칸의 공통 값.</summary>
    public static class DecorLayout
    {
        /// <summary>마스코트의 가장 작은 크기(dp). 이보다 작으면 그리지 않는다.</summary>
        public const float MascotMin = 96f;

        /// <summary>마스코트의 가장 큰 크기(dp).</summary>
        public const float MascotMax = 200f;

        /// <summary>장식 칸과 이웃 칸 사이(dp).</summary>
        public const float Gap = 8f;

        /// <summary>쪽 제목 옆·테마 고르기 버튼 안의 작은 얼굴(dp).</summary>
        public const float SmallFace = 40f;

        /// <summary>
        /// 빈 영역 <paramref name="region"/> 가운데에 놓는 마스코트 칸(정사각형). 영역 가장자리에서 <see cref="Gap"/>만큼 떨어진다.
        /// 들어갈 자리가 96dp 미만이면 빈 칸.
        /// </summary>
        public static LayoutBox MascotIn(LayoutBox region)
        {
            if (region.IsEmpty)
            {
                return LayoutBox.Empty;
            }

            var side = Math.Min(MascotMax, Math.Min(region.Width, region.Height) - 2 * Gap);
            return side >= MascotMin ? region.Centered(side, side) : LayoutBox.Empty;
        }

        /// <summary>여러 빈 영역 가운데 가장 큰 마스코트가 들어가는 곳(같으면 앞의 것).</summary>
        public static LayoutBox LargestMascot(params LayoutBox[] regions)
        {
            var best = LayoutBox.Empty;
            foreach (var region in regions)
            {
                var box = MascotIn(region);
                if (!box.IsEmpty && (best.IsEmpty || box.Width > best.Width + 0.01f))
                {
                    best = box;
                }
            }

            return best;
        }
    }

    /// <summary>
    /// 귀 달린 주 버튼의 배치(버튼 칸 기준, 원점 왼쪽 아래). 귀가 없으면 몸통 = 버튼 칸, 글 칸 = 지금의 스티커 버튼과 같다.
    /// </summary>
    public readonly struct ButtonEarLayout
    {
        /// <summary>귀를 다는 가장 낮은 버튼 칸 높이(dp).</summary>
        public const float MinButtonHeight = 72f;

        /// <summary>몸통의 가장 낮은 높이(dp).</summary>
        public const float MinBodyHeight = 48f;

        /// <summary>귀 자리: 몸통을 위에서 들이는 높이(dp).</summary>
        public const float TopInset = 14f;

        /// <summary>코끼리 귀 자리: 몸통을 양옆에서 들이는 폭(dp).</summary>
        public const float SideInset = 10f;

        /// <summary>귀가 없을 때 글 칸의 좌우 여백(dp — 스티커 버튼과 같다).</summary>
        public const float LabelPadX = 12f;

        /// <summary>
        /// 귀를 달았을 때 글 칸이 가져야 할 높이 = 글자 크기 × 1.25. 한글 글자 몸(약 1em)과 위아래 여유가 들어가는 높이다.
        /// (한 줄 칸 높이 1.5배는 영문 내림까지 넣은 값 — 버튼 글은 한 줄 한글이라 1.25배면 테두리에 닿지 않는다.)
        /// </summary>
        public const float LabelHeightFactor = 1.25f;

        private ButtonEarLayout(bool hasEars, LayoutBox button, LayoutBox body, LayoutBox leftEar, LayoutBox rightEar, LayoutBox label)
        {
            HasEars = hasEars;
            Button = button;
            Body = body;
            LeftEar = leftEar;
            RightEar = rightEar;
            Label = label;
        }

        public bool HasEars { get; }

        /// <summary>버튼 칸(터치 영역) — 귀가 있어도 같다.</summary>
        public LayoutBox Button { get; }

        /// <summary>몸통(턱 포함). 귀가 있으면 버튼 칸 안쪽으로 들어온다.</summary>
        public LayoutBox Body { get; }

        public LayoutBox LeftEar { get; }

        public LayoutBox RightEar { get; }

        /// <summary>글 칸.</summary>
        public LayoutBox Label { get; }

        /// <summary>
        /// 귀 배치. <paramref name="ears"/>가 null이면 귀 없음. <paramref name="labelWidth"/>는 글이 한 줄로 차지하는 폭(dp) —
        /// 귀를 달면 그 폭이 글 칸에 안 들어갈 때는 귀를 뺀다(글자를 줄이거나 두 줄로 만들지 않는다 — 시험 T3).
        /// <paramref name="labelSize"/>(글자 크기 dp)를 주면 글 칸 높이가 <see cref="LabelHeightFactor"/>배보다 낮을 때도 귀를 뺀다.
        /// </summary>
        public static ButtonEarLayout Compute(UiEarKind? ears, float width, float height, float labelWidth = 0f, float labelSize = 0f)
        {
            var button = new LayoutBox(0f, 0f, width, height);
            var plain = new ButtonEarLayout(false, button, button, LayoutBox.Empty, LayoutBox.Empty, LabelIn(width, LabelPadX, button));
            if (!ears.HasValue || height < MinButtonHeight - 0.01f)
            {
                return plain;
            }

            LayoutBox body;
            LayoutBox left;
            LayoutBox right;
            float padX;
            switch (ears.Value)
            {
                case UiEarKind.Floppy:
                {
                    // 처진 귀: 몸통 양쪽 위 모서리에서 아래로 늘어진 타원(몸통 위에 겹쳐 그린다). 글은 귀 옆으로 비킨다.
                    const float w = 22f;
                    const float h = 42f;
                    body = new LayoutBox(0f, 0f, width, height - TopInset);
                    left = new LayoutBox(2f, height - 4f - h, w, h);
                    right = new LayoutBox(width - 2f - w, height - 4f - h, w, h);
                    padX = left.Right + 4f;
                    break;
                }

                case UiEarKind.Long:
                {
                    // 긴 귀: 몸통 위로 선 좁은 타원 둘(몸통 뒤 — 몸통 테두리 아래까지만 내려온다). 글 칸 위끝에 닿기만 한다.
                    const float w = 13f;
                    var h = TopInset + Ui.ButtonLabelTop;
                    body = new LayoutBox(0f, 0f, width, height - TopInset);
                    var cx = Math.Max(34f, width * 0.2f);
                    left = new LayoutBox(cx - w / 2f, height - h, w, h);
                    right = new LayoutBox(width - cx - w / 2f, height - h, w, h);
                    padX = LabelPadX;
                    break;
                }

                default:
                {
                    // 큰 귀: 몸통 양옆 위의 큰 원 둘(몸통 뒤). 몸통을 양옆으로 10dp 들여 귀가 보이게 한다.
                    const float d = 34f;
                    body = new LayoutBox(SideInset, 0f, width - 2 * SideInset, height - TopInset);
                    left = new LayoutBox(0f, height - 4f - d, d, d);
                    right = new LayoutBox(width - d, height - 4f - d, d, d);
                    padX = left.Right + 2f;
                    break;
                }
            }

            var label = LabelIn(width, padX, body);
            if (body.Height < MinBodyHeight - 0.01f || label.Width <= 0f || labelWidth > label.Width + 0.01f
                || label.Height < labelSize * LabelHeightFactor - 0.01f)
            {
                return plain;
            }

            return new ButtonEarLayout(true, button, body, left, right, label);
        }

        /// <summary>글 칸: 버튼 칸 좌우 <paramref name="padX"/>, 몸통 아래에서 <see cref="Ui.ButtonLabelBottom"/>, 몸통 위에서 <see cref="Ui.ButtonLabelTop"/>.</summary>
        private static LayoutBox LabelIn(float width, float padX, LayoutBox body)
        {
            var bottom = body.Y + Ui.ButtonLabelBottom;
            var top = body.Top - Ui.ButtonLabelTop;
            return new LayoutBox(padX, bottom, width - 2 * padX, top - bottom);
        }
    }

    /// <summary>
    /// 테마 고르기 버튼 안(버튼 칸 기준, 원점 왼쪽 아래 — ADR-0040 §1, P4): 작은 얼굴 칸 | [이름 칸 / "골랐어요" 칸].
    /// 얼굴 칸과 글자 칸은 겹치지 않는다. 글자는 늘 24dp이고, 자리가 모자라면 얼굴이 먼저 사라진다.
    /// </summary>
    public readonly struct ThemeButtonLayout
    {
        /// <summary>테마 이름·"골랐어요" 글자 크기(dp).</summary>
        public const float TextSize = UiSizes.MinNoticeAndButton;

        /// <summary>얼굴과 글자 사이(dp).</summary>
        public const float FaceGap = 8f;

        private ThemeButtonLayout(bool hasFace, LayoutBox face, LayoutBox name, LayoutBox selected)
        {
            HasFace = hasFace;
            Face = face;
            Name = name;
            Selected = selected;
        }

        public bool HasFace { get; }

        public LayoutBox Face { get; }

        /// <summary>테마 이름 칸(이름만 — 다른 말을 붙이지 않는다).</summary>
        public LayoutBox Name { get; }

        /// <summary>"골랐어요" 칸(이름 아래 줄의 다른 칸).</summary>
        public LayoutBox Selected { get; }

        /// <summary>글 두 줄의 높이(dp).</summary>
        public static float TextBlockHeight => 2 * Ui.LineHeight(TextSize);

        /// <summary>버튼 높이: 글 두 줄 + 버튼 글 여백, 88dp 이상.</summary>
        public static float ButtonHeight => Math.Max(PlayersPageLayout.ModeButtonMinHeight, TextBlockHeight + Ui.ButtonLabelTop + Ui.ButtonLabelBottom);

        /// <param name="textWidth">이름·"골랐어요" 가운데 긴 것의 한 줄 폭(dp).</param>
        public static ThemeButtonLayout Compute(float width, float height, float textWidth)
        {
            var pad = ButtonEarLayout.LabelPadX;
            var bottom = Ui.ButtonLabelBottom;
            var inner = height - Ui.ButtonLabelTop - bottom;
            var line = inner / 2f;
            var withFace = width - 2 * pad - DecorLayout.SmallFace - FaceGap >= textWidth && inner >= DecorLayout.SmallFace;
            float textX;
            var face = LayoutBox.Empty;
            if (withFace)
            {
                // 얼굴 + 글 묶음을 가운데에.
                var group = DecorLayout.SmallFace + FaceGap + textWidth;
                var faceX = Math.Max(pad, (width - group) / 2f);
                face = new LayoutBox(faceX, bottom + (inner - DecorLayout.SmallFace) / 2f, DecorLayout.SmallFace, DecorLayout.SmallFace);
                textX = face.Right + FaceGap;
            }
            else
            {
                textX = pad;
            }

            var textW = Math.Max(0f, width - pad - textX);
            var name = new LayoutBox(textX, bottom + line, textW, line);
            var selected = new LayoutBox(textX, bottom, textW, line);
            return new ThemeButtonLayout(withFace, face, name, selected);
        }
    }

    /// <summary>
    /// 결과 화면 내용 칸(스크롤 칸 안, <b>위에서부터</b> 좌표 — LayoutBox.Y는 칸 위에서 내려온 거리): 제목 → 까닭 → 점수 카드 2장 → 격려 → (마스코트).
    /// 마스코트는 내용 칸 아래쪽의 남는 자리, 가운데에 둔다(ADR-0039 §5의 7). 자리는 화면 크기와 <b>가장 긴 까닭 줄</b>로만 정하므로
    /// 승리·기권·시작 단어 없음 어느 종료에서도 같다(시험 T7). 승자 이름(제목)·점수 카드와는 격려 줄("둘 다 멋졌어요!")과 8dp 이상으로 떨어진다.
    /// </summary>
    public sealed class ResultInfoLayout
    {
        public const float TopPadding = 8f;
        public const float ScoreCardHeight = 120f;

        public LayoutBox Headline { get; private set; }

        public LayoutBox Reason { get; private set; }

        public LayoutBox[] Cards { get; } = new LayoutBox[2];

        public LayoutBox Encourage { get; private set; }

        /// <summary>마스코트 칸(비어 있으면 없음).</summary>
        public LayoutBox Mascot { get; private set; }

        public bool CardsSideBySide { get; private set; }

        /// <summary>내용 높이.</summary>
        public float TotalHeight { get; private set; }

        /// <param name="width">내용 폭.</param>
        /// <param name="viewportHeight">스크롤 칸 높이.</param>
        /// <param name="headlineHeight">제목 칸 높이.</param>
        /// <param name="reasonHeight">이번 까닭 줄 높이(잰 값).</param>
        /// <param name="longestReasonHeight">모든 종료의 까닭 줄 가운데 가장 높은 것(마스코트 자리를 종료와 무관하게 정한다).</param>
        /// <param name="encourageHeight">격려 줄 높이.</param>
        /// <param name="decor">장식을 그리는가(꺼도 다른 칸이 같다).</param>
        public static ResultInfoLayout Compute(float width, float viewportHeight, float headlineHeight, float reasonHeight, float longestReasonHeight,
            float encourageHeight, bool decor)
        {
            var l = new ResultInfoLayout();
            var y = Stack(l, width, headlineHeight, reasonHeight, encourageHeight);
            l.TotalHeight = y;
            l.Mascot = LayoutBox.Empty;
            if (!decor)
            {
                return l;
            }

            // 가장 긴 까닭 줄일 때의 격려 줄 아래 끝 — 마스코트는 그보다 8dp 아래에서만.
            var worst = new ResultInfoLayout();
            Stack(worst, width, headlineHeight, Math.Max(reasonHeight, longestReasonHeight), encourageHeight);
            var worstBottom = worst.Encourage.Y + worst.Encourage.Height;
            var side = Math.Min(DecorLayout.MascotMax, Math.Min(width - 2 * DecorLayout.Gap, viewportHeight - worstBottom - 2 * DecorLayout.Gap));
            if (side < DecorLayout.MascotMin)
            {
                return l;
            }

            l.Mascot = new LayoutBox((width - side) / 2f, viewportHeight - DecorLayout.Gap - side, side, side);
            l.TotalHeight = Math.Max(l.TotalHeight, viewportHeight);
            return l;
        }

        /// <summary>지금 결과 화면의 쌓는 방법 그대로(장식과 무관).</summary>
        private static float Stack(ResultInfoLayout l, float width, float headlineHeight, float reasonHeight, float encourageHeight)
        {
            var y = TopPadding;
            l.Headline = new LayoutBox(0f, y, width, headlineHeight);
            y += headlineHeight + 4f;
            l.Reason = new LayoutBox(0f, y, width, reasonHeight);
            y += reasonHeight + UiSizes.Gap;

            l.CardsSideBySide = width >= 2 * 200f + UiSizes.Gap * 2;
            if (l.CardsSideBySide)
            {
                var cardW = Math.Min(360f, (width - UiSizes.Gap * 2) / 2f);
                var startX = (width - (cardW * 2 + UiSizes.Gap * 2)) / 2f;
                for (var i = 0; i < 2; i++)
                {
                    l.Cards[i] = new LayoutBox(startX + i * (cardW + UiSizes.Gap * 2), y, cardW, ScoreCardHeight);
                }

                y += ScoreCardHeight + UiSizes.Gap;
            }
            else
            {
                for (var i = 0; i < 2; i++)
                {
                    l.Cards[i] = new LayoutBox(0f, y, width, ScoreCardHeight);
                    y += ScoreCardHeight + UiSizes.Gap;
                }
            }

            l.Encourage = new LayoutBox(0f, y, width, encourageHeight);
            y += encourageHeight + 8f;
            return y;
        }
    }
}
