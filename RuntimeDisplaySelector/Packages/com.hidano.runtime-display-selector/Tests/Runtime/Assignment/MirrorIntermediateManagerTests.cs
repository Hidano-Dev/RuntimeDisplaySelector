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
