using NUnit.Framework;

namespace Hidano.RuntimeDisplaySelector.Tests.Models
{
    public sealed class ViewportRectValueTests
    {
        [Test]
        public void Constructor_AssignsAllProperties_WithGivenValues()
        {
            var rect = new ViewportRectValue(0.5f, 0.0f, 0.5f, 1.0f);

            Assert.AreEqual(0.5f, rect.X);
            Assert.AreEqual(0.0f, rect.Y);
            Assert.AreEqual(0.5f, rect.Width);
            Assert.AreEqual(1.0f, rect.Height);
        }

        [Test]
        public void Constructor_PreservesArbitraryFloatValues()
        {
            var rect = new ViewportRectValue(0.25f, 0.75f, 0.125f, 0.875f);

            Assert.AreEqual(0.25f, rect.X);
            Assert.AreEqual(0.75f, rect.Y);
            Assert.AreEqual(0.125f, rect.Width);
            Assert.AreEqual(0.875f, rect.Height);
        }

        [Test]
        public void Constructor_AllowsZeroSizedRect()
        {
            var rect = new ViewportRectValue(0.0f, 0.0f, 0.0f, 0.0f);

            Assert.AreEqual(0.0f, rect.X);
            Assert.AreEqual(0.0f, rect.Y);
            Assert.AreEqual(0.0f, rect.Width);
            Assert.AreEqual(0.0f, rect.Height);
        }

        [Test]
        public void Struct_IsReadOnly_EnsuringImmutability()
        {
            var type = typeof(ViewportRectValue);

            Assert.IsTrue(type.IsValueType, "ViewportRectValue must be a struct");

            var isReadOnly = System.Attribute.IsDefined(
                type,
                typeof(System.Runtime.CompilerServices.IsReadOnlyAttribute));
            Assert.IsTrue(isReadOnly, "ViewportRectValue must be declared as a readonly struct");
        }

        [Test]
        public void PublicSurface_DoesNotDependOn_UnityEngineRect()
        {
            var type = typeof(ViewportRectValue);

            foreach (var property in type.GetProperties(
                System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance))
            {
                Assert.AreEqual(
                    typeof(float),
                    property.PropertyType,
                    $"Public property '{property.Name}' must be float to keep ViewportRectValue pure (no UnityEngine.Rect dependency).");
            }

            foreach (var ctor in type.GetConstructors(
                System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance))
            {
                foreach (var parameter in ctor.GetParameters())
                {
                    Assert.AreEqual(
                        typeof(float),
                        parameter.ParameterType,
                        $"Constructor parameter '{parameter.Name}' must be float to keep ViewportRectValue pure (no UnityEngine.Rect dependency).");
                }
            }
        }
    }
}
