using System;
using NUnit.Framework;
using UnityEngine;

namespace Hidano.RuntimeDisplaySelector.Assignment.Tests
{
    /// <summary>
    /// <see cref="CameraPathResolver"/> 基本ヒエラルキーパス生成 (タスク 3.1) と
    /// DontDestroyOnLoad シーンプレフィックス付与 (タスク 3.2) の EditMode テスト。
    /// シーンルートから <c>/</c> 区切りで連結する基本規則、防御的引数検証
    /// (<see cref="ArgumentNullException"/> / <see cref="ArgumentException"/>)、
    /// および <c>scene.name == "DontDestroyOnLoad"</c> のときの先頭プレフィックス
    /// <c>[DontDestroyOnLoad]/</c> 付与を固定する。本タスク段階では加算シーン名 /
    /// 兄弟インデックス規則 (3.3〜3.4) を扱わない。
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
    }
}
