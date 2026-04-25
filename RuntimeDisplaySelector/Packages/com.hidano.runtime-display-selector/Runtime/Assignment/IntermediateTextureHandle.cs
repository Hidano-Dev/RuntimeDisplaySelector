using UnityEngine;

namespace Hidano.RuntimeDisplaySelector
{
    /// <summary>
    /// ミラー送出時に確保される中間 <see cref="RenderTexture"/> と参照カウントの組
    /// (タスク 9.2 / Req 7.1 / 7.2 / 7.6)。
    /// </summary>
    /// <remarks>
    /// <para>
    /// <see cref="MirrorIntermediateManager"/> 内部で 1 Camera あたり高々 1 つ保持される。
    /// 解像度およびフォーマットは <see cref="MirrorIntermediateManager.EnsureMirrorTexture"/>
    /// 初回呼び出し時に決定し、以降の異解像度アサインでもリサイズしない (R-C / design line 543)。
    /// </para>
    /// <para>
    /// <see cref="OriginalTargetTexture"/> はミラー化前の <see cref="Camera.targetTexture"/> 値を
    /// 退避し、参照カウントが 0 に戻った時点 (タスク 9.6 / Req 7.6) で復元するために用いる。
    /// </para>
    /// <para>
    /// 本クラスは Tests アセンブリ (<c>InternalsVisibleTo</c>) からのみ参照可能な internal 型として
    /// 配置し、Runtime 公開 API サーフェスには出現しない (Req 11.4)。
    /// </para>
    /// </remarks>
    internal sealed class IntermediateTextureHandle
    {
        /// <summary>確保された中間 RenderTexture (1 Camera につき 1 つ)。</summary>
        public RenderTexture Rt { get; }

        /// <summary>中間 RT の Width (ピクセル、初回確保時に固定)。</summary>
        public int Width { get; }

        /// <summary>中間 RT の Height (ピクセル、初回確保時に固定)。</summary>
        public int Height { get; }

        /// <summary>
        /// ミラー化前の <see cref="Camera.targetTexture"/> 値の退避先。
        /// 参照カウントが 0 に戻った時点で <see cref="Camera.targetTexture"/> をこの値に復元する
        /// (タスク 9.6 の責務)。
        /// </summary>
        public RenderTexture OriginalTargetTexture { get; }

        /// <summary>
        /// 中間 RT を参照しているミラー送出論理番号の総数。
        /// <see cref="IncrementRef"/> / <see cref="DecrementRef"/> で操作する。
        /// </summary>
        public int RefCount { get; private set; }

        public IntermediateTextureHandle(
            RenderTexture rt,
            int width,
            int height,
            RenderTexture originalTargetTexture)
        {
            Rt = rt;
            Width = width;
            Height = height;
            OriginalTargetTexture = originalTargetTexture;
            RefCount = 0;
        }

        /// <summary>参照カウントを 1 増やす。</summary>
        public void IncrementRef()
        {
            RefCount++;
        }

        /// <summary>
        /// 参照カウントを 1 減らす。減算後 <see cref="RefCount"/> が 0 に到達した場合 <c>true</c>。
        /// </summary>
        public bool DecrementRef()
        {
            if (RefCount > 0)
            {
                RefCount--;
            }
            return RefCount == 0;
        }
    }
}
