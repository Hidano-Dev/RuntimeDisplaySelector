using System;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;

namespace Hidano.RuntimeDisplaySelector.SpoutSenderIntegration.Tests.Support
{
    /// <summary>
    /// SRP / Built-in Render Pipeline の判定および、Camera 入力アサイン後の <c>Klak.Spout.SpoutSender</c>
    /// 観測値の Pipeline 別アサート (Amendment A1 / D-9) を集約するテスト支援ヘルパ。
    /// </summary>
    /// <remarks>
    /// <para>
    /// 本パッケージは Built-in pipeline 環境で KlakSpout の <c>CaptureMethod.Camera</c> が動作しない
    /// (CameraCaptureBridge が SRP 依存) ため、<c>BuiltinCameraCaptureProxy</c> 経由で
    /// <c>camera.targetTexture</c> を内部 RT に張り替え、<c>CaptureMethod.Texture</c> モードへ
    /// フォールバックする (Amendment A1)。テスト側は実行環境の Render Pipeline に応じて
    /// 期待する観測値を切替える必要がある。
    /// </para>
    /// <para>
    /// テストアセンブリは <c>Klak.Spout</c> を直接参照しないため、<c>Klak.Spout.SpoutSender</c> および
    /// <c>Klak.Spout.CaptureMethod</c> 型はリフレクションで解決する (Req 2.1 の漏出禁止を周辺テストで一貫させる)。
    /// </para>
    /// </remarks>
    public static class RenderPipelineTestHelper
    {
        private const string KlakSpoutCaptureMethodTypeFullName = "Klak.Spout.CaptureMethod";
        private const string KlakSpoutAssemblyName = "Klak.Spout.Runtime";

        /// <summary>
        /// 現在の Unity 実行環境が Built-in pipeline かどうかを判定する。
        /// <c>GraphicsSettings.currentRenderPipeline == null</c> のとき <c>true</c>
        /// (= Built-in pipeline 有効、Amendment A1 の fallback 経路に分岐すべき)。
        /// </summary>
        public static bool IsBuiltinPipeline => GraphicsSettings.currentRenderPipeline == null;

        /// <summary>
        /// Camera 入力アサイン (例: <c>AssignCamera</c> / <c>ApplyCamera</c>) の直後に呼び、
        /// 実行環境の Render Pipeline に応じて期待する <c>captureMethod</c> および
        /// 入力ソース (<c>sourceCamera</c> または <c>sourceTexture</c>) の観測値をアサートする
        /// (Amendment A1 / D-9)。
        /// </summary>
        /// <param name="sender">対象 <c>Klak.Spout.SpoutSender</c> 相当のコンポーネント参照。</param>
        /// <param name="inputCamera">アサイン経路に渡された Camera 入力 (SRP 経路の <c>sourceCamera</c> 期待値)。</param>
        /// <param name="contextHint">失敗時のメッセージに含める文脈情報 (例: テストメソッド名)。</param>
        public static void AssertCameraInputApplied(object sender, Camera inputCamera, string contextHint)
        {
            Assert.That(sender, Is.Not.Null,
                contextHint + ": SpoutSender must be non-null before pipeline-specific assertions.");

            var captureMethod = GetMember<object>(sender, "captureMethod");

            if (IsBuiltinPipeline)
            {
                var expectedTexture = ResolveCaptureMethodValue("Texture");
                Assert.That(captureMethod, Is.EqualTo(expectedTexture),
                    contextHint + " (Built-in fallback / Amendment A1): captureMethod must be Texture (proxy 経由)。");

                var sourceTexture = GetMember<Texture>(sender, "sourceTexture");
                Assert.That(sourceTexture, Is.Not.Null,
                    contextHint + " (Built-in fallback): sourceTexture must reference the proxy intermediate RT.");
                Assert.That(sourceTexture, Is.InstanceOf<RenderTexture>(),
                    contextHint + " (Built-in fallback): sourceTexture must be a RenderTexture (proxy intermediate RT).");
            }
            else
            {
                var expectedCamera = ResolveCaptureMethodValue("Camera");
                Assert.That(captureMethod, Is.EqualTo(expectedCamera),
                    contextHint + " (SRP): captureMethod must be CaptureMethod.Camera (Req 3.1)。");

                var sourceCamera = GetMember<Camera>(sender, "sourceCamera");
                Assert.That(sourceCamera, Is.SameAs(inputCamera),
                    contextHint + " (SRP): sourceCamera must reference the input Camera (Req 3.1)。");
            }
        }

        /// <summary>
        /// Built-in fallback で <c>BuiltinCameraCaptureProxy</c> が <c>camera.targetTexture</c> を
        /// 内部 RT に張り替える振る舞いを観測する (Amendment A1)。
        /// SRP 経路では <c>targetTexture</c> は不変であるべき (Req 8.4)。
        /// </summary>
        /// <param name="camera">対象 Camera。</param>
        /// <param name="originalTargetTexture">アサイン前の <c>targetTexture</c> 退避値。</param>
        /// <param name="contextHint">失敗時のメッセージに含める文脈情報。</param>
        public static void AssertCameraTargetTextureAfterAssign(
            Camera camera, RenderTexture originalTargetTexture, string contextHint)
        {
            Assert.That(camera, Is.Not.Null,
                contextHint + ": Camera must be non-null before pipeline-specific assertions.");

            if (IsBuiltinPipeline)
            {
                Assert.That(camera.targetTexture, Is.Not.Null,
                    contextHint + " (Built-in fallback / Amendment A1): camera.targetTexture must be redirected to the proxy intermediate RT.");
                Assert.That(camera.targetTexture, Is.Not.SameAs(originalTargetTexture),
                    contextHint + " (Built-in fallback): camera.targetTexture must differ from the original (proxy redirected).");
            }
            else
            {
                Assert.That(camera.targetTexture, Is.SameAs(originalTargetTexture),
                    contextHint + " (SRP): camera.targetTexture must remain unchanged (Req 8.4)。");
            }
        }

        /// <summary>
        /// 観測等価性の核となる「内部管理 GameObject 数の不変」アサート (Amendment A2 / Req 5.2)。
        /// 命名規則 <c>"RuntimeDisplaySelector.SpoutSender[{displayIndex}]"</c> に一致する GameObject が
        /// シーン上にちょうど 1 個だけ存在することを確認する。slot reuse 経路でも「旧解放→新生成」経路でも
        /// 不変として満たされるべき。
        /// </summary>
        public static void AssertExactlyOneInternalGameObject(int displayIndex)
        {
            var expectedName = "RuntimeDisplaySelector.SpoutSender[" + displayIndex + "]";
            var allGameObjects = Resources.FindObjectsOfTypeAll<GameObject>();
            var found = 0;
            foreach (var go in allGameObjects)
            {
                if (go == null) continue;
                if (!go.scene.IsValid()) continue; // Prefab/Asset 除外
                if (go.name == expectedName) found++;
            }

            Assert.That(found, Is.EqualTo(1),
                "Exactly one internal management GameObject named '" + expectedName +
                "' must remain (Req 5.2 / Amendment A2 invariant). Found " + found + ".");
        }

        /// <summary>
        /// 内部レジストリ <c>_slots</c> から <see cref="KlakSpoutSenderStore"/> の specified
        /// <paramref name="displayIndex"/> に対応する <c>Klak.Spout.SpoutSender</c> 相当の
        /// コンポーネントを取り出す。各テストファイルに散在していたヘルパを 1 か所に集約。
        /// </summary>
        public static object ResolveSlotSender(KlakSpoutSenderStore store, int displayIndex)
        {
            Assert.That(store, Is.Not.Null,
                "KlakSpoutSenderStore instance must be non-null before resolving slots.");

            var slotsField = typeof(KlakSpoutSenderStore).GetField(
                "_slots",
                BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.That(slotsField, Is.Not.Null,
                "KlakSpoutSenderStore must hold an internal '_slots' dictionary as registry.");

            var slotsAsDict = slotsField.GetValue(store) as System.Collections.IDictionary;
            Assert.That(slotsAsDict, Is.Not.Null,
                "KlakSpoutSenderStore._slots must be a generic Dictionary<int, SpoutSenderSlot>.");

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
                "SpoutSenderSlot must hold an internal '_host' field referencing KlakSpoutSenderHost.");

            var host = hostField.GetValue(slot);
            Assert.That(host, Is.Not.Null,
                "SpoutSenderSlot._host must be non-null after slot construction.");

            var senderProp = host.GetType().GetProperty(
                "Sender",
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.That(senderProp, Is.Not.Null,
                "KlakSpoutSenderHost.Sender property must be defined.");

            return senderProp.GetValue(host);
        }

        public static T GetMember<T>(object instance, string memberName)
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

        public static object ResolveCaptureMethodValue(string enumName)
        {
            var captureMethodType = ResolveType(KlakSpoutCaptureMethodTypeFullName, KlakSpoutAssemblyName);
            Assert.That(captureMethodType, Is.Not.Null,
                "Klak.Spout.CaptureMethod must be resolvable via the Klak.Spout assembly that the Runtime asmdef references.");
            Assert.That(captureMethodType.IsEnum, Is.True,
                "Klak.Spout.CaptureMethod must be an enum type.");
            return Enum.Parse(captureMethodType, enumName);
        }

        public static Type ResolveType(string fullName, string assemblyName)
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
