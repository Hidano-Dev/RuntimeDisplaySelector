using System;
using NUnit.Framework;
using UnityEngine;
using Hidano.RuntimeDisplaySelector.Assignment.Tests.Support;

namespace Hidano.RuntimeDisplaySelector.Assignment.Tests
{
    /// <summary>
    /// <see cref="DisplayAssigner.SetViewportRect"/> の既存スロット正常経路 (タスク 7.1) と
    /// 未アサインスロット拒否経路 (タスク 7.2) を検証する EditMode テスト。
    /// </summary>
    /// <remarks>
    /// Req 4.2 / 4.3 / 4.5 / 4.6 を観測する。
    /// - 既に Camera アサイン済みの (camera, index) に対する Rect 再設定で
    ///   <c>Camera.rect</c> が更新され、スロットの <c>ViewportRect</c> も更新される (Req 4.5 / 4.2)
    /// - 範囲外 Rect は <see cref="ArgumentOutOfRangeException"/> を投げ、
    ///   <c>Camera.rect</c> およびスロットの <c>ViewportRect</c> を変更しない (Req 4.3)
    /// - 未アサインの (camera, index) 指定では <see cref="InvalidOperationException"/> を投げ、
    ///   <c>Camera.rect</c> を一切変更しない (Req 4.6)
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

        // ===== タスク 7.2: 未アサイン (camera, index) に対する InvalidOperationException 経路 =====
        // 観測事項 (Req 4.6): 例外型・メッセージ・Camera.rect 未変更の 3 点。

        [Test]
        public void SetViewportRect_OnUnassignedSlot_ThrowsInvalidOperationException_AndDoesNotModifyCameraRect()
        {
            // Req 4.6: スロットが存在しない論理番号への SetViewportRect は
            //          InvalidOperationException を投げ、Camera.rect を変更しない。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1, 2 });
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var go = new GameObject("CameraForUnassignedSetRect");
            try
            {
                var camera = go.AddComponent<Camera>();
                var rectBefore = camera.rect;
                var storeCallsBefore = store.Calls.Count;

                var ex = Assert.Throws<InvalidOperationException>(
                    () => assigner.SetViewportRect(camera, 1, new Rect(0.1f, 0.2f, 0.3f, 0.4f)));

                // 例外メッセージに displayIndex が含まれることを観測 (Req 4.6 fail-fast 識別性)。
                Assert.That(ex.Message, Does.Contain("1"));

                // Camera.rect は未変更 (Req 4.6 / Req 10.8 状態 atomic)。
                Assert.That(camera.rect, Is.EqualTo(rectBefore));

                // 内部スロットも変化なし (アサインされていないので存在もしない)。
                Assert.That(assigner.Slots.TryGet(1, out _), Is.False);

                // ISpoutSenderStore も呼ばれない (検証段階で fail-fast)。
                Assert.That(store.Calls.Count, Is.EqualTo(storeCallsBefore));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void SetViewportRect_OnSlotAssignedToDifferentCamera_ThrowsInvalidOperationException_AndDoesNotModifyCameraRect()
        {
            // Req 4.6: 指定 displayIndex に別 Camera がアサインされている場合も
            //          (camera, index) 組としては未アサインなので InvalidOperationException を投げる。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1, 2 });
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var goAssigned = new GameObject("AssignedCameraForOtherSlot");
            var goOther = new GameObject("UnassignedCameraTryingSetRect");
            try
            {
                var assignedCamera = goAssigned.AddComponent<Camera>();
                var otherCamera = goOther.AddComponent<Camera>();
                var assignedRect = new Rect(0f, 0f, 0.5f, 1f);
                assigner.AssignCamera(assignedCamera, 0, assignedRect);

                var otherRectBefore = otherCamera.rect;
                var assignedRectBefore = assignedCamera.rect;
                var storeCallsBefore = store.Calls.Count;

                var ex = Assert.Throws<InvalidOperationException>(
                    () => assigner.SetViewportRect(otherCamera, 0, new Rect(0.5f, 0f, 0.5f, 1f)));

                Assert.That(ex.Message, Does.Contain("0"));

                // 別 Camera (アサインされていない側) の rect は未変更。
                Assert.That(otherCamera.rect, Is.EqualTo(otherRectBefore));

                // 既存アサイン側 Camera の rect も変更されない (Req 10.8 atomic)。
                Assert.That(assignedCamera.rect, Is.EqualTo(assignedRectBefore));

                // 既存スロットの ViewportRect も変更されない。
                Assert.That(assigner.Slots.TryGet(0, out var existingSlot), Is.True);
                var cameraSlot = (CameraSlot)existingSlot;
                Assert.That(cameraSlot.Camera, Is.SameAs(assignedCamera));
                Assert.That(cameraSlot.ViewportRect, Is.EqualTo((Rect?)assignedRect));

                // ISpoutSenderStore も新たに呼ばれない。
                Assert.That(store.Calls.Count, Is.EqualTo(storeCallsBefore));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(goAssigned);
                UnityEngine.Object.DestroyImmediate(goOther);
            }
        }

        [Test]
        public void SetViewportRect_OnRenderTextureSlot_ThrowsInvalidOperationException_AndDoesNotModifyCameraRect()
        {
            // Req 4.6: 指定 displayIndex が RenderTextureSlot の場合、Camera としては未アサインのため
            //          InvalidOperationException を投げる。RT モードに ViewportRect は意味を持たない (Req 3.3)。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1 });
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var go = new GameObject("CameraForRTSlotConflict");
            RenderTexture rt = null;
            try
            {
                rt = new RenderTexture(64, 64, 0);
                rt.Create();
                assigner.AssignRenderTexture(rt, 0);

                var camera = go.AddComponent<Camera>();
                var rectBefore = camera.rect;
                var storeCallsBefore = store.Calls.Count;

                var ex = Assert.Throws<InvalidOperationException>(
                    () => assigner.SetViewportRect(camera, 0, new Rect(0.1f, 0.2f, 0.3f, 0.4f)));

                Assert.That(ex.Message, Does.Contain("0"));

                // Camera.rect 未変更。
                Assert.That(camera.rect, Is.EqualTo(rectBefore));

                // RenderTextureSlot は依然そのまま。
                Assert.That(assigner.Slots.TryGet(0, out var existing), Is.True);
                Assert.That(existing, Is.InstanceOf<RenderTextureSlot>());

                // ISpoutSenderStore も新たに呼ばれない。
                Assert.That(store.Calls.Count, Is.EqualTo(storeCallsBefore));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
                if (rt != null)
                {
                    rt.Release();
                    UnityEngine.Object.DestroyImmediate(rt);
                }
            }
        }
    }
}
