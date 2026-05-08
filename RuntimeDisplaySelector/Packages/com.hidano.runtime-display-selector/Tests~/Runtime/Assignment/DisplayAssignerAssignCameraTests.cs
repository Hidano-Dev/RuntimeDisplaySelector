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

        // ===== タスク 5.3: 同一論理番号への複数 Camera アサイン (Rect 分割) 経路 =====
        // Req 4.4 / design line 230 (異なる Camera 差し替え時は Release 先行) を観測する。
        // - 異なる Camera を同じ論理番号に順次アサインしたとき、それぞれの Camera.rect
        //   が独立に保持される (Req 4.4: 相互に干渉しない)
        // - 内部スロットは「直近 Camera が主」モデルに従い、最後にアサインした Camera のみ追跡される
        // - FakeSpoutSenderStore への呼び出しは設計通り (異なる Camera 差し替え時は Release 先行)

        [Test]
        public void AssignCamera_TwoDifferentCamerasOnSameIndex_PreservesEachCameraRectIndependently()
        {
            // Req 4.4: 異なる Camera を同一論理番号に異なる Rect でアサインしても、
            // 各 Camera.rect は相互に干渉せず独立した値を保持する。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1, 2 });
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var goA = new GameObject("CameraSplitA");
            var goB = new GameObject("CameraSplitB");
            try
            {
                var cameraA = goA.AddComponent<Camera>();
                var cameraB = goB.AddComponent<Camera>();
                var rectA = new Rect(0f, 0f, 0.5f, 1f);
                var rectB = new Rect(0.5f, 0f, 0.5f, 1f);

                assigner.AssignCamera(cameraA, 1, rectA);
                assigner.AssignCamera(cameraB, 1, rectB);

                // Req 4.4: 各 Camera.rect は独立に保持される (相互に干渉しない)。
                Assert.That(cameraA.rect, Is.EqualTo(rectA),
                    "後続の cameraB アサインで cameraA.rect が変更されてはならない (Req 4.4)。");
                Assert.That(cameraB.rect, Is.EqualTo(rectB),
                    "cameraB は明示指定された rectB を保持する (Req 2.3 / 4.1)。");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(goA);
                UnityEngine.Object.DestroyImmediate(goB);
            }
        }

        [Test]
        public void AssignCamera_TwoDifferentCamerasOnSameIndex_LatestCameraIsTrackedInSlot()
        {
            // 設計モデル: 各論理番号は高々 1 つの AssignmentSlot を持つ (design line 393)。
            // 「直近 Camera が主、他は補助 (=スロット非追跡)」モデルに沿って、最後にアサインされた
            // Camera のみがスロットに追跡される。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1 });
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var goA = new GameObject("CameraLatestA");
            var goB = new GameObject("CameraLatestB");
            try
            {
                var cameraA = goA.AddComponent<Camera>();
                var cameraB = goB.AddComponent<Camera>();
                var rectA = new Rect(0f, 0f, 0.5f, 1f);
                var rectB = new Rect(0.5f, 0f, 0.5f, 1f);

                assigner.AssignCamera(cameraA, 0, rectA);
                assigner.AssignCamera(cameraB, 0, rectB);

                // 直近 Camera (B) がスロットの主として追跡される。
                Assert.That(assigner.Slots.TryGet(0, out var slot), Is.True);
                Assert.That(slot, Is.InstanceOf<CameraSlot>());
                var cameraSlot = (CameraSlot)slot;
                Assert.That(cameraSlot.Camera, Is.SameAs(cameraB));
                Assert.That(cameraSlot.ViewportRect, Is.EqualTo((Rect?)rectB));

                // 副次インデックス (Camera → 論理番号集合) も B のみが残り、A は除外されている。
                Assert.That(
                    assigner.Slots.GetCameraLogicalIndexes(cameraB),
                    Is.EquivalentTo(new[] { 0 }));
                Assert.That(
                    assigner.Slots.GetCameraLogicalIndexes(cameraA),
                    Is.Empty,
                    "差し替えられた cameraA は副次インデックスから除外されている。");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(goA);
                UnityEngine.Object.DestroyImmediate(goB);
            }
        }

        [Test]
        public void AssignCamera_TwoDifferentCamerasOnSameIndex_EmitsReleaseBeforeNewAssignCamera()
        {
            // design line 230: 既存スロットに対する差し替え (Camera→RT, RT→Camera, 異なる Camera)
            // では先に ISpoutSenderStore.Release(index) を呼び、その後に新規接続を行う (Req 6.4)。
            // 異なる Camera を同一論理番号にアサインする場合、呼び出し順序は
            //   1) AssignCamera(idx, name, A)   -- 1 回目アサイン
            //   2) Release(idx)                 -- 差し替え前の解放 (先行)
            //   3) AssignCamera(idx, name, B)   -- 新規 Camera 接続
            // となる。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1, 2 });
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var goA = new GameObject("CameraStoreSeqA");
            var goB = new GameObject("CameraStoreSeqB");
            try
            {
                var cameraA = goA.AddComponent<Camera>();
                var cameraB = goB.AddComponent<Camera>();
                var rectA = new Rect(0f, 0f, 0.5f, 1f);
                var rectB = new Rect(0.5f, 0f, 0.5f, 1f);

                assigner.AssignCamera(cameraA, 1, rectA);
                assigner.AssignCamera(cameraB, 1, rectB);

                // 計 3 回の呼び出し (AssignCamera A → Release → AssignCamera B)。
                Assert.That(store.Calls.Count, Is.EqualTo(3),
                    "異なる Camera 差し替え時は AssignCamera(A) → Release → AssignCamera(B) の 3 回。");
                Assert.That(
                    store.CountOf(FakeSpoutSenderStore.CallKind.AssignCamera),
                    Is.EqualTo(2));
                Assert.That(
                    store.CountOf(FakeSpoutSenderStore.CallKind.Release),
                    Is.EqualTo(1));

                // 順序: AssignCamera(A) → Release(1) → AssignCamera(B)
                Assert.That(store.Calls[0].Kind, Is.EqualTo(FakeSpoutSenderStore.CallKind.AssignCamera));
                Assert.That(store.Calls[0].DisplayIndex, Is.EqualTo(1));
                Assert.That(store.Calls[0].Camera, Is.SameAs(cameraA));

                Assert.That(store.Calls[1].Kind, Is.EqualTo(FakeSpoutSenderStore.CallKind.Release),
                    "差し替え時は新規 AssignCamera より Release が先行する (design line 230)。");
                Assert.That(store.Calls[1].DisplayIndex, Is.EqualTo(1));

                Assert.That(store.Calls[2].Kind, Is.EqualTo(FakeSpoutSenderStore.CallKind.AssignCamera));
                Assert.That(store.Calls[2].DisplayIndex, Is.EqualTo(1));
                Assert.That(store.Calls[2].Camera, Is.SameAs(cameraB));
                Assert.That(
                    store.Calls[2].SenderName,
                    Is.EqualTo(SenderNamingPolicy.Default.Resolve(1)),
                    "差し替え後も同一センダー名 (SenderNamingPolicy.Default.Resolve) が用いられる。");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(goA);
                UnityEngine.Object.DestroyImmediate(goB);
            }
        }

        [Test]
        public void AssignCamera_TwoDifferentCamerasOnSameIndex_OtherIndexUntouched()
        {
            // 異なる Camera 差し替えは対象論理番号のみに作用し、他の論理番号スロットには影響しない
            // (Req 7.5 のスロット独立性に整合)。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1 });
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var goOther = new GameObject("CameraIsolatedIdx0");
            var goA = new GameObject("CameraSwapA");
            var goB = new GameObject("CameraSwapB");
            try
            {
                var cameraOther = goOther.AddComponent<Camera>();
                var cameraA = goA.AddComponent<Camera>();
                var cameraB = goB.AddComponent<Camera>();

                assigner.AssignCamera(cameraOther, 0, null);
                assigner.AssignCamera(cameraA, 1, new Rect(0f, 0f, 0.5f, 1f));
                assigner.AssignCamera(cameraB, 1, new Rect(0.5f, 0f, 0.5f, 1f));

                // 論理番号 0 のスロットは cameraOther のまま、Release も発火していない。
                Assert.That(assigner.Slots.TryGet(0, out var slot0), Is.True);
                Assert.That(((CameraSlot)slot0).Camera, Is.SameAs(cameraOther));

                // 1 番号への差し替えで Release が発生したのは index 1 のみ。
                var releaseCalls = new System.Collections.Generic.List<int>();
                foreach (var call in store.Calls)
                {
                    if (call.Kind == FakeSpoutSenderStore.CallKind.Release)
                    {
                        releaseCalls.Add(call.DisplayIndex);
                    }
                }
                Assert.That(releaseCalls, Is.EquivalentTo(new[] { 1 }),
                    "異なる Camera 差し替えは対象論理番号のみに作用する。");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(goOther);
                UnityEngine.Object.DestroyImmediate(goA);
                UnityEngine.Object.DestroyImmediate(goB);
            }
        }
    }
}
