using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Hidano.RuntimeDisplaySelector.Tests.Facade
{
    /// <summary>
    /// entry-point-facade tasks.md タスク 3.2 の観測可能な完了条件
    /// 「シーンロード直後の <c>Current</c> が 1 つの Facade を指し、Destroy 後に <c>null</c> に戻る」
    /// を含む Awake / OnDestroy 由来の <c>Current</c> ライフサイクル契約 (Req 4.2 / 4.3 / 4.4 / 12.5)
    /// を PlayMode で pin する。
    /// </summary>
    /// <remarks>
    /// EditMode では MonoBehaviour の <c>Awake</c> / <c>OnDestroy</c> ライフサイクルが
    /// AddComponent / DestroyImmediate に対して必ずしも発火しないため、ライフサイクル
    /// 由来の挙動はすべて本 fixture (PlayMode) で観測する。
    /// </remarks>
    [TestFixture]
    public sealed class RuntimeDisplaySelectorCurrentPlayModeTests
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
            // 残存 Facade を破棄し、Current を null にリセットする。
            var leftover = RuntimeDisplaySelector.Current;
            if (leftover != null)
            {
                UnityEngine.Object.DestroyImmediate(leftover.gameObject);
            }
        }

        [UnityTest]
        public IEnumerator Current_AfterAwakeInPlayMode_PointsToFacade_ThenNullAfterDestroy()
        {
            // 前提: 未配置時 `Current == null` (Req 4.2)。
            Assume.That(RuntimeDisplaySelector.Current, Is.Null);

            var go = new GameObject(nameof(Current_AfterAwakeInPlayMode_PointsToFacade_ThenNullAfterDestroy));
            var facade = go.AddComponent<RuntimeDisplaySelector>();

            // PlayMode では AddComponent 内で Awake が同期実行されるが、副作用安定化のため 1 フレーム待つ。
            yield return null;

            // Req 4.3: Current は配置直後の Facade を指す。
            Assert.That(RuntimeDisplaySelector.Current, Is.SameAs(facade),
                "Req 4.3: シーンロード直後 (= AddComponent 直後の PlayMode) で Current は唯一の Facade を指す。");

            // Destroy → 1 フレーム後に OnDestroy が走る。
            UnityEngine.Object.Destroy(go);
            yield return null;

            // Req 4.4 / 12.5: OnDestroy で Current == this のため null に戻る。
            Assert.That(RuntimeDisplaySelector.Current, Is.Null,
                "Req 4.4 / 12.5: Current == this の Facade が破棄された後は null に戻る。");
        }

        [UnityTest]
        public IEnumerator Current_WhenAlreadySet_DoesNotOverwriteOnSecondAwake()
        {
            // Req 4.3 後段: Current != null の状態で 2 つ目の Facade が Awake しても、
            // 既存の Current 値は維持される (多重配置の挙動制御は Req 5 / タスク 3.3 で追加)。
            Assume.That(RuntimeDisplaySelector.Current, Is.Null);

            var go1 = new GameObject("First");
            var first = go1.AddComponent<RuntimeDisplaySelector>();
            yield return null;
            Assume.That(RuntimeDisplaySelector.Current, Is.SameAs(first));

            var go2 = new GameObject("Second");
            // 注意: タスク 3.3 で多重配置検知が追加されると 2 つ目は Destroy または例外となる。
            // 本タスク (3.2) の段階では「Current の上書きが行われない」契約のみを直接検証する。
            go2.AddComponent<RuntimeDisplaySelector>();
            yield return null;

            Assert.That(RuntimeDisplaySelector.Current, Is.SameAs(first),
                "Req 4.3: Current は最初に Awake した Facade を指し続ける。");

            // 後始末
            UnityEngine.Object.DestroyImmediate(go2);
            UnityEngine.Object.DestroyImmediate(go1);
        }

        [UnityTest]
        public IEnumerator Current_WhenDestroyingNonCurrentInstance_LeavesCurrentUnchanged()
        {
            // Req 4.4 / 12.5: Current != this のときは Current を変更しない。
            Assume.That(RuntimeDisplaySelector.Current, Is.Null);

            var go1 = new GameObject("First");
            var first = go1.AddComponent<RuntimeDisplaySelector>();
            yield return null;
            Assume.That(RuntimeDisplaySelector.Current, Is.SameAs(first));

            var go2 = new GameObject("Second");
            go2.AddComponent<RuntimeDisplaySelector>();
            yield return null;
            Assume.That(RuntimeDisplaySelector.Current, Is.SameAs(first));

            // 2 つ目を破棄 → 1 つ目は維持されるため Current は変わらない。
            UnityEngine.Object.Destroy(go2);
            yield return null;

            Assert.That(RuntimeDisplaySelector.Current, Is.SameAs(first),
                "Req 4.4: Current != this の Facade を破棄しても Current は変更されない。");

            // 後始末
            UnityEngine.Object.DestroyImmediate(go1);
        }
    }
}
