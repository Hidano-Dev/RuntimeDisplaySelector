using NUnit.Framework;

namespace Hidano.RuntimeDisplaySelector.Tests.Facade
{
    /// <summary>
    /// entry-point-facade tasks.md タスク 2.1 の観測可能な完了条件
    /// 「<c>default(DuplicateInstanceBehavior) == DestroyNewInstance</c> を検証する」を pin する。
    /// </summary>
    /// <remarks>
    /// 値の追加・削除は破壊的変更であるため、列挙が <c>DestroyNewInstance</c> / <c>ThrowException</c>
    /// の 2 値のみで構成されること、および基底値が <c>DestroyNewInstance = 0</c> / <c>ThrowException = 1</c>
    /// で固定されていることも合わせて検証する (Req 5.2 / 10.5 / 17 Traceability)。
    /// </remarks>
    [TestFixture]
    public sealed class DuplicateInstanceBehaviorTests
    {
        [Test]
        public void Default_IsDestroyNewInstance()
        {
            var defaultValue = default(DuplicateInstanceBehavior);

            Assert.That(defaultValue, Is.EqualTo(DuplicateInstanceBehavior.DestroyNewInstance));
        }

        [Test]
        public void DestroyNewInstance_IsZero()
        {
            Assert.That((int)DuplicateInstanceBehavior.DestroyNewInstance, Is.EqualTo(0));
        }

        [Test]
        public void ThrowException_IsOne()
        {
            Assert.That((int)DuplicateInstanceBehavior.ThrowException, Is.EqualTo(1));
        }

        [Test]
        public void Enum_ContainsExactlyTwoValues()
        {
            var values = System.Enum.GetValues(typeof(DuplicateInstanceBehavior));

            Assert.That(values.Length, Is.EqualTo(2),
                "Req 5.2 / 17 Traceability: DuplicateInstanceBehavior は DestroyNewInstance / ThrowException の 2 値のみ。値追加は破壊的変更として扱う。");
        }

        [Test]
        public void Enum_DefinedNames_AreDestroyNewInstanceAndThrowException()
        {
            var names = System.Enum.GetNames(typeof(DuplicateInstanceBehavior));

            Assert.That(names, Is.EquivalentTo(new[]
            {
                nameof(DuplicateInstanceBehavior.DestroyNewInstance),
                nameof(DuplicateInstanceBehavior.ThrowException),
            }));
        }
    }
}
