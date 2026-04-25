using NUnit.Framework;
using UnityEngine;
using Hidano.RuntimeDisplaySelector.Assignment.Tests.Support;

namespace Hidano.RuntimeDisplaySelector.Assignment.Tests
{
    /// <summary>
    /// <see cref="DisplayAssigner.AssignRenderTexture"/> の正常経路 (タスク 6.1) を検証する
    /// EditMode テスト。
    /// </summary>
    /// <remarks>
    /// Req 3.1 / 3.2 / 3.3 / 3.4 を観測する。引数検証 (Req 3.5 / 3.6 / 5.3 / 10.1 / 10.3) は
    /// <see cref="DisplayAssignerArgumentValidationTests"/> でカバー済みのため、本テストでは
    /// 検証通過後の <see cref="ISpoutSenderStore.AssignRenderTexture"/> 委譲呼び出し・
    /// 内部スロットへの <see cref="RenderTextureSlot"/> 登録・<see cref="SenderNamingPolicy"/>
    /// 委譲経路を観測する。シグネチャに <c>Rect</c> パラメータが存在しないこと (Req 3.3) は
    /// 抽象 <see cref="IDisplayAssigner"/> の型レベルで保証される。
    /// </remarks>
    public sealed class DisplayAssignerAssignRenderTextureTests
    {
        [Test]
        public void AssignRenderTexture_WithValidTextureAndIndex_DelegatesToStoreAndStoresSlot()
        {
            // Req 3.1 / 3.2 / 3.4: 有効な RenderTexture + 有効な論理番号で
            // FakeSpoutSenderStore.AssignRenderTexture が期待引数で 1 回呼ばれ、
            // 内部スロットが RenderTextureSlot として登録されることを検証する。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1, 2 });
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var rt = new RenderTexture(64, 64, 0);
            try
            {
                assigner.AssignRenderTexture(rt, 1);

                // Req 3.2: ISpoutSenderStore.AssignRenderTexture への 1 回の呼び出し。
                Assert.That(
                    store.CountOf(FakeSpoutSenderStore.CallKind.AssignRenderTexture),
                    Is.EqualTo(1),
                    "正常経路では ISpoutSenderStore.AssignRenderTexture が 1 回だけ呼ばれる。");

                Assert.That(store.Calls.Count, Is.EqualTo(1));
                var call = store.Calls[0];
                Assert.That(call.Kind, Is.EqualTo(FakeSpoutSenderStore.CallKind.AssignRenderTexture));
                Assert.That(call.DisplayIndex, Is.EqualTo(1));
                Assert.That(
                    call.SenderName,
                    Is.EqualTo(SenderNamingPolicy.Default.Resolve(1)),
                    "センダー名は SenderNamingPolicy.Default.Resolve(displayIndex) で解決される。");
                Assert.That(call.RenderTexture, Is.SameAs(rt));
                Assert.That(call.Camera, Is.Null,
                    "RenderTexture モード呼び出しでは Camera 引数は null である。");

                // Req 3.4: 内部スロットが RenderTextureSlot として登録される。
                Assert.That(assigner.Slots.TryGet(1, out var slot), Is.True);
                Assert.That(slot, Is.InstanceOf<RenderTextureSlot>());
                var rtSlot = (RenderTextureSlot)slot;
                Assert.That(rtSlot.LogicalIndex, Is.EqualTo(1));
                Assert.That(rtSlot.RenderTexture, Is.SameAs(rt));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(rt);
            }
        }

        [Test]
        public void AssignRenderTexture_QueriesDisplayInfoProviderEachCall()
        {
            // Req 5.1 / 5.5: アサイン呼び出し毎に IDisplayInfoProvider.GetDisplays が呼ばれる。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1, 2 });
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var rt = new RenderTexture(64, 64, 0);
            try
            {
                provider.ResetRecording();

                assigner.AssignRenderTexture(rt, 2);

                Assert.That(provider.GetDisplaysCallCount, Is.EqualTo(1));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(rt);
            }
        }

        [Test]
        public void AssignRenderTexture_PropagatesSenderNameViaPolicy()
        {
            // SenderNamingPolicy.Default.Resolve(displayIndex) と同値のセンダー名が
            // ISpoutSenderStore.AssignRenderTexture へ渡されることを観測する。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 3, 5 });
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var rt = new RenderTexture(32, 32, 0);
            try
            {
                assigner.AssignRenderTexture(rt, 5);

                Assert.That(store.Calls.Count, Is.EqualTo(1));
                Assert.That(
                    store.Calls[0].SenderName,
                    Is.EqualTo(SenderNamingPolicy.Default.Resolve(5)));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(rt);
            }
        }

        [Test]
        public void AssignRenderTexture_OnFreshIndex_DoesNotEmitReleaseBeforeAssign()
        {
            // 既存スロットが存在しない論理番号への新規 RT アサインでは Release が先行しない
            // (タスク 6.2 で扱う Camera↔RT モード切替は本テストの対象外)。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1 });
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var rt = new RenderTexture(64, 64, 0);
            try
            {
                assigner.AssignRenderTexture(rt, 0);

                Assert.That(store.Calls.Count, Is.EqualTo(1));
                Assert.That(
                    store.CountOf(FakeSpoutSenderStore.CallKind.Release),
                    Is.EqualTo(0),
                    "新規論理番号への RT アサインでは Release は呼ばれない。");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(rt);
            }
        }

        [Test]
        public void AssignRenderTexture_TwoIndependentIndexes_RegistersBothSlots()
        {
            // 異なる論理番号への独立アサインで、それぞれの RenderTextureSlot が独立に
            // 登録されることを検証する (Req 7.5 のスロット独立性に整合)。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1, 2 });
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var rtA = new RenderTexture(64, 64, 0);
            var rtB = new RenderTexture(64, 64, 0);
            try
            {
                assigner.AssignRenderTexture(rtA, 0);
                assigner.AssignRenderTexture(rtB, 2);

                Assert.That(
                    store.CountOf(FakeSpoutSenderStore.CallKind.AssignRenderTexture),
                    Is.EqualTo(2));
                Assert.That(
                    store.CountOf(FakeSpoutSenderStore.CallKind.Release),
                    Is.EqualTo(0));

                Assert.That(assigner.Slots.TryGet(0, out var slot0), Is.True);
                Assert.That(slot0, Is.InstanceOf<RenderTextureSlot>());
                Assert.That(((RenderTextureSlot)slot0).RenderTexture, Is.SameAs(rtA));

                Assert.That(assigner.Slots.TryGet(2, out var slot2), Is.True);
                Assert.That(slot2, Is.InstanceOf<RenderTextureSlot>());
                Assert.That(((RenderTextureSlot)slot2).RenderTexture, Is.SameAs(rtB));

                // 中間の論理番号 1 はスロット未登録のままである。
                Assert.That(assigner.Slots.TryGet(1, out _), Is.False);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(rtA);
                UnityEngine.Object.DestroyImmediate(rtB);
            }
        }
    }
}
