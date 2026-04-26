using NUnit.Framework;
using UnityEngine;
using Hidano.RuntimeDisplaySelector.Assignment.Tests.Support;

namespace Hidano.RuntimeDisplaySelector.Assignment.Tests
{
    /// <summary>
    /// ミラー送出端点を <see cref="DisplayAssigner.AssignCamera"/> /
    /// <see cref="DisplayAssigner.AssignRenderTexture"/> によって displacement (= 上書き) した際に、
    /// <see cref="MirrorIntermediateManager"/> の参照カウントが
    /// <see cref="DisplayAssigner.Unassign"/> と同等に減算されることを検証する EditMode テスト
    /// (Req 7.6 補完 / displacement 経路リーク対策)。
    /// </summary>
    /// <remarks>
    /// <para>
    /// 観測対象:
    /// </para>
    /// <list type="number">
    ///   <item>
    ///     ミラー (RefCount=2) の片方の論理番号を別 Camera で上書きすると、displaced Camera の
    ///     RefCount が 2 → 1 に減算され、中間 RT は維持される (RefCount &gt; 0)。
    ///   </item>
    ///   <item>
    ///     ミラーの両端点を順に displacement すると、最後の displacement で RefCount が 0 に到達し、
    ///     中間 RT が破棄され <see cref="Camera.targetTexture"/> が退避値 (= ミラー化前の値) に復元される。
    ///   </item>
    ///   <item>
    ///     <see cref="DisplayAssigner.AssignRenderTexture"/> による displacement 経路でも (1) (2) と
    ///     同等に RefCount が減算される。
    ///   </item>
    ///   <item>
    ///     displacement 対象が「別のミラー Camera B (= 自身も別中間 RT を保有)」のミラー追加経路でも、
    ///     A の RefCount 減算と B の RefCount 加算が独立に発生し、片方のハンドルがもう片方の
    ///     破棄に巻き込まれない。
    ///   </item>
    ///   <item>
    ///     同一 Camera 同一スロットへの再アサイン (早期リターン経路) は MirrorManager の RefCount を
    ///     一切変更しない。
    ///   </item>
    ///   <item>
    ///     非ミラー Camera スロットの displacement では MirrorManager に対する副作用が発生しない。
    ///   </item>
    /// </list>
    /// </remarks>
    public sealed class DisplayAssignerMirrorDisplacementTests
    {
        [Test]
        public void AssignCamera_DisplacesOneOfTwoMirroredEndpoints_DecrementsRefCountAndKeepsIntermediateRt()
        {
            // 観測条件 1: A on 0,1 (mirror, RefCount=2) → AssignCamera(B, 1) で
            // A の RefCount が 2 → 1 に減算される。中間 RT は破棄されず A.targetTexture も維持。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1 }, 1920, 1080);
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var goA = new GameObject("DisplaceMirrorA");
            var goB = new GameObject("DisplaceMirrorB");
            try
            {
                var cameraA = goA.AddComponent<Camera>();
                var cameraB = goB.AddComponent<Camera>();

                assigner.AssignCamera(cameraA, 0, null);
                assigner.AssignCamera(cameraA, 1, null); // ミラー検知 → RefCount=2

                Assert.That(
                    assigner.MirrorManager.TryGetHandle(cameraA, out var handleBefore),
                    Is.True);
                Assert.That(handleBefore.RefCount, Is.EqualTo(2),
                    "前提: ミラー検知時の RefCount は 2。");
                var mirrorRt = cameraA.targetTexture;
                Assert.That(mirrorRt, Is.Not.Null,
                    "前提: ミラー時 A.targetTexture は中間 RT を指す。");

                // displacement: 別 Camera B で論理番号 1 を上書き。
                assigner.AssignCamera(cameraB, 1, null);

                Assert.That(
                    assigner.MirrorManager.TryGetHandle(cameraA, out var handleAfter),
                    Is.True,
                    "Req 7.6: RefCount が 0 に到達していないため A の中間 RT ハンドルは維持される。");
                Assert.That(handleAfter.RefCount, Is.EqualTo(1),
                    "Req 7.6 / displacement 経路: A の RefCount は 2 → 1 に減算される。");
                Assert.That(cameraA.targetTexture, Is.SameAs(mirrorRt),
                    "Req 7.6: 中間 RT が維持される以上 A.targetTexture も維持される。");
                Assert.That(
                    assigner.MirrorManager.TryGetHandle(cameraB, out _),
                    Is.False,
                    "B は単独アサインのため MirrorManager にハンドルは登録されない。");

                // 副次的観測: スロットも更新されている。
                Assert.That(assigner.Slots.TryGet(0, out var slot0), Is.True);
                Assert.That(slot0, Is.InstanceOf<CameraSlot>());
                Assert.That(((CameraSlot)slot0).Camera, Is.SameAs(cameraA));
                Assert.That(assigner.Slots.TryGet(1, out var slot1), Is.True);
                Assert.That(slot1, Is.InstanceOf<CameraSlot>());
                Assert.That(((CameraSlot)slot1).Camera, Is.SameAs(cameraB));
            }
            finally
            {
                assigner.MirrorManager.Dispose();
                UnityEngine.Object.DestroyImmediate(goA);
                UnityEngine.Object.DestroyImmediate(goB);
            }
        }

        [Test]
        public void AssignCamera_DisplacesAllMirroredEndpointsSequentially_DestroysIntermediateRtAndRestoresTargetTexture()
        {
            // 観測条件 2: A on 0,1 (mirror, RefCount=2) を AssignCamera(B, 0); AssignCamera(C, 1) で
            // 順に displacement すると、最後の displacement で RefCount=0 到達 → 中間 RT 破棄 →
            // A.targetTexture が退避値 (= null) に復元される。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1 }, 1920, 1080);
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var goA = new GameObject("DisplaceAllMirrorA");
            var goB = new GameObject("DisplaceAllMirrorB");
            var goC = new GameObject("DisplaceAllMirrorC");
            try
            {
                var cameraA = goA.AddComponent<Camera>();
                var cameraB = goB.AddComponent<Camera>();
                var cameraC = goC.AddComponent<Camera>();

                assigner.AssignCamera(cameraA, 0, null);
                assigner.AssignCamera(cameraA, 1, null);
                Assert.That(cameraA.targetTexture, Is.Not.Null,
                    "前提: ミラー時 A.targetTexture は中間 RT を指す。");

                // 1 回目の displacement: A の RefCount 2 → 1 (まだ生存)。
                assigner.AssignCamera(cameraB, 0, null);
                Assert.That(cameraA.targetTexture, Is.Not.Null,
                    "1 回目の displacement では中間 RT 維持のため A.targetTexture も維持。");

                // 2 回目の displacement: A の RefCount 1 → 0 (破棄)。
                assigner.AssignCamera(cameraC, 1, null);

                Assert.That(
                    assigner.MirrorManager.TryGetHandle(cameraA, out _),
                    Is.False,
                    "Req 7.6: 全ミラー端点 displacement 後は A の中間 RT ハンドルが除外される。");
                Assert.That(cameraA.targetTexture, Is.Null,
                    "Req 7.6: RefCount=0 到達で A.targetTexture は退避値 (null) に復元される。");

                // 副次的観測: B, C は単独アサインで MirrorManager にハンドルなし。
                Assert.That(assigner.MirrorManager.TryGetHandle(cameraB, out _), Is.False);
                Assert.That(assigner.MirrorManager.TryGetHandle(cameraC, out _), Is.False);
            }
            finally
            {
                assigner.MirrorManager.Dispose();
                UnityEngine.Object.DestroyImmediate(goA);
                UnityEngine.Object.DestroyImmediate(goB);
                UnityEngine.Object.DestroyImmediate(goC);
            }
        }

        [Test]
        public void AssignRenderTexture_DisplacesMirroredEndpoint_DecrementsRefCount()
        {
            // 観測条件 3: A on 0,1 (mirror, RefCount=2) → AssignRenderTexture(rt, 1) で
            // A の RefCount が 2 → 1 に減算される (RT 経路 displacement)。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1 }, 1920, 1080);
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var goA = new GameObject("RtDisplaceMirrorA");
            RenderTexture rt = null;
            try
            {
                var cameraA = goA.AddComponent<Camera>();
                rt = new RenderTexture(64, 64, 0);
                rt.Create();

                assigner.AssignCamera(cameraA, 0, null);
                assigner.AssignCamera(cameraA, 1, null);
                Assert.That(
                    assigner.MirrorManager.TryGetHandle(cameraA, out var handleBefore),
                    Is.True);
                Assert.That(handleBefore.RefCount, Is.EqualTo(2));
                var mirrorRt = cameraA.targetTexture;

                // RT 経路で displacement。
                assigner.AssignRenderTexture(rt, 1);

                Assert.That(
                    assigner.MirrorManager.TryGetHandle(cameraA, out var handleAfter),
                    Is.True,
                    "Req 7.6: RT 経路 displacement でも RefCount > 0 の限り中間 RT は維持される。");
                Assert.That(handleAfter.RefCount, Is.EqualTo(1),
                    "Req 7.6 / displacement 経路 (RT): A の RefCount は 2 → 1 に減算される。");
                Assert.That(cameraA.targetTexture, Is.SameAs(mirrorRt),
                    "Req 7.6: 中間 RT が維持される以上 A.targetTexture も維持される。");

                // スロット 1 は RenderTextureSlot に差し替わっている。
                Assert.That(assigner.Slots.TryGet(1, out var slot1), Is.True);
                Assert.That(slot1, Is.InstanceOf<RenderTextureSlot>());
            }
            finally
            {
                assigner.MirrorManager.Dispose();
                UnityEngine.Object.DestroyImmediate(goA);
                if (rt != null)
                {
                    rt.Release();
                    UnityEngine.Object.DestroyImmediate(rt);
                }
            }
        }

        [Test]
        public void AssignRenderTexture_DisplacesAllMirroredEndpointsSequentially_DestroysIntermediateRt()
        {
            // 観測条件 3 補強: A on 0,1 を 2 つの RT 経路 displacement で全解除すると
            // RefCount=0 到達 → 中間 RT 破棄 → A.targetTexture が null に復元される。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1 }, 1920, 1080);
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var goA = new GameObject("RtDisplaceAllMirrorA");
            RenderTexture rt0 = null;
            RenderTexture rt1 = null;
            try
            {
                var cameraA = goA.AddComponent<Camera>();
                rt0 = new RenderTexture(64, 64, 0);
                rt0.Create();
                rt1 = new RenderTexture(64, 64, 0);
                rt1.Create();

                assigner.AssignCamera(cameraA, 0, null);
                assigner.AssignCamera(cameraA, 1, null);

                assigner.AssignRenderTexture(rt0, 0);
                Assert.That(cameraA.targetTexture, Is.Not.Null,
                    "1 回目 RT displacement (RefCount 2 → 1) では中間 RT 維持。");

                assigner.AssignRenderTexture(rt1, 1);

                Assert.That(
                    assigner.MirrorManager.TryGetHandle(cameraA, out _),
                    Is.False,
                    "全 RT displacement で RefCount=0 到達 → ハンドル除外。");
                Assert.That(cameraA.targetTexture, Is.Null,
                    "RefCount=0 到達で A.targetTexture は退避値 (null) に復元される。");
            }
            finally
            {
                assigner.MirrorManager.Dispose();
                UnityEngine.Object.DestroyImmediate(goA);
                if (rt0 != null) { rt0.Release(); UnityEngine.Object.DestroyImmediate(rt0); }
                if (rt1 != null) { rt1.Release(); UnityEngine.Object.DestroyImmediate(rt1); }
            }
        }

        [Test]
        public void AssignCamera_DisplacementOfMirrorAByMirrorBExtension_DecrementsAndIncrementsIndependently()
        {
            // 観測条件 4: A on 0,1 (RefCount=2), B on 2,3 (RefCount=2)。
            // AssignCamera(B, 1) で B のミラーを 2,3 → 1,2,3 (RefCount=3) に拡張しつつ、
            // A のミラー端点 1 が displacement される (A の RefCount 2 → 1)。
            // 両 Camera のハンドルは独立に維持される。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1, 2, 3 }, 1920, 1080);
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var goA = new GameObject("CrossMirrorA");
            var goB = new GameObject("CrossMirrorB");
            try
            {
                var cameraA = goA.AddComponent<Camera>();
                var cameraB = goB.AddComponent<Camera>();

                assigner.AssignCamera(cameraA, 0, null);
                assigner.AssignCamera(cameraA, 1, null);
                assigner.AssignCamera(cameraB, 2, null);
                assigner.AssignCamera(cameraB, 3, null);

                Assert.That(
                    assigner.MirrorManager.TryGetHandle(cameraA, out var handleABefore),
                    Is.True);
                Assert.That(handleABefore.RefCount, Is.EqualTo(2));
                Assert.That(
                    assigner.MirrorManager.TryGetHandle(cameraB, out var handleBBefore),
                    Is.True);
                Assert.That(handleBBefore.RefCount, Is.EqualTo(2));

                // displacement + B 側ミラー拡張。
                assigner.AssignCamera(cameraB, 1, null);

                Assert.That(
                    assigner.MirrorManager.TryGetHandle(cameraA, out var handleAAfter),
                    Is.True,
                    "A は依然としてスロット 0 に残るため RefCount > 0 / ハンドル維持。");
                Assert.That(handleAAfter.RefCount, Is.EqualTo(1),
                    "A の RefCount は displacement で 2 → 1 に減算される。");

                Assert.That(
                    assigner.MirrorManager.TryGetHandle(cameraB, out var handleBAfter),
                    Is.True);
                Assert.That(handleBAfter.RefCount, Is.EqualTo(3),
                    "B のミラー拡張 (1,2,3) で RefCount は 2 → 3 に進む。");
                Assert.That(handleBAfter, Is.SameAs(handleBBefore),
                    "B の中間 RT ハンドルインスタンスは displacement の影響を受けず同一を維持。");
            }
            finally
            {
                assigner.MirrorManager.Dispose();
                UnityEngine.Object.DestroyImmediate(goA);
                UnityEngine.Object.DestroyImmediate(goB);
            }
        }

        [Test]
        public void AssignCamera_SameCameraSameSlotEarlyReturn_DoesNotAffectMirrorRefCount()
        {
            // 観測条件 5: 同一 Camera 同一スロットへの再アサイン (早期リターン経路) は
            // MirrorManager の RefCount を変更しない。viewportRect 更新付きでも同じ。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1 }, 1920, 1080);
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var goA = new GameObject("EarlyReturnMirrorA");
            try
            {
                var cameraA = goA.AddComponent<Camera>();

                assigner.AssignCamera(cameraA, 0, null);
                assigner.AssignCamera(cameraA, 1, null);

                Assert.That(
                    assigner.MirrorManager.TryGetHandle(cameraA, out var handleBefore),
                    Is.True);
                Assert.That(handleBefore.RefCount, Is.EqualTo(2));

                // 早期リターン経路: 同一 Camera 同一スロット (viewport なし)。
                assigner.AssignCamera(cameraA, 1, null);
                Assert.That(handleBefore.RefCount, Is.EqualTo(2),
                    "早期リターン経路では RefCount は変化しない (viewport なし)。");

                // 早期リターン経路: 同一 Camera 同一スロット (viewport 更新)。
                assigner.AssignCamera(cameraA, 0, new Rect(0.1f, 0.1f, 0.5f, 0.5f));
                Assert.That(handleBefore.RefCount, Is.EqualTo(2),
                    "早期リターン経路 (viewport 更新付き) でも RefCount は変化しない。");
            }
            finally
            {
                assigner.MirrorManager.Dispose();
                UnityEngine.Object.DestroyImmediate(goA);
            }
        }

        [Test]
        public void AssignCamera_DisplacementOfNonMirrorCameraSlot_DoesNotAffectMirrorManager()
        {
            // 観測条件 6: 非ミラー Camera スロット (= MirrorManager にハンドル登録なし) を
            // displacement しても MirrorManager に副作用が発生しない (no-op)。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1 }, 1920, 1080);
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var goA = new GameObject("NonMirrorDisplaceA");
            var goB = new GameObject("NonMirrorDisplaceB");
            try
            {
                var cameraA = goA.AddComponent<Camera>();
                var cameraB = goB.AddComponent<Camera>();

                assigner.AssignCamera(cameraA, 0, null); // 単独アサイン (非ミラー)
                Assert.That(
                    assigner.MirrorManager.TryGetHandle(cameraA, out _),
                    Is.False,
                    "前提: 単独アサインでは A のハンドルが登録されない。");

                Assert.DoesNotThrow(() => assigner.AssignCamera(cameraB, 0, null),
                    "非ミラー Camera スロットの displacement は MirrorManager に依らず正常終了する。");

                Assert.That(cameraA.targetTexture, Is.Null,
                    "非ミラー時は A.targetTexture を変更していないため null のまま。");
                Assert.That(
                    assigner.MirrorManager.TryGetHandle(cameraA, out _),
                    Is.False,
                    "displacement 後も A のハンドルは登録されない。");
                Assert.That(
                    assigner.MirrorManager.TryGetHandle(cameraB, out _),
                    Is.False,
                    "B も単独アサインのためハンドルは登録されない。");
            }
            finally
            {
                assigner.MirrorManager.Dispose();
                UnityEngine.Object.DestroyImmediate(goA);
                UnityEngine.Object.DestroyImmediate(goB);
            }
        }
    }
}
