using System;
using Hidano.RuntimeDisplaySelector.Platform.Windows.Interop;

namespace Hidano.RuntimeDisplaySelector.Platform.Windows
{
    /// <summary>
    /// <c>user32.dll</c> 呼び出しを抽象化するブリッジ。
    /// 実機経路では <see cref="Win32User32Bridge"/> が <see cref="User32"/> に委譲し、
    /// テストではモック実装を注入して列挙ロジックの単体検証を可能にする。
    /// </summary>
    internal interface IUser32Bridge
    {
        /// <summary>
        /// <c>EnumDisplayMonitors</c> を全画面 (clip 無し) で呼び出し、列挙の成否を返す。
        /// </summary>
        bool EnumDisplayMonitors(User32.MonitorEnumProc lpfnEnum);

        /// <summary>
        /// <c>GetMonitorInfoW</c> を呼び出し、指定 HMONITOR の <see cref="MonitorInfoExW"/> を取得する。
        /// 呼び出し前に <c>cbSize</c> が <c>Marshal.SizeOf&lt;MonitorInfoExW&gt;()</c> で初期化された
        /// 構造体を渡す前提で、戻り値は API の成否 (<c>BOOL</c>) を表す。
        /// </summary>
        bool GetMonitorInfo(IntPtr hMonitor, ref MonitorInfoExW lpmi);

        /// <summary>
        /// <c>EnumDisplayDevicesW</c> を呼び出し、指定デバイスパスの <see cref="DisplayDeviceW"/> を取得する。
        /// 呼び出し前に <c>cb</c> が <c>Marshal.SizeOf&lt;DisplayDeviceW&gt;()</c> で初期化された構造体を渡す前提で、
        /// 戻り値は API の成否 (<c>BOOL</c>) を表す。
        /// </summary>
        bool EnumDisplayDevices(string lpDevice, uint iDevNum, ref DisplayDeviceW lpDisplayDevice, uint dwFlags);

        /// <summary>
        /// <c>EnumDisplaySettingsW</c> を呼び出し、指定デバイスパスの現在モード (<see cref="DevModeW"/>) を取得する。
        /// 呼び出し前に <c>dmSize</c> が <c>Marshal.SizeOf&lt;DevModeW&gt;()</c> で初期化された構造体を渡す前提で、
        /// 戻り値は API の成否 (<c>BOOL</c>) を表す。
        /// </summary>
        bool EnumDisplaySettings(string lpszDeviceName, int iModeNum, ref DevModeW lpDevMode);

        /// <summary>
        /// 直前の Win32 失敗に対する <c>Marshal.GetLastWin32Error()</c> を返す。
        /// </summary>
        int GetLastWin32Error();
    }
}
