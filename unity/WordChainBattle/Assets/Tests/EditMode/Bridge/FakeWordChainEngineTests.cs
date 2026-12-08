// §11 "가짜 엔진": FakeWordChainEngine이 계약 문서의 JSON 예시(§5.9, §6)로 돌아가는지.
// 게임 흐름(화면) 테스트는 unity-client 몫이다. 여기서는 가짜 엔진 자체의 약속만 본다.
using System;
using NUnit.Framework;

namespace WordChainBattle.Bridge.Tests
{
    [TestFixture]
    public sealed class FakeWordChainEngineTests
    {
        [Test]
        public void ImplementsEngineInterface()
        {
            using (var engine = new FakeWordChainEngine())
            {
                Assert.That(engine, Is.InstanceOf<IWordChainEngine>());
            }
        }

        [Test]
        public void Section5_9_Script_IsReplayedInOrder()
        {
            // §5.9의 응답을 대본으로 넣고, 그에 맞는 명령을 차례로 보낸다.
            var engine = new FakeWordChainEngine { AutoAnswerTicks = false };
            engine.EnqueueJson(ContractExamples.ResponseMatchStart)
                .EnqueueJson(ContractExamples.ResponseTimeOnly)
                .EnqueueJson(ContractExamples.ResponseRejected)
                .EnqueueJson(ContractExamples.ResponseAccepted)
                .EnqueueJson(ContractExamples.ResponseNotYourTurn)
                .EnqueueJson(ContractExamples.ResponseRejectedHidden)
                .EnqueueJson(ContractExamples.ResponseTimeoutRoundReset)
                .EnqueueJson(ContractExamples.ResponseGaveUpMatchEnded)
                .EnqueueJson(ContractExamples.ResponseTickAfterEnd);
            Assert.That(engine.Pending, Is.EqualTo(9));

            var start = engine.Apply(new StartMatchCommand(new MatchConfig { Seed = 42 }));
            Assert.That(((MatchStartedEvent)start.Events[0]).StartWord, Is.EqualTo("기차"));
            Assert.That(start.Timer.RemainingMs, Is.EqualTo(20000L));

            var tick = engine.Apply(new TickCommand(8000));
            Assert.That(tick.Events.Count, Is.EqualTo(0));
            Assert.That(tick.Timer.RemainingMs, Is.EqualTo(12000L));

            var rejected = engine.Apply(new SubmitWordCommand(0, "사과"));
            Assert.That(((WordRejectedEvent)rejected.Events[0]).Reason, Is.EqualTo(RejectReason.WrongStartChar));
            Assert.That(rejected.Timer.Player, Is.EqualTo(0));

            var accepted = engine.Apply(new SubmitWordCommand(0, "능력"));
            Assert.That(((WordAcceptedEvent)accepted.Events[0]).NextChars, Is.EqualTo(new[] { "력", "역" }));

            var ignored = engine.Apply(new SubmitWordCommand(0, "역사"));
            Assert.That(((CommandIgnoredEvent)ignored.Events[0]).Reason, Is.EqualTo(IgnoreReason.NotYourTurn));

            var hidden = engine.Apply(new SubmitWordCommand(1, "아무말"));
            Assert.That(((WordRejectedEvent)hidden.Events[0]).Word, Is.Null);

            var timeout = engine.Apply(new TickCommand(15500));
            Assert.That(timeout.Events.Count, Is.EqualTo(2));
            Assert.That(timeout.Events[0], Is.InstanceOf<AttackHitEvent>());
            Assert.That(timeout.Events[1], Is.InstanceOf<RoundResetEvent>());

            var end = engine.Apply(new GiveUpTurnCommand(1));
            Assert.That(end.Events[1], Is.InstanceOf<MatchEndedEvent>());
            Assert.That(end.Timer, Is.Null);

            var after = engine.Apply(new TickCommand(16));
            Assert.That(after.Events.Count, Is.EqualTo(0));
            Assert.That(after.Timer, Is.Null);

            Assert.That(engine.Pending, Is.EqualTo(0));
            Assert.That(engine.Received.Count, Is.EqualTo(9));
        }

        [Test]
        public void Received_RecordsEveryCommandInOrder_IncludingTicks()
        {
            var engine = new FakeWordChainEngine();
            engine.EnqueueJson(ContractExamples.ResponseMatchStart).EnqueueJson(ContractExamples.ResponseRejected);

            var start = new StartMatchCommand(new MatchConfig());
            var tick = new TickCommand(16);
            var submit = new SubmitWordCommand(0, "사과");
            engine.Apply(start);
            engine.Apply(tick);
            engine.Apply(submit);

            Assert.That(engine.Received.Count, Is.EqualTo(3));
            Assert.That(engine.Received[0], Is.SameAs(start));
            Assert.That(engine.Received[1], Is.SameAs(tick));
            Assert.That(engine.Received[2], Is.SameAs(submit));
        }

        [Test]
        public void AutoAnswerTicks_ReturnsNoEventsAndLastTimer_WithoutConsumingScript()
        {
            var engine = new FakeWordChainEngine();
            Assert.That(engine.AutoAnswerTicks, Is.True, "기본값");
            engine.EnqueueJson(ContractExamples.ResponseRejected).EnqueueJson(ContractExamples.ResponseTickAfterEnd);

            engine.Apply(new SubmitWordCommand(0, "사과"));
            var tick = engine.Apply(new TickCommand(16));

            Assert.That(tick.Events.Count, Is.EqualTo(0));
            Assert.That(tick.Timer, Is.Not.Null);
            Assert.That(tick.Timer.Player, Is.EqualTo(0));
            Assert.That(tick.Timer.RemainingMs, Is.EqualTo(9000L));
            Assert.That(engine.Pending, Is.EqualTo(1));
        }

        [Test]
        public void AutoAnswerTicks_BeforeAnyResponse_TimerIsNull()
        {
            var engine = new FakeWordChainEngine();

            var tick = engine.Apply(new TickCommand(16));

            Assert.That(tick.Events.Count, Is.EqualTo(0));
            Assert.That(tick.Timer, Is.Null);
        }

        [Test]
        public void AutoAnswerTicksOff_TickConsumesScript()
        {
            var engine = new FakeWordChainEngine { AutoAnswerTicks = false };
            engine.EnqueueJson(ContractExamples.ResponseTimeoutRoundReset);

            var r = engine.Apply(new TickCommand(20000));

            Assert.That(r.Events[0], Is.InstanceOf<AttackHitEvent>());
            Assert.That(engine.Pending, Is.EqualTo(0));
        }

        [Test]
        public void EnqueueJson_ErrorResponse_ThrowsSameExceptionAsBridge()
        {
            var engine = new FakeWordChainEngine();
            engine.EnqueueJson(ContractExamples.Section6Error);

            var ex = Assert.Throws<WordChainEngineException>(() => engine.Apply(new StartMatchCommand(new MatchConfig())));
            Assert.That(ex.Code, Is.EqualTo("invalid_config"));
        }

        [Test]
        public void EnqueueJson_NoStartWord_ThrowsDedicatedType()
        {
            var engine = new FakeWordChainEngine();
            engine.EnqueueJson(ContractExamples.ErrorResponse("no_start_word"));

            Assert.Throws<NoStartWordException>(() => engine.Apply(new StartMatchCommand(new MatchConfig())));
        }

        [Test]
        public void EnqueueJson_MalformedJson_ThrowsProtocolErrorAtThatTurn()
        {
            var engine = new FakeWordChainEngine();
            engine.EnqueueJson(ContractExamples.ResponseWith("{\"type\":\"turn_failed\"}"));

            Assert.Throws<WordChainProtocolException>(() => engine.Apply(new GiveUpTurnCommand(0)));
        }

        [Test]
        public void EnqueueError_NoStartWord_ThrowsDedicatedType()
        {
            var engine = new FakeWordChainEngine();
            engine.EnqueueError(WordChainErrorCodes.NoStartWord);

            var ex = Assert.Throws<NoStartWordException>(() => engine.Apply(new StartMatchCommand(new MatchConfig())));
            Assert.That(ex.Code, Is.EqualTo("no_start_word"));
        }

        [Test]
        public void EnqueueError_OtherCode_ThrowsEngineException()
        {
            var engine = new FakeWordChainEngine();
            engine.EnqueueError(WordChainErrorCodes.InternalError);

            var ex = Assert.Throws<WordChainEngineException>(() => engine.Apply(new SubmitWordCommand(0, "기차")));
            Assert.That(ex.Code, Is.EqualTo("internal_error"));
            Assert.That(ex.EngineUnusable, Is.True);
        }

        [Test]
        public void Enqueue_ObjectsAndParams_Work()
        {
            var engine = new FakeWordChainEngine();
            var timer = new TurnTimer(1, 7000, 20000);
            var warning = new TimerWarningEvent(1, 5000);
            engine.Enqueue(timer, warning);
            engine.Enqueue(new EngineResponse(null, null));

            var first = engine.Apply(new SubmitWordCommand(1, "기차"));
            var second = engine.Apply(new ForfeitCommand(0));

            Assert.That(first.Events[0], Is.SameAs(warning));
            Assert.That(first.Timer, Is.SameAs(timer));
            Assert.That(second.Events, Is.Not.Null);
            Assert.That(second.Events.Count, Is.EqualTo(0));
            Assert.That(second.Timer, Is.Null);
        }

        [Test]
        public void EmptyScript_ThrowsInvalidOperation()
        {
            var engine = new FakeWordChainEngine();

            Assert.Throws<InvalidOperationException>(() => engine.Apply(new SubmitWordCommand(0, "기차")));
        }

        [Test]
        public void AfterDispose_ApplyThrowsObjectDisposed()
        {
            // IWordChainEngine 문서: 이미 닫은 엔진이면 ObjectDisposedException
            var engine = new FakeWordChainEngine();
            engine.EnqueueJson(ContractExamples.ResponseMatchStart);
            engine.Dispose();

            Assert.That(engine.IsDisposed, Is.True);
            Assert.Throws<ObjectDisposedException>(() => engine.Apply(new StartMatchCommand(new MatchConfig())));
            Assert.DoesNotThrow(() => engine.Dispose(), "여러 번 닫아도 된다");
        }

        [Test]
        public void NullArguments_Throw()
        {
            var engine = new FakeWordChainEngine();

            Assert.Throws<ArgumentNullException>(() => engine.Apply(null));
            Assert.Throws<ArgumentNullException>(() => engine.Enqueue((EngineResponse)null));
            Assert.Throws<ArgumentNullException>(() => engine.EnqueueJson(null));
        }
    }
}
