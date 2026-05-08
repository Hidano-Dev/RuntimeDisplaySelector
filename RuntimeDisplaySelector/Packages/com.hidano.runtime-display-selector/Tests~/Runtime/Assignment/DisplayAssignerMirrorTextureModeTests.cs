using NUnit.Framework;
using UnityEngine;
using Hidano.RuntimeDisplaySelector.Assignment.Tests.Support;

namespace Hidano.RuntimeDisplaySelector.Assignment.Tests
{
    /// <summary>
    /// ミラー検知時の <see cref="ISpoutSenderStore"/> 側モード切替
    /// (Camera→Texture, Release → AssignRenderTexture) (タスク 9.3 / Req 7.1) を検証する EditMode テスト。
    /// </summary>
    /// <remarks>
    /// <para>
    /// 観測対象 (タスク 9.3):
    /// </para>
    /// <list type="number">
    ///   <item>
    ///     2 つ目のミラーアサインが発生した時点で、1 つ目の論理番号 A に対して
    ///     <see cref="ISpoutSenderStore.Release"/>(A) →
    ///     <see cref="ISpoutSenderStore.AssignRenderTexture"/>(A, sender, RT) が順序通り呼ばれ、
    ///     2 つ目の論理番号 B も <see cref="ISpoutSenderStore.AssignRenderTexture"/>(B, sender, RT)
    ///     で接続される (Camera モードを経由しない)。
    ///   </item>
    ///   <item>
    ///     検出済みミラー状態下では、以降の同一 Camera アサインも Texture モード経路
    ///     (<see cref="ISpoutSenderStore.AssignRenderTexture"/>) になる。
    ///   </item>
    ///   <item>
    ///     中間 RT は <see cref="MirrorIntermediateManager"/> が確保した同一インスタンスが
    ///     A / B (および以降) すべての <see cref="ISpoutSenderStore.AssignRenderTexture"/> 呼び出しに
    ///     渡される。
    ///   </item>
    /// </list>
    /// </remarks>
    public sealed class DisplayAssignerMirrorTextureModeTests
    {
        [Test]
        public void AssignCamera_MirrorDetected_EmitsReleaseAndAssignRenderTextureForFirstIndex()
        {
            // Req 7.1 / タスク 9.3 観測条件 1:
            // 2 回目アサイン時に既存番号 A (= 0) を Camera→Texture へ切替。
            // 期待呼び出し順序:
            //   1) AssignCamera(0, name0, camera)         -- 1 回目 (通常 Camera モード)
            //   2) Release(0)                              -- A の Camera モード解放 (Texture 切替の先行)
            //   3) AssignRenderTexture(0, name0, RT)       -- A を Texture モードで再接続
            //   4) AssignRenderTexture(1, name1, RT)       -- B を Texture モードで接続
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1 }, 1920, 1080);
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var go = new GameObject("MirrorTextureModeCam");
            try
            {
                var camera = go.AddComponent<Camera>();

                assigner.AssignCamera(camera, 0, null); // A
                assigner.AssignCamera(camera, 1, null); // B (ミラー検知)

                // 計 4 回の呼び出し。
                Assert.That(store.Calls.Count, Is.EqualTo(4),
                    "ミラー初回検知時は AssignCamera(A) → Release(A) → AssignRenderTexture(A) → AssignRenderTexture(B) の 4 回。");

                // 1) 1 回目: Camera モードで A を接続。
                Assert.That(store.Calls[0].Kind, Is.EqualTo(FakeSpoutSenderStore.CallKind.AssignCamera));
                Assert.That(store.Calls[0].DisplayIndex, Is.EqualTo(0));
                Assert.That(store.Calls[0].Camera, Is.SameAs(camera));

                // 2) Release(A) - Texture 切替の先行 (Req 7.1)。
                Assert.That(store.Calls[1].Kind, Is.EqualTo(FakeSpoutSenderStore.CallKind.Release),
                    "ミラー検知時は A の Camera モード解放が Texture 接続より先行する (Req 7.1)。");
                Assert.That(store.Calls[1].DisplayIndex, Is.EqualTo(0));

                // 3) AssignRenderTexture(A, name0, RT)
                Assert.That(store.Calls[2].Kind, Is.EqualTo(FakeSpoutSenderStore.CallKind.AssignRenderTexture),
                    "A は Texture モードで再接続される (Req 7.1)。");
                Assert.That(store.Calls[2].DisplayIndex, Is.EqualTo(0));
                Assert.That(
                    store.Calls[2].SenderName,
                    Is.EqualTo(SenderNamingPolicy.Default.Resolve(0)),
                    "Texture モード切替後も A のセンダー名は SenderNamingPolicy.Default.Resolve(0) のまま。");
                Assert.That(store.Calls[2].RenderTexture, Is.Not.Null,
                    "AssignRenderTexture(A) には中間 RT が渡される。");

                // 4) AssignRenderTexture(B, name1, RT)
                Assert.That(store.Calls[3].Kind, Is.EqualTo(FakeSpoutSenderStore.CallKind.AssignRenderTexture),
                    "B も Texture モードで接続される (Camera モードを経由しない) (Req 7.1)。");
                Assert.That(store.Calls[3].DisplayIndex, Is.EqualTo(1));
                Assert.That(
                    store.Calls[3].SenderName,
                    Is.EqualTo(SenderNamingPolicy.Default.Resolve(1)),
                    "B のセンダー名は SenderNamingPolicy.Default.Resolve(1)。");
                Assert.That(store.Calls[3].RenderTexture, Is.Not.Null,
                    "AssignRenderTexture(B) にも中間 RT が渡される。");

                // A / B の AssignRenderTexture には同一の中間 RT インスタンスが渡される。
                Assert.That(store.Calls[3].RenderTexture, Is.SameAs(store.Calls[2].RenderTexture),
                    "A / B の Texture モード接続に同一の中間 RT インスタンスが共有される (Req 7.1)。");
                Assert.That(store.Calls[2].RenderTexture, Is.SameAs(camera.targetTexture),
                    "AssignRenderTexture に渡される RT は camera.targetTexture と同一インスタンス。");
            }
            finally
            {
                assigner.MirrorManager.Dispose();
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void AssignCamera_MirrorDetected_DoesNotCallAssignCameraForNewIndex()
        {
            // タスク 9.3 観測条件: ミラー検知時、新規番号 B には ISpoutSenderStore.AssignCamera を呼ばない
            // (Texture モード経路を使う)。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1 }, 1920, 1080);
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var go = new GameObject("MirrorNoAssignCameraForNew");
            try
            {
                var camera = go.AddComponent<Camera>();

                assigner.AssignCamera(camera, 0, null);
                assigner.AssignCamera(camera, 1, null);

                // AssignCamera は 1 回のみ (1 回目アサイン時の A のみ)、B には発火しない。
                Assert.That(
                    store.CountOf(FakeSpoutSenderStore.CallKind.AssignCamera),
                    Is.EqualTo(1),
                    "ミラー検知時は新規 B への AssignCamera は発火しない (Texture モード経路を使う)。");
                // AssignRenderTexture は A / B の 2 回 (Texture モード切替で A を再接続 + B 新規接続)。
                Assert.That(
                    store.CountOf(FakeSpoutSenderStore.CallKind.AssignRenderTexture),
                    Is.EqualTo(2),
                    "ミラー検知時は A / B の双方が AssignRenderTexture で接続される。");
                // Release は A に対して 1 回 (Texture 切替の先行)。
                Assert.That(
                    store.CountOf(FakeSpoutSenderStore.CallKind.Release),
                    Is.EqualTo(1),
                    "ミラー検知時は A に対して Release が 1 回呼ばれる (Texture 切替の先行)。");
            }
            finally
            {
                assigner.MirrorManager.Dispose();
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void AssignCamera_AlreadyMirrored_ThirdIndexUsesAssignRenderTexture()
        {
            // タスク 9.3 観測条件 2: 検出済みミラー状態下では以降の同一 Camera アサインも
            // Texture モード経路 (AssignRenderTexture) になる。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1, 2 }, 1920, 1080);
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var go = new GameObject("MirrorThirdIndexCam");
            try
            {
                var camera = go.AddComponent<Camera>();

                assigner.AssignCamera(camera, 0, null); // A: Camera モード
                assigner.AssignCamera(camera, 1, null); // B: ミラー検知 → A も Texture へ切替
                store.ResetRecording();

                assigner.AssignCamera(camera, 2, null); // C: 既ミラー → Texture モード単独接続

                // C のアサインでは AssignRenderTexture(2) のみが呼ばれる (Release / AssignCamera は無し)。
                Assert.That(store.Calls.Count, Is.EqualTo(1),
                    "既ミラー状態下の追加アサインは AssignRenderTexture(C) の 1 回のみ。");
                Assert.That(store.Calls[0].Kind, Is.EqualTo(FakeSpoutSenderStore.CallKind.AssignRenderTexture),
                    "既ミラー状態下では新規 C も Texture モードで接続される (Req 7.1)。");
                Assert.That(store.Calls[0].DisplayIndex, Is.EqualTo(2));
                Assert.That(
                    store.Calls[0].SenderName,
                    Is.EqualTo(SenderNamingPolicy.Default.Resolve(2)));
                Assert.That(store.Calls[0].RenderTexture, Is.SameAs(camera.targetTexture),
                    "C への AssignRenderTexture にも camera.targetTexture と同一の中間 RT が渡される。");
            }
            finally
            {
                assigner.MirrorManager.Dispose();
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void AssignCamera_MirrorDetected_PreservesIntermediateRtAcrossThreeIndexes()
        {
            // 中間 RT は A / B / C すべての AssignRenderTexture 呼び出しで同一インスタンスが共有される。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1, 2 }, 1920, 1080);
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var go = new GameObject("MirrorRtSharedCam");
            try
            {
                var camera = go.AddComponent<Camera>();

                assigner.AssignCamera(camera, 0, null);
                assigner.AssignCamera(camera, 1, null);
                assigner.AssignCamera(camera, 2, null);

                RenderTexture sharedRt = null;
                int rtAssignCount = 0;
                foreach (var call in store.Calls)
                {
                    if (call.Kind == FakeSpoutSenderStore.CallKind.AssignRenderTexture)
                    {
                        rtAssignCount++;
                        if (sharedRt == null)
                        {
                            sharedRt = call.RenderTexture;
                        }
                        Assert.That(call.RenderTexture, Is.SameAs(sharedRt),
                            "ミラー Texture モードでは全 AssignRenderTexture 呼び出しが同一の中間 RT を共有する。");
                    }
                }
                Assert.That(rtAssignCount, Is.EqualTo(3),
                    "A / B / C の 3 論理番号それぞれに AssignRenderTexture が発火する (Req 7.1)。");
                Assert.That(sharedRt, Is.SameAs(camera.targetTexture),
                    "共有された中間 RT は camera.targetTexture と同一インスタンス。");
            }
            finally
            {
                assigner.MirrorManager.Dispose();
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void AssignCamera_MirrorDetected_SlotsRemainCameraSlotForBothIndexes()
        {
            // ミラー Texture モード経路でも、内部スロットは CameraSlot として登録される
            // (= 元々の Camera 入力を追跡する。これにより Unassign / SetViewportRect / 後続の
            // ミラー検知が引き続き Camera 副次インデックスで成立する)。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1 }, 1920, 1080);
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var go = new GameObject("MirrorSlotsCam");
            try
            {
                var camera = go.AddComponent<Camera>();

                assigner.AssignCamera(camera, 0, null);
                assigner.AssignCamera(camera, 1, null);

                Assert.That(assigner.Slots.TryGet(0, out var slot0), Is.True);
                Assert.That(slot0, Is.InstanceOf<CameraSlot>(),
                    "ミラー Texture モード経路でも A のスロットは CameraSlot として保持される。");
                Assert.That(((CameraSlot)slot0).Camera, Is.SameAs(camera));

                Assert.That(assigner.Slots.TryGet(1, out var slot1), Is.True);
                Assert.That(slot1, Is.InstanceOf<CameraSlot>(),
                    "ミラー Texture モード経路でも B のスロットは CameraSlot として保持される。");
                Assert.That(((CameraSlot)slot1).Camera, Is.SameAs(camera));

                Assert.That(
                    assigner.Slots.GetCameraLogicalIndexes(camera),
                    Is.EquivalentTo(new[] { 0, 1 }),
                    "副次インデックスには A / B の双方が登録される (ミラー検知の継続成立に必要)。");
            }
            finally
            {
                assigner.MirrorManager.Dispose();
                UnityEngine.Object.DestroyImmediate(go);
            }
        }
    }
}
