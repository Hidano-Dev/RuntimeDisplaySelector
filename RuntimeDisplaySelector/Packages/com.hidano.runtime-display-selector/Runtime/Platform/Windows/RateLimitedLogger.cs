using System.Collections.Generic;
using UnityEngine;

namespace Hidano.RuntimeDisplaySelector.Platform.Windows
{
    /// <summary>
    /// 同一キー (関数名 + エラーコード、または任意キー) のログを
    /// プロセス内で 1 回のみ出力してログ爆発を抑制する。
    /// </summary>
    /// <remarks>
    /// Unity メインスレッド専用契約に従うため、ロック同期は行わない。
    /// インスタンス寿命は呼び出し元の <c>Win32DisplayInfoProvider</c> のインスタンス寿命と一致する。
    /// </remarks>
    internal sealed class RateLimitedLogger
    {
        private const string PackageTag = "[RuntimeDisplaySelector]";

        private readonly HashSet<string> _seenErrorKeys = new HashSet<string>();
        private readonly HashSet<string> _seenWarningKeys = new HashSet<string>();

        /// <summary>
        /// Win32 API 失敗のエラーログを 1 回のみ出力する。
        /// キーは <c>functionName:lastError</c> で、既出キーはスキップする。
        /// </summary>
        /// <param name="functionName">失敗した Win32 関数名 (例: <c>EnumDisplayMonitors</c>)。</param>
        /// <param name="lastError"><c>Marshal.GetLastWin32Error()</c> の値。</param>
        /// <param name="context">任意のコンテキスト情報 (HMONITOR や szDevice など)。</param>
        internal void LogErrorOnce(string functionName, int lastError, string context = null)
        {
            var key = BuildErrorKey(functionName, lastError);
            if (!_seenErrorKeys.Add(key))
            {
                return;
            }
            Debug.LogError(FormatErrorMessage(functionName, lastError, context));
        }

        /// <summary>
        /// 任意キーの警告ログを 1 回のみ出力する。
        /// </summary>
        /// <param name="key">重複抑制用のキー (例: <c>NonWindowsPlatform</c>)。</param>
        /// <param name="message">ログ本文 (パッケージタグは自動付与)。</param>
        internal void LogWarningOnce(string key, string message)
        {
            if (!_seenWarningKeys.Add(key))
            {
                return;
            }
            Debug.LogWarning(FormatWarningMessage(message));
        }

        private static string BuildErrorKey(string functionName, int lastError)
        {
            return functionName + ":" + lastError.ToString();
        }

        private static string FormatErrorMessage(string functionName, int lastError, string context)
        {
            if (string.IsNullOrEmpty(context))
            {
                return PackageTag + " " + functionName + " failed with GetLastError=" + lastError.ToString() + ".";
            }
            return PackageTag + " " + functionName + " failed with GetLastError=" + lastError.ToString() + ". context=" + context;
        }

        private static string FormatWarningMessage(string message)
        {
            return PackageTag + " " + message;
        }
    }
}
