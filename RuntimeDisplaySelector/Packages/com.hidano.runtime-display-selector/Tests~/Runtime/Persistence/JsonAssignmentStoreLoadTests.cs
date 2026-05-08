using System;
using System.Collections.Generic;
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
    /// assignment-persistence タスク 2.7: <see cref="JsonAssignmentStore.Load"/> のファイル存在 /
    /// パース / Version 検証経路と非例外フォールバック (Req 2.6 / 2.7 / 3.1 / 3.2 / 3.3 /
    /// 5.1〜5.7) を pin する EditMode テスト群。
    /// </summary>
    /// <remarks>
    /// <para>
    /// 観測対象は (a) 引数検証 fail-fast (Req 5.5 と整合)、
    /// (b) ファイル不存在 → <see cref="LogType.Warning"/> + 空リスト (Req 5.1)、
    /// (c) JSON パース失敗 → <see cref="LogType.Error"/> + 空リスト (Req 2.7 / 5.2)、
    /// (d) I/O 例外 → <see cref="LogType.Error"/> + 空リスト (Req 5.3)、
    /// (e) <c>Version</c> 欠落 / 非互換 → <see cref="LogType.Warning"/> + 空リスト (Req 2.6)、
    /// (f) 正常経路で <c>Records</c> を <see cref="IReadOnlyList{T}"/> として返却 (Req 5.6 / 5.7)。
    /// </para>
    /// </remarks>
    public sealed class JsonAssignmentStoreLoadTests
    {
        private const string ExpectedMissingPrefix = "[JsonAssignmentStore] Load target file not found";
        private const string ExpectedFailurePrefix = "[JsonAssignmentStore] Load failed for path";
        private const string ExpectedVersionPrefix = "[JsonAssignmentStore] Unsupported schema version";

        private string _tempDirectory;

        [SetUp]
        public void SetUp()
        {
            _tempDirectory = Path.Combine(
                Path.GetTempPath(),
                "rds-persist-2_7-" + Guid.NewGuid().ToString("N"));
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
        // Argument validation (Req 5.5 と整合する fail-fast、ログなし)
        // -----------------------------------------------------------------

        [Test]
        public void Load_WithEmptyFilePath_ThrowsArgumentException_WithoutLog()
        {
            var store = NewStore();

            var ex = Assert.Throws<ArgumentException>(
                () => store.Load(string.Empty),
                "空文字 filePath は ArgumentException として fail-fast で拒否される (Req 5.5 と同方針)。");
            Assert.That(ex.ParamName, Is.EqualTo("filePath"),
                "ArgumentException.ParamName は \"filePath\" 固定。");

            LogAssert.NoUnexpectedReceived();
        }

        // -----------------------------------------------------------------
        // (a) ファイル不存在 → Warning + 空リスト (Req 5.1)
        // -----------------------------------------------------------------

        [Test]
        public void Load_WhenTargetFileDoesNotExist_LogsWarningAndReturnsEmptyList()
        {
            var targetPath = Path.Combine(_tempDirectory, "missing.json");
            Assume.That(File.Exists(targetPath), Is.False, "前提: 対象ファイルは存在しない");

            LogAssert.Expect(LogType.Warning, BuildRegex(ExpectedMissingPrefix, targetPath));

            var result = NewStore().Load(targetPath);

            Assert.That(result, Is.Not.Null, "失敗時も常に非 null を返す (Req 5.7)。");
            Assert.That(result, Is.Empty, "ファイル不存在時は空リストを返す (Req 5.1)。");
            Assert.That(result, Is.InstanceOf<IReadOnlyList<AssignmentRecord>>(),
                "戻り値型は IReadOnlyList<AssignmentRecord> (Req 5.6)。");
        }

        // -----------------------------------------------------------------
        // (b) JSON パース失敗 → Error + 空リスト (Req 2.7 / 5.2)
        // -----------------------------------------------------------------

        [Test]
        public void Load_WhenFileContainsBrokenJson_LogsErrorAndReturnsEmptyList()
        {
            var targetPath = Path.Combine(_tempDirectory, "broken.json");
            File.WriteAllText(targetPath, "{ this is : not, valid json", new UTF8Encoding(false));

            LogAssert.Expect(LogType.Error, BuildRegex(ExpectedFailurePrefix, targetPath));

            var result = NewStore().Load(targetPath);

            Assert.That(result, Is.Not.Null);
            Assert.That(result, Is.Empty,
                "JSON パース失敗時は空リストを返す (Req 2.7 / 5.2)。");
        }

        [Test]
        public void Load_WhenFileContainsTypeMismatchJson_LogsErrorAndReturnsEmptyList()
        {
            // Version は int 型なのに文字列を渡して型不整合を起こす。
            var targetPath = Path.Combine(_tempDirectory, "type_mismatch.json");
            const string json =
                "{\n" +
                "  \"Version\": \"not-an-int\",\n" +
                "  \"Records\": []\n" +
                "}";
            File.WriteAllText(targetPath, json, new UTF8Encoding(false));

            LogAssert.Expect(LogType.Error, BuildRegex(ExpectedFailurePrefix, targetPath));

            var result = NewStore().Load(targetPath);

            Assert.That(result, Is.Not.Null);
            Assert.That(result, Is.Empty,
                "型不整合 JSON も JsonException として捕捉され、空リストを返す (Req 2.7 / 5.2)。");
        }

        [Test]
        public void Load_WhenFileIsEmpty_ReturnsEmptyListWithSchemaWarning()
        {
            // 空ファイルは JsonConvert.DeserializeObject<T> 上で document=null となるため、
            // Version 欠落 (Req 2.6) として警告 + 空リストを返す経路に落ちる。
            var targetPath = Path.Combine(_tempDirectory, "empty.json");
            File.WriteAllText(targetPath, string.Empty, new UTF8Encoding(false));

            LogAssert.Expect(LogType.Warning, BuildRegex(ExpectedVersionPrefix, targetPath));

            var result = NewStore().Load(targetPath);

            Assert.That(result, Is.Not.Null);
            Assert.That(result, Is.Empty);
        }

        // -----------------------------------------------------------------
        // (c) I/O 例外 → Error + 空リスト (Req 5.3)
        // -----------------------------------------------------------------

        [Test]
        public void Load_WhenFileIsLockedExclusively_LogsErrorAndReturnsEmptyList()
        {
            var targetPath = Path.Combine(_tempDirectory, "locked.json");
            File.WriteAllText(targetPath, "{ \"Version\": 1, \"Records\": [] }", new UTF8Encoding(false));

            LogAssert.Expect(LogType.Error, BuildRegex(ExpectedFailurePrefix, targetPath));

            // 排他的ロックを保持したまま Load を実行することで File.ReadAllText に IOException を発生させる。
            using (new FileStream(targetPath, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                var result = NewStore().Load(targetPath);

                Assert.That(result, Is.Not.Null);
                Assert.That(result, Is.Empty,
                    "I/O 例外時は空リストを返し例外を伝播させない (Req 5.3 / 5.4)。");
            }
        }

        [Test]
        public void Load_WhenFileIsLockedExclusively_DoesNotPropagateException()
        {
            var targetPath = Path.Combine(_tempDirectory, "locked_no_throw.json");
            File.WriteAllText(targetPath, "{ \"Version\": 1, \"Records\": [] }", new UTF8Encoding(false));

            LogAssert.Expect(LogType.Error, BuildRegex(ExpectedFailurePrefix, targetPath));

            using (new FileStream(targetPath, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                Assert.DoesNotThrow(
                    () => NewStore().Load(targetPath),
                    "Load は I/O 失敗時に呼び出し元へ例外を伝播させない (Req 5.4)。");
            }
        }

        // -----------------------------------------------------------------
        // (d) Version 欠落 / Version != 1 → Warning + 空リスト (Req 2.6)
        // -----------------------------------------------------------------

        [Test]
        public void Load_WhenVersionFieldMissing_LogsWarningAndReturnsEmptyList()
        {
            var targetPath = Path.Combine(_tempDirectory, "no_version.json");
            // Version フィールドを意図的に欠落させる (int の既定値 0 が使われ、CurrentSchemaVersion=1 と不一致)。
            const string json =
                "{\n" +
                "  \"Records\": []\n" +
                "}";
            File.WriteAllText(targetPath, json, new UTF8Encoding(false));

            LogAssert.Expect(LogType.Warning, BuildRegex(ExpectedVersionPrefix, targetPath));

            var result = NewStore().Load(targetPath);

            Assert.That(result, Is.Not.Null);
            Assert.That(result, Is.Empty,
                "Version 欠落時は空リストを返す (Req 2.6)。");
        }

        [Test]
        public void Load_WhenVersionIsUnsupported_LogsWarningAndReturnsEmptyList()
        {
            var targetPath = Path.Combine(_tempDirectory, "version99.json");
            const string json =
                "{\n" +
                "  \"Version\": 99,\n" +
                "  \"Records\": [\n" +
                "    {\n" +
                "      \"CameraPath\": \"Root/Camera\",\n" +
                "      \"DisplayIndex\": 0,\n" +
                "      \"ViewportRect\": null,\n" +
                "      \"SenderName\": null\n" +
                "    }\n" +
                "  ]\n" +
                "}";
            File.WriteAllText(targetPath, json, new UTF8Encoding(false));

            LogAssert.Expect(LogType.Warning, BuildRegex(ExpectedVersionPrefix, targetPath));

            var result = NewStore().Load(targetPath);

            Assert.That(result, Is.Not.Null);
            Assert.That(result, Is.Empty,
                "Version=99 の場合はスキーマ非互換ガードとして空リストを返す (Req 2.6)。");
        }

        // -----------------------------------------------------------------
        // (e) 正常経路: Records を IReadOnlyList<AssignmentRecord> として返却 (Req 5.6 / 5.7)
        // -----------------------------------------------------------------

        [Test]
        public void Load_WithValidVersionOneJson_ReturnsRecordsAsReadOnlyList()
        {
            var targetPath = Path.Combine(_tempDirectory, "valid.json");
            const string json =
                "{\n" +
                "  \"Version\": 1,\n" +
                "  \"Records\": [\n" +
                "    {\n" +
                "      \"CameraPath\": \"Root/CameraA\",\n" +
                "      \"DisplayIndex\": 0,\n" +
                "      \"ViewportRect\": null,\n" +
                "      \"SenderName\": null\n" +
                "    },\n" +
                "    {\n" +
                "      \"CameraPath\": \"Root/CameraB\",\n" +
                "      \"DisplayIndex\": 1,\n" +
                "      \"ViewportRect\": {\n" +
                "        \"X\": 0.0,\n" +
                "        \"Y\": 0.0,\n" +
                "        \"Width\": 1.0,\n" +
                "        \"Height\": 1.0\n" +
                "      },\n" +
                "      \"SenderName\": \"SenderB\"\n" +
                "    }\n" +
                "  ]\n" +
                "}";
            File.WriteAllText(targetPath, json, new UTF8Encoding(false));

            var result = NewStore().Load(targetPath);

            Assert.That(result, Is.Not.Null, "戻り値は常に非 null (Req 5.7)。");
            Assert.That(result, Is.InstanceOf<IReadOnlyList<AssignmentRecord>>(),
                "戻り値型は IReadOnlyList<AssignmentRecord> (Req 5.6)。");
            Assert.That(result.Count, Is.EqualTo(2), "JSON 内のレコード数を返す。");

            Assert.That(result[0].CameraPath, Is.EqualTo("Root/CameraA"));
            Assert.That(result[0].DisplayIndex, Is.EqualTo(0));
            Assert.That(result[0].ViewportRect, Is.Null);
            Assert.That(result[0].SenderName, Is.Null);

            Assert.That(result[1].CameraPath, Is.EqualTo("Root/CameraB"));
            Assert.That(result[1].DisplayIndex, Is.EqualTo(1));
            Assert.That(result[1].ViewportRect, Is.Not.Null);
            Assert.That(result[1].ViewportRect.Value.Width, Is.EqualTo(1.0f).Within(1e-6f));
            Assert.That(result[1].SenderName, Is.EqualTo("SenderB"));

            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void Load_WithValidEmptyRecords_ReturnsNonNullEmptyList()
        {
            var targetPath = Path.Combine(_tempDirectory, "valid_empty.json");
            const string json =
                "{\n" +
                "  \"Version\": 1,\n" +
                "  \"Records\": []\n" +
                "}";
            File.WriteAllText(targetPath, json, new UTF8Encoding(false));

            var result = NewStore().Load(targetPath);

            Assert.That(result, Is.Not.Null);
            Assert.That(result, Is.Empty,
                "Records=[] の正常 JSON は空リストを返す (LoadedFromDefaultState ではない)。");

            LogAssert.NoUnexpectedReceived();
        }

        // -----------------------------------------------------------------
        // (f) null filePath → 既定パス解決 (Req 3.1 / 3.2)
        // -----------------------------------------------------------------

        [Test]
        public void Load_WithNullPath_ResolvesToStreamingAssetsDefaultAndReturnsRecords()
        {
            var defaultPath = Path.Combine(
                Application.streamingAssetsPath,
                JsonAssignmentStore.DefaultFileName);
            var hadOriginal = File.Exists(defaultPath);
            var backupPath = defaultPath + ".bak";

            try
            {
                if (hadOriginal)
                {
                    File.Copy(defaultPath, backupPath, overwrite: true);
                }

                var defaultDir = Path.GetDirectoryName(defaultPath);
                if (!string.IsNullOrEmpty(defaultDir) && !Directory.Exists(defaultDir))
                {
                    Directory.CreateDirectory(defaultDir);
                }

                const string json =
                    "{\n" +
                    "  \"Version\": 1,\n" +
                    "  \"Records\": [\n" +
                    "    {\n" +
                    "      \"CameraPath\": \"Root/Camera\",\n" +
                    "      \"DisplayIndex\": 2,\n" +
                    "      \"ViewportRect\": null,\n" +
                    "      \"SenderName\": null\n" +
                    "    }\n" +
                    "  ]\n" +
                    "}";
                File.WriteAllText(defaultPath, json, new UTF8Encoding(false));

                var result = NewStore().Load(filePath: null);

                Assert.That(result, Is.Not.Null);
                Assert.That(result.Count, Is.EqualTo(1),
                    "null filePath でも StreamingAssets/runtime-display-selector.json から読み込める (Req 3.1 / 3.2)。");
                Assert.That(result[0].CameraPath, Is.EqualTo("Root/Camera"));
                Assert.That(result[0].DisplayIndex, Is.EqualTo(2));

                LogAssert.NoUnexpectedReceived();
            }
            finally
            {
                if (hadOriginal)
                {
                    File.Copy(backupPath, defaultPath, overwrite: true);
                    File.Delete(backupPath);
                }
                else if (File.Exists(defaultPath))
                {
                    File.Delete(defaultPath);
                }
            }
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

        private static Regex BuildRegex(string prefix, string targetPath)
        {
            return new Regex(
                Regex.Escape(prefix) + ".*" + Regex.Escape("'" + targetPath + "'"),
                RegexOptions.Singleline);
        }
    }
}
