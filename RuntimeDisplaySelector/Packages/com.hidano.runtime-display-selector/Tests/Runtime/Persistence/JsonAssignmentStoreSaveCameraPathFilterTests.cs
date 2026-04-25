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
    /// assignment-persistence タスク 2.6: <see cref="JsonAssignmentStore.Save"/> 時に
    /// <see cref="AssignmentRecord.CameraPath"/> が空 / <c>null</c> のレコードを除外し、
    /// 除外件数が 1 件以上の場合は <see cref="Debug.LogWarning(object)"/> を 1 回出力する
    /// v0.1.0 のスコープ制約 (Req 9.1 / 9.2) を pin する EditMode テスト群。
    /// </summary>
    public sealed class JsonAssignmentStoreSaveCameraPathFilterTests
    {
        private static readonly Regex ExpectedWarningPattern = new Regex(
            Regex.Escape("[JsonAssignmentStore]") + ".*RenderTexture.*v0\\.1\\.0",
            RegexOptions.Singleline);

        private string _tempDirectory;

        [SetUp]
        public void SetUp()
        {
            _tempDirectory = Path.Combine(
                Path.GetTempPath(),
                "rds-persist-2_6-" + Guid.NewGuid().ToString("N"));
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

        [Test]
        public void Save_WithEmptyCameraPathRecord_ExcludesItAndEmitsSingleWarning()
        {
            var targetPath = Path.Combine(_tempDirectory, "filtered.json");
            var records = new[]
            {
                new AssignmentRecord(string.Empty, 0, null, null),
                new AssignmentRecord("Root/Camera", 1, null, null),
            };

            LogAssert.Expect(LogType.Warning, ExpectedWarningPattern);

            var result = NewStore().Save(records, targetPath);

            Assert.That(result, Is.True, "除外があっても Camera アサインが残るので Save は成功する。");
            Assert.That(File.Exists(targetPath), Is.True);

            var actual = NormalizeLf(File.ReadAllText(targetPath, new UTF8Encoding(false)));
            const string expected =
                "{\n" +
                "  \"Version\": 1,\n" +
                "  \"Records\": [\n" +
                "    {\n" +
                "      \"CameraPath\": \"Root/Camera\",\n" +
                "      \"DisplayIndex\": 1,\n" +
                "      \"ViewportRect\": null,\n" +
                "      \"SenderName\": null\n" +
                "    }\n" +
                "  ]\n" +
                "}";

            Assert.That(actual, Is.EqualTo(expected),
                "出力 JSON には CameraPath 非空の Camera アサインのみが含まれる (Req 9.2)。");
        }

        [Test]
        public void Save_WithNullCameraPathInput_ExcludesItAndEmitsSingleWarning()
        {
            var targetPath = Path.Combine(_tempDirectory, "filtered_null.json");
            // AssignmentRecord は CameraPath=null を string.Empty に正規化するため、
            // 空文字列扱いで除外されることを再確認する。
            var records = new[]
            {
                new AssignmentRecord(null, 0, null, null),
                new AssignmentRecord("Root/Camera", 2, null, null),
            };

            LogAssert.Expect(LogType.Warning, ExpectedWarningPattern);

            var result = NewStore().Save(records, targetPath);

            Assert.That(result, Is.True);
            var actual = NormalizeLf(File.ReadAllText(targetPath, new UTF8Encoding(false)));
            StringAssert.Contains("\"CameraPath\": \"Root/Camera\"", actual);
            StringAssert.DoesNotContain("\"CameraPath\": \"\"", actual);
            StringAssert.DoesNotContain("\"CameraPath\": null", actual);
        }

        [Test]
        public void Save_WithMultipleEmptyCameraPathRecords_EmitsWarningOnlyOnce()
        {
            var targetPath = Path.Combine(_tempDirectory, "multi_excluded.json");
            var records = new[]
            {
                new AssignmentRecord(string.Empty, 0, null, null),
                new AssignmentRecord(string.Empty, 1, null, null),
                new AssignmentRecord(null, 2, null, null),
                new AssignmentRecord("Root/Camera", 3, null, null),
            };

            // 除外件数に関わらず警告は 1 回だけ出力される (Req 9.2)。
            LogAssert.Expect(LogType.Warning, ExpectedWarningPattern);

            var result = NewStore().Save(records, targetPath);

            Assert.That(result, Is.True);
            var actual = NormalizeLf(File.ReadAllText(targetPath, new UTF8Encoding(false)));
            StringAssert.Contains("\"DisplayIndex\": 3", actual);
            // 除外された 3 件は出現しない。
            StringAssert.DoesNotContain("\"DisplayIndex\": 0", actual);
            StringAssert.DoesNotContain("\"DisplayIndex\": 1", actual);
            StringAssert.DoesNotContain("\"DisplayIndex\": 2", actual);
        }

        [Test]
        public void Save_WhenAllRecordsHaveValidCameraPath_DoesNotEmitWarning()
        {
            var targetPath = Path.Combine(_tempDirectory, "no_filter.json");
            var records = new[]
            {
                new AssignmentRecord("Root/CameraA", 0, null, null),
                new AssignmentRecord("Root/CameraB", 1, null, null),
            };

            var result = NewStore().Save(records, targetPath);

            Assert.That(result, Is.True);
            // 除外 0 件のときは警告を出さない (Req 9.2)。
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void Save_WhenAllRecordsHaveEmptyCameraPath_EmitsSingleWarningAndWritesEmptyRecords()
        {
            var targetPath = Path.Combine(_tempDirectory, "all_excluded.json");
            var records = new[]
            {
                new AssignmentRecord(string.Empty, 0, null, null),
                new AssignmentRecord(null, 1, null, null),
            };

            LogAssert.Expect(LogType.Warning, ExpectedWarningPattern);

            var result = NewStore().Save(records, targetPath);

            Assert.That(result, Is.True);
            var actual = NormalizeLf(File.ReadAllText(targetPath, new UTF8Encoding(false)));
            const string expected =
                "{\n" +
                "  \"Version\": 1,\n" +
                "  \"Records\": []\n" +
                "}";
            Assert.That(actual, Is.EqualTo(expected),
                "全レコード除外時は空 Records 配列が出力され、警告は 1 回のみ。");
        }

        private static JsonAssignmentStore NewStore()
        {
            var assigner = new InMemoryDisplayAssigner();
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1, 2, 3 });
            return new JsonAssignmentStore(assigner, provider);
        }

        private static string NormalizeLf(string text)
            => text == null ? null : text.Replace("\r\n", "\n").Replace("\r", "\n");
    }
}
