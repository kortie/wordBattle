// 대결 화면 세로 고정 기준(순수 — ADR-0035 §1, EditMode 시험).
//
// 기준은 따로 정한 숫자(짧은 변 400dp)가 아니라 배치 계산 그 자체다: "이 기기를 가로로 들고 키보드를 띄우면 가로 좁은 배치
// (BattleLayout.LandscapeKeyboard, 입력 줄 72dp 기준)가 들어가는가". 들어가지 않으면(= 회전 안내가 나올 크기면) 대결 화면만 세로로 고정한다.
// 가로 키보드 높이는 가로에서 잰 값이 있으면 그것을, 없으면 화면 짧은 변 × KeyboardHeightFilter.LandscapeFallbackRatio(0.5)를 쓴다.
//   폴드 바깥 화면(751×475dp): 잰 가로 키보드 약 226dp(655px/1248px 위 끝) → 키보드 위 약 249dp ≥ 필요 약 229dp → 고정 없음.
//   640×360dp급: 키보드 180dp → 위 180dp < 229dp → 고정.
// 기준은 화면 크기가 바뀔 때마다(폴드 접기·펴기) 다시 판단한다. 대결 화면을 떠나면 화면이 고정을 푼다(BattleScreen).
using System;

namespace WordChainBattle.Visual
{
    /// <summary>대결 화면 세로 고정 판단.</summary>
    public sealed class BattleOrientation
    {
        private float _landscapeKeyboard;
        private float _shortSide;

        /// <summary>지금 판단: 대결 화면을 세로로 고정해야 하는가.</summary>
        public bool LockPortrait { get; private set; }

        /// <summary>판단에 쓴 가로 키보드 높이(dp).</summary>
        public float LandscapeKeyboard => _landscapeKeyboard > 0f ? _landscapeKeyboard : _shortSide * KeyboardHeightFilter.LandscapeFallbackRatio;

        /// <summary>
        /// 가로(긴 변 × 짧은 변)에서 키보드 <paramref name="landscapeKeyboard"/>dp를 띄웠을 때 가로 좁은 배치가 들어가지 않는가.
        /// 배치 계산(BattleLayout)을 그대로 돌린다 — 안내 없음, 차례 글 한 줄(가장 가벼운 입력 중 화면).
        /// </summary>
        public static bool ShouldLockPortrait(float longSide, float shortSide, float landscapeKeyboard)
        {
            var screen = new ScreenMetrics(Math.Max(longSide, shortSide), Math.Min(longSide, shortSide), keyboard: Math.Max(1.01f, landscapeKeyboard));
            var layout = BattleLayout.Compute(new BattleLayoutRequest { Screen = screen, WordLines = 1 });
            return layout.Arrangement == BattleArrangement.RotatePrompt;
        }

        /// <summary>화면 값(dp)이 바뀔 때 부른다. 가로에서 키보드가 떠 있으면 그 높이를 기억한다. 짧은 변이 바뀌면(폴드) 기억을 버린다.</summary>
        public bool Update(ScreenMetrics screen)
        {
            var shortSide = Math.Min(screen.Width, screen.Height);
            var longSide = Math.Max(screen.Width, screen.Height);
            if (Math.Abs(shortSide - _shortSide) > 1f)
            {
                _shortSide = shortSide;
                _landscapeKeyboard = 0f;
            }

            if (screen.Shape == ScreenShape.Landscape && screen.KeyboardOpen)
            {
                _landscapeKeyboard = screen.Keyboard;
            }

            LockPortrait = ShouldLockPortrait(longSide, shortSide, LandscapeKeyboard);
            return LockPortrait;
        }
    }

    /// <summary>
    /// 세로로 고정하는 동안 대결 시작을 미룬다(ADR-0035 §1: 가로로 든 채 들어와 세로로 서는 동안 시간을 쓰지 않는다 — 시작 전이라 Tick이 없다).
    /// 고정이 필요 없거나 이미 세로면 바로 시작. 방향 고정이 듣지 않는 환경(창 나눔 등)을 위해 <see cref="MaxWaitSeconds"/> 뒤에는 그대로 시작한다.
    /// </summary>
    public static class BattleStartGate
    {
        public const float MaxWaitSeconds = PortraitLockWait.MaxWaitSeconds;

        public static bool CanStart(bool lockPortrait, ScreenShape shape, float waitedSeconds)
        {
            return !lockPortrait || shape == ScreenShape.Portrait || waitedSeconds >= MaxWaitSeconds;
        }
    }

    /// <summary>
    /// 세로 고정 "요청"과 "실제로 세로임"을 따로 본다(kid-safety 3차 #3). 고정을 요청했는데 아직 가로면 세로 고정 대기 배치
    /// (BattleArrangement.PortraitPending — 차례 글·남은 시간만)를 쓰되 <see cref="MaxWaitSeconds"/>까지만이다.
    /// 그 뒤에도 가로면(창 나눔 등 고정이 듣지 않는 환경) 대기를 끝내고 회전 안내 카드("화면을 세로로 돌려 주세요" + "키보드 닫기")로 넘긴다.
    /// 세로가 되면 기다린 시간을 버린다(다시 가로가 되면 또 최대 2초 기다린다). 고정 요청을 풀면 대기도 끝난다.
    /// 순수 상태(시간은 호출자가 넘긴다) — EditMode 시험.
    /// </summary>
    public sealed class PortraitLockWait
    {
        /// <summary>세로 고정 대기 배치를 유지하는 최대 시간(초).</summary>
        public const float MaxWaitSeconds = 2f;

        private float _waited;

        /// <summary>대결 화면이 세로 고정을 요청했다(Screen.orientation = Portrait를 걸었다). 실제로 세로인지와는 다르다.</summary>
        public bool LockRequested { get; private set; }

        /// <summary>마지막으로 본 화면이 실제로 세로다.</summary>
        public bool IsPortrait { get; private set; }

        /// <summary>고정을 요청한 뒤 가로로 머문 시간(초). 세로가 되면 0.</summary>
        public float WaitedSeconds => _waited;

        /// <summary>세로 고정 대기 배치를 쓸 때인가: 고정을 요청했고, 아직 가로이고, 2초가 지나지 않았다.</summary>
        public bool Pending => LockRequested && !IsPortrait && _waited < MaxWaitSeconds;

        /// <summary>고정 요청이 바뀔 때 부른다. 새로 요청하면 기다림을 처음부터 센다.</summary>
        public void SetRequested(bool requested)
        {
            if (requested == LockRequested)
            {
                return;
            }

            LockRequested = requested;
            _waited = 0f;
        }

        /// <summary>화면 모양을 알린다(배치할 때마다). 세로가 되면 기다린 시간을 버린다.</summary>
        public void Observe(ScreenShape shape)
        {
            IsPortrait = shape == ScreenShape.Portrait;
            if (IsPortrait)
            {
                _waited = 0f;
            }
        }

        /// <summary>시간을 보낸다(프레임마다). <see cref="Pending"/>이 바뀌었으면 참(배치를 다시 해야 한다).</summary>
        public bool Advance(float deltaSeconds)
        {
            if (!LockRequested || IsPortrait || _waited >= MaxWaitSeconds)
            {
                return false;
            }

            var before = Pending;
            _waited += Math.Max(0f, deltaSeconds);
            return before != Pending;
        }
    }
}
