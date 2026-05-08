using System;
using System.Collections.Generic;
using System.IO;
using System.Security;
using System.Text;
using System.Text.RegularExpressions;
using Hidano.RuntimeDisplaySelector.Internal;
using Newtonsoft.Json;
using UnityEngine;

namespace Hidano.RuntimeDisplaySelector
{
    /// <summary>
    /// Newtonsoft.Json をバックエンドとする <see cref="IAssignmentStore"/> 具象実装。
    /// Save / Load / Restore の 3 つの API を一箇所にカプセル化する。
    /// </summary>
    /// <remarks>
    /// <para>
    /// 既定保存先 <see cref="Application.streamingAssetsPath"/> 配下の <see cref="DefaultFileName"/>
    /// はで警告されている通り、インストール先 (例: Windows の
    /// <c>Program Files</c> 配下にインストールされたスタンドアロンビルド) によっては
    /// 書き込み不可となる場合がある。書き込み不可環境では
    /// Save / Load / Restore の <c>filePath</c> 引数に <see cref="Application.persistentDataPath"/>
    /// 配下の絶対パスを指定して切り替えることを推奨する。
    /// </para>
    /// <para>
    /// v0.1.0 では Camera アサインのみを保存・復元の対象とし、RenderTexture アサインは
    /// ノートおよび 8 節 (初版 0.1.0 提供範囲) に従い out of scope である
    ///。RenderTexture の永続化は将来のマイナーバージョン
    /// (v0.2.x 以降) で対応予定であり、本クラスの API シグネチャは将来的に互換を維持したまま
    /// 拡張される計画である。
    /// </para>
    /// <para>
    /// 自動復元 / 手動復元のモード切替や起動タイミング制御はの
    /// 責務であり、本クラスは Restore / Load の同期 API を提供するのみの責務分離となっている
    ///
    /// </para>
    /// </remarks>
    public sealed class JsonAssignmentStore : IAssignmentStore
    {
        /// <summary>
        /// 既定保存先ファイル名 (<see cref="Application.streamingAssetsPath"/> 配下に配置される)
        ///。Save / Load / Restore の <c>filePath</c> 引数に
        /// <c>null</c> を渡した場合に <see cref="Application.streamingAssetsPath"/> と結合して
        /// 既定ターゲットを構築する。
        /// </summary>
        public const string DefaultFileName = "runtime-display-selector.json";

        /// <summary>
        /// 本実装が対応する JSON スキーマのバージョン番号 (現行は <c>1</c> 固定)。
        /// Save 時はこの値を <c>Version</c> フィールドに書き出し、Load 時は <c>Version != 1</c>
        /// のドキュメントをスキーマ非互換ガードとして拒否し空コレクションを返す
        ///。マイグレーション機構は対象外であり、
        /// 将来要件として別 spec で扱う。
        /// </summary>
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
        /// <see cref="JsonAssignmentStore"/> の新しいインスタンスを生成する。
        /// </summary>
        /// <param name="displayAssigner">復元時のアサイン再適用に用いる Port。<c>null</c> 不可。</param>
        /// <param name="displayInfoProvider">復元時の論理ディスプレイ番号有効性検証に用いる Port。<c>null</c> 不可。</param>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="displayAssigner"/> または <paramref name="displayInfoProvider"/> が <c>null</c> の場合。
        /// 契約違反は fail-fast として通知し、ログは出力しない。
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
        /// アサイン情報を JSON ファイルへ保存する。
        /// </summary>
        /// <param name="records">
        /// 保存対象のレコード列。<c>null</c> 不可。
        /// </param>
        /// <param name="filePath">
        /// 保存先ファイルの絶対パス。<c>null</c> の場合は <see cref="Application.streamingAssetsPath"/> 配下の
        /// <see cref="DefaultFileName"/> を既定ターゲットとする。空文字は契約違反として
        /// <see cref="ArgumentException"/> を投げる。
        /// 既定ターゲット (<see cref="Application.streamingAssetsPath"/> 配下) はインストール先によって
        /// 書き込み不可となる場合があるため、書き込み不可環境では
        /// 本引数に <see cref="Application.persistentDataPath"/> 配下の絶対パスを指定して切り替える運用を
        /// 推奨する。本実装は path override に追加のディレクトリ制限を課さない。
        /// </param>
        /// <returns>
        /// 書き込み成功時 <c>true</c>。<see cref="IOException"/> / <see cref="UnauthorizedAccessException"/>
        /// <see cref="SecurityException"/> / <see cref="PathTooLongException"/>
        /// <see cref="DirectoryNotFoundException"/> 等の I/O 系例外が発生した場合は
        /// 例外を呼び出し元へ伝播させず、<see cref="Debug.LogError(object)"/> を 1 回出力した上で
        /// <c>false</c> を返す。失敗通知は戻り値 <c>false</c> + <c>LogError</c> の
        /// 組み合わせのみで行い、契約違反 (<see cref="ArgumentNullException"/> / <see cref="ArgumentException"/>)
        /// 以外の例外を呼び出し元へ伝播させない。一時ファイル <c>{filePath}.tmp</c> は best-effort で
        /// 削除し、既存ファイルがある状況で原子的リネームの直前に失敗しても既存ファイルは元の内容を保持する。
        ///
        /// </returns>
        /// <remarks>
        /// v0.1.0 のスコープ制約として、<see cref="AssignmentRecord.CameraPath"/> が空または
        /// <c>null</c> のレコード (RenderTexture アサイン相当) は JSON 出力から除外され、
        /// 除外件数が 1 件以上のときは <see cref="Debug.LogWarning(object)"/> を 1 回だけ出力する
        ///。除外 0 件のときは警告を出さない。
        /// RenderTexture アサインの永続化は v0.1.0 では out of scope であり、将来のマイナー
        /// バージョン (v0.2.x 以降) で対応予定である。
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
        /// アサイン情報を JSON ファイルから読み込む。
        /// </summary>
        /// <param name="filePath">
        /// 読み込み元ファイルの絶対パス。<c>null</c> の場合は <see cref="Application.streamingAssetsPath"/>
        /// 配下の <see cref="DefaultFileName"/> を既定ターゲットとする。空文字は契約違反として
        /// <see cref="ArgumentException"/> を投げる。
        /// 既定ターゲット (<see cref="Application.streamingAssetsPath"/> 配下) はインストール先によって
        /// 読み取り不可となる場合があるため、Save と対になる形で
        /// 本引数に <see cref="Application.persistentDataPath"/> 配下の絶対パスを指定して切り替える運用を
        /// 推奨する。
        /// </param>
        /// <returns>
        /// 正常経路では JSON の <c>Records</c> 配列を <see cref="IReadOnlyList{T}"/> として返す。
        /// ファイル不存在は <see cref="Debug.LogWarning(object)"/> を 1 回出力した上で空リストを返す。
        /// JSON パース失敗 / 型不整合 (<see cref="JsonException"/>) は <see cref="Debug.LogError(object)"/>
        /// + 空リスト、<see cref="IOException"/> /
        /// <see cref="UnauthorizedAccessException"/> / <see cref="SecurityException"/> は
        /// <see cref="Debug.LogError(object)"/> + 空リスト を返し、いずれの非例外経路でも
        /// 例外は呼び出し元へ伝播させない。<c>Version</c> 欠落または <c>Version != 1</c> の場合は
        /// スキーマ非互換ガードとして <see cref="Debug.LogWarning(object)"/> + 空リストを返す。
        /// 失敗時の戻り値は常に非 <c>null</c> の空コレクションであり、呼び出し側は
        /// <c>null</c> ハンドリングを行う必要がない。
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

        /// <summary>
        /// アサイン情報を JSON ファイルから読み込み、現行 Scene の <see cref="Camera"/> へ
        /// 再アサインを試みる。
        /// </summary>
        /// <param name="filePath">
        /// 読み込み元ファイルの絶対パス。<c>null</c> の場合は <see cref="Application.streamingAssetsPath"/>
        /// 配下の <see cref="DefaultFileName"/> を既定ターゲットとする。空文字は契約違反として
        /// <see cref="ArgumentException"/> を投げる。
        /// 既定ターゲット (<see cref="Application.streamingAssetsPath"/> 配下) はインストール先によって
        /// 読み取り不可となる場合があるため、Save と対になる形で
        /// 本引数に <see cref="Application.persistentDataPath"/> 配下の絶対パスを指定して切り替える運用を
        /// 推奨する。
        /// </param>
        /// <returns>
        /// 復元結果のサマリ <see cref="RestoreResult"/>。
        /// 対象ファイルが存在しなかった場合は <c>RestoreResult(0, 0, LoadedFromDefaultState: true)</c>
        /// を即座に返す。
        /// 対象ファイルが存在した場合は (パース失敗 / Version 非互換 / I/O 例外で
        /// <see cref="Load(string)"/> が空リストを返すケースを含めて) <c>LoadedFromDefaultState=false</c>
        /// とし、<c>AppliedCount</c> / <c>SkippedCount</c> をレコード走査結果に応じて返す。
        /// </returns>
        /// <remarks>
        /// <para>
        /// レコード走査では以下の 4 種類のスキップ経路をハンドリングし、いずれの場合も
        /// <c>SkippedCount</c> を加算した上で次のレコードへ継続する:
        /// <list type="number">
        /// <item>
        /// <description>
        /// <see cref="AssignmentRecord.CameraPath"/> が空または <c>null</c> →
        /// <see cref="Debug.LogWarning(object)"/> を 1 回出力。
        /// </description>
        /// </item>
        /// <item>
        /// <description>
        /// <see cref="AssignmentRecord.DisplayIndex"/> が現時点の有効論理番号集合に含まれない →
        /// <see cref="Debug.LogWarning(object)"/> を 1 回出力。
        /// </description>
        /// </item>
        /// <item>
        /// <description>
        /// <see cref="AssignmentRecord.CameraPath"/> に対応する <see cref="Camera"/> が
        /// 現行ロードシーンから見つからない → <see cref="Debug.LogWarning(object)"/> を 1 回出力。
        /// </description>
        /// </item>
        /// <item>
        /// <description>
        /// <see cref="IDisplayAssigner.AssignCamera"/> が例外を投げた → catch して
        /// <see cref="Debug.LogError(object)"/> を 1 回出力。
        /// </description>
        /// </item>
        /// </list>
        /// </para>
        /// <para>
        /// 例外的に <see cref="IDisplayInfoProvider.GetDisplays"/> が伝播させた例外は catch せず
        /// 呼び出し元へ再 throw される。
        /// </para>
        /// <para>
        /// 自動復元 / 手動復元 のモード切替および起動タイミング制御 (シーンロード後に発火する等の
        /// Unity ライフサイクル統合) は本クラスの責務ではなく、 が設計する
        /// 起動フラグおよび Facade MonoBehaviour 側で制御される。本クラスは Restore の同期 API を提供する責務のみを持ち、フラグの所有 / 評価や
        /// 起動順序の決定は行わない。
        /// </para>
        /// <para>
        /// v0.1.0 では Camera アサインのみが復元対象であり、<see cref="AssignmentRecord.CameraPath"/>
        /// が空 / <c>null</c> のレコード (RenderTexture アサイン相当) はスキップされる
        ///。RenderTexture アサインの復元は将来のマイナーバージョン (v0.2.x 以降)
        /// で対応予定である。
        /// </para>
        /// </remarks>
        public RestoreResult Restore(string filePath = null)
        {
            if (filePath != null && filePath.Length == 0)
            {
                throw new ArgumentException(
                    "filePath は空文字を指定できない。null または非空の絶対パスを指定する。",
                    nameof(filePath));
            }

            var targetPath = ResolveTargetPath(filePath);
            var fileExisted = File.Exists(targetPath);

            var records = Load(filePath);

            if (!fileExisted)
            {
                return new RestoreResult(
                    appliedCount: 0,
                    skippedCount: 0,
                    loadedFromDefaultState: true);
            }

            if (records.Count == 0)
            {
                return new RestoreResult(
                    appliedCount: 0,
                    skippedCount: 0,
                    loadedFromDefaultState: false);
            }

            // : GetDisplays を Restore 1 回につき 1 度だけ呼び出し、
            // 下位層例外は呼び出し元へ再伝播させる (catch しない)。
            var validIndexSet = BuildValidLogicalIndexSet(_displayInfoProvider);

            //  / : Restore ループ内で 1 度だけ FindObjectsByType<Camera> を呼び、
            // 同一スナップショットを各レコードの逆引きで再利用する。
            var cameras = UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsSortMode.None);

            var appliedCount = 0;
            var skippedCount = 0;

            for (var i = 0; i < records.Count; i++)
            {
                var record = records[i];

                // (1) CameraPath empty / null
                if (record == null || string.IsNullOrEmpty(record.CameraPath))
                {
                    LogEmptyCameraPathSkip(record);
                    skippedCount++;
                    continue;
                }

                // (2) Invalid logical index
                if (!TryValidateLogicalIndex(record.CameraPath, record.DisplayIndex, validIndexSet))
                {
                    skippedCount++;
                    continue;
                }

                // (3) Camera unresolvable
                var camera = ResolveCameraByPath(record.CameraPath, cameras);
                if (camera == null)
                {
                    skippedCount++;
                    continue;
                }

                // (4) IDisplayAssigner.AssignCamera が例外を投げた場合
                var viewportRect = ToRect(record.ViewportRect);
                try
                {
                    _displayAssigner.AssignCamera(camera, record.DisplayIndex, viewportRect);
                    appliedCount++;
                }
                catch (Exception ex)
                {
                    LogAssignerException(record.CameraPath, record.DisplayIndex, ex);
                    skippedCount++;
                }
            }

            return new RestoreResult(
                appliedCount: appliedCount,
                skippedCount: skippedCount,
                loadedFromDefaultState: false);
        }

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
                " RenderTexture アサインは v0.1.0 では永続化されません。",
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
                "[JsonAssignmentStore] Load target file not found at '{0}'. Returning default empty assignments.",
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
                "[JsonAssignmentStore] Unsupported schema version '{0}' at '{1}'. Expected Version={2}. Returning default empty assignments.",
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
                // best-effort: 一時ファイル削除の失敗はログをさらに増やさない。
            }
        }

        /// <summary>
        /// <see cref="AssignmentRecord.ViewportRect"/> を <see cref="IDisplayAssigner.AssignCamera"/>
        /// 第 3 引数 <see cref="Rect"/>? へ変換する。
        /// <c>null</c> の場合は <c>null</c> をそのまま伝播し、既存 <see cref="Camera.rect"/> を変更しない意図を保持する。
        ///
        /// </summary>
        private static Rect? ToRect(ViewportRectValue? value)
        {
            if (!value.HasValue)
            {
                return null;
            }

            var v = value.Value;
            return new Rect(v.X, v.Y, v.Width, v.Height);
        }

        private static void LogEmptyCameraPathSkip(AssignmentRecord record)
        {
            var displayIndex = record == null
                ? "<null>"
                : record.DisplayIndex.ToString(System.Globalization.CultureInfo.InvariantCulture);
            Debug.LogWarning(string.Format(
                "[JsonAssignmentStore] Skipped restore for record with empty CameraPath (DisplayIndex={0}). " +
                "RenderTexture アサインは v0.1.0 では復元対象外。",
                displayIndex));
        }

        private static void LogAssignerException(string cameraPath, int displayIndex, Exception ex)
        {
            Debug.LogError(string.Format(
                "[JsonAssignmentStore] AssignCamera failed during restore for CameraPath '{0}' (DisplayIndex={1}). " +
                "{2}: {3}.",
                cameraPath ?? "<null>",
                displayIndex.ToString(System.Globalization.CultureInfo.InvariantCulture),
                ex.GetType().Name,
                ex.Message));
        }

        /// <summary>
        /// Restore 中に <see cref="IDisplayInfoProvider.GetDisplays"/> を 1 回だけ呼び出し、
        /// 戻り値から <see cref="DisplayInfo.Index"/> 集合を O(1) で引ける <see cref="HashSet{T}"/> を構築する。
        ///
        /// 下位層例外 (<paramref name="displayInfoProvider"/> からの例外) は意図的に伝播させ、
        /// 呼び出し元 (Restore) へ再 throw される。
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
        /// <paramref name="validIndexSet"/> に含まれるかを検証する。
        ///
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
                "[JsonAssignmentStore] Skipped restore for CameraPath '{0}'. Logical display index {1} is not currently valid. Valid indexes at this moment: {2}.",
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

        private const string DontDestroyOnLoadPathPrefix = "[DontDestroyOnLoad]/";

        private const string SceneNameSeparator = "::";

        private const char HierarchySeparator = '/';

        private static readonly CameraPathToken[] EmptyTokens = Array.Empty<CameraPathToken>();

        private static readonly Regex SiblingIndexSuffixRegex = new Regex(
            @"^(?<name>.+?)\[(?<idx>\d+)\]$",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);

        /// <summary>
        /// CameraPath 文字列から DontDestroyOnLoad プレフィックスの有無、加算シーン名、
        /// ヒエラルキートークン列 (各トークンは名前と兄弟インデックス) を抽出する内部パーサ
        ///
        /// </summary>
        /// <remarks>
        /// <para>
        /// 受理する書式はで pin された規則に従う:
        /// <list type="bullet">
        /// <item><c>Root/Camera</c> (基本パス)</item>
        /// <item><c>[DontDestroyOnLoad]/Root/Camera</c> (DontDestroyOnLoad プレフィックス)</item>
        /// <item><c>SceneName::Root/Camera</c> (加算シーン名プレフィックス)</item>
        /// <item><c>[DontDestroyOnLoad]/SceneName::Root/Camera</c> (両方併用)</item>
        /// <item><c>Root/Group/Camera[1]</c> (兄弟インデックス、0 始まり)</item>
        /// </list>
        /// </para>
        /// <para>
        /// 安全側倒しの方針として、<c>idx</c> 指定がない場合は 0 番目として扱い、
        /// 数値でない <c>[...]</c> 記法 (例: <c>Camera[abc]</c>, <c>Camera[]</c>) は
        /// 構文エラーとせず「名前の一部」と判定する。<c>::</c> は最初の <c>/</c>
        /// より手前に出現する場合のみ加算シーン名プレフィックスとして扱い、
        /// それ以降に現れる <c>::</c> はトークン名の一部として残す。
        /// パーサは副作用を持たず、<see cref="UnityEngine.SceneManagement.Scene"/> 等の
        /// Unity API を参照しない。
        /// </para>
        /// </remarks>
        /// <param name="cameraPath">解析対象の CameraPath 文字列。<c>null</c> や空文字も許容され、空のトークン列を返す。</param>
        /// <returns>抽出されたプレフィックス情報とトークン列。<c>Tokens</c> は常に非 <c>null</c>。</returns>
        internal static ParsedCameraPath ParseCameraPath(string cameraPath)
        {
            var hasDontDestroyOnLoad = false;
            string sceneName = null;
            var remaining = cameraPath ?? string.Empty;

            if (remaining.StartsWith(DontDestroyOnLoadPathPrefix, StringComparison.Ordinal))
            {
                hasDontDestroyOnLoad = true;
                remaining = remaining.Substring(DontDestroyOnLoadPathPrefix.Length);
            }

            var sceneSeparatorIndex = remaining.IndexOf(SceneNameSeparator, StringComparison.Ordinal);
            if (sceneSeparatorIndex >= 0)
            {
                var firstSlashIndex = remaining.IndexOf(HierarchySeparator);
                if (firstSlashIndex < 0 || sceneSeparatorIndex < firstSlashIndex)
                {
                    sceneName = remaining.Substring(0, sceneSeparatorIndex);
                    remaining = remaining.Substring(sceneSeparatorIndex + SceneNameSeparator.Length);
                }
            }

            if (remaining.Length == 0)
            {
                return new ParsedCameraPath(hasDontDestroyOnLoad, sceneName, EmptyTokens);
            }

            var segments = remaining.Split(HierarchySeparator);
            var tokens = new CameraPathToken[segments.Length];
            for (var i = 0; i < segments.Length; i++)
            {
                tokens[i] = ParseCameraPathToken(segments[i]);
            }
            return new ParsedCameraPath(hasDontDestroyOnLoad, sceneName, tokens);
        }

        private static CameraPathToken ParseCameraPathToken(string segment)
        {
            if (string.IsNullOrEmpty(segment))
            {
                return new CameraPathToken(segment ?? string.Empty, 0);
            }

            var match = SiblingIndexSuffixRegex.Match(segment);
            if (match.Success)
            {
                var name = match.Groups["name"].Value;
                if (name.Length > 0 && int.TryParse(
                        match.Groups["idx"].Value,
                        System.Globalization.NumberStyles.None,
                        System.Globalization.CultureInfo.InvariantCulture,
                        out var siblingIndex))
                {
                    return new CameraPathToken(name, siblingIndex);
                }
            }
            return new CameraPathToken(segment, 0);
        }

        /// <summary>
        /// CameraPath 解析結果の 1 ノード (名前 + 兄弟インデックス)。
        /// 兄弟インデックスは 0 始まりで、<c>name[idx]</c> 記法が無いトークンは <c>0</c> とする。
        ///
        /// </summary>
        internal readonly struct CameraPathToken : IEquatable<CameraPathToken>
        {
            public CameraPathToken(string name, int siblingIndex)
            {
                Name = name ?? string.Empty;
                SiblingIndex = siblingIndex;
            }

            public string Name { get; }

            public int SiblingIndex { get; }

            public bool Equals(CameraPathToken other)
            {
                return string.Equals(Name, other.Name, StringComparison.Ordinal)
                    && SiblingIndex == other.SiblingIndex;
            }

            public override bool Equals(object obj) => obj is CameraPathToken other && Equals(other);

            public override int GetHashCode()
            {
                unchecked
                {
                    return ((Name != null ? Name.GetHashCode() : 0) * 397) ^ SiblingIndex;
                }
            }

            public override string ToString()
            {
                return SiblingIndex == 0
                    ? Name ?? string.Empty
                    : (Name ?? string.Empty) + "[" + SiblingIndex.ToString(System.Globalization.CultureInfo.InvariantCulture) + "]";
            }
        }

        /// <summary>
        /// CameraPath 文字列のパース結果。
        /// </summary>
        /// <remarks>
        /// <para>
        /// <see cref="HasDontDestroyOnLoadPrefix"/> と <see cref="SceneName"/> は探索範囲の絞り込みに用いる
        ///。<see cref="Tokens"/> は <c>/</c> 区切りで分割されたヒエラルキートークン列で、
        /// 入力が空または DontDestroyOnLoad プレフィックスのみ / シーン名プレフィックスのみで終わる場合は空配列となる。
        /// </para>
        /// </remarks>
        internal readonly struct ParsedCameraPath
        {
            public ParsedCameraPath(
                bool hasDontDestroyOnLoadPrefix,
                string sceneName,
                IReadOnlyList<CameraPathToken> tokens)
            {
                HasDontDestroyOnLoadPrefix = hasDontDestroyOnLoadPrefix;
                SceneName = sceneName;
                Tokens = tokens ?? EmptyTokens;
            }

            public bool HasDontDestroyOnLoadPrefix { get; }

            public string SceneName { get; }

            public IReadOnlyList<CameraPathToken> Tokens { get; }
        }

        private const string DontDestroyOnLoadSceneName = "DontDestroyOnLoad";

        /// <summary>
        /// パース済み <see cref="ParsedCameraPath"/> と Restore ループでキャッシュされた
        /// <see cref="Camera"/> 列を入力として、現行ロードシーン + DontDestroyOnLoad シーンから
        /// 一致する <see cref="Camera"/> を逆引きする。
        /// </summary>
        /// <remarks>
        /// <para>
        /// 探索範囲はパース結果のプレフィックスに応じて以下のように決定論的に絞り込まれる
        ///:
        /// <list type="bullet">
        /// <item><c>[DontDestroyOnLoad]/</c> プレフィックスあり → DontDestroyOnLoad シーンのみ</item>
        /// <item><c>{sceneName}::</c> プレフィックスあり → 該当名のロード済みシーンのみ</item>
        /// <item>プレフィックスなし → 現在ロードされている全シーン (DontDestroyOnLoad を含む)</item>
        /// </list>
        /// 絞り込まれたシーンに属する各 <see cref="Camera"/> について、その <see cref="Transform"/> を
        /// ルートに向かって遡りながらトークン列を末尾から順に照合し、すべてのトークン (名前 + 兄弟インデックス)
        /// が一致した場合のみ成功とみなす。マッチした最初の <see cref="Camera"/> を返却する。
        /// </para>
        /// <para>
        /// 一致が見つからない場合は <c>null</c> を返し、CameraPath 文字列を含めた
        /// <see cref="Debug.LogWarning(object)"/> を 1 回出力する。
        /// 探索は副作用を持たず、GameObject ヒエラルキーや Camera コンポーネントを変更しない。
        /// </para>
        /// </remarks>
        /// <param name="cameraPath">逆引き対象の元 CameraPath 文字列 (ログ出力用)。</param>
        /// <param name="parsed">事前にパースされた <see cref="ParsedCameraPath"/>。</param>
        /// <param name="cameraCache">
        /// Restore ループで <see cref="UnityEngine.Object.FindObjectsByType{T}(FindObjectsSortMode)"/>
        /// により 1 度だけ取得されたシーン内 Camera の列。<c>null</c> の場合は空相当として扱う。
        /// </param>
        /// <returns>マッチした <see cref="Camera"/>。見つからない場合は <c>null</c>。</returns>
        internal static Camera ResolveCameraByPath(
            string cameraPath,
            ParsedCameraPath parsed,
            IReadOnlyList<Camera> cameraCache)
        {
            if (cameraCache == null || cameraCache.Count == 0 || parsed.Tokens.Count == 0)
            {
                LogCameraPathUnresolved(cameraPath);
                return null;
            }

            for (var i = 0; i < cameraCache.Count; i++)
            {
                var camera = cameraCache[i];
                if (camera == null)
                {
                    continue;
                }

                if (!IsCameraInScopedScene(camera, parsed))
                {
                    continue;
                }

                if (DoesCameraMatchTokens(camera, parsed.Tokens))
                {
                    return camera;
                }
            }

            LogCameraPathUnresolved(cameraPath);
            return null;
        }

        /// <summary>
        /// <see cref="ResolveCameraByPath(string, ParsedCameraPath, IReadOnlyList{Camera})"/> の
        /// パース込みオーバーロード。Restore ループ外 (テスト等) で 1 行で呼び出すための糖衣で、
        /// 内部で <see cref="ParseCameraPath(string)"/> を 1 回呼んだのち本体に委譲する。
        /// </summary>
        internal static Camera ResolveCameraByPath(
            string cameraPath,
            IReadOnlyList<Camera> cameraCache)
        {
            var parsed = ParseCameraPath(cameraPath);
            return ResolveCameraByPath(cameraPath, parsed, cameraCache);
        }

        private static bool IsCameraInScopedScene(Camera camera, ParsedCameraPath parsed)
        {
            var gameObject = camera.gameObject;
            if (gameObject == null)
            {
                return false;
            }

            var scene = gameObject.scene;
            if (!scene.IsValid())
            {
                return false;
            }

            var sceneName = scene.name;
            var isDontDestroyOnLoad = string.Equals(
                sceneName, DontDestroyOnLoadSceneName, StringComparison.Ordinal);

            if (parsed.HasDontDestroyOnLoadPrefix)
            {
                return isDontDestroyOnLoad;
            }

            if (parsed.SceneName != null)
            {
                return string.Equals(sceneName, parsed.SceneName, StringComparison.Ordinal);
            }

            return true;
        }

        private static bool DoesCameraMatchTokens(
            Camera camera,
            IReadOnlyList<CameraPathToken> tokens)
        {
            var transform = camera.transform;
            for (var i = tokens.Count - 1; i >= 0; i--)
            {
                if (transform == null)
                {
                    return false;
                }

                var token = tokens[i];
                if (!string.Equals(transform.name, token.Name, StringComparison.Ordinal))
                {
                    return false;
                }

                if (GetSiblingIndexAmongSameName(transform) != token.SiblingIndex)
                {
                    return false;
                }

                transform = transform.parent;
            }

            return transform == null;
        }

        private static int GetSiblingIndexAmongSameName(Transform target)
        {
            var name = target.name;
            var parent = target.parent;
            if (parent == null)
            {
                var scene = target.gameObject.scene;
                if (!scene.IsValid())
                {
                    return -1;
                }

                var roots = scene.GetRootGameObjects();
                var index = 0;
                for (var i = 0; i < roots.Length; i++)
                {
                    var root = roots[i];
                    if (ReferenceEquals(root, target.gameObject))
                    {
                        return index;
                    }
                    if (string.Equals(root.name, name, StringComparison.Ordinal))
                    {
                        index++;
                    }
                }
                return -1;
            }

            var sameNameIndex = 0;
            var childCount = parent.childCount;
            for (var i = 0; i < childCount; i++)
            {
                var child = parent.GetChild(i);
                if (ReferenceEquals(child, target))
                {
                    return sameNameIndex;
                }
                if (string.Equals(child.name, name, StringComparison.Ordinal))
                {
                    sameNameIndex++;
                }
            }
            return -1;
        }

        private static void LogCameraPathUnresolved(string cameraPath)
        {
            Debug.LogWarning(string.Format(
                "[JsonAssignmentStore] Skipped restore for CameraPath '{0}'. " +
                "No matching Camera was found in the currently loaded scenes.",
                cameraPath ?? "<null>"));
        }
    }
}
