// 화면에 보이는 모든 문구를 모은 곳(한 곳).
//
// - 거절 안내(RejectReason → 문구)는 docs/game-rules.md §9 표를 **글자 그대로** 옮겼다. 고치려면 ADR(그 문서 §9).
//   숨김 사유 3종(BannedWord, ExcludedWordKind, BannedCategory)은 한 문구로 통일(ADR-0021).
// - 단어나 글자를 문장 속에 끼워 넣지 않는다(조사 어긋남 방지 — architecture.md §9.4의 4). 이름·단어는 따로 띄운다.
// - "~해요"체, 비난하지 않는 말. 그림 문자(이모지)는 글꼴에 없어서 쓰지 않는다.
// - 크레딧 문구는 THIRD_PARTY_NOTICES.md §2(= StreamingAssets/dict/DATA_LICENSE.txt §2)를 그대로 옮겼다.
// - 20초 같은 규칙 숫자는 여기에 두지 않는다(엔진 응답의 timer 값으로만 보여 준다 — ADR-0013).
using System;
using System.Collections.Generic;
using WordChainBattle.Bridge;
using WordChainBattle.Visual;

namespace WordChainBattle.Game
{
    /// <summary>
    /// 안내 옆에 붙는 그림 기호의 종류(아트가 생기면 이 값으로 그림을 고른다). 색만으로 구분하지 않는다.
    /// <see cref="None"/>이면 배지를 띄우지 않는다(시작·차례 안내 — 놀라게 하는 "!"를 쓰지 않는다, kid-safety #11).
    /// 지금 화면은 거절 사유 그림 대신 "!"를, <see cref="Hit"/>(공격 성공·대결 끝)에는 "★"를 그린다.
    /// </summary>
    public enum NoticeIcon
    {
        None,
        Hangul,
        Length,
        FirstLetter,
        Repeat,
        Hidden,
        Book,
        Naming,
        DeadEnd,
        Hit,
    }

    /// <summary>거절 사유 한 줄(game-rules.md §9 표의 한 행).</summary>
    public sealed class RejectEntry
    {
        public RejectEntry(RejectReason reason, string message, NoticeIcon icon, bool mayRedisplayWord, bool clearInput, bool showNextChars)
        {
            Reason = reason;
            Message = message;
            Icon = icon;
            MayRedisplayWord = mayRedisplayWord;
            ClearInput = clearInput;
            ShowNextChars = showNextChars;
        }

        public RejectReason Reason { get; }

        /// <summary>안내 문구(§9 표 그대로).</summary>
        public string Message { get; }

        public NoticeIcon Icon { get; }

        /// <summary>
        /// 낸 단어를 따로 다시 보여 줄 수 있는 사유인가. 참이어도 <b>엔진이 word를 실어 준 때만</b> 보여 준다(ADR-0020).
        /// 거짓이면 엔진이 word를 실어 와도 보여 주지 않는다(방어).
        /// </summary>
        public bool MayRedisplayWord { get; }

        /// <summary>입력창을 비우는가(BannedWord, ExcludedWordKind, BannedCategory — architecture.md §9.4).</summary>
        public bool ClearInput { get; }

        /// <summary>허용 첫 글자 목록을 안내 아래에 크게 보여 주는가(WrongStartChar).</summary>
        public bool ShowNextChars { get; }
    }

    /// <summary>화면 문구 표.</summary>
    public static class GameText
    {
        // ───────────────────────── 거절 안내 (game-rules.md §9) ─────────────────────────

        /// <summary>숨김 사유 3종의 통일 문구(ADR-0021).</summary>
        public const string HiddenWordMessage = "이번 대결에서는 쓸 수 없는 단어예요. 다른 단어를 찾아봐요";

        private static readonly Dictionary<RejectReason, RejectEntry> RejectTable = BuildRejectTable();

        /// <summary>사유별 안내. 사유는 엔진의 reason 값으로만 정한다(Unity가 추측하지 않는다).</summary>
        public static RejectEntry Reject(RejectReason reason)
        {
            if (RejectTable.TryGetValue(reason, out var entry))
            {
                return entry;
            }

            throw new ArgumentOutOfRangeException(nameof(reason), reason, "no message for this reject reason");
        }

        /// <summary>표의 모든 행(테스트용).</summary>
        public static IEnumerable<RejectEntry> AllRejectEntries => RejectTable.Values;

        private static Dictionary<RejectReason, RejectEntry> BuildRejectTable()
        {
            var table = new Dictionary<RejectReason, RejectEntry>();

            void Add(RejectReason reason, string message, NoticeIcon icon, bool mayRedisplay, bool clearInput, bool showNextChars = false)
            {
                table.Add(reason, new RejectEntry(reason, message, icon, mayRedisplay, clearInput, showNextChars));
            }

            //  사유                              안내 문구                                                                     그림                     다시 표시  입력창 비움
            Add(RejectReason.InvalidInput, "한글로만 써 볼까요? 숫자, 영어, 기호는 쓸 수 없어요", NoticeIcon.Hangul, false, false);
            Add(RejectReason.TooShort, "두 글자 이상인 단어를 써 주세요", NoticeIcon.Length, false, false);
            Add(RejectReason.WrongStartChar, "첫 글자가 달라요. 아래 글자로 시작해 볼까요?", NoticeIcon.FirstLetter, true, false, showNextChars: true);
            Add(RejectReason.AlreadyUsed, "아까 나온 단어예요. 다른 단어를 찾아봐요", NoticeIcon.Repeat, true, false);
            Add(RejectReason.BannedWord, HiddenWordMessage, NoticeIcon.Hidden, false, true);
            Add(RejectReason.NotInDictionary, "아쉬워요! 사전에 없는 단어예요", NoticeIcon.Book, false, false);
            Add(RejectReason.NotNoun, "이름을 나타내는 말이 아니에요. 다른 단어를 찾아봐요", NoticeIcon.Naming, true, false);
            Add(RejectReason.ExcludedWordKind, HiddenWordMessage, NoticeIcon.Hidden, false, true);
            Add(RejectReason.BannedCategory, HiddenWordMessage, NoticeIcon.Hidden, false, true);
            Add(RejectReason.DeadEndWord, "이 단어 다음에는 이을 단어가 없어요. 다른 단어를 찾아봐요", NoticeIcon.DeadEnd, true, false);
            Add(RejectReason.DeadEndOnFirstMove, "이 단어 다음에는 이을 단어가 없어요. 처음에는 친구가 이을 수 있는 단어를 내 봐요", NoticeIcon.DeadEnd, true, false);
            return table;
        }

        // ───────────────────────── 대결 화면 ─────────────────────────

        public const string CurrentWordLabel = "지금 단어";
        public const string NextCharsLabel = "이 글자로 시작해요";
        /// <summary>입력창 안내(짧게 — 좁은 세로 입력창에서도 잘리지 않게, 기기 점검 F). 글자가 넘치면 화면이 20dp까지 줄인다.</summary>
        public const string InputPlaceholder = "단어를 써요";
        public const string SubmitButton = "내기";
        public const string GiveUpButton = "모르겠어요";
        public const string ForfeitButton = "그만하기";
        public const string RemainingTimeLabel = "남은 시간";
        public const string TimeRunningLow = "시간이 얼마 안 남았어요";
        public const string HitsLabel = "공격 성공";

        /// <summary>"1 / 3" — 공격 성공 수 / 이기는 데 필요한 수(엔진 값 그대로). 원 모양 표시 옆에 숫자로도 보인다.</summary>
        public static string HitCount(int hits, int hitsToWin)
        {
            return hits + " / " + hitsToWin;
        }

        /// <summary>CommandIgnored(not_your_turn) — 거절 문구가 아니라 차례 안내(architecture.md §9.4의 10).</summary>
        public const string NotYourTurn = "지금은 친구 차례예요";

        public const string MatchStartBanner = "준비, 시작!";
        public const string HitTitle = "공격 성공!";

        /// <summary>시간 초과로 턴 실패(architecture.md §9.5).</summary>
        public const string HitByTimeout = "시간이 다 됐어요";

        /// <summary>'모르겠어요'로 턴 실패(architecture.md §9.5).</summary>
        public const string HitByGiveUp = "다음에 다시 도전해요";

        public const string GiveUpConfirmTitle = "이번 차례를 넘길까요?";

        /// <summary>
        /// 넘기면 어떻게 되는지 미리 알려 준다(사용자 결정 2026-12-04). 제목과 이 줄을 띄어 이으면 game-rules.md §9.1의 문구와 글자 그대로 같다:
        /// "이번 차례를 넘길까요? 넘기면 친구가 공격에 성공해요".
        /// </summary>
        public const string GiveUpConfirmNote = "넘기면 친구가 공격에 성공해요";

        /// <summary>'모르겠어요' 확인 창의 전체 문구(game-rules.md §9.1). 화면은 제목·설명 두 줄로 나눠 보인다.</summary>
        public const string GiveUpConfirmFull = GiveUpConfirmTitle + " " + GiveUpConfirmNote;
        public const string GiveUpConfirmYes = "네, 넘길래요";
        public const string GiveUpConfirmNo = "더 생각해 볼래요";

        public const string ForfeitTitle = "누가 대결을 그만할까요?";
        public const string ForfeitNote = "그만하면 대결이 바로 끝나요";
        public const string ForfeitContinue = "계속하기";

        /// <summary>대결 화면의 종료 안내. 이긴 선수 이름을 붙이지 않는다(kid-safety #6 — 이름은 결과 화면에서 "승리!"와 함께).</summary>
        public const string MatchOverBanner = "대결 끝!";

        /// <summary>
        /// 가로 화면이 작아 키보드와 대결 화면이 함께 들어가지 않을 때의 안전망(ADR-0035 §2 — 작은 기기는 대결 화면을 세로로 고정해 이 안내가 나오지 않는다).
        /// 시간은 계속 흐른다(회전은 규칙에 영향을 주지 않는다) — 그래서 짧게, 할 일 하나만 말한다.
        /// </summary>
        public const string RotateToPortrait = "화면을 세로로 돌려 주세요";

        /// <summary>
        /// 회전 안내 안의 버튼(kid-safety 2026-12-04 #5 — 회전 잠금이 켜진 기기에서도 할 수 있는 일). 누르면 화면 키보드를 닫아
        /// 키보드 없는 가로 배치로 돌아간다. 시간은 계속 흐른다(규칙 변경 없음).
        /// </summary>
        public const string CloseKeyboardButton = "키보드 닫기";

        /// <summary>엔진 오류로 대결을 이어 갈 수 없을 때(아이를 탓하지 않고 어른에게 알리게).</summary>
        public const string BattleError = "문제가 생겨서 대결을 이어 갈 수 없어요. 선생님이나 어른에게 알려 주세요";

        /// <summary>"{이름} 차례예요" — 이름 뒤에 조사를 붙이지 않는다.</summary>
        public static string TurnOf(string playerName)
        {
            return playerName + " 차례예요";
        }

        /// <summary>"2번째 판".</summary>
        public static string RoundLabel(long round)
        {
            return round + "번째 판";
        }

        /// <summary>남은 초(엔진의 remaining_ms를 올림한 값).</summary>
        public static string Seconds(int seconds)
        {
            return seconds + "초";
        }

        // ───────────────────────── 결과 화면 ─────────────────────────

        public const string ResultWinner = "승리!";

        /// <summary>승자를 보여 주지 않는 종료(그만하기·시작 단어 없음)의 제목(kid-safety #8, 사용자 결정 B).</summary>
        public const string ResultNoWinnerTitle = "대결 끝!";

        public const string ResultEncourage = "둘 다 멋졌어요!";

        /// <summary>그만하기로 끝난 대결의 까닭 줄. 이긴 쪽을 보여 주지 않는다(2026-12-04 사용자 결정 B).</summary>
        public const string ResultByForfeit = "그만하기로 대결이 끝났어요";

        /// <summary>새 라운드 시작 단어가 없어 승자 없이 끝났을 때의 까닭 줄(kid-safety #8).</summary>
        public const string ResultNoStartWord = "새로 시작할 단어가 없어서 여기까지 했어요";
        /// <summary>결과 화면 제목. "승리!"는 화면에 보일 승자가 있을 때(hits_reached)만 — 그만하기·시작 단어 없음은 "대결 끝!"(ADR-0027).</summary>
        public static string ResultTitle(MatchOutcome outcome)
        {
            var shown = outcome.ShownWinner;
            return shown.HasValue ? outcome.PlayerNames[shown.Value] + " " + ResultWinner : ResultNoWinnerTitle;
        }

        /// <summary>결과 화면의 까닭 줄(엔진 reason 값으로만 고른다). 공격 성공으로 끝났으면 빈 문자열.</summary>
        public static string ResultReason(MatchOutcome outcome)
        {
            switch (outcome.Reason)
            {
                case MatchEndReason.Forfeit:
                    return ResultByForfeit;
                case MatchEndReason.NoStartWord:
                    return ResultNoStartWord;
                default:
                    return string.Empty;
            }
        }

        public const string PlayAgain = "한 번 더!";
        public const string ChangeSettings = "설정 바꾸기";
        public const string GoHome = "처음으로";

        // ───────────────────────── 시작 화면 ─────────────────────────

        public const string AppTitle = "끝말잇기 배틀";
        public const string Loading = "단어 사전을 준비하고 있어요";
        public const string StartButton = "시작하기";
        public const string CreditsButton = "자료 출처";
        public const string CloseButton = "닫기";
        public const string RetryButton = "다시 해 보기";
        public const string StartupLibraryFailed = "게임을 준비하지 못했어요. 선생님이나 어른에게 알려 주세요";
        public const string StartupDictionaryFailed = "단어 사전을 준비하지 못했어요. 선생님이나 어른에게 알려 주세요";
        public const string StartupStorageHint = "기기의 저장 공간이 넉넉한지 어른이 확인해 주세요";

        // ───────────────────────── 설정 화면 ─────────────────────────

        public const string SetupPlayersTitle = "누가 대결할까요?";
        public const string SetupRulesTitle = "단어 규칙";
        public const string SetupBansTitle = "금지 설정";
        public const string AdultOnlyNote = "이 화면은 선생님이나 어른이 정해 주세요";
        public const string ChangeNameButton = "이름 바꾸기";
        public const string BattleModeHeader = "대결 종목";
        public const string ModeComingSoon = "준비 중이에요";

        /// <summary>고른 종목 표시(색만으로 구분하지 않는다 — kid-safety #3).</summary>
        public const string ModeSelected = "골랐어요";
        public const string RulesHeader = "이어 가기 규칙";
        public const string WordKindsHeader = "쓸 수 있는 단어 종류";
        public const string RuleDueumForward = "두음법칙 (력 → 역)";
        public const string RuleDueumReverse = "거꾸로 두음법칙 (역 → 력·녁)";
        public const string RuleAllowDeadEnd = "한방단어 허용 (뒤에 이을 단어가 없는 말)";
        public const string KindDialect = "방언";
        public const string KindNorthKorean = "북한어";
        public const string KindArchaic = "옛말";
        public const string KindOpendictOnly = "우리말샘에만 있는 말";
        public const string On = "켜짐";
        public const string Off = "꺼짐";
        public const string SafetyHeader = "늘 막혀 있어요 (끌 수 없어요)";
        public const string ExtraCategoriesHeader = "더 막을 단어 종류";
        public const string Blocked = "막음";
        public const string Allowed = "허용";
        public const string BannedWordsHeader = "금지어 (대결 화면에는 보이지 않아요)";
        public const string BannedWordsPlaceholder = "금지할 단어 (쉼표로 여러 개)";
        public const string AddButton = "추가";
        public const string RemoveLastButton = "마지막 지우기";
        public const string ClearAllButton = "모두 지우기";
        public const string ShowListButton = "목록 보기";
        public const string HideListButton = "목록 숨기기";
        public const string PrevButton = "이전";
        public const string NextButton = "다음";
        public const string StartBattleButton = "대결 시작!";

        /// <summary>start_match가 no_start_word로 실패했을 때(ffi-contract §6.1 — 설정 화면 안내).</summary>
        public const string NoStartWordSetup = "금지 설정이 너무 많아서 시작 단어를 고르지 못했어요. 금지 설정을 조금 줄여 주세요";

        /// <summary>"1번 자리".</summary>
        public static string Seat(int player)
        {
            return (player + 1) + "번 자리";
        }

        /// <summary>"금지어 3개".</summary>
        public static string BannedWordCount(int count)
        {
            return "금지어 " + count + "개";
        }

        /// <summary>종목 이름(R1).</summary>
        public static string ModeName(BattleMode mode)
        {
            switch (mode)
            {
                case BattleMode.Tank:
                    return "탱크 대결";
                case BattleMode.ArmWrestling:
                    return "팔씨름";
                case BattleMode.TugOfWar:
                    return "줄다리기";
                case BattleMode.RobotBoxing:
                    return "로봇 권투";
                default:
                    return mode.ToString();
            }
        }

        /// <summary>카테고리 이름(docs/categories.md §1).</summary>
        public static string CategoryName(string categoryId)
        {
            switch (categoryId)
            {
                case CategoryCatalog.Profanity:
                    return "비속어·욕설";
                case CategoryCatalog.Sexual:
                    return "성적 표현";
                case CategoryCatalog.Violence:
                    return "폭력·범죄";
                case CategoryCatalog.Hate:
                    return "혐오·차별";
                case CategoryCatalog.Substance:
                    return "약물·음주·흡연";
                case CategoryCatalog.Specialized:
                    return "어려운 전문어";
                case CategoryCatalog.Religion:
                    return "종교 용어";
                case CategoryCatalog.Military:
                    return "군사 용어";
                default:
                    return categoryId;
            }
        }

        /// <summary>
        /// 고를 수 있는 선수 이름(자유 입력 없음 — architecture.md §9.5). 0·1번은 기본 이름이다.
        /// 이름은 기기 안에만 두고 엔진에 보내지 않는다. 저장은 목록 번호(PlayerNamePrefs) — 순서를 바꾸지 않는다
        /// (색 꾸밈말을 뺄 때도 같은 번호에 같은 동물·과일을 두었다: 2 고래 … 9 다람쥐 — kid-safety K-C, 선수 색과 이름 색이 어긋나 보이지 않게).
        /// 8번은 "돌고래"에서 "펭귄"으로 바꿨다(kid-safety 3차 #5 추천안). 번호는 그대로라 저장된 8번은 펭귄이 된다.
        /// 6번은 "토끼"에서 "수달"로 바꿨다(제안 ADR-0039 §6 — 테마 동물은 닉네임에 넣지 않는다). 번호는 그대로라 저장된 6번은 수달이 된다.
        /// 닉네임을 더할 때는 테마 이름(<see cref="ThemeName"/>)과 예정 테마 이름(<see cref="PlannedThemeNames"/>)을 피한다(시험 T9).
        /// </summary>
        public static readonly IReadOnlyList<string> PlayerNameOptions = new[]
        {
            "1번 선수",
            "2번 선수",
            "고래",
            "병아리",
            "거북이",
            "딸기",
            "수달",
            "포도",
            "펭귄",
            "다람쥐",
        };

        // ───────────────────────── 화면 꾸미기 (제안 ADR-0039·0040) ─────────────────────────

        /// <summary>설정 1쪽 맨 아래 묶음의 머리글(ADR-0040 §4). Noto(다른 묶음 머리글과 같다).</summary>
        public const string ThemePickerHeader = "화면 꾸미기";

        /// <summary>고른 테마 표시. 테마 이름과 <b>다른 글자 칸</b>에 둔다(이름에 말을 붙이지 않는다 — ADR-0039 §6의 이름 규칙).</summary>
        public const string ThemeSelected = ModeSelected;

        /// <summary>
        /// 테마 이름. 화면에서 이 낱말 <b>혼자</b> 한 글자 칸에 놓인다 — 앞뒤에 다른 말을 이어 붙인 문구를 만들지 않는다(시험 T8).
        /// "개"라고 쓰지 않는다(ADR-0039 §6). 24dp라 Noto로 그린다(꾸밈 글꼴은 32dp 이상 — ADR-0038).
        /// </summary>
        public static string ThemeName(UiThemeId id)
        {
            switch (id)
            {
                case UiThemeId.Puppy:
                    return "강아지";
                case UiThemeId.Rabbit:
                    return "토끼";
                case UiThemeId.Elephant:
                    return "코끼리";
                default:
                    return string.Empty;
            }
        }

        /// <summary>뒤에 더할 수 있는 테마 후보의 이름(ADR-0039 §2). 닉네임 목록에 넣지 않는다(시험 T9).</summary>
        public static readonly IReadOnlyList<string> PlannedThemeNames = new[] { "고양이" };

        // ───────────────────────── 크레딧 ─────────────────────────

        public const string CreditsTitle = "자료 출처";

        /// <summary>
        /// THIRD_PARTY_NOTICES.md §2 "앱 크레딧 화면 표기"를 줄 단위로 그대로 옮겼다. 주소는 눌리지 않는 글자다(외부 링크 금지).
        /// </summary>
        public static readonly IReadOnlyList<string> DictionaryCredits = new[]
        {
            "단어 자료 출처",
            "국립국어원 「한국어기초사전」「표준국어대사전」「우리말샘」",
            "(krdict.korean.go.kr · stdict.korean.go.kr · opendict.korean.go.kr)",
            "github.com/spellcheck-ko/korean-dict-nikl 에서 받은 자료를",
            "끝말잇기용으로 고르고 다시 엮었습니다.",
            "라이선스: 크리에이티브 커먼즈 저작자표시-동일조건변경허락 2.0 대한민국 (CC BY-SA 2.0 KR)",
            "creativecommons.org/licenses/by-sa/2.0/kr/",
            "고쳐 엮은 단어 자료도 같은 라이선스로 배포합니다.",
        };

        /// <summary>
        /// 원주체 표기 — 확인된 사실만(글꼴 이름, 제작사, 글꼴 파일 이름표의 저작권 줄)과 "라이선스 문서 미확보" 표시(제안 ADR-0038 §4).
        /// 제작사 주소 등 웹 주소는 넣지 않는다(외부 링크 없음 — 오케스트레이터 지시 2026-12-07, 시험이 확인).
        /// TODO(ADR-0038 §4): 공식 라이선스 문서 확보 후 그 문서대로 라이선스 줄을 넣고 "미확보" 줄을 뺀다. 지금은 라이선스 이름을 적지 않는다.
        /// </summary>
        public static readonly IReadOnlyList<string> WonjuFontCredits = new[]
        {
            "글꼴: 원주체",
            "제작: Tlab Inc. ((주)티랩)",
            "Copyright © 2026 Wonju City Government",
            "라이선스 문서를 아직 받지 못했어요(출시 전에 확인)",
        };

        /// <summary>
        /// 글꼴 표기(THIRD_PARTY_NOTICES.md §3과 같게). 배포본의 OFL.txt에는 저작권 줄이 따로 없어서
        /// 저작권은 글꼴 파일(NotoSansKR-Regular.otf·Bold.otf) 이름표(name table)의 저작권 항목을 글자 그대로,
        /// 버전은 같은 이름표의 버전 항목(2.004), 라이선스 이름은 OFL.txt 첫 줄 그대로 옮겼다.
        /// OFL 전문을 앱 안에서 보여 주는 방법은 아직 정하지 않았다(architecture.md §3.3의 4).
        /// 원주체 줄은 <see cref="WonjuFontCredits"/>.
        /// </summary>
        public static readonly IReadOnlyList<string> FontCredits = BuildFontCredits();

        private static IReadOnlyList<string> BuildFontCredits()
        {
            var lines = new List<string>
            {
                "글꼴: Noto Sans KR (버전 2.004)",
                "© 2014-2021 Adobe (http://www.adobe.com/).",
                "라이선스: SIL Open Font License, Version 1.1",
                "",
            };
            lines.AddRange(WonjuFontCredits);
            return lines;
        }

        // ───────────────────────── 꾸밈 글꼴 문구 (제안 ADR-0038 §1) ─────────────────────────

        /// <summary>
        /// 꾸밈 글꼴(원주체)로 그리는 고정 문구 전체. 꾸밈 글꼴 글자 칸의 글은 이 목록의 문자열과 글자 그대로 같아야 한다(시험 F4).
        /// - 실행 중에 만든 글(닉네임·숫자·단어·이어 붙인 글)은 넣지 않는다 — Noto.
        /// - kid-safety 검토(2026-12-07): 지금은 32dp 이상의 제목·결과 문구만. 버튼('내기', '모르겠어요' 등)은 Noto Bold.
        /// - 한글 음절과 인쇄 가능한 ASCII 밖의 글자(…, ·, –, →, 그림 문자 등)가 하나라도 있는 문구는 통째로 Noto로 둔다(시험 F1).
        /// - 모든 글자가 원주체의 외곽선 있는 글자 목록(Assets/Fonts/Wonju/wonju-outlined-chars.txt)에 있어야 한다(시험 F1).
        /// 글꼴 에셋(정적)은 WordChainBatchBuild.Prepare가 이 목록의 글자로 만든다 — 문구를 바꾸면 Prepare를 다시 실행한다.
        /// </summary>
        public static readonly IReadOnlyList<string> DisplayStrings = new[]
        {
            AppTitle,
            SetupPlayersTitle,
            SetupRulesTitle,
            SetupBansTitle,
        };
    }
}
