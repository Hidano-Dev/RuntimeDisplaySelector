using UnityEngine;

namespace Hidano.RuntimeDisplaySelector
{
    /// <summary>
    /// 論理ディスプレイ番号 1 件に対応する内部アサインスロットの抽象基底 (タスク 4.1)。
    /// <para>
    /// 派生型は <see cref="CameraSlot"/> または <see cref="RenderTextureSlot"/> のいずれかであり、
    /// 同一論理番号に対して両者が同時に存在することはない (Req 7.5 / 8.4 排他性契約)。
    /// 種別の差し替えは <see cref="AssignmentSlotTable"/> 経由で実施され、
    /// <see cref="DisplayAssigner"/> は差し替え前に下位層 (<see cref="ISpoutSenderStore.Release"/>) を
    /// 先行呼び出しすることで Camera ↔ RenderTexture 切替時のセンダー解放契約 (Req 3.7 / 6.4) を満たす。
    /// </para>
    /// </summary>
    /// <remarks>
    /// 本型は Tests アセンブリ (<c>InternalsVisibleTo</c>) からのみ参照可能な internal 抽象であり、
    /// Runtime 公開 API サーフェスには出現しない (Req 11.4)。
    /// </remarks>
    internal abstract class AssignmentSlot
    {
        /// <summary>本スロットが対応する 0 始まりの論理ディスプレイ番号。</summary>
        public int LogicalIndex { get; }

        protected AssignmentSlot(int logicalIndex)
        {
            LogicalIndex = logicalIndex;
        }
    }

    /// <summary>
    /// Camera モードでアサインされた論理番号スロット (タスク 4.1)。
    /// </summary>
    /// <remarks>
    /// <see cref="ViewportRect"/> は Camera モード時のみ意味を持ち、未指定 (<c>null</c>) のときは
    /// 既存 <c>Camera.rect</c> を維持する意図 (Req 2.4)、指定時はその値を <c>Camera.rect</c> に反映する
    /// 意図 (Req 2.3 / 4.1) を表す。<see cref="CameraPath"/> は <see cref="CameraPathResolver"/> で
    /// 解決された決定的識別子 (Req 9.8) を保持する。
    /// </remarks>
    internal sealed class CameraSlot : AssignmentSlot
    {
        /// <summary>アサイン対象 Camera。<c>null</c> 不可 (呼び出し側で検証済み前提)。</summary>
        public Camera Camera { get; }

        /// <summary>
        /// Camera のビューポート Rect (<c>Camera.rect</c> 相当)。<c>null</c> は「未指定」を表す (Req 2.4 / 4.1)。
        /// </summary>
        public Rect? ViewportRect { get; }

        /// <summary>
        /// <see cref="CameraPathResolver"/> で解決された Camera 識別子文字列 (Req 9.8)。
        /// クエリ API <c>GetAssignments</c> の <see cref="AssignmentRecord.CameraPath"/> として
        /// 利用される。
        /// </summary>
        public string CameraPath { get; }

        public CameraSlot(int logicalIndex, Camera camera, Rect? viewportRect, string cameraPath)
            : base(logicalIndex)
        {
            Camera = camera;
            ViewportRect = viewportRect;
            CameraPath = cameraPath;
        }
    }

    /// <summary>
    /// RenderTexture モードでアサインされた論理番号スロット (タスク 4.1)。
    /// </summary>
    /// <remarks>
    /// RenderTexture モードは <see cref="ViewportRect"/> 概念を持たない (Req 3.3) ため、Rect は保持しない。
    /// </remarks>
    internal sealed class RenderTextureSlot : AssignmentSlot
    {
        /// <summary>アサイン対象 RenderTexture。<c>null</c> 不可 (呼び出し側で検証済み前提)。</summary>
        public RenderTexture RenderTexture { get; }

        public RenderTextureSlot(int logicalIndex, RenderTexture renderTexture)
            : base(logicalIndex)
        {
            RenderTexture = renderTexture;
        }
    }
}
