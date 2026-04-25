using System;
using System.Collections.Generic;
using Hidano.RuntimeDisplaySelector.Platform.Windows.Interop;

namespace Hidano.RuntimeDisplaySelector.Platform.Windows
{
    /// <summary>
    /// Win32 API を呼び出してディスプレイ構成を列挙し、
    /// 論理番号付きの <see cref="DisplayInfo"/> リストを構築するステートレスサービス。
    /// </summary>
    /// <remarks>
    /// 呼び出し間で結果をキャッシュしないため、毎回 Win32 API を再実行する (Req 5.1)。
    /// 列挙全体が失敗した場合は空リストを返し、<see cref="RateLimitedLogger"/> 経由で
    /// 1 回だけエラーログを出力する (Req 7.1, 7.2)。
    /// </remarks>
    internal static class DisplayEnumerator
    {
        private const string EnumDisplayMonitorsFunctionName = "EnumDisplayMonitorsW";

        private static readonly IUser32Bridge DefaultBridge = new Win32User32Bridge();

        /// <summary>
        /// 既定の <c>user32.dll</c> ブリッジでディスプレイを列挙する。
        /// </summary>
        internal static IReadOnlyList<DisplayInfo> Enumerate(RateLimitedLogger logger)
        {
            return Enumerate(logger, DefaultBridge);
        }

        /// <summary>
        /// 指定したブリッジでディスプレイを列挙する (テスト注入用)。
        /// </summary>
        internal static IReadOnlyList<DisplayInfo> Enumerate(RateLimitedLogger logger, IUser32Bridge user32)
        {
            var hMonitors = CollectMonitorHandles(logger, user32);
            if (hMonitors.Count == 0)
            {
                return Array.Empty<DisplayInfo>();
            }

            var results = new List<DisplayInfo>(hMonitors.Count);
            for (var i = 0; i < hMonitors.Count; i++)
            {
                results.Add(new DisplayInfo(0, string.Empty, 0, 0));
            }
            return results.AsReadOnly();
        }

        private static List<IntPtr> CollectMonitorHandles(RateLimitedLogger logger, IUser32Bridge user32)
        {
            var hMonitors = new List<IntPtr>();

            // GC からデリゲート参照を保護するため、列挙呼び出しスコープ内のローカル変数で保持する。
            User32.MonitorEnumProc proc = (IntPtr hMonitor, IntPtr hdc, ref RectStruct lprcMonitor, IntPtr dwData) =>
            {
                hMonitors.Add(hMonitor);
                return true;
            };

            var ok = user32.EnumDisplayMonitors(proc);
            GC.KeepAlive(proc);

            if (!ok)
            {
                logger.LogErrorOnce(EnumDisplayMonitorsFunctionName, user32.GetLastWin32Error());
                hMonitors.Clear();
            }

            return hMonitors;
        }
    }
}
