using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Hidano.RuntimeDisplaySelector.Editor;
using Hidano.RuntimeDisplaySelector.Tests.Facade.Mocks;

namespace Hidano.RuntimeDisplaySelector.Tests.Facade
{
    /// <summary>
    /// entry-point-facade tasks.md タスク 9.3
    /// 「CustomEditor 例外 catch と UI 表示 (TDD)」の観測可能な完了条件を pin する
    /// (Req 8.5 / Req 8.6)。
    /// </summary>
    /// <remarks>
    /// <para>
    /// 検査対象は <see cref="RuntimeDisplaySelectorEditor"/> が公開する <c>internal</c> ヘルパ:
    /// <list type="bullet">
    /// <item><description>
    /// <see cref="RuntimeDisplaySelectorEditor.DisplayListErrorPrefix"/>: HelpBox に表示する
    /// 「ディスプレイ一覧を取得できませんでした」プレフィクス文字列定数 (Req 8.5)。
    /// </description></item>
    /// <item><description>
    /// <see cref="RuntimeDisplaySelectorEditor.FormatErrorMessage"/>: 例外メッセージを上記
    /// プレフィクス付き UI 文言へ整形する純関数 (Req 8.5)。
    /// </description></item>
    /// <item><description>
    /// <see cref="RuntimeDisplaySelectorEditor.TryFetchDisplaysFromEditMode"/> /
    /// <see cref="RuntimeDisplaySelectorEditor.TryFetchDisplaysFromCurrent"/>: 例外を catch して
    /// <see cref="RuntimeDisplaySelectorEditor.DisplayListFetchResult"/> へ集約し、Editor UI スレッドへ
    /// 例外を伝播させない取得経路 (Req 8.5)。
    /// </description></item>
    /// </list>
    /// </para>
    /// <para>
    /// IMGUI の <c>EditorGUILayout.HelpBox</c> 描画自体は EditMode 自動テストで観測困難なため、
    /// HelpBox に表示する文字列とフェッチ結果集約構造体を純関数化したヘルパに切り出して検証する設計とする。
    /// </para>
    /// </remarks>
    [TestFixture]
    public sealed class RuntimeDisplaySelectorEditorExceptionHandlingTests
    {
        private GameObject _facadeGo;

        [SetUp]
        public void SetUp()
        {
            EquivalenceFacade.ClearPendingConfig();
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
            EquivalenceFacade.ClearPendingConfig();
            ResetCurrentForSafety();
        }

        // -----------------------------------------------------------------
        // Req 8.5: HelpBox 表示文字列 (定数 / 整形)
        // -----------------------------------------------------------------

        [Test]
        public void DisplayListErrorPrefix_IsLocalizedJapaneseConstant()
        {
            // Req 8.5: HelpBox に提示する固定プレフィクスを pin する。
            Assert.That(RuntimeDisplaySelectorEditor.DisplayListErrorPrefix,
                Is.EqualTo("ディスプレイ一覧を取得できませんでした"),
                "Req 8.5: 例外時に Inspector へ提示するメッセージのプレフィクスは " +
                "「ディスプレイ一覧を取得できませんでした」 である必要がある。");
        }

        [Test]
        public void FormatErrorMessage_IncludesPrefixAndExceptionMessage()
        {
            // Req 8.5 例: "ディスプレイ一覧を取得できませんでした: {例外メッセージ}"
            var ex = new InvalidOperationException("Win32 EnumDisplayMonitors failed");

            var message = RuntimeDisplaySelectorEditor.FormatErrorMessage(ex);

            Assert.That(message, Does.StartWith(RuntimeDisplaySelectorEditor.DisplayListErrorPrefix),
                "Req 8.5: 整形メッセージは固定プレフィクスから始まること。");
            Assert.That(message, Does.Contain("Win32 EnumDisplayMonitors failed"),
                "Req 8.5: 整形メッセージには例外メッセージを含めること。");
            Assert.That(message, Does.Contain(":"),
                "Req 8.5: プレフィクスと例外メッセージはコロンで区切ること。");
        }

        [Test]
        public void FormatErrorMessage_HandlesNullException_WithoutThrow()
        {
            // 防御的契約: 万一 null が渡されても例外で UI 描画を中断しない。
            string message = null;
            Assert.DoesNotThrow(() => message = RuntimeDisplaySelectorEditor.FormatErrorMessage(null));
            Assert.That(message, Is.Not.Null);
            Assert.That(message, Does.Contain(RuntimeDisplaySelectorEditor.DisplayListErrorPrefix));
        }

        // -----------------------------------------------------------------
        // Req 8.5: TryFetchDisplaysFromEditMode は例外を catch し HelpBox メッセージへ集約
        // -----------------------------------------------------------------

        [Test]
        public void TryFetchDisplaysFromEditMode_ReturnsDisplays_OnSuccessPath()
        {
            // 正常系: 例外発生なしの場合は Displays が設定され HasError == false となる。
            var provider = new MockDisplayInfoProvider();
            provider.ConfigureDisplays(new[]
            {
                new DisplayInfo(0, "Primary", 1920, 1080),
                new DisplayInfo(1, "Secondary", 2560, 1440),
            });

            var result = RuntimeDisplaySelectorEditor.TryFetchDisplaysFromEditMode(() => provider);

            Assert.That(result.HasError, Is.False,
                "正常系では HasError は false となること。");
            Assert.That(result.ErrorMessage, Is.Null);
            Assert.That(result.Displays, Is.Not.Null);
            Assert.That(result.Displays.Count, Is.EqualTo(2));
        }

        [Test]
        public void TryFetchDisplaysFromEditMode_CatchesException_AndReturnsErrorMessage()
        {
            // Req 8.5: 下位層 IDisplayInfoProvider.GetDisplays が例外を伝播させた場合、
            // CustomEditor は catch して HelpBox 用メッセージに整形すること。
            // Editor UI スレッドへ例外を伝播させてはならない。
            var provider = new MockDisplayInfoProvider();
            provider.ConfigureGetDisplaysException(() => new InvalidOperationException("provider boom"));

            RuntimeDisplaySelectorEditor.DisplayListFetchResult result = default;
            Assert.DoesNotThrow(() =>
                result = RuntimeDisplaySelectorEditor.TryFetchDisplaysFromEditMode(() => provider),
                "Req 8.5: 例外は Editor UI スレッドへ伝播してはならない (CustomEditor 内で catch)。");

            Assert.That(result.HasError, Is.True,
                "Req 8.5: 例外発生時は HasError == true で UI 描画分岐を切り替える契約。");
            Assert.That(result.ErrorMessage, Is.Not.Null);
            Assert.That(result.ErrorMessage,
                Does.StartWith(RuntimeDisplaySelectorEditor.DisplayListErrorPrefix),
                "Req 8.5: ErrorMessage は固定プレフィクスから始まること。");
            Assert.That(result.ErrorMessage, Does.Contain("provider boom"),
                "Req 8.5: ErrorMessage には下位層例外メッセージを含めること。");
        }

        [Test]
        public void TryFetchDisplaysFromEditMode_DisposesProvider_EvenWhenExceptionCaught()
        {
            // タスク 9.3: 例外を catch しても、一時 IDisplayInfoProvider の Dispose は確実に走ること
            // (タスク 9.2 の try/finally による using 相当の解放契約を 9.3 でも維持する)。
            var recorder = new MockDisposeRecorder();
            var provider = new DisposableMockDisplayInfoProvider(recorder, label: "EditModeProvider");
            provider.ConfigureGetDisplaysException(() => new InvalidOperationException("boom"));

            var result = RuntimeDisplaySelectorEditor.TryFetchDisplaysFromEditMode(() => provider);

            Assert.That(result.HasError, Is.True);
            Assert.That(provider.DisposeCalled, Is.True,
                "タスク 9.3: 例外を catch した経路でも一時 provider は Dispose されること。");
            Assert.That(recorder.Entries.Count, Is.EqualTo(1));
            Assert.That(recorder.Entries[0], Is.EqualTo("EditModeProvider"));
        }

        [Test]
        public void TryFetchDisplaysFromEditMode_NullFactory_ReturnsErrorResult_WithoutThrow()
        {
            // 防御的契約: ファクトリ自体が null でも UI 描画を中断しない。
            // 既存の throwing 版 (FetchDisplaysFromEditMode) は ArgumentNullException を伝播するが、
            // Try 版は Editor UI スレッドへ例外を伝播させない (Req 8.5 と整合)。
            RuntimeDisplaySelectorEditor.DisplayListFetchResult result = default;
            Assert.DoesNotThrow(() =>
                result = RuntimeDisplaySelectorEditor.TryFetchDisplaysFromEditMode(null));

            Assert.That(result.HasError, Is.True,
                "Req 8.5: factory == null でも catch して HelpBox 用メッセージに集約すること。");
            Assert.That(result.ErrorMessage, Is.Not.Null);
        }

        // -----------------------------------------------------------------
        // Req 8.5: TryFetchDisplaysFromCurrent は例外を catch して HelpBox メッセージへ集約
        // -----------------------------------------------------------------

        [Test]
        public void TryFetchDisplaysFromCurrent_ReturnsEmpty_WhenCurrentIsNull()
        {
            // current == null は「未配置」状態であり「ディスプレイ未検出」フォールバック経路へ進む。
            // HasError == false (例外でない) で空配列を返す契約。
            var result = RuntimeDisplaySelectorEditor.TryFetchDisplaysFromCurrent(null);

            Assert.That(result.HasError, Is.False);
            Assert.That(result.Displays, Is.Not.Null);
            Assert.That(result.Displays.Count, Is.EqualTo(0));
        }

        // -----------------------------------------------------------------
        // Req 8.6: GetDisplays() 公開 API は Inspector 表示と同じ列挙結果を返す
        // -----------------------------------------------------------------

        [Test]
        public void GetDisplays_PublicApi_ReturnsSameEnumeration_AsInspectorFetchPath()
        {
            // Req 8.6: 「ディスプレイ表示部分」と「実行時 GetDisplays()」が同じ列挙結果を参照すること。
            // 構築方法: 4 ファクトリを override したテスト用 Facade を Awake させ、
            //   - facade.GetDisplays()       (Req 7.6 公開 API)
            //   - TryFetchDisplaysFromCurrent(facade).Displays  (Inspector Play Mode 経路)
            // が同じ列挙内容を返すことを観測する。
            var info = new MockDisplayInfoProvider();
            var configured = new[]
            {
                new DisplayInfo(0, "Display A", 1920, 1080),
                new DisplayInfo(1, "Display B", 2560, 1440),
                new DisplayInfo(2, "Display C", 3840, 2160),
            };
            info.ConfigureDisplays(configured);
            EquivalenceFacade.SetReturnValues(
                info,
                new MockSpoutSenderStore(),
                new MockDisplayAssigner(),
                new MockAssignmentStore());

            var facade = NewFacade();
            InvokeAwake(facade);

            var apiList = facade.GetDisplays();
            var inspectorResult = RuntimeDisplaySelectorEditor.TryFetchDisplaysFromCurrent(facade);

            Assert.That(inspectorResult.HasError, Is.False,
                "正常系では Inspector 取得経路もエラーなく列挙すること。");
            Assert.That(inspectorResult.Displays, Is.Not.Null);
            Assert.That(inspectorResult.Displays.Count, Is.EqualTo(apiList.Count),
                "Req 8.6: 公開 API と Inspector 取得経路の列挙件数は一致すること。");

            for (var i = 0; i < apiList.Count; i++)
            {
                Assert.That(inspectorResult.Displays[i].Index, Is.EqualTo(apiList[i].Index));
                Assert.That(inspectorResult.Displays[i].Name, Is.EqualTo(apiList[i].Name));
                Assert.That(inspectorResult.Displays[i].Width, Is.EqualTo(apiList[i].Width));
                Assert.That(inspectorResult.Displays[i].Height, Is.EqualTo(apiList[i].Height));
            }
        }

        // -----------------------------------------------------------------
        // helpers
        // -----------------------------------------------------------------

        private EquivalenceFacade NewFacade()
        {
            _facadeGo = new GameObject(nameof(RuntimeDisplaySelectorEditorExceptionHandlingTests));
            return _facadeGo.AddComponent<EquivalenceFacade>();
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

        private static void ResetCurrentForSafety()
        {
            var prop = typeof(RuntimeDisplaySelector).GetProperty(
                "Current",
                BindingFlags.Public | BindingFlags.Static);
            prop?.GetSetMethod(nonPublic: true)?.Invoke(null, new object[] { null });
        }

        private sealed class EquivalenceFacade : RuntimeDisplaySelector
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
