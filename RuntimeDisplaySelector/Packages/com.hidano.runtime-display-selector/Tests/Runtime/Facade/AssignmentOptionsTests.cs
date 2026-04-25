using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace Hidano.RuntimeDisplaySelector.Tests.Facade
{
    /// <summary>
    /// entry-point-facade tasks.md タスク 2.4 の観測可能な完了条件
    /// 「<c>Default</c> プロパティが期待どおりの値を返し、両 struct が <c>readonly</c> 契約を
    /// 満たすことを検証する」のうち <see cref="AssignmentOptions"/> 側を pin する。
    /// </summary>
    /// <remarks>
    /// Req 7.6 / 9.3 / D-12 / design.md AssignmentOptions Invariants と整合。
    /// </remarks>
    [TestFixture]
    public sealed class AssignmentOptionsTests
    {
        [Test]
        public void Default_ViewportRectIsNull()
        {
            var options = AssignmentOptions.Default;

            Assert.That(options.ViewportRect, Is.Null,
                "Req 7.6: AssignmentOptions.Default.ViewportRect は null (オプション未指定の慣用形)。");
        }

        [Test]
        public void Constructor_WithNull_PreservesNullViewportRect()
        {
            var options = new AssignmentOptions(null);

            Assert.That(options.ViewportRect, Is.Null);
        }

        [Test]
        public void Constructor_WithValue_PreservesViewportRectValue()
        {
            var rect = new Rect(0.1f, 0.2f, 0.3f, 0.4f);

            var options = new AssignmentOptions(rect);

            Assert.That(options.ViewportRect.HasValue, Is.True);
            Assert.That(options.ViewportRect.Value, Is.EqualTo(rect));
        }

        [Test]
        public void IsValueType_AsPublicStruct()
        {
            Assert.That(typeof(AssignmentOptions).IsValueType, Is.True);
            Assert.That(typeof(AssignmentOptions).IsPublic, Is.True);
        }

        [Test]
        public void Type_IsReadonlyStruct()
        {
            // readonly struct は IsInitOnly 相当のフラグを持たないが、コンパイラは
            // System.Runtime.CompilerServices.IsReadOnlyAttribute を型に付与する。
            var attr = typeof(AssignmentOptions)
                .GetCustomAttributes(inherit: false);

            var hasReadOnly = false;
            foreach (var a in attr)
            {
                if (a.GetType().FullName == "System.Runtime.CompilerServices.IsReadOnlyAttribute")
                {
                    hasReadOnly = true;
                    break;
                }
            }

            Assert.That(hasReadOnly, Is.True,
                "design.md: AssignmentOptions は readonly struct として宣言する (構築後不変)。");
        }

        [Test]
        public void Properties_AreReadOnly_NoPublicSetters()
        {
            var props = typeof(AssignmentOptions)
                .GetProperties(BindingFlags.Public | BindingFlags.Instance);

            foreach (var p in props)
            {
                Assert.That(p.GetSetMethod(nonPublic: false), Is.Null,
                    $"プロパティ '{p.Name}' は public setter を持たないこと (readonly 契約)。");
            }
        }

        [Test]
        public void DefaultStruct_ViewportRectIsNull()
        {
            // default(AssignmentOptions) は ViewportRect == null になることを保証
            // (Rect? の既定は null)。
            var options = default(AssignmentOptions);

            Assert.That(options.ViewportRect, Is.Null);
        }
    }
}
