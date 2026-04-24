namespace Hidano.RuntimeDisplaySelector
{
    /// <summary>
    /// アサイン情報の永続化操作を表す Port (抽象)。
    /// JSON 以外のフォーマットや保存先 (StreamingAssets / persistentDataPath 等) への切り替えを
    /// 破壊的変更なしに行えるよう、保存先パスをオプションとして受け取るシグネチャを提供する
    /// (Req 7.1 / 7.2 / FR-07 / FR-08 / FR-09)。
    /// 具象実装は <c>assignment-persistence</c> spec で提供され、Newtonsoft.Json
    /// (<c>com.unity.nuget.newtonsoft-json</c>) を用いた JSON シリアライズが想定されるが、
    /// 依存は具象実装側に閉じており、本 Port 自体は <c>Newtonsoft.Json</c> を参照しない (Req 7.8)。
    /// <para>
    /// 本インターフェースはピュア C# 抽象であり、<see cref="UnityEngine.MonoBehaviour"/> /
    /// <see cref="UnityEngine.ScriptableObject"/> を継承しない (Req 10.1)。
    /// EditMode テストではインメモリ等のモック実装を注入することで Unity ライフサイクル非依存に検証可能である (Req 12.2)。
    /// </para>
    /// </summary>
    public interface IAssignmentStore
    {
        /// <summary>
        /// アサイン情報を保存する (FR-07)。
        /// <para>
        /// <b>契約</b>:
        /// </para>
        /// <list type="bullet">
        ///   <item>
        ///     <description>
        ///       <paramref name="path"/> が <c>null</c> の場合、具象実装は自身が定義する既定パス
        ///       (例: <c>Application.streamingAssetsPath</c> 配下の <c>runtime-display-selector.json</c>) に保存する (Req 7.2 / FR-09)。
        ///       既定パスの具体値は <c>assignment-persistence</c> spec の責務であり、本 Port 自体は規定しない。
        ///     </description>
        ///   </item>
        ///   <item>
        ///     <description>
        ///       <paramref name="records"/> が <c>null</c> の場合は契約違反とみなし、具象実装は
        ///       <see cref="System.ArgumentNullException"/> を投げてよい。空リストは契約上有効であり、
        ///       保存結果として「アサインなし」を表現する空ファイルまたは空配列が書き出される (Req 7.1 / 7.7)。
        ///     </description>
        ///   </item>
        ///   <item>
        ///     <description>
        ///       書き込みに失敗した場合 (ディスク容量不足 / 書き込み権限不足 / パス不正 等)、具象実装は
        ///       例外を呼び出し側に伝播させず、明示的なエラーログ (<c>UnityEngine.Debug.LogError</c> 等) を出力する (Req 7.6 / FR-09)。
        ///       呼び出し側が成功・失敗を区別する必要がある場合は、将来の拡張で戻り値を追加する破壊的変更として扱う。
        ///     </description>
        ///   </item>
        ///   <item>
        ///     <description>
        ///       <paramref name="records"/> の順序は呼び出し側が決定し、具象実装は入力順を保持して永続化する責務を負う (D-6 参照)。
        ///     </description>
        ///   </item>
        /// </list>
        /// </summary>
        /// <param name="records">
        /// 保存対象のアサインレコード列。<c>null</c> 不可 (具象実装は契約違反として例外を投げてよい)。空リストは許容。
        /// </param>
        /// <param name="path">
        /// 保存先ファイルパス。<c>null</c> の場合は具象実装の既定パスが用いられる (Req 7.2)。
        /// </param>
        void Save(System.Collections.Generic.IReadOnlyList<AssignmentRecord> records, string path = null);

        /// <summary>
        /// アサイン情報を復元する (FR-08)。
        /// <para>
        /// <b>契約</b>:
        /// </para>
        /// <list type="bullet">
        ///   <item>
        ///     <description>
        ///       <paramref name="path"/> が <c>null</c> の場合、具象実装は自身が定義する既定パスから読み込む (Req 7.2 / FR-09)。
        ///     </description>
        ///   </item>
        ///   <item>
        ///     <description>
        ///       対象ファイルが存在しない、または JSON パースに失敗した場合、具象実装は例外を呼び出し側に伝播させず、
        ///       ログ出力のみを行い、既定状態である空リストを返す (Req 7.5 / FR-08)。
        ///       これは「初回起動時はアサインなしで続行する」「破損ファイルで起動不能に陥らない」という
        ///       起動信頼性を優先する設計決定である。
        ///     </description>
        ///   </item>
        ///   <item>
        ///     <description>
        ///       戻り値は <see cref="System.Collections.Generic.IReadOnlyList{T}"/> として公開され、
        ///       <c>null</c> になることはない (アサインが存在しない場合・失敗時はいずれも空リスト)。
        ///       呼び出し側はコレクションを書き換えてはならない。
        ///     </description>
        ///   </item>
        ///   <item>
        ///     <description>
        ///       <see cref="Save(System.Collections.Generic.IReadOnlyList{AssignmentRecord}, string)"/> が
        ///       成功した同一 <paramref name="path"/> に対する本メソッドは、シリアライザ (Newtonsoft.Json) の可逆性の範囲で
        ///       同等のレコード列を返すことを期待する (ラウンドトリップ整合)。
        ///     </description>
        ///   </item>
        /// </list>
        /// </summary>
        /// <param name="path">
        /// 読み込み元ファイルパス。<c>null</c> の場合は具象実装の既定パスが用いられる (Req 7.2)。
        /// </param>
        /// <returns>
        /// 読み込まれた <see cref="AssignmentRecord"/> の読み取り専用リスト。
        /// ファイル未存在 / パース失敗 / アサインなしの場合は空リスト。<c>null</c> ではない。
        /// </returns>
        System.Collections.Generic.IReadOnlyList<AssignmentRecord> Load(string path = null);
    }
}
