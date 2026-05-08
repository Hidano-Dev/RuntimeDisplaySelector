using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;

namespace Hidano.RuntimeDisplaySelector.Assignment.Tests.Exceptions
{
    /// <summary>
    /// タスク 2.1 で導入する <see cref="InvalidDisplayIndexException"/> の仕様検証群。
    /// 型構造 (sealed / public / ArgumentException 派生 / 配置名前空間)、
    /// プロパティ <c>SpecifiedIndex</c> / <c>ValidIndexes</c> の読み取り専用契約、
    /// および <see cref="Exception.Message"/> に指定番号と有効集合が含まれることを固定する
    /// (Req 5.3 / 5.4 / 10.2 / 10.4)。
    /// </summary>
    public sealed class InvalidDisplayIndexExceptionTests
    {
        private static Type Target => typeof(InvalidDisplayIndexException);

        // -----------------------------------------------------------------
        // 型構造 (Req 10.4)
        // -----------------------------------------------------------------

        [Test]
        public void Type_IsPublicSealedClass()
        {
            Assert.That(Target.IsClass, Is.True);
            Assert.That(Target.IsPublic, Is.True);
            Assert.That(Target.IsSealed, Is.True);
        }

        [Test]
        public void Type_DerivesFromArgumentException()
        {
            Assert.That(typeof(ArgumentException).IsAssignableFrom(Target), Is.True,
                "InvalidDisplayIndexException must derive from ArgumentException (D-2 / Req 10.2).");
        }

        [Test]
        public void Type_LivesInRuntimeAssembly_AndExpectedNamespace()
        {
            Assert.That(Target.Namespace, Is.EqualTo("Hidano.RuntimeDisplaySelector"),
                "InvalidDisplayIndexException must live under the Hidano.RuntimeDisplaySelector namespace (Req 10.4).");
            Assert.That(Target.Assembly.GetName().Name, Is.EqualTo("Hidano.RuntimeDisplaySelector"),
                "InvalidDisplayIndexException must reside in the Runtime assembly (Req 10.4).");
        }

        // -----------------------------------------------------------------
        // 公開プロパティ
        // -----------------------------------------------------------------

        [Test]
        public void Property_SpecifiedIndex_IsPublicGetterOnlyInt()
        {
            var prop = Target.GetProperty(
                "SpecifiedIndex",
                BindingFlags.Public | BindingFlags.Instance);

            Assert.That(prop, Is.Not.Null, "SpecifiedIndex public getter must be defined.");
            Assert.That(prop.PropertyType, Is.EqualTo(typeof(int)));
            Assert.That(prop.CanRead, Is.True);
            Assert.That(prop.GetSetMethod(nonPublic: false), Is.Null,
                "SpecifiedIndex must not expose a public setter (read-only contract).");
        }

        [Test]
        public void Property_ValidIndexes_IsPublicGetterOnlyReadOnlyList()
        {
            var prop = Target.GetProperty(
                "ValidIndexes",
                BindingFlags.Public | BindingFlags.Instance);

            Assert.That(prop, Is.Not.Null, "ValidIndexes public getter must be defined.");
            Assert.That(prop.PropertyType, Is.EqualTo(typeof(IReadOnlyList<int>)),
                "ValidIndexes must be IReadOnlyList<int> per design.md.");
            Assert.That(prop.CanRead, Is.True);
            Assert.That(prop.GetSetMethod(nonPublic: false), Is.Null,
                "ValidIndexes must not expose a public setter (read-only contract).");
        }

        // -----------------------------------------------------------------
        // コンストラクタ + Message / ValidIndexes
        // -----------------------------------------------------------------

        [Test]
        public void Ctor_TwoArg_PreservesSpecifiedIndex_AndValidIndexes()
        {
            var valid = new[] { 0, 1, 2 };

            var ex = new InvalidDisplayIndexException(3, valid);

            Assert.That(ex.SpecifiedIndex, Is.EqualTo(3));
            Assert.That(ex.ValidIndexes, Is.Not.Null);
            Assert.That(ex.ValidIndexes, Is.EqualTo(valid));
        }

        [Test]
        public void Ctor_TwoArg_Message_ContainsSpecifiedIndex_AndValidSet()
        {
            var ex = new InvalidDisplayIndexException(3, new[] { 0, 1, 2 });

            Assert.That(ex.Message, Does.Contain("3"),
                "Message must include the specified index (Req 5.4).");
            Assert.That(ex.Message, Does.Contain("[0, 1, 2]"),
                "Message must include the formatted valid index set such as '[0, 1, 2]' (Req 5.4).");
        }

        [Test]
        public void Ctor_ThreeArg_PreservesParamName()
        {
            var ex = new InvalidDisplayIndexException(7, new[] { 0, 1 }, "displayIndex");

            Assert.That(ex.ParamName, Is.EqualTo("displayIndex"),
                "Three-arg constructor must forward paramName to ArgumentException base.");
            Assert.That(ex.SpecifiedIndex, Is.EqualTo(7));
            Assert.That(ex.ValidIndexes, Is.EqualTo(new[] { 0, 1 }));
            Assert.That(ex.Message, Does.Contain("7"));
            Assert.That(ex.Message, Does.Contain("[0, 1]"));
        }

        [Test]
        public void Ctor_NullValidIndexes_TreatedAsEmpty_AndDoesNotThrow()
        {
            var ex = new InvalidDisplayIndexException(5, validIndexes: null);

            Assert.That(ex.SpecifiedIndex, Is.EqualTo(5));
            Assert.That(ex.ValidIndexes, Is.Not.Null,
                "ValidIndexes must never expose null; null input is normalized to an empty list.");
            Assert.That(ex.ValidIndexes.Count, Is.EqualTo(0));
            Assert.That(ex.Message, Does.Contain("5"));
            Assert.That(ex.Message, Does.Contain("[]"),
                "Empty valid set must be rendered as '[]' in the message.");
        }

        [Test]
        public void Ctor_EmptyValidIndexes_RendersEmptyBrackets()
        {
            var ex = new InvalidDisplayIndexException(2, Array.Empty<int>());

            Assert.That(ex.ValidIndexes.Count, Is.EqualTo(0));
            Assert.That(ex.Message, Does.Contain("[]"));
        }

        [Test]
        public void Ctor_DefensiveCopy_MutatingSourceDoesNotChangeProperty()
        {
            var source = new List<int> { 0, 1 };

            var ex = new InvalidDisplayIndexException(9, source);

            source.Add(99);
            source[0] = -1;

            Assert.That(ex.ValidIndexes, Is.EqualTo(new[] { 0, 1 }),
                "ValidIndexes must capture an immutable snapshot of the input at construction time.");
        }

        [Test]
        public void Property_ValidIndexes_RuntimeType_IsNotMutableList()
        {
            var ex = new InvalidDisplayIndexException(0, new[] { 0, 1 });

            Assert.That(ex.ValidIndexes, Is.Not.InstanceOf<List<int>>(),
                "Returning a List<int> would expose a mutable backing store via downcast; "
                + "use ReadOnlyCollection<int> or an array-backed wrapper instead.");
        }

        [Test]
        public void Message_FormatExample_MatchesDesignDoc()
        {
            // design.md / requirements.md Req 5.4 のメッセージ例:
            //   "Display index 3 is not valid. Valid indexes: [0, 1, 2]."
            // フレーズ全体を厳密一致では固定しないが、主要トークンが含まれることを観測する。
            var ex = new InvalidDisplayIndexException(3, new[] { 0, 1, 2 });

            Assert.That(ex.Message, Does.Contain("3"));
            Assert.That(ex.Message, Does.Contain("[0, 1, 2]"));
            Assert.That(ex.Message.ToLowerInvariant(), Does.Contain("display index"),
                "Message must call out the failing concept ('display index') for log readability.");
        }
    }
}
