using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using Hidano.RuntimeDisplaySelector.SpoutSenderIntegration.Tests.Support;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Hidano.RuntimeDisplaySelector.SpoutSenderIntegration.Tests
{
    /// <summary>
    /// タスク 8.3 で追加された <see cref="KlakSpoutSenderStore"/> の手動削除 recovery 仕様検証群
    /// (Req 5.9 / R-A、設計フェーズ「手動削除 recovery フロー」)。
    /// <para>
    /// 本ファイルは以下の契約を固定する:
    /// </para>
    /// <list type="bullet">
    ///   <item>
    ///     <c>AssignCamera</c> で生成した内部管理 GameObject をテスト側で
    ///     <see cref="UnityEngine.Object.Destroy(UnityEngine.Object)"/> により破棄し、
    ///     次フレームで同一 <c>displayIndex</c> に再度 <c>AssignCamera</c> を呼ぶと、
    ///     (a) <see cref="Debug.LogWarning(object)"/> が 1 回だけ発生し、
    ///     (b) <c>DontDestroyOnLoad</c> 下に新しい内部管理 GameObject が 1 個生成され、
    ///     (c) 内部レジストリ <c>_slots</c> に新しいスロットが登録される (Req 5.9)。
    ///   </item>
    ///   <item>
    ///     <c>AssignRenderTexture</c> 経由でも同等の recovery が機能する (Req 4.2 / 5.9)。
    ///   </item>
    ///   <item>
    ///     手動削除済みスロットへの <see cref="ISpoutSenderStore.Release(int)"/> 呼び出しは
    ///     例外を投げず、警告ログを 1 回だけ記録して該当エントリを辞書から除去する
    ///     (Req 5.4 + 5.9 ベストエフォート recovery)。
    ///   </item>
    ///   <item>
    ///     フレーム単位の能動監視は導入されず、Recovery は次回の Assign / Release 呼び出し時に
    ///     のみ発火する (Req 9.3)。
    ///   </item>
    /// </list>
    /// </summary>
    /// <remarks>
    /// <para>
    /// <see cref="UnityEngine.Object.Destroy(UnityEngine.Object)"/> は遅延適用のため、
    /// 手動削除の効果 (Unity fake-null 判定で <c>_gameObject != null</c> が <c>false</c> となる)
    /// は次フレーム以降に観測可能となる。各テストは <c>yield return null</c> を 1 度挟んだ後で
    /// 再アサインを行う。
    /// </para>
    /// <para>
    /// 期待される警告ログ書式は <c>KlakSpoutSenderStore.LogManualDeletionRecovery</c> と一致させる
    /// (実装と同期)。書式変更時は本テストも追従させる。
    /// </para>
    /// <para>
    /// テストアセンブリは <c>Klak.Spout</c> を直接参照しないため、内部レジストリ <c>_slots</c>
    /// および内部型 <c>SpoutSenderSlot</c> / <c>KlakSpoutSenderHost</c> はリフレクションで操作する
    /// (KlakSpout 型の漏出禁止 (Req 2.1) を周辺テストでも一貫させる)。
    /// </para>
    /// </remarks>
    public sealed class KlakSpoutSenderStoreManualDeletionRecoveryPlayModeTests
    {
        private const string DontDestroyOnLoadSceneName = "DontDestroyOnLoad";
        private const string GameObjectNameFormat = "RuntimeDisplaySelector.SpoutSender[{0}]";
        private const string ExpectedWarningPrefix =
            "RuntimeDisplaySelector: Internal management GameObject for display index ";
        private const string ExpectedWarningSuffix = " was destroyed externally";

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
        // Req 5.9 / R-A: 手動削除後の再 AssignCamera で警告 + 新 GO を再生成
        // =================================================================

        [UnityTest]
        public IEnumerator AssignCamera_AfterManualDestroy_LogsSingleWarningAndCreatesFreshGameObject()
        {
            const int displayIndex = 0;
            var policy = new RecordingSenderNamingPolicy();
            var store = CreateStore(policy);
            ISpoutSenderStore api = store;
            var firstCamera = CreateTrackedCamera("Task8_3_ManualDeleteRecovery_FirstCamera");
            var secondCamera = CreateTrackedCamera("Task8_3_ManualDeleteRecovery_SecondCamera");

            api.AssignCamera(displayIndex, policy.Resolve(displayIndex), firstCamera);
            yield return null;

            var firstGo = ResolveSlotGameObject(store, displayIndex);
            Assume.That(firstGo, Is.Not.Null,
                "Pre-condition: AssignCamera must back the slot with an internal management GameObject (Req 3.2).");

            // ユーザー操作によって内部管理 GameObject が外部破棄された状況をシミュレートする。
            UnityEngine.Object.Destroy(firstGo);
            yield return null;
            Assume.That(firstGo == null, Is.True,
                "Pre-condition: Object.Destroy must take effect on the next frame (Unity fake-null).");

            // Test Runner が想定外 LogWarning として失敗扱いするのを防ぐため期待登録しておく。
            LogAssert.Expect(LogType.Warning,
                new Regex(Regex.Escape(ExpectedWarningPrefix + displayIndex + ExpectedWarningSuffix)));

            using (var logScope = new LogScope())
            {
                Assert.DoesNotThrow(
                    () => api.AssignCamera(displayIndex, policy.Resolve(displayIndex), secondCamera),
                    "Manual deletion of the internal GameObject must not break a subsequent AssignCamera call (Req 5.9 best-effort recovery).");

                yield return null;

                // (a) 警告ログが 1 回だけ発生する
                Assert.That(logScope.Warnings.Count, Is.EqualTo(1),
                    "Manual deletion recovery must emit Debug.LogWarning exactly once (Req 5.9).");
                Assert.That(logScope.Warnings[0].Message, Does.Contain("display index " + displayIndex),
                    "Recovery warning must include the displayIndex for problem isolation (Req 5.9).");
                Assert.That(logScope.Errors.Count, Is.EqualTo(0),
                    "Manual deletion recovery must not be reported via Debug.LogError (Req 5.9 uses warning level).");
            }

            // (b) DontDestroyOnLoad 下に新しい内部管理 GameObject が 1 個復元される
            var secondGo = ResolveSlotGameObject(store, displayIndex);
            Assert.That(secondGo, Is.Not.Null,
                "After recovery, the slot must back a new internal management GameObject (Req 5.9).");
            Assert.That(secondGo, Is.Not.SameAs(firstGo),
                "Recovered slot must use a fresh GameObject (Req 5.9).");
            Assert.That(secondGo.scene.IsValid(), Is.True,
                "Recovered internal management GameObject must belong to a valid scene.");
            Assert.That(secondGo.scene.name, Is.EqualTo(DontDestroyOnLoadSceneName),
                "Recovered internal management GameObject must reside in DontDestroyOnLoad (Req 5.8 / 5.9).");

            // (c) 内部レジストリに新しいスロットが登録され、入力 Camera を保持している
            //     (SRP では sourceCamera == secondCamera、Built-in fallback では proxy の sourceTexture
            //      に張り替わる: Amendment A1 / D-9)。
            Assert.That(SlotsContains(store, displayIndex), Is.True,
                "After recovery, _slots must contain an entry for the displayIndex (Req 5.1 / 5.9).");
            var sender = ResolveSlotSender(store, displayIndex);
            RenderPipelineTestHelper.AssertCameraInputApplied(
                sender, secondCamera,
                contextHint: "AssignCamera_AfterManualDestroy_LogsSingleWarningAndCreatesFreshGameObject (Req 5.9 + Amendment A1)");

            // 命名規則の GameObject がちょうど 1 個のみ存在する
            AssertExactlyOneInternalGameObject(displayIndex);
        }

        // =================================================================
        // Req 4.2 / 5.9: AssignRenderTexture でも同等の recovery が機能する
        // =================================================================

        [UnityTest]
        public IEnumerator AssignRenderTexture_AfterManualDestroy_LogsSingleWarningAndCreatesFreshGameObject()
        {
            const int displayIndex = 1;
            var policy = new RecordingSenderNamingPolicy();
            var store = CreateStore(policy);
            ISpoutSenderStore api = store;
            var firstRt = CreateTrackedRenderTexture("Task8_3_ManualDeleteRecovery_FirstRT");
            var secondRt = CreateTrackedRenderTexture("Task8_3_ManualDeleteRecovery_SecondRT");

            api.AssignRenderTexture(displayIndex, policy.Resolve(displayIndex), firstRt);
            yield return null;

            var firstGo = ResolveSlotGameObject(store, displayIndex);
            Assume.That(firstGo, Is.Not.Null,
                "Pre-condition: AssignRenderTexture must back the slot with an internal management GameObject (Req 4.2).");

            UnityEngine.Object.Destroy(firstGo);
            yield return null;
            Assume.That(firstGo == null, Is.True,
                "Pre-condition: Object.Destroy must take effect on the next frame (Unity fake-null).");

            LogAssert.Expect(LogType.Warning,
                new Regex(Regex.Escape(ExpectedWarningPrefix + displayIndex + ExpectedWarningSuffix)));

            using (var logScope = new LogScope())
            {
                Assert.DoesNotThrow(
                    () => api.AssignRenderTexture(displayIndex, policy.Resolve(displayIndex), secondRt),
                    "Manual deletion of the internal GameObject must not break AssignRenderTexture either (Req 5.9).");

                yield return null;

                Assert.That(logScope.Warnings.Count, Is.EqualTo(1),
                    "Manual deletion recovery via AssignRenderTexture must emit a single warning (Req 5.9).");
            }

            var secondGo = ResolveSlotGameObject(store, displayIndex);
            Assert.That(secondGo, Is.Not.Null,
                "After recovery, AssignRenderTexture must back the slot with a fresh GameObject (Req 5.9).");
            Assert.That(secondGo, Is.Not.SameAs(firstGo));
            Assert.That(secondGo.scene.name, Is.EqualTo(DontDestroyOnLoadSceneName),
                "Recovered GameObject must reside in DontDestroyOnLoad (Req 5.8 / 5.9).");

            var sender = ResolveSlotSender(store, displayIndex);
            Assert.That(sender, Is.Not.Null);
            var sourceTexture = GetMember<Texture>(sender, "sourceTexture");
            Assert.That(sourceTexture, Is.SameAs(secondRt),
                "Recovered slot must reference the new RenderTexture input (Req 5.9 / 4.1).");

            AssertExactlyOneInternalGameObject(displayIndex);
        }

        // =================================================================
        // Req 5.4 + 5.9: 手動削除済みスロットへの Release は警告 + 辞書除去
        // =================================================================

        [UnityTest]
        public IEnumerator Release_AfterManualDestroy_LogsSingleWarningAndRemovesEntry()
        {
            const int displayIndex = 2;
            var policy = new RecordingSenderNamingPolicy();
            var store = CreateStore(policy);
            ISpoutSenderStore api = store;
            var camera = CreateTrackedCamera("Task8_3_ManualDeleteRecovery_Release_Camera");

            api.AssignCamera(displayIndex, policy.Resolve(displayIndex), camera);
            yield return null;

            var go = ResolveSlotGameObject(store, displayIndex);
            Assume.That(go, Is.Not.Null);

            UnityEngine.Object.Destroy(go);
            yield return null;
            Assume.That(go == null, Is.True,
                "Pre-condition: Object.Destroy must take effect on the next frame (Unity fake-null).");

            LogAssert.Expect(LogType.Warning,
                new Regex(Regex.Escape(ExpectedWarningPrefix + displayIndex + ExpectedWarningSuffix)));

            using (var logScope = new LogScope())
            {
                Assert.DoesNotThrow(
                    () => api.Release(displayIndex),
                    "Release on a manually destroyed slot must not throw (Req 5.4 + 5.9 best-effort recovery).");

                yield return null;

                Assert.That(logScope.Warnings.Count, Is.EqualTo(1),
                    "Release on a manually destroyed slot must emit a single warning (Req 5.9).");
            }

            Assert.That(SlotsContains(store, displayIndex), Is.False,
                "Release on a manually destroyed slot must remove the entry from _slots (Req 5.3 / 5.9).");
        }

        // =================================================================
        // Req 9.3: フレーム単位の能動監視を導入していない (受動検出のみ)
        // =================================================================

        [UnityTest]
        public IEnumerator ManualDelete_WithoutSubsequentApiCall_DoesNotEmitAnyWarning()
        {
            const int displayIndex = 3;
            var policy = new RecordingSenderNamingPolicy();
            var store = CreateStore(policy);
            ISpoutSenderStore api = store;
            var camera = CreateTrackedCamera("Task8_3_ManualDeleteRecovery_Passive_Camera");

            api.AssignCamera(displayIndex, policy.Resolve(displayIndex), camera);
            yield return null;

            var go = ResolveSlotGameObject(store, displayIndex);
            Assume.That(go, Is.Not.Null);

            using (var logScope = new LogScope())
            {
                UnityEngine.Object.Destroy(go);

                // 連続フレームを進めても、API 呼び出しがない限り warning は発火しない
                // (フレーム単位の能動監視を導入していないことの裏付け、Req 9.3)。
                yield return null;
                yield return null;
                yield return null;

                Assert.That(logScope.Warnings.Count, Is.EqualTo(0),
                    "Without a subsequent Assign / Release call, manual deletion must not be detected by per-frame monitoring (Req 9.3).");
                Assert.That(logScope.Errors.Count, Is.EqualTo(0));
            }

            // 後続のために辞書から消し込む (TearDown の Dispose で残骸を回収できるよう warning を期待登録)。
            LogAssert.Expect(LogType.Warning,
                new Regex(Regex.Escape(ExpectedWarningPrefix + displayIndex + ExpectedWarningSuffix)));
            api.Release(displayIndex);
            yield return null;
        }

        // =================================================================
        // Helpers
        // =================================================================

        private KlakSpoutSenderStore CreateStore(RecordingSenderNamingPolicy policy)
        {
            var store = new KlakSpoutSenderStore(policy);
            _storesToCleanup.Add(store);
            return store;
        }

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

        /// <summary>
        /// 指定 <paramref name="displayIndex"/> に対応する内部管理 GameObject を、
        /// <c>_slots</c> → <c>SpoutSenderSlot._host</c> → <c>KlakSpoutSenderHost.Sender</c> 経由で取り出す。
        /// 公開 API には KlakSpout 型を露出させない (Req 2.1) ため、リフレクションで辿る。
        /// </summary>
        private static GameObject ResolveSlotGameObject(KlakSpoutSenderStore store, int displayIndex)
        {
            var sender = ResolveSlotSender(store, displayIndex);
            return sender == null ? null : ((Component)sender).gameObject;
        }

        private static object ResolveSlotSender(KlakSpoutSenderStore store, int displayIndex)
        {
            Assert.That(store, Is.Not.Null);

            var slotsField = typeof(KlakSpoutSenderStore).GetField(
                "_slots",
                BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.That(slotsField, Is.Not.Null,
                "KlakSpoutSenderStore must hold an internal '_slots' dictionary (design.md KlakSpoutSenderStore).");

            var slotsAsDict = slotsField.GetValue(store) as System.Collections.IDictionary;
            Assert.That(slotsAsDict, Is.Not.Null,
                "KlakSpoutSenderStore._slots must be a generic Dictionary<int, SpoutSenderSlot> (design.md).");

            if (!slotsAsDict.Contains(displayIndex))
            {
                return null;
            }

            var slot = slotsAsDict[displayIndex];
            if (slot == null)
            {
                return null;
            }

            var hostField = slot.GetType().GetField(
                "_host",
                BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.That(hostField, Is.Not.Null,
                "SpoutSenderSlot must hold an internal '_host' field referencing KlakSpoutSenderHost (design.md).");

            var host = hostField.GetValue(slot);
            if (host == null)
            {
                return null;
            }

            var senderProp = host.GetType().GetProperty(
                "Sender",
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.That(senderProp, Is.Not.Null,
                "KlakSpoutSenderHost.Sender property must be defined (design.md KlakSpoutSenderHost).");

            return senderProp.GetValue(host);
        }

        private static bool SlotsContains(KlakSpoutSenderStore store, int displayIndex)
        {
            var slotsField = typeof(KlakSpoutSenderStore).GetField(
                "_slots",
                BindingFlags.NonPublic | BindingFlags.Instance);
            if (slotsField == null) return false;
            var slotsAsDict = slotsField.GetValue(store) as System.Collections.IDictionary;
            return slotsAsDict != null && slotsAsDict.Contains(displayIndex);
        }

        private static T GetMember<T>(object instance, string memberName)
        {
            if (instance == null)
            {
                Assert.Fail("Cannot read member '" + memberName + "' from a null instance.");
                return default(T);
            }
            var type = instance.GetType();
            var prop = type.GetProperty(
                memberName,
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (prop != null)
            {
                return (T)prop.GetValue(instance);
            }
            var field = type.GetField(
                memberName,
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (field != null)
            {
                return (T)field.GetValue(instance);
            }
            Assert.Fail("Member '" + memberName + "' not found on " + type.FullName + ".");
            return default(T);
        }

        /// <summary>
        /// 期待される命名規則 (<c>"RuntimeDisplaySelector.SpoutSender[{displayIndex}]"</c>) を持つ
        /// 内部管理 GameObject が、対象 <paramref name="displayIndex"/> に対してちょうど 1 個のみ
        /// 残存していることを検証する (Req 5.2 / 5.7、1 GO = 1 SpoutSender 原則 D-5)。
        /// </summary>
        private static void AssertExactlyOneInternalGameObject(int displayIndex)
        {
            var expectedName = string.Format(GameObjectNameFormat, displayIndex);
            var allGameObjects = Resources.FindObjectsOfTypeAll<GameObject>();
            var found = 0;
            foreach (var go in allGameObjects)
            {
                if (go == null) continue;
                if (!go.scene.IsValid()) continue; // Prefab/Asset は除外
                if (go.name == expectedName) found++;
            }

            Assert.That(found, Is.EqualTo(1),
                "Exactly one internal management GameObject named '" + expectedName +
                "' must remain after recovery (Req 5.2 invariant). Found " + found + ".");
        }
    }
}
