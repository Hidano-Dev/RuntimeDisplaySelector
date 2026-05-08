using System;
using NUnit.Framework;
using UnityEngine;
using Hidano.RuntimeDisplaySelector.Assignment.Tests.Support;

namespace Hidano.RuntimeDisplaySelector.Assignment.Tests
{
    /// <summary>
    /// <see cref="ISpoutSenderStore"/> 由来例外 (<see cref="SpoutSenderCreationException"/> /
    /// 未知例外) の再伝播と内部状態保全 (タスク 11.1) を検証する EditMode テスト。
    /// </summary>
    /// <remarks>
    /// <para>
    /// Req 5.6 / 5.7 / 10.5 / 10.6 / 10.7 / 10.8 を観測する。具体的には以下の 2 点を保証する:
    /// </para>
    /// <list type="number">
    ///   <item>
    ///   <description>
    ///   下位 <see cref="ISpoutSenderStore"/> 由来の例外は <see cref="DisplayAssigner"/> 内で
    ///   ラップされず、ReferenceEquals で同一インスタンスのまま呼び出し元へ再伝播される
    ///   (Req 10.5 / 10.6 / 10.7)。
    ///   </description>
    ///   </item>
    ///   <item>
    ///   <description>
    ///   下位層が例外を投げた時点で <see cref="AssignmentSlotTable"/> の状態は呼び出し前の
    ///   スナップショットと完全に一致する (Req 5.7 / 10.8 atomic 維持)。
    ///   </description>
    ///   </item>
    /// </list>
    /// </remarks>
    public sealed class DisplayAssignerExceptionPropagationTests
    {
        // ===== AssignCamera : SpoutSenderCreationException 再伝播 =====

        [Test]
        public void AssignCamera_WhenStoreThrowsSpoutSenderCreationException_RethrowsSameInstance()
        {
            // Req 10.5: SpoutSenderCreationException はラップされず同型のままであり、
            // かつ同一インスタンスとして呼び出し元へ伝播される。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1, 2 });
            var store = new FakeSpoutSenderStore();
            var thrown = new SpoutSenderCreationException(
                1,
                SenderNamingPolicy.Default.Resolve(1),
                new InvalidOperationException("forced"));
            store.AssignCameraExceptionFactory = (_, __, ___) => thrown;
            var assigner = new DisplayAssigner(provider, store);

            var go = new GameObject("ExceptPropAssignCamA");
            try
            {
                var camera = go.AddComponent<Camera>();
                var caught = Assert.Throws<SpoutSenderCreationException>(
                    () => assigner.AssignCamera(camera, 1, null),
                    "SpoutSenderCreationException は同型のまま再伝播される (Req 10.5)。");
                Assert.That(caught, Is.SameAs(thrown),
                    "下位層例外はラップされず同一インスタンスで再伝播される (Req 10.7)。");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void AssignCamera_WhenStoreThrowsSpoutSenderCreationException_LeavesSlotTableEmpty()
        {
            // Req 5.7 / 10.8: 下位層が失敗した場合、内部スロットは操作前の状態 (空) を維持する。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1, 2 });
            var store = new FakeSpoutSenderStore();
            store.ThrowSpoutSenderCreationOnAssignCamera();
            var assigner = new DisplayAssigner(provider, store);

            var go = new GameObject("ExceptPropAssignCamB");
            try
            {
                var camera = go.AddComponent<Camera>();

                Assert.Throws<SpoutSenderCreationException>(
                    () => assigner.AssignCamera(camera, 1, null));

                Assert.That(assigner.Slots.Count, Is.EqualTo(0),
                    "失敗時は新規スロットを登録しない (Req 10.8 atomic 維持)。");
                Assert.That(assigner.Slots.TryGet(1, out _), Is.False);
                Assert.That(assigner.Slots.GetCameraLogicalIndexes(camera), Is.Empty,
                    "副次インデックス (Camera → 論理番号集合) も更新されない。");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void AssignCamera_WhenStoreThrowsSpoutSenderCreationException_DoesNotMutateCameraRect()
        {
            // 失敗時には Camera.rect 上書き (Req 2.3 / 4.1) も実施しない。
            // 既存の Camera.rect 値が呼び出し前後で同一であることを観測する。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1 });
            var store = new FakeSpoutSenderStore();
            store.ThrowSpoutSenderCreationOnAssignCamera();
            var assigner = new DisplayAssigner(provider, store);

            var go = new GameObject("ExceptPropAssignCamC");
            try
            {
                var camera = go.AddComponent<Camera>();
                var originalRect = camera.rect;

                Assert.Throws<SpoutSenderCreationException>(
                    () => assigner.AssignCamera(camera, 0, new Rect(0f, 0f, 0.5f, 1f)));

                Assert.That(camera.rect, Is.EqualTo(originalRect),
                    "失敗時は Camera.rect も操作前の値を維持する (Req 10.8)。");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        // ===== AssignCamera : 未知例外 (InvalidOperationException) 再伝播 =====

        [Test]
        public void AssignCamera_WhenStoreThrowsUnknownException_RethrowsSameInstanceWithoutWrap()
        {
            // Req 10.6 / 10.7: 未知例外 (SpoutSenderCreationException 以外) もラップせず再伝播される。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1 });
            var store = new FakeSpoutSenderStore();
            var thrown = new InvalidOperationException("forced unknown failure");
            store.AssignCameraExceptionFactory = (_, __, ___) => thrown;
            var assigner = new DisplayAssigner(provider, store);

            var go = new GameObject("ExceptPropAssignCamUnknownA");
            try
            {
                var camera = go.AddComponent<Camera>();

                var caught = Assert.Throws<InvalidOperationException>(
                    () => assigner.AssignCamera(camera, 0, null),
                    "未知例外も独自例外型でラップされない (Req 10.6)。");
                Assert.That(caught, Is.SameAs(thrown),
                    "下位層例外はラップされず同一インスタンスで再伝播される (Req 10.7)。");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void AssignCamera_WhenStoreThrowsUnknownException_LeavesSlotTableEmpty()
        {
            // Req 10.8: 未知例外でも内部スロットは未変更 (atomic 維持)。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1 });
            var store = new FakeSpoutSenderStore();
            store.AssignCameraExceptionFactory = (_, __, ___) =>
                new InvalidOperationException("forced unknown failure");
            var assigner = new DisplayAssigner(provider, store);

            var go = new GameObject("ExceptPropAssignCamUnknownB");
            try
            {
                var camera = go.AddComponent<Camera>();

                Assert.Throws<InvalidOperationException>(
                    () => assigner.AssignCamera(camera, 0, null));

                Assert.That(assigner.Slots.Count, Is.EqualTo(0),
                    "未知例外でも新規スロットは登録されない (Req 10.8)。");
                Assert.That(assigner.Slots.TryGet(0, out _), Is.False);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        // ===== AssignCamera : 既存スロット ある状態での失敗時 atomic 維持 =====

        [Test]
        public void AssignCamera_WhenStoreThrows_PreservesUnrelatedExistingSlot()
        {
            // 既に別の論理番号にアサイン済みのスロットは、別番号アサインの失敗で影響を受けない
            // (Req 7.5 のスロット独立性 + Req 10.8 の atomic 維持)。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1, 2 });
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var goExisting = new GameObject("ExceptPropExisting");
            var goFailing = new GameObject("ExceptPropFailing");
            try
            {
                var existingCamera = goExisting.AddComponent<Camera>();
                assigner.AssignCamera(existingCamera, 0, null);

                // 既存スロット登録後にのみ失敗モードを有効化する。
                store.ThrowSpoutSenderCreationOnAssignCamera();

                var failingCamera = goFailing.AddComponent<Camera>();
                Assert.Throws<SpoutSenderCreationException>(
                    () => assigner.AssignCamera(failingCamera, 2, null));

                // 既存スロット (index 0) は変更されない。
                Assert.That(assigner.Slots.TryGet(0, out var existingSlot), Is.True,
                    "別番号への失敗操作で既存スロットが破壊されてはならない。");
                Assert.That(existingSlot, Is.InstanceOf<CameraSlot>());
                Assert.That(((CameraSlot)existingSlot).Camera, Is.SameAs(existingCamera));

                // 失敗対象 (index 2) は登録されていない。
                Assert.That(assigner.Slots.TryGet(2, out _), Is.False,
                    "失敗時は対象論理番号のスロットを登録しない (Req 10.8)。");

                // 副次インデックスも未更新。
                Assert.That(assigner.Slots.GetCameraLogicalIndexes(failingCamera), Is.Empty);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(goExisting);
                UnityEngine.Object.DestroyImmediate(goFailing);
            }
        }

        // ===== AssignRenderTexture : SpoutSenderCreationException 再伝播 =====

        [Test]
        public void AssignRenderTexture_WhenStoreThrowsSpoutSenderCreationException_RethrowsSameInstance()
        {
            // Req 10.5: SpoutSenderCreationException は AssignRenderTexture 経路でも
            // 同型・同一インスタンスのまま再伝播される。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1 });
            var store = new FakeSpoutSenderStore();
            var thrown = new SpoutSenderCreationException(
                0,
                SenderNamingPolicy.Default.Resolve(0),
                new InvalidOperationException("forced rt"));
            store.AssignRenderTextureExceptionFactory = (_, __, ___) => thrown;
            var assigner = new DisplayAssigner(provider, store);

            var rt = new RenderTexture(32, 32, 0);
            try
            {
                var caught = Assert.Throws<SpoutSenderCreationException>(
                    () => assigner.AssignRenderTexture(rt, 0),
                    "AssignRenderTexture でも SpoutSenderCreationException は同型で再伝播される (Req 10.5)。");
                Assert.That(caught, Is.SameAs(thrown),
                    "下位層例外はラップされず同一インスタンスで再伝播される (Req 10.7)。");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(rt);
            }
        }

        [Test]
        public void AssignRenderTexture_WhenStoreThrowsSpoutSenderCreationException_LeavesSlotTableEmpty()
        {
            // Req 10.8: 下位層失敗時は新規 RenderTextureSlot を登録しない。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1 });
            var store = new FakeSpoutSenderStore();
            store.ThrowSpoutSenderCreationOnAssignRenderTexture();
            var assigner = new DisplayAssigner(provider, store);

            var rt = new RenderTexture(32, 32, 0);
            try
            {
                Assert.Throws<SpoutSenderCreationException>(
                    () => assigner.AssignRenderTexture(rt, 0));

                Assert.That(assigner.Slots.Count, Is.EqualTo(0),
                    "失敗時は新規 RenderTextureSlot を登録しない (Req 10.8)。");
                Assert.That(assigner.Slots.TryGet(0, out _), Is.False);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(rt);
            }
        }

        // ===== AssignRenderTexture : 未知例外 (InvalidOperationException) 再伝播 =====

        [Test]
        public void AssignRenderTexture_WhenStoreThrowsUnknownException_RethrowsSameInstanceWithoutWrap()
        {
            // Req 10.6 / 10.7: 未知例外もラップせず同一インスタンスで再伝播される。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1 });
            var store = new FakeSpoutSenderStore();
            var thrown = new InvalidOperationException("forced unknown rt failure");
            store.AssignRenderTextureExceptionFactory = (_, __, ___) => thrown;
            var assigner = new DisplayAssigner(provider, store);

            var rt = new RenderTexture(32, 32, 0);
            try
            {
                var caught = Assert.Throws<InvalidOperationException>(
                    () => assigner.AssignRenderTexture(rt, 0),
                    "未知例外も独自例外型でラップされない (Req 10.6)。");
                Assert.That(caught, Is.SameAs(thrown),
                    "下位層例外はラップされず同一インスタンスで再伝播される (Req 10.7)。");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(rt);
            }
        }

        [Test]
        public void AssignRenderTexture_WhenStoreThrowsUnknownException_LeavesSlotTableEmpty()
        {
            // Req 10.8: 未知例外でも RenderTextureSlot は未登録のまま (atomic 維持)。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1 });
            var store = new FakeSpoutSenderStore();
            store.AssignRenderTextureExceptionFactory = (_, __, ___) =>
                new InvalidOperationException("forced unknown rt failure");
            var assigner = new DisplayAssigner(provider, store);

            var rt = new RenderTexture(32, 32, 0);
            try
            {
                Assert.Throws<InvalidOperationException>(
                    () => assigner.AssignRenderTexture(rt, 0));

                Assert.That(assigner.Slots.Count, Is.EqualTo(0));
                Assert.That(assigner.Slots.TryGet(0, out _), Is.False);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(rt);
            }
        }

        // ===== AssignRenderTexture : 既存スロット保持 =====

        [Test]
        public void AssignRenderTexture_WhenStoreThrows_PreservesUnrelatedExistingSlot()
        {
            // 別の論理番号に既にアサイン済みのスロットは、別番号 RT アサインの失敗で影響を受けない。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1, 2 });
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var goExisting = new GameObject("ExceptPropExistingRT");
            var rtFailing = new RenderTexture(32, 32, 0);
            try
            {
                var existingCamera = goExisting.AddComponent<Camera>();
                assigner.AssignCamera(existingCamera, 1, null);

                store.ThrowSpoutSenderCreationOnAssignRenderTexture();

                Assert.Throws<SpoutSenderCreationException>(
                    () => assigner.AssignRenderTexture(rtFailing, 2));

                // 既存 Camera スロット (index 1) は変更されない。
                Assert.That(assigner.Slots.TryGet(1, out var existingSlot), Is.True,
                    "別番号への失敗操作で既存スロットが破壊されてはならない (Req 7.5 / 10.8)。");
                Assert.That(existingSlot, Is.InstanceOf<CameraSlot>());
                Assert.That(((CameraSlot)existingSlot).Camera, Is.SameAs(existingCamera));

                // 失敗対象 (index 2) は登録されていない。
                Assert.That(assigner.Slots.TryGet(2, out _), Is.False);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(goExisting);
                UnityEngine.Object.DestroyImmediate(rtFailing);
            }
        }
    }
}
