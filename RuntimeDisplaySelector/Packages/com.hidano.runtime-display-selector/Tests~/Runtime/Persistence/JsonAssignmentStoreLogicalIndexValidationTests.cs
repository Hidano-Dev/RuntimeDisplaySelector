using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Hidano.RuntimeDisplaySelector.Persistence.Tests.Fakes;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Hidano.RuntimeDisplaySelector.Persistence.Tests
{
    /// <summary>
    /// assignment-persistence タスク 3.1: 論理ディスプレイ番号の有効性検証ヘルパー
    /// (<see cref="JsonAssignmentStore.BuildValidLogicalIndexSet"/> /
    /// <see cref="JsonAssignmentStore.TryValidateLogicalIndex"/>) の挙動を pin する EditMode テスト群。
    /// </summary>
    /// <remarks>
    /// <para>
    /// 観測対象は (a) <see cref="IDisplayInfoProvider.GetDisplays"/> が Restore 中に 1 回だけ呼ばれて
    /// <see cref="HashSet{T}"/> として O(1) ルックアップ可能な集合が構築されること (Req 8.1 / 8.4)、
    /// (b) 有効番号集合に含まれない <see cref="AssignmentRecord.DisplayIndex"/> に対して
    /// <see cref="LogType.Warning"/> が CameraPath / 無効番号 / 有効範囲を含めて 1 回出力されること
    /// (Req 8.3)、(c) 下位層 <see cref="IDisplayInfoProvider"/> 例外がヘルパーで隠蔽されず
    /// 呼び出し元へ再伝播すること (Req 8.5)。
    /// </para>
    /// <para>
    /// ヘルパーは <c>internal static</c> として公開され、
    /// <c>InternalsVisibleTo("Hidano.RuntimeDisplaySelector.Persistence.Tests")</c> 経由でのみ
    /// テストアセンブリから参照される。Restore ループ本体への組み込みはタスク 4.2 で行われる。
    /// </para>
    /// </remarks>
    public sealed class JsonAssignmentStoreLogicalIndexValidationTests
    {
        // -----------------------------------------------------------------
        // BuildValidLogicalIndexSet: 単一呼び出しで集合を構築する (Req 8.1 / 8.4)
        // -----------------------------------------------------------------

        [Test]
        public void BuildValidLogicalIndexSet_WithTwoDisplays_ReturnsExactSetAndCallsProviderOnce()
        {
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1 });

            var set = JsonAssignmentStore.BuildValidLogicalIndexSet(provider);

            Assert.That(provider.GetDisplaysCallCount, Is.EqualTo(1),
                "BuildValidLogicalIndexSet は GetDisplays() を 1 回だけ呼び出す (Req 8.4)。");
            Assert.That(set, Is.Not.Null,
                "戻り値は null ではない (Restore ループの fail-safe のため)。");
            Assert.That(set.Count, Is.EqualTo(2),
                "Provider が返した DisplayInfo の Index 数と一致する集合が構築される。");
            Assert.That(set.Contains(0), Is.True, "Index=0 が集合に含まれる。");
            Assert.That(set.Contains(1), Is.True, "Index=1 が集合に含まれる。");
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void BuildValidLogicalIndexSet_WithSparseIndexes_PreservesEachIndex()
        {
            var provider = new InMemoryDisplayInfoProvider();
            provider.Configure(new[]
            {
                new DisplayInfo(0, "A", 1920, 1080),
                new DisplayInfo(2, "C", 1920, 1080),
                new DisplayInfo(4, "E", 1920, 1080),
            });

            var set = JsonAssignmentStore.BuildValidLogicalIndexSet(provider);

            Assert.That(set, Is.EquivalentTo(new[] { 0, 2, 4 }),
                "Sparse な Index も 1 つずつそのまま集合に投入される (Req 8.1)。");
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void BuildValidLogicalIndexSet_WithEmptyProvider_ReturnsEmptySet()
        {
            var provider = new InMemoryDisplayInfoProvider();

            var set = JsonAssignmentStore.BuildValidLogicalIndexSet(provider);

            Assert.That(set, Is.Not.Null);
            Assert.That(set.Count, Is.EqualTo(0),
                "Provider が空の場合は空集合を返す (どの Index も無効になる、Req 8.3 の警告経路へ繋がる)。");
            LogAssert.NoUnexpectedReceived();
        }

        // -----------------------------------------------------------------
        // BuildValidLogicalIndexSet: 下位層例外を再伝播する (Req 8.5)
        // -----------------------------------------------------------------

        [Test]
        public void BuildValidLogicalIndexSet_WhenProviderThrows_PropagatesExceptionWithoutLogging()
        {
            var provider = new InMemoryDisplayInfoProvider(new[] { 0 });
            provider.ConfigureGetDisplaysException(
                () => new InvalidOperationException("provider failure for test"));

            var ex = Assert.Throws<InvalidOperationException>(
                () => JsonAssignmentStore.BuildValidLogicalIndexSet(provider),
                "IDisplayInfoProvider が伝播させた例外はヘルパーで catch されず再 throw される (Req 8.5)。");

            Assert.That(ex.Message, Is.EqualTo("provider failure for test"));
            LogAssert.NoUnexpectedReceived();
        }

        // -----------------------------------------------------------------
        // TryValidateLogicalIndex: 有効番号 → true / 副作用なし (Req 8.2)
        // -----------------------------------------------------------------

        [Test]
        public void TryValidateLogicalIndex_WhenIndexIsValid_ReturnsTrueWithoutLogging()
        {
            var validSet = new HashSet<int> { 0, 1 };

            var result = JsonAssignmentStore.TryValidateLogicalIndex(
                cameraPath: "Root/Camera",
                displayIndex: 1,
                validIndexSet: validSet);

            Assert.That(result, Is.True,
                "有効集合に含まれる DisplayIndex の検証は true を返す (Req 8.2)。");
            LogAssert.NoUnexpectedReceived();
        }

        // -----------------------------------------------------------------
        // TryValidateLogicalIndex: 無効番号 → false + 1 回の警告 (Req 8.3)
        // -----------------------------------------------------------------

        [Test]
        public void TryValidateLogicalIndex_WhenIndexIsInvalid_LogsWarningOnceAndReturnsFalse()
        {
            // 観測可能な完了条件: モック Provider が [0,1] を返す環境で
            // DisplayIndex=5 の Record をスキップし、警告ログが 1 回出ることを pin する。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1 });
            var validSet = JsonAssignmentStore.BuildValidLogicalIndexSet(provider);

            const string cameraPath = "Root/Group/Camera";
            const int invalidIndex = 5;

            // CameraPath / 無効番号 / 有効範囲のいずれも警告メッセージに含まれることを正規表現で pin。
            LogAssert.Expect(LogType.Warning, new Regex(
                Regex.Escape("[JsonAssignmentStore]") + ".*" +
                Regex.Escape("'" + cameraPath + "'") + ".*" +
                @"\b" + invalidIndex + @"\b" + ".*" +
                Regex.Escape("[0, 1]"),
                RegexOptions.Singleline));

            var result = JsonAssignmentStore.TryValidateLogicalIndex(
                cameraPath: cameraPath,
                displayIndex: invalidIndex,
                validIndexSet: validSet);

            Assert.That(result, Is.False,
                "有効集合に含まれない DisplayIndex は false を返す (Req 8.3)。");
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void TryValidateLogicalIndex_WhenValidSetIsEmpty_LogsEmptyRangeAndReturnsFalse()
        {
            var validSet = new HashSet<int>();

            LogAssert.Expect(LogType.Warning, new Regex(
                Regex.Escape("[JsonAssignmentStore]") + ".*" +
                Regex.Escape("'Root/Camera'") + ".*" +
                Regex.Escape("[]"),
                RegexOptions.Singleline));

            var result = JsonAssignmentStore.TryValidateLogicalIndex(
                cameraPath: "Root/Camera",
                displayIndex: 0,
                validIndexSet: validSet);

            Assert.That(result, Is.False,
                "有効集合が空であれば任意の DisplayIndex は無効として false を返す (Req 8.3)。");
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void TryValidateLogicalIndex_WithNullCameraPath_LogsWarningWithPlaceholderAndReturnsFalse()
        {
            // Restore 側でレコードの CameraPath が null であってもヘルパーが落ちないことを pin する。
            // 既定で AssignmentRecord は null を空文字に正規化するため通常は到達しないが、
            // 防御的にプレースホルダ '<null>' をログに出して可視化することで原因究明を容易にする。
            var validSet = new HashSet<int> { 0 };

            LogAssert.Expect(LogType.Warning, new Regex(
                Regex.Escape("[JsonAssignmentStore]") + ".*" +
                Regex.Escape("'<null>'") + ".*" +
                @"\b9\b",
                RegexOptions.Singleline));

            var result = JsonAssignmentStore.TryValidateLogicalIndex(
                cameraPath: null,
                displayIndex: 9,
                validIndexSet: validSet);

            Assert.That(result, Is.False);
            LogAssert.NoUnexpectedReceived();
        }
    }
}
