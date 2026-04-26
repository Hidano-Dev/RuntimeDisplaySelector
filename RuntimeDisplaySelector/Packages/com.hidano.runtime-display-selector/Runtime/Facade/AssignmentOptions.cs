using UnityEngine;

namespace Hidano.RuntimeDisplaySelector
{
    /// <summary>
    /// Facade (<c>RuntimeDisplaySelector</c>) の <c>AssignCameraToDisplay</c> 公開 API に
    /// 渡す追加パラメータを束ねる不変値型 (Req 7.6 / 9.3 / D-12)。
    /// </summary>
    /// <remarks>
    /// <para>
    /// 写像契約 (Req 9.3 / display-assignment Req 2.3 / Req 2.4 / D-8 と整合):
    /// <list type="bullet">
    /// <item><description><see cref="ViewportRect"/> が <c>null</c> ⇒ 下位層 <c>IDisplayAssigner</c> へ <c>Rect?</c> として <c>null</c> を渡し、Camera の <c>rect</c> を変更しない。</description></item>
    /// <item><description><see cref="ViewportRect"/> が値あり ⇒ 当該 <see cref="UnityEngine.Rect"/> 値を <c>Rect?</c> として渡す。</description></item>
    /// <item><description><see cref="BroadcastResolution"/> が <c>null</c> ⇒ 下位層が決定する既定解像度を使用 (通常 / ミラー経路ともに <c>Camera.pixelWidth × Camera.pixelHeight</c>)。</description></item>
    /// <item><description><see cref="BroadcastResolution"/> が値あり (各成分 &gt; 0) ⇒ 内部取り込み <see cref="UnityEngine.RenderTexture"/> をその解像度で確保する。Built-in Render Pipeline 経路と全 Mirror 経路に適用される。SRP (URP/HDRP) の単一 Camera 経路 (KlakSpout の <c>CaptureMethod.Camera</c>) は KlakSpout 内部 buffer の自動サイズ決定に従うため、本値は無視される (将来拡張余地)。</description></item>
    /// </list>
    /// </para>
    /// <para>
    /// <see cref="Default"/> は両フィールド <c>null</c> を返す共通インスタンスであり、オプション省略時の慣用形として利用する。
    /// </para>
    /// </remarks>
    public readonly struct AssignmentOptions
    {
        /// <summary>
        /// アサイン時に Camera へ適用する ViewportRect。
        /// <c>null</c> の場合は Camera の <c>rect</c> を変更しない (display-assignment D-8)。
        /// </summary>
        public Rect? ViewportRect { get; }

        /// <summary>
        /// 送出 RT (内部取り込み <see cref="RenderTexture"/> およびミラー中間 RT) の解像度上書き。
        /// <c>null</c> の場合は <see cref="Camera.pixelWidth"/> / <see cref="Camera.pixelHeight"/> を採用する。
        /// 両成分が正のときのみ有効。0 以下の値は <c>null</c> と同等に扱う。
        /// </summary>
        public Vector2Int? BroadcastResolution { get; }

        /// <summary>
        /// <see cref="AssignmentOptions"/> を構築する (ViewportRect のみ指定する旧シグネチャ互換)。
        /// </summary>
        /// <param name="viewportRect">アサイン時に Camera へ適用する ViewportRect。<c>null</c> なら未指定 (Camera 既存値を保持)。</param>
        public AssignmentOptions(Rect? viewportRect)
            : this(viewportRect, null)
        {
        }

        /// <summary>
        /// <see cref="AssignmentOptions"/> を構築する (ViewportRect + BroadcastResolution 両方指定可能)。
        /// </summary>
        /// <param name="viewportRect">アサイン時に Camera へ適用する ViewportRect。<c>null</c> なら未指定。</param>
        /// <param name="broadcastResolution">送出 RT 解像度上書き。<c>null</c> なら既定 (Camera 解像度) を使用する。</param>
        public AssignmentOptions(Rect? viewportRect, Vector2Int? broadcastResolution)
        {
            ViewportRect = viewportRect;
            BroadcastResolution = broadcastResolution;
        }

        /// <summary>
        /// 全フィールド未指定を表す既定インスタンス (オプション未指定時の慣用形、Req 7.6)。
        /// </summary>
        public static AssignmentOptions Default => new AssignmentOptions(null, null);
    }
}
