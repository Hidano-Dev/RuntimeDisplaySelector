namespace Hidano.RuntimeDisplaySelector
{
    /// <summary>
    /// OS が認識しているディスプレイを列挙する Port (抽象)。
    /// 具象実装は <c>display-info-provider</c> spec で提供され、本 spec ではシグネチャと契約のみを固定する。
    /// <para>
    /// 本インターフェースはピュア C# 抽象であり、<see cref="UnityEngine.MonoBehaviour"/> /
    /// <see cref="UnityEngine.ScriptableObject"/> を継承しない (Req 10.1)。
    /// EditMode テストではモック実装を注入することで Unity ライフサイクル非依存に検証可能である (Req 12.2)。
    /// </para>
    /// </summary>
    public interface IDisplayInfoProvider
    {
        /// <summary>
        /// 現在 OS が認識しているディスプレイの読み取り専用一覧を返す。
        /// <para>
        /// <b>契約</b>:
        /// </para>
        /// <list type="bullet">
        ///   <item>
        ///     <description>
        ///       本メソッドは呼び出すたびに、その時点での最新ディスプレイ構成を返す (Req 4.3)。
        ///       戻り値はスナップショットであり、後続の構成変化を反映するイベントは発火しない。
        ///     </description>
        ///   </item>
        ///   <item>
        ///     <description>
        ///       戻り値が <c>null</c> になることはない。ディスプレイが 1 つも存在しない場合は空リストを返す。
        ///     </description>
        ///   </item>
        ///   <item>
        ///     <description>
        ///       戻り値の要素インデックス <c>i</c> と要素 <see cref="DisplayInfo.Index"/> は常に一致する (Req 4.8)。
        ///       要素は <see cref="DisplayInfo.Index"/> の昇順 (0 始まり) で並ぶ。
        ///     </description>
        ///   </item>
        ///   <item>
        ///     <description>
        ///       OS から <see cref="DisplayInfo.Name"/> が取得できない場合、具象実装は空文字ではなく
        ///       説明的な代替文字列 (例: <c>"Unknown Display 0"</c>) を設定する責務を負う (Req 4.6)。
        ///       本インターフェース自体は代替文字列の具体値を規定しない。
        ///     </description>
        ///   </item>
        ///   <item>
        ///     <description>
        ///       戻り値は <see cref="System.Collections.Generic.IReadOnlyList{T}"/> として公開され、
        ///       呼び出し側はコレクションを書き換えてはならない (Req 4.2)。要素 <see cref="DisplayInfo"/> は
        ///       <c>readonly struct</c> なので、要素単位の書き換えも型レベルで防止される (Req 4.5)。
        ///     </description>
        ///   </item>
        /// </list>
        /// </summary>
        /// <returns>
        /// 0 始まりで昇順に並んだ <see cref="DisplayInfo"/> の読み取り専用リスト。<c>null</c> ではない。
        /// </returns>
        System.Collections.Generic.IReadOnlyList<DisplayInfo> GetDisplays();
    }
}
