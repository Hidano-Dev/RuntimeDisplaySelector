using System;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Hidano.RuntimeDisplaySelector.Tests.Facade.Mocks;

namespace Hidano.RuntimeDisplaySelector.Tests.Facade
{
    /// <summary>
    /// entry-point-facade tasks.md タスク 7.3
    /// 「多重配置破棄側の Dispose 抑止 (TDD)」(Req 5.5 / 12.7 / 4.4) の観測可能な
    /// 完了条件を pin する EditMode テスト。
    /// </summary>
    /// <remarks>
    /// 検証対象:
    /// <list type="bullet">
    /// <item><description>
    /// Req 5.5 / 12.7: 多重配置検知で破棄/例外側になった Facade では下位層 4 具象が一切
    /// 構築されないため、<see cref="UnityEngine.MonoBehaviour"/> の <c>OnDestroy</c> 経路に
    /// 入っても Dispose チェーンは何も呼び出さない (構築されていない null 参照に対する
    /// no-op として観測される)。生存側 (Current として維持される) の下位層インスタンスが
    /// 誤って Dispose されないことを共有 <see cref="MockDisposeRecorder"/> で検証する。
    /// </description></item>
    /// <item><description>
    /// Req 4.4: 破棄側の <c>OnDestroy</c> では <c>Current == this</c> ではないため
    /// <c>Current</c> を <c>null</c> に変更しない。生存側 Facade が <c>Current</c> として
    /// 維持され続けることを検証する。
    /// </description></item>
    /// <item><description>
    /// 補助検証: 破棄側 (<see cref="RuntimeDisplaySelector.IsDiscardedAsDuplicate"/> ==
    /// <c>true</c>) では 4 アクセサが <c>null</c> を返したまま、<c>OnDestroy</c> 経由でも
    /// 例外を伝播させない (Dispose チェーン自体は走らないが、null 化処理側でも例外を
    /// 起こさない fail-safe な実装であることを観測する)。
    /// </description></item>
    /// </list>
    /// <para>
    /// EditMode では MonoBehaviour ライフサイクル (<c>Awake</c> / <c>OnDestroy</c>) が
    /// 自動発火しないため (<see cref="RuntimeDisplaySelectorOnDestroyDisposeChainTests"/> /
    /// <see cref="RuntimeDisplaySelectorAccessorTests"/> と同方針)、リフレクションで
    /// private メソッドを直接呼び出して観測する。多重配置検知の例外経路 (Req 5.4) を
    /// 利用するのは、EditMode で <c>Destroy(gameObject)</c> が許容されないため
    /// <see cref="DuplicateInstanceBehavior.ThrowException"/> 側で同等観測を行う方針による。
    /// </para>
    /// </remarks>
    [TestFixture]
    public sealed class RuntimeDisplaySelectorDuplicateDisposeSuppressionTests
    {
        private GameObject _existingGo;
        private GameObject _duplicateGo;

        [SetUp]
        public void SetUp()
        {
            DuplicateDisposeSuppressionTestableFacade.ClearPendingConfig();
            ResetCurrentForSafety();
        }

        [TearDown]
        public void TearDown()
        {
            if (_duplicateGo != null)
            {
                UnityEngine.Object.DestroyImmediate(_duplicateGo);
                _duplicateGo = null;
            }
            if (_existingGo != null)
            {
                UnityEngine.Object.DestroyImmediate(_existingGo);
                _existingGo = null;
            }
            DuplicateDisposeSuppressionTestableFacade.ClearPendingConfig();
            ResetCurrentForSafety();
        }

        private static void ResetCurrentForSafety()
        {
            var prop = typeof(RuntimeDisplaySelector).GetProperty(
                "Current",
                BindingFlags.Public | BindingFlags.Static);
            prop?.GetSetMethod(nonPublic: true)?.Invoke(null, new object[] { null });
        }

        // ---------- Req 5.5 / 12.7: 破棄側の OnDestroy では Dispose チェーンが走らない ----------

        [Test]
        public void OnDestroy_OnDiscardedDuplicate_DoesNotInvokeAnyDispose()
        {
            // Req 5.5 / 12.7: 多重配置検知で破棄/例外側になった Facade は下位層 4 具象を一切構築していないため、
            // OnDestroy が呼ばれても Dispose チェーンは何も呼び出さない。
            //
            // 観測戦略:
            //   1. 生存側 (existing) Facade を Awake させ、Current にセットする。
            //   2. 破棄側 (duplicate) Facade を ThrowException モードで Awake させ、
            //      Awake で InvalidOperationException が伝播することを確認する (Req 5.4)。
            //   3. 破棄側で InvokeOnDestroy を呼ぶ。下位層 4 フィールドはすべて null のため
            //      Dispose チェーンは実行されず、共有 disposeRecorder のカウントは 0 のままとなる。
            //   4. 生存側の下位層 (disposeRecorder に記録される対象) は Dispose されないままであることを確認する。
            var disposeRecorder = new MockDisposeRecorder();

            // 生存側下位層は Disposable 版を使用し、disposeRecorder に記録対象としてバインドする。
            // (破棄側 OnDestroy が誤って生存側下位層を Dispose してしまった場合も検出可能にする目的)
            var existingInfo = new DisposableMockDisplayInfoProvider(disposeRecorder, "Existing.InfoProvider");
            var existingStore = new DisposableMockSpoutSenderStore(disposeRecorder, "Existing.SenderStore");
            var existingAssigner = new DisposableMockDisplayAssigner(disposeRecorder, "Existing.Assigner");
            var existingPersist = new DisposableMockAssignmentStore(disposeRecorder, "Existing.AssignmentStore");

            DuplicateDisposeSuppressionTestableFacade.SetPendingConfig(
                existingInfo, existingStore, existingAssigner, existingPersist);

            _existingGo = new GameObject("ExistingFacade");
            var existing = _existingGo.AddComponent<DuplicateDisposeSuppressionTestableFacade>();
            InvokeAwake(existing);

            Assume.That(RuntimeDisplaySelector.Current, Is.SameAs(existing),
                "前提: 既存 Facade が Current にセットされていること (Req 4.3)。");
            Assume.That(disposeRecorder.Count, Is.EqualTo(0),
                "前提: Awake 段階では Dispose は呼ばれない。");

            // 破棄側のファクトリ戻り値も差し込んでおくが、ThrowException 経路では参照されない (Req 5.5)。
            // 破棄側用に別レコーダ (duplicateRecorder) を用意し、もし誤って破棄側の OnDestroy で Dispose が
            // 走った場合に検出できるようにする (Disposable インスタンスを渡しても、構築されていないため呼ばれない想定)。
            var duplicateRecorder = new MockDisposeRecorder();
            var duplicateInfo = new DisposableMockDisplayInfoProvider(duplicateRecorder, "Duplicate.InfoProvider");
            var duplicateStore = new DisposableMockSpoutSenderStore(duplicateRecorder, "Duplicate.SenderStore");
            var duplicateAssigner = new DisposableMockDisplayAssigner(duplicateRecorder, "Duplicate.Assigner");
            var duplicatePersist = new DisposableMockAssignmentStore(duplicateRecorder, "Duplicate.AssignmentStore");

            DuplicateDisposeSuppressionTestableFacade.SetPendingConfig(
                duplicateInfo, duplicateStore, duplicateAssigner, duplicatePersist);

            _duplicateGo = new GameObject("DuplicateFacade");
            _duplicateGo.SetActive(false); // Awake 自動発火を抑止
            var duplicate = _duplicateGo.AddComponent<DuplicateDisposeSuppressionTestableFacade>();
            duplicate.DuplicateBehavior = DuplicateInstanceBehavior.ThrowException;

            // Req 5.4: ThrowException 経路では Awake から InvalidOperationException が伝播する。
            var ex = Assert.Throws<TargetInvocationException>(() => InvokeAwake(duplicate));
            Assert.That(ex.InnerException, Is.TypeOf<InvalidOperationException>(),
                "Req 5.4: ThrowException 選択時は InvalidOperationException が伝播する。");

            // Req 5.5 前段: 破棄側ファクトリは呼ばれていないため、4 アクセサは null。
            Assume.That(duplicate.DisplayInfoProvider, Is.Null,
                "Req 5.5: 破棄側 Facade では DisplayInfoProvider が構築されない (アクセサは null)。");
            Assume.That(duplicate.SenderStore, Is.Null,
                "Req 5.5: 破棄側 Facade では SenderStore が構築されない (アクセサは null)。");
            Assume.That(duplicate.Assigner, Is.Null,
                "Req 5.5: 破棄側 Facade では Assigner が構築されない (アクセサは null)。");
            Assume.That(duplicate.AssignmentStore, Is.Null,
                "Req 5.5: 破棄側 Facade では AssignmentStore が構築されない (アクセサは null)。");

            // Req 12.7: 破棄側で OnDestroy を呼んでも Dispose チェーンは何も呼ばない (4 フィールドが null のため no-op)。
            Assert.DoesNotThrow(() => InvokeOnDestroy(duplicate),
                "Req 12.7: 破棄側 OnDestroy は下位層が null のため例外なく no-op として完了する。");

            Assert.That(duplicateRecorder.Count, Is.EqualTo(0),
                "Req 12.7: 破棄側 Facade に紐付けたつもりの下位層も、構築されていないため Dispose は一切呼ばれない。");
            Assert.That(disposeRecorder.Count, Is.EqualTo(0),
                "Req 12.7: 破棄側 OnDestroy が誤って生存側の下位層を Dispose してはならない。");

            LogAssert.NoUnexpectedReceived();
        }

        // ---------- Req 4.4: 破棄側の OnDestroy では Current を変更しない ----------

        [Test]
        public void OnDestroy_OnDiscardedDuplicate_DoesNotChangeCurrent()
        {
            // Req 4.4: 破棄側 (Current != this) の OnDestroy では Current を変更しない。
            // 多重配置検知後、Current は生存側を指したまま維持されること (Req 4.3 後段 / 5.3 後段)、
            // および 破棄側で OnDestroy を呼んでも生存側の Current 参照が壊れないことを観測する。
            DuplicateDisposeSuppressionTestableFacade.SetPendingConfig(
                new MockDisplayInfoProvider(),
                new MockSpoutSenderStore(),
                new MockDisplayAssigner(),
                new MockAssignmentStore());

            _existingGo = new GameObject("ExistingFacade");
            var existing = _existingGo.AddComponent<DuplicateDisposeSuppressionTestableFacade>();
            InvokeAwake(existing);

            Assume.That(RuntimeDisplaySelector.Current, Is.SameAs(existing),
                "前提: 既存 Facade が Current にセットされていること。");

            DuplicateDisposeSuppressionTestableFacade.SetPendingConfig(
                new MockDisplayInfoProvider(),
                new MockSpoutSenderStore(),
                new MockDisplayAssigner(),
                new MockAssignmentStore());

            _duplicateGo = new GameObject("DuplicateFacade");
            _duplicateGo.SetActive(false);
            var duplicate = _duplicateGo.AddComponent<DuplicateDisposeSuppressionTestableFacade>();
            duplicate.DuplicateBehavior = DuplicateInstanceBehavior.ThrowException;

            var ex = Assert.Throws<TargetInvocationException>(() => InvokeAwake(duplicate));
            Assert.That(ex.InnerException, Is.TypeOf<InvalidOperationException>(),
                "Req 5.4: ThrowException 経路で例外が伝播する。");

            Assume.That(RuntimeDisplaySelector.Current, Is.SameAs(existing),
                "Req 4.3 / 5.3 後段: 多重配置検知後も Current は既存 Facade を指したまま維持される。");

            // 破棄側で OnDestroy を発火させても Current は変わらない (Req 4.4: Current != this のため変更しない)。
            InvokeOnDestroy(duplicate);

            Assert.That(RuntimeDisplaySelector.Current, Is.SameAs(existing),
                "Req 4.4 / 12.5: 破棄側 OnDestroy では Current == this でないため Current は変更されない。");
        }

        // ---------- 補助検証: 破棄側 OnDestroy 後も生存側下位層は Dispose されない ----------

        [Test]
        public void OnDestroy_OnDiscardedDuplicate_DoesNotAffectExistingFacadeAccessors()
        {
            // Req 12.7 / 5.5 補助: 破棄側 OnDestroy が生存側 Facade の下位層 4 アクセサに副作用を与えないこと。
            // (フィールド null 化や Dispose 呼び出しが生存側へ波及しないことを観測する)
            var disposeRecorder = new MockDisposeRecorder();
            var existingInfo = new DisposableMockDisplayInfoProvider(disposeRecorder, "Existing.InfoProvider");
            var existingStore = new DisposableMockSpoutSenderStore(disposeRecorder, "Existing.SenderStore");
            var existingAssigner = new DisposableMockDisplayAssigner(disposeRecorder, "Existing.Assigner");
            var existingPersist = new DisposableMockAssignmentStore(disposeRecorder, "Existing.AssignmentStore");

            DuplicateDisposeSuppressionTestableFacade.SetPendingConfig(
                existingInfo, existingStore, existingAssigner, existingPersist);

            _existingGo = new GameObject("ExistingFacade");
            var existing = _existingGo.AddComponent<DuplicateDisposeSuppressionTestableFacade>();
            InvokeAwake(existing);

            DuplicateDisposeSuppressionTestableFacade.SetPendingConfig(
                new MockDisplayInfoProvider(),
                new MockSpoutSenderStore(),
                new MockDisplayAssigner(),
                new MockAssignmentStore());

            _duplicateGo = new GameObject("DuplicateFacade");
            _duplicateGo.SetActive(false);
            var duplicate = _duplicateGo.AddComponent<DuplicateDisposeSuppressionTestableFacade>();
            duplicate.DuplicateBehavior = DuplicateInstanceBehavior.ThrowException;

            Assert.Throws<TargetInvocationException>(() => InvokeAwake(duplicate));

            // 破棄側 OnDestroy を実行してから、生存側のアクセサが維持されているかを確認する。
            InvokeOnDestroy(duplicate);

            Assert.That(existing.DisplayInfoProvider, Is.SameAs(existingInfo),
                "Req 12.7 補助: 破棄側 OnDestroy で生存側 DisplayInfoProvider が null 化されないこと。");
            Assert.That(existing.SenderStore, Is.SameAs(existingStore),
                "Req 12.7 補助: 破棄側 OnDestroy で生存側 SenderStore が null 化されないこと。");
            Assert.That(existing.Assigner, Is.SameAs(existingAssigner),
                "Req 12.7 補助: 破棄側 OnDestroy で生存側 Assigner が null 化されないこと。");
            Assert.That(existing.AssignmentStore, Is.SameAs(existingPersist),
                "Req 12.7 補助: 破棄側 OnDestroy で生存側 AssignmentStore が null 化されないこと。");

            Assert.That(disposeRecorder.Count, Is.EqualTo(0),
                "Req 12.7 補助: 破棄側 OnDestroy で生存側下位層の Dispose が呼ばれないこと。");
        }

        // ---------- 補助検証: 破棄側 OnDestroy では Logger も呼ばれない ----------

        [Test]
        public void OnDestroy_OnDiscardedDuplicate_DoesNotInvokeLogger()
        {
            // Req 12.7 補助: 破棄側 OnDestroy では Dispose 関連のログ (LogError 等) も発生しない。
            // 4 下位層が null のため TryDisposeDownstream は早期 return し、Logger 経路には何も流れない。
            DuplicateDisposeSuppressionTestableFacade.SetPendingConfig(
                new MockDisplayInfoProvider(),
                new MockSpoutSenderStore(),
                new MockDisplayAssigner(),
                new MockAssignmentStore());

            _existingGo = new GameObject("ExistingFacade");
            var existing = _existingGo.AddComponent<DuplicateDisposeSuppressionTestableFacade>();
            InvokeAwake(existing);

            DuplicateDisposeSuppressionTestableFacade.SetPendingConfig(
                new MockDisplayInfoProvider(),
                new MockSpoutSenderStore(),
                new MockDisplayAssigner(),
                new MockAssignmentStore());

            _duplicateGo = new GameObject("DuplicateFacade");
            _duplicateGo.SetActive(false);
            var duplicate = _duplicateGo.AddComponent<DuplicateDisposeSuppressionTestableFacade>();
            var capturing = new CapturingLogger();
            duplicate.Logger = capturing.AsCallback();
            duplicate.DuplicateBehavior = DuplicateInstanceBehavior.ThrowException;

            Assert.Throws<TargetInvocationException>(() => InvokeAwake(duplicate));

            // ThrowException 経路では Awake から例外が伝播するため、Logger には何も流れない (Req 5.4)。
            Assume.That(capturing.PendingCount, Is.EqualTo(0),
                "前提: ThrowException 経路の Awake では Logger 経由でのログ出力はない。");

            InvokeOnDestroy(duplicate);

            Assert.That(capturing.PendingCount, Is.EqualTo(0),
                "Req 12.7 補助: 破棄側 OnDestroy では Dispose チェーンが走らないため Logger 経路にもログが流れない。");
            LogAssert.NoUnexpectedReceived();
        }

        // ---------- 補助検証: IsDiscardedAsDuplicate フラグが破棄経路で true となる ----------

        [Test]
        public void Awake_OnDuplicateThrowException_SetsIsDiscardedAsDuplicateTrue()
        {
            // Req 5.4 + 5.5 + 12.7 連動: ThrowException 経路でも IsDiscardedAsDuplicate が true となる
            // (タスク 7.3 の Dispose 抑止条件として参照されるフラグの一貫性検証)。
            DuplicateDisposeSuppressionTestableFacade.SetPendingConfig(
                new MockDisplayInfoProvider(),
                new MockSpoutSenderStore(),
                new MockDisplayAssigner(),
                new MockAssignmentStore());

            _existingGo = new GameObject("ExistingFacade");
            var existing = _existingGo.AddComponent<DuplicateDisposeSuppressionTestableFacade>();
            InvokeAwake(existing);

            DuplicateDisposeSuppressionTestableFacade.SetPendingConfig(
                new MockDisplayInfoProvider(),
                new MockSpoutSenderStore(),
                new MockDisplayAssigner(),
                new MockAssignmentStore());

            _duplicateGo = new GameObject("DuplicateFacade");
            _duplicateGo.SetActive(false);
            var duplicate = _duplicateGo.AddComponent<DuplicateDisposeSuppressionTestableFacade>();
            duplicate.DuplicateBehavior = DuplicateInstanceBehavior.ThrowException;

            Assert.Throws<TargetInvocationException>(() => InvokeAwake(duplicate));

            Assert.That(duplicate.IsDiscardedAsDuplicate, Is.True,
                "Req 5.5 / 12.7: 破棄側 (例外送出側) では IsDiscardedAsDuplicate == true となる。");
            Assert.That(existing.IsDiscardedAsDuplicate, Is.False,
                "Req 5.5: 生存側 (Current として保持された側) は IsDiscardedAsDuplicate == false のまま。");
        }

        // ---------- helpers ----------

        private static void InvokeAwake(RuntimeDisplaySelector facade)
        {
            var awake = typeof(RuntimeDisplaySelector).GetMethod(
                "Awake",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assume.That(awake, Is.Not.Null,
                "RuntimeDisplaySelector.Awake (private) が見つからない場合、本テストはセットアップ不能。");
            awake.Invoke(facade, null);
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
        /// 本テスト専用の <see cref="RuntimeDisplaySelector"/> 継承クラス。4 ファクトリを override し、
        /// テスト側から差し込んだモック具象を返す。
        /// </summary>
        /// <remarks>
        /// 多重配置検知 (Req 5.1) は <c>Current != null &amp;&amp; Current != this</c> の判定に基づくため、
        /// 破棄側 Awake では本ファクトリは呼ばれない契約 (Req 5.5)。それでも override は維持し、誤って
        /// 呼ばれた場合に test fixture が用意したモックを返せるようにすることで、Req 5.5 違反 (誤った
        /// ファクトリ呼び出し) が発生した場合の検出可能性を高める。
        /// </remarks>
        private sealed class DuplicateDisposeSuppressionTestableFacade : RuntimeDisplaySelector
        {
            private static IDisplayInfoProvider _pendingInfo;
            private static ISpoutSenderStore _pendingStore;
            private static IDisplayAssigner _pendingAssigner;
            private static IAssignmentStore _pendingPersist;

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

            protected override IDisplayAssigner CreateAssigner(IDisplayInfoProvider info, ISpoutSenderStore store) => _pendingAssigner;

            protected override IAssignmentStore CreateAssignmentStore(IDisplayAssigner assigner, IDisplayInfoProvider info) => _pendingPersist;
        }
    }
}
