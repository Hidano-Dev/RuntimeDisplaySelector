using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Hidano.RuntimeDisplaySelector.Tests.Abstractions
{
    public sealed class IDisplayAssignerTests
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
        public void AssignCamera_WithNullViewportRect_AddsRecordWithoutViewportRect()
        {
            IDisplayAssigner assigner = new StubDisplayAssigner();
            var camera = CreateCamera("MainCamera");

            assigner.AssignCamera(camera, 0, null);

            var records = assigner.GetCurrentAssignments();
            Assert.AreEqual(1, records.Count);
            Assert.AreEqual(0, records[0].DisplayIndex);
            Assert.AreEqual("MainCamera", records[0].CameraPath);
            Assert.IsFalse(records[0].ViewportRect.HasValue,
                "AssignCamera with null viewportRect must not populate AssignmentRecord.ViewportRect.");
        }

        [Test]
        public void AssignCamera_WithViewportRect_AddsRecordCarryingViewportRectValues()
        {
            IDisplayAssigner assigner = new StubDisplayAssigner();
            var camera = CreateCamera("MainCamera");
            var rect = new Rect(0f, 0f, 0.5f, 1f);

            assigner.AssignCamera(camera, 0, rect);

            var records = assigner.GetCurrentAssignments();
            Assert.AreEqual(1, records.Count);
            Assert.IsTrue(records[0].ViewportRect.HasValue);
            var viewport = records[0].ViewportRect.Value;
            Assert.AreEqual(0f, viewport.X);
            Assert.AreEqual(0f, viewport.Y);
            Assert.AreEqual(0.5f, viewport.Width);
            Assert.AreEqual(1f, viewport.Height);
        }

        [Test]
        public void AssignRenderTexture_AddsSeparateRecordUnderItsDisplayIndex()
        {
            IDisplayAssigner assigner = new StubDisplayAssigner();
            var camera = CreateCamera("MainCamera");
            var texture = CreateRenderTexture();

            assigner.AssignCamera(camera, 0, null);
            assigner.AssignRenderTexture(texture, 1);

            var records = assigner.GetCurrentAssignments();
            Assert.AreEqual(2, records.Count);
            Assert.AreEqual(0, records[0].DisplayIndex);
            Assert.AreEqual(1, records[1].DisplayIndex);
        }

        [Test]
        public void Unassign_RemovesRecordForMatchingDisplayIndex()
        {
            IDisplayAssigner assigner = new StubDisplayAssigner();
            var camera = CreateCamera("MainCamera");
            assigner.AssignCamera(camera, 0, null);
            Assume.That(assigner.GetCurrentAssignments().Count, Is.EqualTo(1));

            assigner.Unassign(0);

            Assert.AreEqual(0, assigner.GetCurrentAssignments().Count);
        }

        [Test]
        public void Unassign_ForUnknownDisplayIndex_IsNoOp_AndDoesNotThrow()
        {
            IDisplayAssigner assigner = new StubDisplayAssigner();
            var camera = CreateCamera("MainCamera");
            assigner.AssignCamera(camera, 0, null);
            Assume.That(assigner.GetCurrentAssignments().Count, Is.EqualTo(1));

            Assert.DoesNotThrow(() => assigner.Unassign(99));
            Assert.AreEqual(1, assigner.GetCurrentAssignments().Count,
                "Unassign for unknown displayIndex must not affect existing records.");
        }

        [Test]
        public void GetCurrentAssignments_ReturnsRecordsInDisplayIndexAscendingOrder()
        {
            IDisplayAssigner assigner = new StubDisplayAssigner();
            var cameraA = CreateCamera("CamA");
            var cameraB = CreateCamera("CamB");
            var cameraC = CreateCamera("CamC");

            assigner.AssignCamera(cameraC, 2, null);
            assigner.AssignCamera(cameraA, 0, null);
            assigner.AssignCamera(cameraB, 1, null);

            var records = assigner.GetCurrentAssignments();

            Assert.AreEqual(3, records.Count);
            Assert.AreEqual(0, records[0].DisplayIndex);
            Assert.AreEqual(1, records[1].DisplayIndex);
            Assert.AreEqual(2, records[2].DisplayIndex);
        }

        [Test]
        public void GetCurrentAssignments_NeverReturnsNull_EvenWhenEmpty()
        {
            IDisplayAssigner assigner = new StubDisplayAssigner();

            var records = assigner.GetCurrentAssignments();

            Assert.IsNotNull(records);
            Assert.AreEqual(0, records.Count);
        }

        [Test]
        public void Interface_DefinedInExpectedNamespace_AndExposesExpectedMembers()
        {
            var type = typeof(IDisplayAssigner);

            Assert.IsTrue(type.IsInterface, "IDisplayAssigner must be an interface.");
            Assert.AreEqual("Hidano.RuntimeDisplaySelector", type.Namespace);

            var methodNames = type.GetMethods().Select(m => m.Name).ToArray();
            CollectionAssert.AreEquivalent(
                new[] { "AssignCamera", "AssignRenderTexture", "Unassign", "GetCurrentAssignments" },
                methodNames);
        }

        [Test]
        public void AssignCamera_ViewportRectParameter_IsOptionalAndTypedAsNullableRect()
        {
            var type = typeof(IDisplayAssigner);
            var method = type.GetMethod(
                "AssignCamera",
                new[] { typeof(Camera), typeof(int), typeof(Rect?) });

            Assert.IsNotNull(method,
                "AssignCamera must accept (Camera, int, Rect?) to express the null-viewport contract.");

            var parameters = method.GetParameters();
            Assert.AreEqual("camera", parameters[0].Name);
            Assert.AreEqual("displayIndex", parameters[1].Name);
            Assert.AreEqual("viewportRect", parameters[2].Name);
            Assert.IsTrue(parameters[2].IsOptional,
                "viewportRect must be optional so callers can omit it to preserve existing Camera.rect.");
        }

        [Test]
        public void GetCurrentAssignments_ReturnsReadOnlyListOfAssignmentRecord()
        {
            var type = typeof(IDisplayAssigner);
            var method = type.GetMethod("GetCurrentAssignments");

            Assert.IsNotNull(method);
            Assert.AreEqual(typeof(IReadOnlyList<AssignmentRecord>), method.ReturnType);
            Assert.AreEqual(0, method.GetParameters().Length);
        }

        [Test]
        public void Interface_LivesInRuntimeAssembly_AndIsNotAUnityLifecycleType()
        {
            var type = typeof(IDisplayAssigner);
            var assemblyName = type.Assembly.GetName().Name;

            Assert.AreEqual("Hidano.RuntimeDisplaySelector", assemblyName,
                "IDisplayAssigner must live in the Runtime assembly.");
            Assert.IsFalse(typeof(MonoBehaviour).IsAssignableFrom(type));
            Assert.IsFalse(typeof(ScriptableObject).IsAssignableFrom(type));
        }

        private Camera CreateCamera(string name)
        {
            var go = new GameObject(name);
            _createdObjects.Add(go);
            return go.AddComponent<Camera>();
        }

        private RenderTexture CreateRenderTexture()
        {
            var texture = new RenderTexture(64, 64, 0);
            _createdObjects.Add(texture);
            return texture;
        }

        private sealed class StubDisplayAssigner : IDisplayAssigner
        {
            private readonly List<AssignmentRecord> _records = new List<AssignmentRecord>();

            public void AssignCamera(Camera camera, int displayIndex, Rect? viewportRect = null)
            {
                ViewportRectValue? viewport = viewportRect.HasValue
                    ? new ViewportRectValue(
                        viewportRect.Value.x,
                        viewportRect.Value.y,
                        viewportRect.Value.width,
                        viewportRect.Value.height)
                    : (ViewportRectValue?)null;

                _records.Add(new AssignmentRecord(camera.name, displayIndex, viewport, null));
            }

            public void AssignRenderTexture(RenderTexture texture, int displayIndex)
            {
                _records.Add(new AssignmentRecord($"rt:{texture.name}", displayIndex, null, null));
            }

            public void Unassign(int displayIndex)
            {
                _records.RemoveAll(r => r.DisplayIndex == displayIndex);
            }

            public IReadOnlyList<AssignmentRecord> GetCurrentAssignments()
            {
                return _records.OrderBy(r => r.DisplayIndex).ToList();
            }
        }
    }
}
