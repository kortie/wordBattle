// 결과 화면: 제목, 끝난 까닭, 공격 성공 수, 다음 행동 버튼 3개.
// - 제목: 공격 성공으로 끝났을 때만 "{이름} 승리!"(엔진 winner 그대로). 그만하기(forfeit)·시작 단어 없음은 승자 없이 "대결 끝!"
//   (ADR-0027, kid-safety #8). 판단은 엔진의 reason 값으로만 한다(MatchOutcome.ShownWinner).
// - 양쪽 점수는 같은 크기·같은 강조로 보인다. "이김·짐" 표시는 없다.
// 진 쪽을 탓하는 말은 쓰지 않고 "둘 다 멋졌어요!"로 마무리한다.
// 배치는 ResultLayout(세로: 내용 위·버튼 3개 아래로 쌓음 / 가로: 왼쪽 내용·오른쪽 버튼 — ADR-0028 §3).
// 내용은 스크롤 칸 안에 위에서부터 쌓는다(좁은 화면에서도 글자를 줄여 없애지 않는다) — ResultInfoLayout.
// 동물 테마 장식(제안 ADR-0039 §4·§5의 7): 바탕 무늬, "한 번 더!"의 귀, 내용 칸 아래쪽 남는 자리의 마스코트.
//   마스코트는 누가 이겼는지에 반응하지 않는다 — 자리·크기·움직임(4초에 한 번 귀 까딱)이 승리·그만하기·시작 단어 없음 어느 종료에서도 같다(시험 T7).
//   승자 이름(제목)·점수 카드와 닿지 않고, 선수 색 테두리 안에 들어가지 않는다. 자리가 없으면 그리지 않는다.
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using WordChainBattle.Game;
using WordChainBattle.Visual;

namespace WordChainBattle.UI.Screens
{
    public sealed class ResultScreen : ScreenBase
    {
        private Button _homeOnly;
        private RectTransform _info;
        private RectTransform _infoContent;
        private TextMeshProUGUI _headline;
        private TextMeshProUGUI _reason;
        private readonly Image[] _scoreCards = new Image[2];
        private TextMeshProUGUI _encourage;
        private RectTransform _buttons;
        private MatchOutcome _outcomeForTests;
        private MascotView _mascot;
        private Button _again;
        private Button _settings;
        private Button _home;
        private ResultInfoLayout _infoLayout;

        internal MascotView Mascot => _mascot;

        internal Button AgainButton => _again;

        internal ResultInfoLayout InfoLayout => _infoLayout;

        internal TextMeshProUGUI Headline => _headline;

        internal Image ScoreCard(int i) => _scoreCards[i];

        internal TextMeshProUGUI Encourage => _encourage;

        /// <summary>시험용: 화면 값으로 배치한다.</summary>
        internal void ShowForTests(ScreenMetrics metrics)
        {
            Relayout(metrics);
        }

        /// <summary>EditMode 시험용: 앱 뿌리 없이 주어진 결과로 화면 요소를 만든다(시험 F4).</summary>
        internal void BuildForTests(MatchOutcome outcome)
        {
            _outcomeForTests = outcome;
            BuildForTests();
        }

        protected override void Build()
        {
            var outcome = _outcomeForTests ?? App?.State.LastOutcome;
            if (outcome == null)
            {
                // 결과 없이 들어오면(에디터에서 이 장면을 바로 Play) 처음으로.
                _homeOnly = Ui.MakeButton("Home", Root, GameText.GoHome, UiColors.Primary, () => SceneNames.Go(SceneNames.Title), 32f);
                return;
            }

            var shown = outcome.ShownWinner;
            var headlineColor = shown.HasValue ? UiColors.Player[shown.Value] : UiColors.Primary;

            var scroll = Ui.MakeScroll("Info", Root, out _infoContent);
            _info = (RectTransform)scroll.transform;

            _headline = Ui.MakeText("Headline", _infoContent, GameText.ResultTitle(outcome), UiSizes.Title, headlineColor, bold: true);
            Ui.AutoSize(_headline, UiSizes.MinCoreWord, UiSizes.Title);
            _headline.textWrappingMode = TextWrappingModes.NoWrap;

            _reason = Ui.MakeText("Reason", _infoContent, GameText.ResultReason(outcome), UiSizes.Notice, UiColors.Text);
            _reason.overflowMode = TextOverflowModes.Overflow;

            // 공격 성공 수(엔진 hits 그대로).
            for (var i = 0; i < 2; i++)
            {
                var card = Ui.MakePanel("Score" + i, _infoContent, UiColors.Panel);
                card.raycastTarget = false;
                var name = Ui.MakeText("Name", card.transform, outcome.PlayerNames[i], UiSizes.Notice, UiColors.Player[i], bold: true);
                Ui.TopBand(name.rectTransform, 10, 40, 12, 12);
                var hits = i < outcome.Hits.Count ? outcome.Hits[i] : 0;
                var value = Ui.MakeText("Hits", card.transform, GameText.HitsLabel + "  " + GameText.HitCount(hits, outcome.HitsToWin), UiSizes.Button, UiColors.Text);
                Ui.BottomBand(value.rectTransform, 14, 48, 12, 12);
                _scoreCards[i] = card;
            }

            _encourage = Ui.MakeText("Encourage", _infoContent, GameText.ResultEncourage, UiSizes.Button, UiColors.Good, bold: true);
            _encourage.overflowMode = TextOverflowModes.Overflow;

            // 마스코트: 결과와 무관하게 같은 얼굴·같은 움직임(outcome을 넘기지 않는다).
            _mascot = MascotView.Create("Mascot", _infoContent, UiThemes.Current, animate: true);

            _buttons = Ui.Rect("Buttons", Root);
            Ui.Column(_buttons, UiSizes.Gap, expandHeight: true);
            _again = Ui.MakeButton("Again", _buttons, GameText.PlayAgain, UiColors.Good, () => SceneNames.Go(SceneNames.Battle), 32f);
            _settings = Ui.MakeButton("Settings", _buttons, GameText.ChangeSettings, UiColors.Primary, () => SceneNames.Go(SceneNames.Setup));
            _home = Ui.MakeButton("Home", _buttons, GameText.GoHome, UiColors.Secondary, () => SceneNames.Go(SceneNames.Title));
            Ui.SetEars(_again, UiThemes.Current);
        }

        /// <summary>까닭 줄 후보(모든 종료) 가운데 가장 높은 것 — 마스코트 자리를 종료와 무관하게 정한다.</summary>
        private float LongestReasonHeight(float width)
        {
            var max = Ui.LineHeight(_reason.fontSize);
            foreach (var text in new[] { GameText.ResultByForfeit, GameText.ResultNoStartWord })
            {
                var size = _reason.GetPreferredValues(text, width, 0f);
                max = Mathf.Max(max, Mathf.Ceil(size.y) + 2f);
            }

            return max;
        }

        protected override void Relayout(ScreenMetrics metrics)
        {
            if (_homeOnly != null)
            {
                var safe = metrics.Safe;
                var w = Mathf.Min(320f, safe.Width - 32f);
                Ui.SetBox((RectTransform)_homeOnly.transform, safe.Centered(w, UiSizes.BattleButton));
                return;
            }

            var layout = ResultLayout.Compute(metrics);
            Ui.SetBox(_info, layout.Info);
            Ui.SetBox(_buttons, layout.Buttons);
            PlaceButtons(layout.Buttons);

            // 위에서부터: 제목 → 까닭 → 점수 카드 2장(넓으면 나란히, 좁으면 위아래) → 격려 → (마스코트).
            var width = layout.Info.Width;
            var l = ResultInfoLayout.Compute(width, layout.Info.Height, Ui.LineHeight(UiSizes.Title), Ui.PreferredHeight(_reason, width),
                LongestReasonHeight(width), Ui.PreferredHeight(_encourage, width), decor: true);
            _infoLayout = l;
            SetTop(_headline.rectTransform, l.Headline);
            SetTop(_reason.rectTransform, l.Reason);
            for (var i = 0; i < 2; i++)
            {
                SetTop(_scoreCards[i].rectTransform, l.Cards[i]);
            }

            SetTop(_encourage.rectTransform, l.Encourage);
            _mascot.gameObject.SetActive(!l.Mascot.IsEmpty);
            if (!l.Mascot.IsEmpty)
            {
                SetTop((RectTransform)_mascot.transform, l.Mascot);
                _mascot.UpdateOutlines();
            }

            Ui.SetContentHeight(_infoContent, l.TotalHeight);
        }

        private static void SetTop(RectTransform rect, LayoutBox box)
        {
            Ui.SetTopLeft(rect, box.X, box.Y, box.Width, box.Height);
        }

        /// <summary>버튼 셋을 같은 높이로 바로 놓는다(줄 배치 그룹과 같은 결과 — 귀 배치가 이번 크기를 보게).</summary>
        private void PlaceButtons(LayoutBox buttons)
        {
            var h = (buttons.Height - 2 * UiSizes.Gap) / 3f;
            var all = new[] { _again, _settings, _home };
            for (var i = 0; i < all.Length; i++)
            {
                Ui.SetTopLeft((RectTransform)all[i].transform, 0f, i * (h + UiSizes.Gap), buttons.Width, h);
            }

            Ui.RefreshEars(_again);
        }
    }
}
