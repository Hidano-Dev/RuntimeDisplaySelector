using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Hidano.RuntimeDisplaySelector.Internal;
using Newtonsoft.Json;
using UnityEngine;

namespace Hidano.RuntimeDisplaySelector
{
    /// <summary>
    /// Newtonsoft.Json をバックエンドとする <see cref="IAssignmentStore"/> 具象実装 (assignment-persistence Req 1.1)。
    /// Save / Load / Restore の 3 つの API を一箇所にカプセル化する。
    /// </summary>
    public sealed class JsonAssignmentStore : IAssignmentStore
    {
        public const string DefaultFileName = "runtime-display-selector.json";

        public const int CurrentSchemaVersion = 1;

        private static readonly UTF8Encoding Utf8NoBom =
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

        private readonly IDisplayAssigner _displayAssigner;
        private readonly IDisplayInfoProvider _displayInfoProvider;

        /// <summary>
        /// <see cref="JsonAssignmentStore"/> の新しいインスタンスを生成する (assignment-persistence Req 1.4 / 1.5 / 1.6 / D-17)。
        /// </summary>
        /// <param name="displayAssigner">復元時のアサイン再適用に用いる Port。<c>null</c> 不可 (Req 1.5)。</param>
        /// <param name="displayInfoProvider">復元時の論理ディスプレイ番号有効性検証に用いる Port。<c>null</c> 不可 (Req 1.6)。</param>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="displayAssigner"/> または <paramref name="displayInfoProvider"/> が <c>null</c> の場合。
        /// 契約違反は fail-fast として通知し、ログは出力しない (Req 4.5 / 5.5 / D-17)。
        /// </exception>
        public JsonAssignmentStore(
            IDisplayAssigner displayAssigner,
            IDisplayInfoProvider displayInfoProvider)
        {
            _displayAssigner = displayAssigner
                ?? throw new ArgumentNullException(nameof(displayAssigner));
            _displayInfoProvider = displayInfoProvider
                ?? throw new ArgumentNullException(nameof(displayInfoProvider));
        }

        /// <summary>
        /// アサイン情報を JSON ファイルへ保存する正常経路 (assignment-persistence Req 2.5 / 3.1〜3.5 / 4.1 / 4.4)。
        /// </summary>
        /// <param name="records">
        /// 保存対象のレコード列。<c>null</c> 不可 (契約違反は <see cref="ArgumentNullException"/> で fail-fast、Req 4.5)。
        /// </param>
        /// <param name="filePath">
        /// 保存先ファイルの絶対パス。<c>null</c> の場合は <see cref="Application.streamingAssetsPath"/> 配下の
        /// <see cref="DefaultFileName"/> を既定ターゲットとする (Req 3.1 / 3.2)。空文字は契約違反として
        /// <see cref="ArgumentException"/> を投げる。
        /// </param>
        /// <returns>書き込み成功時 <c>true</c>。失敗経路は assignment-persistence タスク 2.5 で実装する。</returns>
        public bool Save(IReadOnlyList<AssignmentRecord> records, string filePath = null)
        {
            if (records == null)
            {
                throw new ArgumentNullException(nameof(records));
            }

            if (filePath != null && filePath.Length == 0)
            {
                throw new ArgumentException(
                    "filePath は空文字を指定できない。null または非空の絶対パスを指定する。",
                    nameof(filePath));
            }

            var targetPath = ResolveTargetPath(filePath);
            EnsureDirectoryExists(targetPath);

            var document = BuildDocument(records);
            var json = SerializeWithLfNewlines(document);
            var tempPath = targetPath + ".tmp";

            File.WriteAllText(tempPath, json, Utf8NoBom);

            if (File.Exists(targetPath))
            {
                File.Replace(tempPath, targetPath, destinationBackupFileName: null);
            }
            else
            {
                File.Move(tempPath, targetPath);
            }

            return true;
        }

        public IReadOnlyList<AssignmentRecord> Load(string filePath = null)
            => throw new NotImplementedException();

        public RestoreResult Restore(string filePath = null)
            => throw new NotImplementedException();

        void IAssignmentStore.Save(IReadOnlyList<AssignmentRecord> records, string path)
            => Save(records, path);

        private static string ResolveTargetPath(string filePath)
        {
            if (filePath != null)
            {
                return filePath;
            }

            return Path.Combine(Application.streamingAssetsPath, DefaultFileName);
        }

        private static void EnsureDirectoryExists(string targetPath)
        {
            var directory = Path.GetDirectoryName(targetPath);
            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }
        }

        private static PersistedAssignmentDocument BuildDocument(IReadOnlyList<AssignmentRecord> records)
        {
            var array = new AssignmentRecord[records.Count];
            for (var i = 0; i < records.Count; i++)
            {
                array[i] = records[i];
            }

            return new PersistedAssignmentDocument
            {
                Version = CurrentSchemaVersion,
                Records = array,
            };
        }

        private static string SerializeWithLfNewlines(PersistedAssignmentDocument document)
        {
            var json = JsonConvert.SerializeObject(document, Formatting.Indented);
            return json.Replace("\r\n", "\n").Replace("\r", "\n");
        }
    }
}
