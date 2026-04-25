using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Hidano.RuntimeDisplaySelector.Tests.Facade
{
    /// <summary>
    /// entry-point-facade tasks.md タスク 7.2
    /// 「<c>OnDisable</c> で Dispose しない契約の固定 (TDD)」(Req 12.6 / D-15) の
    /// 観測可能な完了条件 (一時無効化 → 再有効化のシナリオで下位層が維持されている) を
    /// PlayMode で pin する。
    /// </summary>
    /// <remarks>
    /// EditMode 側 (<see cref="RuntimeDisplaySelectorOnDisableNoDisposeTests"/>) は
    /// 4 下位層モックに対する Dispose 呼び出しの非発生を観測する。本 PlayMode テストは
    /// Unity ライフサイクル経路 (<c>SetActive(false)</c> / <c>SetActive(true)</c> や
    /// <c>enabled = false</c> / <c>enabled = true</c>) で <c>OnDisable</c> が実際に発火した場合でも、
    /// 4 下位層アクセサが維持されたままになることを観測する (Req 12.6 / D-15)。
    /// <para>
    /// 既定の Awake 経路 (実具象の構築) では Win32 / Spout API が呼ばれ得るが、
    /// 本テストはアクセサ参照の同一性のみを観測するため、下位層の内部状態には依存しない
    /// (タスク 4.4 既存 PlayMode テストと同方針)。
    /// </para>
    /// </remarks>
    [TestFixture]
    public sealed class RuntimeDisplaySelectorOnDisableNoDisposePlayModeTests
    {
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
        // Req 12.6: enabled = false → enabled = true で OnDisable / OnEnable が走っても
        // 4 下位層アクセサ参照が維持されている (Dispose / 作り直しが行われていない)。
        // ============================================================
        [UnityTest]
        public IEnumerator Disable_ThenEnable_PreservesDownstreamReferences()
        {
            Assume.That(RuntimeDisplaySelector.Current, Is.Null);

            var go = new GameObject(nameof(Disable_ThenEnable_PreservesDownstreamReferences));
            var facade = go.AddComponent<RuntimeDisplaySelector>();
            yield return null;

            // Awake で 4 下位層が構築される (Req 3.1〜3.4)。
            var infoBefore = facade.DisplayInfoProvider;
            var storeBefore = facade.SenderStore;
            var assignerBefore = facade.Assigner;
            var persistBefore = facade.AssignmentStore;

            Assume.That(infoBefore, Is.Not.Null,
                "前提: Awake で DisplayInfoProvider が構築されている。");
            Assume.That(storeBefore, Is.Not.Null,
                "前提: Awake で SenderStore が構築されている。");
            Assume.That(assignerBefore, Is.Not.Null,
                "前提: Awake で Assigner が構築されている。");
            Assume.That(persistBefore, Is.Not.Null,
                "前提: Awake で AssignmentStore が構築されている。");
            Assume.That(RuntimeDisplaySelector.Current, Is.SameAs(facade));

            // 一時無効化: enabled = false で OnDisable が発火する (GameObject は active のまま)。
            facade.enabled = false;
            yield return null;

            // Req 12.6: OnDisable で 4 下位層アクセサ参照は維持される (null 化 / 差し替えされない)。
            Assert.That(facade.DisplayInfoProvider, Is.SameAs(infoBefore),
                "Req 12.6: OnDisable で DisplayInfoProvider 参照が維持される。");
            Assert.That(facade.SenderStore, Is.SameAs(storeBefore),
                "Req 12.6: OnDisable で SenderStore 参照が維持される。");
            Assert.That(facade.Assigner, Is.SameAs(assignerBefore),
                "Req 12.6: OnDisable で Assigner 参照が維持される。");
            Assert.That(facade.AssignmentStore, Is.SameAs(persistBefore),
                "Req 12.6: OnDisable で AssignmentStore 参照が維持される。");

            // 再有効化: enabled = true で OnEnable が発火する。Awake は再呼び出しされない (Awake は生涯 1 度のみ)。
            facade.enabled = true;
            yield return null;

            // Req 12.6 の意図 (「再有効化コストが高いセンダーを破棄しない」) を確認:
            // 再有効化後も 4 下位層が同じインスタンスのまま動作する。
            Assert.That(facade.DisplayInfoProvider, Is.SameAs(infoBefore),
                "Req 12.6: enabled=true 再有効化後も DisplayInfoProvider 参照は同じインスタンス。");
            Assert.That(facade.SenderStore, Is.SameAs(storeBefore),
                "Req 12.6 / D-15: 再有効化後も SenderStore 参照は同じ (センダー破棄 → 再生成のコストが発生しない)。");
            Assert.That(facade.Assigner, Is.SameAs(assignerBefore),
                "Req 12.6: 再有効化後も Assigner 参照は同じインスタンス。");
            Assert.That(facade.AssignmentStore, Is.SameAs(persistBefore),
                "Req 12.6: 再有効化後も AssignmentStore 参照は同じインスタンス。");

            // Current も維持されている (Awake で設定された参照のまま)。
            Assert.That(RuntimeDisplaySelector.Current, Is.SameAs(facade),
                "Req 12.6 補助: enabled の toggle で Current は変更されない (Awake / OnDestroy のみが Current を制御する)。");

            UnityEngine.Object.DestroyImmediate(go);
        }

        // ============================================================
        // Req 12.6: GameObject.SetActive(false) / SetActive(true) でも同様に下位層が維持される。
        // SetActive(false) は OnDisable を発火させ、SetActive(true) は OnEnable を発火させるが、
        // 既に Awake は完了しているため再構築は走らない。
        // ============================================================
        [UnityTest]
        public IEnumerator GameObjectSetActiveFalseThenTrue_PreservesDownstreamReferences()
        {
            Assume.That(RuntimeDisplaySelector.Current, Is.Null);

            var go = new GameObject(nameof(GameObjectSetActiveFalseThenTrue_PreservesDownstreamReferences));
            var facade = go.AddComponent<RuntimeDisplaySelector>();
            yield return null;

            var infoBefore = facade.DisplayInfoProvider;
            var storeBefore = facade.SenderStore;
            var assignerBefore = facade.Assigner;
            var persistBefore = facade.AssignmentStore;

            Assume.That(infoBefore, Is.Not.Null);
            Assume.That(storeBefore, Is.Not.Null);
            Assume.That(assignerBefore, Is.Not.Null);
            Assume.That(persistBefore, Is.Not.Null);

            go.SetActive(false);
            yield return null;

            Assert.That(facade.DisplayInfoProvider, Is.SameAs(infoBefore),
                "Req 12.6: SetActive(false) → OnDisable 発火後も DisplayInfoProvider が維持される。");
            Assert.That(facade.SenderStore, Is.SameAs(storeBefore),
                "Req 12.6: SetActive(false) → OnDisable 発火後も SenderStore が維持される。");
            Assert.That(facade.Assigner, Is.SameAs(assignerBefore),
                "Req 12.6: SetActive(false) → OnDisable 発火後も Assigner が維持される。");
            Assert.That(facade.AssignmentStore, Is.SameAs(persistBefore),
                "Req 12.6: SetActive(false) → OnDisable 発火後も AssignmentStore が維持される。");

            go.SetActive(true);
            yield return null;

            Assert.That(facade.DisplayInfoProvider, Is.SameAs(infoBefore),
                "Req 12.6: SetActive(true) → OnEnable 発火後も DisplayInfoProvider が同じインスタンス。");
            Assert.That(facade.SenderStore, Is.SameAs(storeBefore),
                "Req 12.6 / D-15: SetActive(true) 後も SenderStore が同じインスタンス。");
            Assert.That(facade.Assigner, Is.SameAs(assignerBefore),
                "Req 12.6: SetActive(true) 後も Assigner が同じインスタンス。");
            Assert.That(facade.AssignmentStore, Is.SameAs(persistBefore),
                "Req 12.6: SetActive(true) 後も AssignmentStore が同じインスタンス。");

            UnityEngine.Object.DestroyImmediate(go);
        }
    }
}
