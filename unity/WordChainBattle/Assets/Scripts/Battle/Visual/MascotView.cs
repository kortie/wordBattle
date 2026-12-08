// 마스코트 얼굴(제안 ADR-0039 §2·§6·§7). 테마마다 얼굴 하나 — 점 눈, 작은 웃는 입(세 동물 모두). 표정은 바뀌지 않는다.
//   - 눈 둘레에 색 면을 두지 않는다(멍처럼 읽힌다). 강아지는 눈가 얼룩 대신 한쪽 귀를 DecorInner 색으로 칠한다.
//   - 코끼리 코는 아래로 내려와 휘고 끝이 위로 말려 올라간다. 웃는 입은 코와 떨어진 곳(코가 휘어 나간 반대쪽 아래)에 따로 그린다. 상아 없음.
//   - 이빨·발톱·눈물·화난 눈썹 없음. 판정·승패에 반응하지 않는다(얼굴을 바꾸는 길이 없다).
// 얼굴의 구성은 순수 자료(MascotSpec — 시험 T10이 읽는다)이고, MascotView가 그 자료로 Image를 겹쳐 만든다(16개 이하 — 시험 T6).
// 좌표는 얼굴 칸(정사각형)의 0~1 비율이라 칸 크기가 바뀌어도 모양이 같다.
// 움직임은 MascotIdle(Title·Result에서만): 4초에 한 번, 0.3초 동안 귀가 작게 까딱인다. 모든 결과에서 같다(ADR-0027·0039 §6).
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace WordChainBattle.Visual
{
    /// <summary>얼굴 조각의 종류.</summary>
    public enum MascotPartKind
    {
        Face,
        Ear,
        Eye,
        Nose,
        Trunk,
        Mouth,
        Cheek,
    }

    /// <summary>얼굴 조각의 모양.</summary>
    public enum MascotShape
    {
        /// <summary>원(칸이 정사각형이 아니면 타원).</summary>
        Circle,

        /// <summary>웃는 입(양 끝이 위로 올라간 곡선).</summary>
        Smile,

        /// <summary>코끼리 코(끝이 위로 말림).</summary>
        Trunk,
    }

    /// <summary>얼굴 조각의 색. 기능 색·선수 색은 쓰지 않는다.</summary>
    public enum MascotColor
    {
        /// <summary>테마의 털 색(<see cref="UiTheme.DecorFur"/>).</summary>
        Fur,

        /// <summary>테마의 귀 안쪽·볼 색(<see cref="UiTheme.DecorInner"/>).</summary>
        Inner,

        /// <summary>눈·코·입의 먹색(<see cref="UiColors.Outline"/>).</summary>
        Ink,
    }

    /// <summary>얼굴 조각 하나(좌표는 얼굴 칸의 0~1 비율, 원점 왼쪽 아래).</summary>
    public sealed class MascotPart
    {
        public MascotPart(string name, MascotPartKind kind, MascotShape shape, LayoutBox box, MascotColor color, bool outlined,
            Vector2 pivot = default, int earSide = 0, LayoutBox inner = default)
        {
            Name = name;
            Kind = kind;
            Shape = shape;
            Box = box;
            Color = color;
            Outlined = outlined;
            Pivot = pivot == default ? new Vector2(0.5f, 0.5f) : pivot;
            EarSide = earSide;
            Inner = inner;
        }

        public string Name { get; }

        public MascotPartKind Kind { get; }

        public MascotShape Shape { get; }

        /// <summary>조각의 바깥 경계(윤곽 포함).</summary>
        public LayoutBox Box { get; }

        public MascotColor Color { get; }

        /// <summary>윤곽(<see cref="UiColors.Outline"/>)을 두르는가. 윤곽은 <see cref="Box"/> 안쪽에 그린다.</summary>
        public bool Outlined { get; }

        /// <summary>회전 중심(조각 안 비율). 귀가 까딱일 때 쓴다.</summary>
        public Vector2 Pivot { get; }

        /// <summary>귀: -1 왼쪽, 1 오른쪽. 귀가 아니면 0.</summary>
        public int EarSide { get; }

        /// <summary>귀 안쪽(<see cref="MascotColor.Inner"/>)의 자리 — 조각 안 비율. 비어 있으면 없음.</summary>
        public LayoutBox Inner { get; }

        /// <summary>귀 안쪽의 얼굴 칸 기준 자리(시험용).</summary>
        public LayoutBox InnerInFace => Inner.IsEmpty
            ? LayoutBox.Empty
            : new LayoutBox(Box.X + Inner.X * Box.Width, Box.Y + Inner.Y * Box.Height, Inner.Width * Box.Width, Inner.Height * Box.Height);

        /// <summary>이 조각이 만드는 Image 수(윤곽 1 + 속 1 + 귀 안쪽 1).</summary>
        public int ImageCount => (Outlined ? 2 : 1) + (Inner.IsEmpty ? 0 : 1);
    }

    /// <summary>테마별 얼굴 구성(순수 자료). 목록 순서가 그리는 순서다(뒤에 있는 것이 위에 그려진다).</summary>
    public static class MascotSpec
    {
        private static readonly LayoutBox FaceBox = new LayoutBox(0.17f, 0.09f, 0.66f, 0.66f);
        private static readonly LayoutBox EyeLeft = new LayoutBox(0.345f, 0.44f, 0.075f, 0.075f);
        private static readonly LayoutBox EyeRight = new LayoutBox(0.58f, 0.44f, 0.075f, 0.075f);

        private static readonly IReadOnlyList<MascotPart> Puppy = new[]
        {
            new MascotPart("Face", MascotPartKind.Face, MascotShape.Circle, FaceBox, MascotColor.Fur, true),
            // 처진 귀: 머리 양옆 위에서 아래로 늘어진 타원(얼굴 위에 그린다). 얼룩 대신 오른쪽 귀 전체를 DecorInner로.
            new MascotPart("EarLeft", MascotPartKind.Ear, MascotShape.Circle, new LayoutBox(0.06f, 0.3f, 0.21f, 0.46f), MascotColor.Fur, true,
                new Vector2(0.6f, 1f), -1),
            new MascotPart("EarRight", MascotPartKind.Ear, MascotShape.Circle, new LayoutBox(0.73f, 0.3f, 0.21f, 0.46f), MascotColor.Inner, true,
                new Vector2(0.4f, 1f), 1),
            new MascotPart("EyeLeft", MascotPartKind.Eye, MascotShape.Circle, EyeLeft, MascotColor.Ink, false),
            new MascotPart("EyeRight", MascotPartKind.Eye, MascotShape.Circle, EyeRight, MascotColor.Ink, false),
            new MascotPart("Nose", MascotPartKind.Nose, MascotShape.Circle, new LayoutBox(0.45f, 0.33f, 0.1f, 0.07f), MascotColor.Ink, false),
            new MascotPart("Mouth", MascotPartKind.Mouth, MascotShape.Smile, new LayoutBox(0.4f, 0.2f, 0.2f, 0.1f), MascotColor.Ink, false),
        };

        private static readonly IReadOnlyList<MascotPart> Rabbit = new[]
        {
            // 긴 귀: 위로 곧게 선 좁은 타원 둘(얼굴 뒤), 안쪽 분홍.
            new MascotPart("EarLeft", MascotPartKind.Ear, MascotShape.Circle, new LayoutBox(0.3f, 0.57f, 0.15f, 0.41f), MascotColor.Fur, true,
                new Vector2(0.5f, 0f), -1, new LayoutBox(0.27f, 0.2f, 0.46f, 0.66f)),
            new MascotPart("EarRight", MascotPartKind.Ear, MascotShape.Circle, new LayoutBox(0.55f, 0.57f, 0.15f, 0.41f), MascotColor.Fur, true,
                new Vector2(0.5f, 0f), 1, new LayoutBox(0.27f, 0.2f, 0.46f, 0.66f)),
            new MascotPart("Face", MascotPartKind.Face, MascotShape.Circle, FaceBox, MascotColor.Fur, true),
            new MascotPart("EyeLeft", MascotPartKind.Eye, MascotShape.Circle, EyeLeft, MascotColor.Ink, false),
            new MascotPart("EyeRight", MascotPartKind.Eye, MascotShape.Circle, EyeRight, MascotColor.Ink, false),
            new MascotPart("Nose", MascotPartKind.Nose, MascotShape.Circle, new LayoutBox(0.455f, 0.34f, 0.09f, 0.06f), MascotColor.Ink, false),
            new MascotPart("Mouth", MascotPartKind.Mouth, MascotShape.Smile, new LayoutBox(0.4f, 0.21f, 0.2f, 0.1f), MascotColor.Ink, false),
            // 볼: 눈보다 아래·바깥, 눈과 떨어뜨린다.
            new MascotPart("CheekLeft", MascotPartKind.Cheek, MascotShape.Circle, new LayoutBox(0.23f, 0.29f, 0.11f, 0.07f), MascotColor.Inner, false),
            new MascotPart("CheekRight", MascotPartKind.Cheek, MascotShape.Circle, new LayoutBox(0.66f, 0.29f, 0.11f, 0.07f), MascotColor.Inner, false),
        };

        private static readonly IReadOnlyList<MascotPart> Elephant = new[]
        {
            // 큰 귀: 양옆의 큰 원 둘(얼굴 뒤), 안쪽은 바깥쪽으로 치우친 분홍.
            new MascotPart("EarLeft", MascotPartKind.Ear, MascotShape.Circle, new LayoutBox(0.01f, 0.3f, 0.32f, 0.4f), MascotColor.Fur, true,
                new Vector2(1f, 0.6f), -1, new LayoutBox(0.12f, 0.2f, 0.56f, 0.6f)),
            new MascotPart("EarRight", MascotPartKind.Ear, MascotShape.Circle, new LayoutBox(0.67f, 0.3f, 0.32f, 0.4f), MascotColor.Fur, true,
                new Vector2(0f, 0.6f), 1, new LayoutBox(0.32f, 0.2f, 0.56f, 0.6f)),
            new MascotPart("Face", MascotPartKind.Face, MascotShape.Circle, FaceBox, MascotColor.Fur, true),
            new MascotPart("EyeLeft", MascotPartKind.Eye, MascotShape.Circle, EyeLeft, MascotColor.Ink, false),
            new MascotPart("EyeRight", MascotPartKind.Eye, MascotShape.Circle, EyeRight, MascotColor.Ink, false),
            // 코: 눈 사이 아래에서 시작해 오른쪽으로 휘며 끝이 위로 말려 올라간다.
            new MascotPart("Trunk", MascotPartKind.Trunk, MascotShape.Trunk, new LayoutBox(0.444f, 0.1f, 0.3f, 0.32f), MascotColor.Fur, true),
            // 입은 코와 따로, 코가 휘어 나간 반대쪽(왼쪽) 아래.
            new MascotPart("Mouth", MascotPartKind.Mouth, MascotShape.Smile, new LayoutBox(0.28f, 0.19f, 0.15f, 0.075f), MascotColor.Ink, false),
            new MascotPart("CheekLeft", MascotPartKind.Cheek, MascotShape.Circle, new LayoutBox(0.22f, 0.3f, 0.1f, 0.06f), MascotColor.Inner, false),
            new MascotPart("CheekRight", MascotPartKind.Cheek, MascotShape.Circle, new LayoutBox(0.7f, 0.33f, 0.1f, 0.06f), MascotColor.Inner, false),
        };

        /// <summary>테마의 얼굴 구성.</summary>
        public static IReadOnlyList<MascotPart> For(UiThemeId id)
        {
            switch (id)
            {
                case UiThemeId.Rabbit:
                    return Rabbit;
                case UiThemeId.Elephant:
                    return Elephant;
                default:
                    return Puppy;
            }
        }

        /// <summary>얼굴 하나의 Image 수.</summary>
        public static int ImageCount(UiThemeId id)
        {
            var n = 0;
            foreach (var part in For(id))
            {
                n += part.ImageCount;
            }

            return n;
        }
    }

    /// <summary>장식 표시(누름을 받지 않는다 — 시험 T5·T6이 훑는다). 화면 동작에는 쓰지 않는다.</summary>
    public sealed class DecorTag : MonoBehaviour
    {
        /// <summary>게임 오브젝트에 장식 표시를 붙이고 그 아래 그림의 누름을 끈다.</summary>
        public static void Mark(GameObject go)
        {
            if (!go.TryGetComponent<DecorTag>(out _))
            {
                go.AddComponent<DecorTag>();
            }

            foreach (var graphic in go.GetComponentsInChildren<Graphic>(true))
            {
                graphic.raycastTarget = false;
            }
        }
    }

    /// <summary>마스코트 얼굴 하나(장식 — 누를 수 없다).</summary>
    public sealed class MascotView : MonoBehaviour
    {
        /// <summary>윤곽 두께: 얼굴 칸의 2%를 1.5~3dp로(ADR-0039 §3의 4 — 3dp, 작은 얼굴은 가늘게).</summary>
        public const float MaxOutline = 3f;

        public const float MinOutline = 1.5f;

        private readonly List<Image> _images = new List<Image>();
        private readonly List<RectTransform> _insetFills = new List<RectTransform>();
        private readonly List<(RectTransform Ear, int Side)> _ears = new List<(RectTransform, int)>();
        private float _lastSize = -1f;

        public UiTheme Theme { get; private set; }

        /// <summary>만든 Image(시험용).</summary>
        public IReadOnlyList<Image> Images => _images;

        /// <summary>까딱이는 귀(시험용).</summary>
        public IReadOnlyList<(RectTransform Ear, int Side)> Ears => _ears;

        /// <summary>
        /// 얼굴을 만든다. <paramref name="animate"/>가 참이면 귀가 까딱인다(Title·Result). 자리·크기는 부르는 쪽이 RectTransform으로 정한다(정사각형).
        /// </summary>
        public static MascotView Create(string name, Transform parent, UiTheme theme, bool animate)
        {
            var rect = Ui.Rect(name, parent);
            var view = rect.gameObject.AddComponent<MascotView>();
            view.Build(theme ?? UiThemes.Current);
            if (animate)
            {
                var idle = rect.gameObject.AddComponent<MascotIdle>();
                idle.Init(view);
            }

            DecorTag.Mark(rect.gameObject);
            return view;
        }

        /// <summary>테마를 바꿔 다시 그린다(설정 화면에서 테마를 고를 때). 자리·움직임은 그대로.</summary>
        public void SetTheme(UiTheme theme)
        {
            theme = theme ?? UiThemes.Current;
            if (theme == Theme)
            {
                return;
            }

            for (var i = transform.childCount - 1; i >= 0; i--)
            {
                var child = transform.GetChild(i).gameObject;
                child.SetActive(false);
                if (Application.isPlaying)
                {
                    Destroy(child);
                }
                else
                {
                    DestroyImmediate(child);
                }
            }

            Build(theme);
            DecorTag.Mark(gameObject);
            if (TryGetComponent<MascotIdle>(out var idle))
            {
                idle.Init(this);
            }
        }

        private void Build(UiTheme theme)
        {
            Theme = theme;
            _images.Clear();
            _insetFills.Clear();
            _ears.Clear();
            _lastSize = -1f;
            foreach (var part in MascotSpec.For(theme.Id))
            {
                var group = Ui.Rect(part.Name, transform);
                Anchor(group, part.Box);
                group.pivot = part.Pivot;
                if (part.Kind == MascotPartKind.Ear)
                {
                    _ears.Add((group, part.EarSide));
                }

                var color = ColorOf(part.Color, theme);
                var sprite = SpriteOf(part.Shape);
                if (part.Outlined)
                {
                    var outlineSprite = part.Shape == MascotShape.Trunk ? ProceduralSprites.TrunkOutline : sprite;
                    var outline = Ui.MakeImage("Outline", group, UiColors.Outline, outlineSprite);
                    Ui.Stretch(outline.rectTransform);
                    _images.Add(outline);
                }

                var fill = Ui.MakeImage("Fill", group, color, sprite);
                Ui.Stretch(fill.rectTransform);
                _images.Add(fill);
                if (part.Outlined && part.Shape != MascotShape.Trunk)
                {
                    _insetFills.Add(fill.rectTransform); // 윤곽 두께만큼 들인다(크기에 따라 — UpdateOutlines)
                }

                if (!part.Inner.IsEmpty)
                {
                    var inner = Ui.MakeImage("Inner", group, theme.DecorInner, ProceduralSprites.Circle);
                    Anchor(inner.rectTransform, part.Inner);
                    _images.Add(inner);
                }
            }

            UpdateOutlines();
        }

        private void OnRectTransformDimensionsChange()
        {
            UpdateOutlines();
        }

        /// <summary>얼굴 칸 크기에 맞춰 윤곽 두께를 다시 잡는다.</summary>
        public void UpdateOutlines()
        {
            var rect = transform as RectTransform;
            if (rect == null)
            {
                return;
            }

            var size = Mathf.Min(rect.rect.width, rect.rect.height);
            if (Mathf.Approximately(size, _lastSize))
            {
                return;
            }

            _lastSize = size;
            var o = OutlineFor(size);
            foreach (var fill in _insetFills)
            {
                if (fill != null)
                {
                    fill.offsetMin = new Vector2(o, o);
                    fill.offsetMax = new Vector2(-o, -o);
                }
            }
        }

        /// <summary>얼굴 칸 크기(dp) → 윤곽 두께(dp).</summary>
        public static float OutlineFor(float size)
        {
            return Mathf.Clamp(size * 0.02f, MinOutline, MaxOutline);
        }

        private static void Anchor(RectTransform rect, LayoutBox box)
        {
            rect.anchorMin = new Vector2(box.X, box.Y);
            rect.anchorMax = new Vector2(box.Right, box.Top);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        private static Color ColorOf(MascotColor color, UiTheme theme)
        {
            switch (color)
            {
                case MascotColor.Fur:
                    return theme.DecorFur;
                case MascotColor.Inner:
                    return theme.DecorInner;
                default:
                    return UiColors.Outline;
            }
        }

        private static Sprite SpriteOf(MascotShape shape)
        {
            switch (shape)
            {
                case MascotShape.Smile:
                    return ProceduralSprites.Smile;
                case MascotShape.Trunk:
                    return ProceduralSprites.Trunk;
                default:
                    return ProceduralSprites.Circle;
            }
        }
    }

    /// <summary>
    /// 마스코트의 귀 까딱임(Title·Result에서만 — ADR-0039 §6). 4초에 한 번, 0.3초 동안 작은 각도로 한 번 기울었다 돌아온다.
    /// 깜박임·번쩍임 없음. 화면 내용(승패·판정)과 무관하게 늘 같다.
    /// </summary>
    public sealed class MascotIdle : MonoBehaviour
    {
        /// <summary>까딱임 사이(초). "4초에 한 번 이하".</summary>
        public const float PeriodSeconds = 4f;

        /// <summary>까딱임 길이(초).</summary>
        public const float DurationSeconds = 0.3f;

        /// <summary>가장 크게 기울 때의 각도(도).</summary>
        public const float AngleDegrees = 8f;

        private MascotView _view;

        public float Period => PeriodSeconds;

        public float Duration => DurationSeconds;

        public float Angle => AngleDegrees;

        internal void Init(MascotView view)
        {
            _view = view;
        }

        /// <summary>시각 <paramref name="seconds"/>의 기울기(도, 0 이상). 주기의 처음 0.3초 동안만 0이 아니다.</summary>
        public static float Sample(float seconds)
        {
            var phase = Mathf.Repeat(seconds, PeriodSeconds);
            return phase < DurationSeconds ? AngleDegrees * Mathf.Sin(Mathf.PI * phase / DurationSeconds) : 0f;
        }

        private void Update()
        {
            if (_view == null)
            {
                return;
            }

            var angle = Sample(Time.unscaledTime);
            foreach (var (ear, side) in _view.Ears)
            {
                if (ear != null)
                {
                    ear.localRotation = Quaternion.Euler(0f, 0f, -angle * side); // 왼쪽 귀는 시계 반대, 오른쪽 귀는 시계 방향(좌우 대칭)
                }
            }
        }
    }
}
