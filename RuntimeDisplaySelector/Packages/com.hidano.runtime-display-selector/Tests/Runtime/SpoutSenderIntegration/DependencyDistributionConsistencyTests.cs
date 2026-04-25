using System;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace Hidano.RuntimeDisplaySelector.SpoutSenderIntegration.Tests
{
    /// <summary>
    /// タスク 11.1 依存関係・配布形態の整合性確認 (Req 10.1 / 10.2 / 10.3 / 10.4)。
    /// </summary>
    /// <remarks>
    /// <para>
    /// 本ファイルは、本 spec の「依存宣言と配布形態の整合性」契約を、
    /// 自動化可能な範囲で観測可能なかたちに固定する。検査は 3 系統で構成する。
    /// </para>
    /// <list type="bullet">
    ///   <item>
    ///     <description>
    ///     <b>foundation 側 package.json への依存宣言</b>: パッケージ単一の
    ///     <c>package.json</c> (本リポジトリは <c>package-foundation</c> spec が
    ///     生成した同一 UPM パッケージを共有する) に
    ///     <c>jp.keijiro.klak.spout</c> が宣言され、バージョンが <c>2.0.6</c> 以上で
    ///     あることを検証する (Req 10.1 / 10.4)。
    ///     </description>
    ///   </item>
    ///   <item>
    ///     <description>
    ///     <b>依存宣言の二重定義禁止</b>: <c>jp.keijiro.klak.spout</c> の宣言が
    ///     <c>package.json</c> 内に 1 回だけ現れることを検証する。本 spec は
    ///     <c>package-foundation</c> 側の宣言を信頼し、二重定義を行わない (Req 10.3)。
    ///     </description>
    ///   </item>
    ///   <item>
    ///     <description>
    ///     <b>Keijiro scoped registry 案内の到達可能性</b>: パッケージ
    ///     <c>README.md</c> (foundation 側スケルトンが生成し、本 spec で追補) から
    ///     Keijiro scoped registry の追加手順 (<c>https://registry.npmjs.com</c>,
    ///     scope <c>jp.keijiro</c>) が参照可能であることを検証する (Req 10.2)。
    ///     </description>
    ///   </item>
    /// </list>
    /// </remarks>
    public sealed class DependencyDistributionConsistencyTests
    {
        private const string PackageJsonRelativePath =
            "Packages/com.hidano.runtime-display-selector/package.json";

        private const string PackageReadmeRelativePath =
            "Packages/com.hidano.runtime-display-selector/README.md";

        private const string KlakSpoutDependencyId = "jp.keijiro.klak.spout";

        private const int RequiredMajor = 2;
        private const int RequiredMinor = 0;
        private const int RequiredPatch = 6;

        // "jp.keijiro.klak.spout" : "x.y.z" の形を取る依存宣言行を抽出する。
        // 余白・改行に寛容、ダブルクォート内のバージョンのみを取り出す。
        private static readonly Regex DependencyEntryRegex = new Regex(
            "\"" + Regex.Escape(KlakSpoutDependencyId) + "\"\\s*:\\s*\"([^\"]+)\"",
            RegexOptions.Compiled);

        // -----------------------------------------------------------------
        // Req 10.1 / 10.4 — foundation 側 package.json に >= 2.0.6 が宣言されていること
        // -----------------------------------------------------------------

        [Test]
        public void PackageJson_DeclaresKlakSpoutDependencyAtRequiredVersionOrHigher()
        {
            var packageJsonPath = Path.GetFullPath(PackageJsonRelativePath);
            Assert.That(File.Exists(packageJsonPath), Is.True,
                "Expected package.json at '" + PackageJsonRelativePath + "'. " +
                "Req 10.1 assumes the foundation-side package.json is the single source " +
                "of dependency declarations for this UPM package.");

            var content = File.ReadAllText(packageJsonPath);
            var matches = DependencyEntryRegex.Matches(content);

            Assert.That(matches.Count, Is.GreaterThanOrEqualTo(1),
                "package.json must declare a '" + KlakSpoutDependencyId + "' dependency " +
                "(Req 10.1). The KlakSpout wrapper relies on this dependency being " +
                "declared by the foundation-side package.json.");

            var declaredVersion = matches[0].Groups[1].Value;
            Assert.That(
                IsVersionAtLeast(declaredVersion, RequiredMajor, RequiredMinor, RequiredPatch),
                Is.True,
                "package.json declares '" + KlakSpoutDependencyId + "' = '" + declaredVersion +
                "', but Req 10.1 / 10.4 require >= " + RequiredMajor + "." + RequiredMinor + "." +
                RequiredPatch + ". The wrapper layer must not attempt runtime version rewriting " +
                "(Req 10.4); fix the declaration in the foundation-side package.json instead.");
        }

        // -----------------------------------------------------------------
        // Req 10.3 — 本 spec は package.json の依存宣言を二重定義しない
        // -----------------------------------------------------------------

        [Test]
        public void PackageJson_DoesNotDoubleDeclareKlakSpoutDependency()
        {
            var packageJsonPath = Path.GetFullPath(PackageJsonRelativePath);
            Assert.That(File.Exists(packageJsonPath), Is.True,
                "Expected package.json at '" + PackageJsonRelativePath + "'.");

            var content = File.ReadAllText(packageJsonPath);
            var matches = DependencyEntryRegex.Matches(content);

            Assert.That(matches.Count, Is.EqualTo(1),
                "Found " + matches.Count + " declarations of '" + KlakSpoutDependencyId +
                "' in package.json. Req 10.3 requires exactly one declaration: the " +
                "foundation-side package.json owns this dependency, and the " +
                "spout-sender-integration spec must not introduce additional declarations.");
        }

        // -----------------------------------------------------------------
        // Req 10.2 — README から Keijiro scoped registry 案内が参照可能であること
        // -----------------------------------------------------------------

        [Test]
        public void PackageReadme_ReferencesKeijiroScopedRegistry()
        {
            var readmePath = Path.GetFullPath(PackageReadmeRelativePath);
            Assert.That(File.Exists(readmePath), Is.True,
                "Expected README.md at '" + PackageReadmeRelativePath + "'. " +
                "Req 10.2 assumes the foundation-side README skeleton documents the " +
                "scoped registry prerequisite for the user.");

            var content = File.ReadAllText(readmePath);

            Assert.That(content.IndexOf("jp.keijiro", StringComparison.Ordinal),
                Is.GreaterThanOrEqualTo(0),
                "README.md must mention the 'jp.keijiro' scope so that the user can " +
                "configure the Keijiro scoped registry (Req 10.2).");

            Assert.That(content.IndexOf("registry.npmjs.com", StringComparison.Ordinal),
                Is.GreaterThanOrEqualTo(0),
                "README.md must reference the 'https://registry.npmjs.com' registry URL " +
                "for the Keijiro scoped registry guidance (Req 10.2).");

            Assert.That(content.IndexOf("scopedRegistries", StringComparison.Ordinal),
                Is.GreaterThanOrEqualTo(0),
                "README.md must show how to add the registry under the 'scopedRegistries' " +
                "section of 'Packages/manifest.json' (Req 10.2).");
        }

        // =================================================================
        // Helpers
        // =================================================================

        /// <summary>
        /// SemVer-lite な比較。UPM が許容する "x.y.z" 形式を前提に、major/minor/patch を
        /// 数値として比較する。プリリリースタグ ("-preview" 等) は無視する。
        /// </summary>
        private static bool IsVersionAtLeast(
            string declared, int requiredMajor, int requiredMinor, int requiredPatch)
        {
            // ハイフン以降のプリリリースタグを除去 (例: "2.0.6-preview" → "2.0.6")
            var dash = declared.IndexOf('-');
            var core = dash >= 0 ? declared.Substring(0, dash) : declared;

            var parts = core.Split('.');
            if (parts.Length < 3) return false;
            if (!int.TryParse(parts[0], out var major)) return false;
            if (!int.TryParse(parts[1], out var minor)) return false;
            if (!int.TryParse(parts[2], out var patch)) return false;

            if (major != requiredMajor) return major > requiredMajor;
            if (minor != requiredMinor) return minor > requiredMinor;
            return patch >= requiredPatch;
        }
    }
}
