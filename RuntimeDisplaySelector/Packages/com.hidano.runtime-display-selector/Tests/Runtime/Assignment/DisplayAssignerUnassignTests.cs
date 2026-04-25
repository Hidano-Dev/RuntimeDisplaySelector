using NUnit.Framework;
using UnityEngine;
using Hidano.RuntimeDisplaySelector.Assignment.Tests.Support;

namespace Hidano.RuntimeDisplaySelector.Assignment.Tests
{
    /// <summary>
    /// <see cref="DisplayAssigner.Unassign"/> の正常経路 (タスク 8.1) を検証する EditMode テスト。
    /// </summary>
    /// <remarks>
    /// Req 6.1 / 6.2 を観測する。
    /// - アサイン済み論理番号への <c>Unassign</c> で <c>FakeSpoutSenderStore.Release(index)</c> が呼ばれる (Req 6.1)。
    /// - 内部スロットから該当エントリが消去される (Req 6.2)。
    /// </remarks>
    public sealed class DisplayAssignerUnassignTests
    {
        [Test]
        public void Unassign_OnAssignedCameraSlot_CallsStoreReleaseAndRemovesSlot()
        {
            // Req 6.1 / 6.2: Camera アサイン済みの論理番号に対する Unassign で
            //   - ISpoutSenderStore.Release(index) が呼ばれる (Req 6.1)
            //   - 内部スロットから該当エントリが消去される (Req 6.2)
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1, 2 });
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var go = new GameObject("CameraForUnassign");
            try
            {
                var camera = go.AddComponent<Camera>();
                assigner.AssignCamera(camera, 1, null);
                Assert.That(assigner.Slots.TryGet(1, out _), Is.True,
                    "前提: AssignCamera 後はスロットが存在する。");

                store.ResetRecording();

                assigner.Unassign(1);

                // Req 6.1: Release(1) が 1 回呼ばれる。
                Assert.That(
                    store.CountOf(FakeSpoutSenderStore.CallKind.Release),
                    Is.EqualTo(1),
                    "Unassign は ISpoutSenderStore.Release を 1 回呼ぶ (Req 6.1)。");
                var call = store.Calls[0];
                Assert.That(call.Kind, Is.EqualTo(FakeSpoutSenderStore.CallKind.Release));
                Assert.That(call.DisplayIndex, Is.EqualTo(1));

                // Req 6.2: 内部スロットから該当論理番号のエントリが消去される。
                Assert.That(assigner.Slots.TryGet(1, out _), Is.False,
                    "Unassign 後、該当論理番号のスロットは削除される (Req 6.2)。");
                Assert.That(assigner.Slots.Count, Is.EqualTo(0));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void Unassign_OnAssignedRenderTextureSlot_CallsStoreReleaseAndRemovesSlot()
        {
            // Req 6.1 / 6.2: RenderTexture アサイン済みの論理番号に対する Unassign でも
            // 同様に Release(index) 呼び出しと内部スロット削除が行われる。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1, 2 });
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            RenderTexture rt = null;
            try
            {
                rt = new RenderTexture(64, 64, 0);
                rt.Create();
                assigner.AssignRenderTexture(rt, 2);
                Assert.That(assigner.Slots.TryGet(2, out _), Is.True,
                    "前提: AssignRenderTexture 後はスロットが存在する。");

                store.ResetRecording();

                assigner.Unassign(2);

                Assert.That(
                    store.CountOf(FakeSpoutSenderStore.CallKind.Release),
                    Is.EqualTo(1),
                    "Unassign は ISpoutSenderStore.Release を 1 回呼ぶ (Req 6.1)。");
                Assert.That(store.Calls[0].DisplayIndex, Is.EqualTo(2));

                Assert.That(assigner.Slots.TryGet(2, out _), Is.False,
                    "Unassign 後、該当論理番号のスロットは削除される (Req 6.2)。");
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

        [Test]
        public void Unassign_OnAssignedSlot_DoesNotAffectOtherAssignedSlots()
        {
            // Req 6.2 / Req 7.5 (独立スロット): 1 つの論理番号を Unassign しても
            // 他の論理番号のアサインは影響を受けない。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1, 2 });
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var goA = new GameObject("CameraForUnassignKeepA");
            var goB = new GameObject("CameraForUnassignKeepB");
            try
            {
                var camA = goA.AddComponent<Camera>();
                var camB = goB.AddComponent<Camera>();
                assigner.AssignCamera(camA, 0, null);
                assigner.AssignCamera(camB, 1, null);

                store.ResetRecording();

                assigner.Unassign(0);

                // 0 のみ消去、1 は残存。
                Assert.That(assigner.Slots.TryGet(0, out _), Is.False);
                Assert.That(assigner.Slots.TryGet(1, out var slotB), Is.True);
                Assert.That(slotB, Is.InstanceOf<CameraSlot>());
                Assert.That(((CameraSlot)slotB).Camera, Is.SameAs(camB));

                // Release は対象論理番号 0 のみ。
                Assert.That(
                    store.CountOf(FakeSpoutSenderStore.CallKind.Release),
                    Is.EqualTo(1));
                Assert.That(store.Calls[0].DisplayIndex, Is.EqualTo(0));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(goA);
                UnityEngine.Object.DestroyImmediate(goB);
            }
        }
    }
}
