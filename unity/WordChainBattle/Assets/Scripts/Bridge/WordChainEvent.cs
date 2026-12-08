// 이벤트 DTO (docs/ffi-contract.md §5). JSON에서 읽는 것은 WordChainJson이 한다.
// 화면은 여기 실린 값만 보여 준다(다음 첫 글자 등을 C#에서 다시 계산하지 않는다).
using System.Collections.Generic;
using UnityEngine.Scripting;

namespace WordChainBattle.Bridge
{
    /// <summary>단어 거절 사유 11종(§5.3). 선언 순서는 엔진의 판정 순서와 같다.</summary>
    public enum RejectReason
    {
        InvalidInput,
        TooShort,
        WrongStartChar,
        AlreadyUsed,
        BannedWord,
        NotInDictionary,
        NotNoun,
        ExcludedWordKind,
        BannedCategory,
        DeadEndWord,

        /// <summary>한방단어 허용 설정에서 라운드의 첫 수로 낸 한방단어(ADR-0025, ABI 2).</summary>
        DeadEndOnFirstMove,
    }

    /// <summary>턴 실패(타격)의 원인(§5.5).</summary>
    public enum HitCause
    {
        Timeout,
        GaveUp,
    }

    /// <summary>대결 종료 원인(§5.7).</summary>
    public enum MatchEndReason
    {
        HitsReached,
        Forfeit,
        NoStartWord,
    }

    /// <summary>명령을 무시한 이유(§5.8).</summary>
    public enum IgnoreReason
    {
        NotYourTurn,
        NoMatchInProgress,
    }

    /// <summary>엔진이 돌려주는 이벤트. 구체 형은 여덟 가지다.</summary>
    [Preserve]
    public abstract class WordChainEvent
    {
        internal WordChainEvent()
        {
        }

        /// <summary>JSON의 <c>type</c> 값.</summary>
        public abstract string Type { get; }
    }

    /// <summary><c>match_started</c>(§5.1)</summary>
    [Preserve]
    public sealed class MatchStartedEvent : WordChainEvent
    {
        public MatchStartedEvent(int firstPlayer, string startWord, IReadOnlyList<string> nextChars, int hitsToWin)
        {
            FirstPlayer = firstPlayer;
            StartWord = startWord;
            NextChars = nextChars;
            HitsToWin = hitsToWin;
        }

        public override string Type => "match_started";

        public int FirstPlayer { get; }

        public string StartWord { get; }

        /// <summary>시작 단어를 이을 때 허용되는 첫 글자 목록(글자 하나짜리 문자열).</summary>
        public IReadOnlyList<string> NextChars { get; }

        public int HitsToWin { get; }
    }

    /// <summary><c>word_accepted</c>(§5.2)</summary>
    [Preserve]
    public sealed class WordAcceptedEvent : WordChainEvent
    {
        public WordAcceptedEvent(int player, string word, IReadOnlyList<string> nextChars, int nextPlayer)
        {
            Player = player;
            Word = word;
            NextChars = nextChars;
            NextPlayer = nextPlayer;
        }

        public override string Type => "word_accepted";

        public int Player { get; }

        /// <summary>정규화된 표기.</summary>
        public string Word { get; }

        public IReadOnlyList<string> NextChars { get; }

        public int NextPlayer { get; }
    }

    /// <summary><c>word_rejected</c>(§5.3). 턴과 타이머는 그대로다.</summary>
    [Preserve]
    public sealed class WordRejectedEvent : WordChainEvent
    {
        public WordRejectedEvent(int player, RejectReason reason, string word)
        {
            Player = player;
            Reason = reason;
            Word = word;
        }

        public override string Type => "word_rejected";

        public int Player { get; }

        public RejectReason Reason { get; }

        /// <summary>
        /// 다시 보여 줘도 되는 표기, 또는 <c>null</c>. <c>null</c>이면 낸 단어를 화면에 다시 띄우지 않는다.
        /// 자신이 가진 입력 문자열로 대신 띄워도 안 된다(§5.3, ADR-0020).
        /// </summary>
        public string Word { get; }
    }

    /// <summary><c>timer_warning</c>(§5.4)</summary>
    [Preserve]
    public sealed class TimerWarningEvent : WordChainEvent
    {
        public TimerWarningEvent(int player, long remainingMs)
        {
            Player = player;
            RemainingMs = remainingMs;
        }

        public override string Type => "timer_warning";

        public int Player { get; }

        public long RemainingMs { get; }
    }

    /// <summary><c>attack_hit</c>(§5.5). 같은 응답에서 바로 뒤에 round_reset 또는 match_ended가 온다.</summary>
    [Preserve]
    public sealed class AttackHitEvent : WordChainEvent
    {
        public AttackHitEvent(int attacker, int defender, int[] hits, HitCause cause)
        {
            Attacker = attacker;
            Defender = defender;
            Hits = hits;
            Cause = cause;
        }

        public override string Type => "attack_hit";

        public int Attacker { get; }

        public int Defender { get; }

        /// <summary>이 타격을 더한 뒤의 [플레이어 0, 플레이어 1] 공격 성공 횟수.</summary>
        public int[] Hits { get; }

        public HitCause Cause { get; }
    }

    /// <summary><c>round_reset</c>(§5.6)</summary>
    [Preserve]
    public sealed class RoundResetEvent : WordChainEvent
    {
        public RoundResetEvent(long round, int firstPlayer, string startWord, IReadOnlyList<string> nextChars)
        {
            Round = round;
            FirstPlayer = firstPlayer;
            StartWord = startWord;
            NextChars = nextChars;
        }

        public override string Type => "round_reset";

        public long Round { get; }

        public int FirstPlayer { get; }

        public string StartWord { get; }

        public IReadOnlyList<string> NextChars { get; }
    }

    /// <summary><c>match_ended</c>(§5.7)</summary>
    [Preserve]
    public sealed class MatchEndedEvent : WordChainEvent
    {
        public MatchEndedEvent(int? winner, MatchEndReason reason, int[] hits)
        {
            Winner = winner;
            Reason = reason;
            Hits = hits;
        }

        public override string Type => "match_ended";

        /// <summary>승자. 사유가 <see cref="MatchEndReason.NoStartWord"/>일 때만 <c>null</c>.</summary>
        public int? Winner { get; }

        public MatchEndReason Reason { get; }

        public int[] Hits { get; }
    }

    /// <summary><c>command_ignored</c>(§5.8). 오류가 아니다 — 예: "지금은 친구 차례예요".</summary>
    [Preserve]
    public sealed class CommandIgnoredEvent : WordChainEvent
    {
        public CommandIgnoredEvent(int player, IgnoreReason reason)
        {
            Player = player;
            Reason = reason;
        }

        public override string Type => "command_ignored";

        public int Player { get; }

        public IgnoreReason Reason { get; }
    }
}
