// 브리지가 올리는 예외와 오류 code (docs/ffi-contract.md §6, §7).
using System;

namespace WordChainBattle.Bridge
{
    /// <summary>
    /// 오류 <c>code</c> 문자열(§6.1). code는 enum으로 강제하지 않는다: 모르는 code는 일반 오류로 다룬다(§2의 예외).
    /// </summary>
    public static class WordChainErrorCodes
    {
        public const string NullPointer = "null_pointer";
        public const string InvalidUtf8 = "invalid_utf8";
        public const string InvalidJson = "invalid_json";
        public const string InvalidCommand = "invalid_command";
        public const string InvalidConfig = "invalid_config";
        public const string NoStartWord = "no_start_word";
        public const string DictOpenFailed = "dict_open_failed";
        public const string DictSchemaMismatch = "dict_schema_mismatch";
        public const string DictError = "dict_error";
        public const string EnginePoisoned = "engine_poisoned";
        public const string InternalError = "internal_error";
    }

    /// <summary>
    /// 엔진이 오류 응답(<c>ok:false</c>)을 돌려줬다. <see cref="Code"/>로 분기한다.
    /// <see cref="Exception.Message"/>는 개발자용이다. <b>아이에게 보여 주지 않는다.</b>
    /// </summary>
    public class WordChainEngineException : Exception
    {
        public WordChainEngineException(string code, string message)
            : base(message ?? string.Empty)
        {
            Code = code ?? string.Empty;
        }

        /// <summary>오류 code(§6.1). 이 버전이 모르는 값일 수 있다.</summary>
        public string Code { get; }

        /// <summary>
        /// 이 엔진을 더 쓸 수 없는가(<c>internal_error</c>, <c>engine_poisoned</c>). 참이면 엔진을 닫고 새로 만든다.
        /// </summary>
        public bool EngineUnusable =>
            Code == WordChainErrorCodes.InternalError || Code == WordChainErrorCodes.EnginePoisoned;
    }

    /// <summary>
    /// 이 설정으로는 시작 단어 후보가 없다(<c>no_start_word</c>). 프로그램 오류가 아니다.
    /// 설정 화면으로 돌아가 금지 설정을 줄이도록 안내한다(§6.1).
    /// </summary>
    public sealed class NoStartWordException : WordChainEngineException
    {
        public NoStartWordException(string message)
            : base(WordChainErrorCodes.NoStartWord, message)
        {
        }
    }

    /// <summary>응답 JSON이 계약과 다르다: 모르는 <c>type</c>·enum 값, 빠진 필드, 형이 다름(§2).</summary>
    public sealed class WordChainProtocolException : Exception
    {
        public WordChainProtocolException(string message)
            : base(message)
        {
        }

        public WordChainProtocolException(string message, Exception inner)
            : base(message, inner)
        {
        }
    }

    /// <summary>
    /// 네이티브 라이브러리를 쓸 수 없다: 찾지 못함, 함수가 없음, ABI 버전이 다름(§7 — 모두 같은 경로로 처리한다).
    /// 엔진을 만들지 않고 오류 화면을 보인다.
    /// </summary>
    public sealed class WordChainLibraryException : Exception
    {
        public WordChainLibraryException(string message, Exception inner = null)
            : base(message, inner)
        {
        }
    }
}
