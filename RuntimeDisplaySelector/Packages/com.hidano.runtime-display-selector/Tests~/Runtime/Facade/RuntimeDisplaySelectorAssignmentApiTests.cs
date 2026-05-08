using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Hidano.RuntimeDisplaySelector.Tests.Facade.Mocks;

namespace Hidano.RuntimeDisplaySelector.Tests.Facade
{
    /// <summary>
    /// entry-point-facade tasks.md タスク 6.1
    /// 「(P) Camera / RenderTexture アサイン API の実装 (TDD)」の観測可能な完了条件を pin する
    /// (Req 7.6 / 9.3)。
    /// </summary>
    /// <remarks>
    /// <para>
    /// 検証対象 (公開操作 API):
    /// <list type="bullet">
    /// <item><description><see cref="RuntimeDisplaySelector.AssignCameraToDisplay(UnityEngine.Camera, int)"/> は
    /// 下位層 <see cref="IDisplayAssigner.AssignCamera"/> へ <paramref name="viewportRect"/> = <c>null</c> で委譲する
    /// (Req 7.6, AssignmentOptions 省略 == ViewportRect 未指定)。</description></item>
    /// <item><description><see cref="RuntimeDisplaySelector.AssignCameraToDisplay(UnityEngine.Camera, int, AssignmentOptions)"/>
    /// は <see cref="AssignmentOptions.ViewportRect"/> をそのまま <see cref="IDisplayAssigner.AssignCamera"/> へ
    /// <c>Rect?</c> として渡す (Req 9.3 / display-assignment Req 2.3 / 2.4 / D-8)。</description></item>
    /// <item><description><see cref="RuntimeDisplaySelector.AssignRenderTextureToDisplay"/> は下位層
    /// <see cref="IDisplayAssigner.AssignRenderTexture"/> へ委譲する (Req 7.6)。</description></item>
    /// <item><description><see cref="RuntimeDisplaySelector.UnassignDisplay"/> は下位層
    /// <see cref="IDisplayAssigner.Unassign"/> へ委譲する (Req 7.6)。</description></item>
    /// <item><description>下位層例外 (<see cref="InvalidDisplayIndexException"/> /
    /// <see cref="DestroyedUnityObjectException"/> / <see cref="SpoutSenderCreationException"/> /
    /// <see cref="ArgumentNullException"/>) は Facade で catch せず伝播する
    /// (Req 7.6, Facade Public API Postconditions / design.md L487)。</description></item>
    /// </list>
    /// </para>
    /// </remarks>
    [TestFixture]
    public sealed class RuntimeDisplaySelectorAssignmentApiTests
    {
        private GameObject _facadeGo;
        private readonly List<GameObject> _cameraGos = new List<GameObject>();
        private readonly List<RenderTexture> _renderTextures = new List<RenderTexture>();

        [SetUp]
        public void SetUp()
        {
            AssignmentApiFacade.ClearPendingConfig();
            ResetCurrentForSafety();
        }

        [TearDown]
        public void TearDown()
        {
            if (_facadeGo != null)
            {
                UnityEngine.Object.DestroyImmediate(_facadeGo);
                _facadeGo = null;
            }
            foreach (var go in _cameraGos)
            {
                if (go != null)
                {
                    UnityEngine.Object.DestroyImmediate(go);
                }
            }
            _cameraGos.Clear();
            foreach (var rt in _renderTextures)
            {
                if (rt != null)
                {
                    UnityEngine.Object.DestroyImmediate(rt);
                }
            }
            _renderTextures.Clear();
            AssignmentApiFacade.ClearPendingConfig();
            ResetCurrentForSafety();
        }

        private static void ResetCurrentForSafety()
        {
            var prop = typeof(RuntimeDisplaySelector).GetProperty(
                "Current",
                BindingFlags.Public | BindingFlags.Static);
            prop?.GetSetMethod(nonPublic: true)?.Invoke(null, new object[] { null });
        }

        // ---------- AssignCameraToDisplay(Camera, int) ----------

        [Test]
        public void AssignCameraToDisplay_TwoArgs_DelegatesToAssigner_WithNullViewportRect()
        {
            // Req 7.6: AssignCameraToDisplay(camera, displayIndex) は
            // IDisplayAssigner.AssignCamera(camera, displayIndex, null) へ委譲する。
            var assigner = new MockDisplayAssigner();
            ConfigureMocks(assigner);

            var camera = NewCamera("CamA");
            var facade = NewFacade();
            InvokeAwake(facade);

            facade.AssignCameraToDisplay(camera, 2);

            var calls = FindCalls(assigner, "AssignCamera");
            Assert.That(calls.Count, Is.EqualTo(1),
                "Req 7.6: AssignCameraToDisplay は IDisplayAssigner.AssignCamera を 1 度だけ呼ぶ。");
            Assert.That(calls[0].Arguments[0], Is.SameAs(camera));
            Assert.That(calls[0].Arguments[1], Is.EqualTo(2));
            Assert.That(calls[0].Arguments[2], Is.Null,
                "Req 7.6: AssignmentOptions 省略時は ViewportRect = null として委譲される。");
        }

        // ---------- AssignCameraToDisplay(Camera, int, AssignmentOptions) ----------

        [Test]
        public void AssignCameraToDisplay_WithOptions_PassesViewportRect_AsNullable()
        {
            // Req 9.3: AssignmentOptions.ViewportRect が値ありのときは Rect? に wrap して委譲。
            var assigner = new MockDisplayAssigner();
            ConfigureMocks(assigner);

            var camera = NewCamera("CamB");
            var rect = new Rect(0.25f, 0.0f, 0.5f, 1.0f);

            var facade = NewFacade();
            InvokeAwake(facade);

            facade.AssignCameraToDisplay(camera, 1, new AssignmentOptions(rect));

            var calls = FindCalls(assigner, "AssignCamera");
            Assert.That(calls.Count, Is.EqualTo(1));
            Assert.That(calls[0].Arguments[0], Is.SameAs(camera));
            Assert.That(calls[0].Arguments[1], Is.EqualTo(1));
            Assert.That(calls[0].Arguments[2], Is.TypeOf<Rect>(),
                "Req 9.3: AssignmentOptions.ViewportRect 値あり ⇒ Rect? として渡される (boxing 後 Rect)。");
            Assert.That((Rect)calls[0].Arguments[2], Is.EqualTo(rect));
        }

        [Test]
        public void AssignCameraToDisplay_WithDefaultOptions_PassesNullViewportRect()
        {
            // Req 9.3: AssignmentOptions.Default.ViewportRect == null ⇒ null を委譲。
            var assigner = new MockDisplayAssigner();
            ConfigureMocks(assigner);

            var camera = NewCamera("CamC");
            var facade = NewFacade();
            InvokeAwake(facade);

            facade.AssignCameraToDisplay(camera, 0, AssignmentOptions.Default);

            var calls = FindCalls(assigner, "AssignCamera");
            Assert.That(calls.Count, Is.EqualTo(1));
            Assert.That(calls[0].Arguments[2], Is.Null,
                "Req 9.3: AssignmentOptions.Default は ViewportRect == null を表すため null が委譲される。");
        }

        // ---------- AssignRenderTextureToDisplay(RenderTexture, int) ----------

        [Test]
        public void AssignRenderTextureToDisplay_DelegatesToAssigner()
        {
            // Req 7.6: AssignRenderTextureToDisplay は IDisplayAssigner.AssignRenderTexture へ委譲する。
            var assigner = new MockDisplayAssigner();
            ConfigureMocks(assigner);

            var texture = NewRenderTexture();
            var facade = NewFacade();
            InvokeAwake(facade);

            facade.AssignRenderTextureToDisplay(texture, 3);

            var calls = FindCalls(assigner, "AssignRenderTexture");
            Assert.That(calls.Count, Is.EqualTo(1),
                "Req 7.6: AssignRenderTextureToDisplay は IDisplayAssigner.AssignRenderTexture を 1 度だけ呼ぶ。");
            Assert.That(calls[0].Arguments[0], Is.SameAs(texture));
            Assert.That(calls[0].Arguments[1], Is.EqualTo(3));
        }

        // ---------- UnassignDisplay(int) ----------

        [Test]
        public void UnassignDisplay_DelegatesToAssigner()
        {
            // Req 7.6: UnassignDisplay は IDisplayAssigner.Unassign へ委譲する。
            var assigner = new MockDisplayAssigner();
            ConfigureMocks(assigner);

            var facade = NewFacade();
            InvokeAwake(facade);

            facade.UnassignDisplay(5);

            var calls = FindCalls(assigner, "Unassign");
            Assert.That(calls.Count, Is.EqualTo(1),
                "Req 7.6: UnassignDisplay は IDisplayAssigner.Unassign を 1 度だけ呼ぶ。");
            Assert.That(calls[0].Arguments[0], Is.EqualTo(5));
        }

        // ---------- 例外伝播: InvalidDisplayIndexException / DestroyedUnityObjectException / SpoutSenderCreationException / ArgumentNullException ----------

        [Test]
        public void AssignCameraToDisplay_PropagatesInvalidDisplayIndexException()
        {
            // Req 7.6: 下位層が InvalidDisplayIndexException を伝播させた場合、Facade で catch せず伝播する。
            var assigner = new MockDisplayAssigner();
            ConfigureMocks(assigner);

            var camera = NewCamera("Cam");
            assigner.AssignCameraExceptionFactory = (c, i, v) =>
                new InvalidDisplayIndexException(i, new[] { 0, 1 }, "displayIndex");

            var facade = NewFacade();
            InvokeAwake(facade);

            Assert.Throws<InvalidDisplayIndexException>(
                () => facade.AssignCameraToDisplay(camera, 99),
                "Req 7.6: InvalidDisplayIndexException は Facade を貫通する。");
        }

        [Test]
        public void AssignCameraToDisplay_PropagatesDestroyedUnityObjectException()
        {
            // Req 7.6: 下位層 DestroyedUnityObjectException も伝播。
            var assigner = new MockDisplayAssigner();
            ConfigureMocks(assigner);

            var camera = NewCamera("Cam");
            assigner.AssignCameraExceptionFactory = (c, i, v) =>
                new DestroyedUnityObjectException("Camera", "camera");

            var facade = NewFacade();
            InvokeAwake(facade);

            Assert.Throws<DestroyedUnityObjectException>(
                () => facade.AssignCameraToDisplay(camera, 0),
                "Req 7.6: DestroyedUnityObjectException は Facade を貫通する。");
        }

        [Test]
        public void AssignCameraToDisplay_PropagatesSpoutSenderCreationException()
        {
            // Req 7.6: 下位層 SpoutSenderCreationException も伝播。
            var assigner = new MockDisplayAssigner();
            ConfigureMocks(assigner);

            var camera = NewCamera("Cam");
            assigner.AssignCameraExceptionFactory = (c, i, v) =>
                new SpoutSenderCreationException("simulated sender failure");

            var facade = NewFacade();
            InvokeAwake(facade);

            Assert.Throws<SpoutSenderCreationException>(
                () => facade.AssignCameraToDisplay(camera, 0),
                "Req 7.6: SpoutSenderCreationException は Facade を貫通する。");
        }

        [Test]
        public void AssignCameraToDisplay_PropagatesArgumentNullException()
        {
            // Req 7.6: 下位層 ArgumentNullException (camera == null) も伝播。
            var assigner = new MockDisplayAssigner();
            ConfigureMocks(assigner);

            assigner.AssignCameraExceptionFactory = (c, i, v) =>
                new ArgumentNullException("camera");

            var facade = NewFacade();
            InvokeAwake(facade);

            Assert.Throws<ArgumentNullException>(
                () => facade.AssignCameraToDisplay(null, 0),
                "Req 7.6: ArgumentNullException は Facade を貫通する。");
        }

        [Test]
        public void AssignRenderTextureToDisplay_PropagatesInvalidDisplayIndexException()
        {
            var assigner = new MockDisplayAssigner();
            ConfigureMocks(assigner);

            var texture = NewRenderTexture();
            assigner.AssignRenderTextureExceptionFactory = (t, i) =>
                new InvalidDisplayIndexException(i, new[] { 0 }, "displayIndex");

            var facade = NewFacade();
            InvokeAwake(facade);

            Assert.Throws<InvalidDisplayIndexException>(
                () => facade.AssignRenderTextureToDisplay(texture, 99),
                "Req 7.6: AssignRenderTextureToDisplay も下位層例外を伝播する。");
        }

        [Test]
        public void AssignRenderTextureToDisplay_PropagatesArgumentNullException()
        {
            var assigner = new MockDisplayAssigner();
            ConfigureMocks(assigner);

            assigner.AssignRenderTextureExceptionFactory = (t, i) =>
                new ArgumentNullException("texture");

            var facade = NewFacade();
            InvokeAwake(facade);

            Assert.Throws<ArgumentNullException>(
                () => facade.AssignRenderTextureToDisplay(null, 0));
        }

        [Test]
        public void UnassignDisplay_PropagatesUnderlyingException()
        {
            // Req 7.6: 下位層 Unassign の契約は no-op だが、例外伝播経路は AssignCamera と同等であることを pin する。
            var assigner = new MockDisplayAssigner();
            ConfigureMocks(assigner);

            assigner.UnassignExceptionFactory = i =>
                new InvalidOperationException("simulated unassign failure");

            var facade = NewFacade();
            InvokeAwake(facade);

            Assert.Throws<InvalidOperationException>(
                () => facade.UnassignDisplay(0),
                "Req 7.6: 下位層 Unassign 例外は Facade を貫通する。");
        }

        // ---------- helpers ----------

        private AssignmentApiFacade NewFacade()
        {
            _facadeGo = new GameObject(nameof(RuntimeDisplaySelectorAssignmentApiTests));
            return _facadeGo.AddComponent<AssignmentApiFacade>();
        }

        private Camera NewCamera(string name)
        {
            var go = new GameObject(name);
            _cameraGos.Add(go);
            return go.AddComponent<Camera>();
        }

        private RenderTexture NewRenderTexture()
        {
            var rt = new RenderTexture(64, 64, 0);
            _renderTextures.Add(rt);
            return rt;
        }

        private static void ConfigureMocks(MockDisplayAssigner assigner)
        {
            AssignmentApiFacade.SetReturnValues(
                new MockDisplayInfoProvider(),
                new MockSpoutSenderStore(),
                assigner,
                new MockAssignmentStore());
        }

        private static void InvokeAwake(RuntimeDisplaySelector facade)
        {
            var awake = typeof(RuntimeDisplaySelector).GetMethod(
                "Awake",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assume.That(awake, Is.Not.Null,
                "RuntimeDisplaySelector.Awake (private) が見つからない場合、本テストはセットアップ不能。");
            try
            {
                awake.Invoke(facade, null);
            }
            catch (TargetInvocationException tie) when (tie.InnerException != null)
            {
                throw tie.InnerException;
            }
        }

        private static List<MockCall> FindCalls(MockDisplayAssigner assigner, string methodName)
        {
            var result = new List<MockCall>();
            foreach (var c in assigner.Recorder.Calls)
            {
                if (c.MethodName == methodName)
                {
                    result.Add(c);
                }
            }
            return result;
        }

        /// <summary>
        /// 本テスト専用の <see cref="RuntimeDisplaySelector"/> 継承クラス。4 ファクトリを override し、
        /// テスト側から差し替えたモック具象を返す。
        /// </summary>
        private sealed class AssignmentApiFacade : RuntimeDisplaySelector
        {
            private static IDisplayInfoProvider _pendingInfoProvider;
            private static ISpoutSenderStore _pendingSenderStore;
            private static IDisplayAssigner _pendingAssigner;
            private static IAssignmentStore _pendingAssignmentStore;

            public static void SetReturnValues(
                IDisplayInfoProvider infoProvider,
                ISpoutSenderStore senderStore,
                IDisplayAssigner assigner,
                IAssignmentStore assignmentStore)
            {
                _pendingInfoProvider = infoProvider;
                _pendingSenderStore = senderStore;
                _pendingAssigner = assigner;
                _pendingAssignmentStore = assignmentStore;
            }

            public static void ClearPendingConfig()
            {
                _pendingInfoProvider = null;
                _pendingSenderStore = null;
                _pendingAssigner = null;
                _pendingAssignmentStore = null;
            }

            protected override IDisplayInfoProvider CreateDisplayInfoProvider() => _pendingInfoProvider;
            protected override ISpoutSenderStore CreateSenderStore() => _pendingSenderStore;
            protected override IDisplayAssigner CreateAssigner(IDisplayInfoProvider info, ISpoutSenderStore store) => _pendingAssigner;
            protected override IAssignmentStore CreateAssignmentStore(IDisplayAssigner assigner, IDisplayInfoProvider info) => _pendingAssignmentStore;
        }
    }
}
