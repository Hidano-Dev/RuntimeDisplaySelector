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
    /// タスク 4.1 (テスト先行記述) で追加された <c>SpoutSenderSlot</c> の PlayMode 仕様検証群。
    /// <c>ApplyCamera</c> / <c>ApplyTexture</c> によるモード適用 (<c>captureMethod</c> /
    /// <c>sourceCamera</c> / <c>sourceTexture</c> / <c>spoutName</c> の反映)、ならびに
    /// <c>Release</c> 呼び出し後の関連 <see cref="UnityEngine.GameObject"/> 破棄と再利用不可状態を固定する
    /// (Req 3.1 / 3.4 / 4.1 / 4.3 / 4.7 / 5.3 / 5.7、design.md SpoutSenderSlot)。
    /// </summary>
    /// <remarks>
    /// <para>
    /// 期待 API (内部 <c>(KlakSpoutSenderHost, int)</c> 相当のコンストラクタ・<c>ApplyCamera</c> /
    /// <c>ApplyTexture</c> / <c>Release</c> メソッド) はタスク 4.2 で実装される。本ファイル単体で
    /// Test Runner を実行した場合は Red になることが観測可能な完了状態である
    /// (タスク 4.1 の TDD Red フェーズ)。
    /// </para>
    /// <para>
    /// テストアセンブリは <c>Klak.Spout</c> を直接参照しないため、<c>Klak.Spout.SpoutSender</c> および
    /// <c>Klak.Spout.CaptureMethod</c> 型はリフレクションで解決する (KlakSpout 型の漏出禁止 (Req 2.1) を
    /// 周辺テストでも一貫させる)。内部型 <c>SpoutSenderSlot</c> / <c>KlakSpoutSenderHost</c> も同様に
    /// リフレクションで操作することで、既存テスト群のコンパイルを破壊せずに Red 状態を表現する。
    /// </para>
    /// <para>
    /// 負テストとして <c>CaptureMethod.GameView</c> が <c>ApplyCamera</c> / <c>ApplyTexture</c> いずれの
    /// 経路でも設定されないこと (Req 4.7) を固定する。
    /// </para>
    /// </remarks>
    public sealed class SpoutSenderSlotPlayModeTests
    {
        private const string SlotTypeFullName = "Hidano.RuntimeDisplaySelector.Internal.SpoutSenderSlot";
        private const string HostTypeFullName = "Hidano.RuntimeDisplaySelector.Internal.KlakSpoutSenderHost";
        private const string RuntimeAssemblyName = "Hidano.RuntimeDisplaySelector";
        private const string KlakSpoutSenderTypeFullName = "Klak.Spout.SpoutSender";
        private const string KlakSpoutCaptureMethodTypeFullName = "Klak.Spout.CaptureMethod";
        private const string KlakSpoutAssemblyName = "Klak.Spout.Runtime";

        private readonly List<object> _slotsToCleanup = new List<object>();
        private readonly List<object> _hostsToCleanup = new List<object>();
        private readonly List<GameObject> _gameObjectsToCleanup = new List<GameObject>();
        private readonly List<UnityEngine.Object> _unityObjectsToCleanup = new List<UnityEngine.Object>();

        [UnityTearDown]
        public IEnumerator UnityTearDown()
        {
            foreach (var slot in _slotsToCleanup)
            {
                TryInvokeNoArgMethod(slot, "Release");
            }
            _slotsToCleanup.Clear();

            foreach (var host in _hostsToCleanup)
            {
                TryInvokeNoArgMethod(host, "DestroyHost");
            }
            _hostsToCleanup.Clear();

            foreach (var go in _gameObjectsToCleanup)
            {
                if (go != null) UnityEngine.Object.Destroy(go);
            }
            _gameObjectsToCleanup.Clear();

            foreach (var obj in _unityObjectsToCleanup)
            {
                if (obj != null) UnityEngine.Object.Destroy(obj);
            }
            _unityObjectsToCleanup.Clear();

            yield return null;
        }

        // =================================================================
        // ApplyCamera (Req 3.1 / 3.4 / 5.3 / 5.7)
        // =================================================================

        [UnityTest]
        public IEnumerator ApplyCamera_SetsCaptureMethodAndInputSource_PerRenderPipeline()
        {
            // Pipeline 別のアサート (Amendment A1 / D-9):
            // SRP 経路 → captureMethod == Camera / sourceCamera == camera
            // Built-in 経路 → captureMethod == Texture / sourceTexture is RenderTexture (proxy 経由)
            const int displayIndex = 0;
            const string senderName = "TestSender_DisplayIndex_0_Camera";

            var fixture = CreateSlotFixture(displayIndex);
            var camera = CreateTrackedCamera("ApplyCamera_CaptureMethod_TestCamera");

            InvokeApplyCamera(fixture.Slot, camera, senderName);
            yield return null;

            RenderPipelineTestHelper.AssertCameraInputApplied(
                fixture.Sender, camera,
                contextHint: "ApplyCamera_SetsCaptureMethodAndInputSource_PerRenderPipeline (Req 3.1 + Amendment A1)");
        }

        [UnityTest]
        public IEnumerator ApplyCamera_SetsSpoutNameToInputSenderNameVerbatim()
        {
            const int displayIndex = 2;
            const string senderName = "ResolvedSenderName_DisplayIndex_2_Camera";

            var fixture = CreateSlotFixture(displayIndex);
            var camera = CreateTrackedCamera("ApplyCamera_SpoutName_TestCamera");

            InvokeApplyCamera(fixture.Slot, camera, senderName);
            yield return null;

            var actual = GetMember<string>(fixture.Sender, "spoutName");
            Assert.That(actual, Is.EqualTo(senderName),
                "ApplyCamera must propagate the supplied senderName verbatim to SpoutSender.spoutName (Req 6.2 wired through).");
        }

        // =================================================================
        // ApplyTexture (Req 4.1 / 4.3 / 5.3 / 5.7)
        // =================================================================

        [UnityTest]
        public IEnumerator ApplyTexture_SetsCaptureMethodToTexture()
        {
            const int displayIndex = 3;
            const string senderName = "TestSender_DisplayIndex_3_Texture";

            var fixture = CreateSlotFixture(displayIndex);
            var rt = CreateTrackedRenderTexture("ApplyTexture_CaptureMethod_TestRT");

            InvokeApplyTexture(fixture.Slot, rt, senderName);
            yield return null;

            var actual = GetMember<object>(fixture.Sender, "captureMethod");
            var expected = ResolveCaptureMethodValue("Texture");
            Assert.That(actual, Is.EqualTo(expected),
                "ApplyTexture must set Klak.Spout.SpoutSender.captureMethod to CaptureMethod.Texture (Req 4.1).");
        }

        [UnityTest]
        public IEnumerator ApplyTexture_SetsSourceTextureToInputRenderTexture()
        {
            const int displayIndex = 4;
            const string senderName = "TestSender_DisplayIndex_4_Texture";

            var fixture = CreateSlotFixture(displayIndex);
            var rt = CreateTrackedRenderTexture("ApplyTexture_SourceTexture_TestRT");

            InvokeApplyTexture(fixture.Slot, rt, senderName);
            yield return null;

            var actualSourceTexture = GetMember<Texture>(fixture.Sender, "sourceTexture");
            Assert.That(actualSourceTexture, Is.SameAs(rt),
                "ApplyTexture must wire SpoutSender.sourceTexture to the input RenderTexture reference (Req 4.1).");
        }

        [UnityTest]
        public IEnumerator ApplyTexture_SetsSpoutNameToInputSenderNameVerbatim()
        {
            const int displayIndex = 5;
            const string senderName = "ResolvedSenderName_DisplayIndex_5_Texture";

            var fixture = CreateSlotFixture(displayIndex);
            var rt = CreateTrackedRenderTexture("ApplyTexture_SpoutName_TestRT");

            InvokeApplyTexture(fixture.Slot, rt, senderName);
            yield return null;

            var actual = GetMember<string>(fixture.Sender, "spoutName");
            Assert.That(actual, Is.EqualTo(senderName),
                "ApplyTexture must propagate the supplied senderName verbatim to SpoutSender.spoutName (Req 6.2 wired through).");
        }

        // =================================================================
        // 負テスト: CaptureMethod.GameView は決して設定されない (Req 4.7)
        // =================================================================

        [UnityTest]
        public IEnumerator ApplyCamera_DoesNotSelectCaptureMethodGameView()
        {
            // Req 4.7: SRP 経路でも Built-in fallback 経路でも CaptureMethod.GameView は決して選ばれない。
            // (Built-in 経路でも採用されるのは Texture モード、GameView ではない)
            const int displayIndex = 6;
            const string senderName = "Negative_NoGameView_AfterApplyCamera";

            var fixture = CreateSlotFixture(displayIndex);
            var camera = CreateTrackedCamera("ApplyCamera_NegativeGameView_TestCamera");

            InvokeApplyCamera(fixture.Slot, camera, senderName);
            yield return null;

            var actual = GetMember<object>(fixture.Sender, "captureMethod");
            var gameView = ResolveCaptureMethodValue("GameView");
            Assert.That(actual, Is.Not.EqualTo(gameView),
                "ApplyCamera must never select CaptureMethod.GameView (Req 4.7、SRP / Built-in fallback 共通)。");
        }

        [UnityTest]
        public IEnumerator ApplyTexture_DoesNotSelectCaptureMethodGameView()
        {
            const int displayIndex = 7;
            const string senderName = "Negative_NoGameView_AfterApplyTexture";

            var fixture = CreateSlotFixture(displayIndex);
            var rt = CreateTrackedRenderTexture("ApplyTexture_NegativeGameView_TestRT");

            InvokeApplyTexture(fixture.Slot, rt, senderName);
            yield return null;

            var actual = GetMember<object>(fixture.Sender, "captureMethod");
            var gameView = ResolveCaptureMethodValue("GameView");
            Assert.That(actual, Is.Not.EqualTo(gameView),
                "ApplyTexture must never select CaptureMethod.GameView (Req 4.7、design.md データ契約)。");
        }

        // =================================================================
        // 副作用不在 (Req 8.4) — 入力 Camera のプロパティを書き換えない
        // (タスク 4.2 で 4.1 のテストへ追記する不変)
        // =================================================================

        [UnityTest]
        public IEnumerator ApplyCamera_DoesNotMutateInputCameraProperties()
        {
            // Req 8.4 + Amendment A1 (D-9):
            // - SRP 経路: targetTexture を含む全プロパティを変更しない (従前どおり)
            // - Built-in fallback 経路: targetTexture のみ proxy 構築で変更されるが、
            //   allowHDR / cameraType / rect は変更しない
            const int displayIndex = 12;
            const string senderName = "TestSender_NoCameraMutation";

            var fixture = CreateSlotFixture(displayIndex);
            var camera = CreateTrackedCamera("ApplyCamera_NoCameraMutation_TestCamera");

            // 既知の初期値を設定し、ApplyCamera 通過後にこれらが保たれていることを検証する。
            camera.allowHDR = false;
            camera.targetTexture = null;
            camera.cameraType = CameraType.Game;
            var originalRect = new Rect(0.10f, 0.20f, 0.30f, 0.40f);
            camera.rect = originalRect;

            InvokeApplyCamera(fixture.Slot, camera, senderName);
            yield return null;

            Assert.That(camera.allowHDR, Is.False,
                "ApplyCamera must not modify Camera.allowHDR (Req 8.4 / SRP・Built-in 共通)。");
            Assert.That(camera.cameraType, Is.EqualTo(CameraType.Game),
                "ApplyCamera must not modify Camera.cameraType (Req 8.4 / SRP・Built-in 共通)。");
            Assert.That(camera.rect, Is.EqualTo(originalRect),
                "ApplyCamera must not modify Camera.rect (Req 8.4 / SRP・Built-in 共通)。");

            // targetTexture は Pipeline 別に分岐 (Amendment A1 / D-9):
            //  SRP 経路 → null (= 退避値) のまま不変
            //  Built-in 経路 → proxy が intermediate RT に張り替えるため非 null
            RenderPipelineTestHelper.AssertCameraTargetTextureAfterAssign(
                camera, originalTargetTexture: null,
                contextHint: "ApplyCamera_DoesNotMutateInputCameraProperties (Req 8.4 + Amendment A1)");
        }

        // =================================================================
        // Release (Req 5.3 / 5.7) — 関連 GameObject の破棄と再利用不可状態
        // =================================================================

        [UnityTest]
        public IEnumerator Release_DestroysAssociatedGameObject()
        {
            const int displayIndex = 8;
            const string senderName = "TestSender_DisplayIndex_8_Release";

            var fixture = CreateSlotFixture(displayIndex);
            var camera = CreateTrackedCamera("Release_DestroysGO_TestCamera");
            InvokeApplyCamera(fixture.Slot, camera, senderName);
            yield return null;

            Assume.That(fixture.HostGameObject, Is.Not.Null,
                "Precondition: host GameObject must exist before Release.");

            InvokeRelease(fixture.Slot);

            // Object.Destroy は遅延適用のため次フレーム待機。
            yield return null;

            // Unity の fake-null 判定で「破棄済み」を確認する (== null が true)。
            Assert.That(fixture.HostGameObject == null, Is.True,
                "Release must destroy the associated internal management GameObject (Req 5.3 / 5.7).");
        }

        [UnityTest]
        public IEnumerator Release_AfterRelease_IsIdempotent()
        {
            // タスク 4.1 観測: Release 呼び出し後に再利用不可となること (= 同一 slot の状態遷移は終端)。
            // タスク 4.2 で「Release 呼び出しは複数回発生しても安全 (idempotent)」が固定されるが、
            // 4.1 の時点でも redbox なしに安全に呼び戻せることを契約として先取りする。
            const int displayIndex = 9;
            const string senderName = "TestSender_DisplayIndex_9_Idempotent";

            var fixture = CreateSlotFixture(displayIndex);
            var camera = CreateTrackedCamera("Release_Idempotent_TestCamera");
            InvokeApplyCamera(fixture.Slot, camera, senderName);
            yield return null;

            Assert.DoesNotThrow(() => InvokeRelease(fixture.Slot),
                "First Release must succeed without throwing.");

            yield return null;

            Assert.DoesNotThrow(() => InvokeRelease(fixture.Slot),
                "Second Release must remain idempotent (no exception, design.md SpoutSenderSlot).");
            Assert.DoesNotThrow(() => InvokeRelease(fixture.Slot),
                "Third Release must remain idempotent (no exception).");
        }

        [UnityTest]
        public IEnumerator ApplyCamera_AfterRelease_RejectsReuse()
        {
            const int displayIndex = 10;
            const string senderName = "TestSender_DisplayIndex_10_AfterRelease";

            var fixture = CreateSlotFixture(displayIndex);
            var camera = CreateTrackedCamera("ApplyCamera_AfterRelease_TestCamera");
            InvokeApplyCamera(fixture.Slot, camera, senderName);
            yield return null;

            InvokeRelease(fixture.Slot);
            yield return null;

            var camera2 = CreateTrackedCamera("ApplyCamera_AfterRelease_TestCamera2");

            // リフレクション越しに Apply* を呼ぶため、メソッド本体が投げる例外は
            // TargetInvocationException でラップされる。InnerException が非 null であることが
            // 「再利用不可: 何らかの形で reject される」契約 (Req 5.3 / 5.7 の延長) を表現する。
            var ex = Assert.Throws<TargetInvocationException>(
                () => InvokeApplyCamera(fixture.Slot, camera2, "ReuseAttempt_Camera"),
                "Released slot must reject ApplyCamera reuse (Req 5.3 / 5.7 — 再利用不可)。");
            Assert.That(ex.InnerException, Is.Not.Null,
                "TargetInvocationException must wrap a meaningful inner exception describing the rejection.");
        }

        [UnityTest]
        public IEnumerator ApplyTexture_AfterRelease_RejectsReuse()
        {
            const int displayIndex = 11;
            const string senderName = "TestSender_DisplayIndex_11_AfterRelease";

            var fixture = CreateSlotFixture(displayIndex);
            var camera = CreateTrackedCamera("ApplyTexture_AfterRelease_TestCamera");
            InvokeApplyCamera(fixture.Slot, camera, senderName);
            yield return null;

            InvokeRelease(fixture.Slot);
            yield return null;

            var rt = CreateTrackedRenderTexture("ApplyTexture_AfterRelease_TestRT");

            var ex = Assert.Throws<TargetInvocationException>(
                () => InvokeApplyTexture(fixture.Slot, rt, "ReuseAttempt_Texture"),
                "Released slot must reject ApplyTexture reuse (Req 5.3 / 5.7 — 再利用不可)。");
            Assert.That(ex.InnerException, Is.Not.Null,
                "TargetInvocationException must wrap a meaningful inner exception describing the rejection.");
        }

        // =================================================================
        // Helpers
        // =================================================================

        private struct SlotFixture
        {
            public object Slot;
            public object Host;
            public object Sender;
            public GameObject HostGameObject;
        }

        private SlotFixture CreateSlotFixture(int displayIndex)
        {
            var host = CreateHostInstance(displayIndex);
            Assert.That(host, Is.Not.Null,
                "KlakSpoutSenderHost(int) must yield a non-null instance (precondition for slot construction).");

            var sender = GetMember<object>(host, "Sender");
            Assert.That(sender, Is.Not.Null,
                "KlakSpoutSenderHost.Sender must yield a non-null SpoutSender (precondition for slot construction).");

            var senderAsComponent = sender as Component;
            Assert.That(senderAsComponent, Is.Not.Null,
                "Klak.Spout.SpoutSender must derive from UnityEngine.Component.");

            var go = senderAsComponent.gameObject;
            Assert.That(go, Is.Not.Null,
                "SpoutSender component must be attached to a GameObject created by KlakSpoutSenderHost.");

            var slot = InvokeSlotConstructor(host, displayIndex);
            Assert.That(slot, Is.Not.Null,
                "SpoutSenderSlot constructor must yield a non-null instance (design.md SpoutSenderSlot).");

            _hostsToCleanup.Add(host);
            _gameObjectsToCleanup.Add(go);
            _slotsToCleanup.Add(slot);

            return new SlotFixture
            {
                Slot = slot,
                Host = host,
                Sender = sender,
                HostGameObject = go,
            };
        }

        private static object CreateHostInstance(int displayIndex)
        {
            var hostType = ResolveType(HostTypeFullName, RuntimeAssemblyName);
            Assert.That(hostType, Is.Not.Null,
                "Internal type " + HostTypeFullName + " must exist (precondition).");
            var ctor = hostType.GetConstructor(
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance,
                binder: null,
                types: new[] { typeof(int) },
                modifiers: null);
            Assert.That(ctor, Is.Not.Null,
                "KlakSpoutSenderHost must define a (int) constructor (precondition).");
            return ctor.Invoke(new object[] { displayIndex });
        }

        private static object InvokeSlotConstructor(object host, int displayIndex)
        {
            var slotType = ResolveType(SlotTypeFullName, RuntimeAssemblyName);
            Assert.That(slotType, Is.Not.Null,
                "Internal type " + SlotTypeFullName + " must exist (design.md SpoutSenderSlot).");

            var hostType = ResolveType(HostTypeFullName, RuntimeAssemblyName);
            Assert.That(hostType, Is.Not.Null,
                "Internal type " + HostTypeFullName + " must exist for slot construction.");

            var ctors = slotType.GetConstructors(
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);

            foreach (var c in ctors)
            {
                var ps = c.GetParameters();
                if (ps.Length == 2)
                {
                    if (ps[0].ParameterType == hostType && ps[1].ParameterType == typeof(int))
                    {
                        return c.Invoke(new object[] { host, displayIndex });
                    }
                    if (ps[0].ParameterType == typeof(int) && ps[1].ParameterType == hostType)
                    {
                        return c.Invoke(new object[] { displayIndex, host });
                    }
                }
                if (ps.Length == 1 && ps[0].ParameterType == hostType)
                {
                    return c.Invoke(new object[] { host });
                }
            }

            Assert.Fail(
                "SpoutSenderSlot must define a constructor accepting KlakSpoutSenderHost (and optionally an int displayIndex). design.md SpoutSenderSlot");
            return null;
        }

        private static void InvokeApplyCamera(object slot, Camera camera, string senderName)
        {
            var slotType = slot.GetType();
            var method = slotType.GetMethod(
                "ApplyCamera",
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance,
                binder: null,
                types: new[] { typeof(Camera), typeof(string) },
                modifiers: null);
            Assert.That(method, Is.Not.Null,
                "SpoutSenderSlot.ApplyCamera(UnityEngine.Camera, string) must be defined (Req 3.1, design.md SpoutSenderSlot).");
            method.Invoke(slot, new object[] { camera, senderName });
        }

        private static void InvokeApplyTexture(object slot, RenderTexture rt, string senderName)
        {
            var slotType = slot.GetType();
            var method = slotType.GetMethod(
                "ApplyTexture",
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance,
                binder: null,
                types: new[] { typeof(RenderTexture), typeof(string) },
                modifiers: null);
            Assert.That(method, Is.Not.Null,
                "SpoutSenderSlot.ApplyTexture(UnityEngine.RenderTexture, string) must be defined (Req 4.1, design.md SpoutSenderSlot).");
            method.Invoke(slot, new object[] { rt, senderName });
        }

        private static void InvokeRelease(object slot)
        {
            var slotType = slot.GetType();
            var method = slotType.GetMethod(
                "Release",
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance,
                binder: null,
                types: Type.EmptyTypes,
                modifiers: null);
            Assert.That(method, Is.Not.Null,
                "SpoutSenderSlot.Release() must be defined (Req 5.3, design.md SpoutSenderSlot).");
            method.Invoke(slot, parameters: null);
        }

        private static void TryInvokeNoArgMethod(object instance, string methodName)
        {
            if (instance == null) return;
            var method = instance.GetType().GetMethod(
                methodName,
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance,
                binder: null,
                types: Type.EmptyTypes,
                modifiers: null);
            if (method == null) return;
            try
            {
                method.Invoke(instance, parameters: null);
            }
            catch
            {
                // クリーンアップ中の例外は飲み込む (TearDown のベストエフォート方針)。
            }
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

        private Camera CreateTrackedCamera(string name)
        {
            var go = new GameObject(name);
            var camera = go.AddComponent<Camera>();
            // テスト用 Camera は disposed-by-test として GameObject 経由で破棄する
            // (本ラッパー層は Camera を破棄しない契約 (Req 8.4) を別途タスク 4.2 で固定する)。
            _gameObjectsToCleanup.Add(go);
            return camera;
        }

        private RenderTexture CreateTrackedRenderTexture(string name)
        {
            var rt = new RenderTexture(64, 64, 0, RenderTextureFormat.ARGB32) { name = name };
            _unityObjectsToCleanup.Add(rt);
            return rt;
        }
    }
}
