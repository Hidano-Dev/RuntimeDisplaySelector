using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Hidano.RuntimeDisplaySelector.Tests.Facade.Mocks;

namespace Hidano.RuntimeDisplaySelector.Tests.Facade
{
    /// <summary>
    /// entry-point-facade tasks.md タスク 6.2
    /// 「(P) Save / Restore / Get 系 API の実装 (TDD)」の観測可能な完了条件を pin する
    /// (Req 7.3 / 7.6 / 8.6 / 11.5)。
    /// </summary>
    /// <remarks>
    /// <para>
    /// 検証対象 (公開操作 API):
    /// <list type="bullet">
    /// <item><description><see cref="RuntimeDisplaySelector.SaveAssignments()"/> /
    /// <see cref="RuntimeDisplaySelector.SaveAssignments(string)"/> は下位層 <c>bool Save(...)</c> 経路
    /// (具象が公開する <c>JsonAssignmentStore.Save</c> 相当のオーバーロード) へ委譲し、bool 成否を返す
    /// (Req 7.6 / 8.6、design.md L491 / assignment-persistence Req 4.2 / 4.7)。</description></item>
    /// <item><description>引数なし版は <see cref="RuntimeDisplaySelector.AssignmentFilePath"/> プロパティを使用、
    /// 文字列引数版は引数を直接転送する (Req 7.3 / 7.6、空文字列 / null は下位層既定パス使用)。</description></item>
    /// <item><description><see cref="RuntimeDisplaySelector.RestoreAssignments()"/> 引数なし版は
    /// <see cref="RuntimeDisplaySelector.AssignmentFilePath"/> + <see cref="RestoreOptions.Default"/> 相当の
    /// <c>ApplyInitialOnDefaultState=true</c> でタスク 5.3 の判定ロジックを再利用する (Req 11.5)。</description></item>
    /// <item><description><see cref="RuntimeDisplaySelector.RestoreAssignments(RestoreOptions)"/> も引数なし版と
    /// 同じ判定ロジックを使い、<see cref="RestoreResult"/> を一貫して返す (Req 11.5)。</description></item>
    /// <item><description><see cref="RuntimeDisplaySelector.GetAssignments"/> は下位層
    /// <see cref="IDisplayAssigner.GetCurrentAssignments"/> を呼び出してその結果をそのまま返す (Req 7.6)。</description></item>
    /// <item><description><see cref="RuntimeDisplaySelector.GetDisplays"/> は呼び出すたびに下位層
    /// <see cref="IDisplayInfoProvider.GetDisplays"/> を再実行する (Req 8.6 / display-info-provider Req 4.3)。</description></item>
    /// </list>
    /// </para>
    /// </remarks>
    [TestFixture]
    public sealed class RuntimeDisplaySelectorPersistenceQueryApiTests
    {
        private GameObject _facadeGo;
        private readonly List<GameObject> _cameraGos = new List<GameObject>();

        [SetUp]
        public void SetUp()
        {
            PersistenceQueryFacade.ClearPendingConfig();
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
            PersistenceQueryFacade.ClearPendingConfig();
            ResetCurrentForSafety();
        }

        private static void ResetCurrentForSafety()
        {
            var prop = typeof(RuntimeDisplaySelector).GetProperty(
                "Current",
                BindingFlags.Public | BindingFlags.Static);
            prop?.GetSetMethod(nonPublic: true)?.Invoke(null, new object[] { null });
        }

        // ===================== SaveAssignments =====================

        [Test]
        public void SaveAssignments_NoArgs_DelegatesToStore_WithAssignmentFilePath()
        {
            // Req 7.3 / 7.6: 引数なし版は AssignmentFilePath を下位層 Save に転送する。
            var assigner = new MockDisplayAssigner();
            var store = new MockAssignmentStore();
            ConfigureMocks(assigner, store);

            var facade = NewFacade();
            facade.AssignmentFilePath = "C:/tmp/save-target.json";
            InvokeAwake(facade);

            var result = facade.SaveAssignments();

            Assert.That(result, Is.True,
                "Req 7.6: SaveAssignments は下位層 bool 戻り値 (既定 true) をそのまま返すこと。");
            var saveCalls = FindCalls(store, "Save");
            Assert.That(saveCalls.Count, Is.EqualTo(1),
                "Req 7.6: SaveAssignments は IAssignmentStore.Save (具象 bool オーバーロード) を 1 度だけ呼ぶこと。");
            Assert.That(saveCalls[0].Arguments[1], Is.EqualTo("C:/tmp/save-target.json"),
                "Req 7.3: 引数なし SaveAssignments は AssignmentFilePath を下位層へ転送すること。");
        }

        [Test]
        public void SaveAssignments_NoArgs_EmptyFilePath_ForwardsAsNull()
        {
            // Req 6.5 / 7.3: AssignmentFilePath が空文字列のとき null として下位層既定パスを使用させる。
            var assigner = new MockDisplayAssigner();
            var store = new MockAssignmentStore();
            ConfigureMocks(assigner, store);

            var facade = NewFacade();
            facade.AssignmentFilePath = string.Empty;
            InvokeAwake(facade);

            facade.SaveAssignments();

            var saveCalls = FindCalls(store, "Save");
            Assert.That(saveCalls.Count, Is.EqualTo(1));
            Assert.That(saveCalls[0].Arguments[1], Is.Null,
                "Req 6.5 / 7.3: 空文字列 AssignmentFilePath は null へ正規化して下位層へ転送されること。");
        }

        [Test]
        public void SaveAssignments_WithFilePath_DelegatesToStore_WithGivenPath()
        {
            // Req 7.6: filePath 引数版は引数をそのまま下位層 Save に転送する (AssignmentFilePath 設定は無視)。
            var assigner = new MockDisplayAssigner();
            var store = new MockAssignmentStore();
            ConfigureMocks(assigner, store);

            var facade = NewFacade();
            facade.AssignmentFilePath = "C:/should-be-ignored.json";
            InvokeAwake(facade);

            facade.SaveAssignments("C:/custom/save.json");

            var saveCalls = FindCalls(store, "Save");
            Assert.That(saveCalls.Count, Is.EqualTo(1));
            Assert.That(saveCalls[0].Arguments[1], Is.EqualTo("C:/custom/save.json"),
                "Req 7.6: filePath 引数版は AssignmentFilePath ではなく引数をそのまま転送すること。");
        }

        [Test]
        public void SaveAssignments_PassesCurrentAssignmentsRecords_ToStore()
        {
            // Req 7.6: SaveAssignments は IDisplayAssigner.GetCurrentAssignments() の戻り値を下位層 Save に渡す。
            var assigner = new MockDisplayAssigner();
            var store = new MockAssignmentStore();
            var records = new[]
            {
                new AssignmentRecord("A", 0, null, "snd0"),
                new AssignmentRecord("B", 1, new ViewportRectValue(0, 0, 1, 1), "snd1"),
            };
            assigner.ConfigureCurrentAssignments(records);
            ConfigureMocks(assigner, store);

            var facade = NewFacade();
            InvokeAwake(facade);

            facade.SaveAssignments();

            var saveCalls = FindCalls(store, "Save");
            Assert.That(saveCalls.Count, Is.EqualTo(1));
            var passed = (IReadOnlyList<AssignmentRecord>)saveCalls[0].Arguments[0];
            Assert.That(passed, Is.Not.Null);
            Assert.That(passed.Count, Is.EqualTo(2),
                "Req 7.6: GetCurrentAssignments の戻り値件数が下位層 Save にそのまま渡ること。");
            Assert.That(passed[0].DisplayIndex, Is.EqualTo(0));
            Assert.That(passed[1].DisplayIndex, Is.EqualTo(1));
        }

        [Test]
        public void SaveAssignments_ReturnsFalse_WhenStoreReportsFailure()
        {
            // Req 7.6 / Req 8.6: 下位層 (assignment-persistence Req 4.2 / 4.7) が I/O 失敗で false を返した場合、
            // Facade は例外を伝播させずそのまま false を返す (design.md L491 Postcondition)。
            var assigner = new MockDisplayAssigner();
            var store = new MockAssignmentStore();
            store.ConfigureSaveResult(false);
            ConfigureMocks(assigner, store);

            var facade = NewFacade();
            InvokeAwake(facade);

            var result = facade.SaveAssignments();

            Assert.That(result, Is.False,
                "Req 7.6: SaveAssignments は下位層が false を返した場合 false を返すこと (例外は伝播させない)。");
        }

        [Test]
        public void SaveAssignments_ReturnsTrue_WhenStoreReportsSuccess()
        {
            // Req 7.6: 下位層が true を返した場合は true を返す。
            var assigner = new MockDisplayAssigner();
            var store = new MockAssignmentStore();
            store.ConfigureSaveResult(true);
            ConfigureMocks(assigner, store);

            var facade = NewFacade();
            InvokeAwake(facade);

            Assert.That(facade.SaveAssignments(), Is.True);
        }

        [Test]
        public void SaveAssignments_PropagatesUnexpectedException_FromStore()
        {
            // Req 7.6: 下位層が予期せぬ例外 (契約違反等) を伝播させた場合、Facade は catch せず伝播する
            // (design.md L487 公開 API Preconditions)。
            var assigner = new MockDisplayAssigner();
            var store = new MockAssignmentStore();
            store.SaveExceptionFactory = (records, path) => new ArgumentNullException("records");
            ConfigureMocks(assigner, store);

            var facade = NewFacade();
            InvokeAwake(facade);

            Assert.Throws<ArgumentNullException>(
                () => facade.SaveAssignments(),
                "Req 7.6: 下位層が伝播させた例外は Facade を貫通すること。");
        }

        // ===================== RestoreAssignments() ノーマル経路 =====================

        [Test]
        public void RestoreAssignments_NoArgs_UsesAssignmentFilePath()
        {
            // Req 7.6 / 11.5: 引数なし RestoreAssignments は AssignmentFilePath を下位層へ転送する。
            var assigner = new MockDisplayAssigner();
            var store = new MockAssignmentStore();
            store.ConfigureRestoreResult(new RestoreResult(0, 0, true));
            ConfigureMocks(assigner, store);

            var facade = NewFacade();
            facade.AutoRestoreTiming = AutoRestoreTiming.None;
            facade.AssignmentFilePath = "C:/tmp/restore-target.json";
            InvokeAwake(facade);

            facade.RestoreAssignments();

            var restoreCalls = FindCalls(store, "Restore");
            Assert.That(restoreCalls.Count, Is.EqualTo(1),
                "Req 11.5: 引数なし RestoreAssignments は IAssignmentStore.Restore を 1 度だけ呼ぶこと。");
            Assert.That(restoreCalls[0].Arguments[0], Is.EqualTo("C:/tmp/restore-target.json"),
                "Req 7.6: 引数なし RestoreAssignments は AssignmentFilePath を下位層へ転送すること。");
        }

        [Test]
        public void RestoreAssignments_NoArgs_AppliesInitialAssignments_OnDefaultState()
        {
            // Req 11.5: 引数なし RestoreAssignments もタスク 5.3 の判定ロジックを再利用すること
            // (RestoreOptions.Default 相当 = ApplyInitialOnDefaultState=true)。
            var assigner = new MockDisplayAssigner();
            var store = new MockAssignmentStore();
            store.ConfigureRestoreResult(new RestoreResult(0, 0, true));
            ConfigureMocks(assigner, store);

            var camera = NewCamera("CamRestoreNoArgs");
            var facade = NewFacade();
            facade.AutoRestoreTiming = AutoRestoreTiming.None;
            facade.InitialAssignments = new List<InitialAssignmentEntry>
            {
                new InitialAssignmentEntry { camera = camera, displayIndex = 0, useViewportRect = false },
            };
            InvokeAwake(facade);

            facade.RestoreAssignments();

            var assignCameraCalls = FindCalls(assigner, "AssignCamera");
            Assert.That(assignCameraCalls.Count, Is.EqualTo(1),
                "Req 11.5: 引数なし RestoreAssignments も判定ロジックを共有し、既定状態のとき InitialAssignments を適用する。");
        }

        [Test]
        public void RestoreAssignments_NoArgs_DoesNotApplyInitialAssignments_OnAppliedGreaterThanZero()
        {
            // Req 11.5 / 11.3: Applied>0 のとき InitialAssignments は適用されない (引数なし版でも判定共有)。
            var assigner = new MockDisplayAssigner();
            var store = new MockAssignmentStore();
            store.ConfigureRestoreResult(new RestoreResult(2, 0, false));
            ConfigureMocks(assigner, store);

            var camera = NewCamera("CamRestoreNoArgsApplied");
            var facade = NewFacade();
            facade.AutoRestoreTiming = AutoRestoreTiming.None;
            facade.InitialAssignments = new List<InitialAssignmentEntry>
            {
                new InitialAssignmentEntry { camera = camera, displayIndex = 0, useViewportRect = false },
            };
            InvokeAwake(facade);

            facade.RestoreAssignments();

            Assert.That(FindCalls(assigner, "AssignCamera").Count, Is.EqualTo(0),
                "Req 11.5 / 11.3: 引数なし RestoreAssignments も Applied>0 のとき InitialAssignments を適用しない。");
        }

        [Test]
        public void RestoreAssignments_NoArgs_ReturnsRestoreResult_FromStore()
        {
            // Req 7.6 / 11.5: 引数なし版は下位層 RestoreResult をそのまま返す。
            var assigner = new MockDisplayAssigner();
            var store = new MockAssignmentStore();
            store.ConfigureRestoreResult(new RestoreResult(3, 1, false));
            ConfigureMocks(assigner, store);

            var facade = NewFacade();
            facade.AutoRestoreTiming = AutoRestoreTiming.None;
            InvokeAwake(facade);

            var result = facade.RestoreAssignments();

            Assert.That(result.AppliedCount, Is.EqualTo(3));
            Assert.That(result.SkippedCount, Is.EqualTo(1));
            Assert.That(result.LoadedFromDefaultState, Is.False,
                "Req 7.6 / 11.5: 引数なし RestoreAssignments は下位層 RestoreResult をそのまま返すこと。");
        }

        [Test]
        public void RestoreAssignments_WithOptions_AndNoArgs_ShareJudgmentLogic()
        {
            // Req 11.5: 引数なし版とオプション版で同じ判定ロジック (RestoreResult 4 パターン分岐) が再利用されることを
            // 同一 RestoreResult / 同一 InitialAssignments で観測する。
            var assigner = new MockDisplayAssigner();
            var store = new MockAssignmentStore();
            store.ConfigureRestoreResult(new RestoreResult(0, 0, true));
            ConfigureMocks(assigner, store);

            var camera = NewCamera("CamShared");
            var facade = NewFacade();
            facade.AutoRestoreTiming = AutoRestoreTiming.None;
            facade.InitialAssignments = new List<InitialAssignmentEntry>
            {
                new InitialAssignmentEntry { camera = camera, displayIndex = 0, useViewportRect = false },
            };
            InvokeAwake(facade);

            facade.RestoreAssignments();
            facade.RestoreAssignments(RestoreOptions.Default);

            // 両経路でそれぞれ InitialAssignments が 1 度ずつ適用される (合計 2 回 AssignCamera が呼ばれる)。
            Assert.That(FindCalls(assigner, "AssignCamera").Count, Is.EqualTo(2),
                "Req 11.5: 引数なし RestoreAssignments と RestoreAssignments(RestoreOptions.Default) は判定ロジックを共有する。");
        }

        // ===================== GetAssignments =====================

        [Test]
        public void GetAssignments_DelegatesToAssigner_GetCurrentAssignments()
        {
            // Req 7.6: GetAssignments は IDisplayAssigner.GetCurrentAssignments() を 1 度呼んでその結果を返す。
            var assigner = new MockDisplayAssigner();
            var records = new[]
            {
                new AssignmentRecord("Cam0", 0, null, "snd0"),
                new AssignmentRecord("Cam2", 2, new ViewportRectValue(0, 0, 0.5f, 1), "snd2"),
            };
            assigner.ConfigureCurrentAssignments(records);
            var store = new MockAssignmentStore();
            ConfigureMocks(assigner, store);

            var facade = NewFacade();
            InvokeAwake(facade);

            var result = facade.GetAssignments();

            Assert.That(result, Is.Not.Null,
                "Req 7.6: GetAssignments は null を返さないこと (空のときは空リスト)。");
            Assert.That(result.Count, Is.EqualTo(2));
            Assert.That(result[0].DisplayIndex, Is.EqualTo(0));
            Assert.That(result[1].DisplayIndex, Is.EqualTo(2));

            var calls = FindCalls(assigner, "GetCurrentAssignments");
            Assert.That(calls.Count, Is.EqualTo(1),
                "Req 7.6: GetAssignments は IDisplayAssigner.GetCurrentAssignments を 1 度だけ呼ぶこと。");
        }

        // ===================== GetDisplays =====================

        [Test]
        public void GetDisplays_DelegatesToInfoProvider_OnEachCall()
        {
            // Req 7.6 / 8.6 / display-info-provider Req 4.3: GetDisplays は呼び出すたびに
            // IDisplayInfoProvider.GetDisplays を再実行すること (キャッシュしない)。
            var info = new MockDisplayInfoProvider();
            info.ConfigureDisplays(new[]
            {
                new DisplayInfo(0, "Display 0", 1920, 1080),
                new DisplayInfo(1, "Display 1", 2560, 1440),
            });
            var store = new MockAssignmentStore();
            ConfigureMocksWithInfoProvider(info, new MockDisplayAssigner(), store);

            var facade = NewFacade();
            InvokeAwake(facade);

            var first = facade.GetDisplays();
            var second = facade.GetDisplays();

            Assert.That(first.Count, Is.EqualTo(2));
            Assert.That(second.Count, Is.EqualTo(2));

            var calls = FindCalls(info, "GetDisplays");
            Assert.That(calls.Count, Is.EqualTo(2),
                "Req 8.6 / Req 7.6: GetDisplays() 呼び出しごとに下位層 IDisplayInfoProvider.GetDisplays が再実行されること。");
        }

        [Test]
        public void GetDisplays_ReturnsFreshSnapshot_WhenProviderConfigurationChanges()
        {
            // display-info-provider Req 4.3: 呼び出すたびに最新スナップショット。
            var info = new MockDisplayInfoProvider();
            info.ConfigureDisplays(new[] { new DisplayInfo(0, "Initial", 1920, 1080) });
            var store = new MockAssignmentStore();
            ConfigureMocksWithInfoProvider(info, new MockDisplayAssigner(), store);

            var facade = NewFacade();
            InvokeAwake(facade);

            var first = facade.GetDisplays();
            Assert.That(first.Count, Is.EqualTo(1));
            Assert.That(first[0].Name, Is.EqualTo("Initial"));

            info.ConfigureDisplays(new[]
            {
                new DisplayInfo(0, "Updated A", 3840, 2160),
                new DisplayInfo(1, "Updated B", 1280, 720),
            });

            var second = facade.GetDisplays();
            Assert.That(second.Count, Is.EqualTo(2),
                "Req 8.6: 下位層構成変化を呼び出しごとに反映すること。");
            Assert.That(second[0].Name, Is.EqualTo("Updated A"));
        }

        // ===================== helpers =====================

        private PersistenceQueryFacade NewFacade()
        {
            _facadeGo = new GameObject(nameof(RuntimeDisplaySelectorPersistenceQueryApiTests));
            return _facadeGo.AddComponent<PersistenceQueryFacade>();
        }

        private Camera NewCamera(string name)
        {
            var go = new GameObject(name);
            _cameraGos.Add(go);
            return go.AddComponent<Camera>();
        }

        private static void ConfigureMocks(MockDisplayAssigner assigner, MockAssignmentStore store)
        {
            PersistenceQueryFacade.SetReturnValues(
                new MockDisplayInfoProvider(),
                new MockSpoutSenderStore(),
                assigner,
                store);
        }

        private static void ConfigureMocksWithInfoProvider(
            MockDisplayInfoProvider info,
            MockDisplayAssigner assigner,
            MockAssignmentStore store)
        {
            PersistenceQueryFacade.SetReturnValues(
                info,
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

        private static List<MockCall> FindCalls(MockAssignmentStore store, string methodName)
        {
            var result = new List<MockCall>();
            foreach (var c in store.Recorder.Calls)
            {
                if (c.MethodName == methodName)
                {
                    result.Add(c);
                }
            }
            return result;
        }

        private static List<MockCall> FindCalls(MockDisplayInfoProvider info, string methodName)
        {
            var result = new List<MockCall>();
            foreach (var c in info.Recorder.Calls)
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
        private sealed class PersistenceQueryFacade : RuntimeDisplaySelector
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
