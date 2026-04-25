using System;
using System.Collections.Generic;
using Hidano.RuntimeDisplaySelector.Platform.Windows.Interop;
using NUnit.Framework;
using UnityEngine;

namespace Hidano.RuntimeDisplaySelector.Tests.Platform.Windows.Interop
{
    public sealed class User32Tests
    {
        [Test]
        public void EnumDisplayMonitors_OnWindowsEditor_InvokesCallbackAtLeastOnceAndReturnsTrue()
        {
            if (Application.platform != RuntimePlatform.WindowsEditor
                && Application.platform != RuntimePlatform.WindowsPlayer)
            {
                Assert.Ignore("This test requires Windows runtime.");
            }

            var hMonitors = new List<IntPtr>();
            User32.MonitorEnumProc proc = (IntPtr hMonitor, IntPtr hdc, ref RectStruct lprcMonitor, IntPtr dwData) =>
            {
                hMonitors.Add(hMonitor);
                return true;
            };

            var ok = User32.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, proc, IntPtr.Zero);

            Assert.That(ok, Is.True, "EnumDisplayMonitors should return TRUE on Windows.");
            Assert.That(hMonitors.Count, Is.GreaterThanOrEqualTo(1),
                "Callback should fire for at least one monitor on a Windows desktop.");

            GC.KeepAlive(proc);
        }

        [Test]
        public void Constants_HaveExpectedValues()
        {
            Assert.That(User32.ENUM_CURRENT_SETTINGS, Is.EqualTo(-1));
            Assert.That(User32.MONITORINFOF_PRIMARY, Is.EqualTo(0x00000001u));
            Assert.That(User32.MONITOR_DEFAULTTOPRIMARY, Is.EqualTo(0x00000001u));
        }
    }
}
