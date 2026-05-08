using System;
using NUnit.Framework;
using UnityEngine;

namespace Hidano.RuntimeDisplaySelector.Assignment.Tests
{
    /// <summary>
    /// <see cref="MirrorDetector"/> のミラー検知ロジックを検証する EditMode テスト (タスク 9.1 / Req 7.1 / 7.5)。
    /// </summary>
    /// <remarks>
    /// <para>
    /// 検証対象は「新規 (camera, newLogicalIndex) アサインが、同一 Camera を 2 以上の論理番号に
    /// 並行アサインする状態 (= ミラー送出) を構成するか否か」を判定する純関数。
    /// 内部状態テーブル <see cref="AssignmentSlotTable"/> の副次インデックス
    /// (Camera → 論理番号集合) に基づき判定する (design line 228)。
    /// </para>
    /// </remarks>
    public sealed class MirrorDetectorTests
    {
        [Test]
        public void WouldBeMirror_FirstAssignment_ReturnsFalse()
        {
            // 1 つ目の論理番号への新規アサインはミラー送出にならない (Req 7.1 / 7.5)。
            var go = new GameObject("Cam");
            try
            {
                var camera = go.AddComponent<Camera>();
                var table = new AssignmentSlotTable();

                var result = MirrorDetector.WouldBeMirror(table, camera, 0);

                Assert.That(result, Is.False,
                    "未アサイン状態の Camera への 1 つ目の論理番号アサインはミラー送出ではない。");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void WouldBeMirror_SameCameraSecondLogicalIndex_ReturnsTrue()
        {
            // 同一 Camera を異なる論理番号 0 / 1 に順次アサインすると、
            // 2 回目アサイン時にミラー検知が true を返す (タスク 9.1 観測条件)。
            var go = new GameObject("Cam");
            try
            {
                var camera = go.AddComponent<Camera>();
                var table = new AssignmentSlotTable();
                table.Upsert(new CameraSlot(0, camera, null, "Cam"));

                var result = MirrorDetector.WouldBeMirror(table, camera, 1);

                Assert.That(result, Is.True,
                    "同一 Camera が論理番号 0 にアサイン済みの状態で論理番号 1 へ追加アサインする場合、" +
                    "ミラー送出 (1 Camera → 2 論理番号) が成立するため true。");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void WouldBeMirror_DuplicateSameLogicalIndex_ReturnsFalse()
        {
            // 既に (camera, 0) でアサイン済みの状態で同じ (camera, 0) を再アサインしても
            // 「他の論理番号には未アサイン」のためミラー送出ではない (Req 6.6 重複アサインと整合)。
            var go = new GameObject("Cam");
            try
            {
                var camera = go.AddComponent<Camera>();
                var table = new AssignmentSlotTable();
                table.Upsert(new CameraSlot(0, camera, null, "Cam"));

                var result = MirrorDetector.WouldBeMirror(table, camera, 0);

                Assert.That(result, Is.False,
                    "同一 (Camera, 論理番号) への重複アサインはミラー送出ではない (他論理番号への並行アサインがないため)。");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void WouldBeMirror_DifferentCameraSameTable_ReturnsFalse()
        {
            // 別 Camera が論理番号 0 にアサインされていても、新規 Camera のアサイン判定では
            // 副次インデックス (Camera 別) を参照するため false (参照一致で判定 / design line 228)。
            var goA = new GameObject("A");
            var goB = new GameObject("B");
            try
            {
                var cameraA = goA.AddComponent<Camera>();
                var cameraB = goB.AddComponent<Camera>();
                var table = new AssignmentSlotTable();
                table.Upsert(new CameraSlot(0, cameraA, null, "A"));

                var result = MirrorDetector.WouldBeMirror(table, cameraB, 1);

                Assert.That(result, Is.False,
                    "異なる Camera インスタンスは別キー扱い (ReferenceEquals) のため、" +
                    "他 Camera のアサイン状況はミラー検知に影響しない。");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(goA);
                UnityEngine.Object.DestroyImmediate(goB);
            }
        }

        [Test]
        public void WouldBeMirror_AlreadyMirroredAdditionalLogicalIndex_ReturnsTrue()
        {
            // 既に 2 論理番号にミラー送出中の Camera を 3 つ目の論理番号にアサインする場合も
            // ミラー送出は継続するため true。
            var go = new GameObject("Cam");
            try
            {
                var camera = go.AddComponent<Camera>();
                var table = new AssignmentSlotTable();
                table.Upsert(new CameraSlot(0, camera, null, "Cam"));
                table.Upsert(new CameraSlot(1, camera, null, "Cam"));

                var result = MirrorDetector.WouldBeMirror(table, camera, 2);

                Assert.That(result, Is.True,
                    "既にミラー送出中 (2 論理番号) の Camera を 3 つ目に追加する場合もミラー送出が継続するため true。");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void WouldBeMirror_RenderTextureSlotOnOtherIndex_DoesNotInfluenceCameraDetection()
        {
            // 副次インデックスは Camera スロットに対してのみ更新される (RenderTextureSlot は除外)。
            // 別論理番号で別種別 (RenderTextureSlot) が登録されていても、Camera 単体としては未アサイン。
            var go = new GameObject("Cam");
            var rt = new RenderTexture(64, 32, 0);
            try
            {
                var camera = go.AddComponent<Camera>();
                var table = new AssignmentSlotTable();
                table.Upsert(new RenderTextureSlot(0, rt));

                var result = MirrorDetector.WouldBeMirror(table, camera, 1);

                Assert.That(result, Is.False,
                    "RenderTextureSlot は Camera 副次インデックスに含まれないため、" +
                    "Camera ミラー検知に影響しない (排他性 / 副次インデックス整合)。");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(rt);
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void WouldBeMirror_NullSlots_ThrowsArgumentNullException()
        {
            var go = new GameObject("Cam");
            try
            {
                var camera = go.AddComponent<Camera>();

                Assert.Throws<ArgumentNullException>(() =>
                    MirrorDetector.WouldBeMirror(null, camera, 0));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void WouldBeMirror_NullCamera_ThrowsArgumentNullException()
        {
            var table = new AssignmentSlotTable();

            Assert.Throws<ArgumentNullException>(() =>
                MirrorDetector.WouldBeMirror(table, null, 0));
        }
    }
}
