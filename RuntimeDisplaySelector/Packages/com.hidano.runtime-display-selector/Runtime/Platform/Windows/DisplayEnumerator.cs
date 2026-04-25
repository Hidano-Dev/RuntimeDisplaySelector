using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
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
        private const string GetMonitorInfoFunctionName = "GetMonitorInfoW";
        private const string EnumDisplayDevicesFunctionName = "EnumDisplayDevicesW";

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
                results.Add(BuildDisplayInfo(i, hMonitors[i], logger, user32));
            }
            return results.AsReadOnly();
        }

        // 4.3: GetMonitorInfoW で MONITORINFOEXW を取得し、szDevice を後続の Name 解決に
        // 引き継ぐ。失敗時は fallback DisplayInfo (Name="Display {index}", Width=Height=0)
        // を構築して列挙を継続する (Req 7.3)。後続タスクで EnumDisplayDevicesW /
        // EnumDisplaySettingsW による Name / 解像度の精緻化を統合する。
        private static DisplayInfo BuildDisplayInfo(
            int logicalIndex,
            IntPtr hMonitor,
            RateLimitedLogger logger,
            IUser32Bridge user32)
        {
            var mi = new MonitorInfoExW { cbSize = Marshal.SizeOf<MonitorInfoExW>() };
            if (!user32.GetMonitorInfo(hMonitor, ref mi))
            {
                logger.LogErrorOnce(GetMonitorInfoFunctionName, user32.GetLastWin32Error());
                return BuildFallbackDisplayInfo(logicalIndex);
            }

            var name = ResolveDisplayName(mi.szDevice, logicalIndex, logger, user32);
            return new DisplayInfo(logicalIndex, name, 0, 0);
        }

        // 4.4: Friendly Name (EnumDisplayDevicesW.DeviceString) → Device Name (szDevice)
        // → 代替文字列 ("Display {index}") のフォールバック順で Name を解決する純関数。
        // EnumDisplayDevicesW 失敗かつ szDevice も空の場合のみ "Display {index}" 経路を採用し、
        // EnumDisplayDevicesW のエラーログを 1 回出力する (Req 3.5 / 3.6 / 7.3)。
        private static string ResolveDisplayName(
            string szDevice,
            int logicalIndex,
            RateLimitedLogger logger,
            IUser32Bridge user32)
        {
            var dd = new DisplayDeviceW { cb = (uint)Marshal.SizeOf<DisplayDeviceW>() };
            if (user32.EnumDisplayDevices(szDevice, 0, ref dd, 0)
                && !string.IsNullOrEmpty(dd.DeviceString))
            {
                return dd.DeviceString;
            }
            if (!string.IsNullOrEmpty(szDevice))
            {
                return szDevice;
            }
            logger.LogErrorOnce(EnumDisplayDevicesFunctionName, user32.GetLastWin32Error());
            return FallbackName(logicalIndex);
        }

        private static DisplayInfo BuildFallbackDisplayInfo(int logicalIndex)
        {
            return new DisplayInfo(logicalIndex, FallbackName(logicalIndex), 0, 0);
        }

        private static string FallbackName(int logicalIndex)
        {
            return "Display " + logicalIndex.ToString();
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
