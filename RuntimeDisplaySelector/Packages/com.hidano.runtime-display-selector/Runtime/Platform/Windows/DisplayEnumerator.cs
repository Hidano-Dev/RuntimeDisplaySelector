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
        private const string EnumDisplaySettingsFunctionName = "EnumDisplaySettingsW";

        private static readonly IUser32Bridge DefaultBridge = new Win32User32Bridge();

        /// <summary>
        /// 既定の <c>user32.dll</c> ブリッジでディスプレイを列挙する。
        /// </summary>
        /// <remarks>
        /// 呼び出し毎に Win32 API (<c>EnumDisplayMonitors</c> ほか) を再実行し、結果をプロセスや
        /// クラス内にキャッシュしない (Req 5.1, 5.2)。ホットプラグや解像度変更は、次回の呼び出しで
        /// 自動的に反映される (Req 5.3, 5.4)。戻り値は読み取り専用ビュー (<see cref="IReadOnlyList{T}"/>)
        /// として返却され、呼び出し側からの書き換えは契約違反 (Req 1.4)。
        /// </remarks>
        internal static IReadOnlyList<DisplayInfo> Enumerate(RateLimitedLogger logger)
        {
            return Enumerate(logger, DefaultBridge);
        }

        /// <summary>
        /// 指定したブリッジでディスプレイを列挙する (テスト注入用)。
        /// </summary>
        /// <remarks>
        /// 呼び出し毎に <paramref name="user32"/> の API を再実行する (Req 5.1, 5.2)。
        /// 戻り値は読み取り専用ビューであり、呼び出し側からの書き換えを許さない (Req 1.4)。
        /// 本メソッドはステートレスで、呼び出し間に共有状態を保持しない (Req 5.2)。
        /// </remarks>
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
            var (width, height) = ResolveResolution(mi.szDevice, mi, logger, user32);
            return new DisplayInfo(logicalIndex, name, width, height);
        }

        // 4.5: 解像度を EnumDisplaySettingsW (DEVMODEW) → MONITORINFOEXW.rcMonitor の順で解決する純関数。
        // 一次経路 (EnumDisplaySettingsW) 成功時は dmPelsWidth/dmPelsHeight を採用する。
        // 失敗時は rcMonitor.Right - Left / Bottom - Top を補助的に採用する (Req 4.3)。
        // 補助も無効 (delta <= 0) な場合は Width = Height = 0 とし、
        // EnumDisplaySettingsW のエラーログを 1 回出力する (Req 4.7, 7.7)。
        // 戻り値の Width / Height は常に非負整数となるよう uint→int キャスト時にクランプする (Req 4.8)。
        private static (int width, int height) ResolveResolution(
            string szDevice,
            MonitorInfoExW mi,
            RateLimitedLogger logger,
            IUser32Bridge user32)
        {
            var dm = new DevModeW { dmSize = (ushort)Marshal.SizeOf<DevModeW>() };
            if (user32.EnumDisplaySettings(szDevice, User32.ENUM_CURRENT_SETTINGS, ref dm))
            {
                return (ClampNonNegative(dm.dmPelsWidth), ClampNonNegative(dm.dmPelsHeight));
            }

            var rcWidth = mi.rcMonitor.Right - mi.rcMonitor.Left;
            var rcHeight = mi.rcMonitor.Bottom - mi.rcMonitor.Top;
            if (rcWidth > 0 && rcHeight > 0)
            {
                return (rcWidth, rcHeight);
            }

            logger.LogErrorOnce(EnumDisplaySettingsFunctionName, user32.GetLastWin32Error());
            return (0, 0);
        }

        private static int ClampNonNegative(uint value)
        {
            return value > int.MaxValue ? int.MaxValue : (int)value;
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
