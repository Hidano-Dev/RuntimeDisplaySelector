using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Hidano.RuntimeDisplaySelector.SpoutSenderIntegration.Tests
{
    /// <summary>
    /// タスク 3.1 (テスト先行記述) で追加された <c>KlakSpoutSenderHost</c> の PlayMode 仕様検証群。
    /// 内部管理 GameObject の生成・<see cref="UnityEngine.Object.DontDestroyOnLoad(UnityEngine.Object)"/>
    /// 移送・1 GO = 1 SpoutSender 原則・命名規則・<c>IsAlive</c> による fake-null 判定を固定する
    /// (Req 3.2 / 3.3 / 4.2 / 5.7 / 5.8 / 5.9 / 7.3、design.md 命名規則
    /// <c>"RuntimeDisplaySelector.SpoutSender[{displayIndex}]"</c>)。
    /// </summary>
    /// <remarks>
    /// <para>
    /// 期待 API (内部 <c>(int displayIndex)</c> コンストラクタ・<c>Sender</c> プロパティ・
    /// <c>IsAlive</c> プロパティ・<c>DestroyHost()</c> メソッド) はタスク 3.2 で実装される。
    /// 本ファイル単体で Test Runner を実行した場合は Red になることが観測可能な完了状態である
    /// (タスク 3.1 の TDD Red フェーズ)。
    /// </para>
    /// <para>
    /// テストアセンブリは <c>Klak.Spout</c> を直接参照しないため、<c>Klak.Spout.SpoutSender</c> 型は
    /// リフレクションで解決する (KlakSpout 型の漏出禁止 (Req 2.1) を周辺テストでも一貫させる)。
    /// 内部型 <c>KlakSpoutSenderHost</c> も同様にリフレクションで操作することで、
    /// 既存テスト群のコンパイルを破壊せずに Red 状態を表現する。
    /// </para>
    /// </remarks>
    public sealed class KlakSpoutSenderHostPlayModeTests
    {
        private const string HostTypeFullName = "Hidano.RuntimeDisplaySelector.Internal.KlakSpoutSenderHost";
        private const string RuntimeAssemblyName = "Hidano.RuntimeDisplaySelector";
        private const string KlakSpoutSenderTypeFullName = "Klak.Spout.SpoutSender";
        private const string KlakSpoutAssemblyName = "Klak.Spout.Runtime";

        private const string DontDestroyOnLoadSceneName = "DontDestroyOnLoad";

        private readonly List<object> _hostsToCleanup = new List<object>();
        private readonly List<GameObject> _gameObjectsToCleanup = new List<GameObject>();

        [UnityTearDown]
        public IEnumerator UnityTearDown()
        {
            foreach (var host in _hostsToCleanup)
            {
                TryInvokeDestroyHost(host);
            }
            _hostsToCleanup.Clear();

            foreach (var go in _gameObjectsToCleanup)
            {
                if (go != null)
                {
                    UnityEngine.Object.Destroy(go);
                }
            }
            _gameObjectsToCleanup.Clear();

            // Destroy は遅延適用のため、次フレーム待機で確実に解放させる。
            yield return null;
        }

        // -----------------------------------------------------------------
        // Req 3.2 / 3.3 / 5.8: GameObject 生成 + DontDestroyOnLoad 移送
        // -----------------------------------------------------------------

        [UnityTest]
        public IEnumerator CreateHost_PlacesGameObjectInDontDestroyOnLoadScene()
        {
            const int displayIndex = 0;

            var host = CreateHost(displayIndex, out var go, out _);
            Track(host, go);

            // DontDestroyOnLoad の反映を 1 フレーム待機して確認する。
            yield return null;

            Assert.That(go, Is.Not.Null,
                "CreateHost must produce a GameObject (Req 3.2).");
            Assert.That(go.scene.IsValid(), Is.True,
                "Created GameObject must belong to a valid scene.");
            Assert.That(go.scene.name, Is.EqualTo(DontDestroyOnLoadSceneName),
                "Created GameObject must reside in the DontDestroyOnLoad scene immediately after construction (Req 3.3 / 5.8).");
            Assert.That(go.transform.parent, Is.Null,
                "Internal management GameObject must be a root GameObject (no parent transform).");
        }

        // -----------------------------------------------------------------
        // Req 3.2: 1 GO = 1 SpoutSender (Klak.Spout.SpoutSender attached exactly once)
        // -----------------------------------------------------------------

        [UnityTest]
        public IEnumerator CreateHost_AttachesExactlyOneKlakSpoutSenderComponent()
        {
            const int displayIndex = 1;

            var host = CreateHost(displayIndex, out var go, out var senderComponent);
            Track(host, go);

            yield return null;

            var spoutSenderType = ResolveKlakSpoutSenderType();
            Assert.That(spoutSenderType, Is.Not.Null,
                "Klak.Spout.SpoutSender must be resolvable via the Klak.Spout assembly that the Runtime asmdef references.");

            Assert.That(senderComponent, Is.Not.Null,
                "KlakSpoutSenderHost.Sender must expose the attached SpoutSender component (design.md).");
            Assert.That(spoutSenderType.IsInstanceOfType(senderComponent), Is.True,
                "KlakSpoutSenderHost.Sender must return a Klak.Spout.SpoutSender instance.");

            var attached = go.GetComponents(spoutSenderType);
            Assert.That(attached.Length, Is.EqualTo(1),
                "Exactly one Klak.Spout.SpoutSender component must be attached (1 GO = 1 SpoutSender, Req 3.2 / 4.2).");
            Assert.That(attached[0], Is.SameAs(senderComponent),
                "The single attached SpoutSender must be the one returned by KlakSpoutSenderHost.Sender.");
        }

        // -----------------------------------------------------------------
        // 命名規則 "RuntimeDisplaySelector.SpoutSender[{displayIndex}]" (design.md / Req 7.3)
        // -----------------------------------------------------------------

        [UnityTest]
        public IEnumerator CreateHost_NamesGameObjectByDisplayIndexConvention()
        {
            const int displayIndex = 7;

            var host = CreateHost(displayIndex, out var go, out _);
            Track(host, go);

            yield return null;

            var expectedName = "RuntimeDisplaySelector.SpoutSender[" + displayIndex + "]";
            Assert.That(go.name, Is.EqualTo(expectedName),
                "Internal management GameObject name must follow 'RuntimeDisplaySelector.SpoutSender[{displayIndex}]' convention (design.md KlakSpoutSenderHost).");
        }

        [UnityTest]
        public IEnumerator CreateHost_NamingConventionIsApplied_ForMultipleDisplayIndices()
        {
            // 命名決定性 (Req 6.4 と整合) を複数論理番号で確認する。
            var hostA = CreateHost(0, out var goA, out _);
            Track(hostA, goA);

            var hostB = CreateHost(3, out var goB, out _);
            Track(hostB, goB);

            yield return null;

            Assert.That(goA.name, Is.EqualTo("RuntimeDisplaySelector.SpoutSender[0]"));
            Assert.That(goB.name, Is.EqualTo("RuntimeDisplaySelector.SpoutSender[3]"));
            Assert.That(goA, Is.Not.SameAs(goB),
                "Distinct displayIndex must yield distinct internal management GameObjects (Req 3.7 / 7.3).");
        }

        // -----------------------------------------------------------------
        // Req 5.9: IsAlive による手動削除検出 (fake-null 判定)
        // -----------------------------------------------------------------

        [UnityTest]
        public IEnumerator IsAlive_ReturnsTrue_WhenInternalGameObjectIsAlive()
        {
            const int displayIndex = 2;

            var host = CreateHost(displayIndex, out var go, out _);
            Track(host, go);

            yield return null;

            Assert.That(GetIsAlive(host), Is.True,
                "IsAlive must report true while the internal management GameObject exists (Req 5.9 fake-null detection).");
        }

        [UnityTest]
        public IEnumerator IsAlive_ReturnsFalse_AfterInternalGameObjectIsDestroyed()
        {
            const int displayIndex = 4;

            var host = CreateHost(displayIndex, out var go, out _);
            Track(host, go);

            yield return null;

            Assume.That(GetIsAlive(host), Is.True,
                "Precondition: IsAlive must be true before manual destruction.");

            // ユーザー操作相当: 内部管理 GameObject を直接 Destroy する。
            UnityEngine.Object.Destroy(go);

            // Destroy は次フレームに反映される。Unity の fake-null 判定で IsAlive が false に切り替わる。
            yield return null;

            Assert.That(GetIsAlive(host), Is.False,
                "After Object.Destroy + next frame, IsAlive must be false via Unity fake-null detection (Req 5.9).");
        }

        // =================================================================
        // Helpers
        // =================================================================

        private void Track(object host, GameObject go)
        {
            if (host != null) _hostsToCleanup.Add(host);
            if (go != null) _gameObjectsToCleanup.Add(go);
        }

        private static object CreateHost(int displayIndex, out GameObject hostGameObject, out object spoutSenderComponent)
        {
            var hostType = ResolveHostType();
            Assert.That(hostType, Is.Not.Null,
                "Internal type " + HostTypeFullName + " must exist in the " + RuntimeAssemblyName + " assembly.");

            var ctor = hostType.GetConstructor(
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance,
                binder: null,
                types: new[] { typeof(int) },
                modifiers: null);
            Assert.That(ctor, Is.Not.Null,
                "KlakSpoutSenderHost must define a (int displayIndex) constructor (design.md KlakSpoutSenderHost).");

            var instance = ctor.Invoke(new object[] { displayIndex });
            Assert.That(instance, Is.Not.Null,
                "KlakSpoutSenderHost constructor must yield a non-null instance.");

            spoutSenderComponent = GetSenderProperty(instance);
            Assert.That(spoutSenderComponent, Is.Not.Null,
                "KlakSpoutSenderHost.Sender must return the attached SpoutSender immediately after construction (design.md).");

            var senderAsComponent = spoutSenderComponent as Component;
            Assert.That(senderAsComponent, Is.Not.Null,
                "KlakSpoutSenderHost.Sender must return a UnityEngine.Component-derived value.");

            hostGameObject = senderAsComponent.gameObject;
            Assert.That(hostGameObject, Is.Not.Null,
                "Sender component must be attached to a GameObject created by KlakSpoutSenderHost.");

            return instance;
        }

        private static Type ResolveHostType()
        {
            // First, try Type.GetType with assembly-qualified name.
            var direct = Type.GetType(HostTypeFullName + ", " + RuntimeAssemblyName);
            if (direct != null) return direct;

            // Fallback: scan loaded assemblies. The Runtime asmdef may be loaded under a slightly
            // different identity in the test runner.
            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (asm.GetName().Name != RuntimeAssemblyName) continue;
                var type = asm.GetType(HostTypeFullName, throwOnError: false, ignoreCase: false);
                if (type != null) return type;
            }
            return null;
        }

        private static Type ResolveKlakSpoutSenderType()
        {
            var direct = Type.GetType(KlakSpoutSenderTypeFullName + ", " + KlakSpoutAssemblyName);
            if (direct != null) return direct;

            foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (asm.GetName().Name != KlakSpoutAssemblyName) continue;
                var type = asm.GetType(KlakSpoutSenderTypeFullName, throwOnError: false, ignoreCase: false);
                if (type != null) return type;
            }
            return null;
        }

        private static object GetSenderProperty(object hostInstance)
        {
            var prop = hostInstance.GetType().GetProperty(
                "Sender",
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.That(prop, Is.Not.Null,
                "KlakSpoutSenderHost.Sender property must be defined (design.md KlakSpoutSenderHost).");
            return prop.GetValue(hostInstance);
        }

        private static bool GetIsAlive(object hostInstance)
        {
            var prop = hostInstance.GetType().GetProperty(
                "IsAlive",
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.That(prop, Is.Not.Null,
                "KlakSpoutSenderHost.IsAlive property must be defined (design.md KlakSpoutSenderHost).");
            Assert.That(prop.PropertyType, Is.EqualTo(typeof(bool)),
                "KlakSpoutSenderHost.IsAlive must be a System.Boolean property.");
            return (bool)prop.GetValue(hostInstance);
        }

        private static void TryInvokeDestroyHost(object hostInstance)
        {
            if (hostInstance == null) return;
            var method = hostInstance.GetType().GetMethod(
                "DestroyHost",
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance,
                binder: null,
                types: Type.EmptyTypes,
                modifiers: null);
            if (method == null) return; // 未実装フェーズ (Red) では存在しない可能性があるため、ベストエフォート。
            try
            {
                method.Invoke(hostInstance, parameters: null);
            }
            catch
            {
                // クリーンアップ中の例外は飲み込む (TearDown のベストエフォート方針)。
            }
        }
    }
}
