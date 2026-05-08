using NUnit.Framework;

namespace Hidano.RuntimeDisplaySelector.Tests.Facade
{
    /// <summary>
    /// entry-point-facade tasks.md タスク 2.2 の観測可能な完了条件
    /// 「3 値がすべて列挙できることと、既定値が <c>None (=0)</c> であることを検証する」を pin する。
    /// </summary>
    /// <remarks>
    /// Prefab メタ上の既定値は <c>AfterStart</c> であり (Req 10.4 / D-9)、本テストの対象外。
    /// 値の追加・削除は破壊的変更であるため、列挙が <c>None</c> / <c>AfterAwake</c> / <c>AfterStart</c>
    /// の 3 値のみで構成されること、および基底値が <c>None = 0</c> / <c>AfterAwake = 1</c> /
    /// <c>AfterStart = 2</c> で固定されていることも合わせて検証する (Req 6.1 / 6.7 / 17 Traceability)。
    /// </remarks>
    [TestFixture]
    public sealed class AutoRestoreTimingTests
    {
        [Test]
        public void Default_IsNone()
        {
            var defaultValue = default(AutoRestoreTiming);

            Assert.That(defaultValue, Is.EqualTo(AutoRestoreTiming.None));
        }

        [Test]
        public void None_IsZero()
        {
            Assert.That((int)AutoRestoreTiming.None, Is.EqualTo(0));
        }

        [Test]
        public void AfterAwake_IsOne()
        {
            Assert.That((int)AutoRestoreTiming.AfterAwake, Is.EqualTo(1));
        }

        [Test]
        public void AfterStart_IsTwo()
        {
            Assert.That((int)AutoRestoreTiming.AfterStart, Is.EqualTo(2));
        }

        [Test]
        public void Enum_ContainsExactlyThreeValues()
        {
            var values = System.Enum.GetValues(typeof(AutoRestoreTiming));

            Assert.That(values.Length, Is.EqualTo(3),
                "Req 6.1 / 17 Traceability: AutoRestoreTiming は None / AfterAwake / AfterStart の 3 値のみ。値追加は破壊的変更として扱う。");
        }

        [Test]
        public void Enum_DefinedNames_AreNoneAndAfterAwakeAndAfterStart()
        {
            var names = System.Enum.GetNames(typeof(AutoRestoreTiming));

            Assert.That(names, Is.EquivalentTo(new[]
            {
                nameof(AutoRestoreTiming.None),
                nameof(AutoRestoreTiming.AfterAwake),
                nameof(AutoRestoreTiming.AfterStart),
            }));
        }
    }
}
