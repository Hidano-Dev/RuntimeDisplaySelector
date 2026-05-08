using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Hidano.RuntimeDisplaySelector.Persistence.Tests.Fakes;
using Newtonsoft.Json;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Hidano.RuntimeDisplaySelector.Persistence.Tests
{
    /// <summary>
    /// assignment-persistence タスク 4.3: <see cref="JsonAssignmentStore.Restore"/> が
    /// <see cref="IDisplayAssigner.AssignCamera"/> を呼び出す際に、
    /// <see cref="AssignmentRecord.ViewportRect"/> の有無に応じた引数を渡すことを pin する EditMode テスト。
    /// </summary>
    /// <remarks>
    /// <para>
    /// 観測対象は (a) ViewportRect が非 null のレコードでは <see cref="UnityEngine.Rect"/> に変換した値が
    /// 第 3 引数として伝播すること、(b) ViewportRect が null のレコードでは <c>null</c> が伝播し、
    /// 既存 <see cref="Camera.rect"/> を変更しない意図 (FR-06) が保たれること、
    /// (c) 両レコードとも成功すれば <c>AppliedCount</c> が成功コール数 (=2) と一致することの 3 点 (Req 6.4)。
    /// </para>
    /// </remarks>
    public sealed class JsonAssignmentStoreRestoreViewportRectTests
    {
        private string _tempDirectory;
        private readonly List<GameObject> _createdGameObjects = new List<GameObject>();

        [SetUp]
        public void SetUp()
        {
            _tempDirectory = Path.Combine(
                Path.GetTempPath(),
                "rds-persist-4_3-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDirectory);
        }

        [TearDown]
        public void TearDown()
        {
            for (var i = 0; i < _createdGameObjects.Count; i++)
            {
                var go = _createdGameObjects[i];
                if (go != null)
                {
                    UnityEngine.Object.DestroyImmediate(go);
                }
            }
            _createdGameObjects.Clear();

            if (_tempDirectory != null && Directory.Exists(_tempDirectory))
            {
                try
                {
                    Directory.Delete(_tempDirectory, recursive: true);
                }
                catch
                {
                    // best-effort 削除。テスト失敗を上書きしない。
                }
            }
        }

        [Test]
        public void Restore_PassesRectFromViewportRect_AndNullWhenAbsent()
        {
            CreateCameraInScene(
                rootName: "RDS_Test_4_3_RectRoot",
                cameraName: "RDS_Test_4_3_RectCam");
            CreateCameraInScene(
                rootName: "RDS_Test_4_3_NullRoot",
                cameraName: "RDS_Test_4_3_NullCam");

            const string rectPath = "RDS_Test_4_3_RectRoot/RDS_Test_4_3_RectCam";
            const string nullPath = "RDS_Test_4_3_NullRoot/RDS_Test_4_3_NullCam";

            var path = WriteAssignmentJson("viewport_rect.json", new[]
            {
                new AssignmentRecord(
                    cameraPath: rectPath,
                    displayIndex: 0,
                    viewportRect: new ViewportRectValue(0f, 0f, 1f, 1f),
                    senderName: null),
                new AssignmentRecord(
                    cameraPath: nullPath,
                    displayIndex: 1,
                    viewportRect: null,
                    senderName: null),
            });

            var assigner = new InMemoryDisplayAssigner();
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1 });
            var store = new JsonAssignmentStore(assigner, provider);

            var result = store.Restore(path);

            Assert.That(assigner.Calls.Count, Is.EqualTo(2),
                "ViewportRect あり / なしの 2 件とも AssignCamera が呼ばれる (Req 6.4)。");

            var rectCall = assigner.Calls[0];
            Assert.That(rectCall.Kind, Is.EqualTo(InMemoryDisplayAssigner.CallKind.AssignCamera));
            Assert.That(rectCall.DisplayIndex, Is.EqualTo(0),
                "1 件目は DisplayIndex=0 のレコードに対応する。");
            Assert.That(rectCall.ViewportRect.HasValue, Is.True,
                "1 件目の ViewportRect は AssignmentRecord.ViewportRect から復元され非 null である (Req 6.4)。");
            Assert.That(rectCall.ViewportRect.Value, Is.EqualTo(new Rect(0f, 0f, 1f, 1f)),
                "1 件目は AssignmentRecord.ViewportRect (X/Y/Width/Height) を Rect に変換した値が伝播する (Req 6.4)。");

            var nullCall = assigner.Calls[1];
            Assert.That(nullCall.Kind, Is.EqualTo(InMemoryDisplayAssigner.CallKind.AssignCamera));
            Assert.That(nullCall.DisplayIndex, Is.EqualTo(1),
                "2 件目は DisplayIndex=1 のレコードに対応する。");
            Assert.That(nullCall.ViewportRect.HasValue, Is.False,
                "2 件目の ViewportRect が null のレコードは Rect? として null が伝播する (Req 6.4 / FR-06)。");

            Assert.That(result.AppliedCount, Is.EqualTo(2),
                "AppliedCount は成功した AssignCamera 呼び出し数と一致する (Req 6.4)。");
            Assert.That(result.SkippedCount, Is.EqualTo(0),
                "両レコードとも有効でスキップは発生しない。");
            Assert.That(result.LoadedFromDefaultState, Is.False,
                "ファイルが存在し Records >= 1 のため LoadedFromDefaultState=false (Req 6.5)。");

            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void Restore_PreservesNonTrivialViewportRectValues()
        {
            CreateCameraInScene(
                rootName: "RDS_Test_4_3_PartialRoot",
                cameraName: "RDS_Test_4_3_PartialCam");
            const string cameraPath = "RDS_Test_4_3_PartialRoot/RDS_Test_4_3_PartialCam";

            var path = WriteAssignmentJson("viewport_rect_partial.json", new[]
            {
                new AssignmentRecord(
                    cameraPath: cameraPath,
                    displayIndex: 0,
                    viewportRect: new ViewportRectValue(0.25f, 0.5f, 0.5f, 0.5f),
                    senderName: null),
            });

            var assigner = new InMemoryDisplayAssigner();
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1 });
            var store = new JsonAssignmentStore(assigner, provider);

            var result = store.Restore(path);

            Assert.That(assigner.Calls.Count, Is.EqualTo(1));
            var call = assigner.Calls[0];
            Assert.That(call.ViewportRect.HasValue, Is.True,
                "非 null の ViewportRect は Rect? として伝播する (Req 6.4)。");
            Assert.That(call.ViewportRect.Value, Is.EqualTo(new Rect(0.25f, 0.5f, 0.5f, 0.5f)),
                "ViewportRectValue.X/Y/Width/Height が Rect.x/y/width/height にそのまま転写される (Req 6.4)。");
            Assert.That(result.AppliedCount, Is.EqualTo(1));
            Assert.That(result.SkippedCount, Is.EqualTo(0));

            LogAssert.NoUnexpectedReceived();
        }

        // -----------------------------------------------------------------
        // ヘルパー
        // -----------------------------------------------------------------

        private string WriteAssignmentJson(string fileName, AssignmentRecord[] records)
        {
            var path = Path.Combine(_tempDirectory, fileName);
            var payload = new { Version = 1, Records = records };
            var json = JsonConvert.SerializeObject(payload, Formatting.Indented);
            File.WriteAllText(path, json, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            return path;
        }

        private Camera CreateCameraInScene(string rootName, string cameraName)
        {
            var root = new GameObject(rootName);
            _createdGameObjects.Add(root);
            var cameraGo = new GameObject(cameraName);
            _createdGameObjects.Add(cameraGo);
            cameraGo.transform.SetParent(root.transform, worldPositionStays: false);
            var camera = cameraGo.AddComponent<Camera>();
            camera.enabled = false;
            return camera;
        }
    }
}
