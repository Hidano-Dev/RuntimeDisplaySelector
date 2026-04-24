using NUnit.Framework;

namespace Hidano.RuntimeDisplaySelector.Tests.Models
{
    public sealed class DisplayInfoTests
    {
        [Test]
        public void Constructor_AssignsAllProperties_WithGivenValues()
        {
            var info = new DisplayInfo(index: 0, name: "Primary", width: 1920, height: 1080);

            Assert.AreEqual(0, info.Index);
            Assert.AreEqual("Primary", info.Name);
            Assert.AreEqual(1920, info.Width);
            Assert.AreEqual(1080, info.Height);
        }

        [Test]
        public void Constructor_NormalizesNullName_ToEmptyString()
        {
            var info = new DisplayInfo(index: 1, name: null, width: 800, height: 600);

            Assert.IsNotNull(info.Name);
            Assert.AreEqual(string.Empty, info.Name);
        }

        [Test]
        public void Constructor_KeepsEmptyName_AsEmptyString()
        {
            var info = new DisplayInfo(index: 2, name: string.Empty, width: 100, height: 100);

            Assert.AreEqual(string.Empty, info.Name);
        }

        [Test]
        public void Constructor_PreservesNonZeroIndex()
        {
            var info = new DisplayInfo(index: 5, name: "Secondary", width: 2560, height: 1440);

            Assert.AreEqual(5, info.Index);
            Assert.AreEqual("Secondary", info.Name);
            Assert.AreEqual(2560, info.Width);
            Assert.AreEqual(1440, info.Height);
        }

        [Test]
        public void Struct_IsReadOnly_EnsuringImmutability()
        {
            var type = typeof(DisplayInfo);

            Assert.IsTrue(type.IsValueType, "DisplayInfo must be a struct");

            var isReadOnly = System.Attribute.IsDefined(
                type,
                typeof(System.Runtime.CompilerServices.IsReadOnlyAttribute));
            Assert.IsTrue(isReadOnly, "DisplayInfo must be declared as a readonly struct");
        }
    }
}
