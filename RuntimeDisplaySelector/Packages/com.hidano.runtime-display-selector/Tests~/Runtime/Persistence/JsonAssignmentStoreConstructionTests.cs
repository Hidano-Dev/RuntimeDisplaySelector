using System;
using Hidano.RuntimeDisplaySelector.Persistence.Tests.Fakes;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Hidano.RuntimeDisplaySelector.Persistence.Tests
{
    /// <summary>
    /// assignment-persistence タスク 2.3: <see cref="JsonAssignmentStore"/> のコンストラクタ注入と
    /// <c>null</c> 引数検証 (Req 1.4 / 1.5 / 1.6 / D-17) を pin する EditMode テスト群。
    /// </summary>
    /// <remarks>
    /// <para>
    /// 正常注入時に <c>new JsonAssignmentStore(mockAssigner, mockProvider)</c> が成功し、
    /// いずれかの引数に <c>null</c> を渡したケースで <see cref="ArgumentNullException"/> が
    /// 当該パラメータ名で投げられることを固定する (Req 1.5 / 1.6)。
    /// </para>
    /// <para>
    /// 契約違反は fail-fast 通知であり、ログ出力 (<see cref="Debug.LogError"/> /
    /// <see cref="Debug.LogWarning"/>) を伴わないことも併せて検証する (Req 4.5 / 5.5 / D-17)。
    /// これは Save / Load の I/O 失敗ログ (Req 4.2 / 5.2 / 5.3) との区別を実装レベルで担保する。
    /// </para>
    /// </remarks>
    public sealed class JsonAssignmentStoreConstructionTests
    {
        // -----------------------------------------------------------------
        // 正常注入経路 (Req 1.4)
        // -----------------------------------------------------------------

        [Test]
        public void Ctor_WithBothDependenciesNonNull_BuildsInstance_WithoutThrowingOrLogging()
        {
            var assigner = new InMemoryDisplayAssigner();
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1 });

            JsonAssignmentStore store = null;
            Assert.DoesNotThrow(
                () => store = new JsonAssignmentStore(assigner, provider),
                "コンストラクタは非 null の依存を受け取ったときに例外を投げてはならない (Req 1.4)。");

            Assert.That(store, Is.Not.Null,
                "正常注入後のインスタンスは null ではない (Req 1.4)。");
            Assert.That(store, Is.InstanceOf<IAssignmentStore>(),
                "JsonAssignmentStore は IAssignmentStore を実装する (Req 1.1)。");

            // 契約違反でないため LogAssert.NoUnexpectedReceived がそのまま通る (副作用なし)。
            LogAssert.NoUnexpectedReceived();
        }

        // -----------------------------------------------------------------
        // null IDisplayAssigner → ArgumentNullException (Req 1.5)
        // -----------------------------------------------------------------

        [Test]
        public void Ctor_WithNullDisplayAssigner_ThrowsArgumentNullException_WithExactParamName()
        {
            var provider = new InMemoryDisplayInfoProvider(new[] { 0 });

            var ex = Assert.Throws<ArgumentNullException>(
                () => _ = new JsonAssignmentStore(null, provider),
                "displayAssigner が null の場合は ArgumentNullException が投げられる必要がある (Req 1.5)。");

            Assert.That(ex.ParamName, Is.EqualTo("displayAssigner"),
                "ArgumentNullException.ParamName は \"displayAssigner\" 固定である必要がある (Req 1.5)。");
        }

        [Test]
        public void Ctor_WithNullDisplayAssigner_DoesNotEmitAnyLog()
        {
            var provider = new InMemoryDisplayInfoProvider(new[] { 0 });

            // 契約違反 (null) は fail-fast 通知でありログを伴わない (Req 4.5 / 5.5 / D-17)。
            Assert.Throws<ArgumentNullException>(
                () => _ = new JsonAssignmentStore(null, provider));

            LogAssert.NoUnexpectedReceived();
        }

        // -----------------------------------------------------------------
        // null IDisplayInfoProvider → ArgumentNullException (Req 1.6)
        // -----------------------------------------------------------------

        [Test]
        public void Ctor_WithNullDisplayInfoProvider_ThrowsArgumentNullException_WithExactParamName()
        {
            var assigner = new InMemoryDisplayAssigner();

            var ex = Assert.Throws<ArgumentNullException>(
                () => _ = new JsonAssignmentStore(assigner, null),
                "displayInfoProvider が null の場合は ArgumentNullException が投げられる必要がある (Req 1.6)。");

            Assert.That(ex.ParamName, Is.EqualTo("displayInfoProvider"),
                "ArgumentNullException.ParamName は \"displayInfoProvider\" 固定である必要がある (Req 1.6)。");
        }

        [Test]
        public void Ctor_WithNullDisplayInfoProvider_DoesNotEmitAnyLog()
        {
            var assigner = new InMemoryDisplayAssigner();

            // 契約違反 (null) は fail-fast 通知でありログを伴わない (Req 4.5 / 5.5 / D-17)。
            Assert.Throws<ArgumentNullException>(
                () => _ = new JsonAssignmentStore(assigner, null));

            LogAssert.NoUnexpectedReceived();
        }

        // -----------------------------------------------------------------
        // 両方 null のケース: 先評価される displayAssigner が報告される (短絡評価の固定)
        // -----------------------------------------------------------------

        [Test]
        public void Ctor_WithBothDependenciesNull_ThrowsArgumentNullException_ForDisplayAssignerFirst()
        {
            // 引数評価順は仕様上 displayAssigner → displayInfoProvider のため、
            // 両方 null の場合は最初の引数 (displayAssigner) について報告される。
            var ex = Assert.Throws<ArgumentNullException>(
                () => _ = new JsonAssignmentStore(null, null),
                "両方 null の場合でも ArgumentNullException が投げられる必要がある (Req 1.5 / 1.6)。");

            Assert.That(ex.ParamName, Is.EqualTo("displayAssigner"),
                "両方 null のケースでは最初に検証される displayAssigner について ParamName が固定される (Req 1.5)。");
        }
    }
}
