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
    /// タスク 8.2 で追加された <see cref="KlakSpoutSenderStore.Dispose"/> /
    /// <see cref="ISpoutSenderStore.ReleaseAll"/> の全件解放 (ベストエフォート) 仕様検証群。
    /// <para>
    /// 本ファイルは以下の契約を固定する (Req 5 抜粋):
    /// </para>
    /// <list type="bullet">
    ///   <item>
    ///     複数スロットアサイン後に <c>Dispose()</c> を 1 回呼び出すと、Hierarchy 上の全該当
    ///     内部管理 GameObject が破棄される (Req 5.5 / 5.7)。
    ///   </item>
    ///   <item>
    ///     <c>Dispose()</c> 完了後に内部レジストリ <c>_slots</c> がクリアされ、
    ///     後続の <c>AssignCamera</c> / <c>AssignRenderTexture</c> / <c>Release</c> /
    ///     <c>ReleaseAll</c> / <c>Contains</c> はいずれも <see cref="ObjectDisposedException"/>
    ///     を投げる (Req 5.5)。
    ///   </item>
    ///   <item>
    ///     <c>ReleaseAll()</c> は <c>Dispose</c> せずに全件解放のみを行い、後続の <c>Assign*</c>
    ///     は再び成功する (Req 5.6 ベストエフォート全件解放)。
    ///   </item>
    /// </list>
    /// </summary>
    /// <remarks>
    /// <para>
    /// 内部管理 GameObject の破棄は <see cref="UnityEngine.Object.Destroy(UnityEngine.Object)"/>
    /// を経由して 1 フレーム遅延で観測可能となるため、各シナリオでは <c>yield return null</c>
    /// により次フレームを待ってから fake-null 判定でアサートする。
    /// </para>
    /// <para>
    /// テストアセンブリは <c>Klak.Spout</c> を直接参照しないため、内部レジストリ <c>_slots</c>
    /// および内部型 <c>SpoutSenderSlot</c> / <c>KlakSpoutSenderHost</c> はリフレクションで操作する
    /// (KlakSpout 型の漏出禁止 (Req 2.1) を周辺テストでも一貫させる)。
    /// </para>
    /// </remarks>
    public sealed class KlakSpoutSenderStoreDisposePlayModeTests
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
        // Req 5.5 / 5.7: Dispose で複数スロットの GameObject が全滅する
        // =================================================================

        [UnityTest]
        public IEnumerator Dispose_WithMultipleSlots_DestroysAllInternalGameObjects()
        {
            var store = CreateStore(out var policy);
            ISpoutSenderStore api = store;
            var camera0 = CreateTrackedCamera("Task8_2_Dispose_MultiSlot_Cam0");
            var camera1 = CreateTrackedCamera("Task8_2_Dispose_MultiSlot_Cam1");
            var rt2 = CreateTrackedRenderTexture(64, 64);
            var rt3 = CreateTrackedRenderTexture(64, 64);

            api.AssignCamera(0, policy.Resolve(0), camera0);
            api.AssignCamera(1, policy.Resolve(1), camera1);
            api.AssignRenderTexture(2, policy.Resolve(2), rt2);
            api.AssignRenderTexture(3, policy.Resolve(3), rt3);
            yield return null;

            var go0 = ResolveSlotGameObject(store, 0);
            var go1 = ResolveSlotGameObject(store, 1);
            var go2 = ResolveSlotGameObject(store, 2);
            var go3 = ResolveSlotGameObject(store, 3);
            Assume.That(go0, Is.Not.Null,
                "Pre-condition: slot 0 must back a non-null internal management GameObject (Req 3.2).");
            Assume.That(go1, Is.Not.Null,
                "Pre-condition: slot 1 must back a non-null internal management GameObject (Req 3.2).");
            Assume.That(go2, Is.Not.Null,
                "Pre-condition: slot 2 must back a non-null internal management GameObject (Req 4.2).");
            Assume.That(go3, Is.Not.Null,
                "Pre-condition: slot 3 must back a non-null internal management GameObject (Req 4.2).");

            store.Dispose();
            yield return null;

            Assert.That(go0 == null, Is.True,
                "Dispose must Destroy the internal management GameObject backing slot 0 (Req 5.5 / 5.7).");
            Assert.That(go1 == null, Is.True,
                "Dispose must Destroy the internal management GameObject backing slot 1 (Req 5.5 / 5.7).");
            Assert.That(go2 == null, Is.True,
                "Dispose must Destroy the internal management GameObject backing slot 2 (Req 5.5 / 5.7).");
            Assert.That(go3 == null, Is.True,
                "Dispose must Destroy the internal management GameObject backing slot 3 (Req 5.5 / 5.7).");

            Assert.That(SlotsCount(store), Is.EqualTo(0),
                "Internal registry must be cleared after Dispose (Req 5.5).");
        }

        [UnityTest]
        public IEnumerator Dispose_AfterAssignThenRelease_RemainingSlotsAreReleased()
        {
            var store = CreateStore(out var policy);
            ISpoutSenderStore api = store;
            var camera0 = CreateTrackedCamera("Task8_2_Dispose_PartialRelease_Cam0");
            var camera1 = CreateTrackedCamera("Task8_2_Dispose_PartialRelease_Cam1");

            api.AssignCamera(0, policy.Resolve(0), camera0);
            api.AssignCamera(1, policy.Resolve(1), camera1);
            yield return null;

            var go0 = ResolveSlotGameObject(store, 0);
            var go1 = ResolveSlotGameObject(store, 1);
            Assume.That(go0, Is.Not.Null);
            Assume.That(go1, Is.Not.Null);

            api.Release(0);
            yield return null;

            Assert.That(go0 == null, Is.True,
                "Released slot 0 GameObject must be destroyed before Dispose (Req 5.3 / 5.7).");

            store.Dispose();
            yield return null;

            Assert.That(go1 == null, Is.True,
                "Dispose must Destroy the GameObject of any remaining slot (Req 5.5 / 5.7).");
            Assert.That(SlotsCount(store), Is.EqualTo(0),
                "Internal registry must be empty after Dispose (Req 5.5).");
        }

        [Test]
        public void Dispose_CalledTwice_IsIdempotent_DoesNotThrow()
        {
            var store = CreateStore(out _);

            store.Dispose();
            Assert.DoesNotThrow(
                () => store.Dispose(),
                "Dispose must be idempotent: a redundant Dispose call must not throw.");
        }

        // =================================================================
        // Req 5.5: Dispose 後の操作は ObjectDisposedException
        // =================================================================

        [UnityTest]
        public IEnumerator Dispose_ThenReleaseAll_ThrowsObjectDisposedException()
        {
            var store = CreateStore(out _);
            ISpoutSenderStore api = store;

            store.Dispose();
            yield return null;

            Assert.Throws<ObjectDisposedException>(
                () => api.ReleaseAll(),
                "ReleaseAll invoked after Dispose must throw ObjectDisposedException (Req 5.5).");
        }

        [UnityTest]
        public IEnumerator Dispose_ThenContains_ThrowsObjectDisposedException()
        {
            var store = CreateStore(out _);
            ISpoutSenderStore api = store;

            store.Dispose();
            yield return null;

            Assert.Throws<ObjectDisposedException>(
                () => api.Contains(0),
                "Contains invoked after Dispose must throw ObjectDisposedException (Req 5.5).");
        }

        // =================================================================
        // Req 5.6: ReleaseAll は Dispose せず全件解放のみを行う
        // =================================================================

        [UnityTest]
        public IEnumerator ReleaseAll_WithMultipleSlots_DestroysAllAndAllowsSubsequentAssign()
        {
            var store = CreateStore(out var policy);
            ISpoutSenderStore api = store;
            var camera0 = CreateTrackedCamera("Task8_2_ReleaseAll_Cam0");
            var camera1 = CreateTrackedCamera("Task8_2_ReleaseAll_Cam1");

            api.AssignCamera(0, policy.Resolve(0), camera0);
            api.AssignCamera(1, policy.Resolve(1), camera1);
            yield return null;

            var go0 = ResolveSlotGameObject(store, 0);
            var go1 = ResolveSlotGameObject(store, 1);
            Assume.That(go0, Is.Not.Null);
            Assume.That(go1, Is.Not.Null);

            api.ReleaseAll();
            yield return null;

            Assert.That(go0 == null, Is.True,
                "ReleaseAll must Destroy the GameObject of slot 0 (Req 5.6).");
            Assert.That(go1 == null, Is.True,
                "ReleaseAll must Destroy the GameObject of slot 1 (Req 5.6).");
            Assert.That(SlotsCount(store), Is.EqualTo(0),
                "ReleaseAll must clear the internal registry (Req 5.6).");

            // ReleaseAll は Dispose せず、後続の Assign* が再び成功する。
            var camera2 = CreateTrackedCamera("Task8_2_ReleaseAll_Cam_AfterReleaseAll");
            Assert.DoesNotThrow(
                () => api.AssignCamera(0, policy.Resolve(0), camera2),
                "AssignCamera after ReleaseAll must succeed; ReleaseAll must not Dispose the store (Req 5.6).");
            yield return null;

            Assert.That(SlotsCount(store), Is.EqualTo(1),
                "Re-assignment after ReleaseAll must register a new slot (Req 5.6).");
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
            _unityObjectsToCleanup.Add(go);
            return camera;
        }

        private RenderTexture CreateTrackedRenderTexture(int width, int height)
        {
            var rt = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32);
            _unityObjectsToCleanup.Add(rt);
            return rt;
        }

        private static GameObject ResolveSlotGameObject(KlakSpoutSenderStore store, int displayIndex)
        {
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

            var sender = senderProp.GetValue(host);
            if (sender == null)
            {
                return null;
            }

            return ((Component)sender).gameObject;
        }

        private static int SlotsCount(KlakSpoutSenderStore store)
        {
            var slotsField = typeof(KlakSpoutSenderStore).GetField(
                "_slots",
                BindingFlags.NonPublic | BindingFlags.Instance);
            if (slotsField == null) return -1;
            var slotsAsDict = slotsField.GetValue(store) as System.Collections.IDictionary;
            return slotsAsDict?.Count ?? -1;
        }
    }
}
