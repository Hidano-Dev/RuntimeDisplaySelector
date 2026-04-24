using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Hidano.RuntimeDisplaySelector.Tests.Abstractions
{
    public sealed class IAssignmentStoreTests
    {
        [Test]
        public void Save_ThenLoad_WithNullPath_RoundTripsSameRecords()
        {
            IAssignmentStore store = new InMemoryAssignmentStore();
            var records = new List<AssignmentRecord>
            {
                new AssignmentRecord("Root/Rig/MainCamera", 0, null, null),
                new AssignmentRecord(
                    "Root/Rig/SubCamera",
                    0,
                    new ViewportRectValue(0.5f, 0f, 0.5f, 1f),
                    "MyApp_Display_0_Sub"),
                new AssignmentRecord("Root/Rig/SecondaryCamera", 1, null, null),
            };

            store.Save(records, null);

            var loaded = store.Load(null);

            Assert.AreEqual(records.Count, loaded.Count);
            for (var i = 0; i < records.Count; i++)
            {
                Assert.AreEqual(records[i].CameraPath, loaded[i].CameraPath);
                Assert.AreEqual(records[i].DisplayIndex, loaded[i].DisplayIndex);
                Assert.AreEqual(records[i].ViewportRect.HasValue, loaded[i].ViewportRect.HasValue);
                if (records[i].ViewportRect.HasValue)
                {
                    Assert.AreEqual(records[i].ViewportRect.Value.X, loaded[i].ViewportRect.Value.X);
                    Assert.AreEqual(records[i].ViewportRect.Value.Y, loaded[i].ViewportRect.Value.Y);
                    Assert.AreEqual(records[i].ViewportRect.Value.Width, loaded[i].ViewportRect.Value.Width);
                    Assert.AreEqual(records[i].ViewportRect.Value.Height, loaded[i].ViewportRect.Value.Height);
                }
                Assert.AreEqual(records[i].SenderName, loaded[i].SenderName);
            }
        }

        [Test]
        public void Load_ForUnknownPath_ReturnsEmptyList_AndDoesNotThrow()
        {
            IAssignmentStore store = new InMemoryAssignmentStore();

            IReadOnlyList<AssignmentRecord> loaded = null;
            Assert.DoesNotThrow(() => loaded = store.Load("path/that/does/not/exist.json"));

            Assert.IsNotNull(loaded,
                "Load must never return null; failure is communicated via an empty list.");
            Assert.AreEqual(0, loaded.Count);
        }

        [Test]
        public void Save_EmptyList_ThenLoad_ReturnsEmptyList()
        {
            IAssignmentStore store = new InMemoryAssignmentStore();
            const string path = "persistent/assignments.json";

            store.Save(new List<AssignmentRecord>(), path);

            var loaded = store.Load(path);

            Assert.IsNotNull(loaded);
            Assert.AreEqual(0, loaded.Count);
        }

        [Test]
        public void Load_WithNullPath_OnFreshStore_ReturnsEmptyList_AndDoesNotThrow()
        {
            IAssignmentStore store = new InMemoryAssignmentStore();

            IReadOnlyList<AssignmentRecord> loaded = null;
            Assert.DoesNotThrow(() => loaded = store.Load(null));

            Assert.IsNotNull(loaded);
            Assert.AreEqual(0, loaded.Count);
        }

        [Test]
        public void Save_WithNullRecords_MockGuard_ThrowsArgumentNullException()
        {
            IAssignmentStore store = new InMemoryAssignmentStore();

            Assert.Throws<ArgumentNullException>(() => store.Save(null, null),
                "records is contractually non-null; the mock enforces this guard to validate the contract.");
        }

        [Test]
        public void Save_PreservesInsertionOrder_OnLoad()
        {
            IAssignmentStore store = new InMemoryAssignmentStore();
            var records = new List<AssignmentRecord>
            {
                new AssignmentRecord("Third", 2, null, null),
                new AssignmentRecord("First", 0, null, null),
                new AssignmentRecord("Second", 1, null, null),
            };

            store.Save(records, "order.json");
            var loaded = store.Load("order.json");

            Assert.AreEqual(3, loaded.Count);
            Assert.AreEqual("Third", loaded[0].CameraPath);
            Assert.AreEqual("First", loaded[1].CameraPath);
            Assert.AreEqual("Second", loaded[2].CameraPath);
        }

        [Test]
        public void Interface_DefinedInExpectedNamespace_AndExposesExpectedMembers()
        {
            var type = typeof(IAssignmentStore);

            Assert.IsTrue(type.IsInterface, "IAssignmentStore must be an interface.");
            Assert.AreEqual("Hidano.RuntimeDisplaySelector", type.Namespace);

            var methodNames = type.GetMethods().Select(m => m.Name).ToArray();
            CollectionAssert.AreEquivalent(new[] { "Save", "Load" }, methodNames);
        }

        [Test]
        public void Save_PathParameter_IsOptional_AndDefaultsToNull()
        {
            var type = typeof(IAssignmentStore);
            var method = type.GetMethod(
                "Save",
                new[] { typeof(IReadOnlyList<AssignmentRecord>), typeof(string) });

            Assert.IsNotNull(method,
                "Save must accept (IReadOnlyList<AssignmentRecord>, string) to allow an optional path argument.");

            var parameters = method.GetParameters();
            Assert.AreEqual("records", parameters[0].Name);
            Assert.AreEqual("path", parameters[1].Name);
            Assert.IsTrue(parameters[1].IsOptional,
                "path must be optional so callers can omit it to use the concrete implementation's default path.");
            Assert.IsNull(parameters[1].DefaultValue,
                "path default must be null to signal 'use the concrete implementation's default path'.");
            Assert.AreEqual(typeof(void), method.ReturnType);
        }

        [Test]
        public void Load_PathParameter_IsOptional_AndReturnsReadOnlyListOfAssignmentRecord()
        {
            var type = typeof(IAssignmentStore);
            var method = type.GetMethod("Load", new[] { typeof(string) });

            Assert.IsNotNull(method);

            var parameters = method.GetParameters();
            Assert.AreEqual(1, parameters.Length);
            Assert.AreEqual("path", parameters[0].Name);
            Assert.IsTrue(parameters[0].IsOptional);
            Assert.IsNull(parameters[0].DefaultValue);
            Assert.AreEqual(typeof(IReadOnlyList<AssignmentRecord>), method.ReturnType);
        }

        [Test]
        public void Interface_LivesInRuntimeAssembly_AndIsNotAUnityLifecycleType()
        {
            var type = typeof(IAssignmentStore);
            var assemblyName = type.Assembly.GetName().Name;

            Assert.AreEqual("Hidano.RuntimeDisplaySelector", assemblyName,
                "IAssignmentStore must live in the Runtime assembly.");
            Assert.IsFalse(typeof(MonoBehaviour).IsAssignableFrom(type));
            Assert.IsFalse(typeof(ScriptableObject).IsAssignableFrom(type));
        }

        private sealed class InMemoryAssignmentStore : IAssignmentStore
        {
            private const string DefaultPathKey = "__default__";
            private readonly Dictionary<string, List<AssignmentRecord>> _store =
                new Dictionary<string, List<AssignmentRecord>>();

            public void Save(IReadOnlyList<AssignmentRecord> records, string path = null)
            {
                if (records == null)
                {
                    throw new ArgumentNullException(nameof(records));
                }

                var key = path ?? DefaultPathKey;
                _store[key] = records.ToList();
            }

            public IReadOnlyList<AssignmentRecord> Load(string path = null)
            {
                var key = path ?? DefaultPathKey;
                if (_store.TryGetValue(key, out var records))
                {
                    return records.ToList();
                }

                return new List<AssignmentRecord>();
            }
        }
    }
}
