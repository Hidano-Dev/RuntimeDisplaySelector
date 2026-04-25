using System.Collections;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Hidano.RuntimeDisplaySelector.Tests.Facade
{
    /// <summary>
    /// entry-point-facade tasks.md タスク 3.3 (多重配置検知ロジックの実装 / TDD) の
    /// 観測可能な完了条件 を pin する PlayMode テスト。
    /// </summary>
    /// <remarks>
    /// Req 5.1 / 5.2 / 5.3 / 5.4 / 5.5 / 5.6 / 5.7 / 12.7 と整合。
    /// <c>DuplicateInstanceBehavior</c> 両値 (<see cref="DuplicateInstanceBehavior.DestroyNewInstance"/> /
    /// <see cref="DuplicateInstanceBehavior.ThrowException"/>) × 同一 / 別 GameObject の 2 軸
    /// 4 ケースをすべて検証し、期待通りに警告ログ または 例外ログ が生成されることを確認する。
    /// <para>
    /// 多重配置検知は <c>Awake</c> でのみ発火するため、本ケースはすべて PlayMode に配置する
    /// (EditMode の <c>AddComponent</c> は <c>Awake</c> ライフサイクルを必ずしも発火しない、Req 5.6)。
    /// 新側 (2 つ目) の <c>DuplicateBehavior</c> を <see cref="DuplicateInstanceBehavior.ThrowException"/>
    /// に事前設定する必要があるケースでは GameObject を一旦 inactive にして AddComponent し、
    /// <c>SerializeField</c> 値を設定してから active 化することで <c>Awake</c> 直前の値設定を保証する。
    /// </para>
    /// </remarks>
    [TestFixture]
    public sealed class RuntimeDisplaySelectorDuplicateInstancePlayModeTests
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
        // ケース 1/4: DestroyNewInstance × 別 GameObject
        // ============================================================
        [UnityTest]
        public IEnumerator DestroyNewInstance_OnDifferentGameObject_DestroysSecondAndKeepsFirstCurrent()
        {
            // Req 5.1 / 5.2 / 5.3: DuplicateBehavior == DestroyNewInstance のとき、
            // 別 GameObject 上の 2 つ目の Facade は Awake 内で Destroy(gameObject) を呼び、
            // LogWarning を 1 件出す。既存 Current は維持される。
            Assume.That(RuntimeDisplaySelector.Current, Is.Null);

            var go1 = new GameObject("First");
            var first = go1.AddComponent<RuntimeDisplaySelector>();
            yield return null;
            Assume.That(RuntimeDisplaySelector.Current, Is.SameAs(first),
                "前提: 1 つ目の Facade が Current を取得していること。");

            // Req 5.3: 警告ログ 1 件を期待。
            LogAssert.Expect(LogType.Warning, new Regex(".*多重配置.*"));

            var go2 = new GameObject("Second");
            // 既定値 DestroyNewInstance のまま使用。
            go2.AddComponent<RuntimeDisplaySelector>();
            yield return null;

            // Req 5.3: 新側 GameObject は Destroy(gameObject) によって破棄されている。
            Assert.That(go2 == null, Is.True,
                "Req 5.3: DestroyNewInstance 選択時は 新側 GameObject が Destroy(gameObject) で破棄される。");

            // Req 4.3 後段 / 5.3 後段: 既存 Current は維持される。
            Assert.That(RuntimeDisplaySelector.Current, Is.SameAs(first),
                "Req 5.3 後段: 既存 Current は多重配置検知後も first を指し続ける。");

            UnityEngine.Object.DestroyImmediate(go1);
        }

        // ============================================================
        // ケース 2/4: DestroyNewInstance × 同一 GameObject
        // ============================================================
        [UnityTest]
        public IEnumerator DestroyNewInstance_OnSameGameObject_DestroysGameObjectAndLogsWarning()
        {
            // Req 5.1 / 5.3: 同一 GameObject に 2 つ目の Facade を AddComponent すると、
            // 新側の Awake で多重配置を検知し、Destroy(gameObject) + LogWarning を実行する。
            // 同一 GO の場合は Destroy(gameObject) が既存 Current を巻き込んで破棄するため、
            // 結果として Current は最終的に null となる (OnDestroy で Current==this が null 化、Req 4.4)。
            Assume.That(RuntimeDisplaySelector.Current, Is.Null);

            var go = new GameObject("SameGo");
            var first = go.AddComponent<RuntimeDisplaySelector>();
            yield return null;
            Assume.That(RuntimeDisplaySelector.Current, Is.SameAs(first),
                "前提: 同一 GameObject 上の 1 つ目の Facade が Current。");

            // Req 5.3: 警告ログ 1 件を期待。
            LogAssert.Expect(LogType.Warning, new Regex(".*多重配置.*"));

            // 同一 GameObject に 2 つ目を追加。
            var second = go.AddComponent<RuntimeDisplaySelector>();
            // 同一 GameObject 上では新側 (second) の Awake が即座に発火し、Destroy(gameObject) が呼ばれる。
            yield return null;

            // Destroy(gameObject) によって go ごと破棄される (Req 5.3、新側経路)。
            Assert.That(go == null, Is.True,
                "Req 5.3: DestroyNewInstance + 同一 GameObject では Destroy(gameObject) で GameObject が破棄される。");

            // 既存 first も同じ GameObject 上にあったため OnDestroy が走り、Current==this の判定で null 化される (Req 4.4)。
            Assert.That(RuntimeDisplaySelector.Current, Is.Null,
                "Req 4.4 / 12.5: 既存 first も同一 GO 上のため OnDestroy で Current が null 化される。");
        }

        // ============================================================
        // ケース 3/4: ThrowException × 別 GameObject
        // ============================================================
        [UnityTest]
        public IEnumerator ThrowException_OnDifferentGameObject_ThrowsAndKeepsFirstCurrent()
        {
            // Req 5.1 / 5.2 / 5.4: DuplicateBehavior == ThrowException のとき、別 GameObject 上の
            // 2 つ目の Facade は Awake 内で InvalidOperationException を throw する。
            // Unity Engine が catch して LogException として記録するため LogAssert.Expect で観測する。
            Assume.That(RuntimeDisplaySelector.Current, Is.Null);

            var go1 = new GameObject("First");
            var first = go1.AddComponent<RuntimeDisplaySelector>();
            yield return null;
            Assume.That(RuntimeDisplaySelector.Current, Is.SameAs(first));

            // Req 5.4: Awake 内で投げられた例外は Unity engine が catch して LogException 出力する。
            LogAssert.Expect(LogType.Exception, new Regex(".*InvalidOperationException.*多重配置.*"));

            // 新側を inactive な状態で AddComponent し、SerializeField を ThrowException に設定後、
            // SetActive(true) で Awake を発火させる。
            var go2 = new GameObject("Second");
            go2.SetActive(false);
            var second = go2.AddComponent<RuntimeDisplaySelector>();
            second.DuplicateBehavior = DuplicateInstanceBehavior.ThrowException;
            go2.SetActive(true);
            yield return null;

            // Req 4.3 後段: 例外側は Current を変更しない。既存 Current は維持される。
            Assert.That(RuntimeDisplaySelector.Current, Is.SameAs(first),
                "Req 5.4 / 4.3: ThrowException 経路でも既存 Current は維持される。");

            // 例外が投げられても GameObject は自動破棄されない (Awake throw 時は Unity engine の挙動)。
            // クリーンアップは TearDown または明示 DestroyImmediate に委ねる。
            UnityEngine.Object.DestroyImmediate(go2);
            UnityEngine.Object.DestroyImmediate(go1);
        }

        // ============================================================
        // ケース 4/4: ThrowException × 同一 GameObject
        // ============================================================
        [UnityTest]
        public IEnumerator ThrowException_OnSameGameObject_ThrowsAndKeepsFirstCurrent()
        {
            // Req 5.1 / 5.4: 同一 GameObject に 2 つ目の Facade を ThrowException 設定で追加した場合、
            // 新側の Awake は InvalidOperationException を throw する。Unity engine の catch によって
            // LogException が記録され、既存 Current は維持される (例外側は Current を変更しない)。
            Assume.That(RuntimeDisplaySelector.Current, Is.Null);

            // 1 つ目を配置。
            var go = new GameObject("SameGo");
            var first = go.AddComponent<RuntimeDisplaySelector>();
            yield return null;
            Assume.That(RuntimeDisplaySelector.Current, Is.SameAs(first));

            // 同一 GameObject に対して 2 つ目の AddComponent を inactive 状態で行うため、いったん go を inactive 化。
            // SetActive(false) は OnDisable のみ発火し、Current は変更されない。
            go.SetActive(false);
            var second = go.AddComponent<RuntimeDisplaySelector>();
            second.DuplicateBehavior = DuplicateInstanceBehavior.ThrowException;

            LogAssert.Expect(LogType.Exception, new Regex(".*InvalidOperationException.*多重配置.*"));

            // 再度 active 化することで 2 つ目の Awake が発火し、throw が走る。
            // 既存 first の Awake は再呼び出しされない (Awake はコンポーネント生涯に 1 度のみ、Req 5.6)。
            go.SetActive(true);
            yield return null;

            Assert.That(RuntimeDisplaySelector.Current, Is.SameAs(first),
                "Req 5.4 / 4.3: ThrowException + 同一 GameObject でも既存 Current は維持される。");

            UnityEngine.Object.DestroyImmediate(go);
        }

        // ============================================================
        // 補助テスト: IsDiscardedAsDuplicate フラグ (Req 5.5 / 12.7)
        // ============================================================
        [UnityTest]
        public IEnumerator IsDiscardedAsDuplicate_IsTrue_OnThrowExceptionPath()
        {
            // Req 5.5 / 12.7 / タスク 3.3 「フラグのみテスト」: 多重配置で破棄/例外側になった Facade は
            // IsDiscardedAsDuplicate == true を保持し、後続タスク 7.x で Dispose チェーンをスキップする
            // 判定材料となる。ThrowException 経路では throw 直前にフラグがセットされる。
            Assume.That(RuntimeDisplaySelector.Current, Is.Null);

            var go1 = new GameObject("First");
            var first = go1.AddComponent<RuntimeDisplaySelector>();
            yield return null;
            Assume.That(RuntimeDisplaySelector.Current, Is.SameAs(first));

            // Throw 経路: フラグがセットされた直後に Awake 内で例外が走る。
            // フラグが true となった状態で 2 つ目の Facade 参照を保持できるよう SetActive 制御を使う。
            LogAssert.Expect(LogType.Exception, new Regex(".*InvalidOperationException.*多重配置.*"));

            var go2 = new GameObject("Second");
            go2.SetActive(false);
            var second = go2.AddComponent<RuntimeDisplaySelector>();
            second.DuplicateBehavior = DuplicateInstanceBehavior.ThrowException;
            go2.SetActive(true);
            yield return null;

            // Awake が throw した後でも、Component インスタンスは残存しているためフラグを観測可能。
            Assert.That(second.IsDiscardedAsDuplicate, Is.True,
                "Req 5.5 / 12.7: ThrowException 経路で破棄判定された側は IsDiscardedAsDuplicate==true。");

            // 既存 first はフラグ false (本インスタンスは Current を取得した側)。
            Assert.That(first.IsDiscardedAsDuplicate, Is.False,
                "Req 4.3: Current を取得した側は IsDiscardedAsDuplicate==false。");

            UnityEngine.Object.DestroyImmediate(go2);
            UnityEngine.Object.DestroyImmediate(go1);
        }
    }
}
