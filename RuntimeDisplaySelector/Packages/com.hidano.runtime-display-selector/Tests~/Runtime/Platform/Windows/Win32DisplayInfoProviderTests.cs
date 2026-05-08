using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Text.RegularExpressions;
using Hidano.RuntimeDisplaySelector.Platform.Windows;
using Hidano.RuntimeDisplaySelector.Platform.Windows.Interop;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Hidano.RuntimeDisplaySelector.Tests.Platform.Windows
{
    public sealed class Win32DisplayInfoProviderTests
    {
        [SetUp]
        public void ResetWarnedFlagBeforeEachTest()
        {
            PlatformGate.ResetWarnedFlagForTesting();
        }

        [Test]
        public void Constructor_WithNoArguments_Succeeds()
        {
            // Req 8.3 / 1.7: pure C# クラスで new による直接生成が可能。
            var provider = new Win32DisplayInfoProvider();
            Assert.That(provider, Is.Not.Null);
        }

        [Test]
        public void Type_DoesNotInheritMonoBehaviourOrScriptableObject()
        {
            // Req 1.7 / 8.1: MonoBehaviour / ScriptableObject を継承しないピュア C# クラス。
            var type = typeof(Win32DisplayInfoProvider);
            Assert.That(typeof(MonoBehaviour).IsAssignableFrom(type), Is.False,
                "Win32DisplayInfoProvider must not inherit MonoBehaviour.");
            Assert.That(typeof(ScriptableObject).IsAssignableFrom(type), Is.False,
                "Win32DisplayInfoProvider must not inherit ScriptableObject.");
        }

        [Test]
        public void Type_ImplementsIDisplayInfoProvider()
        {
            // Req 1.1 / 10.1: package-foundation の IDisplayInfoProvider を実装する。
            Assert.That(
                typeof(IDisplayInfoProvider).IsAssignableFrom(typeof(Win32DisplayInfoProvider)),
                Is.True,
                "Win32DisplayInfoProvider must implement IDisplayInfoProvider.");
        }

        [Test]
        public void Type_LivesUnderHidanoRuntimeDisplaySelectorNamespace()
        {
            // Req 1.2: Hidano.RuntimeDisplaySelector ルート名前空間配下に配置される。
            var ns = typeof(Win32DisplayInfoProvider).Namespace;
            Assert.That(ns, Does.StartWith("Hidano.RuntimeDisplaySelector"),
                "Win32DisplayInfoProvider must live under the Hidano.RuntimeDisplaySelector root namespace.");
        }

        [Test]
        public void GetDisplays_OnNonWindows_ReturnsEmptyReadOnlyList_AndDoesNotThrow()
        {
            // Req 1.8 / 1.9 / 6.5: 非 Windows では空 IReadOnlyList<DisplayInfo> を返し例外を投げない。
            var provider = new Win32DisplayInfoProvider(
                gate: new PlatformGate(),
                logger: new RateLimitedLogger(),
                isWindowsOverrideForTesting: false,
                enumerate: null);

            LogAssert.Expect(
                LogType.Warning,
                new Regex(@"\[RuntimeDisplaySelector\].*Windows 専用"));

            IReadOnlyList<DisplayInfo> result = null;
            Assert.DoesNotThrow(() => result = provider.GetDisplays(),
                "GetDisplays must never throw on non-Windows.");

            Assert.That(result, Is.Not.Null, "GetDisplays must not return null.");
            Assert.That(result.Count, Is.EqualTo(0), "GetDisplays must return an empty list on non-Windows.");
        }

        [Test]
        public void GetDisplays_OnNonWindows_EmitsWarningOnlyOnce_AcrossRepeatedCalls()
        {
            // Req 1.8: 非 Windows 警告はプロセス内で 1 回限り。
            var provider = new Win32DisplayInfoProvider(
                gate: new PlatformGate(),
                logger: new RateLimitedLogger(),
                isWindowsOverrideForTesting: false,
                enumerate: null);

            LogAssert.Expect(
                LogType.Warning,
                new Regex(@"\[RuntimeDisplaySelector\].*Windows 専用"));

            provider.GetDisplays();
            provider.GetDisplays();
            provider.GetDisplays();

            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void GetDisplays_OnWindows_DelegatesToEnumeratorResult()
        {
            // Req 1.4 / 5.1 / 5.2: Windows 経路では DisplayEnumerator.Enumerate の結果を
            // そのまま読み取り専用で返却する。
            var expected = new List<DisplayInfo>
            {
                new DisplayInfo(0, "Mock Display 0", 1920, 1080),
                new DisplayInfo(1, "Mock Display 1", 2560, 1440),
            }.AsReadOnly();

            var callCount = 0;
            IReadOnlyList<DisplayInfo> Enumerate(RateLimitedLogger _)
            {
                callCount++;
                return expected;
            }

            var provider = new Win32DisplayInfoProvider(
                gate: new PlatformGate(),
                logger: new RateLimitedLogger(),
                isWindowsOverrideForTesting: true,
                enumerate: Enumerate);

            var result = provider.GetDisplays();

            Assert.That(callCount, Is.EqualTo(1));
            Assert.That(result, Is.Not.Null);
            Assert.That(result.Count, Is.EqualTo(2));
            Assert.That(result[0].Name, Is.EqualTo("Mock Display 0"));
            Assert.That(result[1].Name, Is.EqualTo("Mock Display 1"));
            Assert.That(result, Is.SameAs(expected),
                "GetDisplays must return the enumerator result as-is on Windows.");
        }

        [Test]
        public void GetDisplays_OnWindows_DoesNotCacheBetweenCalls()
        {
            // Req 5.2: 内部キャッシュを持たない。
            var callCount = 0;
            IReadOnlyList<DisplayInfo> Enumerate(RateLimitedLogger _)
            {
                callCount++;
                return new List<DisplayInfo>
                {
                    new DisplayInfo(0, "Display 0", 800, 600),
                }.AsReadOnly();
            }

            var provider = new Win32DisplayInfoProvider(
                gate: new PlatformGate(),
                logger: new RateLimitedLogger(),
                isWindowsOverrideForTesting: true,
                enumerate: Enumerate);

            var first = provider.GetDisplays();
            var second = provider.GetDisplays();
            var third = provider.GetDisplays();

            Assert.That(first.Count, Is.EqualTo(1));
            Assert.That(second.Count, Is.EqualTo(1));
            Assert.That(third.Count, Is.EqualTo(1));
            Assert.That(callCount, Is.EqualTo(3),
                "GetDisplays must invoke the enumerator on every call (no caching across calls).");
        }

        [Test]
        public void GetDisplays_OnWindows_DoesNotEmitNonWindowsWarning()
        {
            // Req 1.8 否定形: Windows 経路では非 Windows 警告ログを出力しない。
            var provider = new Win32DisplayInfoProvider(
                gate: new PlatformGate(),
                logger: new RateLimitedLogger(),
                isWindowsOverrideForTesting: true,
                enumerate: _ => new ReadOnlyCollection<DisplayInfo>(new List<DisplayInfo>()));

            provider.GetDisplays();
            provider.GetDisplays();

            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void GetDisplays_OnWindows_WhenAllWin32CallsFail_ReturnsEmptyAndLogsEnumDisplayMonitorsErrorOnce()
        {
            // Req 7.2 / 7.6 / 7.7: Win32 全段階失敗時は例外を伝播させず空リストを返し、
            // EnumDisplayMonitorsW のエラーログがプロセス内 1 回のみ出力されることを検証する。
            const int FakeLastError = 1234;
            LogAssert.Expect(
                LogType.Error,
                new Regex(@"\[RuntimeDisplaySelector\] EnumDisplayMonitorsW failed with GetLastError=" + FakeLastError));

            var bridge = new AlwaysFalseUser32Bridge(FakeLastError);
            var provider = new Win32DisplayInfoProvider(
                gate: new PlatformGate(),
                logger: new RateLimitedLogger(),
                isWindowsOverrideForTesting: true,
                enumerate: logger => DisplayEnumerator.Enumerate(logger, bridge));

            IReadOnlyList<DisplayInfo> result = null;
            Assert.DoesNotThrow(() => result = provider.GetDisplays(),
                "GetDisplays must never throw when all Win32 calls fail.");

            Assert.That(result, Is.Not.Null, "GetDisplays must not return null even on Win32 failure.");
            Assert.That(result.Count, Is.EqualTo(0),
                "GetDisplays must return an empty list when EnumDisplayMonitors fails.");

            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void GetDisplays_OnWindows_WhenEnumerateThrowsUnexpectedException_LogsErrorAndReturnsEmpty()
        {
            // Req 7.6 防衛的契約: 想定外の例外も呼び出し元に伝播させず、
            // Debug.LogError で記録した上で空リストを返却することを検証する。
            LogAssert.Expect(
                LogType.Error,
                new Regex(@"\[RuntimeDisplaySelector\].*Win32DisplayInfoProvider\.GetDisplays.*InvalidOperationException"));

            var provider = new Win32DisplayInfoProvider(
                gate: new PlatformGate(),
                logger: new RateLimitedLogger(),
                isWindowsOverrideForTesting: true,
                enumerate: _ => throw new InvalidOperationException("injected for test"));

            IReadOnlyList<DisplayInfo> result = null;
            Assert.DoesNotThrow(() => result = provider.GetDisplays(),
                "GetDisplays must never propagate unexpected exceptions to callers.");

            Assert.That(result, Is.Not.Null,
                "GetDisplays must not return null even when the enumerator throws.");
            Assert.That(result.Count, Is.EqualTo(0),
                "GetDisplays must return an empty list when the enumerator throws.");

            LogAssert.NoUnexpectedReceived();
        }

        private sealed class AlwaysFalseUser32Bridge : IUser32Bridge
        {
            private readonly int _lastError;

            public AlwaysFalseUser32Bridge(int lastError)
            {
                _lastError = lastError;
            }

            public bool EnumDisplayMonitors(User32.MonitorEnumProc lpfnEnum)
            {
                return false;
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

        [Test]
        public void GetDisplays_OnWindows_ReturnsReadOnlyList_RejectingMutationViaIListCast()
        {
            // Req 1.4: 戻り値は読み取り専用契約。IList<T> キャスト経由の書き換えは拒否される。
            var enumeratorOutput = new List<DisplayInfo>
            {
                new DisplayInfo(0, "Display 0", 1920, 1080),
            }.AsReadOnly();

            var provider = new Win32DisplayInfoProvider(
                gate: new PlatformGate(),
                logger: new RateLimitedLogger(),
                isWindowsOverrideForTesting: true,
                enumerate: _ => enumeratorOutput);

            var result = provider.GetDisplays();

            Assert.That(result.Count, Is.EqualTo(1));

            var caught = Assert.Catch<Exception>(() =>
            {
                var mutable = (IList<DisplayInfo>)result;
                mutable.Add(new DisplayInfo(99, "Injected", 0, 0));
            });

            Assert.That(
                caught,
                Is.InstanceOf<InvalidCastException>().Or.InstanceOf<NotSupportedException>(),
                "GetDisplays must return a read-only collection that rejects writes via IList<T> cast.");
        }
    }
}
