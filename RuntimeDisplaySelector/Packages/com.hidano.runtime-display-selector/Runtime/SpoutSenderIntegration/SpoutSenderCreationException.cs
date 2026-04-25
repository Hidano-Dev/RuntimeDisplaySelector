using System;

namespace Hidano.RuntimeDisplaySelector
{
    /// <summary>
    /// Spout センダーの生成・初期化失敗を narrow catch 可能にする Runtime 公開例外。
    /// </summary>
    /// <remarks>
    /// 本例外は KlakSpout / Win32 / .NET 由来の原因例外を <see cref="Exception.InnerException"/> に
    /// 保持し、呼び出し側で <c>catch (SpoutSenderCreationException)</c> による narrow catch を可能にする
    /// (Req 12.4 / 12.5)。public メンバには <c>Klak.Spout.*</c> 名前空間の型を一切露出させない
    /// (Req 12.6)。
    /// .NET 例外型の標準コンストラクタパターン (<c>()</c> / <c>(message)</c> /
    /// <c>(message, innerException)</c>) を提供することで、再ラップ・再スローおよびシリアライズ経路の
    /// 一般的な利用を妨げない (Req 12.7)。
    /// </remarks>
    [Serializable]
    public sealed class SpoutSenderCreationException : Exception
    {
        public SpoutSenderCreationException()
        {
        }

        public SpoutSenderCreationException(string message)
            : base(message)
        {
        }

        public SpoutSenderCreationException(string message, Exception innerException)
            : base(message, innerException)
        {
        }

        public SpoutSenderCreationException(int displayIndex, string senderName, Exception innerException)
            : base(BuildMessage(displayIndex, senderName, innerException), innerException)
        {
        }

        private static string BuildMessage(int displayIndex, string senderName, Exception innerException)
        {
            var senderToken = senderName ?? "<null>";
            var innerSummary = innerException == null
                ? "<no inner exception>"
                : innerException.GetType().Name + ": " + (innerException.Message ?? string.Empty);

            return "Failed to create Spout sender for display index " + displayIndex
                + " (sender name: '" + senderToken + "'): " + innerSummary;
        }
    }
}
