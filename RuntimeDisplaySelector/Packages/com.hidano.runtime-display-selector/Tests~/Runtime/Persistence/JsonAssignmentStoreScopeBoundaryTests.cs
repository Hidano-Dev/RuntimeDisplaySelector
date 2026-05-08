using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace Hidano.RuntimeDisplaySelector.Persistence.Tests
{
    /// <summary>
    /// assignment-persistence タスク 5.3: スコープ境界 (Req 10 / Req 11) に直接対応する
    /// 「本 spec では提供しないもの」を保証する静的チェック群。
    /// </summary>
    /// <remarks>
    /// <para>
    /// 本テストは <see cref="JsonAssignmentStore"/> が責務境界を侵食して MonoBehaviour 化したり、
    /// Editor 専用アセンブリ (<c>UnityEditor</c> / <c>UnityEditor.CoreModule</c> 等) に依存して
    /// しまうレビュー漏れを CI で検出することを目的とする (Req 10.1 / 10.4 / 11.1 / 11.2)。
    /// </para>
    /// <para>
    /// レビュアー向けチェックリスト (本テストが自動検証する項目):
    /// <list type="number">
    ///   <item>
    ///     <description>
    ///       <see cref="JsonAssignmentStore"/> は <see cref="UnityEngine.MonoBehaviour"/> /
    ///       <see cref="UnityEngine.ScriptableObject"/> を継承しない (Req 10.1, 10.4) — Facade 型は
    ///       <c>entry-point-facade</c> spec の責務 (Req 11.2)。
    ///     </description>
    ///   </item>
    ///   <item>
    ///     <description>
    ///       <see cref="JsonAssignmentStore"/> は <c>sealed</c> である (Req 10 / Design "File Structure Plan") —
    ///       継承による Unity ライフサイクル統合や UI 派生クラスの差し込みを禁止する。
    ///     </description>
    ///   </item>
    ///   <item>
    ///     <description>
    ///       Runtime アセンブリ (<c>Hidano.RuntimeDisplaySelector</c>) の参照アセンブリ集合に
    ///       <c>UnityEditor</c> 系アセンブリが含まれない (Req 10.4 / 11.2) — Editor 専用依存は
    ///       Player ビルドから除外できないため Runtime 配置の前提に反する。
    ///     </description>
    ///   </item>
    ///   <item>
    ///     <description>
    ///       <see cref="JsonAssignmentStore"/> は <c>Hidano.RuntimeDisplaySelector</c> Runtime
    ///       アセンブリに配置されている (Req 1.2 / 10) — Editor アセンブリでないこと。
    ///     </description>
    ///   </item>
    /// </list>
    /// </para>
    /// <para>
    /// レビュアー向けチェックリスト (本テストでは自動化しない手動観点):
    /// <list type="bullet">
    ///   <item>
    ///     <description>
    ///       <c>IDisplayAssigner</c> の具象 / Camera アサイン本体ロジックを定義していないこと
    ///       (Req 11.1) — <see cref="JsonAssignmentStore"/> は抽象経由でのみ呼び出す。
    ///     </description>
    ///   </item>
    ///   <item>
    ///     <description>
    ///       Win32 API による列挙を実装していないこと (Req 11.4) — <c>display-info-provider</c> spec
    ///       の責務であり、本 spec は <c>IDisplayInfoProvider</c> 抽象経由のみで依存する。
    ///     </description>
    ///   </item>
    ///   <item>
    ///     <description>
    ///       <c>IAssignmentStore</c> / <c>AssignmentRecord</c> 型を再定義していないこと (Req 11.5) —
    ///       抽象は <c>package-foundation</c> spec が所有する。
    ///     </description>
    ///   </item>
    ///   <item>
    ///     <description>
    ///       CameraPath 生成規則を定義していないこと (Req 11.6) — <c>display-assignment</c> spec
    ///       Req 9 の規則を「逆引き (CameraPath → Camera)」として適用するのみ。
    ///     </description>
    ///   </item>
    ///   <item>
    ///     <description>
    ///       JSON スキーマバージョニングおよびマイグレーションを実装していないこと (Req 11.7) —
    ///       <c>Version: 1</c> 単一スキーマのみをサポートし、非一致は Req 2.6 でロード拒否する。
    ///     </description>
    ///   </item>
    ///   <item>
    ///     <description>
    ///       自動復元タイミング (シーンロード後 / Awake 直後) を発火していないこと (Req 11.3) —
    ///       <c>entry-point-facade</c> spec の責務であり、本 spec は同期 API を提供するのみ。
    ///     </description>
    ///   </item>
    /// </list>
    /// </para>
    /// </remarks>
    public sealed class JsonAssignmentStoreScopeBoundaryTests
    {
        // -----------------------------------------------------------------
        // 自動チェック 1: MonoBehaviour / ScriptableObject 非継承 (Req 10.1, 10.4 / Req 11.2)
        // -----------------------------------------------------------------

        [Test]
        public void JsonAssignmentStore_DoesNotDeriveFromMonoBehaviour()
        {
            var storeType = typeof(JsonAssignmentStore);

            Assert.That(
                typeof(MonoBehaviour).IsAssignableFrom(storeType),
                Is.False,
                "JsonAssignmentStore must remain a pure C# class and must not inherit from MonoBehaviour " +
                "(Req 10.1 / 10.4)。Facade / 起動タイミング制御は entry-point-facade spec の責務 (Req 11.2)。");
        }

        [Test]
        public void JsonAssignmentStore_DoesNotDeriveFromScriptableObject()
        {
            var storeType = typeof(JsonAssignmentStore);

            Assert.That(
                typeof(ScriptableObject).IsAssignableFrom(storeType),
                Is.False,
                "JsonAssignmentStore must remain a pure C# class and must not inherit from ScriptableObject " +
                "(Req 10.1)。Unity アセット型としての公開も entry-point-facade spec の責務に属する (Req 11.2)。");
        }

        // -----------------------------------------------------------------
        // 自動チェック 2: sealed である (Req 10 / Design "File Structure Plan")
        // -----------------------------------------------------------------

        [Test]
        public void JsonAssignmentStore_IsSealed()
        {
            var storeType = typeof(JsonAssignmentStore);

            Assert.That(
                storeType.IsSealed,
                Is.True,
                "JsonAssignmentStore は sealed である必要がある (Design \"File Structure Plan\" / Req 10)。" +
                "継承による Unity ライフサイクル統合や UI 派生クラスの差し込みを禁止し、" +
                "Facade 拡張は entry-point-facade spec で別型として実装される (Req 11.2)。");
        }

        // -----------------------------------------------------------------
        // 自動チェック 3: Runtime アセンブリが UnityEditor 系を参照しない (Req 10.4 / 11.2)
        // -----------------------------------------------------------------

        [Test]
        public void JsonAssignmentStore_RuntimeAssembly_DoesNotReferenceUnityEditor()
        {
            var runtimeAssembly = typeof(JsonAssignmentStore).Assembly;
            var referenced = runtimeAssembly.GetReferencedAssemblies();

            // UnityEditor 本体および UnityEditor.* 派生アセンブリ (UnityEditor.CoreModule 等) を網羅する。
            // 末尾に "TestRunner" が付くアセンブリは Test アセンブリ専用であり Runtime からは参照されない想定。
            var editorReferences = referenced
                .Where(name => name.Name.StartsWith("UnityEditor", StringComparison.Ordinal))
                .Select(name => name.Name)
                .ToArray();

            Assert.That(
                editorReferences,
                Is.Empty,
                "Runtime アセンブリ Hidano.RuntimeDisplaySelector は UnityEditor 系アセンブリを参照してはならない " +
                "(Req 10.4 / 11.2)。検出された参照: [{0}]。Editor 専用依存は Player ビルドから除外できず、" +
                "Runtime 配置の前提 (Req 1.2) を破壊する。",
                string.Join(", ", editorReferences));
        }

        // -----------------------------------------------------------------
        // 自動チェック 4: Runtime アセンブリ配置の固定 (Req 1.2 / Req 10)
        // -----------------------------------------------------------------

        [Test]
        public void JsonAssignmentStore_LivesInRuntimeAssembly_NotInEditorAssembly()
        {
            var runtimeAssemblyName = typeof(JsonAssignmentStore).Assembly.GetName().Name;

            Assert.That(
                runtimeAssemblyName,
                Is.EqualTo("Hidano.RuntimeDisplaySelector"),
                "JsonAssignmentStore は Hidano.RuntimeDisplaySelector Runtime アセンブリに配置される " +
                "(Req 1.2 / 10)。実測: \"{0}\"。",
                runtimeAssemblyName);

            Assert.That(
                runtimeAssemblyName.IndexOf("Editor", StringComparison.Ordinal) < 0,
                Is.True,
                "Runtime アセンブリ名が \"Editor\" を含まないこと (Req 10.4)。実測: \"{0}\"。",
                runtimeAssemblyName);
        }

        // -----------------------------------------------------------------
        // 自動チェック 5: 公開型がピュア C# 原則を満たす (new 演算子で生成可能 / Unity ライフサイクル非依存)
        // (Req 10.2 / 10.3)
        // -----------------------------------------------------------------

        [Test]
        public void JsonAssignmentStore_HasPublicConstructor_AcceptingTwoAbstractions()
        {
            var storeType = typeof(JsonAssignmentStore);
            var ctors = storeType.GetConstructors(BindingFlags.Public | BindingFlags.Instance);

            Assert.That(
                ctors.Length,
                Is.GreaterThanOrEqualTo(1),
                "JsonAssignmentStore は new 演算子で直接インスタンス化可能でなければならない (Req 10.3)。");

            var hasInjectionCtor = ctors.Any(ctor =>
            {
                var parameters = ctor.GetParameters();
                return parameters.Length == 2
                    && parameters[0].ParameterType == typeof(IDisplayAssigner)
                    && parameters[1].ParameterType == typeof(IDisplayInfoProvider);
            });

            Assert.That(
                hasInjectionCtor,
                Is.True,
                "JsonAssignmentStore は (IDisplayAssigner, IDisplayInfoProvider) を受け取る " +
                "コンストラクタを公開している必要がある (Req 1.4 / 10.3 / 10.5)。");
        }
    }
}
