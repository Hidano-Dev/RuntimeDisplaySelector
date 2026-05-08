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
    /// タスク 7.2 で追加された
    /// <see cref="KlakSpoutSenderStore.AssignRenderTexture(int, string, UnityEngine.RenderTexture)"/>
    /// の Texture モード生成失敗時 fail-fast 経路の仕様検証群
    /// (Req 4.9 / 4.10 / 12.4 / 12.5)。
    /// <para>
    /// 本ファイルは Camera 版 (タスク 6.3) と同等の契約を Texture モードでも固定する:
    /// </para>
    /// <list type="bullet">
    ///   <item>(a) 内部生成 GameObject が巻き戻し破棄される (Hierarchy / DontDestroyOnLoad に残留しない)。</item>
    ///   <item>(b) <c>KlakSpoutSenderStore._slots</c> に当該 displayIndex のエントリが残らない。</item>
    ///   <item>(c) <see cref="SpoutSenderCreationException"/> がスローされ、
    ///     <see cref="Exception.InnerException"/> に原因 (フェイク注入由来) が格納される (Req 12.5)。
    ///   </item>
    ///   <item>(d) <see cref="Debug.LogError(object)"/> がちょうど 1 回だけ発生する (二重ログ防止、Req 4.10)。</item>
    /// </list>
    /// </summary>
    /// <remarks>
    /// <para>
    /// 失敗注入は <see cref="KlakSpoutSenderStore"/> の <c>internal</c> シーム
    /// (<see cref="Func{Int32, KlakSpoutSenderHost}"/> 受け取りコンストラクタ) を介して行う。
    /// 公開 API には <c>KlakSpoutSenderHost</c> が現れないため抽象境界 (Req 2.1) を維持する。
    /// </para>
    /// </remarks>
    public sealed class KlakSpoutSenderStoreAssignRenderTextureFailurePlayModeTests
    {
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
        // Scenario A: host factory が直接例外を投げる
        // =================================================================

        [UnityTest]
        public IEnumerator AssignRenderTexture_HostFactoryThrows_ThrowsSpoutSenderCreationException_WithInnerException()
        {
            const int displayIndex = 0;
            var policy = new RecordingSenderNamingPolicy();
            var simulatedInner = new InvalidOperationException("simulated KlakSpout failure (factory throws)");
            Func<int, KlakSpoutSenderHost> failingFactory = _ => throw simulatedInner;

            var store = new KlakSpoutSenderStore(policy, failingFactory);
            _storesToCleanup.Add(store);
            ISpoutSenderStore api = store;
            var rt = CreateTrackedRenderTexture("Task7_2_FactoryThrows_Inner");

            var senderName = policy.Resolve(displayIndex);

            LogAssert.Expect(LogType.Error,
                new Regex(Regex.Escape("Failed to create Spout sender for display index " + displayIndex)));

            SpoutSenderCreationException caught = null;
            try
            {
                api.AssignRenderTexture(displayIndex, senderName, rt);
            }
            catch (SpoutSenderCreationException ex)
            {
                caught = ex;
            }

            Assert.That(caught, Is.Not.Null,
                "AssignRenderTexture must throw SpoutSenderCreationException when host creation fails (Req 4.9 / 12.4).");
            Assert.That(caught.InnerException, Is.SameAs(simulatedInner),
                "InnerException must reference the original failure cause (Req 12.5).");
            Assert.That(caught.Message, Does.Contain("display index " + displayIndex),
                "Exception Message must include the displayIndex for diagnostics (Req 12.5).");
            Assert.That(caught.Message, Does.Contain(senderName),
                "Exception Message must include the resolved sender name for diagnostics (Req 12.5).");

            yield return null;
        }

        [UnityTest]
        public IEnumerator AssignRenderTexture_HostFactoryThrows_DoesNotRegisterSlot()
        {
            const int displayIndex = 1;
            var policy = new RecordingSenderNamingPolicy();
            var simulatedInner = new InvalidOperationException("simulated KlakSpout failure (no slot)");
            Func<int, KlakSpoutSenderHost> failingFactory = _ => throw simulatedInner;

            var store = new KlakSpoutSenderStore(policy, failingFactory);
            _storesToCleanup.Add(store);
            ISpoutSenderStore api = store;
            var rt = CreateTrackedRenderTexture("Task7_2_FactoryThrows_NoSlot");

            LogAssert.Expect(LogType.Error,
                new Regex(Regex.Escape("Failed to create Spout sender for display index " + displayIndex)));

            Assert.Throws<SpoutSenderCreationException>(
                () => api.AssignRenderTexture(displayIndex, policy.Resolve(displayIndex), rt));

            Assert.That(SlotsContains(store, displayIndex), Is.False,
                "Failed AssignRenderTexture must not register a slot in the internal _slots dictionary (task 7.2 (b)).");

            yield return null;
        }

        [UnityTest]
        public IEnumerator AssignRenderTexture_HostFactoryThrows_LogsErrorExactlyOnce()
        {
            const int displayIndex = 2;
            var policy = new RecordingSenderNamingPolicy();
            var simulatedInner = new InvalidOperationException("simulated KlakSpout failure (single log)");
            Func<int, KlakSpoutSenderHost> failingFactory = _ => throw simulatedInner;

            var store = new KlakSpoutSenderStore(policy, failingFactory);
            _storesToCleanup.Add(store);
            ISpoutSenderStore api = store;
            var rt = CreateTrackedRenderTexture("Task7_2_FactoryThrows_LogOnce");

            LogAssert.Expect(LogType.Error,
                new Regex(Regex.Escape("Failed to create Spout sender for display index " + displayIndex)));

            using (var logScope = new LogScope())
            {
                Assert.Throws<SpoutSenderCreationException>(
                    () => api.AssignRenderTexture(displayIndex, policy.Resolve(displayIndex), rt));

                yield return null;

                Assert.That(logScope.Errors.Count, Is.EqualTo(1),
                    "Debug.LogError must be called exactly once on Texture mode creation failure (no double logging, Req 4.10 / task 7.2 (d)).");

                var errorEntry = logScope.Errors[0];
                Assert.That(errorEntry.Message, Does.Contain("display index " + displayIndex),
                    "LogError message must include the displayIndex for problem isolation (Req 4.10).");
            }
        }

        // =================================================================
        // Scenario B: host は生成されるが Sender が null (ApplyTexture で失敗)
        // =================================================================

        [UnityTest]
        public IEnumerator AssignRenderTexture_HostMissingSender_DestroysGameObject_AndPropagatesAsCreationException()
        {
            const int displayIndex = 3;
            var expectedGameObjectName = "RuntimeDisplaySelector.SpoutSender[" + displayIndex + "]";
            var policy = new RecordingSenderNamingPolicy();

            // factory が GameObject を持つ host を生成し、リフレクションで Sender 参照を null にする。
            // ApplyTexture は Sender == null を検出して InvalidOperationException を投げる契約
            // (SpoutSenderSlot.ApplyTexture, design.md SpoutSenderSlot)。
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
            var rt = CreateTrackedRenderTexture("Task7_2_BrokenHost_TestRT");

            LogAssert.Expect(LogType.Error,
                new Regex(Regex.Escape("Failed to create Spout sender for display index " + displayIndex)));

            using (var logScope = new LogScope())
            {
                SpoutSenderCreationException caught = null;
                try
                {
                    api.AssignRenderTexture(displayIndex, policy.Resolve(displayIndex), rt);
                }
                catch (SpoutSenderCreationException ex)
                {
                    caught = ex;
                }

                // Object.Destroy は遅延適用なので、巻き戻しの観測には次フレーム待機が必要。
                yield return null;

                // (c) SpoutSenderCreationException + InnerException
                Assert.That(caught, Is.Not.Null,
                    "AssignRenderTexture must throw SpoutSenderCreationException when SpoutSenderSlot.ApplyTexture fails (Req 4.9 / 12.4).");
                Assert.That(caught.InnerException, Is.Not.Null,
                    "InnerException must capture the underlying failure (Req 12.5).");
                Assert.That(caught.InnerException, Is.InstanceOf<InvalidOperationException>(),
                    "Inner cause must be the InvalidOperationException raised by SpoutSenderSlot.ApplyTexture when Sender is null.");

                // (b) _slots に残らない
                Assert.That(SlotsContains(store, displayIndex), Is.False,
                    "Failed AssignRenderTexture must not register a slot in _slots (task 7.2 (b)).");

                // (a) GameObject 巻き戻し破棄 — 期待される命名の GameObject が DontDestroyOnLoad / 全シーンに残留しない
                AssertNoLingeringInternalGameObject(expectedGameObjectName);

                // (d) Debug.LogError が 1 回のみ
                Assert.That(logScope.Errors.Count, Is.EqualTo(1),
                    "Debug.LogError must be called exactly once even when ApplyTexture throws after host creation (no double logging, Req 4.10 / task 7.2 (d)).");
            }
        }

        // =================================================================
        // 失敗→再アサイン: 既存スロットが残っていないこと (Req 5.2 / 7.2 (b))
        // =================================================================

        [UnityTest]
        public IEnumerator AssignRenderTexture_AfterFailure_NextSuccessfulAssignReplacesCleanly()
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
            var rt = CreateTrackedRenderTexture("Task7_2_FailThenSucceed_TestRT");

            // 1 回目: 失敗
            LogAssert.Expect(LogType.Error,
                new Regex(Regex.Escape("Failed to create Spout sender for display index " + displayIndex)));

            Assert.Throws<SpoutSenderCreationException>(
                () => api.AssignRenderTexture(displayIndex, policy.Resolve(displayIndex), rt));

            Assert.That(SlotsContains(store, displayIndex), Is.False,
                "After a failed AssignRenderTexture, the displayIndex must not be registered in _slots (task 7.2 (b)).");

            // 2 回目: 成功
            firstFactoryThrows = false;
            api.AssignRenderTexture(displayIndex, policy.Resolve(displayIndex), rt);
            yield return null;

            Assert.That(SlotsContains(store, displayIndex), Is.True,
                "Subsequent successful AssignRenderTexture must register the slot in _slots (Req 5.1 / 5.2).");

            // 8.2 未実装段階では Dispose が GO を破棄しないため、本テスト固有の
            // 成功スロットを明示的に解放して DontDestroyOnLoad の残留を防ぐ。
            DestroySlotHostForCleanup(store, displayIndex);
            yield return null;
        }

        // =================================================================
        // Helpers
        // =================================================================

        private RenderTexture CreateTrackedRenderTexture(string name)
        {
            var rt = new RenderTexture(64, 64, 0, RenderTextureFormat.ARGB32) { name = name };
            // 本ラッパー層は RenderTexture を破棄しない契約 (Req 8.5) のため、
            // テスト側で明示的に破棄する。
            _unityObjectsToCleanup.Add(rt);
            return rt;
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
        /// 残留していないことをアサートする (タスク 7.2 (a))。
        /// </summary>
        private static void AssertNoLingeringInternalGameObject(string expectedName)
        {
            var allGameObjects = Resources.FindObjectsOfTypeAll<GameObject>();
            foreach (var go in allGameObjects)
            {
                if (go == null) continue;
                if (!go.scene.IsValid()) continue; // Prefab/Asset は除外
                if (go.name == expectedName)
                {
                    Assert.Fail(
                        "Internal management GameObject '" + expectedName +
                        "' must be rolled back / destroyed after AssignRenderTexture failure (task 7.2 (a)). Found in scene: '" +
                        go.scene.name + "'.");
                }
            }
        }
    }
}
