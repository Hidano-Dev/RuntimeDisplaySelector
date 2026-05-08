using System;
using System.Collections.Generic;
using NUnit.Framework;
using Hidano.RuntimeDisplaySelector.Editor;
using Hidano.RuntimeDisplaySelector.Tests.Facade.Mocks;

namespace Hidano.RuntimeDisplaySelector.Tests.Facade
{
    /// <summary>
    /// entry-point-facade tasks.md タスク 9.2
    /// 「Edit / Play モード切替によるディスプレイ列挙表示 (TDD)」の観測可能な完了条件を pin する。
    /// </summary>
    /// <remarks>
    /// <para>
    /// 検証は <see cref="RuntimeDisplaySelectorEditor"/> が公開する <c>internal</c> ヘルパ
    /// (<see cref="RuntimeDisplaySelectorEditor.FetchDisplaysFromEditMode"/> /
    /// <see cref="RuntimeDisplaySelectorEditor.FetchDisplaysFromCurrent"/> /
    /// <see cref="RuntimeDisplaySelectorEditor.FormatDisplayLine"/> /
    /// <see cref="RuntimeDisplaySelectorEditor.NoDisplaysMessage"/>) に対して行う。IMGUI の描画自体は
    /// EditMode 自動テストで検証困難なため、UI に表示される文字列とデータ取得・Dispose ロジックを
    /// 純関数的なヘルパに切り出して検証する設計とする。
    /// </para>
    /// <list type="bullet">
    /// <item><description>
    /// <b>Req 8.2</b>: Edit Mode は <c>CreateDisplayInfoProvider()</c> 相当 (具象の直接 <c>new</c>) で
    /// 一時 <c>IDisplayInfoProvider</c> を取得し列挙する。
    /// </description></item>
    /// <item><description>
    /// <b>Req 8.3</b>: Play Mode は <c>RuntimeDisplaySelector.Current?.DisplayInfoProvider</c> から列挙する。
    /// </description></item>
    /// <item><description>
    /// <b>Req 8.4</b>: 列挙結果は読み取り専用表示。論理ディスプレイ番号 / 名称 / 解像度を含む文字列を生成する。
    /// </description></item>
    /// <item><description>
    /// <b>タスク 9.2 観測条件</b>: 取得した <c>IDisplayInfoProvider</c> は <c>using</c> 相当 (動的
    /// <c>is IDisposable</c> 判定 + Dispose) でリソース解放され、空配列の場合は「ディスプレイ未検出」
    /// メッセージが提示される。
    /// </description></item>
    /// </list>
    /// </remarks>
    [TestFixture]
    public sealed class RuntimeDisplaySelectorEditorDisplayListTests
    {
        // -----------------------------------------------------------------
        // Req 8.4 / タスク 9.2: 「ディスプレイ未検出」メッセージ定数
        // -----------------------------------------------------------------

        [Test]
        public void NoDisplaysMessage_IsLocalizedJapaneseConstant()
        {
            // Req 8.4 / タスク 9.2: 空列挙時に Inspector 上へ提示される文言を pin する。
            // 翻訳・メッセージ変更を伴うリファクタを誤って通さないため、文字列値を厳密に固定する。
            Assert.That(RuntimeDisplaySelectorEditor.NoDisplaysMessage,
                Is.EqualTo("ディスプレイ未検出"),
                "タスク 9.2: 空配列のときに Inspector に表示される文字列は 「ディスプレイ未検出」 である必要がある。");
        }

        // -----------------------------------------------------------------
        // Req 8.4: 表示行フォーマット (論理番号 / 名称 / 解像度)
        // -----------------------------------------------------------------

        [Test]
        public void FormatDisplayLine_IncludesIndex_Name_AndResolution()
        {
            // Req 8.4: 「論理ディスプレイ番号 / ディスプレイ名 / 解像度」の 3 情報を 1 行表示する。
            var info = new DisplayInfo(index: 2, name: "Acer XB281HK", width: 3840, height: 2160);

            var line = RuntimeDisplaySelectorEditor.FormatDisplayLine(info);

            Assert.That(line, Does.Contain("2"),
                "Req 8.4: 出力には論理ディスプレイ番号 (Index) を含むこと。");
            Assert.That(line, Does.Contain("Acer XB281HK"),
                "Req 8.4: 出力にはディスプレイ名 (Name) を含むこと。");
            Assert.That(line, Does.Contain("3840"),
                "Req 8.4: 出力には幅 (Width) を含むこと。");
            Assert.That(line, Does.Contain("2160"),
                "Req 8.4: 出力には高さ (Height) を含むこと。");
        }

        [Test]
        public void FormatDisplayLine_HandlesEmptyDisplayName()
        {
            // DisplayInfo は name が null のとき空文字に正規化されるため、書式化が例外を投げないことを確認。
            var info = new DisplayInfo(index: 0, name: null, width: 1920, height: 1080);

            string line = null;
            Assert.DoesNotThrow(() => line = RuntimeDisplaySelectorEditor.FormatDisplayLine(info));
            Assert.That(line, Does.Contain("0"));
            Assert.That(line, Does.Contain("1920"));
            Assert.That(line, Does.Contain("1080"));
        }

        // -----------------------------------------------------------------
        // Req 8.2 / タスク 9.2: Edit Mode は一時 provider から列挙し using 相当で Dispose
        // -----------------------------------------------------------------

        [Test]
        public void FetchDisplaysFromEditMode_ReturnsConfiguredDisplays_FromTemporaryProvider()
        {
            // Req 8.2: ファクトリ経由で生成した一時 IDisplayInfoProvider から列挙結果を取得する。
            var provider = new MockDisplayInfoProvider();
            provider.ConfigureDisplays(new[]
            {
                new DisplayInfo(0, "Primary", 1920, 1080),
                new DisplayInfo(1, "Secondary", 2560, 1440),
            });

            IReadOnlyList<DisplayInfo> displays =
                RuntimeDisplaySelectorEditor.FetchDisplaysFromEditMode(() => provider);

            Assert.That(displays, Is.Not.Null,
                "Req 8.2: 列挙結果は null ではなく空配列以上を返すこと。");
            Assert.That(displays.Count, Is.EqualTo(2));
            Assert.That(displays[0].Index, Is.EqualTo(0));
            Assert.That(displays[0].Name, Is.EqualTo("Primary"));
            Assert.That(displays[1].Index, Is.EqualTo(1));
            Assert.That(displays[1].Width, Is.EqualTo(2560));
        }

        [Test]
        public void FetchDisplaysFromEditMode_DisposesProvider_WhenIDisposable()
        {
            // タスク 9.2: 「`using` で Dispose する」契約を pin する。
            // 一時 provider が IDisposable を実装する場合は使用後に Dispose されることを観測する。
            var recorder = new MockDisposeRecorder();
            var provider = new DisposableMockDisplayInfoProvider(recorder, label: "EditModeProvider");
            provider.ConfigureDisplays(new[] { new DisplayInfo(0, "Primary", 1920, 1080) });

            RuntimeDisplaySelectorEditor.FetchDisplaysFromEditMode(() => provider);

            Assert.That(provider.DisposeCalled, Is.True,
                "タスク 9.2: 一時 IDisplayInfoProvider が IDisposable の場合は使用後に Dispose を呼ぶこと。");
            Assert.That(recorder.Entries.Count, Is.EqualTo(1));
            Assert.That(recorder.Entries[0], Is.EqualTo("EditModeProvider"));
        }

        [Test]
        public void FetchDisplaysFromEditMode_DoesNotThrow_WhenProviderIsNotDisposable()
        {
            // Win32DisplayInfoProvider は IDisposable を実装しないため、
            // 一時 provider が IDisposable でないケースでも Dispose 動的判定が安全に no-op となること。
            var provider = new MockDisplayInfoProvider();

            Assert.DoesNotThrow(() =>
                RuntimeDisplaySelectorEditor.FetchDisplaysFromEditMode(() => provider));
        }

        [Test]
        public void FetchDisplaysFromEditMode_DisposesProvider_EvenWhenGetDisplaysThrows()
        {
            // タスク 9.2: 例外発生時にも `using` 相当でリソースが解放されること (try/finally)。
            // 例外の catch 自体はタスク 9.3 のスコープのため、本テストでは伝播 + Dispose の両立のみを確認する。
            var recorder = new MockDisposeRecorder();
            var provider = new DisposableMockDisplayInfoProvider(recorder, label: "EditModeProvider");
            provider.ConfigureGetDisplaysException(() => new InvalidOperationException("boom"));

            Assert.Throws<InvalidOperationException>(() =>
                RuntimeDisplaySelectorEditor.FetchDisplaysFromEditMode(() => provider));

            Assert.That(provider.DisposeCalled, Is.True,
                "タスク 9.2: GetDisplays で例外が発生しても finally 経路で Dispose されること。");
        }

        [Test]
        public void FetchDisplaysFromEditMode_ReturnsEmpty_WhenFactoryProducesNull()
        {
            // 防御的契約: ファクトリが null を返す場合でも空配列を返し、null 参照例外を発生させない。
            var displays = RuntimeDisplaySelectorEditor.FetchDisplaysFromEditMode(() => null);

            Assert.That(displays, Is.Not.Null);
            Assert.That(displays.Count, Is.EqualTo(0));
        }

        [Test]
        public void FetchDisplaysFromEditMode_ThrowsWhenFactoryIsNull()
        {
            // ファクトリ自体が null の場合は契約違反として ArgumentNullException を投げる。
            Assert.Throws<ArgumentNullException>(() =>
                RuntimeDisplaySelectorEditor.FetchDisplaysFromEditMode(null));
        }

        // -----------------------------------------------------------------
        // Req 8.3: Play Mode は Current.DisplayInfoProvider から列挙する
        // -----------------------------------------------------------------

        [Test]
        public void FetchDisplaysFromCurrent_ReturnsEmpty_WhenCurrentIsNull()
        {
            // Req 8.3: Play Mode で Current が未設定の場合、列挙結果は null ではなく空配列を返し、
            // 「ディスプレイ未検出」メッセージ表示経路へ無例外で遷移する。
            var displays = RuntimeDisplaySelectorEditor.FetchDisplaysFromCurrent(null);

            Assert.That(displays, Is.Not.Null);
            Assert.That(displays.Count, Is.EqualTo(0));
        }
    }
}
