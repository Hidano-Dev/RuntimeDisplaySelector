using System.Runtime.InteropServices;

namespace Hidano.RuntimeDisplaySelector.Platform.Windows.Interop
{
    /// <summary>
    /// Win32 <c>MONITORINFOEXW</c> 構造体 (Unicode 版)。
    /// <c>GetMonitorInfoW</c> に渡す前に <c>cbSize</c> を <c>Marshal.SizeOf&lt;MonitorInfoExW&gt;()</c> で初期化する必要がある。
    /// </summary>
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    internal struct MonitorInfoExW
    {
        public int cbSize;
        public RectStruct rcMonitor;
        public RectStruct rcWork;
        public uint dwFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string szDevice;
    }
}
