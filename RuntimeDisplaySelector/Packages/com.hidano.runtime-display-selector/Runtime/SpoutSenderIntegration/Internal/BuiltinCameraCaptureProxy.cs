using UnityEngine;
using UnityEngine.Rendering;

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
    /// 本プロキシは Built-in Render Pipeline 専用の代替経路として、対象 <see cref="Camera"/> に
    /// <see cref="CommandBuffer"/> を <see cref="CameraEvent.AfterImageEffects"/> で attach し、
    /// <c>BuiltinRenderTextureType.CurrentActive</c> の最終描画結果を内部 <see cref="RenderTexture"/> に
    /// blit する。<see cref="Camera.targetTexture"/> は変更しないため、対象 Camera の通常レンダリング
    /// (Display への描画 / GameView 表示) は阻害されない。
    /// </para>
    /// <para>
    /// 取り込み先 <see cref="RenderTexture"/> のフォーマットは <see cref="RenderTextureFormat.ARGB32"/>
    /// (= R8G8B8A8 UNorm 相当、KlakSpout 送信フォーマット制約と整合 / spout-sender-integration Req 8.1)。
    /// 解像度は構築時の <see cref="Camera.pixelWidth"/> / <see cref="Camera.pixelHeight"/> を採用し、
    /// 以降のリサイズは行わない (再アサインで作り直す)。
    /// </para>
    /// <para>
    /// 本クラスは Unity メインスレッド専用。<see cref="Dispose"/> は複数回呼び出しても安全 (idempotent)。
    /// </para>
    /// </remarks>
    internal sealed class BuiltinCameraCaptureProxy
    {
        private const string CommandBufferName = "RuntimeDisplaySelector.BuiltinCameraCapture";
        // AfterEverything は Built-in パイプラインで「Camera が描画した最終結果が render target に
        // 確定している」ことが最も保証される段階。AfterImageEffects は Camera 上に
        // image effect コンポーネントが無い場合に発火しないケースがあるため避ける。
        private const CameraEvent AttachStage = CameraEvent.AfterEverything;

        private Camera _camera;
        private RenderTexture _texture;
        private CommandBuffer _commandBuffer;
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

            _texture = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32)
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

            _commandBuffer = new CommandBuffer { name = CommandBufferName };
            // V-flip during capture: BuiltinRenderTextureType.CurrentActive (D3D backbuffer/screen target は Y-down 慣例) を
            // Unity の RenderTexture (Y-up 慣例) に取り込む際に、scale=(1,-1)/offset=(0,1) でテクスチャ座標を V 反転させる。
            // この一段の反転と KlakSpout の Blitter (Texture モードのシェーダパス) が行う V-flip が打ち消し合い、
            // 受信側 (OBS など) で正立方向に届く (シェーダパスは KlakSpout/Internal/Blit.shader の Vertex で 1-y を行う)。
            _commandBuffer.Blit(
                BuiltinRenderTextureType.CurrentActive,
                _texture,
                new Vector2(1f, -1f),
                new Vector2(0f, 1f));

            camera.AddCommandBuffer(AttachStage, _commandBuffer);
        }

        /// <summary>
        /// CommandBuffer を Camera から detach し、取り込み用 <see cref="RenderTexture"/> を破棄する。
        /// </summary>
        internal void Dispose()
        {
            if (_disposed)
            {
                return;
            }
            _disposed = true;

            if (_camera != null && _commandBuffer != null)
            {
                try
                {
                    _camera.RemoveCommandBuffer(AttachStage, _commandBuffer);
                }
                catch
                {
                    // Camera が破棄済み等で detach 失敗しても以後の RT 破棄は継続する。
                }
            }

            if (_commandBuffer != null)
            {
                _commandBuffer.Release();
                _commandBuffer = null;
            }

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
