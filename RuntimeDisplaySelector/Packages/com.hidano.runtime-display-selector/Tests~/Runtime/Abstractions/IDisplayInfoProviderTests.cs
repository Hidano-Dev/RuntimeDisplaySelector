using System.Collections.Generic;
using NUnit.Framework;

namespace Hidano.RuntimeDisplaySelector.Tests.Abstractions
{
    public sealed class IDisplayInfoProviderTests
    {
        [Test]
        public void GetDisplays_ReturnsReadOnlyListOfDisplayInfo()
        {
            IDisplayInfoProvider provider = new StubDisplayInfoProvider(
                new DisplayInfo(0, "Primary", 1920, 1080),
                new DisplayInfo(1, "Secondary", 2560, 1440));

            IReadOnlyList<DisplayInfo> displays = provider.GetDisplays();

            Assert.IsInstanceOf<IReadOnlyList<DisplayInfo>>(displays);
            Assert.AreEqual(2, displays.Count);
        }

        [Test]
        public void GetDisplays_ListIndexMatchesDisplayInfoIndex()
        {
            IDisplayInfoProvider provider = new StubDisplayInfoProvider(
                new DisplayInfo(0, "A", 1920, 1080),
                new DisplayInfo(1, "B", 2560, 1440),
                new DisplayInfo(2, "C", 3840, 2160));

            var displays = provider.GetDisplays();

            for (var i = 0; i < displays.Count; i++)
            {
                Assert.AreEqual(i, displays[i].Index,
                    $"DisplayInfo.Index at list position {i} must equal {i}.");
            }
        }

        [Test]
        public void GetDisplays_NeverReturnsNull_EvenWhenEmpty()
        {
            IDisplayInfoProvider provider = new StubDisplayInfoProvider();

            var displays = provider.GetDisplays();

            Assert.IsNotNull(displays);
            Assert.AreEqual(0, displays.Count);
        }

        [Test]
        public void GetDisplays_ReturnsLatestSnapshot_OnEachInvocation()
        {
            var provider = new StubDisplayInfoProvider(
                new DisplayInfo(0, "Primary", 1920, 1080));

            var first = provider.GetDisplays();
            Assert.AreEqual(1, first.Count);

            provider.SetDisplays(
                new DisplayInfo(0, "Primary", 1920, 1080),
                new DisplayInfo(1, "Secondary", 2560, 1440));

            var second = provider.GetDisplays();
            Assert.AreEqual(2, second.Count);
            Assert.AreEqual("Secondary", second[1].Name);
        }

        [Test]
        public void Interface_DefinedInExpectedNamespace_AndExposesOnlyGetDisplays()
        {
            var type = typeof(IDisplayInfoProvider);

            Assert.IsTrue(type.IsInterface, "IDisplayInfoProvider must be an interface");
            Assert.AreEqual("Hidano.RuntimeDisplaySelector", type.Namespace);

            var methods = type.GetMethods();
            Assert.AreEqual(1, methods.Length,
                "IDisplayInfoProvider must expose exactly one method (GetDisplays).");
            Assert.AreEqual("GetDisplays", methods[0].Name);
            Assert.AreEqual(typeof(IReadOnlyList<DisplayInfo>), methods[0].ReturnType);
            Assert.AreEqual(0, methods[0].GetParameters().Length);
        }

        [Test]
        public void Interface_DoesNotInheritFromUnityLifecycleTypes()
        {
            var type = typeof(IDisplayInfoProvider);
            var assemblyName = type.Assembly.GetName().Name;

            Assert.AreEqual("Hidano.RuntimeDisplaySelector", assemblyName,
                "IDisplayInfoProvider must live in the Runtime assembly.");
            Assert.IsFalse(typeof(UnityEngine.MonoBehaviour).IsAssignableFrom(type));
            Assert.IsFalse(typeof(UnityEngine.ScriptableObject).IsAssignableFrom(type));
        }

        private sealed class StubDisplayInfoProvider : IDisplayInfoProvider
        {
            private DisplayInfo[] _displays;

            public StubDisplayInfoProvider(params DisplayInfo[] displays)
            {
                _displays = displays ?? System.Array.Empty<DisplayInfo>();
            }

            public void SetDisplays(params DisplayInfo[] displays)
            {
                _displays = displays ?? System.Array.Empty<DisplayInfo>();
            }

            public IReadOnlyList<DisplayInfo> GetDisplays() => _displays;
        }
    }
}
