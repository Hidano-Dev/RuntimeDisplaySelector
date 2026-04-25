namespace Hidano.RuntimeDisplaySelector.Internal
{
    /// <summary>
    /// JSON ルートオブジェクト (Version + Records[]) の Newtonsoft マッピング DTO (assignment-persistence Req 2.2 / 2.3 / 2.4)。
    /// 本 spec の内部実装詳細であり公開サーフェスには露出しない。
    /// </summary>
    internal sealed class PersistedAssignmentDocument
    {
        public int Version { get; set; }

        public AssignmentRecord[] Records { get; set; } = System.Array.Empty<AssignmentRecord>();
    }
}
