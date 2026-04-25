using System;
using System.Collections.Generic;
using UnityEngine;

namespace Hidano.RuntimeDisplaySelector
{
    /// <summary>
    /// ミラー送出 (同一 <see cref="Camera"/> が 2 以上の論理ディスプレイ番号にアサインされた状態) で
    /// 経由する中間 <see cref="RenderTexture"/> を確保し、<see cref="Camera.targetTexture"/> を
    /// 中間 RT に差し替えると共に参照カウントを管理する (タスク 9.2 / Req 7.1 / 7.2 / 7.6 / D-11)。
    /// </summary>
    /// <remarks>
    /// <para>
    /// 1 つの Camera に対して中間 RT は高々 1 つを保持する (Req 7.1 invariants)。
    /// <see cref="EnsureMirrorTexture"/> の初回呼び出しで指定された Width / Height および
    /// <see cref="RenderTextureFormat.ARGB32"/> (= R8G8B8A8 UNorm 相当、KlakSpout 制約と整合 /
    /// spout-sender-integration Req 8.1) で <see cref="RenderTexture"/> を生成し、
    /// <see cref="Camera.targetTexture"/> を当該 RT に差し替える。差し替え前の値は
    /// <see cref="IntermediateTextureHandle.OriginalTargetTexture"/> に退避され、
    /// 参照カウントが 0 に戻った時点 (タスク 9.6) で復元される。
    /// </para>
    /// <para>
    /// 解像度方針 (R-C / design line 543): 最初にミラー化された論理番号の
    /// <see cref="DisplayInfo.Width"/> / <see cref="DisplayInfo.Height"/> を一意採用し、
    /// 後続の異解像度アサインでもリサイズしない。
    /// </para>
    /// <para>
    /// 本クラスは Unity メインスレッド専用で、ロックを持たない (Req 11.1 / 11.2 ピュア C# 原則)。
    /// Tests アセンブリ (<c>InternalsVisibleTo</c>) からのみ参照可能な internal 型として配置し、
    /// Runtime 公開 API サーフェスには出現しない (Req 11.4 / 12.4)。
    /// </para>
    /// </remarks>
    internal sealed class MirrorIntermediateManager : IDisposable
    {
        private readonly Dictionary<Camera, IntermediateTextureHandle> _handles =
            new Dictionary<Camera, IntermediateTextureHandle>();

        /// <summary>
        /// 指定 Camera に対する中間 RT を確保 (初回時) または既存ハンドルを取得し、参照カウントを 1 増やす。
        /// </summary>
        /// <param name="camera">対象 Camera。<c>null</c> 不可。</param>
        /// <param name="width">
        /// 初回確保時に採用する Width。後続呼び出しでは無視される (R-C / design line 543)。
        /// </param>
        /// <param name="height">
        /// 初回確保時に採用する Height。後続呼び出しでは無視される (R-C / design line 543)。
        /// </param>
        /// <returns>確保された (または既存の) 中間 RT ハンドル。<see cref="IntermediateTextureHandle.RefCount"/> は加算済み。</returns>
        /// <exception cref="ArgumentNullException"><paramref name="camera"/> が <c>null</c> の場合。</exception>
        public IntermediateTextureHandle EnsureMirrorTexture(Camera camera, int width, int height)
        {
            if (ReferenceEquals(camera, null))
            {
                throw new ArgumentNullException(nameof(camera));
            }

            if (_handles.TryGetValue(camera, out var existing))
            {
                existing.IncrementRef();
                return existing;
            }

            var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                useMipMap = false,
                autoGenerateMips = false,
                antiAliasing = 1,
            };
            rt.Create();

            var originalTargetTexture = camera.targetTexture;
            camera.targetTexture = rt;

            var handle = new IntermediateTextureHandle(rt, width, height, originalTargetTexture);
            handle.IncrementRef();
            _handles[camera] = handle;
            return handle;
        }

        /// <summary>
        /// 指定 Camera に対応する中間 RT ハンドルを取得する。
        /// </summary>
        /// <param name="camera">対象 Camera。</param>
        /// <param name="handle">該当ハンドル。存在しない場合は <c>null</c>。</param>
        /// <returns>該当ハンドルが存在する場合 <c>true</c>。</returns>
        public bool TryGetHandle(Camera camera, out IntermediateTextureHandle handle)
        {
            if (ReferenceEquals(camera, null))
            {
                handle = null;
                return false;
            }
            return _handles.TryGetValue(camera, out handle);
        }

        /// <summary>
        /// 全中間 RT を破棄し、各 Camera の <see cref="Camera.targetTexture"/> を退避値に復元する
        /// (Req 7.6 / 11.5 の Dispose 連動)。
        /// </summary>
        /// <remarks>
        /// 解放処理はベストエフォートで実施し、個別の <see cref="UnityEngine.Object.Destroy(UnityEngine.Object)"/> /
        /// <see cref="UnityEngine.Object.DestroyImmediate(UnityEngine.Object)"/> の失敗があっても
        /// 残りの解放処理を継続する。
        /// </remarks>
        public void Dispose()
        {
            foreach (var entry in _handles)
            {
                var camera = entry.Key;
                var handle = entry.Value;
                if (camera != null)
                {
                    camera.targetTexture = handle.OriginalTargetTexture;
                }
                DestroyRenderTextureBestEffort(handle.Rt);
            }
            _handles.Clear();
        }

        private static void DestroyRenderTextureBestEffort(RenderTexture rt)
        {
            if (rt == null)
            {
                return;
            }
            try
            {
                if (Application.isPlaying)
                {
                    UnityEngine.Object.Destroy(rt);
                }
                else
                {
                    UnityEngine.Object.DestroyImmediate(rt);
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"[MirrorIntermediateManager] Failed to destroy intermediate RenderTexture: {ex}");
            }
        }
    }
}
