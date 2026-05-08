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
    /// assignment-persistence タスク 6.1: シリアライズ / 非例外フォールバック総合テスト
    /// (Req 2.6 / 2.7 / 4.2 / 4.7 / 5.1 / 5.2 / 5.3 / 9.2)。
    /// </summary>
    /// <remarks>
    /// <para>
    /// 個別タスク (2.5 / 2.6 / 2.7 / 2.8) のテスト群が個々の経路を pin しているのに対し、
    /// 本テスト群は「Save 成功 / 失敗、Load 成功 / ファイル不存在 / JSON 不正 / Version 非対応
    /// / I/O 例外、CameraPath 空除外時の 1 回警告 / 除外 0 件の無警告」を 1 つのテストクラスに
    /// 集約した総合検証として機能する (タスク 6.1 観測可能な完了条件)。
    /// </para>
    /// <para>
    /// 各テストは観測対象のログレベル (<see cref="LogType.Warning"/> / <see cref="LogType.Error"/>)
    /// を <see cref="LogAssert.Expect(LogType, Regex)"/> で網羅する。除外 0 件 / Save 成功 /
    /// Load 成功 経路では <see cref="LogAssert.NoUnexpectedReceived"/> で「無ログ」を pin する。
    /// </para>
    /// </remarks>
    public sealed class JsonAssignmentStoreSerializationFallbackTests
    {
        private const string SaveFailurePrefix = "[JsonAssignmentStore] Save failed for path";
        private const string LoadMissingPrefix = "[JsonAssignmentStore] Load target file not found";
        private const string LoadFailurePrefix = "[JsonAssignmentStore] Load failed for path";
        private const string LoadVersionPrefix = "[JsonAssignmentStore] Unsupported schema version";

        private static readonly Regex CameraPathFilterWarningPattern = new Regex(
            Regex.Escape("[JsonAssignmentStore]") + ".*RenderTexture.*v0\\.1\\.0",
            RegexOptions.Singleline);

        private string _tempDirectory;

        [SetUp]
        public void SetUp()
        {
            _tempDirectory = Path.Combine(
                Path.GetTempPath(),
                "rds-persist-6_1-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDirectory);
        }

        [TearDown]
        public void TearDown()
        {
            if (_tempDirectory != null && Directory.Exists(_tempDirectory))
            {
                ResetReadOnlyAttributesRecursively(_tempDirectory);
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
        // Save 成功 / 失敗 (Req 4.2 / 4.7)
        // -----------------------------------------------------------------

        [Test]
        public void Save_Success_DoesNotEmitAnyLog()
        {
            var targetPath = Path.Combine(_tempDirectory, "save_success.json");
            var records = new[] { new AssignmentRecord("Root/Camera", 0, null, null) };

            var result = NewStore().Save(records, targetPath);

            Assert.That(result, Is.True, "正常経路の Save は true を返す。");
            Assert.That(File.Exists(targetPath), Is.True, "ターゲットファイルが書き出されている。");

            // Save 成功経路ではログ出力は発生しない。
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void Save_Failure_LogsErrorAtErrorLevel_AndReturnsFalse()
        {
            // 既存ディレクトリと同名の絶対パスを指定して File.Move を IOException で失敗させる。
            var targetPath = Path.Combine(_tempDirectory, "save_fail.json");
            Directory.CreateDirectory(targetPath);

            LogAssert.Expect(LogType.Error, BuildPathRegex(SaveFailurePrefix, targetPath));

            var records = new[] { new AssignmentRecord("Root/Camera", 0, null, null) };
            var result = NewStore().Save(records, targetPath);

            Assert.That(result, Is.False,
                "I/O 失敗時の Save は LogError + false で通知される (Req 4.2 / 4.7)。");
        }

        // -----------------------------------------------------------------
        // Load 成功 / ファイル不存在 / JSON 不正 / Version 非対応 / I/O 例外 (Req 2.6 / 2.7 / 5.1 / 5.2 / 5.3)
        // -----------------------------------------------------------------

        [Test]
        public void Load_Success_DoesNotEmitAnyLog()
        {
            var targetPath = Path.Combine(_tempDirectory, "load_success.json");
            const string json =
                "{\n" +
                "  \"Version\": 1,\n" +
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

            var result = NewStore().Load(targetPath);

            Assert.That(result, Is.Not.Null);
            Assert.That(result.Count, Is.EqualTo(1),
                "正常経路では JSON の Records 配列がそのまま返る (Req 5.6)。");

            // Load 成功経路ではログ出力は発生しない。
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void Load_FileMissing_LogsWarning_AndReturnsEmpty()
        {
            var targetPath = Path.Combine(_tempDirectory, "missing.json");
            Assume.That(File.Exists(targetPath), Is.False, "前提: 対象ファイルは存在しない");

            LogAssert.Expect(LogType.Warning, BuildPathRegex(LoadMissingPrefix, targetPath));

            var result = NewStore().Load(targetPath);

            Assert.That(result, Is.Not.Null, "失敗時も常に非 null を返す (Req 5.7)。");
            Assert.That(result, Is.Empty,
                "ファイル不存在時は空リストを返す (Req 5.1)。");
        }

        [Test]
        public void Load_BrokenJson_LogsError_AndReturnsEmpty()
        {
            var targetPath = Path.Combine(_tempDirectory, "broken.json");
            File.WriteAllText(targetPath, "{ this is : not, valid json", new UTF8Encoding(false));

            LogAssert.Expect(LogType.Error, BuildPathRegex(LoadFailurePrefix, targetPath));

            var result = NewStore().Load(targetPath);

            Assert.That(result, Is.Not.Null);
            Assert.That(result, Is.Empty,
                "JSON パース失敗時は LogError + 空リスト (Req 2.7 / 5.2)。");
        }

        [Test]
        public void Load_UnsupportedVersion_LogsWarning_AndReturnsEmpty()
        {
            var targetPath = Path.Combine(_tempDirectory, "version_mismatch.json");
            const string json =
                "{\n" +
                "  \"Version\": 99,\n" +
                "  \"Records\": []\n" +
                "}";
            File.WriteAllText(targetPath, json, new UTF8Encoding(false));

            LogAssert.Expect(LogType.Warning, BuildPathRegex(LoadVersionPrefix, targetPath));

            var result = NewStore().Load(targetPath);

            Assert.That(result, Is.Not.Null);
            Assert.That(result, Is.Empty,
                "Version 非対応時は LogWarning + 空リスト (Req 2.6)。");
        }

        [Test]
        public void Load_VersionFieldMissing_LogsWarning_AndReturnsEmpty()
        {
            var targetPath = Path.Combine(_tempDirectory, "no_version.json");
            const string json =
                "{\n" +
                "  \"Records\": []\n" +
                "}";
            File.WriteAllText(targetPath, json, new UTF8Encoding(false));

            LogAssert.Expect(LogType.Warning, BuildPathRegex(LoadVersionPrefix, targetPath));

            var result = NewStore().Load(targetPath);

            Assert.That(result, Is.Not.Null);
            Assert.That(result, Is.Empty,
                "Version 欠落時は LogWarning + 空リスト (Req 2.6)。");
        }

        [Test]
        public void Load_IoException_LogsError_AndReturnsEmpty()
        {
            // File.ReadAllText を排他ロックで IOException として失敗させる。
            var targetPath = Path.Combine(_tempDirectory, "locked.json");
            File.WriteAllText(targetPath, "{ \"Version\": 1, \"Records\": [] }", new UTF8Encoding(false));

            LogAssert.Expect(LogType.Error, BuildPathRegex(LoadFailurePrefix, targetPath));

            using (new FileStream(targetPath, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                var result = NewStore().Load(targetPath);

                Assert.That(result, Is.Not.Null);
                Assert.That(result, Is.Empty,
                    "I/O 例外時は LogError + 空リスト (Req 5.3)。");
            }
        }

        // -----------------------------------------------------------------
        // CameraPath 空除外時の 1 回警告 / 除外 0 件の無警告 (Req 9.2)
        // -----------------------------------------------------------------

        [Test]
        public void Save_WithMixedCameraPathRecords_EmitsExclusionWarningExactlyOnce()
        {
            var targetPath = Path.Combine(_tempDirectory, "mixed.json");
            var records = new[]
            {
                new AssignmentRecord(string.Empty, 0, null, null),
                new AssignmentRecord(null, 1, null, null),
                new AssignmentRecord("Root/Camera", 2, null, null),
            };

            // 除外件数に関わらず、警告は 1 回だけ出力される (Req 9.2)。
            LogAssert.Expect(LogType.Warning, CameraPathFilterWarningPattern);

            var result = NewStore().Save(records, targetPath);

            Assert.That(result, Is.True, "Camera アサインが残るので Save は成功する。");

            var actual = NormalizeLf(File.ReadAllText(targetPath, new UTF8Encoding(false)));
            StringAssert.Contains("\"CameraPath\": \"Root/Camera\"", actual);
            StringAssert.DoesNotContain("\"CameraPath\": \"\"", actual);
            StringAssert.DoesNotContain("\"CameraPath\": null", actual);
        }

        [Test]
        public void Save_WithAllValidCameraPathRecords_DoesNotEmitExclusionWarning()
        {
            var targetPath = Path.Combine(_tempDirectory, "all_valid.json");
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

        // -----------------------------------------------------------------
        // 例外を呼び出し元へ伝播させない契約 (Req 4.3 / 5.4)
        // -----------------------------------------------------------------

        [Test]
        public void Save_Failure_DoesNotPropagateException()
        {
            var targetPath = Path.Combine(_tempDirectory, "no_throw_save.json");
            Directory.CreateDirectory(targetPath);

            LogAssert.Expect(LogType.Error, BuildPathRegex(SaveFailurePrefix, targetPath));

            var records = new[] { new AssignmentRecord("Root/Camera", 0, null, null) };

            Assert.DoesNotThrow(
                () => NewStore().Save(records, targetPath),
                "Save は I/O 失敗時に呼び出し元へ例外を伝播させない (Req 4.3)。");
        }

        [Test]
        public void Load_BrokenJson_DoesNotPropagateException()
        {
            var targetPath = Path.Combine(_tempDirectory, "no_throw_load.json");
            File.WriteAllText(targetPath, "{ broken", new UTF8Encoding(false));

            LogAssert.Expect(LogType.Error, BuildPathRegex(LoadFailurePrefix, targetPath));

            Assert.DoesNotThrow(
                () => NewStore().Load(targetPath),
                "Load は JSON パース失敗時に呼び出し元へ例外を伝播させない (Req 5.4)。");
        }

        // -----------------------------------------------------------------
        // Helpers
        // -----------------------------------------------------------------

        private static JsonAssignmentStore NewStore()
        {
            var assigner = new InMemoryDisplayAssigner();
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1, 2, 3 });
            return new JsonAssignmentStore(assigner, provider);
        }

        private static Regex BuildPathRegex(string prefix, string targetPath)
        {
            return new Regex(
                Regex.Escape(prefix) + ".*" + Regex.Escape("'" + targetPath + "'"),
                RegexOptions.Singleline);
        }

        private static string NormalizeLf(string text)
            => text == null ? null : text.Replace("\r\n", "\n").Replace("\r", "\n");

        private static void ResetReadOnlyAttributesRecursively(string root)
        {
            try
            {
                foreach (var entry in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
                {
                    try
                    {
                        File.SetAttributes(entry, FileAttributes.Normal);
                    }
                    catch
                    {
                        // ベストエフォート。
                    }
                }
            }
            catch
            {
                // ベストエフォート。
            }
        }
    }
}
