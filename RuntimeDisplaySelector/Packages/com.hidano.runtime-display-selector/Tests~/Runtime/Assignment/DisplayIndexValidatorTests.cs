using System;
using System.Collections.Generic;
using NUnit.Framework;
using Hidano.RuntimeDisplaySelector.Assignment.Tests.Support;

namespace Hidano.RuntimeDisplaySelector.Assignment.Tests
{
    /// <summary>
    /// 論理ディスプレイ番号の有効性検証ロジック (タスク 4.2) を担う
    /// <see cref="DisplayIndexValidator"/> の internal 契約を検証する EditMode テスト。
    /// アサイン API 呼び出し毎に <see cref="IDisplayInfoProvider.GetDisplays"/> を呼んで
    /// <see cref="DisplayInfo.Index"/> 集合に基づき検査する経路 (Req 5.1 / 5.2 / 5.5)、
    /// 無効番号で <see cref="InvalidDisplayIndexException"/> が指定値・有効集合付きで
    /// 投げられる経路 (Req 5.3 / 5.4 / 10.2)、および
    /// <see cref="IDisplayInfoProvider"/> 由来例外がそのまま再伝播し内部状態を変更しない経路
    /// (Req 5.6 / 10.6 / 10.7) の 3 シナリオを網羅する。
    /// </summary>
    public sealed class DisplayIndexValidatorTests
    {
        // -------------------------------------------------------------------
        // 正常系: 有効番号 (Req 5.1 / 5.2 / 5.5)
        // -------------------------------------------------------------------

        [Test]
        public void Validate_WithIndexInProviderEnumeration_ReturnsDisplaysAndCallsProviderOnce()
        {
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1, 2 });

            var displays = DisplayIndexValidator.Validate(provider, 1, "displayIndex");

            Assert.That(displays, Is.Not.Null);
            Assert.That(displays.Count, Is.EqualTo(3));
            Assert.That(provider.GetDisplaysCallCount, Is.EqualTo(1));
        }

        [Test]
        public void Validate_WithIndexInProviderEnumeration_DoesNotInvokeProviderMoreThanOnce()
        {
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1 });

            DisplayIndexValidator.Validate(provider, 0, "displayIndex");

            // 単一呼び出し内部でローカル保持 / 呼び出し間キャッシュなしを観測する (Req 5.5)
            Assert.That(provider.GetDisplaysCallCount, Is.EqualTo(1));

            DisplayIndexValidator.Validate(provider, 1, "displayIndex");

            Assert.That(provider.GetDisplaysCallCount, Is.EqualTo(2));
        }

        // -------------------------------------------------------------------
        // 失敗系: 無効番号 (Req 5.3 / 5.4 / 10.2)
        // -------------------------------------------------------------------

        [Test]
        public void Validate_WithIndexNotInEnumeration_ThrowsInvalidDisplayIndexExceptionWithSpecifiedAndValidIndexes()
        {
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1, 2 });

            var ex = Assert.Throws<InvalidDisplayIndexException>(
                () => DisplayIndexValidator.Validate(provider, 3, "displayIndex"));

            Assert.That(ex.SpecifiedIndex, Is.EqualTo(3));
            Assert.That(ex.ValidIndexes, Is.EquivalentTo(new[] { 0, 1, 2 }));
            Assert.That(ex.ParamName, Is.EqualTo("displayIndex"));
            Assert.That(ex.Message, Does.Contain("3"));
            Assert.That(ex.Message, Does.Contain("[0, 1, 2]"));
        }

        [Test]
        public void Validate_WithNegativeIndex_ThrowsInvalidDisplayIndexException()
        {
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1, 2 });

            var ex = Assert.Throws<InvalidDisplayIndexException>(
                () => DisplayIndexValidator.Validate(provider, -1, "displayIndex"));

            Assert.That(ex.SpecifiedIndex, Is.EqualTo(-1));
            Assert.That(ex.ValidIndexes, Is.EquivalentTo(new[] { 0, 1, 2 }));
        }

        [Test]
        public void Validate_WithEmptyEnumeration_ThrowsInvalidDisplayIndexExceptionWithEmptyValidIndexes()
        {
            var provider = new InMemoryDisplayInfoProvider();

            var ex = Assert.Throws<InvalidDisplayIndexException>(
                () => DisplayIndexValidator.Validate(provider, 0, "displayIndex"));

            Assert.That(ex.SpecifiedIndex, Is.EqualTo(0));
            Assert.That(ex.ValidIndexes, Is.Empty);
            Assert.That(ex.Message, Does.Contain("[]"));
        }

        // -------------------------------------------------------------------
        // 失敗系: Provider 例外の再伝播 (Req 5.6 / 10.6 / 10.7)
        // -------------------------------------------------------------------

        [Test]
        public void Validate_WhenProviderThrows_RePropagatesExceptionUnchanged()
        {
            var thrown = new InvalidOperationException("provider boom");
            var provider = new ThrowingDisplayInfoProvider(thrown);

            var caught = Assert.Throws<InvalidOperationException>(
                () => DisplayIndexValidator.Validate(provider, 0, "displayIndex"));

            // ラップせずに同一インスタンスをそのまま再伝播する
            Assert.That(caught, Is.SameAs(thrown));
        }

        [Test]
        public void Validate_WhenProviderThrowsCustomException_DoesNotWrapWithInvalidDisplayIndexException()
        {
            var thrown = new ApplicationException("provider failure");
            var provider = new ThrowingDisplayInfoProvider(thrown);

            // InvalidDisplayIndexException でラップされてはならない
            Assert.Throws<ApplicationException>(
                () => DisplayIndexValidator.Validate(provider, 99, "displayIndex"));
        }

        // -------------------------------------------------------------------
        // 引数検証
        // -------------------------------------------------------------------

        [Test]
        public void Validate_WithNullProvider_ThrowsArgumentNullException()
        {
            Assert.Throws<ArgumentNullException>(
                () => DisplayIndexValidator.Validate(null, 0, "displayIndex"));
        }

        // -------------------------------------------------------------------
        // 補助スタブ: 例外モード専用 IDisplayInfoProvider
        // -------------------------------------------------------------------

        private sealed class ThrowingDisplayInfoProvider : IDisplayInfoProvider
        {
            private readonly Exception _exception;

            public ThrowingDisplayInfoProvider(Exception exception)
            {
                _exception = exception;
            }

            public IReadOnlyList<DisplayInfo> GetDisplays()
            {
                throw _exception;
            }
        }
    }
}
