// 화면 배치 계산의 기본 값(순수 — UnityEngine을 쓰지 않는다, EditMode 테스트에서 그대로 계산한다).
//
// 좌표는 캔버스 dp(DpCanvasScaler: UI 1단위 = 1dp), 원점은 화면 왼쪽 아래(uGUI와 같은 방향)다.
// 방향은 "폭 ≥ 높이면 가로"로 판단한다(ADR-0028 §1 — 창 크기 변경, 폴드 접기·펴기도 같은 길).
using System;
using System.Globalization;

namespace WordChainBattle.Visual
{
    /// <summary>화면 방향(ADR-0028).</summary>
    public enum ScreenShape
    {
        Portrait,
        Landscape,
    }

    /// <summary>사각형 하나(dp, 원점 왼쪽 아래).</summary>
    public readonly struct LayoutBox : IEquatable<LayoutBox>
    {
        private const float Epsilon = 0.01f;

        public LayoutBox(float x, float y, float width, float height)
        {
            X = x;
            Y = y;
            Width = Math.Max(0f, width);
            Height = Math.Max(0f, height);
        }

        public static LayoutBox Empty => default;

        public float X { get; }

        public float Y { get; }

        public float Width { get; }

        public float Height { get; }

        public float Right => X + Width;

        public float Top => Y + Height;

        public bool IsEmpty => Width <= Epsilon || Height <= Epsilon;

        /// <summary>두 사각형이 겹치는가(변이 닿는 것은 겹침이 아니다).</summary>
        public bool Overlaps(LayoutBox other)
        {
            return !IsEmpty && !other.IsEmpty
                && X < other.Right - Epsilon && other.X < Right - Epsilon
                && Y < other.Top - Epsilon && other.Y < Top - Epsilon;
        }

        /// <summary><paramref name="other"/>가 이 사각형 안에 다 들어오는가.</summary>
        public bool Contains(LayoutBox other)
        {
            return other.X >= X - Epsilon && other.Right <= Right + Epsilon
                && other.Y >= Y - Epsilon && other.Top <= Top + Epsilon;
        }

        public LayoutBox Inset(float left, float bottom, float right, float top)
        {
            return new LayoutBox(X + left, Y + bottom, Width - left - right, Height - bottom - top);
        }

        /// <summary>이 사각형의 가운데에 놓은 크기 (<paramref name="width"/>, <paramref name="height"/>).</summary>
        public LayoutBox Centered(float width, float height)
        {
            return new LayoutBox(X + (Width - width) / 2f, Y + (Height - height) / 2f, width, height);
        }

        /// <summary>다른 사각형 안의 상대 좌표로(자식 RectTransform에 놓을 때).</summary>
        public LayoutBox RelativeTo(LayoutBox parent)
        {
            return new LayoutBox(X - parent.X, Y - parent.Y, Width, Height);
        }

        public bool Equals(LayoutBox other)
        {
            return Math.Abs(X - other.X) < Epsilon && Math.Abs(Y - other.Y) < Epsilon
                && Math.Abs(Width - other.Width) < Epsilon && Math.Abs(Height - other.Height) < Epsilon;
        }

        public override bool Equals(object obj)
        {
            return obj is LayoutBox other && Equals(other);
        }

        public override int GetHashCode()
        {
            return ((int)Math.Round(X) * 397) ^ ((int)Math.Round(Y) * 31) ^ ((int)Math.Round(Width) * 7) ^ (int)Math.Round(Height);
        }

        public override string ToString()
        {
            return string.Format(CultureInfo.InvariantCulture, "(x {0:0.#}, y {1:0.#}, w {2:0.#}, h {3:0.#})", X, Y, Width, Height);
        }
    }

    /// <summary>
    /// 배치 계산의 입력: 화면 크기, 안전 영역(펀치홀·둥근 모서리·시스템 동작 영역), 화면 키보드 높이. 모두 dp.
    /// </summary>
    public readonly struct ScreenMetrics : IEquatable<ScreenMetrics>
    {
        private const float Tolerance = 0.5f;

        public ScreenMetrics(float width, float height, float safeLeft = 0f, float safeBottom = 0f, float safeRight = 0f, float safeTop = 0f,
            float keyboard = 0f)
        {
            Width = Math.Max(1f, width);
            Height = Math.Max(1f, height);
            SafeLeft = Math.Max(0f, safeLeft);
            SafeBottom = Math.Max(0f, safeBottom);
            SafeRight = Math.Max(0f, safeRight);
            SafeTop = Math.Max(0f, safeTop);
            Keyboard = Math.Max(0f, keyboard);
        }

        public float Width { get; }

        public float Height { get; }

        public float SafeLeft { get; }

        public float SafeBottom { get; }

        public float SafeRight { get; }

        public float SafeTop { get; }

        /// <summary>화면 아래에서부터 키보드가 가리는 높이(dp). 키보드가 없으면 0.</summary>
        public float Keyboard { get; }

        public ScreenShape Shape => Width >= Height ? ScreenShape.Landscape : ScreenShape.Portrait;

        /// <summary>누를 것과 글자를 둘 수 있는 곳(ADR-0028 §2).</summary>
        public LayoutBox Safe => new LayoutBox(SafeLeft, SafeBottom, Width - SafeLeft - SafeRight, Height - SafeBottom - SafeTop);

        public bool KeyboardOpen => Keyboard > 1f;

        /// <summary>누를 것을 놓을 수 있는 아래 끝: 키보드 위 또는 안전 영역 아래.</summary>
        public float UsableBottom => KeyboardOpen ? Math.Max(Keyboard, SafeBottom) : SafeBottom;

        public ScreenMetrics WithKeyboard(float keyboard)
        {
            return new ScreenMetrics(Width, Height, SafeLeft, SafeBottom, SafeRight, SafeTop, keyboard);
        }

        /// <summary>
        /// 픽셀 값(Screen.width·height, Screen.safeArea, TouchScreenKeyboard.area 높이)을 dp로 바꾼다.
        /// <paramref name="scale"/>은 캔버스 배율(DpCanvasScaler — 1dp가 몇 픽셀인가).
        /// </summary>
        public static ScreenMetrics FromPixels(float screenWidth, float screenHeight, float safeX, float safeY, float safeWidth, float safeHeight,
            float keyboardPixels, float scale)
        {
            var s = Math.Max(0.01f, scale);
            var w = Math.Max(1f, screenWidth);
            var h = Math.Max(1f, screenHeight);
            if (safeWidth <= 0f || safeHeight <= 0f)
            {
                safeX = 0f;
                safeY = 0f;
                safeWidth = w;
                safeHeight = h;
            }

            var left = Clamp(safeX, 0f, w);
            var bottom = Clamp(safeY, 0f, h);
            var right = Clamp(w - (safeX + safeWidth), 0f, w);
            var top = Clamp(h - (safeY + safeHeight), 0f, h);
            var keyboard = Clamp(keyboardPixels, 0f, h * 0.7f);
            return new ScreenMetrics(w / s, h / s, left / s, bottom / s, right / s, top / s, keyboard / s);
        }

        public bool Equals(ScreenMetrics other)
        {
            return Math.Abs(Width - other.Width) < Tolerance && Math.Abs(Height - other.Height) < Tolerance
                && Math.Abs(SafeLeft - other.SafeLeft) < Tolerance && Math.Abs(SafeBottom - other.SafeBottom) < Tolerance
                && Math.Abs(SafeRight - other.SafeRight) < Tolerance && Math.Abs(SafeTop - other.SafeTop) < Tolerance
                && Math.Abs(Keyboard - other.Keyboard) < 1f;
        }

        public override bool Equals(object obj)
        {
            return obj is ScreenMetrics other && Equals(other);
        }

        public override int GetHashCode()
        {
            return ((int)Width * 397) ^ (int)Height;
        }

        public override string ToString()
        {
            return string.Format(CultureInfo.InvariantCulture, "{0:0}x{1:0}dp (kbd {2:0})", Width, Height, Keyboard);
        }

        private static float Clamp(float value, float min, float max)
        {
            return value < min ? min : value > max ? max : value;
        }
    }
}
