using System;
using NUnit.Framework;
using UnityEngine;

namespace Hidano.RuntimeDisplaySelector.Assignment.Tests
{
    /// <summary>
    /// <see cref="CameraPathResolver"/> 基本ヒエラルキーパス生成 (タスク 3.1)、
    /// DontDestroyOnLoad シーンプレフィックス付与 (タスク 3.2)、
    /// 加算シーン名プレフィックス <c>{sceneName}::</c> 付与 (タスク 3.3)、および
    /// 同名兄弟 GameObject に対するインデックス付与 <c>name[idx]</c> (タスク 3.4)
    /// の EditMode テスト。シーンルートから <c>/</c> 区切りで連結する基本規則、
    /// 防御的引数検証 (<see cref="ArgumentNullException"/> / <see cref="ArgumentException"/>)、
    /// <c>scene.name == "DontDestroyOnLoad"</c> のときの <c>[DontDestroyOnLoad]/</c> 付与、
    /// <c>SceneManager.sceneCount &gt; 1</c> かつ DDoL 以外のシーンでの <c>{sceneName}::</c> 付与、
    /// および同一親直下の同名兄弟が 2 以上ある場合の 0 始まり登場順インデックス付与 (Req 9.4)
    /// を固定する。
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

        // ----- タスク 3.4: 同名兄弟 GameObject のインデックス (name[idx]) 付与 -----
        //
        // 同一親 Transform 直下に同名兄弟が 2 つ以上存在する場合、当該レベルで
        // 0 始まり登場順インデックスを `name[idx]` 形式で付与する (Req 9.4)。
        // 兄弟が 1 つ (=同名兄弟なし) の場合はインデックスを付与しない。
        // シーンルートレベル (parent == null) ではインデックス付与を行わない
        // (要件は「同一親 Transform の下に」と限定するため)。

        [Test]
        public void Resolve_SameNameSiblings_AppendsZeroBasedIndexInDocumentOrder()
        {
            var parent = new GameObject("Parent");
            try
            {
                var firstGo = new GameObject("Cam");
                firstGo.transform.SetParent(parent.transform, worldPositionStays: false);
                var firstCam = firstGo.AddComponent<Camera>();

                var secondGo = new GameObject("Cam");
                secondGo.transform.SetParent(parent.transform, worldPositionStays: false);
                var secondCam = secondGo.AddComponent<Camera>();

                var firstPath = CameraPathResolver.Resolve(firstCam);
                var secondPath = CameraPathResolver.Resolve(secondCam);

                Assert.That(firstPath, Is.EqualTo("Parent/Cam[0]"),
                    "同名兄弟 2 つのうち最初に出現する GameObject のインデックスは 0 (Req 9.4)。");
                Assert.That(secondPath, Is.EqualTo("Parent/Cam[1]"),
                    "同名兄弟 2 つのうち 2 番目に出現する GameObject のインデックスは 1 (Req 9.4)。");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(parent);
            }
        }

        [Test]
        public void Resolve_ThreeSameNameSiblings_AppliesZeroOneTwoIndexInOrder()
        {
            var parent = new GameObject("Parent");
            try
            {
                var firstGo = new GameObject("Cam");
                firstGo.transform.SetParent(parent.transform, worldPositionStays: false);
                var firstCam = firstGo.AddComponent<Camera>();

                var secondGo = new GameObject("Cam");
                secondGo.transform.SetParent(parent.transform, worldPositionStays: false);
                var secondCam = secondGo.AddComponent<Camera>();

                var thirdGo = new GameObject("Cam");
                thirdGo.transform.SetParent(parent.transform, worldPositionStays: false);
                var thirdCam = thirdGo.AddComponent<Camera>();

                Assert.That(CameraPathResolver.Resolve(firstCam), Is.EqualTo("Parent/Cam[0]"));
                Assert.That(CameraPathResolver.Resolve(secondCam), Is.EqualTo("Parent/Cam[1]"));
                Assert.That(CameraPathResolver.Resolve(thirdCam), Is.EqualTo("Parent/Cam[2]"),
                    "3 つ以上の同名兄弟でも、登場順に 0/1/2... と決定的にインデックス付与される (Req 9.4 / 9.5)。");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(parent);
            }
        }

        [Test]
        public void Resolve_DifferentNameSiblings_DoesNotAppendIndex()
        {
            var parent = new GameObject("Parent");
            try
            {
                var camGo = new GameObject("CamA");
                camGo.transform.SetParent(parent.transform, worldPositionStays: false);
                var camera = camGo.AddComponent<Camera>();

                var siblingGo = new GameObject("CamB");
                siblingGo.transform.SetParent(parent.transform, worldPositionStays: false);

                var path = CameraPathResolver.Resolve(camera);

                Assert.That(path, Is.EqualTo("Parent/CamA"),
                    "兄弟が存在しても名前が異なれば同名兄弟ではないため [idx] は付与されない (Req 9.4 negative)。");
                Assert.That(path, Does.Not.Contain("["));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(parent);
            }
        }

        [Test]
        public void Resolve_SingleChildUnderParent_DoesNotAppendIndex()
        {
            var parent = new GameObject("Parent");
            try
            {
                var go = new GameObject("Cam");
                go.transform.SetParent(parent.transform, worldPositionStays: false);
                var camera = go.AddComponent<Camera>();

                var path = CameraPathResolver.Resolve(camera);

                Assert.That(path, Is.EqualTo("Parent/Cam"),
                    "同名兄弟が 1 つしかない (= 自分自身のみ) ときは [idx] を付与しない (Req 9.4 negative)。");
                Assert.That(path, Does.Not.Contain("["));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(parent);
            }
        }

        [Test]
        public void Resolve_SameNameAncestor_AppendsIndexAtAncestorLevelOnly()
        {
            // ヒエラルキー:
            //   Root
            //     Group (#0)
            //       Cam
            //     Group (#1)
            //       Cam <- target (Group[1] 直下に Cam は 1 つしかない)
            var root = new GameObject("Root");
            try
            {
                var group0 = new GameObject("Group");
                group0.transform.SetParent(root.transform, worldPositionStays: false);
                var cam0Go = new GameObject("Cam");
                cam0Go.transform.SetParent(group0.transform, worldPositionStays: false);
                cam0Go.AddComponent<Camera>();

                var group1 = new GameObject("Group");
                group1.transform.SetParent(root.transform, worldPositionStays: false);
                var targetGo = new GameObject("Cam");
                targetGo.transform.SetParent(group1.transform, worldPositionStays: false);
                var targetCam = targetGo.AddComponent<Camera>();

                var path = CameraPathResolver.Resolve(targetCam);

                Assert.That(path, Is.EqualTo("Root/Group[1]/Cam"),
                    "祖先に同名兄弟があるときは祖先名にインデックスが付与され、Camera 自身のレベルに同名兄弟がなければ Camera 名には付与しない (Req 9.4 / 9.5)。");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void Resolve_SameNameAtMultipleLevels_AppendsIndexAtEachAffectedLevel()
        {
            // ヒエラルキー:
            //   Root
            //     Group (#0)
            //       Cam (#0)
            //       Cam (#1)
            //     Group (#1) <- target は Group[1]/Cam (Group[1] 直下に Cam は 1 つ)
            //       Cam <- target
            var root = new GameObject("Root");
            try
            {
                var group0 = new GameObject("Group");
                group0.transform.SetParent(root.transform, worldPositionStays: false);
                var c00 = new GameObject("Cam");
                c00.transform.SetParent(group0.transform, worldPositionStays: false);
                c00.AddComponent<Camera>();
                var c01 = new GameObject("Cam");
                c01.transform.SetParent(group0.transform, worldPositionStays: false);
                c01.AddComponent<Camera>();

                var group1 = new GameObject("Group");
                group1.transform.SetParent(root.transform, worldPositionStays: false);
                var targetGo = new GameObject("Cam");
                targetGo.transform.SetParent(group1.transform, worldPositionStays: false);
                var targetCam = targetGo.AddComponent<Camera>();

                var path = CameraPathResolver.Resolve(targetCam);

                Assert.That(path, Is.EqualTo("Root/Group[1]/Cam"),
                    "ある祖先レベルに同名兄弟があり、対象 Camera 自身のレベルに同名兄弟がなければ、祖先のみインデックス付与される (Req 9.4 / 9.5)。");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void Resolve_SameNameAtBothAncestorAndCameraLevel_AppendsIndexAtEachLevel()
        {
            // ヒエラルキー:
            //   Root
            //     Group (#0)
            //       Cam
            //     Group (#1)
            //       Cam (#0) <- target
            //       Cam (#1)
            var root = new GameObject("Root");
            try
            {
                var group0 = new GameObject("Group");
                group0.transform.SetParent(root.transform, worldPositionStays: false);
                var loneCam = new GameObject("Cam");
                loneCam.transform.SetParent(group0.transform, worldPositionStays: false);
                loneCam.AddComponent<Camera>();

                var group1 = new GameObject("Group");
                group1.transform.SetParent(root.transform, worldPositionStays: false);

                var targetGo = new GameObject("Cam");
                targetGo.transform.SetParent(group1.transform, worldPositionStays: false);
                var targetCam = targetGo.AddComponent<Camera>();

                var siblingGo = new GameObject("Cam");
                siblingGo.transform.SetParent(group1.transform, worldPositionStays: false);
                siblingGo.AddComponent<Camera>();

                var path = CameraPathResolver.Resolve(targetCam);

                Assert.That(path, Is.EqualTo("Root/Group[1]/Cam[0]"),
                    "祖先と Camera 自身の両方のレベルで同名兄弟がある場合は、各レベルで独立に [idx] が付与される (Req 9.4 / 9.5)。");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void Resolve_SameNameSiblings_PreservedUnderAdditiveScenePrefix()
        {
            // タスク 3.3 の {sceneName}:: と兄弟インデックスが共存しても、
            // インデックスは基本パス内部の該当レベルに保持される (Req 9.5 適用順序)。
            var parent = new GameObject("Parent");
            try
            {
                var firstGo = new GameObject("Cam");
                firstGo.transform.SetParent(parent.transform, worldPositionStays: false);
                firstGo.AddComponent<Camera>();

                var secondGo = new GameObject("Cam");
                secondGo.transform.SetParent(parent.transform, worldPositionStays: false);
                var secondCam = secondGo.AddComponent<Camera>();

                var path = CameraPathResolver.ResolveWithSceneInfo(secondCam, "AdditiveScene", sceneCount: 2);

                Assert.That(path, Is.EqualTo("AdditiveScene::Parent/Cam[1]"),
                    "兄弟インデックスは基本パス内部に組み込まれ、加算シーンプレフィックスはその外側に付与される (Req 9.5 適用順序)。");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(parent);
            }
        }

        // ----- タスク 3.5: 規則適用順序の複合シナリオ統合検証 -----
        //
        // 規則 (1) 基本パス / 規則 (2) DontDestroyOnLoad プレフィックス /
        // 規則 (3) 加算シーン名プレフィックス / 規則 (4) 同名兄弟インデックスが
        // 同時に成立しうる複合シナリオで、Req 9.5 の決定的順序が保たれることを固定する。
        // 規則 (2) と (3) は実運用上排他 (Camera のシーンは 1 つ) だが、テスト用オーバーロードを
        // 介して両条件が成立した状況での挙動 (規則 (2) 優先) を観測可能にする。

        [Test]
        public void ResolveWithSceneInfo_Composite_DontDestroyOnLoadAndAdditiveAndSiblings_AppliesDontDestroyOnLoadPrefixAndSiblingIndex()
        {
            // 複合シナリオ: DDoL 判定 + 加算シーン状態 (sceneCount > 1) + 同名兄弟。
            // 期待: DDoL プレフィックスが優先 (規則 (2) > 規則 (3) の排他関係)、
            //       兄弟インデックスは基本パス内部に保持 (規則 (4) は基本パス構築時に同時適用)。
            //   ヒエラルキー:
            //     Parent
            //       Cam (#0)
            //       Cam (#1) <- target
            var parent = new GameObject("Parent");
            try
            {
                var firstGo = new GameObject("Cam");
                firstGo.transform.SetParent(parent.transform, worldPositionStays: false);
                firstGo.AddComponent<Camera>();

                var secondGo = new GameObject("Cam");
                secondGo.transform.SetParent(parent.transform, worldPositionStays: false);
                var secondCam = secondGo.AddComponent<Camera>();

                var path = CameraPathResolver.ResolveWithSceneInfo(secondCam, "DontDestroyOnLoad", sceneCount: 3);

                Assert.That(path, Is.EqualTo("[DontDestroyOnLoad]/Parent/Cam[1]"),
                    "Camera が DDoL シーンに属する場合は規則 (2) が規則 (3) を抑止し、規則 (4) の兄弟インデックスは基本パス内部に保持される (Req 9.5 適用順序)。");
                Assert.That(path, Does.StartWith("[DontDestroyOnLoad]/"),
                    "規則 (2) DDoL プレフィックスは結果文字列の最先頭に付与される (Req 9.2)。");
                Assert.That(path, Does.Not.Contain("DontDestroyOnLoad::"),
                    "規則 (3) 加算シーン名プレフィックスは DDoL シーンでは付与しない (Req 9.3)。");
                Assert.That(path, Does.Contain("Cam[1]"),
                    "規則 (4) 兄弟インデックスは複合状況下でも基本パス内部に保持される (Req 9.4 / 9.5)。");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(parent);
            }
        }

        [Test]
        public void ResolveWithSceneInfo_Composite_AdditiveSceneWithSiblingIndexAtAncestorAndLeaf_PreservesOrder()
        {
            // 複合シナリオ: 加算シーン + 祖先と Camera の両レベルで同名兄弟。
            // 期待: 加算シーン名プレフィックスは外側、兄弟インデックスは各レベルに独立に付与。
            //   ヒエラルキー:
            //     Root
            //       Group (#0)
            //         Cam
            //       Group (#1) <- 祖先側に同名兄弟
            //         Cam (#0) <- target (leaf 側にも同名兄弟)
            //         Cam (#1)
            var root = new GameObject("Root");
            try
            {
                var group0 = new GameObject("Group");
                group0.transform.SetParent(root.transform, worldPositionStays: false);
                var loneCam = new GameObject("Cam");
                loneCam.transform.SetParent(group0.transform, worldPositionStays: false);
                loneCam.AddComponent<Camera>();

                var group1 = new GameObject("Group");
                group1.transform.SetParent(root.transform, worldPositionStays: false);

                var targetGo = new GameObject("Cam");
                targetGo.transform.SetParent(group1.transform, worldPositionStays: false);
                var targetCam = targetGo.AddComponent<Camera>();

                var siblingGo = new GameObject("Cam");
                siblingGo.transform.SetParent(group1.transform, worldPositionStays: false);
                siblingGo.AddComponent<Camera>();

                var path = CameraPathResolver.ResolveWithSceneInfo(targetCam, "MyScene", sceneCount: 2);

                Assert.That(path, Is.EqualTo("MyScene::Root/Group[1]/Cam[0]"),
                    "規則 (3) 加算シーン名プレフィックスは結果文字列の (DDoL 不在時) 最先頭、規則 (4) 兄弟インデックスは祖先と leaf の両レベルに独立に付与される (Req 9.5 適用順序)。");
                Assert.That(path, Does.StartWith("MyScene::"),
                    "規則 (3) は結果文字列の最先頭に付与される (DDoL 不在時、Req 9.3)。");
                Assert.That(path.IndexOf("Group[1]", StringComparison.Ordinal),
                    Is.LessThan(path.IndexOf("Cam[0]", StringComparison.Ordinal)),
                    "規則 (4) 兄弟インデックスは Hierarchy の出現順 (祖先 → leaf) に保持される。");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void ResolveWithSceneInfo_Composite_AllRulesPresent_DeterministicResult()
        {
            // 規則 (1)〜(4) 全てが成立する状況での結果文字列の決定的固定。
            //   ヒエラルキー:
            //     Parent
            //       Cam <- target (Hierarchy 内に他の "Cam" は存在せず leaf レベル兄弟は未成立)
            //   シーン: 加算 (sceneCount=2)
            //   ※ DDoL と加算が排他である運用前提を反映するため、本ケースでは加算シーンを採用し、
            //     DDoL 排他の確認は別テストで担う。規則 (4) 兄弟インデックスの非適用ケースを
            //     合わせて固定し、「同名兄弟なしでは [idx] を付けない」決定性を含む。
            var parent = new GameObject("Parent");
            try
            {
                var go = new GameObject("Cam");
                go.transform.SetParent(parent.transform, worldPositionStays: false);
                var camera = go.AddComponent<Camera>();

                var path = CameraPathResolver.ResolveWithSceneInfo(camera, "MyScene", sceneCount: 2);

                Assert.That(path, Is.EqualTo("MyScene::Parent/Cam"),
                    "規則 (1) 基本パス + 規則 (3) 加算シーン名プレフィックスのみ成立し、規則 (2) (4) 不成立では [idx] / [DontDestroyOnLoad]/ は付与されない (Req 9.5)。");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(parent);
            }
        }
    }
}
