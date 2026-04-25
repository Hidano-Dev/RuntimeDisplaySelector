using System;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Hidano.RuntimeDisplaySelector.Tests.Facade.Mocks;

namespace Hidano.RuntimeDisplaySelector.Tests.Facade
{
    /// <summary>
    /// entry-point-facade tasks.md タスク 7.2
    /// 「<c>OnDisable</c> で Dispose しない契約の固定 (TDD)」(Req 12.6 / D-15) の
    /// 観測可能な完了条件を pin する EditMode テスト。
    /// </summary>
    /// <remarks>
    /// 検証対象:
    /// <list type="bullet">
    /// <item><description>
    /// Req 12.6 / D-15: <c>OnDisable</c> 発火時、4 下位層に対する Dispose を一切呼ばない
    /// (二重解放回避、再有効化コスト回避)。Dispose は <c>OnDestroy</c> でのみ実行する
    /// (タスク 7.1 / Req 12.1 と整合)。
    /// </description></item>
    /// <item><description>
    /// 補助検証: <c>OnDisable</c> 後でも 4 下位層アクセサ参照は維持され (null 化されない)、
    /// <c>Current</c> も <c>this</c> のまま維持される。これにより一時無効化 → 再有効化の
    /// シナリオで下位層インスタンスが破棄されないことを保証する。
    /// </description></item>
    /// <item><description>
    /// <c>OnDisable</c> → <c>OnDestroy</c> の順で発火した場合、Dispose は <c>OnDestroy</c>
    /// 経路でのみ 1 回実行される (二重解放しない)。
    /// </description></item>
    /// </list>
    /// <para>
    /// EditMode では MonoBehaviour ライフサイクル (<c>Awake</c> / <c>OnDisable</c> / <c>OnDestroy</c>)
    /// が AddComponent / SetActive / DestroyImmediate に対して必ずしも自動発火しないため
    /// (<see cref="RuntimeDisplaySelectorOnDestroyDisposeChainTests"/> と同方針)、
    /// 本テストはリフレクションで private メソッドを直接呼び出して観測する。
    /// </para>
    /// </remarks>
    [TestFixture]
    public sealed class RuntimeDisplaySelectorOnDisableNoDisposeTests
    {
        private GameObject _facadeGo;

        [SetUp]
        public void SetUp()
        {
            OnDisableNoDisposeTestableFacade.ClearPendingConfig();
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
            OnDisableNoDisposeTestableFacade.ClearPendingConfig();
            ResetCurrentForSafety();
        }

        private static void ResetCurrentForSafety()
        {
            var prop = typeof(RuntimeDisplaySelector).GetProperty(
                "Current",
                BindingFlags.Public | BindingFlags.Static);
            prop?.GetSetMethod(nonPublic: true)?.Invoke(null, new object[] { null });
        }

        // ---------- Req 12.6: OnDisable は Dispose を一切呼ばない ----------

        [Test]
        public void OnDisable_AllDisposable_DoesNotInvokeDisposeOnAnyDownstream()
        {
            // Req 12.6 / D-15: OnDisable では IDisposable を実装する 4 下位層全てに対して Dispose を呼ばない。
            var recorder = new MockDisposeRecorder();
            var info = new DisposableMockDisplayInfoProvider(recorder, "InfoProvider");
            var store = new DisposableMockSpoutSenderStore(recorder, "SenderStore");
            var assigner = new DisposableMockDisplayAssigner(recorder, "Assigner");
            var persist = new DisposableMockAssignmentStore(recorder, "AssignmentStore");

            OnDisableNoDisposeTestableFacade.SetReturnValues(info, store, assigner, persist);

            _facadeGo = new GameObject(nameof(OnDisable_AllDisposable_DoesNotInvokeDisposeOnAnyDownstream));
            var facade = _facadeGo.AddComponent<OnDisableNoDisposeTestableFacade>();
            InvokeAwake(facade);

            Assume.That(recorder.Count, Is.EqualTo(0),
                "前提: Awake 段階では Dispose は呼ばれない (タスク 7.1 と整合)。");

            InvokeOnDisableIfDefined(facade);

            Assert.That(recorder.Count, Is.EqualTo(0),
                "Req 12.6 / D-15: OnDisable では下位層 Dispose を一切呼ばない。");
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void OnDisable_DoesNotNullOutDownstreamFieldReferences()
        {
            // 補助検証 (Req 12.6): OnDisable 後でも 4 下位層アクセサは構築済みインスタンスを返す。
            // 一時無効化 → 再有効化のシナリオで下位層を作り直す必要がないこと (D-15) を保証する。
            var recorder = new MockDisposeRecorder();
            var info = new DisposableMockDisplayInfoProvider(recorder, "InfoProvider");
            var store = new DisposableMockSpoutSenderStore(recorder, "SenderStore");
            var assigner = new DisposableMockDisplayAssigner(recorder, "Assigner");
            var persist = new DisposableMockAssignmentStore(recorder, "AssignmentStore");

            OnDisableNoDisposeTestableFacade.SetReturnValues(info, store, assigner, persist);

            _facadeGo = new GameObject(nameof(OnDisable_DoesNotNullOutDownstreamFieldReferences));
            var facade = _facadeGo.AddComponent<OnDisableNoDisposeTestableFacade>();
            InvokeAwake(facade);

            Assume.That(facade.DisplayInfoProvider, Is.SameAs(info));
            Assume.That(facade.SenderStore, Is.SameAs(store));
            Assume.That(facade.Assigner, Is.SameAs(assigner));
            Assume.That(facade.AssignmentStore, Is.SameAs(persist));

            InvokeOnDisableIfDefined(facade);

            Assert.That(facade.DisplayInfoProvider, Is.SameAs(info),
                "Req 12.6: OnDisable で DisplayInfoProvider 参照は維持される。");
            Assert.That(facade.SenderStore, Is.SameAs(store),
                "Req 12.6: OnDisable で SenderStore 参照は維持される。");
            Assert.That(facade.Assigner, Is.SameAs(assigner),
                "Req 12.6: OnDisable で Assigner 参照は維持される。");
            Assert.That(facade.AssignmentStore, Is.SameAs(persist),
                "Req 12.6: OnDisable で AssignmentStore 参照は維持される。");
        }

        [Test]
        public void OnDisable_DoesNotChangeCurrent()
        {
            // 補助検証: OnDisable では Current の付け替えも行わない (Current の変更は Awake / OnDestroy のみ)。
            var recorder = new MockDisposeRecorder();
            var info = new DisposableMockDisplayInfoProvider(recorder, "InfoProvider");
            var store = new DisposableMockSpoutSenderStore(recorder, "SenderStore");
            var assigner = new DisposableMockDisplayAssigner(recorder, "Assigner");
            var persist = new DisposableMockAssignmentStore(recorder, "AssignmentStore");

            OnDisableNoDisposeTestableFacade.SetReturnValues(info, store, assigner, persist);

            _facadeGo = new GameObject(nameof(OnDisable_DoesNotChangeCurrent));
            var facade = _facadeGo.AddComponent<OnDisableNoDisposeTestableFacade>();
            InvokeAwake(facade);

            Assume.That(RuntimeDisplaySelector.Current, Is.SameAs(facade),
                "前提: Awake で Current にセットされている (Req 4.3)。");

            InvokeOnDisableIfDefined(facade);

            Assert.That(RuntimeDisplaySelector.Current, Is.SameAs(facade),
                "Req 12.6 補助: OnDisable では Current は変更されない (Awake で設定された参照のまま)。");
        }

        [Test]
        public void OnDisable_DoesNotInvokeLogger()
        {
            // 補助検証: OnDisable は no-op であるべきため、Logger 経由のログ出力も発生しない。
            var recorder = new MockDisposeRecorder();
            var info = new DisposableMockDisplayInfoProvider(recorder, "InfoProvider");
            var store = new DisposableMockSpoutSenderStore(recorder, "SenderStore");
            var assigner = new DisposableMockDisplayAssigner(recorder, "Assigner");
            var persist = new DisposableMockAssignmentStore(recorder, "AssignmentStore");

            OnDisableNoDisposeTestableFacade.SetReturnValues(info, store, assigner, persist);

            _facadeGo = new GameObject(nameof(OnDisable_DoesNotInvokeLogger));
            var facade = _facadeGo.AddComponent<OnDisableNoDisposeTestableFacade>();
            var capturing = new CapturingLogger();
            facade.Logger = capturing.AsCallback();
            InvokeAwake(facade);

            // Awake 段階での Logger 出力 (もしあれば) を読み流す。
            while (capturing.PendingCount > 0)
            {
                capturing.DequeueNext();
            }

            InvokeOnDisableIfDefined(facade);

            Assert.That(capturing.PendingCount, Is.EqualTo(0),
                "Req 12.6: OnDisable では Logger 経由のログを出さない (no-op)。");
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void OnDisable_ThenOnDestroy_DisposesEachDownstreamExactlyOnce()
        {
            // Req 12.6 + Req 12.1: OnDisable → OnDestroy の順で発火しても、Dispose は OnDestroy 経路で
            // 1 回だけ呼ばれる (二重解放しない / 抜け漏れもない、D-15)。
            var recorder = new MockDisposeRecorder();
            var info = new DisposableMockDisplayInfoProvider(recorder, "InfoProvider");
            var store = new DisposableMockSpoutSenderStore(recorder, "SenderStore");
            var assigner = new DisposableMockDisplayAssigner(recorder, "Assigner");
            var persist = new DisposableMockAssignmentStore(recorder, "AssignmentStore");

            OnDisableNoDisposeTestableFacade.SetReturnValues(info, store, assigner, persist);

            _facadeGo = new GameObject(nameof(OnDisable_ThenOnDestroy_DisposesEachDownstreamExactlyOnce));
            var facade = _facadeGo.AddComponent<OnDisableNoDisposeTestableFacade>();
            InvokeAwake(facade);

            InvokeOnDisableIfDefined(facade);

            Assume.That(recorder.Count, Is.EqualTo(0),
                "前提: OnDisable で Dispose は呼ばれない (Req 12.6)。");

            InvokeOnDestroy(facade);

            // OnDestroy で 4 下位層が依存逆順 1 回ずつ Dispose される (Req 12.1 / タスク 7.1 と整合)。
            Assert.That(recorder.Count, Is.EqualTo(4),
                "Req 12.1: OnDestroy で 4 下位層がそれぞれ 1 回 Dispose される (OnDisable 経由の二重解放はない)。");
            Assert.That(recorder.Entries[0], Is.EqualTo("AssignmentStore"));
            Assert.That(recorder.Entries[1], Is.EqualTo("Assigner"));
            Assert.That(recorder.Entries[2], Is.EqualTo("SenderStore"));
            Assert.That(recorder.Entries[3], Is.EqualTo("InfoProvider"));
        }

        // ---------- helpers ----------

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
        /// <c>OnDisable</c> private メソッドが存在すれば呼び出す。存在しない場合は no-op。
        /// </summary>
        /// <remarks>
        /// 本タスク (7.2) では実装側で <c>OnDisable</c> メソッドを必ずしも定義する必要はない
        /// (Unity は未定義のライフサイクルメソッドを呼ばないため、未定義でも Req 12.6 を満たす)。
        /// しかし将来「OnDisable に何か処理を入れたくなる」ケースで誤って Dispose を追加することを
        /// 防ぐため、もし定義されていれば呼び出して観測する。未定義のままならば本契約は構造的に保証される。
        /// </remarks>
        private static void InvokeOnDisableIfDefined(RuntimeDisplaySelector facade)
        {
            var onDisable = typeof(RuntimeDisplaySelector).GetMethod(
                "OnDisable",
                BindingFlags.Instance | BindingFlags.NonPublic);
            if (onDisable == null)
            {
                return;
            }
            try
            {
                onDisable.Invoke(facade, null);
            }
            catch (TargetInvocationException tie) when (tie.InnerException != null)
            {
                throw tie.InnerException;
            }
        }

        /// <summary>
        /// 本テスト専用の <see cref="RuntimeDisplaySelector"/> 継承クラス。
        /// 4 ファクトリを override し、テスト側から差し替えたモック具象を返す。
        /// </summary>
        private sealed class OnDisableNoDisposeTestableFacade : RuntimeDisplaySelector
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
