namespace Hidano.RuntimeDisplaySelector
{
    /// <summary>
    /// アサイン情報の永続化対象レコード。
    /// <see cref="IAssignmentStore"/> により Newtonsoft.Json でシリアライズ / デシリアライズ可能であることを前提とし、
    /// 不変性は「新インスタンス生成パターン (With-style)」で担保される (D-6)。
    /// <para>
    /// <see cref="CameraPath"/> はシーンルートから <c>'/'</c> 区切りのヒエラルキーパスとして Camera を識別する (D-3)。
    /// 重複パス / <c>DontDestroyOnLoad</c> / 加算シーン時の解決規則は本 spec のスコープ外であり、
    /// <c>display-assignment</c> spec に委譲される (D-7)。
    /// </para>
    /// <para>
    /// <see cref="SenderName"/> が <c>null</c> の場合、呼び出し側は <see cref="SenderNamingPolicy"/> の既定テンプレート
    /// (<c>"{Prefix}{Index}"</c>, 既定プリフィックス <c>"RuntimeDisplaySelector_Display_"</c>) を用いて
    /// センダー名を解決することを契約とする。
    /// </para>
    /// </summary>
    public sealed class AssignmentRecord
    {
        /// <summary>
        /// シーンルートから <c>'/'</c> 区切りのヒエラルキーパス (Camera 識別子)。
        /// コンストラクタは <c>null</c> を <see cref="string.Empty"/> に正規化するのみで、
        /// 空文字や重複の解釈は <c>display-assignment</c> spec の責務である。
        /// </summary>
        public string CameraPath { get; }

        /// <summary>0 始まりの論理ディスプレイ番号。</summary>
        public int DisplayIndex { get; }

        /// <summary>
        /// ViewportRect (<c>Camera.rect</c> 相当)。
        /// <c>null</c> の場合は「既存の <c>Camera.rect</c> を変更しない」意図を示す (FR-06 / Req 6.3)。
        /// </summary>
        public ViewportRectValue? ViewportRect { get; }

        /// <summary>
        /// センダー名のカスタマイズ値。<c>null</c> の場合は呼び出し側で
        /// <see cref="SenderNamingPolicy"/> の既定テンプレートに従ってセンダー名が解決される (FR-04)。
        /// </summary>
        public string SenderName { get; }

        /// <summary>
        /// <see cref="AssignmentRecord"/> を生成する。Newtonsoft.Json からのデシリアライズでも本コンストラクタが呼び出される。
        /// </summary>
        /// <param name="cameraPath">Camera を識別するヒエラルキーパス。<c>null</c> は空文字に正規化される。</param>
        /// <param name="displayIndex">0 始まりの論理ディスプレイ番号。</param>
        /// <param name="viewportRect">ViewportRect。<c>null</c> は既存 <c>Camera.rect</c> を保持する意図を表す。</param>
        /// <param name="senderName">センダー名の上書き値。<c>null</c> のとき既定テンプレートで解決される。</param>
        [Newtonsoft.Json.JsonConstructor]
        public AssignmentRecord(
            string cameraPath,
            int displayIndex,
            ViewportRectValue? viewportRect,
            string senderName)
        {
            CameraPath = cameraPath ?? string.Empty;
            DisplayIndex = displayIndex;
            ViewportRect = viewportRect;
            SenderName = senderName;
        }

        /// <summary>
        /// <see cref="ViewportRect"/> を差し替えた新しい <see cref="AssignmentRecord"/> を返す。
        /// 元インスタンスは変更されない (不変性担保)。<c>null</c> を渡すと既存 <c>Camera.rect</c> を保持する意図となる。
        /// </summary>
        public AssignmentRecord WithViewportRect(ViewportRectValue? viewportRect)
            => new AssignmentRecord(CameraPath, DisplayIndex, viewportRect, SenderName);

        /// <summary>
        /// <see cref="SenderName"/> を差し替えた新しい <see cref="AssignmentRecord"/> を返す。
        /// 元インスタンスは変更されない (不変性担保)。<c>null</c> を渡すと既定テンプレート解決に戻す意図となる。
        /// </summary>
        public AssignmentRecord WithSenderName(string senderName)
            => new AssignmentRecord(CameraPath, DisplayIndex, ViewportRect, senderName);
    }
}
