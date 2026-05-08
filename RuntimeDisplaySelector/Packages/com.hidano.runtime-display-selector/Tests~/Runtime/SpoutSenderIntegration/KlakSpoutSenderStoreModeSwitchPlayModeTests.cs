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
    /// <see cref="KlakSpoutSenderStore"/> の Camera ↔ Texture モード切替および同モード再アサイン時の
    /// 観測等価性検証群 (Req 3.6 / 4.5 / 4.6 / 5.2 + Amendment A2 / D-10)。
    /// <para>
    /// 本ファイルは以下の不変条件を固定する:
    /// </para>
    /// <list type="bullet">
    ///   <item>
    ///     同一 <c>displayIndex</c> に対して <see cref="KlakSpoutSenderStore.AssignCamera"/>
    ///     → <see cref="KlakSpoutSenderStore.AssignRenderTexture"/> を連続で呼ぶと、
    ///     <c>captureMethod</c> が <c>CaptureMethod.Texture</c> に切り替わり、
    ///     <c>sourceTexture</c> が新規 RenderTexture を指す (Req 4.6)。
    ///   </item>
    ///   <item>
    ///     <see cref="KlakSpoutSenderStore.AssignRenderTexture"/> →
    ///     <see cref="KlakSpoutSenderStore.AssignCamera"/> でも対称に
    ///     <c>captureMethod</c> が <c>CaptureMethod.Camera</c> に切り替わる (Req 4.6 / Amendment A1 で
    ///     Built-in 経路は <c>Texture</c> モードへフォールバック)。
    ///   </item>
    ///   <item>
    ///     同モード内での再アサイン (Camera → 別 Camera) で <c>sourceCamera</c> /
    ///     <c>sourceTexture</c> 観測値が新入力に切替わる (Req 3.6)。
    ///   </item>
    ///   <item>
    ///     同モード内での再アサイン (RenderTexture → 別 RenderTexture) で <c>sourceTexture</c>
    ///     観測値が新入力に切替わる (Req 4.5)。
    ///   </item>
    ///   <item>
    ///     モード切替 / 同モード再アサインのいずれにおいても、対象 <c>displayIndex</c> に対応する
    ///     内部管理 GameObject の数は次フレーム時点で常に 1 個である
    ///     (1 GO = 1 SpoutSender 原則 D-5 / Req 5.2 invariant)。
    ///   </item>
    ///   <item>
    ///     <b>Amendment A2 (D-10) Slot reuse:</b> 既存スロットの GameObject + native SpoutSender が
    ///     alive な場合、再アサインは GameObject を破棄せず in-place でプロパティ書き換えのみで
    ///     再構成する。観測可能な挙動 (<c>Contains</c> 真、新入力ソース、内部 GO 数 1) は
    ///     旧解放→新生成経路と同一。本テスト群は「<c>secondGo == firstGo</c>」(slot reuse) でも
    ///     「<c>secondGo != firstGo</c>」(recovery 経路など) でも上記観測等価性を満たすことを
    ///     アサートする。
    ///   </item>
    /// </list>
    /// </summary>
    /// <remarks>
    /// <para>
    /// 再アサインの観測には 1 フレームの待機 (<c>yield return null</c>) が必要である。
    /// <see cref="UnityEngine.Object.Destroy(UnityEngine.Object)"/> は遅延実行されるため、
    /// 旧 GameObject の破棄 (Unity fake-null 判定) は次フレーム以降に観測可能となる。
    /// </para>
    /// <para>
    /// テストアセンブリは <c>Klak.Spout</c> を直接参照しないため、
    /// <c>Klak.Spout.SpoutSender</c> および <c>Klak.Spout.CaptureMethod</c> 型は
    /// リフレクションで解決する (KlakSpout 型の漏出禁止 (Req 2.1) を周辺テストでも一貫させる)。
    /// 内部レジストリ <c>_slots</c> および内部型 <c>SpoutSenderSlot</c> /
    /// <c>KlakSpoutSenderHost</c> もリフレクションで操作する。
    /// </para>
    /// <para>
    /// タスク 8.2 (<c>Release</c> / <c>Dispose</c> ライフサイクル) 未実装段階のため、
    /// テスト終了時のクリーンアップは内部スロットの <c>Release</c> をリフレクション経由で
    /// 直接呼び出すヘルパで担保する。
    /// </para>
    /// </remarks>
    public sealed class KlakSpoutSenderStoreModeSwitchPlayModeTests
    {
        private const string KlakSpoutCaptureMethodTypeFullName = "Klak.Spout.CaptureMethod";
        private const string KlakSpoutAssemblyName = "Klak.Spout.Runtime";
        private const string GameObjectNameFormat = "RuntimeDisplaySelector.SpoutSender[{0}]";

        private readonly List<KlakSpoutSenderStore> _storesToCleanup = new List<KlakSpoutSenderStore>();
        private readonly List<UnityEngine.Object> _unityObjectsToCleanup = new List<UnityEngine.Object>();

        [UnityTearDown]
        public IEnumerator UnityTearDown()
        {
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
        // Req 4.6: Camera → Texture モード切替
        // =================================================================

        [UnityTest]
        public IEnumerator Reassign_CameraToTexture_SwitchesCaptureMethodToTextureAndPointsToNewRenderTexture()
        {
            // Amendment A2 (D-10): slot reuse により旧 GO は破棄されず in-place でプロパティ書き換え。
            // 観測等価性: captureMethod = Texture / sourceTexture = 新 RT / GO 数 = 1。
            const int displayIndex = 70;
            var policy = new RecordingSenderNamingPolicy();
            var store = CreateStore(policy);
            ISpoutSenderStore api = store;
            var camera = CreateTrackedCamera("Task7_3_CamToTex_Camera");
            var renderTexture = CreateTrackedRenderTexture("Task7_3_CamToTex_RT");

            api.AssignCamera(displayIndex, policy.Resolve(displayIndex), camera);
            yield return null;

            var firstSender = ResolveSlotSender(store, displayIndex);
            Assert.That(firstSender, Is.Not.Null,
                "Initial AssignCamera must register a slot for the displayIndex.");

            api.AssignRenderTexture(displayIndex, policy.Resolve(displayIndex), renderTexture);
            yield return null;

            var secondSender = ResolveSlotSender(store, displayIndex);
            Assert.That(secondSender, Is.Not.Null,
                "After Camera → Texture switch, the slot for the displayIndex must remain registered (Req 4.6 / 5.1).");
            var secondGo = ((Component)secondSender).gameObject;
            Assert.That(secondGo, Is.Not.Null,
                "Switched slot must keep an alive internal management GameObject (Req 4.6 + Amendment A2).");

            // Amendment A2: 旧 GO の破棄をアサートしない (slot reuse では同一 GO が保持される)。
            // 代わりに観測等価性 (captureMethod / sourceTexture / 内部 GO 数) を確認する。

            var captureMethod = GetMember<object>(secondSender, "captureMethod");
            var expectedTexture = ResolveCaptureMethodValue("Texture");
            Assert.That(captureMethod, Is.EqualTo(expectedTexture),
                "captureMethod must be switched to CaptureMethod.Texture after Camera → Texture (Req 4.6).");

            var sourceTexture = GetMember<Texture>(secondSender, "sourceTexture");
            Assert.That(sourceTexture, Is.SameAs(renderTexture),
                "Switched slot must reference the new RenderTexture (Req 4.1 / 4.6).");

            AssertExactlyOneInternalGameObject(displayIndex);
        }

        // =================================================================
        // Req 4.6: Texture → Camera モード切替
        // =================================================================

        [UnityTest]
        public IEnumerator Reassign_TextureToCamera_SwitchesCaptureMethodAndPointsToNewCameraInputPerRenderPipeline()
        {
            // Amendment A2 (D-10): slot reuse により旧 GO は破棄されず in-place で書き換え。
            // Amendment A1 (D-9): Built-in 経路では captureMethod は Camera ではなく Texture (proxy 経由)。
            const int displayIndex = 71;
            var policy = new RecordingSenderNamingPolicy();
            var store = CreateStore(policy);
            ISpoutSenderStore api = store;
            var renderTexture = CreateTrackedRenderTexture("Task7_3_TexToCam_RT");
            var camera = CreateTrackedCamera("Task7_3_TexToCam_Camera");

            api.AssignRenderTexture(displayIndex, policy.Resolve(displayIndex), renderTexture);
            yield return null;

            var firstSender = ResolveSlotSender(store, displayIndex);
            Assert.That(firstSender, Is.Not.Null);

            api.AssignCamera(displayIndex, policy.Resolve(displayIndex), camera);
            yield return null;

            var secondSender = ResolveSlotSender(store, displayIndex);
            Assert.That(secondSender, Is.Not.Null,
                "After Texture → Camera switch, the slot for the displayIndex must remain registered (Req 4.6 / 5.1).");
            var secondGo = ((Component)secondSender).gameObject;
            Assert.That(secondGo, Is.Not.Null,
                "Switched slot must keep an alive internal management GameObject (Req 4.6 + Amendment A2).");

            // Pipeline 別アサート (Amendment A1 / D-9):
            //  SRP 経路 → captureMethod == Camera / sourceCamera == camera
            //  Built-in 経路 → captureMethod == Texture / sourceTexture is RenderTexture (proxy 経由)
            RenderPipelineTestHelper.AssertCameraInputApplied(
                secondSender, camera,
                contextHint: "Reassign_TextureToCamera (Req 3.1 / 4.6 + Amendment A1)");

            AssertExactlyOneInternalGameObject(displayIndex);
        }

        // =================================================================
        // Req 3.6: 同モード内再アサイン (Camera → 別 Camera)
        // =================================================================

        [UnityTest]
        public IEnumerator Reassign_CameraToDifferentCamera_PointsToNewCameraInputPerRenderPipeline()
        {
            // Amendment A2 (D-10): slot reuse により旧 GO は破棄されず in-place で書き換え。
            // Amendment A1 (D-9): Built-in 経路では sourceCamera ではなく proxy 経由の sourceTexture。
            const int displayIndex = 72;
            var policy = new RecordingSenderNamingPolicy();
            var store = CreateStore(policy);
            ISpoutSenderStore api = store;
            var firstCamera = CreateTrackedCamera("Task7_3_CamReassign_First");
            var secondCamera = CreateTrackedCamera("Task7_3_CamReassign_Second");

            api.AssignCamera(displayIndex, policy.Resolve(displayIndex), firstCamera);
            yield return null;

            var firstSender = ResolveSlotSender(store, displayIndex);
            Assert.That(firstSender, Is.Not.Null);

            api.AssignCamera(displayIndex, policy.Resolve(displayIndex), secondCamera);
            yield return null;

            var secondSender = ResolveSlotSender(store, displayIndex);
            Assert.That(secondSender, Is.Not.Null);
            var secondGo = ((Component)secondSender).gameObject;
            Assert.That(secondGo, Is.Not.Null,
                "Reassigned slot must keep an alive internal management GameObject (Req 3.6 + Amendment A2).");

            // SRP 経路: sourceCamera が secondCamera を指し、firstCamera を指さないことを確認
            // Built-in 経路: sourceTexture が proxy intermediate RT (RenderTexture) を指す
            RenderPipelineTestHelper.AssertCameraInputApplied(
                secondSender, secondCamera,
                contextHint: "Reassign_CameraToDifferentCamera (Req 3.6 + Amendment A1)");

            // SRP 経路でのみ追加で「旧 Camera 参照は残らない」を確認 (Built-in は sourceCamera を使わないためスキップ)。
            if (!RenderPipelineTestHelper.IsBuiltinPipeline)
            {
                var sourceCamera = RenderPipelineTestHelper.GetMember<Camera>(secondSender, "sourceCamera");
                Assert.That(sourceCamera, Is.Not.SameAs(firstCamera),
                    "Old Camera reference must not survive reassignment (Req 3.6, SRP 経路)。");
            }

            AssertExactlyOneInternalGameObject(displayIndex);
        }

        // =================================================================
        // Req 4.5: 同モード内再アサイン (RenderTexture → 別 RenderTexture)
        // =================================================================

        [UnityTest]
        public IEnumerator Reassign_RenderTextureToDifferentRenderTexture_PointsToNewRenderTextureInput()
        {
            // Amendment A2 (D-10): slot reuse により旧 GO は破棄されず in-place で書き換え。
            // RT モード再アサインは Pipeline 別分岐なし (常に Texture モード)。
            const int displayIndex = 73;
            var policy = new RecordingSenderNamingPolicy();
            var store = CreateStore(policy);
            ISpoutSenderStore api = store;
            var firstRenderTexture = CreateTrackedRenderTexture("Task7_3_RTReassign_First");
            var secondRenderTexture = CreateTrackedRenderTexture("Task7_3_RTReassign_Second");

            api.AssignRenderTexture(displayIndex, policy.Resolve(displayIndex), firstRenderTexture);
            yield return null;

            var firstSender = ResolveSlotSender(store, displayIndex);
            Assert.That(firstSender, Is.Not.Null);

            api.AssignRenderTexture(displayIndex, policy.Resolve(displayIndex), secondRenderTexture);
            yield return null;

            var secondSender = ResolveSlotSender(store, displayIndex);
            Assert.That(secondSender, Is.Not.Null);
            var secondGo = ((Component)secondSender).gameObject;
            Assert.That(secondGo, Is.Not.Null,
                "Reassigned slot must keep an alive internal management GameObject (Req 4.5 + Amendment A2).");

            var captureMethod = GetMember<object>(secondSender, "captureMethod");
            var expectedTexture = ResolveCaptureMethodValue("Texture");
            Assert.That(captureMethod, Is.EqualTo(expectedTexture),
                "Same-mode reassignment must keep captureMethod == CaptureMethod.Texture (Req 4.5).");

            var sourceTexture = GetMember<Texture>(secondSender, "sourceTexture");
            Assert.That(sourceTexture, Is.SameAs(secondRenderTexture),
                "Reassigned slot must reference the new RenderTexture (Req 4.5).");
            Assert.That(sourceTexture, Is.Not.SameAs(firstRenderTexture),
                "Old RenderTexture reference must not survive the reassignment (Req 4.5)。");

            AssertExactlyOneInternalGameObject(displayIndex);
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
            // テスト用 Camera は GameObject 経由で破棄する
            // (本ラッパー層は Camera を破棄しない契約 — Req 8.4)。
            _unityObjectsToCleanup.Add(go);
            return camera;
        }

        private RenderTexture CreateTrackedRenderTexture(string name)
        {
            var rt = new RenderTexture(64, 64, 0, RenderTextureFormat.ARGB32) { name = name };
            // 本ラッパー層は RenderTexture を破棄しない契約 (Req 8.5) のため、
            // テスト側で明示的に破棄する。
            _unityObjectsToCleanup.Add(rt);
            return rt;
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
                "' must remain after reassignment (Req 5.2 invariant). Found " + found + ".");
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

        private static object ResolveCaptureMethodValue(string enumName)
        {
            var captureMethodType = ResolveType(KlakSpoutCaptureMethodTypeFullName, KlakSpoutAssemblyName);
            Assert.That(captureMethodType, Is.Not.Null,
                "Klak.Spout.CaptureMethod must be resolvable via the Klak.Spout assembly that the Runtime asmdef references.");
            Assert.That(captureMethodType.IsEnum, Is.True,
                "Klak.Spout.CaptureMethod must be an enum type.");
            return Enum.Parse(captureMethodType, enumName);
        }

        private static Type ResolveType(string fullName, string assemblyName)
        {
            var direct = Type.GetType(fullName + ", " + assemblyName);
            if (direct != null) return direct;
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (asm.GetName().Name != assemblyName) continue;
                var type = asm.GetType(fullName, throwOnError: false, ignoreCase: false);
                if (type != null) return type;
            }
            return null;
        }

        /// <summary>
        /// 8.2 未実装段階のテストクリーンアップ用ヘルパ。
        /// <c>_slots</c> に登録された全スロットの <c>Release</c> をリフレクション経由で呼び出し、
        /// 内部管理 GameObject を破棄する。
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
