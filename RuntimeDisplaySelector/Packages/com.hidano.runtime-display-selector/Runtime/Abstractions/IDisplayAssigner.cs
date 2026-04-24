namespace Hidano.RuntimeDisplaySelector
{
    /// <summary>
    /// <see cref="UnityEngine.Camera"/> または <see cref="UnityEngine.RenderTexture"/> を
    /// 論理ディスプレイ番号にアサインする操作の Port (抽象)。
    /// 具象実装は <c>display-assignment</c> spec で提供され、本 spec ではシグネチャと契約のみを固定する (Req 6.8)。
    /// <para>
    /// 本インターフェースはピュア C# 抽象であり、<see cref="UnityEngine.MonoBehaviour"/> /
    /// <see cref="UnityEngine.ScriptableObject"/> を継承しない (Req 10.1)。
    /// EditMode テストではモック実装を注入することで Unity ライフサイクル非依存に検証可能である (Req 12.2)。
    /// </para>
    /// <para>
    /// <b>永続化対象に関する注意</b>: <see cref="AssignRenderTexture(UnityEngine.RenderTexture, int)"/>
    /// で追加されるアサインはランタイム限定であり、<c>IAssignmentStore</c> による永続化の対象外である
    /// (0.1.0 では Camera のみ永続化対象 / FR-07, design.md Risks)。
    /// 具象実装はこの境界を <see cref="GetCurrentAssignments"/> の返却値や
    /// <c>IAssignmentStore</c> への受け渡しの実装で担保する責務を持つ。
    /// </para>
    /// </summary>
    public interface IDisplayAssigner
    {
        /// <summary>
        /// <see cref="UnityEngine.Camera"/> を論理ディスプレイ番号にアサインする (FR-02)。
        /// <para>
        /// <b>契約</b>:
        /// </para>
        /// <list type="bullet">
        ///   <item>
        ///     <description>
        ///       <paramref name="viewportRect"/> が <c>null</c> の場合、既存の <c>Camera.rect</c> を
        ///       変更してはならない (Req 6.3 / FR-06)。値が与えられた場合は具象実装が
        ///       <c>Camera.rect</c> へ反映する責務を持つ。
        ///     </description>
        ///   </item>
        ///   <item>
        ///     <description>
        ///       無効な論理ディスプレイ番号 (負値、または
        ///       <see cref="IDisplayInfoProvider.GetDisplays"/> が返す範囲外) が与えられた場合、
        ///       具象実装は例外 (<see cref="System.ArgumentOutOfRangeException"/> 等) を投げる契約とする (Req 6.6)。
        ///     </description>
        ///   </item>
        ///   <item>
        ///     <description>
        ///       同一 <paramref name="displayIndex"/> に対して複数 <see cref="UnityEngine.Camera"/> を
        ///       <paramref name="viewportRect"/> 分割でアサインする利用形態を許容する (Req 6.7 / FR-05 / FR-06)。
        ///       この場合、単一の Spout センダーに対する ViewportRect 合成として扱われる (具象実装の責務)。
        ///     </description>
        ///   </item>
        ///   <item>
        ///     <description>
        ///       <paramref name="camera"/> が <c>null</c> の場合、具象実装は
        ///       <see cref="System.ArgumentNullException"/> を投げる契約とする。
        ///     </description>
        ///   </item>
        /// </list>
        /// </summary>
        /// <param name="camera">送出対象の Camera。<c>null</c> 不可。</param>
        /// <param name="displayIndex">0 始まりの論理ディスプレイ番号。</param>
        /// <param name="viewportRect">
        /// ViewportRect (<c>Camera.rect</c> 相当)。<c>null</c> の場合は既存 <c>Camera.rect</c> を変更しない意図を表す (FR-06)。
        /// </param>
        void AssignCamera(UnityEngine.Camera camera, int displayIndex, UnityEngine.Rect? viewportRect = null);

        /// <summary>
        /// <see cref="UnityEngine.RenderTexture"/> を論理ディスプレイ番号にアサインする (FR-03)。
        /// <para>
        /// 本メソッドで追加されたアサインは <c>IAssignmentStore</c> による永続化の対象外であり
        /// (0.1.0 では Camera のみ永続化 / FR-07)、ランタイム内でのみ有効である。
        /// 無効な <paramref name="displayIndex"/> / <c>null</c> の <paramref name="texture"/> に対する契約は
        /// <see cref="AssignCamera(UnityEngine.Camera, int, UnityEngine.Rect?)"/> に準ずる (Req 6.6)。
        /// </para>
        /// </summary>
        /// <param name="texture">送出対象の RenderTexture。<c>null</c> 不可。</param>
        /// <param name="displayIndex">0 始まりの論理ディスプレイ番号。</param>
        void AssignRenderTexture(UnityEngine.RenderTexture texture, int displayIndex);

        /// <summary>
        /// 指定された論理ディスプレイ番号に対する現行アサインを解除する (FR-05 / Req 6.4)。
        /// <para>
        /// 該当アサインが存在しない場合は no-op とし、具象実装は例外を投げてはならない。
        /// 本メソッド完了後、同一 <paramref name="displayIndex"/> に紐付くレコードは
        /// <see cref="GetCurrentAssignments"/> の戻り値から除外される。
        /// </para>
        /// </summary>
        /// <param name="displayIndex">0 始まりの論理ディスプレイ番号。</param>
        void Unassign(int displayIndex);

        /// <summary>
        /// 現在のアサイン状態を読み取り専用コレクションとして返す (Req 6.5)。
        /// <para>
        /// <b>契約</b>:
        /// </para>
        /// <list type="bullet">
        ///   <item>
        ///     <description>
        ///       戻り値が <c>null</c> になることはない。アサインが存在しない場合は空リストを返す。
        ///     </description>
        ///   </item>
        ///   <item>
        ///     <description>
        ///       要素の順序は <see cref="AssignmentRecord.DisplayIndex"/> の昇順とする (契約)。
        ///       同一 <see cref="AssignmentRecord.DisplayIndex"/> 内で複数 Camera が
        ///       ViewportRect 分割でアサインされている場合 (Req 6.7)、それらの要素間の順序は具象実装に委ねられる。
        ///     </description>
        ///   </item>
        ///   <item>
        ///     <description>
        ///       戻り値は <see cref="System.Collections.Generic.IReadOnlyList{T}"/> として公開され、
        ///       呼び出し側はコレクションを書き換えてはならない。各 <see cref="AssignmentRecord"/> は不変である。
        ///     </description>
        ///   </item>
        /// </list>
        /// </summary>
        /// <returns>
        /// <see cref="AssignmentRecord.DisplayIndex"/> 昇順に並んだ
        /// <see cref="AssignmentRecord"/> の読み取り専用リスト。<c>null</c> ではない。
        /// </returns>
        System.Collections.Generic.IReadOnlyList<AssignmentRecord> GetCurrentAssignments();
    }
}
