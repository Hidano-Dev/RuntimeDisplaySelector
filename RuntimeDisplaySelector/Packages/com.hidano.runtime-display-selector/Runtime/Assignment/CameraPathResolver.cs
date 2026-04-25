using System;
using System.Collections.Generic;
using UnityEngine;

namespace Hidano.RuntimeDisplaySelector
{
    /// <summary>
    /// <see cref="Camera"/> から <c>AssignmentRecord.CameraPath</c> 文字列を決定的に生成する内部ユーティリティ。
    /// </summary>
    /// <remarks>
    /// <para>
    /// 本タスク段階では以下の規則を実装する:
    /// (1) 基本ヒエラルキーパス生成 — 対象 Camera の <see cref="Transform"/> を親方向に遡り、
    ///     各レベルの <see cref="GameObject.name"/> をシーンルートから <c>/</c> 区切りで連結する (Req 9.1)。
    /// (2) DontDestroyOnLoad プレフィックス — 対象 Camera が属するシーン名が
    ///     <c>"DontDestroyOnLoad"</c> のとき、基本パスの先頭に <c>[DontDestroyOnLoad]/</c> を付与する (Req 9.2)。
    /// 加算シーン名プレフィックス (Req 9.3) / 同名兄弟インデックス (Req 9.4) は後続タスク (3.3 / 3.4) で
    /// 順次追加され、最終的に Req 9.5 が定める固定順序で合成される。
    /// </para>
    /// <para>
    /// 本クラスは internal 静的 API として公開される。呼び出し側 (主に
    /// <see cref="DisplayAssigner"/>) は事前に null / Destroyed 検証を済ませている前提だが、
    /// 防御的に <see cref="ArgumentNullException"/> および <see cref="ArgumentException"/>
    /// を投げる (Req 9.5 / 9.6)。
    /// </para>
    /// <para>
    /// EditMode ユニットテストでは Camera を実際に <c>DontDestroyOnLoad</c> シーンへ移動できないため
    /// (本来 <c>Object.DontDestroyOnLoad</c> は PlayMode 専用)、テスト用 internal オーバーロード
    /// <see cref="ResolveWithSceneName(Camera, string)"/> でシーン名を直接渡してプレフィックス付与挙動を
    /// 検証可能とする。公開 API <see cref="Resolve(Camera)"/> は実行時に
    /// <c>camera.gameObject.scene.name</c> を参照する。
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
        /// 指定 Camera から CameraPath を生成する。Camera が属するシーン名が
        /// <c>"DontDestroyOnLoad"</c> のときは先頭に <c>[DontDestroyOnLoad]/</c> を付与する。
        /// </summary>
        /// <param name="camera">対象 Camera。<c>null</c> 不可、Destroyed 不可。</param>
        /// <returns>シーンルートから対象 Camera までの <see cref="GameObject.name"/> を <c>/</c> で連結した非空文字列。</returns>
        /// <exception cref="ArgumentNullException"><paramref name="camera"/> が <c>null</c> の場合。</exception>
        /// <exception cref="ArgumentException">
        /// <paramref name="camera"/> が Unity の <c>==</c> 演算子で fake-null と判定される
        /// Destroyed 状態の場合。<see cref="ArgumentNullException"/> とは区別される。
        /// </exception>
        internal static string Resolve(Camera camera)
        {
            ValidateCamera(camera);
            var sceneName = camera.gameObject.scene.name;
            return BuildPath(camera, sceneName);
        }

        /// <summary>
        /// テスト用オーバーロード: シーン名を引数として受け取り、
        /// PlayMode 依存なしに DontDestroyOnLoad プレフィックス付与挙動を検証可能とする。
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
            return BuildPath(camera, sceneName);
        }

        private static string BuildPath(Camera camera, string sceneName)
        {
            var basePath = BuildHierarchyPath(camera);
            if (sceneName == DontDestroyOnLoadSceneName)
            {
                return DontDestroyOnLoadPrefix + basePath;
            }
            return basePath;
        }

        private static string BuildHierarchyPath(Camera camera)
        {
            var names = new List<string>();
            var current = camera.transform;
            while (current != null)
            {
                names.Add(current.gameObject.name);
                current = current.parent;
            }

            names.Reverse();
            return string.Join("/", names);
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
