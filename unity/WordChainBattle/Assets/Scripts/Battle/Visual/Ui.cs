// 코드로 uGUI를 짜는 도우미. 씬·프리팹 파일을 손으로 쓰지 않기 위해 화면은 모두 코드로 만든다.
// 크기 단위는 dp(DpCanvasScaler). 글자는 모두 TextMeshPro + KoreanFont.
using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace WordChainBattle.Visual
{
    /// <summary>
    /// 화면 색(ADR-0032 §1의 값). 글자와 바탕의 대비가 4.5:1 이상이다 — 흰 글자 × 색 버튼도 4.5:1(큰 글자 3:1 예외를 쓰지 않는다,
    /// 꾸밈 글꼴이 한 굵기뿐이라서 — kid-safety 2026-12-07). 기준은 손계산이 아니라 EditMode 대비 검사(UiColorContrastTests)다.
    /// ADR 값 가운데 검사를 통과하지 못한 것은 토큰 이름을 두고 어둡게 고쳤다: Primary #2F6FD6 → #2A64C2(칩·크림 바탕 위 글자 4.5 미만),
    /// Disabled 글자 #6B6B78 → #50505C(회색 판 위 3.4).
    /// 기능 색은 모든 동물 테마에서 같고(ADR-0039 §1), <see cref="Background"/>만 현재 테마(<see cref="UiThemes.Current"/>)를 따른다.
    /// </summary>
    public static class UiColors
    {
        /// <summary>화면 바탕 — 현재 테마의 값(강아지 = 크림 #FFF4DC).</summary>
        public static Color Background => UiThemes.Current.Background;

        /// <summary>카드·입력창(#FFFFFF).</summary>
        public static readonly Color Panel = Hex(0xFFFFFF);

        /// <summary>덮개 창(확인 창·자료 출처)의 판. 뒤 화면이 비치지 않게 불투명하다.</summary>
        public static readonly Color DialogPanel = Hex(0xFFFFFF);

        /// <summary>본문·단어(먹보라 #2B2A3A).</summary>
        public static readonly Color Text = Hex(0x2B2A3A);

        public static readonly Color TextOnDark = Color.white;

        /// <summary>스티커 테두리(3dp) 색.</summary>
        public static readonly Color Outline = Hex(0x2B2A3A);

        /// <summary>주 버튼, 1번 선수(파랑). ADR #2F6FD6을 대비 검사에 맞게 어둡게.</summary>
        public static readonly Color Primary = Hex(0x2A64C2);

        /// <summary>보조 버튼(회보라).</summary>
        public static readonly Color Secondary = Hex(0x5F5B7A);

        /// <summary>주황 버튼('모르겠어요')·안내 배지 바탕. 글자 색으로는 쓰지 않는다.</summary>
        public static readonly Color Accent = Hex(0xB04D00);

        /// <summary>수락·시작(초록).</summary>
        public static readonly Color Good = Hex(0x147538);

        /// <summary>못 누르는 것의 판. 그 위 글자는 <see cref="Text"/> 또는 <see cref="DisabledText"/>.</summary>
        public static readonly Color Disabled = Hex(0xCFCFD6);

        /// <summary><see cref="Disabled"/> 판 위의 흐린 글자. ADR #6B6B78을 대비 검사에 맞게 어둡게.</summary>
        public static readonly Color DisabledText = Hex(0x50505C);

        public static readonly Color Dim = new Color(0f, 0f, 0f, 0.45f);

        /// <summary>남은 시간 5초 이하. 색만으로 알리지 않는다.</summary>
        public static readonly Color Warning = Hex(0xBD330F);

        /// <summary>강조 바탕(차례 표시, 별). 글자색으로 쓰지 않는다.</summary>
        public static readonly Color Sunny = Hex(0xFFD24A);

        public static readonly Color NoticeBackground = Hex(0xFFF1B8);
        public static readonly Color Chip = Hex(0xD9EBFF);

        /// <summary>
        /// 플레이어 색(0번 파랑 = <see cref="Primary"/>, 1번 주황 #B34F05). 색만으로 구분하지 않도록 이름 글자와 함께 쓴다.
        /// 장식에는 쓰지 않는다(ADR-0039 §1).
        /// </summary>
        public static readonly Color[] Player =
        {
            Hex(0x2A64C2),
            Hex(0xB34F05),
        };

        /// <summary>0xRRGGBB → 불투명 색(sRGB 값 그대로).</summary>
        public static Color Hex(uint rgb)
        {
            return new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f);
        }

        /// <summary>버튼 턱(아래 그림자) 색: 버튼 색을 어둡게(ADR-0032 §2).</summary>
        public static Color Darken(Color color, float factor = 0.72f)
        {
            return new Color(color.r * factor, color.g * factor, color.b * factor, color.a);
        }
    }

    /// <summary>uGUI 요소를 만드는 함수 모음.</summary>
    public static class Ui
    {
        private const int UiLayer = 5;

        /// <summary>새 RectTransform.</summary>
        public static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform)) { layer = UiLayer };
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            return rect;
        }

        /// <summary>부모를 가득 채운다(여백 dp).</summary>
        public static RectTransform Stretch(RectTransform rect, float left = 0, float bottom = 0, float right = 0, float top = 0)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = new Vector2(left, bottom);
            rect.offsetMax = new Vector2(-right, -top);
            return rect;
        }

        /// <summary>위쪽 띠: 위에서 <paramref name="top"/>만큼 내려와 높이 <paramref name="height"/>.</summary>
        public static RectTransform TopBand(RectTransform rect, float top, float height, float left = 0, float right = 0)
        {
            rect.anchorMin = new Vector2(0, 1);
            rect.anchorMax = new Vector2(1, 1);
            rect.pivot = new Vector2(0.5f, 1);
            rect.offsetMin = new Vector2(left, -top - height);
            rect.offsetMax = new Vector2(-right, -top);
            return rect;
        }

        /// <summary>아래쪽 띠: 아래에서 <paramref name="bottom"/>만큼 올라와 높이 <paramref name="height"/>.</summary>
        public static RectTransform BottomBand(RectTransform rect, float bottom, float height, float left = 0, float right = 0)
        {
            rect.anchorMin = new Vector2(0, 0);
            rect.anchorMax = new Vector2(1, 0);
            rect.pivot = new Vector2(0.5f, 0);
            rect.offsetMin = new Vector2(left, bottom);
            rect.offsetMax = new Vector2(-right, bottom + height);
            return rect;
        }

        /// <summary>앵커 한 점 기준 고정 크기.</summary>
        public static RectTransform Place(RectTransform rect, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
        {
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        /// <summary>
        /// 배치 계산(Layout/*.cs)의 사각형을 그대로 놓는다: 부모의 왼쪽 아래 기준 (x, y, 폭, 높이) dp.
        /// 화면 요소를 새로 만들지 않고 위치만 옮기는 데 쓴다(회전해도 입력창의 글자·초점이 남는다 — ADR-0028 §6).
        /// </summary>
        public static RectTransform SetBox(RectTransform rect, LayoutBox box)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.zero;
            rect.pivot = Vector2.zero;
            rect.anchoredPosition = new Vector2(box.X, box.Y);
            rect.sizeDelta = new Vector2(box.Width, box.Height);
            return rect;
        }

        /// <summary>부모의 왼쪽 위에서 (x, 아래로 y) 떨어진 곳에 (폭, 높이). 스크롤 내용 안에 위에서부터 쌓을 때 쓴다.</summary>
        public static RectTransform SetTopLeft(RectTransform rect, float x, float yFromTop, float width, float height)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, -yFromTop);
            rect.sizeDelta = new Vector2(width, height);
            return rect;
        }

        /// <summary>
        /// 세로 스크롤 칸. 내용(<paramref name="content"/>)은 위에 붙고 높이는 호출자가 정한다(<see cref="SetContentHeight"/>).
        /// 내용이 넘쳐도 칸을 줄이지 않는다 — 글자가 사라지지 않게 스크롤한다(ADR-0028 §3).
        /// 넘치면 오른쪽 막대와 아래쪽 흐려지는 띠로 "아래에 더 있어요"를 보인다(<see cref="ScrollHint"/>, <paramref name="behind"/> = 칸 뒤의 바탕색).
        /// </summary>
        public static ScrollRect MakeScroll(string name, Transform parent, out RectTransform content, Color? behind = null)
        {
            var viewport = MakeImage(name, parent, new Color(1f, 1f, 1f, 0f), null, true);
            viewport.gameObject.AddComponent<RectMask2D>();
            content = Rect("Content", viewport.transform);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.offsetMin = Vector2.zero;
            content.offsetMax = Vector2.zero;
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.viewport = viewport.rectTransform;
            scroll.content = content;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 30f;
            var hint = ScrollHint.Attach(scroll, behind ?? UiColors.Background);
            hint.FollowsTheme = !behind.HasValue;
            return scroll;
        }

        /// <summary>스크롤 내용 높이(dp).</summary>
        public static void SetContentHeight(RectTransform content, float height)
        {
            content.sizeDelta = new Vector2(0f, Mathf.Max(0f, height));
        }

        /// <summary>
        /// 글자가 폭 <paramref name="width"/>에서 차지하는 높이(dp, 올림). 줄 바꿈은 글자 칸의 설정 그대로(한국어는 띄어쓰기에서만).
        /// 최소 한 줄 높이(<see cref="LineHeight"/>)를 돌려준다.
        /// </summary>
        public static float PreferredHeight(TextMeshProUGUI label, float width)
        {
            var min = LineHeight(label.fontSize);
            if (string.IsNullOrEmpty(label.text) || width <= 1f)
            {
                return min;
            }

            var size = label.GetPreferredValues(label.text, width, 0f);
            return Mathf.Max(min, Mathf.Ceil(size.y) + 2f);
        }

        /// <summary>글자가 한 줄로 차지하는 폭(dp).</summary>
        public static float PreferredWidth(TextMeshProUGUI label, string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return 0f;
            }

            return label.GetPreferredValues(text, float.PositiveInfinity, float.PositiveInfinity).x;
        }

        /// <summary>가로 비율 구간(0~1)을 차지하고 세로는 가득.</summary>
        public static RectTransform Columns(RectTransform rect, float fromX, float toX, float padding = 0)
        {
            rect.anchorMin = new Vector2(fromX, 0);
            rect.anchorMax = new Vector2(toX, 1);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = new Vector2(padding, 0);
            rect.offsetMax = new Vector2(-padding, 0);
            return rect;
        }

        /// <summary>단색 또는 도형 이미지.</summary>
        public static Image MakeImage(string name, Transform parent, Color color, Sprite sprite = null, bool raycast = false)
        {
            var rect = Rect(name, parent);
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = raycast;
            if (sprite != null && sprite.border != Vector4.zero)
            {
                image.type = UnityEngine.UI.Image.Type.Sliced;
            }

            return image;
        }

        /// <summary>둥근 판.</summary>
        public static Image MakePanel(string name, Transform parent, Color color)
        {
            return MakeImage(name, parent, color, ProceduralSprites.Rounded, true);
        }

        /// <summary>Noto Sans KR 한 줄 높이 ≈ 글자 크기 × 1.45(오름 1.16 + 내림 0.29). 칸 높이는 이 값 × 글자 크기 이상으로 잡는다.</summary>
        public const float LineHeightFactor = 1.5f;

        /// <summary>글자 크기 <paramref name="size"/>의 한 줄이 들어가는 칸 높이(dp, 올림).</summary>
        public static float LineHeight(float size)
        {
            return Mathf.Ceil(size * LineHeightFactor);
        }

        /// <summary>
        /// TMP 글자. 서식 태그는 끈다(사전 단어·입력이 태그로 해석되지 않게). 글자 크기는 dp.
        /// 넘침 모드는 Overflow(칸을 넘어도 그린다). Ellipsis/Truncate는 칸 높이보다 높은 줄을 통째로 지워 글자가 사라진다.
        /// 게다가 TMP(6000.6)는 굵은 글자(Bold)의 "…"를 굵은 글꼴 칸(fontWeightTable)에서만 찾고 본 글꼴로 되돌아가지 않아,
        /// 굵은 글꼴 에셋이 없는 지금은 Ellipsis가 늘 Truncate로 바뀐다(기기 로그 경고). 그래서 "…"에 기대지 않는다.
        /// 넘칠 만한 칸은 높이를 <see cref="LineHeight"/> 이상으로 잡고, 폭이 모자라면 <see cref="AutoSize"/>로 줄인다.
        /// </summary>
        public static TextMeshProUGUI MakeText(string name, Transform parent, string text, float size, Color color,
            TextAlignmentOptions alignment = TextAlignmentOptions.Center, bool bold = false, FontRole role = FontRole.Body)
        {
            var rect = Rect(name, parent);
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            label.richText = false;
            label.fontSize = Mathf.Max(size, UiSizes.MinCreditsText);
            label.color = color;
            label.alignment = alignment;
            label.textWrappingMode = TextWrappingModes.Normal;
            label.overflowMode = TextOverflowModes.Overflow;
            label.raycastTarget = false;
            ApplyFont(label, role, bold);
            label.text = text ?? string.Empty;
            return label;
        }

        /// <summary>
        /// 꾸밈 글꼴(원주체) 글자 — 제목·결과 문구처럼 <b>코드에 적힌 고정 문구</b>(GameText.DisplayStrings)만, 32dp 이상(ADR-0038, kid-safety 2026-12-07).
        /// 닉네임·숫자·이어 붙인 글은 <see cref="MakeText"/>(Noto)를 쓴다. 꾸밈 글꼴이 없으면 Noto Bold로 그린다.
        /// </summary>
        public static TextMeshProUGUI MakeDisplayText(string name, Transform parent, string text, float size, Color color,
            TextAlignmentOptions alignment = TextAlignmentOptions.Center)
        {
            return MakeText(name, parent, text, size, color, alignment, true, FontRole.Display);
        }

        /// <summary>
        /// 글꼴·글자 모양을 역할대로 건다. 꾸밈 글꼴은 <see cref="KoreanFont.DisplayMinSize"/> 이상에서만 — 더 작은 글자는 본문 글꼴(굵게)로 바꾼다.
        /// </summary>
        public static void ApplyFont(TextMeshProUGUI label, FontRole role, bool bold)
        {
            if (role == FontRole.Display && label.fontSize < KoreanFont.DisplayMinSize)
            {
                role = FontRole.Body;
                bold = true;
            }

            label.font = KoreanFont.For(role);
            label.fontStyle = KoreanFont.StyleFor(role, bold);
            if (!label.TryGetComponent<FontRoleTag>(out var tag))
            {
                tag = label.gameObject.AddComponent<FontRoleTag>();
            }

            tag.Role = role;
        }

        /// <summary>글자 칸의 글꼴 역할(표시가 없으면 본문).</summary>
        public static FontRole RoleOf(TextMeshProUGUI label)
        {
            return label.TryGetComponent<FontRoleTag>(out var tag) ? tag.Role : FontRole.Body;
        }

        /// <summary>
        /// 긴 단어가 넘치면 <paramref name="maxSize"/>에서 <paramref name="minSize"/>까지 줄인다(최소 크기 아래로는 줄이지 않는다).
        /// </summary>
        public static void AutoSize(TextMeshProUGUI label, float minSize, float maxSize)
        {
            if (RoleOf(label) == FontRole.Display)
            {
                minSize = Mathf.Max(minSize, KoreanFont.DisplayMinSize); // 꾸밈 글꼴은 32dp 아래로 줄이지 않는다
            }

            label.enableAutoSizing = true;
            label.fontSizeMin = minSize;
            label.fontSizeMax = maxSize;
        }

        /// <summary>
        /// 글자가 있는 "말랑한 스티커" 버튼(ADR-0032 §2): 3dp 테두리, 6dp 턱(버튼 색을 어둡게), 누르면 쏙 들어간다(<see cref="StickerButton"/>).
        /// 칸 전체(RectTransform)가 터치 영역이고, 턱·테두리는 그 <b>안쪽</b>에 그린다 — 터치 영역·간격은 배치가 정한 그대로다.
        /// 높이는 레이아웃에서 정한다(<see cref="UiSizes.TouchHeight"/> 이상). 글자는 Noto Bold(kid-safety 2026-12-07 — 버튼에는 꾸밈 글꼴을 쓰지 않는다).
        /// 글 칸은 좌우 12dp, 위 <see cref="ButtonLabelTop"/>·아래 <see cref="ButtonLabelBottom"/> 안쪽이다(글 높이 + 16dp = 버튼 높이).
        /// 바탕색을 바꿀 때는 <see cref="SetButtonColor"/>(턱 색도 함께).
        /// </summary>
        public static Button MakeButton(string name, Transform parent, string label, Color background, Action onClick,
            float fontSize = UiSizes.Button, Color? textColor = null)
        {
            var root = Rect(name, parent);
            var touch = root.gameObject.AddComponent<TouchArea>();
            touch.raycastTarget = true;

            // 턱: 아래에 붙은 같은 모양(테두리 + 어두운 바탕). 몸통보다 StickerButton.Lip만큼 아래로 내려와 보인다.
            var lipOutline = MakeImage("LipOutline", root, UiColors.Outline, ProceduralSprites.Rounded);
            Stretch(lipOutline.rectTransform, 0, 0, 0, StickerButton.Lip);
            var lipFill = MakeImage("LipFill", lipOutline.transform, UiColors.Darken(background), ProceduralSprites.Rounded);
            Stretch(lipFill.rectTransform, StickerButton.Border, StickerButton.Border, StickerButton.Border, StickerButton.Border);

            // 몸통: 테두리 + 바탕. 누르면 이 칸이 내려가고 조금 작아진다.
            var face = Rect("Face", root);
            Stretch(face, 0, StickerButton.Lip, 0, 0);
            var faceOutline = MakeImage("FaceOutline", face, UiColors.Outline, ProceduralSprites.Rounded);
            Stretch(faceOutline.rectTransform);
            var fill = MakeImage("Fill", face, background, ProceduralSprites.Rounded);
            Stretch(fill.rectTransform, StickerButton.Border, StickerButton.Border, StickerButton.Border, StickerButton.Border);

            var button = root.gameObject.AddComponent<Button>();
            button.targetGraphic = fill;
            var colors = button.colors;
            colors.disabledColor = new Color(0.75f, 0.75f, 0.75f, 0.6f);
            button.colors = colors;
            if (onClick != null)
            {
                button.onClick.AddListener(() => onClick());
            }

            // 글 칸은 몸통 안(누르면 함께 내려간다). 버튼 칸 기준으로 좌우 12, 아래 12(턱 6 + 테두리 3 + 3), 위 4가 되게 몸통 기준으로 잡는다.
            var text = MakeText("Label", face, label, fontSize, textColor ?? UiColors.TextOnDark, bold: true);
            Stretch(text.rectTransform, 12, ButtonLabelBottom - StickerButton.Lip, 12, ButtonLabelTop);

            var sticker = root.gameObject.AddComponent<StickerButton>();
            sticker.Init(button, face, lipOutline.rectTransform, lipFill, fill, new[] { lipOutline, lipFill, faceOutline, fill }, text);
            return button;
        }

        /// <summary>
        /// 주 버튼에 테마의 귀를 단다(제안 ADR-0039 §4 — 주 버튼만, 대결 화면 제외). null이면 뗀다.
        /// 버튼 칸을 정한 뒤에 부르거나, 칸이 바뀌면 <see cref="RefreshEars"/>를 부른다.
        /// </summary>
        public static void SetEars(Button button, UiTheme theme)
        {
            if (button != null && button.TryGetComponent<StickerButton>(out var sticker))
            {
                sticker.SetEars(theme);
            }
        }

        /// <summary>버튼 칸·글이 바뀐 뒤 귀 배치를 다시 정한다.</summary>
        public static void RefreshEars(Button button)
        {
            if (button != null && button.TryGetComponent<StickerButton>(out var sticker))
            {
                sticker.RefreshEars();
            }
        }

        /// <summary>버튼 글 칸의 위 여백(dp, 버튼 칸 기준). 테두리 3dp + 1.</summary>
        public const float ButtonLabelTop = 4f;

        /// <summary>버튼 글 칸의 아래 여백(dp, 버튼 칸 기준). 턱 6dp + 테두리 3dp + 3.</summary>
        public const float ButtonLabelBottom = 12f;

        /// <summary>버튼 바탕색을 바꾼다(턱은 그 색을 어둡게).</summary>
        public static void SetButtonColor(Button button, Color background)
        {
            if (button.TryGetComponent<StickerButton>(out var sticker))
            {
                sticker.SetColor(background);
                return;
            }

            if (button.targetGraphic != null)
            {
                button.targetGraphic.color = background;
            }
        }

        /// <summary>버튼의 바탕색.</summary>
        public static Color ButtonColor(Button button)
        {
            return button.targetGraphic != null ? button.targetGraphic.color : Color.clear;
        }

        /// <summary>버튼의 글자.</summary>
        public static TextMeshProUGUI LabelOf(Button button)
        {
            return button.GetComponentInChildren<TextMeshProUGUI>(true);
        }

        /// <summary>가로 줄 배치(자식 크기를 균등하게 늘린다).</summary>
        public static HorizontalLayoutGroup Row(RectTransform rect, float spacing = UiSizes.Gap)
        {
            var layout = rect.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = spacing;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = true;
            return layout;
        }

        /// <summary>세로 줄 배치.</summary>
        public static VerticalLayoutGroup Column(RectTransform rect, float spacing = UiSizes.Gap, bool expandHeight = false)
        {
            var layout = rect.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = spacing;
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = expandHeight;
            return layout;
        }

        /// <summary>레이아웃 안에서의 선호 크기(-1은 지정 안 함).</summary>
        public static LayoutElement Size(Component component, float preferredWidth = -1, float preferredHeight = -1, float flexibleWidth = -1)
        {
            // Unity 객체에는 ?? 를 쓰지 않는다(에디터의 "가짜 null"을 거르지 못한다).
            if (!component.gameObject.TryGetComponent<LayoutElement>(out var element))
            {
                element = component.gameObject.AddComponent<LayoutElement>();
            }

            element.preferredWidth = preferredWidth;
            element.preferredHeight = preferredHeight;
            element.minHeight = preferredHeight;
            element.flexibleWidth = flexibleWidth;
            return element;
        }

        /// <summary>화면 하나의 캔버스(화면 공간, dp 배율).</summary>
        public static RectTransform MakeCanvas(string name, Transform parent, int sortingOrder = 0)
        {
            var go = new GameObject(name, typeof(RectTransform)) { layer = UiLayer };
            go.transform.SetParent(parent, false);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            go.AddComponent<DpCanvasScaler>();
            go.AddComponent<GraphicRaycaster>();
            return (RectTransform)go.transform;
        }

        /// <summary>EventSystem이 없으면 만든다(입력 모듈은 기본 입력 관리자 — Input System 패키지는 쓰지 않는다).</summary>
        public static void EnsureEventSystem(Transform parent)
        {
            if (EventSystem.current != null || UnityEngine.Object.FindAnyObjectByType<EventSystem>() != null)
            {
                return;
            }

            var go = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            go.transform.SetParent(parent, false);
        }
    }
}
