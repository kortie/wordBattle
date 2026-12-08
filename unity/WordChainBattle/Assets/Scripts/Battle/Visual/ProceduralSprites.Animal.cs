// 동물 테마의 도형(제안 ADR-0039 §7 — 그림 파일 없이 코드로). 모두 흰 도형이고 색은 Image.color로 입힌다.
//   - 무늬 하나(발바닥·당근·물방울)와 무늬 타일(무늬 둘을 넣은 정사각형 — 타일 방식 Image 하나로 화면을 채운다).
//   - 굽은 띠: 웃는 입(양 끝이 위로 올라간 짧은 곡선), 코끼리 코(아래로 내려와 한쪽으로 휘고 끝이 위로 말려 올라간다)와 그 윤곽.
//   - 타원은 원(Circle)을 늘려 쓴다.
// 실행 중 한 번 만들어 다시 쓴다(같은 도형을 두 번 달라고 하면 같은 객체 — 시험 T6). 한 장 256×256 이하, 합계 약 0.6MB.
// 그리는 방법: 부호 있는 거리(SDF, 안쪽이 음수)를 픽셀마다 재서 가장자리를 부드럽게(1픽셀 폭) 만든다.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace WordChainBattle.Visual
{
    public static partial class ProceduralSprites
    {
        /// <summary>무늬 하나·코 도형의 한 변(px).</summary>
        public const int ShapeSize = 128;

        /// <summary>무늬 타일의 한 변(px). 캔버스 1단위 = 1dp이므로 타일 하나가 128dp다.</summary>
        public const int TileSize = 128;

        /// <summary>타일 안 무늬 하나의 크기(px ≈ dp).</summary>
        public const int TileMotifSize = 44;

        /// <summary>웃는 입 도형의 크기(폭 128 × 높이 64 px).</summary>
        public const int SmileWidth = 128;

        public const int SmileHeight = 64;

        /// <summary>입 선의 반지름(px). 폭의 약 17% — 40dp 얼굴에서도 선이 뭉개지지 않게 굵게(ADR-0039 §6).</summary>
        private const float SmileRadius = 11f;

        /// <summary>코끼리 코의 반지름(px)과 윤곽 두께(px).</summary>
        private const float TrunkRadius = 13f;

        private const float TrunkOutlineExtra = 7f;

        private static readonly Dictionary<UiPatternKind, Sprite> Motifs = new Dictionary<UiPatternKind, Sprite>();
        private static readonly Dictionary<UiPatternKind, Sprite> Tiles = new Dictionary<UiPatternKind, Sprite>();
        private static Sprite _smile;
        private static Sprite _trunk;
        private static Sprite _trunkOutline;

        /// <summary>웃는 입: 위로 열린 짧은 곡선(U 모양, 양 끝이 위). 처진 곡선(∩)이 아니다.</summary>
        public static Sprite Smile
        {
            get
            {
                if (_smile == null)
                {
                    _smile = Bake("WordChain.Smile", SmileWidth, SmileHeight, (x, y) => StrokeDistance(SmilePath, x, y) - SmileRadius, false);
                }

                return _smile;
            }
        }

        /// <summary>코끼리 코(속). 아래로 내려와 오른쪽으로 휘고 끝이 위로 말려 올라간다(ADR-0039 §2).</summary>
        public static Sprite Trunk
        {
            get
            {
                if (_trunk == null)
                {
                    _trunk = Bake("WordChain.Trunk", ShapeSize, ShapeSize, (x, y) => StrokeDistance(TrunkPath, x, y) - TrunkRadius, false);
                }

                return _trunk;
            }
        }

        /// <summary>코끼리 코의 윤곽(코보다 굵은 같은 모양 — 뒤에 깔아 테두리가 된다).</summary>
        public static Sprite TrunkOutline
        {
            get
            {
                if (_trunkOutline == null)
                {
                    _trunkOutline = Bake("WordChain.TrunkOutline", ShapeSize, ShapeSize,
                        (x, y) => StrokeDistance(TrunkPath, x, y) - (TrunkRadius + TrunkOutlineExtra), false);
                }

                return _trunkOutline;
            }
        }

        /// <summary>무늬 하나(흰 도형).</summary>
        public static Sprite Motif(UiPatternKind kind)
        {
            if (Motifs.TryGetValue(kind, out var sprite) && sprite != null)
            {
                return sprite;
            }

            const float s = ShapeSize;
            sprite = Bake("WordChain.Motif." + kind, ShapeSize, ShapeSize, (x, y) => MotifDistance(kind, x / s, y / s) * s, false);
            Motifs[kind] = sprite;
            return sprite;
        }

        /// <summary>
        /// 무늬 타일: 무늬 둘(왼쪽 아래·오른쪽 위, 서로 반대로 조금 기울임)을 넣은 128px 정사각형. 무늬가 타일 가장자리를 넘지 않아
        /// 이어 붙여도 잘리지 않는다. <c>Image.type = Tiled</c>로 쓴다(색은 <see cref="UiThemes.PatternTint"/>).
        /// </summary>
        public static Sprite PatternTile(UiPatternKind kind)
        {
            if (Tiles.TryGetValue(kind, out var sprite) && sprite != null)
            {
                return sprite;
            }

            const float m = TileMotifSize;
            var a = new Vector2(TileSize * 0.25f, TileSize * 0.25f);
            var b = new Vector2(TileSize * 0.75f, TileSize * 0.75f);
            var ra = 15f * Mathf.Deg2Rad;
            var rb = -15f * Mathf.Deg2Rad;
            sprite = Bake("WordChain.Tile." + kind, TileSize, TileSize, (x, y) =>
            {
                var da = MotifAt(kind, x, y, a, ra, m);
                var db = MotifAt(kind, x, y, b, rb, m);
                return Mathf.Min(da, db);
            }, true);
            Tiles[kind] = sprite;
            return sprite;
        }

        // ───────────── 무늬의 모양(단위 정사각형 0~1, 원점 왼쪽 아래) ─────────────

        private static float MotifAt(UiPatternKind kind, float x, float y, Vector2 center, float angle, float size)
        {
            // 픽셀을 무늬 안의 단위 좌표로(무늬를 angle만큼 돌린 것 = 점을 -angle만큼 돌린 것).
            var dx = x - center.x;
            var dy = y - center.y;
            var c = Mathf.Cos(-angle);
            var s = Mathf.Sin(-angle);
            var u = (dx * c - dy * s) / size + 0.5f;
            var v = (dx * s + dy * c) / size + 0.5f;
            return MotifDistance(kind, u, v) * size;
        }

        /// <summary>무늬의 부호 있는 거리(단위 좌표).</summary>
        internal static float MotifDistance(UiPatternKind kind, float u, float v)
        {
            var p = new Vector2(u, v);
            switch (kind)
            {
                case UiPatternKind.PawPrint:
                {
                    // 큰 둥근 세모(발바닥) 1 + 작은 원(발가락) 3.
                    var pad = Triangle(p, new Vector2(0.5f, 0.56f), new Vector2(0.25f, 0.2f), new Vector2(0.75f, 0.2f)) - 0.08f;
                    var t1 = CircleSdf(p, new Vector2(0.24f, 0.68f), 0.1f);
                    var t2 = CircleSdf(p, new Vector2(0.5f, 0.8f), 0.1f);
                    var t3 = CircleSdf(p, new Vector2(0.76f, 0.68f), 0.1f);
                    return Mathf.Min(pad, Mathf.Min(t1, Mathf.Min(t2, t3)));
                }

                case UiPatternKind.Carrot:
                {
                    // 아래로 뾰족한 둥근 세모 + 잎 2.
                    var body = Triangle(p, new Vector2(0.5f, 0.08f), new Vector2(0.34f, 0.64f), new Vector2(0.66f, 0.64f)) - 0.06f;
                    var leafA = Ellipse(p, new Vector2(0.42f, 0.82f), new Vector2(0.07f, 0.13f));
                    var leafB = Ellipse(p, new Vector2(0.58f, 0.82f), new Vector2(0.07f, 0.13f));
                    return Mathf.Min(body, Mathf.Min(leafA, leafB));
                }

                default:
                {
                    // 물방울: 아래 원 + 위로 뾰족한 세모.
                    var drop = CircleSdf(p, new Vector2(0.5f, 0.36f), 0.25f);
                    var tip = Triangle(p, new Vector2(0.5f, 0.92f), new Vector2(0.28f, 0.46f), new Vector2(0.72f, 0.46f)) - 0.02f;
                    return Mathf.Min(drop, tip);
                }
            }
        }

        // ───────────── 굽은 띠의 길 (px, 원점 왼쪽 아래) ─────────────

        /// <summary>웃는 입: 포물선 y = 18 + 30t² (t = -1~1) — 가운데가 아래, 양 끝이 위.</summary>
        internal static readonly Vector2[] SmilePath = BuildSmilePath();

        /// <summary>코끼리 코: 위 왼쪽에서 아래로 → 오른쪽으로 휨 → 끝이 위로 말려 올라감.</summary>
        internal static readonly Vector2[] TrunkPath =
        {
            new Vector2(26f, 128f),
            new Vector2(26f, 72f),
            new Vector2(30f, 47f),
            new Vector2(42f, 30f),
            new Vector2(62f, 21f),
            new Vector2(84f, 22f),
            new Vector2(100f, 34f),
            new Vector2(105f, 52f),
            new Vector2(102f, 66f),
        };

        private static Vector2[] BuildSmilePath()
        {
            const int n = 12;
            var points = new Vector2[n + 1];
            for (var i = 0; i <= n; i++)
            {
                var t = -1f + 2f * i / n;
                points[i] = new Vector2(64f + 46f * t, 16f + 32f * t * t);
            }

            return points;
        }

        // ───────────── 거리 함수 ─────────────

        private static float CircleSdf(Vector2 p, Vector2 c, float r)
        {
            return (p - c).magnitude - r;
        }

        /// <summary>타원의 근사 거리(가장자리 부드럽게 하기에는 충분하다).</summary>
        private static float Ellipse(Vector2 p, Vector2 c, Vector2 r)
        {
            var q = new Vector2((p.x - c.x) / r.x, (p.y - c.y) / r.y);
            return (q.magnitude - 1f) * Mathf.Min(r.x, r.y);
        }

        /// <summary>세모의 부호 있는 거리(안쪽 음수).</summary>
        private static float Triangle(Vector2 p, Vector2 p0, Vector2 p1, Vector2 p2)
        {
            Vector2 e0 = p1 - p0, e1 = p2 - p1, e2 = p0 - p2;
            Vector2 v0 = p - p0, v1 = p - p1, v2 = p - p2;
            var pq0 = v0 - e0 * Mathf.Clamp01(Vector2.Dot(v0, e0) / Vector2.Dot(e0, e0));
            var pq1 = v1 - e1 * Mathf.Clamp01(Vector2.Dot(v1, e1) / Vector2.Dot(e1, e1));
            var pq2 = v2 - e2 * Mathf.Clamp01(Vector2.Dot(v2, e2) / Vector2.Dot(e2, e2));
            var s = Mathf.Sign(e0.x * e2.y - e0.y * e2.x);
            var dx = Mathf.Min(Vector2.Dot(pq0, pq0), Mathf.Min(Vector2.Dot(pq1, pq1), Vector2.Dot(pq2, pq2)));
            var dy = Mathf.Min(s * (v0.x * e0.y - v0.y * e0.x), Mathf.Min(s * (v1.x * e1.y - v1.y * e1.x), s * (v2.x * e2.y - v2.y * e2.x)));
            return -Mathf.Sqrt(dx) * Mathf.Sign(dy);
        }

        /// <summary>꺾은선까지의 거리(px).</summary>
        private static float StrokeDistance(Vector2[] path, float x, float y)
        {
            var p = new Vector2(x, y);
            var best = float.MaxValue;
            for (var i = 0; i + 1 < path.Length; i++)
            {
                var a = path[i];
                var ab = path[i + 1] - a;
                var t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Vector2.Dot(ab, ab));
                best = Mathf.Min(best, (p - (a + ab * t)).magnitude);
            }

            return best;
        }

        private static Sprite Bake(string name, int width, int height, Func<float, float, float> distance, bool repeat)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave,
                name = name,
            };

            var pixels = new Color32[width * height];
            for (var y = 0; y < height; y++)
            {
                for (var x = 0; x < width; x++)
                {
                    var alpha = Mathf.Clamp01(0.5f - distance(x + 0.5f, y + 0.5f));
                    pixels[y * width + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            var sprite = Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            sprite.name = name;
            return sprite;
        }
    }
}
