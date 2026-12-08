// 아트 에셋 없이 쓰는 기본 도형 스프라이트(원, 둥근 사각형). 실행 중에 한 번 만들어 재사용한다.
using UnityEngine;

namespace WordChainBattle.Visual
{
    /// <summary>코드로 만든 도형 스프라이트.</summary>
    public static partial class ProceduralSprites
    {
        private const int CircleSize = 128;
        private const int RoundedSize = 64;
        private const int RoundedRadius = 20;

        private static Sprite _circle;
        private static Sprite _ring;
        private static Sprite _fadeUp;
        private static Sprite _rounded;

        /// <summary>
        /// 흰 고리(속이 빈 원, 두께는 지름의 약 1/5). 빈 점수 칸 표시 — 채운 원(<see cref="Circle"/>)과 색이 아니라 모양으로도 다르다
        /// (kid-safety 2026-12-04 #7).
        /// </summary>
        public static Sprite Ring
        {
            get
            {
                if (_ring == null)
                {
                    _ring = MakeRing(CircleSize, CircleSize / 2f, CircleSize * 0.2f);
                    _ring.name = "WordChain.Ring";
                }

                return _ring;
            }
        }

        /// <summary>아래가 불투명하고 위로 갈수록 투명해지는 띠(스크롤 칸 아래쪽 "더 있어요" 단서). Image.color로 바탕색을 입힌다.</summary>
        public static Sprite FadeUp
        {
            get
            {
                if (_fadeUp == null)
                {
                    const int h = 32;
                    var texture = new Texture2D(4, h, TextureFormat.RGBA32, false)
                    {
                        wrapMode = TextureWrapMode.Clamp,
                        filterMode = FilterMode.Bilinear,
                        hideFlags = HideFlags.DontSave,
                    };

                    var pixels = new Color32[4 * h];
                    for (var y = 0; y < h; y++)
                    {
                        var alpha = (byte)Mathf.RoundToInt(255f * (1f - y / (h - 1f)));
                        for (var x = 0; x < 4; x++)
                        {
                            pixels[y * 4 + x] = new Color32(255, 255, 255, alpha);
                        }
                    }

                    texture.SetPixels32(pixels);
                    texture.Apply(false, true);
                    _fadeUp = Sprite.Create(texture, new Rect(0, 0, 4, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
                    _fadeUp.name = "WordChain.FadeUp";
                }

                return _fadeUp;
            }
        }

        /// <summary>흰 원(가장자리 부드럽게). Image.color로 색을 입힌다.</summary>
        public static Sprite Circle
        {
            get
            {
                if (_circle == null)
                {
                    _circle = MakeRounded(CircleSize, CircleSize / 2f, 0);
                    _circle.name = "WordChain.Circle";
                }

                return _circle;
            }
        }

        /// <summary>흰 둥근 사각형(9-slice). Image.type = Sliced로 쓴다.</summary>
        public static Sprite Rounded
        {
            get
            {
                if (_rounded == null)
                {
                    _rounded = MakeRounded(RoundedSize, RoundedRadius, RoundedRadius);
                    _rounded.name = "WordChain.Rounded";
                }

                return _rounded;
            }
        }

        private static Sprite MakeRing(int size, float radius, float thickness)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave,
            };

            var pixels = new Color32[size * size];
            var center = size / 2f;
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    var dx = x + 0.5f - center;
                    var dy = y + 0.5f - center;
                    var distance = Mathf.Sqrt(dx * dx + dy * dy);
                    var outer = Mathf.Clamp01(radius - distance + 0.5f);
                    var inner = Mathf.Clamp01(distance - (radius - thickness) + 0.5f);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(outer * inner * 255f));
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        }

        private static Sprite MakeRounded(int size, float radius, int border)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave,
            };

            var pixels = new Color32[size * size];
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    // 가장 가까운 "안쪽 사각형"까지의 거리로 둥근 모서리를 만든다.
                    var px = x + 0.5f;
                    var py = y + 0.5f;
                    var cx = Mathf.Clamp(px, radius, size - radius);
                    var cy = Mathf.Clamp(py, radius, size - radius);
                    var distance = Mathf.Sqrt((px - cx) * (px - cx) + (py - cy) * (py - cy));
                    var alpha = Mathf.Clamp01(radius - distance + 0.5f);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, true);

            return Sprite.Create(
                texture,
                new Rect(0, 0, size, size),
                new Vector2(0.5f, 0.5f),
                100f,
                0,
                SpriteMeshType.FullRect,
                new Vector4(border, border, border, border));
        }
    }
}
