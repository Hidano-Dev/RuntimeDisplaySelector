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
    /// タスク 10.1 で追加された <see cref="KlakSpoutSenderStore"/> の
    /// 複数スロット (4 論理番号 / Camera ＆ RenderTexture 混在) 統合 PlayMode 検証群。
    /// <para>
    /// 本ファイルは以下のシナリオを通しで固定する (Req 3.7 / 4.8 / 5.5 / 5.7 / 7.1 / 7.4):
    /// </para>
    /// <list type="bullet">
    ///   <item>
    ///     4 論理番号 (Camera 2 + RenderTexture 2) の混在アサイン後、各論理番号に対応する
    ///     内部管理 GameObject が <c>DontDestroyOnLoad</c> 下に独立に存在する (Req 5.7 / 5.8)。
    ///   </item>
    ///   <item>
    ///     <c>Release(displayIndex)</c> を 4 スロット個別に呼び出すと、対応する内部管理
    ///     GameObject が逐次破棄され、最終的に Hierarchy 残留がゼロになる (Req 5.3 / 5.7)。
    ///   </item>
    ///   <item>
    ///     4 スロットを構築した状態で <see cref="KlakSpoutSenderStore.Dispose"/> を 1 回呼ぶと、
    ///     全内部管理 GameObject が次フレームで破棄され、Hierarchy 残留がゼロになる (Req 5.5 / 5.7)。
    ///   </item>
    ///   <item>
    ///     Play Mode 終了相当の最終クリーンアップ (Facade 側 <c>OnDestroy</c> での
    ///     <see cref="KlakSpoutSenderStore.Dispose"/> 駆動を想定、Req 7.4) 後に、命名規則
    ///     <c>RuntimeDisplaySelector.SpoutSender[*]</c> に一致する GameObject が一切残らない。
    ///   </item>
    ///   <item>
    ///     ミラー送出: 同一 Camera を 2 論理番号にアサインした際、各 GO は独立 (参照が異なる)・
    ///     <c>DontDestroyOnLoad</c> 下に存在し、<c>spoutName</c> が互いに異なる (Req 3.7 / 6.4)。
    ///   </item>
    /// </list>
    /// </summary>
    /// <remarks>
    /// <para>
    /// _Depends: 6.2 (Camera モード), 7.2 (Texture モード), 8.2 (Release / Dispose)。
    /// 上流タスクが既に Green の状態を前提に、4 スロット混在ライフサイクルを統合的に固定する。
    /// </para>
    /// <para>
    /// 各スロットの命名規則は <c>"RuntimeDisplaySelector.SpoutSender[{displayIndex}]"</c> である
    /// (<see cref="Hidano.RuntimeDisplaySelector.Internal.KlakSpoutSenderHost"/>、design.md)。
    /// Hierarchy 残留検査は <see cref="Resources.FindObjectsOfTypeAll{T}"/> で全 GameObject を走査し、
    /// 命名一致かつ有効な scene に所属するものをカウントする方式に統一する
    /// (Asset / Prefab / 破棄予約済み (fake-null) は除外)。
    /// </para>
    /// <para>
    /// テストアセンブリは <c>Klak.Spout</c> を直接参照しないため、<c>SpoutSender</c> /
    /// <c>CaptureMethod</c> 型はリフレクション解決を介して触る (Req 2.1 を周辺テストでも一貫させる)。
    /// 内部レジストリ <c>_slots</c> および内部型 <c>SpoutSenderSlot</c> /
    /// <see cref="Hidano.RuntimeDisplaySelector.Internal.KlakSpoutSenderHost"/> もリフレクションで観測する。
    /// </para>
    /// </remarks>
    public sealed class MultiSlotIntegrationPlayModeTests
    {
        private const string GameObjectNameFormat = "RuntimeDisplaySelector.SpoutSender[{0}]";
        private const string DontDestroyOnLoadSceneName = "DontDestroyOnLoad";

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
        // Req 5.7 / 5.8: 4 スロット混在アサイン直後に各 GO が DontDestroyOnLoad に独立存在する
        // =================================================================

        [UnityTest]
        public IEnumerator FourSlotMixed_AfterAssign_AllGameObjectsArePresentAndIsolatedInDontDestroyOnLoad()
        {
            var store = CreateStore(out var policy);
            ISpoutSenderStore api = store;
            var camera0 = CreateTrackedCamera("Task10_1_Mixed_Cam0");
            var camera1 = CreateTrackedCamera("Task10_1_Mixed_Cam1");
            var rt2 = CreateTrackedRenderTexture("Task10_1_Mixed_RT2");
            var rt3 = CreateTrackedRenderTexture("Task10_1_Mixed_RT3");

            api.AssignCamera(0, policy.Resolve(0), camera0);
            api.AssignCamera(1, policy.Resolve(1), camera1);
            api.AssignRenderTexture(2, policy.Resolve(2), rt2);
            api.AssignRenderTexture(3, policy.Resolve(3), rt3);
            yield return null;

            var go0 = ResolveSlotGameObject(store, 0);
            var go1 = ResolveSlotGameObject(store, 1);
            var go2 = ResolveSlotGameObject(store, 2);
            var go3 = ResolveSlotGameObject(store, 3);

            Assert.That(go0, Is.Not.Null,
                "Slot 0 (Camera) must back a non-null internal management GameObject (Req 3.2).");
            Assert.That(go1, Is.Not.Null,
                "Slot 1 (Camera) must back a non-null internal management GameObject (Req 3.2).");
            Assert.That(go2, Is.Not.Null,
                "Slot 2 (RenderTexture) must back a non-null internal management GameObject (Req 4.2).");
            Assert.That(go3, Is.Not.Null,
                "Slot 3 (RenderTexture) must back a non-null internal management GameObject (Req 4.2).");

            // 各 GO は互いに独立 (参照が異なる)。1 GO = 1 SpoutSender 原則 (D-5)。
            var allGos = new[] { go0, go1, go2, go3 };
            for (var i = 0; i < allGos.Length; i++)
            {
                for (var j = i + 1; j < allGos.Length; j++)
                {
                    Assert.That(allGos[i], Is.Not.SameAs(allGos[j]),
                        "Each slot must own an independent internal management GameObject (Req 3.7 / 4.8).");
                }
            }

            // 各 GO は DontDestroyOnLoad scene に所属する (Req 5.8)。
            foreach (var go in allGos)
            {
                Assert.That(go.scene.IsValid(), Is.True,
                    "Internal management GameObject must belong to a valid scene (Req 5.8).");
                Assert.That(go.scene.name, Is.EqualTo(DontDestroyOnLoadSceneName),
                    "Each internal management GameObject must reside in the DontDestroyOnLoad scene (Req 5.8 / 7.3).");
            }

            // 命名規則に一致する GameObject はちょうど 4 個。
            AssertResidualNamedGameObjectCount(4);
        }

        // =================================================================
        // Req 5.3 / 5.7: 個別 Release を 4 回行うと Hierarchy 残留がゼロになる
        // =================================================================

        [UnityTest]
        public IEnumerator FourSlotMixed_IndividualRelease_LeavesNoResidualGameObjects()
        {
            var store = CreateStore(out var policy);
            ISpoutSenderStore api = store;
            var camera0 = CreateTrackedCamera("Task10_1_Release_Cam0");
            var camera1 = CreateTrackedCamera("Task10_1_Release_Cam1");
            var rt2 = CreateTrackedRenderTexture("Task10_1_Release_RT2");
            var rt3 = CreateTrackedRenderTexture("Task10_1_Release_RT3");

            api.AssignCamera(0, policy.Resolve(0), camera0);
            api.AssignCamera(1, policy.Resolve(1), camera1);
            api.AssignRenderTexture(2, policy.Resolve(2), rt2);
            api.AssignRenderTexture(3, policy.Resolve(3), rt3);
            yield return null;

            Assume.That(SlotsCount(store), Is.EqualTo(4),
                "Pre-condition: four slots must be registered before per-slot Release.");
            AssertResidualNamedGameObjectCount(4);

            api.Release(0);
            yield return null;
            Assert.That(SlotsContains(store, 0), Is.False,
                "Slot 0 entry must be removed from the registry after Release(0) (Req 5.3).");
            AssertResidualNamedGameObjectCount(3);

            api.Release(1);
            yield return null;
            Assert.That(SlotsContains(store, 1), Is.False,
                "Slot 1 entry must be removed from the registry after Release(1) (Req 5.3).");
            AssertResidualNamedGameObjectCount(2);

            api.Release(2);
            yield return null;
            Assert.That(SlotsContains(store, 2), Is.False,
                "Slot 2 entry must be removed from the registry after Release(2) (Req 5.3).");
            AssertResidualNamedGameObjectCount(1);

            api.Release(3);
            yield return null;
            Assert.That(SlotsContains(store, 3), Is.False,
                "Slot 3 entry must be removed from the registry after Release(3) (Req 5.3).");
            AssertResidualNamedGameObjectCount(0);

            Assert.That(SlotsCount(store), Is.EqualTo(0),
                "Internal registry must be empty after releasing all four slots individually (Req 5.3).");
        }

        // =================================================================
        // Req 5.5 / 5.7: 全件 Dispose で Hierarchy 残留がゼロになる
        // =================================================================

        [UnityTest]
        public IEnumerator FourSlotMixed_DisposeOnce_DestroysAllGameObjectsAndLeavesNoResidual()
        {
            var store = CreateStore(out var policy);
            ISpoutSenderStore api = store;
            var camera0 = CreateTrackedCamera("Task10_1_Dispose_Cam0");
            var camera1 = CreateTrackedCamera("Task10_1_Dispose_Cam1");
            var rt2 = CreateTrackedRenderTexture("Task10_1_Dispose_RT2");
            var rt3 = CreateTrackedRenderTexture("Task10_1_Dispose_RT3");

            api.AssignCamera(0, policy.Resolve(0), camera0);
            api.AssignCamera(1, policy.Resolve(1), camera1);
            api.AssignRenderTexture(2, policy.Resolve(2), rt2);
            api.AssignRenderTexture(3, policy.Resolve(3), rt3);
            yield return null;

            Assume.That(SlotsCount(store), Is.EqualTo(4));
            AssertResidualNamedGameObjectCount(4);

            store.Dispose();
            yield return null;

            Assert.That(SlotsCount(store), Is.EqualTo(0),
                "Internal registry must be cleared after Dispose (Req 5.5).");
            AssertResidualNamedGameObjectCount(0);
        }

        // =================================================================
        // Req 7.4: Play Mode 終了相当 (Facade-driven Dispose) でも Hierarchy 残留がゼロになる
        // =================================================================

        [UnityTest]
        public IEnumerator FourSlotMixed_PlayModeEndDisposalSequence_LeavesNoResidualNamedGameObjects()
        {
            // Facade MonoBehaviour 側 OnDestroy / OnApplicationQuit が Dispose を駆動する想定 (Req 7.4)。
            // 本テストでは Facade 不在のため Dispose の直接呼び出しで Play Mode 終了相当を再現し、
            // Hierarchy 上の命名規則一致 GameObject がゼロになることを検証する。
            var store = CreateStore(out var policy);
            ISpoutSenderStore api = store;

            var camera0 = CreateTrackedCamera("Task10_1_PlayModeEnd_Cam0");
            var rt1 = CreateTrackedRenderTexture("Task10_1_PlayModeEnd_RT1");
            var camera2 = CreateTrackedCamera("Task10_1_PlayModeEnd_Cam2");
            var rt3 = CreateTrackedRenderTexture("Task10_1_PlayModeEnd_RT3");

            api.AssignCamera(0, policy.Resolve(0), camera0);
            api.AssignRenderTexture(1, policy.Resolve(1), rt1);
            api.AssignCamera(2, policy.Resolve(2), camera2);
            api.AssignRenderTexture(3, policy.Resolve(3), rt3);
            yield return null;

            Assume.That(SlotsCount(store), Is.EqualTo(4));
            AssertResidualNamedGameObjectCount(4);

            // Facade 駆動の Dispose を再現。
            store.Dispose();

            // 1 フレーム + さらに 1 フレーム待つ。Object.Destroy の遅延および
            // SceneManagement のクリーンアップキューを跨いでも残留が無いことを確認する。
            yield return null;
            yield return null;

            AssertResidualNamedGameObjectCount(0);
        }

        // =================================================================
        // Req 3.7 / 4.8 / 6.4: ミラー送出 — 同一 Camera を 2 論理番号にアサインしたときの独立性 + spoutName 差異
        // =================================================================

        [UnityTest]
        public IEnumerator MirrorSameCameraToTwoSlots_HasIndependentGameObjectsInDontDestroyOnLoadAndDistinctSpoutNames()
        {
            var store = CreateStore(out var policy);
            ISpoutSenderStore api = store;
            var sharedCamera = CreateTrackedCamera("Task10_1_Mirror_SharedCamera");

            api.AssignCamera(10, policy.Resolve(10), sharedCamera);
            api.AssignCamera(11, policy.Resolve(11), sharedCamera);
            yield return null;

            var sender10 = ResolveSlotSender(store, 10);
            var sender11 = ResolveSlotSender(store, 11);
            Assert.That(sender10, Is.Not.Null,
                "Mirror slot 10 must register a SpoutSender (Req 3.7).");
            Assert.That(sender11, Is.Not.Null,
                "Mirror slot 11 must register a SpoutSender (Req 3.7).");

            var go10 = ((Component)sender10).gameObject;
            var go11 = ((Component)sender11).gameObject;
            Assert.That(go10, Is.Not.Null);
            Assert.That(go11, Is.Not.Null);
            Assert.That(go10, Is.Not.SameAs(go11),
                "Mirroring the same Camera to two displayIndex values must yield two independent GameObjects (Req 3.7、1 GO = 1 SpoutSender 原則 D-5).");

            Assert.That(go10.scene.name, Is.EqualTo(DontDestroyOnLoadSceneName),
                "Mirrored slot 10 GameObject must reside in DontDestroyOnLoad (Req 5.8).");
            Assert.That(go11.scene.name, Is.EqualTo(DontDestroyOnLoadSceneName),
                "Mirrored slot 11 GameObject must reside in DontDestroyOnLoad (Req 5.8).");

            var spoutName10 = GetMember<string>(sender10, "spoutName");
            var spoutName11 = GetMember<string>(sender11, "spoutName");
            Assert.That(spoutName10, Is.EqualTo(policy.Resolve(10)),
                "Mirror slot 10 spoutName must match policy.Resolve(10) (Req 6.1 / 6.2).");
            Assert.That(spoutName11, Is.EqualTo(policy.Resolve(11)),
                "Mirror slot 11 spoutName must match policy.Resolve(11) (Req 6.1 / 6.2).");
            Assert.That(spoutName10, Is.Not.EqualTo(spoutName11),
                "Distinct displayIndex must yield distinct spoutNames during mirroring (Req 3.7 / 6.4).");

            // 同一 Camera を共有していること (D-3 ミラー送出)。
            var src10 = GetMember<Camera>(sender10, "sourceCamera");
            var src11 = GetMember<Camera>(sender11, "sourceCamera");
            Assert.That(src10, Is.SameAs(sharedCamera));
            Assert.That(src11, Is.SameAs(sharedCamera));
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

        private RenderTexture CreateTrackedRenderTexture(string name)
        {
            var rt = new RenderTexture(64, 64, 0, RenderTextureFormat.ARGB32) { name = name };
            // 本ラッパー層は RenderTexture を破棄しない契約 (Req 8.5) のため、テスト側で破棄する。
            _unityObjectsToCleanup.Add(rt);
            return rt;
        }

        /// <summary>
        /// 命名規則 <c>"RuntimeDisplaySelector.SpoutSender[*]"</c> に一致し、有効な scene に所属する
        /// GameObject 数をカウントし、<paramref name="expected"/> と一致することを検証する。
        /// fake-null は <see cref="UnityEngine.Object"/> の比較で除外する (Req 5.7 残留検査の基本作法)。
        /// </summary>
        private static void AssertResidualNamedGameObjectCount(int expected)
        {
            var found = CountResidualNamedGameObjects();
            Assert.That(found, Is.EqualTo(expected),
                "Residual GameObject count for 'RuntimeDisplaySelector.SpoutSender[*]' must equal " +
                expected + " (Req 5.7 / 7.4). Found " + found + ".");
        }

        private static int CountResidualNamedGameObjects()
        {
            var allGameObjects = Resources.FindObjectsOfTypeAll<GameObject>();
            var found = 0;
            foreach (var go in allGameObjects)
            {
                if (go == null) continue; // fake-null 除外
                if (!go.scene.IsValid()) continue; // Asset / Prefab 除外
                if (!StartsWithSenderPrefix(go.name)) continue;
                found++;
            }
            return found;
        }

        private static bool StartsWithSenderPrefix(string name)
        {
            // GameObject 命名は "RuntimeDisplaySelector.SpoutSender[{int}]" 固定 (KlakSpoutSenderHost)。
            return !string.IsNullOrEmpty(name) && name.StartsWith("RuntimeDisplaySelector.SpoutSender[", StringComparison.Ordinal);
        }

        private static GameObject ResolveSlotGameObject(KlakSpoutSenderStore store, int displayIndex)
        {
            var sender = ResolveSlotSender(store, displayIndex);
            if (sender == null)
            {
                return null;
            }
            return ((Component)sender).gameObject;
        }

        /// <summary>
        /// 内部レジストリ <c>_slots</c> に登録されたスロットから
        /// <c>Klak.Spout.SpoutSender</c> 相当のコンポーネント参照を取り出す。
        /// 公開 API には KlakSpout 型を露出させない (Req 2.1) ため、
        /// 直接フィールド参照を経由してテストでのみ取得する。
        /// </summary>
        private static object ResolveSlotSender(KlakSpoutSenderStore store, int displayIndex)
        {
            Assert.That(store, Is.Not.Null);

            var slotsField = typeof(KlakSpoutSenderStore).GetField(
                "_slots",
                BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.That(slotsField, Is.Not.Null,
                "KlakSpoutSenderStore must hold an internal '_slots' dictionary (design.md).");

            var slotsAsDict = slotsField.GetValue(store) as System.Collections.IDictionary;
            Assert.That(slotsAsDict, Is.Not.Null,
                "KlakSpoutSenderStore._slots must be a generic Dictionary<int, SpoutSenderSlot> (design.md).");

            if (!slotsAsDict.Contains(displayIndex))
            {
                return null;
            }

            var slot = slotsAsDict[displayIndex];
            Assert.That(slot, Is.Not.Null);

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
                "KlakSpoutSenderHost.Sender property must be defined (design.md).");

            return senderProp.GetValue(host);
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
    }
}
