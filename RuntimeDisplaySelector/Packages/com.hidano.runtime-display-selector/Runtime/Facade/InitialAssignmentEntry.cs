using UnityEngine;

namespace Hidano.RuntimeDisplaySelector
{
    /// <summary>
    /// Facade (<c>RuntimeDisplaySelector</c>) の Inspector フィールド <c>InitialAssignments</c>
    /// を構成する serializable な 1 要素。
    /// </summary>
    /// <remarks>
    /// <para>
    /// 4 つのフィールド (<see cref="camera"/> / <see cref="displayIndex"/> /
    /// <see cref="useViewportRect"/> / <see cref="viewportRect"/>) を <c>[SerializeField]</c>
    /// で公開し、Unity Inspector の既定 PropertyDrawer で編集できる構造とする
    /// (カスタム Drawer は Out of scope)。Camera フィールドは Prefab アセット参照と
    /// シーン内オブジェクト参照のいずれも許容する。
    /// </para>
    /// <para>
    /// 適用時の写像 は次のとおり:
    /// <list type="bullet">
    /// <item><description><see cref="useViewportRect"/> == <c>true</c> ⇒ <see cref="viewportRect"/> を <c>Rect?</c> として <c>IDisplayAssigner.AssignCamera</c> へ渡す。</description></item>
    /// <item><description><see cref="useViewportRect"/> == <c>false</c> ⇒ <see cref="viewportRect"/> の値に関わらず <c>null</c> を渡す。</description></item>
    /// </list>
    /// 実際の <c>IDisplayAssigner</c> 呼び出しエンジンは Facade 側 で実装され、
    /// 本 struct は値保持と写像契約 (本クラス XML doc) のみを担う。
    /// </para>
    /// <para>
    /// Prefab メタ上の <c>InitialAssignments</c> リストは要素 0 で初期化される。
    /// 利用者が Inspector 上で要素を追加した場合、各フィールドの既定値は次のとおり:
    /// <see cref="camera"/> = <c>null</c>、<see cref="displayIndex"/> = <c>0</c>、
    /// <see cref="useViewportRect"/> = <c>false</c>、<see cref="viewportRect"/> = <c>Rect(0, 0, 1, 1)</c>
    ///。なお C# の <c>default(InitialAssignmentEntry)</c> は <see cref="viewportRect"/>
    /// が <c>Rect(0, 0, 0, 0)</c> となる点に注意 (Inspector で要素追加した場合のみ
    /// <c>(0, 0, 1, 1)</c> が適用される、)。
    /// </para>
    /// <para>
    /// <see cref="camera"/> が <c>null</c> の要素は適用時にスキップされ <c>LogWarning</c> が
    /// 1 件出力される。Prefab 保存時に null 要素が残っていても壊れない契約。
    /// </para>
    /// </remarks>
    [System.Serializable]
    public struct InitialAssignmentEntry
    {
        /// <summary>
        /// アサイン対象の <see cref="UnityEngine.Camera"/> 参照。
        /// <c>null</c> の場合は適用時にスキップ + <c>LogWarning</c> 1 件。
        /// </summary>
        [SerializeField]
        public Camera camera;

        /// <summary>
        /// 論理ディスプレイ番号。
        /// が割り振る論理番号と 1 対 1 対応する。
        /// </summary>
        [SerializeField]
        public int displayIndex;

        /// <summary>
        /// <see cref="viewportRect"/> を有効化するフラグ。
        /// <c>true</c> の場合のみ <see cref="viewportRect"/> 値が <c>IDisplayAssigner</c> へ
        /// <c>Rect?</c> として渡され、<c>false</c> の場合は <c>null</c> が渡される。
        /// </summary>
        [SerializeField]
        public bool useViewportRect;

        /// <summary>
        /// <see cref="useViewportRect"/> == <c>true</c> 時のみ有効な ViewportRect 値。
        /// Inspector 上で要素を追加した際の既定値は <c>Rect(0, 0, 1, 1)</c> (画面全体)。
        /// </summary>
        [SerializeField]
        public Rect viewportRect;
    }
}
