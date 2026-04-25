using System;
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Hidano.RuntimeDisplaySelector.Tests.Facade
{
    /// <summary>
    /// entry-point-facade tasks.md タスク 8.2「Prefab 既定値の確定とリグレッションテスト」の
    /// 観測可能な完了条件「PlayMode テストで Prefab Instantiate 後、各プロパティが上記既定値を
    /// 持つこと」を pin する。
    /// </summary>
    /// <remarks>
    /// <para>
    /// 検証対象は <c>Packages/com.hidano.runtime-display-selector/Runtime/Prefabs/RuntimeDisplaySelector.prefab</c>
    /// のシリアライズ既定値 (Req 2.5) であり、Inspector 6 項目 (Req 10.1〜10.6) を網羅する:
    /// </para>
    /// <list type="bullet">
    ///   <item><description>Req 10.1: <c>InitialAssignments</c> = 空のリスト (要素 0)。</description></item>
    ///   <item><description>Req 10.2: <c>SenderNamingPolicy</c> = <c>package-foundation</c> Req 8.2 既定。
    ///   Prefab メタ上は <c>null</c> となり、ファクトリ既定実装で <see cref="SenderNamingPolicy.Default"/>
    ///   が採用される (<c>RuntimeDisplaySelector_Display_</c> プリフィックス)。</description></item>
    ///   <item><description>Req 10.3: <c>AssignmentFilePath</c> = 空文字列または <c>null</c>
    ///   (<c>JsonAssignmentStore</c> の既定パスが採用される)。</description></item>
    ///   <item><description>Req 10.4: <c>AutoRestoreTiming</c> = <see cref="AutoRestoreTiming.AfterStart"/>。</description></item>
    ///   <item><description>Req 10.5: <c>DuplicateBehavior</c> = <see cref="DuplicateInstanceBehavior.DestroyNewInstance"/>。</description></item>
    ///   <item><description>Req 10.6: <c>PersistAcrossScenes</c> = <c>false</c>。</description></item>
    /// </list>
    /// <para>
    /// Prefab アセットは <c>UnityEditor.AssetDatabase.LoadAssetAtPath</c> でロードする。
    /// 本 PlayMode テスト asmdef は Editor 専用化されておらず <c>UnityEditor</c> 名前空間への直接 using は
    /// コンパイル境界の都合で行えないため、リフレクション経由で <c>AssetDatabase</c> を呼び出す。
    /// PlayMode テストは Unity Editor の Play Mode で実行されるため、<c>UnityEditor.dll</c> は同 AppDomain
    /// にロード済みであり、リフレクション参照は安定して解決される。
    /// </para>
    /// </remarks>
    [TestFixture]
    public sealed class RuntimeDisplaySelectorPrefabDefaultsPlayModeTests
    {
        private const string PrefabAssetPath =
            "Packages/com.hidano.runtime-display-selector/Runtime/Prefabs/RuntimeDisplaySelector.prefab";

        [SetUp]
        public void SetUp()
        {
            EnsureCurrentIsNull();
        }

        [TearDown]
        public void TearDown()
        {
            EnsureCurrentIsNull();
        }

        private static void EnsureCurrentIsNull()
        {
            var leftover = RuntimeDisplaySelector.Current;
            if (leftover != null)
            {
                UnityEngine.Object.DestroyImmediate(leftover.gameObject);
            }
        }

        /// <summary>
        /// <see cref="UnityEngine.Object"/> を返す <c>UnityEditor.AssetDatabase.LoadAssetAtPath(string, Type)</c>
        /// をリフレクション経由で呼び出し、<see cref="GameObject"/> として取得する。
        /// </summary>
        private static GameObject LoadPrefabAssetByReflection(string path)
        {
            // Editor の AppDomain には UnityEditor.dll が常時ロードされている (PlayMode 含む)。
            var assetDatabase = Type.GetType("UnityEditor.AssetDatabase, UnityEditor");
            Assert.That(assetDatabase, Is.Not.Null,
                "UnityEditor.AssetDatabase 型がリフレクション解決可能であること (Editor PlayMode 前提)。");

            var method = assetDatabase.GetMethod(
                "LoadAssetAtPath",
                BindingFlags.Public | BindingFlags.Static,
                binder: null,
                types: new[] { typeof(string), typeof(Type) },
                modifiers: null);
            Assert.That(method, Is.Not.Null,
                "UnityEditor.AssetDatabase.LoadAssetAtPath(string, Type) シグネチャを解決できること。");

            return method.Invoke(null, new object[] { path, typeof(GameObject) }) as GameObject;
        }

        [UnityTest]
        public IEnumerator PrefabAsset_IsLoadable_FromExpectedPackagePath()
        {
            // Req 2.1 / 2.2 / 2.4: Prefab は Packages/com.hidano.runtime-display-selector/Runtime/Prefabs/
            // 配下に配置され、AssetDatabase 経由で取得可能であることをまず確認する。
            yield return null;

            var prefab = LoadPrefabAssetByReflection(PrefabAssetPath);
            Assert.That(prefab, Is.Not.Null,
                $"Req 2.1 / 2.2 / 2.4: Prefab アセットが {PrefabAssetPath} に配置されていること。");

            var component = prefab.GetComponent<RuntimeDisplaySelector>();
            Assert.That(component, Is.Not.Null,
                "Req 2.1: Prefab ルートに RuntimeDisplaySelector MonoBehaviour がアタッチされていること。");
        }

        [UnityTest]
        public IEnumerator PrefabAsset_HoldsSerializedDefaults_PerRequirement10_WithoutInstantiate()
        {
            // Req 2.5: Prefab メタが Req 10 の 6 既定値を保持していることを直接観測する
            // (Instantiate を経由しない静的検証 ─ メタの確定をリグレッションとして固定する)。
            yield return null;

            var prefab = LoadPrefabAssetByReflection(PrefabAssetPath);
            Assume.That(prefab, Is.Not.Null,
                $"Prefab がロード可能であること: {PrefabAssetPath}");

            var facade = prefab.GetComponent<RuntimeDisplaySelector>();
            Assume.That(facade, Is.Not.Null,
                "Prefab ルートに RuntimeDisplaySelector がアタッチされていること。");

            // Req 10.1: InitialAssignments は空のリスト (要素 0)。
            Assert.That(facade.InitialAssignments, Is.Not.Null,
                "Req 10.1: Prefab メタの InitialAssignments プロパティは null ではない (空リストを返す)。");
            Assert.That(facade.InitialAssignments.Count, Is.EqualTo(0),
                "Req 10.1: Prefab メタは空 InitialAssignments を保持。");

            // Req 10.2: SenderNamingPolicy は Prefab メタ上で null。これは設計どおりで、
            // ファクトリ既定実装 (CreateSenderStore) が null を検出した時点で
            // SenderNamingPolicy.Default (DefaultPrefix = "RuntimeDisplaySelector_Display_")
            // にフォールバックする (package-foundation Req 8.2 と整合)。
            Assert.That(facade.SenderNamingPolicy, Is.Null,
                "Req 10.2: Prefab メタは SenderNamingPolicy null (Default フォールバック適用シーム)。");

            // Req 10.3: AssignmentFilePath は空文字列または null。
            Assert.That(string.IsNullOrEmpty(facade.AssignmentFilePath), Is.True,
                "Req 10.3: Prefab メタが空 AssignmentFilePath を保持。");

            // Req 10.4: AutoRestoreTiming = AfterStart。
            Assert.That(facade.AutoRestoreTiming, Is.EqualTo(AutoRestoreTiming.AfterStart),
                "Req 10.4: Prefab メタが AutoRestoreTiming = AfterStart を保持。");

            // Req 10.5: DuplicateBehavior = DestroyNewInstance。
            Assert.That(facade.DuplicateBehavior, Is.EqualTo(DuplicateInstanceBehavior.DestroyNewInstance),
                "Req 10.5: Prefab メタが DuplicateBehavior = DestroyNewInstance を保持。");

            // Req 10.6: PersistAcrossScenes = false。
            Assert.That(facade.PersistAcrossScenes, Is.False,
                "Req 10.6: Prefab メタが PersistAcrossScenes = false を保持。");
        }

        [UnityTest]
        public IEnumerator InstantiatedPrefab_HoldsAllInspectorDefaults_PerRequirement10()
        {
            // タスク 8.2 観測可能完了条件:
            // 「PlayMode テストで Prefab Instantiate 後、各プロパティが上記既定値を持つこと」を直接 pin する。
            Assume.That(RuntimeDisplaySelector.Current, Is.Null);

            var prefab = LoadPrefabAssetByReflection(PrefabAssetPath);
            Assume.That(prefab, Is.Not.Null,
                $"Prefab がロード可能であること: {PrefabAssetPath}");

            var instance = UnityEngine.Object.Instantiate(prefab);
            instance.name = nameof(InstantiatedPrefab_HoldsAllInspectorDefaults_PerRequirement10);

            // Awake は Instantiate で同期発火する。副作用安定化のため 1 フレーム待つ。
            yield return null;

            var facade = instance.GetComponent<RuntimeDisplaySelector>();
            Assert.That(facade, Is.Not.Null,
                "Instantiate 後の Prefab インスタンスに RuntimeDisplaySelector が存在すること。");

            // Req 10.1
            Assert.That(facade.InitialAssignments, Is.Not.Null,
                "Req 10.1: InitialAssignments プロパティは null ではない。");
            Assert.That(facade.InitialAssignments.Count, Is.EqualTo(0),
                "Req 10.1: Prefab Instantiate 後の InitialAssignments は要素 0 の空リスト。");

            // Req 10.2: Prefab メタは null、ファクトリ経路で Default が採用される設計。
            Assert.That(facade.SenderNamingPolicy, Is.Null,
                "Req 10.2: Prefab Instantiate 後の SenderNamingPolicy は null (= 既定 SenderNamingPolicy.Default 適用シーム)。");

            // Req 10.3
            Assert.That(string.IsNullOrEmpty(facade.AssignmentFilePath), Is.True,
                "Req 10.3: Prefab Instantiate 後の AssignmentFilePath は空文字列または null。");

            // Req 10.4
            Assert.That(facade.AutoRestoreTiming, Is.EqualTo(AutoRestoreTiming.AfterStart),
                "Req 10.4: Prefab Instantiate 後の AutoRestoreTiming = AfterStart。");

            // Req 10.5
            Assert.That(facade.DuplicateBehavior, Is.EqualTo(DuplicateInstanceBehavior.DestroyNewInstance),
                "Req 10.5: Prefab Instantiate 後の DuplicateBehavior = DestroyNewInstance。");

            // Req 10.6
            Assert.That(facade.PersistAcrossScenes, Is.False,
                "Req 10.6: Prefab Instantiate 後の PersistAcrossScenes = false。");

            // 後始末。
            UnityEngine.Object.DestroyImmediate(instance);
        }
    }
}
