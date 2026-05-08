using System.Runtime.InteropServices;
using Hidano.RuntimeDisplaySelector.Platform.Windows.Interop;
using NUnit.Framework;

namespace Hidano.RuntimeDisplaySelector.Tests.Platform.Windows.Interop
{
    public sealed class StructLayoutsTests
    {
        [Test]
        public void RectStruct_Size_MatchesWin32Rect()
        {
            Assert.That(Marshal.SizeOf<RectStruct>(), Is.EqualTo(16));
        }

        [Test]
        public void PointStruct_Size_MatchesWin32Point()
        {
            Assert.That(Marshal.SizeOf<PointStruct>(), Is.EqualTo(8));
        }

        [Test]
        public void MonitorInfoExW_Size_MatchesWin32MonitorInfoEx()
        {
            // 4 (cbSize) + 16 (rcMonitor) + 16 (rcWork) + 4 (dwFlags) + 64 (szDevice[32] Unicode) = 104
            Assert.That(Marshal.SizeOf<MonitorInfoExW>(), Is.EqualTo(104));
        }

        [Test]
        public void MonitorInfoExW_CbSizeField_IsAtOffsetZero()
        {
            Assert.That(Marshal.OffsetOf<MonitorInfoExW>(nameof(MonitorInfoExW.cbSize)).ToInt32(), Is.EqualTo(0));
        }

        [Test]
        public void DisplayDeviceW_Size_MatchesWin32DisplayDevice()
        {
            // 4 (cb) + 64 (DeviceName[32]) + 256 (DeviceString[128]) + 4 (StateFlags)
            // + 256 (DeviceID[128]) + 256 (DeviceKey[128]) = 840
            Assert.That(Marshal.SizeOf<DisplayDeviceW>(), Is.EqualTo(840));
        }

        [Test]
        public void DevModeW_Size_MatchesWin32DevMode()
        {
            Assert.That(Marshal.SizeOf<DevModeW>(), Is.EqualTo(220));
        }

        [Test]
        public void DevModeW_DmSizeField_IsAtCorrectOffset()
        {
            // 64 (dmDeviceName[32]) + 2 (dmSpecVersion) + 2 (dmDriverVersion) = 68
            Assert.That(Marshal.OffsetOf<DevModeW>(nameof(DevModeW.dmSize)).ToInt32(), Is.EqualTo(68));
        }

        [Test]
        public void DevModeW_DmPelsWidthField_IsAtCorrectOffset()
        {
            Assert.That(Marshal.OffsetOf<DevModeW>(nameof(DevModeW.dmPelsWidth)).ToInt32(), Is.EqualTo(172));
        }

        [Test]
        public void DevModeW_DmPelsHeightField_IsAtCorrectOffset()
        {
            Assert.That(Marshal.OffsetOf<DevModeW>(nameof(DevModeW.dmPelsHeight)).ToInt32(), Is.EqualTo(176));
        }
    }
}
