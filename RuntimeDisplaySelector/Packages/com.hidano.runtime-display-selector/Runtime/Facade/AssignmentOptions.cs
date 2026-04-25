using UnityEngine;

namespace Hidano.RuntimeDisplaySelector
{
    /// <summary>
    /// Facade (<c>RuntimeDisplaySelector</c>) の <c>AssignCameraToDisplay</c> 公開 API に
    /// 渡す追加パラメータを束ねる不変値型 (Req 7.6 / 9.3 / D-12)。
    /// </summary>
    /// <remarks>
    /// <para>
    /// 現状フィールドは <see cref="ViewportRect"/> のみだが、将来の拡張
    /// (例: <c>SenderNamingPolicy</c> 上書き) を見据えて <c>readonly struct</c> として
    /// 定義し、構築後不変かつ値セマンティクスを維持する。新フィールド追加時はオーバーロード
    /// コンストラクタの追加で対応し、既存利用者の呼び出しを破壊しない (design.md
    /// AssignmentOptions Invariants 行)。
    /// </para>
    /// <para>
    /// 写像契約 (Req 9.3 / display-assignment Req 2.3 / Req 2.4 / D-8 と整合):
    /// <list type="bullet">
    /// <item><description><see cref="ViewportRect"/> が <c>null</c> ⇒ 下位層 <c>IDisplayAssigner</c> へ <c>Rect?</c> として <c>null</c> を渡し、Camera の <c>rect</c> を変更しない。</description></item>
    /// <item><description><see cref="ViewportRect"/> が値あり ⇒ 当該 <see cref="UnityEngine.Rect"/> 値を <c>Rect?</c> として渡す。</description></item>
    /// </list>
    /// </para>
    /// <para>
    /// <see cref="Default"/> は <see cref="ViewportRect"/> == <c>null</c> を返す共通インスタンスであり、
    /// オプション省略時の慣用形として利用する。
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
        /// <see cref="AssignmentOptions"/> を構築する。
        /// </summary>
        /// <param name="viewportRect">アサイン時に Camera へ適用する ViewportRect。<c>null</c> なら未指定 (Camera 既存値を保持)。</param>
        public AssignmentOptions(Rect? viewportRect)
        {
            ViewportRect = viewportRect;
        }

        /// <summary>
        /// <see cref="ViewportRect"/> == <c>null</c> を表す既定インスタンス。
        /// オプション未指定時の慣用形として利用する (Req 7.6)。
        /// </summary>
        public static AssignmentOptions Default => new AssignmentOptions(null);
    }
}
