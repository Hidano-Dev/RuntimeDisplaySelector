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
    /// assignment-persistence タスク 6.4: 原子的書き込み (D-15) と並行アクセス時の
    /// エッジケースを EditMode で pin する (Req 4.6)。
    /// </summary>
    /// <remarks>
    /// <para>
    /// 3 つの観測シナリオ (タスク 6.4 観測可能な完了条件):
    /// <list type="number">
    ///   <item>
    ///     <description>
    ///       既存の有効な JSON を持つパスに対し、書き込み途中で
    ///       <see cref="IOException"/> を発生させるテストダブル
    ///       (<see cref="FileShare.None"/> 共有モードでの並行ロック保持) を用いて、
    ///       <see cref="JsonAssignmentStore.Save"/> が <c>false</c> を返し、既存ファイルが
    ///       元内容のまま保持され、一時ファイル (<c>{target}.tmp</c>) も残らないことを確認する。
    ///     </description>
    ///   </item>
    ///   <item>
    ///     <description>
    ///       既存ファイルが無いパスに対しての初回 Save で
    ///       <see cref="File.Move(string, string)"/> フォールバック経路が機能し、
    ///       期待通りの JSON が書き出され、対象ディレクトリに想定外のファイルが残存しないことを確認する。
    ///     </description>
    ///   </item>
    ///   <item>
    ///     <description>
    ///       書き込み失敗時に一時ファイル (<c>{target}.tmp</c>) が best-effort で削除され、
    ///       対象ディレクトリにブロッカ (同名ディレクトリ) 以外の想定外のファイルが残存しないことを確認する。
    ///     </description>
    ///   </item>
    /// </list>
    /// </para>
    /// <para>
    /// 個別経路 (タスク 2.4 / 2.5) のテストは <c>JsonAssignmentStoreSaveTests</c> や
    /// <c>JsonAssignmentStoreSaveFailureTests</c> で網羅済み。本ファイルは「原子的書き込みと
    /// 並行アクセス」の観点から D-15 / Req 4.6 を 1 ヶ所で確認できる回帰テストとして機能する。
    /// </para>
    /// </remarks>
    public sealed class JsonAssignmentStoreAtomicWriteTests
    {
        private const string SaveFailurePrefix = "[JsonAssignmentStore] Save failed for path";

        private string _tempDirectory;

        [SetUp]
        public void SetUp()
        {
            _tempDirectory = Path.Combine(
                Path.GetTempPath(),
                "rds-persist-6_4-" + Guid.NewGuid().ToString("N"));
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
        // (1) 既存有効 JSON + 並行ロックでの書き込み失敗
        //     → 既存ファイル保持 + tmp 削除 + ディレクトリにそれ以外のファイルなし (Req 4.6 / D-15)
        // -----------------------------------------------------------------

        [Test]
        public void Save_WhenExistingTargetIsLocked_PreservesOriginalContent_RemovesTempFile_AndKeepsDirectoryClean()
        {
            var targetPath = Path.Combine(_tempDirectory, "assignments.json");
            const string originalContent =
                "{\n" +
                "  \"Version\": 1,\n" +
                "  \"Records\": []\n" +
                "}";
            File.WriteAllText(targetPath, originalContent, new UTF8Encoding(false));

            LogAssert.Expect(LogType.Error, BuildExpectedSaveFailureLogRegex(targetPath));

            var records = new[] { new AssignmentRecord("Root/Camera", 0, null, null) };

            // 並行アクセス: 既存ターゲットを FileShare.None で開いたまま保持し、
            // File.Replace の delete/rename 操作を IOException で失敗させる (Req 4.6 / D-15)。
            using (new FileStream(targetPath, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                var result = NewStore().Save(records, targetPath);

                Assert.That(result, Is.False,
                    "並行ロックで File.Replace が失敗した場合、Save は false を返す (Req 4.3 / 4.4)。");
            }

            // 原子的リネーム直前に失敗しても既存ファイルは元の内容を保持する (Req 4.6)。
            var preserved = File.ReadAllText(targetPath, new UTF8Encoding(false));
            Assert.That(NormalizeLf(preserved), Is.EqualTo(NormalizeLf(originalContent)),
                "Save 失敗時に既存の有効な JSON が破損してはならない (Req 4.6 / D-15)。");

            Assert.That(File.Exists(targetPath + ".tmp"), Is.False,
                "Save 失敗時は一時ファイルを best-effort で削除する (Req 4.6)。");

            AssertDirectoryContainsOnly(_tempDirectory, Path.GetFileName(targetPath));
        }

        // -----------------------------------------------------------------
        // (2) 既存ファイルが無いパスへの初回 Save → File.Move フォールバック経路 (Req 3.3 / 4.6)
        // -----------------------------------------------------------------

        [Test]
        public void Save_WhenTargetDoesNotExist_UsesFileMoveFallback_AndProducesTargetFileOnly()
        {
            var targetPath = Path.Combine(_tempDirectory, "first-save.json");
            Assume.That(File.Exists(targetPath), Is.False,
                "前提: ターゲットファイルは事前に存在しない (File.Move 経路の検証)。");
            Assume.That(File.Exists(targetPath + ".tmp"), Is.False,
                "前提: 一時ファイルも事前に存在しない。");

            var records = new[] { new AssignmentRecord("Root/Camera", 0, null, null) };
            var result = NewStore().Save(records, targetPath);

            Assert.That(result, Is.True,
                "既存ファイルが無いパスへの初回 Save は File.Move フォールバックで成功する (Req 3.3)。");
            Assert.That(File.Exists(targetPath), Is.True,
                "初回 Save 後にターゲットファイルが存在する。");
            Assert.That(File.Exists(targetPath + ".tmp"), Is.False,
                "File.Move 後に一時ファイルは残らない。");

            // 期待 JSON が書き出され、原子的書き込みのフォールバック経路でも内容が一致する。
            var actual = NormalizeLf(File.ReadAllText(targetPath, new UTF8Encoding(false)));
            const string expected =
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
            Assert.That(actual, Is.EqualTo(expected),
                "File.Move フォールバック経路でも UTF-8 (BOM なし) + LF + 2 スペースインデント + Version=1 で書き出される。");

            AssertDirectoryContainsOnly(_tempDirectory, Path.GetFileName(targetPath));

            LogAssert.NoUnexpectedReceived();
        }

        // -----------------------------------------------------------------
        // (3) 書き込み失敗時の tmp best-effort 削除とディレクトリの想定外ファイル不存在 (Req 4.6)
        // -----------------------------------------------------------------

        [Test]
        public void Save_WhenWriteFails_DeletesTempFile_AndLeavesNoUnexpectedEntriesInDirectory()
        {
            // ターゲットパスと同名のディレクトリを占有して I/O 失敗を強制する。
            var targetPath = Path.Combine(_tempDirectory, "blocked.json");
            Directory.CreateDirectory(targetPath);

            LogAssert.Expect(LogType.Error, BuildExpectedSaveFailureLogRegex(targetPath));

            var records = new[] { new AssignmentRecord("Root/Camera", 0, null, null) };
            var result = NewStore().Save(records, targetPath);

            Assert.That(result, Is.False,
                "I/O 失敗時の Save は false を返す (Req 4.3 / 4.4)。");
            Assert.That(File.Exists(targetPath + ".tmp"), Is.False,
                "Save 失敗時は一時ファイルを best-effort で削除する (Req 4.6)。");

            // ディレクトリには元のブロッカ (同名ディレクトリ) のみが残り、想定外のファイルは残存しない。
            AssertDirectoryContainsOnly(_tempDirectory, Path.GetFileName(targetPath));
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

        private static Regex BuildExpectedSaveFailureLogRegex(string targetPath)
        {
            return new Regex(
                Regex.Escape(SaveFailurePrefix) + ".*" + Regex.Escape("'" + targetPath + "'"),
                RegexOptions.Singleline);
        }

        private static string NormalizeLf(string text)
            => text == null ? null : text.Replace("\r\n", "\n").Replace("\r", "\n");

        private static void AssertDirectoryContainsOnly(string directory, string expectedEntryName)
        {
            var entries = Directory.GetFileSystemEntries(directory);
            Assert.That(entries.Length, Is.EqualTo(1),
                "対象ディレクトリには想定したエントリのみが残存する。実際: ["
                + string.Join(", ", entries) + "]");
            Assert.That(Path.GetFileName(entries[0]), Is.EqualTo(expectedEntryName),
                "唯一のエントリは想定したエントリ名である。");
        }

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
