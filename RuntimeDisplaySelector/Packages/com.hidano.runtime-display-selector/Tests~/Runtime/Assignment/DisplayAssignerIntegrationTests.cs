using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Hidano.RuntimeDisplaySelector.Assignment.Tests.Support;

namespace Hidano.RuntimeDisplaySelector.Assignment.Tests
{
    /// <summary>
    /// タスク 13.1: 実 <see cref="UnityEngine.Camera"/> / <see cref="UnityEngine.RenderTexture"/> /
    /// 実 <see cref="UnityEngine.SceneManagement.SceneManager"/> を用いた EditMode 統合テスト。
    /// </summary>
    /// <remarks>
    /// <para>
    /// 本テスト群は、個別タスク (5.2 / 7.1 / 9.6 / 3.1〜3.5) のユニットテストでは
    /// モック / 内部 API オーバーロード経由で固定された経路が、Unity が用意する実 API
    /// (<see cref="UnityEngine.Camera"/> プロパティ・<see cref="UnityEngine.SceneManagement.SceneManager"/>
    /// の状態) を介しても期待通りに連動することを E2E で検証する。
    /// </para>
    /// <list type="number">
    ///   <item>
    ///     実 <see cref="UnityEngine.Camera"/> を生成し
    ///     <see cref="DisplayAssigner.AssignCamera"/> で ViewportRect を指定すると
    ///     <see cref="UnityEngine.Camera.rect"/> が同値になる
    ///     (Req 2.3 / 4.1, タスク 5.2 観測条件の E2E 確認)。
    ///   </item>
    ///   <item>
    ///     実 <see cref="UnityEngine.Camera"/> に対するミラー送出検知時に
    ///     <see cref="UnityEngine.Camera.targetTexture"/> が中間 RT に切り替わって非 <c>null</c> となり、
    ///     全 <see cref="DisplayAssigner.Unassign"/> 後に <c>null</c> へ戻る
    ///     (Req 7.1 / 7.6, タスク 9.6 観測条件の E2E 確認)。
    ///   </item>
    ///   <item>
    ///     実 <see cref="UnityEngine.SceneManagement.SceneManager"/> 経由で加算シーンを
    ///     ロードした状態で、公開 <see cref="CameraPathResolver.Resolve(Camera)"/> が実シーン名・
    ///     <see cref="UnityEngine.SceneManagement.SceneManager.sceneCount"/> を参照して
    ///     <c>{sceneName}::</c> プレフィックスを付与する
    ///     (Req 9.3, タスク 3.3 で内部オーバーロード経由に固定した挙動の E2E 確認)。
    ///     DontDestroyOnLoad プレフィックス側は <see cref="UnityEngine.Object.DontDestroyOnLoad"/>
    ///     が PlayMode 専用であるため EditMode で再現不可能だが、EditMode 既定シーンが
    ///     DDoL シーンではないことを公開 API 経由で観測することで、Resolve が実 scene.name を
    ///     参照する経路 (Req 9.2 negative path) を E2E で固定する。
    ///   </item>
    /// </list>
    /// </remarks>
    public sealed class DisplayAssignerIntegrationTests
    {
        // batchmode の Editor では既定 untitled scene が未保存のため
        // <c>EditorSceneManager.NewScene(..., Additive)</c> を直接呼ぶと
        // "Cannot create a new scene additively with an untitled scene unsaved." 例外が発生する。
        // テスト群開始時に現在の untitled scene を一時アセットへ保存して制約を回避し、
        // 終了時に削除する (Req 9.3 の実 SceneManager 経由検証を batchmode でも可能にする)。
        private const string BaseSceneAssetPath =
            "Assets/__E2E_Base_DisplayAssignerIntegrationTests.unity";

        private static bool _baseSceneSavedByThisFixture;

        [OneTimeSetUp]
        public void SaveUntitledSceneToTempAssetForAdditiveTests()
        {
            var current = SceneManager.GetActiveScene();
            // 既に保存済みのシーンが現在アクティブな場合は何もしない (path が非空)。
            if (string.IsNullOrEmpty(current.path))
            {
                EditorSceneManager.SaveScene(current, BaseSceneAssetPath, saveAsCopy: false);
                _baseSceneSavedByThisFixture = true;
            }
        }

        [OneTimeTearDown]
        public void DeleteTempBaseSceneAsset()
        {
            if (_baseSceneSavedByThisFixture)
            {
                AssetDatabase.DeleteAsset(BaseSceneAssetPath);
                _baseSceneSavedByThisFixture = false;
            }
        }

        // =================================================================
        // Scenario 1 (Req 2.3 / 4.1): 実 Camera + AssignCamera で ViewportRect 同値反映
        // =================================================================

        [Test]
        public void E2E_AssignCamera_WithViewportRect_AppliesEqualValueToRealCameraRect()
        {
            // タスク 13.1 / Req 2.3 / 4.1:
            // 実 UnityEngine.Camera を生成し、DisplayAssigner.AssignCamera で
            // ViewportRect = (0, 0, 0.5, 1) を指定すると、camera.rect が同値になる。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0 });
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var go = new GameObject("E2E_ViewportRectCam");
            try
            {
                var camera = go.AddComponent<Camera>();
                var expected = new Rect(0f, 0f, 0.5f, 1f);

                assigner.AssignCamera(camera, 0, expected);

                Assert.That(camera.rect, Is.EqualTo(expected),
                    "Req 2.3 / 4.1: AssignCamera で ViewportRect を明示指定すると "
                    + "実 Camera.rect が同値で反映される (タスク 13.1 シナリオ 1)。");
            }
            finally
            {
                assigner.Dispose();
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void E2E_SetViewportRect_UpdatesRealCameraRectAfterAssign()
        {
            // タスク 13.1 補足観測 (Req 4.5): SetViewportRect 経路でも実 Camera.rect が同値で更新される。
            // タスク 5.2 + 7.1 が連動する E2E 経路を統合テストでも観測する。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0 });
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var go = new GameObject("E2E_SetViewportRectCam");
            try
            {
                var camera = go.AddComponent<Camera>();
                assigner.AssignCamera(camera, 0, new Rect(0f, 0f, 1f, 1f));

                var updated = new Rect(0.25f, 0.25f, 0.5f, 0.5f);
                assigner.SetViewportRect(camera, 0, updated);

                Assert.That(camera.rect, Is.EqualTo(updated),
                    "Req 4.5: SetViewportRect で実 Camera.rect が同値に更新される。");
            }
            finally
            {
                assigner.Dispose();
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        // =================================================================
        // Scenario 2 (Req 7.1 / 7.6): 実 Camera のミラー検知で targetTexture が
        // 非 null → Unassign 全解除で null に戻る
        // =================================================================

        [Test]
        public void E2E_Mirror_AssignTwoIndexes_TargetTextureBecomesNonNull_ThenAllUnassign_RestoresNull()
        {
            // タスク 13.1 / Req 7.1 / 7.6:
            // 実 Camera を異なる論理番号に順次アサインしてミラー検知させると
            // camera.targetTexture が中間 RT を指して非 null になり、両論理番号を
            // Unassign すると null (= ミラー化前の退避値) に戻る。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1 }, 1920, 1080);
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var go = new GameObject("E2E_MirrorCam");
            try
            {
                var camera = go.AddComponent<Camera>();
                Assume.That(camera.targetTexture, Is.Null,
                    "前提: 初期 Camera.targetTexture は null (= ミラー化前の退避値)。");

                assigner.AssignCamera(camera, 0, null);
                Assert.That(camera.targetTexture, Is.Null,
                    "1 つ目アサイン (非ミラー) では Camera.targetTexture を変更しない。");

                assigner.AssignCamera(camera, 1, null);
                Assert.That(camera.targetTexture, Is.Not.Null,
                    "Req 7.1: ミラー検知で実 Camera.targetTexture が中間 RT に切り替わって非 null となる "
                    + "(タスク 13.1 シナリオ 2 前半)。");

                assigner.Unassign(0);
                Assert.That(camera.targetTexture, Is.Not.Null,
                    "Req 7.6: 1 つ目の Unassign では中間 RT は維持される (RefCount=1)。");

                assigner.Unassign(1);
                Assert.That(camera.targetTexture, Is.Null,
                    "Req 7.6: 全 Unassign 後に Camera.targetTexture が null (= ミラー化前の値) に戻る "
                    + "(タスク 13.1 シナリオ 2 後半)。");
            }
            finally
            {
                assigner.Dispose();
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        // =================================================================
        // Scenario 3 (Req 9.2 / 9.3): 実 SceneManager 経由の CameraPathResolver
        // =================================================================

        [Test]
        public void E2E_CameraPathResolver_AdditiveSceneViaRealSceneManager_PrependsActualSceneName()
        {
            // タスク 13.1 / Req 9.3:
            // EditorSceneManager.NewScene で加算シーンをロードし (OneTimeSetUp で base scene を
            // 一時アセットへ保存することで untitled-unsaved 制約を回避済み)、SetActiveScene 後に
            // 生成した GameObject に対して公開 CameraPathResolver.Resolve が実 SceneManager の
            // sceneCount > 1 と scene.name を参照して {sceneName}:: プレフィックスを付与することを
            // 観測する。
            var originalActive = SceneManager.GetActiveScene();
            var addedScene = EditorSceneManager.NewScene(
                NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            GameObject go = null;
            try
            {
                Assume.That(addedScene.IsValid(), Is.True,
                    "前提: EditorSceneManager.NewScene が有効な加算シーンを返す。");
                Assume.That(SceneManager.sceneCount, Is.GreaterThanOrEqualTo(2),
                    "前提: 加算シーンロード後の SceneManager.sceneCount は 2 以上。");
                Assume.That(addedScene.name, Is.Not.EqualTo(
                    CameraPathResolver.DontDestroyOnLoadSceneName),
                    "前提: 加算シーン名は 'DontDestroyOnLoad' ではない (DDoL プレフィックスとの排他検証)。");

                SceneManager.SetActiveScene(addedScene);
                go = new GameObject("E2E_AdditiveSceneCam");
                Assume.That(go.scene, Is.EqualTo(addedScene),
                    "前提: SetActiveScene 後に new GameObject() で生成した GameObject は加算シーンに属する。");

                var camera = go.AddComponent<Camera>();
                var path = CameraPathResolver.Resolve(camera);

                if (string.IsNullOrEmpty(addedScene.name))
                {
                    // 環境上、未保存の新規シーンが空名で返るケース。Req 9.3 の防御
                    // ('!IsNullOrEmpty(sceneName)' ガード) によりプレフィックスは付与されない。
                    // 公開 Resolve が実 scene.name を参照することのみを確認する経路。
                    Assert.That(path, Is.EqualTo("E2E_AdditiveSceneCam"),
                        "Req 9.3 防御: 加算シーン名が空文字のときは {sceneName}:: を付与しない。");
                    Assert.That(path, Does.Not.Contain("::"),
                        "空シーン名では区切り子 '::' は出現しない。");
                }
                else
                {
                    var expectedPrefix = addedScene.name
                        + CameraPathResolver.AdditiveSceneSeparator;
                    Assert.That(path, Does.StartWith(expectedPrefix),
                        "Req 9.3: 実 SceneManager 経由の Resolve は加算シーン名 '" + addedScene.name
                        + "' を読み取り {sceneName}:: プレフィックスを付与する (タスク 13.1 シナリオ 3)。");
                    Assert.That(path, Does.EndWith("E2E_AdditiveSceneCam"),
                        "Req 9.1 / 9.5: 加算プレフィックス末尾は基本ヒエラルキーパスに連結される。");
                    Assert.That(path, Does.Not.StartWith(
                        CameraPathResolver.DontDestroyOnLoadPrefix),
                        "Req 9.2 negative: 加算シーン上 Camera は DDoL プレフィックスを伴わない。");
                }
            }
            finally
            {
                if (go != null)
                {
                    UnityEngine.Object.DestroyImmediate(go);
                }
                if (originalActive.IsValid() && originalActive != addedScene)
                {
                    SceneManager.SetActiveScene(originalActive);
                }
                if (addedScene.IsValid())
                {
                    EditorSceneManager.CloseScene(addedScene, removeScene: true);
                }
            }
        }

        [Test]
        public void E2E_CameraPathResolver_EditModeDefaultScene_DoesNotPrependDontDestroyOnLoadPrefix()
        {
            // タスク 13.1 / Req 9.2 negative:
            // UnityEngine.Object.DontDestroyOnLoad は PlayMode 専用のため、EditMode で生成した
            // GameObject の scene.name は "DontDestroyOnLoad" にならない。公開 Resolve が
            // 実 scene.name を参照する経路を E2E で確認することで、Req 9.2 のプレフィックス付与経路が
            // 実 Unity API 状態に追従して正しく抑止されることを固定する。
            var go = new GameObject("E2E_EditModeDefaultSceneCam");
            try
            {
                var camera = go.AddComponent<Camera>();
                Assume.That(camera.gameObject.scene.name, Is.Not.EqualTo(
                    CameraPathResolver.DontDestroyOnLoadSceneName),
                    "前提: EditMode で生成した GameObject の scene.name は 'DontDestroyOnLoad' ではない。");

                var path = CameraPathResolver.Resolve(camera);

                Assert.That(path, Does.Not.StartWith(
                    CameraPathResolver.DontDestroyOnLoadPrefix),
                    "Req 9.2: 実 scene.name が 'DontDestroyOnLoad' でない場合、"
                    + "公開 Resolve は DDoL プレフィックスを付与しない。");
                Assert.That(path, Does.EndWith("E2E_EditModeDefaultSceneCam"),
                    "Req 9.1: 基本ヒエラルキーパスは末尾の GameObject 名で終端する。");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void E2E_CameraPathResolver_AdditiveSceneWithSameNameSiblings_PreservesIndexUnderRealScenePrefix()
        {
            // タスク 13.1 / Req 9.3 + 9.4 + 9.5 複合:
            // 実 SceneManager 経由の加算シーン状態下で同名兄弟が成立するヒエラルキーを生成し、
            // 加算シーンプレフィックスと兄弟インデックスの両方が決定的順序で適用されることを観測する。
            var originalActive = SceneManager.GetActiveScene();
            var addedScene = EditorSceneManager.NewScene(
                NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            GameObject parent = null;
            try
            {
                Assume.That(addedScene.IsValid(), Is.True);
                Assume.That(SceneManager.sceneCount, Is.GreaterThanOrEqualTo(2));
                SceneManager.SetActiveScene(addedScene);

                parent = new GameObject("E2E_AdditiveParent");
                var firstGo = new GameObject("E2E_Cam");
                firstGo.transform.SetParent(parent.transform, worldPositionStays: false);
                firstGo.AddComponent<Camera>();

                var secondGo = new GameObject("E2E_Cam");
                secondGo.transform.SetParent(parent.transform, worldPositionStays: false);
                var targetCam = secondGo.AddComponent<Camera>();

                var path = CameraPathResolver.Resolve(targetCam);

                Assert.That(path, Does.EndWith("E2E_AdditiveParent/E2E_Cam[1]"),
                    "Req 9.4 / 9.5: 加算シーン下でも兄弟インデックスは基本パス内部に保持される。"
                    + " 実際の path = '" + path + "'");
                if (!string.IsNullOrEmpty(addedScene.name))
                {
                    var expectedPrefix = addedScene.name
                        + CameraPathResolver.AdditiveSceneSeparator;
                    Assert.That(path, Does.StartWith(expectedPrefix),
                        "Req 9.3 / 9.5: 加算シーンプレフィックスは基本パス全体の最先頭に付与され、"
                        + "兄弟インデックスは基本パス内部に共存する。");
                }
            }
            finally
            {
                if (parent != null)
                {
                    UnityEngine.Object.DestroyImmediate(parent);
                }
                if (originalActive.IsValid() && originalActive != addedScene)
                {
                    SceneManager.SetActiveScene(originalActive);
                }
                if (addedScene.IsValid())
                {
                    EditorSceneManager.CloseScene(addedScene, removeScene: true);
                }
            }
        }
    }
}
