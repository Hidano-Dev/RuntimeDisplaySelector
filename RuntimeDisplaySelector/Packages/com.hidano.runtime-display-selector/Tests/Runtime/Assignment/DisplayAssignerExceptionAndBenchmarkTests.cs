using System;
using System.Diagnostics;
using NUnit.Framework;
using UnityEngine;
using Hidano.RuntimeDisplaySelector.Assignment.Tests.Support;

namespace Hidano.RuntimeDisplaySelector.Assignment.Tests
{
    /// <summary>
    /// タスク 13.2: 下位層例外再伝播の統合検証 (クエリ API 経由) と
    /// アサイン 100 件の軽量ベンチマーク。
    /// </summary>
    /// <remarks>
    /// <para>
    /// 本テスト群は、タスク 11.1 (<see cref="DisplayAssignerExceptionPropagationTests"/>) で
    /// internal な <see cref="DisplayAssigner.Slots"/> 経由で観測した「下位層例外時の atomic 維持」を、
    /// 公開クエリ API <see cref="DisplayAssigner.GetCurrentAssignments"/> 経由で
    /// もう一度 E2E に観測することで、Runtime 公開サーフェスから見ても Req 5.7 / 10.5 / 10.8 が
    /// 維持されていることを統合的に固定する (タスク 13.2 観測条件 1)。
    /// </para>
    /// <para>
    /// 加えて、アサイン API は D-1 / Req 5.1 / 5.5 で「呼び出しごとに
    /// <see cref="IDisplayInfoProvider.GetDisplays"/> を呼ぶ (キャッシュしない)」契約のため、
    /// 100 件の連続アサインが現実的な上限レイテンシ (50ms) に収まることを簡易ベンチマーク化する
    /// (タスク 13.2 観測条件 2)。<see cref="InMemoryDisplayInfoProvider.GetDisplaysCallCount"/>
    /// で Provider への問い合わせがアサイン件数だけ走っていることも合わせて観測する。
    /// </para>
    /// </remarks>
    public sealed class DisplayAssignerExceptionAndBenchmarkTests
    {
        // 100 件の Camera アサイン許容レイテンシ。
        // design.md / requirements.md (Req 5.1) で示される簡易ベンチマーク基準。
        private const int BenchmarkAssignCount = 100;
        private const long BenchmarkBudgetMilliseconds = 50L;

        // ===== タスク 13.2 観測条件 1: 下位層例外再伝播 (クエリ API 経由の atomic 維持) =====

        [Test]
        public void AssignCamera_WhenStoreThrowsSpoutSenderCreationException_QueryApiReportsNoNewAssignment()
        {
            // Req 10.5 / 10.8: 下位層 SpoutSenderCreationException 発生時、内部状態は未変更で
            // クエリ API (GetCurrentAssignments) 経由で観測しても新規スロットが追加されていないこと。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1, 2 });
            var store = new FakeSpoutSenderStore();
            store.ThrowSpoutSenderCreationOnAssignCamera();
            var assigner = new DisplayAssigner(provider, store);

            var go = new GameObject("ExceptQueryAssignCam");
            try
            {
                var camera = go.AddComponent<Camera>();

                Assert.Throws<SpoutSenderCreationException>(
                    () => assigner.AssignCamera(camera, 1, null),
                    "SpoutSenderCreationException は同型のまま再伝播される (Req 10.5)。");

                var records = assigner.GetCurrentAssignments();
                Assert.That(records, Is.Not.Null,
                    "GetCurrentAssignments は null を返さない (Req 8.3)。");
                Assert.That(records.Count, Is.EqualTo(0),
                    "下位層失敗時はクエリ API 経由でも新規アサインは観測されない (Req 5.7 / 10.8 atomic 維持)。");
            }
            finally
            {
                assigner.Dispose();
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void AssignCamera_WhenStoreThrowsAfterPriorSuccess_QueryApiPreservesUnrelatedAssignment()
        {
            // Req 7.5 + 10.8: 既存アサインは別番号での失敗の影響を受けない。
            // 内部スロット直接観測 (タスク 11.1) と同等の不変条件を、クエリ API 経由で確認する。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1, 2 });
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var goExisting = new GameObject("ExceptQueryExistingCam");
            var goFailing = new GameObject("ExceptQueryFailingCam");
            try
            {
                var existingCamera = goExisting.AddComponent<Camera>();
                assigner.AssignCamera(existingCamera, 0, null);

                store.ThrowSpoutSenderCreationOnAssignCamera();

                var failingCamera = goFailing.AddComponent<Camera>();
                Assert.Throws<SpoutSenderCreationException>(
                    () => assigner.AssignCamera(failingCamera, 2, null));

                var records = assigner.GetCurrentAssignments();
                Assert.That(records.Count, Is.EqualTo(1),
                    "既存アサインのみが残り、失敗対象は登録されない (Req 5.7 / 10.8)。");
                Assert.That(records[0].DisplayIndex, Is.EqualTo(0),
                    "既存アサイン (index=0) はクエリ API 経由でも保持される。");
            }
            finally
            {
                assigner.Dispose();
                UnityEngine.Object.DestroyImmediate(goExisting);
                UnityEngine.Object.DestroyImmediate(goFailing);
            }
        }

        [Test]
        public void AssignRenderTexture_WhenStoreThrowsSpoutSenderCreationException_QueryApiReportsNoNewAssignment()
        {
            // Req 10.5 / 10.8: AssignRenderTexture 経路でも下位層例外発生時は
            // 内部状態未変更であることをクエリ API 経由で確認する。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1 });
            var store = new FakeSpoutSenderStore();
            store.ThrowSpoutSenderCreationOnAssignRenderTexture();
            var assigner = new DisplayAssigner(provider, store);

            var rt = new RenderTexture(32, 32, 0);
            try
            {
                Assert.Throws<SpoutSenderCreationException>(
                    () => assigner.AssignRenderTexture(rt, 0));

                var records = assigner.GetCurrentAssignments();
                Assert.That(records.Count, Is.EqualTo(0),
                    "RenderTexture 経路の下位層失敗時もクエリ API 経由で新規アサインは観測されない (Req 10.8)。");
            }
            finally
            {
                assigner.Dispose();
                UnityEngine.Object.DestroyImmediate(rt);
            }
        }

        [Test]
        public void AssignCamera_WhenStoreThrowsUnknownException_QueryApiReportsNoNewAssignment()
        {
            // Req 10.6 / 10.7 / 10.8: 未知例外 (SpoutSenderCreationException 以外) も
            // ラップせず再伝播され、内部状態は未変更であることをクエリ API 経由で確認する。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1 });
            var store = new FakeSpoutSenderStore();
            store.AssignCameraExceptionFactory = (_, __, ___) =>
                new InvalidOperationException("forced unknown failure");
            var assigner = new DisplayAssigner(provider, store);

            var go = new GameObject("ExceptQueryUnknownCam");
            try
            {
                var camera = go.AddComponent<Camera>();

                Assert.Throws<InvalidOperationException>(
                    () => assigner.AssignCamera(camera, 0, null),
                    "未知例外も独自例外型でラップされず再伝播される (Req 10.6 / 10.7)。");

                var records = assigner.GetCurrentAssignments();
                Assert.That(records.Count, Is.EqualTo(0),
                    "未知例外でもクエリ API 経由で新規アサインは観測されない (Req 10.8)。");
            }
            finally
            {
                assigner.Dispose();
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        // ===== タスク 13.2 観測条件 2: 100 件アサインの軽量ベンチマーク =====

        [Test]
        public void AssignCamera_HundredAssignmentsBatch_CompletesWithinFiftyMilliseconds()
        {
            // Req 5.1 / 5.5 / D-1: アサイン操作呼び出し毎に IDisplayInfoProvider.GetDisplays() を
            // 呼び出してもなお、100 件の一括アサインが 50ms 以内に完了することを観測する。
            // 100 個の独立した論理番号集合 (0..99) を Provider に与え、各番号に独立した Camera を
            // アサインする。GetCurrentAssignments / 内部スロット数 / Provider 呼び出し回数も
            // 同時に検証することで、ベンチマーク経路が「正しく 100 件アサインしている」ことを担保する。
            var indexes = new int[BenchmarkAssignCount];
            for (var i = 0; i < indexes.Length; i++)
            {
                indexes[i] = i;
            }

            var provider = new InMemoryDisplayInfoProvider(indexes);
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var gameObjects = new GameObject[BenchmarkAssignCount];
            var cameras = new Camera[BenchmarkAssignCount];
            for (var i = 0; i < BenchmarkAssignCount; i++)
            {
                gameObjects[i] = new GameObject("BenchmarkCam_" + i);
                cameras[i] = gameObjects[i].AddComponent<Camera>();
            }

            try
            {
                // 計測前に Provider の問い合わせ履歴をクリアし、ベンチマーク区間中の
                // GetDisplays 呼び出し回数のみを後段で観測できるようにする (Req 5.1 / 5.5)。
                provider.ResetRecording();

                var stopwatch = Stopwatch.StartNew();
                for (var i = 0; i < BenchmarkAssignCount; i++)
                {
                    assigner.AssignCamera(cameras[i], i, null);
                }
                stopwatch.Stop();

                var elapsedMs = stopwatch.ElapsedMilliseconds;

                // ベンチマーク結果ログ (タスク 13.2 観測可能な完了条件「ベンチマーク結果ログ」)。
                UnityEngine.Debug.Log(
                    "[Benchmark] AssignCamera x" + BenchmarkAssignCount + ": "
                    + elapsedMs + "ms (budget=" + BenchmarkBudgetMilliseconds + "ms, "
                    + "GetDisplays calls=" + provider.GetDisplaysCallCount + ")");

                Assert.That(elapsedMs, Is.LessThanOrEqualTo(BenchmarkBudgetMilliseconds),
                    "Req 5.1 / D-1: 100 件の Camera アサインは 50ms 以内に完了する "
                    + "(GetDisplays 呼び出しがアサイン毎に走る前提でも許容レイテンシに収まる)。"
                    + " 実測値=" + elapsedMs + "ms");

                Assert.That(provider.GetDisplaysCallCount, Is.EqualTo(BenchmarkAssignCount),
                    "Req 5.1 / 5.5: アサイン呼び出し毎に IDisplayInfoProvider.GetDisplays() が"
                    + "呼ばれる (キャッシュしない / 単一呼び出し内部のみローカル保持)。");

                var records = assigner.GetCurrentAssignments();
                Assert.That(records.Count, Is.EqualTo(BenchmarkAssignCount),
                    "100 件のアサインがすべて成功し、クエリ API 経由でも 100 件として観測される。");
                Assert.That(store.CountOf(FakeSpoutSenderStore.CallKind.AssignCamera),
                    Is.EqualTo(BenchmarkAssignCount),
                    "FakeSpoutSenderStore.AssignCamera は 100 回呼ばれる (差し替え抑止経路は走らない)。");
            }
            finally
            {
                assigner.Dispose();
                for (var i = 0; i < gameObjects.Length; i++)
                {
                    if (gameObjects[i] != null)
                    {
                        UnityEngine.Object.DestroyImmediate(gameObjects[i]);
                    }
                }
            }
        }
    }
}
