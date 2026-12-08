// "말랑한 스티커" 버튼의 모양과 누름 움직임(ADR-0032 §2).
//   테두리 3dp(UiColors.Outline), 턱 6dp(버튼 색을 어둡게), 모서리는 몸통 높이의 절반(알약)이되 최대 32dp(여러 줄 버튼의 글자가 모서리에 걸리지 않게).
//   누름: 몸통이 4dp 내려가 턱이 6 → 2dp로 보이고 0.97배. 누르는 동안 0.08초, 떼면 0.12초에 살짝 튕기며 돌아온다.
// 모든 그림은 버튼 칸(터치 영역) 안쪽이다. 움직여도 터치 영역(버튼 칸)은 그대로다. 트윈 라이브러리 없이 코드로.
// 동물 귀(제안 ADR-0039 §4): 주 버튼에만. 귀 자리만큼 몸통을 버튼 칸 안쪽으로 들이고(ButtonEarLayout) 귀는 그 빈 곳에 그린다.
//   터치 영역은 버튼 칸 그대로다. 귀 때문에 글이 한 줄에 안 들어가거나 칸이 72dp보다 낮으면 귀를 뺀다(장식이 먼저 사라진다).
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace WordChainBattle.Visual
{
    /// <summary>스티커 버튼의 몸통 움직임과 색.</summary>
    public sealed class StickerButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler, IPointerEnterHandler
    {
        /// <summary>턱 높이(dp).</summary>
        public const float Lip = 6f;

        /// <summary>테두리 두께(dp).</summary>
        public const float Border = 3f;

        /// <summary>누르면 몸통이 내려가는 거리(dp). 턱이 6 → 2dp로 보인다.</summary>
        public const float PressDepth = 4f;

        /// <summary>누르면 몸통 크기.</summary>
        public const float PressScale = 0.97f;

        public const float PressSeconds = 0.08f;
        public const float ReleaseSeconds = 0.12f;

        /// <summary>모서리 반지름 상한(dp).</summary>
        public const float MaxCornerRadius = 32f;

        /// <summary>도형 스프라이트(<see cref="ProceduralSprites.Rounded"/>)의 모서리 반지름(px = dp, 배율 1일 때).</summary>
        private const float SpriteRadius = 20f;

        private Button _button;
        private RectTransform _face;
        private Image _lipFill;
        private RectTransform _lipOutline;
        private TextMeshProUGUI _label;
        private Image _fill;
        private Image[] _shapes;
        private bool _pressed;
        private bool _pointerDown;
        private float _t;       // 0 = 떠 있음, 1 = 눌림
        private float _releaseT = ReleaseSeconds; // 떼고 지난 시간(튕김 곡선)
        private float _releaseFrom;
        private float _lastHeight = -1f;
        private float _lastWidth = -1f;
        private string _lastText;
        private UiTheme _earTheme;
        private ButtonEarLayout _layout;
        private readonly List<RectTransform> _earViews = new List<RectTransform>();

        /// <summary>몸통(시험·배치 확인용).</summary>
        public RectTransform Face => _face;

        /// <summary>지금 배치(귀가 없으면 몸통 = 버튼 칸).</summary>
        public ButtonEarLayout EarLayout => _layout;

        /// <summary>그려 둔 귀(시험용 — 귀가 빠지면 비어 있다).</summary>
        public IReadOnlyList<RectTransform> EarViews => _earViews;

        /// <summary>귀를 고른 테마(없으면 null).</summary>
        public UiTheme EarTheme => _earTheme;

        internal void Init(Button button, RectTransform face, RectTransform lipOutline, Image lipFill, Image fill, Image[] shapes, TextMeshProUGUI label)
        {
            _button = button;
            _face = face;
            _lipOutline = lipOutline;
            _lipFill = lipFill;
            _fill = fill;
            _shapes = shapes;
            _label = label;
            RefreshEars();
        }

        /// <summary>귀를 단다(<paramref name="theme"/>가 null이면 뗀다). 버튼 크기·글이 바뀌면 다시 잰다.</summary>
        public void SetEars(UiTheme theme)
        {
            _earTheme = theme;
            _lastWidth = -1f;
            RefreshEars();
        }

        /// <summary>지금 버튼 크기와 글로 귀 배치를 다시 정하고 그린다.</summary>
        public void RefreshEars()
        {
            var rect = (RectTransform)transform;
            var w = rect.rect.width;
            var h = rect.rect.height;
            var text = _label != null ? _label.text : null;
            var labelWidth = _label != null ? Ui.PreferredWidth(_label, text) : 0f;
            _layout = ButtonEarLayout.Compute(_earTheme?.Ears, w, h, labelWidth, _label != null ? _label.fontSize : 0f);
            _lastWidth = w;
            _lastHeight = h;
            _lastText = text;
            RebuildEarViews();
            UpdateCorners();
            Apply(_t);
        }

        private void RebuildEarViews()
        {
            foreach (var ear in _earViews)
            {
                if (ear != null)
                {
                    ear.SetParent(null, false);
                    if (Application.isPlaying)
                    {
                        Destroy(ear.gameObject);
                    }
                    else
                    {
                        DestroyImmediate(ear.gameObject);
                    }
                }
            }

            _earViews.Clear();
            if (!_layout.HasEars || _earTheme == null || _face == null)
            {
                return;
            }

            var theme = _earTheme;
            _earViews.Add(MakeEar("EarLeft", _layout.LeftEar, theme, theme.DecorFur, -1));
            _earViews.Add(MakeEar("EarRight", _layout.RightEar, theme,
                theme.Ears == UiEarKind.Floppy ? theme.DecorInner : theme.DecorFur, 1));
        }

        /// <summary>
        /// 귀 하나: 윤곽(3dp) + 털색 + (토끼·코끼리는) 안쪽 색. 몸통의 자식이라 누르면 함께 내려간다.
        /// 긴 귀·큰 귀는 몸통 뒤(맨 앞 자식), 처진 귀는 몸통 바탕 위·글 칸 아래.
        /// </summary>
        private RectTransform MakeEar(string name, LayoutBox box, UiTheme theme, Color fur, int side)
        {
            var ear = Ui.Rect(name, _face);
            ear.anchorMin = Vector2.zero;
            ear.anchorMax = Vector2.zero;
            ear.pivot = Vector2.zero;
            ear.anchoredPosition = new Vector2(box.X - _layout.Body.X, box.Y - (_layout.Body.Y + Lip));
            ear.sizeDelta = new Vector2(box.Width, box.Height);
            var outline = Ui.MakeImage("Outline", ear, UiColors.Outline, ProceduralSprites.Circle);
            Ui.Stretch(outline.rectTransform);
            var fill = Ui.MakeImage("Fur", ear, fur, ProceduralSprites.Circle);
            Ui.Stretch(fill.rectTransform, Border, Border, Border, Border);
            switch (theme.Ears)
            {
                case UiEarKind.Long:
                {
                    // 긴 귀 안쪽: 가운데 좁은 분홍 줄.
                    var inner = Ui.MakeImage("Inner", ear, theme.DecorInner, ProceduralSprites.Circle);
                    var ix = Mathf.Max(Border + 1f, box.Width * 0.32f);
                    Ui.Stretch(inner.rectTransform, ix, Border + 1f, ix, Border + 1f);
                    break;
                }

                case UiEarKind.Big:
                {
                    var inner = Ui.MakeImage("Inner", ear, theme.DecorInner, ProceduralSprites.Circle);
                    var inset = box.Width * 0.26f;
                    Ui.Stretch(inner.rectTransform, inset, inset, inset, inset);
                    break;
                }
            }

            if (theme.Ears == UiEarKind.Floppy)
            {
                // 글 칸(마지막 자식) 바로 앞.
                ear.SetSiblingIndex(_label != null && _label.transform.parent == _face ? _label.transform.GetSiblingIndex() : _face.childCount - 1);
            }
            else
            {
                ear.SetSiblingIndex(0);
            }

            DecorTag.Mark(ear.gameObject);
            return ear;
        }

        /// <summary>바탕색과 턱 색을 함께 바꾼다.</summary>
        public void SetColor(Color background)
        {
            _fill.color = background;
            _lipFill.color = UiColors.Darken(background);
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            _pointerDown = true;
            SetPressed(IsInteractable());
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            _pointerDown = false;
            SetPressed(false);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            SetPressed(false);
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (_pointerDown)
            {
                SetPressed(IsInteractable());
            }
        }

        private bool IsInteractable()
        {
            return _button != null && _button.IsInteractable();
        }

        private void SetPressed(bool pressed)
        {
            if (_pressed == pressed)
            {
                return;
            }

            _pressed = pressed;
            _releaseT = 0f;
            _releaseFrom = _t;
        }

        private void OnDisable()
        {
            _pressed = false;
            _pointerDown = false;
            _t = 0f;
            _releaseT = ReleaseSeconds;
            Apply(0f);
        }

        private void Update()
        {
            if (_face == null)
            {
                return;
            }

            var dt = Time.unscaledDeltaTime;
            if (_pressed)
            {
                _t = Mathf.MoveTowards(_t, 1f, dt / PressSeconds);
                Apply(_t);
            }
            else if (_releaseT < ReleaseSeconds)
            {
                // 떼면 0.12초 동안 돌아오며 살짝(약 0.8dp) 위로 넘었다가 자리를 잡는다.
                _releaseT += dt;
                var k = Mathf.Clamp01(_releaseT / ReleaseSeconds);
                _t = _releaseFrom * (1f - k);
                Apply(_t - 0.2f * Mathf.Sin(k * Mathf.PI) * _releaseFrom);
            }

            var rect = ((RectTransform)transform).rect;
            if (!Mathf.Approximately(_lastHeight, rect.height) || !Mathf.Approximately(_lastWidth, rect.width)
                || (_label != null && _label.text != _lastText))
            {
                RefreshEars();
            }
        }

        private void OnRectTransformDimensionsChange()
        {
            if (_face == null)
            {
                return;
            }

            var rect = ((RectTransform)transform).rect;
            if (!Mathf.Approximately(_lastHeight, rect.height) || !Mathf.Approximately(_lastWidth, rect.width))
            {
                RefreshEars();
            }
        }

        /// <summary>눌림 정도(0~1, 음수는 튕김)를 몸통 자리·크기에 건다. 턱은 칸 아래에 붙어 있으므로 몸통이 내려가면 덜 보인다.</summary>
        private void Apply(float amount)
        {
            if (_face == null)
            {
                return;
            }

            var down = PressDepth * amount;
            var w = ((RectTransform)transform).rect.width;
            var h = ((RectTransform)transform).rect.height;
            var body = _layout.HasEars ? _layout.Body : new LayoutBox(0f, 0f, w, h);
            var left = body.X;
            var right = w - body.Right;
            var top = h - body.Top;
            _face.offsetMin = new Vector2(left, body.Y + Lip - down);
            _face.offsetMax = new Vector2(-right, -top - down);
            if (_lipOutline != null)
            {
                _lipOutline.offsetMin = new Vector2(left, body.Y);
                _lipOutline.offsetMax = new Vector2(-right, -top - Lip);
            }

            if (_label != null && _label.transform.parent == _face)
            {
                // 글 칸(버튼 칸 기준 LayoutBox)을 몸통 기준 여백으로.
                var label = _layout.HasEars ? _layout.Label : ButtonEarLayout.Compute(null, w, h).Label;
                var lr = _label.rectTransform;
                lr.anchorMin = Vector2.zero;
                lr.anchorMax = Vector2.one;
                lr.offsetMin = new Vector2(label.X - body.X, label.Y - (body.Y + Lip));
                lr.offsetMax = new Vector2(-(body.Right - label.Right), -(body.Top - label.Top));
            }
            var scale = Mathf.Lerp(1f, PressScale, Mathf.Clamp01(amount));
            _face.localScale = new Vector3(scale, scale, 1f);
        }

        /// <summary>모서리: 몸통 높이의 절반(알약), 최대 <see cref="MaxCornerRadius"/>. 안쪽 바탕은 테두리만큼 작은 반지름.</summary>
        private void UpdateCorners()
        {
            if (_shapes == null)
            {
                return;
            }

            var height = _layout.HasEars ? _layout.Body.Height : ((RectTransform)transform).rect.height;
            var outer = Mathf.Clamp((height - Lip) / 2f, 4f, MaxCornerRadius);
            var inner = Mathf.Max(1f, outer - Border);
            foreach (var shape in _shapes)
            {
                var isInner = shape == _fill || shape == _lipFill;
                shape.pixelsPerUnitMultiplier = SpriteRadius / (isInner ? inner : outer);
            }
        }
    }
}
