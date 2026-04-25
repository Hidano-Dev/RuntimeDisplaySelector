using System;
using NUnit.Framework;
using UnityEngine;

namespace Hidano.RuntimeDisplaySelector.Assignment.Tests
{
    /// <summary>
    /// <see cref="CameraPathResolver"/> 基本ヒエラルキーパス生成 (タスク 3.1) の EditMode テスト。
    /// シーンルートから <c>/</c> 区切りで連結する基本規則および、防御的引数検証
    /// (<see cref="ArgumentNullException"/> / <see cref="ArgumentException"/>) を固定する。
    /// 本タスク段階では DontDestroyOnLoad / 加算シーン / 兄弟インデックス規則 (3.2〜3.4) を扱わない。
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
    }
}
