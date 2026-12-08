// 스티커 버튼(작업 단위 2b — ADR-0032 §2): 턱·테두리를 더해도 터치 영역이 버튼 칸 전체이고 64/48dp 이상인가.
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using WordChainBattle.UI.Screens;
using WordChainBattle.Visual;

namespace WordChainBattle.Game.Tests
{
    [TestFixture]
    public sealed class StickerButtonTests
    {
        private GameObject _root;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("StickerTest", typeof(RectTransform));
            var rect = (RectTransform)_root.transform;
            rect.sizeDelta = new Vector2(800, 800);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_root);
        }

        private Button Make(float w, float h)
        {
            var button = Ui.MakeButton("B", _root.transform, "내기", UiColors.Good, null);
            Ui.SetBox((RectTransform)button.transform, new LayoutBox(10, 10, w, h));
            return button;
        }

        /// <summary>부모 기준 사각형(부모 왼쪽 아래 원점).</summary>
        private static Rect InRoot(RectTransform root, RectTransform rt)
        {
            var corners = new Vector3[4];
            rt.GetWorldCorners(corners);
            var a = root.InverseTransformPoint(corners[0]);
            var b = root.InverseTransformPoint(corners[2]);
            return Rect.MinMaxRect(a.x, a.y, b.x, b.y);
        }

        [TestCase(64f, 64f)]
        [TestCase(88f, 88f)]
        [TestCase(200f, 48f)]
        [TestCase(160f, 72f)]
        public void TouchArea_IsWholeButtonBox_AndDrawingStaysInside(float w, float h)
        {
            var button = Make(w, h);
            var box = (RectTransform)button.transform;
            var root = (RectTransform)_root.transform;

            // 누름을 받는 그림은 버튼 칸 전체를 덮는 TouchArea 하나뿐이다.
            var touch = button.GetComponent<TouchArea>();
            Assert.That(touch, Is.Not.Null);
            Assert.That(touch.raycastTarget, Is.True);
            Assert.That(box.rect.width, Is.EqualTo(w).Within(0.01f));
            Assert.That(box.rect.height, Is.EqualTo(h).Within(0.01f));
            foreach (var g in button.GetComponentsInChildren<Graphic>(true))
            {
                if (g != touch)
                {
                    Assert.That(g.raycastTarget, Is.False, g.name + " must not take touches (touch area is the box)");
                }
            }

            // 턱·테두리·글자는 버튼 칸 안쪽에 그린다.
            var outer = InRoot(root, box);
            foreach (var g in button.GetComponentsInChildren<Graphic>(true))
            {
                var r = InRoot(root, g.rectTransform);
                Assert.That(r.xMin, Is.GreaterThanOrEqualTo(outer.xMin - 0.01f), g.name);
                Assert.That(r.yMin, Is.GreaterThanOrEqualTo(outer.yMin - 0.01f), g.name);
                Assert.That(r.xMax, Is.LessThanOrEqualTo(outer.xMax + 0.01f), g.name);
                Assert.That(r.yMax, Is.LessThanOrEqualTo(outer.yMax + 0.01f), g.name);
            }
        }

        [Test]
        public void Shape_HasBorderLipAndLabelInsets()
        {
            var button = Make(200f, 88f);
            var sticker = button.GetComponent<StickerButton>();
            Assert.That(sticker, Is.Not.Null);
            var root = (RectTransform)_root.transform;
            var outer = InRoot(root, (RectTransform)button.transform);
            var face = InRoot(root, sticker.Face);

            Assert.That(face.yMin - outer.yMin, Is.EqualTo(StickerButton.Lip).Within(0.01f), "턱 6dp");
            Assert.That(face.yMax, Is.EqualTo(outer.yMax).Within(0.01f));
            Assert.That(StickerButton.Border, Is.EqualTo(3f));
            Assert.That(StickerButton.Lip, Is.EqualTo(6f));

            var fill = InRoot(root, button.targetGraphic.rectTransform);
            Assert.That(fill.xMin - face.xMin, Is.EqualTo(StickerButton.Border).Within(0.01f), "테두리 3dp");
            Assert.That(face.yMax - fill.yMax, Is.EqualTo(StickerButton.Border).Within(0.01f), "테두리 3dp");

            var label = InRoot(root, Ui.LabelOf(button).rectTransform);
            Assert.That(label.yMin - outer.yMin, Is.EqualTo(Ui.ButtonLabelBottom).Within(0.01f));
            Assert.That(outer.yMax - label.yMax, Is.EqualTo(Ui.ButtonLabelTop).Within(0.01f));
            Assert.That(outer.height - label.height, Is.EqualTo(16f).Within(0.01f), "글 높이 + 16dp = 버튼 높이(설정 화면의 높이 계산과 맞춘다)");
        }

        [Test]
        public void SetButtonColor_ChangesFaceAndDarkerLip()
        {
            var button = Make(120f, 64f);
            Ui.SetButtonColor(button, UiColors.Primary);
            Assert.That(Ui.ButtonColor(button), Is.EqualTo(UiColors.Primary));
            var lip = button.transform.Find("LipOutline/LipFill").GetComponent<Image>();
            Assert.That(lip.color, Is.EqualTo(UiColors.Darken(UiColors.Primary)));
            Assert.That(UiThemeTests.Luminance(lip.color), Is.LessThan(UiThemeTests.Luminance(UiColors.Primary)));
        }

        [Test]
        public void ButtonLabel_IsNotoBold()
        {
            var button = Make(120f, 64f);
            var label = Ui.LabelOf(button);
            Assert.That(Ui.RoleOf(label), Is.EqualTo(FontRole.Body), "버튼은 Noto Bold(kid-safety 2026-12-07)");
            Assert.That(label.fontStyle & FontStyles.Bold, Is.EqualTo(FontStyles.Bold));
            Assert.That(label.font, Is.SameAs(KoreanFont.Get()));
        }

        /// <summary>대결 화면의 실제 버튼: 터치 영역(버튼 칸)이 64dp 이상, 그 밖의 버튼 48dp 이상.</summary>
        [TestCase(475f, 751f, 0f)]
        [TestCase(360f, 640f, 260f)]
        [TestCase(751f, 475f, 0f)]
        public void BattleScreen_ButtonTouchAreas_MeetMinimums(float w, float h, float kb)
        {
            var harness = Harness.Playing(startWord: "기차", nextChars: new[] { "차" });
            var go = new GameObject("BattleScreenTest");
            try
            {
                var screen = go.AddComponent<BattleScreen>();
                screen.BuildForTests();
                screen.AttachForTests(harness.Session);
                screen.ShowForTests(new ScreenMetrics(w, h, keyboard: kb));
                foreach (var button in go.GetComponentsInChildren<Button>(false))
                {
                    var rect = ((RectTransform)button.transform).rect;
                    var touch = button.GetComponent<TouchArea>();
                    Assert.That(touch, Is.Not.Null, button.name);
                    var min = button.name == "Submit" || button.name == "GiveUp" ? UiSizes.MinBattleButton : UiSizes.MinTouch;
                    Assert.That(rect.width, Is.GreaterThanOrEqualTo(min - 0.01f), button.name + " width");
                    Assert.That(rect.height, Is.GreaterThanOrEqualTo(min - 0.01f), button.name + " height");
                }
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
