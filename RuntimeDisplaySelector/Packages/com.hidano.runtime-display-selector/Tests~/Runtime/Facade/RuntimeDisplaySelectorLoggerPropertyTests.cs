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
    /// entry-point-facade tasks.md タスク 6.4
    /// 「<c>Logger</c> プロパティによるログ差し替え経路の実装 (TDD)」の観測可能な完了条件を pin する
    /// EditMode テスト (Req 6.6 / 9.4 / 9.5 / 12.3)。
    /// </summary>
    /// <remarks>
    /// <para>
    /// 検証対象:
    /// <list type="bullet">
    /// <item><description>
    /// <c>Logger</c> プロパティ (<see cref="LogCallback"/>) の getter / setter が値を保持する。既定は <c>null</c>。
    /// </description></item>
    /// <item><description>
    /// <c>Logger == null</c> のときは <see cref="UnityEngine.Debug"/> にフォールバックする
    /// (Req 6.6 / 9.4 / 9.5 / 12.3, design.md L608 LogCallback Invariants)。
    /// フォールバック挙動は <see cref="LogAssert"/> で観測する。
    /// </description></item>
    /// <item><description>
    /// <c>Logger != null</c> のとき、InitialAssignments 適用 (camera == null → LogWarning /
    /// 個別例外 → LogError) / Restore 例外 (LogError) の 2 系統で <see cref="UnityEngine.Debug"/>
    /// ではなく差し込まれた <c>Logger</c> が呼ばれる。
    /// </description></item>
    /// </list>
    /// 多重配置検知 (Awake) における Logger 経路は、EditMode では <see cref="UnityEngine.Object.Destroy(UnityEngine.Object)"/>
    /// が許容されない (DestroyImmediate のみ可) ため PlayMode テスト
    /// (<see cref="Hidano.RuntimeDisplaySelector.Tests.Facade"/>.RuntimeDisplaySelectorLoggerDuplicateDetectionPlayModeTests)
    /// で検証する。
    /// Dispose チェーン (Req 12.3) の Logger 経路はタスク 7.1 で Dispose チェーンが実装された時点で
    /// 観測テストが追加される。本タスク段階では <c>EmitLog</c> ヘルパに集約された差し替え経路の存在
    /// を 2 系統で確認することで、タスク 7.1 で同経路を再利用する設計を担保する。
    /// </para>
    /// </remarks>
    [TestFixture]
    public sealed class RuntimeDisplaySelectorLoggerPropertyTests
    {
        private GameObject _facadeGo;
        private readonly List<GameObject> _extraGos = new List<GameObject>();

        [SetUp]
        public void SetUp()
        {
            LoggerFacade.ClearPendingConfig();
        }

        [TearDown]
        public void TearDown()
        {
            if (_facadeGo != null)
            {
                UnityEngine.Object.DestroyImmediate(_facadeGo);
                _facadeGo = null;
            }
            foreach (var go in _extraGos)
            {
                if (go != null)
                {
                    UnityEngine.Object.DestroyImmediate(go);
                }
            }
            _extraGos.Clear();
            LoggerFacade.ClearPendingConfig();
            ResetCurrentForSafety();
        }

        private static void ResetCurrentForSafety()
        {
            var prop = typeof(RuntimeDisplaySelector).GetProperty(
                "Current",
                BindingFlags.Public | BindingFlags.Static);
            prop?.GetSetMethod(nonPublic: true)?.Invoke(null, new object[] { null });
        }

        // ---------- Logger プロパティの基本契約 ----------

        [Test]
        public void Logger_Default_IsNull()
        {
            // 既定では Logger は null (UnityEngine.Debug にフォールバック; Req 6.6 / 9.5 / 12.3)。
            var facade = NewFacade();

            Assert.That(facade.Logger, Is.Null,
                "Req 6.6 / 9.5 / 12.3: Logger の既定値は null (UnityEngine.Debug フォールバック)。");
        }

        [Test]
        public void Logger_SetterAndGetter_RoundTrip()
        {
            var facade = NewFacade();
            var logger = new CapturingLogger();

            facade.Logger = logger.AsCallback();

            Assert.That(facade.Logger, Is.Not.Null,
                "Req 6.6 / 9.5 / 12.3: Logger setter で代入した値が getter から取得できる。");

            facade.Logger = null;
            Assert.That(facade.Logger, Is.Null,
                "Req 6.6 / 9.5 / 12.3: Logger に null を再代入できる (フォールバック復帰)。");
        }

        [Test]
        public void Logger_PropertyType_IsLogCallback()
        {
            // 公開シグネチャの型が LogCallback (design.md L465) であること。
            var prop = typeof(RuntimeDisplaySelector).GetProperty(
                "Logger",
                BindingFlags.Instance | BindingFlags.Public);
            Assert.That(prop, Is.Not.Null,
                "Req 6.6 / 9.5 / 12.3: Logger public プロパティが存在すること。");
            Assert.That(prop.PropertyType, Is.EqualTo(typeof(LogCallback)),
                "Req 6.6 / 9.5 / 12.3: Logger の型は LogCallback デリゲート (design.md L465)。");
            Assert.That(prop.GetGetMethod(), Is.Not.Null, "Logger は getter を持つ。");
            Assert.That(prop.GetSetMethod(), Is.Not.Null, "Logger は setter を持つ。");
        }

        // ---------- InitialAssignments 適用での Logger 経路 (Req 9.4 / 9.5) ----------

        [Test]
        public void Apply_NullCameraEntry_LogsWarningViaInjectedLogger_NotUnityDebug()
        {
            // Req 9.4 + Logger 経路: camera == null の要素はスキップ + LogWarning が CapturingLogger に届く。
            var assigner = new MockDisplayAssigner();
            ConfigureMocks(assigner);

            var facade = NewFacade();
            var capturing = new CapturingLogger();
            facade.Logger = capturing.AsCallback();
            facade.InitialAssignments = new List<InitialAssignmentEntry>
            {
                new InitialAssignmentEntry { camera = null, displayIndex = 7, useViewportRect = false },
            };
            InvokeAwake(facade);

            InvokeApplyInitialAssignments(facade);

            Assert.That(capturing.PendingCount, Is.EqualTo(1),
                "Req 9.4 + Logger 経路: camera == null は Logger に 1 件の警告として届く。");
            var entry = capturing.DequeueNext();
            Assert.That(entry.Level, Is.EqualTo(LogLevel.Warning),
                "Req 9.4 + Logger 経路: 通知レベルは Warning。");
            Assert.That(entry.Message, Does.Contain("7"),
                "Req 9.4 + Logger 経路: メッセージには対象 displayIndex が含まれる。");

            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void Apply_AssignCameraException_LogsErrorViaInjectedLogger_NotUnityDebug()
        {
            // Req 9.5 + Logger 経路: 個別 AssignCamera 例外は catch + LogError が CapturingLogger に届く。
            var assigner = new MockDisplayAssigner();
            ConfigureMocks(assigner);

            var camFail = NewCamera("CamLoggerFail");
            assigner.AssignCameraExceptionFactory = (cam, idx, vr) =>
                idx == 5 ? new InvalidOperationException("simulated assign failure for logger") : null;

            var facade = NewFacade();
            var capturing = new CapturingLogger();
            facade.Logger = capturing.AsCallback();
            facade.InitialAssignments = new List<InitialAssignmentEntry>
            {
                new InitialAssignmentEntry { camera = camFail, displayIndex = 5 },
            };
            InvokeAwake(facade);

            InvokeApplyInitialAssignments(facade);

            Assert.That(capturing.PendingCount, Is.EqualTo(1),
                "Req 9.5 + Logger 経路: 個別 AssignCamera 例外は Logger に 1 件のエラーとして届く。");
            var entry = capturing.DequeueNext();
            Assert.That(entry.Level, Is.EqualTo(LogLevel.Error),
                "Req 9.5 + Logger 経路: 通知レベルは Error。");
            Assert.That(entry.Message, Does.Contain("simulated assign failure for logger"),
                "Req 9.5 + Logger 経路: メッセージには下位層例外メッセージが含まれる。");

            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void Apply_NullCameraEntry_FallsBackToUnityDebug_WhenLoggerIsNull()
        {
            // Req 9.4 + フォールバック契約: Logger == null のときは UnityEngine.Debug.LogWarning へフォールバック。
            var assigner = new MockDisplayAssigner();
            ConfigureMocks(assigner);

            var facade = NewFacade();
            facade.Logger = null;
            facade.InitialAssignments = new List<InitialAssignmentEntry>
            {
                new InitialAssignmentEntry { camera = null, displayIndex = 3, useViewportRect = false },
            };
            InvokeAwake(facade);

            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex(@"displayIndex.*3"));
            InvokeApplyInitialAssignments(facade);
        }

        // ---------- Restore 例外での Logger 経路 (Req 6.6) ----------

        [Test]
        public void Restore_Throws_OnAfterAwake_LogsErrorViaInjectedLogger_NotUnityDebug()
        {
            // Req 6.6 + Logger 経路: AfterAwake 経路で Restore 例外が捕捉され Logger にエラーが届く。
            var assignmentStore = new MockAssignmentStore();
            assignmentStore.RestoreExceptionFactory = _ =>
                new InvalidOperationException("simulated restore failure for logger");
            ConfigureMocks(new MockDisplayAssigner(), assignmentStore);

            var facade = NewFacade();
            var capturing = new CapturingLogger();
            facade.Logger = capturing.AsCallback();
            facade.AutoRestoreTiming = AutoRestoreTiming.AfterAwake;

            Assert.DoesNotThrow(() => InvokeAwake(facade),
                "Req 6.6: Restore 例外は Awake 経路で catch されて Awake は中断しない。");

            Assert.That(capturing.PendingCount, Is.EqualTo(1),
                "Req 6.6 + Logger 経路: Restore 例外は Logger に 1 件のエラーとして届く。");
            var entry = capturing.DequeueNext();
            Assert.That(entry.Level, Is.EqualTo(LogLevel.Error),
                "Req 6.6 + Logger 経路: 通知レベルは Error。");
            Assert.That(entry.Message, Does.Contain("simulated restore failure for logger"),
                "Req 6.6 + Logger 経路: メッセージには下位層例外詳細が含まれる。");

            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void Restore_Throws_FallsBackToUnityDebug_WhenLoggerIsNull()
        {
            // Req 6.6 + フォールバック契約: Logger == null のときは UnityEngine.Debug.LogError へフォールバック。
            var assignmentStore = new MockAssignmentStore();
            assignmentStore.RestoreExceptionFactory = _ =>
                new InvalidOperationException("simulated restore failure fallback");
            ConfigureMocks(new MockDisplayAssigner(), assignmentStore);

            var facade = NewFacade();
            facade.Logger = null;
            facade.AutoRestoreTiming = AutoRestoreTiming.AfterAwake;

            LogAssert.Expect(LogType.Error,
                new System.Text.RegularExpressions.Regex("simulated restore failure fallback"));

            Assert.DoesNotThrow(() => InvokeAwake(facade),
                "Req 6.6: Restore 例外は Awake 経路で catch されて Awake は中断しない (フォールバック側でも同じ)。");
        }

        // ---------- helpers ----------

        private LoggerFacade NewFacade()
        {
            if (_facadeGo == null)
            {
                _facadeGo = new GameObject(nameof(RuntimeDisplaySelectorLoggerPropertyTests));
            }
            return _facadeGo.AddComponent<LoggerFacade>();
        }

        private Camera NewCamera(string name)
        {
            var go = new GameObject(name);
            _extraGos.Add(go);
            return go.AddComponent<Camera>();
        }

        private static void ConfigureMocks(MockDisplayAssigner assigner)
        {
            ConfigureMocks(assigner, new MockAssignmentStore());
        }

        private static void ConfigureMocks(MockDisplayAssigner assigner, MockAssignmentStore assignmentStore)
        {
            LoggerFacade.SetReturnValues(
                new MockDisplayInfoProvider(),
                new MockSpoutSenderStore(),
                assigner,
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

        private static void InvokeApplyInitialAssignments(RuntimeDisplaySelector facade)
        {
            var apply = typeof(RuntimeDisplaySelector).GetMethod(
                "ApplyInitialAssignments",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assume.That(apply, Is.Not.Null,
                "RuntimeDisplaySelector.ApplyInitialAssignments (private) が見つからない場合、本テストはセットアップ不能。");
            try
            {
                apply.Invoke(facade, null);
            }
            catch (TargetInvocationException tie) when (tie.InnerException != null)
            {
                throw tie.InnerException;
            }
        }

        /// <summary>
        /// 本テスト専用の <see cref="RuntimeDisplaySelector"/> 継承クラス。4 ファクトリを override し、
        /// テスト側から差し替えたモック具象を返す。
        /// </summary>
        private sealed class LoggerFacade : RuntimeDisplaySelector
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
