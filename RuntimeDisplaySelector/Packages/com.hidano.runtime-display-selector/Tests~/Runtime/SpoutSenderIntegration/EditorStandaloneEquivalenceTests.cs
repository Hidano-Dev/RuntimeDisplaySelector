using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using Hidano.RuntimeDisplaySelector.SpoutSenderIntegration.Tests.Support;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Hidano.RuntimeDisplaySelector.SpoutSenderIntegration.Tests
{
    /// <summary>
    /// タスク 10.3 Editor / Standalone 同一挙動の担保確認 (Req 7.1 / 7.2 / 7.3 / 7.4 / 7.5)。
    /// </summary>
    /// <remarks>
    /// <para>
    /// 本ファイルは「Editor Play Mode と Standalone Windows ビルドが同一の挙動を示す」契約 (Req 7.1)
    /// を、自動化可能な範囲で観測可能なかたちに固定する。検査は 2 系統で構成する。
    /// </para>
    /// <list type="bullet">
    ///   <item>
    ///     <description>
    ///     <b>PlayMode テスト</b>: Editor Play Mode 終了相当の <see cref="KlakSpoutSenderStore.Dispose"/>
    ///     駆動 (Facade MonoBehaviour 側 <c>OnDestroy</c> / <c>OnApplicationQuit</c> 経路、D-8 の延長) を
    ///     再現し、内部管理 GameObject (<c>RuntimeDisplaySelector.SpoutSender[*]</c>) が
    ///     <c>DontDestroyOnLoad</c> シーンに残留しないことを検証する (Req 7.4)。
    ///     本ラッパー層は Editor 専用のクリーンアップ分岐
    ///     (例: <c>DestroyImmediate</c> / <c>EditorApplication.playModeStateChanged</c>) を持たないため、
    ///     Standalone ビルド終了時にも同 Dispose 経路が実行されて同等の解放結果が得られる (Req 7.1)。
    ///     </description>
    ///   </item>
    ///   <item>
    ///     <description>
    ///     <b>静的検査</b>: <c>Runtime/SpoutSenderIntegration/</c> 配下の C# ソースに対してコメント剥離後、
    ///     <c>UNITY_EDITOR</c> プリプロセッサシンボルおよび <c>using UnityEditor</c> 名前空間取り込みが
    ///     一切出現しないことを確認する (Req 7.2 / 7.5)。Editor 専用のログ・診断は user-observable 挙動に
    ///     含まれないが、本 spec の Runtime コードは将来追加されうる Editor アセンブリに分離する方針とし、
    ///     Runtime 直下からは Editor 専用分岐を完全に排除する。
    ///     </description>
    ///   </item>
    /// </list>
    /// <para>
    /// Standalone Windows ビルド (x86 / x64, Direct3D 11 / 12) における最終的な同一挙動の担保は
    /// <c>samples-and-docs</c> spec 連携の手動チェックリスト (R-E) によって行う。本テストは
    /// 自動化可能な不変 (Dispose 経路の Hierarchy 後始末 + Editor 専用シンボルの不出現) のみを
    /// CI で固定し、実機 Standalone での送信継続性は手動検証側に委ねる。
    /// </para>
    /// </remarks>
    public sealed class EditorStandaloneEquivalenceTests
    {
        private const string IntegrationRelativePath =
            "Packages/com.hidano.runtime-display-selector/Runtime/SpoutSenderIntegration";
        private const string ManagedGameObjectNamePrefix = "RuntimeDisplaySelector.SpoutSender[";
        private const string DontDestroyOnLoadSceneName = "DontDestroyOnLoad";

        // コメント剥離プリミティブ。SpoutSenderIntegrationScopeGuardTests と同等の方針で
        // ブロックコメントを先に剥がし、続いて行 / XML doc コメントを剥がす。
        private static readonly Regex BlockCommentRegex =
            new Regex(@"/\*[\s\S]*?\*/", RegexOptions.Compiled);
        private static readonly Regex LineCommentRegex =
            new Regex(@"//[^\r\n]*", RegexOptions.Compiled);

        // UNITY_EDITOR トークンの単独出現を検出する (\b で前後の単語境界を要求する)。
        // #if / #elif / #endif 内の参照、コード内の if (UNITY_EDITOR) 参照のいずれもこれで吸収される。
        private static readonly Regex UnityEditorSymbolRegex =
            new Regex(@"\bUNITY_EDITOR\b", RegexOptions.Compiled);

        private static readonly Regex UnityEditorUsingRegex =
            new Regex(@"^\s*using\s+UnityEditor(\.[A-Za-z0-9_.]+)?\s*;",
                RegexOptions.Compiled | RegexOptions.Multiline);

        private readonly List<KlakSpoutSenderStore> _storesToCleanup = new List<KlakSpoutSenderStore>();
        private readonly List<UnityEngine.Object> _unityObjectsToCleanup = new List<UnityEngine.Object>();

        [UnityTearDown]
        public IEnumerator UnityTearDown()
        {
            foreach (var store in _storesToCleanup)
            {
                try
                {
                    store?.Dispose();
                }
                catch
                {
                    // クリーンアップ中の例外は飲み込む (TearDown のベストエフォート方針)。
                }
            }
            _storesToCleanup.Clear();

            foreach (var obj in _unityObjectsToCleanup)
            {
                if (obj != null)
                {
                    UnityEngine.Object.Destroy(obj);
                }
            }
            _unityObjectsToCleanup.Clear();

            yield return null;
        }

        // =================================================================
        // Req 7.1 / 7.4: Play Mode 終了相当 (Dispose 駆動) 後に Hierarchy 残留がゼロ
        // =================================================================

        /// <summary>
        /// Editor Play Mode 終了経路と Standalone ビルド終了経路が同一であることの自動検証。
        /// 本ラッパー層は <c>UNITY_EDITOR</c> 分岐を一切持たず、両環境で同 Dispose 経路が走る (Req 7.1 / 7.2)。
        /// Standalone ビルドにおける送信継続性 / 終了時の後始末は <c>samples-and-docs</c> spec 連携の
        /// 手動チェックリスト (R-E) で別途担保する。
        /// </summary>
        [UnityTest]
        public IEnumerator PlayModeEndDisposalEquivalence_LeavesNoResidualNamedGameObjects()
        {
            var policy = new RecordingSenderNamingPolicy();
            var store = new KlakSpoutSenderStore(policy);
            _storesToCleanup.Add(store);
            ISpoutSenderStore api = store;

            var camera = CreateTrackedCamera("Task10_3_Equivalence_Camera");
            var rt = CreateTrackedRenderTexture("Task10_3_Equivalence_RT");

            api.AssignCamera(0, policy.Resolve(0), camera);
            api.AssignRenderTexture(1, policy.Resolve(1), rt);
            yield return null;

            Assume.That(CountResidualNamedGameObjects(), Is.EqualTo(2),
                "Pre-condition: assigning two slots must materialise two managed GameObjects in DontDestroyOnLoad.");
            AssertManagedGameObjectsResideInDontDestroyOnLoad();

            // Facade MonoBehaviour 側の OnDestroy / OnApplicationQuit から駆動される Dispose を再現
            // (D-8 の延長、Req 7.4 の Editor Play Mode 終了経路と等価)。
            store.Dispose();

            // Object.Destroy の遅延 + SceneManagement のクリーンアップキューを跨ぐ猶予として
            // 2 フレーム待機する (MultiSlotIntegrationPlayModeTests と同方針)。
            yield return null;
            yield return null;

            Assert.That(CountResidualNamedGameObjects(), Is.EqualTo(0),
                "Editor Play Mode end (driven via Dispose) must leave no residual managed " +
                "GameObjects under DontDestroyOnLoad. The Standalone build exits via the identical " +
                "Dispose path (no UNITY_EDITOR branch present in Runtime/SpoutSenderIntegration/), " +
                "so this assertion fixes the Editor / Standalone equivalence (Req 7.1 / 7.4).");
        }

        // =================================================================
        // Req 7.2 / 7.5: Runtime/SpoutSenderIntegration/ 配下に UNITY_EDITOR 分岐が無い
        // =================================================================

        /// <summary>
        /// Runtime/SpoutSenderIntegration/ 配下の C# ソースに <c>UNITY_EDITOR</c> プリプロセッサシンボルが
        /// 出現しないことを保証する。Editor / Standalone での観測可能挙動差を生まない原則 (Req 7.1 / 7.2)
        /// を、ソース検索ベースの静的検査で固定する。
        /// </summary>
        [Test]
        public void IntegrationSources_DoNotBranchOnUnityEditorSymbol()
        {
            var files = GetIntegrationSourceFiles();
            Assert.That(files, Is.Not.Empty,
                $"Expected at least one *.cs file under '{IntegrationRelativePath}' to scan for Req 7.2. " +
                "If this directory was renamed, update IntegrationRelativePath.");

            var violations = new List<string>();
            foreach (var file in files)
            {
                var stripped = StripComments(File.ReadAllText(file));
                foreach (Match m in UnityEditorSymbolRegex.Matches(stripped))
                {
                    violations.Add($"{file} (offset={m.Index}): forbidden 'UNITY_EDITOR' symbol reference.");
                }
            }

            Assert.That(violations, Is.Empty,
                "spout-sender-integration spec must not branch on the 'UNITY_EDITOR' preprocessor " +
                "symbol within Runtime/SpoutSenderIntegration/ sources. Editor / Standalone behaviour " +
                "must be identical from the public API surface (Req 7.1 / 7.2). If Editor-only " +
                "diagnostics are required in the future, place them under a separate Editor-folder " +
                "assembly so the Runtime assembly remains build-environment-agnostic. Standalone " +
                "build equivalence is verified via samples-and-docs manual checklist (R-E). " +
                "Violations:\n" + string.Join("\n", violations));
        }

        /// <summary>
        /// Runtime/SpoutSenderIntegration/ 配下に <c>using UnityEditor...</c> が出現しないことを
        /// 保証する (Req 7.5、package-foundation Req 2.7 と整合)。
        /// </summary>
        [Test]
        public void IntegrationSources_DoNotImportUnityEditorNamespace()
        {
            var files = GetIntegrationSourceFiles();
            Assert.That(files, Is.Not.Empty,
                $"Expected at least one *.cs file under '{IntegrationRelativePath}' to scan for Req 7.5.");

            var violations = new List<string>();
            foreach (var file in files)
            {
                var stripped = StripComments(File.ReadAllText(file));
                foreach (Match m in UnityEditorUsingRegex.Matches(stripped))
                {
                    violations.Add($"{file} (offset={m.Index}): forbidden 'using UnityEditor...' statement.");
                }
            }

            Assert.That(violations, Is.Empty,
                "spout-sender-integration Runtime sources must not import the 'UnityEditor' " +
                "namespace (Req 7.5). The Runtime assembly must compile and behave identically " +
                "in Standalone Windows builds, where the UnityEditor namespace is unavailable. " +
                "Violations:\n" + string.Join("\n", violations));
        }

        // =================================================================
        // Helpers
        // =================================================================

        private Camera CreateTrackedCamera(string name)
        {
            var go = new GameObject(name);
            var camera = go.AddComponent<Camera>();
            // 本ラッパー層は Camera を破棄しない契約 (Req 8.4) のため、テスト側で GO ごと破棄する。
            _unityObjectsToCleanup.Add(go);
            return camera;
        }

        private RenderTexture CreateTrackedRenderTexture(string name)
        {
            var rt = new RenderTexture(64, 64, 0, RenderTextureFormat.ARGB32) { name = name };
            // 本ラッパー層は RenderTexture を破棄しない契約 (Req 8.5) のため、テスト側で破棄する。
            _unityObjectsToCleanup.Add(rt);
            return rt;
        }

        private static int CountResidualNamedGameObjects()
        {
            var allGameObjects = Resources.FindObjectsOfTypeAll<GameObject>();
            var found = 0;
            foreach (var go in allGameObjects)
            {
                if (go == null) continue; // fake-null 除外
                if (!go.scene.IsValid()) continue; // Asset / Prefab 除外
                if (string.IsNullOrEmpty(go.name)) continue;
                if (!go.name.StartsWith(ManagedGameObjectNamePrefix, StringComparison.Ordinal)) continue;
                found++;
            }
            return found;
        }

        private static void AssertManagedGameObjectsResideInDontDestroyOnLoad()
        {
            var allGameObjects = Resources.FindObjectsOfTypeAll<GameObject>();
            foreach (var go in allGameObjects)
            {
                if (go == null) continue;
                if (!go.scene.IsValid()) continue;
                if (string.IsNullOrEmpty(go.name)) continue;
                if (!go.name.StartsWith(ManagedGameObjectNamePrefix, StringComparison.Ordinal)) continue;

                Assert.That(go.scene.name, Is.EqualTo(DontDestroyOnLoadSceneName),
                    "Internal management GameObject '" + go.name + "' must reside in the " +
                    "DontDestroyOnLoad scene (Req 5.8 / 7.3) so that Editor Play Mode and " +
                    "Standalone exhibit identical scene-cleanup semantics on shutdown.");
            }
        }

        private static string[] GetIntegrationSourceFiles()
        {
            // Path.GetFullPath は Unity Editor 上でプロジェクト相対パスを正しく解決する。
            // Tests アセンブリは UNITY_INCLUDE_TESTS でビルドから除外されるため、Standalone での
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
        /// 本 spec の Runtime ソースは命名規約上そのようなパターンを含まないため運用上問題ない
        /// (SpoutSenderIntegrationScopeGuardTests と同方針)。
        /// </summary>
        private static string StripComments(string source)
        {
            var noBlock = BlockCommentRegex.Replace(source, string.Empty);
            return LineCommentRegex.Replace(noBlock, string.Empty);
        }
    }
}
