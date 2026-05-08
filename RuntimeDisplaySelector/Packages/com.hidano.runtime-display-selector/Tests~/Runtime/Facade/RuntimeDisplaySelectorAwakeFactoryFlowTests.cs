using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Hidano.RuntimeDisplaySelector.Tests.Facade.Mocks;

namespace Hidano.RuntimeDisplaySelector.Tests.Facade
{
    /// <summary>
    /// entry-point-facade tasks.md タスク 4.3
    /// 「Awake でのファクトリ呼び出し順序と null / 例外ハンドリング (TDD)」の観測可能な完了条件を pin する。
    /// </summary>
    /// <remarks>
    /// <para>
    /// Req 3.5 / 3.6 / 3.7 と整合。<see cref="RuntimeDisplaySelector.Awake"/> は 4 ファクトリを依存順
    /// (1) <c>CreateDisplayInfoProvider</c> → (2) <c>CreateSenderStore</c> → (3) <c>CreateAssigner</c> →
    /// (4) <c>CreateAssignmentStore</c> の固定順序で呼び出さなければならない (Req 3.5)。
    /// </para>
    /// <para>
    /// いずれかのファクトリが <c>null</c> を返した場合は <see cref="InvalidOperationException"/> を
    /// <see cref="RuntimeDisplaySelector.Awake"/> から伝播し、以降のファクトリを呼び出さないこと
    /// (Req 3.6 / fail-fast)。任意のファクトリが例外を投げた場合は Facade が catch せず例外をそのまま
    /// 伝播させ、後続ファクトリも呼ばないこと (Req 3.7)。
    /// </para>
    /// </remarks>
    [TestFixture]
    public sealed class RuntimeDisplaySelectorAwakeFactoryFlowTests
    {
        private GameObject _go;

        [SetUp]
        public void SetUp()
        {
            FlowFacade.ClearPendingConfig();
        }

        [TearDown]
        public void TearDown()
        {
            if (_go != null)
            {
                UnityEngine.Object.DestroyImmediate(_go);
                _go = null;
            }
            FlowFacade.ClearPendingConfig();
            ResetCurrentForSafety();
        }

        // RuntimeDisplaySelector.Current は private setter のため、テスト間の汚染を避けるため
        // リフレクションで強制的に null へ戻す (テスト用ユーティリティ; Req 4 とは独立した安全弁)。
        private static void ResetCurrentForSafety()
        {
            var prop = typeof(RuntimeDisplaySelector).GetProperty(
                "Current",
                BindingFlags.Public | BindingFlags.Static);
            prop?.GetSetMethod(nonPublic: true)?.Invoke(null, new object[] { null });
        }

        [Test]
        public void Awake_InvokesFactories_InDependencyOrder_InfoProviderFirst_AssignmentStoreLast()
        {
            // Req 3.5: 4 ファクトリは依存順 (1→2→3→4) で実行される。
            FlowFacade.SetReturnValues(
                new MockDisplayInfoProvider(),
                new MockSpoutSenderStore(),
                new MockDisplayAssigner(),
                new MockAssignmentStore());

            _go = new GameObject(nameof(Awake_InvokesFactories_InDependencyOrder_InfoProviderFirst_AssignmentStoreLast));
            var facade = _go.AddComponent<FlowFacade>();
            InvokeAwakeIfNeeded(facade);

            Assert.That(facade.CallOrder, Is.EqualTo(new[]
            {
                "CreateDisplayInfoProvider",
                "CreateSenderStore",
                "CreateAssigner",
                "CreateAssignmentStore",
            }), "Req 3.5: 4 ファクトリは (1) InfoProvider → (2) SenderStore → (3) Assigner → (4) AssignmentStore の順で呼ばれること。");
        }

        [Test]
        public void Awake_WhenInfoProviderFactoryReturnsNull_ThrowsInvalidOperationException_AndDoesNotCallSubsequentFactories()
        {
            // Req 3.6: CreateDisplayInfoProvider が null を返した場合、InvalidOperationException を投げ、
            // 後続のファクトリ (CreateSenderStore / CreateAssigner / CreateAssignmentStore) は呼ばない。
            FlowFacade.SetReturnValues(
                infoProvider: null,
                senderStore: new MockSpoutSenderStore(),
                assigner: new MockDisplayAssigner(),
                assignmentStore: new MockAssignmentStore());

            _go = new GameObject(nameof(Awake_WhenInfoProviderFactoryReturnsNull_ThrowsInvalidOperationException_AndDoesNotCallSubsequentFactories));
            var facade = _go.AddComponent<FlowFacade>();

            var ex = Assert.Throws<TargetInvocationException>(() => InvokeAwakeForce(facade));
            Assert.That(ex.InnerException, Is.TypeOf<InvalidOperationException>(),
                "Req 3.6: ファクトリ null 戻り値時は InvalidOperationException を伝播させること。");

            Assert.That(facade.CallOrder, Is.EqualTo(new[] { "CreateDisplayInfoProvider" }),
                "Req 3.6: null 戻り値検知後は後続ファクトリを呼ばないこと。");
            Assert.That(facade.DisplayInfoProvider, Is.Null);
            Assert.That(facade.SenderStore, Is.Null);
            Assert.That(facade.Assigner, Is.Null);
            Assert.That(facade.AssignmentStore, Is.Null);
        }

        [Test]
        public void Awake_WhenSenderStoreFactoryReturnsNull_ThrowsInvalidOperationException_AndDoesNotCallSubsequentFactories()
        {
            // Req 3.6: CreateSenderStore が null を返した場合、InvalidOperationException を投げ、
            // 後続ファクトリ (CreateAssigner / CreateAssignmentStore) は呼ばない。
            FlowFacade.SetReturnValues(
                infoProvider: new MockDisplayInfoProvider(),
                senderStore: null,
                assigner: new MockDisplayAssigner(),
                assignmentStore: new MockAssignmentStore());

            _go = new GameObject(nameof(Awake_WhenSenderStoreFactoryReturnsNull_ThrowsInvalidOperationException_AndDoesNotCallSubsequentFactories));
            var facade = _go.AddComponent<FlowFacade>();

            var ex = Assert.Throws<TargetInvocationException>(() => InvokeAwakeForce(facade));
            Assert.That(ex.InnerException, Is.TypeOf<InvalidOperationException>());

            Assert.That(facade.CallOrder, Is.EqualTo(new[]
            {
                "CreateDisplayInfoProvider",
                "CreateSenderStore",
            }));
            Assert.That(facade.Assigner, Is.Null);
            Assert.That(facade.AssignmentStore, Is.Null);
        }

        [Test]
        public void Awake_WhenAssignerFactoryReturnsNull_ThrowsInvalidOperationException_AndDoesNotCallSubsequentFactories()
        {
            // Req 3.6: CreateAssigner が null を返した場合、InvalidOperationException を投げ、
            // 後続ファクトリ (CreateAssignmentStore) は呼ばない。
            FlowFacade.SetReturnValues(
                infoProvider: new MockDisplayInfoProvider(),
                senderStore: new MockSpoutSenderStore(),
                assigner: null,
                assignmentStore: new MockAssignmentStore());

            _go = new GameObject(nameof(Awake_WhenAssignerFactoryReturnsNull_ThrowsInvalidOperationException_AndDoesNotCallSubsequentFactories));
            var facade = _go.AddComponent<FlowFacade>();

            var ex = Assert.Throws<TargetInvocationException>(() => InvokeAwakeForce(facade));
            Assert.That(ex.InnerException, Is.TypeOf<InvalidOperationException>());

            Assert.That(facade.CallOrder, Is.EqualTo(new[]
            {
                "CreateDisplayInfoProvider",
                "CreateSenderStore",
                "CreateAssigner",
            }));
            Assert.That(facade.AssignmentStore, Is.Null);
        }

        [Test]
        public void Awake_WhenAssignmentStoreFactoryReturnsNull_ThrowsInvalidOperationException()
        {
            // Req 3.6: CreateAssignmentStore が null を返した場合も InvalidOperationException を投げる。
            FlowFacade.SetReturnValues(
                infoProvider: new MockDisplayInfoProvider(),
                senderStore: new MockSpoutSenderStore(),
                assigner: new MockDisplayAssigner(),
                assignmentStore: null);

            _go = new GameObject(nameof(Awake_WhenAssignmentStoreFactoryReturnsNull_ThrowsInvalidOperationException));
            var facade = _go.AddComponent<FlowFacade>();

            var ex = Assert.Throws<TargetInvocationException>(() => InvokeAwakeForce(facade));
            Assert.That(ex.InnerException, Is.TypeOf<InvalidOperationException>());

            Assert.That(facade.CallOrder, Is.EqualTo(new[]
            {
                "CreateDisplayInfoProvider",
                "CreateSenderStore",
                "CreateAssigner",
                "CreateAssignmentStore",
            }));
        }

        [Test]
        public void Awake_WhenInfoProviderFactoryThrows_PropagatesException_WithoutCallingSubsequentFactories()
        {
            // Req 3.7: CreateDisplayInfoProvider が例外を投げた場合、Facade は catch せず伝播させ、
            // 後続のファクトリは呼び出さない (fail-fast)。
            var thrown = new InvalidProgramException("simulated info provider failure");
            FlowFacade.SetExceptionToThrow("CreateDisplayInfoProvider", thrown);
            FlowFacade.SetReturnValues(
                new MockDisplayInfoProvider(),
                new MockSpoutSenderStore(),
                new MockDisplayAssigner(),
                new MockAssignmentStore());

            _go = new GameObject(nameof(Awake_WhenInfoProviderFactoryThrows_PropagatesException_WithoutCallingSubsequentFactories));
            var facade = _go.AddComponent<FlowFacade>();

            var ex = Assert.Throws<TargetInvocationException>(() => InvokeAwakeForce(facade));
            Assert.That(ex.InnerException, Is.SameAs(thrown),
                "Req 3.7: ファクトリ例外は catch されず元の例外型がそのまま伝播すること。");

            Assert.That(facade.CallOrder, Is.EqualTo(new[] { "CreateDisplayInfoProvider" }));
            Assert.That(facade.SenderStore, Is.Null);
            Assert.That(facade.Assigner, Is.Null);
            Assert.That(facade.AssignmentStore, Is.Null);
        }

        [Test]
        public void Awake_WhenSenderStoreFactoryThrows_PropagatesException_WithoutCallingSubsequentFactories()
        {
            // Req 3.7: CreateSenderStore 例外時も catch せず伝播し、後続ファクトリは呼ばない。
            var thrown = new InvalidProgramException("simulated sender store failure");
            FlowFacade.SetExceptionToThrow("CreateSenderStore", thrown);
            FlowFacade.SetReturnValues(
                new MockDisplayInfoProvider(),
                new MockSpoutSenderStore(),
                new MockDisplayAssigner(),
                new MockAssignmentStore());

            _go = new GameObject(nameof(Awake_WhenSenderStoreFactoryThrows_PropagatesException_WithoutCallingSubsequentFactories));
            var facade = _go.AddComponent<FlowFacade>();

            var ex = Assert.Throws<TargetInvocationException>(() => InvokeAwakeForce(facade));
            Assert.That(ex.InnerException, Is.SameAs(thrown));

            Assert.That(facade.CallOrder, Is.EqualTo(new[]
            {
                "CreateDisplayInfoProvider",
                "CreateSenderStore",
            }));
            Assert.That(facade.Assigner, Is.Null);
            Assert.That(facade.AssignmentStore, Is.Null);
        }

        [Test]
        public void Awake_WhenAssignerFactoryThrows_PropagatesException_WithoutCallingSubsequentFactories()
        {
            // Req 3.7: CreateAssigner 例外時も catch せず伝播。後続ファクトリは呼ばない。
            var thrown = new InvalidProgramException("simulated assigner failure");
            FlowFacade.SetExceptionToThrow("CreateAssigner", thrown);
            FlowFacade.SetReturnValues(
                new MockDisplayInfoProvider(),
                new MockSpoutSenderStore(),
                new MockDisplayAssigner(),
                new MockAssignmentStore());

            _go = new GameObject(nameof(Awake_WhenAssignerFactoryThrows_PropagatesException_WithoutCallingSubsequentFactories));
            var facade = _go.AddComponent<FlowFacade>();

            var ex = Assert.Throws<TargetInvocationException>(() => InvokeAwakeForce(facade));
            Assert.That(ex.InnerException, Is.SameAs(thrown));

            Assert.That(facade.CallOrder, Is.EqualTo(new[]
            {
                "CreateDisplayInfoProvider",
                "CreateSenderStore",
                "CreateAssigner",
            }));
            Assert.That(facade.AssignmentStore, Is.Null);
        }

        [Test]
        public void Awake_WhenAssignmentStoreFactoryThrows_PropagatesException()
        {
            // Req 3.7: CreateAssignmentStore 例外時も catch せず伝播させる (fail-fast)。
            var thrown = new InvalidProgramException("simulated assignment store failure");
            FlowFacade.SetExceptionToThrow("CreateAssignmentStore", thrown);
            FlowFacade.SetReturnValues(
                new MockDisplayInfoProvider(),
                new MockSpoutSenderStore(),
                new MockDisplayAssigner(),
                new MockAssignmentStore());

            _go = new GameObject(nameof(Awake_WhenAssignmentStoreFactoryThrows_PropagatesException));
            var facade = _go.AddComponent<FlowFacade>();

            var ex = Assert.Throws<TargetInvocationException>(() => InvokeAwakeForce(facade));
            Assert.That(ex.InnerException, Is.SameAs(thrown));

            Assert.That(facade.CallOrder, Is.EqualTo(new[]
            {
                "CreateDisplayInfoProvider",
                "CreateSenderStore",
                "CreateAssigner",
                "CreateAssignmentStore",
            }));
        }

        private static void InvokeAwakeIfNeeded(RuntimeDisplaySelector facade)
        {
            // EditMode の AddComponent では Awake が自動発火する保証がないため、明示的に呼び出す。
            // 既に発火済みであっても、本テストの観測対象 (CallOrder) は通常 Awake 経路 1 回で完結する。
            if (facade.DisplayInfoProvider != null)
            {
                return;
            }
            InvokeAwakeForce(facade);
        }

        private static void InvokeAwakeForce(RuntimeDisplaySelector facade)
        {
            var awake = typeof(RuntimeDisplaySelector).GetMethod(
                "Awake",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assume.That(awake, Is.Not.Null,
                "RuntimeDisplaySelector.Awake (private) が見つからない場合、本テストはセットアップ不能。");
            awake.Invoke(facade, null);
        }

        /// <summary>
        /// 本テスト専用の <see cref="RuntimeDisplaySelector"/> 継承クラス。4 ファクトリを override し、
        /// 呼び出し順序を <see cref="CallOrder"/> に記録する。各ファクトリは事前設定された戻り値 / 例外を返す。
        /// EditMode では <see cref="UnityEngine.MonoBehaviour"/> インスタンス毎に静的フィールドを共有しないため、
        /// 静的フィールド + Setter で testcase ごとに設定を切り替える。
        /// </summary>
        private sealed class FlowFacade : RuntimeDisplaySelector
        {
            private static IDisplayInfoProvider _pendingInfoProvider;
            private static ISpoutSenderStore _pendingSenderStore;
            private static IDisplayAssigner _pendingAssigner;
            private static IAssignmentStore _pendingAssignmentStore;
            private static readonly Dictionary<string, Exception> _pendingExceptions = new Dictionary<string, Exception>();

            private readonly List<string> _callOrder = new List<string>();

            public IReadOnlyList<string> CallOrder => _callOrder;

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

            public static void SetExceptionToThrow(string factoryName, Exception exception)
            {
                _pendingExceptions[factoryName] = exception;
            }

            public static void ClearPendingConfig()
            {
                _pendingInfoProvider = null;
                _pendingSenderStore = null;
                _pendingAssigner = null;
                _pendingAssignmentStore = null;
                _pendingExceptions.Clear();
            }

            protected override IDisplayInfoProvider CreateDisplayInfoProvider()
            {
                _callOrder.Add(nameof(CreateDisplayInfoProvider));
                ThrowIfConfigured(nameof(CreateDisplayInfoProvider));
                return _pendingInfoProvider;
            }

            protected override ISpoutSenderStore CreateSenderStore()
            {
                _callOrder.Add(nameof(CreateSenderStore));
                ThrowIfConfigured(nameof(CreateSenderStore));
                return _pendingSenderStore;
            }

            protected override IDisplayAssigner CreateAssigner(IDisplayInfoProvider info, ISpoutSenderStore store)
            {
                _callOrder.Add(nameof(CreateAssigner));
                ThrowIfConfigured(nameof(CreateAssigner));
                return _pendingAssigner;
            }

            protected override IAssignmentStore CreateAssignmentStore(IDisplayAssigner assigner, IDisplayInfoProvider info)
            {
                _callOrder.Add(nameof(CreateAssignmentStore));
                ThrowIfConfigured(nameof(CreateAssignmentStore));
                return _pendingAssignmentStore;
            }

            private static void ThrowIfConfigured(string factoryName)
            {
                if (_pendingExceptions.TryGetValue(factoryName, out var ex) && ex != null)
                {
                    throw ex;
                }
            }
        }
    }
}
