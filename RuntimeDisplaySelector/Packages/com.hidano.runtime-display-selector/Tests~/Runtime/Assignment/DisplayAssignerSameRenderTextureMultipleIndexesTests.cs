using NUnit.Framework;
using UnityEngine;
using Hidano.RuntimeDisplaySelector.Assignment.Tests.Support;

namespace Hidano.RuntimeDisplaySelector.Assignment.Tests
{
    /// <summary>
    /// 同一 <see cref="RenderTexture"/> インスタンスを複数論理ディスプレイ番号へアサインした際に、
    /// 中間 RT を生成せず、各論理番号に対して独立に
    /// <see cref="ISpoutSenderStore.AssignRenderTexture"/> が呼ばれることを検証する EditMode テスト
    /// (タスク 9.5 / Req 7.4)。
    /// </summary>
    /// <remarks>
    /// <para>
    /// Req 7.4 (本 spec):
    /// 「同一の <see cref="RenderTexture"/> インスタンスが 2 以上の異なる論理ディスプレイ番号へアサインされる場合、
    /// Display Assigner は各論理番号に対して独立に <see cref="ISpoutSenderStore"/> の RenderTexture
    /// 入力操作を呼び出す。中間 RT 生成は不要 (利用者が既に RenderTexture を保持しているため)。」
    /// </para>
    /// <para>
    /// Camera 入力経路 (タスク 9.1〜9.3) では <see cref="MirrorDetector"/> による副次インデックス検知に
    /// より中間 RT を経由する Texture モードへ切替えるが、RenderTexture 入力経路では利用者が既に RT を
    /// 保持しているため、ミラー検知 / 中間 RT 確保は一切行わずに各論理番号へそのまま転送する。
    /// </para>
    /// </remarks>
    public sealed class DisplayAssignerSameRenderTextureMultipleIndexesTests
    {
        [Test]
        public void AssignRenderTexture_SameInstanceToTwoIndexes_DelegatesIndependentlyWithoutIntermediateRt()
        {
            // タスク 9.5 観測条件:
            //   (a) 中間 RT は生成されない (= store.AssignRenderTexture には入力 RT がそのまま渡る)
            //   (b) FakeSpoutSenderStore.AssignRenderTexture が論理番号 0 / 1 で各 1 回ずつ独立に呼ばれる
            //   (c) Release は呼ばれない (新規論理番号への独立アサインのため)
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1 }, 1920, 1080);
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var rt = new RenderTexture(64, 64, 0);
            try
            {
                assigner.AssignRenderTexture(rt, 0);
                assigner.AssignRenderTexture(rt, 1);

                // (a) + (b): 計 2 回の AssignRenderTexture 呼び出し、各論理番号で独立。
                Assert.That(
                    store.CountOf(FakeSpoutSenderStore.CallKind.AssignRenderTexture),
                    Is.EqualTo(2),
                    "同一 RenderTexture インスタンスに対して論理番号 0 / 1 それぞれに独立に AssignRenderTexture が呼ばれる (Req 7.4)。");
                Assert.That(store.Calls.Count, Is.EqualTo(2),
                    "RenderTexture 入力経路ではミラー検知 / 中間 RT 確保が行われないため、Release / 中間 RT 用の追加呼び出しは発生しない。");

                // 1 回目: 論理番号 0、入力 RT がそのまま渡る (中間 RT を生成しない / Req 7.4)。
                Assert.That(store.Calls[0].Kind, Is.EqualTo(FakeSpoutSenderStore.CallKind.AssignRenderTexture));
                Assert.That(store.Calls[0].DisplayIndex, Is.EqualTo(0));
                Assert.That(
                    store.Calls[0].SenderName,
                    Is.EqualTo(SenderNamingPolicy.Default.Resolve(0)),
                    "論理番号 0 のセンダー名は SenderNamingPolicy.Default.Resolve(0)。");
                Assert.That(store.Calls[0].RenderTexture, Is.SameAs(rt),
                    "1 回目の AssignRenderTexture には入力 RT インスタンスがそのまま渡される (中間 RT を生成しない / Req 7.4)。");

                // 2 回目: 論理番号 1、同じ RT インスタンスがそのまま渡る。
                Assert.That(store.Calls[1].Kind, Is.EqualTo(FakeSpoutSenderStore.CallKind.AssignRenderTexture));
                Assert.That(store.Calls[1].DisplayIndex, Is.EqualTo(1));
                Assert.That(
                    store.Calls[1].SenderName,
                    Is.EqualTo(SenderNamingPolicy.Default.Resolve(1)),
                    "論理番号 1 のセンダー名は SenderNamingPolicy.Default.Resolve(1)。");
                Assert.That(store.Calls[1].RenderTexture, Is.SameAs(rt),
                    "2 回目の AssignRenderTexture にも同一の入力 RT インスタンスがそのまま渡される (中間 RT を生成しない / Req 7.4)。");

                // 中間 RT が生成されていないことを「両論理番号に渡された RT が同一の入力 RT である」こと、および
                // 「Release が一切呼ばれていない (Camera→Texture モード切替経路に入っていない)」ことで二重に観測する。
                Assert.That(
                    store.CountOf(FakeSpoutSenderStore.CallKind.Release),
                    Is.EqualTo(0),
                    "RenderTexture 入力経路では Release は呼ばれない (Req 7.4)。");
                Assert.That(store.Calls[1].RenderTexture, Is.SameAs(store.Calls[0].RenderTexture),
                    "両論理番号への AssignRenderTexture には同一の RT インスタンスが渡される (中間 RT を経由しない / Req 7.4)。");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(rt);
            }
        }

        [Test]
        public void AssignRenderTexture_SameInstanceToTwoIndexes_RegistersIndependentSlotsReferencingSameRt()
        {
            // 同一 RT を 2 つの異なる論理番号にアサインすると、各論理番号に独立した
            // RenderTextureSlot が登録される (Req 7.5 のスロット独立性 + 同一 RT 参照を許容)。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1 }, 1920, 1080);
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var rt = new RenderTexture(64, 64, 0);
            try
            {
                assigner.AssignRenderTexture(rt, 0);
                assigner.AssignRenderTexture(rt, 1);

                Assert.That(assigner.Slots.TryGet(0, out var slot0), Is.True);
                Assert.That(slot0, Is.InstanceOf<RenderTextureSlot>(),
                    "論理番号 0 のスロットは RenderTextureSlot (Req 3.4)。");
                Assert.That(((RenderTextureSlot)slot0).RenderTexture, Is.SameAs(rt));

                Assert.That(assigner.Slots.TryGet(1, out var slot1), Is.True);
                Assert.That(slot1, Is.InstanceOf<RenderTextureSlot>(),
                    "論理番号 1 のスロットも RenderTextureSlot (Req 3.4)。");
                Assert.That(((RenderTextureSlot)slot1).RenderTexture, Is.SameAs(rt));

                // 同一 RT が両スロットに保持される (RT モードではミラー検知 / 中間 RT 経由を行わない)。
                Assert.That(
                    ((RenderTextureSlot)slot1).RenderTexture,
                    Is.SameAs(((RenderTextureSlot)slot0).RenderTexture),
                    "同一 RenderTexture インスタンスが両論理番号のスロットで共有される (Req 7.4)。");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(rt);
            }
        }

        [Test]
        public void AssignRenderTexture_SameInstanceToThreeIndexes_DelegatesThreeIndependentCalls()
        {
            // 3 つ目の論理番号への追加アサインも独立に AssignRenderTexture が呼ばれ、中間 RT は生成されない。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1, 2 }, 1920, 1080);
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var rt = new RenderTexture(64, 64, 0);
            try
            {
                assigner.AssignRenderTexture(rt, 0);
                assigner.AssignRenderTexture(rt, 1);
                assigner.AssignRenderTexture(rt, 2);

                Assert.That(
                    store.CountOf(FakeSpoutSenderStore.CallKind.AssignRenderTexture),
                    Is.EqualTo(3),
                    "3 つの論理番号それぞれに独立に AssignRenderTexture が呼ばれる (Req 7.4)。");
                Assert.That(
                    store.CountOf(FakeSpoutSenderStore.CallKind.Release),
                    Is.EqualTo(0),
                    "RenderTexture 入力経路では Release は呼ばれない (Req 7.4)。");

                // すべての AssignRenderTexture 呼び出しに同一の入力 RT がそのまま渡される (中間 RT 非生成)。
                foreach (var call in store.Calls)
                {
                    Assert.That(call.Kind, Is.EqualTo(FakeSpoutSenderStore.CallKind.AssignRenderTexture));
                    Assert.That(call.RenderTexture, Is.SameAs(rt),
                        "全ての AssignRenderTexture 呼び出しに入力 RT インスタンスがそのまま渡される (中間 RT 非生成 / Req 7.4)。");
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(rt);
            }
        }
    }
}
