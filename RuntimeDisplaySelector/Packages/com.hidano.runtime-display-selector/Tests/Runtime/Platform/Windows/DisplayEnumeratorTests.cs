using System;
using System.Text.RegularExpressions;
using Hidano.RuntimeDisplaySelector.Platform.Windows;
using Hidano.RuntimeDisplaySelector.Platform.Windows.Interop;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Hidano.RuntimeDisplaySelector.Tests.Platform.Windows
{
    public sealed class DisplayEnumeratorTests
    {
        [Test]
        public void Enumerate_OnWindowsEditor_ReturnsAtLeastOneDisplay()
        {
            if (Application.platform != RuntimePlatform.WindowsEditor
                && Application.platform != RuntimePlatform.WindowsPlayer)
            {
                Assert.Ignore("This test requires Windows runtime.");
            }

            var logger = new RateLimitedLogger();

            var result = DisplayEnumerator.Enumerate(logger);

            Assert.That(result, Is.Not.Null);
            Assert.That(
                result.Count,
                Is.GreaterThanOrEqualTo(1),
                "EnumDisplayMonitors should yield at least one HMONITOR on a Windows desktop.");
        }

        [Test]
        public void Enumerate_OnWindowsEditor_HandleCountMatchesEnumDisplayMonitors()
        {
            if (Application.platform != RuntimePlatform.WindowsEditor
                && Application.platform != RuntimePlatform.WindowsPlayer)
            {
                Assert.Ignore("This test requires Windows runtime.");
            }

            var directCount = 0;
            User32.MonitorEnumProc proc = (IntPtr h, IntPtr hdc, ref RectStruct r, IntPtr l) =>
            {
                directCount++;
                return true;
            };
            var ok = User32.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, proc, IntPtr.Zero);
            GC.KeepAlive(proc);
            Assume.That(ok, Is.True, "EnumDisplayMonitors must succeed for this assumption test.");

            var logger = new RateLimitedLogger();
            var result = DisplayEnumerator.Enumerate(logger);

            Assert.That(result.Count, Is.EqualTo(directCount));
        }

        [Test]
        public void Enumerate_WhenEnumDisplayMonitorsFails_ReturnsEmptyAndLogsErrorOnce()
        {
            const int FakeLastError = 1234;
            LogAssert.Expect(
                LogType.Error,
                new Regex(@"\[RuntimeDisplaySelector\] EnumDisplayMonitorsW failed with GetLastError=" + FakeLastError));

            var bridge = new FailingUser32Bridge(FakeLastError);
            var logger = new RateLimitedLogger();

            var result = DisplayEnumerator.Enumerate(logger, bridge);

            Assert.That(result, Is.Not.Null);
            Assert.That(result.Count, Is.EqualTo(0));
            Assert.That(
                bridge.EnumDisplayMonitorsCallCount,
                Is.EqualTo(1),
                "EnumDisplayMonitors should be invoked exactly once per Enumerate call.");

            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void Enumerate_WithMockBridgeYielding3Monitors_ReturnsListOfSize3()
        {
            var bridge = new FixedUser32Bridge(monitorCount: 3);
            var logger = new RateLimitedLogger();

            var result = DisplayEnumerator.Enumerate(logger, bridge);

            Assert.That(result, Is.Not.Null);
            Assert.That(result.Count, Is.EqualTo(3));
        }

        [Test]
        public void Enumerate_WithMockBridgeYielding3Monitors_AssignsLogicalIndexesZeroOneTwo()
        {
            var bridge = new FixedUser32Bridge(monitorCount: 3);
            var logger = new RateLimitedLogger();

            var result = DisplayEnumerator.Enumerate(logger, bridge);

            Assert.That(result.Count, Is.EqualTo(3));
            Assert.That(
                new[] { result[0].Index, result[1].Index, result[2].Index },
                Is.EqualTo(new[] { 0, 1, 2 }),
                "LogicalIndex must be assigned as 0-based ascending integers in enumeration order.");
        }

        [Test]
        public void Enumerate_CalledTwiceWithReorderedHandles_RecomputesLogicalIndexFromZero()
        {
            var bridge = new ReorderableUser32Bridge(
                new[] { new IntPtr(10), new IntPtr(20), new IntPtr(30) });
            var logger = new RateLimitedLogger();

            var first = DisplayEnumerator.Enumerate(logger, bridge);
            Assert.That(first.Count, Is.EqualTo(3));
            Assert.That(
                new[] { first[0].Index, first[1].Index, first[2].Index },
                Is.EqualTo(new[] { 0, 1, 2 }));

            bridge.SetHandles(new[] { new IntPtr(30), new IntPtr(10), new IntPtr(20) });

            var second = DisplayEnumerator.Enumerate(logger, bridge);
            Assert.That(second.Count, Is.EqualTo(3));
            Assert.That(
                new[] { second[0].Index, second[1].Index, second[2].Index },
                Is.EqualTo(new[] { 0, 1, 2 }),
                "LogicalIndex must restart from 0 on each Enumerate call regardless of HMONITOR order changes.");
        }

        private sealed class FailingUser32Bridge : IUser32Bridge
        {
            private readonly int _lastError;

            public FailingUser32Bridge(int lastError)
            {
                _lastError = lastError;
            }

            public int EnumDisplayMonitorsCallCount { get; private set; }

            public bool EnumDisplayMonitors(User32.MonitorEnumProc lpfnEnum)
            {
                EnumDisplayMonitorsCallCount++;
                return false;
            }

            public int GetLastWin32Error()
            {
                return _lastError;
            }
        }

        private sealed class FixedUser32Bridge : IUser32Bridge
        {
            private readonly int _monitorCount;

            public FixedUser32Bridge(int monitorCount)
            {
                _monitorCount = monitorCount;
            }

            public bool EnumDisplayMonitors(User32.MonitorEnumProc lpfnEnum)
            {
                var rect = default(RectStruct);
                for (var i = 0; i < _monitorCount; i++)
                {
                    if (!lpfnEnum(new IntPtr(i + 1), IntPtr.Zero, ref rect, IntPtr.Zero))
                    {
                        return true;
                    }
                }
                return true;
            }

            public int GetLastWin32Error()
            {
                return 0;
            }
        }

        private sealed class ReorderableUser32Bridge : IUser32Bridge
        {
            private IntPtr[] _handles;

            public ReorderableUser32Bridge(IntPtr[] handles)
            {
                _handles = handles;
            }

            public void SetHandles(IntPtr[] handles)
            {
                _handles = handles;
            }

            public bool EnumDisplayMonitors(User32.MonitorEnumProc lpfnEnum)
            {
                var rect = default(RectStruct);
                foreach (var h in _handles)
                {
                    if (!lpfnEnum(h, IntPtr.Zero, ref rect, IntPtr.Zero))
                    {
                        return true;
                    }
                }
                return true;
            }

            public int GetLastWin32Error()
            {
                return 0;
            }
        }
    }
}
