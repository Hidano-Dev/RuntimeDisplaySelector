using UnityEngine;

namespace Hidano.RuntimeDisplaySelector.Internal
{
    /// <summary>
    /// Built-in Render Pipeline 環境で <see cref="Klak.Spout.SpoutSender"/> の Camera モード相当の
    /// 振る舞い (= Camera の最終描画結果を <see cref="RenderTexture"/> へ取り込む) を提供する内部プロキシ。
    /// </summary>
    /// <remarks>
    /// <para>
    /// KlakSpout の <c>CaptureMethod.Camera</c> は内部的に
    /// <c>UnityEngine.Rendering.CameraCaptureBridge</c> 経由でカメラの最終フレームを取得するが、
    /// <c>CameraCaptureBridge</c> のコールバックを発火させるのは URP / HDRP などの SRP のみで、
    /// Built-in Render Pipeline では一切呼ばれない (KlakSpout README "System Requirements" 節)。
    /// その結果 SpoutSender の内部 buffer は空のまま発信され、OBS にはソース名のみ現れて映像が
    /// 流れない症状になる。
    /// </para>
    /// <para>
    /// 本プロキシは Built-in Render Pipeline 専用の代替経路として、対象 <see cref="Camera"/> の
    /// <see cref="Camera.targetTexture"/> を内部 <see cref="RenderTexture"/> に差し替え、Camera が
    /// 当該 RT に対して直接描画する経路を確立する (mirror 経路と同じ方式)。CommandBuffer 経由の
    /// <c>BuiltinRenderTextureType.CurrentActive</c> 取り込み案も検討したが、scale/offset を伴う
    /// V-flip が当該 source 種別に対しては反映されない Unity 内部仕様により OBS 側で映像が上下反転
    /// する問題が発生したため、確実性を優先して <see cref="Camera.targetTexture"/> 方式を採用する。
    /// </para>
    /// <para>
    /// <b>副作用:</b> 対象 <see cref="Camera"/> は本プロキシ生存中、<see cref="Camera.targetTexture"/>
    /// が内部 RT に張り替えられるため Display (GameView 含む) には描画されなくなる。Mirror 経路と
    /// 一貫した挙動。<see cref="Dispose"/> で元の <c>targetTexture</c> 値に復元する。ただし他のロジック
    /// (例: Mirror Manager) が <see cref="Camera.targetTexture"/> を上書きしていた場合は復元しない
    /// (= 上書き側の責務として尊重する)。
    /// </para>
    /// <para>
    /// 取り込み先 <see cref="RenderTexture"/> のフォーマットは <see cref="RenderTextureFormat.ARGB32"/>
    /// (= R8G8B8A8 UNorm 相当、KlakSpout 送信フォーマット制約と整合 / spout-sender-integration Req 8.1)。
    /// 解像度は構築時の <see cref="Camera.pixelWidth"/> / <see cref="Camera.pixelHeight"/> または
    /// 明示指定値を採用し、以降のリサイズは行わない (再アサインで作り直す)。
    /// </para>
    /// <para>
    /// 本クラスは Unity メインスレッド専用。<see cref="Dispose"/> は複数回呼び出しても安全 (idempotent)。
    /// </para>
    /// </remarks>
    internal sealed class BuiltinCameraCaptureProxy
    {
        private Camera _camera;
        private RenderTexture _texture;
        private RenderTexture _originalTargetTexture;
        private bool _disposed;

        /// <summary>
        /// 取り込み先 <see cref="RenderTexture"/>。<see cref="Klak.Spout.SpoutSender"/> の
        /// Texture モード <c>sourceTexture</c> として渡す。
        /// </summary>
        internal RenderTexture Texture => _texture;

        internal BuiltinCameraCaptureProxy(Camera camera)
            : this(camera, null)
        {
        }

        internal BuiltinCameraCaptureProxy(Camera camera, Vector2Int? broadcastResolution)
        {
            if (camera == null)
            {
                throw new System.ArgumentNullException(nameof(camera));
            }

            _camera = camera;

            int width;
            int height;
            if (broadcastResolution.HasValue
                && broadcastResolution.Value.x > 0
                && broadcastResolution.Value.y > 0)
            {
                width = broadcastResolution.Value.x;
                height = broadcastResolution.Value.y;
            }
            else
            {
                width = camera.pixelWidth > 0 ? camera.pixelWidth : Screen.width;
                height = camera.pixelHeight > 0 ? camera.pixelHeight : Screen.height;
            }
            if (width <= 0)
            {
                width = 1;
            }
            if (height <= 0)
            {
                height = 1;
            }

            _texture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32)
            {
                name = "RuntimeDisplaySelector.BuiltinCameraCapture[" + camera.name + "]",
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                useMipMap = false,
                autoGenerateMips = false,
                antiAliasing = 1,
            };
            _texture.Create();

            // ミラー経路と同じ方式で camera.targetTexture を内部 RT に切替える。
            // Camera の自然な Y-up 描画結果が直接書き込まれるため、KlakSpout 側の V-flip シェーダパスと
            // 組み合わせて OBS 側で正立方向 (上下反転無し) で受信される。
            _originalTargetTexture = camera.targetTexture;
            camera.targetTexture = _texture;
        }

        /// <summary>
        /// 取り込み用 <see cref="RenderTexture"/> を破棄し、Camera の <see cref="Camera.targetTexture"/> を
        /// 構築時の値に復元する。ただし他のロジック (例: Mirror Manager) が
        /// <see cref="Camera.targetTexture"/> を上書きしていた場合は復元せず、上書き側の責務として尊重する。
        /// </summary>
        internal void Dispose()
        {
            if (_disposed)
            {
                return;
            }
            _disposed = true;

            if (_camera != null && _texture != null)
            {
                // 自分の RT が現在の targetTexture のままであれば復元する。
                // 他者 (Mirror Manager 等) が上書き済みなら触れない。
                if (_camera.targetTexture == _texture)
                {
                    _camera.targetTexture = _originalTargetTexture;
                }
            }
            _originalTargetTexture = null;

            if (_texture != null)
            {
                if (Application.isPlaying)
                {
                    Object.Destroy(_texture);
                }
                else
                {
                    Object.DestroyImmediate(_texture);
                }
                _texture = null;
            }

            _camera = null;
        }
    }
}
