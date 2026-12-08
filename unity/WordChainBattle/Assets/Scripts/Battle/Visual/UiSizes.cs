// 글자 크기와 터치 영역 (docs/architecture.md §9.1, §9.3 — 2026-12-04 임시 기준으로 승인).
//
// 단위는 dp(160dpi에서 1픽셀)이다. 캔버스는 DpCanvasScaler가 "UI 1단위 = 1dp"가 되게 맞춘다.
// Min* 상수는 문서의 최소값을 그대로 옮긴 것이고, 나머지는 화면에서 실제로 쓰는 값이다(최소값 이상).
namespace WordChainBattle.Visual
{
    /// <summary>화면에서 쓰는 크기(dp). 문서 최소값보다 작게 쓰지 않는다.</summary>
    public static class UiSizes
    {
        // ── 문서의 최소값(architecture.md §9.1, §9.3) ──
        public const float MinCoreWord = 48f;
        public const float MinTimerDigits = 40f;
        public const float MinInputText = 32f;
        public const float MinNoticeAndButton = 24f;
        public const float MinBody = 20f;
        public const float MinAnyChildText = 18f;
        public const float MinCreditsText = 14f;
        public const float MinTouch = 48f;
        public const float MinBattleButton = 64f;
        public const float MinGap = 8f;

        // ── 실제로 쓰는 값 ──

        /// <summary>현재 이어야 할 단어(48dp 이상). 긴 단어는 이 값에서 <see cref="MinCoreWord"/>까지 줄인다.</summary>
        public const float CoreWord = 60f;

        /// <summary>허용 첫 글자(48dp 이상).</summary>
        public const float NextChar = 56f;

        /// <summary>남은 시간 숫자(40dp 이상).</summary>
        public const float TimerDigits = 48f;

        /// <summary>입력창 글자(32dp 이상).</summary>
        public const float InputText = 36f;

        /// <summary>거절 안내 문구(24dp 이상).</summary>
        public const float Notice = 26f;

        /// <summary>거절 안내에서 따로 다시 보여 주는 단어(엔진이 실어 준 때만). 본문보다 크게.</summary>
        public const float NoticeWord = 40f;

        /// <summary>버튼 글자(24dp 이상).</summary>
        public const float Button = 28f;

        /// <summary>제목.</summary>
        public const float Title = 56f;

        /// <summary>설정·설명 본문(20dp 이상).</summary>
        public const float Body = 22f;

        /// <summary>대결 화면의 차례 글("○○ 차례예요", 24dp 이상 — kid-safety 2026-12-04 #6).</summary>
        public const float TurnLabel = 24f;

        /// <summary>아이에게 보이는 작은 글자(18dp 이상).</summary>
        public const float Small = 18f;

        /// <summary>크레딧·라이선스(어른이 읽는 글, 14dp 이상).</summary>
        public const float Credits = 16f;

        /// <summary>일반 버튼 높이(48dp 이상).</summary>
        public const float TouchHeight = 64f;

        /// <summary>대결 중 주요 버튼(내기, '모르겠어요') 높이·폭 하한(64dp 이상).</summary>
        public const float BattleButton = 88f;

        /// <summary>누를 수 있는 것 사이의 간격(8dp 이상).</summary>
        public const float Gap = 12f;
    }
}
