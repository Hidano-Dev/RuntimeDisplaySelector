using System.Text.RegularExpressions;
using Hidano.RuntimeDisplaySelector.Platform.Windows;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Hidano.RuntimeDisplaySelector.Tests.Platform.Windows
{
    public sealed class RateLimitedLoggerTests
    {
        [Test]
        public void LogErrorOnce_SameKeyCalledTwice_EmitsLogErrorOnlyOnce()
        {
            var logger = new RateLimitedLogger();

            LogAssert.Expect(
                LogType.Error,
                new Regex(@"\[RuntimeDisplaySelector\] EnumDisplayMonitors failed with GetLastError=5\."));

            logger.LogErrorOnce("EnumDisplayMonitors", 5);
            logger.LogErrorOnce("EnumDisplayMonitors", 5);

            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void LogErrorOnce_DifferentKeys_EmitLogErrorForEachKey()
        {
            var logger = new RateLimitedLogger();

            LogAssert.Expect(
                LogType.Error,
                new Regex(@"\[RuntimeDisplaySelector\] FuncA failed with GetLastError=1\."));
            LogAssert.Expect(
                LogType.Error,
                new Regex(@"\[RuntimeDisplaySelector\] FuncA failed with GetLastError=2\."));
            LogAssert.Expect(
                LogType.Error,
                new Regex(@"\[RuntimeDisplaySelector\] FuncB failed with GetLastError=1\."));

            logger.LogErrorOnce("FuncA", 1);
            logger.LogErrorOnce("FuncA", 2);
            logger.LogErrorOnce("FuncB", 1);

            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void LogWarningOnce_SameKeyCalledTwice_EmitsLogWarningOnlyOnce()
        {
            var logger = new RateLimitedLogger();

            LogAssert.Expect(
                LogType.Warning,
                new Regex(@"\[RuntimeDisplaySelector\] running on non-Windows platform"));

            logger.LogWarningOnce("NonWindowsPlatform", "running on non-Windows platform");
            logger.LogWarningOnce("NonWindowsPlatform", "running on non-Windows platform");

            LogAssert.NoUnexpectedReceived();
        }
    }
}
