using System;
using System.Collections.Generic;
using System.IO;
using System.Security;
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

        private static readonly IReadOnlyList<AssignmentRecord> EmptyRecords =
            Array.AsReadOnly(Array.Empty<AssignmentRecord>());

        private static readonly JsonSerializerSettings LoadSerializerSettings = new JsonSerializerSettings
        {
            MissingMemberHandling = MissingMemberHandling.Ignore,
        };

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
        /// アサイン情報を JSON ファイルへ保存する (assignment-persistence Req 2.5 / 3.1〜3.5 / 4.1〜4.7 / 9.1 / 9.2)。
        /// </summary>
        /// <param name="records">
        /// 保存対象のレコード列。<c>null</c> 不可 (契約違反は <see cref="ArgumentNullException"/> で fail-fast、Req 4.5)。
        /// </param>
        /// <param name="filePath">
        /// 保存先ファイルの絶対パス。<c>null</c> の場合は <see cref="Application.streamingAssetsPath"/> 配下の
        /// <see cref="DefaultFileName"/> を既定ターゲットとする (Req 3.1 / 3.2)。空文字は契約違反として
        /// <see cref="ArgumentException"/> を投げる。
        /// </param>
        /// <returns>
        /// 書き込み成功時 <c>true</c>。<see cref="IOException"/> / <see cref="UnauthorizedAccessException"/>
        /// / <see cref="SecurityException"/> / <see cref="PathTooLongException"/>
        /// / <see cref="DirectoryNotFoundException"/> 等の I/O 系例外が発生した場合は
        /// 例外を呼び出し元へ伝播させず、<see cref="Debug.LogError(object)"/> を 1 回出力した上で
        /// <c>false</c> を返す (Req 4.2 / 4.3 / 4.7)。一時ファイル <c>{filePath}.tmp</c> は best-effort で
        /// 削除し、既存ファイルがある状況で原子的リネームの直前に失敗しても既存ファイルは元の内容を保持する
        /// (Req 4.6)。
        /// </returns>
        /// <remarks>
        /// v0.1.0 のスコープ制約として、<see cref="AssignmentRecord.CameraPath"/> が空または
        /// <c>null</c> のレコード (RenderTexture アサイン相当) は JSON 出力から除外され、
        /// 除外件数が 1 件以上のときは <see cref="Debug.LogWarning(object)"/> を 1 回だけ出力する
        /// (Req 9.1 / 9.2)。除外 0 件のときは警告を出さない。
        /// </remarks>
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
            var tempPath = targetPath + ".tmp";

            var filteredRecords = FilterRecordsForPersistence(records, out var excludedCount);
            if (excludedCount > 0)
            {
                LogRenderTextureScopeWarning(excludedCount);
            }

            try
            {
                EnsureDirectoryExists(targetPath);

                var document = BuildDocument(filteredRecords);
                var json = SerializeWithLfNewlines(document);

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
            catch (IOException ex)
            {
                LogSaveFailure(ex, targetPath);
                TryDeleteTempFile(tempPath);
                return false;
            }
            catch (UnauthorizedAccessException ex)
            {
                LogSaveFailure(ex, targetPath);
                TryDeleteTempFile(tempPath);
                return false;
            }
            catch (SecurityException ex)
            {
                LogSaveFailure(ex, targetPath);
                TryDeleteTempFile(tempPath);
                return false;
            }
        }

        /// <summary>
        /// アサイン情報を JSON ファイルから読み込む (assignment-persistence Req 2.6 / 2.7 / 3.1 / 3.2 / 3.3 /
        /// 5.1〜5.7)。
        /// </summary>
        /// <param name="filePath">
        /// 読み込み元ファイルの絶対パス。<c>null</c> の場合は <see cref="Application.streamingAssetsPath"/>
        /// 配下の <see cref="DefaultFileName"/> を既定ターゲットとする (Req 3.1 / 3.2)。空文字は契約違反として
        /// <see cref="ArgumentException"/> を投げる (Req 5.5 と整合する fail-fast)。
        /// </param>
        /// <returns>
        /// 正常経路では JSON の <c>Records</c> 配列を <see cref="IReadOnlyList{T}"/> として返す (Req 5.6)。
        /// ファイル不存在は <see cref="Debug.LogWarning(object)"/> を 1 回出力した上で空リストを返す (Req 5.1)。
        /// JSON パース失敗 / 型不整合 (<see cref="JsonException"/>) は <see cref="Debug.LogError(object)"/>
        /// + 空リスト (Req 2.7 / 5.2)、<see cref="IOException"/> /
        /// <see cref="UnauthorizedAccessException"/> / <see cref="SecurityException"/> は
        /// <see cref="Debug.LogError(object)"/> + 空リスト (Req 5.3) を返し、いずれの非例外経路でも
        /// 例外は呼び出し元へ伝播させない (Req 5.4)。<c>Version</c> 欠落または <c>Version != 1</c> の場合は
        /// スキーマ非互換ガードとして <see cref="Debug.LogWarning(object)"/> + 空リストを返す (Req 2.6)。
        /// 戻り値は常に非 <c>null</c> である (Req 5.7)。
        /// </returns>
        public IReadOnlyList<AssignmentRecord> Load(string filePath = null)
        {
            if (filePath != null && filePath.Length == 0)
            {
                throw new ArgumentException(
                    "filePath は空文字を指定できない。null または非空の絶対パスを指定する。",
                    nameof(filePath));
            }

            var targetPath = ResolveTargetPath(filePath);

            if (!File.Exists(targetPath))
            {
                LogLoadFileMissing(targetPath);
                return EmptyRecords;
            }

            string json;
            try
            {
                json = File.ReadAllText(targetPath, Utf8NoBom);
            }
            catch (IOException ex)
            {
                LogLoadFailure(ex, targetPath);
                return EmptyRecords;
            }
            catch (UnauthorizedAccessException ex)
            {
                LogLoadFailure(ex, targetPath);
                return EmptyRecords;
            }
            catch (SecurityException ex)
            {
                LogLoadFailure(ex, targetPath);
                return EmptyRecords;
            }

            PersistedAssignmentDocument document;
            try
            {
                document = JsonConvert.DeserializeObject<PersistedAssignmentDocument>(json, LoadSerializerSettings);
            }
            catch (JsonException ex)
            {
                LogLoadFailure(ex, targetPath);
                return EmptyRecords;
            }

            if (document == null)
            {
                LogUnsupportedSchemaVersion(targetPath, versionPresent: false, version: 0);
                return EmptyRecords;
            }

            if (document.Version != CurrentSchemaVersion)
            {
                LogUnsupportedSchemaVersion(targetPath, versionPresent: true, version: document.Version);
                return EmptyRecords;
            }

            var records = document.Records ?? Array.Empty<AssignmentRecord>();
            return Array.AsReadOnly(records);
        }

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

        private static IReadOnlyList<AssignmentRecord> FilterRecordsForPersistence(
            IReadOnlyList<AssignmentRecord> records,
            out int excludedCount)
        {
            var filtered = new List<AssignmentRecord>(records.Count);
            var excluded = 0;
            for (var i = 0; i < records.Count; i++)
            {
                var record = records[i];
                if (record == null || string.IsNullOrEmpty(record.CameraPath))
                {
                    excluded++;
                    continue;
                }

                filtered.Add(record);
            }

            excludedCount = excluded;
            return filtered;
        }

        private static void LogRenderTextureScopeWarning(int excludedCount)
        {
            Debug.LogWarning(string.Format(
                "[JsonAssignmentStore] {0} 件のレコードに CameraPath が無いため Save 対象から除外しました。" +
                " RenderTexture アサインは v0.1.0 では永続化されません (Req 9.1 / 9.2)。",
                excludedCount));
        }

        private static string SerializeWithLfNewlines(PersistedAssignmentDocument document)
        {
            var json = JsonConvert.SerializeObject(document, Formatting.Indented);
            return json.Replace("\r\n", "\n").Replace("\r", "\n");
        }

        private static void LogSaveFailure(Exception ex, string targetPath)
        {
            Debug.LogError(string.Format(
                "[JsonAssignmentStore] Save failed for path '{0}'. {1}: {2}",
                targetPath,
                ex.GetType().Name,
                ex.Message));
        }

        private static void LogLoadFileMissing(string targetPath)
        {
            Debug.LogWarning(string.Format(
                "[JsonAssignmentStore] Load target file not found at '{0}'. Returning default empty assignments (Req 5.1).",
                targetPath));
        }

        private static void LogLoadFailure(Exception ex, string targetPath)
        {
            Debug.LogError(string.Format(
                "[JsonAssignmentStore] Load failed for path '{0}'. {1}: {2}",
                targetPath,
                ex.GetType().Name,
                ex.Message));
        }

        private static void LogUnsupportedSchemaVersion(string targetPath, bool versionPresent, int version)
        {
            var versionDescription = versionPresent
                ? version.ToString(System.Globalization.CultureInfo.InvariantCulture)
                : "<missing>";
            Debug.LogWarning(string.Format(
                "[JsonAssignmentStore] Unsupported schema version '{0}' at '{1}'. Expected Version={2}. Returning default empty assignments (Req 2.6).",
                versionDescription,
                targetPath,
                CurrentSchemaVersion));
        }

        private static void TryDeleteTempFile(string tempPath)
        {
            try
            {
                if (File.Exists(tempPath))
                {
                    File.Delete(tempPath);
                }
            }
            catch
            {
                // best-effort: 一時ファイル削除の失敗はログをさらに増やさない (Req 4.6)。
            }
        }

        /// <summary>
        /// Restore 中に <see cref="IDisplayInfoProvider.GetDisplays"/> を 1 回だけ呼び出し、
        /// 戻り値から <see cref="DisplayInfo.Index"/> 集合を O(1) で引ける <see cref="HashSet{T}"/> を構築する
        /// (assignment-persistence Req 8.1 / 8.4)。
        /// 下位層例外 (<paramref name="displayInfoProvider"/> からの例外) は意図的に伝播させ、
        /// 呼び出し元 (Restore) へ再 throw される (Req 8.5)。
        /// </summary>
        internal static HashSet<int> BuildValidLogicalIndexSet(IDisplayInfoProvider displayInfoProvider)
        {
            var displays = displayInfoProvider.GetDisplays();
            var set = new HashSet<int>();
            if (displays == null)
            {
                return set;
            }

            for (var i = 0; i < displays.Count; i++)
            {
                set.Add(displays[i].Index);
            }
            return set;
        }

        /// <summary>
        /// レコードの論理ディスプレイ番号 <paramref name="displayIndex"/> が
        /// <paramref name="validIndexSet"/> に含まれるかを検証する
        /// (assignment-persistence Req 8.2 / 8.3)。
        /// 含まれる場合は <c>true</c> を返し副作用を持たない。含まれない場合は
        /// <see cref="Debug.LogWarning(object)"/> 1 回 (CameraPath / 無効番号 / 検証時点で有効な番号範囲) を
        /// 出力した上で <c>false</c> を返す。
        /// </summary>
        internal static bool TryValidateLogicalIndex(
            string cameraPath,
            int displayIndex,
            HashSet<int> validIndexSet)
        {
            if (validIndexSet.Contains(displayIndex))
            {
                return true;
            }

            LogInvalidLogicalIndex(cameraPath, displayIndex, validIndexSet);
            return false;
        }

        private static void LogInvalidLogicalIndex(
            string cameraPath,
            int invalidIndex,
            HashSet<int> validIndexSet)
        {
            Debug.LogWarning(string.Format(
                "[JsonAssignmentStore] Skipped restore for CameraPath '{0}'. Logical display index {1} is not currently valid. Valid indexes at this moment: {2} (Req 8.3).",
                cameraPath ?? "<null>",
                invalidIndex.ToString(System.Globalization.CultureInfo.InvariantCulture),
                FormatValidIndexRange(validIndexSet)));
        }

        private static string FormatValidIndexRange(HashSet<int> validIndexSet)
        {
            if (validIndexSet.Count == 0)
            {
                return "[]";
            }

            var sorted = new List<int>(validIndexSet);
            sorted.Sort();

            var sb = new StringBuilder();
            sb.Append('[');
            for (var i = 0; i < sorted.Count; i++)
            {
                if (i > 0)
                {
                    sb.Append(", ");
                }
                sb.Append(sorted[i].ToString(System.Globalization.CultureInfo.InvariantCulture));
            }
            sb.Append(']');
            return sb.ToString();
        }
    }
}
