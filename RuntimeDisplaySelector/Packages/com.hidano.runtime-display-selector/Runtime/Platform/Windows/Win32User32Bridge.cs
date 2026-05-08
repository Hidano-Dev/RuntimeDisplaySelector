using System;
using System.Runtime.InteropServices;
using Hidano.RuntimeDisplaySelector.Platform.Windows.Interop;

namespace Hidano.RuntimeDisplaySelector.Platform.Windows
{
    /// <summary>
    /// 実機 <c>user32.dll</c> へ委譲する <see cref="IUser32Bridge"/> の既定実装。
    /// </summary>
    internal sealed class Win32User32Bridge : IUser32Bridge
    {
        public bool EnumDisplayMonitors(User32.MonitorEnumProc lpfnEnum)
        {
            return User32.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, lpfnEnum, IntPtr.Zero);
        }

        public bool GetMonitorInfo(IntPtr hMonitor, ref MonitorInfoExW lpmi)
        {
            return User32.GetMonitorInfo(hMonitor, ref lpmi);
        }

        public bool EnumDisplayDevices(string lpDevice, uint iDevNum, ref DisplayDeviceW lpDisplayDevice, uint dwFlags)
        {
            return User32.EnumDisplayDevices(lpDevice, iDevNum, ref lpDisplayDevice, dwFlags);
        }

        public bool EnumDisplaySettings(string lpszDeviceName, int iModeNum, ref DevModeW lpDevMode)
        {
            return User32.EnumDisplaySettings(lpszDeviceName, iModeNum, ref lpDevMode);
        }

        public int GetLastWin32Error()
        {
            return Marshal.GetLastWin32Error();
        }
    }
}
