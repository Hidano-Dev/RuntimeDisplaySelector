using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Hidano.RuntimeDisplaySelector.Tests.Facade.Mocks;

namespace Hidano.RuntimeDisplaySelector.Tests.Facade
{
    /// <summary>
    /// entry-point-facade tasks.md タスク 5.3
    /// 「<c>Restore</c> ↔ <c>InitialAssignments</c> 適用条件の統合 (TDD)」の観測可能な完了条件を pin する
    /// (Req 11.1 / 11.2 / 11.3 / 11.4 / 11.5 / 11.6)。
    /// </summary>
    /// <remarks>
    /// <para>
    /// 検証対象 (適用条件 + 公開 API 経路):
    /// <list type="bullet">
    /// <item><description>
    /// <see cref="AutoRestoreTiming.AfterAwake"/> / <see cref="AutoRestoreTiming.AfterStart"/> 経路で
    /// <see cref="RestoreResult"/> が次の 4 パターンのとき <see cref="RuntimeDisplaySelector.InitialAssignments"/> が
    /// 適用 / 非適用となること (Req 11.2 / 11.3):
    /// <list type="number">
    /// <item><description><see cref="RestoreResult.LoadedFromDefaultState"/> == <c>true</c> → 適用</description></item>
    /// <item><description><see cref="RestoreResult.AppliedCount"/> == 0 かつ <see cref="RestoreResult.SkippedCount"/> == 0 → 適用</description></item>
    /// <item><description><see cref="RestoreResult.AppliedCount"/> &gt; 0 → 非適用</description></item>
    /// <item><description><see cref="RestoreResult.SkippedCount"/> &gt; 0 → 非適用</description></item>
    /// </list>
    /// </description></item>
    /// <item><description>
    /// <see cref="AutoRestoreTiming.None"/> でも <c>Start</c> で <see cref="RuntimeDisplaySelector.InitialAssignments"/>
    /// を適用する経路 (Req 11.4)。Restore は呼ばない (Req 6.4) こと。
    /// </description></item>
    /// <item><description>
    /// <c>RestoreAssignments(RestoreOptions)</c> 公開 API 呼び出し時にも同じ判定ロジックを再利用すること (Req 11.5)。
    /// <see cref="RestoreOptions.ApplyInitialOnDefaultState"/> = <c>false</c> のときは判定結果に関わらず適用しないこと。
    /// </description></item>
    /// </list>
    /// </para>
    /// </remarks>
    [TestFixture]
    public sealed class RuntimeDisplaySelectorRestoreInitialApplyTests
    {
        private GameObject _facadeGo;
        private readonly List<GameObject> _cameraGos = new List<GameObject>();

        [SetUp]
        public void SetUp()
        {
            IntegrationFacade.ClearPendingConfig();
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
            IntegrationFacade.ClearPendingConfig();
            ResetCurrentForSafety();
        }

        private static void ResetCurrentForSafety()
        {
            var prop = typeof(RuntimeDisplaySelector).GetProperty(
                "Current",
                BindingFlags.Public | BindingFlags.Static);
            prop?.GetSetMethod(nonPublic: true)?.Invoke(null, new object[] { null });
        }

        // ===================== Req 11.2 / 11.3: 4 パターン × 2 タイミング =====================

        [Test]
        public void AfterAwake_LoadedFromDefaultStateTrue_AppliesInitialAssignments()
        {
            // Req 11.2: LoadedFromDefaultState == true で適用される。
            var assigner = new MockDisplayAssigner();
            var store = new MockAssignmentStore();
            store.ConfigureRestoreResult(new RestoreResult(0, 0, true));
            ConfigureMocks(assigner, store);

            var camera = NewCamera("CamA");
            var facade = NewFacade();
            facade.AutoRestoreTiming = AutoRestoreTiming.AfterAwake;
            facade.InitialAssignments = new List<InitialAssignmentEntry>
            {
                new InitialAssignmentEntry { camera = camera, displayIndex = 0, useViewportRect = false },
            };

            InvokeAwake(facade);

            Assert.That(CountAssignCameraCalls(assigner), Is.EqualTo(1),
                "Req 11.2: AfterAwake かつ LoadedFromDefaultState=true のとき InitialAssignments が適用されること。");
        }

        [Test]
        public void AfterAwake_AppliedZeroSkippedZero_AppliesInitialAssignments()
        {
            // Req 11.2: Applied==0 && Skipped==0 (LoadedFromDefaultState=false でも) で適用される。
            var assigner = new MockDisplayAssigner();
            var store = new MockAssignmentStore();
            store.ConfigureRestoreResult(new RestoreResult(0, 0, false));
            ConfigureMocks(assigner, store);

            var camera = NewCamera("CamB");
            var facade = NewFacade();
            facade.AutoRestoreTiming = AutoRestoreTiming.AfterAwake;
            facade.InitialAssignments = new List<InitialAssignmentEntry>
            {
                new InitialAssignmentEntry { camera = camera, displayIndex = 1, useViewportRect = false },
            };

            InvokeAwake(facade);

            Assert.That(CountAssignCameraCalls(assigner), Is.EqualTo(1),
                "Req 11.2: AfterAwake かつ Applied=0 && Skipped=0 のとき InitialAssignments が適用されること。");
        }

        [Test]
        public void AfterAwake_AppliedGreaterThanZero_DoesNotApplyInitialAssignments()
        {
            // Req 11.3: Applied>0 で非適用。
            var assigner = new MockDisplayAssigner();
            var store = new MockAssignmentStore();
            store.ConfigureRestoreResult(new RestoreResult(2, 0, false));
            ConfigureMocks(assigner, store);

            var camera = NewCamera("CamC");
            var facade = NewFacade();
            facade.AutoRestoreTiming = AutoRestoreTiming.AfterAwake;
            facade.InitialAssignments = new List<InitialAssignmentEntry>
            {
                new InitialAssignmentEntry { camera = camera, displayIndex = 0, useViewportRect = false },
            };

            InvokeAwake(facade);

            Assert.That(CountAssignCameraCalls(assigner), Is.EqualTo(0),
                "Req 11.3: AfterAwake かつ Applied>0 のとき InitialAssignments は適用されないこと (復元値優先)。");
        }

        [Test]
        public void AfterAwake_SkippedGreaterThanZero_DoesNotApplyInitialAssignments()
        {
            // Req 11.3: Skipped>0 で非適用。
            var assigner = new MockDisplayAssigner();
            var store = new MockAssignmentStore();
            store.ConfigureRestoreResult(new RestoreResult(0, 1, false));
            ConfigureMocks(assigner, store);

            var camera = NewCamera("CamD");
            var facade = NewFacade();
            facade.AutoRestoreTiming = AutoRestoreTiming.AfterAwake;
            facade.InitialAssignments = new List<InitialAssignmentEntry>
            {
                new InitialAssignmentEntry { camera = camera, displayIndex = 0, useViewportRect = false },
            };

            InvokeAwake(facade);

            Assert.That(CountAssignCameraCalls(assigner), Is.EqualTo(0),
                "Req 11.3: AfterAwake かつ Skipped>0 のとき InitialAssignments は適用されないこと。");
        }

        [Test]
        public void AfterStart_LoadedFromDefaultStateTrue_AppliesInitialAssignments()
        {
            // Req 11.2: AfterStart 経路でも同じ判定ロジック。
            var assigner = new MockDisplayAssigner();
            var store = new MockAssignmentStore();
            store.ConfigureRestoreResult(new RestoreResult(0, 0, true));
            ConfigureMocks(assigner, store);

            var camera = NewCamera("CamE");
            var facade = NewFacade();
            facade.AutoRestoreTiming = AutoRestoreTiming.AfterStart;
            facade.InitialAssignments = new List<InitialAssignmentEntry>
            {
                new InitialAssignmentEntry { camera = camera, displayIndex = 0, useViewportRect = false },
            };

            InvokeAwake(facade);
            InvokeStart(facade);

            Assert.That(CountAssignCameraCalls(assigner), Is.EqualTo(1),
                "Req 11.2: AfterStart かつ LoadedFromDefaultState=true のとき InitialAssignments が適用されること。");
        }

        [Test]
        public void AfterStart_AppliedGreaterThanZero_DoesNotApplyInitialAssignments()
        {
            // Req 11.3: AfterStart 経路でも Applied>0 で非適用。
            var assigner = new MockDisplayAssigner();
            var store = new MockAssignmentStore();
            store.ConfigureRestoreResult(new RestoreResult(3, 0, false));
            ConfigureMocks(assigner, store);

            var camera = NewCamera("CamF");
            var facade = NewFacade();
            facade.AutoRestoreTiming = AutoRestoreTiming.AfterStart;
            facade.InitialAssignments = new List<InitialAssignmentEntry>
            {
                new InitialAssignmentEntry { camera = camera, displayIndex = 0, useViewportRect = false },
            };

            InvokeAwake(facade);
            InvokeStart(facade);

            Assert.That(CountAssignCameraCalls(assigner), Is.EqualTo(0),
                "Req 11.3: AfterStart かつ Applied>0 のとき InitialAssignments は適用されないこと。");
        }

        [Test]
        public void AfterStart_SkippedGreaterThanZero_DoesNotApplyInitialAssignments()
        {
            // Req 11.3: AfterStart 経路でも Skipped>0 で非適用。
            var assigner = new MockDisplayAssigner();
            var store = new MockAssignmentStore();
            store.ConfigureRestoreResult(new RestoreResult(0, 2, false));
            ConfigureMocks(assigner, store);

            var camera = NewCamera("CamG");
            var facade = NewFacade();
            facade.AutoRestoreTiming = AutoRestoreTiming.AfterStart;
            facade.InitialAssignments = new List<InitialAssignmentEntry>
            {
                new InitialAssignmentEntry { camera = camera, displayIndex = 0, useViewportRect = false },
            };

            InvokeAwake(facade);
            InvokeStart(facade);

            Assert.That(CountAssignCameraCalls(assigner), Is.EqualTo(0),
                "Req 11.3: AfterStart かつ Skipped>0 のとき InitialAssignments は適用されないこと。");
        }

        // ===================== Req 11.4: None モードでも Start で適用 =====================

        [Test]
        public void None_DoesNotInvokeRestore_ButAppliesInitialAssignmentsAtStart()
        {
            // Req 11.4: None モードでは Restore を呼ばないが、Start で InitialAssignments を適用する。
            var assigner = new MockDisplayAssigner();
            var store = new MockAssignmentStore();
            ConfigureMocks(assigner, store);

            var camera = NewCamera("CamNone");
            var facade = NewFacade();
            facade.AutoRestoreTiming = AutoRestoreTiming.None;
            facade.InitialAssignments = new List<InitialAssignmentEntry>
            {
                new InitialAssignmentEntry { camera = camera, displayIndex = 0, useViewportRect = false },
            };

            InvokeAwake(facade);
            Assert.That(CountAssignCameraCalls(assigner), Is.EqualTo(0),
                "Req 9.7: None モードでも Awake では InitialAssignments を直接適用しない。");

            InvokeStart(facade);

            Assert.That(CountRestoreCalls(store), Is.EqualTo(0),
                "Req 6.4: None モードでは自動 Restore を呼ばないこと。");
            Assert.That(CountAssignCameraCalls(assigner), Is.EqualTo(1),
                "Req 11.4: None モードでも Start で InitialAssignments が適用されること。");
        }

        // ===================== Req 11.5: 公開 API による同一判定 =====================

        [Test]
        public void RestoreAssignments_LoadedFromDefaultStateTrue_AppliesInitialAssignments()
        {
            // Req 11.5: 公開 API 経路でも Req 11.2 の判定と同じ結果になること。
            var assigner = new MockDisplayAssigner();
            var store = new MockAssignmentStore();
            store.ConfigureRestoreResult(new RestoreResult(0, 0, true));
            ConfigureMocks(assigner, store);

            var camera = NewCamera("CamApi1");
            var facade = NewFacade();
            facade.AutoRestoreTiming = AutoRestoreTiming.None;
            facade.InitialAssignments = new List<InitialAssignmentEntry>
            {
                new InitialAssignmentEntry { camera = camera, displayIndex = 0, useViewportRect = false },
            };

            InvokeAwake(facade);
            // None モードなので Awake/Start ではまだ Restore は呼ばれない (Start も呼ばない)
            Assert.That(CountRestoreCalls(store), Is.EqualTo(0));

            var result = facade.RestoreAssignments(RestoreOptions.Default);

            Assert.That(CountRestoreCalls(store), Is.EqualTo(1),
                "Req 11.5: 公開 API は IAssignmentStore.Restore を 1 度呼ぶこと。");
            Assert.That(result.LoadedFromDefaultState, Is.True,
                "Req 11.5: 公開 API は IAssignmentStore.Restore の RestoreResult を返すこと。");
            Assert.That(CountAssignCameraCalls(assigner), Is.EqualTo(1),
                "Req 11.5 / 11.2: LoadedFromDefaultState=true のとき API 経路でも InitialAssignments が適用されること。");
        }

        [Test]
        public void RestoreAssignments_AppliedGreaterThanZero_DoesNotApplyInitialAssignments()
        {
            // Req 11.5: 公開 API 経路でも Req 11.3 の非適用判定と整合。
            var assigner = new MockDisplayAssigner();
            var store = new MockAssignmentStore();
            store.ConfigureRestoreResult(new RestoreResult(2, 0, false));
            ConfigureMocks(assigner, store);

            var camera = NewCamera("CamApi2");
            var facade = NewFacade();
            facade.AutoRestoreTiming = AutoRestoreTiming.None;
            facade.InitialAssignments = new List<InitialAssignmentEntry>
            {
                new InitialAssignmentEntry { camera = camera, displayIndex = 0, useViewportRect = false },
            };

            InvokeAwake(facade);

            var result = facade.RestoreAssignments(RestoreOptions.Default);

            Assert.That(result.AppliedCount, Is.EqualTo(2));
            Assert.That(CountAssignCameraCalls(assigner), Is.EqualTo(0),
                "Req 11.5 / 11.3: 公開 API でも Applied>0 のとき InitialAssignments は適用されないこと。");
        }

        [Test]
        public void RestoreAssignments_ApplyInitialOnDefaultStateFalse_NeverApplies()
        {
            // Req 11.5: ApplyInitialOnDefaultState == false のとき、判定がどうあれ InitialAssignments は適用しない。
            var assigner = new MockDisplayAssigner();
            var store = new MockAssignmentStore();
            store.ConfigureRestoreResult(new RestoreResult(0, 0, true));
            ConfigureMocks(assigner, store);

            var camera = NewCamera("CamApi3");
            var facade = NewFacade();
            facade.AutoRestoreTiming = AutoRestoreTiming.None;
            facade.InitialAssignments = new List<InitialAssignmentEntry>
            {
                new InitialAssignmentEntry { camera = camera, displayIndex = 0, useViewportRect = false },
            };

            InvokeAwake(facade);

            var options = new RestoreOptions(filePath: null, applyInitialOnDefaultState: false);
            var result = facade.RestoreAssignments(options);

            Assert.That(result.LoadedFromDefaultState, Is.True,
                "Req 11.5: API 経路は Restore の RestoreResult をそのまま返す。");
            Assert.That(CountAssignCameraCalls(assigner), Is.EqualTo(0),
                "Req 11.5: ApplyInitialOnDefaultState=false のとき判定が適用条件を満たしても抑止されること。");
        }

        [Test]
        public void RestoreAssignments_ForwardsFilePath_ToRestore()
        {
            // Req 6.5 / 11.5: API の RestoreOptions.FilePath が IAssignmentStore.Restore に転送される。
            var assigner = new MockDisplayAssigner();
            var store = new MockAssignmentStore();
            store.ConfigureRestoreResult(new RestoreResult(0, 0, true));
            ConfigureMocks(assigner, store);

            var facade = NewFacade();
            facade.AutoRestoreTiming = AutoRestoreTiming.None;

            InvokeAwake(facade);

            const string expectedPath = "C:/tmp/api-restore.json";
            facade.RestoreAssignments(new RestoreOptions(expectedPath));

            Assert.That(LastRestorePathArgument(store), Is.EqualTo(expectedPath),
                "Req 6.5: API 経路で渡した FilePath が Restore に転送されること。");
        }

        [Test]
        public void RestoreAssignments_EmptyFilePath_IsForwardedAsNull()
        {
            // Req 6.5: FilePath 空 / null は下位層既定パス使用 (= null として転送)。
            var assigner = new MockDisplayAssigner();
            var store = new MockAssignmentStore();
            store.ConfigureRestoreResult(new RestoreResult(0, 0, true));
            ConfigureMocks(assigner, store);

            var facade = NewFacade();
            facade.AutoRestoreTiming = AutoRestoreTiming.None;
            InvokeAwake(facade);

            facade.RestoreAssignments(new RestoreOptions(string.Empty));

            Assert.That(LastRestorePathArgument(store), Is.Null,
                "Req 6.5: FilePath 空文字列のときは null として下位層に転送されること。");
        }

        // ===================== helpers =====================

        private IntegrationFacade NewFacade()
        {
            _facadeGo = new GameObject(nameof(RuntimeDisplaySelectorRestoreInitialApplyTests));
            return _facadeGo.AddComponent<IntegrationFacade>();
        }

        private Camera NewCamera(string name)
        {
            var go = new GameObject(name);
            _cameraGos.Add(go);
            return go.AddComponent<Camera>();
        }

        private static void ConfigureMocks(MockDisplayAssigner assigner, MockAssignmentStore store)
        {
            IntegrationFacade.SetReturnValues(
                new MockDisplayInfoProvider(),
                new MockSpoutSenderStore(),
                assigner,
                store);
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

        private static void InvokeStart(RuntimeDisplaySelector facade)
        {
            var start = typeof(RuntimeDisplaySelector).GetMethod(
                "Start",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assume.That(start, Is.Not.Null,
                "RuntimeDisplaySelector.Start (private) が見つからない場合、本テストはセットアップ不能。");
            try
            {
                start.Invoke(facade, null);
            }
            catch (TargetInvocationException tie) when (tie.InnerException != null)
            {
                throw tie.InnerException;
            }
        }

        private static int CountAssignCameraCalls(MockDisplayAssigner assigner)
        {
            var count = 0;
            foreach (var c in assigner.Recorder.Calls)
            {
                if (c.MethodName == "AssignCamera")
                {
                    count++;
                }
            }
            return count;
        }

        private static int CountRestoreCalls(MockAssignmentStore store)
        {
            var count = 0;
            foreach (var c in store.Recorder.Calls)
            {
                if (c.MethodName == "Restore")
                {
                    count++;
                }
            }
            return count;
        }

        private static string LastRestorePathArgument(MockAssignmentStore store)
        {
            for (var i = store.Recorder.Calls.Count - 1; i >= 0; i--)
            {
                var call = store.Recorder.Calls[i];
                if (call.MethodName == "Restore")
                {
                    return call.Arguments.Count > 0 ? (string)call.Arguments[0] : null;
                }
            }
            Assert.Fail("Restore was never called.");
            return null;
        }

        /// <summary>
        /// 本テスト専用の <see cref="RuntimeDisplaySelector"/> 継承クラス。4 ファクトリを override し、
        /// テスト側から差し替えたモック具象を返す。
        /// </summary>
        private sealed class IntegrationFacade : RuntimeDisplaySelector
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
