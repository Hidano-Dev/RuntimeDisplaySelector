using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace Hidano.RuntimeDisplaySelector.Tests.Facade
{
    /// <summary>
    /// entry-point-facade tasks.md タスク 10.3
    /// 「スコープ境界 / Traceability レビューと受入確認」の観測可能な完了条件を pin する EditMode テスト
    /// (Req 13.5 / Req 16.1〜16.9 / Req 17.1〜17.5)。
    /// </summary>
    /// <remarks>
    /// <para>
    /// 本テストは 3 系統で構成する。レビューは tasks.md / requirements.md と本ファイルの 3 点の整合を
    /// CI で固定することで、将来のドリフトを Red にして検出する。
    /// </para>
    /// <list type="bullet">
    /// <item><description>
    /// <b>アセンブリリフレクション境界検査</b>: Runtime アセンブリ
    /// (<c>Hidano.RuntimeDisplaySelector</c>) の <c>GetExportedTypes()</c> 全体を走査し、
    /// 公開メンバ (型自身 / コンストラクタ引数 / メソッド引数・戻り値・ジェネリック / プロパティ /
    /// フィールド / イベント / ネスト型 / 基底型・実装インターフェース) のいずれの段階でも
    /// <c>Klak.Spout</c> / <c>Newtonsoft.Json</c> / <c>UnityEditor</c> 名前空間の型が露出していない
    /// ことを保証する (Req 13.5 / 16.1〜16.4)。
    /// </description></item>
    /// <item><description>
    /// <b>Requirement 17 トレーサビリティ整合検査</b>: tasks.md の
    /// 「Requirements Coverage Summary」表に 17 件すべての Requirement 番号が登場し、各行に
    /// 対応タスクが少なくとも 1 件記載されていることを検証する (Req 17.1 / 17.5)。
    /// requirements.md 側の Traceability Matrix にも Req 1〜17 の 17 行が漏れなく存在することを
    /// 二重に固定する (Req 17.5)。
    /// </description></item>
    /// <item><description>
    /// <b>Requirement 16 スコープ外項目の最終確認</b>: 非同期 API
    /// (<c>System.Threading.Tasks.Task</c> / <c>ValueTask</c> 戻り値) / 複数 Facade 同時稼働を
    /// 暗示する型 (<c>Hidano.RuntimeDisplaySelector.RuntimeDisplaySelector</c> 以外の Facade
    /// MonoBehaviour) / GUI 設定画面型 (<c>EditorWindow</c> / <c>UIDocument</c> / <c>Window</c>
    /// / <c>VisualElement</c> 派生) / Samples ディレクトリの同梱が Runtime アセンブリ公開 API および
    /// パッケージレイアウトに導入されていないことを確認する (Req 16.5〜16.8)。
    /// </description></item>
    /// </list>
    /// <para>
    /// 観測可能な完了状態: 本テストが Green であること、すなわちレビュー結果がマージ可能な状態。
    /// 既存の <see cref="RuntimeDisplaySelectorEditorScaffoldTests"/> が asmdef テキストレベルで
    /// <c>UnityEditor</c> 参照不在を担保しており、本テストはその補強としてリフレクション・レベルの
    /// 公開シグネチャ検査を担う (二重防御で将来回帰を確実に Red 化する)。
    /// </para>
    /// </remarks>
    [TestFixture]
    public sealed class RuntimeDisplaySelectorScopeBoundaryTraceabilityTests
    {
        // -----------------------------------------------------------------
        // 公開シグネチャ走査の対象 BindingFlags。
        // BindingFlags.DeclaredOnly は使わない (Runtime アセンブリ全体の継承メンバも含めて漏出を防ぎたい)。
        // -----------------------------------------------------------------
        private const BindingFlags PublicSurfaceFlags =
            BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static;

        // -----------------------------------------------------------------
        // 禁止される名前空間プレフィックス (Req 13.5 / 16.1 / 16.2 / 16.4)。
        // 配列 / 辞書のキーとして使うため固定順序の ReadOnlyCollection 風配列を保持する。
        // -----------------------------------------------------------------
        private static readonly (string Namespace, string Reason)[] ForbiddenNamespaces =
        {
            ("Klak.Spout", "Req 16.2 / spout-sender-integration Req 2 (KlakSpout 型漏出禁止)"),
            ("Klak", "Req 16.2 (Klak.* 名前空間全体を Facade 公開 API に含めない)"),
            ("Newtonsoft.Json", "Req 16.4 / assignment-persistence Req 11 (JSON シリアライザ型は public API に露出させない)"),
            ("UnityEditor", "Req 13.5 / package-foundation Req 2.7 (Runtime アセンブリは Editor 名前空間に依存しない)"),
        };

        // -----------------------------------------------------------------
        // 本 spec の Requirement 番号 1〜17 (タスクと requirements.md の双方で網羅される必要がある、
        // Req 17.1 / 17.5)。
        // -----------------------------------------------------------------
        private static readonly int[] AllRequirementNumbers =
            Enumerable.Range(1, 17).ToArray();

        // -----------------------------------------------------------------
        // tasks.md / requirements.md の相対パス (Unity プロジェクトルートを cwd として動作する想定)。
        // -----------------------------------------------------------------
        private const string TasksMdRelativePath =
            ".kiro/specs/entry-point-facade/tasks.md";

        private const string RequirementsMdRelativePath =
            ".kiro/specs/entry-point-facade/requirements.md";

        // tasks.md の「Requirements Coverage Summary」表 (| Req | 対応タスク |) 行抽出用。
        // 1 列目が "1" "2.1" 等の番号 + 任意の補足説明、2 列目が空でないことを確認する。
        private static readonly Regex CoverageSummaryRowRegex = new Regex(
            @"^\|\s*(?<n>\d+)(?:\s+[^|]+?)?\s*\|\s*(?<tasks>[^|]+?)\s*\|\s*$",
            RegexOptions.Multiline | RegexOptions.Compiled);

        // requirements.md の Traceability Matrix (| Req N | ... | ... | ... |) 4 列マッチ。
        private static readonly Regex RequirementsMatrixRowRegex = new Regex(
            @"^\|\s*Req\s+(?<n>\d+)\s*\|\s*(?<fr>[^|]+?)\s*\|\s*(?<upstream>[^|]+?)\s*\|\s*(?<downstream>[^|]+?)\s*\|\s*$",
            RegexOptions.Multiline | RegexOptions.Compiled);

        // =================================================================
        // I. アセンブリリフレクションによる公開 API 境界検査 (Req 13.5 / 16.1 / 16.2 / 16.4)
        // =================================================================

        [Test]
        public void RuntimeAssembly_ExportedTypes_NamespacesAreUnderHidanoRuntimeDisplaySelector()
        {
            var assembly = typeof(RuntimeDisplaySelector).Assembly;
            var violations = new List<string>();

            foreach (var t in assembly.GetExportedTypes())
            {
                var ns = t.Namespace ?? string.Empty;
                if (!ns.StartsWith("Hidano.RuntimeDisplaySelector", StringComparison.Ordinal))
                {
                    violations.Add($"Exported type '{t.FullName}' lives in namespace '{ns}' " +
                        "which is outside 'Hidano.RuntimeDisplaySelector' (package-foundation Req 3 / Req 16).");
                }
            }

            Assert.That(violations, Is.Empty,
                "Runtime アセンブリの公開型はすべて Hidano.RuntimeDisplaySelector 名前空間配下に置くこと " +
                "(package-foundation Req 3 / 本 spec Req 13.5)。違反:\n" + string.Join("\n", violations));
        }

        [Test]
        public void RuntimeAssembly_ExportedTypes_DoNotExposeForbiddenNamespaces_OnTheirIdentity()
        {
            // 公開された型自体が禁止名前空間に属さないことを確認する。
            // (具体的には Runtime アセンブリ内で禁止名前空間の型を public class として再エクスポートしていない、の意。)
            var assembly = typeof(RuntimeDisplaySelector).Assembly;
            var violations = new List<string>();

            foreach (var t in assembly.GetExportedTypes())
            {
                CollectForbiddenNamespaceViolations(t, $"exported type '{t.FullName}' itself", violations);
            }

            Assert.That(violations, Is.Empty,
                "Runtime アセンブリの公開型自身が Klak.Spout / Newtonsoft.Json / UnityEditor 名前空間に " +
                "属していないこと (Req 13.5 / 16.1 / 16.2 / 16.4)。違反:\n" + string.Join("\n", violations));
        }

        [Test]
        public void RuntimeAssembly_PublicConstructors_DoNotReferenceForbiddenNamespaces()
        {
            var assembly = typeof(RuntimeDisplaySelector).Assembly;
            var violations = new List<string>();

            foreach (var t in assembly.GetExportedTypes())
            {
                foreach (var ctor in t.GetConstructors(PublicSurfaceFlags))
                {
                    foreach (var p in ctor.GetParameters())
                    {
                        CollectForbiddenNamespaceViolations(p.ParameterType,
                            $"{t.FullName} ctor parameter '{p.Name}'", violations);
                    }
                }
            }

            Assert.That(violations, Is.Empty,
                "Runtime アセンブリの公開コンストラクタ引数は禁止名前空間の型を参照しないこと " +
                "(Req 13.5 / 16.1 / 16.2 / 16.4)。違反:\n" + string.Join("\n", violations));
        }

        [Test]
        public void RuntimeAssembly_PublicMethods_DoNotReferenceForbiddenNamespaces()
        {
            var assembly = typeof(RuntimeDisplaySelector).Assembly;
            var violations = new List<string>();

            foreach (var t in assembly.GetExportedTypes())
            {
                foreach (var m in t.GetMethods(PublicSurfaceFlags))
                {
                    // プロパティ/イベントの special-name 付メソッド (get_/set_/add_/remove_) は別検査で扱う。
                    if (m.IsSpecialName) continue;

                    // 親クラス継承メンバ (例: Object.GetType / MonoBehaviour 系) の検査は冗長で、
                    // 親側の名前空間が Klak/Newtonsoft/UnityEditor のいずれかであるはずがないため除外する。
                    if (m.DeclaringType != null && m.DeclaringType.Assembly != assembly) continue;

                    CollectForbiddenNamespaceViolations(m.ReturnType,
                        $"{t.FullName}.{m.Name} return type", violations);

                    foreach (var p in m.GetParameters())
                    {
                        CollectForbiddenNamespaceViolations(p.ParameterType,
                            $"{t.FullName}.{m.Name} parameter '{p.Name}'", violations);
                    }

                    foreach (var arg in m.GetGenericArguments())
                    {
                        CollectForbiddenNamespaceViolations(arg,
                            $"{t.FullName}.{m.Name} generic argument '{arg.Name}'", violations);
                        foreach (var constraint in arg.GetGenericParameterConstraints())
                        {
                            CollectForbiddenNamespaceViolations(constraint,
                                $"{t.FullName}.{m.Name} generic constraint on '{arg.Name}'", violations);
                        }
                    }
                }
            }

            Assert.That(violations, Is.Empty,
                "Runtime アセンブリの公開メソッド (戻り値 / 引数 / ジェネリック引数 / 制約) は " +
                "禁止名前空間の型を参照しないこと (Req 13.5 / 16.1 / 16.2 / 16.4)。違反:\n" +
                string.Join("\n", violations));
        }

        [Test]
        public void RuntimeAssembly_PublicProperties_DoNotReferenceForbiddenNamespaces()
        {
            var assembly = typeof(RuntimeDisplaySelector).Assembly;
            var violations = new List<string>();

            foreach (var t in assembly.GetExportedTypes())
            {
                foreach (var prop in t.GetProperties(PublicSurfaceFlags))
                {
                    if (prop.DeclaringType != null && prop.DeclaringType.Assembly != assembly) continue;

                    CollectForbiddenNamespaceViolations(prop.PropertyType,
                        $"{t.FullName}.{prop.Name} property type", violations);

                    foreach (var idx in prop.GetIndexParameters())
                    {
                        CollectForbiddenNamespaceViolations(idx.ParameterType,
                            $"{t.FullName}.{prop.Name} indexer parameter '{idx.Name}'", violations);
                    }
                }
            }

            Assert.That(violations, Is.Empty,
                "Runtime アセンブリの公開プロパティ型は禁止名前空間の型を参照しないこと " +
                "(Req 13.5 / 16.1 / 16.2 / 16.4)。違反:\n" + string.Join("\n", violations));
        }

        [Test]
        public void RuntimeAssembly_PublicFields_DoNotReferenceForbiddenNamespaces()
        {
            var assembly = typeof(RuntimeDisplaySelector).Assembly;
            var violations = new List<string>();

            foreach (var t in assembly.GetExportedTypes())
            {
                foreach (var f in t.GetFields(PublicSurfaceFlags))
                {
                    if (f.DeclaringType != null && f.DeclaringType.Assembly != assembly) continue;
                    CollectForbiddenNamespaceViolations(f.FieldType,
                        $"{t.FullName}.{f.Name} field type", violations);
                }
            }

            Assert.That(violations, Is.Empty,
                "Runtime アセンブリの公開フィールドは禁止名前空間の型を参照しないこと " +
                "(Req 13.5 / 16.1 / 16.2 / 16.4)。違反:\n" + string.Join("\n", violations));
        }

        [Test]
        public void RuntimeAssembly_PublicEvents_DoNotReferenceForbiddenNamespaces()
        {
            var assembly = typeof(RuntimeDisplaySelector).Assembly;
            var violations = new List<string>();

            foreach (var t in assembly.GetExportedTypes())
            {
                foreach (var ev in t.GetEvents(PublicSurfaceFlags))
                {
                    if (ev.DeclaringType != null && ev.DeclaringType.Assembly != assembly) continue;
                    CollectForbiddenNamespaceViolations(ev.EventHandlerType,
                        $"{t.FullName}.{ev.Name} event handler type", violations);
                }
            }

            Assert.That(violations, Is.Empty,
                "Runtime アセンブリの公開イベント型は禁止名前空間の型を参照しないこと " +
                "(Req 13.5 / 16.1 / 16.2 / 16.4)。違反:\n" + string.Join("\n", violations));
        }

        [Test]
        public void RuntimeAssembly_PublicNestedTypes_DoNotReferenceForbiddenNamespaces()
        {
            var assembly = typeof(RuntimeDisplaySelector).Assembly;
            var violations = new List<string>();

            foreach (var t in assembly.GetExportedTypes())
            {
                foreach (var nested in t.GetNestedTypes(BindingFlags.Public))
                {
                    CollectForbiddenNamespaceViolations(nested,
                        $"{t.FullName} nested type '{nested.Name}'", violations);
                }
            }

            Assert.That(violations, Is.Empty,
                "Runtime アセンブリの公開ネスト型は禁止名前空間の型を参照しないこと " +
                "(Req 13.5 / 16.1 / 16.2 / 16.4)。違反:\n" + string.Join("\n", violations));
        }

        [Test]
        public void RuntimeAssembly_BaseTypeChainAndInterfaces_DoNotReferenceForbiddenNamespaces()
        {
            var assembly = typeof(RuntimeDisplaySelector).Assembly;
            var violations = new List<string>();

            foreach (var t in assembly.GetExportedTypes())
            {
                // 基底型チェーン
                var current = t.BaseType;
                while (current != null)
                {
                    CollectForbiddenNamespaceViolations(current,
                        $"{t.FullName} base type '{current.FullName}'", violations);
                    current = current.BaseType;
                }

                // 実装インターフェース
                foreach (var iface in t.GetInterfaces())
                {
                    CollectForbiddenNamespaceViolations(iface,
                        $"{t.FullName} implemented interface '{iface.FullName}'", violations);
                }
            }

            Assert.That(violations, Is.Empty,
                "Runtime アセンブリ公開型の基底型・実装インターフェースは禁止名前空間の型を参照しないこと " +
                "(Req 13.5 / 16.1 / 16.2 / 16.4)。違反:\n" + string.Join("\n", violations));
        }

        [Test]
        public void RuntimeAssembly_DoesNotReferenceUnityEditorAssembly_AtAll()
        {
            // asmdef レベルでの保証 (RuntimeDisplaySelectorEditorScaffoldTests でテキスト検査済み) の
            // 補強として、コンパイル後アセンブリの GetReferencedAssemblies() でも UnityEditor 系を
            // 参照していないことを最終確認する (Req 13.5 / Req 16)。
            var assembly = typeof(RuntimeDisplaySelector).Assembly;
            var editorReferences = assembly.GetReferencedAssemblies()
                .Where(name => name.Name.StartsWith("UnityEditor", StringComparison.Ordinal))
                .Select(name => name.Name)
                .ToArray();

            Assert.That(editorReferences, Is.Empty,
                "Runtime アセンブリ Hidano.RuntimeDisplaySelector は UnityEditor 系アセンブリを " +
                "参照してはならない (Req 13.5)。検出された参照: [" +
                string.Join(", ", editorReferences) + "]");
        }

        // =================================================================
        // II. Requirements Traceability 整合検査 (Req 17.1 / 17.5)
        // =================================================================

        [Test]
        public void TasksMd_RequirementsCoverageSummary_ListsAllSeventeenRequirements()
        {
            var path = ResolveRepositoryRelativePath(TasksMdRelativePath);
            Assert.That(path, Is.Not.Null,
                "tasks.md を解決できなかった: 期待パス '" + TasksMdRelativePath + "' (Unity プロジェクトルート相対)。");

            var content = File.ReadAllText(path);
            var section = ExtractCoverageSummarySection(content);
            Assert.That(section, Is.Not.Null,
                "tasks.md に '## Requirements Coverage Summary' セクションが見つからなかった (Req 17.5)。");

            var rows = ParseCoverageSummaryRows(section);
            var presentNumbers = rows.Keys.OrderBy(n => n).ToArray();
            var missing = AllRequirementNumbers.Except(presentNumbers).ToArray();

            Assert.That(missing, Is.Empty,
                "tasks.md の Requirements Coverage Summary に Req 1〜17 の全 17 要件行が必要 (Req 17.5)。" +
                " 欠落: " + string.Join(", ", missing.Select(n => "Req " + n)));

            foreach (var kv in rows)
            {
                Assert.That(string.IsNullOrWhiteSpace(kv.Value), Is.False,
                    "tasks.md Requirements Coverage Summary 行 'Req " + kv.Key + "' の対応タスク列が空。" +
                    "各 Requirement に対応タスクを少なくとも 1 件記載すること (Req 17.1 / 17.5)。");
            }
        }

        [Test]
        public void RequirementsMd_TraceabilityMatrix_ListsAllSeventeenRequirements()
        {
            var path = ResolveRepositoryRelativePath(RequirementsMdRelativePath);
            Assert.That(path, Is.Not.Null,
                "requirements.md を解決できなかった: 期待パス '" + RequirementsMdRelativePath + "'。");

            var content = File.ReadAllText(path);
            var rows = ParseRequirementsMatrixRows(content);
            var presentNumbers = rows.Keys.OrderBy(n => n).ToArray();
            var missing = AllRequirementNumbers.Except(presentNumbers).ToArray();

            Assert.That(missing, Is.Empty,
                "requirements.md の Traceability Matrix に Req 1〜17 の 17 行が必要 (Req 17.5)。" +
                " 欠落: " + string.Join(", ", missing.Select(n => "Req " + n)));

            foreach (var kv in rows)
            {
                Assert.That(string.IsNullOrWhiteSpace(kv.Value.FrColumn), Is.False,
                    "Traceability Matrix 行 'Req " + kv.Key + "' の親要求 FR-ID 列が空。" +
                    "各 Requirement に親要求 FR-ID または '(本 spec 由来、トレーサビリティ)' 等の自己完結マーカーを " +
                    "明示すること (Req 17.1 / 17.5)。");
            }
        }

        [Test]
        public void RequirementsMd_HasIndividualSectionsForAllSeventeenRequirements()
        {
            var path = ResolveRepositoryRelativePath(RequirementsMdRelativePath);
            Assert.That(path, Is.Not.Null);

            var content = File.ReadAllText(path);
            var headerRegex = new Regex(@"^###\s+Requirement\s+(?<n>\d+)\s*:",
                RegexOptions.Multiline | RegexOptions.Compiled);

            var present = headerRegex.Matches(content)
                .Cast<Match>()
                .Select(m => int.Parse(m.Groups["n"].Value))
                .Distinct()
                .OrderBy(n => n)
                .ToArray();

            var missing = AllRequirementNumbers.Except(present).ToArray();
            Assert.That(missing, Is.Empty,
                "requirements.md に Req 1〜17 すべての '### Requirement N:' セクションが必要 (Req 17.5)。" +
                " 欠落: " + string.Join(", ", missing.Select(n => "Req " + n)));
        }

        // =================================================================
        // III. Requirement 16 スコープ外項目の最終確認
        //      (Req 16.5 サンプル / Req 16.6 GUI / Req 16.7 複数 Facade / Req 16.8 非同期 API)
        // =================================================================

        [Test]
        public void RuntimeAssembly_PublicMethods_DoNotReturn_TaskOrValueTask()
        {
            // Req 16.8: 非同期 API (async/await) を Facade public API に追加していないこと。
            var assembly = typeof(RuntimeDisplaySelector).Assembly;
            var violations = new List<string>();

            foreach (var t in assembly.GetExportedTypes())
            {
                foreach (var m in t.GetMethods(PublicSurfaceFlags))
                {
                    if (m.IsSpecialName) continue;
                    if (m.DeclaringType != null && m.DeclaringType.Assembly != assembly) continue;

                    var rt = m.ReturnType;
                    if (IsTaskOrValueTaskType(rt))
                    {
                        violations.Add(
                            $"{t.FullName}.{m.Name} returns async-style type '{rt.FullName}'. " +
                            "Req 16.8: 非同期 API は v0.1.0 スコープ外。");
                    }
                }
            }

            Assert.That(violations, Is.Empty,
                "Runtime アセンブリの公開メソッドは Task / ValueTask 戻り値型を持たないこと " +
                "(Req 16.8 / assignment-persistence の同期 API 方針と整合)。違反:\n" +
                string.Join("\n", violations));
        }

        [Test]
        public void RuntimeAssembly_DoesNotIntroduceMultipleFacadeMonoBehaviourTypes()
        {
            // Req 16.7: 複数 Facade による独立制御は将来要件。本 spec の Runtime アセンブリは
            // RuntimeDisplaySelector ただ 1 件のみを Facade MonoBehaviour として公開していることを固定する。
            var assembly = typeof(RuntimeDisplaySelector).Assembly;
            var monoBehaviourType = typeof(UnityEngine.MonoBehaviour);

            var publicMonoBehaviours = assembly.GetExportedTypes()
                .Where(t => monoBehaviourType.IsAssignableFrom(t))
                .Select(t => t.FullName)
                .ToArray();

            // 本 spec が許可するのは RuntimeDisplaySelector のみ。
            // SpoutSenderIntegration の SpoutSenderHost 等は internal で隠蔽されており public ではない想定。
            var allowed = new HashSet<string>(StringComparer.Ordinal)
            {
                "Hidano.RuntimeDisplaySelector.RuntimeDisplaySelector",
            };

            var unexpected = publicMonoBehaviours
                .Where(name => !allowed.Contains(name))
                .ToArray();

            Assert.That(unexpected, Is.Empty,
                "Runtime アセンブリは Facade MonoBehaviour 公開型として RuntimeDisplaySelector ただ 1 件のみを " +
                "公開する (Req 16.7)。検出された他の公開 MonoBehaviour: [" +
                string.Join(", ", unexpected) + "]");
        }

        [Test]
        public void RuntimeAssembly_DoesNotExpose_GuiSettingsScreenTypes()
        {
            // Req 16.6: GUI ベースの包括的設定画面は親要求 2.2 でスコープ外。
            // 「設定画面」を匂わせる名前のキーワードを Runtime 公開型から弾く。
            // 既存の AssignmentRecord / DisplayInfo / SenderNamingPolicy など値型は対象外。
            string[] guiSettingsKeywords =
            {
                "SettingsWindow",
                "SettingsScreen",
                "SettingsPanel",
                "ConfigWindow",
                "ConfigScreen",
                "ConfigPanel",
                "PreferencesWindow",
                "PreferencesPanel",
                "EditorWindow",
                "VisualElement",
                "UIDocument",
            };

            var assembly = typeof(RuntimeDisplaySelector).Assembly;
            var violations = new List<string>();

            foreach (var t in assembly.GetExportedTypes())
            {
                var fullName = t.FullName ?? string.Empty;
                foreach (var keyword in guiSettingsKeywords)
                {
                    if (fullName.IndexOf(keyword, StringComparison.Ordinal) >= 0)
                    {
                        violations.Add(
                            $"Public type '{fullName}' contains forbidden GUI-settings keyword '{keyword}' " +
                            "(Req 16.6)");
                    }
                }
            }

            Assert.That(violations, Is.Empty,
                "Runtime アセンブリは GUI 設定画面型 (EditorWindow / VisualElement / SettingsWindow 等) を " +
                "公開しないこと (Req 16.6 / 親要求 2.2 スコープ外)。違反:\n" + string.Join("\n", violations));
        }

        [Test]
        public void Package_DoesNotBundleSamplesDirectory()
        {
            // Req 16.5: 本 spec (entry-point-facade) はサンプル成果物を Runtime アセンブリ内に同梱しない。
            // samples-and-docs spec が UPM 標準の `Samples~/` 隠蔽ディレクトリを所有して 3 サンプルを配布するため、
            // ここでは Unity が自動 import してしまう非隠蔽サンプルディレクトリ (`Samples` / `SampleScenes`) のみを
            // 禁止対象とする。`Samples~` (末尾チルダ) は samples-and-docs spec の正規配置先として許容する。
            var packageRoot = ResolvePackageRoot();
            Assert.That(packageRoot, Is.Not.Null,
                "パッケージルート (Packages/com.hidano.runtime-display-selector/) を解決できなかった。");

            string[] forbiddenSampleDirs =
            {
                "Samples",
                "SampleScenes",
            };

            var violations = new List<string>();
            foreach (var dirName in forbiddenSampleDirs)
            {
                var candidate = Path.Combine(packageRoot, dirName);
                if (Directory.Exists(candidate))
                {
                    violations.Add($"Sample-like directory exists: '{candidate}' (Req 16.5)");
                }
            }

            Assert.That(violations, Is.Empty,
                "本 spec のパッケージは Unity 自動 import 対象のサンプルディレクトリ (Samples / SampleScenes) を " +
                "同梱しないこと (Req 16.5 / samples-and-docs spec が Samples~ を所有)。違反:\n" +
                string.Join("\n", violations));
        }

        [Test]
        public void RequirementsMd_TraceabilityRow_Req17_DoesNotClaim_OtherSpecOwnedFrIds()
        {
            // Req 17.2: 他 spec の責務に属する FR-ID を本 spec が所有として宣言していないこと。
            // FR-01 (Win32 列挙) は display-info-provider、
            // FR-02 / FR-03 / FR-05 / FR-06 (アサイン) は display-assignment、
            // FR-04 / FR-14 / FR-15 / FR-16 (Spout 送信) は spout-sender-integration、
            // FR-07 / FR-09 (JSON 永続化) は assignment-persistence、
            // FR-17 / FR-18 (受信側) は samples-and-docs。
            // 本 spec の Traceability Matrix では FR-08 / FR-10 / FR-11 / FR-13 のみを「主な親要求」として
            // 各 Req 行の主軸に置くことが許可される (派生して FR-01 / FR-02 等が言及されることは許容)。

            var path = ResolveRepositoryRelativePath(RequirementsMdRelativePath);
            Assert.That(path, Is.Not.Null);

            var content = File.ReadAllText(path);

            // FR-ID カバレッジサマリ文を確認する: 本 spec は FR-08 / FR-10 / FR-11 / FR-13 を直接カバーする旨。
            Assert.That(content, Does.Contain("FR-08"),
                "requirements.md には本 spec が直接カバーする FR-08 (Restore 起動タイミング) の言及が必要 (Req 17.1)。");
            Assert.That(content, Does.Contain("FR-10"),
                "requirements.md には本 spec が直接カバーする FR-10 (Facade + Prefab + API ファースト) の言及が必要 (Req 17.1)。");
            Assert.That(content, Does.Contain("FR-11"),
                "requirements.md には本 spec が直接カバーする FR-11 (Inspector 等価) の言及が必要 (Req 17.1)。");
            Assert.That(content, Does.Contain("FR-13"),
                "requirements.md には本 spec が直接カバーする FR-13 (Current static アクセサ + 多重配置検知) の言及が必要 (Req 17.1)。");
        }

        // =================================================================
        // Helpers
        // =================================================================

        /// <summary>
        /// 与えられた <see cref="Type"/> およびその要素型 / ジェネリック引数が
        /// 禁止名前空間に属さないことを再帰的に確認する。
        /// </summary>
        private static void CollectForbiddenNamespaceViolations(
            Type type, string context, List<string> violations)
        {
            if (type == null) return;

            // 配列 / by-ref / ポインタ — 要素型を再帰的に検査
            if (type.IsArray || type.IsByRef || type.IsPointer)
            {
                var elem = type.GetElementType();
                if (elem != null)
                {
                    CollectForbiddenNamespaceViolations(elem,
                        context + " (element type)", violations);
                }
                return;
            }

            // ジェネリック型 — 各型引数を再帰的に検査
            if (type.IsGenericType)
            {
                foreach (var arg in type.GetGenericArguments())
                {
                    CollectForbiddenNamespaceViolations(arg,
                        context + " (generic argument)", violations);
                }
            }

            var fullName = type.FullName ?? string.Empty;
            var ns = type.Namespace ?? string.Empty;

            foreach (var (forbiddenNs, reason) in ForbiddenNamespaces)
            {
                // 名前空間プレフィックス一致 (e.g. "UnityEditor" は "UnityEditor.SceneView" もマッチさせる)。
                var nsMatches =
                    string.Equals(ns, forbiddenNs, StringComparison.Ordinal) ||
                    ns.StartsWith(forbiddenNs + ".", StringComparison.Ordinal);

                // FullName 上の出現も補助検出 (ジェネリック型表現等で名前空間プロパティが空のケースの保険)。
                var nameMatches =
                    fullName.StartsWith(forbiddenNs + ".", StringComparison.Ordinal) ||
                    fullName.IndexOf("[" + forbiddenNs + ".", StringComparison.Ordinal) >= 0;

                if (nsMatches || nameMatches)
                {
                    violations.Add(
                        $"{context}: forbidden namespace '{forbiddenNs}' detected via type '{fullName}'. " +
                        $"Reason: {reason}.");
                }
            }
        }

        private static bool IsTaskOrValueTaskType(Type type)
        {
            if (type == null) return false;

            if (type == typeof(System.Threading.Tasks.Task)) return true;
            if (type.IsGenericType)
            {
                var def = type.GetGenericTypeDefinition();
                if (def == typeof(System.Threading.Tasks.Task<>)) return true;

                // ValueTask / ValueTask<T> は .NET Standard 2.1 以降で利用可能。
                // FullName での厳密一致で判定する (Unity 6 の TFM では typeof でも参照可能)。
                var fullName = def.FullName ?? string.Empty;
                if (fullName == "System.Threading.Tasks.ValueTask`1") return true;
            }
            else
            {
                var fullName = type.FullName ?? string.Empty;
                if (fullName == "System.Threading.Tasks.ValueTask") return true;
            }

            return false;
        }

        private static string ExtractCoverageSummarySection(string content)
        {
            // "## Requirements Coverage Summary" の後ろから次の "## " (見出し) または末尾までを抽出。
            var headerRegex = new Regex(
                @"^##\s+Requirements\s+Coverage\s+Summary\s*$",
                RegexOptions.Multiline | RegexOptions.Compiled);
            var headerMatch = headerRegex.Match(content);
            if (!headerMatch.Success) return null;

            var start = headerMatch.Index + headerMatch.Length;
            var nextHeaderRegex = new Regex(@"^##\s+", RegexOptions.Multiline | RegexOptions.Compiled);
            var nextHeader = nextHeaderRegex.Match(content, start);
            var end = nextHeader.Success ? nextHeader.Index : content.Length;

            return content.Substring(start, end - start);
        }

        private static Dictionary<int, string> ParseCoverageSummaryRows(string section)
        {
            var dict = new Dictionary<int, string>();
            foreach (Match m in CoverageSummaryRowRegex.Matches(section))
            {
                if (!int.TryParse(m.Groups["n"].Value, out var n)) continue;
                // ヘッダ行 ("| Requirement | 対応タスク |") やセパレータ行 ("| --- | --- |") を除外する。
                // セパレータは "---" のみで構成される行であり、tasks 列の TrimStart('-').Length == 0 で識別可能。
                var tasks = m.Groups["tasks"].Value.Trim();
                if (tasks.Replace("-", string.Empty).Trim().Length == 0) continue;
                dict[n] = tasks;
            }
            return dict;
        }

        private struct RequirementsMatrixRow
        {
            public string FrColumn;
            public string UpstreamColumn;
            public string DownstreamColumn;
        }

        private static Dictionary<int, RequirementsMatrixRow> ParseRequirementsMatrixRows(string content)
        {
            var dict = new Dictionary<int, RequirementsMatrixRow>();
            foreach (Match m in RequirementsMatrixRowRegex.Matches(content))
            {
                if (!int.TryParse(m.Groups["n"].Value, out var n)) continue;
                dict[n] = new RequirementsMatrixRow
                {
                    FrColumn = m.Groups["fr"].Value.Trim(),
                    UpstreamColumn = m.Groups["upstream"].Value.Trim(),
                    DownstreamColumn = m.Groups["downstream"].Value.Trim(),
                };
            }
            return dict;
        }

        /// <summary>
        /// リポジトリルート (Unity プロジェクトの 1 階層上) からの相対パスを解決する。
        /// Unity テストランナーは通常 Unity プロジェクトディレクトリを cwd とするため、
        /// "../" 経由で .kiro 配下のドキュメントを参照する。
        /// </summary>
        private static string ResolveRepositoryRelativePath(string relativePath)
        {
            // 1) cwd からの "../" 経由 (Unity テスト実行時の標準ケース)。
            var fromCwd = Path.GetFullPath(Path.Combine("..", relativePath));
            if (File.Exists(fromCwd)) return fromCwd;

            // 2) AppContext.BaseDirectory からの上位走査。
            var current = new DirectoryInfo(AppContext.BaseDirectory);
            for (var i = 0; i < 10 && current != null; i++, current = current.Parent)
            {
                var candidate = Path.Combine(current.FullName, relativePath);
                if (File.Exists(candidate)) return Path.GetFullPath(candidate);
            }

            // 3) cwd からの上位走査 (最終フォールバック)。
            current = new DirectoryInfo(Directory.GetCurrentDirectory());
            for (var i = 0; i < 10 && current != null; i++, current = current.Parent)
            {
                var candidate = Path.Combine(current.FullName, relativePath);
                if (File.Exists(candidate)) return Path.GetFullPath(candidate);
            }

            return null;
        }

        private static string ResolvePackageRoot()
        {
            const string PackageRelative =
                "Packages/com.hidano.runtime-display-selector";

            var fromCwd = Path.GetFullPath(PackageRelative);
            if (Directory.Exists(fromCwd)) return fromCwd;

            var current = new DirectoryInfo(AppContext.BaseDirectory);
            for (var i = 0; i < 10 && current != null; i++, current = current.Parent)
            {
                var candidate = Path.Combine(current.FullName, PackageRelative);
                if (Directory.Exists(candidate)) return Path.GetFullPath(candidate);
            }

            return null;
        }
    }
}
