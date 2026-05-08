using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Hidano.RuntimeDisplaySelector.Persistence.Tests
{
    /// <summary>
    /// assignment-persistence タスク 3.3: CameraPath パーサ結果を使って現行ロードシーン +
    /// DontDestroyOnLoad から <see cref="Camera"/> を逆引きする
    /// <see cref="JsonAssignmentStore.ResolveCameraByPath(string, IReadOnlyList{Camera})"/> の挙動を pin する
    /// EditMode テスト群。
    /// </summary>
    /// <remarks>
    /// <para>
    /// 観測対象は (a) <c>Root/Camera</c> 形式の基本パスがシーン内 <see cref="Camera"/> と一致すること
    /// (Req 7.1 / 7.2)、(b) 兄弟インデックス <c>name[idx]</c> 指定が決定論的に機能すること (Req 7.5)、
    /// (c) 一致しないパスは <c>null</c> を返し <see cref="LogType.Warning"/> を 1 回出力すること
    /// (Req 7.6)、(d) 葉ノードに <see cref="Camera"/> コンポーネントが存在しない場合は失敗扱いとすること、
    /// (e) <c>{sceneName}::</c> プレフィックスがロード済みシーン名で絞り込みを行うこと (Req 7.4)、
    /// (f) 探索が副作用を持たないこと (Req 7.7)。
    /// </para>
    /// <para>
    /// DontDestroyOnLoad シーンの実環境動作 (PlayMode 専用) は本タスクの範囲外であり、タスク 6.2
    /// (PlayMode テスト) で別途検証する。
    /// </para>
    /// </remarks>
    public sealed class JsonAssignmentStoreCameraPathReverseLookupTests
    {
        private readonly List<GameObject> _createdGameObjects = new List<GameObject>();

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
        }

        // -----------------------------------------------------------------
        // 基本パス: 一致するヒエラルキーで Camera を返す (Req 7.1 / 7.2)
        // -----------------------------------------------------------------

        [Test]
        public void ResolveCameraByPath_PlainPath_ReturnsMatchingCamera()
        {
            var root = CreateGameObject("RDS_Test_Root_3_3_Plain");
            var cameraGo = CreateChildGameObject(root.transform, "RDS_Test_Camera_3_3_Plain");
            var camera = AddDisabledCamera(cameraGo);

            var resolved = JsonAssignmentStore.ResolveCameraByPath(
                "RDS_Test_Root_3_3_Plain/RDS_Test_Camera_3_3_Plain",
                new[] { camera });

            Assert.That(resolved, Is.SameAs(camera),
                "Root/Camera 形式の基本パスはシーン内 Camera を逆引きする (Req 7.1 / 7.2)。");
            LogAssert.NoUnexpectedReceived();
        }

        // -----------------------------------------------------------------
        // 兄弟インデックス: 同名兄弟のうち idx 指定の Transform が選ばれる (Req 7.5)
        // -----------------------------------------------------------------

        [Test]
        public void ResolveCameraByPath_WithSiblingIndex_SelectsCameraByIndex()
        {
            var group = CreateGameObject("RDS_Test_Group_3_3_Sibling");
            var camera0Go = CreateChildGameObject(group.transform, "RDS_Test_SiblingCam_3_3");
            var camera0 = AddDisabledCamera(camera0Go);
            var camera1Go = CreateChildGameObject(group.transform, "RDS_Test_SiblingCam_3_3");
            var camera1 = AddDisabledCamera(camera1Go);

            var resolvedZero = JsonAssignmentStore.ResolveCameraByPath(
                "RDS_Test_Group_3_3_Sibling/RDS_Test_SiblingCam_3_3",
                new[] { camera0, camera1 });
            Assert.That(resolvedZero, Is.SameAs(camera0),
                "兄弟インデックス未指定は 0 番目を選択する (Req 7.5 / 安全側倒し)。");

            var resolvedOne = JsonAssignmentStore.ResolveCameraByPath(
                "RDS_Test_Group_3_3_Sibling/RDS_Test_SiblingCam_3_3[1]",
                new[] { camera0, camera1 });
            Assert.That(resolvedOne, Is.SameAs(camera1),
                "兄弟インデックス [1] は 1 番目の同名兄弟を選択する (Req 7.5)。");

            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void ResolveCameraByPath_WithSiblingIndexOnIntermediate_FiltersByIndex()
        {
            // 同名の中間ノード 2 つに、それぞれ Camera を子として配置する。
            var rootA = CreateGameObject("RDS_Test_IntermediateRoot_3_3");
            var rootB = CreateGameObject("RDS_Test_IntermediateRoot_3_3");
            var cameraGoA = CreateChildGameObject(rootA.transform, "RDS_Test_IntermediateCam_3_3");
            var cameraGoB = CreateChildGameObject(rootB.transform, "RDS_Test_IntermediateCam_3_3");
            var cameraA = AddDisabledCamera(cameraGoA);
            var cameraB = AddDisabledCamera(cameraGoB);

            var resolvedDefault = JsonAssignmentStore.ResolveCameraByPath(
                "RDS_Test_IntermediateRoot_3_3/RDS_Test_IntermediateCam_3_3",
                new[] { cameraA, cameraB });
            Assert.That(resolvedDefault, Is.SameAs(cameraA),
                "ルート同名兄弟の 0 番目を選択 (Req 7.5)。");

            var resolvedFirst = JsonAssignmentStore.ResolveCameraByPath(
                "RDS_Test_IntermediateRoot_3_3[1]/RDS_Test_IntermediateCam_3_3",
                new[] { cameraA, cameraB });
            Assert.That(resolvedFirst, Is.SameAs(cameraB),
                "ルート同名兄弟の 1 番目を選択 (Req 7.5)。");

            LogAssert.NoUnexpectedReceived();
        }

        // -----------------------------------------------------------------
        // 一致なし: null + 1 回の警告ログ (Req 7.6)
        // -----------------------------------------------------------------

        [Test]
        public void ResolveCameraByPath_NonExistentPath_ReturnsNullWithSingleWarning()
        {
            var root = CreateGameObject("RDS_Test_Root_3_3_Found");
            var cameraGo = CreateChildGameObject(root.transform, "RDS_Test_Camera_3_3_Found");
            var camera = AddDisabledCamera(cameraGo);

            const string missingPath = "RDS_Test_Missing_3_3/CameraNotPresent";
            LogAssert.Expect(LogType.Warning, new Regex(
                Regex.Escape("[JsonAssignmentStore]") + ".*" +
                Regex.Escape("'" + missingPath + "'"),
                RegexOptions.Singleline));

            var resolved = JsonAssignmentStore.ResolveCameraByPath(
                missingPath,
                new[] { camera });

            Assert.That(resolved, Is.Null,
                "存在しない CameraPath は null を返す (Req 7.6)。");
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void ResolveCameraByPath_EmptyCameraCache_ReturnsNullWithWarning()
        {
            const string cameraPath = "RDS_Test_Root_3_3_Empty/RDS_Test_Camera_3_3_Empty";
            LogAssert.Expect(LogType.Warning, new Regex(
                Regex.Escape("'" + cameraPath + "'"),
                RegexOptions.Singleline));

            var resolved = JsonAssignmentStore.ResolveCameraByPath(
                cameraPath,
                Array.Empty<Camera>());

            Assert.That(resolved, Is.Null);
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void ResolveCameraByPath_NullCameraCache_ReturnsNullWithWarning()
        {
            const string cameraPath = "RDS_Test_Root_3_3_NullCache/RDS_Test_Camera";
            LogAssert.Expect(LogType.Warning, new Regex(
                Regex.Escape("'" + cameraPath + "'"),
                RegexOptions.Singleline));

            var resolved = JsonAssignmentStore.ResolveCameraByPath(
                cameraPath,
                null);

            Assert.That(resolved, Is.Null);
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void ResolveCameraByPath_EmptyTokens_ReturnsNullWithWarning()
        {
            // パーサ側でトークン列が空になる入力 (CameraPath 空) は、Restore 側 (タスク 4.2) で
            // 別経路でハンドリングされる想定だが、本ヘルパーが直接呼ばれた場合も null + 警告で安全に
            // 縮退することを pin する。
            LogAssert.Expect(LogType.Warning, new Regex(
                Regex.Escape("'<null>'"),
                RegexOptions.Singleline));

            var camera = AddDisabledCamera(CreateGameObject("RDS_Test_OnlyCam_3_3"));
            var resolved = JsonAssignmentStore.ResolveCameraByPath(
                cameraPath: null,
                cameraCache: new[] { camera });

            Assert.That(resolved, Is.Null);
            LogAssert.NoUnexpectedReceived();
        }

        // -----------------------------------------------------------------
        // 葉ノードに Camera が存在しない場合は失敗扱い (Req 7.6)
        // FindObjectsByType<Camera> 自体が Camera を持たない GameObject を返さないため、
        // 「葉に Camera が無い CameraPath」は cameraCache を絞ったときに自然に null になる。
        // -----------------------------------------------------------------

        [Test]
        public void ResolveCameraByPath_LeafWithoutCamera_ReturnsNull()
        {
            var root = CreateGameObject("RDS_Test_Root_3_3_NoCam");
            CreateChildGameObject(root.transform, "RDS_Test_LeafNoCam_3_3"); // Camera コンポーネントなし

            const string cameraPath = "RDS_Test_Root_3_3_NoCam/RDS_Test_LeafNoCam_3_3";
            LogAssert.Expect(LogType.Warning, new Regex(
                Regex.Escape("'" + cameraPath + "'"),
                RegexOptions.Singleline));

            // FindObjectsByType<Camera> が返す Camera 配列を模擬: 葉に Camera が無いため空。
            var resolved = JsonAssignmentStore.ResolveCameraByPath(
                cameraPath,
                Array.Empty<Camera>());

            Assert.That(resolved, Is.Null,
                "葉ノードに Camera コンポーネントが存在しない CameraPath は null + 警告で縮退する (Req 7.6)。");
            LogAssert.NoUnexpectedReceived();
        }

        // -----------------------------------------------------------------
        // {sceneName}:: プレフィックス: 一致シーンのみで解決される (Req 7.4)
        // -----------------------------------------------------------------

        [Test]
        public void ResolveCameraByPath_SceneNamePrefixMatchingActiveScene_ResolvesCamera()
        {
            var activeSceneName = SceneManager.GetActiveScene().name;
            var cameraGo = CreateGameObject("RDS_Test_SceneScopedCam_3_3");
            var camera = AddDisabledCamera(cameraGo);

            var resolved = JsonAssignmentStore.ResolveCameraByPath(
                activeSceneName + "::RDS_Test_SceneScopedCam_3_3",
                new[] { camera });

            Assert.That(resolved, Is.SameAs(camera),
                "{sceneName}:: プレフィックスが現行シーン名と一致すれば解決される (Req 7.4)。");
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void ResolveCameraByPath_SceneNamePrefixMismatch_ReturnsNullWithWarning()
        {
            var cameraGo = CreateGameObject("RDS_Test_SceneScopedCamMis_3_3");
            var camera = AddDisabledCamera(cameraGo);

            const string cameraPath = "__RDS_Test_NonexistentScene_3_3__::RDS_Test_SceneScopedCamMis_3_3";
            LogAssert.Expect(LogType.Warning, new Regex(
                Regex.Escape("'" + cameraPath + "'"),
                RegexOptions.Singleline));

            var resolved = JsonAssignmentStore.ResolveCameraByPath(
                cameraPath,
                new[] { camera });

            Assert.That(resolved, Is.Null,
                "{sceneName}:: プレフィックスがロード済みシーン名と一致しなければ null を返す (Req 7.4)。");
            LogAssert.NoUnexpectedReceived();
        }

        // -----------------------------------------------------------------
        // 探索が副作用を持たないこと (Req 7.7)
        // -----------------------------------------------------------------

        [Test]
        public void ResolveCameraByPath_DoesNotMutateHierarchy()
        {
            var root = CreateGameObject("RDS_Test_Root_3_3_NoMutate");
            var cameraGo = CreateChildGameObject(root.transform, "RDS_Test_Camera_3_3_NoMutate");
            var camera = AddDisabledCamera(cameraGo);

            var rootChildCountBefore = root.transform.childCount;
            var rootScene = root.scene;
            var cameraEnabledBefore = camera.enabled;

            JsonAssignmentStore.ResolveCameraByPath(
                "RDS_Test_Root_3_3_NoMutate/RDS_Test_Camera_3_3_NoMutate",
                new[] { camera });

            Assert.That(root.transform.childCount, Is.EqualTo(rootChildCountBefore),
                "逆引きはヒエラルキーの子数を変更しない (Req 7.7)。");
            Assert.That(root.scene, Is.EqualTo(rootScene),
                "逆引きは GameObject の所属シーンを変更しない (Req 7.7)。");
            Assert.That(camera.enabled, Is.EqualTo(cameraEnabledBefore),
                "逆引きは Camera コンポーネントの有効状態を変更しない (Req 7.7)。");
            LogAssert.NoUnexpectedReceived();
        }

        // -----------------------------------------------------------------
        // ヘルパー
        // -----------------------------------------------------------------

        private GameObject CreateGameObject(string name)
        {
            var go = new GameObject(name);
            _createdGameObjects.Add(go);
            return go;
        }

        private GameObject CreateChildGameObject(Transform parent, string name)
        {
            var go = new GameObject(name);
            _createdGameObjects.Add(go);
            go.transform.SetParent(parent, worldPositionStays: false);
            return go;
        }

        private static Camera AddDisabledCamera(GameObject host)
        {
            var camera = host.AddComponent<Camera>();
            camera.enabled = false;
            return camera;
        }
    }
}
