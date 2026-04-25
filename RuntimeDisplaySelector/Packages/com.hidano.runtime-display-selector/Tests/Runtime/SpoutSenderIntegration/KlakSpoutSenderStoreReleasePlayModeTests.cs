using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Hidano.RuntimeDisplaySelector.SpoutSenderIntegration.Tests.Support;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Hidano.RuntimeDisplaySelector.SpoutSenderIntegration.Tests
{
    /// <summary>
    /// タスク 8.1 (テスト先行記述) で追加された <see cref="KlakSpoutSenderStore"/> の
    /// <see cref="ISpoutSenderStore.Release(int)"/> 仕様検証群。
    /// <para>
    /// 本ファイルは以下の契約を固定する (Req 5 抜粋):
    /// </para>
    /// <list type="bullet">
    ///   <item>
    ///     未アサインの論理ディスプレイ番号に対する <c>Release</c> は no-op として扱われ、
    ///     例外を投げずに正常終了する (Req 5.4)。複数の異なるキー (極端値含む) でも同様に no-op。
    ///   </item>
    ///   <item>
    ///     アサイン済みキーに対する <c>Release</c> で、対応する内部管理 GameObject が
    ///     <see cref="UnityEngine.Object.Destroy(UnityEngine.Object)"/> により破棄され、
    ///     内部レジストリ <c>_slots</c> から該当エントリが除去される (Req 5.3 / 5.7)。
    ///   </item>
    ///   <item>
    ///     1 つのキーに対する <c>Release</c> は他のキーのスロットおよび内部管理 GameObject に
    ///     影響を与えない (Req 5.3 invariant、ベストエフォート / 単一キー作用範囲)。
    ///   </item>
    /// </list>
    /// </summary>
    /// <remarks>
    /// <para>
    /// 期待 API (<see cref="KlakSpoutSenderStore.Release(int)"/> 本体実装) はタスク 8.2 で追加される。
    /// 本ファイル単体で Test Runner を実行した場合、現状の <see cref="NotImplementedException"/>
    /// 経路により全ケースが Red になることが観測可能な完了状態である (タスク 8.1 の TDD Red フェーズ)。
    /// </para>
    /// <para>
    /// テストアセンブリは <c>Klak.Spout</c> を直接参照しないため、内部レジストリ <c>_slots</c>
    /// および内部型 <c>SpoutSenderSlot</c> / <c>KlakSpoutSenderHost</c> はリフレクションで操作する
    /// (KlakSpout 型の漏出禁止 (Req 2.1) を周辺テストでも一貫させる)。
    /// </para>
    /// <para>
    /// 解放の観測には 1 フレームの待機 (<c>yield return null</c>) が必要である。
    /// <see cref="UnityEngine.Object.Destroy(UnityEngine.Object)"/> は遅延実行されるため、
    /// 旧 GameObject の破棄 (Unity fake-null 判定) は次フレーム以降に観測可能となる。
    /// </para>
    /// </remarks>
    public sealed class KlakSpoutSenderStoreReleasePlayModeTests
    {
        private readonly List<KlakSpoutSenderStore> _storesToCleanup = new List<KlakSpoutSenderStore>();
        private readonly List<UnityEngine.Object> _unityObjectsToCleanup = new List<UnityEngine.Object>();

        [UnityTearDown]
        public IEnumerator UnityTearDown()
        {
            // 8.2 未実装段階のクリーンアップ用ヘルパで内部スロットを直接 Release する
            // (8.2 実装後は store.Dispose() のみで賄える)。
            foreach (var store in _storesToCleanup)
            {
                ReleaseAllSlotsForCleanup(store);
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
        // Req 5.4: 未アサイン論理番号への Release は例外を投げない (no-op 契約)
        // =================================================================

        [Test]
        public void Release_UnassignedDisplayIndex_DoesNotThrow()
        {
            var store = CreateStore(out _);
            ISpoutSenderStore api = store;

            Assert.DoesNotThrow(
                () => api.Release(99),
                "Release on an unassigned displayIndex must complete without throwing exceptions (Req 5.4 no-op contract).");
        }

        [Test]
        public void Release_UnassignedDisplayIndex_OnFreshStore_NoOpForMultipleKeys()
        {
            var store = CreateStore(out _);
            ISpoutSenderStore api = store;

            // 異なる未アサインキー (極端値を含む) に対しても等しく no-op となる (Req 5.4)。
            Assert.DoesNotThrow(
                () => api.Release(0),
                "Release(0) on an empty store must be a no-op (Req 5.4).");
            Assert.DoesNotThrow(
                () => api.Release(int.MinValue),
                "Release(int.MinValue) on an empty store must be a no-op (Req 5.4).");
            Assert.DoesNotThrow(
                () => api.Release(int.MaxValue),
                "Release(int.MaxValue) on an empty store must be a no-op (Req 5.4).");
        }

        [Test]
        public void Release_SameUnassignedDisplayIndexTwice_NoOp()
        {
            var store = CreateStore(out _);
            ISpoutSenderStore api = store;

            // 多重 no-op 呼び出しでも例外が起きない (Req 5.4 + idempotent 観点)。
            Assert.DoesNotThrow(() => api.Release(7));
            Assert.DoesNotThrow(() => api.Release(7));
        }

        // =================================================================
        // Req 5.3 / 5.7: アサイン済みキーの Release は GO Destroy + 辞書から除去
        // =================================================================

        [UnityTest]
        public IEnumerator Release_AssignedDisplayIndex_DestroysGameObjectAndRemovesEntryFromRegistry()
        {
            const int displayIndex = 80;
            var store = CreateStore(out var policy);
            ISpoutSenderStore api = store;
            var camera = CreateTrackedCamera("Task8_1_Release_Assigned_TestCamera");

            api.AssignCamera(displayIndex, policy.Resolve(displayIndex), camera);
            yield return null;

            var sender = ResolveSlotSender(store, displayIndex);
            Assert.That(sender, Is.Not.Null,
                "Pre-condition: AssignCamera must register a slot exposing a SpoutSender for the displayIndex (Req 5.1).");
            var go = ((Component)sender).gameObject;
            Assert.That(go, Is.Not.Null,
                "Pre-condition: assigned slot must back an internal management GameObject (Req 3.2).");

            api.Release(displayIndex);
            yield return null;

            Assert.That(go == null, Is.True,
                "Release(displayIndex) must Destroy the associated internal management GameObject (Req 5.3 / 5.7).");

            Assert.That(SlotsContains(store, displayIndex), Is.False,
                "Release(displayIndex) must remove the entry for the displayIndex from the internal registry (Req 5.3).");
        }

        [UnityTest]
        public IEnumerator Release_AssignedDisplayIndexThenReleaseAgain_IsNoOp()
        {
            const int displayIndex = 81;
            var store = CreateStore(out var policy);
            ISpoutSenderStore api = store;
            var camera = CreateTrackedCamera("Task8_1_Release_DoubleRelease_TestCamera");

            api.AssignCamera(displayIndex, policy.Resolve(displayIndex), camera);
            yield return null;

            api.Release(displayIndex);
            yield return null;

            // 一度解放したキーへの Release も no-op として例外を投げない (Req 5.4)。
            Assert.DoesNotThrow(
                () => api.Release(displayIndex),
                "A subsequent Release on the same displayIndex must be a no-op (Req 5.4).");

            Assert.That(SlotsContains(store, displayIndex), Is.False,
                "Registry entry must remain absent after a redundant Release call (Req 5.3 / 5.4).");
        }

        // =================================================================
        // Req 5.3 invariant: 単一キーの Release は他キーに影響しない
        // =================================================================

        [UnityTest]
        public IEnumerator Release_AssignedDisplayIndex_LeavesOtherSlotsIntact()
        {
            const int releaseIndex = 82;
            const int retainedIndex = 83;
            var store = CreateStore(out var policy);
            ISpoutSenderStore api = store;
            var cameraToRelease = CreateTrackedCamera("Task8_1_Release_KeepOther_Cam_Released");
            var cameraToKeep = CreateTrackedCamera("Task8_1_Release_KeepOther_Cam_Retained");

            api.AssignCamera(releaseIndex, policy.Resolve(releaseIndex), cameraToRelease);
            api.AssignCamera(retainedIndex, policy.Resolve(retainedIndex), cameraToKeep);
            yield return null;

            var senderRetained = ResolveSlotSender(store, retainedIndex);
            Assert.That(senderRetained, Is.Not.Null,
                "Pre-condition: retained slot must be registered (Req 5.1).");
            var goRetained = ((Component)senderRetained).gameObject;
            Assert.That(goRetained, Is.Not.Null,
                "Pre-condition: retained slot must back a non-null internal management GameObject.");

            api.Release(releaseIndex);
            yield return null;

            Assert.That(SlotsContains(store, releaseIndex), Is.False,
                "Released slot must be removed from the registry (Req 5.3).");
            Assert.That(SlotsContains(store, retainedIndex), Is.True,
                "Release of one displayIndex must not remove other displayIndex entries (Req 5.3 invariant).");
            Assert.That(goRetained == null, Is.False,
                "Release of one displayIndex must not destroy the GameObject of another displayIndex (Req 5.3 invariant).");
        }

        // =================================================================
        // Helpers
        // =================================================================

        private KlakSpoutSenderStore CreateStore(out RecordingSenderNamingPolicy policy)
        {
            policy = new RecordingSenderNamingPolicy();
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

        /// <summary>
        /// 内部レジストリ <c>_slots</c> に登録されたスロットから
        /// <c>Klak.Spout.SpoutSender</c> 相当のコンポーネント参照を取り出す。
        /// 公開 API には KlakSpout 型を露出させない (Req 2.1) ため、
        /// 直接フィールド参照を経由してテストでのみ取得する。
        /// </summary>
        private static object ResolveSlotSender(KlakSpoutSenderStore store, int displayIndex)
        {
            Assert.That(store, Is.Not.Null,
                "KlakSpoutSenderStore instance must be non-null before resolving slots.");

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
            Assert.That(slot, Is.Not.Null,
                "Registered slot for displayIndex " + displayIndex + " must be a non-null SpoutSenderSlot.");

            var hostField = slot.GetType().GetField(
                "_host",
                BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.That(hostField, Is.Not.Null,
                "SpoutSenderSlot must hold an internal '_host' field referencing KlakSpoutSenderHost (design.md).");

            var host = hostField.GetValue(slot);
            Assert.That(host, Is.Not.Null,
                "SpoutSenderSlot._host must be non-null after slot construction (design.md).");

            var senderProp = host.GetType().GetProperty(
                "Sender",
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.That(senderProp, Is.Not.Null,
                "KlakSpoutSenderHost.Sender property must be defined (design.md KlakSpoutSenderHost).");

            return senderProp.GetValue(host);
        }

        /// <summary>
        /// 内部レジストリ <c>_slots</c> に <paramref name="displayIndex"/> が登録されているかを返す。
        /// </summary>
        private static bool SlotsContains(KlakSpoutSenderStore store, int displayIndex)
        {
            var slotsField = typeof(KlakSpoutSenderStore).GetField(
                "_slots",
                BindingFlags.NonPublic | BindingFlags.Instance);
            if (slotsField == null) return false;
            var slotsAsDict = slotsField.GetValue(store) as System.Collections.IDictionary;
            return slotsAsDict != null && slotsAsDict.Contains(displayIndex);
        }

        /// <summary>
        /// 8.2 未実装段階のテストクリーンアップ用ヘルパ。
        /// <c>_slots</c> に登録された全スロットの <c>Release</c> をリフレクション経由で呼び出し、
        /// 内部管理 GameObject を破棄する。8.2 実装後は <see cref="KlakSpoutSenderStore.Dispose"/>
        /// が同等の解放を担うため、本ヘルパは呼び出してもベストエフォートで安全に動作する。
        /// </summary>
        private static void ReleaseAllSlotsForCleanup(KlakSpoutSenderStore store)
        {
            if (store == null) return;
            var slotsField = typeof(KlakSpoutSenderStore).GetField(
                "_slots",
                BindingFlags.NonPublic | BindingFlags.Instance);
            if (slotsField == null) return;
            var slotsValue = slotsField.GetValue(store) as System.Collections.IDictionary;
            if (slotsValue == null) return;

            var keys = new List<object>();
            foreach (var key in slotsValue.Keys)
            {
                keys.Add(key);
            }
            foreach (var key in keys)
            {
                var slot = slotsValue[key];
                if (slot == null) continue;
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
            }
            slotsValue.Clear();
        }
    }
}
