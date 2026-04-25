namespace Hidano.RuntimeDisplaySelector
{
    /// <summary>
    /// Spout センダー生成・初期化失敗を narrow catch 可能にする Runtime 公開例外のスケルトン。
    /// 本ファイルはタスク 1.1 で配置された名前空間骨格であり、
    /// 標準 Exception コンストラクタパターンと <c>InnerException</c> 連携は
    /// タスク 2.1 / 2.2 で TDD により追加される (Req 12.4 / 12.5 / 12.6 / 12.7)。
    /// </summary>
    /// <remarks>
    /// 本例外型の public メンバには <c>Klak.Spout.*</c> 型を露出させない (Req 12.6)。
    /// </remarks>
    public sealed partial class SpoutSenderCreationException
    {
    }
}
