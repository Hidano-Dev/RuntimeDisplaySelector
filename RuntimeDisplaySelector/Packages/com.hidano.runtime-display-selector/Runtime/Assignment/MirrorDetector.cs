using UnityEngine;

namespace Hidano.RuntimeDisplaySelector
{
    /// <summary>
    /// 同一 <see cref="Camera"/> インスタンスが 2 以上の論理ディスプレイ番号にアサインされる
    /// 状況 (= ミラー送出) の検知ロジック (タスク 9.1)。
    /// </summary>
    /// <remarks>
    /// <para>
    /// 検知は <see cref="AssignmentSlotTable"/> の副次インデックス
    /// (<see cref="AssignmentSlotTable.GetCameraLogicalIndexes"/>: Camera → 論理番号集合) に基づき
    /// O(1) で判定する (Req 7.1 / 7.5 / D-6 / design line 228)。
    /// </para>
    /// <para>
    /// 「ミラー送出」とは、同一 Camera インスタンスが 2 以上の異なる論理ディスプレイ番号に
    /// 既に並行アサインされている状態を指す。検知方針は <c>==</c> 参照一致 (
    /// <see cref="System.Object.ReferenceEquals(object, object)"/> 相当) で行い、
    /// <see cref="System.Object.Equals(object)"/> オーバーライドには依存しない (design line 228)。
    /// </para>
    /// <para>
    /// 本検知は「新規アサインがミラー送出を構成するか」の判断に用いる。
    /// <see cref="WouldBeMirror"/> は新規 <c>(camera, newLogicalIndex)</c> を加えた結果として
    /// 「同一 Camera が 2 以上の論理番号で参照される」状態に遷移するか否かを返す。
    /// 既存スロットに同一 (camera, newLogicalIndex) ペアが含まれる場合 (重複アサイン) は
    /// 新規追加とみなさず、その論理番号自体は他論理番号集合からの除外対象として扱う
    /// (= 同じ Camera が <c>newLogicalIndex</c> 以外の論理番号にもアサインされていれば true)。
    /// </para>
    /// <para>
    /// 本クラスは状態を持たない純関数の集合であり、Unity ライフサイクルに依存しない (Req 11.1 / 11.2)。
    /// Tests アセンブリ (<c>InternalsVisibleTo</c>) からのみ参照可能な internal 型として配置し、
    /// Runtime 公開 API サーフェスには出現しない (Req 11.4)。
    /// </para>
    /// </remarks>
    internal static class MirrorDetector
    {
        /// <summary>
        /// 新規 <c>(camera, newLogicalIndex)</c> アサインがミラー送出を構成するか判定する (Req 7.1 / 7.5)。
        /// </summary>
        /// <param name="slots">現在のアサイン状態テーブル。<c>null</c> 不可。</param>
        /// <param name="camera">アサイン対象 Camera。<c>null</c> 不可 (呼び出し側で検証済み前提)。</param>
        /// <param name="newLogicalIndex">新規にアサインする論理ディスプレイ番号。</param>
        /// <returns>
        /// 同一 <paramref name="camera"/> が <paramref name="newLogicalIndex"/> 以外の
        /// 論理番号にも既にアサインされている場合 <c>true</c>。それ以外は <c>false</c>。
        /// </returns>
        /// <exception cref="System.ArgumentNullException">
        /// <paramref name="slots"/> または <paramref name="camera"/> が <c>null</c> の場合。
        /// </exception>
        public static bool WouldBeMirror(
            AssignmentSlotTable slots,
            Camera camera,
            int newLogicalIndex)
        {
            if (slots == null)
            {
                throw new System.ArgumentNullException(nameof(slots));
            }
            if (ReferenceEquals(camera, null))
            {
                throw new System.ArgumentNullException(nameof(camera));
            }

            var existing = slots.GetCameraLogicalIndexes(camera);
            foreach (var idx in existing)
            {
                if (idx != newLogicalIndex)
                {
                    return true;
                }
            }
            return false;
        }
    }
}
