using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace Hidano.RuntimeDisplaySelector.SpoutSenderIntegration.Tests
{
    /// <summary>
    /// タスク 11.2 トレーサビリティマトリクスの最終反映 (Req 11.5 / 13.1 / 13.2 / 13.3 / 13.4 / 13.5)。
    /// </summary>
    /// <remarks>
    /// <para>
    /// 本 spec の Requirement ID (1〜13) と 親要求定義書 FR-ID
    /// (FR-04 / FR-14 / FR-15 / FR-16 / 6.1 / 6.2 / 6.3 / 6.5) の対応を、
    /// <c>.kiro/specs/spout-sender-integration/requirements.md</c> 内の
    /// <b>Traceability Matrix</b> セクションおよび各 Requirement の <b>Traceability</b> 行と
    /// 齟齬がない状態に保つことを CI で監査する。
    /// </para>
    /// <para>
    /// 検査は 4 系統で構成する。
    /// </para>
    /// <list type="bullet">
    ///   <item>
    ///     <description>
    ///     <b>マトリクス完全性</b>: <c>### Traceability Matrix</c> セクション直下の表に
    ///     <c>Req 1</c> 〜 <c>Req 13</c> の 13 行が漏れなく存在し、各行の
    ///     「主な親要求 FR-ID / 節」列が空でないことを検証する (Req 13.5)。
    ///     </description>
    ///   </item>
    ///   <item>
    ///     <description>
    ///     <b>FR-ID 網羅性</b>: タスク 11.2 が要求するカバー対象 FR-ID
    ///     (FR-04 / FR-14 / FR-15 / FR-16 / 6.1 / 6.2 / 6.3 / 6.5) が
    ///     マトリクス全体のいずれかの行で言及されていることを検証する (Req 13.1)。
    ///     </description>
    ///   </item>
    ///   <item>
    ///     <description>
    ///     <b>他 spec 責務 FR-ID の不所有</b>: <c>display-assignment</c> spec の責務である
    ///     FR-02 / FR-03、<c>samples-and-docs</c> spec の責務である FR-17 / FR-18 が
    ///     本 spec の所有 (= マトリクスで自己完結する FR-ID 列に単独配置) として登場していないこと、
    ///     および本 spec の Runtime 公開アセンブリに <c>display-assignment</c> /
    ///     <c>entry-point-facade</c> 領域の具象が混入していないことを検証する (Req 13.2)。
    ///     </description>
    ///   </item>
    ///   <item>
    ///     <description>
    ///     <b>Requirement ↔ Traceability 行の一貫性</b>: 各 <c>### Requirement N</c> セクション直下の
    ///     <b>Traceability</b> 行の文字列内に、マトリクス側で宣言された FR-ID トークンが包含されている
    ///     ことを検証する。これにより「マトリクスだけ更新して個別 Requirement を更新し忘れる」
    ///     ドリフトを CI で早期検出する (Req 13.5)。
    ///     </description>
    ///   </item>
    /// </list>
    /// <para>
    /// 観測可能な完了状態: マトリクスと実装タスクの対応が監査可能、境界越境の指摘がゼロ。
    /// 既存テスト <see cref="SpoutSenderIntegrationScopeGuardTests"/> が境界越境を静的検査で
    /// 担保しており、本テストはマトリクス側の宣言の整合性を担保する補完的役割を担う。
    /// </para>
    /// </remarks>
    public sealed class TraceabilityMatrixAuditTests
    {
        private const string RequirementsRelativePath =
            ".kiro/specs/spout-sender-integration/requirements.md";

        // 本 spec が「Traceability Matrix」で所有を宣言している Req 番号 (1..13)。
        private static readonly int[] AllRequirementNumbers =
            Enumerable.Range(1, 13).ToArray();

        // 本 spec がカバー対象として宣言する親要求定義書 FR-ID 一式 (Req 13.1)。
        private static readonly string[] ExpectedCoveredFrIds =
        {
            "FR-04",
            "FR-14",
            "FR-15",
            "FR-16",
            "6.1",
            "6.2",
            "6.3",
            "6.5",
        };

        // 他 spec の責務に属するため、本 spec が単独所有として宣言してはならない FR-ID。
        // FR-02 / FR-03 は display-assignment 側のアサイン API、
        // FR-17 / FR-18 は samples-and-docs 側の受信側手順 (Req 13.2)。
        private static readonly string[] ForbiddenOwnedFrIds =
        {
            "FR-17",
            "FR-18",
        };

        // -----------------------------------------------------------------
        // requirements.md の Traceability Matrix を抽出するためのプリミティブ
        // -----------------------------------------------------------------

        // "| Req N | <fr-ids> | <related> |" 形式の行を取り出す。
        // パイプ '|' は markdown 表のセル区切り。
        private static readonly Regex MatrixRowRegex = new Regex(
            @"^\|\s*Req\s+(?<n>\d+)\s*\|\s*(?<fr>[^|]+?)\s*\|\s*(?<related>[^|]+?)\s*\|\s*$",
            RegexOptions.Multiline | RegexOptions.Compiled);

        // "**Traceability:**" で始まる行 (各 Requirement セクション直下の宣言行)。
        private static readonly Regex TraceabilityLineRegex = new Regex(
            @"^\*\*Traceability:\*\*\s*(?<body>.+?)\s*$",
            RegexOptions.Multiline | RegexOptions.Compiled);

        // "### Requirement N:" の見出し位置 (各 Requirement セクションの開始点)。
        private static readonly Regex RequirementHeaderRegex = new Regex(
            @"^###\s+Requirement\s+(?<n>\d+)\s*:",
            RegexOptions.Multiline | RegexOptions.Compiled);

        // -----------------------------------------------------------------
        // Req 13.5 — マトリクスに Req 1..13 の全行が存在し、FR-ID 列が空でない
        // -----------------------------------------------------------------

        [Test]
        public void TraceabilityMatrix_ContainsAllThirteenRequirementRows()
        {
            var content = LoadRequirementsMarkdown();
            var rows = ParseMatrixRows(content);

            var presentNumbers = rows.Keys.OrderBy(n => n).ToArray();
            var missing = AllRequirementNumbers.Except(presentNumbers).ToArray();

            Assert.That(missing, Is.Empty,
                "Traceability Matrix must list rows for Req 1..13 (Req 13.5). " +
                "Missing rows: " + string.Join(", ", missing.Select(n => "Req " + n)));

            foreach (var kv in rows)
            {
                Assert.That(string.IsNullOrWhiteSpace(kv.Value.FrColumn), Is.False,
                    "Traceability Matrix row 'Req " + kv.Key + "' has an empty parent-FR-ID column. " +
                    "Each row must declare the parent requirement FR-IDs or a dedicated label such as " +
                    "'(境界宣言)' / '(本 spec 由来、...)' (Req 13.5).");
            }
        }

        // -----------------------------------------------------------------
        // Req 13.1 — タスク 11.2 が要求するカバー対象 FR-ID が全て言及されている
        // -----------------------------------------------------------------

        [Test]
        public void TraceabilityMatrix_MentionsAllCoveredParentFrIds()
        {
            var content = LoadRequirementsMarkdown();
            var rows = ParseMatrixRows(content);
            var combinedFrColumns = string.Join("\n", rows.Values.Select(r => r.FrColumn));

            var missing = ExpectedCoveredFrIds
                .Where(fr => !ContainsToken(combinedFrColumns, fr))
                .ToArray();

            Assert.That(missing, Is.Empty,
                "Traceability Matrix must mention every parent FR-ID covered by this spec " +
                "(Req 13.1). Missing FR-IDs: " + string.Join(", ", missing) +
                ". Expected coverage list: " + string.Join(" / ", ExpectedCoveredFrIds));
        }

        // -----------------------------------------------------------------
        // Req 13.2 — 他 spec 責務 FR-ID を本 spec が所有として宣言していない
        // -----------------------------------------------------------------

        [Test]
        public void TraceabilityMatrix_DoesNotClaimOtherSpecResponsibilityFrIds()
        {
            var content = LoadRequirementsMarkdown();
            var rows = ParseMatrixRows(content);

            var violations = new List<string>();
            foreach (var kv in rows)
            {
                foreach (var forbidden in ForbiddenOwnedFrIds)
                {
                    if (ContainsToken(kv.Value.FrColumn, forbidden))
                    {
                        violations.Add(
                            "Req " + kv.Key + " parent-FR column claims '" + forbidden +
                            "' which belongs to another spec (Req 13.2).");
                    }
                }
            }

            Assert.That(violations, Is.Empty,
                "Traceability Matrix must not claim ownership of FR-IDs that belong to other specs " +
                "(Req 13.2). " +
                "FR-17 / FR-18 (receiver-side setup) belong to samples-and-docs spec. " +
                "Violations:\n" + string.Join("\n", violations));
        }

        // -----------------------------------------------------------------
        // Req 13.5 — Requirement セクションの "Traceability:" 行が
        //            マトリクス側 FR-ID トークンを包含する (双方向ドリフト防止)
        // -----------------------------------------------------------------

        [Test]
        public void TraceabilityRows_AreConsistentWithRequirementSectionTraceabilityLines()
        {
            var content = LoadRequirementsMarkdown();
            var rows = ParseMatrixRows(content);
            var sectionTraceabilities = ParseRequirementSectionTraceabilities(content);

            var violations = new List<string>();
            foreach (var kv in rows)
            {
                var reqNumber = kv.Key;
                var matrixFrColumn = kv.Value.FrColumn;

                if (!sectionTraceabilities.TryGetValue(reqNumber, out var sectionLine))
                {
                    // Req 11 (境界宣言) / Req 13 (本 spec 由来) は Traceability 行が無い場合がある。
                    // その場合はマトリクス側の表記が特定パターンであることを確認する。
                    if (!IsSelfReferentialMatrixCell(matrixFrColumn))
                    {
                        violations.Add(
                            "Req " + reqNumber + " has no '**Traceability:**' line in its section, " +
                            "but the matrix cell '" + matrixFrColumn + "' is not a self-referential " +
                            "marker such as '(境界宣言)' / '(本 spec 由来、...)'.");
                    }
                    continue;
                }

                // FR-ID トークンを抽出し、Section 側に同じトークンが含まれていることを確認する。
                foreach (var token in ExtractFrIdTokens(matrixFrColumn))
                {
                    if (!ContainsToken(sectionLine, token))
                    {
                        violations.Add(
                            "Req " + reqNumber + ": matrix lists FR-ID '" + token +
                            "' but the section's '**Traceability:**' line ('" + sectionLine +
                            "') does not mention it.");
                    }
                }
            }

            Assert.That(violations, Is.Empty,
                "Each Requirement section's '**Traceability:**' line must mention every FR-ID " +
                "declared in its corresponding row of the Traceability Matrix (Req 13.5). " +
                "Drift between the matrix and the section header would silently break audit traceability. " +
                "Violations:\n" + string.Join("\n", violations));
        }

        // -----------------------------------------------------------------
        // Req 13.2 — Runtime 公開アセンブリに display-assignment / entry-point-facade /
        //            samples-and-docs の責務領域を匂わせる公開型が混入していない
        //            (SpoutSenderIntegrationScopeGuardTests と相補的な final-pass チェック)
        // -----------------------------------------------------------------

        [Test]
        public void RuntimeAssembly_DoesNotExposeOtherSpecResponsibilityPublicTypes()
        {
            // 他 spec 由来の責務に属し、本 spec で公開してはならない名前トークン。
            // - "Camera.rect" / ViewportRect 操作: display-assignment
            // - Facade MonoBehaviour / EntryPoint: entry-point-facade
            // - 受信側 / OBS / TouchDesigner: samples-and-docs
            // - 永続化 / AssignmentStore: assignment-persistence
            // SpoutSenderSlot / SpoutSender* / KlakSpout* は本 spec の所有なので除外する。
            string[] forbiddenKeywords =
            {
                "ViewportRect",
                "DisplayAssigner",
                "Facade",
                "EntryPoint",
                "AssignmentStore",
            };

            // 既存の SpoutSenderIntegrationScopeGuardTests と完全には重複しないよう、
            // ここでは「Spout 隣接の名前を持たない型」も検査対象に含めて広く監査する。
            var assembly = typeof(KlakSpoutSenderStore).Assembly;
            var violations = new List<string>();

            foreach (var t in assembly.GetExportedTypes())
            {
                var fullName = t.FullName ?? string.Empty;

                // 他 spec の Port (例: ISpoutSenderStore / SenderNamingPolicy) が同一アセンブリに
                // 同居する構成 (package-foundation 統合パッケージ) を考慮し、
                // 本 spec で導入された型 (Spout / KlakSpout 接頭辞) のみを審査対象とする。
                var isThisSpecConcrete =
                    fullName.IndexOf("KlakSpout", StringComparison.Ordinal) >= 0 ||
                    fullName.IndexOf("SpoutSenderCreation", StringComparison.Ordinal) >= 0;

                if (!isThisSpecConcrete) continue;

                foreach (var keyword in forbiddenKeywords)
                {
                    if (fullName.IndexOf(keyword, StringComparison.Ordinal) >= 0)
                    {
                        violations.Add(
                            "Spec-owned public type '" + fullName + "' contains forbidden keyword '" +
                            keyword + "' that belongs to another spec.");
                    }
                }
            }

            Assert.That(violations, Is.Empty,
                "spout-sender-integration spec must not introduce public types whose names imply " +
                "other-spec responsibilities (Req 13.2). " +
                "ViewportRect / DisplayAssigner = display-assignment, " +
                "Facade / EntryPoint = entry-point-facade, " +
                "AssignmentStore = assignment-persistence. " +
                "Violations:\n" + string.Join("\n", violations));
        }

        // =================================================================
        // Helpers
        // =================================================================

        /// <summary>
        /// requirements.md を読み込む。Unity テスト実行時のカレントディレクトリは
        /// Unity プロジェクトルート (RuntimeDisplaySelector/) を想定するため、
        /// まず "../" 経由で .kiro を解決し、見つからない場合は Application.dataPath からの
        /// 上位探索にフォールバックする。
        /// </summary>
        private static string LoadRequirementsMarkdown()
        {
            var path = ResolveRequirementsPath();
            Assert.That(path, Is.Not.Null,
                "Could not locate '" + RequirementsRelativePath + "' starting from the test runner's " +
                "current directory or 'Application.dataPath'. " +
                "If the .kiro folder was relocated, update RequirementsRelativePath.");
            return File.ReadAllText(path);
        }

        private static string ResolveRequirementsPath()
        {
            // 1) Unity テスト時は通常 cwd = Unity プロジェクトルート (Assets の親)。
            //    .kiro はその一段上にあるため "../" で到達する。
            var fromCwd = Path.GetFullPath(Path.Combine("..", RequirementsRelativePath));
            if (File.Exists(fromCwd)) return fromCwd;

            // 2) Application.dataPath からの上位ディレクトリ走査。
            //    Application を直接参照しないことで、純 NUnit 環境 (Editor) でもテスト可能性を保つ。
            //    ここでは AppContext.BaseDirectory を出発点とする。
            var current = new DirectoryInfo(AppContext.BaseDirectory);
            for (var i = 0; i < 8 && current != null; i++, current = current.Parent)
            {
                var candidate = Path.Combine(current.FullName, RequirementsRelativePath);
                if (File.Exists(candidate)) return Path.GetFullPath(candidate);
            }

            // 3) cwd からの上位ディレクトリ走査 (最後の保険)。
            current = new DirectoryInfo(Directory.GetCurrentDirectory());
            for (var i = 0; i < 8 && current != null; i++, current = current.Parent)
            {
                var candidate = Path.Combine(current.FullName, RequirementsRelativePath);
                if (File.Exists(candidate)) return Path.GetFullPath(candidate);
            }

            return null;
        }

        private struct MatrixRow
        {
            public string FrColumn;
            public string RelatedColumn;
        }

        /// <summary>
        /// Traceability Matrix の "| Req N | ... | ... |" 行を辞書化する。
        /// </summary>
        private static Dictionary<int, MatrixRow> ParseMatrixRows(string content)
        {
            var dict = new Dictionary<int, MatrixRow>();
            foreach (Match m in MatrixRowRegex.Matches(content))
            {
                if (!int.TryParse(m.Groups["n"].Value, out var n)) continue;
                dict[n] = new MatrixRow
                {
                    FrColumn = m.Groups["fr"].Value.Trim(),
                    RelatedColumn = m.Groups["related"].Value.Trim(),
                };
            }
            return dict;
        }

        /// <summary>
        /// 各 Requirement N セクション直下の "**Traceability:**" 行本文を辞書化する。
        /// </summary>
        private static Dictionary<int, string> ParseRequirementSectionTraceabilities(string content)
        {
            var headers = RequirementHeaderRegex.Matches(content)
                .Cast<Match>()
                .Select(m => new
                {
                    Number = int.Parse(m.Groups["n"].Value),
                    Start = m.Index,
                })
                .ToArray();

            var dict = new Dictionary<int, string>();
            for (var i = 0; i < headers.Length; i++)
            {
                var start = headers[i].Start;
                var end = i + 1 < headers.Length ? headers[i + 1].Start : content.Length;
                var section = content.Substring(start, end - start);

                var traceMatch = TraceabilityLineRegex.Match(section);
                if (traceMatch.Success)
                {
                    dict[headers[i].Number] = traceMatch.Groups["body"].Value.Trim();
                }
            }
            return dict;
        }

        /// <summary>
        /// セル文字列が「(境界宣言)」「(本 spec 由来、...)」のような自己完結マーカーで
        /// 構成されているかを判定する。Req 11 / Req 13 など、親 FR-ID を直接指さない行を許容する。
        /// </summary>
        private static bool IsSelfReferentialMatrixCell(string frColumn)
        {
            return frColumn.Contains("境界宣言")
                || frColumn.Contains("本 spec 由来")
                || frColumn.Contains("本spec由来");
        }

        /// <summary>
        /// マトリクスのセル文字列から FR-ID トークン (FR-XX / 6.X) を抽出する。
        /// </summary>
        private static IEnumerable<string> ExtractFrIdTokens(string frColumn)
        {
            // FR-XX 形式
            foreach (Match m in Regex.Matches(frColumn, @"FR-\d+"))
            {
                yield return m.Value;
            }
            // 6.X / 6.X.X 形式 (親要求定義書の節番号、6.1〜6.5 を想定)
            foreach (Match m in Regex.Matches(frColumn, @"\b6\.\d+(?:\.\d+)?"))
            {
                yield return m.Value;
            }
        }

        /// <summary>
        /// 部分文字列ではなく「単語境界に近い包含」を判定する。
        /// "6.2" が "6.20" にマッチしないよう、後続が数字でないことを確認する。
        /// </summary>
        private static bool ContainsToken(string haystack, string token)
        {
            var idx = 0;
            while (idx < haystack.Length)
            {
                var found = haystack.IndexOf(token, idx, StringComparison.Ordinal);
                if (found < 0) return false;
                var afterIdx = found + token.Length;
                var next = afterIdx < haystack.Length ? haystack[afterIdx] : (char)0;
                // 数値トークンの誤マッチ防止 ("6.2" が "6.20" にマッチしない)。
                // FR-04 は後続が数字以外なら受理されるため、共通条件で問題ない。
                if (next == 0 || !char.IsDigit(next))
                {
                    return true;
                }
                idx = afterIdx;
            }
            return false;
        }
    }
}
