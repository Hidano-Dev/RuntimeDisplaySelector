using System;
using NUnit.Framework;
using UnityEngine;

namespace Hidano.RuntimeDisplaySelector.Assignment.Tests
{
    /// <summary>
    /// <see cref="MirrorIntermediateManager"/> の中間 RenderTexture 確保 / Camera.targetTexture 切替 /
    /// 参照カウント開始ロジック (タスク 9.2 / Req 7.1 / 7.2) を検証する EditMode テスト。
    /// </summary>
    /// <remarks>
    /// <para>
    /// 検証対象 (task 9.2 範囲):
    /// (1) 初回 <c>EnsureMirrorTexture</c> 呼び出しで R8G8B8A8 UNorm 相当 (
    /// <see cref="RenderTextureFormat.ARGB32"/>) のフォーマット・指定 Width/Height で
    /// 中間 <see cref="RenderTexture"/> が 1 つ生成されること、
    /// (2) <see cref="Camera.targetTexture"/> がその中間 RT に設定されること、
    /// (3) 参照カウントが 1 つ目のミラー化から開始 (最初の Acquire で <c>RefCount = 1</c>)、
    /// (4) 同一 Camera への後続呼び出しは既存ハンドルを共有しリサイズしない (R-C / design line 543) こと。
    /// </para>
    /// <para>
    /// 解放経路 (refCount=0 到達時の RT 破棄、targetTexture を <c>null</c> に戻す) は task 9.6 の責務。
    /// </para>
    /// </remarks>
    public sealed class MirrorIntermediateManagerTests
    {
        [Test]
        public void EnsureMirrorTexture_FirstCall_AllocatesRenderTextureWithSpecifiedDimensionsAndFormat()
        {
            // Req 7.2: 中間 RT は R8G8B8A8 UNorm 相当 (RenderTextureFormat.ARGB32) のフォーマットで、
            // 指定 Width / Height で生成される。
            var go = new GameObject("MirrorAllocCam");
            MirrorIntermediateManager manager = null;
            try
            {
                var camera = go.AddComponent<Camera>();
                manager = new MirrorIntermediateManager();

                var handle = manager.EnsureMirrorTexture(camera, 1920, 1080);

                Assert.That(handle, Is.Not.Null);
                Assert.That(handle.Rt, Is.Not.Null);
                Assert.That(handle.Rt.width, Is.EqualTo(1920),
                    "中間 RT は呼び出し側が指定した Width を採用する (Req 7.2 / R-C)。");
                Assert.That(handle.Rt.height, Is.EqualTo(1080),
                    "中間 RT は呼び出し側が指定した Height を採用する (Req 7.2 / R-C)。");
                Assert.That(handle.Rt.format, Is.EqualTo(RenderTextureFormat.ARGB32),
                    "中間 RT のフォーマットは R8G8B8A8 UNorm 相当 (ARGB32) である (Req 7.2 / spout-sender-integration Req 8.1)。");
            }
            finally
            {
                manager?.Dispose();
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void EnsureMirrorTexture_FirstCall_SwapsCameraTargetTextureToIntermediateRt()
        {
            // Req 7.1: ミラー検知時に Camera.targetTexture を中間 RT に設定する。
            var go = new GameObject("MirrorSwapCam");
            MirrorIntermediateManager manager = null;
            try
            {
                var camera = go.AddComponent<Camera>();
                Assert.That(camera.targetTexture, Is.Null,
                    "前提: ミラー検知前の Camera.targetTexture は null である。");

                manager = new MirrorIntermediateManager();
                var handle = manager.EnsureMirrorTexture(camera, 800, 600);

                Assert.That(camera.targetTexture, Is.SameAs(handle.Rt),
                    "Camera.targetTexture は中間 RT (handle.Rt) に差し替えられる (Req 7.1)。");
                Assert.That(handle.OriginalTargetTexture, Is.Null,
                    "差し替え前の targetTexture (null) はハンドルに退避される。");
            }
            finally
            {
                manager?.Dispose();
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void EnsureMirrorTexture_FirstCall_StartsReferenceCountAtOne()
        {
            // タスク 9.2 観測条件: 中間 RT の参照カウントを 1 つ目のミラー化から開始する。
            // 初回 Acquire で RefCount = 1。
            var go = new GameObject("MirrorRefCountCam");
            MirrorIntermediateManager manager = null;
            try
            {
                var camera = go.AddComponent<Camera>();
                manager = new MirrorIntermediateManager();

                var handle = manager.EnsureMirrorTexture(camera, 1280, 720);

                Assert.That(handle.RefCount, Is.EqualTo(1),
                    "初回 EnsureMirrorTexture の RefCount は 1 (1 つ目のミラー化から開始)。");
            }
            finally
            {
                manager?.Dispose();
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void EnsureMirrorTexture_SecondCallSameCamera_ReusesExistingHandleAndIncrementsRefCount()
        {
            // 同一 Camera に対する 2 回目の EnsureMirrorTexture は新規 RT を生成せず、
            // 既存ハンドルを共有して RefCount を加算する (Req 7.1 の「1 Camera につき 1 中間 RT」を満たす)。
            var go = new GameObject("MirrorReuseCam");
            MirrorIntermediateManager manager = null;
            try
            {
                var camera = go.AddComponent<Camera>();
                manager = new MirrorIntermediateManager();

                var first = manager.EnsureMirrorTexture(camera, 1920, 1080);
                var second = manager.EnsureMirrorTexture(camera, 800, 600);

                Assert.That(second, Is.SameAs(first),
                    "同一 Camera への後続呼び出しは既存ハンドルを返す (1 Camera につき 1 中間 RT)。");
                Assert.That(second.Rt.width, Is.EqualTo(1920),
                    "後続呼び出しの異解像度指定でもリサイズせず、最初の解像度を維持する (R-C / design line 543)。");
                Assert.That(second.Rt.height, Is.EqualTo(1080));
                Assert.That(second.RefCount, Is.EqualTo(2),
                    "2 回目の Acquire で RefCount は 2 に進む (1 → 2)。");
            }
            finally
            {
                manager?.Dispose();
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void EnsureMirrorTexture_DifferentCameras_AllocatesIndependentRts()
        {
            // 別 Camera は別ハンドルで管理される。副次インデックスは Camera キー。
            var goA = new GameObject("MirrorIndepA");
            var goB = new GameObject("MirrorIndepB");
            MirrorIntermediateManager manager = null;
            try
            {
                var cameraA = goA.AddComponent<Camera>();
                var cameraB = goB.AddComponent<Camera>();
                manager = new MirrorIntermediateManager();

                var handleA = manager.EnsureMirrorTexture(cameraA, 1920, 1080);
                var handleB = manager.EnsureMirrorTexture(cameraB, 800, 600);

                Assert.That(handleB, Is.Not.SameAs(handleA),
                    "別 Camera は別ハンドル / 別 RT で管理される。");
                Assert.That(handleA.Rt, Is.Not.SameAs(handleB.Rt));
                Assert.That(cameraA.targetTexture, Is.SameAs(handleA.Rt));
                Assert.That(cameraB.targetTexture, Is.SameAs(handleB.Rt));
            }
            finally
            {
                manager?.Dispose();
                UnityEngine.Object.DestroyImmediate(goA);
                UnityEngine.Object.DestroyImmediate(goB);
            }
        }

        [Test]
        public void TryGetHandle_BeforeAcquire_ReturnsFalse()
        {
            var go = new GameObject("MirrorTryGetCam");
            MirrorIntermediateManager manager = null;
            try
            {
                var camera = go.AddComponent<Camera>();
                manager = new MirrorIntermediateManager();

                var found = manager.TryGetHandle(camera, out var handle);

                Assert.That(found, Is.False);
                Assert.That(handle, Is.Null);
            }
            finally
            {
                manager?.Dispose();
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void TryGetHandle_AfterAcquire_ReturnsExistingHandle()
        {
            var go = new GameObject("MirrorTryGetAfterCam");
            MirrorIntermediateManager manager = null;
            try
            {
                var camera = go.AddComponent<Camera>();
                manager = new MirrorIntermediateManager();
                var acquired = manager.EnsureMirrorTexture(camera, 1920, 1080);

                var found = manager.TryGetHandle(camera, out var handle);

                Assert.That(found, Is.True);
                Assert.That(handle, Is.SameAs(acquired));
            }
            finally
            {
                manager?.Dispose();
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void EnsureMirrorTexture_NullCamera_ThrowsArgumentNullException()
        {
            using (var manager = new MirrorIntermediateManager())
            {
                Assert.Throws<ArgumentNullException>(() =>
                    manager.EnsureMirrorTexture(null, 1920, 1080));
            }
        }

        // ======== タスク 9.6: ミラー送出の解除と中間 RT の参照カウント解放 ========

        [Test]
        public void OnCameraUnassigned_DecrementsRefCountAndKeepsRtWhenMoreThanZero()
        {
            // タスク 9.6: 2 つ取得 (RefCount=2) → 1 つ解除 → RefCount=1 / 中間 RT 維持。
            var go = new GameObject("MirrorOnUnassignKeepCam");
            MirrorIntermediateManager manager = null;
            try
            {
                var camera = go.AddComponent<Camera>();
                manager = new MirrorIntermediateManager();

                manager.EnsureMirrorTexture(camera, 1920, 1080); // RefCount=1
                manager.EnsureMirrorTexture(camera, 1920, 1080); // RefCount=2

                var reachedZero = manager.OnCameraUnassigned(camera);

                Assert.That(reachedZero, Is.False,
                    "RefCount > 0 のため戻り値は false (= 中間 RT は破棄されない)。");
                Assert.That(manager.TryGetHandle(camera, out var handle), Is.True,
                    "中間 RT ハンドルは維持される。");
                Assert.That(handle.RefCount, Is.EqualTo(1),
                    "RefCount は 2 → 1 に減算される。");
                Assert.That(camera.targetTexture, Is.SameAs(handle.Rt),
                    "中間 RT が維持されるため Camera.targetTexture も維持される。");
            }
            finally
            {
                manager?.Dispose();
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void OnCameraUnassigned_DestroysRtAndRestoresTargetTextureWhenRefCountReachesZero()
        {
            // タスク 9.6: 1 つ取得 (RefCount=1) → 1 つ解除 → RefCount=0 → 中間 RT 破棄 + targetTexture 復元。
            var go = new GameObject("MirrorOnUnassignDestroyCam");
            MirrorIntermediateManager manager = null;
            try
            {
                var camera = go.AddComponent<Camera>();
                manager = new MirrorIntermediateManager();

                var handle = manager.EnsureMirrorTexture(camera, 1920, 1080); // RefCount=1
                Assert.That(camera.targetTexture, Is.SameAs(handle.Rt),
                    "前提: targetTexture は中間 RT を指す。");

                var reachedZero = manager.OnCameraUnassigned(camera);

                Assert.That(reachedZero, Is.True,
                    "RefCount=0 到達のため戻り値は true (= 中間 RT が破棄された)。");
                Assert.That(manager.TryGetHandle(camera, out _), Is.False,
                    "中間 RT ハンドルは MirrorManager から除外される。");
                Assert.That(camera.targetTexture, Is.Null,
                    "Camera.targetTexture はミラー化前の退避値 (= null) に復元される (タスク 9.6 観測条件)。");
            }
            finally
            {
                manager?.Dispose();
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void OnCameraUnassigned_RestoresPreExistingTargetTextureWhenRefCountReachesZero()
        {
            // タスク 9.6: ミラー化前の Camera.targetTexture が非 null だった場合、
            // RefCount=0 到達時は退避値 (= ミラー化前の値) に復元される。
            var go = new GameObject("MirrorOnUnassignRestorePrevCam");
            RenderTexture preExisting = null;
            MirrorIntermediateManager manager = null;
            try
            {
                var camera = go.AddComponent<Camera>();
                preExisting = new RenderTexture(64, 64, 0);
                preExisting.Create();
                camera.targetTexture = preExisting;

                manager = new MirrorIntermediateManager();
                var handle = manager.EnsureMirrorTexture(camera, 1920, 1080);
                Assert.That(camera.targetTexture, Is.SameAs(handle.Rt));
                Assert.That(handle.OriginalTargetTexture, Is.SameAs(preExisting),
                    "前提: 事前 targetTexture が退避されている。");

                manager.OnCameraUnassigned(camera);

                Assert.That(camera.targetTexture, Is.SameAs(preExisting),
                    "RefCount=0 到達時は退避値 (ミラー化前の値) を Camera.targetTexture に復元する。");
            }
            finally
            {
                // Camera を先に破棄 (targetTexture 参照を切る) してから RT を破棄する。
                manager?.Dispose();
                UnityEngine.Object.DestroyImmediate(go);
                if (preExisting != null) UnityEngine.Object.DestroyImmediate(preExisting);
            }
        }

        [Test]
        public void OnCameraUnassigned_OnUnregisteredCamera_IsNoOpAndReturnsFalse()
        {
            // 該当 Camera にハンドルが無い場合は no-op で false を返す
            // (Camera モード単独アサインの解除など、ミラー状態でない経路で安全に呼べる)。
            var go = new GameObject("MirrorOnUnassignNoopCam");
            MirrorIntermediateManager manager = null;
            try
            {
                var camera = go.AddComponent<Camera>();
                manager = new MirrorIntermediateManager();

                var reachedZero = manager.OnCameraUnassigned(camera);

                Assert.That(reachedZero, Is.False,
                    "未登録 Camera への OnCameraUnassigned は no-op で false を返す。");
                Assert.That(camera.targetTexture, Is.Null,
                    "未登録 Camera への呼び出しは Camera.targetTexture を変更しない。");
            }
            finally
            {
                manager?.Dispose();
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void OnCameraUnassigned_NullCamera_ReturnsFalseWithoutThrow()
        {
            // ReferenceEquals(camera, null) が true の場合は no-op で false を返す。
            using (var manager = new MirrorIntermediateManager())
            {
                bool reachedZero = false;
                Assert.DoesNotThrow(() => reachedZero = manager.OnCameraUnassigned(null));
                Assert.That(reachedZero, Is.False);
            }
        }

        [Test]
        public void OnCameraUnassigned_AfterMultipleAcquires_DestroysOnlyOnLastDecrement()
        {
            // 3 取得 → 3 解除でのみ RefCount=0 到達 / RT 破棄。
            var go = new GameObject("MirrorOnUnassignMultiCam");
            MirrorIntermediateManager manager = null;
            try
            {
                var camera = go.AddComponent<Camera>();
                manager = new MirrorIntermediateManager();

                manager.EnsureMirrorTexture(camera, 1920, 1080);
                manager.EnsureMirrorTexture(camera, 1920, 1080);
                manager.EnsureMirrorTexture(camera, 1920, 1080);

                Assert.That(manager.OnCameraUnassigned(camera), Is.False,
                    "1 回目の解除 (3 → 2): 中間 RT は破棄されない。");
                Assert.That(manager.OnCameraUnassigned(camera), Is.False,
                    "2 回目の解除 (2 → 1): 中間 RT は破棄されない。");
                Assert.That(manager.OnCameraUnassigned(camera), Is.True,
                    "3 回目の解除 (1 → 0): 中間 RT が破棄される。");

                Assert.That(manager.TryGetHandle(camera, out _), Is.False);
                Assert.That(camera.targetTexture, Is.Null);
            }
            finally
            {
                manager?.Dispose();
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void EnsureMirrorTexture_PreservesPreExistingTargetTextureForLaterRestoration()
        {
            // ユーザが事前に設定していた targetTexture は OriginalTargetTexture に退避され、
            // task 9.6 (refCount=0 到達時) の復元に利用可能となる。
            var go = new GameObject("MirrorPreservePrevCam");
            RenderTexture preExisting = null;
            MirrorIntermediateManager manager = null;
            try
            {
                var camera = go.AddComponent<Camera>();
                preExisting = new RenderTexture(64, 64, 0);
                preExisting.Create();
                camera.targetTexture = preExisting;

                manager = new MirrorIntermediateManager();
                var handle = manager.EnsureMirrorTexture(camera, 1920, 1080);

                Assert.That(handle.OriginalTargetTexture, Is.SameAs(preExisting),
                    "差し替え前の targetTexture はハンドルに退避され、後続の解放時 (task 9.6) で復元できる。");
                Assert.That(camera.targetTexture, Is.SameAs(handle.Rt),
                    "中間 RT への差し替えは事前 targetTexture の有無に関わらず実施される。");
            }
            finally
            {
                // Camera を先に破棄して targetTexture 参照を切ってから preExisting RT を破棄する
                // (Unity が「targetTexture に設定中の RT を Destroy した」警告を出さないため)。
                manager?.Dispose();
                UnityEngine.Object.DestroyImmediate(go);
                if (preExisting != null) UnityEngine.Object.DestroyImmediate(preExisting);
            }
        }
    }
}
