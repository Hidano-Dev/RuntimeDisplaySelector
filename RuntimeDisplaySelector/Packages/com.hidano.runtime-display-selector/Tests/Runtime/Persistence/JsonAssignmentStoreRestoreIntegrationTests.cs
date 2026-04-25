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
    /// assignment-persistence タスク 6.3: <see cref="JsonAssignmentStore.Restore"/> の
    /// パーシャル成功 / 完全失敗 / 既定状態 / 下位層例外再伝播の 4 シナリオを 1 つの
    /// 統合テストクラスに集約し、<see cref="RestoreResult"/> のカウンタ値とログレベルを pin する。
    /// </summary>
    /// <remarks>
    /// <para>
    /// 4 つの観測シナリオ (タスク 6.3 観測可能な完了条件):
    /// <list type="number">
    ///   <item>
    ///     <description>
    ///       3 レコード (うち 1 件は無効 LogicalIndex) の Restore が
    ///       <c>RestoreResult(AppliedCount=2, SkippedCount=1, LoadedFromDefaultState=false)</c>
    ///       を返すこと (Req 6.5 / 6.6 / 8.6 partial-success)。
    ///     </description>
    ///   </item>
    ///   <item>
    ///     <description>
    ///       ファイル不存在での Restore が
    ///       <c>RestoreResult(AppliedCount=0, SkippedCount=0, LoadedFromDefaultState=true)</c>
    ///       を返すこと (Req 5.1 / 6.1 default-state)。
    ///     </description>
    ///   </item>
    ///   <item>
    ///     <description>
    ///       <see cref="IDisplayAssigner.AssignCamera"/> がすべての呼び出しで例外を投げる場合の
    ///       Restore が <c>AppliedCount=0</c> かつ呼び出し元へ例外を伝播させず
    ///       <see cref="LogType.Error"/> のみで通知すること (Req 6.6 total-failure with partial-failure
    ///       semantics)。
    ///     </description>
    ///   </item>
    ///   <item>
    ///     <description>
    ///       <see cref="IDisplayInfoProvider.GetDisplays"/> が例外を投げる場合の Restore は
    ///       例外を呼び出し元へ再伝播させること (Req 8.5 下位層例外隠蔽の禁止)。
    ///     </description>
    ///   </item>
    /// </list>
    /// </para>
    /// <para>
    /// 個別経路 (タスク 4.2 / 4.3) のテストは <c>JsonAssignmentStoreRestoreLoopTests</c> や
    /// <c>JsonAssignmentStoreRestoreSkeletonTests</c> で網羅済み。本ファイルは「4 シナリオ統合」の
    /// 観点から要件 (Req 5.1 / 6.1 / 6.5 / 6.6 / 8.5) を 1 ヶ所で確認できる回帰テストとして機能する。
    /// </para>
    /// </remarks>
    public sealed class JsonAssignmentStoreRestoreIntegrationTests
    {
        private const string ExpectedMissingPrefix = "[JsonAssignmentStore] Load target file not found";

        private string _tempDirectory;
        private readonly List<GameObject> _createdGameObjects = new List<GameObject>();

        [SetUp]
        public void SetUp()
        {
            _tempDirectory = Path.Combine(
                Path.GetTempPath(),
                "rds-persist-6_3-" + Guid.NewGuid().ToString("N"));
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
                    // ベストエフォート削除。テスト失敗を上書きしない。
                }
            }
        }

        // -----------------------------------------------------------------
        // (1) パーシャル成功: 3 レコード (1 件無効 LogicalIndex) → RestoreResult(2, 1, false)
        //     (Req 6.5 / 6.6 / 8.6 partial-success)
        // -----------------------------------------------------------------

        [Test]
        public void Restore_WithThreeRecordsIncludingOneInvalidLogicalIndex_ReturnsAppliedTwoSkippedOne()
        {
            CreateCameraInScene(
                rootName: "RDS_Test_6_3_PartialRoot1",
                cameraName: "RDS_Test_6_3_PartialCam1");
            CreateCameraInScene(
                rootName: "RDS_Test_6_3_PartialRoot2",
                cameraName: "RDS_Test_6_3_PartialCam2");

            const string validPath1 = "RDS_Test_6_3_PartialRoot1/RDS_Test_6_3_PartialCam1";
            const string validPath2 = "RDS_Test_6_3_PartialRoot2/RDS_Test_6_3_PartialCam2";
            const string invalidIndexPath = "RDS_Test_6_3_PartialInvalidIdx/Cam";

            var path = WriteAssignmentJson("partial_success.json", new[]
            {
                new AssignmentRecord(validPath1, displayIndex: 0, viewportRect: null, senderName: null),
                new AssignmentRecord(invalidIndexPath, displayIndex: 99, viewportRect: null, senderName: null),
                new AssignmentRecord(validPath2, displayIndex: 1, viewportRect: null, senderName: null),
            });

            // 無効論理番号レコードは LogWarning + SkippedCount++ で継続される (Req 8.3 / 8.6)。
            LogAssert.Expect(LogType.Warning, new Regex(
                Regex.Escape("[JsonAssignmentStore]") + ".*" +
                Regex.Escape("'" + invalidIndexPath + "'") + ".*" +
                @"\b99\b" + ".*" +
                Regex.Escape("[0, 1]"),
                RegexOptions.Singleline));

            var assigner = new InMemoryDisplayAssigner();
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1 });
            var store = new JsonAssignmentStore(assigner, provider);

            var result = store.Restore(path);

            // タスク 6.3 観測可能な完了条件 (1)
            Assert.That(result.AppliedCount, Is.EqualTo(2),
                "有効な 2 件 (validPath1 / validPath2) のみ AppliedCount に加算される (Req 6.6 partial-success)。");
            Assert.That(result.SkippedCount, Is.EqualTo(1),
                "無効 LogicalIndex 1 件のみ SkippedCount に加算される (Req 8.6)。");
            Assert.That(result.LoadedFromDefaultState, Is.False,
                "ファイルが存在し Records>=1 のため LoadedFromDefaultState=false (Req 6.5)。");

            Assert.That(assigner.Calls.Count, Is.EqualTo(2),
                "AssignCamera は有効レコード 2 件分のみ呼び出される (無効 LogicalIndex は到達しない)。");
            Assert.That(assigner.Calls[0].DisplayIndex, Is.EqualTo(0),
                "1 回目の AssignCamera は DisplayIndex=0 で呼ばれる (validPath1)。");
            Assert.That(assigner.Calls[1].DisplayIndex, Is.EqualTo(1),
                "2 回目の AssignCamera は DisplayIndex=1 で呼ばれる (validPath2、無効レコード越しに継続)。");

            LogAssert.NoUnexpectedReceived();
        }

        // -----------------------------------------------------------------
        // (2) 既定状態: ファイル不存在 → RestoreResult(0, 0, LoadedFromDefaultState=true)
        //     (Req 5.1 / 6.1 default-state)
        // -----------------------------------------------------------------

        [Test]
        public void Restore_WhenFileDoesNotExist_ReturnsLoadedFromDefaultStateResult()
        {
            var targetPath = Path.Combine(_tempDirectory, "default_state.json");
            Assume.That(File.Exists(targetPath), Is.False, "前提: 対象ファイルは存在しない");

            // Load 経由でファイル不存在の警告ログが出ることを許容する (Req 5.1)。
            LogAssert.Expect(LogType.Warning, new Regex(
                Regex.Escape(ExpectedMissingPrefix) + ".*" +
                Regex.Escape("'" + targetPath + "'"),
                RegexOptions.Singleline));

            var assigner = new InMemoryDisplayAssigner();
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1 });
            var store = new JsonAssignmentStore(assigner, provider);

            var result = store.Restore(targetPath);

            // タスク 6.3 観測可能な完了条件 (2)
            Assert.That(result.AppliedCount, Is.EqualTo(0),
                "ファイル不存在時に AppliedCount は 0 (Req 6.1)。");
            Assert.That(result.SkippedCount, Is.EqualTo(0),
                "ファイル不存在時に SkippedCount は 0 (Req 6.1)。");
            Assert.That(result.LoadedFromDefaultState, Is.True,
                "ファイル不存在時のみ LoadedFromDefaultState=true となる (Req 6.5)。");

            Assert.That(assigner.Calls.Count, Is.EqualTo(0),
                "ファイル不存在時は AssignCamera が 1 度も呼ばれない。");
            Assert.That(provider.GetDisplaysCallCount, Is.EqualTo(0),
                "ファイル不存在時はレコードループに入らないため GetDisplays も呼ばれない。");
        }

        // -----------------------------------------------------------------
        // (3) 完全失敗: アサイナがすべての呼び出しで例外を投げる
        //     → AppliedCount=0、呼び出し元へ例外を伝播させない、LogError のみ (Req 6.6)
        // -----------------------------------------------------------------

        [Test]
        public void Restore_WhenAssignerAlwaysThrows_ReturnsZeroAppliedAndDoesNotPropagate()
        {
            CreateCameraInScene(
                rootName: "RDS_Test_6_3_AlwaysFailRoot1",
                cameraName: "RDS_Test_6_3_AlwaysFailCam1");
            CreateCameraInScene(
                rootName: "RDS_Test_6_3_AlwaysFailRoot2",
                cameraName: "RDS_Test_6_3_AlwaysFailCam2");

            const string failPath1 = "RDS_Test_6_3_AlwaysFailRoot1/RDS_Test_6_3_AlwaysFailCam1";
            const string failPath2 = "RDS_Test_6_3_AlwaysFailRoot2/RDS_Test_6_3_AlwaysFailCam2";

            var path = WriteAssignmentJson("always_fail.json", new[]
            {
                new AssignmentRecord(failPath1, displayIndex: 0, viewportRect: null, senderName: null),
                new AssignmentRecord(failPath2, displayIndex: 1, viewportRect: null, senderName: null),
            });

            var assigner = new InMemoryDisplayAssigner();
            assigner.ConfigureAssignCameraException(
                (_, __, ___) => new InvalidOperationException("always failing assigner for test 6_3"));

            // 各レコード分の LogError を期待する (Req 6.6 partial-failure: 例外は呼び出し元へ伝播させない)。
            LogAssert.Expect(LogType.Error, new Regex(
                Regex.Escape("AssignCamera failed during restore") + ".*" +
                Regex.Escape("'" + failPath1 + "'"),
                RegexOptions.Singleline));
            LogAssert.Expect(LogType.Error, new Regex(
                Regex.Escape("AssignCamera failed during restore") + ".*" +
                Regex.Escape("'" + failPath2 + "'"),
                RegexOptions.Singleline));

            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1 });
            var store = new JsonAssignmentStore(assigner, provider);

            RestoreResult result = default;
            // タスク 6.3 観測可能な完了条件 (3): 例外は呼び出し元へ伝播しない。
            Assert.DoesNotThrow(
                () => result = store.Restore(path),
                "アサイナが全呼び出しで例外を投げても Restore は呼び出し元へ例外を伝播させない (Req 6.6)。");

            Assert.That(result.AppliedCount, Is.EqualTo(0),
                "全アサイン失敗時の AppliedCount は 0 (Req 6.6)。");
            Assert.That(result.SkippedCount, Is.EqualTo(2),
                "全アサイン失敗時の SkippedCount は投げられたレコード数 (Req 6.6)。");
            Assert.That(result.LoadedFromDefaultState, Is.False,
                "ファイルが存在し Records>=1 のため LoadedFromDefaultState=false (Req 6.5)。");

            Assert.That(assigner.Calls.Count, Is.EqualTo(2),
                "1 件目で例外が出ても 2 件目以降の呼び出しが継続する (Req 6.6 partial-failure)。");

            LogAssert.NoUnexpectedReceived();
        }

        // -----------------------------------------------------------------
        // (4) 下位層例外: IDisplayInfoProvider が例外を投げる → 呼び出し元へ伝播 (Req 8.5)
        // -----------------------------------------------------------------

        [Test]
        public void Restore_WhenProviderThrows_PropagatesExceptionToCaller()
        {
            var path = WriteAssignmentJson("provider_throws.json", new[]
            {
                new AssignmentRecord(
                    cameraPath: "RDS_Test_6_3_ProviderThrow/Cam",
                    displayIndex: 0,
                    viewportRect: null,
                    senderName: null),
            });

            var assigner = new InMemoryDisplayAssigner();
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1 });
            provider.ConfigureGetDisplaysException(
                () => new InvalidOperationException("provider failure for test 6_3"));

            var store = new JsonAssignmentStore(assigner, provider);

            // タスク 6.3 観測可能な完了条件 (4)
            var ex = Assert.Throws<InvalidOperationException>(
                () => store.Restore(path),
                "IDisplayInfoProvider が伝播させた例外は Restore で隠蔽されず再 throw される (Req 8.5)。");
            Assert.That(ex.Message, Is.EqualTo("provider failure for test 6_3"),
                "再伝播される例外メッセージは下位層の値を保持する (Req 8.5 下位層例外隠蔽の禁止)。");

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
