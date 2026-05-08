using NUnit.Framework;
using UnityEngine;
using Hidano.RuntimeDisplaySelector.Assignment.Tests.Support;

namespace Hidano.RuntimeDisplaySelector.Assignment.Tests
{
    /// <summary>
    /// <see cref="DisplayAssigner.GetCurrentAssignments"/> における
    /// <see cref="RenderTextureSlot"/> の表現規約 (タスク 10.2) を検証する EditMode テスト。
    /// </summary>
    /// <remarks>
    /// Req 8.2 / 8.6 / D-10 を観測する。
    /// 本 spec の契約は「<see cref="AssignmentRecord.CameraPath"/> が <see cref="string.Empty"/>
    /// (= <c>null</c> を <see cref="AssignmentRecord"/> コンストラクタが正規化した値)
    /// であることを以て RenderTexture モードのレコードと判別する」というもの。
    /// <see cref="CameraSlot"/> は必ず非空の <see cref="CameraPathResolver"/> 解決値を保持する
    /// (Req 9.5 / 9.6 / 9.8) ため、空文字判定で両モードを排他的に識別可能である。
    /// </remarks>
    public sealed class DisplayAssignerGetCurrentAssignmentsRenderTextureTests
    {
        [Test]
        public void GetCurrentAssignments_AfterAssignRenderTexture_ReturnsRecordWithEmptyCameraPath()
        {
            // Req 8.2 / 8.6 / D-10: RenderTexture アサイン後の AssignmentRecord は
            // (a) DisplayIndex がアサイン番号と一致し、
            // (b) CameraPath が空文字 (= AssignmentRecord コンストラクタが null を正規化した値) であり、
            // (c) ViewportRect が null である (RenderTexture モードでは Rect 概念が成立しない / Req 3.3)、
            // という規約に従うことを検証する。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1, 2 });
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var rt = new RenderTexture(64, 64, 0);
            try
            {
                assigner.AssignRenderTexture(rt, 1);

                var records = assigner.GetCurrentAssignments();

                Assert.That(records, Is.Not.Null,
                    "GetCurrentAssignments の戻り値は null であってはならない (Req 8.3)。");
                Assert.That(records.Count, Is.EqualTo(1),
                    "1 件の RenderTexture アサイン後は 1 要素のコレクションが返る。");

                var record = records[0];
                Assert.That(record.DisplayIndex, Is.EqualTo(1),
                    "DisplayIndex はアサイン時の論理ディスプレイ番号と一致する。");
                Assert.That(
                    string.IsNullOrEmpty(record.CameraPath),
                    Is.True,
                    "RenderTexture スロットの AssignmentRecord は CameraPath が空 (null/Empty) で表現される (Req 8.2 / D-10)。");
                Assert.That(record.ViewportRect, Is.Null,
                    "RenderTexture モードでは ViewportRect は null として返される (Req 3.3 / D-9)。");
            }
            finally
            {
                Object.DestroyImmediate(rt);
            }
        }

        [Test]
        public void GetCurrentAssignments_RenderTextureRecord_HasEmptyCameraPathExactly()
        {
            // RT スロット由来レコードの CameraPath は string.Empty に正規化されている
            // (AssignmentRecord コンストラクタによる null 正規化)。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1 });
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var rt = new RenderTexture(32, 32, 0);
            try
            {
                assigner.AssignRenderTexture(rt, 0);

                var records = assigner.GetCurrentAssignments();

                Assert.That(records.Count, Is.EqualTo(1));
                Assert.That(records[0].CameraPath, Is.EqualTo(string.Empty),
                    "RenderTexture スロット由来レコードの CameraPath は string.Empty に正規化される。");
            }
            finally
            {
                Object.DestroyImmediate(rt);
            }
        }

        [Test]
        public void GetCurrentAssignments_MixedCameraAndRenderTexture_DistinguishableByCameraPath()
        {
            // Camera スロットと RenderTexture スロットが混在するクエリ結果において、
            // CameraPath の空判定 (string.IsNullOrEmpty) のみで両モードを排他的に識別できる。
            // CameraSlot は CameraPathResolver で解決された非空文字列を保持する (Req 9.5 / 9.6 / 9.8)。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1, 2 });
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var go = new GameObject("MixedQueryCamera");
            var rt = new RenderTexture(64, 64, 0);
            try
            {
                var camera = go.AddComponent<Camera>();
                assigner.AssignCamera(camera, 0, null);
                assigner.AssignRenderTexture(rt, 2);

                var records = assigner.GetCurrentAssignments();

                Assert.That(records.Count, Is.EqualTo(2));

                // 昇順整列: index 0 が Camera、index 2 が RenderTexture。
                Assert.That(records[0].DisplayIndex, Is.EqualTo(0));
                Assert.That(
                    string.IsNullOrEmpty(records[0].CameraPath),
                    Is.False,
                    "Camera スロット由来レコードは CameraPathResolver 解決値 (非空) を保持する (Req 9.8)。");

                Assert.That(records[1].DisplayIndex, Is.EqualTo(2));
                Assert.That(
                    string.IsNullOrEmpty(records[1].CameraPath),
                    Is.True,
                    "RenderTexture スロット由来レコードは CameraPath 空 (= RT モードマーカ / D-10)。");
                Assert.That(records[1].ViewportRect, Is.Null,
                    "RenderTexture モードレコードの ViewportRect は null である。");
            }
            finally
            {
                Object.DestroyImmediate(go);
                Object.DestroyImmediate(rt);
            }
        }

        [Test]
        public void GetCurrentAssignments_MultipleRenderTextureRecords_AllHaveEmptyCameraPath()
        {
            // 複数の RenderTexture スロット (異なる論理番号への独立アサイン) が同時に存在する場合、
            // すべてのレコードで CameraPath が空となる。各レコードは DisplayIndex 昇順で返る。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1, 2, 3 });
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var rtA = new RenderTexture(64, 64, 0);
            var rtB = new RenderTexture(64, 64, 0);
            try
            {
                assigner.AssignRenderTexture(rtA, 1);
                assigner.AssignRenderTexture(rtB, 3);

                var records = assigner.GetCurrentAssignments();

                Assert.That(records.Count, Is.EqualTo(2));
                Assert.That(records[0].DisplayIndex, Is.EqualTo(1));
                Assert.That(records[1].DisplayIndex, Is.EqualTo(3));

                foreach (var record in records)
                {
                    Assert.That(
                        string.IsNullOrEmpty(record.CameraPath),
                        Is.True,
                        "全 RenderTexture スロット由来レコードの CameraPath は空。");
                    Assert.That(record.ViewportRect, Is.Null,
                        "RenderTexture モードレコードの ViewportRect は null。");
                }
            }
            finally
            {
                Object.DestroyImmediate(rtA);
                Object.DestroyImmediate(rtB);
            }
        }
    }
}
