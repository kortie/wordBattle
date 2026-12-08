// docs/ffi-contract.md의 JSON 예시를 그대로 옮긴 테스트 데이터 (§11 "이 문서의 JSON 예시는 테스트 입력이다").
// 문서가 바뀌면 여기를 함께 고친다. 각 상수의 주석은 출처 절 번호다.
// 값은 문서의 한 줄 JSON을 그대로 옮겼다(§4.1의 여러 줄 예시만 한 줄로 합쳤다 — 비교는 JSON 값으로 한다).
using System.Collections.Generic;

namespace WordChainBattle.Bridge.Tests
{
    internal static class ContractExamples
    {
        // ───────────── §3 응답 형식 ─────────────

        /// <summary>§3 성공 응답</summary>
        public const string Section3Success =
            "{\"ok\":true,\"events\":[{\"type\":\"word_accepted\",\"player\":0,\"word\":\"차표\",\"next_chars\":[\"표\"],\"next_player\":1}],\"timer\":{\"player\":1,\"remaining_ms\":20000,\"limit_ms\":20000}}";

        /// <summary>§3 오류 응답</summary>
        public const string Section3Error =
            "{\"ok\":false,\"error\":{\"code\":\"invalid_command\",\"message\":\"data error at line 1 column 23\"}}";

        // ───────────── §4 명령 ─────────────

        /// <summary>§4.1 start_match (문서의 여러 줄 예시)</summary>
        public const string StartMatch =
            "{\"type\":\"start_match\",\"config\":{\"battle_mode\":\"tank\",\"hits_to_win\":3,\"banned_words\":[\"차표\",\"사탕\"],\"banned_categories\":[\"specialized\"],\"rules\":{\"dueum_forward\":true,\"dueum_reverse\":false,\"allow_dead_end_words\":true,\"allow_dialect\":true,\"allow_north_korean\":true,\"allow_archaic\":true,\"allow_opendict_only\":true},\"seed\":42}}";

        /// <summary>§4.1 seed 경계 예시 1: u64 최댓값</summary>
        public const string StartMatchSeedU64Max =
            "{\"type\":\"start_match\",\"config\":{\"battle_mode\":\"tank\",\"hits_to_win\":3,\"banned_words\":[],\"banned_categories\":[],\"rules\":{\"dueum_forward\":true,\"dueum_reverse\":false,\"allow_dead_end_words\":true,\"allow_dialect\":true,\"allow_north_korean\":true,\"allow_archaic\":true,\"allow_opendict_only\":true},\"seed\":18446744073709551615}}";

        /// <summary>§4.1 seed 경계 예시 2: 2^53+1 (double로 정확히 표현되지 않는다)</summary>
        public const string StartMatchSeed2Pow53Plus1 =
            "{\"type\":\"start_match\",\"config\":{\"battle_mode\":\"tank\",\"hits_to_win\":3,\"banned_words\":[],\"banned_categories\":[],\"rules\":{\"dueum_forward\":true,\"dueum_reverse\":false,\"allow_dead_end_words\":true,\"allow_dialect\":true,\"allow_north_korean\":true,\"allow_archaic\":true,\"allow_opendict_only\":true},\"seed\":9007199254740993}}";

        /// <summary>§4.2 submit_word (공백을 포함한 입력 그대로)</summary>
        public const string SubmitWord = "{\"type\":\"submit_word\",\"player\":0,\"word\":\" 차 표 \"}";

        /// <summary>§4.3 give_up_turn</summary>
        public const string GiveUpTurn = "{\"type\":\"give_up_turn\",\"player\":1}";

        /// <summary>§4.4 tick</summary>
        public const string Tick = "{\"type\":\"tick\",\"elapsed_ms\":100}";

        /// <summary>§4.5 forfeit</summary>
        public const string Forfeit = "{\"type\":\"forfeit\",\"player\":1}";

        // ───────────── §5 이벤트 (22개) ─────────────

        /// <summary>§5.1</summary>
        public const string MatchStarted =
            "{\"type\":\"match_started\",\"first_player\":0,\"start_word\":\"기차\",\"next_chars\":[\"차\"],\"hits_to_win\":3}";

        /// <summary>§5.2</summary>
        public const string WordAccepted =
            "{\"type\":\"word_accepted\",\"player\":0,\"word\":\"능력\",\"next_chars\":[\"력\",\"역\"],\"next_player\":1}";

        /// <summary>§5.3 (1) invalid_input</summary>
        public const string RejectedInvalidInput = "{\"type\":\"word_rejected\",\"player\":0,\"reason\":\"invalid_input\",\"word\":null}";

        /// <summary>§5.3 (2) too_short</summary>
        public const string RejectedTooShort = "{\"type\":\"word_rejected\",\"player\":0,\"reason\":\"too_short\",\"word\":null}";

        /// <summary>§5.3 (3) wrong_start_char, 단어 있음</summary>
        public const string RejectedWrongStartCharWithWord = "{\"type\":\"word_rejected\",\"player\":0,\"reason\":\"wrong_start_char\",\"word\":\"사과\"}";

        /// <summary>§5.3 (3) wrong_start_char, 단어 null</summary>
        public const string RejectedWrongStartCharNull = "{\"type\":\"word_rejected\",\"player\":0,\"reason\":\"wrong_start_char\",\"word\":null}";

        /// <summary>§5.3 (4) already_used</summary>
        public const string RejectedAlreadyUsed = "{\"type\":\"word_rejected\",\"player\":0,\"reason\":\"already_used\",\"word\":\"차표\"}";

        /// <summary>§5.3 (5) banned_word</summary>
        public const string RejectedBannedWord = "{\"type\":\"word_rejected\",\"player\":0,\"reason\":\"banned_word\",\"word\":null}";

        /// <summary>§5.3 (6) not_in_dictionary</summary>
        public const string RejectedNotInDictionary = "{\"type\":\"word_rejected\",\"player\":0,\"reason\":\"not_in_dictionary\",\"word\":null}";

        /// <summary>§5.3 (7) not_noun</summary>
        public const string RejectedNotNoun = "{\"type\":\"word_rejected\",\"player\":0,\"reason\":\"not_noun\",\"word\":\"차갑다\"}";

        /// <summary>§5.3 (8) excluded_word_kind</summary>
        public const string RejectedExcludedWordKind = "{\"type\":\"word_rejected\",\"player\":0,\"reason\":\"excluded_word_kind\",\"word\":null}";

        /// <summary>§5.3 (9) banned_category</summary>
        public const string RejectedBannedCategory = "{\"type\":\"word_rejected\",\"player\":0,\"reason\":\"banned_category\",\"word\":null}";

        /// <summary>§5.3 (10) dead_end_word</summary>
        public const string RejectedDeadEndWord = "{\"type\":\"word_rejected\",\"player\":0,\"reason\":\"dead_end_word\",\"word\":\"차륜\"}";

        /// <summary>§5.3 (11) dead_end_on_first_move (ADR-0025, ABI 2)</summary>
        public const string RejectedDeadEndOnFirstMove = "{\"type\":\"word_rejected\",\"player\":0,\"reason\":\"dead_end_on_first_move\",\"word\":\"알루미늄\"}";

        /// <summary>§5.4</summary>
        public const string TimerWarning = "{\"type\":\"timer_warning\",\"player\":0,\"remaining_ms\":5000}";

        /// <summary>§5.5</summary>
        public const string AttackHit = "{\"type\":\"attack_hit\",\"attacker\":0,\"defender\":1,\"hits\":[1,0],\"cause\":\"timeout\"}";

        /// <summary>§5.6</summary>
        public const string RoundReset = "{\"type\":\"round_reset\",\"round\":2,\"first_player\":1,\"start_word\":\"녹차\",\"next_chars\":[\"차\"]}";

        /// <summary>§5.7 hits_reached</summary>
        public const string MatchEndedHitsReached = "{\"type\":\"match_ended\",\"winner\":0,\"reason\":\"hits_reached\",\"hits\":[3,1]}";

        /// <summary>§5.7 forfeit</summary>
        public const string MatchEndedForfeit = "{\"type\":\"match_ended\",\"winner\":0,\"reason\":\"forfeit\",\"hits\":[1,2]}";

        /// <summary>§5.7 no_start_word</summary>
        public const string MatchEndedNoStartWord = "{\"type\":\"match_ended\",\"winner\":null,\"reason\":\"no_start_word\",\"hits\":[1,1]}";

        /// <summary>§5.8 not_your_turn</summary>
        public const string IgnoredNotYourTurn = "{\"type\":\"command_ignored\",\"player\":0,\"reason\":\"not_your_turn\"}";

        /// <summary>§5.8 no_match_in_progress</summary>
        public const string IgnoredNoMatchInProgress = "{\"type\":\"command_ignored\",\"player\":1,\"reason\":\"no_match_in_progress\"}";

        /// <summary>§5.1~§5.8의 이벤트 예시 전부(문서 순서). §11 "이벤트 쓰기"·"C# 읽기"가 이 목록을 쓴다.</summary>
        public static readonly IReadOnlyList<string> AllSection5Events = new[]
        {
            MatchStarted,
            WordAccepted,
            RejectedInvalidInput,
            RejectedTooShort,
            RejectedWrongStartCharWithWord,
            RejectedWrongStartCharNull,
            RejectedAlreadyUsed,
            RejectedBannedWord,
            RejectedNotInDictionary,
            RejectedNotNoun,
            RejectedExcludedWordKind,
            RejectedBannedCategory,
            RejectedDeadEndWord,
            RejectedDeadEndOnFirstMove,
            TimerWarning,
            AttackHit,
            RoundReset,
            MatchEndedHitsReached,
            MatchEndedForfeit,
            MatchEndedNoStartWord,
            IgnoredNotYourTurn,
            IgnoredNoMatchInProgress,
        };

        // ───────────── §5.9 응답 전체 예시 (9개) ─────────────

        /// <summary>§5.9 대결 시작</summary>
        public const string ResponseMatchStart =
            "{\"ok\":true,\"events\":[{\"type\":\"match_started\",\"first_player\":0,\"start_word\":\"기차\",\"next_chars\":[\"차\"],\"hits_to_win\":3}],\"timer\":{\"player\":0,\"remaining_ms\":20000,\"limit_ms\":20000}}";

        /// <summary>§5.9 시간만 흐름(이벤트 없음)</summary>
        public const string ResponseTimeOnly =
            "{\"ok\":true,\"events\":[],\"timer\":{\"player\":0,\"remaining_ms\":12000,\"limit_ms\":20000}}";

        /// <summary>§5.9 수락(두음법칙 후보 2개)</summary>
        public const string ResponseAccepted =
            "{\"ok\":true,\"events\":[{\"type\":\"word_accepted\",\"player\":0,\"word\":\"능력\",\"next_chars\":[\"력\",\"역\"],\"next_player\":1}],\"timer\":{\"player\":1,\"remaining_ms\":20000,\"limit_ms\":20000}}";

        /// <summary>§5.9 거절(턴은 그대로, 타이머는 이어서)</summary>
        public const string ResponseRejected =
            "{\"ok\":true,\"events\":[{\"type\":\"word_rejected\",\"player\":0,\"reason\":\"wrong_start_char\",\"word\":\"사과\"}],\"timer\":{\"player\":0,\"remaining_ms\":9000,\"limit_ms\":20000}}";

        /// <summary>§5.9 단어를 돌려주지 않는 거절</summary>
        public const string ResponseRejectedHidden =
            "{\"ok\":true,\"events\":[{\"type\":\"word_rejected\",\"player\":1,\"reason\":\"excluded_word_kind\",\"word\":null}],\"timer\":{\"player\":1,\"remaining_ms\":15500,\"limit_ms\":20000}}";

        /// <summary>§5.9 차례가 아닌 입력</summary>
        public const string ResponseNotYourTurn =
            "{\"ok\":true,\"events\":[{\"type\":\"command_ignored\",\"player\":0,\"reason\":\"not_your_turn\"}],\"timer\":{\"player\":1,\"remaining_ms\":15500,\"limit_ms\":20000}}";

        /// <summary>§5.9 시간 초과 → 타격 → 라운드 리셋</summary>
        public const string ResponseTimeoutRoundReset =
            "{\"ok\":true,\"events\":[{\"type\":\"attack_hit\",\"attacker\":0,\"defender\":1,\"hits\":[1,0],\"cause\":\"timeout\"},{\"type\":\"round_reset\",\"round\":2,\"first_player\":1,\"start_word\":\"녹차\",\"next_chars\":[\"차\"]}],\"timer\":{\"player\":1,\"remaining_ms\":20000,\"limit_ms\":20000}}";

        /// <summary>§5.9 '모르겠어요' → 세 번째 타격 → 대결 종료</summary>
        public const string ResponseGaveUpMatchEnded =
            "{\"ok\":true,\"events\":[{\"type\":\"attack_hit\",\"attacker\":0,\"defender\":1,\"hits\":[3,0],\"cause\":\"gave_up\"},{\"type\":\"match_ended\",\"winner\":0,\"reason\":\"hits_reached\",\"hits\":[3,0]}],\"timer\":null}";

        /// <summary>§5.9 대결이 끝난 뒤의 tick</summary>
        public const string ResponseTickAfterEnd = "{\"ok\":true,\"events\":[],\"timer\":null}";

        public static readonly IReadOnlyList<string> AllSection59Responses = new[]
        {
            ResponseMatchStart,
            ResponseTimeOnly,
            ResponseAccepted,
            ResponseRejected,
            ResponseRejectedHidden,
            ResponseNotYourTurn,
            ResponseTimeoutRoundReset,
            ResponseGaveUpMatchEnded,
            ResponseTickAfterEnd,
        };

        // ───────────── §6 오류 응답 ─────────────

        /// <summary>§6 오류 응답 예시</summary>
        public const string Section6Error =
            "{\"ok\":false,\"error\":{\"code\":\"invalid_config\",\"message\":\"hits_to_win must be between 1 and 9\"}}";

        /// <summary>§6.1의 code 목록 전부(문서 순서).</summary>
        public static readonly IReadOnlyList<string> AllErrorCodes = new[]
        {
            "null_pointer",
            "invalid_utf8",
            "invalid_json",
            "invalid_command",
            "invalid_config",
            "no_start_word",
            "dict_open_failed",
            "dict_schema_mismatch",
            "dict_error",
            "engine_poisoned",
            "internal_error",
        };

        /// <summary>code 하나로 오류 응답을 만든다(§6의 모양).</summary>
        public static string ErrorResponse(string code)
        {
            return "{\"ok\":false,\"error\":{\"code\":\"" + code + "\",\"message\":\"test\"}}";
        }

        /// <summary>이벤트 하나를 담은 성공 응답(§3의 모양). 타이머는 null.</summary>
        public static string ResponseWith(string eventJson)
        {
            return "{\"ok\":true,\"events\":[" + eventJson + "],\"timer\":null}";
        }
    }
}
