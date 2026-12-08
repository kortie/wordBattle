// 대결 화면이 그릴 상태. BattleSession만 고치고, 화면(BattleScreen)과 테스트는 읽기만 한다.
// 여기 있는 값은 모두 엔진 이벤트·응답에서 왔다(다음 첫 글자, 남은 시간, 타격 수 등을 C#에서 계산하지 않는다).
using System.Collections.Generic;
using WordChainBattle.Bridge;

namespace WordChainBattle.Game
{
    /// <summary>대결 진행 단계.</summary>
    public enum BattlePhase
    {
        /// <summary>start_match를 보내기 전.</summary>
        NotStarted,

        /// <summary>대결 시작 연출. tick 없음, 입력 없음(ffi-contract §4.4의 4).</summary>
        Intro,

        /// <summary>턴 진행 중. 매 프레임 tick, 입력 가능.</summary>
        Playing,

        /// <summary>타격·라운드 리셋 연출. tick 없음, 입력 없음.</summary>
        HitPause,

        /// <summary>승패 연출. tick 없음(대결은 이미 끝났다).</summary>
        Ending,

        /// <summary>끝. 결과 화면으로 간다(<see cref="BattleSession.Outcome"/>).</summary>
        Finished,

        /// <summary>start_match가 no_start_word로 실패 — 설정 화면으로 돌아가 안내한다(프로그램 오류 아님).</summary>
        StartFailed,

        /// <summary>엔진 오류로 이어 갈 수 없다.</summary>
        Error,
    }

    /// <summary>대결 중 한 번 더 묻는 창.</summary>
    public enum BattleDialog
    {
        None,

        /// <summary>'모르겠어요' 확인. 묻는 동안에도 시간은 흐른다(architecture.md §6.4).</summary>
        ConfirmGiveUp,

        /// <summary>"그만하기" — 누가 그만하는지 고른다. 묻는 동안에도 시간은 흐른다.</summary>
        ChooseForfeit,
    }

    /// <summary>안내의 종류.</summary>
    public enum NoticeKind
    {
        None,
        Rejected,
        NotYourTurn,
        Hit,
        MatchStart,
        MatchOver,
    }

    /// <summary>입력창 위에 뜨는 안내 한 개.</summary>
    public sealed class BattleNotice
    {
        public static readonly BattleNotice None = new BattleNotice(NoticeKind.None, null, string.Empty, NoticeIcon.None, null, false, null, null);

        public BattleNotice(NoticeKind kind, string title, string message, NoticeIcon icon, string word, bool showNextChars, int? player,
            RejectReason? reason)
        {
            Kind = kind;
            Title = title;
            Message = message ?? string.Empty;
            Icon = icon;
            Word = word;
            ShowNextChars = showNextChars;
            Player = player;
            Reason = reason;
        }

        public NoticeKind Kind { get; }

        /// <summary>큰 제목(예: "공격 성공!"). 없으면 null.</summary>
        public string Title { get; }

        public string Message { get; }

        public NoticeIcon Icon { get; }

        /// <summary>
        /// 따로 크게 다시 보여 줄 단어. <b>엔진이 word_rejected.word로 실어 준 값만</b> 들어온다(ADR-0020).
        /// null이면 단어를 띄우지 않는다. 입력 문자열로 대신 채우지 않는다.
        /// </summary>
        public string Word { get; }

        /// <summary>허용 첫 글자 목록을 안내 아래에 크게 보여 준다(WrongStartChar).</summary>
        public bool ShowNextChars { get; }

        /// <summary>안내와 함께 이름을 보여 줄 선수(예: 공격에 성공한 쪽). 없으면 null.</summary>
        public int? Player { get; }

        /// <summary>거절 안내일 때 그 사유.</summary>
        public RejectReason? Reason { get; }
    }

    /// <summary>대결 화면의 상태.</summary>
    public sealed class BattleViewState
    {
        private static readonly string[] NoChars = new string[0];

        public BattlePhase Phase { get; internal set; } = BattlePhase.NotStarted;

        /// <summary>두 선수 이름(기기 안에서만 쓴다).</summary>
        public IReadOnlyList<string> PlayerNames { get; internal set; } = new[] { string.Empty, string.Empty };

        /// <summary>지금 턴을 가진 선수(엔진 응답의 timer.player 또는 이벤트 값).</summary>
        public int CurrentPlayer { get; internal set; }

        /// <summary>이어야 할 단어(시작 단어 또는 마지막으로 수락된 단어).</summary>
        public string CurrentWord { get; internal set; } = string.Empty;

        /// <summary>다음 단어의 허용 첫 글자(엔진의 next_chars 그대로).</summary>
        public IReadOnlyList<string> NextChars { get; internal set; } = NoChars;

        /// <summary>남은 시간(ms, 엔진 timer.remaining_ms).</summary>
        public long RemainingMs { get; internal set; }

        /// <summary>턴 제한시간(ms, 엔진 timer.limit_ms). 시간 막대 비율에만 쓴다.</summary>
        public long LimitMs { get; internal set; }

        /// <summary>
        /// 남은 시간을 보여 주는가. 엔진 응답의 timer가 null이면(대결이 끝남) 거짓 — 화면은 타이머를 숨긴다(architecture.md §9.5).
        /// 타격 연출 중에는 새 timer를 연출 뒤에 반영하므로 직전 값이 그대로 보인다.
        /// </summary>
        public bool TimerVisible { get; internal set; }

        /// <summary>엔진이 timer_warning을 보냈다(지금 턴). 턴이 바뀌면 꺼진다.</summary>
        public bool TimeRunningLow { get; internal set; }

        /// <summary>[0번, 1번]의 공격 성공 횟수(엔진 hits 그대로).</summary>
        public IReadOnlyList<int> Hits { get; internal set; } = new[] { 0, 0 };

        public int HitsToWin { get; internal set; }

        public long Round { get; internal set; }

        /// <summary>이번 라운드에서 이어 온 단어(시작 단어 + 수락된 단어, 최근 것이 끝). 거절된 단어는 들어가지 않는다.</summary>
        public IReadOnlyList<string> RoundWords { get; internal set; } = NoChars;

        public BattleNotice Notice { get; internal set; } = BattleNotice.None;

        public BattleDialog Dialog { get; internal set; } = BattleDialog.None;

        /// <summary>입력창의 글자. 숨김 사유 거절 뒤에는 비워진다.</summary>
        public string InputText { get; internal set; } = string.Empty;

        /// <summary>세션이 입력창 글자를 바꿀 때마다 1씩 는다(화면이 입력창에 반영할 때를 안다).</summary>
        public int InputRevision { get; internal set; }

        /// <summary>단어 입력·'모르겠어요'·"그만하기"를 받을 수 있는가.</summary>
        public bool InputEnabled => Phase == BattlePhase.Playing;

        /// <summary>대결 오류일 때 엔진을 버리고 새로 만들어야 하는가.</summary>
        public bool EngineUnusable { get; internal set; }
    }

    /// <summary>끝난 대결의 결과(결과 화면용).</summary>
    public sealed class MatchOutcome
    {
        public MatchOutcome(int? winner, MatchEndReason reason, IReadOnlyList<int> hits, int hitsToWin, IReadOnlyList<string> playerNames)
        {
            Winner = winner;
            Reason = reason;
            Hits = hits;
            HitsToWin = hitsToWin;
            PlayerNames = playerNames;
        }

        /// <summary>엔진이 정한 승자(no_start_word로 끝났을 때만 null). 기록용 — 화면에는 <see cref="ShownWinner"/>를 쓴다.</summary>
        public int? Winner { get; }

        /// <summary>
        /// 화면에 보여 줄 승자. reason이 forfeit이면 엔진의 winner가 있어도 null이다(ADR-0027 — "그만하기" 창에서 상대를 눌러 이기는 길을 막는다).
        /// "승리!"는 hits_reached일 때만 보인다(R2). 판단은 엔진의 reason 값으로만 한다.
        /// </summary>
        public int? ShownWinner => Reason == MatchEndReason.Forfeit ? null : Winner;

        public MatchEndReason Reason { get; }

        public IReadOnlyList<int> Hits { get; }

        public int HitsToWin { get; }

        public IReadOnlyList<string> PlayerNames { get; }
    }
}
