using System;
using NUnit.Framework;

namespace Hidano.RuntimeDisplaySelector.Tests.Facade.Mocks
{
    /// <summary>
    /// entry-point-facade tasks.md タスク 1.2 の観測可能な完了条件
    /// 「サンプルテストが 4 モックを生成し Dispose 呼び出し順序ログを取得できる」を pin する。
    /// </summary>
    /// <remarks>
    /// 本テストは Facade 本体実装 (タスク 3.x 以降) を待たずにモック基盤単体で完結する。
    /// Req 12.1 が要求する依存逆順 (AssignmentStore → Assigner → SenderStore → InfoProvider) の
    /// Dispose チェーンを、テスト側が手動で実行した場合に共有 <see cref="MockDisposeRecorder"/>
    /// が観測順序を記録できることを確認する。
    /// </remarks>
    [TestFixture]
    public sealed class MockDownstreamSampleTests
    {
        [Test]
        public void FourMocks_RecordDisposeOrder_OnSharedRecorder()
        {
            var recorder = new MockDisposeRecorder();

            var info = new DisposableMockDisplayInfoProvider(recorder, "DisplayInfoProvider");
            var sender = new DisposableMockSpoutSenderStore(recorder, "SenderStore");
            var assigner = new DisposableMockDisplayAssigner(recorder, "Assigner");
            var store = new DisposableMockAssignmentStore(recorder, "AssignmentStore");

            // Facade Req 12.1 と同じ依存逆順で Dispose を実行する。
            store.Dispose();
            assigner.Dispose();
            sender.Dispose();
            info.Dispose();

            Assert.That(recorder.Entries, Is.EqualTo(new[]
            {
                "AssignmentStore",
                "Assigner",
                "SenderStore",
                "DisplayInfoProvider",
            }));

            Assert.That(store.DisposeCalled, Is.True);
            Assert.That(assigner.DisposeCalled, Is.True);
            Assert.That(sender.DisposeCalled, Is.True);
            Assert.That(info.DisposeCalled, Is.True);
        }

        [Test]
        public void NonDisposableMocks_AreNotIDisposable_ForReq12_1DynamicCheck()
        {
            var info = new MockDisplayInfoProvider();
            var sender = new MockSpoutSenderStore();
            var assigner = new MockDisplayAssigner();
            var store = new MockAssignmentStore();

            Assert.That(info, Is.Not.InstanceOf<IDisposable>());
            Assert.That(sender, Is.Not.InstanceOf<IDisposable>());
            Assert.That(assigner, Is.Not.InstanceOf<IDisposable>());
            Assert.That(store, Is.Not.InstanceOf<IDisposable>());
        }

        [Test]
        public void DisposableMocks_AreIDisposable_ForReq12_1DynamicCheck()
        {
            var recorder = new MockDisposeRecorder();
            var info = new DisposableMockDisplayInfoProvider(recorder);
            var sender = new DisposableMockSpoutSenderStore(recorder);
            var assigner = new DisposableMockDisplayAssigner(recorder);
            var store = new DisposableMockAssignmentStore(recorder);

            Assert.That(info, Is.InstanceOf<IDisposable>());
            Assert.That(sender, Is.InstanceOf<IDisposable>());
            Assert.That(assigner, Is.InstanceOf<IDisposable>());
            Assert.That(store, Is.InstanceOf<IDisposable>());
        }

        [Test]
        public void MockAssignmentStore_RestoreResult_IsSwappable()
        {
            var store = new MockAssignmentStore();
            store.ConfigureRestoreResult(new RestoreResult(appliedCount: 3, skippedCount: 1, loadedFromDefaultState: false));

            var result = store.Restore("dummy.json");

            Assert.That(result.AppliedCount, Is.EqualTo(3));
            Assert.That(result.SkippedCount, Is.EqualTo(1));
            Assert.That(result.LoadedFromDefaultState, Is.False);
            Assert.That(store.Recorder.Calls.Count, Is.EqualTo(1));
            Assert.That(store.Recorder.Calls[0].MethodName, Is.EqualTo("Restore"));
            Assert.That(store.Recorder.Calls[0].Arguments[0], Is.EqualTo("dummy.json"));
        }

        [Test]
        public void Mocks_RecordCallHistory_WithMethodNamesAndArguments()
        {
            var info = new MockDisplayInfoProvider();
            info.GetDisplays();
            Assert.That(info.Recorder.Count, Is.EqualTo(1));
            Assert.That(info.Recorder.Calls[0].MethodName, Is.EqualTo("GetDisplays"));

            var sender = new MockSpoutSenderStore();
            sender.AssignCamera(2, "name", null);
            sender.Release(2);
            Assert.That(sender.Recorder.Count, Is.EqualTo(2));
            Assert.That(sender.Recorder.Calls[0].MethodName, Is.EqualTo("AssignCamera"));
            Assert.That(sender.Recorder.Calls[0].Arguments[0], Is.EqualTo(2));
            Assert.That(sender.Recorder.Calls[0].Arguments[1], Is.EqualTo("name"));
            Assert.That(sender.Recorder.Calls[1].MethodName, Is.EqualTo("Release"));

            var assigner = new MockDisplayAssigner();
            assigner.Unassign(5);
            Assert.That(assigner.Recorder.Calls[0].MethodName, Is.EqualTo("Unassign"));
            Assert.That(assigner.Recorder.Calls[0].Arguments[0], Is.EqualTo(5));

            var store = new MockAssignmentStore();
            store.Save(System.Array.Empty<AssignmentRecord>(), "path.json");
            Assert.That(store.Recorder.Calls[0].MethodName, Is.EqualTo("Save"));
            Assert.That(store.Recorder.Calls[0].Arguments[1], Is.EqualTo("path.json"));
        }
    }
}
