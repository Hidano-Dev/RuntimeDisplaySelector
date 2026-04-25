using System;
using System.Runtime.InteropServices;

namespace Hidano.RuntimeDisplaySelector.Platform.Windows.Interop
{
    /// <summary>
    /// <c>user32.dll</c> の P/Invoke 宣言を集約する内部静的クラス。
    /// </summary>
    /// <remarks>
    /// 全エントリポイントは Unicode (<c>*W</c>) でピン留めし、<c>SetLastError = true</c> を指定する。
    /// 失敗時は <c>Marshal.GetLastWin32Error()</c> でエラーコードを取得できる。
    /// </remarks>
    internal static class User32
    {
        private const string Dll = "user32.dll";

        /// <summary>
        /// <c>EnumDisplayMonitors</c> のコールバックデリゲート。
        /// 戻り値 <c>false</c> で列挙を中断する。
        /// </summary>
        internal delegate bool MonitorEnumProc(
            IntPtr hMonitor,
            IntPtr hdc,
            ref RectStruct lprcMonitor,
            IntPtr dwData);

        [DllImport(Dll, CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool EnumDisplayMonitors(
            IntPtr hdc,
            IntPtr lprcClip,
            MonitorEnumProc lpfnEnum,
            IntPtr dwData);

        [DllImport(Dll, EntryPoint = "GetMonitorInfoW",
            CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool GetMonitorInfo(IntPtr hMonitor, ref MonitorInfoExW lpmi);

        [DllImport(Dll, EntryPoint = "EnumDisplayDevicesW",
            CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool EnumDisplayDevices(
            [MarshalAs(UnmanagedType.LPWStr)] string lpDevice,
            uint iDevNum,
            ref DisplayDeviceW lpDisplayDevice,
            uint dwFlags);

        [DllImport(Dll, EntryPoint = "EnumDisplaySettingsW",
            CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool EnumDisplaySettings(
            [MarshalAs(UnmanagedType.LPWStr)] string lpszDeviceName,
            int iModeNum,
            ref DevModeW lpDevMode);

        [DllImport(Dll, CharSet = CharSet.Unicode, ExactSpelling = true)]
        internal static extern IntPtr MonitorFromPoint(PointStruct pt, uint dwFlags);

        internal const int ENUM_CURRENT_SETTINGS = -1;
        internal const uint MONITORINFOF_PRIMARY = 0x00000001u;
        internal const uint MONITOR_DEFAULTTOPRIMARY = 0x00000001u;
    }
}
