using Klak.Spout;
using UnityEngine;

namespace Hidano.RuntimeDisplaySelector.Internal
{
    /// <summary>
    /// 1 論理ディスプレイ番号 = 1 GameObject + 1 <see cref="Klak.Spout.SpoutSender"/> のペアを
    /// カプセル化するスロット (Req 3.1 / 3.4 / 4.1 / 4.3 / 5.3 / 5.7、design.md SpoutSenderSlot)。
    /// </summary>
    /// <remarks>
    /// <para>
    /// <c>Klak.Spout</c> 名前空間への <c>using</c> は本ファイル (および
    /// <see cref="KlakSpoutSenderHost"/>) に閉じ込め、公開型への型漏出を発生させない (Req 2.2)。
    /// </para>
    /// <para>
    /// 入力 <see cref="UnityEngine.Camera"/> の <c>allowHDR</c> / <c>targetTexture</c> /
    /// <c>cameraType</c> / <c>rect</c> 等のプロパティはラッパー層で書き換えない (Req 8.4)。
    /// CPU 読み戻しや追加ブリットも行わず、KlakSpout 標準の GPU 送信経路に委譲する
    /// (Req 9.1 / 9.2)。
    /// </para>
    /// <para>
    /// <see cref="Release"/> 呼び出し後の <see cref="ApplyCamera"/> /
    /// <see cref="ApplyTexture"/> 再利用は <see cref="System.ObjectDisposedException"/> で
    /// 拒否する (再利用不可、design.md SpoutSenderSlot)。<see cref="Release"/> 自体は
    /// 複数回呼び出しても安全 (idempotent) である。
    /// </para>
    /// </remarks>
    internal sealed partial class SpoutSenderSlot
    {
        private readonly KlakSpoutSenderHost _host;
        private readonly int _displayIndex;
        private SpoutSenderMode _mode;
        private bool _released;
        private BuiltinCameraCaptureProxy _builtinProxy;

        /// <summary>
        /// スロットを初期化する。<see cref="ApplyCamera"/> / <see cref="ApplyTexture"/> 呼び出し前は
        /// <see cref="SpoutSenderMode.None"/> 状態となる。
        /// </summary>
        /// <param name="host">本スロットが管理する内部管理 GameObject ラッパー。</param>
        /// <param name="displayIndex">対応する論理ディスプレイ番号 (診断・トレース用)。</param>
        internal SpoutSenderSlot(KlakSpoutSenderHost host, int displayIndex)
        {
            if (host == null)
            {
                throw new System.ArgumentNullException(nameof(host));
            }
            _host = host;
            _displayIndex = displayIndex;
            _mode = SpoutSenderMode.None;
            _released = false;
        }

        internal SpoutSenderMode Mode => _mode;

        internal int DisplayIndex => _displayIndex;

        /// <summary>
        /// 内部管理 GameObject (本スロットが保有する <see cref="KlakSpoutSenderHost"/> 配下) が
        /// 現存するかを Unity の fake-null 判定で返す (Req 5.9 手動削除検出の主観測点)。
        /// 解放済み (<see cref="Release"/> 後) または初期化前は <c>false</c> を返す。
        /// </summary>
        internal bool IsHostAlive => !_released && _host != null && _host.IsAlive;

        /// <summary>
        /// Camera モードを適用する。<see cref="Klak.Spout.SpoutSender.captureMethod"/> を
        /// <see cref="Klak.Spout.CaptureMethod.Camera"/>、<c>sourceCamera</c> を引数 Camera、
        /// <c>spoutName</c> を引数 senderName に設定する (Req 3.1)。
        /// </summary>
        /// <remarks>
        /// SRP (URP / HDRP) が有効な場合は KlakSpout の <c>CameraCaptureBridge</c> 経由で
        /// 通常通り Camera モードを使用する。
        /// Built-in Render Pipeline 環境では <c>CameraCaptureBridge</c> のコールバックが発火しないため、
        /// 内部的に <see cref="BuiltinCameraCaptureProxy"/> で <see cref="UnityEngine.Rendering.CommandBuffer"/>
        /// による camera 出力取り込みを行い、SpoutSender 側は Texture モードで当該取り込み RT を送信する
        /// (公開 API の見た目は変えず、結果として OBS に映像が届く)。
        /// </remarks>
        internal void ApplyCamera(Camera camera, string senderName)
        {
            ApplyCamera(camera, senderName, null);
        }

        /// <summary>
        /// <see cref="ApplyCamera(Camera, string)"/> の解像度上書き対応版。
        /// <paramref name="broadcastResolution"/> が値あり (各成分 &gt; 0) のとき、Built-in 経路では
        /// その解像度で内部取り込み RT を確保する。SRP 経路では本値は無視される (KlakSpout 内部 buffer の
        /// 自動サイズ決定に従う)。
        /// </summary>
        internal void ApplyCamera(Camera camera, string senderName, Vector2Int? broadcastResolution)
        {
            EnsureNotReleased();
            var sender = _host.Sender;
            if (sender == null)
            {
                throw new System.InvalidOperationException(
                    "KlakSpoutSenderHost.Sender is null; the internal management GameObject may have been destroyed.");
            }

            // SRP (URP / HDRP) 有効時は KlakSpout 標準経路をそのまま利用する。
            // (broadcastResolution は KlakSpout 側 buffer の自動サイズ決定に委ねるため、本経路では無視)
            if (UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline != null)
            {
                if (_builtinProxy != null)
                {
                    _builtinProxy.Dispose();
                    _builtinProxy = null;
                }
                sender.captureMethod = CaptureMethod.Camera;
                sender.sourceCamera = camera;
                sender.spoutName = senderName;
                _mode = SpoutSenderMode.Camera;
                return;
            }

            // Built-in Render Pipeline フォールバック経路:
            // CommandBuffer で camera 出力を内部 RT に取り込み、SpoutSender は Texture モードで送る。
            // broadcastResolution が指定されていればその解像度で取り込み RT を確保する。
            if (_builtinProxy != null)
            {
                _builtinProxy.Dispose();
                _builtinProxy = null;
            }
            _builtinProxy = new BuiltinCameraCaptureProxy(camera, broadcastResolution);
            sender.captureMethod = CaptureMethod.Texture;
            sender.sourceCamera = null;
            sender.sourceTexture = _builtinProxy.Texture;
            sender.spoutName = senderName;
            _mode = SpoutSenderMode.Camera;
        }

        /// <summary>
        /// Texture モードを適用する。<see cref="Klak.Spout.SpoutSender.captureMethod"/> を
        /// <see cref="Klak.Spout.CaptureMethod.Texture"/>、<c>sourceTexture</c> を引数
        /// RenderTexture、<c>spoutName</c> を引数 senderName に設定する (Req 4.1)。
        /// </summary>
        internal void ApplyTexture(RenderTexture renderTexture, string senderName)
        {
            EnsureNotReleased();
            var sender = _host.Sender;
            if (sender == null)
            {
                throw new System.InvalidOperationException(
                    "KlakSpoutSenderHost.Sender is null; the internal management GameObject may have been destroyed.");
            }
            // 直前に Built-in フォールバックの Camera モードを使っていた場合は内部 proxy を解放する。
            if (_builtinProxy != null)
            {
                _builtinProxy.Dispose();
                _builtinProxy = null;
            }
            sender.captureMethod = CaptureMethod.Texture;
            sender.sourceTexture = renderTexture;
            sender.spoutName = senderName;
            _mode = SpoutSenderMode.Texture;
        }

        /// <summary>
        /// 関連リソース (内部管理 GameObject + <see cref="Klak.Spout.SpoutSender"/>) を解放する
        /// (Req 5.3 / 5.7)。複数回呼び出しても安全 (idempotent)。
        /// </summary>
        internal void Release()
        {
            if (_released)
            {
                return;
            }
            _released = true;
            if (_builtinProxy != null)
            {
                _builtinProxy.Dispose();
                _builtinProxy = null;
            }
            _host.DestroyHost();
        }

        private void EnsureNotReleased()
        {
            if (_released)
            {
                throw new System.ObjectDisposedException(
                    nameof(SpoutSenderSlot),
                    "Cannot reuse a released SpoutSenderSlot (Req 5.3 / 5.7).");
            }
        }
    }

    /// <summary>
    /// <see cref="SpoutSenderSlot"/> が直近で適用したモード。
    /// </summary>
    internal enum SpoutSenderMode
    {
        None = 0,
        Camera = 1,
        Texture = 2,
    }
}
