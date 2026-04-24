namespace Hidano.RuntimeDisplaySelector
{
    /// <summary>
    /// 論理ディスプレイ番号をキーに Spout センダーを管理する Port (抽象)。
    /// 本インターフェースは KlakSpout 固有型 (例: <c>Klak.Spout.SpoutSender</c>) を public surface に
    /// 一切出現させない契約とし、将来の代替伝送方式 (NDI / Syphon 等) への差し替えを
    /// 破壊的変更なしで行えるようにする (Req 5.5)。
    /// <para>
    /// センダー名の決定責務は本 Port の範囲外であり、呼び出し側が
    /// <see cref="SenderNamingPolicy"/> 等で解決した文字列を <paramref name="senderName"/> として渡す。
    /// 本 Port は解決済みのセンダー名を受け取るのみであり、命名規約を自ら適用しない (Req 5.6)。
    /// </para>
    /// <para>
    /// Camera 入力 (FR-02 / FR-15) と RenderTexture 入力 (FR-03 / FR-15) は
    /// 意図の明確化のため単一のオーバーロードではなく別メソッド
    /// (<see cref="AssignCamera(int, string, UnityEngine.Camera)"/> /
    /// <see cref="AssignRenderTexture(int, string, UnityEngine.RenderTexture)"/>) として公開する
    /// (設計決定 R-A の解決)。
    /// </para>
    /// <para>
    /// 本インターフェースはピュア C# 抽象であり、<see cref="UnityEngine.MonoBehaviour"/> /
    /// <see cref="UnityEngine.ScriptableObject"/> を継承しない (Req 10.1)。
    /// EditMode テストではモック実装を注入することで Unity ライフサイクル非依存に検証可能である (Req 12.2)。
    /// 具象実装は <c>spout-sender-integration</c> spec で提供される (Req 5.7)。
    /// </para>
    /// </summary>
    public interface ISpoutSenderStore
    {
        /// <summary>
        /// 指定された論理ディスプレイ番号に対し、指定センダー名で Camera 入力の Spout センダーを確保する (FR-02 / FR-15)。
        /// <para>
        /// 既に同一 <paramref name="displayIndex"/> のセンダーが存在する場合、具象実装は旧センダーを
        /// 解放してから新しい Camera に差し替える (FR-05)。本メソッド完了後、<see cref="Contains(int)"/> は
        /// <c>true</c> を返す。
        /// </para>
        /// </summary>
        /// <param name="displayIndex">0 始まりの論理ディスプレイ番号。</param>
        /// <param name="senderName">
        /// 送出に用いるセンダー名。<see cref="SenderNamingPolicy"/> 等で解決された値を受け取る前提で、
        /// <c>null</c> / 空文字は不可 (具象実装は <see cref="System.ArgumentException"/> を投げる契約)。
        /// </param>
        /// <param name="camera">
        /// 送出対象の <see cref="UnityEngine.Camera"/>。<c>null</c> 不可 (具象実装は
        /// <see cref="System.ArgumentNullException"/> を投げる契約)。
        /// </param>
        void AssignCamera(int displayIndex, string senderName, UnityEngine.Camera camera);

        /// <summary>
        /// 指定された論理ディスプレイ番号に対し、指定センダー名で RenderTexture 入力の Spout センダーを確保する
        /// (FR-03 / FR-15)。
        /// <para>
        /// 既に同一 <paramref name="displayIndex"/> のセンダーが存在する場合、具象実装は旧センダーを
        /// 解放してから新しい RenderTexture に差し替える (FR-05)。本メソッド完了後、<see cref="Contains(int)"/> は
        /// <c>true</c> を返す。
        /// </para>
        /// </summary>
        /// <param name="displayIndex">0 始まりの論理ディスプレイ番号。</param>
        /// <param name="senderName">
        /// 送出に用いるセンダー名。<see cref="SenderNamingPolicy"/> 等で解決された値を受け取る前提で、
        /// <c>null</c> / 空文字は不可 (具象実装は <see cref="System.ArgumentException"/> を投げる契約)。
        /// </param>
        /// <param name="texture">
        /// 送出対象の <see cref="UnityEngine.RenderTexture"/>。<c>null</c> 不可
        /// (具象実装は <see cref="System.ArgumentNullException"/> を投げる契約)。
        /// </param>
        void AssignRenderTexture(int displayIndex, string senderName, UnityEngine.RenderTexture texture);

        /// <summary>
        /// 指定された論理ディスプレイ番号に紐付くセンダーを解放する (FR-05)。
        /// <para>
        /// 該当センダーが存在しない場合は no-op とし、具象実装は例外を投げてはならない (本 spec 設計決定)。
        /// 本メソッド完了後、<see cref="Contains(int)"/> は同一 <paramref name="displayIndex"/> に対して
        /// <c>false</c> を返す。
        /// </para>
        /// </summary>
        /// <param name="displayIndex">0 始まりの論理ディスプレイ番号。</param>
        void Release(int displayIndex);

        /// <summary>
        /// 管理中の全センダーを解放する。シーン破棄・アプリケーション終了時の後始末として利用する (FR-05)。
        /// 本メソッド完了後、任意の <c>displayIndex</c> に対して <see cref="Contains(int)"/> は <c>false</c> を返す。
        /// </summary>
        void ReleaseAll();

        /// <summary>
        /// 指定された論理ディスプレイ番号にアクティブなセンダーが存在するかを返す。
        /// 本メソッドは副作用を持たず、問合せのみを行う。
        /// </summary>
        /// <param name="displayIndex">0 始まりの論理ディスプレイ番号。</param>
        /// <returns>センダーが存在する場合は <c>true</c>、そうでなければ <c>false</c>。</returns>
        bool Contains(int displayIndex);
    }
}
