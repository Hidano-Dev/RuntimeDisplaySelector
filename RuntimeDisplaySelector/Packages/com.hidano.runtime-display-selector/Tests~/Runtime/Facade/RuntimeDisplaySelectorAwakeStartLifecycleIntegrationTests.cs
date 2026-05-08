using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Hidano.RuntimeDisplaySelector.Tests.Facade.Mocks;

namespace Hidano.RuntimeDisplaySelector.Tests.Facade
{
    /// <summary>
    /// entry-point-facade tasks.md タスク 10.1
    /// 「Awake→Start→Restore→InitialAssignments 一連シーケンスの統合テスト」の観測可能な完了条件を pin する EditMode テスト
    /// (Req 3.5 / 6.2 / 6.3 / 6.4 / 11.1 / 11.2 / 11.3 / 11.4)。
    /// </summary>
    /// <remarks>
    /// <para>
    /// 検証対象 (end-to-end に近い形での Facade 全体シナリオ):
    /// </para>
    /// <list type="bullet">
    /// <item><description>
    /// モック具象を差し替えた Facade で、<see cref="AutoRestoreTiming"/> 3 値 ×
    /// <see cref="RestoreResult"/> 4 パターン × <see cref="RuntimeDisplaySelector.InitialAssignments"/> 有無 (2 通り) の
    /// 計 24 ケースを <c>Awake</c> → <c>Start</c> → <c>OnDestroy</c> ライフサイクルで通し、
    /// (1) <c>Restore</c> 呼び出し回数とタイミング、(2) <c>InitialAssignments</c> 適用回数 (= 下位層
    /// <c>IDisplayAssigner.AssignCamera</c> 呼び出し回数)、(3) <c>OnDestroy</c> Dispose チェーンの順序
    /// が Req 3.5 / 6 / 11 と一致することを検証する。
    /// </description></item>
    /// <item><description>
    /// <c>Awake</c> 総処理時間が 100ms 未満 (モック計測) であること、<c>OnDestroy</c> の Dispose チェーン総時間が
    /// 100ms 未満であることを <see cref="Stopwatch"/> で計測し、計測値を <see cref="UnityEngine.Debug.Log"/> で
    /// 残す (観測可能な完了条件、design.md / Req 12 の SLA に整合する目安)。
    /// </description></item>
    /// </list>
    /// <para>
    /// 既存の per-feature テスト (<see cref="RuntimeDisplaySelectorAutoRestoreTimingTests"/> /
    /// <see cref="RuntimeDisplaySelectorRestoreInitialApplyTests"/> /
    /// <see cref="RuntimeDisplaySelectorOnDestroyDisposeChainTests"/>) と重複する観測点もあるが、本テストは
    /// 単一テスト内でフルライフサイクル (Awake → Start → OnDestroy) を 1 度通して end-to-end の不変条件
    /// (組み合わせ依存の副作用が他フェーズに混入していないこと) を担保することを目的とする。
    /// </para>
    /// </remarks>
    [TestFixture]
    public sealed class RuntimeDisplaySelectorAwakeStartLifecycleIntegrationTests
    {
        private GameObject _facadeGo;
        private readonly List<GameObject> _cameraGos = new List<GameObject>();

        // Req 12 SLA 目安。タスク 10.1 観測可能な完了条件「Awake / OnDestroy 各 100ms 未満」と整合する。
        private const long PerformanceBudgetMillis = 100;

        [SetUp]
        public void SetUp()
        {
            LifecycleFacade.ClearPendingConfig();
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
            LifecycleFacade.ClearPendingConfig();
            ResetCurrentForSafety();
        }

        private static void ResetCurrentForSafety()
        {
            var prop = typeof(RuntimeDisplaySelector).GetProperty(
                "Current",
                BindingFlags.Public | BindingFlags.Static);
            prop?.GetSetMethod(nonPublic: true)?.Invoke(null, new object[] { null });
        }

        // ===================== 24 ケース: 3 タイミング × 4 RestoreResult × 2 InitialAssignments =====================

        /// <summary>
        /// 24 ケース分の <see cref="LifecycleCase"/> を生成する。
        /// 期待値 (Restore 回数 / InitialAssignments 適用回数) はテスト本体で
        /// <see cref="LifecycleCase"/> から計算する (生成側に責務を持たせない)。
        /// </summary>
        public static IEnumerable<LifecycleCase> AllLifecycleCases()
        {
            var timings = new[]
            {
                AutoRestoreTiming.None,
                AutoRestoreTiming.AfterAwake,
                AutoRestoreTiming.AfterStart,
            };

            // Req 11.2 / 11.3: 4 パターンの RestoreResult。
            //   (Applied, Skipped, LoadedFromDefaultState) = (0, 0, true)  → 適用 (Req 11.2)
            //   (0, 0, false) → 適用 (Req 11.2)
            //   (2, 0, false) → 非適用 (Req 11.3)
            //   (0, 1, false) → 非適用 (Req 11.3)
            var restoreResults = new (int applied, int skipped, bool loadedFromDefaultState, string label)[]
            {
                (0, 0, true,  "Default"),
                (0, 0, false, "EmptyFile"),
                (2, 0, false, "AppliedNonZero"),
                (0, 1, false, "SkippedNonZero"),
            };

            var hasInitial = new[] { false, true };

            foreach (var timing in timings)
            {
                foreach (var rr in restoreResults)
                {
                    foreach (var hi in hasInitial)
                    {
                        yield return new LifecycleCase(
                            timing,
                            new RestoreResult(rr.applied, rr.skipped, rr.loadedFromDefaultState),
                            rr.label,
                            hi);
                    }
                }
            }
        }

        [Test]
        [TestCaseSource(nameof(AllLifecycleCases))]
        public void Awake_Start_OnDestroy_FullLifecycle_MatchesExpectedSequence(LifecycleCase lc)
        {
            // ----- Arrange (モック具象 4 種を差し込み) -----
            var disposeRecorder = new MockDisposeRecorder();
            var info = new DisposableMockDisplayInfoProvider(disposeRecorder, "InfoProvider");
            var senderStore = new DisposableMockSpoutSenderStore(disposeRecorder, "SenderStore");
            var assigner = new DisposableMockDisplayAssigner(disposeRecorder, "Assigner");
            var assignmentStore = new DisposableMockAssignmentStore(disposeRecorder, "AssignmentStore");
            assignmentStore.ConfigureRestoreResult(lc.RestoreResult);

            LifecycleFacade.SetReturnValues(info, senderStore, assigner, assignmentStore);

            var facade = NewFacade();
            var capturing = new CapturingLogger();
            facade.Logger = capturing.AsCallback();
            facade.AutoRestoreTiming = lc.Timing;

            if (lc.HasInitial)
            {
                var camera = NewCamera($"Cam_{lc}");
                facade.InitialAssignments = new List<InitialAssignmentEntry>
                {
                    new InitialAssignmentEntry
                    {
                        camera = camera,
                        displayIndex = 0,
                        useViewportRect = false,
                    },
                };
            }
            else
            {
                facade.InitialAssignments = new List<InitialAssignmentEntry>();
            }

            // ----- Act: Awake → Start → OnDestroy をリフレクションで順次起動 -----
            // EditMode では MonoBehaviour ライフサイクルが自動発火しないため、private フックを直接呼び出す
            // (RuntimeDisplaySelectorOnDestroyDisposeChainTests 等と同方針)。
            InvokeAwake(facade);

            // 4 下位層が Awake で構築済みであること (Req 3.5 / 4.3 / Req 15)
            Assert.That(facade.DisplayInfoProvider, Is.SameAs(info),
                $"Req 3.5 / 15: Awake 後に DisplayInfoProvider が差し替えモックを参照していること ({lc}).");
            Assert.That(facade.SenderStore, Is.SameAs(senderStore),
                $"Req 3.5 / 15: Awake 後に SenderStore が差し替えモックを参照していること ({lc}).");
            Assert.That(facade.Assigner, Is.SameAs(assigner),
                $"Req 3.5 / 15: Awake 後に Assigner が差し替えモックを参照していること ({lc}).");
            Assert.That(facade.AssignmentStore, Is.SameAs(assignmentStore),
                $"Req 3.5 / 15: Awake 後に AssignmentStore が差し替えモックを参照していること ({lc}).");
            Assert.That(RuntimeDisplaySelector.Current, Is.SameAs(facade),
                $"Req 4.3: Awake 後に Current が本 Facade を指すこと ({lc}).");

            InvokeStart(facade);

            // ----- Assert: シーケンス検証 -----
            var restoreCount = CountCalls(assignmentStore.Recorder, "Restore");
            var assignCameraCount = CountCalls(assigner.Recorder, "AssignCamera");

            // Req 6.2 / 6.3 / 6.4: Restore 呼び出し回数とタイミング (None=0, AfterAwake=1, AfterStart=1)。
            Assert.That(restoreCount, Is.EqualTo(lc.ExpectedRestoreCount),
                $"Req 6.2/6.3/6.4: AutoRestoreTiming={lc.Timing} で Restore 呼び出し回数が期待値と一致 ({lc}).");

            // Req 11.1 / 11.2 / 11.3 / 11.4: InitialAssignments 適用回数 (= AssignCamera 呼び出し回数)。
            Assert.That(assignCameraCount, Is.EqualTo(lc.ExpectedInitialApplyCount),
                $"Req 11.1〜11.4: AutoRestoreTiming={lc.Timing}, RestoreResult={lc.RestoreResultLabel}, " +
                $"HasInitial={lc.HasInitial} で InitialAssignments 適用回数が期待値と一致 ({lc}).");

            // ----- Act 2: OnDestroy で Dispose チェーンを起動し順序を観測 -----
            InvokeOnDestroy(facade);

            // Req 12.1 / 12.2: 4 下位層が依存逆順で Dispose される。
            Assert.That(disposeRecorder.Count, Is.EqualTo(4),
                $"Req 12.1: OnDestroy 後に 4 下位層すべてが Dispose されること ({lc}).");
            Assert.That(disposeRecorder.Entries[0], Is.EqualTo("AssignmentStore"),
                $"Req 12.1: 1 番目に AssignmentStore.Dispose が呼ばれること ({lc}).");
            Assert.That(disposeRecorder.Entries[1], Is.EqualTo("Assigner"),
                $"Req 12.1: 2 番目に Assigner.Dispose が呼ばれること ({lc}).");
            Assert.That(disposeRecorder.Entries[2], Is.EqualTo("SenderStore"),
                $"Req 12.1: 3 番目に SenderStore.Dispose が呼ばれること ({lc}).");
            Assert.That(disposeRecorder.Entries[3], Is.EqualTo("InfoProvider"),
                $"Req 12.1: 4 番目に InfoProvider.Dispose が呼ばれること ({lc}).");

            // Req 12.4 / 12.5: OnDestroy 完了後に下位層参照と Current が null 化される。
            Assert.That(facade.DisplayInfoProvider, Is.Null,
                $"Req 12.4: OnDestroy 完了後に DisplayInfoProvider が null 化される ({lc}).");
            Assert.That(facade.AssignmentStore, Is.Null,
                $"Req 12.4: OnDestroy 完了後に AssignmentStore が null 化される ({lc}).");
            Assert.That(RuntimeDisplaySelector.Current, Is.Null,
                $"Req 12.5: OnDestroy 完了後に Current が null に戻る ({lc}).");
        }

        // ===================== 性能計測: Awake / OnDestroy < 100ms =====================

        [Test]
        public void Awake_TotalElapsed_IsBelowBudget_WithMocks()
        {
            // タスク 10.1 観測可能な完了条件: Awake 総処理時間が 100ms 未満 (モック計測)。
            var disposeRecorder = new MockDisposeRecorder();
            var info = new DisposableMockDisplayInfoProvider(disposeRecorder, "InfoProvider");
            var senderStore = new DisposableMockSpoutSenderStore(disposeRecorder, "SenderStore");
            var assigner = new DisposableMockDisplayAssigner(disposeRecorder, "Assigner");
            var assignmentStore = new DisposableMockAssignmentStore(disposeRecorder, "AssignmentStore");
            assignmentStore.ConfigureRestoreResult(new RestoreResult(0, 0, true));
            LifecycleFacade.SetReturnValues(info, senderStore, assigner, assignmentStore);

            var facade = NewFacade();
            facade.AutoRestoreTiming = AutoRestoreTiming.AfterAwake;
            var camera = NewCamera("CamPerfAwake");
            facade.InitialAssignments = new List<InitialAssignmentEntry>
            {
                new InitialAssignmentEntry { camera = camera, displayIndex = 0, useViewportRect = false },
            };

            var sw = Stopwatch.StartNew();
            InvokeAwake(facade);
            sw.Stop();

            // 観測可能な完了条件: 計測値を Debug.Log で残す (集計しやすい形式で出力)。
            UnityEngine.Debug.Log(
                $"[task-10.1][perf] Awake elapsed: {sw.ElapsedMilliseconds} ms " +
                $"(budget {PerformanceBudgetMillis} ms, mocks substituted).");

            Assert.That(sw.ElapsedMilliseconds, Is.LessThan(PerformanceBudgetMillis),
                $"タスク 10.1: Awake 総処理時間が {PerformanceBudgetMillis}ms 未満であること " +
                $"(実測 {sw.ElapsedMilliseconds}ms)。");
        }

        [Test]
        public void OnDestroy_DisposeChainElapsed_IsBelowBudget_WithMocks()
        {
            // タスク 10.1 観測可能な完了条件: OnDestroy の Dispose チェーン総時間が 100ms 未満。
            var disposeRecorder = new MockDisposeRecorder();
            var info = new DisposableMockDisplayInfoProvider(disposeRecorder, "InfoProvider");
            var senderStore = new DisposableMockSpoutSenderStore(disposeRecorder, "SenderStore");
            var assigner = new DisposableMockDisplayAssigner(disposeRecorder, "Assigner");
            var assignmentStore = new DisposableMockAssignmentStore(disposeRecorder, "AssignmentStore");
            assignmentStore.ConfigureRestoreResult(new RestoreResult(0, 0, true));
            LifecycleFacade.SetReturnValues(info, senderStore, assigner, assignmentStore);

            var facade = NewFacade();
            facade.AutoRestoreTiming = AutoRestoreTiming.AfterAwake;
            InvokeAwake(facade);

            var sw = Stopwatch.StartNew();
            InvokeOnDestroy(facade);
            sw.Stop();

            UnityEngine.Debug.Log(
                $"[task-10.1][perf] OnDestroy dispose-chain elapsed: {sw.ElapsedMilliseconds} ms " +
                $"(budget {PerformanceBudgetMillis} ms, mocks substituted).");

            Assert.That(sw.ElapsedMilliseconds, Is.LessThan(PerformanceBudgetMillis),
                $"タスク 10.1: OnDestroy Dispose チェーン総時間が {PerformanceBudgetMillis}ms 未満であること " +
                $"(実測 {sw.ElapsedMilliseconds}ms)。");
            Assert.That(disposeRecorder.Count, Is.EqualTo(4),
                "タスク 10.1: Dispose チェーンが 4 件すべて完了している前提で計測している。");
        }

        // ===================== helpers =====================

        private LifecycleFacade NewFacade()
        {
            _facadeGo = new GameObject(nameof(RuntimeDisplaySelectorAwakeStartLifecycleIntegrationTests));
            return _facadeGo.AddComponent<LifecycleFacade>();
        }

        private Camera NewCamera(string name)
        {
            var go = new GameObject(name);
            _cameraGos.Add(go);
            return go.AddComponent<Camera>();
        }

        private static int CountCalls(MockCallRecorder recorder, string methodName)
        {
            var count = 0;
            for (var i = 0; i < recorder.Calls.Count; i++)
            {
                if (recorder.Calls[i].MethodName == methodName)
                {
                    count++;
                }
            }
            return count;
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

        private static void InvokeOnDestroy(RuntimeDisplaySelector facade)
        {
            var onDestroy = typeof(RuntimeDisplaySelector).GetMethod(
                "OnDestroy",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assume.That(onDestroy, Is.Not.Null,
                "RuntimeDisplaySelector.OnDestroy (private) が見つからない場合、本テストはセットアップ不能。");
            try
            {
                onDestroy.Invoke(facade, null);
            }
            catch (TargetInvocationException tie) when (tie.InnerException != null)
            {
                throw tie.InnerException;
            }
        }

        /// <summary>
        /// 24 ケース matrix の 1 セル分のパラメータ + 期待値計算。
        /// </summary>
        public sealed class LifecycleCase
        {
            public LifecycleCase(
                AutoRestoreTiming timing,
                RestoreResult restoreResult,
                string restoreResultLabel,
                bool hasInitial)
            {
                Timing = timing;
                RestoreResult = restoreResult;
                RestoreResultLabel = restoreResultLabel;
                HasInitial = hasInitial;
            }

            public AutoRestoreTiming Timing { get; }
            public RestoreResult RestoreResult { get; }
            public string RestoreResultLabel { get; }
            public bool HasInitial { get; }

            // Req 6.2 / 6.3 / 6.4: AutoRestoreTiming に応じた Restore 呼び出し回数 (None=0, AfterAwake/AfterStart=1)。
            public int ExpectedRestoreCount =>
                Timing == AutoRestoreTiming.None ? 0 : 1;

            // Req 11.1〜11.4: InitialAssignments 適用回数 (= AssignCamera 呼び出し回数)。
            //   - HasInitial==false ⇒ 0 (適用対象なし)
            //   - HasInitial==true:
            //       - Timing == None ⇒ 1 (Req 11.4: None でも Start で必ず適用)
            //       - Timing == AfterAwake/AfterStart ⇒ ShouldApply(RestoreResult) のとき 1、そうでなければ 0
            //         (Req 11.2 / 11.3 の判定: LoadedFromDefaultState=true OR Applied==0 && Skipped==0 ⇒ 適用)
            public int ExpectedInitialApplyCount
            {
                get
                {
                    if (!HasInitial)
                    {
                        return 0;
                    }
                    if (Timing == AutoRestoreTiming.None)
                    {
                        return 1;
                    }
                    return ShouldApplyByRestoreResult(RestoreResult) ? 1 : 0;
                }
            }

            private static bool ShouldApplyByRestoreResult(RestoreResult r)
            {
                if (r.LoadedFromDefaultState)
                {
                    return true;
                }
                return r.AppliedCount == 0 && r.SkippedCount == 0;
            }

            public override string ToString()
            {
                return $"Timing={Timing}, RestoreResult={RestoreResultLabel}" +
                       $"(Applied={RestoreResult.AppliedCount},Skipped={RestoreResult.SkippedCount}," +
                       $"Default={RestoreResult.LoadedFromDefaultState}), HasInitial={HasInitial}";
            }
        }

        /// <summary>
        /// 本テスト専用の <see cref="RuntimeDisplaySelector"/> 継承クラス。
        /// 4 ファクトリを override し、テスト側から差し替えたモック具象を返す。
        /// </summary>
        private sealed class LifecycleFacade : RuntimeDisplaySelector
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
