using System.Runtime.InteropServices;

namespace Hidano.RuntimeDisplaySelector.Platform.Windows.Interop
{
    /// <summary>
    /// Win32 <c>POINT</c> 構造体。2 つの <c>int</c> (X/Y) を順に持つ。
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct PointStruct
    {
        public int X;
        public int Y;
    }
}
