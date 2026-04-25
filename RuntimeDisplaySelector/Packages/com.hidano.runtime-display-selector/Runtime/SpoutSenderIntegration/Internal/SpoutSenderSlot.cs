namespace Hidano.RuntimeDisplaySelector.Internal
{
    /// <summary>
    /// 1 論理ディスプレイ番号 = 1 GameObject + 1 SpoutSender のペアをカプセル化するスケルトン。
    /// 本ファイルはタスク 1.1 で配置された骨格であり、
    /// <c>ApplyCamera</c> / <c>ApplyTexture</c> / <c>Release</c> 等の実装はタスク 4 章で追加される
    /// (Req 3.1 / 4.1 / 5.3)。
    /// </summary>
    /// <remarks>
    /// <c>Klak.Spout</c> 名前空間への <c>using</c> は本ファイル (および <see cref="KlakSpoutSenderHost"/>)
    /// に閉じ込め、公開型への型漏出を発生させない (Req 2.2)。
    /// </remarks>
    internal sealed partial class SpoutSenderSlot
    {
    }
}
