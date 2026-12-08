// §11 "C# 읽기"의 오류 부분: docs/ffi-contract.md §3·§6의 오류 응답, §6.1의 code 목록, 모르는 code.
// 테스트는 code만 비교한다(§6: message 문구는 계약이 아니다).
using NUnit.Framework;

namespace WordChainBattle.Bridge.Tests
{
    [TestFixture]
    public sealed class ErrorResponseTests
    {
        [Test]
        public void Section3_ErrorExample_ThrowsEngineExceptionWithCode()
        {
            var ex = Assert.Throws<WordChainEngineException>(
                () => WordChainJson.ParseResponse(ContractExamples.Section3Error));

            Assert.That(ex.Code, Is.EqualTo("invalid_command"));
            Assert.That(ex, Is.Not.InstanceOf<NoStartWordException>());
            Assert.That(ex.EngineUnusable, Is.False);
        }

        [Test]
        public void Section6_ErrorExample_ThrowsEngineExceptionWithCode()
        {
            var ex = Assert.Throws<WordChainEngineException>(
                () => WordChainJson.ParseResponse(ContractExamples.Section6Error));

            Assert.That(ex.Code, Is.EqualTo("invalid_config"));
        }

        [Test]
        public void Section6_ParseError_ReturnsWithoutThrowing()
        {
            // wc_engine_new의 *out_error에 쓰는 경로
            var ex = WordChainJson.ParseError(ContractExamples.Section6Error);

            Assert.That(ex, Is.Not.Null);
            Assert.That(ex.Code, Is.EqualTo("invalid_config"));
        }

        [Test]
        public void ParseError_OnSuccessResponse_IsProtocolError()
        {
            Assert.Throws<WordChainProtocolException>(
                () => WordChainJson.ParseError(ContractExamples.ResponseTickAfterEnd));
        }

        [Test]
        public void Section6_1_HasElevenCodes()
        {
            Assert.That(ContractExamples.AllErrorCodes.Count, Is.EqualTo(11));
        }

        [TestCase("null_pointer")]
        [TestCase("invalid_utf8")]
        [TestCase("invalid_json")]
        [TestCase("invalid_command")]
        [TestCase("invalid_config")]
        [TestCase("dict_open_failed")]
        [TestCase("dict_schema_mismatch")]
        [TestCase("dict_error")]
        [TestCase("engine_poisoned")]
        [TestCase("internal_error")]
        public void Section6_1_OrdinaryCodes_AreEngineExceptions(string code)
        {
            var ex = Assert.Throws<WordChainEngineException>(
                () => WordChainJson.ParseResponse(ContractExamples.ErrorResponse(code)));

            Assert.That(ex.Code, Is.EqualTo(code));
            Assert.That(ex, Is.Not.InstanceOf<NoStartWordException>());
        }

        [Test]
        public void Section6_1_NoStartWord_HasDedicatedExceptionType()
        {
            // §3.1: no_start_word만은 프로그램 오류가 아니므로 전용 형으로 구분한다
            var ex = Assert.Throws<NoStartWordException>(
                () => WordChainJson.ParseResponse(ContractExamples.ErrorResponse("no_start_word")));

            Assert.That(ex.Code, Is.EqualTo("no_start_word"));
            Assert.That(ex, Is.InstanceOf<WordChainEngineException>());
            Assert.That(ex.EngineUnusable, Is.False);
        }

        [TestCase("internal_error", true)]
        [TestCase("engine_poisoned", true)]
        [TestCase("dict_error", false)]
        [TestCase("invalid_command", false)]
        [TestCase("no_start_word", false)]
        public void EngineUnusable_OnlyForInternalErrorAndPoisoned(string code, bool unusable)
        {
            // §6.1 표: internal_error·engine_poisoned → "엔진을 닫고 새로 만든다"
            var ex = WordChainJson.ParseError(ContractExamples.ErrorResponse(code));

            Assert.That(ex.EngineUnusable, Is.EqualTo(unusable));
        }

        [Test]
        public void UnknownCode_IsGeneralEngineError_NotProtocolError()
        {
            // §2·§6·§7: 모르는 code는 일반 오류로 다룬다(오류 code 추가는 ABI를 올리지 않는다)
            var ex = Assert.Throws<WordChainEngineException>(
                () => WordChainJson.ParseResponse(ContractExamples.ErrorResponse("brand_new_code_from_future")));

            Assert.That(ex.Code, Is.EqualTo("brand_new_code_from_future"));
            Assert.That(ex, Is.Not.InstanceOf<NoStartWordException>());
            Assert.That(ex.EngineUnusable, Is.False);
        }

        [Test]
        public void ErrorCodeConstants_MatchSection6_1()
        {
            Assert.That(
                new[]
                {
                    WordChainErrorCodes.NullPointer,
                    WordChainErrorCodes.InvalidUtf8,
                    WordChainErrorCodes.InvalidJson,
                    WordChainErrorCodes.InvalidCommand,
                    WordChainErrorCodes.InvalidConfig,
                    WordChainErrorCodes.NoStartWord,
                    WordChainErrorCodes.DictOpenFailed,
                    WordChainErrorCodes.DictSchemaMismatch,
                    WordChainErrorCodes.DictError,
                    WordChainErrorCodes.EnginePoisoned,
                    WordChainErrorCodes.InternalError,
                },
                Is.EqualTo(ContractExamples.AllErrorCodes));
        }

        [TestCase("{\"ok\":false}", TestName = "Error_missing_error_object")]
        [TestCase("{\"ok\":false,\"error\":{\"message\":\"x\"}}", TestName = "Error_missing_code")]
        [TestCase("{\"ok\":false,\"error\":{\"code\":\"dict_error\"}}", TestName = "Error_missing_message")]
        [TestCase("{\"ok\":false,\"error\":{\"code\":3,\"message\":\"x\"}}", TestName = "Error_code_not_string")]
        [TestCase("{\"ok\":false,\"error\":\"dict_error\"}", TestName = "Error_not_object")]
        public void MalformedErrorResponse_IsProtocolError(string json)
        {
            Assert.Throws<WordChainProtocolException>(() => WordChainJson.ParseResponse(json));
        }

        [Test]
        public void ErrorMessage_IsKeptForDevelopersOnly()
        {
            // message는 개발자용(§6). 값을 그대로 옮기는지만 본다(문구 자체는 계약이 아니다).
            var ex = WordChainJson.ParseError(ContractExamples.Section6Error);

            Assert.That(ex.Message, Is.EqualTo("hits_to_win must be between 1 and 9"));
        }
    }
}
