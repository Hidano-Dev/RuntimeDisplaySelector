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
    /// assignment-persistence タスク 2.5: <see cref="JsonAssignmentStore.Save"/> 失敗経路
    /// (I/O 例外 / 権限例外 / <see cref="PathTooLongException"/> 等) の非例外フォールバック
    /// (Req 4.2 / 4.3 / 4.5 / 4.6 / 4.7) を pin する EditMode テスト群。
    /// </summary>
    /// <remarks>
    /// <para>
    /// 失敗時の観測可能な契約は (a) 戻り値 <c>false</c> (Req 4.4)、
    /// (b) <see cref="Debug.LogError"/> による失敗通知 (Req 4.2 / 4.7)、
    /// (c) 例外を呼び出し元へ伝播させない (Req 4.3)、
    /// (d) 一時ファイル <c>{target}.tmp</c> の best-effort 削除 (Req 4.6)、
    /// (e) 既存ファイルがある状態で原子的リネーム直前に失敗しても既存ファイルが元の内容を保持する (Req 4.6)。
    /// </para>
    /// <para>
    /// 失敗トリガには Windows ファイルシステム上で再現性が高い 2 種を用いる:
    /// (i) ターゲットパスと同名のディレクトリを事前に配置して <see cref="File.Move(string,string)"/>
    /// を <see cref="IOException"/> で失敗させる、
    /// (ii) 既存ファイルを ReadOnly 属性に切り替えて <see cref="File.Replace(string,string,string)"/>
    /// を <see cref="UnauthorizedAccessException"/> で失敗させる。
    /// </para>
    /// </remarks>
    public sealed class JsonAssignmentStoreSaveFailureTests
    {
        private const string ExpectedLogPrefix = "[JsonAssignmentStore] Save failed for path";

        private string _tempDirectory;

        [SetUp]
        public void SetUp()
        {
            _tempDirectory = Path.Combine(
                Path.GetTempPath(),
                "rds-persist-2_5-" + Guid.NewGuid().ToString("N"));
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
        // (1) ターゲットパスが既存ディレクトリの場合 → File.Move 失敗 (IOException)
        //     Req 4.2 / 4.3 / 4.4 / 4.6 / 4.7
        // -----------------------------------------------------------------

        [Test]
        public void Save_WhenTargetPathIsExistingDirectory_LogsErrorAndReturnsFalse()
        {
            var targetPath = Path.Combine(_tempDirectory, "conflict.json");
            Directory.CreateDirectory(targetPath); // 同名のディレクトリを占有

            LogAssert.Expect(LogType.Error, BuildExpectedLogRegex(targetPath));

            var records = new[] { new AssignmentRecord("Root/Camera", 0, null, null) };
            var result = NewStore().Save(records, targetPath);

            Assert.That(result, Is.False,
                "I/O 失敗時の Save は false を返す (Req 4.3 / 4.4)。");
        }

        [Test]
        public void Save_WhenTargetPathIsExistingDirectory_DoesNotPropagateException()
        {
            var targetPath = Path.Combine(_tempDirectory, "no_throw.json");
            Directory.CreateDirectory(targetPath);

            LogAssert.Expect(LogType.Error, BuildExpectedLogRegex(targetPath));

            var records = new[] { new AssignmentRecord("Root/Camera", 0, null, null) };

            Assert.DoesNotThrow(
                () => NewStore().Save(records, targetPath),
                "Save は I/O 失敗時に呼び出し元へ例外を伝播させない (Req 4.3)。");
        }

        [Test]
        public void Save_WhenTargetPathIsExistingDirectory_DeletesTempFile()
        {
            var targetPath = Path.Combine(_tempDirectory, "tmp_cleanup.json");
            Directory.CreateDirectory(targetPath);

            LogAssert.Expect(LogType.Error, BuildExpectedLogRegex(targetPath));

            var records = new[] { new AssignmentRecord("Root/Camera", 0, null, null) };
            NewStore().Save(records, targetPath);

            Assert.That(File.Exists(targetPath + ".tmp"), Is.False,
                "Save 失敗時は一時ファイルを best-effort で削除する (Req 4.6)。");
        }

        // -----------------------------------------------------------------
        // (2) 既存 ReadOnly ファイルへの上書き → File.Replace 失敗 (UnauthorizedAccessException)
        //     Req 4.2 / 4.3 / 4.6 (既存ファイル保持)
        // -----------------------------------------------------------------

        [Test]
        public void Save_WhenExistingTargetIsReadOnly_LogsErrorAndReturnsFalse_AndPreservesOriginal()
        {
            var targetPath = Path.Combine(_tempDirectory, "readonly.json");
            const string originalContent = "ORIGINAL_CONTENT_DO_NOT_MODIFY";
            File.WriteAllText(targetPath, originalContent, new UTF8Encoding(false));
            File.SetAttributes(targetPath, FileAttributes.ReadOnly);

            LogAssert.Expect(LogType.Error, BuildExpectedLogRegex(targetPath));

            var records = new[] { new AssignmentRecord("Root/Camera", 0, null, null) };

            try
            {
                var result = NewStore().Save(records, targetPath);

                Assert.That(result, Is.False,
                    "ReadOnly 既存ファイルへの Save は失敗で false を返す (Req 4.3 / 4.4)。");

                // ReadOnly 解除して既存ファイルの内容を検証する。
                File.SetAttributes(targetPath, FileAttributes.Normal);

                var nowContent = File.ReadAllText(targetPath, new UTF8Encoding(false));
                Assert.That(nowContent, Is.EqualTo(originalContent),
                    "原子的リネーム直前に失敗しても既存ファイルは元の内容を保持する (Req 4.6)。");

                Assert.That(File.Exists(targetPath + ".tmp"), Is.False,
                    "Save 失敗時は一時ファイルを best-effort で削除する (Req 4.6)。");
            }
            finally
            {
                if (File.Exists(targetPath))
                {
                    try
                    {
                        File.SetAttributes(targetPath, FileAttributes.Normal);
                    }
                    catch
                    {
                        // ベストエフォート: TearDown が再試行する。
                    }
                }
            }
        }

        // -----------------------------------------------------------------
        // (3) ログ書式: 例外型名と対象パスがメッセージに含まれること (Req 4.2)
        // -----------------------------------------------------------------

        [Test]
        public void Save_FailureLog_ContainsExceptionTypeAndTargetPath()
        {
            var targetPath = Path.Combine(_tempDirectory, "log_fmt.json");
            Directory.CreateDirectory(targetPath);

            // ログ本文には対象パスが '...' で囲まれて含まれる。例外型は IOException 系
            // (DirectoryNotFoundException / IOException 等のサブクラス含む) を許容する。
            var pathPattern = Regex.Escape("'" + targetPath + "'");
            var combined = new Regex(
                Regex.Escape(ExpectedLogPrefix) + ".*" + pathPattern + ".*Exception.*",
                RegexOptions.Singleline);
            LogAssert.Expect(LogType.Error, combined);

            var records = new[] { new AssignmentRecord("Root/Camera", 0, null, null) };
            NewStore().Save(records, targetPath);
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

        private static Regex BuildExpectedLogRegex(string targetPath)
        {
            return new Regex(
                Regex.Escape(ExpectedLogPrefix) + ".*" + Regex.Escape("'" + targetPath + "'"),
                RegexOptions.Singleline);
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
