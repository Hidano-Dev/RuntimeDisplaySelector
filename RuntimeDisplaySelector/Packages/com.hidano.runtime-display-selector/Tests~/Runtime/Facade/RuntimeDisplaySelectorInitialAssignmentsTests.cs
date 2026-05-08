using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Hidano.RuntimeDisplaySelector.Tests.Facade.Mocks;

namespace Hidano.RuntimeDisplaySelector.Tests.Facade
{
    /// <summary>
    /// entry-point-facade tasks.md タスク 5.2
    /// 「<c>InitialAssignments</c> 適用エンジンの実装 (TDD)」の観測可能な完了条件を pin する
    /// (Req 9.3 / 9.4 / 9.5 / 9.6 / 9.7)。
    /// </summary>
    /// <remarks>
    /// <para>
    /// 検証対象 (適用エンジン本体):
    /// <list type="bullet">
    /// <item><description>
    /// <see cref="InitialAssignmentEntry.useViewportRect"/> == <c>true</c> の場合は
    /// <see cref="InitialAssignmentEntry.viewportRect"/> を <see cref="Rect"/>? に wrap して
    /// <see cref="IDisplayAssigner.AssignCamera"/> へ渡し、<c>false</c> の場合は <c>null</c> を
    /// 渡す (Req 9.3 / display-assignment Req 2.3 / Req 2.4 / D-8)。
    /// </description></item>
    /// <item><description>
    /// <see cref="InitialAssignmentEntry.camera"/> が <c>null</c> の要素はスキップ +
    /// <c>LogWarning</c> 1 件 (対象 <see cref="InitialAssignmentEntry.displayIndex"/> 含む) で継続 (Req 9.4)。
    /// </description></item>
    /// <item><description>
    /// 個別要素の例外 (<see cref="InvalidDisplayIndexException"/> /
    /// <see cref="DestroyedUnityObjectException"/> / <see cref="SpoutSenderCreationException"/> /
    /// その他) は catch + <c>LogError</c> 1 件で継続し、後続要素処理を止めないこと (Req 9.5)。
    /// </description></item>
    /// </list>
    /// 自動 Restore タイミングとの統合判定 (Req 11) はタスク 5.3 で別途検証する。
    /// </para>
    /// </remarks>
    [TestFixture]
    public sealed class RuntimeDisplaySelectorInitialAssignmentsTests
    {
        private GameObject _facadeGo;
        private readonly List<GameObject> _cameraGos = new List<GameObject>();

        [SetUp]
        public void SetUp()
        {
            InitialAssignmentsFacade.ClearPendingConfig();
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
            InitialAssignmentsFacade.ClearPendingConfig();
            ResetCurrentForSafety();
        }

        private static void ResetCurrentForSafety()
        {
            var prop = typeof(RuntimeDisplaySelector).GetProperty(
                "Current",
                BindingFlags.Public | BindingFlags.Static);
            prop?.GetSetMethod(nonPublic: true)?.Invoke(null, new object[] { null });
        }

        // ---------- Req 9.3: useViewportRect の写像 ----------

        [Test]
        public void Apply_UseViewportRectTrue_PassesViewportRectAsNullable()
        {
            // Req 9.3: useViewportRect == true のとき viewportRect を Rect? として渡す。
            var assigner = new MockDisplayAssigner();
            ConfigureMocks(assigner);

            var camera = NewCamera("CamA");
            var rect = new Rect(0.1f, 0.2f, 0.5f, 0.5f);

            var facade = NewFacade();
            facade.InitialAssignments = new List<InitialAssignmentEntry>
            {
                new InitialAssignmentEntry
                {
                    camera = camera,
                    displayIndex = 1,
                    useViewportRect = true,
                    viewportRect = rect,
                },
            };
            InvokeAwake(facade);

            InvokeApplyInitialAssignments(facade);

            var calls = FindAssignCameraCalls(assigner);
            Assert.That(calls.Count, Is.EqualTo(1),
                "Req 9.3: 有効な要素 1 件に対して AssignCamera が 1 度呼ばれること。");
            Assert.That(calls[0].Arguments[0], Is.SameAs(camera));
            Assert.That(calls[0].Arguments[1], Is.EqualTo(1));
            Assert.That(calls[0].Arguments[2], Is.TypeOf<Rect>(),
                "Req 9.3: useViewportRect == true のときは Rect? に wrap された値 (boxing 後 Rect 型) で渡る。");
            Assert.That((Rect)calls[0].Arguments[2], Is.EqualTo(rect));
        }

        [Test]
        public void Apply_UseViewportRectFalse_PassesNullAsViewportRect()
        {
            // Req 9.3: useViewportRect == false のとき null を渡す (viewportRect の値は無視される)。
            var assigner = new MockDisplayAssigner();
            ConfigureMocks(assigner);

            var camera = NewCamera("CamB");

            var facade = NewFacade();
            facade.InitialAssignments = new List<InitialAssignmentEntry>
            {
                new InitialAssignmentEntry
                {
                    camera = camera,
                    displayIndex = 0,
                    useViewportRect = false,
                    viewportRect = new Rect(0.0f, 0.0f, 1.0f, 1.0f),
                },
            };
            InvokeAwake(facade);

            InvokeApplyInitialAssignments(facade);

            var calls = FindAssignCameraCalls(assigner);
            Assert.That(calls.Count, Is.EqualTo(1));
            Assert.That(calls[0].Arguments[2], Is.Null,
                "Req 9.3: useViewportRect == false のときは Rect? null が渡されること。");
        }

        [Test]
        public void Apply_MultipleEntries_AppliedInListOrder()
        {
            // Req 9.3: 複数要素の場合、各要素について順次 AssignCamera が呼ばれる。
            var assigner = new MockDisplayAssigner();
            ConfigureMocks(assigner);

            var camA = NewCamera("CamA");
            var camB = NewCamera("CamB");
            var camC = NewCamera("CamC");

            var facade = NewFacade();
            facade.InitialAssignments = new List<InitialAssignmentEntry>
            {
                new InitialAssignmentEntry { camera = camA, displayIndex = 0, useViewportRect = false },
                new InitialAssignmentEntry { camera = camB, displayIndex = 1, useViewportRect = true,  viewportRect = new Rect(0, 0, 0.5f, 1.0f) },
                new InitialAssignmentEntry { camera = camC, displayIndex = 2, useViewportRect = false },
            };
            InvokeAwake(facade);

            InvokeApplyInitialAssignments(facade);

            var calls = FindAssignCameraCalls(assigner);
            Assert.That(calls.Count, Is.EqualTo(3),
                "Req 9.3: 3 要素いずれも AssignCamera が呼ばれること。");
            Assert.That(calls[0].Arguments[0], Is.SameAs(camA));
            Assert.That(calls[0].Arguments[1], Is.EqualTo(0));
            Assert.That(calls[0].Arguments[2], Is.Null);
            Assert.That(calls[1].Arguments[0], Is.SameAs(camB));
            Assert.That(calls[1].Arguments[1], Is.EqualTo(1));
            Assert.That(calls[1].Arguments[2], Is.TypeOf<Rect>());
            Assert.That(calls[2].Arguments[0], Is.SameAs(camC));
            Assert.That(calls[2].Arguments[1], Is.EqualTo(2));
            Assert.That(calls[2].Arguments[2], Is.Null);
        }

        // ---------- Req 9.4: camera == null スキップ + LogWarning ----------

        [Test]
        public void Apply_NullCameraEntry_IsSkipped_AndLogsWarningWithDisplayIndex_AndContinues()
        {
            // Req 9.4: camera == null の要素はスキップ + LogWarning (displayIndex 含む) で継続。
            var assigner = new MockDisplayAssigner();
            ConfigureMocks(assigner);

            var camValid = NewCamera("CamValid");

            var facade = NewFacade();
            facade.InitialAssignments = new List<InitialAssignmentEntry>
            {
                new InitialAssignmentEntry { camera = null,     displayIndex = 7, useViewportRect = false },
                new InitialAssignmentEntry { camera = camValid, displayIndex = 9, useViewportRect = false },
            };
            InvokeAwake(facade);

            // Req 9.4: 1 件分の Warning に displayIndex (7) が含まれること。
            LogAssert.Expect(LogType.Warning, new Regex(@"displayIndex.*7"));

            InvokeApplyInitialAssignments(facade);

            var calls = FindAssignCameraCalls(assigner);
            Assert.That(calls.Count, Is.EqualTo(1),
                "Req 9.4: null camera 要素はスキップされ AssignCamera が呼ばれない。後続要素は適用される。");
            Assert.That(calls[0].Arguments[0], Is.SameAs(camValid));
            Assert.That(calls[0].Arguments[1], Is.EqualTo(9));
        }

        [Test]
        public void Apply_AllNullCameraEntries_NoAssignCalls_AllLogged()
        {
            // Req 9.4: すべての要素が null camera のとき、すべて Warning になり AssignCamera は呼ばれない。
            var assigner = new MockDisplayAssigner();
            ConfigureMocks(assigner);

            var facade = NewFacade();
            facade.InitialAssignments = new List<InitialAssignmentEntry>
            {
                new InitialAssignmentEntry { camera = null, displayIndex = 0 },
                new InitialAssignmentEntry { camera = null, displayIndex = 1 },
            };
            InvokeAwake(facade);

            LogAssert.Expect(LogType.Warning, new Regex(@"displayIndex.*0"));
            LogAssert.Expect(LogType.Warning, new Regex(@"displayIndex.*1"));

            InvokeApplyInitialAssignments(facade);

            Assert.That(FindAssignCameraCalls(assigner).Count, Is.EqualTo(0),
                "Req 9.4: 全件 null camera ではいずれも AssignCamera を呼ばない。");
        }

        // ---------- Req 9.5: 個別例外を catch + LogError + 後続継続 ----------

        [Test]
        public void Apply_InvalidDisplayIndexException_IsCaught_AndLogsError_AndContinuesRemaining()
        {
            // Req 9.5: InvalidDisplayIndexException は catch + LogError + 後続要素処理を継続。
            var assigner = new MockDisplayAssigner();
            ConfigureMocks(assigner);

            var camFail = NewCamera("CamFail");
            var camOk = NewCamera("CamOk");

            assigner.AssignCameraExceptionFactory = (cam, idx, vr) =>
            {
                if (idx == 99)
                {
                    return new InvalidDisplayIndexException(idx, new[] { 0, 1 }, "displayIndex");
                }
                return null;
            };

            var facade = NewFacade();
            facade.InitialAssignments = new List<InitialAssignmentEntry>
            {
                new InitialAssignmentEntry { camera = camFail, displayIndex = 99 },
                new InitialAssignmentEntry { camera = camOk,   displayIndex = 1 },
            };
            InvokeAwake(facade);

            // Req 9.5: displayIndex / camera 名 / 例外メッセージを含む LogError 1 件。
            LogAssert.Expect(LogType.Error, new Regex(@"99.*CamFail|CamFail.*99"));

            InvokeApplyInitialAssignments(facade);

            var calls = FindAssignCameraCalls(assigner);
            Assert.That(calls.Count, Is.EqualTo(2),
                "Req 9.5: 例外を起こした要素以降も継続して AssignCamera が呼ばれること。");
            Assert.That(calls[0].Arguments[0], Is.SameAs(camFail));
            Assert.That(calls[1].Arguments[0], Is.SameAs(camOk));
        }

        [Test]
        public void Apply_DestroyedUnityObjectException_IsCaught_AndLogsError_AndContinuesRemaining()
        {
            // Req 9.5: DestroyedUnityObjectException も catch + LogError + 継続。
            var assigner = new MockDisplayAssigner();
            ConfigureMocks(assigner);

            var camFail = NewCamera("CamDestroyed");
            var camOk = NewCamera("CamOk");

            assigner.AssignCameraExceptionFactory = (cam, idx, vr) =>
            {
                if (idx == 0)
                {
                    return new DestroyedUnityObjectException("Camera", "camera");
                }
                return null;
            };

            var facade = NewFacade();
            facade.InitialAssignments = new List<InitialAssignmentEntry>
            {
                new InitialAssignmentEntry { camera = camFail, displayIndex = 0 },
                new InitialAssignmentEntry { camera = camOk,   displayIndex = 1 },
            };
            InvokeAwake(facade);

            LogAssert.Expect(LogType.Error, new Regex(@"DestroyedUnityObjectException|destroyed"));

            InvokeApplyInitialAssignments(facade);

            var calls = FindAssignCameraCalls(assigner);
            Assert.That(calls.Count, Is.EqualTo(2),
                "Req 9.5: DestroyedUnityObjectException 後も後続要素が処理されること。");
        }

        [Test]
        public void Apply_SpoutSenderCreationException_IsCaught_AndLogsError_AndContinuesRemaining()
        {
            // Req 9.5: SpoutSenderCreationException も catch + LogError + 継続。
            var assigner = new MockDisplayAssigner();
            ConfigureMocks(assigner);

            var camFail = NewCamera("CamSpoutFail");
            var camOk = NewCamera("CamOk");

            assigner.AssignCameraExceptionFactory = (cam, idx, vr) =>
            {
                if (idx == 2)
                {
                    return new SpoutSenderCreationException("simulated sender creation failure");
                }
                return null;
            };

            var facade = NewFacade();
            facade.InitialAssignments = new List<InitialAssignmentEntry>
            {
                new InitialAssignmentEntry { camera = camFail, displayIndex = 2 },
                new InitialAssignmentEntry { camera = camOk,   displayIndex = 3 },
            };
            InvokeAwake(facade);

            LogAssert.Expect(LogType.Error, new Regex(@"simulated sender creation failure"));

            InvokeApplyInitialAssignments(facade);

            Assert.That(FindAssignCameraCalls(assigner).Count, Is.EqualTo(2),
                "Req 9.5: SpoutSenderCreationException 後も後続要素が処理されること。");
        }

        [Test]
        public void Apply_GenericException_IsCaught_AndLogsError_AndContinuesRemaining()
        {
            // Req 9.5: 「その他」例外も catch + LogError + 継続。
            var assigner = new MockDisplayAssigner();
            ConfigureMocks(assigner);

            var camFail = NewCamera("CamGenericFail");
            var camOk = NewCamera("CamOk");

            assigner.AssignCameraExceptionFactory = (cam, idx, vr) =>
            {
                if (idx == 5)
                {
                    return new InvalidOperationException("generic unexpected failure");
                }
                return null;
            };

            var facade = NewFacade();
            facade.InitialAssignments = new List<InitialAssignmentEntry>
            {
                new InitialAssignmentEntry { camera = camFail, displayIndex = 5 },
                new InitialAssignmentEntry { camera = camOk,   displayIndex = 6 },
            };
            InvokeAwake(facade);

            LogAssert.Expect(LogType.Error, new Regex(@"generic unexpected failure"));

            InvokeApplyInitialAssignments(facade);

            Assert.That(FindAssignCameraCalls(assigner).Count, Is.EqualTo(2),
                "Req 9.5: 想定外例外でも後続要素を処理すること。");
        }

        [Test]
        public void Apply_DoesNotPropagate_ToCaller()
        {
            // Req 9.5: 個別要素の例外は伝播せず、ApplyInitialAssignments 自体は正常完走する。
            var assigner = new MockDisplayAssigner();
            ConfigureMocks(assigner);

            var cam = NewCamera("CamFail");
            assigner.AssignCameraExceptionFactory = (c, i, v) => new InvalidOperationException("boom");

            var facade = NewFacade();
            facade.InitialAssignments = new List<InitialAssignmentEntry>
            {
                new InitialAssignmentEntry { camera = cam, displayIndex = 0 },
            };
            InvokeAwake(facade);

            LogAssert.Expect(LogType.Error, new Regex(@"boom"));

            Assert.DoesNotThrow(() => InvokeApplyInitialAssignments(facade),
                "Req 9.5: 個別要素の例外は ApplyInitialAssignments 呼び出し元へ伝播しないこと。");
        }

        // ---------- Req 9.7: Awake では適用しない ----------

        [Test]
        public void Awake_DoesNotApplyInitialAssignments_Directly()
        {
            // Req 9.7: Awake で InitialAssignments を直接適用しない (Req 11 経路に従う)。
            var assigner = new MockDisplayAssigner();
            ConfigureMocks(assigner);

            var cam = NewCamera("CamAwake");

            var facade = NewFacade();
            facade.AutoRestoreTiming = AutoRestoreTiming.None;
            facade.InitialAssignments = new List<InitialAssignmentEntry>
            {
                new InitialAssignmentEntry { camera = cam, displayIndex = 0 },
            };

            InvokeAwake(facade);

            Assert.That(FindAssignCameraCalls(assigner).Count, Is.EqualTo(0),
                "Req 9.7: Awake では AssignCamera が呼ばれないこと (適用は Req 11 / タスク 5.3 経路)。");
        }

        // ---------- helpers ----------

        private InitialAssignmentsFacade NewFacade()
        {
            _facadeGo = new GameObject(nameof(RuntimeDisplaySelectorInitialAssignmentsTests));
            return _facadeGo.AddComponent<InitialAssignmentsFacade>();
        }

        private Camera NewCamera(string name)
        {
            var go = new GameObject(name);
            _cameraGos.Add(go);
            return go.AddComponent<Camera>();
        }

        private static void ConfigureMocks(MockDisplayAssigner assigner)
        {
            InitialAssignmentsFacade.SetReturnValues(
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

        private static void InvokeApplyInitialAssignments(RuntimeDisplaySelector facade)
        {
            var apply = typeof(RuntimeDisplaySelector).GetMethod(
                "ApplyInitialAssignments",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assume.That(apply, Is.Not.Null,
                "RuntimeDisplaySelector.ApplyInitialAssignments (private) が見つからない場合、本テストはセットアップ不能。");
            try
            {
                apply.Invoke(facade, null);
            }
            catch (TargetInvocationException tie) when (tie.InnerException != null)
            {
                throw tie.InnerException;
            }
        }

        private static List<MockCall> FindAssignCameraCalls(MockDisplayAssigner assigner)
        {
            var result = new List<MockCall>();
            foreach (var c in assigner.Recorder.Calls)
            {
                if (c.MethodName == "AssignCamera")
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
        private sealed class InitialAssignmentsFacade : RuntimeDisplaySelector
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
