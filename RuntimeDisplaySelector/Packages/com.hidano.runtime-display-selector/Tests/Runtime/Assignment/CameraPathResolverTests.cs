using System;
using NUnit.Framework;
using UnityEngine;

namespace Hidano.RuntimeDisplaySelector.Assignment.Tests
{
    /// <summary>
    /// <see cref="CameraPathResolver"/> 基本ヒエラルキーパス生成 (タスク 3.1)、
    /// DontDestroyOnLoad シーンプレフィックス付与 (タスク 3.2)、および
    /// 加算シーン名プレフィックス <c>{sceneName}::</c> 付与 (タスク 3.3) の EditMode テスト。
    /// シーンルートから <c>/</c> 区切りで連結する基本規則、防御的引数検証
    /// (<see cref="ArgumentNullException"/> / <see cref="ArgumentException"/>)、
    /// <c>scene.name == "DontDestroyOnLoad"</c> のときの <c>[DontDestroyOnLoad]/</c> 付与、
    /// および <c>SceneManager.sceneCount &gt; 1</c> かつ DDoL 以外のシーンに所属する
    /// Camera で <c>{sceneName}::</c> が DDoL プレフィックス直後 (または最先頭) に
    /// 付与されることを固定する。本タスク段階では兄弟インデックス規則 (3.4) を扱わない。
    /// </summary>
    public sealed class CameraPathResolverTests
    {
        [Test]
        public void Resolve_SceneRootCamera_ReturnsGameObjectName()
        {
            var go = new GameObject("RootCamera");
            try
            {
                var camera = go.AddComponent<Camera>();

                var path = CameraPathResolver.Resolve(camera);

                Assert.That(path, Is.EqualTo("RootCamera"));
                Assert.That(string.IsNullOrEmpty(path), Is.False);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void Resolve_OneParent_JoinsWithForwardSlash()
        {
            var parent = new GameObject("Parent");
            var child = new GameObject("Cam");
            try
            {
                child.transform.SetParent(parent.transform, worldPositionStays: false);
                var camera = child.AddComponent<Camera>();

                var path = CameraPathResolver.Resolve(camera);

                Assert.That(path, Is.EqualTo("Parent/Cam"));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(parent);
            }
        }

        [Test]
        public void Resolve_TwoParents_JoinsWithForwardSlashFromRoot()
        {
            var grand = new GameObject("Grand");
            var parent = new GameObject("Parent");
            var child = new GameObject("Cam");
            try
            {
                parent.transform.SetParent(grand.transform, worldPositionStays: false);
                child.transform.SetParent(parent.transform, worldPositionStays: false);
                var camera = child.AddComponent<Camera>();

                var path = CameraPathResolver.Resolve(camera);

                Assert.That(path, Is.EqualTo("Grand/Parent/Cam"));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(grand);
            }
        }

        [Test]
        public void Resolve_NullCamera_ThrowsArgumentNullException()
        {
            var ex = Assert.Throws<ArgumentNullException>(() => CameraPathResolver.Resolve(null));

            Assert.That(ex.ParamName, Is.EqualTo("camera"));
        }

        [Test]
        public void Resolve_DestroyedCamera_ThrowsArgumentException_NotArgumentNullException()
        {
            var go = new GameObject("Cam");
            var camera = go.AddComponent<Camera>();
            UnityEngine.Object.DestroyImmediate(go);

            var ex = Assert.Throws<ArgumentException>(() => CameraPathResolver.Resolve(camera));

            Assert.That(ex, Is.Not.InstanceOf<ArgumentNullException>(),
                "Destroyed (fake-null) は通常の null とは区別された ArgumentException で通知される。");
            Assert.That(ex.ParamName, Is.EqualTo("camera"));
        }

        // ----- タスク 3.2: DontDestroyOnLoad シーンのプレフィックス付与 -----
        //
        // PlayMode 依存を回避するため、シーン判定はテスト用 internal オーバーロード
        // ResolveWithSceneName(camera, sceneName) によりモック化する。
        // 公開 API Resolve(camera) は内部で camera.gameObject.scene.name を参照するが、
        // EditMode テストで作成された GameObject の scene.name は "DontDestroyOnLoad" にならない
        // ため、プレフィックス付与挙動はオーバーロード経由で固定する。

        [Test]
        public void ResolveWithSceneName_DontDestroyOnLoadScene_PrependsPrefix()
        {
            var go = new GameObject("MainCam");
            try
            {
                var camera = go.AddComponent<Camera>();

                var path = CameraPathResolver.ResolveWithSceneName(camera, "DontDestroyOnLoad");

                Assert.That(path, Does.StartWith("[DontDestroyOnLoad]/"),
                    "scene.name == \"DontDestroyOnLoad\" のとき先頭に [DontDestroyOnLoad]/ が付与される (Req 9.2)。");
                Assert.That(path, Is.EqualTo("[DontDestroyOnLoad]/MainCam"));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void ResolveWithSceneName_DontDestroyOnLoadScene_NestedHierarchy_PrependsPrefixOnce()
        {
            var parent = new GameObject("Parent");
            var child = new GameObject("Cam");
            try
            {
                child.transform.SetParent(parent.transform, worldPositionStays: false);
                var camera = child.AddComponent<Camera>();

                var path = CameraPathResolver.ResolveWithSceneName(camera, "DontDestroyOnLoad");

                Assert.That(path, Is.EqualTo("[DontDestroyOnLoad]/Parent/Cam"),
                    "DDoL プレフィックスは基本パス全体の先頭に 1 回だけ付与される (Req 9.2 / 9.5)。");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(parent);
            }
        }

        [Test]
        public void ResolveWithSceneName_NonDontDestroyOnLoadScene_DoesNotPrependPrefix()
        {
            var go = new GameObject("MainCam");
            try
            {
                var camera = go.AddComponent<Camera>();

                var path = CameraPathResolver.ResolveWithSceneName(camera, "MyScene");

                Assert.That(path, Is.EqualTo("MainCam"),
                    "DDoL 以外のシーン名では DDoL プレフィックスを付与しない (Req 9.2 negative)。");
                Assert.That(path, Does.Not.StartWith("[DontDestroyOnLoad]/"));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void ResolveWithSceneName_EmptySceneName_DoesNotPrependPrefix()
        {
            var go = new GameObject("MainCam");
            try
            {
                var camera = go.AddComponent<Camera>();

                var path = CameraPathResolver.ResolveWithSceneName(camera, string.Empty);

                Assert.That(path, Is.EqualTo("MainCam"));
                Assert.That(path, Does.Not.StartWith("[DontDestroyOnLoad]/"));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void ResolveWithSceneName_NullCamera_ThrowsArgumentNullException()
        {
            var ex = Assert.Throws<ArgumentNullException>(
                () => CameraPathResolver.ResolveWithSceneName(null, "DontDestroyOnLoad"));

            Assert.That(ex.ParamName, Is.EqualTo("camera"));
        }

        [Test]
        public void Resolve_EditModeCreatedGameObject_DoesNotPrependDontDestroyOnLoadPrefix()
        {
            // 公開 API 経由のサニティチェック: EditMode テストで作成した GameObject の
            // scene.name は "DontDestroyOnLoad" にならないため、DDoL プレフィックスは付かない。
            // タスク 3.1 の挙動が 3.2 のプレフィックス導入で壊れていないことを確認する。
            var go = new GameObject("RootCamera");
            try
            {
                var camera = go.AddComponent<Camera>();

                var path = CameraPathResolver.Resolve(camera);

                Assert.That(path, Does.Not.StartWith("[DontDestroyOnLoad]/"));
                Assert.That(path, Does.EndWith("RootCamera"));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        // ----- タスク 3.3: 加算シーン名プレフィックス ({sceneName}::) の付与 -----
        //
        // 加算シーン読み込み (SceneManager.sceneCount > 1) かつ DDoL 以外のシーンに
        // 所属する Camera に対して {sceneName}:: が付与される。EditMode テストでは
        // 実際にシーンを加算ロードできないため、テスト用 internal オーバーロード
        // ResolveWithSceneInfo(camera, sceneName, sceneCount) を介してシーン状況を
        // モック化する。Req 9.3 / Req 9.5 (DDoL プレフィックス直後 / 最先頭) を固定する。

        [Test]
        public void ResolveWithSceneInfo_AdditiveScene_PrependsSceneNameWithDoubleColon()
        {
            var go = new GameObject("MainCam");
            try
            {
                var camera = go.AddComponent<Camera>();

                var path = CameraPathResolver.ResolveWithSceneInfo(camera, "AdditiveScene", sceneCount: 2);

                Assert.That(path, Is.EqualTo("AdditiveScene::MainCam"),
                    "sceneCount > 1 かつ DDoL 以外のシーンでは {sceneName}:: が先頭に付与される (Req 9.3)。");
                Assert.That(path, Does.StartWith("AdditiveScene::"));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void ResolveWithSceneInfo_AdditiveScene_NestedHierarchy_PrependsPrefixAtVeryFront()
        {
            var parent = new GameObject("Parent");
            var child = new GameObject("Cam");
            try
            {
                child.transform.SetParent(parent.transform, worldPositionStays: false);
                var camera = child.AddComponent<Camera>();

                var path = CameraPathResolver.ResolveWithSceneInfo(camera, "MyScene", sceneCount: 2);

                Assert.That(path, Is.EqualTo("MyScene::Parent/Cam"),
                    "加算シーンプレフィックスは基本パス全体の最先頭に 1 回だけ付与される (Req 9.3 / 9.5)。");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(parent);
            }
        }

        [Test]
        public void ResolveWithSceneInfo_SingleSceneLoaded_DoesNotPrependScenePrefix()
        {
            var go = new GameObject("MainCam");
            try
            {
                var camera = go.AddComponent<Camera>();

                var path = CameraPathResolver.ResolveWithSceneInfo(camera, "MyScene", sceneCount: 1);

                Assert.That(path, Is.EqualTo("MainCam"),
                    "sceneCount == 1 のときは加算シーン状態ではないため {sceneName}:: を付与しない (Req 9.3 negative)。");
                Assert.That(path, Does.Not.Contain("::"));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void ResolveWithSceneInfo_DontDestroyOnLoadEvenWithMultipleScenes_AppliesDontDestroyOnLoadPrefixOnly()
        {
            var go = new GameObject("MainCam");
            try
            {
                var camera = go.AddComponent<Camera>();

                var path = CameraPathResolver.ResolveWithSceneInfo(camera, "DontDestroyOnLoad", sceneCount: 3);

                Assert.That(path, Is.EqualTo("[DontDestroyOnLoad]/MainCam"),
                    "Camera が DDoL シーンに属する場合は加算シーンプレフィックスではなく DDoL プレフィックスのみを付与する (Req 9.2 / 9.3 排他)。");
                Assert.That(path, Does.Not.Contain("DontDestroyOnLoad::"),
                    "DDoL シーンでは {sceneName}:: 付与は発生しない (Req 9.3 が DDoL 以外を条件とするため)。");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void ResolveWithSceneInfo_AdditiveSceneWithEmptyName_DoesNotPrependPrefix()
        {
            var go = new GameObject("MainCam");
            try
            {
                var camera = go.AddComponent<Camera>();

                var path = CameraPathResolver.ResolveWithSceneInfo(camera, string.Empty, sceneCount: 2);

                Assert.That(path, Is.EqualTo("MainCam"),
                    "シーン名が空文字のときは識別子として無効と扱い、加算プレフィックス付与をスキップする (Req 9.3 防御)。");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void ResolveWithSceneInfo_NullCamera_ThrowsArgumentNullException()
        {
            var ex = Assert.Throws<ArgumentNullException>(
                () => CameraPathResolver.ResolveWithSceneInfo(null, "AdditiveScene", sceneCount: 2));

            Assert.That(ex.ParamName, Is.EqualTo("camera"));
        }

        [Test]
        public void ResolveWithSceneInfo_DestroyedCamera_ThrowsArgumentException()
        {
            var go = new GameObject("Cam");
            var camera = go.AddComponent<Camera>();
            UnityEngine.Object.DestroyImmediate(go);

            var ex = Assert.Throws<ArgumentException>(
                () => CameraPathResolver.ResolveWithSceneInfo(camera, "AdditiveScene", sceneCount: 2));

            Assert.That(ex, Is.Not.InstanceOf<ArgumentNullException>());
            Assert.That(ex.ParamName, Is.EqualTo("camera"));
        }

        [Test]
        public void Resolve_EditModeCreatedGameObject_DoesNotPrependAdditiveScenePrefix()
        {
            // 公開 API のサニティチェック: EditMode で生成した GameObject は通常
            // 既定シーンに属し、SceneManager.sceneCount は通常 1 であるため、
            // 加算シーンプレフィックスは付かない (タスク 3.3 の追加で 3.1 / 3.2 の
            // 既存挙動が壊れていないことを確認する)。
            var go = new GameObject("RootCamera");
            try
            {
                var camera = go.AddComponent<Camera>();

                var path = CameraPathResolver.Resolve(camera);

                Assert.That(path, Does.EndWith("RootCamera"));
                Assert.That(path, Does.Not.Contain("::"),
                    "EditMode 既定シーン単独 (sceneCount == 1) では加算シーンプレフィックスは付与されない。");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }
    }
}
