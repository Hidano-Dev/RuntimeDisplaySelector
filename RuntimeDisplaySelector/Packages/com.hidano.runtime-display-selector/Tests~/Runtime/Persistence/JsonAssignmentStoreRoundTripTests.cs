using System;
using System.Collections.Generic;
using System.IO;
using Hidano.RuntimeDisplaySelector.Persistence.Tests.Fakes;
using NUnit.Framework;
using UnityEngine.TestTools;

namespace Hidano.RuntimeDisplaySelector.Persistence.Tests
{
    /// <summary>
    /// assignment-persistence タスク 2.8: <see cref="JsonAssignmentStore.Save"/> →
    /// <see cref="JsonAssignmentStore.Load"/> のラウンドトリップ
    /// (Req 2.4 / 3.3 / 5.6) を pin する EditMode テスト群。
    /// </summary>
    /// <remarks>
    /// <para>
    /// 任意一時ファイルへ 3 件の <see cref="AssignmentRecord"/> を Save し、Load 後に
    /// <see cref="AssignmentRecord.CameraPath"/> / <see cref="AssignmentRecord.DisplayIndex"/>
    /// / <see cref="AssignmentRecord.ViewportRect"/> / <see cref="AssignmentRecord.SenderName"/>
    /// が順序込みで完全一致することを検証する。
    /// </para>
    /// <para>
    /// バッチには <see cref="AssignmentRecord.ViewportRect"/> が <c>null</c> のレコードと
    /// 非 <c>null</c> のレコードを同時に含める。
    /// </para>
    /// </remarks>
    public sealed class JsonAssignmentStoreRoundTripTests
    {
        private string _tempDirectory;

        [SetUp]
        public void SetUp()
        {
            _tempDirectory = Path.Combine(
                Path.GetTempPath(),
                "rds-persist-2_8-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDirectory);
        }

        [TearDown]
        public void TearDown()
        {
            if (_tempDirectory != null && Directory.Exists(_tempDirectory))
            {
                try
                {
                    Directory.Delete(_tempDirectory, recursive: true);
                }
                catch
                {
                    // ベストエフォート削除。テスト失敗を上書きしない。
                }
            }
        }

        [Test]
        public void SaveThenLoad_PreservesAllFieldsAndOrder_AcrossThreeRecords()
        {
            var targetPath = Path.Combine(_tempDirectory, "round-trip.json");

            var original = new[]
            {
                new AssignmentRecord(
                    cameraPath: "Root/CameraA",
                    displayIndex: 0,
                    viewportRect: null,
                    senderName: null),
                new AssignmentRecord(
                    cameraPath: "Root/Group/CameraB",
                    displayIndex: 1,
                    viewportRect: new ViewportRectValue(0f, 0f, 0.5f, 1f),
                    senderName: "SenderB"),
                new AssignmentRecord(
                    cameraPath: "Root/Group/CameraC[1]",
                    displayIndex: 2,
                    viewportRect: new ViewportRectValue(0.5f, 0.25f, 0.5f, 0.75f),
                    senderName: null),
            };

            var store = NewStore();

            var saveResult = store.Save(original, targetPath);
            Assert.That(saveResult, Is.True, "Save は成功する想定 (Req 2.4)。");
            Assert.That(File.Exists(targetPath), Is.True, "ターゲットファイルが書き出されている。");

            var loaded = store.Load(targetPath);

            Assert.That(loaded, Is.Not.Null, "Load 戻り値は常に非 null (Req 5.7)。");
            Assert.That(loaded, Is.InstanceOf<IReadOnlyList<AssignmentRecord>>(),
                "戻り値型は IReadOnlyList<AssignmentRecord> (Req 5.6)。");
            Assert.That(loaded.Count, Is.EqualTo(original.Length),
                "ラウンドトリップでレコード件数が保持される。");

            for (var i = 0; i < original.Length; i++)
            {
                AssertRecordsEqual(original[i], loaded[i], i);
            }

            LogAssert.NoUnexpectedReceived();
        }

        // -----------------------------------------------------------------
        // Helpers
        // -----------------------------------------------------------------

        private static JsonAssignmentStore NewStore()
        {
            var assigner = new InMemoryDisplayAssigner();
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1, 2 });
            return new JsonAssignmentStore(assigner, provider);
        }

        private static void AssertRecordsEqual(AssignmentRecord expected, AssignmentRecord actual, int index)
        {
            Assert.That(actual.CameraPath, Is.EqualTo(expected.CameraPath),
                $"records[{index}].CameraPath がラウンドトリップで一致する必要がある。");
            Assert.That(actual.DisplayIndex, Is.EqualTo(expected.DisplayIndex),
                $"records[{index}].DisplayIndex がラウンドトリップで一致する必要がある。");
            Assert.That(actual.SenderName, Is.EqualTo(expected.SenderName),
                $"records[{index}].SenderName が null 含めて一致する必要がある。");

            if (expected.ViewportRect.HasValue)
            {
                Assert.That(actual.ViewportRect.HasValue, Is.True,
                    $"records[{index}].ViewportRect は非 null のまま復元される必要がある。");
                var e = expected.ViewportRect.Value;
                var a = actual.ViewportRect.Value;
                Assert.That(a.X, Is.EqualTo(e.X).Within(1e-6f),
                    $"records[{index}].ViewportRect.X が一致する必要がある。");
                Assert.That(a.Y, Is.EqualTo(e.Y).Within(1e-6f),
                    $"records[{index}].ViewportRect.Y が一致する必要がある。");
                Assert.That(a.Width, Is.EqualTo(e.Width).Within(1e-6f),
                    $"records[{index}].ViewportRect.Width が一致する必要がある。");
                Assert.That(a.Height, Is.EqualTo(e.Height).Within(1e-6f),
                    $"records[{index}].ViewportRect.Height が一致する必要がある。");
            }
            else
            {
                Assert.That(actual.ViewportRect.HasValue, Is.False,
                    $"records[{index}].ViewportRect は null のまま復元される必要がある (Req 3.3)。");
            }
        }
    }
}
