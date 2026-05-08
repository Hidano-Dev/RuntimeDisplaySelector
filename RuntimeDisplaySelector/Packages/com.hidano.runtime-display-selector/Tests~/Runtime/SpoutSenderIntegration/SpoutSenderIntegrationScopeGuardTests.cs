using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace Hidano.RuntimeDisplaySelector.SpoutSenderIntegration.Tests
{
    /// <summary>
    /// タスク 9.3 (P) スコープ越境ガードのレビュー用テスト。
    /// spout-sender-integration spec が他 spec の責務範囲 (display-assignment の
    /// <c>Camera.rect</c> 操作、samples-and-docs の受信側手順、
    /// 代替伝送方式 NDI / Syphon) に踏み込まないことを静的解析的に固定する
    /// (Req 11.1 / 11.2 / 11.3 / 11.4 / 13.2)。
    /// </summary>
    /// <remarks>
    /// <para>
    /// 検査は 2 系統で構成する。
    /// </para>
    /// <list type="bullet">
    /// <item>
    /// <description>
    /// <b>ソース検索</b>: <c>Runtime/SpoutSenderIntegration/</c> 配下の C# ソースに対して
    /// コメント (line / block / XML doc) を除去したうえで、<c>.rect</c> への代入や
    /// 代替伝送方式 (Klak.Ndi / Syphon 等) の <c>using</c> 文の出現を検出する。
    /// 出現があれば即 Red にすることで、レビュー外のスコープ越境を CI で早期検出する。
    /// </description>
    /// </item>
    /// <item>
    /// <description>
    /// <b>公開シグネチャ検査</b>: Runtime アセンブリの exported types から
    /// 名前に NDI / Syphon / WebRTC / OBS / TouchDesigner / Receiver を含む型を一切
    /// 公開していないことをリフレクションで確認する。代替伝送 / 受信側手順は
    /// 抽象境界 (<c>package-foundation</c> Req 5) を通じて将来 spec に委譲される責務であり、
    /// 本 spec で公開型として導入することは禁止される (Req 11.3 / 11.4)。
    /// </description>
    /// </item>
    /// </list>
    /// <para>
    /// タスク 9.3 観測可能完了状態 — 境界越境テストが Green、将来リグレッションで越境が入ると Red になる。
    /// </para>
    /// </remarks>
    public sealed class SpoutSenderIntegrationScopeGuardTests
    {
        private const string IntegrationRelativePath =
            "Packages/com.hidano.runtime-display-selector/Runtime/SpoutSenderIntegration";

        // --- Source scrubbing primitives ---
        // 並び順は厳密: ブロックコメントを先に剥がしてから行コメントを剥がす
        // (XML doc コメント "///" は //-プレフィックスなので行コメント側で吸収される)。
        private static readonly Regex BlockCommentRegex =
            new Regex(@"/\*[\s\S]*?\*/", RegexOptions.Compiled);

        private static readonly Regex LineCommentRegex =
            new Regex(@"//[^\r\n]*", RegexOptions.Compiled);

        // 代入かどうかの判定: ".rect = ..." (= の直後が = ではないこと) にマッチ。
        // 等価比較 ".rect ==" や "==" 全体は除外する。
        private static readonly Regex RectAssignmentRegex =
            new Regex(@"\.rect\s*=(?!=)", RegexOptions.Compiled);

        // -----------------------------------------------------------------
        // Req 11.2 — Camera.rect (ViewportRect) 上書きは display-assignment spec の責務
        // -----------------------------------------------------------------

        [Test]
        public void IntegrationSources_DoNotAssignCameraRect()
        {
            var files = GetIntegrationSourceFiles();
            Assert.That(files, Is.Not.Empty,
                $"Expected at least one *.cs file under '{IntegrationRelativePath}' to scan for Req 11.2. " +
                "If this directory was renamed, update IntegrationRelativePath.");

            var violations = new List<string>();
            foreach (var file in files)
            {
                var stripped = StripComments(File.ReadAllText(file));
                foreach (Match m in RectAssignmentRegex.Matches(stripped))
                {
                    violations.Add($"{file} (offset={m.Index}): forbidden assignment to '.rect'.");
                }
            }

            Assert.That(violations, Is.Empty,
                "spout-sender-integration spec must not write to 'Camera.rect' or any '.rect' member " +
                "(Req 11.2). ViewportRect manipulation is the sole responsibility of display-assignment " +
                "spec. If this rule blocks intentional work, raise a scope realignment per Req 11.5. " +
                "Violations:\n" + string.Join("\n", violations));
        }

        // -----------------------------------------------------------------
        // Req 11.4 — NDI / Syphon 等代替伝送方式の公開型を導入しない
        // -----------------------------------------------------------------

        [Test]
        public void RuntimeAssembly_DoesNotExposeAlternativeTransportPublicTypes()
        {
            // 大文字小文字を問わずチェックする。
            // Spout 関連型 (KlakSpoutSenderStore など) が誤検知されない単語を選ぶこと。
            string[] forbiddenKeywords =
            {
                "Ndi",
                "Syphon",
                "WebRtc",
            };

            var assembly = typeof(KlakSpoutSenderStore).Assembly;
            var violations = new List<string>();

            foreach (var t in assembly.GetExportedTypes())
            {
                var fullName = t.FullName ?? string.Empty;
                foreach (var keyword in forbiddenKeywords)
                {
                    if (fullName.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        violations.Add(
                            $"Public type '{fullName}' contains forbidden alt-transport keyword '{keyword}'.");
                    }
                }
            }

            Assert.That(violations, Is.Empty,
                "spout-sender-integration spec must not introduce public types for alternative " +
                "transports (NDI / Syphon / WebRTC). Such transports must remain abstracted via " +
                "package-foundation Req 5 and implemented in future, separate specs (Req 11.4). " +
                "Violations:\n" + string.Join("\n", violations));
        }

        // -----------------------------------------------------------------
        // Req 11.3 — 受信側アプリ (OBS / TouchDesigner) の構成要素を本 spec で導入しない
        // -----------------------------------------------------------------

        [Test]
        public void RuntimeAssembly_DoesNotExposeReceiverSideHelperPublicTypes()
        {
            // OBS / TouchDesigner / 受信側 setup ヘルパは samples-and-docs spec の責務。
            // 「Receiver」「ReceiverSetup」等の公開型もここで除外する。
            string[] forbiddenKeywords =
            {
                "ObsStudio",
                "TouchDesigner",
                "Receiver",
                "ReceiverSetup",
            };

            var assembly = typeof(KlakSpoutSenderStore).Assembly;
            var violations = new List<string>();

            foreach (var t in assembly.GetExportedTypes())
            {
                var fullName = t.FullName ?? string.Empty;
                foreach (var keyword in forbiddenKeywords)
                {
                    if (fullName.IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        violations.Add(
                            $"Public type '{fullName}' contains forbidden receiver-side keyword '{keyword}'.");
                    }
                }
            }

            Assert.That(violations, Is.Empty,
                "spout-sender-integration spec must not expose receiver-side helper types (OBS / " +
                "TouchDesigner / generic Receiver). Receiver setup belongs to samples-and-docs spec " +
                "(Req 11.3). Violations:\n" + string.Join("\n", violations));
        }

        // -----------------------------------------------------------------
        // Req 11.4 (補強) — 代替伝送方式の名前空間を using 文で取り込まない
        // -----------------------------------------------------------------

        [Test]
        public void IntegrationSources_DoNotImportAlternativeTransportNamespaces()
        {
            // 取り込み禁止の名前空間 (代替伝送方式)。Klak.Spout は許可される唯一の Klak 名前空間。
            string[] forbiddenUsingNamespaces =
            {
                "Klak.Ndi",
                "Klak.Syphon",
                "Syphon",
                "Unity.WebRTC",
            };

            var files = GetIntegrationSourceFiles();
            Assert.That(files, Is.Not.Empty,
                $"Expected at least one *.cs file under '{IntegrationRelativePath}' to scan for Req 11.4.");

            var violations = new List<string>();
            foreach (var file in files)
            {
                var stripped = StripComments(File.ReadAllText(file));
                foreach (var ns in forbiddenUsingNamespaces)
                {
                    // "using <ns>;" もしくは "using <ns>.<sub>;" の両方を検出。
                    var pattern = new Regex(
                        @"^\s*using\s+" + Regex.Escape(ns) + @"(\.[A-Za-z0-9_.]+)?\s*;",
                        RegexOptions.Multiline);
                    foreach (Match m in pattern.Matches(stripped))
                    {
                        violations.Add($"{file}: forbidden 'using {ns}...' statement at offset {m.Index}.");
                    }
                }
            }

            Assert.That(violations, Is.Empty,
                "spout-sender-integration spec must not import alternative transport namespaces " +
                "(Klak.Ndi / Klak.Syphon / Syphon / Unity.WebRTC). Req 11.4 keeps alt-transports " +
                "behind the package-foundation Req 5 abstraction; concrete implementations belong " +
                "to future specs. Violations:\n" + string.Join("\n", violations));
        }

        // -----------------------------------------------------------------
        // Req 11.1 / 13.2 — 高レベル assign / facade API を本 spec が公開しない
        // -----------------------------------------------------------------

        [Test]
        public void RuntimeAssembly_DoesNotExposeHigherLevelAssignerOrFacadePublicTypes()
        {
            // 高レベル "Assigner" は display-assignment spec の責務、
            // "Facade" MonoBehaviour は entry-point-facade spec の責務 (Req 13.2)。
            // 名前ベースで本 spec が誤って導入していないことを固定する。
            //
            // 注意: "AssignmentRecord" (assignment-persistence) や "DisplayAssigner" (display-assignment)
            // は package-foundation 側の Port として既に導入される可能性があるため、ここでは
            // 「本 spec が新規に追加した可能性のある具象型」を漏出させていないかを名前で照合する。
            string[] forbiddenKeywords =
            {
                "DisplayAssigner",
                "ViewportRect",
                "RuntimeDisplaySelectorFacade",
                "EntryPointFacade",
            };

            var assembly = typeof(KlakSpoutSenderStore).Assembly;
            var spoutAdjacentTypes = assembly
                .GetExportedTypes()
                .Where(t => (t.FullName ?? string.Empty)
                    .IndexOf("Spout", StringComparison.Ordinal) >= 0)
                .ToArray();

            var violations = new List<string>();
            foreach (var t in spoutAdjacentTypes)
            {
                var fullName = t.FullName ?? string.Empty;
                foreach (var keyword in forbiddenKeywords)
                {
                    if (fullName.IndexOf(keyword, StringComparison.Ordinal) >= 0)
                    {
                        violations.Add(
                            $"Spout-adjacent public type '{fullName}' contains forbidden keyword " +
                            $"'{keyword}' that belongs to another spec.");
                    }
                }
            }

            Assert.That(violations, Is.Empty,
                "spout-sender-integration spec must not expose Assigner / ViewportRect / Facade " +
                "concepts on its public surface (Req 11.1 / 13.2). Those FR-IDs belong to " +
                "display-assignment / entry-point-facade specs. Violations:\n" +
                string.Join("\n", violations));
        }

        // =================================================================
        // Helpers
        // =================================================================

        private static string[] GetIntegrationSourceFiles()
        {
            // Path.GetFullPath は Unity Editor 上ではプロジェクト相対パスを正しく解決する。
            // EditMode / PlayMode (Editor) いずれの実行経路でも動作する。
            // テストアセンブリは UNITY_INCLUDE_TESTS でビルドから除外されるため、Standalone での
            // ファイル不在は問題にならない (Req 7.1 を阻害しない)。
            var fullPath = Path.GetFullPath(IntegrationRelativePath);
            if (!Directory.Exists(fullPath))
            {
                return Array.Empty<string>();
            }
            return Directory.GetFiles(fullPath, "*.cs", SearchOption.AllDirectories);
        }

        /// <summary>
        /// C# ソースから line / block / XML doc コメントを取り除く。
        /// 単純化のため文字列リテラル内の "//" や "/*" は誤って除去される可能性があるが、
        /// 本 spec のソースは命名規約上そのようなパターンを含まないため運用上問題ない。
        /// </summary>
        private static string StripComments(string source)
        {
            var noBlock = BlockCommentRegex.Replace(source, string.Empty);
            return LineCommentRegex.Replace(noBlock, string.Empty);
        }
    }
}
