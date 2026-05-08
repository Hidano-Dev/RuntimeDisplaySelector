using System;
using NUnit.Framework;
using UnityEngine;
using Hidano.RuntimeDisplaySelector.Assignment.Tests.Support;

namespace Hidano.RuntimeDisplaySelector.Assignment.Tests
{
    /// <summary>
    /// <see cref="DisplayAssigner"/> の引数検証共通パイプライン (タスク 4.3) を検証する
    /// EditMode テスト。検証順序「<c>null</c> → Destroyed → 論理ディスプレイ番号 →
    /// ViewportRect 範囲」が決定的に適用され、いずれかの失敗時に
    /// <see cref="FakeSpoutSenderStore"/> が一切呼ばれないこと (Req 1.5 / 1.6 / 2.6 / 2.7 /
    /// 3.5 / 3.6 / 4.3 / 5.3 / 10.1 / 10.2 / 10.3 / 10.8) を観測する。
    /// </summary>
    public sealed class DisplayAssignerArgumentValidationTests
    {
        // -------------------------------------------------------------------
        // コンストラクタ: 注入引数 null → ArgumentNullException (Req 1.5 / 1.6)
        // -------------------------------------------------------------------

        [Test]
        public void Constructor_WithNullDisplayInfoProvider_ThrowsArgumentNullExceptionWithParamName()
        {
            var store = new FakeSpoutSenderStore();

            var ex = Assert.Throws<ArgumentNullException>(
                () => new DisplayAssigner(null, store));

            Assert.That(ex.ParamName, Is.EqualTo("displayInfoProvider"));
        }

        [Test]
        public void Constructor_WithNullSpoutSenderStore_ThrowsArgumentNullExceptionWithParamName()
        {
            var provider = new InMemoryDisplayInfoProvider(new[] { 0 });

            var ex = Assert.Throws<ArgumentNullException>(
                () => new DisplayAssigner(provider, null));

            Assert.That(ex.ParamName, Is.EqualTo("spoutSenderStore"));
        }

        // -------------------------------------------------------------------
        // AssignCamera: null → ArgumentNullException (Req 2.6 / 10.1)
        // -------------------------------------------------------------------

        [Test]
        public void AssignCamera_WithNullCamera_ThrowsArgumentNullException_AndDoesNotCallStore()
        {
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1, 2 });
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var ex = Assert.Throws<ArgumentNullException>(
                () => assigner.AssignCamera(null, 0, null));

            Assert.That(ex.ParamName, Is.EqualTo("camera"));
            Assert.That(store.Calls, Is.Empty,
                "下位層 ISpoutSenderStore は引数検証段階で一切呼ばれてはならない (Req 10.8)。");
            // 順序契約: null は最優先で弾かれる。論理番号や Rect の検証は試みられない。
            Assert.That(provider.GetDisplaysCallCount, Is.EqualTo(0),
                "null チェックが論理番号検証より先行するため、IDisplayInfoProvider も呼ばれない。");
        }

        // -------------------------------------------------------------------
        // AssignCamera: Destroyed → DestroyedUnityObjectException (Req 2.7 / 10.3)
        // -------------------------------------------------------------------

        [Test]
        public void AssignCamera_WithDestroyedCamera_ThrowsDestroyedUnityObjectException_AndDoesNotCallStore()
        {
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1, 2 });
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var go = new GameObject("DestroyedCameraForAssign");
            var camera = go.AddComponent<Camera>();
            UnityEngine.Object.DestroyImmediate(go);

            var ex = Assert.Throws<DestroyedUnityObjectException>(
                () => assigner.AssignCamera(camera, 0, null));

            Assert.That(ex.ParamName, Is.EqualTo("camera"));
            Assert.That(ex.ObjectTypeName, Is.EqualTo("Camera"));
            Assert.That(store.Calls, Is.Empty);
            // 順序契約: Destroyed は論理番号より先行して弾かれる。
            Assert.That(provider.GetDisplaysCallCount, Is.EqualTo(0));
        }

        // -------------------------------------------------------------------
        // AssignCamera: 無効論理番号 → InvalidDisplayIndexException (Req 5.3 / 10.2)
        // -------------------------------------------------------------------

        [Test]
        public void AssignCamera_WithInvalidIndex_ThrowsInvalidDisplayIndexException_AndDoesNotCallStore()
        {
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1, 2 });
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var go = new GameObject("AliveCameraForInvalidIndex");
            try
            {
                var camera = go.AddComponent<Camera>();

                var ex = Assert.Throws<InvalidDisplayIndexException>(
                    () => assigner.AssignCamera(camera, 99, null));

                Assert.That(ex.SpecifiedIndex, Is.EqualTo(99));
                Assert.That(ex.ParamName, Is.EqualTo("displayIndex"));
                Assert.That(store.Calls, Is.Empty,
                    "論理番号検証で失敗した時点で ISpoutSenderStore は呼ばれてはならない (Req 10.8)。");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        // -------------------------------------------------------------------
        // AssignCamera: ViewportRect 範囲外 → ArgumentOutOfRangeException (Req 4.3)
        // -------------------------------------------------------------------

        [Test]
        public void AssignCamera_WithOutOfRangeViewportRect_ThrowsArgumentOutOfRangeException_AndDoesNotCallStore()
        {
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1, 2 });
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var go = new GameObject("AliveCameraForBadRect");
            try
            {
                var camera = go.AddComponent<Camera>();

                var ex = Assert.Throws<ArgumentOutOfRangeException>(
                    () => assigner.AssignCamera(camera, 0, new Rect(1.5f, 0f, 1f, 1f)));

                Assert.That(ex.ParamName, Is.EqualTo("viewportRect"));
                Assert.That(store.Calls, Is.Empty,
                    "ViewportRect 範囲検証で失敗した時点で ISpoutSenderStore は呼ばれてはならない (Req 10.8)。");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        // -------------------------------------------------------------------
        // AssignCamera: 検証順序: null は (Destroyed / 論理番号 / Rect) より優先される
        // -------------------------------------------------------------------

        [Test]
        public void AssignCamera_OrderingContract_NullCameraTakesPrecedenceOverInvalidIndexAndBadRect()
        {
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1, 2 });
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            // camera = null かつ index 無効かつ rect 範囲外でも、null が最先で投げられる契約。
            var ex = Assert.Throws<ArgumentNullException>(
                () => assigner.AssignCamera(null, 99, new Rect(2f, 2f, 2f, 2f)));

            Assert.That(ex.ParamName, Is.EqualTo("camera"));
        }

        // -------------------------------------------------------------------
        // AssignCamera: 検証順序: Destroyed は (論理番号 / Rect) より優先される
        // -------------------------------------------------------------------

        [Test]
        public void AssignCamera_OrderingContract_DestroyedCameraTakesPrecedenceOverInvalidIndexAndBadRect()
        {
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1, 2 });
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var go = new GameObject("DestroyedCameraForOrdering");
            var camera = go.AddComponent<Camera>();
            UnityEngine.Object.DestroyImmediate(go);

            // Destroyed + index 無効 + rect 範囲外 でも、Destroyed が先に弾かれる契約。
            var ex = Assert.Throws<DestroyedUnityObjectException>(
                () => assigner.AssignCamera(camera, 99, new Rect(2f, 2f, 2f, 2f)));

            Assert.That(ex.ParamName, Is.EqualTo("camera"));
            Assert.That(provider.GetDisplaysCallCount, Is.EqualTo(0));
        }

        // -------------------------------------------------------------------
        // AssignCamera: 検証順序: 論理番号は Rect 範囲より優先される
        // -------------------------------------------------------------------

        [Test]
        public void AssignCamera_OrderingContract_InvalidIndexTakesPrecedenceOverBadRect()
        {
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1, 2 });
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var go = new GameObject("AliveCameraForOrdering");
            try
            {
                var camera = go.AddComponent<Camera>();

                // index 無効 + rect 範囲外 → InvalidDisplayIndexException が先に投げられる契約。
                Assert.Throws<InvalidDisplayIndexException>(
                    () => assigner.AssignCamera(camera, 99, new Rect(2f, 2f, 2f, 2f)));

                Assert.That(store.Calls, Is.Empty);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        // -------------------------------------------------------------------
        // AssignRenderTexture: null → ArgumentNullException (Req 3.5 / 10.1)
        // -------------------------------------------------------------------

        [Test]
        public void AssignRenderTexture_WithNullTexture_ThrowsArgumentNullException_AndDoesNotCallStore()
        {
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1, 2 });
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var ex = Assert.Throws<ArgumentNullException>(
                () => assigner.AssignRenderTexture(null, 0));

            Assert.That(ex.ParamName, Is.EqualTo("texture"));
            Assert.That(store.Calls, Is.Empty);
            Assert.That(provider.GetDisplaysCallCount, Is.EqualTo(0),
                "null チェックが論理番号検証より先行するため、IDisplayInfoProvider も呼ばれない。");
        }

        // -------------------------------------------------------------------
        // AssignRenderTexture: Destroyed → DestroyedUnityObjectException (Req 3.6 / 10.3)
        // -------------------------------------------------------------------

        [Test]
        public void AssignRenderTexture_WithDestroyedTexture_ThrowsDestroyedUnityObjectException_AndDoesNotCallStore()
        {
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1, 2 });
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var rt = new RenderTexture(64, 64, 0);
            UnityEngine.Object.DestroyImmediate(rt);

            var ex = Assert.Throws<DestroyedUnityObjectException>(
                () => assigner.AssignRenderTexture(rt, 0));

            Assert.That(ex.ParamName, Is.EqualTo("texture"));
            Assert.That(ex.ObjectTypeName, Is.EqualTo("RenderTexture"));
            Assert.That(store.Calls, Is.Empty);
            Assert.That(provider.GetDisplaysCallCount, Is.EqualTo(0));
        }

        // -------------------------------------------------------------------
        // AssignRenderTexture: 無効論理番号 → InvalidDisplayIndexException (Req 5.3 / 10.2)
        // -------------------------------------------------------------------

        [Test]
        public void AssignRenderTexture_WithInvalidIndex_ThrowsInvalidDisplayIndexException_AndDoesNotCallStore()
        {
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1, 2 });
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var rt = new RenderTexture(64, 64, 0);
            try
            {
                var ex = Assert.Throws<InvalidDisplayIndexException>(
                    () => assigner.AssignRenderTexture(rt, 99));

                Assert.That(ex.SpecifiedIndex, Is.EqualTo(99));
                Assert.That(ex.ParamName, Is.EqualTo("displayIndex"));
                Assert.That(store.Calls, Is.Empty);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(rt);
            }
        }

        // -------------------------------------------------------------------
        // AssignRenderTexture: 順序契約: null は (Destroyed / 論理番号) より優先
        // -------------------------------------------------------------------

        [Test]
        public void AssignRenderTexture_OrderingContract_NullTextureTakesPrecedenceOverInvalidIndex()
        {
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1, 2 });
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var ex = Assert.Throws<ArgumentNullException>(
                () => assigner.AssignRenderTexture(null, 99));

            Assert.That(ex.ParamName, Is.EqualTo("texture"));
            Assert.That(provider.GetDisplaysCallCount, Is.EqualTo(0));
        }

        [Test]
        public void AssignRenderTexture_OrderingContract_DestroyedTakesPrecedenceOverInvalidIndex()
        {
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1, 2 });
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var rt = new RenderTexture(64, 64, 0);
            UnityEngine.Object.DestroyImmediate(rt);

            var ex = Assert.Throws<DestroyedUnityObjectException>(
                () => assigner.AssignRenderTexture(rt, 99));

            Assert.That(ex.ParamName, Is.EqualTo("texture"));
            Assert.That(provider.GetDisplaysCallCount, Is.EqualTo(0));
        }
    }
}
