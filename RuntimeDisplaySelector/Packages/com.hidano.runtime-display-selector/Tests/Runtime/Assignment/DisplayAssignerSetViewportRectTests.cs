using System;
using NUnit.Framework;
using UnityEngine;
using Hidano.RuntimeDisplaySelector.Assignment.Tests.Support;

namespace Hidano.RuntimeDisplaySelector.Assignment.Tests
{
    /// <summary>
    /// <see cref="DisplayAssigner.SetViewportRect"/> 既存スロット正常経路 (タスク 7.1) を
    /// 検証する EditMode テスト。
    /// </summary>
    /// <remarks>
    /// Req 4.2 / 4.3 / 4.5 を観測する。
    /// - 既に Camera アサイン済みの (camera, index) に対する Rect 再設定で
    ///   <c>Camera.rect</c> が更新され、スロットの <c>ViewportRect</c> も更新される (Req 4.5 / 4.2)
    /// - 範囲外 Rect は <see cref="ArgumentOutOfRangeException"/> を投げ、
    ///   <c>Camera.rect</c> およびスロットの <c>ViewportRect</c> を変更しない (Req 4.3)
    /// 未アサイン Camera に対する <see cref="InvalidOperationException"/> 経路はタスク 7.2 で扱う。
    /// </remarks>
    public sealed class DisplayAssignerSetViewportRectTests
    {
        [Test]
        public void SetViewportRect_OnExistingCameraSlot_UpdatesCameraRectAndSlotViewportRect()
        {
            // Req 4.5: 既にアサイン済みの (camera, index) に対する Rect 再設定で
            //          Camera.rect および スロットの ViewportRect が新値に更新される。
            // Req 4.2: 最後に適用された ViewportRect がスロットに保持される。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1, 2 });
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var go = new GameObject("CameraForSetRect");
            try
            {
                var camera = go.AddComponent<Camera>();
                var initialRect = new Rect(0f, 0f, 0.5f, 1f);
                assigner.AssignCamera(camera, 1, initialRect);
                var storeCallsBefore = store.Calls.Count;

                var newRect = new Rect(0.25f, 0.25f, 0.5f, 0.5f);
                assigner.SetViewportRect(camera, 1, newRect);

                // Req 4.5: Camera.rect が新値に更新される。
                Assert.That(camera.rect, Is.EqualTo(newRect));

                // Req 4.2: スロットの ViewportRect も新値に更新される。
                Assert.That(assigner.Slots.TryGet(1, out var slot), Is.True);
                Assert.That(slot, Is.InstanceOf<CameraSlot>());
                var cameraSlot = (CameraSlot)slot;
                Assert.That(cameraSlot.Camera, Is.SameAs(camera));
                Assert.That(cameraSlot.ViewportRect, Is.EqualTo((Rect?)newRect));

                // SetViewportRect は ISpoutSenderStore を呼ばない (送出経路は変更されない)。
                Assert.That(store.Calls.Count, Is.EqualTo(storeCallsBefore),
                    "SetViewportRect は ISpoutSenderStore へ呼び出しを発行しない。");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void SetViewportRect_OnExistingCameraSlot_PreservesCameraPathAndSlotIdentity()
        {
            // Req 4.5: 再設定後もスロットの Camera 参照と CameraPath は維持され、種別は CameraSlot のまま。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1 });
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var parent = new GameObject("HierarchyRootForSetRect");
            var child = new GameObject("HierarchyCamForSetRect");
            try
            {
                child.transform.SetParent(parent.transform, worldPositionStays: false);
                var camera = child.AddComponent<Camera>();
                assigner.AssignCamera(camera, 0, new Rect(0f, 0f, 1f, 1f));

                var newRect = new Rect(0.1f, 0.2f, 0.3f, 0.4f);
                assigner.SetViewportRect(camera, 0, newRect);

                Assert.That(assigner.Slots.TryGet(0, out var slot), Is.True);
                var cameraSlot = (CameraSlot)slot;
                Assert.That(cameraSlot.LogicalIndex, Is.EqualTo(0));
                Assert.That(cameraSlot.Camera, Is.SameAs(camera));
                Assert.That(cameraSlot.ViewportRect, Is.EqualTo((Rect?)newRect));
                Assert.That(
                    cameraSlot.CameraPath,
                    Is.EqualTo("HierarchyRootForSetRect/HierarchyCamForSetRect"),
                    "CameraPath は再設定で揺れない (CameraPathResolver 解決値の継承)。");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(parent);
            }
        }

        [Test]
        public void SetViewportRect_WithOutOfRangeRect_ThrowsArgumentOutOfRangeException_AndDoesNotModifyState()
        {
            // Req 4.3: ViewportRect の成分が [0, 1] 範囲外の場合、ArgumentOutOfRangeException を投げ、
            //          Camera.rect およびスロットの ViewportRect を変更しない。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1, 2 });
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var go = new GameObject("CameraForOutOfRangeSetRect");
            try
            {
                var camera = go.AddComponent<Camera>();
                var initialRect = new Rect(0f, 0f, 0.5f, 1f);
                assigner.AssignCamera(camera, 2, initialRect);
                var storeCallsBefore = store.Calls.Count;
                var cameraRectBefore = camera.rect;

                var ex = Assert.Throws<ArgumentOutOfRangeException>(
                    () => assigner.SetViewportRect(camera, 2, new Rect(1.5f, 0f, 1f, 1f)));

                Assert.That(ex.ParamName, Is.EqualTo("viewportRect"));

                // Camera.rect は変更されない (Req 4.3 + Req 10.8 状態 atomic)。
                Assert.That(camera.rect, Is.EqualTo(cameraRectBefore));

                // スロットの ViewportRect も初期値のまま。
                Assert.That(assigner.Slots.TryGet(2, out var slot), Is.True);
                var cameraSlot = (CameraSlot)slot;
                Assert.That(cameraSlot.ViewportRect, Is.EqualTo((Rect?)initialRect));

                // ISpoutSenderStore も呼ばれない (検証段階で fail-fast)。
                Assert.That(store.Calls.Count, Is.EqualTo(storeCallsBefore));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void SetViewportRect_WithNegativeComponent_ThrowsArgumentOutOfRangeException()
        {
            // Req 4.3: 負値成分も範囲外として拒否される。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1 });
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var go = new GameObject("CameraForNegativeRect");
            try
            {
                var camera = go.AddComponent<Camera>();
                assigner.AssignCamera(camera, 0, new Rect(0f, 0f, 1f, 1f));

                var ex = Assert.Throws<ArgumentOutOfRangeException>(
                    () => assigner.SetViewportRect(camera, 0, new Rect(-0.1f, 0f, 1f, 1f)));

                Assert.That(ex.ParamName, Is.EqualTo("viewportRect"));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void SetViewportRect_WithNullCamera_ThrowsArgumentNullException()
        {
            // Req 10.1: 引数 null は ArgumentNullException で fail-fast。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0 });
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var ex = Assert.Throws<ArgumentNullException>(
                () => assigner.SetViewportRect(null, 0, new Rect(0f, 0f, 1f, 1f)));

            Assert.That(ex.ParamName, Is.EqualTo("camera"));
        }
    }
}
