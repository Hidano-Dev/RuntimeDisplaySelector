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
    /// 本タスク (3.1) では基本ヒエラルキーパス生成のみを実装する: 対象 Camera の
    /// <see cref="Transform"/> を親方向に遡り、各レベルの <see cref="GameObject.name"/> を
    /// シーンルートから <c>/</c> 区切りで連結した文字列を返す (Req 9.1)。
    /// DontDestroyOnLoad プレフィックス (Req 9.2) / 加算シーン名プレフィックス (Req 9.3) /
    /// 同名兄弟インデックス (Req 9.4) は後続タスク (3.2〜3.4) で順次追加される。
    /// </para>
    /// <para>
    /// 本クラスは internal 静的 API として公開される。呼び出し側 (主に
    /// <see cref="DisplayAssigner"/>) は事前に null / Destroyed 検証を済ませている前提だが、
    /// 防御的に <see cref="ArgumentNullException"/> および <see cref="ArgumentException"/>
    /// を投げる (Req 9.5 / 9.6)。
    /// </para>
    /// </remarks>
    internal static class CameraPathResolver
    {
        /// <summary>
        /// 指定 Camera から基本ヒエラルキーパス (シーンルートから <c>/</c> 区切り連結) を生成する。
        /// </summary>
        /// <param name="camera">対象 Camera。<c>null</c> 不可、Destroyed 不可。</param>
        /// <returns>シーンルートから対象 Camera までの <see cref="GameObject.name"/> を <c>/</c> で連結した非空文字列。</returns>
        /// <exception cref="ArgumentNullException"><paramref name="camera"/> が <c>null</c> の場合。</exception>
        /// <exception cref="ArgumentException">
        /// <paramref name="camera"/> が Unity の <c>==</c> 演算子で fake-null と判定される
        /// Destroyed 状態の場合 (本タスクでは <see cref="ArgumentException"/> として通知し、
        /// <see cref="ArgumentNullException"/> とは区別する)。
        /// </exception>
        internal static string Resolve(Camera camera)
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
    }
}
