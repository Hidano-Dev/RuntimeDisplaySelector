using System.Collections;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Hidano.RuntimeDisplaySelector.Tests.Facade
{
    /// <summary>
    /// entry-point-facade tasks.md タスク 3.4 (PersistAcrossScenes フラグと DontDestroyOnLoad の実装 / TDD)
    /// の観測可能な完了条件を pin する PlayMode テスト。
    /// </summary>
    /// <remarks>
    /// Req 14.1〜14.6 と整合。
    /// <list type="bullet">
    /// <item><description>Req 14.1: 既定値 false (Inspector / API)。</description></item>
    /// <item><description>Req 14.2: true のとき多重配置検知通過後に <c>DontDestroyOnLoad(gameObject)</c> が呼ばれる。</description></item>
    /// <item><description>Req 14.3: false のとき <c>DontDestroyOnLoad</c> は呼ばれない。</description></item>
    /// <item><description>Req 14.6: true で 新シーン側に同型 Facade が配置された場合、新 Facade に対して
    /// 多重配置検知 (Req 5) が起動し、既存 Facade が維持される。</description></item>
    /// </list>
    /// <para>
    /// <c>DontDestroyOnLoad(gameObject)</c> が呼ばれた GameObject は内部的に専用シーン
    /// "DontDestroyOnLoad" に移動するため、<c>gameObject.scene.name</c> を観測することで
    /// フラグ連動が動作したかを検証できる。
    /// </para>
    /// </remarks>
    [TestFixture]
    public sealed class RuntimeDisplaySelectorPersistAcrossScenesPlayModeTests
    {
        private const string DontDestroyOnLoadSceneName = "DontDestroyOnLoad";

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

        // ============================================================
        // Req 14.3: 既定 (PersistAcrossScenes == false) では DontDestroyOnLoad が呼ばれない。
        // ============================================================
        [UnityTest]
        public IEnumerator PersistAcrossScenes_False_DoesNotMoveGameObjectToDontDestroyOnLoadScene()
        {
            Assume.That(RuntimeDisplaySelector.Current, Is.Null);

            var go = new GameObject(nameof(PersistAcrossScenes_False_DoesNotMoveGameObjectToDontDestroyOnLoadScene));
            var facade = go.AddComponent<RuntimeDisplaySelector>();
            yield return null;

            Assume.That(facade.PersistAcrossScenes, Is.False,
                "前提: 既定値は false (Req 14.1 / 10.6)。");
            Assume.That(RuntimeDisplaySelector.Current, Is.SameAs(facade));

            // Req 14.3: false のとき GameObject は元のシーンに留まり "DontDestroyOnLoad" シーンには移動しない。
            Assert.That(go.scene.name, Is.Not.EqualTo(DontDestroyOnLoadSceneName),
                "Req 14.3: PersistAcrossScenes == false では DontDestroyOnLoad は呼ばれない。");

            UnityEngine.Object.DestroyImmediate(go);
        }

        // ============================================================
        // Req 14.2: PersistAcrossScenes == true のとき DontDestroyOnLoad(gameObject) が
        // Awake 内 (多重配置検知通過後) に呼ばれる。
        // ============================================================
        [UnityTest]
        public IEnumerator PersistAcrossScenes_True_MovesGameObjectToDontDestroyOnLoadScene()
        {
            Assume.That(RuntimeDisplaySelector.Current, Is.Null);

            // Awake 前に PersistAcrossScenes = true を設定するため inactive 状態で AddComponent。
            var go = new GameObject(nameof(PersistAcrossScenes_True_MovesGameObjectToDontDestroyOnLoadScene));
            go.SetActive(false);
            var facade = go.AddComponent<RuntimeDisplaySelector>();
            facade.PersistAcrossScenes = true;
            go.SetActive(true);
            yield return null;

            Assume.That(RuntimeDisplaySelector.Current, Is.SameAs(facade),
                "前提: 1 つ目の Facade が Current を取得していること。");

            // Req 14.2: GameObject は "DontDestroyOnLoad" シーンに移動している。
            Assert.That(go.scene.name, Is.EqualTo(DontDestroyOnLoadSceneName),
                "Req 14.2: PersistAcrossScenes == true で Awake 内に DontDestroyOnLoad(gameObject) が呼ばれる。");

            UnityEngine.Object.DestroyImmediate(go);
        }

        // ============================================================
        // Req 14.2 (タイミング): 多重配置で破棄される側 (DestroyNewInstance) では
        // DontDestroyOnLoad を呼ばない (Awake 早期 return より後の処理がスキップされる、Req 5.5 / 14.2 後段)。
        // ============================================================
        [UnityTest]
        public IEnumerator PersistAcrossScenes_True_OnDuplicateDestroyedSide_DoesNotCallDontDestroyOnLoad()
        {
            Assume.That(RuntimeDisplaySelector.Current, Is.Null);

            // 1 つ目: PersistAcrossScenes = false (元シーンに留まる)。
            var go1 = new GameObject("First");
            var first = go1.AddComponent<RuntimeDisplaySelector>();
            yield return null;
            Assume.That(RuntimeDisplaySelector.Current, Is.SameAs(first));
            Assume.That(go1.scene.name, Is.Not.EqualTo(DontDestroyOnLoadSceneName));

            // 2 つ目: PersistAcrossScenes = true で別 GameObject に配置。
            // 多重配置検知 (DestroyNewInstance 既定) によって新側は早期 return → DontDestroyOnLoad 未呼び出し。
            LogAssert.Expect(LogType.Warning, new Regex(".*多重配置.*"));

            var go2 = new GameObject("Second");
            go2.SetActive(false);
            var second = go2.AddComponent<RuntimeDisplaySelector>();
            second.PersistAcrossScenes = true;
            go2.SetActive(true);
            yield return null;

            // Req 5.3 / 5.5: 新側 GameObject は破棄される。
            Assert.That(go2 == null, Is.True,
                "Req 5.3: 多重配置検知の DestroyNewInstance 経路で新側 GameObject が破棄される。");

            // 既存 Current は維持され、元シーンに留まり続ける (PersistAcrossScenes == false のまま)。
            Assert.That(RuntimeDisplaySelector.Current, Is.SameAs(first),
                "Req 14.6: 既存 Facade が維持される。");
            Assert.That(go1.scene.name, Is.Not.EqualTo(DontDestroyOnLoadSceneName),
                "Req 14.3 / 14.6: 既存 first の PersistAcrossScenes は false のまま、シーンも変更されない。");

            UnityEngine.Object.DestroyImmediate(go1);
        }

        // ============================================================
        // Req 14.6: PersistAcrossScenes == true で先行 Facade が DontDestroyOnLoad 下に存在する状態で、
        // 新 Facade (新シーン側 を模擬) が Awake された場合、新 Facade 側に多重配置検知が起動する。
        // ============================================================
        [UnityTest]
        public IEnumerator PersistAcrossScenes_True_NewFacadeAfterPersisted_TriggersDuplicateDetection()
        {
            Assume.That(RuntimeDisplaySelector.Current, Is.Null);

            // 1 つ目: PersistAcrossScenes = true として配置。Awake で DontDestroyOnLoad 下に移動。
            var go1 = new GameObject("PersistedFirst");
            go1.SetActive(false);
            var first = go1.AddComponent<RuntimeDisplaySelector>();
            first.PersistAcrossScenes = true;
            go1.SetActive(true);
            yield return null;

            Assume.That(RuntimeDisplaySelector.Current, Is.SameAs(first));
            Assume.That(go1.scene.name, Is.EqualTo(DontDestroyOnLoadSceneName),
                "前提: first は DontDestroyOnLoad 下に移動済み。");

            // Req 14.6 / 5.3: 新 Facade (新シーン側を模擬) が Awake すると 多重配置検知 が新側に対して起動。
            LogAssert.Expect(LogType.Warning, new Regex(".*多重配置.*"));

            var go2 = new GameObject("NewSceneFacade");
            go2.AddComponent<RuntimeDisplaySelector>();
            yield return null;

            // Req 14.6: 新 Facade が破棄される側になり、既存 Facade が維持される。
            Assert.That(go2 == null, Is.True,
                "Req 14.6 / 5.3: 新シーン側 Facade が DestroyNewInstance によって破棄される。");
            Assert.That(RuntimeDisplaySelector.Current, Is.SameAs(first),
                "Req 14.6: 既存 (PersistAcrossScenes == true) Facade が Current を保持し続ける。");

            UnityEngine.Object.DestroyImmediate(go1);
        }

        // ============================================================
        // Req 14.6: ThrowException 構成の新 Facade に対しても 多重配置検知 が起動する。
        // ============================================================
        [UnityTest]
        public IEnumerator PersistAcrossScenes_True_NewFacadeWithThrowException_ThrowsAndKeepsExisting()
        {
            Assume.That(RuntimeDisplaySelector.Current, Is.Null);

            var go1 = new GameObject("PersistedFirst");
            go1.SetActive(false);
            var first = go1.AddComponent<RuntimeDisplaySelector>();
            first.PersistAcrossScenes = true;
            go1.SetActive(true);
            yield return null;

            Assume.That(go1.scene.name, Is.EqualTo(DontDestroyOnLoadSceneName));
            Assume.That(RuntimeDisplaySelector.Current, Is.SameAs(first));

            LogAssert.Expect(LogType.Exception, new Regex(".*InvalidOperationException.*多重配置.*"));

            var go2 = new GameObject("NewSceneFacadeThrowing");
            go2.SetActive(false);
            var second = go2.AddComponent<RuntimeDisplaySelector>();
            second.DuplicateBehavior = DuplicateInstanceBehavior.ThrowException;
            go2.SetActive(true);
            yield return null;

            // Req 14.6 / 5.4: ThrowException 経路でも 既存 Current は維持される。
            Assert.That(RuntimeDisplaySelector.Current, Is.SameAs(first),
                "Req 14.6 / 5.4: ThrowException 構成でも既存 (PersistAcrossScenes==true) Facade が維持される。");

            UnityEngine.Object.DestroyImmediate(go2);
            UnityEngine.Object.DestroyImmediate(go1);
        }
    }
}
