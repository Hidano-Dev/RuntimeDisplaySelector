using System;
using NUnit.Framework;

namespace Hidano.RuntimeDisplaySelector.Assignment.Tests.Support
{
    /// <summary>
    /// タスク 1.2 で導入したテストダブル
    /// (<see cref="InMemoryDisplayInfoProvider"/> / <see cref="FakeSpoutSenderStore"/>) が
    /// 履歴キャプチャ・例外モード等の契約を満たすことを検証するセルフチェックテスト。
    /// 後続タスクが本ヘルパに依存するため、ここで最小限の振る舞いを固定する。
    /// </summary>
    public sealed class AssignmentMockSelfCheckTests
    {
        // ------------ InMemoryDisplayInfoProvider ------------

        [Test]
        public void InMemoryProvider_DefaultCtor_ReturnsEmptyList()
        {
            var provider = new InMemoryDisplayInfoProvider();

            var displays = provider.GetDisplays();

            Assert.That(displays, Is.Not.Null);
            Assert.That(displays.Count, Is.EqualTo(0));
            Assert.That(provider.GetDisplaysCallCount, Is.EqualTo(1));
        }

        [Test]
        public void InMemoryProvider_LogicalIndexes_AreEnumeratedWithGivenWidthHeight()
        {
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1, 2 }, 1920, 1080);

            var displays = provider.GetDisplays();

            Assert.That(displays.Count, Is.EqualTo(3));
            Assert.That(displays[0].Index, Is.EqualTo(0));
            Assert.That(displays[1].Index, Is.EqualTo(1));
            Assert.That(displays[2].Index, Is.EqualTo(2));
            for (var i = 0; i < displays.Count; i++)
            {
                Assert.That(displays[i].Width, Is.EqualTo(1920));
                Assert.That(displays[i].Height, Is.EqualTo(1080));
            }
        }

        [Test]
        public void InMemoryProvider_DuplicateIndexes_AreDeduplicated()
        {
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 0, 1 }, 800, 600);

            var displays = provider.GetDisplays();

            Assert.That(displays.Count, Is.EqualTo(2));
            Assert.That(displays[0].Index, Is.EqualTo(0));
            Assert.That(displays[1].Index, Is.EqualTo(1));
        }

        [Test]
        public void InMemoryProvider_GetDisplays_RecordsCallHistory()
        {
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1 });

            provider.GetDisplays();
            provider.GetDisplays();
            provider.GetDisplays();

            Assert.That(provider.GetDisplaysCallCount, Is.EqualTo(3));
            Assert.That(provider.GetDisplaysReturnedCounts, Is.EqualTo(new[] { 2, 2, 2 }));
        }

        [Test]
        public void InMemoryProvider_Configure_ReplacesEnumeration_AndAffectsSubsequentCalls()
        {
            var provider = new InMemoryDisplayInfoProvider(new[] { 0 });
            Assert.That(provider.GetDisplays().Count, Is.EqualTo(1));

            provider.Configure(new[] { 0, 1, 2 }, 1280, 720);

            var displays = provider.GetDisplays();
            Assert.That(displays.Count, Is.EqualTo(3));
            Assert.That(displays[2].Width, Is.EqualTo(1280));
            Assert.That(displays[2].Height, Is.EqualTo(720));
        }

        [Test]
        public void InMemoryProvider_ConfigureWithDisplayInfos_AcceptsHeterogeneousResolutions()
        {
            var provider = new InMemoryDisplayInfoProvider();
            provider.Configure(new[]
            {
                new DisplayInfo(0, "A", 1920, 1080),
                new DisplayInfo(1, "B", 3840, 2160),
            });

            var displays = provider.GetDisplays();

            Assert.That(displays.Count, Is.EqualTo(2));
            Assert.That(displays[0].Width, Is.EqualTo(1920));
            Assert.That(displays[1].Width, Is.EqualTo(3840));
        }

        [Test]
        public void InMemoryProvider_Configure_NullArgument_Throws()
        {
            var provider = new InMemoryDisplayInfoProvider();

            Assert.Throws<ArgumentNullException>(
                () => provider.Configure((System.Collections.Generic.IEnumerable<int>)null, 1, 1));
            Assert.Throws<ArgumentNullException>(
                () => provider.Configure((System.Collections.Generic.IEnumerable<DisplayInfo>)null));
        }

        [Test]
        public void InMemoryProvider_ResetRecording_ClearsHistory_KeepsConfiguration()
        {
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1 });
            provider.GetDisplays();
            provider.GetDisplays();

            provider.ResetRecording();

            Assert.That(provider.GetDisplaysCallCount, Is.EqualTo(0));
            Assert.That(provider.GetDisplays().Count, Is.EqualTo(2));
        }

        [Test]
        public void InMemoryProvider_IsAssignableToIDisplayInfoProvider()
        {
            IDisplayInfoProvider provider = new InMemoryDisplayInfoProvider(new[] { 0 });

            Assert.That(provider.GetDisplays(), Is.Not.Null);
        }

        // ------------ FakeSpoutSenderStore ------------

        [Test]
        public void FakeStore_AssignCamera_RecordsArgumentsAndUpdatesContains()
        {
            var store = new FakeSpoutSenderStore();
            var camera = (UnityEngine.Camera)null; // Camera 引数は記録のみ。コンストラクト不要。

            store.AssignCamera(2, "RDS_2", camera);

            Assert.That(store.CountOf(FakeSpoutSenderStore.CallKind.AssignCamera), Is.EqualTo(1));
            Assert.That(store.Calls.Count, Is.EqualTo(1));
            var first = store.Calls[0];
            Assert.That(first.Kind, Is.EqualTo(FakeSpoutSenderStore.CallKind.AssignCamera));
            Assert.That(first.DisplayIndex, Is.EqualTo(2));
            Assert.That(first.SenderName, Is.EqualTo("RDS_2"));
            Assert.That(first.Camera, Is.Null);
            Assert.That(first.RenderTexture, Is.Null);

            Assert.That(store.Contains(2), Is.True);
        }

        [Test]
        public void FakeStore_AssignRenderTexture_RecordsArgumentsAndUpdatesContains()
        {
            var store = new FakeSpoutSenderStore();

            store.AssignRenderTexture(5, "RT_5", null);

            Assert.That(store.CountOf(FakeSpoutSenderStore.CallKind.AssignRenderTexture), Is.EqualTo(1));
            var first = store.Calls[0];
            Assert.That(first.Kind, Is.EqualTo(FakeSpoutSenderStore.CallKind.AssignRenderTexture));
            Assert.That(first.DisplayIndex, Is.EqualTo(5));
            Assert.That(first.SenderName, Is.EqualTo("RT_5"));

            Assert.That(store.Contains(5), Is.True);
        }

        [Test]
        public void FakeStore_Release_RecordsAndClearsContains()
        {
            var store = new FakeSpoutSenderStore();
            store.AssignCamera(1, "RDS_1", null);
            Assert.That(store.Contains(1), Is.True);

            store.Release(1);

            // Release 自体も記録される。Contains は副作用ありの観測としても記録されるため CountOf で判定。
            Assert.That(store.CountOf(FakeSpoutSenderStore.CallKind.Release), Is.EqualTo(1));
            Assert.That(store.Contains(1), Is.False);
        }

        [Test]
        public void FakeStore_ReleaseAll_RecordsAndClearsAllContains()
        {
            var store = new FakeSpoutSenderStore();
            store.AssignCamera(0, "A", null);
            store.AssignRenderTexture(1, "B", null);

            store.ReleaseAll();

            Assert.That(store.CountOf(FakeSpoutSenderStore.CallKind.ReleaseAll), Is.EqualTo(1));
            Assert.That(store.Contains(0), Is.False);
            Assert.That(store.Contains(1), Is.False);
        }

        [Test]
        public void FakeStore_Calls_ArePreservedInOrder()
        {
            var store = new FakeSpoutSenderStore();
            store.AssignCamera(0, "n0", null);
            store.AssignRenderTexture(1, "n1", null);
            store.Release(0);
            store.ReleaseAll();

            var kinds = new System.Collections.Generic.List<FakeSpoutSenderStore.CallKind>();
            foreach (var c in store.Calls)
            {
                kinds.Add(c.Kind);
            }

            Assert.That(kinds, Is.EqualTo(new[]
            {
                FakeSpoutSenderStore.CallKind.AssignCamera,
                FakeSpoutSenderStore.CallKind.AssignRenderTexture,
                FakeSpoutSenderStore.CallKind.Release,
                FakeSpoutSenderStore.CallKind.ReleaseAll,
            }));
        }

        [Test]
        public void FakeStore_SeedContains_TogglesContainsLookup()
        {
            var store = new FakeSpoutSenderStore();

            Assert.That(store.Contains(7), Is.False);

            store.SeedContains(7, true);
            Assert.That(store.Contains(7), Is.True);

            store.SeedContains(7, false);
            Assert.That(store.Contains(7), Is.False);
        }

        [Test]
        public void FakeStore_AssignCamera_ExceptionFactory_IsThrown_AndCallIsStillRecorded()
        {
            var store = new FakeSpoutSenderStore();
            store.AssignCameraExceptionFactory = (idx, name, _) =>
                new InvalidOperationException("forced " + idx + ":" + name);

            var ex = Assert.Throws<InvalidOperationException>(
                () => store.AssignCamera(3, "RDS_3", null));

            Assert.That(ex.Message, Is.EqualTo("forced 3:RDS_3"));
            Assert.That(store.CountOf(FakeSpoutSenderStore.CallKind.AssignCamera), Is.EqualTo(1),
                "失敗モードでも引数履歴は捕捉されるべき (再伝播検証で呼び出し履歴を観測するため)。");
            Assert.That(store.Contains(3), Is.False, "失敗時はレジストリに登録しない契約を維持する。");
        }

        [Test]
        public void FakeStore_ThrowSpoutSenderCreationOnAssignCamera_ReproducesReqError()
        {
            var store = new FakeSpoutSenderStore();
            store.ThrowSpoutSenderCreationOnAssignCamera();

            var ex = Assert.Throws<SpoutSenderCreationException>(
                () => store.AssignCamera(0, "RDS_0", null));

            Assert.That(ex, Is.InstanceOf<SpoutSenderCreationException>());
            Assert.That(ex.InnerException, Is.Not.Null,
                "Req 10.5 の再伝播検証では InnerException 経路も確認可能であること。");
        }

        [Test]
        public void FakeStore_ThrowSpoutSenderCreationOnAssignRenderTexture_ReproducesReqError()
        {
            var store = new FakeSpoutSenderStore();
            store.ThrowSpoutSenderCreationOnAssignRenderTexture();

            Assert.Throws<SpoutSenderCreationException>(
                () => store.AssignRenderTexture(1, "RT_1", null));
        }

        [Test]
        public void FakeStore_ReleaseExceptionFactory_IsThrown()
        {
            var store = new FakeSpoutSenderStore();
            store.ReleaseExceptionFactory = idx => new InvalidOperationException("rel " + idx);

            var ex = Assert.Throws<InvalidOperationException>(() => store.Release(9));

            Assert.That(ex.Message, Is.EqualTo("rel 9"));
            Assert.That(store.CountOf(FakeSpoutSenderStore.CallKind.Release), Is.EqualTo(1));
        }

        [Test]
        public void FakeStore_ResetRecording_ClearsCallsButPreservesContains()
        {
            var store = new FakeSpoutSenderStore();
            store.AssignCamera(0, "n", null);
            Assert.That(store.Calls.Count, Is.EqualTo(1));

            store.ResetRecording();

            Assert.That(store.Calls.Count, Is.EqualTo(0));
            Assert.That(store.CountOf(FakeSpoutSenderStore.CallKind.AssignCamera), Is.EqualTo(0));
            // Contains を呼ぶと履歴は再び記録されるが、レジストリ自体は保たれる。
            Assert.That(store.Contains(0), Is.True);
        }

        [Test]
        public void FakeStore_IsAssignableToISpoutSenderStore()
        {
            ISpoutSenderStore store = new FakeSpoutSenderStore();

            store.AssignCamera(0, "x", null);
            Assert.That(store.Contains(0), Is.True);
        }
    }
}
