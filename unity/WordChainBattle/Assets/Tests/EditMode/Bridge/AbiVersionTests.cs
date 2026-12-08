// §11 "ABI 버전": C#의 기대값이 2인지 (docs/ffi-contract.md §7, ADR-0025 — 1 → 2).
// 라이브러리 쪽 값(wc_abi_version() == 2)은 네이티브가 있어야 하므로 NativeBridgeTests에 있다.
using NUnit.Framework;

namespace WordChainBattle.Bridge.Tests
{
    [TestFixture]
    public sealed class AbiVersionTests
    {
        [Test]
        public void ExpectedAbiVersion_IsTwo()
        {
            Assert.That(WordChainBridge.ExpectedAbiVersion, Is.EqualTo(2u));
        }

        [Test]
        public void Abi2_AddedDeadEndOnFirstMove()
        {
            // ABI 2의 유일한 변경은 reason 값 dead_end_on_first_move(§7 변경 기록). C# 쪽이 그 값을 안다.
            Assert.That(WordChainJson.ToWire(RejectReason.DeadEndOnFirstMove), Is.EqualTo("dead_end_on_first_move"));
        }
    }
}
