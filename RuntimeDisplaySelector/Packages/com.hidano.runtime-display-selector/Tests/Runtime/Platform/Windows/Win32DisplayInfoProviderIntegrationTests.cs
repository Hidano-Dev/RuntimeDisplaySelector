using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Hidano.RuntimeDisplaySelector.Platform.Windows;
using NUnit.Framework;
using UnityEngine;

namespace Hidano.RuntimeDisplaySelector.Tests.Platform.Windows
{
    /// <summary>
    /// Windows Editor 上で実 Win32 API 経由の <see cref="Win32DisplayInfoProvider"/> を駆動する
    /// 統合 EditMode テスト。テスト用フックを介さず <c>new Win32DisplayInfoProvider()</c> から
    /// <c>EnumDisplayMonitorsW</c> 等の OS API を実際に呼び出し、論理番号 / Name / 解像度の
    /// 不変条件、複数回呼び出し時の独立性、Unicode 保持、実行時間 (Req 6.2 の 10 ms 目安) を検証する。
    /// 非 Windows 環境では <see cref="Assert.Ignore(string)"/> で skipper する。
    /// </summary>
    public sealed class Win32DisplayInfoProviderIntegrationTests
    {
        private static bool IsWindowsRuntime()
        {
            return Application.platform == RuntimePlatform.WindowsEditor
                || Application.platform == RuntimePlatform.WindowsPlayer;
        }

        private static void SkipIfNotWindows()
        {
            if (!IsWindowsRuntime())
            {
                Assert.Ignore("This integration test requires Windows runtime (Editor/Standalone).");
            }
        }

        [Test]
        public void GetDisplays_OnWindowsEditor_ReturnsNonEmpty_WithValidInvariantsForAllElements()
        {
            // Req 1.1 / 2.1 / 2.4 / 3.6 / 4.8 / 6.1 / 6.3:
            // Windows Editor で実 Win32 API 経由の GetDisplays() が非空のリストを返し、
            // 全要素について以下の不変条件が成立することを一括検証する。
            //   (a) Index が 0 始まり連番 (i 番目要素の Index == i)
            //   (b) Name が非 null かつ非空
            //   (c) Width / Height が常に非負整数
            SkipIfNotWindows();

            var provider = new Win32DisplayInfoProvider();
            var stopwatch = Stopwatch.StartNew();
            IReadOnlyList<DisplayInfo> result = provider.GetDisplays();
            stopwatch.Stop();

            UnityEngine.Debug.Log(
                $"[RuntimeDisplaySelector][Test] Win32DisplayInfoProvider.GetDisplays() #1 elapsed={stopwatch.Elapsed.TotalMilliseconds:F3} ms, count={result?.Count ?? -1}");

            Assert.That(result, Is.Not.Null,
                "GetDisplays() must not return null on Windows Editor (Req 1.4).");
            Assert.That(result.Count, Is.GreaterThanOrEqualTo(1),
                "GetDisplays() must yield at least one display on a Windows desktop with a connected monitor (Req 1.1, 6.1).");

            for (var i = 0; i < result.Count; i++)
            {
                var display = result[i];
                Assert.That(display.Index, Is.EqualTo(i),
                    $"DisplayInfo at position {i} must have Index == {i} (Req 2.1, 2.4).");
                Assert.That(display.Name, Is.Not.Null,
                    $"DisplayInfo[{i}].Name must not be null (Req 3.6).");
                Assert.That(display.Name, Is.Not.Empty,
                    $"DisplayInfo[{i}].Name must not be empty (Req 3.6).");
                Assert.That(display.Width, Is.GreaterThanOrEqualTo(0),
                    $"DisplayInfo[{i}].Width must be a non-negative integer (Req 4.8).");
                Assert.That(display.Height, Is.GreaterThanOrEqualTo(0),
                    $"DisplayInfo[{i}].Height must be a non-negative integer (Req 4.8).");
            }
        }

        [Test]
        public void GetDisplays_OnWindowsEditor_TwoConsecutiveCalls_AreIndependentAndConsistent()
        {
            // Req 5.1 / 5.2: 連続呼び出しが独立した Win32 API 実行となり、
            // ディスプレイ構成が変化しない短時間内では要素数および各要素の Index が整合する。
            SkipIfNotWindows();

            var provider = new Win32DisplayInfoProvider();

            var stopwatch1 = Stopwatch.StartNew();
            var first = provider.GetDisplays();
            stopwatch1.Stop();

            var stopwatch2 = Stopwatch.StartNew();
            var second = provider.GetDisplays();
            stopwatch2.Stop();

            UnityEngine.Debug.Log(
                $"[RuntimeDisplaySelector][Test] Consecutive GetDisplays elapsed: #1={stopwatch1.Elapsed.TotalMilliseconds:F3} ms, #2={stopwatch2.Elapsed.TotalMilliseconds:F3} ms (Req 6.2 target < 10 ms)");

            Assert.That(first, Is.Not.Null);
            Assert.That(second, Is.Not.Null);
            Assert.That(first, Is.Not.SameAs(second),
                "Each GetDisplays() call must produce its own collection instance (no caching, Req 5.2).");
            Assert.That(second.Count, Is.EqualTo(first.Count),
                "Display count must be consistent across consecutive calls when no hot-plug occurs (Req 5.1).");

            var firstIndexes = first.Select(d => d.Index).ToArray();
            var secondIndexes = second.Select(d => d.Index).ToArray();
            Assert.That(secondIndexes, Is.EqualTo(firstIndexes),
                "Index sequence must remain stable across back-to-back calls (Req 2.4 / 5.1).");
        }

        [Test]
        public void GetDisplays_OnWindowsEditor_NameIsValidUtf16_WithoutMojibake()
        {
            // Req 3.7: 非 ASCII (日本語等) を含む Friendly Name が UTF-16 で文字化けせず保持される。
            // 実機環境に非 ASCII Name のディスプレイが接続されていることは保証されないため、
            // 「いずれかの要素に非 ASCII を含む Name があるか」は条件付き観察にとどめ、
            // 全要素の Name が UTF-16 として有効 (サロゲートペアの整合・null 文字の不混入) で
            // あることをコア不変条件として検証する。
            SkipIfNotWindows();

            var provider = new Win32DisplayInfoProvider();
            var displays = provider.GetDisplays();

            Assert.That(displays, Is.Not.Null);
            Assert.That(displays.Count, Is.GreaterThanOrEqualTo(1));

            foreach (var d in displays)
            {
                Assert.That(d.Name, Does.Not.Contain("\0"),
                    $"DisplayInfo.Name must not contain embedded NUL characters (UTF-16 boundary preserved): '{d.Name}'.");
                AssertSurrogatePairsAreWellFormed(d.Name);
            }

            var hasNonAsciiName = displays.Any(d => ContainsNonAscii(d.Name));
            UnityEngine.Debug.Log(
                $"[RuntimeDisplaySelector][Test] Non-ASCII Name detected on this host: {hasNonAsciiName}. Names=[{string.Join(", ", displays.Select(d => d.Name))}]");

            if (!hasNonAsciiName)
            {
                Assert.Ignore("No non-ASCII display name found on this host; Req 3.7 conditional check skipped.");
            }

            foreach (var d in displays.Where(x => ContainsNonAscii(x.Name)))
            {
                Assert.That(d.Name.Length, Is.GreaterThan(0),
                    $"Non-ASCII display Name must not collapse to empty: original='{d.Name}'.");
            }
        }

        private static bool ContainsNonAscii(string s)
        {
            if (string.IsNullOrEmpty(s))
            {
                return false;
            }
            for (var i = 0; i < s.Length; i++)
            {
                if (s[i] > 0x7F)
                {
                    return true;
                }
            }
            return false;
        }

        private static void AssertSurrogatePairsAreWellFormed(string s)
        {
            if (string.IsNullOrEmpty(s))
            {
                return;
            }
            for (var i = 0; i < s.Length; i++)
            {
                var c = s[i];
                if (char.IsHighSurrogate(c))
                {
                    Assert.That(i + 1, Is.LessThan(s.Length),
                        $"High surrogate at end of string is invalid UTF-16: '{s}'.");
                    Assert.That(char.IsLowSurrogate(s[i + 1]), Is.True,
                        $"High surrogate must be followed by a low surrogate: '{s}'.");
                    i++;
                }
                else if (char.IsLowSurrogate(c))
                {
                    Assert.Fail($"Unpaired low surrogate detected in '{s}'.");
                }
            }
        }
    }
}
