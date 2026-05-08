using System;
using System.IO;
using System.Text;
using Hidano.RuntimeDisplaySelector.Persistence.Tests.Fakes;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Hidano.RuntimeDisplaySelector.Persistence.Tests
{
    /// <summary>
    /// assignment-persistence タスク 2.4: <see cref="JsonAssignmentStore.Save"/> 正常経路
    /// (Req 2.5 / 3.1 / 3.2 / 3.3 / 3.4 / 3.5 / 4.1 / 4.4) を pin する EditMode テスト群。
    /// </summary>
    /// <remarks>
    /// <para>
    /// 任意一時ディレクトリへ 1 件の <see cref="AssignmentRecord"/> を Save し、
    /// 書き出されたファイルが UTF-8 (BOM なし) + LF 改行 + 2 スペースインデント + <c>Version=1</c>
    /// で書き出されることを byte-for-byte で固定する (Req 2.5 / 2.3)。
    /// </para>
    /// <para>
    /// 失敗経路 (I/O / 権限例外) は assignment-persistence タスク 2.5 で実装するため
    /// 本テスト群では取り扱わない。<c>CameraPath</c> 空 / null レコードの除外と警告ログは
    /// タスク 2.6 で取り扱うため、本テストでは <c>CameraPath</c> 非空のレコードのみ使用する。
    /// </para>
    /// </remarks>
    public sealed class JsonAssignmentStoreSaveTests
    {
        private string _tempDirectory;

        [SetUp]
        public void SetUp()
        {
            _tempDirectory = Path.Combine(
                Path.GetTempPath(),
                "rds-persist-2_4-" + Guid.NewGuid().ToString("N"));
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
        // Constants pin (Req 3.1 / 2.3)
        // -----------------------------------------------------------------

        [Test]
        public void DefaultFileName_PinsRuntimeDisplaySelectorJson()
        {
            Assert.That(JsonAssignmentStore.DefaultFileName, Is.EqualTo("runtime-display-selector.json"),
                "既定ファイル名は \"runtime-display-selector.json\" 固定 (Req 3.1)。");
        }

        [Test]
        public void CurrentSchemaVersion_PinsOne()
        {
            Assert.That(JsonAssignmentStore.CurrentSchemaVersion, Is.EqualTo(1),
                "v0.1.0 のスキーマバージョンは 1 固定 (Req 2.3)。");
        }

        // -----------------------------------------------------------------
        // Argument validation (Req 4.5 / fail-fast、ログなし)
        // -----------------------------------------------------------------

        [Test]
        public void Save_WithNullRecords_ThrowsArgumentNullException_WithoutLog()
        {
            var store = NewStore();

            var ex = Assert.Throws<ArgumentNullException>(
                () => store.Save(null, Path.Combine(_tempDirectory, "out.json")),
                "records が null の場合は ArgumentNullException が投げられる必要がある (Req 4.5)。");
            Assert.That(ex.ParamName, Is.EqualTo("records"),
                "ArgumentNullException.ParamName は \"records\" 固定 (Req 4.5)。");

            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void Save_WithEmptyFilePath_ThrowsArgumentException_WithoutLog()
        {
            var store = NewStore();
            var records = new[] { new AssignmentRecord("Root/Camera", 0, null, null) };

            var ex = Assert.Throws<ArgumentException>(
                () => store.Save(records, string.Empty),
                "空文字 filePath は ArgumentException として fail-fast で拒否される (Req 4.5 と同方針)。");
            Assert.That(ex.ParamName, Is.EqualTo("filePath"),
                "ArgumentException.ParamName は \"filePath\" 固定。");

            LogAssert.NoUnexpectedReceived();
        }

        // -----------------------------------------------------------------
        // 正常経路: byte-for-byte 期待 JSON との一致 (Req 2.5 / 2.3)
        // -----------------------------------------------------------------

        [Test]
        public void Save_OptionalPath_OneRecord_ProducesUtf8NoBomLfTwoSpaceIndentVersionOneJson()
        {
            var targetPath = Path.Combine(_tempDirectory, "assignments.json");
            var records = new[] { new AssignmentRecord("Root/Camera", 1, null, null) };

            var result = NewStore().Save(records, targetPath);

            Assert.That(result, Is.True, "正常経路の Save は true を返す (Req 4.4)。");
            Assert.That(File.Exists(targetPath), Is.True, "対象ファイルが書き出されている。");

            var bytes = File.ReadAllBytes(targetPath);
            AssertNoUtf8Bom(bytes);

            var actual = new UTF8Encoding(false).GetString(bytes);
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
                "書き出された JSON は UTF-8 (BOM なし) + LF + 2 スペースインデント + Version=1 で期待文字列と一致する (Req 2.5 / 2.3)。");

            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void Save_OptionalPath_OneRecord_DoesNotContainCrInBytes()
        {
            var targetPath = Path.Combine(_tempDirectory, "assignments.json");
            var records = new[] { new AssignmentRecord("Root/Camera", 0, null, null) };

            NewStore().Save(records, targetPath);

            var bytes = File.ReadAllBytes(targetPath);
            for (var i = 0; i < bytes.Length; i++)
            {
                Assert.That(bytes[i], Is.Not.EqualTo((byte)0x0D),
                    $"書き出しに CR (0x0D) を含めない (LF のみ) 契約 (Req 2.5)。byte[{i}] が CR。");
            }

            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void Save_OptionalPath_OneRecord_DoesNotLeaveTempFile()
        {
            var targetPath = Path.Combine(_tempDirectory, "assignments.json");
            var records = new[] { new AssignmentRecord("Root/Camera", 0, null, null) };

            NewStore().Save(records, targetPath);

            Assert.That(File.Exists(targetPath + ".tmp"), Is.False,
                "Save 完了後は一時ファイル ({target}.tmp) が残らない契約。");
        }

        // -----------------------------------------------------------------
        // ディレクトリ自動生成 (Req 3.5)
        // -----------------------------------------------------------------

        [Test]
        public void Save_WithNonExistentDirectory_CreatesDirectoryAndWritesFile()
        {
            var nestedDir = Path.Combine(_tempDirectory, "nested", "dir");
            var targetPath = Path.Combine(nestedDir, "out.json");
            Assume.That(Directory.Exists(nestedDir), Is.False,
                "前提: ターゲットディレクトリは事前に存在しない");

            var records = new[] { new AssignmentRecord("Root/Camera", 0, null, null) };

            var result = NewStore().Save(records, targetPath);

            Assert.That(result, Is.True);
            Assert.That(Directory.Exists(nestedDir), Is.True,
                "保存先ディレクトリが存在しない場合は Directory.CreateDirectory で作成される (Req 3.5)。");
            Assert.That(File.Exists(targetPath), Is.True);

            LogAssert.NoUnexpectedReceived();
        }

        // -----------------------------------------------------------------
        // 既存ファイル置換 (Req 3.3 / 4.6 のうち成功側 = File.Replace 経路)
        // -----------------------------------------------------------------

        [Test]
        public void Save_WhenTargetAlreadyExists_OverwritesContentViaFileReplace()
        {
            var targetPath = Path.Combine(_tempDirectory, "assignments.json");

            // 既存ファイルとして無関係な内容を配置する。
            File.WriteAllText(targetPath, "{ \"obsolete\": true }", new UTF8Encoding(false));

            var records = new[] { new AssignmentRecord("Root/Camera", 2, null, null) };
            var result = NewStore().Save(records, targetPath);

            Assert.That(result, Is.True);
            Assert.That(File.Exists(targetPath + ".tmp"), Is.False,
                "File.Replace 後に一時ファイルは残らない。");

            var actual = File.ReadAllText(targetPath, new UTF8Encoding(false));
            actual = NormalizeLf(actual);
            const string expected =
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

            Assert.That(actual, Is.EqualTo(expected),
                "既存ファイルが期待 JSON で置換される (File.Replace 経路、Req 3.3)。");

            LogAssert.NoUnexpectedReceived();
        }

        // -----------------------------------------------------------------
        // 既定パス解決 (Req 3.1 / 3.2): null 引数で StreamingAssets/runtime-display-selector.json
        // -----------------------------------------------------------------

        [Test]
        public void Save_WithNullPath_ResolvesToStreamingAssetsDefault()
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

                var records = new[] { new AssignmentRecord("Root/Camera", 0, null, null) };
                var result = NewStore().Save(records, filePath: null);

                Assert.That(result, Is.True,
                    "null filePath でも既定パス解決経路が成功する (Req 3.2)。");
                Assert.That(File.Exists(defaultPath), Is.True,
                    "既定パスは StreamingAssets 配下の DefaultFileName (Req 3.1)。");
            }
            finally
            {
                // 復旧: 既存ファイルがあれば戻し、なければ生成物を削除する。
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

        private static void AssertNoUtf8Bom(byte[] bytes)
        {
            Assert.That(bytes.Length, Is.GreaterThan(0), "保存ファイルは空ではない。");
            if (bytes.Length >= 3)
            {
                var hasBom = bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF;
                Assert.That(hasBom, Is.False,
                    "UTF-8 BOM (EF BB BF) が先頭に出力されてはならない (Req 2.5)。");
            }
        }

        private static string NormalizeLf(string text)
            => text == null ? null : text.Replace("\r\n", "\n").Replace("\r", "\n");
    }
}
