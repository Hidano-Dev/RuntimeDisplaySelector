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
        internal void ApplyCamera(Camera camera, string senderName)
        {
            EnsureNotReleased();
            var sender = _host.Sender;
            if (sender == null)
            {
                throw new System.InvalidOperationException(
                    "KlakSpoutSenderHost.Sender is null; the internal management GameObject may have been destroyed.");
            }
            sender.captureMethod = CaptureMethod.Camera;
            sender.sourceCamera = camera;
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
