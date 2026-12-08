// 명령 DTO (docs/ffi-contract.md §4). JSON 모양은 WordChainJson이 쓴다.
// 여기에는 판정 로직이 없다. 값의 범위 검사는 엔진이 한다(플레이어 번호만 계약의 형이라 여기서 막는다).
using System;
using System.Collections.Generic;
using UnityEngine.Scripting;

namespace WordChainBattle.Bridge
{
    /// <summary>대결 종목. 엔진은 저장만 한다.</summary>
    public enum BattleMode
    {
        Tank,
        ArmWrestling,
        TugOfWar,
        RobotBoxing,
    }

    /// <summary>엔진에 보내는 명령. 구체 형은 다섯 가지다.</summary>
    [Preserve]
    public abstract class WordChainCommand
    {
        internal WordChainCommand()
        {
        }

        /// <summary>JSON의 <c>type</c> 값.</summary>
        public abstract string Type { get; }

        internal static int CheckPlayer(int player)
        {
            if (player != 0 && player != 1)
            {
                throw new ArgumentOutOfRangeException(nameof(player), player, "player must be 0 or 1");
            }

            return player;
        }
    }

    /// <summary><c>start_match</c> — 새 대결을 시작한다. 진행 중이던 대결은 버려진다(§4.1).</summary>
    [Preserve]
    public sealed class StartMatchCommand : WordChainCommand
    {
        public StartMatchCommand(MatchConfig config)
        {
            Config = config ?? throw new ArgumentNullException(nameof(config));
        }

        public override string Type => "start_match";

        public MatchConfig Config { get; }
    }

    /// <summary><c>submit_word</c> — 단어를 낸다. <see cref="Word"/>는 입력 그대로다(정규화는 엔진이 한다).</summary>
    [Preserve]
    public sealed class SubmitWordCommand : WordChainCommand
    {
        public SubmitWordCommand(int player, string word)
        {
            Player = CheckPlayer(player);
            Word = word ?? throw new ArgumentNullException(nameof(word));
        }

        public override string Type => "submit_word";

        public int Player { get; }

        public string Word { get; }
    }

    /// <summary><c>give_up_turn</c> — '모르겠어요'. 이번 턴만 포기한다(§4.3).</summary>
    [Preserve]
    public sealed class GiveUpTurnCommand : WordChainCommand
    {
        public GiveUpTurnCommand(int player)
        {
            Player = CheckPlayer(player);
        }

        public override string Type => "give_up_turn";

        public int Player { get; }
    }

    /// <summary><c>tick</c> — 지난번 tick 뒤로 흐른 시간을 알린다. 시계 규칙은 §4.4("Unity가 지킬 것").</summary>
    [Preserve]
    public sealed class TickCommand : WordChainCommand
    {
        public TickCommand(uint elapsedMs)
        {
            ElapsedMs = elapsedMs;
        }

        public override string Type => "tick";

        public uint ElapsedMs { get; }
    }

    /// <summary><c>forfeit</c> — "그만하기". 대결 전체를 기권한다(§4.5).</summary>
    [Preserve]
    public sealed class ForfeitCommand : WordChainCommand
    {
        public ForfeitCommand(int player)
        {
            Player = CheckPlayer(player);
        }

        public override string Type => "forfeit";

        public int Player { get; }
    }

    /// <summary>
    /// 대결 설정(§4.1). JSON에는 모든 필드를 쓴다. 초기값은 화면 기본값이다.
    /// 기본 안전 프리셋 5종은 엔진이 항상 적용하므로 <see cref="BannedCategories"/>에 적지 않아도 된다.
    /// </summary>
    [Preserve]
    public sealed class MatchConfig
    {
        public BattleMode BattleMode { get; set; } = BattleMode.Tank;

        /// <summary>승리에 필요한 공격 성공 횟수. 유효 범위는 엔진이 검사한다.</summary>
        public byte HitsToWin { get; set; } = 3;

        /// <summary>금지어. 입력 그대로 넣는다(정규화는 엔진이 한다).</summary>
        public List<string> BannedWords { get; } = new List<string>();

        /// <summary>추가로 금지할 카테고리 id(<c>docs/categories.md</c> §1).</summary>
        public List<string> BannedCategories { get; } = new List<string>();

        public RuleOptions Rules { get; set; } = new RuleOptions();

        /// <summary>난수 seed(u64). <c>double</c>을 거치지 않는다.</summary>
        public ulong Seed { get; set; }
    }

    /// <summary>규칙 옵션(§4.1). 초기값은 화면 기본값이다.</summary>
    [Preserve]
    public sealed class RuleOptions
    {
        public bool DueumForward { get; set; } = true;

        public bool DueumReverse { get; set; }

        public bool AllowDeadEndWords { get; set; } = true;

        public bool AllowDialect { get; set; } = true;

        public bool AllowNorthKorean { get; set; } = true;

        public bool AllowArchaic { get; set; } = true;

        public bool AllowOpendictOnly { get; set; } = true;
    }
}
