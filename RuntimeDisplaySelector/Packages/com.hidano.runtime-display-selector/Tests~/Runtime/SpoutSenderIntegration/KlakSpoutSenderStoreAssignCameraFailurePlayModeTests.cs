using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using Hidano.RuntimeDisplaySelector.Internal;
using Hidano.RuntimeDisplaySelector.SpoutSenderIntegration.Tests.Support;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Hidano.RuntimeDisplaySelector.SpoutSenderIntegration.Tests
{
    /// <summary>
    /// タスク 6.3 で追加された <see cref="KlakSpoutSenderStore.AssignCamera(int, string, UnityEngine.Camera)"/>
    /// の Camera モード生成失敗時 fail-fast 経路の仕様検証群 (Req 3.8 / 3.9 / 12.4 / 12.5)。
    /// <para>
    /// 本ファイルは以下の契約を固定する:
    /// </para>
    /// <list type="bullet">
    ///   <item>(a) 内部生成 GameObject が巻き戻し破棄される (Hierarchy / DontDestroyOnLoad に残留しない)。</item>
    ///   <item>(b) <c>KlakSpoutSenderStore._slots</c> に当該 displayIndex のエントリが残らない。</item>
    ///   <item>(c) <see cref="SpoutSenderCreationException"/> がスローされ、
    ///     <see cref="Exception.InnerException"/> に原因 (KlakSpout 由来 / フェイク注入) が格納される (Req 12.5)。
    ///   </item>
    ///   <item>(d) <see cref="Debug.LogError(object)"/> がちょうど 1 回だけ発生する (二重ログ防止、Req 3.9)。</item>
    /// </list>
    /// </summary>
    /// <remarks>
    /// <para>
    /// 失敗注入は <see cref="KlakSpoutSenderStore"/> の <c>internal</c> シーム
    /// (<see cref="Func{Int32, KlakSpoutSenderHost}"/> 受け取りコンストラクタ) を介して行う。
    /// 公開 API には <c>KlakSpoutSenderHost</c> が現れないため抽象境界 (Req 2.1) を維持する。
    /// </para>
    /// <para>
    /// シナリオ A (factory が直接例外を投げる): KlakSpout 内部例外を意図的に再現したパス。
    /// 内部 GameObject は生成されないため (a) は自明だが、(b) (c) (d) を検証する。
    /// </para>
    /// <para>
    /// シナリオ B (factory は GameObject を生成するが Sender が null): 生成は成功したが
    /// 初期化中に失敗した状況をシミュレートする。<see cref="SpoutSenderSlot.ApplyCamera"/> が
    /// <see cref="InvalidOperationException"/> を投げるため、ストアは host を巻き戻し破棄する
    /// 必要がある。(a) (b) (c) (d) の全てを検証する。
    /// </para>
    /// </remarks>
    public sealed class KlakSpoutSenderStoreAssignCameraFailurePlayModeTests
    {
        private readonly List<KlakSpoutSenderStore> _storesToCleanup = new List<KlakSpoutSenderStore>();
        private readonly List<GameObject> _gameObjectsToCleanup = new List<GameObject>();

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

            foreach (var go in _gameObjectsToCleanup)
            {
                if (go != null)
                {
                    UnityEngine.Object.Destroy(go);
                }
            }
            _gameObjectsToCleanup.Clear();

            yield return null;
        }

        // =================================================================
        // Scenario A: host factory が直接例外を投げる
        // =================================================================

        [UnityTest]
        public IEnumerator AssignCamera_HostFactoryThrows_ThrowsSpoutSenderCreationException_WithInnerException()
        {
            const int displayIndex = 0;
            var policy = new RecordingSenderNamingPolicy();
            var simulatedInner = new InvalidOperationException("simulated KlakSpout failure (factory throws)");
            Func<int, KlakSpoutSenderHost> failingFactory = _ => throw simulatedInner;

            var store = new KlakSpoutSenderStore(policy, failingFactory);
            _storesToCleanup.Add(store);
            ISpoutSenderStore api = store;
            var camera = CreateTrackedCamera("Task6_3_FactoryThrows_Inner");

            var senderName = policy.Resolve(displayIndex);

            // 失敗時に Debug.LogError が 1 回だけ発生することを別テストで count するが、
            // 本テスト実行中の LogError を Test Runner に飲み込ませるため期待登録しておく。
            LogAssert.Expect(LogType.Error,
                new Regex(Regex.Escape("Failed to create Spout sender for display index " + displayIndex)));

            SpoutSenderCreationException caught = null;
            try
            {
                api.AssignCamera(displayIndex, senderName, camera);
            }
            catch (SpoutSenderCreationException ex)
            {
                caught = ex;
            }

            Assert.That(caught, Is.Not.Null,
                "AssignCamera must throw SpoutSenderCreationException when host creation fails (Req 3.8 / 12.4).");
            Assert.That(caught.InnerException, Is.SameAs(simulatedInner),
                "InnerException must reference the original failure cause (Req 12.5).");
            Assert.That(caught.Message, Does.Contain("display index " + displayIndex),
                "Exception Message must include the displayIndex for diagnostics (Req 12.5).");
            Assert.That(caught.Message, Does.Contain(senderName),
                "Exception Message must include the resolved sender name for diagnostics (Req 12.5).");

            yield return null;
        }

        [UnityTest]
        public IEnumerator AssignCamera_HostFactoryThrows_DoesNotRegisterSlot()
        {
            const int displayIndex = 1;
            var policy = new RecordingSenderNamingPolicy();
            var simulatedInner = new InvalidOperationException("simulated KlakSpout failure (no slot)");
            Func<int, KlakSpoutSenderHost> failingFactory = _ => throw simulatedInner;

            var store = new KlakSpoutSenderStore(policy, failingFactory);
            _storesToCleanup.Add(store);
            ISpoutSenderStore api = store;
            var camera = CreateTrackedCamera("Task6_3_FactoryThrows_NoSlot");

            LogAssert.Expect(LogType.Error,
                new Regex(Regex.Escape("Failed to create Spout sender for display index " + displayIndex)));

            Assert.Throws<SpoutSenderCreationException>(
                () => api.AssignCamera(displayIndex, policy.Resolve(displayIndex), camera));

            Assert.That(SlotsContains(store, displayIndex), Is.False,
                "Failed AssignCamera must not register a slot in the internal _slots dictionary (task 6.3 (b)).");

            yield return null;
        }

        [UnityTest]
        public IEnumerator AssignCamera_HostFactoryThrows_LogsErrorExactlyOnce()
        {
            const int displayIndex = 2;
            var policy = new RecordingSenderNamingPolicy();
            var simulatedInner = new InvalidOperationException("simulated KlakSpout failure (single log)");
            Func<int, KlakSpoutSenderHost> failingFactory = _ => throw simulatedInner;

            var store = new KlakSpoutSenderStore(policy, failingFactory);
            _storesToCleanup.Add(store);
            ISpoutSenderStore api = store;
            var camera = CreateTrackedCamera("Task6_3_FactoryThrows_LogOnce");

            // 期待される LogError をアクション前に登録する (Test Runner が
            // 「未処理の Error ログ」として失敗扱いするのを防ぐため)。
            LogAssert.Expect(LogType.Error,
                new Regex(Regex.Escape("Failed to create Spout sender for display index " + displayIndex)));

            using (var logScope = new LogScope())
            {
                Assert.Throws<SpoutSenderCreationException>(
                    () => api.AssignCamera(displayIndex, policy.Resolve(displayIndex), camera));

                yield return null;

                Assert.That(logScope.Errors.Count, Is.EqualTo(1),
                    "Debug.LogError must be called exactly once on Camera mode creation failure (no double logging, Req 3.9 / task 6.3 (d)).");

                var errorEntry = logScope.Errors[0];
                Assert.That(errorEntry.Message, Does.Contain("display index " + displayIndex),
                    "LogError message must include the displayIndex for problem isolation (Req 3.9).");
            }
        }

        // =================================================================
        // Scenario B: host は生成されるが Sender が null (ApplyCamera で失敗)
        // =================================================================

        [UnityTest]
        public IEnumerator AssignCamera_HostMissingSender_DestroysGameObject_AndPropagatesAsCreationException()
        {
            const int displayIndex = 3;
            var expectedGameObjectName = "RuntimeDisplaySelector.SpoutSender[" + displayIndex + "]";
            var policy = new RecordingSenderNamingPolicy();

            // factory が GameObject を持つ host を生成し、リフレクションで Sender 参照を null にする。
            // ApplyCamera は Sender == null を検出して InvalidOperationException を投げる契約
            // (SpoutSenderSlot.ApplyCamera, design.md SpoutSenderSlot)。
            Func<int, KlakSpoutSenderHost> brokenHostFactory = idx =>
            {
                var host = new KlakSpoutSenderHost(idx);
                var senderField = typeof(KlakSpoutSenderHost).GetField(
                    "_sender",
                    BindingFlags.NonPublic | BindingFlags.Instance);
                Assume.That(senderField, Is.Not.Null,
                    "KlakSpoutSenderHost._sender field must exist for the failure injection test seam.");
                senderField.SetValue(host, null);
                return host;
            };

            var store = new KlakSpoutSenderStore(policy, brokenHostFactory);
            _storesToCleanup.Add(store);
            ISpoutSenderStore api = store;
            var camera = CreateTrackedCamera("Task6_3_BrokenHost_TestCamera");

            // 期待ログを先に登録 (Test Runner に LogError を許容させる)。
            LogAssert.Expect(LogType.Error,
                new Regex(Regex.Escape("Failed to create Spout sender for display index " + displayIndex)));

            using (var logScope = new LogScope())
            {
                SpoutSenderCreationException caught = null;
                try
                {
                    api.AssignCamera(displayIndex, policy.Resolve(displayIndex), camera);
                }
                catch (SpoutSenderCreationException ex)
                {
                    caught = ex;
                }

                // Object.Destroy は遅延適用なので、巻き戻しの観測には次フレーム待機が必要。
                yield return null;

                // (c) SpoutSenderCreationException + InnerException
                Assert.That(caught, Is.Not.Null,
                    "AssignCamera must throw SpoutSenderCreationException when SpoutSenderSlot.ApplyCamera fails (Req 3.8 / 12.4).");
                Assert.That(caught.InnerException, Is.Not.Null,
                    "InnerException must capture the underlying failure (Req 12.5).");
                Assert.That(caught.InnerException, Is.InstanceOf<InvalidOperationException>(),
                    "Inner cause must be the InvalidOperationException raised by SpoutSenderSlot.ApplyCamera when Sender is null.");

                // (b) _slots に残らない
                Assert.That(SlotsContains(store, displayIndex), Is.False,
                    "Failed AssignCamera must not register a slot in _slots (task 6.3 (b)).");

                // (a) GameObject 巻き戻し破棄 — 期待される命名の GameObject が DontDestroyOnLoad / 全シーンに残留しない
                AssertNoLingeringInternalGameObject(expectedGameObjectName);

                // (d) Debug.LogError が 1 回のみ
                Assert.That(logScope.Errors.Count, Is.EqualTo(1),
                    "Debug.LogError must be called exactly once even when ApplyCamera throws after host creation (no double logging, Req 3.9 / task 6.3 (d)).");
            }
        }

        // =================================================================
        // 失敗→再アサイン: 既存スロットが残っていないこと (Req 5.2 / 6.3 (b))
        // =================================================================

        [UnityTest]
        public IEnumerator AssignCamera_AfterFailure_NextSuccessfulAssignReplacesCleanly()
        {
            const int displayIndex = 4;
            var policy = new RecordingSenderNamingPolicy();
            var firstFactoryThrows = true;

            Func<int, KlakSpoutSenderHost> conditionalFactory = idx =>
            {
                if (firstFactoryThrows)
                {
                    throw new InvalidOperationException("simulated first-call failure");
                }
                return new KlakSpoutSenderHost(idx);
            };

            var store = new KlakSpoutSenderStore(policy, conditionalFactory);
            _storesToCleanup.Add(store);
            ISpoutSenderStore api = store;
            var camera = CreateTrackedCamera("Task6_3_FailThenSucceed_TestCamera");

            // 1 回目: 失敗
            LogAssert.Expect(LogType.Error,
                new Regex(Regex.Escape("Failed to create Spout sender for display index " + displayIndex)));

            Assert.Throws<SpoutSenderCreationException>(
                () => api.AssignCamera(displayIndex, policy.Resolve(displayIndex), camera));

            Assert.That(SlotsContains(store, displayIndex), Is.False,
                "After a failed AssignCamera, the displayIndex must not be registered in _slots (task 6.3 (b)).");

            // 2 回目: 成功
            firstFactoryThrows = false;
            api.AssignCamera(displayIndex, policy.Resolve(displayIndex), camera);
            yield return null;

            Assert.That(SlotsContains(store, displayIndex), Is.True,
                "Subsequent successful AssignCamera must register the slot in _slots (Req 5.1 / 5.2).");

            // 8.2 未実装段階では Dispose が GO を破棄しないため、本テスト固有の
            // 成功スロットを明示的に解放して DontDestroyOnLoad の残留を防ぐ。
            DestroySlotHostForCleanup(store, displayIndex);
            yield return null;
        }

        // =================================================================
        // Helpers
        // =================================================================

        private Camera CreateTrackedCamera(string name)
        {
            var go = new GameObject(name);
            var camera = go.AddComponent<Camera>();
            _gameObjectsToCleanup.Add(go);
            return camera;
        }

        private static bool SlotsContains(KlakSpoutSenderStore store, int displayIndex)
        {
            var slotsField = typeof(KlakSpoutSenderStore).GetField(
                "_slots",
                BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.That(slotsField, Is.Not.Null,
                "KlakSpoutSenderStore must hold an internal '_slots' dictionary (design.md KlakSpoutSenderStore).");
            var slotsValue = slotsField.GetValue(store) as System.Collections.IDictionary;
            Assert.That(slotsValue, Is.Not.Null,
                "KlakSpoutSenderStore._slots must be a Dictionary<int, SpoutSenderSlot> (design.md).");
            return slotsValue.Contains(displayIndex);
        }

        /// <summary>
        /// 8.2 未実装段階のテストクリーンアップ用ヘルパ。
        /// 指定 <paramref name="displayIndex"/> に登録された <c>SpoutSenderSlot</c> の
        /// <c>Release</c> をリフレクション経由で呼び出し、内部管理 GameObject を破棄する。
        /// </summary>
        private static void DestroySlotHostForCleanup(KlakSpoutSenderStore store, int displayIndex)
        {
            var slotsField = typeof(KlakSpoutSenderStore).GetField(
                "_slots",
                BindingFlags.NonPublic | BindingFlags.Instance);
            if (slotsField == null) return;
            var slotsValue = slotsField.GetValue(store) as System.Collections.IDictionary;
            if (slotsValue == null) return;
            if (!slotsValue.Contains(displayIndex)) return;

            var slot = slotsValue[displayIndex];
            if (slot == null) return;

            var releaseMethod = slot.GetType().GetMethod(
                "Release",
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance,
                binder: null,
                types: Type.EmptyTypes,
                modifiers: null);
            if (releaseMethod != null)
            {
                try { releaseMethod.Invoke(slot, parameters: null); } catch { /* swallow */ }
            }
            slotsValue.Remove(displayIndex);
        }

        /// <summary>
        /// 期待される命名規則
        /// (<c>"RuntimeDisplaySelector.SpoutSender[{displayIndex}]"</c>) を持つ
        /// 内部管理 GameObject が巻き戻し破棄され、Hierarchy / DontDestroyOnLoad 双方に
        /// 残留していないことをアサートする (タスク 6.3 (a))。
        /// </summary>
        private static void AssertNoLingeringInternalGameObject(string expectedName)
        {
            // Resources.FindObjectsOfTypeAll は DontDestroyOnLoad シーンを含む全シーンを走査する。
            var allGameObjects = Resources.FindObjectsOfTypeAll<GameObject>();
            foreach (var go in allGameObjects)
            {
                if (go == null) continue;
                if (!go.scene.IsValid()) continue; // Prefab/Asset は除外
                if (go.name == expectedName)
                {
                    Assert.Fail(
                        "Internal management GameObject '" + expectedName +
                        "' must be rolled back / destroyed after AssignCamera failure (task 6.3 (a)). Found in scene: '" +
                        go.scene.name + "'.");
                }
            }
        }
    }
}
