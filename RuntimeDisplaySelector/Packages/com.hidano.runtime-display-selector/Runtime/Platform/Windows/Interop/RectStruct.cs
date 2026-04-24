using System.Runtime.InteropServices;

namespace Hidano.RuntimeDisplaySelector.Platform.Windows.Interop
{
    /// <summary>
    /// Win32 <c>RECT</c> 構造体。4 つの <c>int</c> (Left/Top/Right/Bottom) を順に持つ。
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct RectStruct
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }
}
