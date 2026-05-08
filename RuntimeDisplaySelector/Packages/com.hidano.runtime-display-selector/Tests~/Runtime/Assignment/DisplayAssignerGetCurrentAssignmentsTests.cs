using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using Hidano.RuntimeDisplaySelector.Assignment.Tests.Support;

namespace Hidano.RuntimeDisplaySelector.Assignment.Tests
{
    /// <summary>
    /// <see cref="DisplayAssigner.GetCurrentAssignments"/> が
    /// <see cref="AssignmentRecord"/> の不変スナップショットを返す経路 (タスク 10.1) を検証する EditMode テスト。
    /// </summary>
    /// <remarks>
    /// Req 8.1 / 8.3 / 8.4 / 8.5 / 8.6 / 9.8 を観測する。
    /// 検証対象は Camera アサイン後の戻り値内容 (CameraPath / DisplayIndex / ViewportRect)、
    /// アサイン 0 件時の空コレクション返却、戻り値取得後の内部状態変更に影響を受けない
    /// スナップショット契約の 3 シナリオである。
    /// </remarks>
    public sealed class DisplayAssignerGetCurrentAssignmentsTests
    {
        [Test]
        public void GetCurrentAssignments_AfterAssignCameraWithViewportRect_ReturnsRecordWithExpectedFields()
        {
            // Req 8.1 / 8.2 / 9.8: Camera アサイン後の戻り値は AssignmentRecord 要素を 1 件持ち、
            // CameraPath は CameraPathResolver 解決値、DisplayIndex はアサイン番号、
            // ViewportRect は明示指定値と同値である。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1, 2 });
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var go = new GameObject("CameraQueryRecord");
            try
            {
                var camera = go.AddComponent<Camera>();
                var rect = new Rect(0.25f, 0f, 0.5f, 1f);

                assigner.AssignCamera(camera, 1, rect);

                var records = assigner.GetCurrentAssignments();

                Assert.That(records, Is.Not.Null,
                    "GetCurrentAssignments の戻り値は null であってはならない (Req 8.3)。");
                Assert.That(records.Count, Is.EqualTo(1),
                    "1 件の Camera アサイン後は 1 要素のコレクションが返る。");

                var record = records[0];
                Assert.That(record.DisplayIndex, Is.EqualTo(1));
                Assert.That(
                    record.CameraPath,
                    Is.EqualTo(CameraPathResolver.Resolve(camera)),
                    "CameraPath は CameraPathResolver で解決された値を保持する (Req 9.8)。");
                Assert.That(record.ViewportRect, Is.Not.Null);
                Assert.That(record.ViewportRect.Value.X, Is.EqualTo(rect.x));
                Assert.That(record.ViewportRect.Value.Y, Is.EqualTo(rect.y));
                Assert.That(record.ViewportRect.Value.Width, Is.EqualTo(rect.width));
                Assert.That(record.ViewportRect.Value.Height, Is.EqualTo(rect.height));
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void GetCurrentAssignments_AfterAssignCameraWithoutViewportRect_ReturnsRecordWithNullViewportRect()
        {
            // Req 8.2 / FR-06: ViewportRect 未指定 (null) の Camera アサイン後の戻り値は、
            // AssignmentRecord.ViewportRect も null として保持される (既存 Camera.rect 維持の意図)。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1 });
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var go = new GameObject("CameraQueryNullRect");
            try
            {
                var camera = go.AddComponent<Camera>();

                assigner.AssignCamera(camera, 0, null);

                var records = assigner.GetCurrentAssignments();

                Assert.That(records.Count, Is.EqualTo(1));
                Assert.That(records[0].DisplayIndex, Is.EqualTo(0));
                Assert.That(records[0].ViewportRect, Is.Null,
                    "ViewportRect 未指定 (null) は AssignmentRecord.ViewportRect でも null として保持される。");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void GetCurrentAssignments_WithoutAnyAssignments_ReturnsEmptyCollectionWithoutException()
        {
            // Req 8.3: アサインが 0 件のとき長さ 0 のコレクションを返し (null でない)、
            // 例外を投げないこと。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1 });
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            IReadOnlyList<AssignmentRecord> records = null;
            Assert.DoesNotThrow(() => records = assigner.GetCurrentAssignments());

            Assert.That(records, Is.Not.Null,
                "GetCurrentAssignments の戻り値は null であってはならない (Req 8.3)。");
            Assert.That(records.Count, Is.EqualTo(0),
                "アサイン 0 件時は長さ 0 のコレクションが返る (Req 8.3)。");
        }

        [Test]
        public void GetCurrentAssignments_ReturnsImmutableSnapshot_NotAffectedByLaterMutations()
        {
            // Req 8.4: 戻り値取得後に内部状態を変更しても、既に返されたコレクションは影響を受けない。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1, 2 });
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var goA = new GameObject("CameraSnapshotA");
            var goB = new GameObject("CameraSnapshotB");
            try
            {
                var cameraA = goA.AddComponent<Camera>();
                var cameraB = goB.AddComponent<Camera>();

                assigner.AssignCamera(cameraA, 0, null);

                var snapshot = assigner.GetCurrentAssignments();
                var snapshotCount = snapshot.Count;

                // 戻り値取得後に内部状態を変更する: 別 Camera 追加・既存 Unassign。
                assigner.AssignCamera(cameraB, 2, null);
                assigner.Unassign(0);

                // 既に返されたスナップショットは影響を受けない (Req 8.4)。
                Assert.That(snapshot.Count, Is.EqualTo(snapshotCount),
                    "戻り値取得後の Assign / Unassign で既存スナップショットの要素数は変化しない。");
                Assert.That(snapshot[0].DisplayIndex, Is.EqualTo(0),
                    "既存スナップショット要素の内容は内部状態変更で書き換わらない (Req 8.4 / 8.5)。");

                // 一方、新規呼び出しでは最新状態が反映される (snapshot 取得元の振る舞い検証)。
                var fresh = assigner.GetCurrentAssignments();
                Assert.That(fresh.Count, Is.EqualTo(1),
                    "Unassign(0) と AssignCamera(B, 2) 後の最新状態は 1 件 (index=2 のみ)。");
                Assert.That(fresh[0].DisplayIndex, Is.EqualTo(2));
            }
            finally
            {
                Object.DestroyImmediate(goA);
                Object.DestroyImmediate(goB);
            }
        }

        [Test]
        public void GetCurrentAssignments_OrdersResultsByDisplayIndexAscending()
        {
            // IDisplayAssigner 契約 (Req 8 + 親契約): 要素順序は AssignmentRecord.DisplayIndex 昇順。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1, 2, 3 });
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var go0 = new GameObject("CameraOrder0");
            var go2 = new GameObject("CameraOrder2");
            var go3 = new GameObject("CameraOrder3");
            try
            {
                var camera0 = go0.AddComponent<Camera>();
                var camera2 = go2.AddComponent<Camera>();
                var camera3 = go3.AddComponent<Camera>();

                // アサイン順序を昇順から外して登録する。
                assigner.AssignCamera(camera2, 2, null);
                assigner.AssignCamera(camera0, 0, null);
                assigner.AssignCamera(camera3, 3, null);

                var records = assigner.GetCurrentAssignments();
                Assert.That(records.Count, Is.EqualTo(3));

                var indexes = new List<int>();
                foreach (var r in records)
                {
                    indexes.Add(r.DisplayIndex);
                }
                Assert.That(indexes, Is.EqualTo(new[] { 0, 2, 3 }),
                    "GetCurrentAssignments は DisplayIndex 昇順で要素を返す。");
            }
            finally
            {
                Object.DestroyImmediate(go0);
                Object.DestroyImmediate(go2);
                Object.DestroyImmediate(go3);
            }
        }
    }
}
