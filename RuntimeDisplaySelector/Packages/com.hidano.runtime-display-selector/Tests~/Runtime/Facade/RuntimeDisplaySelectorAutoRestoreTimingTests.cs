using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Hidano.RuntimeDisplaySelector.Tests.Facade.Mocks;

namespace Hidano.RuntimeDisplaySelector.Tests.Facade
{
    /// <summary>
    /// entry-point-facade tasks.md タスク 5.1
    /// 「<c>AutoRestoreTiming</c> による <c>Restore</c> 呼び出し分岐 (TDD)」の
    /// 観測可能な完了条件を pin する (Req 6.1〜6.7)。
    /// </summary>
    /// <remarks>
    /// <para>
    /// 検証対象:
    /// <list type="bullet">
    /// <item><description>
    /// <see cref="AutoRestoreTiming.None"/> / <see cref="AutoRestoreTiming.AfterAwake"/> /
    /// <see cref="AutoRestoreTiming.AfterStart"/> の 3 値それぞれで
    /// <c>IAssignmentStore.Restore</c> が呼ばれるタイミング (呼ばれない / Awake 末 / Start) を検証 (Req 6.1〜6.4)。
    /// </description></item>
    /// <item><description>
    /// <see cref="RuntimeDisplaySelector.AssignmentFilePath"/> が <c>RestoreOptions.FilePath</c> として
    /// Restore に渡される (空 / null は下位層既定パス使用、Req 6.5)。
    /// </description></item>
    /// <item><description>
    /// Restore が例外を伝播させた場合は Facade が catch し <c>LogError</c> 1 件を残し、Awake / Start を
    /// 中断しないこと (Req 6.6)。
    /// </description></item>
    /// </list>
    /// </para>
    /// </remarks>
    [TestFixture]
    public sealed class RuntimeDisplaySelectorAutoRestoreTimingTests
    {
        private GameObject _go;

        [SetUp]
        public void SetUp()
        {
            TimingFacade.ClearPendingConfig();
        }

        [TearDown]
        public void TearDown()
        {
            if (_go != null)
            {
                UnityEngine.Object.DestroyImmediate(_go);
                _go = null;
            }
            TimingFacade.ClearPendingConfig();
            ResetCurrentForSafety();
        }

        private static void ResetCurrentForSafety()
        {
            var prop = typeof(RuntimeDisplaySelector).GetProperty(
                "Current",
                BindingFlags.Public | BindingFlags.Static);
            prop?.GetSetMethod(nonPublic: true)?.Invoke(null, new object[] { null });
        }

        [Test]
        public void AfterStart_DoesNotInvokeRestore_DuringAwake()
        {
            // Req 6.3: AutoRestoreTiming == AfterStart のとき Awake では Restore を呼ばない。
            var assignmentStore = new MockAssignmentStore();
            ConfigureMocks(assignmentStore);

            var facade = NewFacade();
            facade.AutoRestoreTiming = AutoRestoreTiming.AfterStart;
            InvokeAwake(facade);

            Assert.That(CountRestoreCalls(assignmentStore), Is.EqualTo(0),
                "Req 6.3: AfterStart 設定下では Awake で Restore が呼ばれないこと。");
        }

        [Test]
        public void AfterStart_InvokesRestore_DuringStart()
        {
            // Req 6.3: AutoRestoreTiming == AfterStart のとき Start で Restore を 1 回呼ぶ。
            var assignmentStore = new MockAssignmentStore();
            ConfigureMocks(assignmentStore);

            var facade = NewFacade();
            facade.AutoRestoreTiming = AutoRestoreTiming.AfterStart;
            InvokeAwake(facade);
            InvokeStart(facade);

            Assert.That(CountRestoreCalls(assignmentStore), Is.EqualTo(1),
                "Req 6.3: AfterStart 設定下では Start で Restore が 1 度だけ呼ばれること。");
        }

        [Test]
        public void AfterAwake_InvokesRestore_DuringAwake()
        {
            // Req 6.2: AutoRestoreTiming == AfterAwake のとき Awake 末で Restore を 1 回呼ぶ。
            var assignmentStore = new MockAssignmentStore();
            ConfigureMocks(assignmentStore);

            var facade = NewFacade();
            facade.AutoRestoreTiming = AutoRestoreTiming.AfterAwake;
            InvokeAwake(facade);

            Assert.That(CountRestoreCalls(assignmentStore), Is.EqualTo(1),
                "Req 6.2: AfterAwake 設定下では Awake で Restore が 1 度呼ばれること。");
        }

        [Test]
        public void AfterAwake_DoesNotInvokeRestore_DuringStart()
        {
            // Req 6.2 / 6.3: AfterAwake で Awake で 1 度呼んだ後、Start では追加呼び出ししない。
            var assignmentStore = new MockAssignmentStore();
            ConfigureMocks(assignmentStore);

            var facade = NewFacade();
            facade.AutoRestoreTiming = AutoRestoreTiming.AfterAwake;
            InvokeAwake(facade);
            InvokeStart(facade);

            Assert.That(CountRestoreCalls(assignmentStore), Is.EqualTo(1),
                "Req 6.2 / 6.3: AfterAwake 設定下では Start での再呼び出しがないこと (合計 1 回)。");
        }

        [Test]
        public void None_DoesNotInvokeRestore_AcrossAwakeAndStart()
        {
            // Req 6.4: AutoRestoreTiming == None のとき自動 Restore は走らない。
            var assignmentStore = new MockAssignmentStore();
            ConfigureMocks(assignmentStore);

            var facade = NewFacade();
            facade.AutoRestoreTiming = AutoRestoreTiming.None;
            InvokeAwake(facade);
            InvokeStart(facade);

            Assert.That(CountRestoreCalls(assignmentStore), Is.EqualTo(0),
                "Req 6.4: None 設定下では Awake / Start いずれでも Restore が呼ばれないこと。");
        }

        [Test]
        public void AssignmentFilePath_NonEmpty_IsForwardedToRestore_OnAfterStart()
        {
            // Req 6.5: AssignmentFilePath が非空のとき、その値が Restore の path 引数として渡る。
            var assignmentStore = new MockAssignmentStore();
            ConfigureMocks(assignmentStore);

            var facade = NewFacade();
            facade.AutoRestoreTiming = AutoRestoreTiming.AfterStart;
            facade.AssignmentFilePath = "C:/tmp/runtime-display-selector.json";
            InvokeAwake(facade);
            InvokeStart(facade);

            var lastPath = LastRestorePathArgument(assignmentStore);
            Assert.That(lastPath, Is.EqualTo("C:/tmp/runtime-display-selector.json"),
                "Req 6.5: AssignmentFilePath が非空のときその値が Restore に渡されること。");
        }

        [Test]
        public void AssignmentFilePath_Empty_IsForwardedAsNull_OnAfterStart()
        {
            // Req 6.5: AssignmentFilePath が空文字列のときは下位層既定パス使用 → null を渡す。
            var assignmentStore = new MockAssignmentStore();
            ConfigureMocks(assignmentStore);

            var facade = NewFacade();
            facade.AutoRestoreTiming = AutoRestoreTiming.AfterStart;
            facade.AssignmentFilePath = string.Empty;
            InvokeAwake(facade);
            InvokeStart(facade);

            var lastPath = LastRestorePathArgument(assignmentStore);
            Assert.That(lastPath, Is.Null,
                "Req 6.5: AssignmentFilePath が空文字列のとき Restore には null が渡ること (下位層既定パス使用)。");
        }

        [Test]
        public void AssignmentFilePath_Null_IsForwardedAsNull_OnAfterAwake()
        {
            // Req 6.5: AssignmentFilePath が null のときは下位層既定パス使用 → null を渡す (AfterAwake 経路でも同様)。
            var assignmentStore = new MockAssignmentStore();
            ConfigureMocks(assignmentStore);

            var facade = NewFacade();
            facade.AutoRestoreTiming = AutoRestoreTiming.AfterAwake;
            facade.AssignmentFilePath = null;
            InvokeAwake(facade);

            var lastPath = LastRestorePathArgument(assignmentStore);
            Assert.That(lastPath, Is.Null,
                "Req 6.5: AssignmentFilePath が null のとき Restore には null が渡ること (AfterAwake 経路)。");
        }

        [Test]
        public void Restore_Throws_OnAfterAwake_IsCaughtAndLoggedAsError_AndAwakeCompletes()
        {
            // Req 6.6: AfterAwake 経路で Restore が例外を伝播させても Facade が catch + LogError し、
            // Awake は中断せず完走する (LoadCallback / Logger は本タスクでは未実装 → Debug.LogError へ)。
            var assignmentStore = new MockAssignmentStore();
            assignmentStore.RestoreExceptionFactory = _ => new InvalidOperationException("simulated restore failure");
            ConfigureMocks(assignmentStore);

            // Req 6.6: 1 件分の LogError を期待 (CapturingLogger 経路は task 6.4 で導入予定。
            // 本タスク段階では Facade が UnityEngine.Debug.LogError を直接呼ぶ実装で十分)。
            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("simulated restore failure"));

            var facade = NewFacade();
            facade.AutoRestoreTiming = AutoRestoreTiming.AfterAwake;

            Assert.DoesNotThrow(() => InvokeAwake(facade),
                "Req 6.6: Restore 例外は Awake 経路で catch され、Awake は中断しないこと。");

            Assert.That(CountRestoreCalls(assignmentStore), Is.EqualTo(1),
                "Req 6.6: 例外を投げた Restore は 1 度呼ばれた事実が観測できること。");
            Assert.That(facade.AssignmentStore, Is.Not.Null,
                "Req 6.6: Awake は Restore 例外で中断せず、4 下位層構築は完了していること。");
        }

        [Test]
        public void Restore_Throws_OnAfterStart_IsCaughtAndLoggedAsError_AndStartCompletes()
        {
            // Req 6.6: AfterStart 経路で Restore が例外を伝播させても Facade が catch + LogError し、
            // Start は中断せず完走する。
            var assignmentStore = new MockAssignmentStore();
            assignmentStore.RestoreExceptionFactory = _ => new InvalidOperationException("simulated restore failure on start");
            ConfigureMocks(assignmentStore);

            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("simulated restore failure on start"));

            var facade = NewFacade();
            facade.AutoRestoreTiming = AutoRestoreTiming.AfterStart;
            InvokeAwake(facade);

            Assert.DoesNotThrow(() => InvokeStart(facade),
                "Req 6.6: Restore 例外は Start 経路で catch され、Start は中断しないこと。");

            Assert.That(CountRestoreCalls(assignmentStore), Is.EqualTo(1),
                "Req 6.6: 例外を投げた Restore は 1 度呼ばれた事実が観測できること。");
        }

        // ---------- helpers ----------

        private TimingFacade NewFacade()
        {
            _go = new GameObject(nameof(RuntimeDisplaySelectorAutoRestoreTimingTests));
            return _go.AddComponent<TimingFacade>();
        }

        private static void ConfigureMocks(MockAssignmentStore assignmentStore)
        {
            TimingFacade.SetReturnValues(
                new MockDisplayInfoProvider(),
                new MockSpoutSenderStore(),
                new MockDisplayAssigner(),
                assignmentStore);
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

        private static int CountRestoreCalls(MockAssignmentStore store)
        {
            var count = 0;
            foreach (var call in store.Recorder.Calls)
            {
                if (call.MethodName == "Restore")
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
        /// テスト側から差し替えたモック具象を返す。Static フィールド + Setter は test ごとに切り替える。
        /// </summary>
        private sealed class TimingFacade : RuntimeDisplaySelector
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
