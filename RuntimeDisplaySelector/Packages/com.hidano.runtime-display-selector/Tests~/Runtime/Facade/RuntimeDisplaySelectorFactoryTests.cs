using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Hidano.RuntimeDisplaySelector.Tests.Facade.Mocks;

namespace Hidano.RuntimeDisplaySelector.Tests.Facade
{
    /// <summary>
    /// entry-point-facade tasks.md タスク 4.1
    /// 「4 ファクトリメソッドの protected virtual 宣言 (TDD)」の観測可能な完了条件
    /// 「override された Facade の Awake 後に 4 アクセサがモック具象を返す」を pin する。
    /// </summary>
    /// <remarks>
    /// <para>
    /// Req 3.1〜3.4 / 13.4 と整合。<c>RuntimeDisplaySelector</c> は 4 つのファクトリメソッド
    /// (<c>CreateDisplayInfoProvider</c> / <c>CreateSenderStore</c> / <c>CreateAssigner</c> /
    /// <c>CreateAssignmentStore</c>) を <c>protected virtual</c> として宣言し、Facade を継承した
    /// テストクラスがそれらを override してモック具象を返すことで EditMode テストが
    /// MonoBehaviour ライフサイクル込みで成立することを保証する。
    /// </para>
    /// <para>
    /// 既定実装 (具象を <c>new</c> する経路) はタスク 4.2 で追加されるため、本テストの段階では
    /// ベースクラスの 4 メソッドが <c>null</c> を返すこと自体は許容する (タスク 4.3 で <c>null</c> 戻り値時の
    /// <c>InvalidOperationException</c> 投げ分けが追加される)。本テストは override 経路と
    /// アクセサ公開のみを検証する。
    /// </para>
    /// </remarks>
    [TestFixture]
    public sealed class RuntimeDisplaySelectorFactoryTests
    {
        private GameObject _go;

        [SetUp]
        public void SetUp()
        {
            // 前テストの後始末で残った Current が万一あった場合に備えて、テスト開始時点で
            // Current が null となっていることを保証する (リフレクションで private setter を呼ぶ)。
            TestableFacade.ClearPendingConfig();
        }

        [TearDown]
        public void TearDown()
        {
            if (_go != null)
            {
                Object.DestroyImmediate(_go);
                _go = null;
            }
            TestableFacade.ClearPendingConfig();
        }

        [Test]
        public void Class_IsNotSealed_ToAllowSubclassOverride()
        {
            // Req 13.4: 4 ファクトリの protected virtual 宣言が継承差し替え経路として機能するため、
            // RuntimeDisplaySelector は sealed ではない。
            Assert.That(typeof(RuntimeDisplaySelector).IsSealed, Is.False);
        }

        [Test]
        public void FourFactoryMethods_AreDeclaredProtectedVirtual()
        {
            // Req 13.4 / 3.1〜3.4: 4 ファクトリは protected virtual で宣言されること。
            var t = typeof(RuntimeDisplaySelector);
            var bindingFlags = BindingFlags.Instance | BindingFlags.NonPublic;
            var expectedNames = new[]
            {
                "CreateDisplayInfoProvider",
                "CreateSenderStore",
                "CreateAssigner",
                "CreateAssignmentStore",
            };

            foreach (var name in expectedNames)
            {
                var method = t.GetMethod(name, bindingFlags);
                Assert.That(method, Is.Not.Null, $"Req 13.4: ファクトリメソッド '{name}' が宣言されていること。");
                Assert.That(method.IsFamily, Is.True, $"Req 13.4: '{name}' は protected であること (IsFamily)。");
                Assert.That(method.IsVirtual, Is.True, $"Req 13.4: '{name}' は virtual であること。");
                Assert.That(method.IsFinal, Is.False, $"Req 13.4: '{name}' は sealed override されていないこと。");
            }
        }

        [Test]
        public void CreateDisplayInfoProvider_HasExpectedSignature()
        {
            // Req 3.1: CreateDisplayInfoProvider() : IDisplayInfoProvider (引数なし)。
            var method = typeof(RuntimeDisplaySelector).GetMethod(
                "CreateDisplayInfoProvider",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);
            Assert.That(method.ReturnType, Is.EqualTo(typeof(IDisplayInfoProvider)));
            Assert.That(method.GetParameters().Length, Is.EqualTo(0));
        }

        [Test]
        public void CreateSenderStore_HasExpectedSignature()
        {
            // Req 3.2: CreateSenderStore() : ISpoutSenderStore (引数なし)。
            var method = typeof(RuntimeDisplaySelector).GetMethod(
                "CreateSenderStore",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);
            Assert.That(method.ReturnType, Is.EqualTo(typeof(ISpoutSenderStore)));
            Assert.That(method.GetParameters().Length, Is.EqualTo(0));
        }

        [Test]
        public void CreateAssigner_HasExpectedSignature()
        {
            // Req 3.3: CreateAssigner(IDisplayInfoProvider, ISpoutSenderStore) : IDisplayAssigner。
            var method = typeof(RuntimeDisplaySelector).GetMethod(
                "CreateAssigner",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);
            Assert.That(method.ReturnType, Is.EqualTo(typeof(IDisplayAssigner)));

            var parameters = method.GetParameters();
            Assert.That(parameters.Length, Is.EqualTo(2));
            Assert.That(parameters[0].ParameterType, Is.EqualTo(typeof(IDisplayInfoProvider)));
            Assert.That(parameters[1].ParameterType, Is.EqualTo(typeof(ISpoutSenderStore)));
        }

        [Test]
        public void CreateAssignmentStore_HasExpectedSignature()
        {
            // Req 3.4: CreateAssignmentStore(IDisplayAssigner, IDisplayInfoProvider) : IAssignmentStore。
            var method = typeof(RuntimeDisplaySelector).GetMethod(
                "CreateAssignmentStore",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);
            Assert.That(method.ReturnType, Is.EqualTo(typeof(IAssignmentStore)));

            var parameters = method.GetParameters();
            Assert.That(parameters.Length, Is.EqualTo(2));
            Assert.That(parameters[0].ParameterType, Is.EqualTo(typeof(IDisplayAssigner)));
            Assert.That(parameters[1].ParameterType, Is.EqualTo(typeof(IDisplayInfoProvider)));
        }

        [Test]
        public void OverriddenFactories_ProvideMocksToAccessors_AfterAwake()
        {
            // Req 3.1〜3.4 / 13.4: 継承クラスで 4 ファクトリを override してモック具象を返したとき、
            // Awake 完了後に 4 アクセサ経由で同じインスタンスが取得できる。
            var infoProvider = new MockDisplayInfoProvider();
            var senderStore = new MockSpoutSenderStore();
            var assigner = new MockDisplayAssigner();
            var assignmentStore = new MockAssignmentStore();

            var facade = CreateFacadeWithMocks(infoProvider, senderStore, assigner, assignmentStore);

            Assert.That(facade.DisplayInfoProvider, Is.SameAs(infoProvider));
            Assert.That(facade.SenderStore, Is.SameAs(senderStore));
            Assert.That(facade.Assigner, Is.SameAs(assigner));
            Assert.That(facade.AssignmentStore, Is.SameAs(assignmentStore));
        }

        [Test]
        public void CreateAssigner_ReceivesPriorFactoryResults()
        {
            // Req 3.3 / 3.5: CreateAssigner には CreateDisplayInfoProvider / CreateSenderStore で
            // 構築された具象がそのまま引数で渡される (依存順 1→2→3)。
            var infoProvider = new MockDisplayInfoProvider();
            var senderStore = new MockSpoutSenderStore();
            var assigner = new MockDisplayAssigner();
            var assignmentStore = new MockAssignmentStore();

            var facade = CreateFacadeWithMocks(infoProvider, senderStore, assigner, assignmentStore);

            Assert.That(facade.AssignerInfoArg, Is.SameAs(infoProvider));
            Assert.That(facade.AssignerStoreArg, Is.SameAs(senderStore));
        }

        [Test]
        public void CreateAssignmentStore_ReceivesPriorFactoryResults()
        {
            // Req 3.4 / 3.5: CreateAssignmentStore には CreateAssigner / CreateDisplayInfoProvider で
            // 構築された具象がそのまま引数で渡される (依存順 1→2→3→4)。
            var infoProvider = new MockDisplayInfoProvider();
            var senderStore = new MockSpoutSenderStore();
            var assigner = new MockDisplayAssigner();
            var assignmentStore = new MockAssignmentStore();

            var facade = CreateFacadeWithMocks(infoProvider, senderStore, assigner, assignmentStore);

            Assert.That(facade.AssignmentStoreAssignerArg, Is.SameAs(assigner));
            Assert.That(facade.AssignmentStoreInfoArg, Is.SameAs(infoProvider));
        }

        [Test]
        public void FourAccessors_AreReadOnlyPublicProperties()
        {
            // Req 15.1〜15.4 (タスク 4.1 段階での部分的検証): 4 アクセサは public read-only プロパティ
            // (getter のみ) で抽象型を返す。setter は外部から書き換えできない。
            var t = typeof(RuntimeDisplaySelector);
            var expected = new (string Name, System.Type Type)[]
            {
                ("DisplayInfoProvider", typeof(IDisplayInfoProvider)),
                ("SenderStore", typeof(ISpoutSenderStore)),
                ("Assigner", typeof(IDisplayAssigner)),
                ("AssignmentStore", typeof(IAssignmentStore)),
            };

            foreach (var (name, expectedType) in expected)
            {
                var prop = t.GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
                Assert.That(prop, Is.Not.Null, $"Req 15: アクセサ '{name}' が public で宣言されていること。");
                Assert.That(prop.PropertyType, Is.EqualTo(expectedType),
                    $"Req 15.6: '{name}' は抽象型 '{expectedType.Name}' を返すこと。");
                Assert.That(prop.CanRead, Is.True, $"Req 15: '{name}' は getter を持つこと。");

                var setMethod = prop.GetSetMethod(nonPublic: true);
                Assert.That(setMethod == null || !setMethod.IsPublic, Is.True,
                    $"Req 15.5: '{name}' は public setter を持たないこと。");
            }
        }

        private TestableFacade CreateFacadeWithMocks(
            IDisplayInfoProvider info,
            ISpoutSenderStore store,
            IDisplayAssigner assigner,
            IAssignmentStore persist)
        {
            // EditMode テストでは Unity の MonoBehaviour ライフサイクル (Awake) が AddComponent に
            // 対して必ずしも自動発火しないため、静的フィールド経由でモックを事前設定したうえで
            // リフレクション経由で Awake を明示的に呼ぶ。Awake の中で 4 ファクトリ override が
            // 駆動され、アクセサにモック具象が反映される。
            TestableFacade.SetPendingConfig(info, store, assigner, persist);

            _go = new GameObject(nameof(RuntimeDisplaySelectorFactoryTests));
            var facade = _go.AddComponent<TestableFacade>();

            // Awake が EditMode で自動発火しなかった場合に備えて明示的に呼び出す。
            // 既に発火済みであれば二重呼び出しになるが、本テストの観測では同じファクトリが
            // 再度呼ばれてもアクセサ値は同一で済む (副作用は冪等)。
            InvokeAwakeIfNeeded(facade);
            return facade;
        }

        private static void InvokeAwakeIfNeeded(RuntimeDisplaySelector facade)
        {
            if (facade.DisplayInfoProvider != null)
            {
                return;
            }

            var awake = typeof(RuntimeDisplaySelector).GetMethod(
                "Awake",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assume.That(awake, Is.Not.Null,
                "RuntimeDisplaySelector.Awake (private) が見つからない場合、本テストはセットアップ不能。");
            awake.Invoke(facade, null);
        }

        /// <summary>
        /// EditMode テスト用に <see cref="RuntimeDisplaySelector"/> を継承し、4 ファクトリを
        /// override して指定モック具象を返す。CreateAssigner / CreateAssignmentStore に渡された
        /// 引数も併せて記録し、Req 3.5 の依存順序検証を可能にする。
        /// </summary>
        /// <remarks>
        /// EditMode における <c>AddComponent</c> 即 <c>Awake</c> 発火に対応するため、
        /// モック具象は静的フィールドに事前保持し、override 経由で参照する。
        /// </remarks>
        private sealed class TestableFacade : RuntimeDisplaySelector
        {
            private static IDisplayInfoProvider _pendingInfo;
            private static ISpoutSenderStore _pendingStore;
            private static IDisplayAssigner _pendingAssigner;
            private static IAssignmentStore _pendingPersist;

            public IDisplayInfoProvider AssignerInfoArg { get; private set; }
            public ISpoutSenderStore AssignerStoreArg { get; private set; }
            public IDisplayAssigner AssignmentStoreAssignerArg { get; private set; }
            public IDisplayInfoProvider AssignmentStoreInfoArg { get; private set; }

            public static void SetPendingConfig(
                IDisplayInfoProvider info,
                ISpoutSenderStore store,
                IDisplayAssigner assigner,
                IAssignmentStore persist)
            {
                _pendingInfo = info;
                _pendingStore = store;
                _pendingAssigner = assigner;
                _pendingPersist = persist;
            }

            public static void ClearPendingConfig()
            {
                _pendingInfo = null;
                _pendingStore = null;
                _pendingAssigner = null;
                _pendingPersist = null;
            }

            protected override IDisplayInfoProvider CreateDisplayInfoProvider() => _pendingInfo;

            protected override ISpoutSenderStore CreateSenderStore() => _pendingStore;

            protected override IDisplayAssigner CreateAssigner(IDisplayInfoProvider info, ISpoutSenderStore store)
            {
                AssignerInfoArg = info;
                AssignerStoreArg = store;
                return _pendingAssigner;
            }

            protected override IAssignmentStore CreateAssignmentStore(IDisplayAssigner assigner, IDisplayInfoProvider info)
            {
                AssignmentStoreAssignerArg = assigner;
                AssignmentStoreInfoArg = info;
                return _pendingPersist;
            }
        }
    }
}
