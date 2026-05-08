using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using Hidano.RuntimeDisplaySelector.Persistence.Tests.Fakes;
using Newtonsoft.Json;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Hidano.RuntimeDisplaySelector.Persistence.Tests
{
    /// <summary>
    /// assignment-persistence タスク 4.2: <see cref="JsonAssignmentStore.Restore"/> ループの
    /// 4 種類のスキップ経路 (CameraPath 空 / 論理番号無効 / Camera 未解決 / IDisplayAssigner 例外) と
    /// IDisplayInfoProvider 例外の再伝播を pin する EditMode テスト群。
    /// </summary>
    /// <remarks>
    /// <para>
    /// 観測対象は (a) CameraPath が空 / null のレコードが <see cref="LogType.Warning"/> 1 回 +
    /// <c>SkippedCount</c> 加算でスキップされること (Req 9.3)、
    /// (b) 無効な <see cref="AssignmentRecord.DisplayIndex"/> が
    /// <see cref="LogType.Warning"/> 1 回 + <c>SkippedCount</c> 加算でスキップされること (Req 8.3 / 8.6)、
    /// (c) <see cref="AssignmentRecord.CameraPath"/> に対応する <see cref="Camera"/> が見つからないとき
    /// <see cref="LogType.Warning"/> 1 回 + <c>SkippedCount</c> 加算でスキップされること (Req 7.6 / 7.8)、
    /// (d) <see cref="IDisplayAssigner.AssignCamera"/> が例外を投げたとき
    /// <see cref="LogType.Error"/> 1 回 + <c>SkippedCount</c> 加算で次のレコードへ継続すること (Req 6.6)、
    /// (e) 3 件混在 (1 件成功 / 1 件無効 LogicalIndex / 1 件 CameraPath 空) で
    /// <c>RestoreResult(1, 2, false)</c> を返すこと、
    /// (f) <see cref="IDisplayInfoProvider.GetDisplays"/> が伝播させた例外は隠蔽されず
    /// 呼び出し元へ再 throw されること (Req 8.5 下位層例外隠蔽の禁止)。
    /// </para>
    /// </remarks>
    public sealed class JsonAssignmentStoreRestoreLoopTests
    {
        private string _tempDirectory;
        private readonly List<GameObject> _createdGameObjects = new List<GameObject>();

        [SetUp]
        public void SetUp()
        {
            _tempDirectory = Path.Combine(
                Path.GetTempPath(),
                "rds-persist-4_2-" + Guid.NewGuid().ToString("N"));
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

        // -----------------------------------------------------------------
        // (a) CameraPath 空 / null → 1 回の Warning + SkippedCount++ (Req 9.3)
        // -----------------------------------------------------------------

        [Test]
        public void Restore_WithEmptyCameraPathRecord_LogsWarningAndSkips()
        {
            var path = WriteAssignmentJson("empty_cam.json", new[]
            {
                new AssignmentRecord(
                    cameraPath: string.Empty,
                    displayIndex: 0,
                    viewportRect: null,
                    senderName: null),
            });

            LogAssert.Expect(LogType.Warning, new Regex(
                Regex.Escape("[JsonAssignmentStore]") + ".*" +
                Regex.Escape("empty CameraPath") + ".*" +
                Regex.Escape("Req 9.3"),
                RegexOptions.Singleline));

            var assigner = new InMemoryDisplayAssigner();
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1 });
            var store = new JsonAssignmentStore(assigner, provider);

            var result = store.Restore(path);

            Assert.That(result.AppliedCount, Is.EqualTo(0),
                "CameraPath 空のレコードは AppliedCount に加算されない (Req 9.3)。");
            Assert.That(result.SkippedCount, Is.EqualTo(1),
                "CameraPath 空のレコードは SkippedCount=1 になる (Req 9.3)。");
            Assert.That(result.LoadedFromDefaultState, Is.False,
                "ファイルが存在し Records>=1 のため LoadedFromDefaultState=false (Req 6.5)。");
            Assert.That(assigner.Calls.Count, Is.EqualTo(0),
                "CameraPath 空はアサイナを呼び出さない (Req 9.3)。");
            LogAssert.NoUnexpectedReceived();
        }

        // -----------------------------------------------------------------
        // (b) 無効論理番号 → 1 回の Warning + SkippedCount++ (Req 8.3 / 8.6)
        // -----------------------------------------------------------------

        [Test]
        public void Restore_WithInvalidLogicalIndexRecord_LogsWarningAndSkips()
        {
            const string cameraPath = "RDS_Test_4_2_InvalidIdxRoot/RDS_Test_4_2_InvalidIdxCam";
            var path = WriteAssignmentJson("invalid_idx.json", new[]
            {
                new AssignmentRecord(
                    cameraPath: cameraPath,
                    displayIndex: 99,
                    viewportRect: null,
                    senderName: null),
            });

            LogAssert.Expect(LogType.Warning, new Regex(
                Regex.Escape("[JsonAssignmentStore]") + ".*" +
                Regex.Escape("'" + cameraPath + "'") + ".*" +
                @"\b99\b" + ".*" +
                Regex.Escape("[0, 1]"),
                RegexOptions.Singleline));

            var assigner = new InMemoryDisplayAssigner();
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1 });
            var store = new JsonAssignmentStore(assigner, provider);

            var result = store.Restore(path);

            Assert.That(result.AppliedCount, Is.EqualTo(0),
                "無効論理番号は AppliedCount に加算されない (Req 8.3 / 8.6)。");
            Assert.That(result.SkippedCount, Is.EqualTo(1),
                "無効論理番号は SkippedCount=1 になる (Req 8.6)。");
            Assert.That(assigner.Calls.Count, Is.EqualTo(0),
                "無効論理番号は CameraPath 逆引き / アサイナ呼び出しに到達しない (Req 8.3)。");
            LogAssert.NoUnexpectedReceived();
        }

        // -----------------------------------------------------------------
        // (c) Camera 未解決 → 1 回の Warning + SkippedCount++ (Req 7.6 / 7.8)
        // -----------------------------------------------------------------

        [Test]
        public void Restore_WithUnresolvableCameraPath_LogsWarningAndSkips()
        {
            const string cameraPath = "RDS_Test_4_2_NoSuchRoot/RDS_Test_4_2_NoSuchCam";
            var path = WriteAssignmentJson("no_camera.json", new[]
            {
                new AssignmentRecord(
                    cameraPath: cameraPath,
                    displayIndex: 0,
                    viewportRect: null,
                    senderName: null),
            });

            LogAssert.Expect(LogType.Warning, new Regex(
                Regex.Escape("[JsonAssignmentStore]") + ".*" +
                Regex.Escape("'" + cameraPath + "'") + ".*" +
                Regex.Escape("Req 7.6"),
                RegexOptions.Singleline));

            var assigner = new InMemoryDisplayAssigner();
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1 });
            var store = new JsonAssignmentStore(assigner, provider);

            var result = store.Restore(path);

            Assert.That(result.AppliedCount, Is.EqualTo(0),
                "Camera 未解決は AppliedCount に加算されない (Req 7.8)。");
            Assert.That(result.SkippedCount, Is.EqualTo(1),
                "Camera 未解決は SkippedCount=1 になる (Req 7.8)。");
            Assert.That(assigner.Calls.Count, Is.EqualTo(0),
                "Camera 未解決はアサイナを呼び出さない (Req 7.6)。");
            LogAssert.NoUnexpectedReceived();
        }

        // -----------------------------------------------------------------
        // (d) IDisplayAssigner 例外 → 1 回の Error + SkippedCount++ (Req 6.6)
        // -----------------------------------------------------------------

        [Test]
        public void Restore_WhenAssignerThrows_LogsErrorAndContinues()
        {
            CreateCameraInScene(
                rootName: "RDS_Test_4_2_AssignerRoot",
                cameraName: "RDS_Test_4_2_AssignerCam");
            const string cameraPath = "RDS_Test_4_2_AssignerRoot/RDS_Test_4_2_AssignerCam";

            var path = WriteAssignmentJson("assigner_throws.json", new[]
            {
                new AssignmentRecord(
                    cameraPath: cameraPath,
                    displayIndex: 0,
                    viewportRect: null,
                    senderName: null),
            });

            var assigner = new InMemoryDisplayAssigner();
            assigner.ConfigureAssignCameraException(
                (_, __, ___) => new InvalidOperationException("assigner failure for test 4_2"));

            LogAssert.Expect(LogType.Error, new Regex(
                Regex.Escape("[JsonAssignmentStore]") + ".*" +
                Regex.Escape("AssignCamera failed during restore") + ".*" +
                Regex.Escape("'" + cameraPath + "'") + ".*" +
                Regex.Escape("InvalidOperationException") + ".*" +
                Regex.Escape("assigner failure for test 4_2"),
                RegexOptions.Singleline));

            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1 });
            var store = new JsonAssignmentStore(assigner, provider);

            var result = store.Restore(path);

            Assert.That(result.AppliedCount, Is.EqualTo(0),
                "アサイナが例外を投げたら AppliedCount に加算されない (Req 6.6)。");
            Assert.That(result.SkippedCount, Is.EqualTo(1),
                "アサイナ例外は SkippedCount=1 になる (Req 6.6)。");
            Assert.That(assigner.Calls.Count, Is.EqualTo(1),
                "AssignCamera は 1 度だけ呼び出される (例外投擲後は次レコードへ継続、Req 6.6)。");
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void Restore_WhenAssignerThrows_DoesNotPropagateAndContinuesWithRemainingRecords()
        {
            // 1 件目: アサイナが例外、2 件目: 正常成功 (アサイナは ConfigureAssignCameraException によって
            // 1 件目のみ例外を投げ 2 件目は成功するように切り替える)。
            CreateCameraInScene(
                rootName: "RDS_Test_4_2_PartialRoot",
                cameraName: "RDS_Test_4_2_PartialCamFail");
            CreateCameraInScene(
                rootName: "RDS_Test_4_2_PartialRoot2",
                cameraName: "RDS_Test_4_2_PartialCamOk");

            const string failPath = "RDS_Test_4_2_PartialRoot/RDS_Test_4_2_PartialCamFail";
            const string okPath = "RDS_Test_4_2_PartialRoot2/RDS_Test_4_2_PartialCamOk";

            var path = WriteAssignmentJson("partial_failure.json", new[]
            {
                new AssignmentRecord(failPath, displayIndex: 0, viewportRect: null, senderName: null),
                new AssignmentRecord(okPath, displayIndex: 1, viewportRect: null, senderName: null),
            });

            var assigner = new InMemoryDisplayAssigner();
            assigner.ConfigureAssignCameraException((camera, displayIndex, viewportRect) =>
                displayIndex == 0
                    ? new InvalidOperationException("partial failure for test 4_2")
                    : null);

            LogAssert.Expect(LogType.Error, new Regex(
                Regex.Escape("AssignCamera failed during restore") + ".*" +
                Regex.Escape("'" + failPath + "'"),
                RegexOptions.Singleline));

            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1, 2 });
            var store = new JsonAssignmentStore(assigner, provider);

            var result = store.Restore(path);

            Assert.That(result.AppliedCount, Is.EqualTo(1),
                "1 件目で例外が投げられても 2 件目が成功するため AppliedCount=1 (Req 6.6)。");
            Assert.That(result.SkippedCount, Is.EqualTo(1),
                "1 件目はスキップ、2 件目は成功で SkippedCount=1 (Req 6.6)。");
            Assert.That(assigner.Calls.Count, Is.EqualTo(2),
                "両レコードに対し AssignCamera が呼ばれる (1 件目は例外、2 件目は成功)。");
            LogAssert.NoUnexpectedReceived();
        }

        // -----------------------------------------------------------------
        // (e) 観測可能な完了条件: 3 レコード混在で RestoreResult(1, 2, false) (タスク 4.2 完了条件)
        // -----------------------------------------------------------------

        [Test]
        public void Restore_WithMixedRecords_ReturnsAppliedAndSkippedCountsExactly()
        {
            CreateCameraInScene(
                rootName: "RDS_Test_4_2_MixedRoot",
                cameraName: "RDS_Test_4_2_MixedCam");
            const string validPath = "RDS_Test_4_2_MixedRoot/RDS_Test_4_2_MixedCam";

            var path = WriteAssignmentJson("mixed.json", new[]
            {
                new AssignmentRecord(validPath, displayIndex: 0, viewportRect: null, senderName: null),
                new AssignmentRecord(
                    cameraPath: "RDS_Test_4_2_MixedInvalidIdx/Cam",
                    displayIndex: 99,
                    viewportRect: null,
                    senderName: null),
                new AssignmentRecord(
                    cameraPath: string.Empty,
                    displayIndex: 0,
                    viewportRect: null,
                    senderName: null),
            });

            // 無効論理番号レコードのスキップ警告
            LogAssert.Expect(LogType.Warning, new Regex(
                Regex.Escape("'RDS_Test_4_2_MixedInvalidIdx/Cam'") + ".*" +
                @"\b99\b",
                RegexOptions.Singleline));
            // CameraPath 空レコードのスキップ警告
            LogAssert.Expect(LogType.Warning, new Regex(
                Regex.Escape("[JsonAssignmentStore]") + ".*" +
                Regex.Escape("empty CameraPath"),
                RegexOptions.Singleline));

            var assigner = new InMemoryDisplayAssigner();
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1, 2 });
            var store = new JsonAssignmentStore(assigner, provider);

            var result = store.Restore(path);

            // タスク 4.2 観測可能な完了条件
            Assert.That(result.AppliedCount, Is.EqualTo(1),
                "成功した 1 件のみ AppliedCount に加算される (タスク 4.2 完了条件)。");
            Assert.That(result.SkippedCount, Is.EqualTo(2),
                "無効論理番号 1 件 + CameraPath 空 1 件 = SkippedCount=2 (タスク 4.2 完了条件)。");
            Assert.That(result.LoadedFromDefaultState, Is.False,
                "ファイルが存在するため LoadedFromDefaultState=false (Req 6.5)。");
            Assert.That(assigner.Calls.Count, Is.EqualTo(1),
                "AssignCamera は成功する 1 件のみ呼び出される。");
            Assert.That(assigner.Calls[0].DisplayIndex, Is.EqualTo(0),
                "AssignCamera は有効レコードの DisplayIndex=0 で呼ばれる。");
            LogAssert.NoUnexpectedReceived();
        }

        // -----------------------------------------------------------------
        // (f) IDisplayInfoProvider 例外は再伝播される (Req 8.5)
        // -----------------------------------------------------------------

        [Test]
        public void Restore_WhenProviderThrows_PropagatesExceptionWithoutCallingAssigner()
        {
            var path = WriteAssignmentJson("provider_throws.json", new[]
            {
                new AssignmentRecord(
                    cameraPath: "RDS_Test_4_2_ProviderThrow/Cam",
                    displayIndex: 0,
                    viewportRect: null,
                    senderName: null),
            });

            var assigner = new InMemoryDisplayAssigner();
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1 });
            provider.ConfigureGetDisplaysException(
                () => new InvalidOperationException("provider failure for test 4_2"));

            var store = new JsonAssignmentStore(assigner, provider);

            var ex = Assert.Throws<InvalidOperationException>(
                () => store.Restore(path),
                "IDisplayInfoProvider が伝播させた例外は Restore で隠蔽されず再 throw される (Req 8.5)。");
            Assert.That(ex.Message, Is.EqualTo("provider failure for test 4_2"));
            Assert.That(assigner.Calls.Count, Is.EqualTo(0),
                "Provider 例外で復元ループに入らないため AssignCamera は 1 度も呼ばれない。");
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
