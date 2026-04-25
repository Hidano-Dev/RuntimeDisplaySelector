using UnityEditor;

namespace Hidano.RuntimeDisplaySelector.Editor
{
    /// <summary>
    /// <see cref="RuntimeDisplaySelector"/> 用 CustomEditor の雛形 (entry-point-facade tasks.md
    /// タスク 9.1)。Editor アセンブリ (`Hidano.RuntimeDisplaySelector.Editor`) に配置することで、
    /// Runtime アセンブリ (`Hidano.RuntimeDisplaySelector`) に <c>UnityEditor</c> 名前空間依存を
    /// 持ち込まない (Req 8.1 / Req 13.5 / package-foundation Req 2.7).
    /// </summary>
    /// <remarks>
    /// <para>
    /// 本ファイルは Red フェーズの最小実装であり、<see cref="OnInspectorGUI"/> は
    /// <see cref="UnityEditor.Editor.DrawDefaultInspector"/> のみを呼ぶ。Inspector 上の
    /// ディスプレイ一覧表示 (Edit Mode 一時 <c>IDisplayInfoProvider</c> / Play Mode
    /// <c>RuntimeDisplaySelector.Current.DisplayInfoProvider</c> 経由) は次タスク 9.2 で実装し、
    /// 例外 catch + <c>HelpBox</c> 表示は次々タスク 9.3 で実装する (Req 8.2 〜 8.6).
    /// </para>
    /// <para>
    /// 本クラスは <c>internal</c> + <c>sealed</c> である。<c>internal</c> は本 Editor アセンブリ外
    /// (Runtime / 他パッケージ) からの参照を禁止する境界保証 (Req 13.5 / D-13)、<c>sealed</c> は
    /// CustomEditor サブクラス化による予期せぬ Inspector 描画上書きの禁止を意図する。
    /// </para>
    /// </remarks>
    [CustomEditor(typeof(RuntimeDisplaySelector))]
    internal sealed class RuntimeDisplaySelectorEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
        }
    }
}
