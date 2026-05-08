using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Hidano.RuntimeDisplaySelector.Persistence.PlayModeTests
{
    /// <summary>
    /// assignment-persistence タスク 6.2: PlayMode で <see cref="JsonAssignmentStore"/> の
    /// CameraPath 逆引き (Req 7.1〜7.8) を実環境のシーン状態で検証する PlayMode テスト群。
    /// </summary>
    /// <remarks>
    /// <para>
    /// 観測対象は (a) 加算シーンを 2 枚ロードした際に <c>{sceneName}::Root/Camera</c> 形式の
    /// CameraPath が対象シーンの <see cref="Camera"/> のみにマッチすること (Req 7.4)、
    /// (b) <see cref="UnityEngine.Object.DontDestroyOnLoad(UnityEngine.Object)"/> で
    /// 移動させた <see cref="Camera"/> を <c>[DontDestroyOnLoad]/Root/Camera</c> 形式で
    /// 逆引きできること (Req 7.3)、(c) 同名兄弟 <c>Group/Camera</c> と <c>Group/Camera[1]</c> が
    /// 決定論的に異なる <see cref="Camera"/> を選択すること (Req 7.5)、
    /// (d) 存在しない CameraPath が <c>null</c> を返し <see cref="LogType.Warning"/> を 1 回出力した上で
    /// <see cref="JsonAssignmentStore.Restore(string)"/> 側でも <see cref="RestoreResult.SkippedCount"/>
    /// が加算されること (Req 7.6 / 7.8)。
    /// </para>
    /// <para>
    /// EditMode 単体テスト (<c>JsonAssignmentStoreCameraPathReverseLookupTests</c>) では
    /// <see cref="UnityEngine.Object.DontDestroyOnLoad(UnityEngine.Object)"/> や
    /// 加算シーンのロードといった Unity Player ライフサイクル依存挙動を再現できないため、
    /// 本タスクで PlayMode テストとして補完する。
    /// </para>
    /// <para>
    /// 本アセンブリは PlayMode 専用 (<c>includePlatforms = []</c>) であり、EditMode 専用の
    /// <c>Hidano.RuntimeDisplaySelector.Persistence.Tests</c> アセンブリ
    /// (Fakes/InMemory* 群を保持) は参照できない。そのため本ファイルでは Restore 経路の検証に必要な
    /// 最小限の <see cref="IDisplayAssigner"/> / <see cref="IDisplayInfoProvider"/> モックを
    /// ファイル内に閉じて定義する。
    /// </para>
    /// </remarks>
    public sealed class JsonAssignmentStoreCameraPathReverseLookupPlayModeTests
    {
        private readonly List<GameObject> _gameObjectsToCleanup = new List<GameObject>();
        private readonly List<Scene> _additiveScenesToUnload = new List<Scene>();
        private string _tempDirectory;

        [SetUp]
        public void SetUp()
        {
            _tempDirectory = Path.Combine(
                Path.GetTempPath(),
                "rds-persist-6_2-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDirectory);
        }

        [UnityTearDown]
        public IEnumerator UnityTearDown()
        {
            for (var i = 0; i < _gameObjectsToCleanup.Count; i++)
            {
                var go = _gameObjectsToCleanup[i];
                if (go != null)
                {
                    UnityEngine.Object.Destroy(go);
                }
            }
            _gameObjectsToCleanup.Clear();
            yield return null;

            for (var i = 0; i < _additiveScenesToUnload.Count; i++)
            {
                var scene = _additiveScenesToUnload[i];
                if (scene.IsValid() && scene.isLoaded)
                {
                    var op = SceneManager.UnloadSceneAsync(scene);
                    while (op != null && !op.isDone)
                    {
                        yield return null;
                    }
                }
            }
            _additiveScenesToUnload.Clear();

            if (_tempDirectory != null && Directory.Exists(_tempDirectory))
            {
                try
                {
                    Directory.Delete(_tempDirectory, recursive: true);
                }
                catch
                {
                    // best-effort: 一時ディレクトリ削除失敗はテスト失敗を上書きしない。
                }
            }
        }

        // -----------------------------------------------------------------
        // (a) 加算シーン 2 枚 + {sceneName}:: プレフィックス (Req 7.4)
        // -----------------------------------------------------------------

        [UnityTest]
        public IEnumerator ResolveCameraByPath_AdditiveScenes_ResolveOnlyTargetSceneCamera()
        {
            const string sceneAName = "RDS_Test_PlayMode_6_2_SceneA";
            const string sceneBName = "RDS_Test_PlayMode_6_2_SceneB";

            var sceneA = SceneManager.CreateScene(sceneAName);
            _additiveScenesToUnload.Add(sceneA);
            var sceneB = SceneManager.CreateScene(sceneBName);
            _additiveScenesToUnload.Add(sceneB);
            yield return null;

            var cameraInA = CreateCameraInScene(sceneA, "RDS_Root_6_2", "RDS_Camera_6_2");
            var cameraInB = CreateCameraInScene(sceneB, "RDS_Root_6_2", "RDS_Camera_6_2");
            yield return null;

            var resolvedA = JsonAssignmentStore.ResolveCameraByPath(
                sceneAName + "::RDS_Root_6_2/RDS_Camera_6_2",
                new[] { cameraInA, cameraInB });
            Assert.That(resolvedA, Is.SameAs(cameraInA),
                "{sceneName}:: プレフィックスは指定シーン内の Camera のみにマッチする (Req 7.4)。");

            var resolvedB = JsonAssignmentStore.ResolveCameraByPath(
                sceneBName + "::RDS_Root_6_2/RDS_Camera_6_2",
                new[] { cameraInA, cameraInB });
            Assert.That(resolvedB, Is.SameAs(cameraInB),
                "別シーン側のプレフィックスは別シーン内の Camera にマッチする (Req 7.4)。");

            LogAssert.NoUnexpectedReceived();
        }

        // -----------------------------------------------------------------
        // (b) DontDestroyOnLoad プレフィックス (Req 7.3)
        // -----------------------------------------------------------------

        [UnityTest]
        public IEnumerator ResolveCameraByPath_DontDestroyOnLoadPath_ResolvesMovedCamera()
        {
            var rootGo = new GameObject("RDS_Root_6_2_DDoL");
            _gameObjectsToCleanup.Add(rootGo);
            var cameraGo = new GameObject("RDS_Camera_6_2_DDoL");
            cameraGo.transform.SetParent(rootGo.transform, worldPositionStays: false);
            _gameObjectsToCleanup.Add(cameraGo);
            var camera = cameraGo.AddComponent<Camera>();
            camera.enabled = false;

            UnityEngine.Object.DontDestroyOnLoad(rootGo);
            yield return null;

            var resolved = JsonAssignmentStore.ResolveCameraByPath(
                "[DontDestroyOnLoad]/RDS_Root_6_2_DDoL/RDS_Camera_6_2_DDoL",
                new[] { camera });

            Assert.That(resolved, Is.SameAs(camera),
                "[DontDestroyOnLoad]/ プレフィックスは DontDestroyOnLoad シーンへ移送された Camera を解決する (Req 7.3)。");
            LogAssert.NoUnexpectedReceived();
        }

        // -----------------------------------------------------------------
        // (c) 同名兄弟の決定論的選択 (Req 7.5)
        // -----------------------------------------------------------------

        [UnityTest]
        public IEnumerator ResolveCameraByPath_SiblingIndex_DeterministicallySelectsCamera()
        {
            var groupGo = new GameObject("RDS_Group_6_2_Sibling");
            _gameObjectsToCleanup.Add(groupGo);

            var camera0Go = new GameObject("RDS_Camera_6_2_Sibling");
            camera0Go.transform.SetParent(groupGo.transform, worldPositionStays: false);
            _gameObjectsToCleanup.Add(camera0Go);
            var camera0 = camera0Go.AddComponent<Camera>();
            camera0.enabled = false;

            var camera1Go = new GameObject("RDS_Camera_6_2_Sibling");
            camera1Go.transform.SetParent(groupGo.transform, worldPositionStays: false);
            _gameObjectsToCleanup.Add(camera1Go);
            var camera1 = camera1Go.AddComponent<Camera>();
            camera1.enabled = false;

            yield return null;

            var resolvedZero = JsonAssignmentStore.ResolveCameraByPath(
                "RDS_Group_6_2_Sibling/RDS_Camera_6_2_Sibling",
                new[] { camera0, camera1 });
            Assert.That(resolvedZero, Is.SameAs(camera0),
                "兄弟インデックス未指定は 0 番目の同名兄弟を選択する (Req 7.5 / 安全側倒し)。");

            var resolvedOne = JsonAssignmentStore.ResolveCameraByPath(
                "RDS_Group_6_2_Sibling/RDS_Camera_6_2_Sibling[1]",
                new[] { camera0, camera1 });
            Assert.That(resolvedOne, Is.SameAs(camera1),
                "兄弟インデックス [1] は 1 番目の同名兄弟を決定論的に選択する (Req 7.5)。");

            LogAssert.NoUnexpectedReceived();
        }

        // -----------------------------------------------------------------
        // (d) 存在しない CameraPath: null + 警告ログ + Restore 側で SkippedCount 加算 (Req 7.6 / 7.8)
        // -----------------------------------------------------------------

        [UnityTest]
        public IEnumerator ResolveCameraByPath_NonExistent_NullAndRestoreSkippedCountIncrements()
        {
            var presentCameraGo = new GameObject("RDS_Present_6_2_Cam");
            _gameObjectsToCleanup.Add(presentCameraGo);
            var presentCamera = presentCameraGo.AddComponent<Camera>();
            presentCamera.enabled = false;
            yield return null;

            const string missingCameraPath = "RDS_Missing_6_2_Root/RDS_Missing_6_2_Cam";

            // 直接呼び出し時に 1 件の警告 + null
            LogAssert.Expect(LogType.Warning, new Regex(
                Regex.Escape("[JsonAssignmentStore]") + ".*" +
                Regex.Escape("'" + missingCameraPath + "'"),
                RegexOptions.Singleline));

            var resolved = JsonAssignmentStore.ResolveCameraByPath(
                missingCameraPath,
                new[] { presentCamera });
            Assert.That(resolved, Is.Null,
                "存在しない CameraPath は null を返す (Req 7.6)。");

            // Restore 経由でも未解決として 1 件のスキップ警告 + SkippedCount 加算
            var path = WriteAssignmentJson("missing_camera_6_2.json", new[]
            {
                new AssignmentRecord(
                    cameraPath: missingCameraPath,
                    displayIndex: 0,
                    viewportRect: null,
                    senderName: null),
            });

            LogAssert.Expect(LogType.Warning, new Regex(
                Regex.Escape("[JsonAssignmentStore]") + ".*" +
                Regex.Escape("'" + missingCameraPath + "'"),
                RegexOptions.Singleline));

            var assigner = new RecordingDisplayAssigner();
            var provider = new FixedDisplayInfoProvider(new[] { 0, 1 });
            var store = new JsonAssignmentStore(assigner, provider);

            var result = store.Restore(path);

            Assert.That(result.AppliedCount, Is.EqualTo(0),
                "未解決 CameraPath は AppliedCount に加算されない (Req 7.6 / 7.8)。");
            Assert.That(result.SkippedCount, Is.EqualTo(1),
                "未解決 CameraPath は SkippedCount に加算される (Req 7.8)。");
            Assert.That(result.LoadedFromDefaultState, Is.False,
                "ファイルが存在し Records>=1 のため LoadedFromDefaultState=false (Req 6.5)。");
            Assert.That(assigner.AssignCameraCallCount, Is.EqualTo(0),
                "未解決 CameraPath は IDisplayAssigner を呼び出さない (Req 7.6 / 7.8)。");

            LogAssert.NoUnexpectedReceived();
        }

        // -----------------------------------------------------------------
        // ヘルパー
        // -----------------------------------------------------------------

        private Camera CreateCameraInScene(Scene scene, string rootName, string cameraName)
        {
            var rootGo = new GameObject(rootName);
            SceneManager.MoveGameObjectToScene(rootGo, scene);
            _gameObjectsToCleanup.Add(rootGo);

            var cameraGo = new GameObject(cameraName);
            cameraGo.transform.SetParent(rootGo.transform, worldPositionStays: false);
            _gameObjectsToCleanup.Add(cameraGo);
            var camera = cameraGo.AddComponent<Camera>();
            camera.enabled = false;
            return camera;
        }

        private string WriteAssignmentJson(string fileName, AssignmentRecord[] records)
        {
            var path = Path.Combine(_tempDirectory, fileName);
            var payload = new { Version = 1, Records = records };
            var json = JsonConvert.SerializeObject(payload, Formatting.Indented);
            File.WriteAllText(path, json, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            return path;
        }

        // -----------------------------------------------------------------
        // 本ファイル限定の最小モック (Editor 専用 Tests アセンブリの Fakes は PlayMode から参照不可)
        // -----------------------------------------------------------------

        private sealed class RecordingDisplayAssigner : IDisplayAssigner
        {
            public int AssignCameraCallCount { get; private set; }

            public void AssignCamera(Camera camera, int displayIndex, Rect? viewportRect = null)
            {
                AssignCameraCallCount++;
            }

            public void AssignRenderTexture(RenderTexture texture, int displayIndex)
            {
            }

            public void Unassign(int displayIndex)
            {
            }

            public IReadOnlyList<AssignmentRecord> GetCurrentAssignments()
            {
                return Array.Empty<AssignmentRecord>();
            }
        }

        private sealed class FixedDisplayInfoProvider : IDisplayInfoProvider
        {
            private readonly IReadOnlyList<DisplayInfo> _displays;

            public FixedDisplayInfoProvider(IEnumerable<int> logicalIndexes)
            {
                var list = new List<DisplayInfo>();
                foreach (var index in logicalIndexes)
                {
                    list.Add(new DisplayInfo(index, "MockDisplay " + index, 1920, 1080));
                }
                _displays = new ReadOnlyCollection<DisplayInfo>(list);
            }

            public IReadOnlyList<DisplayInfo> GetDisplays() => _displays;
        }
    }
}
