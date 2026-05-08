using NUnit.Framework;
using UnityEngine;
using Hidano.RuntimeDisplaySelector.Assignment.Tests.Support;

namespace Hidano.RuntimeDisplaySelector.Assignment.Tests
{
    /// <summary>
    /// 同一 Camera 同一論理番号の重複アサイン時の差し替え抑止経路 (タスク 8.4 / Req 6.6 / D-5)
    /// を検証する EditMode テスト。
    /// </summary>
    /// <remarks>
    /// <para>
    /// Req 6.6 / D-5 の契約: 既に <c>(cameraX, idx)</c> でアサイン済みの状態で再度
    /// <c>AssignCamera(cameraX, idx, rect)</c> を呼んだ場合、
    /// <see cref="ISpoutSenderStore.AssignCamera"/> は再呼び出しされず (= センダー差し替えを発生させず)、
    /// <see cref="ISpoutSenderStore.Release"/> も呼び出されず、
    /// <c>Camera.rect</c> およびスロットの <c>ViewportRect</c> のみが更新される (D-5)。
    /// </para>
    /// <para>
    /// 検出は「同一論理番号スロットの既存 <see cref="CameraSlot"/> と新規 Camera 引数が
    /// <see cref="System.Object.ReferenceEquals(object, object)"/> による参照一致である」場合とする
    /// (<see cref="System.Object.Equals(object)"/> オーバーライドに依存しない)。
    /// </para>
    /// </remarks>
    public sealed class DisplayAssignerDuplicateAssignTests
    {
        [Test]
        public void AssignCamera_DuplicateSameCameraSameIndex_DoesNotInvokeStoreAssignCameraAgain()
        {
            // Req 6.6 / D-5: 同一 Camera 同一論理番号への重複アサインでは、
            // ISpoutSenderStore.AssignCamera は再呼び出しされない (差し替え抑止)。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1, 2 });
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var go = new GameObject("CameraDup");
            try
            {
                var camera = go.AddComponent<Camera>();

                assigner.AssignCamera(camera, 0, null);
                Assert.That(
                    store.CountOf(FakeSpoutSenderStore.CallKind.AssignCamera),
                    Is.EqualTo(1),
                    "前提: 1 回目のアサインで AssignCamera が 1 回呼ばれる。");

                store.ResetRecording();

                var newRect = new Rect(0f, 0f, 0.5f, 1f);
                assigner.AssignCamera(camera, 0, newRect);

                // Req 6.6: 2 度目のアサインでは AssignCamera は再呼び出しされない。
                Assert.That(
                    store.CountOf(FakeSpoutSenderStore.CallKind.AssignCamera),
                    Is.EqualTo(0),
                    "重複アサイン時は ISpoutSenderStore.AssignCamera を再呼び出ししない (Req 6.6 / D-5)。");

                // 同様に Release も呼ばれない (差し替えが発生しない契約)。
                Assert.That(
                    store.CountOf(FakeSpoutSenderStore.CallKind.Release),
                    Is.EqualTo(0),
                    "重複アサイン時はセンダー差し替えが発生しないため Release も呼ばれない (Req 6.6 / D-5)。");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void AssignCamera_DuplicateSameCameraSameIndex_UpdatesCameraRectAndSlotViewportRect()
        {
            // Req 6.6 / D-5: 重複アサイン時は ViewportRect (明示指定があれば) のみが更新される。
            // - Camera.rect が新しい指定値に同値反映される。
            // - 内部スロットの CameraSlot.ViewportRect も同値で更新される。
            // - スロットの Camera 参照および CameraPath は変更されない。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1 });
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var go = new GameObject("CameraDupRect");
            try
            {
                var camera = go.AddComponent<Camera>();

                var initialRect = new Rect(0f, 0f, 1f, 1f);
                assigner.AssignCamera(camera, 1, initialRect);

                Assert.That(assigner.Slots.TryGet(1, out var firstSlot), Is.True);
                var firstCameraSlot = (CameraSlot)firstSlot;
                var initialCameraPath = firstCameraSlot.CameraPath;

                var newRect = new Rect(0.5f, 0f, 0.5f, 1f);
                assigner.AssignCamera(camera, 1, newRect);

                // Camera.rect は新しい値に更新される。
                Assert.That(camera.rect, Is.EqualTo(newRect),
                    "重複アサインでも明示 ViewportRect は Camera.rect に同値反映される (Req 6.6)。");

                // スロットの ViewportRect も新しい値で更新される。
                Assert.That(assigner.Slots.TryGet(1, out var slot), Is.True);
                Assert.That(slot, Is.InstanceOf<CameraSlot>());
                var cameraSlot = (CameraSlot)slot;
                Assert.That(cameraSlot.ViewportRect, Is.EqualTo((Rect?)newRect),
                    "スロットの ViewportRect も新しい値で更新される (Req 6.6)。");

                // Camera 参照は同一のまま。
                Assert.That(cameraSlot.Camera, Is.SameAs(camera),
                    "重複アサインでも CameraSlot.Camera は参照一致のまま。");

                // CameraPath は再解決後も同じ文字列となる (同じ Camera で同じヒエラルキー)。
                Assert.That(cameraSlot.CameraPath, Is.EqualTo(initialCameraPath),
                    "重複アサインでも CameraPath は変化しない (同じ Camera で同じヒエラルキーのため)。");

                // 副次インデックス (Camera → 論理番号集合) は {1} のまま。
                Assert.That(
                    assigner.Slots.GetCameraLogicalIndexes(camera),
                    Is.EquivalentTo(new[] { 1 }),
                    "重複アサインでも副次インデックスは変化しない。");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void AssignCamera_DuplicateSameCameraSameIndex_WithoutViewportRect_KeepsExistingViewportRect()
        {
            // Req 2.4 / 6.6 / D-5 / D-8: 重複アサインで ViewportRect 未指定 (null) の場合、
            // Camera.rect は変更されず、スロットの ViewportRect も既存値を維持する。
            // (D-8: 未指定時は Camera.rect を変更しない契約と整合。)
            var provider = new InMemoryDisplayInfoProvider(new[] { 0 });
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var go = new GameObject("CameraDupNoRect");
            try
            {
                var camera = go.AddComponent<Camera>();
                var firstRect = new Rect(0.25f, 0.25f, 0.5f, 0.5f);

                assigner.AssignCamera(camera, 0, firstRect);
                Assert.That(camera.rect, Is.EqualTo(firstRect),
                    "前提: 1 回目のアサインで Camera.rect = firstRect。");

                store.ResetRecording();

                // 2 回目は ViewportRect 未指定 (null)。
                assigner.AssignCamera(camera, 0, null);

                // ISpoutSenderStore.AssignCamera は再呼び出しされない (Req 6.6)。
                Assert.That(
                    store.CountOf(FakeSpoutSenderStore.CallKind.AssignCamera),
                    Is.EqualTo(0));
                Assert.That(
                    store.CountOf(FakeSpoutSenderStore.CallKind.Release),
                    Is.EqualTo(0));

                // D-8: ViewportRect 未指定時は Camera.rect を変更しない (既存値を維持)。
                Assert.That(camera.rect, Is.EqualTo(firstRect),
                    "重複アサインで ViewportRect 未指定の場合は Camera.rect を変更しない (D-8)。");

                // スロットの ViewportRect も既存値 firstRect を維持する。
                Assert.That(assigner.Slots.TryGet(0, out var slot), Is.True);
                Assert.That(((CameraSlot)slot).ViewportRect, Is.EqualTo((Rect?)firstRect),
                    "ViewportRect 未指定の重複アサインではスロットの ViewportRect も既存値を維持する。");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void AssignCamera_DuplicateSameCameraSameIndex_QueriesProviderAndValidatesIndex()
        {
            // Req 5.1 / 5.5: 重複アサイン経路でも論理番号の有効性検証 (毎回問い合わせ) は実施する。
            // Provider 呼び出しは省略しない (検証ステップを skip すると有効集合外の番号で
            // 重複アサイン経路に進めてしまうため)。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1, 2 });
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var go = new GameObject("CameraDupValidate");
            try
            {
                var camera = go.AddComponent<Camera>();

                assigner.AssignCamera(camera, 1, null);
                provider.ResetRecording();
                store.ResetRecording();

                assigner.AssignCamera(camera, 1, new Rect(0f, 0f, 0.5f, 1f));

                // 重複アサインでも GetDisplays は 1 回呼ばれる (Req 5.1 / 5.5)。
                Assert.That(provider.GetDisplaysCallCount, Is.EqualTo(1),
                    "重複アサイン経路でも論理番号の有効性検証は実施される (Req 5.1 / 5.5)。");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void AssignCamera_DuplicateSameCameraSameIndex_RejectsOutOfRangeViewportRect()
        {
            // Req 4.3 / 6.6: 重複アサイン経路でも ViewportRect 範囲外 [0, 1] は
            // ArgumentOutOfRangeException を投げて、Camera.rect およびスロットを変更しない。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0 });
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var go = new GameObject("CameraDupRectOutOfRange");
            try
            {
                var camera = go.AddComponent<Camera>();
                var firstRect = new Rect(0f, 0f, 1f, 1f);

                assigner.AssignCamera(camera, 0, firstRect);
                Assert.That(camera.rect, Is.EqualTo(firstRect));

                store.ResetRecording();

                Assert.Throws<System.ArgumentOutOfRangeException>(() =>
                    assigner.AssignCamera(camera, 0, new Rect(0f, 0f, 1.5f, 1f)));

                // 例外発生時は Camera.rect / スロットを変更しない (Req 10.8 atomic 維持)。
                Assert.That(camera.rect, Is.EqualTo(firstRect),
                    "範囲外 Rect での例外時は Camera.rect を変更しない (Req 10.8)。");
                Assert.That(assigner.Slots.TryGet(0, out var slot), Is.True);
                Assert.That(((CameraSlot)slot).ViewportRect, Is.EqualTo((Rect?)firstRect),
                    "範囲外 Rect での例外時はスロットの ViewportRect を変更しない (Req 10.8)。");

                // 例外発生時は ISpoutSenderStore への呼び出しも発生しない。
                Assert.That(store.Calls.Count, Is.EqualTo(0),
                    "例外時は ISpoutSenderStore を一切呼ばない (Req 10.8)。");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }
    }
}
