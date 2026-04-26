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
    /// タスク 6.1 (テスト先行記述) で追加された <see cref="KlakSpoutSenderStore"/> の
    /// Camera モードアサイン仕様検証群。
    /// <para>
    /// 本ファイルは以下の契約を固定する (Req 3 / Req 6 抜粋):
    /// </para>
    /// <list type="bullet">
    ///   <item>
    ///     <c>AssignCamera</c> に <see langword="null"/> Camera を渡すと
    ///     <see cref="ArgumentNullException"/> が投げられる (Req 3.5)。
    ///   </item>
    ///   <item>
    ///     成功時に (a) <c>DontDestroyOnLoad</c> 下に内部管理 GameObject が 1 個生成される
    ///     (Req 3.2 / 3.3 / 5.8)、(b) <c>SpoutSender.captureMethod</c> が
    ///     <c>CaptureMethod.Camera</c> かつ <c>sourceCamera</c> が引数 Camera と同一参照である
    ///     (Req 3.1 / 3.4)、(c) <c>spoutName</c> が <see cref="SenderNamingPolicy.Resolve(int)"/>
    ///     で解決された値と一致する (Req 6.1 / 6.2)。
    ///   </item>
    ///   <item>
    ///     ミラー送出: 同一 Camera を <c>displayIndex = 0</c> と <c>displayIndex = 1</c> に
    ///     並行アサインすると、独立した内部管理 GameObject が 2 個生成され、それぞれの
    ///     <c>spoutName</c> が異なる値 (各論理番号に対応するポリシー解決結果) を持つ
    ///     (Req 3.7 / 6.4)。
    ///   </item>
    /// </list>
    /// </summary>
    /// <remarks>
    /// <para>
    /// 期待 API (Camera モード本体実装) はタスク 6.2 で実装される。本ファイル単体で
    /// Test Runner を実行した場合、Camera 入力検証以外のケースは現状の
    /// <see cref="NotImplementedException"/> 経路により Red になることが
    /// 観測可能な完了状態である (タスク 6.1 の TDD Red フェーズ)。
    /// </para>
    /// <para>
    /// テストアセンブリは <c>Klak.Spout</c> を直接参照しないため、
    /// <c>Klak.Spout.SpoutSender</c> および <c>Klak.Spout.CaptureMethod</c> 型は
    /// リフレクションで解決する (KlakSpout 型の漏出禁止 (Req 2.1) を周辺テストでも一貫させる)。
    /// 内部レジストリ <c>_slots</c> および内部型 <c>SpoutSenderSlot</c> /
    /// <c>KlakSpoutSenderHost</c> もリフレクションで操作する。
    /// </para>
    /// </remarks>
    public sealed class KlakSpoutSenderStoreAssignCameraPlayModeTests
    {
        private const string KlakSpoutSenderTypeFullName = "Klak.Spout.SpoutSender";
        private const string KlakSpoutCaptureMethodTypeFullName = "Klak.Spout.CaptureMethod";
        private const string KlakSpoutAssemblyName = "Klak.Spout.Runtime";
        private const string DontDestroyOnLoadSceneName = "DontDestroyOnLoad";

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

            // Dispose で内部管理 GameObject も破棄される想定 (Req 5.5 / 5.7) だが、
            // 6.2 未実装段階では破棄されない可能性があるため保険として外部 GameObject ともども明示破棄する。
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
        // Req 3.5: null Camera は ArgumentNullException
        // =================================================================

        [Test]
        public void AssignCamera_NullCamera_ThrowsArgumentNullException()
        {
            var store = CreateStore(out _);
            ISpoutSenderStore api = store;

            Assert.Throws<ArgumentNullException>(
                () => api.AssignCamera(0, "TestSender_Task6_1_NullCamera", null),
                "AssignCamera must reject a null Camera argument with ArgumentNullException (Req 3.5).");
        }

        // =================================================================
        // Req 3.2 / 3.3 / 5.8: 成功時に DontDestroyOnLoad 下の内部 GO が 1 個生成される
        // =================================================================

        [UnityTest]
        public IEnumerator AssignCamera_Success_PlacesSingleInternalGameObjectInDontDestroyOnLoad()
        {
            const int displayIndex = 0;
            var store = CreateStore(out var policy);
            ISpoutSenderStore api = store;
            var camera = CreateTrackedCamera("Task6_1_Success_GO_TestCamera");

            api.AssignCamera(displayIndex, policy.Resolve(displayIndex), camera);
            yield return null;

            var sender = ResolveSlotSender(store, displayIndex);
            Assert.That(sender, Is.Not.Null,
                "AssignCamera success path must register a slot exposing a SpoutSender for the displayIndex (Req 3.2 / 5.1).");

            var senderAsComponent = sender as Component;
            Assert.That(senderAsComponent, Is.Not.Null,
                "Klak.Spout.SpoutSender must derive from UnityEngine.Component.");

            var go = senderAsComponent.gameObject;
            Assert.That(go, Is.Not.Null,
                "Internal management GameObject must exist after AssignCamera (Req 3.2).");
            Assert.That(go.scene.IsValid(), Is.True,
                "Internal management GameObject must belong to a valid scene.");
            Assert.That(go.scene.name, Is.EqualTo(DontDestroyOnLoadSceneName),
                "Internal management GameObject must reside in the DontDestroyOnLoad scene immediately after AssignCamera (Req 3.3 / 5.8).");
        }

        // =================================================================
        // Req 3.1: captureMethod == Camera, sourceCamera == 引数 Camera
        // =================================================================

        [UnityTest]
        public IEnumerator AssignCamera_Success_SetsCaptureMethodCameraAndSourceCamera()
        {
            const int displayIndex = 0;
            var store = CreateStore(out var policy);
            ISpoutSenderStore api = store;
            var camera = CreateTrackedCamera("Task6_1_Success_CaptureMethod_TestCamera");

            api.AssignCamera(displayIndex, policy.Resolve(displayIndex), camera);
            yield return null;

            var sender = ResolveSlotSender(store, displayIndex);
            Assert.That(sender, Is.Not.Null);

            // Pipeline 別のアサート (Amendment A1 / D-9):
            // SRP 経路 → captureMethod == Camera / sourceCamera == camera
            // Built-in 経路 → captureMethod == Texture / sourceTexture is RenderTexture (proxy 経由)
            RenderPipelineTestHelper.AssertCameraInputApplied(
                sender, camera,
                contextHint: "AssignCamera_Success_SetsCaptureMethodCameraAndSourceCamera");
        }

        // =================================================================
        // Req 6.1 / 6.2: spoutName == policy.Resolve(displayIndex)
        // =================================================================

        [UnityTest]
        public IEnumerator AssignCamera_Success_SetsSpoutNameToPolicyResolveResult()
        {
            const int displayIndex = 0;
            var store = CreateStore(out var policy);
            ISpoutSenderStore api = store;
            var camera = CreateTrackedCamera("Task6_1_Success_SpoutName_TestCamera");

            api.AssignCamera(displayIndex, policy.Resolve(displayIndex), camera);
            yield return null;

            var sender = ResolveSlotSender(store, displayIndex);
            Assert.That(sender, Is.Not.Null);

            var spoutName = GetMember<string>(sender, "spoutName");

            // 命名決定性 (Req 6.4): 同一 policy・同一 displayIndex で再度呼び出しても同じ結果。
            var expected = policy.Resolve(displayIndex);
            Assert.That(spoutName, Is.EqualTo(expected),
                "AssignCamera must set SpoutSender.spoutName to the value resolved by SenderNamingPolicy.Resolve(displayIndex) (Req 6.1 / 6.2).");
        }

        // =================================================================
        // Req 3.7 / 6.4: ミラー送出 — 同一 Camera を 2 つの displayIndex に並行アサイン
        // =================================================================

        [UnityTest]
        public IEnumerator AssignCamera_MirrorSameCameraToTwoDisplayIndices_CreatesIndependentGameObjectsAndDistinctSpoutNames()
        {
            var store = CreateStore(out var policy);
            ISpoutSenderStore api = store;
            var camera = CreateTrackedCamera("Task6_1_Mirror_TestCamera");

            api.AssignCamera(0, policy.Resolve(0), camera);
            api.AssignCamera(1, policy.Resolve(1), camera);
            yield return null;

            var sender0 = ResolveSlotSender(store, 0);
            var sender1 = ResolveSlotSender(store, 1);
            Assert.That(sender0, Is.Not.Null,
                "Slot for displayIndex=0 must register an attached SpoutSender (Req 3.7).");
            Assert.That(sender1, Is.Not.Null,
                "Slot for displayIndex=1 must register an attached SpoutSender (Req 3.7).");

            var go0 = ((Component)sender0).gameObject;
            var go1 = ((Component)sender1).gameObject;

            Assert.That(go0, Is.Not.Null);
            Assert.That(go1, Is.Not.Null);
            Assert.That(go0, Is.Not.SameAs(go1),
                "Mirroring the same Camera to multiple displayIndex must yield independent internal management GameObjects (Req 3.7、1 GO = 1 SpoutSender 原則 D-5)。");
            Assert.That(go0.scene.name, Is.EqualTo(DontDestroyOnLoadSceneName),
                "Each mirrored GO must reside in DontDestroyOnLoad (Req 5.8).");
            Assert.That(go1.scene.name, Is.EqualTo(DontDestroyOnLoadSceneName),
                "Each mirrored GO must reside in DontDestroyOnLoad (Req 5.8).");

            // 同一 Camera を共有していることを確認する (D-3 ミラー送出)。
            // Pipeline 別のアサート (Amendment A1 / D-9):
            // SRP 経路 → 各 slot の sourceCamera が同一 camera を指す
            // Built-in 経路 → 各 slot は独立した proxy intermediate RT を sourceTexture として持ち、
            //                 入力 camera は両 slot 共通 (Camera 自身は 1 回だけ targetTexture 張替え)
            RenderPipelineTestHelper.AssertCameraInputApplied(
                sender0, camera,
                contextHint: "Mirror slot 0 (displayIndex=0)");
            RenderPipelineTestHelper.AssertCameraInputApplied(
                sender1, camera,
                contextHint: "Mirror slot 1 (displayIndex=1)");

            var spoutName0 = GetMember<string>(sender0, "spoutName");
            var spoutName1 = GetMember<string>(sender1, "spoutName");
            Assert.That(spoutName0, Is.EqualTo(policy.Resolve(0)),
                "Mirrored slot 0 must use the spoutName resolved by policy.Resolve(0) (Req 6.1 / 6.2).");
            Assert.That(spoutName1, Is.EqualTo(policy.Resolve(1)),
                "Mirrored slot 1 must use the spoutName resolved by policy.Resolve(1) (Req 6.1 / 6.2).");
            Assert.That(spoutName0, Is.Not.EqualTo(spoutName1),
                "Distinct displayIndex must yield distinct spoutNames per the naming policy (Req 6.4 / 3.7).");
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
            // テスト用 Camera は disposed-by-test として GameObject 経由で破棄する
            // (本ラッパー層は Camera を破棄しない契約 (Req 8.4) を遵守)。
            _gameObjectsToCleanup.Add(go);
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
                "KlakSpoutSenderStore must hold an internal '_slots' dictionary as registry (design.md KlakSpoutSenderStore)。");

            var slotsValue = slotsField.GetValue(store);
            Assert.That(slotsValue, Is.Not.Null,
                "KlakSpoutSenderStore._slots must be initialized in the constructor (Req 5.1)。");

            var slotsAsDict = slotsValue as System.Collections.IDictionary;
            Assert.That(slotsAsDict, Is.Not.Null,
                "KlakSpoutSenderStore._slots must be a generic Dictionary<int, SpoutSenderSlot> (design.md)。");

            if (!slotsAsDict.Contains(displayIndex))
            {
                return null;
            }

            var slot = slotsAsDict[displayIndex];
            Assert.That(slot, Is.Not.Null,
                "Registered slot for displayIndex " + displayIndex + " must be a non-null SpoutSenderSlot.");

            // SpoutSenderSlot._host (private) → KlakSpoutSenderHost.Sender (internal) を辿る。
            var slotType = slot.GetType();
            var hostField = slotType.GetField(
                "_host",
                BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.That(hostField, Is.Not.Null,
                "SpoutSenderSlot must hold an internal '_host' field referencing KlakSpoutSenderHost (design.md)。");

            var host = hostField.GetValue(slot);
            Assert.That(host, Is.Not.Null,
                "SpoutSenderSlot._host must be non-null after slot construction (design.md)。");

            var senderProp = host.GetType().GetProperty(
                "Sender",
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.That(senderProp, Is.Not.Null,
                "KlakSpoutSenderHost.Sender property must be defined (design.md KlakSpoutSenderHost)。");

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
    }
}
