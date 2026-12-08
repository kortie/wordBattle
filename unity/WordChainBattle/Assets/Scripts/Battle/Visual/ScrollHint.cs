// 스크롤 칸의 "아래에 더 있어요" 단서(기기 점검 C — 설정 1쪽에서 스크롤되는지 알 수 없었다).
// - 오른쪽 가장자리의 막대(누를 수 없는 표시 — 손가락으로 끄는 것은 칸 전체): 칸 높이 대비 내용 높이·위치를 보인다.
// - 아래쪽의 흐려지는 띠: 아래로 더 내려갈 수 있을 때만. 칸 바로 아래의 다음 내용이 반쯤 비쳐 보인다.
// 글자를 더하지 않는다(문구 검토 대상이 아님). 내용이 칸에 다 들어가면 둘 다 숨긴다.
using UnityEngine;
using UnityEngine.UI;

namespace WordChainBattle.Visual
{
    /// <summary>스크롤 칸의 넘침 단서. <see cref="Ui.MakeScroll"/>이 붙인다.</summary>
    public sealed class ScrollHint : MonoBehaviour
    {
        public const float BarWidth = 6f;
        public const float FadeHeight = 40f;
        public const float MinHandle = 32f;

        /// <summary>막대가 차지하는 오른쪽 띠(막대 6 + 바깥 2 + 안쪽 여백 4). 내용은 이만큼 좁게 놓는다(기기 점검 D4).</summary>
        public const float Gutter = BarWidth + 2f + 4f;

        /// <summary>막대 왼쪽 끝(칸 오른쪽에서 잰 거리).</summary>
        public const float TrackInset = BarWidth + 2f;

        /// <summary>칸 폭 → 내용을 놓을 폭(막대와 겹치지 않게).</summary>
        public static float ContentWidth(float viewportWidth)
        {
            return Mathf.Max(0f, viewportWidth - Gutter);
        }

        private ScrollRect _scroll;
        private RectTransform _viewport;
        private RectTransform _content;
        private Image _track;
        private RectTransform _handle;
        private Image _fade;

        /// <summary>흐려지는 띠가 화면 바탕(테마 색)을 따르는가 — 테마를 바꾸면 <see cref="SetFadeColor"/>로 맞춘다.</summary>
        public bool FollowsTheme { get; internal set; }

        /// <summary>흐려지는 띠 색(칸 뒤의 바탕색).</summary>
        public Color FadeColor => _fade != null ? _fade.color : Color.clear;

        public void SetFadeColor(Color color)
        {
            if (_fade != null)
            {
                _fade.color = color;
            }
        }

        /// <summary>단서를 만든다(칸의 자식, 내용보다 위 층).</summary>
        public static ScrollHint Attach(ScrollRect scroll, Color fadeColor)
        {
            var hint = scroll.gameObject.AddComponent<ScrollHint>();
            hint._scroll = scroll;
            hint._viewport = scroll.viewport;
            hint._content = scroll.content;

            hint._fade = Ui.MakeImage("MoreBelow", scroll.viewport, fadeColor, ProceduralSprites.FadeUp);
            hint._fade.raycastTarget = false;
            Ui.BottomBand(hint._fade.rectTransform, 0f, FadeHeight);

            hint._track = Ui.MakeImage("ScrollTrack", scroll.viewport, new Color(0f, 0f, 0f, 0.08f), ProceduralSprites.Rounded);
            hint._track.type = Image.Type.Sliced;
            hint._track.raycastTarget = false;
            var track = hint._track.rectTransform;
            track.anchorMin = new Vector2(1f, 0f);
            track.anchorMax = new Vector2(1f, 1f);
            track.pivot = new Vector2(1f, 0.5f);
            track.offsetMin = new Vector2(-TrackInset, 4f);
            track.offsetMax = new Vector2(-2f, -4f);

            var handle = Ui.MakeImage("Handle", track, UiColors.Secondary, ProceduralSprites.Rounded);
            handle.type = Image.Type.Sliced;
            handle.raycastTarget = false;
            hint._handle = handle.rectTransform;
            hint._handle.anchorMin = new Vector2(0f, 1f);
            hint._handle.anchorMax = new Vector2(1f, 1f);
            hint._handle.pivot = new Vector2(0.5f, 1f);
            hint.Refresh();
            return hint;
        }

        private void LateUpdate()
        {
            Refresh();
        }

        private void Refresh()
        {
            if (_viewport == null || _content == null)
            {
                return;
            }

            var viewH = _viewport.rect.height;
            var contentH = _content.rect.height;
            var state = ScrollHintState.Compute(viewH, contentH, _content.anchoredPosition.y);
            SetActive(_fade.gameObject, state.MoreBelow);
            SetActive(_track.gameObject, state.Overflows);
            if (!state.Overflows)
            {
                return;
            }

            var trackH = Mathf.Max(0f, viewH - 8f);
            var handleH = Mathf.Max(MinHandle, trackH * state.VisibleRatio);
            var travel = Mathf.Max(0f, trackH - handleH);
            _handle.sizeDelta = new Vector2(0f, handleH);
            _handle.anchoredPosition = new Vector2(0f, -travel * state.ScrolledRatio);
        }

        private static void SetActive(GameObject go, bool active)
        {
            if (go.activeSelf != active)
            {
                go.SetActive(active);
            }
        }
    }

    /// <summary>스크롤 단서의 상태(순수 — 시험용).</summary>
    public readonly struct ScrollHintState
    {
        private ScrollHintState(bool overflows, bool moreBelow, float visibleRatio, float scrolledRatio)
        {
            Overflows = overflows;
            MoreBelow = moreBelow;
            VisibleRatio = visibleRatio;
            ScrolledRatio = scrolledRatio;
        }

        /// <summary>내용이 칸보다 길다(막대를 보인다).</summary>
        public bool Overflows { get; }

        /// <summary>아래로 더 내려갈 수 있다(흐려지는 띠를 보인다).</summary>
        public bool MoreBelow { get; }

        /// <summary>칸 높이 / 내용 높이(0~1).</summary>
        public float VisibleRatio { get; }

        /// <summary>내려간 정도(0 = 맨 위, 1 = 맨 아래).</summary>
        public float ScrolledRatio { get; }

        /// <param name="viewportHeight">칸 높이(dp).</param>
        /// <param name="contentHeight">내용 높이(dp).</param>
        /// <param name="scrolled">내용이 위로 올라간 거리(dp, content.anchoredPosition.y).</param>
        public static ScrollHintState Compute(float viewportHeight, float contentHeight, float scrolled)
        {
            var extra = contentHeight - viewportHeight;
            if (viewportHeight <= 0f || extra <= 1f)
            {
                return new ScrollHintState(false, false, 1f, 0f);
            }

            var ratio = Mathf.Clamp01(scrolled / extra);
            return new ScrollHintState(true, scrolled < extra - 2f, Mathf.Clamp01(viewportHeight / contentHeight), ratio);
        }
    }
}
