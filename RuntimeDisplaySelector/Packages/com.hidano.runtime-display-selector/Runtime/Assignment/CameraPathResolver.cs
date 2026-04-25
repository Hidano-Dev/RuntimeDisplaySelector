using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Hidano.RuntimeDisplaySelector
{
    /// <summary>
    /// <see cref="Camera"/> から <c>AssignmentRecord.CameraPath</c> 文字列を決定的に生成する内部ユーティリティ。
    /// </summary>
    /// <remarks>
    /// <para>
    /// CameraPath 生成は以下の 4 規則 (Req 9.1〜9.4) で構成される:
    /// </para>
    /// <list type="number">
    ///   <item>
    ///     <term>規則 (1) 基本ヒエラルキーパス生成 (Req 9.1)</term>
    ///     <description>
    ///     対象 Camera の <see cref="Transform"/> を親方向に遡り、各レベルの
    ///     <see cref="GameObject.name"/> をシーンルートから <c>/</c> 区切りで連結する。
    ///     </description>
    ///   </item>
    ///   <item>
    ///     <term>規則 (2) DontDestroyOnLoad プレフィックス (Req 9.2)</term>
    ///     <description>
    ///     対象 Camera が属するシーン名が <c>"DontDestroyOnLoad"</c> のとき、結果文字列の
    ///     最先頭に <c>[DontDestroyOnLoad]/</c> を付与する。
    ///     </description>
    ///   </item>
    ///   <item>
    ///     <term>規則 (3) 加算シーン名プレフィックス (Req 9.3)</term>
    ///     <description>
    ///     <see cref="SceneManager.sceneCount"/> が 2 以上で、かつ対象 Camera のシーンが
    ///     DontDestroyOnLoad 以外のとき、基本パスの直前 (DDoL プレフィックスが付く場合は
    ///     その内側) に <c>{sceneName}::</c> を付与する。Camera が属するシーンは 1 つに限られる
    ///     ため規則 (2) と (3) は実運用上排他だが、合成順序は規則 (2) → 規則 (3) → 基本パスで固定する。
    ///     </description>
    ///   </item>
    ///   <item>
    ///     <term>規則 (4) 同名兄弟インデックス (Req 9.4)</term>
    ///     <description>
    ///     <see cref="Transform.parent"/> が非 <c>null</c> の各レベルで、親直下の同名兄弟を
    ///     <see cref="Transform.childCount"/> 走査で抽出し、2 つ以上存在する場合は
    ///     当該 GameObject の名前に <c>name[idx]</c> 形式の 0 始まりインデックスを付与する。
    ///     シーンルートレベル (parent が <c>null</c>) ではインデックスを付与しない (要件が
    ///     「同一親 Transform の下に」と限定するため)。インデックスは基本パス内部に組み込まれ、
    ///     規則 (2) (3) のプレフィックスは合成後の文字列の外側に置かれる。
    ///     </description>
    ///   </item>
    /// </list>
    /// <para>
    /// 規則の決定的適用順序 (Req 9.5): 規則 (1) 基本パス生成 → 規則 (4) 兄弟インデックス
    /// (基本パス構築の各レベルで同時に適用) → 規則 (3) 加算シーン名プレフィックス →
    /// 規則 (2) DontDestroyOnLoad プレフィックス。最終的な文字列構造は
    /// <c>[DontDestroyOnLoad]/{sceneName}::{root}[idx]/.../{leaf}[idx]</c> となる
    /// (規則 (2) (3) は実運用上排他、規則 (4) は当該レベルに同名兄弟がない場合は省略)。
    /// この順序は永続化 JSON を手編集する場合にも再現可能である (Req 9.6)。
    /// </para>
    /// <para>
    /// 注意 (Req 9.7): 動的に生成された Camera または祖先 GameObject が実行時に増減する環境では、
    /// 規則 (4) の兄弟インデックスは同じ Camera 参照に対しても変動し得る。永続化された
    /// <c>CameraPath</c> 値と実行時 CameraPath が乖離する可能性があるため、永続化を併用する場合は
    /// 兄弟インデックスが安定する命名規約 (同名兄弟を作らない、または起動時固定の Hierarchy を保つ)
    /// を運用側で保証することが望ましい。
    /// </para>
    /// <para>
    /// 本クラスは internal 静的 API として公開される。呼び出し側 (主に
    /// <see cref="DisplayAssigner"/>) は事前に null / Destroyed 検証を済ませている前提だが、
    /// 防御的に <see cref="ArgumentNullException"/> および <see cref="ArgumentException"/>
    /// を投げる。
    /// </para>
    /// <para>
    /// EditMode ユニットテストでは Camera を実際に <c>DontDestroyOnLoad</c> シーンへ移動できないため
    /// (本来 <c>Object.DontDestroyOnLoad</c> は PlayMode 専用)、テスト用 internal オーバーロード
    /// <see cref="ResolveWithSceneName(Camera, string)"/> および
    /// <see cref="ResolveWithSceneInfo(Camera, string, int)"/> でシーン名 / シーン数を直接渡して
    /// プレフィックス付与挙動を検証可能とする。公開 API <see cref="Resolve(Camera)"/> は実行時に
    /// <c>camera.gameObject.scene.name</c> および <see cref="SceneManager.sceneCount"/> を参照する。
    /// </para>
    /// </remarks>
    internal static class CameraPathResolver
    {
        /// <summary>
        /// DontDestroyOnLoad シーン判定に用いるシーン名 (Unity 既定値、Req 9.2)。
        /// </summary>
        internal const string DontDestroyOnLoadSceneName = "DontDestroyOnLoad";

        /// <summary>
        /// DontDestroyOnLoad シーン上 Camera のパス先頭に付与するプレフィックス (Req 9.2)。
        /// </summary>
        internal const string DontDestroyOnLoadPrefix = "[DontDestroyOnLoad]/";

        /// <summary>
        /// 加算シーン名プレフィックスとパス本体を区切るセパレータ (Req 9.3)。
        /// </summary>
        internal const string AdditiveSceneSeparator = "::";

        /// <summary>
        /// 指定 Camera から CameraPath を生成する。クラスのコメントに記載した規則 (1)〜(4)
        /// (基本パス / DDoL プレフィックス / 加算シーン名プレフィックス / 同名兄弟インデックス) を
        /// Req 9.5 で定めた決定的順序で適用し、<c>AssignmentRecord.CameraPath</c> として利用可能な
        /// 文字列 (Req 9.8) を返す。
        /// </summary>
        /// <param name="camera">対象 Camera。<c>null</c> 不可、Destroyed 不可。</param>
        /// <returns>
        /// 生成された CameraPath。シーンルートから対象 Camera までの
        /// <see cref="GameObject.name"/> を <c>/</c> で連結した基本パスに、必要に応じて
        /// 同名兄弟インデックス・加算シーン名プレフィックス・DontDestroyOnLoad プレフィックスが
        /// 付与された非空文字列。
        /// </returns>
        /// <exception cref="ArgumentNullException"><paramref name="camera"/> が <c>null</c> の場合。</exception>
        /// <exception cref="ArgumentException">
        /// <paramref name="camera"/> が Unity の <c>==</c> 演算子で fake-null と判定される
        /// Destroyed 状態の場合。<see cref="ArgumentNullException"/> とは区別される。
        /// </exception>
        internal static string Resolve(Camera camera)
        {
            ValidateCamera(camera);
            var sceneName = camera.gameObject.scene.name;
            var sceneCount = SceneManager.sceneCount;
            return BuildPath(camera, sceneName, sceneCount);
        }

        /// <summary>
        /// テスト用オーバーロード: シーン名を引数として受け取り、
        /// PlayMode 依存なしに DontDestroyOnLoad プレフィックス付与挙動を検証可能とする。
        /// 加算シーン状態を伴わない (sceneCount == 1) ケースとして扱うため、
        /// <c>{sceneName}::</c> プレフィックスは付与されない。加算シーンの挙動も合わせて
        /// 検証したい場合は <see cref="ResolveWithSceneInfo(Camera, string, int)"/> を利用する。
        /// </summary>
        /// <param name="camera">対象 Camera。<c>null</c> 不可、Destroyed 不可。</param>
        /// <param name="sceneName">
        /// 当該 Camera が属するシーンの名前。<c>"DontDestroyOnLoad"</c> のときプレフィックスを付与する。
        /// <c>null</c> または空文字はプレフィックス付与の対象外として扱う。
        /// </param>
        /// <returns>プレフィックス適用後の CameraPath。</returns>
        /// <exception cref="ArgumentNullException"><paramref name="camera"/> が <c>null</c> の場合。</exception>
        /// <exception cref="ArgumentException">
        /// <paramref name="camera"/> が Destroyed 状態 (fake-null) の場合。
        /// </exception>
        internal static string ResolveWithSceneName(Camera camera, string sceneName)
        {
            ValidateCamera(camera);
            return BuildPath(camera, sceneName, sceneCount: 1);
        }

        /// <summary>
        /// テスト用オーバーロード: シーン名と <see cref="SceneManager.sceneCount"/> 相当の値を
        /// 引数として受け取り、加算シーン状態を含む全プレフィックス付与挙動を PlayMode 非依存で検証する。
        /// </summary>
        /// <param name="camera">対象 Camera。<c>null</c> 不可、Destroyed 不可。</param>
        /// <param name="sceneName">
        /// 当該 Camera が属するシーンの名前。<c>"DontDestroyOnLoad"</c> のときは DDoL プレフィックスを付与する。
        /// それ以外の非空文字列で <paramref name="sceneCount"/> が 2 以上のときに加算シーンプレフィックス
        /// <c>{sceneName}::</c> を付与する (Req 9.3)。
        /// </param>
        /// <param name="sceneCount">
        /// <see cref="SceneManager.sceneCount"/> に相当するロード済みシーン数。
        /// 2 以上のときに加算シーン状態と判定する。
        /// </param>
        /// <returns>プレフィックス適用後の CameraPath。</returns>
        /// <exception cref="ArgumentNullException"><paramref name="camera"/> が <c>null</c> の場合。</exception>
        /// <exception cref="ArgumentException">
        /// <paramref name="camera"/> が Destroyed 状態 (fake-null) の場合。
        /// </exception>
        internal static string ResolveWithSceneInfo(Camera camera, string sceneName, int sceneCount)
        {
            ValidateCamera(camera);
            return BuildPath(camera, sceneName, sceneCount);
        }

        private static string BuildPath(Camera camera, string sceneName, int sceneCount)
        {
            var basePath = BuildHierarchyPath(camera);
            var result = basePath;

            // (3) 加算シーン名プレフィックス: sceneCount > 1 かつ DDoL 以外のシーン (Req 9.3)。
            //     DDoL シーンでは付与しない。基本パスの直前 (DDoL プレフィックス適用後は
            //     その内側) に置く。
            if (sceneCount > 1
                && !string.IsNullOrEmpty(sceneName)
                && sceneName != DontDestroyOnLoadSceneName)
            {
                result = sceneName + AdditiveSceneSeparator + result;
            }

            // (2) DontDestroyOnLoad プレフィックス: シーン名が "DontDestroyOnLoad" のときに
            //     最先頭に付与する (Req 9.2)。加算シーンプレフィックスとは排他的だが、
            //     合成順序としては DDoL → 加算シーン → 基本パスとなる (Req 9.5)。
            if (sceneName == DontDestroyOnLoadSceneName)
            {
                result = DontDestroyOnLoadPrefix + result;
            }

            return result;
        }

        private static string BuildHierarchyPath(Camera camera)
        {
            var names = new List<string>();
            var current = camera.transform;
            while (current != null)
            {
                names.Add(BuildIndexedName(current));
                current = current.parent;
            }

            names.Reverse();
            return string.Join("/", names);
        }

        /// <summary>
        /// 指定 <see cref="Transform"/> の <see cref="GameObject.name"/> に、必要に応じて
        /// 同名兄弟インデックス <c>[idx]</c> を付与した識別名を返す (Req 9.4)。
        /// </summary>
        /// <remarks>
        /// 親 Transform 直下の同名兄弟を <see cref="Transform.childCount"/> 走査で数え、
        /// 2 つ以上ある場合のみ 0 始まりの登場順インデックスを付与する。
        /// シーンルート (<see cref="Transform.parent"/> が <c>null</c>) ではインデックスを付与しない。
        /// </remarks>
        private static string BuildIndexedName(Transform target)
        {
            var name = target.gameObject.name;
            var parent = target.parent;
            if (parent == null)
            {
                return name;
            }

            var sameNameCount = 0;
            var indexAmongSameName = -1;
            var childCount = parent.childCount;
            for (var i = 0; i < childCount; i++)
            {
                var sibling = parent.GetChild(i);
                if (sibling.gameObject.name != name)
                {
                    continue;
                }

                if (sibling == target)
                {
                    indexAmongSameName = sameNameCount;
                }

                sameNameCount++;
            }

            if (sameNameCount > 1)
            {
                return name + "[" + indexAmongSameName + "]";
            }

            return name;
        }

        private static void ValidateCamera(Camera camera)
        {
            if (ReferenceEquals(camera, null))
            {
                throw new ArgumentNullException(nameof(camera));
            }

            if (camera == null)
            {
                throw new ArgumentException(
                    "Camera is destroyed and cannot be resolved into a CameraPath.",
                    nameof(camera));
            }
        }
    }
}
