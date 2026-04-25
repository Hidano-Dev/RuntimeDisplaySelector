using System;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace Hidano.RuntimeDisplaySelector.SpoutSenderIntegration.Tests
{
    /// <summary>
    /// タスク 5.1 (テスト先行記述) で追加された <see cref="KlakSpoutSenderStore"/> の
    /// コンストラクタ / ポリシー注入 / <c>Dispose</c> 後状態の仕様検証群。
    /// <c>new KlakSpoutSenderStore()</c> が既定 <see cref="SenderNamingPolicy"/> を用い、
    /// <c>new KlakSpoutSenderStore(null)</c> が <see cref="ArgumentNullException"/> を投げ、
    /// <c>Dispose()</c> 後に <c>AssignCamera</c> / <c>AssignRenderTexture</c> /
    /// <c>Release</c> を呼ぶと <see cref="ObjectDisposedException"/> が投げられることを固定する
    /// (Req 5.5 / 6.5 / 12.2 / 12.3、design.md KlakSpoutSenderStore)。
    /// </summary>
    /// <remarks>
    /// <para>
    /// 期待 API (<see cref="ISpoutSenderStore"/> および <see cref="IDisposable"/> 実装宣言・
    /// 公開コンストラクタ群・<c>Dispose</c> 後ガード) はタスク 5.2 で実装される。本ファイル単体で
    /// Test Runner を実行した場合は Red になることが観測可能な完了状態である
    /// (タスク 5.1 の TDD Red フェーズ)。
    /// </para>
    /// <para>
    /// <see cref="KlakSpoutSenderStore"/> は現時点では <see cref="ISpoutSenderStore"/> /
    /// <see cref="IDisposable"/> を実装していないため、インターフェース経由のメソッド呼び出しは
    /// <c>as</c> キャスト + null チェックで先に止め、API 不在を「Red」として可視化する。
    /// 実装後 (5.2) は同一テストが Green に遷移する設計である。
    /// </para>
    /// </remarks>
    public sealed class KlakSpoutSenderStoreConstructionTests
    {
        private static Type Target => typeof(KlakSpoutSenderStore);

        // -----------------------------------------------------------------
        // 型の基本構造 (Req 1.1 / 5.5 / 12.2 / 12.3)
        // -----------------------------------------------------------------

        [Test]
        public void Type_ImplementsISpoutSenderStore()
        {
            Assert.That(typeof(ISpoutSenderStore).IsAssignableFrom(Target), Is.True,
                "KlakSpoutSenderStore must implement ISpoutSenderStore (Req 1.1, design.md KlakSpoutSenderStore).");
        }

        [Test]
        public void Type_ImplementsIDisposable()
        {
            Assert.That(typeof(IDisposable).IsAssignableFrom(Target), Is.True,
                "KlakSpoutSenderStore must implement System.IDisposable (Req 5.5).");
        }

        // -----------------------------------------------------------------
        // コンストラクタの公開シグネチャ (Req 12.2 / 12.3)
        // -----------------------------------------------------------------

        [Test]
        public void Ctor_Parameterless_IsPublic()
        {
            var ctor = Target.GetConstructor(
                BindingFlags.Public | BindingFlags.Instance,
                binder: null,
                types: Type.EmptyTypes,
                modifiers: null);
            Assert.That(ctor, Is.Not.Null,
                "KlakSpoutSenderStore must define a public parameterless constructor (Req 12.3).");
        }

        [Test]
        public void Ctor_WithSenderNamingPolicy_IsPublic()
        {
            var ctor = Target.GetConstructor(
                BindingFlags.Public | BindingFlags.Instance,
                binder: null,
                types: new[] { typeof(SenderNamingPolicy) },
                modifiers: null);
            Assert.That(ctor, Is.Not.Null,
                "KlakSpoutSenderStore must define a public constructor accepting (SenderNamingPolicy) for DI / test injection (design.md KlakSpoutSenderStore).");
        }

        // -----------------------------------------------------------------
        // 既定 SenderNamingPolicy 経路 (Req 12.3)
        // -----------------------------------------------------------------

        [Test]
        public void Ctor_Parameterless_BuildsInstance_WithoutThrowing()
        {
            var ctor = Target.GetConstructor(
                BindingFlags.Public | BindingFlags.Instance,
                binder: null,
                types: Type.EmptyTypes,
                modifiers: null);
            Assume.That(ctor, Is.Not.Null,
                "Public parameterless constructor must exist before this test is meaningful.");

            object instance = null;
            Assert.DoesNotThrow(() => instance = ctor.Invoke(parameters: null),
                "Parameterless constructor must succeed by selecting the default SenderNamingPolicy internally (Req 12.3).");

            Assert.That(instance, Is.Not.Null,
                "Parameterless constructor must yield a non-null instance.");
            Assert.That(instance, Is.InstanceOf<ISpoutSenderStore>(),
                "Parameterless-constructed instance must implement ISpoutSenderStore (Req 1.1).");
            Assert.That(instance, Is.InstanceOf<IDisposable>(),
                "Parameterless-constructed instance must implement IDisposable (Req 5.5).");

            (instance as IDisposable)?.Dispose();
        }

        [Test]
        public void Ctor_WithExplicitSenderNamingPolicy_BuildsInstance_WithoutThrowing()
        {
            var ctor = Target.GetConstructor(
                BindingFlags.Public | BindingFlags.Instance,
                binder: null,
                types: new[] { typeof(SenderNamingPolicy) },
                modifiers: null);
            Assume.That(ctor, Is.Not.Null,
                "Public (SenderNamingPolicy) constructor must exist before this test is meaningful.");

            object instance = null;
            Assert.DoesNotThrow(() => instance = ctor.Invoke(new object[] { SenderNamingPolicy.Default }),
                "(SenderNamingPolicy) constructor must accept a non-null policy without throwing.");

            Assert.That(instance, Is.Not.Null,
                "(SenderNamingPolicy) constructor must yield a non-null instance.");
            Assert.That(instance, Is.InstanceOf<ISpoutSenderStore>(),
                "Explicitly-constructed instance must implement ISpoutSenderStore (Req 1.1).");
            Assert.That(instance, Is.InstanceOf<IDisposable>(),
                "Explicitly-constructed instance must implement IDisposable (Req 5.5).");

            (instance as IDisposable)?.Dispose();
        }

        // -----------------------------------------------------------------
        // null 注入時の ArgumentNullException (Req 6.5)
        // -----------------------------------------------------------------

        [Test]
        public void Ctor_WithNullSenderNamingPolicy_ThrowsArgumentNullException()
        {
            var ctor = Target.GetConstructor(
                BindingFlags.Public | BindingFlags.Instance,
                binder: null,
                types: new[] { typeof(SenderNamingPolicy) },
                modifiers: null);
            Assume.That(ctor, Is.Not.Null,
                "Public (SenderNamingPolicy) constructor must exist before this test is meaningful.");

            var ex = Assert.Throws<TargetInvocationException>(
                () => ctor.Invoke(new object[] { null }),
                "Constructor must reject a null SenderNamingPolicy (Req 6.5).");
            Assert.That(ex.InnerException, Is.InstanceOf<ArgumentNullException>(),
                "Underlying exception thrown by the constructor must be ArgumentNullException (Req 6.5).");
        }

        // -----------------------------------------------------------------
        // Dispose 後の操作は ObjectDisposedException (Req 5.5)
        // -----------------------------------------------------------------

        [Test]
        public void AssignCamera_AfterDispose_ThrowsObjectDisposedException()
        {
            var (_, store, disposable) = ConstructDefaultViaInterfaces();
            Assume.That(disposable, Is.Not.Null,
                "Instance must be IDisposable before this test is meaningful.");
            Assume.That(store, Is.Not.Null,
                "Instance must be ISpoutSenderStore before this test is meaningful.");

            disposable.Dispose();

            var camera = CreateThrowawayCamera("KlakSpoutSenderStoreConstructionTests_AssignCamera_AfterDispose");
            try
            {
                Assert.Throws<ObjectDisposedException>(
                    () => store.AssignCamera(0, "TestSender_Task5_1_AfterDispose_Camera", camera),
                    "AssignCamera invoked after Dispose must throw ObjectDisposedException (Req 5.5).");
            }
            finally
            {
                if (camera != null)
                {
                    UnityEngine.Object.DestroyImmediate(camera.gameObject);
                }
            }
        }

        [Test]
        public void AssignRenderTexture_AfterDispose_ThrowsObjectDisposedException()
        {
            var (_, store, disposable) = ConstructDefaultViaInterfaces();
            Assume.That(disposable, Is.Not.Null,
                "Instance must be IDisposable before this test is meaningful.");
            Assume.That(store, Is.Not.Null,
                "Instance must be ISpoutSenderStore before this test is meaningful.");

            disposable.Dispose();

            var rt = new RenderTexture(64, 64, 0, RenderTextureFormat.ARGB32);
            try
            {
                Assert.Throws<ObjectDisposedException>(
                    () => store.AssignRenderTexture(0, "TestSender_Task5_1_AfterDispose_RT", rt),
                    "AssignRenderTexture invoked after Dispose must throw ObjectDisposedException (Req 5.5).");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(rt);
            }
        }

        [Test]
        public void Release_AfterDispose_ThrowsObjectDisposedException()
        {
            var (_, store, disposable) = ConstructDefaultViaInterfaces();
            Assume.That(disposable, Is.Not.Null,
                "Instance must be IDisposable before this test is meaningful.");
            Assume.That(store, Is.Not.Null,
                "Instance must be ISpoutSenderStore before this test is meaningful.");

            disposable.Dispose();

            Assert.Throws<ObjectDisposedException>(
                () => store.Release(0),
                "Release invoked after Dispose must throw ObjectDisposedException (Req 5.5).");
        }

        // =================================================================
        // Helpers
        // =================================================================

        private static (object Instance, ISpoutSenderStore Store, IDisposable Disposable) ConstructDefaultViaInterfaces()
        {
            var ctor = Target.GetConstructor(
                BindingFlags.Public | BindingFlags.Instance,
                binder: null,
                types: Type.EmptyTypes,
                modifiers: null);
            Assert.That(ctor, Is.Not.Null,
                "Public parameterless constructor must exist (Req 12.3).");

            var instance = ctor.Invoke(parameters: null);
            Assert.That(instance, Is.Not.Null,
                "Parameterless constructor must yield a non-null instance.");

            var store = instance as ISpoutSenderStore;
            Assert.That(store, Is.Not.Null,
                "KlakSpoutSenderStore must implement ISpoutSenderStore (Req 1.1).");

            var disposable = instance as IDisposable;
            Assert.That(disposable, Is.Not.Null,
                "KlakSpoutSenderStore must implement IDisposable (Req 5.5).");

            return (instance, store, disposable);
        }

        private static Camera CreateThrowawayCamera(string name)
        {
            var go = new GameObject(name);
            return go.AddComponent<Camera>();
        }
    }
}
