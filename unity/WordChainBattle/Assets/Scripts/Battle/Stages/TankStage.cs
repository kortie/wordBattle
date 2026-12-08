// 탱크 대결 연출 (battle-mode 스킬 §4, CLAUDE.md §6).
//
// - 만화풍: 물풍선/페인트탄이 날아가 "철퍽!" 하고 물감 얼룩이 생긴다. 폭발·불·파편·실탄 표현 없음.
// - 타격 1: 얼룩, 타격 2: 얼룩이 커지고 탱크가 흔들림, 패배: 물감 범벅 + 안테나 풍선이 "뿅!" 터지고
//   탱크가 살짝 기우뚱, 운전자는 웃으며 손을 흔든다. 승자는 가볍게 통통 뛴다(패자 연출보다 과하지 않게).
// - 아트 에셋 없이 기본 도형(원, 둥근 사각형)으로 자리만 잡았다. 아트가 생기면 이 클래스의 Build만 바꾼다.
// - 화면 상태는 (_hits, _hitsToWin, _winner)에서 RenderStatic()으로 다시 그린다. 같은 값으로 두 번 불려도 결과가 같다.
// - 얼룩 수는 hits_to_win에 비례한다(3이 아니어도 동작 — battle-mode §5).
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using WordChainBattle.Visual;

namespace WordChainBattle.Battle.Stages
{
    /// <summary>탱크 대결 스테이지.</summary>
    public sealed class TankStage : MonoBehaviour, IBattleStage
    {
        /// <summary>탱크 하나에 보일 수 있는 얼룩 칸 수.</summary>
        public const int SplatSlots = 6;

        // 효과음 글자(의성어). 안내 문구가 아니어서 GameText가 아니라 여기에 둔다. kid-safety 검토 대상.
        private const string SplashWord = "철퍽!";
        private const string PopWord = "뿅!";

        private const float TankDesignHeight = 190f;

        /// <summary>탱크 두 대가 겹치지 않게 놓이는 스테이지 폭(탱크 240 × 2 + 사이 40).</summary>
        private const float StageDesignWidth = 520f;

        /// <summary>효과 글자 칸(40dp 글자 → 한 줄 높이 60). 커지는 연출의 최대 배율.</summary>
        private static readonly Vector2 PopSize = new Vector2(200, 60);

        private const float PopMaxScale = 1.2f;
        private const float ProjectileSeconds = 0.55f;
        private const float LoserTiltDegrees = 14f;

        private static readonly Vector2[] SplatPositions =
        {
            new Vector2(-60, 58), new Vector2(40, 62), new Vector2(-10, 94),
            new Vector2(75, 50), new Vector2(-85, 40), new Vector2(10, 40),
        };

        private static readonly float[] SplatSizes = { 30, 26, 34, 22, 24, 28 };

        /// <summary>공격자별 물감 색(0번이 던지면 하늘색, 1번이 던지면 노란색). 상대 탱크 색과 잘 구분된다.</summary>
        private static readonly Color[] PaintColors =
        {
            new Color(0.35f, 0.82f, 1.00f),
            new Color(1.00f, 0.85f, 0.20f),
        };

        private readonly Tank[] _tanks = new Tank[2];
        private readonly int[] _hits = new int[2];
        private RectTransform _root;
        private RectTransform _projectile;
        private Image _projectileImage;
        private TextMeshProUGUI _popText;
        private int _hitsToWin = 3;
        private PlayerSlot? _winner;

        /// <summary><paramref name="parent"/>를 가득 채우는 스테이지를 만든다.</summary>
        public static TankStage Create(RectTransform parent)
        {
            var rect = Ui.Rect("TankStage", parent);
            Ui.Stretch(rect);
            var stage = rect.gameObject.AddComponent<TankStage>();
            stage.Build(rect);
            stage.RenderStatic();
            return stage;
        }

        /// <summary>입은 타격 수 → 보이는 얼룩 수(hits_to_win에 비례, 타격이 있으면 1개 이상).</summary>
        public static int SplatCount(int damage, int hitsToWin)
        {
            if (damage <= 0)
            {
                return 0;
            }

            if (hitsToWin <= 0 || damage >= hitsToWin)
            {
                return SplatSlots;
            }

            var count = Mathf.CeilToInt(damage * SplatSlots / (float)hitsToWin);
            return Mathf.Clamp(count, 1, SplatSlots);
        }

        // ───────────────────────── IBattleStage ─────────────────────────

        public void OnMatchStarted(PlayerSlot first, int hitsToWin)
        {
            StopAllCoroutines();
            _hits[0] = 0;
            _hits[1] = 0;
            _hitsToWin = Mathf.Max(1, hitsToWin);
            _winner = null;
            ResetTransient();
            RenderStatic();
            if (isActiveAndEnabled)
            {
                StartCoroutine(Hop(_tanks[first.Index()], 1, 0.5f, 14f));
            }
        }

        public void OnAttackHit(PlayerSlot attacker, IReadOnlyList<int> hits)
        {
            StopAllCoroutines();
            ResetTransient();
            if (hits != null && hits.Count >= 2)
            {
                _hits[0] = Mathf.Max(0, hits[0]);
                _hits[1] = Mathf.Max(0, hits[1]);
            }

            if (!isActiveAndEnabled)
            {
                RenderStatic();
                return;
            }

            StartCoroutine(HitRoutine(attacker));
        }

        public void OnRoundReset()
        {
            StopAllCoroutines();
            ResetTransient();
            RenderStatic();
        }

        public void OnMatchEnded(PlayerSlot winner)
        {
            StopAllCoroutines();
            ResetTransient();
            RenderStatic(); // 마지막 타격의 얼룩까지 먼저 그린다(타격 연출이 끊겼어도 같은 화면)
            _winner = winner;
            if (!isActiveAndEnabled)
            {
                RenderStatic();
                return;
            }

            StartCoroutine(EndRoutine(winner));
        }

        // ───────────────────────── 그리기 ─────────────────────────

        /// <summary>지금 상태 그대로 그린다(애니메이션 없음).</summary>
        private void RenderStatic()
        {
            for (var i = 0; i < 2; i++)
            {
                var tank = _tanks[i];
                var attacker = 1 - i;
                var damage = _hits[attacker];
                var visible = SplatCount(damage, _hitsToWin);
                var grow = 1f + 0.5f * Mathf.Clamp01(damage / (float)_hitsToWin);
                for (var k = 0; k < tank.Splats.Length; k++)
                {
                    var splat = tank.Splats[k];
                    splat.gameObject.SetActive(k < visible);
                    splat.color = PaintColors[attacker];
                    splat.rectTransform.localScale = Vector3.one * grow;
                }

                var lost = _winner.HasValue && _winner.Value.Index() != i;
                tank.Balloon.gameObject.SetActive(!lost);
                tank.Balloon.localScale = Vector3.one;
                tank.Holder.localEulerAngles = new Vector3(0, 0, lost ? LoserTiltDegrees : 0f);
                tank.Holder.anchoredPosition = Vector2.zero;
            }
        }

        private void ResetTransient()
        {
            if (_projectile != null)
            {
                _projectile.gameObject.SetActive(false);
            }

            if (_popText != null)
            {
                _popText.gameObject.SetActive(false);
            }

            foreach (var tank in _tanks)
            {
                if (tank == null)
                {
                    continue;
                }

                tank.Holder.anchoredPosition = Vector2.zero;
                tank.Hand.localEulerAngles = Vector3.zero;
                tank.Balloon.localScale = Vector3.one;
            }
        }

        private void LateUpdate()
        {
            // 스테이지 높이에 맞춰 탱크 크기를 맞춘다(좌우 반전은 유지).
            if (_root == null)
            {
                return;
            }

            // 높이와 폭 중 모자란 쪽에 맞춘다(작은 화면에서 탱크가 옆의 선수 카드 밑으로 들어가지 않게).
            var fit = Mathf.Min(_root.rect.height / TankDesignHeight, _root.rect.width / StageDesignWidth);
            var scale = Mathf.Clamp(fit, 0.3f, 1.5f);
            for (var i = 0; i < 2; i++)
            {
                var sign = i == 0 ? 1f : -1f;
                _tanks[i].Root.localScale = new Vector3(sign * scale, scale, 1f);
            }
        }

        // ───────────────────────── 애니메이션 ─────────────────────────

        private IEnumerator HitRoutine(PlayerSlot attacker)
        {
            var from = _tanks[attacker.Index()];
            var to = _tanks[attacker.Other().Index()];
            Vector2 start;
            Vector2 end;

            // 출발·도착점은 매 프레임 다시 구한다: 연출 중에 무대 칸이 바뀌어도(회전·키보드 배치에서 펼침 — ADR-0028 §6) 지금 자리에서 그린다.
            void Measure()
            {
                start = (Vector2)_root.InverseTransformPoint(from.BarrelTip.position);
                end = (Vector2)_root.InverseTransformPoint(to.Holder.TransformPoint(new Vector3(0, 64, 0)));
            }

            Measure();
            _projectileImage.color = PaintColors[attacker.Index()];
            _projectile.gameObject.SetActive(true);
            for (var t = 0f; t < 1f; t += Time.deltaTime / ProjectileSeconds)
            {
                Measure();
                var apex = Mathf.Max(80f, Mathf.Abs(end.x - start.x) * 0.25f);
                var p = Vector2.Lerp(start, end, t);
                p.y += 4f * apex * t * (1f - t);
                _projectile.localPosition = p;
                _projectile.localEulerAngles = new Vector3(0, 0, t * 360f);
                yield return null;
            }

            _projectile.gameObject.SetActive(false);
            RenderStatic();

            Measure();
            _popText.text = SplashWord;
            _popText.rectTransform.localPosition = ClampPop(end + new Vector2(0, 70));
            _popText.gameObject.SetActive(true);

            var damage = _hits[attacker.Index()];
            var amplitude = damage >= 2 ? 10f : 4f;
            for (var t = 0f; t < 1f; t += Time.deltaTime / 0.6f)
            {
                _popText.rectTransform.localScale = Vector3.one * (0.6f + 0.6f * Mathf.Sin(Mathf.Min(1f, t * 2f) * Mathf.PI * 0.5f));
                to.Holder.anchoredPosition = new Vector2(Mathf.Sin(t * 40f) * amplitude * (1f - t), 0);
                yield return null;
            }

            _popText.gameObject.SetActive(false);
            to.Holder.anchoredPosition = Vector2.zero;
        }

        private IEnumerator EndRoutine(PlayerSlot winner)
        {
            var loser = _tanks[winner.Other().Index()];
            var champ = _tanks[winner.Index()];

            // 1) 패자의 안테나 풍선이 부풀었다가 "뿅!"
            for (var t = 0f; t < 1f; t += Time.deltaTime / 0.3f)
            {
                loser.Balloon.localScale = Vector3.one * (1f + 0.35f * t);
                yield return null;
            }

            loser.Balloon.gameObject.SetActive(false);
            _popText.text = PopWord;
            _popText.rectTransform.localPosition = ClampPop(_root.InverseTransformPoint(loser.Balloon.position));
            _popText.rectTransform.localScale = Vector3.one;
            _popText.gameObject.SetActive(true);

            // 2) 패자는 살짝 기우뚱, 승자는 통통
            StartCoroutine(Hop(champ, 3, 1.2f, 18f));
            for (var t = 0f; t < 1f; t += Time.deltaTime / 0.4f)
            {
                loser.Holder.localEulerAngles = new Vector3(0, 0, Mathf.Lerp(0f, LoserTiltDegrees, t));
                yield return null;
            }

            RenderStatic();
            yield return new WaitForSeconds(0.4f);
            _popText.gameObject.SetActive(false);

            // 3) 패자 운전자가 웃으며 손을 흔든다(계속)
            var phase = 0f;
            while (true)
            {
                phase += Time.deltaTime * 6f;
                loser.Hand.localEulerAngles = new Vector3(0, 0, Mathf.Sin(phase) * 25f);
                yield return null;
            }
        }

        /// <summary>효과 글자가 스테이지 밖(위의 차례 줄·옆 카드)으로 나가 가려지거나 잘리지 않게 스테이지 안으로 당긴다.</summary>
        private Vector2 ClampPop(Vector2 position)
        {
            var rect = _root.rect;
            var half = PopSize * (PopMaxScale * 0.5f);
            var x = rect.width > half.x * 2 ? Mathf.Clamp(position.x, rect.xMin + half.x, rect.xMax - half.x) : rect.center.x;
            var y = rect.height > half.y * 2 ? Mathf.Clamp(position.y, rect.yMin + half.y, rect.yMax - half.y) : rect.center.y;
            return new Vector2(x, y);
        }

        private static IEnumerator Hop(Tank tank, int count, float seconds, float height)
        {
            for (var t = 0f; t < 1f; t += Time.deltaTime / seconds)
            {
                var y = Mathf.Abs(Mathf.Sin(t * Mathf.PI * count)) * height;
                tank.Holder.anchoredPosition = new Vector2(0, y);
                yield return null;
            }

            tank.Holder.anchoredPosition = Vector2.zero;
        }

        // ───────────────────────── 만들기 ─────────────────────────

        private void Build(RectTransform root)
        {
            _root = root;

            var ground = Ui.MakeImage("Ground", root, new Color(0.55f, 0.80f, 0.45f));
            Ui.BottomBand(ground.rectTransform, 0, 28);

            _tanks[0] = BuildTank(root, 0, new Vector2(0.22f, 0f));
            _tanks[1] = BuildTank(root, 1, new Vector2(0.78f, 0f));

            _projectileImage = Ui.MakeImage("WaterBalloon", root, Color.white, ProceduralSprites.Circle);
            _projectile = _projectileImage.rectTransform;
            Ui.Place(_projectile, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(30, 34));
            _projectile.gameObject.SetActive(false);

            _popText = Ui.MakeText("Pop", root, string.Empty, 40f, UiColors.Text, bold: true);
            Ui.Place(_popText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, PopSize);
            _popText.textWrappingMode = TextWrappingModes.NoWrap;
            _popText.overflowMode = TextOverflowModes.Overflow;
            _popText.gameObject.SetActive(false);
        }

        private static Tank BuildTank(RectTransform parent, int player, Vector2 anchor)
        {
            var color = UiColors.Player[player];
            var dark = new Color(0.25f, 0.25f, 0.28f);
            var skin = new Color(1f, 0.85f, 0.58f);

            var root = Ui.Rect("Tank" + player, parent);
            Ui.Place(root, anchor, new Vector2(0.5f, 0f), new Vector2(0, 22), new Vector2(240, TankDesignHeight));
            if (player == 1)
            {
                root.localScale = new Vector3(-1, 1, 1); // 서로 마주 보게
            }

            // 아래 가운데를 축으로 기울고 흔들린다. pivot을 먼저 정하고 크기를 맞춘다(반대 순서면 자리가 밀린다).
            var holder = Ui.Rect("Holder", root);
            holder.anchorMin = Vector2.zero;
            holder.anchorMax = Vector2.one;
            holder.pivot = new Vector2(0.5f, 0f);
            holder.offsetMin = Vector2.zero;
            holder.offsetMax = Vector2.zero;

            Part(holder, "Antenna", dark, null, new Vector2(-80, 112), new Vector2(4, 70));
            var balloon = Part(holder, "Balloon", new Color(0.95f, 0.32f, 0.42f), ProceduralSprites.Circle, new Vector2(-80, 158), new Vector2(36, 44));

            Part(holder, "Tracks", dark, ProceduralSprites.Rounded, new Vector2(0, 18), new Vector2(220, 36));
            for (var w = 0; w < 4; w++)
            {
                Part(holder, "Wheel" + w, new Color(0.5f, 0.5f, 0.55f), ProceduralSprites.Circle, new Vector2(-78 + 52 * w, 18), new Vector2(26, 26));
            }

            Part(holder, "Hull", color, ProceduralSprites.Rounded, new Vector2(0, 58), new Vector2(200, 46));
            Part(holder, "Turret", color * 0.92f + new Color(0, 0, 0, 0.08f), ProceduralSprites.Circle, new Vector2(-6, 90), new Vector2(84, 70));

            var barrel = Part(holder, "Barrel", color * 0.8f + new Color(0, 0, 0, 0.2f), ProceduralSprites.Rounded, new Vector2(70, 100), new Vector2(100, 20));
            var tip = Ui.Rect("Tip", barrel);
            Ui.Place(tip, new Vector2(1f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);

            // 운전자(웃는 얼굴 — 패배 때 손을 흔든다)
            var head = Part(holder, "DriverHead", skin, ProceduralSprites.Circle, new Vector2(-16, 134), new Vector2(34, 34));
            Part(head, "EyeL", dark, ProceduralSprites.Circle, new Vector2(-6, 4), new Vector2(5, 5), centerAnchor: true);
            Part(head, "EyeR", dark, ProceduralSprites.Circle, new Vector2(6, 4), new Vector2(5, 5), centerAnchor: true);
            Part(head, "Smile", dark, ProceduralSprites.Rounded, new Vector2(0, -7), new Vector2(14, 4), centerAnchor: true);
            var hand = Part(holder, "DriverHand", skin, ProceduralSprites.Circle, new Vector2(10, 146), new Vector2(16, 16));

            var splats = new Image[SplatSlots];
            for (var k = 0; k < SplatSlots; k++)
            {
                var size = SplatSizes[k];
                var splat = Ui.MakeImage("Splat" + k, holder, Color.white, ProceduralSprites.Circle);
                Ui.Place(splat.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), SplatPositions[k], new Vector2(size, size * 0.85f));
                splat.gameObject.SetActive(false);
                splats[k] = splat;
            }

            return new Tank(root, holder, tip, balloon, hand, splats);
        }

        private static RectTransform Part(RectTransform parent, string name, Color color, Sprite sprite, Vector2 position, Vector2 size,
            bool centerAnchor = false)
        {
            var image = Ui.MakeImage(name, parent, color, sprite);
            var anchor = centerAnchor ? new Vector2(0.5f, 0.5f) : new Vector2(0.5f, 0f);
            Ui.Place(image.rectTransform, anchor, new Vector2(0.5f, 0.5f), position, size);
            return image.rectTransform;
        }

        private sealed class Tank
        {
            public Tank(RectTransform root, RectTransform holder, RectTransform barrelTip, RectTransform balloon, RectTransform hand, Image[] splats)
            {
                Root = root;
                Holder = holder;
                BarrelTip = barrelTip;
                Balloon = balloon;
                Hand = hand;
                Splats = splats;
            }

            public RectTransform Root { get; }

            /// <summary>기울기·흔들림·통통 뛰기를 받는 그릇.</summary>
            public RectTransform Holder { get; }

            public RectTransform BarrelTip { get; }

            public RectTransform Balloon { get; }

            public RectTransform Hand { get; }

            public Image[] Splats { get; }
        }
    }
}
