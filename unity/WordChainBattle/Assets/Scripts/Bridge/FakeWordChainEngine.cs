// 테스트용 가짜 엔진 (docs/ffi-contract.md §11 "가짜 엔진").
// 네이티브 라이브러리 없이 화면·흐름을 EditMode에서 시험할 수 있게 한다.
// 판정을 흉내 내지 않는다: 미리 넣어 둔 응답을 순서대로 돌려줄 뿐이다.
using System;
using System.Collections.Generic;

namespace WordChainBattle.Bridge
{
    /// <summary>
    /// 스크립트화된 응답을 돌려주는 <see cref="IWordChainEngine"/>.
    /// </summary>
    /// <example>
    /// <code>
    /// var engine = new FakeWordChainEngine();
    /// engine.EnqueueJson("{\"ok\":true,\"events\":[{\"type\":\"match_started\",\"first_player\":0,\"start_word\":\"기차\",\"next_chars\":[\"차\"],\"hits_to_win\":3}],\"timer\":{\"player\":0,\"remaining_ms\":20000,\"limit_ms\":20000}}");
    /// var response = engine.Apply(new StartMatchCommand(new MatchConfig { Seed = 42 }));
    /// </code>
    /// </example>
    public sealed class FakeWordChainEngine : IWordChainEngine
    {
        private readonly Queue<Func<EngineResponse>> _script = new Queue<Func<EngineResponse>>();
        private readonly List<WordChainCommand> _received = new List<WordChainCommand>();
        private TurnTimer _lastTimer;

        /// <summary>받은 명령 전부, 받은 순서대로(tick 포함).</summary>
        public IReadOnlyList<WordChainCommand> Received => _received;

        /// <summary>아직 돌려주지 않은 응답 수.</summary>
        public int Pending => _script.Count;

        public bool IsDisposed { get; private set; }

        /// <summary>
        /// 참이면 <see cref="TickCommand"/>는 대본을 쓰지 않고 "이벤트 없음 + 마지막 타이머"로 답한다(기본값).
        /// 매 프레임 오는 tick마다 응답을 넣어 둘 필요가 없게 한다. tick의 결과를 시험하려면 거짓으로 둔다.
        /// </summary>
        public bool AutoAnswerTicks { get; set; } = true;

        /// <summary>다음 명령에 돌려줄 응답을 넣는다.</summary>
        public FakeWordChainEngine Enqueue(EngineResponse response)
        {
            if (response == null)
            {
                throw new ArgumentNullException(nameof(response));
            }

            _script.Enqueue(() => response);
            return this;
        }

        /// <summary>이벤트와 타이머로 응답을 넣는다.</summary>
        public FakeWordChainEngine Enqueue(TurnTimer timer, params WordChainEvent[] events)
        {
            return Enqueue(new EngineResponse(events, timer));
        }

        /// <summary>
        /// 계약 문서의 응답 JSON(§3, §5.9, §6)을 그대로 넣는다. 실제 브리지와 같은 코드로 읽으므로,
        /// <c>ok:false</c>면 그 차례에 같은 예외가 난다.
        /// </summary>
        public FakeWordChainEngine EnqueueJson(string responseJson)
        {
            if (responseJson == null)
            {
                throw new ArgumentNullException(nameof(responseJson));
            }

            _script.Enqueue(() => WordChainJson.ParseResponse(responseJson));
            return this;
        }

        /// <summary>다음 명령에서 오류 응답(§6)을 받은 것처럼 예외를 올린다.</summary>
        public FakeWordChainEngine EnqueueError(string code, string message = "fake error")
        {
            _script.Enqueue(() =>
            {
                if (code == WordChainErrorCodes.NoStartWord)
                {
                    throw new NoStartWordException(message);
                }

                throw new WordChainEngineException(code, message);
            });
            return this;
        }

        /// <inheritdoc />
        public EngineResponse Apply(WordChainCommand command)
        {
            if (IsDisposed)
            {
                throw new ObjectDisposedException(nameof(FakeWordChainEngine));
            }

            if (command == null)
            {
                throw new ArgumentNullException(nameof(command));
            }

            _received.Add(command);

            if (command is TickCommand && AutoAnswerTicks)
            {
                return new EngineResponse(null, _lastTimer);
            }

            if (_script.Count == 0)
            {
                throw new InvalidOperationException(
                    "FakeWordChainEngine has no scripted response left for command type " + command.Type);
            }

            var response = _script.Dequeue().Invoke();
            _lastTimer = response.Timer;
            return response;
        }

        public void Dispose()
        {
            IsDisposed = true;
        }
    }
}
