using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using Hidano.RuntimeDisplaySelector.Persistence.Tests.Fakes;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Hidano.RuntimeDisplaySelector.Persistence.Tests
{
    /// <summary>
    /// assignment-persistence タスク 4.1: <see cref="JsonAssignmentStore.Restore"/> の基本骨格
    /// (Load 合成 / 空結果の早期 return / <see cref="RestoreResult"/> の生成) を pin する EditMode
    /// テスト群。
    /// </summary>
    /// <remarks>
    /// <para>
    /// 観測対象は (a) 引数検証 fail-fast (空文字 <c>filePath</c> → <see cref="ArgumentException"/>)、
    /// (b) ファイル不存在 → <see cref="RestoreResult"/> が
    /// <c>(AppliedCount=0, SkippedCount=0, LoadedFromDefaultState=true)</c> となる早期 return
    /// (Req 6.1 と整合)、
    /// (c) ファイルが存在し <c>Records=[]</c> の場合 → <c>LoadedFromDefaultState=false</c>
    /// (= ファイル不存在以外で空になったケースは「既定状態」と区別する) という挙動 (Req 6.5)。
    /// </para>
    /// <para>
    /// レコードを伴うループ処理 (CameraPath 逆引き / 論理番号検証 /
    /// <see cref="IDisplayAssigner.AssignCamera"/> 呼び出し) はタスク 4.2 / 4.3 で実装されるため、
    /// 本ファイルの観測対象には含めない。
    /// </para>
    /// </remarks>
    public sealed class JsonAssignmentStoreRestoreSkeletonTests
    {
        private const string ExpectedMissingPrefix = "[JsonAssignmentStore] Load target file not found";

        private string _tempDirectory;

        [SetUp]
        public void SetUp()
        {
            _tempDirectory = Path.Combine(
                Path.GetTempPath(),
                "rds-persist-4_1-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDirectory);
        }

        [TearDown]
        public void TearDown()
        {
            if (_tempDirectory != null && Directory.Exists(_tempDirectory))
            {
                try
                {
                    Directory.Delete(_tempDirectory, recursive: true);
                }
                catch
                {
                    // ベストエフォート削除。テスト失敗を上書きしない。
                }
            }
        }

        // -----------------------------------------------------------------
        // (a) 引数検証 fail-fast: 空文字 filePath → ArgumentException、ログなし
        // -----------------------------------------------------------------

        [Test]
        public void Restore_WithEmptyFilePath_ThrowsArgumentException_WithoutLog()
        {
            var store = NewStore();

            var ex = Assert.Throws<ArgumentException>(
                () => store.Restore(string.Empty),
                "空文字 filePath は ArgumentException として fail-fast で拒否される (Req 5.5 と同方針)。");
            Assert.That(ex.ParamName, Is.EqualTo("filePath"),
                "ArgumentException.ParamName は \"filePath\" 固定。");

            LogAssert.NoUnexpectedReceived();
        }

        // -----------------------------------------------------------------
        // (b) ファイル不存在 → RestoreResult(0, 0, LoadedFromDefaultState=true) (Req 6.1 / 6.5)
        // -----------------------------------------------------------------

        [Test]
        public void Restore_WhenTargetFileDoesNotExist_ReturnsDefaultStateResult()
        {
            var targetPath = Path.Combine(_tempDirectory, "missing.json");
            Assume.That(File.Exists(targetPath), Is.False, "前提: 対象ファイルは存在しない");

            // Load 経由でファイル不存在の警告ログが出ることを許容しつつ、
            // Restore の戻り値が既定状態を表すことを観測する。
            LogAssert.Expect(LogType.Warning,
                new Regex(Regex.Escape(ExpectedMissingPrefix) + ".*" +
                          Regex.Escape("'" + targetPath + "'"),
                    RegexOptions.Singleline));

            var result = NewStore().Restore(targetPath);

            Assert.That(result.AppliedCount, Is.EqualTo(0),
                "ファイル不存在時に AppliedCount は 0。");
            Assert.That(result.SkippedCount, Is.EqualTo(0),
                "ファイル不存在時に SkippedCount は 0。");
            Assert.That(result.LoadedFromDefaultState, Is.True,
                "ファイル不存在時のみ LoadedFromDefaultState=true となる (タスク 4.1 観測条件)。");
        }

        // -----------------------------------------------------------------
        // (c) ファイル存在 + Records=[] → RestoreResult(0, 0, LoadedFromDefaultState=false) (Req 6.5)
        // -----------------------------------------------------------------

        [Test]
        public void Restore_WhenFileExistsWithEmptyRecords_ReturnsNonDefaultStateResult()
        {
            var targetPath = Path.Combine(_tempDirectory, "valid_empty.json");
            const string json =
                "{\n" +
                "  \"Version\": 1,\n" +
                "  \"Records\": []\n" +
                "}";
            File.WriteAllText(targetPath, json, new UTF8Encoding(false));

            var result = NewStore().Restore(targetPath);

            Assert.That(result.AppliedCount, Is.EqualTo(0),
                "Records=[] のためレコード適用は発生せず AppliedCount=0。");
            Assert.That(result.SkippedCount, Is.EqualTo(0),
                "Records=[] のためスキップも発生せず SkippedCount=0。");
            Assert.That(result.LoadedFromDefaultState, Is.False,
                "ファイルが存在し Records=[] のケースは「既定状態」と区別される (タスク 4.1 観測条件)。");

            LogAssert.NoUnexpectedReceived();
        }

        // -----------------------------------------------------------------
        // (d) ファイル存在 + Records>=1: レコードループ未実装 (4.2 で実装) のため、
        //     4.1 の段階では LoadedFromDefaultState=false のみを観測する。
        // -----------------------------------------------------------------

        [Test]
        public void Restore_WhenFileExistsWithRecords_ReturnsNonDefaultState()
        {
            var targetPath = Path.Combine(_tempDirectory, "with_records.json");
            const string json =
                "{\n" +
                "  \"Version\": 1,\n" +
                "  \"Records\": [\n" +
                "    {\n" +
                "      \"CameraPath\": \"Root/CameraA\",\n" +
                "      \"DisplayIndex\": 0,\n" +
                "      \"ViewportRect\": null,\n" +
                "      \"SenderName\": null\n" +
                "    }\n" +
                "  ]\n" +
                "}";
            File.WriteAllText(targetPath, json, new UTF8Encoding(false));

            var result = NewStore().Restore(targetPath);

            Assert.That(result.LoadedFromDefaultState, Is.False,
                "Records が 1 件以上存在する場合は LoadedFromDefaultState=false (Req 6.5)。");

            // タスク 4.1 の段階ではレコードループが未実装のため、
            // AppliedCount / SkippedCount の正確な値はタスク 4.2 / 4.3 で pin する。
        }

        // -----------------------------------------------------------------
        // Helpers
        // -----------------------------------------------------------------

        private static JsonAssignmentStore NewStore()
        {
            var assigner = new InMemoryDisplayAssigner();
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1, 2 });
            return new JsonAssignmentStore(assigner, provider);
        }
    }
}
