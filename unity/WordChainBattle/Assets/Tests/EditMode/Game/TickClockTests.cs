// TickClock: 프레임 시간 → tick의 elapsed_ms (ffi-contract §4.4 "Unity가 지킬 것" 1·3·4).
using System;
using NUnit.Framework;

namespace WordChainBattle.Game.Tests
{
    [TestFixture]
    public sealed class TickClockTests
    {
        [Test]
        public void WholeMilliseconds_AreReturnedAsIs()
        {
            var clock = new TickClock();

            Assert.That(clock.Consume(0.1f), Is.EqualTo(100u));
            Assert.That(clock.Consume(0.25f), Is.EqualTo(250u));
        }

        [Test]
        public void Remainder_IsCarriedNotDropped()
        {
            // §4.4의 1: 밀리초 미만의 나머지는 다음 tick으로 넘긴다.
            var clock = new TickClock();

            Assert.That(clock.Consume(0.0004f), Is.EqualTo(0u));
            Assert.That(clock.Consume(0.0004f), Is.EqualTo(0u));
            Assert.That(clock.Consume(0.0004f), Is.EqualTo(1u));
        }

        [Test]
        public void LongRun_At60Fps_LosesLessThanOneMillisecond()
        {
            var clock = new TickClock();
            var frame = 1f / 60f;
            long sent = 0;
            double real = 0;
            for (var i = 0; i < 60 * 60; i++)
            {
                sent += clock.Consume(frame);
                real += frame * 1000.0;
            }

            Assert.That(real - sent, Is.GreaterThan(-1e-6), "실제보다 많이 보내지 않는다");
            Assert.That(real - sent, Is.LessThan(1.0), "1분 동안 1ms 넘게 잃지 않는다");
        }

        [Test]
        public void FrameOver250ms_IsCappedAt250()
        {
            var clock = new TickClock();

            Assert.That(clock.Consume(0.2501f), Is.EqualTo(250u));
            Assert.That(clock.Consume(10f), Is.EqualTo(250u));
            Assert.That(clock.Consume(float.MaxValue), Is.EqualTo(250u));
            Assert.That(clock.Consume(float.PositiveInfinity), Is.EqualTo(250u));
        }

        [Test]
        public void FrameExactly250ms_IsNotCut()
        {
            var clock = new TickClock();

            Assert.That(clock.Consume(0.25f), Is.EqualTo(250u));
            Assert.That(TickClock.MaxFrameMs, Is.EqualTo(250.0), "ffi-contract §13의 6 추천안");
        }

        [Test]
        public void CappedFrame_DoesNotCarryTheCutPartForward()
        {
            var clock = new TickClock();
            clock.Consume(5f);
            var fresh = new TickClock();

            // 0.01f는 float로 9.9999998ms라서 값 자체보다 "새 시계와 같은가"로 본다.
            for (var i = 0; i < 5; i++)
            {
                Assert.That(clock.Consume(0.01f), Is.EqualTo(fresh.Consume(0.01f)), "깎은 시간은 아이의 턴에서 나중에라도 빼지 않는다");
            }
        }

        [TestCase(0f)]
        [TestCase(-0.016f)]
        [TestCase(-1000f)]
        [TestCase(float.NaN)]
        [TestCase(float.NegativeInfinity)]
        public void ZeroNegativeOrNaN_ReturnsZeroAndKeepsCarry(float delta)
        {
            var clock = new TickClock();
            clock.Consume(0.0006f);

            Assert.That(clock.Consume(delta), Is.EqualTo(0u));
            Assert.That(clock.Consume(0.0006f), Is.EqualTo(1u), "이상한 프레임이 쌓인 나머지를 줄이지 않는다");
        }

        [Test]
        public void DropNextFrame_DropsExactlyOneFrame()
        {
            // §4.4의 4: 앱이 돌아온 뒤 첫 프레임의 경과 시간은 버린다.
            var clock = new TickClock();
            clock.DropNextFrame();

            Assert.That(clock.Consume(0.2f), Is.EqualTo(0u));
            Assert.That(clock.Consume(0.2f), Is.EqualTo(200u));
        }

        [Test]
        public void Reset_ClearsCarryAndPendingDrop()
        {
            var clock = new TickClock();
            clock.Consume(0.0009f);
            clock.DropNextFrame();

            clock.Reset();

            Assert.That(clock.Consume(0.0005f), Is.EqualTo(0u));
            Assert.That(clock.Consume(0.1f), Is.EqualTo(100u));
        }

        [Test]
        public void ReturnTypeCannotBeNegative()
        {
            // §4.4: elapsed_ms는 0 ~ 2^32−1. 음수를 보낼 수 있는 형이면 안 된다.
            var method = typeof(TickClock).GetMethod(nameof(TickClock.Consume));
            Assert.That(method.ReturnType, Is.EqualTo(typeof(uint)));
            Assert.That(typeof(WordChainBattle.Bridge.TickCommand).GetProperty("ElapsedMs").PropertyType, Is.EqualTo(typeof(uint)));
        }

        [Test]
        public void ClockHasNoNotionOfTurnLimitOrTimeout()
        {
            // architecture.md §6.4: 20초도, 시간 초과 판정도 Unity가 갖지 않는다.
            foreach (var field in typeof(TickClock).GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic
                         | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Instance))
            {
                if (field.IsLiteral)
                {
                    var value = Convert.ToDouble(field.GetRawConstantValue());
                    Assert.That(value, Is.Not.EqualTo(20000.0).And.Not.EqualTo(20.0), field.Name);
                }
            }
        }
    }
}
