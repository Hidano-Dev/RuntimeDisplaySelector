using Newtonsoft.Json;
using NUnit.Framework;

namespace Hidano.RuntimeDisplaySelector.Tests.Models
{
    public sealed class AssignmentRecordTests
    {
        [Test]
        public void Constructor_AssignsAllProperties_WithGivenValues()
        {
            var rect = new ViewportRectValue(0.0f, 0.0f, 1.0f, 1.0f);
            var record = new AssignmentRecord(
                cameraPath: "Root/Rig/MainCamera",
                displayIndex: 2,
                viewportRect: rect,
                senderName: "MyApp_Display_2");

            Assert.AreEqual("Root/Rig/MainCamera", record.CameraPath);
            Assert.AreEqual(2, record.DisplayIndex);
            Assert.IsTrue(record.ViewportRect.HasValue);
            Assert.AreEqual(rect.X, record.ViewportRect.Value.X);
            Assert.AreEqual(rect.Y, record.ViewportRect.Value.Y);
            Assert.AreEqual(rect.Width, record.ViewportRect.Value.Width);
            Assert.AreEqual(rect.Height, record.ViewportRect.Value.Height);
            Assert.AreEqual("MyApp_Display_2", record.SenderName);
        }

        [Test]
        public void Constructor_NullCameraPath_IsNormalizedToEmptyString()
        {
            var record = new AssignmentRecord(
                cameraPath: null,
                displayIndex: 0,
                viewportRect: null,
                senderName: null);

            Assert.AreEqual(string.Empty, record.CameraPath);
        }

        [Test]
        public void Constructor_AllowsNullViewportRect_AndNullSenderName()
        {
            var record = new AssignmentRecord(
                cameraPath: "Root/Camera",
                displayIndex: 1,
                viewportRect: null,
                senderName: null);

            Assert.IsFalse(record.ViewportRect.HasValue);
            Assert.IsNull(record.SenderName);
        }

        [Test]
        public void WithViewportRect_ReturnsNewInstance_WithoutMutatingOriginal()
        {
            var originalRect = new ViewportRectValue(0.0f, 0.0f, 1.0f, 1.0f);
            var original = new AssignmentRecord(
                cameraPath: "Root/Camera",
                displayIndex: 0,
                viewportRect: originalRect,
                senderName: "Original_Sender");

            var newRect = new ViewportRectValue(0.5f, 0.0f, 0.5f, 1.0f);
            var updated = original.WithViewportRect(newRect);

            Assert.AreNotSame(original, updated);
            Assert.AreEqual(originalRect.X, original.ViewportRect.Value.X);
            Assert.AreEqual(originalRect.Width, original.ViewportRect.Value.Width);
            Assert.AreEqual(newRect.X, updated.ViewportRect.Value.X);
            Assert.AreEqual(newRect.Width, updated.ViewportRect.Value.Width);
            Assert.AreEqual(original.CameraPath, updated.CameraPath);
            Assert.AreEqual(original.DisplayIndex, updated.DisplayIndex);
            Assert.AreEqual(original.SenderName, updated.SenderName);
        }

        [Test]
        public void WithViewportRect_AllowsNullOverride()
        {
            var originalRect = new ViewportRectValue(0.25f, 0.25f, 0.5f, 0.5f);
            var original = new AssignmentRecord(
                cameraPath: "Root/Camera",
                displayIndex: 0,
                viewportRect: originalRect,
                senderName: null);

            var updated = original.WithViewportRect(null);

            Assert.IsTrue(original.ViewportRect.HasValue, "original must remain unchanged");
            Assert.IsFalse(updated.ViewportRect.HasValue);
        }

        [Test]
        public void WithSenderName_ReturnsNewInstance_WithoutMutatingOriginal()
        {
            var rect = new ViewportRectValue(0.0f, 0.0f, 1.0f, 1.0f);
            var original = new AssignmentRecord(
                cameraPath: "Root/Camera",
                displayIndex: 3,
                viewportRect: rect,
                senderName: "OldName");

            var updated = original.WithSenderName("NewName");

            Assert.AreNotSame(original, updated);
            Assert.AreEqual("OldName", original.SenderName);
            Assert.AreEqual("NewName", updated.SenderName);
            Assert.AreEqual(original.CameraPath, updated.CameraPath);
            Assert.AreEqual(original.DisplayIndex, updated.DisplayIndex);
            Assert.AreEqual(original.ViewportRect.Value.X, updated.ViewportRect.Value.X);
            Assert.AreEqual(original.ViewportRect.Value.Width, updated.ViewportRect.Value.Width);
        }

        [Test]
        public void WithSenderName_AllowsNullOverride()
        {
            var original = new AssignmentRecord(
                cameraPath: "Root/Camera",
                displayIndex: 0,
                viewportRect: null,
                senderName: "Something");

            var updated = original.WithSenderName(null);

            Assert.AreEqual("Something", original.SenderName, "original must remain unchanged");
            Assert.IsNull(updated.SenderName);
        }

        [Test]
        public void NewtonsoftJson_RoundTrip_PreservesAllFields_WithViewportRect()
        {
            var rect = new ViewportRectValue(0.5f, 0.0f, 0.5f, 1.0f);
            var original = new AssignmentRecord(
                cameraPath: "Root/Rig/SubCamera",
                displayIndex: 0,
                viewportRect: rect,
                senderName: "MyApp_Display_0_Sub");

            var json = JsonConvert.SerializeObject(original);
            var restored = JsonConvert.DeserializeObject<AssignmentRecord>(json);

            Assert.IsNotNull(restored);
            Assert.AreEqual(original.CameraPath, restored.CameraPath);
            Assert.AreEqual(original.DisplayIndex, restored.DisplayIndex);
            Assert.IsTrue(restored.ViewportRect.HasValue);
            Assert.AreEqual(original.ViewportRect.Value.X, restored.ViewportRect.Value.X);
            Assert.AreEqual(original.ViewportRect.Value.Y, restored.ViewportRect.Value.Y);
            Assert.AreEqual(original.ViewportRect.Value.Width, restored.ViewportRect.Value.Width);
            Assert.AreEqual(original.ViewportRect.Value.Height, restored.ViewportRect.Value.Height);
            Assert.AreEqual(original.SenderName, restored.SenderName);
        }

        [Test]
        public void NewtonsoftJson_RoundTrip_PreservesAllFields_WithNullViewportAndSenderName()
        {
            var original = new AssignmentRecord(
                cameraPath: "Root/Rig/MainCamera",
                displayIndex: 1,
                viewportRect: null,
                senderName: null);

            var json = JsonConvert.SerializeObject(original);
            var restored = JsonConvert.DeserializeObject<AssignmentRecord>(json);

            Assert.IsNotNull(restored);
            Assert.AreEqual(original.CameraPath, restored.CameraPath);
            Assert.AreEqual(original.DisplayIndex, restored.DisplayIndex);
            Assert.IsFalse(restored.ViewportRect.HasValue);
            Assert.IsNull(restored.SenderName);
        }
    }
}
