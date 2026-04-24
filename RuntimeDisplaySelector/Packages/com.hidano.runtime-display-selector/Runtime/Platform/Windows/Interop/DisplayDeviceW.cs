using System.Runtime.InteropServices;

namespace Hidano.RuntimeDisplaySelector.Platform.Windows.Interop
{
    /// <summary>
    /// Win32 <c>DISPLAY_DEVICEW</c> 構造体 (Unicode 版)。
    /// <c>EnumDisplayDevicesW</c> に渡す前に <c>cb</c> を <c>Marshal.SizeOf&lt;DisplayDeviceW&gt;()</c> で初期化する必要がある。
    /// </summary>
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    internal struct DisplayDeviceW
    {
        public uint cb;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string DeviceName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string DeviceString;
        public uint StateFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string DeviceID;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string DeviceKey;
    }
}
