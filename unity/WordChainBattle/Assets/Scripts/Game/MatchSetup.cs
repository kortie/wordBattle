// 대결 전 설정(설정 화면의 모델). MonoBehaviour와 분리해 EditMode에서 시험한다.
//
// - 판정 로직이 없다: 금지어는 입력 그대로 넘기고(정규화는 엔진), 카테고리는 id만 넘긴다.
// - 기본 안전 프리셋 5종은 엔진이 항상 적용한다. 여기서 끌 방법이 없다(ffi-contract §4.1, categories.md §1).
// - 제한시간 설정은 없다(20초 고정, ADR-0013). 공격 성공 목표는 3(R2) — 화면에서 바꾸지 않는다.
// - 선수 이름은 엔진에 보내지 않는다(architecture.md P6).
using System;
using System.Collections.Generic;
using WordChainBattle.Battle;
using WordChainBattle.Bridge;

namespace WordChainBattle.Game
{
    /// <summary>카테고리 id(docs/categories.md §1).</summary>
    public static class CategoryCatalog
    {
        public const string Profanity = "profanity";
        public const string Sexual = "sexual";
        public const string Violence = "violence";
        public const string Hate = "hate";
        public const string Substance = "substance";
        public const string Specialized = "specialized";
        public const string Religion = "religion";
        public const string Military = "military";

        /// <summary>기본 안전 프리셋 — 항상 금지, 끌 수 없다. 화면에는 "늘 막혀 있어요"로만 보인다.</summary>
        public static readonly IReadOnlyList<string> SafetyPreset = new[] { Profanity, Sexual, Violence, Hate, Substance };

        /// <summary>교사·보호자가 추가로 막을 수 있는 카테고리(기본은 허용 — ADR-0022).</summary>
        public static readonly IReadOnlyList<string> Optional = new[] { Specialized, Religion, Military };

        public static bool IsOptional(string id)
        {
            foreach (var optional in Optional)
            {
                if (optional == id)
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>대결 전 설정.</summary>
    public sealed class MatchSetup
    {
        /// <summary>공격 성공 목표(R2). 엔진이 범위를 검사한다.</summary>
        public const byte HitsToWin = 3;

        private static readonly char[] BannedWordSeparators = { ',', '，', '、', '\n', '\r', ';' };

        private readonly List<string> _bannedWords = new List<string>();
        private readonly List<string> _extraCategories = new List<string>();
        private readonly int[] _playerNameIndex = { 0, 1 };

        public BattleMode BattleMode { get; private set; } = BattleMode.Tank;

        // 규칙 옵션 — 초기값은 화면 기본값(ffi-contract §4.1).
        public bool DueumForward { get; set; } = true;

        public bool DueumReverse { get; set; }

        public bool AllowDeadEndWords { get; set; } = true;

        public bool AllowDialect { get; set; } = true;

        public bool AllowNorthKorean { get; set; } = true;

        public bool AllowArchaic { get; set; } = true;

        public bool AllowOpendictOnly { get; set; } = true;

        /// <summary>교사가 넣은 금지어(입력 그대로). 대결 화면에는 보이지 않는다(ADR-0014).</summary>
        public IReadOnlyList<string> BannedWords => _bannedWords;

        /// <summary>추가로 막은 선택 카테고리 id.</summary>
        public IReadOnlyList<string> ExtraBannedCategories => _extraCategories;

        /// <summary>종목을 고른다. 연출이 없는 종목은 고를 수 없다.</summary>
        public bool TrySetBattleMode(BattleMode mode)
        {
            if (!BattleStageRegistry.IsAvailable(mode))
            {
                return false;
            }

            BattleMode = mode;
            return true;
        }

        /// <summary>
        /// 금지어를 더한다. 쉼표·줄바꿈으로 나눈 조각마다 앞뒤 공백만 떼고 그대로 넣는다(정규화는 엔진이 한다).
        /// 빈 조각과 이미 똑같이 들어 있는 항목은 건너뛴다. 더한 수를 돌려준다.
        /// </summary>
        public int AddBannedWords(string raw)
        {
            if (string.IsNullOrEmpty(raw))
            {
                return 0;
            }

            var added = 0;
            foreach (var piece in raw.Split(BannedWordSeparators, StringSplitOptions.RemoveEmptyEntries))
            {
                var word = piece.Trim();
                if (word.Length == 0 || _bannedWords.Contains(word))
                {
                    continue;
                }

                _bannedWords.Add(word);
                added++;
            }

            return added;
        }

        public void RemoveLastBannedWord()
        {
            if (_bannedWords.Count > 0)
            {
                _bannedWords.RemoveAt(_bannedWords.Count - 1);
            }
        }

        public void ClearBannedWords()
        {
            _bannedWords.Clear();
        }

        public bool IsExtraCategoryBanned(string id)
        {
            return _extraCategories.Contains(id);
        }

        /// <summary>선택 카테고리를 막거나 푼다. 안전 프리셋 id는 받지 않는다(끌 수도, 따로 켤 필요도 없다).</summary>
        public void SetExtraCategoryBanned(string id, bool banned)
        {
            if (!CategoryCatalog.IsOptional(id))
            {
                throw new ArgumentException("not an optional category: " + id, nameof(id));
            }

            if (banned && !_extraCategories.Contains(id))
            {
                _extraCategories.Add(id);
            }
            else if (!banned)
            {
                _extraCategories.Remove(id);
            }
        }

        /// <summary><see cref="GameText.PlayerNameOptions"/>의 번호.</summary>
        public int PlayerNameIndex(int player)
        {
            return _playerNameIndex[CheckPlayer(player)];
        }

        public string PlayerName(int player)
        {
            return GameText.PlayerNameOptions[PlayerNameIndex(player)];
        }

        /// <summary>목록의 이름을 고른다. 상대와 같은 이름이면 무시한다.</summary>
        public bool TrySetPlayerName(int player, int optionIndex)
        {
            CheckPlayer(player);
            if (optionIndex < 0 || optionIndex >= GameText.PlayerNameOptions.Count || _playerNameIndex[1 - player] == optionIndex)
            {
                return false;
            }

            _playerNameIndex[player] = optionIndex;
            return true;
        }

        /// <summary>목록에서 다음 이름으로(상대 이름은 건너뛴다).</summary>
        public void CyclePlayerName(int player)
        {
            CheckPlayer(player);
            var count = GameText.PlayerNameOptions.Count;
            var next = _playerNameIndex[player];
            for (var i = 0; i < count; i++)
            {
                next = (next + 1) % count;
                if (next != _playerNameIndex[1 - player])
                {
                    _playerNameIndex[player] = next;
                    return;
                }
            }
        }

        /// <summary>두 선수 이름(화면용).</summary>
        public string[] PlayerNames()
        {
            return new[] { PlayerName(0), PlayerName(1) };
        }

        /// <summary>엔진에 보낼 설정. seed는 호출자가 만든다(architecture.md §7.3).</summary>
        public MatchConfig ToMatchConfig(ulong seed)
        {
            var config = new MatchConfig
            {
                BattleMode = BattleMode,
                HitsToWin = HitsToWin,
                Seed = seed,
                Rules = new RuleOptions
                {
                    DueumForward = DueumForward,
                    DueumReverse = DueumReverse,
                    AllowDeadEndWords = AllowDeadEndWords,
                    AllowDialect = AllowDialect,
                    AllowNorthKorean = AllowNorthKorean,
                    AllowArchaic = AllowArchaic,
                    AllowOpendictOnly = AllowOpendictOnly,
                },
            };
            config.BannedWords.AddRange(_bannedWords);
            config.BannedCategories.AddRange(_extraCategories);
            return config;
        }

        private static int CheckPlayer(int player)
        {
            if (player != 0 && player != 1)
            {
                throw new ArgumentOutOfRangeException(nameof(player), player, "player must be 0 or 1");
            }

            return player;
        }
    }
}
