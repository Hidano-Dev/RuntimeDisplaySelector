using System;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Hidano.RuntimeDisplaySelector.Tests.Facade.Mocks;

namespace Hidano.RuntimeDisplaySelector.Tests.Facade
{
    /// <summary>
    /// entry-point-facade tasks.md タスク 7.1
    /// 「OnDestroy Dispose チェーン順序の実装 (TDD)」の観測可能な完了条件を pin する
    /// EditMode テスト (Req 12.1 / 12.2 / 12.3 / 12.4 / 12.5)。
    /// </summary>
    /// <remarks>
    /// 検証対象:
    /// <list type="bullet">
    /// <item><description>
    /// Req 12.1: <c>OnDestroy</c> で 4 下位層を依存逆順
    /// (AssignmentStore → Assigner → SenderStore → InfoProvider) に <c>is IDisposable</c>
    /// 動的判定の上で <see cref="System.IDisposable.Dispose"/> を呼び出す。
    /// </description></item>
    /// <item><description>
    /// Req 12.2: 各 Dispose を個別 try/catch で保護し、1 件失敗しても後続 Dispose を継続する。
    /// </description></item>
    /// <item><description>
    /// Req 12.3: Dispose 例外発生時は <c>LogError</c> 1 件を出力する (Logger 経路)。
    /// </description></item>
    /// <item><description>
    /// Req 12.4: <c>OnDestroy</c> 完了後に 4 下位層フィールド参照を <c>null</c> 化する。
    /// </description></item>
    /// <item><description>
    /// Req 12.5: <c>Current == this</c> のときのみ <c>Current</c> を <c>null</c> に戻す
    /// (タスク 3.2 既存実装の継続検証)。
    /// </description></item>
    /// </list>
    /// <para>
    /// EditMode では MonoBehaviour ライフサイクル (<c>Awake</c> / <c>OnDestroy</c>) が自動発火しないため
    /// (<see cref="RuntimeDisplaySelectorCurrentTests"/> の方針と整合)、本テストはリフレクションで
    /// <c>Awake</c> / <c>OnDestroy</c> private メソッドを直接呼び出して観測する。
    /// </para>
    /// </remarks>
    [TestFixture]
    public sealed class RuntimeDisplaySelectorOnDestroyDisposeChainTests
    {
        private GameObject _facadeGo;

        [SetUp]
        public void SetUp()
        {
            DisposeChainTestableFacade.ClearPendingConfig();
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
            DisposeChainTestableFacade.ClearPendingConfig();
            ResetCurrentForSafety();
        }

        private static void ResetCurrentForSafety()
        {
            var prop = typeof(RuntimeDisplaySelector).GetProperty(
                "Current",
                BindingFlags.Public | BindingFlags.Static);
            prop?.GetSetMethod(nonPublic: true)?.Invoke(null, new object[] { null });
        }

        // ---------- Req 12.1: 依存逆順での Dispose チェーン ----------

        [Test]
        public void OnDestroy_AllDisposable_CallsDisposeInReverseDependencyOrder()
        {
            // Req 12.1: AssignmentStore → Assigner → SenderStore → InfoProvider の順で Dispose が呼ばれる。
            var recorder = new MockDisposeRecorder();
            var info = new DisposableMockDisplayInfoProvider(recorder, "InfoProvider");
            var store = new DisposableMockSpoutSenderStore(recorder, "SenderStore");
            var assigner = new DisposableMockDisplayAssigner(recorder, "Assigner");
            var persist = new DisposableMockAssignmentStore(recorder, "AssignmentStore");

            DisposeChainTestableFacade.SetReturnValues(info, store, assigner, persist);

            _facadeGo = new GameObject(nameof(OnDestroy_AllDisposable_CallsDisposeInReverseDependencyOrder));
            var facade = _facadeGo.AddComponent<DisposeChainTestableFacade>();
            InvokeAwake(facade);

            Assume.That(recorder.Count, Is.EqualTo(0),
                "前提: Awake 段階では Dispose は呼ばれない。");

            InvokeOnDestroy(facade);

            Assert.That(recorder.Count, Is.EqualTo(4),
                "Req 12.1: 4 下位層すべてが IDisposable 実装の場合、4 件すべてが Dispose される。");
            Assert.That(recorder.Entries[0], Is.EqualTo("AssignmentStore"),
                "Req 12.1: 1 番目に AssignmentStore.Dispose が呼ばれる。");
            Assert.That(recorder.Entries[1], Is.EqualTo("Assigner"),
                "Req 12.1: 2 番目に Assigner.Dispose が呼ばれる。");
            Assert.That(recorder.Entries[2], Is.EqualTo("SenderStore"),
                "Req 12.1: 3 番目に SenderStore.Dispose が呼ばれる。");
            Assert.That(recorder.Entries[3], Is.EqualTo("InfoProvider"),
                "Req 12.1: 4 番目に InfoProvider.Dispose が呼ばれる (依存逆順末尾)。");
        }

        [Test]
        public void OnDestroy_NonDisposableMocks_SkippedSilently()
        {
            // Req 12.1: IDisposable 未実装の下位層は動的判定によりスキップされる (例外を発生させない)。
            var info = new MockDisplayInfoProvider();
            var store = new MockSpoutSenderStore();
            var assigner = new MockDisplayAssigner();
            var persist = new MockAssignmentStore();

            DisposeChainTestableFacade.SetReturnValues(info, store, assigner, persist);

            _facadeGo = new GameObject(nameof(OnDestroy_NonDisposableMocks_SkippedSilently));
            var facade = _facadeGo.AddComponent<DisposeChainTestableFacade>();
            InvokeAwake(facade);

            Assert.DoesNotThrow(() => InvokeOnDestroy(facade),
                "Req 12.1: IDisposable 未実装の具象は動的判定で skip され例外を伝播させない。");

            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void OnDestroy_MixedDisposableAndNonDisposable_OnlyDisposableInvoked()
        {
            // Req 12.1: AssignmentStore と SenderStore のみ IDisposable 実装、Assigner と InfoProvider は未実装。
            //   依存逆順での順序は AssignmentStore → SenderStore (動的判定スキップを挟んでも順序は維持される)。
            var recorder = new MockDisposeRecorder();
            var info = new MockDisplayInfoProvider();           // 未実装
            var store = new DisposableMockSpoutSenderStore(recorder, "SenderStore");
            var assigner = new MockDisplayAssigner();           // 未実装
            var persist = new DisposableMockAssignmentStore(recorder, "AssignmentStore");

            DisposeChainTestableFacade.SetReturnValues(info, store, assigner, persist);

            _facadeGo = new GameObject(nameof(OnDestroy_MixedDisposableAndNonDisposable_OnlyDisposableInvoked));
            var facade = _facadeGo.AddComponent<DisposeChainTestableFacade>();
            InvokeAwake(facade);

            InvokeOnDestroy(facade);

            Assert.That(recorder.Count, Is.EqualTo(2),
                "Req 12.1: IDisposable 実装の下位層のみ Dispose が呼ばれる。");
            Assert.That(recorder.Entries[0], Is.EqualTo("AssignmentStore"),
                "Req 12.1: 依存逆順で先に AssignmentStore.Dispose が呼ばれる。");
            Assert.That(recorder.Entries[1], Is.EqualTo("SenderStore"),
                "Req 12.1: 依存逆順で次に SenderStore.Dispose が呼ばれる。");
        }

        // ---------- Req 12.2 / 12.3: 例外保護と LogError ----------

        [Test]
        public void OnDestroy_DisposeThrows_ContinuesSubsequentDispose()
        {
            // Req 12.2: 1 件の Dispose で例外が出ても後続の Dispose を継続する。
            var recorder = new MockDisposeRecorder();
            var info = new DisposableMockDisplayInfoProvider(recorder, "InfoProvider");
            var store = new DisposableMockSpoutSenderStore(recorder, "SenderStore");
            var assigner = new DisposableMockDisplayAssigner(recorder, "Assigner");
            var persist = new DisposableMockAssignmentStore(recorder, "AssignmentStore");

            // 先頭 (AssignmentStore) で例外を投げても後続 3 件が継続することを観測する。
            persist.DisposeExceptionFactory = () =>
                new InvalidOperationException("simulated assignment store dispose failure");

            DisposeChainTestableFacade.SetReturnValues(info, store, assigner, persist);

            _facadeGo = new GameObject(nameof(OnDestroy_DisposeThrows_ContinuesSubsequentDispose));
            var facade = _facadeGo.AddComponent<DisposeChainTestableFacade>();
            var capturing = new CapturingLogger();
            facade.Logger = capturing.AsCallback();
            InvokeAwake(facade);

            Assert.DoesNotThrow(() => InvokeOnDestroy(facade),
                "Req 12.2: 1 件目の Dispose 例外は OnDestroy から伝播させない。");

            Assert.That(recorder.Count, Is.EqualTo(4),
                "Req 12.2: 1 件失敗しても残り 3 件の Dispose が継続される。");
            Assert.That(recorder.Entries[0], Is.EqualTo("AssignmentStore"),
                "Req 12.2: 失敗した Dispose も順序ログには残る。");
            Assert.That(recorder.Entries[1], Is.EqualTo("Assigner"));
            Assert.That(recorder.Entries[2], Is.EqualTo("SenderStore"));
            Assert.That(recorder.Entries[3], Is.EqualTo("InfoProvider"));

            // Req 12.3: 失敗 1 件につき LogError を 1 件出力 (Logger 経路に届く)。
            Assert.That(capturing.PendingCount, Is.EqualTo(1),
                "Req 12.3: 失敗した 1 件分の LogError が Logger に届く。");
            var entry = capturing.DequeueNext();
            Assert.That(entry.Level, Is.EqualTo(LogLevel.Error),
                "Req 12.3: 通知レベルは Error。");
            Assert.That(entry.Message, Does.Contain("AssignmentStore"),
                "Req 12.3: メッセージにはどの下位層 Dispose で発生したかを識別する情報を含む。");
            Assert.That(entry.Message, Does.Contain("simulated assignment store dispose failure"),
                "Req 12.3: メッセージには下位層例外メッセージが含まれる。");

            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void OnDestroy_AllFourDisposeThrow_AllInvokedAndFourLogErrors()
        {
            // Req 12.2 / 12.3: 4 件すべての Dispose が例外を投げても、すべて呼ばれ 4 件の LogError が出る。
            var recorder = new MockDisposeRecorder();
            var info = new DisposableMockDisplayInfoProvider(recorder, "InfoProvider");
            var store = new DisposableMockSpoutSenderStore(recorder, "SenderStore");
            var assigner = new DisposableMockDisplayAssigner(recorder, "Assigner");
            var persist = new DisposableMockAssignmentStore(recorder, "AssignmentStore");

            persist.DisposeExceptionFactory = () => new InvalidOperationException("err-AssignmentStore");
            assigner.DisposeExceptionFactory = () => new InvalidOperationException("err-Assigner");
            store.DisposeExceptionFactory = () => new InvalidOperationException("err-SenderStore");
            info.DisposeExceptionFactory = () => new InvalidOperationException("err-InfoProvider");

            DisposeChainTestableFacade.SetReturnValues(info, store, assigner, persist);

            _facadeGo = new GameObject(nameof(OnDestroy_AllFourDisposeThrow_AllInvokedAndFourLogErrors));
            var facade = _facadeGo.AddComponent<DisposeChainTestableFacade>();
            var capturing = new CapturingLogger();
            facade.Logger = capturing.AsCallback();
            InvokeAwake(facade);

            Assert.DoesNotThrow(() => InvokeOnDestroy(facade),
                "Req 12.2: 4 件すべての Dispose 例外は OnDestroy から伝播させない。");

            Assert.That(recorder.Count, Is.EqualTo(4),
                "Req 12.2: 4 件すべての Dispose が呼ばれる。");

            Assert.That(capturing.PendingCount, Is.EqualTo(4),
                "Req 12.3: 4 件分の LogError が Logger に届く。");
            for (int i = 0; i < 4; i++)
            {
                var entry = capturing.DequeueNext();
                Assert.That(entry.Level, Is.EqualTo(LogLevel.Error),
                    $"Req 12.3: ログ {i} の通知レベルは Error。");
            }

            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void OnDestroy_DisposeThrows_FallsBackToUnityDebug_WhenLoggerIsNull()
        {
            // Req 12.3: Logger == null のときは UnityEngine.Debug.LogError へフォールバック。
            var recorder = new MockDisposeRecorder();
            var info = new MockDisplayInfoProvider();
            var store = new MockSpoutSenderStore();
            var assigner = new MockDisplayAssigner();
            var persist = new DisposableMockAssignmentStore(recorder, "AssignmentStore");
            persist.DisposeExceptionFactory = () =>
                new InvalidOperationException("simulated dispose failure for fallback");

            DisposeChainTestableFacade.SetReturnValues(info, store, assigner, persist);

            _facadeGo = new GameObject(nameof(OnDestroy_DisposeThrows_FallsBackToUnityDebug_WhenLoggerIsNull));
            var facade = _facadeGo.AddComponent<DisposeChainTestableFacade>();
            facade.Logger = null;
            InvokeAwake(facade);

            LogAssert.Expect(LogType.Error,
                new System.Text.RegularExpressions.Regex("simulated dispose failure for fallback"));

            Assert.DoesNotThrow(() => InvokeOnDestroy(facade),
                "Req 12.3 フォールバック: Logger == null でも Dispose 例外は OnDestroy から伝播させない。");
        }

        // ---------- Req 12.4: 4 下位層フィールド参照の null 化 ----------

        [Test]
        public void OnDestroy_AfterChain_NullsOutDownstreamFieldReferences()
        {
            // Req 12.4: OnDestroy 完了後に 4 下位層アクセサ (フィールドのバッキング) が null を返す。
            var recorder = new MockDisposeRecorder();
            var info = new DisposableMockDisplayInfoProvider(recorder, "InfoProvider");
            var store = new DisposableMockSpoutSenderStore(recorder, "SenderStore");
            var assigner = new DisposableMockDisplayAssigner(recorder, "Assigner");
            var persist = new DisposableMockAssignmentStore(recorder, "AssignmentStore");

            DisposeChainTestableFacade.SetReturnValues(info, store, assigner, persist);

            _facadeGo = new GameObject(nameof(OnDestroy_AfterChain_NullsOutDownstreamFieldReferences));
            var facade = _facadeGo.AddComponent<DisposeChainTestableFacade>();
            InvokeAwake(facade);

            Assume.That(facade.DisplayInfoProvider, Is.Not.Null);
            Assume.That(facade.SenderStore, Is.Not.Null);
            Assume.That(facade.Assigner, Is.Not.Null);
            Assume.That(facade.AssignmentStore, Is.Not.Null);

            InvokeOnDestroy(facade);

            Assert.That(facade.DisplayInfoProvider, Is.Null,
                "Req 12.4: OnDestroy 完了後に DisplayInfoProvider 参照が null 化される。");
            Assert.That(facade.SenderStore, Is.Null,
                "Req 12.4: OnDestroy 完了後に SenderStore 参照が null 化される。");
            Assert.That(facade.Assigner, Is.Null,
                "Req 12.4: OnDestroy 完了後に Assigner 参照が null 化される。");
            Assert.That(facade.AssignmentStore, Is.Null,
                "Req 12.4: OnDestroy 完了後に AssignmentStore 参照が null 化される。");
        }

        [Test]
        public void OnDestroy_AfterChain_NullsOutFieldsEvenWhenDisposeThrows()
        {
            // Req 12.2 + 12.4: Dispose 例外が出てもフィールドの null 化は完了する。
            var recorder = new MockDisposeRecorder();
            var info = new DisposableMockDisplayInfoProvider(recorder, "InfoProvider");
            var store = new DisposableMockSpoutSenderStore(recorder, "SenderStore");
            var assigner = new DisposableMockDisplayAssigner(recorder, "Assigner");
            var persist = new DisposableMockAssignmentStore(recorder, "AssignmentStore");
            persist.DisposeExceptionFactory = () =>
                new InvalidOperationException("simulated assignment store dispose failure");

            DisposeChainTestableFacade.SetReturnValues(info, store, assigner, persist);

            _facadeGo = new GameObject(nameof(OnDestroy_AfterChain_NullsOutFieldsEvenWhenDisposeThrows));
            var facade = _facadeGo.AddComponent<DisposeChainTestableFacade>();
            var capturing = new CapturingLogger();
            facade.Logger = capturing.AsCallback();
            InvokeAwake(facade);

            InvokeOnDestroy(facade);

            Assert.That(facade.DisplayInfoProvider, Is.Null,
                "Req 12.4: 例外があっても DisplayInfoProvider が null 化される。");
            Assert.That(facade.SenderStore, Is.Null,
                "Req 12.4: 例外があっても SenderStore が null 化される。");
            Assert.That(facade.Assigner, Is.Null,
                "Req 12.4: 例外があっても Assigner が null 化される。");
            Assert.That(facade.AssignmentStore, Is.Null,
                "Req 12.4: 例外があっても AssignmentStore が null 化される。");
        }

        // ---------- Req 12.5: Current の null 化 ----------

        [Test]
        public void OnDestroy_WhenCurrentIsThis_SetsCurrentToNull()
        {
            // Req 12.5: Current == this のときのみ Current を null に戻す (タスク 3.2 既存挙動の継続検証)。
            var recorder = new MockDisposeRecorder();
            var info = new DisposableMockDisplayInfoProvider(recorder, "InfoProvider");
            var store = new DisposableMockSpoutSenderStore(recorder, "SenderStore");
            var assigner = new DisposableMockDisplayAssigner(recorder, "Assigner");
            var persist = new DisposableMockAssignmentStore(recorder, "AssignmentStore");

            DisposeChainTestableFacade.SetReturnValues(info, store, assigner, persist);

            _facadeGo = new GameObject(nameof(OnDestroy_WhenCurrentIsThis_SetsCurrentToNull));
            var facade = _facadeGo.AddComponent<DisposeChainTestableFacade>();
            InvokeAwake(facade);

            Assume.That(RuntimeDisplaySelector.Current, Is.SameAs(facade),
                "前提: Awake で Current にセットされている。");

            InvokeOnDestroy(facade);

            Assert.That(RuntimeDisplaySelector.Current, Is.Null,
                "Req 12.5: OnDestroy で Current == this のとき Current が null に戻る。");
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
            // EditMode では MonoBehaviour ライフサイクルが自動発火しないため、OnDestroy を private 経由で
            // 直接呼び出す (RuntimeDisplaySelectorCurrentTests と同方針)。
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
        /// 本テスト専用の <see cref="RuntimeDisplaySelector"/> 継承クラス。
        /// 4 ファクトリを override し、テスト側から差し替えたモック具象を返す。
        /// </summary>
        private sealed class DisposeChainTestableFacade : RuntimeDisplaySelector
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
