using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Hidano.RuntimeDisplaySelector.Assignment.Tests.Support;

namespace Hidano.RuntimeDisplaySelector.Assignment.Tests
{
    /// <summary>
    /// <see cref="DisplayAssigner.Dispose"/> の終端解放動作 (タスク 11.2 / Req 7.6 / 11.5) を検証する EditMode テスト。
    /// </summary>
    /// <remarks>
    /// <para>
    /// 観測対象 (タスク 11.2):
    /// </para>
    /// <list type="number">
    ///   <item>
    ///   複数アサイン状態で <see cref="DisplayAssigner.Dispose"/> を呼ぶと、各論理番号に対して
    ///   <see cref="ISpoutSenderStore.Release(int)"/> が呼ばれ、中間 RT が存在すれば全て破棄される
    ///   (Req 11.5 / 7.6)。
    ///   </item>
    ///   <item>
    ///   <see cref="DisplayAssigner.Dispose"/> を複数回呼んでも例外を投げず、2 回目以降は
    ///   <see cref="ISpoutSenderStore.Release(int)"/> を再実行しない (冪等; Req 11.5)。
    ///   </item>
    ///   <item>
    ///   <see cref="ISpoutSenderStore"/> 自身の <c>Dispose</c> は呼ばない
    ///   (オーナーシップは外部、R-D / design line 231)。<see cref="ISpoutSenderStore"/> インターフェースは
    ///   <see cref="IDisposable"/> を継承しないため、本テストでは「<c>ReleaseAll</c> も呼ばれない」
    ///   ことで store 全体一括の終端 API も呼んでいない契約を観測する。
    ///   </item>
    ///   <item>
    ///   Dispose 中に下位層 (<see cref="ISpoutSenderStore.Release(int)"/>) が例外を投げても、
    ///   ベストエフォートで <see cref="Debug.LogError"/> 記録し、残り解放処理を継続する
    ///   (design line 745 / spout-sender-integration Req 5.6 整合)。
    ///   </item>
    /// </list>
    /// </remarks>
    public sealed class DisplayAssignerDisposeTests
    {
        [Test]
        public void Dispose_OnMultipleAssignedSlots_CallsStoreReleaseForEachIndex()
        {
            // 複数アサイン状態で Dispose を呼ぶと、各論理番号に対して Release(index) が呼ばれる
            // (Req 11.5 / design line 219)。Camera スロット / RenderTexture スロット混在でも同様。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1, 2 });
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var go = new GameObject("DisposeMultipleAssignedCam");
            RenderTexture rt = null;
            try
            {
                var camera = go.AddComponent<Camera>();
                rt = new RenderTexture(64, 64, 0);
                rt.Create();

                assigner.AssignCamera(camera, 0, null);
                assigner.AssignRenderTexture(rt, 1);
                assigner.AssignCamera(camera, 2, null); // 0 と 2 でミラー検知

                store.ResetRecording();

                assigner.Dispose();

                // Release は各論理番号 (0, 1, 2) に対してそれぞれ呼ばれる。
                var releaseIndexes = new HashSet<int>();
                for (var i = 0; i < store.Calls.Count; i++)
                {
                    if (store.Calls[i].Kind == FakeSpoutSenderStore.CallKind.Release)
                    {
                        releaseIndexes.Add(store.Calls[i].DisplayIndex);
                    }
                }
                Assert.That(releaseIndexes, Is.EquivalentTo(new[] { 0, 1, 2 }),
                    "Dispose は各アサイン済み論理番号に対して Release を 1 回ずつ呼ぶ (Req 11.5)。");
                Assert.That(
                    store.CountOf(FakeSpoutSenderStore.CallKind.Release),
                    Is.EqualTo(3),
                    "Release は重複なく各論理番号 1 回のみ呼ばれる。");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
                if (rt != null)
                {
                    UnityEngine.Object.DestroyImmediate(rt);
                }
            }
        }

        [Test]
        public void Dispose_OnMirrorState_DestroysIntermediateRenderTextureAndRestoresTargetTexture()
        {
            // ミラー送出中に Dispose を呼ぶと中間 RT が破棄され、Camera.targetTexture が
            // ミラー化前の値 (= null) に復元される (Req 7.6 / 11.5)。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1 }, 1920, 1080);
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var go = new GameObject("DisposeMirrorCam");
            try
            {
                var camera = go.AddComponent<Camera>();

                assigner.AssignCamera(camera, 0, null);
                assigner.AssignCamera(camera, 1, null); // ミラー検知 → 中間 RT 確保

                Assert.That(
                    assigner.MirrorManager.TryGetHandle(camera, out _),
                    Is.True,
                    "前提: ミラー検知後に中間 RT ハンドルが登録される。");
                Assert.That(camera.targetTexture, Is.Not.Null,
                    "前提: ミラー検知後 Camera.targetTexture は中間 RT を指す。");

                assigner.Dispose();

                Assert.That(
                    assigner.MirrorManager.TryGetHandle(camera, out _),
                    Is.False,
                    "Req 7.6 / 11.5: Dispose 後は中間 RT ハンドルが破棄される。");
                Assert.That(camera.targetTexture, Is.Null,
                    "Req 7.6 / 11.5: Dispose 後は Camera.targetTexture がミラー化前の値 (null) に復元される。");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void Dispose_CalledMultipleTimes_DoesNotThrowAndDoesNotRecallRelease()
        {
            // Dispose の冪等性 (Req 11.5): 複数回呼んでも例外を投げず、2 回目以降は
            // ISpoutSenderStore.Release を再実行しない。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1 });
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var go = new GameObject("DisposeIdempotentCam");
            try
            {
                var camera = go.AddComponent<Camera>();
                assigner.AssignCamera(camera, 0, null);
                assigner.AssignCamera(camera, 1, null); // ミラー検知

                store.ResetRecording();

                Assert.DoesNotThrow(() => assigner.Dispose(), "1 回目の Dispose は例外を投げない。");
                var releasesAfterFirstDispose = store.CountOf(FakeSpoutSenderStore.CallKind.Release);

                Assert.DoesNotThrow(() => assigner.Dispose(), "2 回目の Dispose も例外を投げない (Req 11.5)。");
                Assert.DoesNotThrow(() => assigner.Dispose(), "3 回目の Dispose も例外を投げない (Req 11.5)。");

                Assert.That(
                    store.CountOf(FakeSpoutSenderStore.CallKind.Release),
                    Is.EqualTo(releasesAfterFirstDispose),
                    "2 回目以降の Dispose では Release を再実行しない (Req 11.5 冪等)。");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void Dispose_DoesNotCallReleaseAllOnStore()
        {
            // ISpoutSenderStore のオーナーシップは外部 (R-D / design line 231)。
            // ISpoutSenderStore は IDisposable を継承していないため、
            // 「Store 全体一括の終端 API (ReleaseAll) を呼ばない」ことを観測することで
            // Dispose 連動が「個別 Release のみ」に限定されている契約を確認する。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1 });
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var go = new GameObject("DisposeNoReleaseAllCam");
            try
            {
                var camera = go.AddComponent<Camera>();
                assigner.AssignCamera(camera, 0, null);
                assigner.AssignCamera(camera, 1, null);

                store.ResetRecording();

                assigner.Dispose();

                Assert.That(
                    store.CountOf(FakeSpoutSenderStore.CallKind.ReleaseAll),
                    Is.EqualTo(0),
                    "DisplayAssigner.Dispose は ISpoutSenderStore.ReleaseAll を呼ばない (R-D / オーナーシップ外部)。");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void Dispose_WhenStoreReleaseThrows_LogsErrorAndContinuesRemainingReleases()
        {
            // Dispose 中に下位層 Release が例外を投げても、ベストエフォートで Debug.LogError 記録し、
            // 残り解放処理を継続する (design line 745 / spout-sender-integration Req 5.6 整合)。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1, 2 });
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var go = new GameObject("DisposeReleaseFailureCam");
            try
            {
                var camera = go.AddComponent<Camera>();
                assigner.AssignCamera(camera, 0, null);
                assigner.AssignCamera(camera, 1, null);
                assigner.AssignCamera(camera, 2, null);

                store.ResetRecording();

                // Dispose 中の Release で常に例外を投げる失敗モードを有効化する。
                store.ReleaseExceptionFactory = idx =>
                    new InvalidOperationException("forced release failure on index " + idx);

                // ベストエフォートで Debug.LogError を記録する想定。
                LogAssert.Expect(LogType.Error, new Regex("Failed to release sender"));
                LogAssert.Expect(LogType.Error, new Regex("Failed to release sender"));
                LogAssert.Expect(LogType.Error, new Regex("Failed to release sender"));

                Assert.DoesNotThrow(() => assigner.Dispose(),
                    "Dispose は下位層例外を吸い込んで継続する (ベストエフォート)。");

                // すべての論理番号に対して Release が試行されている (継続性の観測)。
                var releaseIndexes = new HashSet<int>();
                for (var i = 0; i < store.Calls.Count; i++)
                {
                    if (store.Calls[i].Kind == FakeSpoutSenderStore.CallKind.Release)
                    {
                        releaseIndexes.Add(store.Calls[i].DisplayIndex);
                    }
                }
                Assert.That(releaseIndexes, Is.EquivalentTo(new[] { 0, 1, 2 }),
                    "下位層が失敗しても、Dispose は残りの論理番号への Release 試行を継続する。");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void Dispose_OnEmptyAssignerWithNoAssignments_DoesNotThrowAndDoesNotCallRelease()
        {
            // アサインが 1 件もない状態の Dispose も冪等で例外を投げず、Release も呼ばれない。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1 });
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            Assert.DoesNotThrow(() => assigner.Dispose(),
                "アサイン 0 件状態の Dispose は例外を投げない (Req 11.5)。");
            Assert.That(
                store.CountOf(FakeSpoutSenderStore.CallKind.Release),
                Is.EqualTo(0),
                "アサイン 0 件状態では Release は一切呼ばれない。");
        }
    }
}
