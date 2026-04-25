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
        /// 直前の Win32 失敗に対する <c>Marshal.GetLastWin32Error()</c> を返す。
        /// </summary>
        int GetLastWin32Error();
    }
}
