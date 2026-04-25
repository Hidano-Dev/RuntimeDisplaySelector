using Newtonsoft.Json;

namespace Hidano.RuntimeDisplaySelector.Internal
{
    /// <summary>
    /// JSON ルートオブジェクト (Version + Records[]) の Newtonsoft マッピング DTO (assignment-persistence Req 2.2 / 2.3 / 2.4)。
    /// 本 spec の内部実装詳細であり公開サーフェスには露出しない。
    /// </summary>
    /// <remarks>
    /// <para>
    /// JSON フィールド名は <see cref="JsonPropertyAttribute"/> によりリネーム耐性を確保し、
    /// シリアライザ既定設定 (<c>TypeNameHandling = None</c>) と <c>Formatting.Indented</c> の組合せで
    /// UTF-8 (BOM なし) + LF 改行 + 2 スペースインデントで書き出される (Req 2.5)。
    /// </para>
    /// <para>
    /// <see cref="Version"/> は v0.1.0 で <c>1</c> 固定。値検証は
    /// <see cref="JsonAssignmentStore.Load(string)"/> 側で行う (Req 2.6)。
    /// </para>
    /// </remarks>
    internal sealed class PersistedAssignmentDocument
    {
        /// <summary>JSON スキーマバージョン識別子。v0.1.0 では <c>1</c> 固定 (Req 2.3)。</summary>
        [JsonProperty("Version")]
        public int Version { get; set; }

        /// <summary>
        /// アサインレコード配列。既定値は空配列 (Newtonsoft 逆直列化時に
        /// <c>Records</c> フィールドが欠落していても <c>null</c> 化しないことを保証する)。
        /// </summary>
        [JsonProperty("Records")]
        public AssignmentRecord[] Records { get; set; } = System.Array.Empty<AssignmentRecord>();
    }
}
