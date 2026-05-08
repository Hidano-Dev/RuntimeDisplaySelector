using System.Text.RegularExpressions;
using Hidano.RuntimeDisplaySelector.Platform.Windows;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Hidano.RuntimeDisplaySelector.Tests.Platform.Windows
{
    public sealed class PlatformGateTests
    {
        [SetUp]
        public void ResetWarnedFlagBeforeEachTest()
        {
            PlatformGate.ResetWarnedFlagForTesting();
        }

        [Test]
        public void IsWindows_OnWindowsEditor_ReturnsTrue()
        {
            // Windows Editor 前提。Editor 上で Application.platform が WindowsEditor であることを期待する。
            Assume.That(
                Application.platform,
                Is.EqualTo(RuntimePlatform.WindowsEditor),
                "This test assumes execution on the Windows Editor.");

            var gate = new PlatformGate();

            Assert.That(gate.IsWindows(), Is.True);
        }

        [Test]
        public void NotifyIfNonWindowsOnce_NonWindowsCalledTwice_EmitsWarningOnlyOnce()
        {
            var gate = new PlatformGate();
            var logger = new RateLimitedLogger();

            LogAssert.Expect(
                LogType.Warning,
                new Regex(@"\[RuntimeDisplaySelector\].*本パッケージは Windows 専用"));

            gate.NotifyIfNonWindowsOnceForTesting(logger, isWindows: false);
            gate.NotifyIfNonWindowsOnceForTesting(logger, isWindows: false);

            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void NotifyIfNonWindowsOnce_WhenWindows_EmitsNoWarning()
        {
            var gate = new PlatformGate();
            var logger = new RateLimitedLogger();

            gate.NotifyIfNonWindowsOnceForTesting(logger, isWindows: true);

            LogAssert.NoUnexpectedReceived();
        }
    }
}
