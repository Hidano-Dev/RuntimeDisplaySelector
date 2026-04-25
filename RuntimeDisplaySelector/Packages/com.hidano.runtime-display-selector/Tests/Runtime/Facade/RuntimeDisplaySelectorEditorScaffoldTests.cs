using System;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using Hidano.RuntimeDisplaySelector.Editor;

namespace Hidano.RuntimeDisplaySelector.Tests.Facade
{
    /// <summary>
    /// entry-point-facade tasks.md タスク 9.1 の観測可能な完了条件
    /// 「Runtime アセンブリに <c>UnityEditor</c> 参照がないことを静的検証で確認する」
    /// および <c>RuntimeDisplaySelectorEditor</c> 雛形宣言の構造的契約 (Req 8.1 / Req 13.5) を pin する。
    /// </summary>
    /// <remarks>
    /// <para>
    /// 検査は 2 系統で構成する。
    /// </para>
    /// <list type="bullet">
    /// <item><description>
    /// <b>静的アセンブリ参照検査</b>: Runtime アセンブリ定義
    /// (<c>Runtime/Hidano.RuntimeDisplaySelector.asmdef</c>) のテキストに
    /// <c>UnityEditor</c> 参照が含まれていないこと、および <c>Editor</c> 専用プラットフォーム制約が
    /// 設定されていない (= Editor / Standalone 双方で動作する) こと。Editor アセンブリ定義
    /// (<c>Editor/Hidano.RuntimeDisplaySelector.Editor.asmdef</c>) は逆参照で Runtime アセンブリを参照し、
    /// プラットフォームを <c>Editor</c> に限定していること。
    /// </description></item>
    /// <item><description>
    /// <b>CustomEditor 構造検査</b>: <c>Hidano.RuntimeDisplaySelector.Editor.RuntimeDisplaySelectorEditor</c>
    /// 型が存在し、<c>internal</c> + <c>sealed</c> + <c>UnityEditor.Editor</c> 派生 + 属性
    /// <c>[CustomEditor(typeof(RuntimeDisplaySelector))]</c> を満たし、<c>OnInspectorGUI</c> を override
    /// していることをリフレクションで確認する。
    /// </description></item>
    /// </list>
    /// </remarks>
    [TestFixture]
    public sealed class RuntimeDisplaySelectorEditorScaffoldTests
    {
        private const string RuntimeAsmdefPath =
            "Packages/com.hidano.runtime-display-selector/Runtime/Hidano.RuntimeDisplaySelector.asmdef";

        private const string EditorAsmdefPath =
            "Packages/com.hidano.runtime-display-selector/Editor/Hidano.RuntimeDisplaySelector.Editor.asmdef";

        // -----------------------------------------------------------------
        // Req 13.5 — Runtime アセンブリに UnityEditor 参照を持ち込まない
        // -----------------------------------------------------------------

        [Test]
        public void RuntimeAsmdef_DoesNotReferenceUnityEditor()
        {
            var content = File.ReadAllText(RuntimeAsmdefPath);

            // asmdef の references 配列および UnityEditor アセンブリ名/GUID 双方を検査。
            // GUID 形式参照 (`GUID:...`) で UnityEditor を引き込むことも禁止する。
            Assert.That(content, Does.Not.Contain("UnityEditor"),
                "Req 13.5: Runtime アセンブリ定義は UnityEditor 名前空間アセンブリを参照してはならない " +
                "(Editor 専用コードは Editor/ 配下の Hidano.RuntimeDisplaySelector.Editor アセンブリへ分離する)。" +
                $"検査対象: {RuntimeAsmdefPath}");
        }

        [Test]
        public void RuntimeAsmdef_IsNotEditorOnlyPlatform()
        {
            var content = File.ReadAllText(RuntimeAsmdefPath);

            // includePlatforms に "Editor" のみ列挙された Editor 専用 asmdef ではないこと。
            // Runtime アセンブリは Editor / Standalone 双方で動作する必要がある (Req 1.3 / 13.5)。
            Assert.That(content, Does.Not.Contain("\"Editor\""),
                "Runtime アセンブリ定義は includePlatforms を Editor に制限してはならない " +
                "(Editor / Standalone 双方で動作する必要があるため)。");
        }

        // -----------------------------------------------------------------
        // Req 8.1 — Editor アセンブリは Runtime を参照し、Editor 専用プラットフォームに制限される
        // -----------------------------------------------------------------

        [Test]
        public void EditorAsmdef_ReferencesRuntimeAssembly()
        {
            var content = File.ReadAllText(EditorAsmdefPath);

            Assert.That(content, Does.Contain("Hidano.RuntimeDisplaySelector"),
                "Req 8.1 / D-13: Editor アセンブリ定義は Runtime アセンブリ (Hidano.RuntimeDisplaySelector) を参照すること。" +
                $"検査対象: {EditorAsmdefPath}");
        }

        [Test]
        public void EditorAsmdef_IsEditorOnlyPlatform()
        {
            var content = File.ReadAllText(EditorAsmdefPath);

            Assert.That(content, Does.Contain("\"Editor\""),
                "Req 8.1: Editor アセンブリ定義は includePlatforms を Editor に制限すること " +
                "(Editor 専用依存として分離するため)。");
        }

        // -----------------------------------------------------------------
        // Req 8.1 — RuntimeDisplaySelectorEditor 構造契約 (internal sealed + CustomEditor)
        // -----------------------------------------------------------------

        [Test]
        public void EditorType_Exists_InEditorNamespace()
        {
            // 直接型参照で resolve 可能であること (= Editor アセンブリにビルドされていること)。
            var type = typeof(RuntimeDisplaySelectorEditor);
            Assert.That(type, Is.Not.Null);
            Assert.That(type.Namespace, Is.EqualTo("Hidano.RuntimeDisplaySelector.Editor"),
                "Req 8.1: CustomEditor は Hidano.RuntimeDisplaySelector.Editor 名前空間に配置すること。");
        }

        [Test]
        public void EditorType_IsInternalSealed()
        {
            var type = typeof(RuntimeDisplaySelectorEditor);

            Assert.That(type.IsSealed, Is.True,
                "task 9.1: RuntimeDisplaySelectorEditor は sealed 宣言とする (CustomEditor のサブクラス化を禁止)。");
            Assert.That(type.IsPublic, Is.False,
                "task 9.1: RuntimeDisplaySelectorEditor は internal 宣言とする " +
                "(Runtime / 他パッケージからの参照禁止、Editor アセンブリ内部実装の境界保証)。");
            Assert.That(type.IsNotPublic, Is.True,
                "task 9.1: RuntimeDisplaySelectorEditor は internal 宣言とする (Type.IsNotPublic == true で確認)。");
        }

        [Test]
        public void EditorType_InheritsFromUnityEditor_Editor()
        {
            var type = typeof(RuntimeDisplaySelectorEditor);

            Assert.That(typeof(UnityEditor.Editor).IsAssignableFrom(type), Is.True,
                "Req 8.1: CustomEditor は UnityEditor.Editor を継承すること。");
        }

        [Test]
        public void EditorType_HasCustomEditorAttribute_TargetingFacade()
        {
            var type = typeof(RuntimeDisplaySelectorEditor);
            var attribute = type.GetCustomAttribute<CustomEditor>(inherit: false);

            Assert.That(attribute, Is.Not.Null,
                "Req 8.1: RuntimeDisplaySelectorEditor は [CustomEditor] 属性を持つこと。");

            // CustomEditor 属性は UnityEditor.CustomEditor.m_InspectedType (internal) で対象型を保持する。
            // 公開 API として直接取得する手段が無いため、internal フィールドをリフレクションで参照する。
            var inspectedTypeField = typeof(CustomEditor)
                .GetField("m_InspectedType", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(inspectedTypeField, Is.Not.Null,
                "UnityEditor.CustomEditor.m_InspectedType フィールドが解決できること (Editor 内部 API)。");

            var inspectedType = inspectedTypeField!.GetValue(attribute) as Type;
            Assert.That(inspectedType, Is.EqualTo(typeof(RuntimeDisplaySelector)),
                "Req 8.1: [CustomEditor(typeof(RuntimeDisplaySelector))] で Facade を対象にすること。");
        }

        [Test]
        public void EditorType_OverridesOnInspectorGUI()
        {
            var type = typeof(RuntimeDisplaySelectorEditor);
            var method = type.GetMethod(
                "OnInspectorGUI",
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                binder: null,
                types: Type.EmptyTypes,
                modifiers: null);

            Assert.That(method, Is.Not.Null,
                "task 9.1: OnInspectorGUI は override されていること。");
            Assert.That(method!.DeclaringType, Is.EqualTo(type),
                "task 9.1: OnInspectorGUI は RuntimeDisplaySelectorEditor 自身が宣言すること " +
                "(基底 UnityEditor.Editor のままでは override 雛形にならない)。");
        }
    }
}
