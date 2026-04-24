using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Hidano.RuntimeDisplaySelector.Tests.Abstractions
{
    public sealed class ISpoutSenderStoreTests
    {
        private readonly List<Object> _createdObjects = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (var obj in _createdObjects)
            {
                if (obj != null)
                {
                    Object.DestroyImmediate(obj);
                }
            }

            _createdObjects.Clear();
        }

        [Test]
        public void AssignCamera_ThenContains_ReturnsTrue()
        {
            ISpoutSenderStore store = new StubSpoutSenderStore();
            var camera = CreateCamera();

            store.AssignCamera(0, "RuntimeDisplaySelector_Display_0", camera);

            Assert.IsTrue(store.Contains(0));
        }

        [Test]
        public void AssignRenderTexture_ThenContains_ReturnsTrue()
        {
            ISpoutSenderStore store = new StubSpoutSenderStore();
            var texture = CreateRenderTexture();

            store.AssignRenderTexture(1, "RuntimeDisplaySelector_Display_1", texture);

            Assert.IsTrue(store.Contains(1));
        }

        [Test]
        public void Release_AfterAssign_ContainsReturnsFalse()
        {
            ISpoutSenderStore store = new StubSpoutSenderStore();
            var camera = CreateCamera();
            store.AssignCamera(2, "sender-2", camera);
            Assume.That(store.Contains(2));

            store.Release(2);

            Assert.IsFalse(store.Contains(2));
        }

        [Test]
        public void Release_ForUnknownDisplayIndex_IsNoOp_AndDoesNotThrow()
        {
            ISpoutSenderStore store = new StubSpoutSenderStore();

            Assert.DoesNotThrow(() => store.Release(99));
            Assert.IsFalse(store.Contains(99));
        }

        [Test]
        public void ReleaseAll_ReleasesEveryAssignment()
        {
            ISpoutSenderStore store = new StubSpoutSenderStore();
            var camera = CreateCamera();
            var texture = CreateRenderTexture();
            store.AssignCamera(0, "s0", camera);
            store.AssignRenderTexture(1, "s1", texture);
            store.AssignCamera(2, "s2", camera);
            Assume.That(store.Contains(0) && store.Contains(1) && store.Contains(2));

            store.ReleaseAll();

            Assert.IsFalse(store.Contains(0));
            Assert.IsFalse(store.Contains(1));
            Assert.IsFalse(store.Contains(2));
        }

        [Test]
        public void ReassignCamera_ReplacesExistingEntry_AndKeepsContainsTrue()
        {
            ISpoutSenderStore store = new StubSpoutSenderStore();
            var cameraA = CreateCamera();
            var cameraB = CreateCamera();
            store.AssignCamera(0, "sender-a", cameraA);

            store.AssignCamera(0, "sender-b", cameraB);

            Assert.IsTrue(store.Contains(0));
        }

        [Test]
        public void Interface_DefinedInExpectedNamespace_AndExposesExpectedMembers()
        {
            var type = typeof(ISpoutSenderStore);

            Assert.IsTrue(type.IsInterface, "ISpoutSenderStore must be an interface.");
            Assert.AreEqual("Hidano.RuntimeDisplaySelector", type.Namespace);

            var methodNames = type.GetMethods().Select(m => m.Name).ToArray();
            CollectionAssert.AreEquivalent(
                new[] { "AssignCamera", "AssignRenderTexture", "Release", "ReleaseAll", "Contains" },
                methodNames);
        }

        [Test]
        public void Interface_PublicSurface_DoesNotLeakKlakSpoutTypes()
        {
            var type = typeof(ISpoutSenderStore);

            foreach (var method in type.GetMethods())
            {
                AssertNotKlakSpout(method.ReturnType, $"{method.Name} return type");
                foreach (var parameter in method.GetParameters())
                {
                    AssertNotKlakSpout(parameter.ParameterType, $"{method.Name}.{parameter.Name}");
                }
            }
        }

        [Test]
        public void Interface_LivesInRuntimeAssembly_AndIsNotAUnityLifecycleType()
        {
            var type = typeof(ISpoutSenderStore);
            var assemblyName = type.Assembly.GetName().Name;

            Assert.AreEqual("Hidano.RuntimeDisplaySelector", assemblyName,
                "ISpoutSenderStore must live in the Runtime assembly.");
            Assert.IsFalse(typeof(MonoBehaviour).IsAssignableFrom(type));
            Assert.IsFalse(typeof(ScriptableObject).IsAssignableFrom(type));
        }

        private static void AssertNotKlakSpout(System.Type type, string context)
        {
            if (type == null) return;

            var fullName = type.FullName ?? string.Empty;
            var namespaceName = type.Namespace ?? string.Empty;
            Assert.IsFalse(namespaceName.StartsWith("Klak"),
                $"{context} must not reference Klak.* namespace. Actual: {fullName}");
            Assert.IsFalse(fullName.Contains("Klak.Spout"),
                $"{context} must not reference Klak.Spout types. Actual: {fullName}");
        }

        private Camera CreateCamera()
        {
            var go = new GameObject("TestCamera");
            _createdObjects.Add(go);
            var camera = go.AddComponent<Camera>();
            return camera;
        }

        private RenderTexture CreateRenderTexture()
        {
            var texture = new RenderTexture(64, 64, 0);
            _createdObjects.Add(texture);
            return texture;
        }

        private sealed class StubSpoutSenderStore : ISpoutSenderStore
        {
            private readonly Dictionary<int, string> _senders = new Dictionary<int, string>();

            public void AssignCamera(int displayIndex, string senderName, Camera camera)
            {
                _senders[displayIndex] = senderName;
            }

            public void AssignRenderTexture(int displayIndex, string senderName, RenderTexture texture)
            {
                _senders[displayIndex] = senderName;
            }

            public void Release(int displayIndex)
            {
                _senders.Remove(displayIndex);
            }

            public void ReleaseAll()
            {
                _senders.Clear();
            }

            public bool Contains(int displayIndex) => _senders.ContainsKey(displayIndex);
        }
    }
}
