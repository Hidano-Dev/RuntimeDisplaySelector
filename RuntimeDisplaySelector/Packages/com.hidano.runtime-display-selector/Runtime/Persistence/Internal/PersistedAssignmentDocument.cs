using Newtonsoft.Json;

namespace Hidano.RuntimeDisplaySelector.Internal
{
    /// <summary>
    /// JSON ルートオブジェクト (Version + Records[]) の Newtonsoft マッピング DTO
    /// (assignment-persistence Req 2.2 / 2.3 / 2.4 / D-8)。
    /// </summary>
    /// <remarks>
    /// <para>
    /// JSON レイアウトは単一のルートオブジェクトとして
    /// <c>{ "Version": &lt;int&gt;, "Records": [&lt;AssignmentRecord&gt;...] }</c> の 2 フィールド構造を持ち、
    /// v0.1.0 では <see cref="Version"/> を <c>1</c> に固定する (assignment-persistence Req 2.2 / 2.3 / D-8)。
    /// <see cref="Records"/> は <see cref="AssignmentRecord"/> の配列であり、レコードが 1 件もない
    /// 場合は空配列としてシリアライズされる (<see langword="null"/> ではない)。
    /// </para>
    /// <para>
    /// JSON フィールド名は <see cref="JsonPropertyAttribute"/> によりリネーム耐性を確保し、
    /// シリアライザ既定設定 (<c>TypeNameHandling = None</c>) と <c>Formatting.Indented</c> の組合せで
    /// UTF-8 (BOM なし) + LF 改行 + 2 スペースインデントで書き出される
    /// (assignment-persistence Req 2.5 / D-16)。
    /// </para>
    /// <para>
    /// <see cref="Version"/> の値検証 (<c>!= 1</c> の拒否) は
    /// <see cref="JsonAssignmentStore.Load(string)"/> 側で行い、本型自体はバージョン非互換時の
    /// ガードロジックを保持しない (assignment-persistence Req 2.6)。
    /// </para>
    /// <para>
    /// 本型は <c>internal sealed class</c> として宣言されており、本 spec の内部実装詳細である。
    /// パッケージ公開サーフェスには露出させず、外部利用者は <see cref="JsonAssignmentStore"/>
    /// の Save / Load / Restore API および <see cref="AssignmentRecord"/> 値型を経由してのみ
    /// 永続化フォーマットと相互作用する (assignment-persistence Req 1.7 / 11.5)。
    /// </para>
    /// </remarks>
    internal sealed class PersistedAssignmentDocument
    {
        /// <summary>
        /// JSON スキーマバージョン識別子 (assignment-persistence Req 2.3 / D-8)。
        /// v0.1.0 出力では <c>1</c> 固定で書き出され、Load 時に <c>1</c> 以外の値が観測された場合
        /// (フィールド欠落で既定値 <c>0</c> となるケースを含む) は
        /// <see cref="JsonAssignmentStore.Load(string)"/> がスキーマ非互換と判定し
        /// 空リストを返す (assignment-persistence Req 2.6)。
        /// </summary>
        [JsonProperty("Version")]
        public int Version { get; set; }

        /// <summary>
        /// アサインレコード配列 (assignment-persistence Req 2.2 / 2.4 / D-8)。
        /// <see cref="AssignmentRecord"/> の <c>CameraPath</c> / <c>DisplayIndex</c> /
        /// <c>ViewportRect</c> / <c>SenderName</c> をそのまま JSON フィールドとして保持する。
        /// 既定値は空配列であり、Newtonsoft 逆直列化時に <c>Records</c> フィールドが欠落していても
        /// <see langword="null"/> 化しないことを保証する (assignment-persistence Req 2.4 / 9.5)。
        /// </summary>
        [JsonProperty("Records")]
        public AssignmentRecord[] Records { get; set; } = System.Array.Empty<AssignmentRecord>();
    }
}
