using NUnit.Framework;
using UnityEngine;
using Hidano.RuntimeDisplaySelector.Assignment.Tests.Support;

namespace Hidano.RuntimeDisplaySelector.Assignment.Tests
{
    /// <summary>
    /// ミラー送出中の <see cref="DisplayAssigner.Unassign"/> 時の
    /// 中間 RenderTexture 参照カウント解放と <see cref="Camera.targetTexture"/> 遷移
    /// (タスク 9.6 / Req 7.6) を検証する EditMode テスト。
    /// </summary>
    /// <remarks>
    /// <para>
    /// 観測対象 (タスク 9.6):
    /// </para>
    /// <list type="number">
    ///   <item>
    ///     2 番号にミラー中の片方を <see cref="DisplayAssigner.Unassign"/> すると、
    ///     中間 RT は破棄されず (<see cref="IntermediateTextureHandle.RefCount"/> = 1 残る)、
    ///     <see cref="Camera.targetTexture"/> も中間 RT を保持し続ける。
    ///   </item>
    ///   <item>
    ///     残り 1 つも <see cref="DisplayAssigner.Unassign"/> すると、
    ///     中間 RT が破棄され (<see cref="MirrorIntermediateManager.TryGetHandle"/> が <c>false</c>)、
    ///     <see cref="Camera.targetTexture"/> が <c>null</c> (= ミラー化前の値) に戻る。
    ///   </item>
    ///   <item>
    ///     3 番号ミラー時の 1 番号 <see cref="DisplayAssigner.Unassign"/> では
    ///     <see cref="IntermediateTextureHandle.RefCount"/> が +1 から -1 (= 2) に進み、
    ///     中間 RT は維持される。
    ///   </item>
    ///   <item>
    ///     <see cref="DisplayAssigner.Unassign"/> 自体の責務 (Req 6.1):
    ///     ミラー解除でも <see cref="ISpoutSenderStore.Release"/> は対象論理番号に対して 1 回呼ばれる。
    ///   </item>
    /// </list>
    /// </remarks>
    public sealed class DisplayAssignerMirrorUnassignTests
    {
        [Test]
        public void Unassign_OneOfTwoMirroredIndexes_KeepsIntermediateRtAndDecrementsRefCountToOne()
        {
            // タスク 9.6 観測条件 1: 2 番号ミラー中の片方 (B = 1) を Unassign すると
            // 中間 RT は破棄されず RefCount=1 で維持される (A = 0 が残存)。
            // Camera.targetTexture は中間 RT を保持し続ける。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1 }, 1920, 1080);
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var go = new GameObject("MirrorUnassignPartialCam");
            try
            {
                var camera = go.AddComponent<Camera>();

                assigner.AssignCamera(camera, 0, null);
                assigner.AssignCamera(camera, 1, null); // ミラー検知 → RefCount=2

                Assert.That(
                    assigner.MirrorManager.TryGetHandle(camera, out var handleBeforeUnassign),
                    Is.True,
                    "前提: ミラー検知後は中間 RT ハンドルが登録されている。");
                Assert.That(handleBeforeUnassign.RefCount, Is.EqualTo(2),
                    "前提: 初回ミラー検知の RefCount は 2。");

                var rtBeforeUnassign = camera.targetTexture;
                Assert.That(rtBeforeUnassign, Is.Not.Null,
                    "前提: ミラー検知後 Camera.targetTexture は中間 RT を指す。");

                store.ResetRecording();

                // ミラー中の片方 (B = 1) を解除。
                assigner.Unassign(1);

                Assert.That(
                    assigner.MirrorManager.TryGetHandle(camera, out var handleAfterUnassign),
                    Is.True,
                    "Req 7.6: 1 つ目の Unassign では中間 RT ハンドルは保持される (最後ではない)。");
                Assert.That(handleAfterUnassign.RefCount, Is.EqualTo(1),
                    "Req 7.6 / タスク 9.6: 1 つ目の Unassign で RefCount が 2 → 1 に減算される。");
                Assert.That(camera.targetTexture, Is.SameAs(rtBeforeUnassign),
                    "Req 7.6: 中間 RT が破棄されない以上、Camera.targetTexture は維持される。");

                // 副次的観測: スロットからは B (= 1) のみ削除される。
                Assert.That(assigner.Slots.TryGet(1, out _), Is.False,
                    "Unassign 対象論理番号 1 のスロットは削除される (Req 6.2)。");
                Assert.That(assigner.Slots.TryGet(0, out var slotA), Is.True,
                    "他の論理番号 0 のスロットは影響を受けない (Req 7.5)。");
                Assert.That(slotA, Is.InstanceOf<CameraSlot>());
                Assert.That(((CameraSlot)slotA).Camera, Is.SameAs(camera));

                // Req 6.1: 対象論理番号への Release が 1 回呼ばれる (ミラーでも変わらない)。
                Assert.That(
                    store.CountOf(FakeSpoutSenderStore.CallKind.Release),
                    Is.EqualTo(1),
                    "Req 6.1 / Req 7.6: Unassign は対象論理番号への Release を 1 回呼ぶ。");
                Assert.That(store.Calls[0].DisplayIndex, Is.EqualTo(1));
            }
            finally
            {
                assigner.MirrorManager.Dispose();
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void Unassign_LastOfTwoMirroredIndexes_DestroysIntermediateRtAndRestoresTargetTextureToNull()
        {
            // タスク 9.6 観測条件 2: 2 番号ミラー → 1 つを解除 → 残り 1 つも解除した時点で
            // 中間 RT が破棄され、Camera.targetTexture が null (= ミラー化前の値) に戻る。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1 }, 1920, 1080);
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var go = new GameObject("MirrorUnassignFinalCam");
            try
            {
                var camera = go.AddComponent<Camera>();
                Assert.That(camera.targetTexture, Is.Null,
                    "前提: 初期 Camera.targetTexture は null。");

                assigner.AssignCamera(camera, 0, null);
                assigner.AssignCamera(camera, 1, null); // ミラー検知 → RefCount=2

                Assert.That(camera.targetTexture, Is.Not.Null,
                    "前提: ミラー検知後 Camera.targetTexture は中間 RT を指す。");

                // 1 つ目の Unassign (B = 1): RefCount=1
                assigner.Unassign(1);
                Assert.That(camera.targetTexture, Is.Not.Null,
                    "1 つ目の Unassign では中間 RT は維持される。");

                // 2 つ目 (= 最後) の Unassign (A = 0): RefCount=0 → 中間 RT 破棄
                assigner.Unassign(0);

                Assert.That(camera.targetTexture, Is.Null,
                    "Req 7.6 / タスク 9.6 観測条件: 最後のミラー送出先解除で "
                    + "Camera.targetTexture は null (= ミラー化前の退避値) に戻る。");
                Assert.That(
                    assigner.MirrorManager.TryGetHandle(camera, out _),
                    Is.False,
                    "Req 7.6: 最後の Unassign で中間 RT ハンドルは MirrorManager から除外される。");

                // 副次的観測: スロットも全て削除されている。
                Assert.That(assigner.Slots.Count, Is.EqualTo(0));
            }
            finally
            {
                assigner.MirrorManager.Dispose();
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void Unassign_OneOfThreeMirroredIndexes_KeepsIntermediateRtAndDecrementsRefCount()
        {
            // 3 番号ミラー (RefCount=3) で 1 つ Unassign → RefCount=2 / 中間 RT 維持。
            // 中間 RT は最初のミラー化時に採用された解像度を維持する (R-C / リサイズしない)。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1, 2 }, 1920, 1080);
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var go = new GameObject("MirrorUnassignThreeCam");
            try
            {
                var camera = go.AddComponent<Camera>();

                assigner.AssignCamera(camera, 0, null);
                assigner.AssignCamera(camera, 1, null); // ミラー初回 → RefCount=2
                assigner.AssignCamera(camera, 2, null); // 追加 → RefCount=3

                Assert.That(
                    assigner.MirrorManager.TryGetHandle(camera, out var handleBefore),
                    Is.True);
                Assert.That(handleBefore.RefCount, Is.EqualTo(3),
                    "前提: 3 番号ミラー時の RefCount は 3。");

                assigner.Unassign(2);

                Assert.That(
                    assigner.MirrorManager.TryGetHandle(camera, out var handleAfter),
                    Is.True,
                    "Req 7.6: 3 → 2 への減算では中間 RT ハンドルは維持される。");
                Assert.That(handleAfter.RefCount, Is.EqualTo(2),
                    "Req 7.6: 1 番号 Unassign で RefCount が 3 → 2 に減算される。");
                Assert.That(camera.targetTexture, Is.Not.Null,
                    "Req 7.6: 中間 RT が維持される以上 Camera.targetTexture は変わらない。");
                Assert.That(camera.targetTexture.width, Is.EqualTo(1920),
                    "Req 7.6 / R-C: 中間 RT の解像度は最初のミラー化時のものを維持 (リサイズしない)。");
            }
            finally
            {
                assigner.MirrorManager.Dispose();
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void Unassign_FirstThenLastOfTwoMirroredIndexes_TargetTextureTransitionsNonNullToNull()
        {
            // タスク 9.6 完了条件: 実 Camera + 実 RT で targetTexture 遷移 (非 null → null) を観測する。
            // 1 つ目の Unassign 後は非 null、最後の Unassign で null に戻る。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1 }, 1920, 1080);
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var go = new GameObject("MirrorUnassignTransitionCam");
            try
            {
                var camera = go.AddComponent<Camera>();

                assigner.AssignCamera(camera, 0, null);
                assigner.AssignCamera(camera, 1, null);

                Assert.That(camera.targetTexture, Is.Not.Null,
                    "ミラー検知後: targetTexture 非 null。");

                assigner.Unassign(0);
                Assert.That(camera.targetTexture, Is.Not.Null,
                    "1 つ目 Unassign 後: targetTexture は依然として非 null (RefCount=1 残)。");

                assigner.Unassign(1);
                Assert.That(camera.targetTexture, Is.Null,
                    "最後の Unassign 後: targetTexture が null に戻る (Req 7.6 / タスク 9.6 観測条件)。");
            }
            finally
            {
                assigner.MirrorManager.Dispose();
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void Unassign_NonMirrorCameraSlot_DoesNotAffectMirrorManager()
        {
            // 非ミラー Camera スロットの Unassign では MirrorManager にハンドルが無いため
            // no-op として安全に処理される (副作用なし)。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1 }, 1920, 1080);
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var go = new GameObject("NonMirrorUnassignCam");
            try
            {
                var camera = go.AddComponent<Camera>();
                assigner.AssignCamera(camera, 0, null); // 単独アサイン (非ミラー)

                Assert.That(
                    assigner.MirrorManager.TryGetHandle(camera, out _),
                    Is.False,
                    "前提: 単独アサインでは MirrorManager にハンドルが登録されない。");

                Assert.DoesNotThrow(() => assigner.Unassign(0),
                    "非ミラー Camera スロットの Unassign は MirrorManager に依らず正常終了する。");

                Assert.That(camera.targetTexture, Is.Null,
                    "非ミラー時は targetTexture を変更しないため Unassign 後も null のまま。");
                Assert.That(assigner.Slots.Count, Is.EqualTo(0));
            }
            finally
            {
                assigner.MirrorManager.Dispose();
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void Unassign_RenderTextureSlot_DoesNotAffectMirrorManager()
        {
            // RenderTexture スロットの Unassign は MirrorManager と完全に無関係
            // (RT モードでは中間 RT を経由しないため)。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1 });
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            RenderTexture rt = null;
            try
            {
                rt = new RenderTexture(64, 64, 0);
                rt.Create();
                assigner.AssignRenderTexture(rt, 0);

                Assert.DoesNotThrow(() => assigner.Unassign(0),
                    "RenderTexture スロットの Unassign は MirrorManager に依らず正常終了する。");
                Assert.That(assigner.Slots.Count, Is.EqualTo(0));
            }
            finally
            {
                if (rt != null)
                {
                    rt.Release();
                    UnityEngine.Object.DestroyImmediate(rt);
                }
            }
        }
    }
}
