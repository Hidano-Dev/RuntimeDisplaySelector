using NUnit.Framework;
using UnityEngine;
using Hidano.RuntimeDisplaySelector.Assignment.Tests.Support;

namespace Hidano.RuntimeDisplaySelector.Assignment.Tests
{
    /// <summary>
    /// <see cref="DisplayAssigner.AssignCamera"/> の正常経路 (ViewportRect 未指定)
    /// (タスク 5.1) を検証する EditMode テスト。
    /// </summary>
    /// <remarks>
    /// Req 2.1 / 2.2 / 2.4 / 2.5 / 5.7 / 9.8 を観測する。引数検証は別タスク
    /// (4.3 / <see cref="DisplayAssignerArgumentValidationTests"/>) でカバー済みのため、
    /// 本テストでは検証通過後の委譲先呼び出し・<c>Camera.rect</c> 不変性・内部スロット登録・
    /// <see cref="CameraPathResolver"/> 解決値の保持を観測する。
    /// </remarks>
    public sealed class DisplayAssignerAssignCameraTests
    {
        [Test]
        public void AssignCamera_WithValidCameraAndIndex_NoViewportRect_DelegatesToStoreAndStoresSlot()
        {
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1, 2 });
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var go = new GameObject("CameraForAssign");
            try
            {
                var camera = go.AddComponent<Camera>();
                var originalRect = camera.rect;

                assigner.AssignCamera(camera, 1, null);

                // Req 2.2: ISpoutSenderStore.AssignCamera への 1 回の呼び出し。
                Assert.That(
                    store.CountOf(FakeSpoutSenderStore.CallKind.AssignCamera),
                    Is.EqualTo(1),
                    "正常経路では ISpoutSenderStore.AssignCamera が 1 回だけ呼ばれる。");

                var call = store.Calls[0];
                Assert.That(call.Kind, Is.EqualTo(FakeSpoutSenderStore.CallKind.AssignCamera));
                Assert.That(call.DisplayIndex, Is.EqualTo(1));
                Assert.That(
                    call.SenderName,
                    Is.EqualTo(SenderNamingPolicy.Default.Resolve(1)),
                    "センダー名は SenderNamingPolicy.Default.Resolve(displayIndex) で解決される。");
                Assert.That(call.Camera, Is.SameAs(camera));

                // Req 2.4: ViewportRect 未指定では Camera.rect を変更しない。
                Assert.That(camera.rect, Is.EqualTo(originalRect));

                // Req 2.5 / 9.8: 内部スロット (CameraSlot) が登録され、CameraPath が解決済み値を保持。
                Assert.That(assigner.Slots.TryGet(1, out var slot), Is.True);
                Assert.That(slot, Is.InstanceOf<CameraSlot>());
                var cameraSlot = (CameraSlot)slot;
                Assert.That(cameraSlot.LogicalIndex, Is.EqualTo(1));
                Assert.That(cameraSlot.Camera, Is.SameAs(camera));
                Assert.That(cameraSlot.ViewportRect, Is.Null,
                    "ViewportRect 未指定時はスロットも null を保持する (Req 2.4)。");
                Assert.That(
                    cameraSlot.CameraPath,
                    Is.EqualTo(CameraPathResolver.Resolve(camera)),
                    "CameraPath は CameraPathResolver で解決された値を保持する (Req 9.8)。");
                Assert.That(
                    assigner.Slots.GetCameraLogicalIndexes(camera),
                    Is.EquivalentTo(new[] { 1 }));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void AssignCamera_WithDefaultParam_OmittingViewportRect_BehavesAsNull()
        {
            // 既定値 (Rect? viewportRect = null) で viewportRect 引数を省略するケースも、
            // 明示的に null を渡したケースと等価に「Camera.rect を変更しない」契約に従うこと。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1 });
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var go = new GameObject("CameraDefaultParam");
            try
            {
                var camera = go.AddComponent<Camera>();
                var originalRect = camera.rect;

                assigner.AssignCamera(camera, 0);

                Assert.That(store.CountOf(FakeSpoutSenderStore.CallKind.AssignCamera), Is.EqualTo(1));
                Assert.That(camera.rect, Is.EqualTo(originalRect));
                Assert.That(assigner.Slots.TryGet(0, out var slot), Is.True);
                Assert.That(slot, Is.InstanceOf<CameraSlot>());
                Assert.That(((CameraSlot)slot).ViewportRect, Is.Null);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void AssignCamera_QueriesDisplayInfoProviderEachCall()
        {
            // Req 5.1 / 5.5: アサイン呼び出し毎に IDisplayInfoProvider.GetDisplays が呼ばれる
            // (呼び出し間キャッシュは行わない)。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1, 2 });
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var go = new GameObject("CameraProviderQuery");
            try
            {
                var camera = go.AddComponent<Camera>();
                provider.ResetRecording();

                assigner.AssignCamera(camera, 2, null);

                Assert.That(provider.GetDisplaysCallCount, Is.EqualTo(1));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void AssignCamera_PropagatesCameraPathFromHierarchy()
        {
            // Req 9.8: 親子階層を持つ Camera について、CameraPathResolver の連結結果が
            // CameraSlot.CameraPath に格納される。
            var parent = new GameObject("HierarchyRoot");
            var child = new GameObject("HierarchyCam");
            try
            {
                child.transform.SetParent(parent.transform, worldPositionStays: false);
                var camera = child.AddComponent<Camera>();

                var provider = new InMemoryDisplayInfoProvider(new[] { 0 });
                var store = new FakeSpoutSenderStore();
                var assigner = new DisplayAssigner(provider, store);

                assigner.AssignCamera(camera, 0, null);

                Assert.That(assigner.Slots.TryGet(0, out var slot), Is.True);
                var cameraSlot = (CameraSlot)slot;
                Assert.That(
                    cameraSlot.CameraPath,
                    Is.EqualTo("HierarchyRoot/HierarchyCam"));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(parent);
            }
        }

        // ===== タスク 5.2: ViewportRect 明示指定経路 =====
        // Req 2.3 / 4.1 / 4.2 を観測する。
        // - 明示指定された Rect が Camera.rect に同値反映されること (Req 2.3 / 4.1)
        // - スロットの ViewportRect が指定値を保持すること (Req 4.2)

        [Test]
        public void AssignCamera_WithExplicitViewportRect_AppliesToCameraRectAndStoresInSlot()
        {
            // Req 2.3 / 4.1: 明示 Rect は Camera.rect に同値反映される。
            // Req 4.2: スロットの ViewportRect も指定値を保持する。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1, 2 });
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var go = new GameObject("CameraWithRect");
            try
            {
                var camera = go.AddComponent<Camera>();
                var rect = new Rect(0f, 0f, 0.5f, 1f);

                assigner.AssignCamera(camera, 1, rect);

                // Req 2.3 / 4.1: Camera.rect が指定 Rect と同値であること。
                Assert.That(camera.rect, Is.EqualTo(rect));

                // Req 4.2: スロットの ViewportRect が指定値を保持していること。
                Assert.That(assigner.Slots.TryGet(1, out var slot), Is.True);
                Assert.That(slot, Is.InstanceOf<CameraSlot>());
                var cameraSlot = (CameraSlot)slot;
                Assert.That(cameraSlot.ViewportRect, Is.Not.Null);
                Assert.That(cameraSlot.ViewportRect.Value, Is.EqualTo(rect));

                // ISpoutSenderStore.AssignCamera は依然 1 回だけ呼ばれる (Req 2.2)。
                Assert.That(
                    store.CountOf(FakeSpoutSenderStore.CallKind.AssignCamera),
                    Is.EqualTo(1));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void AssignCamera_WithRightHalfViewportRect_AppliesToCameraRect()
        {
            // 画面分割の右半分 Rect(0.5, 0, 0.5, 1) も Camera.rect に同値反映される。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0 });
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var go = new GameObject("CameraRightHalf");
            try
            {
                var camera = go.AddComponent<Camera>();
                var rect = new Rect(0.5f, 0f, 0.5f, 1f);

                assigner.AssignCamera(camera, 0, rect);

                Assert.That(camera.rect, Is.EqualTo(rect));
                Assert.That(assigner.Slots.TryGet(0, out var slot), Is.True);
                Assert.That(((CameraSlot)slot).ViewportRect, Is.EqualTo((Rect?)rect));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void AssignCamera_WithExplicitViewportRect_DoesNotAlterStoreCallSignature()
        {
            // ViewportRect 明示指定経路でも ISpoutSenderStore.AssignCamera への引数
            // (displayIndex / senderName / camera) は変わらない。Rect は ISpoutSenderStore へ
            // 渡されず、Camera.rect とスロットの双方にのみ反映される。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1, 2 });
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var go = new GameObject("CameraStoreSig");
            try
            {
                var camera = go.AddComponent<Camera>();
                var rect = new Rect(0f, 0f, 0.5f, 1f);

                assigner.AssignCamera(camera, 2, rect);

                Assert.That(store.Calls.Count, Is.EqualTo(1));
                var call = store.Calls[0];
                Assert.That(call.Kind, Is.EqualTo(FakeSpoutSenderStore.CallKind.AssignCamera));
                Assert.That(call.DisplayIndex, Is.EqualTo(2));
                Assert.That(
                    call.SenderName,
                    Is.EqualTo(SenderNamingPolicy.Default.Resolve(2)));
                Assert.That(call.Camera, Is.SameAs(camera));
                Assert.That(call.RenderTexture, Is.Null);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }
    }
}
