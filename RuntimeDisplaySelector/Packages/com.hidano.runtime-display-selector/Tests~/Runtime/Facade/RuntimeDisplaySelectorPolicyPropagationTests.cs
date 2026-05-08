using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Hidano.RuntimeDisplaySelector.Tests.Facade.Mocks;

namespace Hidano.RuntimeDisplaySelector.Tests.Facade
{
    /// <summary>
    /// entry-point-facade tasks.md タスク 6.3
    /// 「(P) SenderNamingPolicy / AssignmentFilePath setter の下位層伝播 (TDD)」の
    /// 観測可能な完了条件を pin する (Req 7.2 / 7.3 / 7.4 / 7.5 / 7.7)。
    /// </summary>
    /// <remarks>
    /// <para>
    /// 検証対象:
    /// <list type="bullet">
    /// <item><description><see cref="RuntimeDisplaySelector.SenderNamingPolicy"/> setter が Awake 完了後に
    /// 下位層 (<see cref="IDisplayAssigner"/> / <see cref="ISpoutSenderStore"/>) へポリシー差し替えを
    /// 伝播する (Req 7.2、spout-sender-integration Req 6.3 と整合)。</description></item>
    /// <item><description><see cref="RuntimeDisplaySelector.AssignmentFilePath"/> setter が以降の
    /// <see cref="RuntimeDisplaySelector.SaveAssignments()"/> /
    /// <see cref="RuntimeDisplaySelector.RestoreAssignments()"/> で使用される (Req 7.3、
    /// assignment-persistence Req 3.2 / D-4 と整合)。</description></item>
    /// <item><description><see cref="RuntimeDisplaySelector.AutoRestoreTiming"/> setter は遡及せず、既に実行された
    /// Awake / Start のタイミング判定を再起動しない (Req 7.4)。</description></item>
    /// <item><description><see cref="RuntimeDisplaySelector.DuplicateBehavior"/> setter は遡及せず、Awake 後の
    /// 変更は次回 Awake までは効果を持たない (Req 7.5)。</description></item>
    /// </list>
    /// </para>
    /// </remarks>
    [TestFixture]
    public sealed class RuntimeDisplaySelectorPolicyPropagationTests
    {
        private GameObject _facadeGo;

        [SetUp]
        public void SetUp()
        {
            PolicyPropagationFacade.ClearPendingConfig();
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
            PolicyPropagationFacade.ClearPendingConfig();
            ResetCurrentForSafety();
        }

        private static void ResetCurrentForSafety()
        {
            var prop = typeof(RuntimeDisplaySelector).GetProperty(
                "Current",
                BindingFlags.Public | BindingFlags.Static);
            prop?.GetSetMethod(nonPublic: true)?.Invoke(null, new object[] { null });
        }

        // ===================== SenderNamingPolicy setter propagation =====================

        [Test]
        public void SenderNamingPolicy_Setter_AfterAwake_PropagatesToAssigner()
        {
            // Req 7.2: SenderNamingPolicy setter が以降のセンダー生成 (IDisplayAssigner 経由) に反映される。
            var assigner = new MockDisplayAssigner();
            var senderStore = new MockSpoutSenderStore();
            ConfigureMocks(assigner, senderStore);

            var facade = NewFacade();
            InvokeAwake(facade);

            assigner.Recorder.Reset();
            senderStore.Recorder.Reset();

            var newPolicy = new SenderNamingPolicy("CustomPrefix_", SenderNamingPolicy.DefaultTemplate);
            facade.SenderNamingPolicy = newPolicy;

            var calls = FindCalls(assigner, "UpdateNamingPolicy");
            Assert.That(calls.Count, Is.EqualTo(1),
                "Req 7.2: SenderNamingPolicy setter は IDisplayAssigner 経路に新ポリシーを伝播すること。");
            Assert.That(calls[0].Arguments[0], Is.SameAs(newPolicy),
                "Req 7.2: 伝播されるポリシーは setter が受け取った同一インスタンス。");
        }

        [Test]
        public void SenderNamingPolicy_Setter_AfterAwake_PropagatesToSenderStore()
        {
            // Req 7.2: SenderNamingPolicy setter が以降のセンダー生成 (ISpoutSenderStore 経由) に反映される。
            var assigner = new MockDisplayAssigner();
            var senderStore = new MockSpoutSenderStore();
            ConfigureMocks(assigner, senderStore);

            var facade = NewFacade();
            InvokeAwake(facade);

            assigner.Recorder.Reset();
            senderStore.Recorder.Reset();

            var newPolicy = new SenderNamingPolicy("App2_", "{Prefix}{Index}");
            facade.SenderNamingPolicy = newPolicy;

            var calls = FindCalls(senderStore, "UpdateNamingPolicy");
            Assert.That(calls.Count, Is.EqualTo(1),
                "Req 7.2: SenderNamingPolicy setter は ISpoutSenderStore 経路に新ポリシーを伝播すること。");
            Assert.That(calls[0].Arguments[0], Is.SameAs(newPolicy),
                "Req 7.2: 伝播されるポリシーは setter が受け取った同一インスタンス。");
        }

        [Test]
        public void SenderNamingPolicy_Setter_PreservesValueOnGetter()
        {
            // Req 7.1: setter で書き込んだ値は getter で取得できる (internal state に保存される)。
            ConfigureMocks(new MockDisplayAssigner(), new MockSpoutSenderStore());
            var facade = NewFacade();
            InvokeAwake(facade);

            var newPolicy = new SenderNamingPolicy("X_", "{Prefix}{Index}");
            facade.SenderNamingPolicy = newPolicy;

            Assert.That(facade.SenderNamingPolicy, Is.SameAs(newPolicy),
                "Req 7.1: SenderNamingPolicy getter は setter で書き込んだインスタンスをそのまま返すこと。");
        }

        [Test]
        public void SenderNamingPolicy_Setter_BeforeAwake_DoesNotInvokeDownstream()
        {
            // Req 7.2: Awake 未完了 (下位層未構築) のとき、setter は internal state のみ更新し
            // 下位層 propagation を試みない (NullReferenceException を発生させない)。
            var assigner = new MockDisplayAssigner();
            var senderStore = new MockSpoutSenderStore();
            ConfigureMocks(assigner, senderStore);

            var facade = NewFacade();

            var newPolicy = new SenderNamingPolicy("PreAwake_", "{Prefix}{Index}");
            Assert.DoesNotThrow(() => facade.SenderNamingPolicy = newPolicy,
                "Req 7.2: Awake 未完了でも setter は例外を投げないこと。");
            Assert.That(facade.SenderNamingPolicy, Is.SameAs(newPolicy));

            Assert.That(FindCalls(assigner, "UpdateNamingPolicy").Count, Is.EqualTo(0),
                "Req 7.2: Awake 未完了の setter 呼び出しは下位層へ伝播しない (下位層が未構築)。");
            Assert.That(FindCalls(senderStore, "UpdateNamingPolicy").Count, Is.EqualTo(0));
        }

        [Test]
        public void SenderNamingPolicy_Setter_NullValue_PropagatesNullToDownstream()
        {
            // Req 7.2: null ポリシーも internal state に保存され、下位層へ伝播する経路上に出る
            // (production 具象が null を受け付けるかは下位層の責務)。
            var assigner = new MockDisplayAssigner();
            var senderStore = new MockSpoutSenderStore();
            ConfigureMocks(assigner, senderStore);

            var facade = NewFacade();
            InvokeAwake(facade);

            assigner.Recorder.Reset();
            senderStore.Recorder.Reset();

            facade.SenderNamingPolicy = null;

            Assert.That(facade.SenderNamingPolicy, Is.Null);
            Assert.That(FindCalls(assigner, "UpdateNamingPolicy").Count, Is.EqualTo(1));
            Assert.That(FindCalls(senderStore, "UpdateNamingPolicy").Count, Is.EqualTo(1));
        }

        // ===================== AssignmentFilePath setter usage =====================

        [Test]
        public void AssignmentFilePath_SetterAfterAwake_UsedByNextSaveAssignments()
        {
            // Req 7.3: AssignmentFilePath setter が以降の Save に使用される。
            var assigner = new MockDisplayAssigner();
            var senderStore = new MockSpoutSenderStore();
            var store = new MockAssignmentStore();
            ConfigureMocks(assigner, senderStore, store);

            var facade = NewFacade();
            facade.AssignmentFilePath = "C:/before.json";
            InvokeAwake(facade);

            facade.AssignmentFilePath = "C:/after-set.json";
            facade.SaveAssignments();

            var saveCalls = FindCalls(store, "Save");
            Assert.That(saveCalls.Count, Is.EqualTo(1),
                "Req 7.3: SaveAssignments は下位層 Save を 1 度だけ呼ぶこと。");
            Assert.That(saveCalls[0].Arguments[1], Is.EqualTo("C:/after-set.json"),
                "Req 7.3: AssignmentFilePath setter で更新した値が以降の SaveAssignments に転送されること。");
        }

        [Test]
        public void AssignmentFilePath_SetterAfterAwake_UsedByNextRestoreAssignments()
        {
            // Req 7.3: AssignmentFilePath setter が以降の Restore に使用される。
            var assigner = new MockDisplayAssigner();
            var senderStore = new MockSpoutSenderStore();
            var store = new MockAssignmentStore();
            store.ConfigureRestoreResult(new RestoreResult(0, 0, true));
            ConfigureMocks(assigner, senderStore, store);

            var facade = NewFacade();
            facade.AutoRestoreTiming = AutoRestoreTiming.None;
            facade.AssignmentFilePath = "C:/before.json";
            InvokeAwake(facade);

            facade.AssignmentFilePath = "C:/after-set.json";
            facade.RestoreAssignments();

            var restoreCalls = FindCalls(store, "Restore");
            Assert.That(restoreCalls.Count, Is.EqualTo(1),
                "Req 7.3: RestoreAssignments は下位層 Restore を 1 度だけ呼ぶこと。");
            Assert.That(restoreCalls[0].Arguments[0], Is.EqualTo("C:/after-set.json"),
                "Req 7.3: AssignmentFilePath setter で更新した値が以降の RestoreAssignments に転送されること。");
        }

        [Test]
        public void AssignmentFilePath_SetterChangedTwice_OnlyLatestValueUsed()
        {
            // Req 7.3: 連続 setter 呼び出しの場合、最新値が以降の Save に使用される。
            var assigner = new MockDisplayAssigner();
            var senderStore = new MockSpoutSenderStore();
            var store = new MockAssignmentStore();
            ConfigureMocks(assigner, senderStore, store);

            var facade = NewFacade();
            InvokeAwake(facade);

            facade.AssignmentFilePath = "C:/first.json";
            facade.AssignmentFilePath = "C:/second.json";
            facade.SaveAssignments();

            var saveCalls = FindCalls(store, "Save");
            Assert.That(saveCalls.Count, Is.EqualTo(1));
            Assert.That(saveCalls[0].Arguments[1], Is.EqualTo("C:/second.json"),
                "Req 7.3: 連続 setter 呼び出しで最新値が下位層 Save に転送されること。");
        }

        // ===================== AutoRestoreTiming setter is non-retroactive =====================

        [Test]
        public void AutoRestoreTiming_SetterAfterAwake_DoesNotRetroactivelyTriggerRestore()
        {
            // Req 7.4: Awake 完了後に AutoRestoreTiming = AfterAwake へ変更しても、既に通過した
            // Awake のタイミング判定は遡及しない (Restore は再起動されない)。
            var assigner = new MockDisplayAssigner();
            var senderStore = new MockSpoutSenderStore();
            var store = new MockAssignmentStore();
            store.ConfigureRestoreResult(new RestoreResult(0, 0, true));
            ConfigureMocks(assigner, senderStore, store);

            var facade = NewFacade();
            facade.AutoRestoreTiming = AutoRestoreTiming.None; // Awake 経路で Restore を呼ばせない
            InvokeAwake(facade);

            // Awake 完了直後の Restore 呼び出し回数を baseline として保存。
            var beforeChange = FindCalls(store, "Restore").Count;

            // Awake 完了後に AfterAwake / AfterStart に変更しても遡及しないこと。
            facade.AutoRestoreTiming = AutoRestoreTiming.AfterAwake;
            facade.AutoRestoreTiming = AutoRestoreTiming.AfterStart;

            Assert.That(FindCalls(store, "Restore").Count, Is.EqualTo(beforeChange),
                "Req 7.4: AutoRestoreTiming setter は遡及せず、Awake 完了後の変更で Restore を再起動しない。");
        }

        [Test]
        public void AutoRestoreTiming_SetterPreservesValue_OnGetter()
        {
            // Req 7.1 / 7.4: setter は internal state に保存される (getter で観測可能、ただし遡及しない)。
            ConfigureMocks(new MockDisplayAssigner(), new MockSpoutSenderStore());
            var facade = NewFacade();
            facade.AutoRestoreTiming = AutoRestoreTiming.None;
            InvokeAwake(facade);

            facade.AutoRestoreTiming = AutoRestoreTiming.AfterAwake;
            Assert.That(facade.AutoRestoreTiming, Is.EqualTo(AutoRestoreTiming.AfterAwake),
                "Req 7.1: AutoRestoreTiming getter は setter で書き込んだ値をそのまま返す。");
        }

        // ===================== DuplicateBehavior setter is non-retroactive =====================

        [Test]
        public void DuplicateBehavior_SetterAfterAwake_DoesNotRetroactivelyAffectExistingFacade()
        {
            // Req 7.5: Awake 完了後の DuplicateBehavior 変更は次の Facade インスタンスが Awake されるまで
            // 効果を持たない (判定は Awake でのみ実施)。
            ConfigureMocks(new MockDisplayAssigner(), new MockSpoutSenderStore());
            var facade = NewFacade();
            facade.DuplicateBehavior = DuplicateInstanceBehavior.DestroyNewInstance;
            InvokeAwake(facade);

            Assume.That(RuntimeDisplaySelector.Current, Is.SameAs(facade),
                "前提: Awake 完了で Current が本 Facade を指す。");

            // Awake 完了後に DuplicateBehavior を変更しても、Current 自身は破棄/差し替えされない。
            facade.DuplicateBehavior = DuplicateInstanceBehavior.ThrowException;

            Assert.That(RuntimeDisplaySelector.Current, Is.SameAs(facade),
                "Req 7.5: DuplicateBehavior 変更は遡及せず、既存 Current は維持される。");
            Assert.That(facade.DuplicateBehavior, Is.EqualTo(DuplicateInstanceBehavior.ThrowException),
                "Req 7.1: DuplicateBehavior getter は setter で書き込んだ値をそのまま返す。");
        }

        [Test]
        public void DuplicateBehavior_SetterChangesAreVisibleViaGetter()
        {
            // Req 7.1 / 7.5: setter は internal state に保存される (getter で観測可能、ただし遡及しない)。
            ConfigureMocks(new MockDisplayAssigner(), new MockSpoutSenderStore());
            var facade = NewFacade();
            facade.DuplicateBehavior = DuplicateInstanceBehavior.ThrowException;
            Assert.That(facade.DuplicateBehavior, Is.EqualTo(DuplicateInstanceBehavior.ThrowException),
                "Req 7.1: Awake 前の setter 値は getter で観測可能。");

            facade.DuplicateBehavior = DuplicateInstanceBehavior.DestroyNewInstance;
            InvokeAwake(facade);

            // Awake 完了後の変更は次回 Awake までは効果を持たないが、getter には反映される。
            facade.DuplicateBehavior = DuplicateInstanceBehavior.ThrowException;
            Assert.That(facade.DuplicateBehavior, Is.EqualTo(DuplicateInstanceBehavior.ThrowException),
                "Req 7.5: Awake 完了後の setter 変更は遡及しないが、getter には反映される。");
        }

        // ===================== helpers =====================

        private PolicyPropagationFacade NewFacade()
        {
            _facadeGo = new GameObject(nameof(RuntimeDisplaySelectorPolicyPropagationTests));
            return _facadeGo.AddComponent<PolicyPropagationFacade>();
        }

        private static void ConfigureMocks(MockDisplayAssigner assigner, MockSpoutSenderStore senderStore)
        {
            PolicyPropagationFacade.SetReturnValues(
                new MockDisplayInfoProvider(),
                senderStore,
                assigner,
                new MockAssignmentStore());
        }

        private static void ConfigureMocks(
            MockDisplayAssigner assigner,
            MockSpoutSenderStore senderStore,
            MockAssignmentStore store)
        {
            PolicyPropagationFacade.SetReturnValues(
                new MockDisplayInfoProvider(),
                senderStore,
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

        private static List<MockCall> FindCalls(MockSpoutSenderStore senderStore, string methodName)
        {
            var result = new List<MockCall>();
            foreach (var c in senderStore.Recorder.Calls)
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

        /// <summary>
        /// 本テスト専用の <see cref="RuntimeDisplaySelector"/> 継承クラス。4 ファクトリを override し、
        /// テスト側から差し替えたモック具象を返す。
        /// </summary>
        private sealed class PolicyPropagationFacade : RuntimeDisplaySelector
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
