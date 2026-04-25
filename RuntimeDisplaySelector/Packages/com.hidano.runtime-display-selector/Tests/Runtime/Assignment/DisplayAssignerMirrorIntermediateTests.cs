using NUnit.Framework;
using UnityEngine;
using Hidano.RuntimeDisplaySelector.Assignment.Tests.Support;

namespace Hidano.RuntimeDisplaySelector.Assignment.Tests
{
    /// <summary>
    /// <see cref="DisplayAssigner.AssignCamera"/> がミラー検知時に
    /// <see cref="MirrorIntermediateManager"/> を介して中間 RenderTexture を確保し、
    /// <see cref="Camera.targetTexture"/> を中間 RT に切替えることを検証する EditMode テスト
    /// (タスク 9.2 / Req 7.1 / 7.2)。
    /// </summary>
    /// <remarks>
    /// <para>
    /// 実 <see cref="UnityEngine.Camera"/> を生成し、同一 Camera に対する 2 回目の
    /// <see cref="DisplayAssigner.AssignCamera"/> でミラー検知が発火した時点で、
    /// 最初のミラー先論理番号 (= 既存アサインの論理番号) の <see cref="DisplayInfo.Width"/> /
    /// <see cref="DisplayInfo.Height"/> を採用した中間 RT が生成され、
    /// <c>camera.targetTexture</c> が当該 RT に向くことを観測する (タスク 9.2 観測条件)。
    /// </para>
    /// <para>
    /// 本テストは task 9.2 のスコープ (中間 RT 確保 + targetTexture 切替 + 参照カウント開始) のみを
    /// 検証する。<see cref="ISpoutSenderStore"/> 側のモード切替 (Camera→Texture) は task 9.3、
    /// 参照カウント解放経路は task 9.6 の責務であり、本テストでは観測対象としない。
    /// </para>
    /// </remarks>
    public sealed class DisplayAssignerMirrorIntermediateTests
    {
        [Test]
        public void AssignCamera_MirrorDetected_AllocatesIntermediateRtAndSwapsTargetTexture()
        {
            // タスク 9.2 観測条件: 同一 Camera を異なる論理番号 0 / 1 に順次アサインすると、
            // 2 回目アサイン時にミラー検知が発火し、中間 RT が生成され camera.targetTexture が
            // その RT に設定される。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1 }, 1920, 1080);
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var go = new GameObject("MirrorIntegrationCam");
            try
            {
                var camera = go.AddComponent<Camera>();
                Assert.That(camera.targetTexture, Is.Null,
                    "前提: 初期 Camera.targetTexture は null。");

                // 1 回目: 通常の Camera モードアサイン (ミラーではない)。
                assigner.AssignCamera(camera, 0, null);
                Assert.That(camera.targetTexture, Is.Null,
                    "1 回目アサイン (非ミラー) では Camera.targetTexture を変更しない。");

                // 2 回目: 同一 Camera を異なる論理番号 1 にアサイン → ミラー検知。
                assigner.AssignCamera(camera, 1, null);

                Assert.That(camera.targetTexture, Is.Not.Null,
                    "ミラー検知時に中間 RT が camera.targetTexture へ設定される (Req 7.1)。");
                Assert.That(camera.targetTexture.width, Is.EqualTo(1920),
                    "中間 RT は最初のミラー先論理番号 (既存アサイン番号 0) の Width を採用する (Req 7.2)。");
                Assert.That(camera.targetTexture.height, Is.EqualTo(1080),
                    "中間 RT は最初のミラー先論理番号 (既存アサイン番号 0) の Height を採用する (Req 7.2)。");
                Assert.That(camera.targetTexture.format, Is.EqualTo(RenderTextureFormat.ARGB32),
                    "中間 RT のフォーマットは R8G8B8A8 UNorm 相当 (ARGB32) (Req 7.2)。");
            }
            finally
            {
                assigner.MirrorManager.Dispose();
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void AssignCamera_MirrorDetected_UsesFirstMirroredIndexResolution_NotNewIndex()
        {
            // 中間 RT の解像度は「最初にミラー化された論理番号 (= 既存アサイン番号 A)」の
            // DisplayInfo.Width/Height を採用する。新規番号 B の解像度ではない (R-C / design line 543)。
            // 検証のため index 0 を 800x600、index 1 を 1920x1080 として個別解像度を設定する。
            var provider = new InMemoryDisplayInfoProvider();
            provider.Configure(new[]
            {
                new DisplayInfo(0, "FirstMirrored", 800, 600),
                new DisplayInfo(1, "NewMirrorDest", 1920, 1080),
            });
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var go = new GameObject("MirrorResolutionCam");
            try
            {
                var camera = go.AddComponent<Camera>();

                assigner.AssignCamera(camera, 0, null); // A: 既存アサイン (800x600)
                assigner.AssignCamera(camera, 1, null); // B: ミラー検知 (1920x1080 だが採用しない)

                Assert.That(camera.targetTexture, Is.Not.Null);
                Assert.That(camera.targetTexture.width, Is.EqualTo(800),
                    "中間 RT は最初にミラー化された論理番号 0 (= A) の Width を採用する (R-C)。");
                Assert.That(camera.targetTexture.height, Is.EqualTo(600),
                    "中間 RT は最初にミラー化された論理番号 0 (= A) の Height を採用する (R-C)。");
            }
            finally
            {
                assigner.MirrorManager.Dispose();
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void AssignCamera_NonMirror_DoesNotAllocateIntermediateRt()
        {
            // 単独アサイン (ミラーでない) では中間 RT を確保しない。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1 });
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var go = new GameObject("NonMirrorCam");
            try
            {
                var camera = go.AddComponent<Camera>();

                assigner.AssignCamera(camera, 0, null);

                Assert.That(camera.targetTexture, Is.Null,
                    "非ミラー (単独) アサインでは Camera.targetTexture を変更しない (Req 2.4)。");
                Assert.That(
                    assigner.MirrorManager.TryGetHandle(camera, out _),
                    Is.False,
                    "非ミラー時は中間 RT を確保しない。");
            }
            finally
            {
                assigner.MirrorManager.Dispose();
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void AssignCamera_MirrorDetected_ReferenceCountStartsAtTwo()
        {
            // タスク 9.2 観測条件: 中間 RT の参照カウントを 1 つ目のミラー化から開始する。
            // 初回ミラー検知時 (A と B の両方が中間 RT を経由する) の RefCount は 2。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1 }, 1920, 1080);
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var go = new GameObject("MirrorRefCountIntegrationCam");
            try
            {
                var camera = go.AddComponent<Camera>();

                assigner.AssignCamera(camera, 0, null);
                assigner.AssignCamera(camera, 1, null);

                Assert.That(
                    assigner.MirrorManager.TryGetHandle(camera, out var handle),
                    Is.True,
                    "ミラー検知時に中間 RT ハンドルが登録される。");
                Assert.That(handle.RefCount, Is.EqualTo(2),
                    "初回ミラー検知時の RefCount は 2 (既存番号 A と新規番号 B の両方が中間 RT を参照)。");
            }
            finally
            {
                assigner.MirrorManager.Dispose();
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void AssignCamera_MirrorDetected_ThirdLogicalIndexIncrementsRefCountByOne()
        {
            // 3 つ目の論理番号への追加ミラーアサインは中間 RT を再利用し、RefCount を +1 する。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1, 2 }, 1920, 1080);
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var go = new GameObject("MirrorRefCountThreeCam");
            try
            {
                var camera = go.AddComponent<Camera>();

                assigner.AssignCamera(camera, 0, null);
                assigner.AssignCamera(camera, 1, null); // ミラー初回検知 → RefCount=2
                assigner.AssignCamera(camera, 2, null); // 追加 → RefCount=3

                Assert.That(
                    assigner.MirrorManager.TryGetHandle(camera, out var handle),
                    Is.True);
                Assert.That(handle.RefCount, Is.EqualTo(3),
                    "3 つ目の追加ミラーアサインで RefCount は 3 になる (=既存 RT を共有)。");
                // 解像度は最初のミラー化時に採用された値で固定される (リサイズしない)。
                Assert.That(handle.Rt.width, Is.EqualTo(1920));
                Assert.That(handle.Rt.height, Is.EqualTo(1080));
            }
            finally
            {
                assigner.MirrorManager.Dispose();
                UnityEngine.Object.DestroyImmediate(go);
            }
        }
    }
}
