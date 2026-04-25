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
    /// ViewportRect (<see cref="Camera.rect"/>) との関係 (タスク 9.7 / Req 4.7 / Req 7.7 / D-11):
    /// 本マネージャは <see cref="Camera.targetTexture"/> を中間 RT に差し替えるのみで、
    /// 中間 RT への描画は Camera 1 回ぶんに集約される。そのため <see cref="Camera.rect"/> は
    /// 中間 RT への描画に 1 回のみ適用され、ミラー先論理番号ごとに異なる Rect を意味あるように
    /// 同時適用することはできない (= ミラー送出と画面分割の併用は成立しない)。
    /// 利用者からは Camera 入力 API への呼び出し順で「最後に適用された値」が
    /// <see cref="Camera.rect"/> に残るように観測される (詳細な利用者向け契約は
    /// <see cref="DisplayAssigner.AssignCamera"/> および
    /// <see cref="DisplayAssigner.SetViewportRect"/> の XML ドキュメントコメント参照)。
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

#if UNITY_EDITOR
            // タスク 9.4 / Req 7.3 / D-11 (warning gate):
            // Editor (Play Mode 相当の Editor 実行下) でミラー送出が初回検知された時点で
            // Debug.LogWarning を 1 回発火する。発火点を「中間 RT の新規確保時 (= 上記 else 経路)」
            // に限定することで、以下の不変条件を自然に満たす:
            //   - 1 Camera につき 1 回 (新規 RT 確保は 1 Camera あたり 1 回しか発生しない)
            //   - 3 つ目以降の追加ミラーアサインでは重複しない (既存ハンドルの RefCount 加算経路は
            //     上の TryGetValue early-return で本ブロックに到達しない)
            //   - 同一 Camera の Unassign で RefCount=0 → 再ミラーが発生した場合は再度 1 回出る
            //     (これは「新たなミラー検知」として意図された挙動)
            // Standalone ビルドでは #if UNITY_EDITOR によりコード自体がコンパイルから除外され、
            // 警告は出ない (Req 7.3 後段「Standalone ビルドでは警告を出さない」)。
            // ランタイム条件として Application.isEditor / isPlaying を併用する案 (design line 492) は、
            // EditMode テスト (本 spec の検証経路) で isPlaying=false により警告が観測不能になり
            // タスク 9.4 のテスト前提と矛盾するため、本実装ではコンパイル時ガード (#if UNITY_EDITOR) のみで
            // Standalone 除外を保証する方針とする (Tests asmdef は includePlatforms: Editor のみで
            // 常に UNITY_EDITOR が定義されるため、テスト経路でも警告が観測できる)。
            Debug.LogWarning(
                "[RuntimeDisplaySelector] ミラー送出検知のため中間 RenderTexture を生成しました。" +
                "同一 Camera が複数の論理ディスプレイ番号にアサインされたため、" +
                "Camera.targetTexture を中間 RT に切替え、各論理番号は Texture モードで送出します。" +
                $" (Camera: '{camera.name}', Width: {width}, Height: {height})");
#endif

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
        /// 指定 Camera のミラー送出が 1 つ解除された旨を通知し、参照カウントを 1 減らす
        /// (タスク 9.6 / Req 7.6)。減算後 <see cref="IntermediateTextureHandle.RefCount"/> が
        /// 0 に到達した場合、中間 <see cref="RenderTexture"/> を破棄し
        /// <see cref="Camera.targetTexture"/> を <see cref="IntermediateTextureHandle.OriginalTargetTexture"/>
        /// に復元したうえで内部辞書からハンドルを除外する。
        /// </summary>
        /// <remarks>
        /// <para>
        /// 該当 Camera にミラーハンドルが登録されていない場合は no-op で <c>false</c> を返す
        /// (Camera モード単独アサインの解除など、ミラー状態でない経路で安全に呼べる)。
        /// </para>
        /// <para>
        /// RT の破棄は <see cref="UnityEngine.Application.isPlaying"/> に応じて
        /// <see cref="UnityEngine.Object.Destroy(UnityEngine.Object)"/> または
        /// <see cref="UnityEngine.Object.DestroyImmediate(UnityEngine.Object)"/> を選択する
        /// (タスク 9.6 / design line 494)。Camera が既に Destroyed 状態 (Unity の <c>==</c> で
        /// fake-null 判定) の場合は <see cref="Camera.targetTexture"/> 復元をスキップし、
        /// RT 破棄のみ実施する。
        /// </para>
        /// </remarks>
        /// <param name="camera">対象 Camera。<c>null</c> の場合は no-op で <c>false</c> を返す。</param>
        /// <returns>参照カウントが 0 に到達して中間 RT を破棄した場合 <c>true</c>、それ以外は <c>false</c>。</returns>
        public bool OnCameraUnassigned(Camera camera)
        {
            if (ReferenceEquals(camera, null))
            {
                return false;
            }

            if (!_handles.TryGetValue(camera, out var handle))
            {
                return false;
            }

            var reachedZero = handle.DecrementRef();
            if (!reachedZero)
            {
                return false;
            }

            if (camera != null)
            {
                camera.targetTexture = handle.OriginalTargetTexture;
            }
            DestroyRenderTextureBestEffort(handle.Rt);
            _handles.Remove(camera);
            return true;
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
