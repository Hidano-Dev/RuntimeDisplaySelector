using System;
using System.Collections.Generic;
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

        [Test]
        public void Enumerate_WhenGetMonitorInfoSucceeds_CapturesSzDeviceAsCarriedName()
        {
            var bridge = new FixedUser32Bridge(monitorCount: 1);
            var logger = new RateLimitedLogger();

            var result = DisplayEnumerator.Enumerate(logger, bridge);

            Assert.That(result.Count, Is.EqualTo(1));
            Assert.That(
                result[0].Name,
                Is.EqualTo(@"\\.\DISPLAY1"),
                "On GetMonitorInfoW success, szDevice must be captured and carried forward to subsequent Name resolution.");
        }

        [Test]
        public void Enumerate_WhenEnumDisplayDevicesSucceedsWithFriendlyName_UsesFriendlyName()
        {
            const string FriendlyName = "Generic PnP Monitor";
            var bridge = new FriendlyNameBridge(
                monitorCount: 1,
                friendlyNameByDevice: new System.Collections.Generic.Dictionary<string, string>
                {
                    [@"\\.\DISPLAY1"] = FriendlyName,
                });
            var logger = new RateLimitedLogger();

            var result = DisplayEnumerator.Enumerate(logger, bridge);

            Assert.That(result.Count, Is.EqualTo(1));
            Assert.That(
                result[0].Name,
                Is.EqualTo(FriendlyName),
                "When EnumDisplayDevicesW succeeds and DeviceString is non-empty, that Friendly Name must be used.");
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void Enumerate_WhenEnumDisplayDevicesFails_FallsBackToSzDevice()
        {
            var bridge = new FriendlyNameBridge(
                monitorCount: 1,
                friendlyNameByDevice: new System.Collections.Generic.Dictionary<string, string>(),
                enumDisplayDevicesSucceeds: false);
            var logger = new RateLimitedLogger();

            var result = DisplayEnumerator.Enumerate(logger, bridge);

            Assert.That(result.Count, Is.EqualTo(1));
            Assert.That(
                result[0].Name,
                Is.EqualTo(@"\\.\DISPLAY1"),
                "When EnumDisplayDevicesW fails, Name must fall back to MONITORINFOEXW.szDevice.");
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void Enumerate_WhenDeviceStringIsEmpty_FallsBackToSzDevice()
        {
            var bridge = new FriendlyNameBridge(
                monitorCount: 1,
                friendlyNameByDevice: new System.Collections.Generic.Dictionary<string, string>
                {
                    [@"\\.\DISPLAY1"] = string.Empty,
                });
            var logger = new RateLimitedLogger();

            var result = DisplayEnumerator.Enumerate(logger, bridge);

            Assert.That(result.Count, Is.EqualTo(1));
            Assert.That(
                result[0].Name,
                Is.EqualTo(@"\\.\DISPLAY1"),
                "When DeviceString is empty, Name must fall back to MONITORINFOEXW.szDevice.");
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void Enumerate_WhenSzDeviceIsAlsoEmpty_UsesDisplayIndexFallbackAndLogsErrorOnce()
        {
            const int FakeLastError = 4321;
            LogAssert.Expect(
                LogType.Error,
                new Regex(@"\[RuntimeDisplaySelector\] EnumDisplayDevicesW failed with GetLastError=" + FakeLastError));

            var bridge = new EmptyDeviceBridge(monitorCount: 2, lastError: FakeLastError);
            var logger = new RateLimitedLogger();

            var result = DisplayEnumerator.Enumerate(logger, bridge);

            Assert.That(result.Count, Is.EqualTo(2));

            Assert.That(result[0].Name, Is.EqualTo("Display 0"));
            Assert.That(result[0].Name, Is.Not.Empty);
            Assert.That(result[0].Name, Is.Not.Null);

            Assert.That(result[1].Name, Is.EqualTo("Display 1"));
            Assert.That(result[1].Name, Is.Not.Empty);
            Assert.That(result[1].Name, Is.Not.Null);

            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void Enumerate_WithNonAsciiFriendlyName_PreservesUtf16Characters()
        {
            const string JapaneseName = "デル U2720Q モニター";
            var bridge = new FriendlyNameBridge(
                monitorCount: 1,
                friendlyNameByDevice: new System.Collections.Generic.Dictionary<string, string>
                {
                    [@"\\.\DISPLAY1"] = JapaneseName,
                });
            var logger = new RateLimitedLogger();

            var result = DisplayEnumerator.Enumerate(logger, bridge);

            Assert.That(result.Count, Is.EqualTo(1));
            Assert.That(
                result[0].Name,
                Is.EqualTo(JapaneseName),
                "Non-ASCII (Japanese) Friendly Name must be preserved without mojibake.");
            Assert.That(
                result[0].Name.Length,
                Is.EqualTo(JapaneseName.Length),
                "UTF-16 string length must match exactly to ensure no truncation or re-encoding occurred.");
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void Enumerate_WhenGetMonitorInfoFails_BuildsFallbackDisplayInfoAndContinues()
        {
            const int FakeLastError = 5678;
            LogAssert.Expect(
                LogType.Error,
                new Regex(@"\[RuntimeDisplaySelector\] GetMonitorInfoW failed with GetLastError=" + FakeLastError));

            var bridge = new GetMonitorInfoFailingBridge(monitorCount: 2, lastError: FakeLastError);
            var logger = new RateLimitedLogger();

            var result = DisplayEnumerator.Enumerate(logger, bridge);

            Assert.That(result.Count, Is.EqualTo(2), "Enumeration must continue even when GetMonitorInfoW fails.");

            Assert.That(result[0].Index, Is.EqualTo(0));
            Assert.That(result[0].Name, Is.EqualTo("Display 0"));
            Assert.That(result[0].Width, Is.EqualTo(0));
            Assert.That(result[0].Height, Is.EqualTo(0));

            Assert.That(result[1].Index, Is.EqualTo(1));
            Assert.That(result[1].Name, Is.EqualTo("Display 1"));
            Assert.That(result[1].Width, Is.EqualTo(0));
            Assert.That(result[1].Height, Is.EqualTo(0));

            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void Enumerate_WhenEnumDisplaySettingsSucceeds_UsesDmPelsWidthAndHeight()
        {
            var bridge = new ResolutionBridge(
                monitorCount: 1,
                enumDisplaySettingsSucceeds: true,
                dmPelsWidth: 3840,
                dmPelsHeight: 2160,
                rcMonitor: default);
            var logger = new RateLimitedLogger();

            var result = DisplayEnumerator.Enumerate(logger, bridge);

            Assert.That(result.Count, Is.EqualTo(1));
            Assert.That(result[0].Width, Is.EqualTo(3840),
                "On EnumDisplaySettingsW success, dmPelsWidth must be assigned to DisplayInfo.Width.");
            Assert.That(result[0].Height, Is.EqualTo(2160),
                "On EnumDisplaySettingsW success, dmPelsHeight must be assigned to DisplayInfo.Height.");
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void Enumerate_WhenEnumDisplaySettingsFails_FallsBackToRcMonitorDelta()
        {
            var bridge = new ResolutionBridge(
                monitorCount: 1,
                enumDisplaySettingsSucceeds: false,
                dmPelsWidth: 0,
                dmPelsHeight: 0,
                rcMonitor: new RectStruct { Left = 0, Top = 0, Right = 1920, Bottom = 1080 });
            var logger = new RateLimitedLogger();

            var result = DisplayEnumerator.Enumerate(logger, bridge);

            Assert.That(result.Count, Is.EqualTo(1));
            Assert.That(result[0].Width, Is.EqualTo(1920),
                "On EnumDisplaySettingsW failure, rcMonitor.Right - rcMonitor.Left must be used.");
            Assert.That(result[0].Height, Is.EqualTo(1080),
                "On EnumDisplaySettingsW failure, rcMonitor.Bottom - rcMonitor.Top must be used.");
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void Enumerate_WhenBothResolutionSourcesFail_UsesZeroAndLogsErrorOnce()
        {
            const int FakeLastError = 9999;
            LogAssert.Expect(
                LogType.Error,
                new Regex(@"\[RuntimeDisplaySelector\] EnumDisplaySettingsW failed with GetLastError=" + FakeLastError));

            var bridge = new ResolutionBridge(
                monitorCount: 1,
                enumDisplaySettingsSucceeds: false,
                dmPelsWidth: 0,
                dmPelsHeight: 0,
                rcMonitor: default,
                lastError: FakeLastError);
            var logger = new RateLimitedLogger();

            var result = DisplayEnumerator.Enumerate(logger, bridge);

            Assert.That(result.Count, Is.EqualTo(1));
            Assert.That(result[0].Width, Is.EqualTo(0),
                "When both EnumDisplaySettingsW and rcMonitor yield no information, Width must be 0.");
            Assert.That(result[0].Height, Is.EqualTo(0),
                "When both EnumDisplaySettingsW and rcMonitor yield no information, Height must be 0.");
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void Enumerate_Result_IsReadOnlyAndWriteAttemptThrows()
        {
            var bridge = new FixedUser32Bridge(monitorCount: 2);
            var logger = new RateLimitedLogger();

            IReadOnlyList<DisplayInfo> result = DisplayEnumerator.Enumerate(logger, bridge);

            Assert.That(result.Count, Is.EqualTo(2));

            // Per Req 1.4 the returned list must not be mutable through any cast.
            // ReadOnlyCollection<T> implements IList<T>, so the cast itself succeeds,
            // but write members must throw NotSupportedException. If a future
            // implementation returns a type that does not implement IList<T>, the
            // cast itself would throw InvalidCastException instead - both are valid.
            var caught = Assert.Catch<Exception>(() =>
            {
                var mutable = (IList<DisplayInfo>)result;
                mutable.Add(new DisplayInfo(99, "Injected", 0, 0));
            });

            Assert.That(
                caught,
                Is.InstanceOf<InvalidCastException>().Or.InstanceOf<NotSupportedException>(),
                "DisplayEnumerator.Enumerate must return a read-only collection that rejects writes via IList<T> cast.");
        }

        [Test]
        public void Enumerate_CalledTwice_InvokesEnumDisplayMonitorsEachTime_NoCache()
        {
            var bridge = new CallCountingReconfigurableBridge(initialMonitorCount: 2);
            var logger = new RateLimitedLogger();

            var first = DisplayEnumerator.Enumerate(logger, bridge);
            var second = DisplayEnumerator.Enumerate(logger, bridge);

            Assert.That(first.Count, Is.EqualTo(2));
            Assert.That(second.Count, Is.EqualTo(2));
            Assert.That(
                bridge.EnumDisplayMonitorsCallCount,
                Is.EqualTo(2),
                "Per Req 5.1/5.2, DisplayEnumerator must invoke EnumDisplayMonitors on every Enumerate call (no caching across calls).");
        }

        [Test]
        public void Enumerate_AfterReconfiguration_ReflectsNewConfigurationOnSecondCall()
        {
            var bridge = new CallCountingReconfigurableBridge(initialMonitorCount: 1);
            var logger = new RateLimitedLogger();

            var first = DisplayEnumerator.Enumerate(logger, bridge);
            Assert.That(first.Count, Is.EqualTo(1));

            bridge.SetMonitorCount(3);

            var second = DisplayEnumerator.Enumerate(logger, bridge);
            Assert.That(
                second.Count,
                Is.EqualTo(3),
                "Per Req 5.3/5.4, the next Enumerate call must reflect the latest display configuration (mock hot-plug analogue).");
            Assert.That(
                new[] { second[0].Index, second[1].Index, second[2].Index },
                Is.EqualTo(new[] { 0, 1, 2 }),
                "LogicalIndex must be re-assigned from 0 on each Enumerate call.");
        }

        [Test]
        public void Enumerate_WidthAndHeight_AreAlwaysNonNegative_AcrossRepresentativeCases()
        {
            var cases = new[]
            {
                new ResolutionBridge(1, enumDisplaySettingsSucceeds: true, dmPelsWidth: 1920, dmPelsHeight: 1080, rcMonitor: default),
                new ResolutionBridge(1, enumDisplaySettingsSucceeds: false, dmPelsWidth: 0, dmPelsHeight: 0,
                    rcMonitor: new RectStruct { Left = 0, Top = 0, Right = 2560, Bottom = 1440 }),
                new ResolutionBridge(1, enumDisplaySettingsSucceeds: false, dmPelsWidth: 0, dmPelsHeight: 0,
                    rcMonitor: new RectStruct { Left = 100, Top = 100, Right = 50, Bottom = 50 }, lastError: 7777),
            };

            // Third case will log EnumDisplaySettingsW error because rcMonitor delta is non-positive.
            LogAssert.Expect(
                LogType.Error,
                new Regex(@"\[RuntimeDisplaySelector\] EnumDisplaySettingsW failed with GetLastError=7777"));

            foreach (var bridge in cases)
            {
                var logger = new RateLimitedLogger();
                var result = DisplayEnumerator.Enumerate(logger, bridge);
                Assert.That(result.Count, Is.EqualTo(1));
                Assert.That(result[0].Width, Is.GreaterThanOrEqualTo(0),
                    "DisplayInfo.Width must always be a non-negative integer.");
                Assert.That(result[0].Height, Is.GreaterThanOrEqualTo(0),
                    "DisplayInfo.Height must always be a non-negative integer.");
            }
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

            public bool GetMonitorInfo(IntPtr hMonitor, ref MonitorInfoExW lpmi)
            {
                return true;
            }

            public bool EnumDisplayDevices(string lpDevice, uint iDevNum, ref DisplayDeviceW lpDisplayDevice, uint dwFlags)
            {
                return false;
            }

            public bool EnumDisplaySettings(string lpszDeviceName, int iModeNum, ref DevModeW lpDevMode)
            {
                lpDevMode.dmPelsWidth = 1920;
                lpDevMode.dmPelsHeight = 1080;
                return true;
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

            public bool GetMonitorInfo(IntPtr hMonitor, ref MonitorInfoExW lpmi)
            {
                lpmi.szDevice = @"\\.\DISPLAY" + hMonitor.ToInt64().ToString();
                return true;
            }

            public bool EnumDisplayDevices(string lpDevice, uint iDevNum, ref DisplayDeviceW lpDisplayDevice, uint dwFlags)
            {
                return false;
            }

            public bool EnumDisplaySettings(string lpszDeviceName, int iModeNum, ref DevModeW lpDevMode)
            {
                lpDevMode.dmPelsWidth = 1920;
                lpDevMode.dmPelsHeight = 1080;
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

            public bool GetMonitorInfo(IntPtr hMonitor, ref MonitorInfoExW lpmi)
            {
                lpmi.szDevice = @"\\.\DISPLAY" + hMonitor.ToInt64().ToString();
                return true;
            }

            public bool EnumDisplayDevices(string lpDevice, uint iDevNum, ref DisplayDeviceW lpDisplayDevice, uint dwFlags)
            {
                return false;
            }

            public bool EnumDisplaySettings(string lpszDeviceName, int iModeNum, ref DevModeW lpDevMode)
            {
                lpDevMode.dmPelsWidth = 1920;
                lpDevMode.dmPelsHeight = 1080;
                return true;
            }

            public int GetLastWin32Error()
            {
                return 0;
            }
        }

        private sealed class FriendlyNameBridge : IUser32Bridge
        {
            private readonly int _monitorCount;
            private readonly System.Collections.Generic.Dictionary<string, string> _friendlyNameByDevice;
            private readonly bool _enumDisplayDevicesSucceeds;

            public FriendlyNameBridge(
                int monitorCount,
                System.Collections.Generic.Dictionary<string, string> friendlyNameByDevice,
                bool enumDisplayDevicesSucceeds = true)
            {
                _monitorCount = monitorCount;
                _friendlyNameByDevice = friendlyNameByDevice;
                _enumDisplayDevicesSucceeds = enumDisplayDevicesSucceeds;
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

            public bool GetMonitorInfo(IntPtr hMonitor, ref MonitorInfoExW lpmi)
            {
                lpmi.szDevice = @"\\.\DISPLAY" + hMonitor.ToInt64().ToString();
                return true;
            }

            public bool EnumDisplayDevices(string lpDevice, uint iDevNum, ref DisplayDeviceW lpDisplayDevice, uint dwFlags)
            {
                if (!_enumDisplayDevicesSucceeds)
                {
                    return false;
                }
                if (_friendlyNameByDevice.TryGetValue(lpDevice ?? string.Empty, out var name))
                {
                    lpDisplayDevice.DeviceString = name;
                    return true;
                }
                lpDisplayDevice.DeviceString = string.Empty;
                return true;
            }

            public bool EnumDisplaySettings(string lpszDeviceName, int iModeNum, ref DevModeW lpDevMode)
            {
                lpDevMode.dmPelsWidth = 1920;
                lpDevMode.dmPelsHeight = 1080;
                return true;
            }

            public int GetLastWin32Error()
            {
                return 0;
            }
        }

        private sealed class EmptyDeviceBridge : IUser32Bridge
        {
            private readonly int _monitorCount;
            private readonly int _lastError;

            public EmptyDeviceBridge(int monitorCount, int lastError)
            {
                _monitorCount = monitorCount;
                _lastError = lastError;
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

            public bool GetMonitorInfo(IntPtr hMonitor, ref MonitorInfoExW lpmi)
            {
                lpmi.szDevice = string.Empty;
                return true;
            }

            public bool EnumDisplayDevices(string lpDevice, uint iDevNum, ref DisplayDeviceW lpDisplayDevice, uint dwFlags)
            {
                return false;
            }

            public bool EnumDisplaySettings(string lpszDeviceName, int iModeNum, ref DevModeW lpDevMode)
            {
                lpDevMode.dmPelsWidth = 1920;
                lpDevMode.dmPelsHeight = 1080;
                return true;
            }

            public int GetLastWin32Error()
            {
                return _lastError;
            }
        }

        private sealed class GetMonitorInfoFailingBridge : IUser32Bridge
        {
            private readonly int _monitorCount;
            private readonly int _lastError;

            public GetMonitorInfoFailingBridge(int monitorCount, int lastError)
            {
                _monitorCount = monitorCount;
                _lastError = lastError;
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

            public bool GetMonitorInfo(IntPtr hMonitor, ref MonitorInfoExW lpmi)
            {
                return false;
            }

            public bool EnumDisplayDevices(string lpDevice, uint iDevNum, ref DisplayDeviceW lpDisplayDevice, uint dwFlags)
            {
                return false;
            }

            public bool EnumDisplaySettings(string lpszDeviceName, int iModeNum, ref DevModeW lpDevMode)
            {
                return false;
            }

            public int GetLastWin32Error()
            {
                return _lastError;
            }
        }

        private sealed class CallCountingReconfigurableBridge : IUser32Bridge
        {
            private int _monitorCount;

            public CallCountingReconfigurableBridge(int initialMonitorCount)
            {
                _monitorCount = initialMonitorCount;
            }

            public int EnumDisplayMonitorsCallCount { get; private set; }

            public void SetMonitorCount(int count)
            {
                _monitorCount = count;
            }

            public bool EnumDisplayMonitors(User32.MonitorEnumProc lpfnEnum)
            {
                EnumDisplayMonitorsCallCount++;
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

            public bool GetMonitorInfo(IntPtr hMonitor, ref MonitorInfoExW lpmi)
            {
                lpmi.szDevice = @"\\.\DISPLAY" + hMonitor.ToInt64().ToString();
                return true;
            }

            public bool EnumDisplayDevices(string lpDevice, uint iDevNum, ref DisplayDeviceW lpDisplayDevice, uint dwFlags)
            {
                return false;
            }

            public bool EnumDisplaySettings(string lpszDeviceName, int iModeNum, ref DevModeW lpDevMode)
            {
                lpDevMode.dmPelsWidth = 1920;
                lpDevMode.dmPelsHeight = 1080;
                return true;
            }

            public int GetLastWin32Error()
            {
                return 0;
            }
        }

        private sealed class ResolutionBridge : IUser32Bridge
        {
            private readonly int _monitorCount;
            private readonly bool _enumDisplaySettingsSucceeds;
            private readonly uint _dmPelsWidth;
            private readonly uint _dmPelsHeight;
            private readonly RectStruct _rcMonitor;
            private readonly int _lastError;

            public ResolutionBridge(
                int monitorCount,
                bool enumDisplaySettingsSucceeds,
                uint dmPelsWidth,
                uint dmPelsHeight,
                RectStruct rcMonitor,
                int lastError = 0)
            {
                _monitorCount = monitorCount;
                _enumDisplaySettingsSucceeds = enumDisplaySettingsSucceeds;
                _dmPelsWidth = dmPelsWidth;
                _dmPelsHeight = dmPelsHeight;
                _rcMonitor = rcMonitor;
                _lastError = lastError;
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

            public bool GetMonitorInfo(IntPtr hMonitor, ref MonitorInfoExW lpmi)
            {
                lpmi.szDevice = @"\\.\DISPLAY" + hMonitor.ToInt64().ToString();
                lpmi.rcMonitor = _rcMonitor;
                return true;
            }

            public bool EnumDisplayDevices(string lpDevice, uint iDevNum, ref DisplayDeviceW lpDisplayDevice, uint dwFlags)
            {
                lpDisplayDevice.DeviceString = "MockDevice";
                return true;
            }

            public bool EnumDisplaySettings(string lpszDeviceName, int iModeNum, ref DevModeW lpDevMode)
            {
                if (!_enumDisplaySettingsSucceeds)
                {
                    return false;
                }
                lpDevMode.dmPelsWidth = _dmPelsWidth;
                lpDevMode.dmPelsHeight = _dmPelsHeight;
                return true;
            }

            public int GetLastWin32Error()
            {
                return _lastError;
            }
        }
    }
}
