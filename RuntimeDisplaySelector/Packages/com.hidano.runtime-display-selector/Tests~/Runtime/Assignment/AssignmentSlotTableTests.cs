using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Hidano.RuntimeDisplaySelector.Assignment.Tests
{
    /// <summary>
    /// <see cref="AssignmentSlotTable"/> および <see cref="CameraSlot"/> /
    /// <see cref="RenderTextureSlot"/> の internal 契約を検証する EditMode テスト (タスク 4.1)。
    /// 論理ディスプレイ番号をキーとした主辞書と Camera を逆引きする副次インデックスの整合性、
    /// Camera スロットと RenderTexture スロットを排他的に保持する Upsert の差し替え挙動、
    /// および <see cref="AssignmentSlotTable.Snapshot"/> の不変スナップショット契約を固定する。
    /// </summary>
    public sealed class AssignmentSlotTableTests
    {
        [Test]
        public void TryGet_OnEmptyTable_ReturnsFalse()
        {
            var table = new AssignmentSlotTable();

            var found = table.TryGet(0, out var slot);

            Assert.That(found, Is.False);
            Assert.That(slot, Is.Null);
            Assert.That(table.Count, Is.EqualTo(0));
        }

        [Test]
        public void Upsert_CameraSlot_StoresSlotAndUpdatesReverseIndex()
        {
            var go = new GameObject("Cam");
            try
            {
                var camera = go.AddComponent<Camera>();
                var table = new AssignmentSlotTable();
                var rect = new Rect(0f, 0f, 0.5f, 1f);

                table.Upsert(new CameraSlot(2, camera, rect, "Cam"));

                Assert.That(table.Count, Is.EqualTo(1));
                Assert.That(table.TryGet(2, out var slot), Is.True);
                var cameraSlot = slot as CameraSlot;
                Assert.That(cameraSlot, Is.Not.Null);
                Assert.That(cameraSlot.LogicalIndex, Is.EqualTo(2));
                Assert.That(cameraSlot.Camera, Is.SameAs(camera));
                Assert.That(cameraSlot.ViewportRect, Is.EqualTo(rect));
                Assert.That(cameraSlot.CameraPath, Is.EqualTo("Cam"));
                Assert.That(table.GetCameraLogicalIndexes(camera), Is.EquivalentTo(new[] { 2 }));
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void Upsert_RenderTextureSlot_StoresSlotWithoutCameraReverseIndex()
        {
            var go = new GameObject("Cam");
            var rt = new RenderTexture(64, 32, 0);
            try
            {
                var camera = go.AddComponent<Camera>();
                var table = new AssignmentSlotTable();

                table.Upsert(new RenderTextureSlot(0, rt));

                Assert.That(table.Count, Is.EqualTo(1));
                Assert.That(table.TryGet(0, out var slot), Is.True);
                var rtSlot = slot as RenderTextureSlot;
                Assert.That(rtSlot, Is.Not.Null);
                Assert.That(rtSlot.LogicalIndex, Is.EqualTo(0));
                Assert.That(rtSlot.RenderTexture, Is.SameAs(rt));
                Assert.That(table.GetCameraLogicalIndexes(camera), Is.Empty);
            }
            finally
            {
                Object.DestroyImmediate(rt);
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void Upsert_CameraThenRenderTexture_OnSameLogicalIndex_SwitchesKindExclusively()
        {
            var go = new GameObject("Cam");
            var rt = new RenderTexture(64, 32, 0);
            try
            {
                var camera = go.AddComponent<Camera>();
                var table = new AssignmentSlotTable();
                table.Upsert(new CameraSlot(0, camera, null, "Cam"));

                table.Upsert(new RenderTextureSlot(0, rt));

                Assert.That(table.Count, Is.EqualTo(1));
                Assert.That(table.TryGet(0, out var slot), Is.True);
                Assert.That(slot, Is.InstanceOf<RenderTextureSlot>());
                Assert.That(slot, Is.Not.InstanceOf<CameraSlot>());
                // Camera 副次インデックスから当該論理番号が外されていること (排他性 / 副次インデックス整合)
                Assert.That(table.GetCameraLogicalIndexes(camera), Is.Empty);
            }
            finally
            {
                Object.DestroyImmediate(rt);
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void Upsert_RenderTextureThenCamera_OnSameLogicalIndex_SwitchesKindExclusively()
        {
            var go = new GameObject("Cam");
            var rt = new RenderTexture(64, 32, 0);
            try
            {
                var camera = go.AddComponent<Camera>();
                var table = new AssignmentSlotTable();
                table.Upsert(new RenderTextureSlot(1, rt));

                table.Upsert(new CameraSlot(1, camera, null, "Cam"));

                Assert.That(table.Count, Is.EqualTo(1));
                Assert.That(table.TryGet(1, out var slot), Is.True);
                Assert.That(slot, Is.InstanceOf<CameraSlot>());
                Assert.That(slot, Is.Not.InstanceOf<RenderTextureSlot>());
                Assert.That(table.GetCameraLogicalIndexes(camera), Is.EquivalentTo(new[] { 1 }));
            }
            finally
            {
                Object.DestroyImmediate(rt);
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void Upsert_DifferentCameraOnSameLogicalIndex_RebuildsReverseIndex()
        {
            var goA = new GameObject("A");
            var goB = new GameObject("B");
            try
            {
                var cameraA = goA.AddComponent<Camera>();
                var cameraB = goB.AddComponent<Camera>();
                var table = new AssignmentSlotTable();
                table.Upsert(new CameraSlot(0, cameraA, null, "A"));

                table.Upsert(new CameraSlot(0, cameraB, null, "B"));

                Assert.That(table.GetCameraLogicalIndexes(cameraA), Is.Empty);
                Assert.That(table.GetCameraLogicalIndexes(cameraB), Is.EquivalentTo(new[] { 0 }));
            }
            finally
            {
                Object.DestroyImmediate(goA);
                Object.DestroyImmediate(goB);
            }
        }

        [Test]
        public void Upsert_SameCameraOnMultipleLogicalIndexes_AccumulatesReverseIndex()
        {
            var go = new GameObject("Cam");
            try
            {
                var camera = go.AddComponent<Camera>();
                var table = new AssignmentSlotTable();

                table.Upsert(new CameraSlot(0, camera, null, "Cam"));
                table.Upsert(new CameraSlot(1, camera, null, "Cam"));

                Assert.That(table.Count, Is.EqualTo(2));
                Assert.That(table.GetCameraLogicalIndexes(camera), Is.EquivalentTo(new[] { 0, 1 }));
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void Remove_ExistingCameraSlot_ClearsBothPrimaryAndReverseIndex()
        {
            var go = new GameObject("Cam");
            try
            {
                var camera = go.AddComponent<Camera>();
                var table = new AssignmentSlotTable();
                table.Upsert(new CameraSlot(0, camera, null, "Cam"));
                table.Upsert(new CameraSlot(1, camera, null, "Cam"));

                var removed = table.Remove(0);

                Assert.That(removed, Is.True);
                Assert.That(table.TryGet(0, out _), Is.False);
                Assert.That(table.GetCameraLogicalIndexes(camera), Is.EquivalentTo(new[] { 1 }));
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void Remove_LastLogicalIndexOfCamera_DropsCameraFromReverseIndex()
        {
            var go = new GameObject("Cam");
            try
            {
                var camera = go.AddComponent<Camera>();
                var table = new AssignmentSlotTable();
                table.Upsert(new CameraSlot(0, camera, null, "Cam"));

                var removed = table.Remove(0);

                Assert.That(removed, Is.True);
                Assert.That(table.GetCameraLogicalIndexes(camera), Is.Empty);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void Remove_NonExistingLogicalIndex_ReturnsFalseAndKeepsState()
        {
            var go = new GameObject("Cam");
            try
            {
                var camera = go.AddComponent<Camera>();
                var table = new AssignmentSlotTable();
                table.Upsert(new CameraSlot(0, camera, null, "Cam"));

                var removed = table.Remove(99);

                Assert.That(removed, Is.False);
                Assert.That(table.Count, Is.EqualTo(1));
                Assert.That(table.GetCameraLogicalIndexes(camera), Is.EquivalentTo(new[] { 0 }));
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void Snapshot_ReturnsAllSlotsAndIsIndependentFromSubsequentMutation()
        {
            var go = new GameObject("Cam");
            var rt = new RenderTexture(64, 32, 0);
            try
            {
                var camera = go.AddComponent<Camera>();
                var table = new AssignmentSlotTable();
                table.Upsert(new CameraSlot(0, camera, null, "Cam"));
                table.Upsert(new RenderTextureSlot(1, rt));

                var snapshot = table.Snapshot();

                Assert.That(snapshot.Count, Is.EqualTo(2));
                var indexes = new HashSet<int>();
                foreach (var entry in snapshot)
                {
                    indexes.Add(entry.LogicalIndex);
                }
                Assert.That(indexes, Is.EquivalentTo(new[] { 0, 1 }));

                // 内部状態を変更しても、過去に取得したスナップショットは影響を受けない
                table.Remove(0);
                table.Remove(1);
                Assert.That(snapshot.Count, Is.EqualTo(2));
                Assert.That(table.Count, Is.EqualTo(0));
            }
            finally
            {
                Object.DestroyImmediate(rt);
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void GetCameraLogicalIndexes_ForUnknownCamera_ReturnsEmpty()
        {
            var go = new GameObject("Cam");
            try
            {
                var camera = go.AddComponent<Camera>();
                var table = new AssignmentSlotTable();

                var result = table.GetCameraLogicalIndexes(camera);

                Assert.That(result, Is.Empty);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
