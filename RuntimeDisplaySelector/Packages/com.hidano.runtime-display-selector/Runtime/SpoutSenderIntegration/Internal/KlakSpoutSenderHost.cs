namespace Hidano.RuntimeDisplaySelector.Internal
{
    /// <summary>
    /// 内部管理 GameObject の生成・<c>DontDestroyOnLoad</c> 移送・破棄、および手動削除の検出を担う
    /// ユーティリティのスケルトン。本ファイルはタスク 1.1 で配置された骨格であり、
    /// 実装はタスク 3 章で追加される (Req 3.2 / 3.3 / 5.7 / 5.8 / 5.9 / 7.3)。
    /// </summary>
    /// <remarks>
    /// <c>Klak.Spout</c> 名前空間への <c>using</c> は本ファイル (および <see cref="SpoutSenderSlot"/>)
    /// に閉じ込め、公開型への型漏出を発生させない (Req 2.2)。
    /// </remarks>
    internal sealed partial class KlakSpoutSenderHost
    {
    }
}
