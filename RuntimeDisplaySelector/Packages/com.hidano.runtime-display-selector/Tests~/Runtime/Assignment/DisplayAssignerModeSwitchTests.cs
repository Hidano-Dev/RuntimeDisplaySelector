using NUnit.Framework;
using UnityEngine;
using Hidano.RuntimeDisplaySelector.Assignment.Tests.Support;

namespace Hidano.RuntimeDisplaySelector.Assignment.Tests
{
    /// <summary>
    /// <see cref="DisplayAssigner"/> の Camera ↔ RenderTexture モード切替時における
    /// <see cref="ISpoutSenderStore.Release"/> 先行ロジック (タスク 6.2) を検証する EditMode テスト。
    /// </summary>
    /// <remarks>
    /// Req 3.7 / 6.4 と design line 230 を観測する。既存スロットの種別差分 (Camera ↔ RT) を
    /// 検出し、新規接続 (<see cref="ISpoutSenderStore.AssignCamera"/> または
    /// <see cref="ISpoutSenderStore.AssignRenderTexture"/>) より先行して
    /// <see cref="ISpoutSenderStore.Release"/> が呼ばれることを順序付きで検証する。
    /// </remarks>
    public sealed class DisplayAssignerModeSwitchTests
    {
        [Test]
        public void AssignRenderTexture_OverExistingCameraSlot_EmitsReleaseBeforeAssignRenderTexture()
        {
            // Req 3.7 / 6.4 / design line 230:
            // Camera モードで先にアサインされた論理番号に対して RenderTexture をアサインすると、
            // ISpoutSenderStore.Release(index) が AssignRenderTexture より先行して呼ばれる。
            // 期待呼び出し順序:
            //   1) AssignCamera(idx, name, camera)         -- 1 回目アサイン (Camera モード)
            //   2) Release(idx)                            -- モード切替前の解放 (先行)
            //   3) AssignRenderTexture(idx, name, texture) -- 新規 RT 接続
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1, 2 });
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var go = new GameObject("CameraToRtSwitch");
            var rt = new RenderTexture(64, 64, 0);
            try
            {
                var camera = go.AddComponent<Camera>();

                assigner.AssignCamera(camera, 1, null);
                assigner.AssignRenderTexture(rt, 1);

                // 計 3 回の呼び出し (AssignCamera → Release → AssignRenderTexture)。
                Assert.That(store.Calls.Count, Is.EqualTo(3),
                    "Camera→RT 切替時は AssignCamera → Release → AssignRenderTexture の 3 回。");
                Assert.That(
                    store.CountOf(FakeSpoutSenderStore.CallKind.AssignCamera),
                    Is.EqualTo(1));
                Assert.That(
                    store.CountOf(FakeSpoutSenderStore.CallKind.AssignRenderTexture),
                    Is.EqualTo(1));
                Assert.That(
                    store.CountOf(FakeSpoutSenderStore.CallKind.Release),
                    Is.EqualTo(1));

                // 順序: AssignCamera → Release(1) → AssignRenderTexture
                Assert.That(store.Calls[0].Kind, Is.EqualTo(FakeSpoutSenderStore.CallKind.AssignCamera));
                Assert.That(store.Calls[0].DisplayIndex, Is.EqualTo(1));
                Assert.That(store.Calls[0].Camera, Is.SameAs(camera));

                Assert.That(store.Calls[1].Kind, Is.EqualTo(FakeSpoutSenderStore.CallKind.Release),
                    "Camera→RT 切替時は新規 AssignRenderTexture より Release が先行する (Req 3.7)。");
                Assert.That(store.Calls[1].DisplayIndex, Is.EqualTo(1));

                Assert.That(store.Calls[2].Kind, Is.EqualTo(FakeSpoutSenderStore.CallKind.AssignRenderTexture));
                Assert.That(store.Calls[2].DisplayIndex, Is.EqualTo(1));
                Assert.That(store.Calls[2].RenderTexture, Is.SameAs(rt));
                Assert.That(
                    store.Calls[2].SenderName,
                    Is.EqualTo(SenderNamingPolicy.Default.Resolve(1)),
                    "切替後も同一センダー名 (SenderNamingPolicy.Default.Resolve) が用いられる。");

                // スロットは RenderTextureSlot に差し替わり、Camera 副次インデックスから
                // 元の Camera が除外されていること (排他性)。
                Assert.That(assigner.Slots.TryGet(1, out var slot), Is.True);
                Assert.That(slot, Is.InstanceOf<RenderTextureSlot>());
                Assert.That(((RenderTextureSlot)slot).RenderTexture, Is.SameAs(rt));
                Assert.That(
                    assigner.Slots.GetCameraLogicalIndexes(camera),
                    Is.Empty,
                    "RT 切替後は元の Camera が副次インデックスから外れている。");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(rt);
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void AssignCamera_OverExistingRenderTextureSlot_EmitsReleaseBeforeAssignCamera()
        {
            // Req 6.4 / design line 230:
            // RenderTexture モードで先にアサインされた論理番号に対して Camera をアサインすると、
            // ISpoutSenderStore.Release(index) が AssignCamera より先行して呼ばれる。
            // 期待呼び出し順序:
            //   1) AssignRenderTexture(idx, name, texture) -- 1 回目アサイン (RT モード)
            //   2) Release(idx)                            -- モード切替前の解放 (先行)
            //   3) AssignCamera(idx, name, camera)         -- 新規 Camera 接続
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1, 2 });
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var go = new GameObject("RtToCameraSwitch");
            var rt = new RenderTexture(64, 64, 0);
            try
            {
                var camera = go.AddComponent<Camera>();

                assigner.AssignRenderTexture(rt, 2);
                assigner.AssignCamera(camera, 2, null);

                // 計 3 回の呼び出し (AssignRenderTexture → Release → AssignCamera)。
                Assert.That(store.Calls.Count, Is.EqualTo(3),
                    "RT→Camera 切替時は AssignRenderTexture → Release → AssignCamera の 3 回。");
                Assert.That(
                    store.CountOf(FakeSpoutSenderStore.CallKind.AssignRenderTexture),
                    Is.EqualTo(1));
                Assert.That(
                    store.CountOf(FakeSpoutSenderStore.CallKind.AssignCamera),
                    Is.EqualTo(1));
                Assert.That(
                    store.CountOf(FakeSpoutSenderStore.CallKind.Release),
                    Is.EqualTo(1));

                // 順序: AssignRenderTexture → Release(2) → AssignCamera
                Assert.That(store.Calls[0].Kind, Is.EqualTo(FakeSpoutSenderStore.CallKind.AssignRenderTexture));
                Assert.That(store.Calls[0].DisplayIndex, Is.EqualTo(2));
                Assert.That(store.Calls[0].RenderTexture, Is.SameAs(rt));

                Assert.That(store.Calls[1].Kind, Is.EqualTo(FakeSpoutSenderStore.CallKind.Release),
                    "RT→Camera 切替時は新規 AssignCamera より Release が先行する (Req 6.4)。");
                Assert.That(store.Calls[1].DisplayIndex, Is.EqualTo(2));

                Assert.That(store.Calls[2].Kind, Is.EqualTo(FakeSpoutSenderStore.CallKind.AssignCamera));
                Assert.That(store.Calls[2].DisplayIndex, Is.EqualTo(2));
                Assert.That(store.Calls[2].Camera, Is.SameAs(camera));
                Assert.That(
                    store.Calls[2].SenderName,
                    Is.EqualTo(SenderNamingPolicy.Default.Resolve(2)),
                    "切替後も同一センダー名 (SenderNamingPolicy.Default.Resolve) が用いられる。");

                // スロットは CameraSlot に差し替わっていること (排他性)。
                Assert.That(assigner.Slots.TryGet(2, out var slot), Is.True);
                Assert.That(slot, Is.InstanceOf<CameraSlot>());
                Assert.That(((CameraSlot)slot).Camera, Is.SameAs(camera));
                Assert.That(
                    assigner.Slots.GetCameraLogicalIndexes(camera),
                    Is.EquivalentTo(new[] { 2 }));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(rt);
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void AssignRenderTexture_OverExistingCameraSlot_DoesNotAffectOtherIndexes()
        {
            // モード切替は対象論理番号のみに作用し、他の論理番号スロットには影響しない
            // (Req 7.5 のスロット独立性に整合)。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1 });
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var goOther = new GameObject("CameraIsolatedIdx0");
            var goSwitch = new GameObject("CameraToBeReplaced");
            var rt = new RenderTexture(64, 64, 0);
            try
            {
                var cameraOther = goOther.AddComponent<Camera>();
                var cameraSwitch = goSwitch.AddComponent<Camera>();

                assigner.AssignCamera(cameraOther, 0, null);
                assigner.AssignCamera(cameraSwitch, 1, null);
                assigner.AssignRenderTexture(rt, 1);

                // 論理番号 0 のスロットは cameraOther のまま。
                Assert.That(assigner.Slots.TryGet(0, out var slot0), Is.True);
                Assert.That(slot0, Is.InstanceOf<CameraSlot>());
                Assert.That(((CameraSlot)slot0).Camera, Is.SameAs(cameraOther));

                // モード切替で Release が発生したのは index 1 のみ。
                var releaseCalls = new System.Collections.Generic.List<int>();
                foreach (var call in store.Calls)
                {
                    if (call.Kind == FakeSpoutSenderStore.CallKind.Release)
                    {
                        releaseCalls.Add(call.DisplayIndex);
                    }
                }
                Assert.That(releaseCalls, Is.EquivalentTo(new[] { 1 }),
                    "Camera→RT 切替は対象論理番号のみに作用する。");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(rt);
                UnityEngine.Object.DestroyImmediate(goOther);
                UnityEngine.Object.DestroyImmediate(goSwitch);
            }
        }
    }
}
