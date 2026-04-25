using System;
using System.Collections.Generic;
using Hidano.RuntimeDisplaySelector.Internal;
using UnityEngine;

namespace Hidano.RuntimeDisplaySelector
{
    /// <summary>
    /// <see cref="ISpoutSenderStore"/> の KlakSpout 具象実装 (Adapter + Registry)。
    /// 論理ディスプレイ番号をキーとして <see cref="SpoutSenderSlot"/> を管理し、
    /// Camera / Texture モードの生成・差し替え・解放を行う
    /// (Req 1.1 / 1.3 / 5.1 / 5.5、design.md KlakSpoutSenderStore)。
    /// </summary>
    /// <remarks>
    /// <para>
    /// 本クラスはピュア C# (<see cref="UnityEngine.MonoBehaviour"/> 非継承) であり、
    /// 利用者は <c>new KlakSpoutSenderStore()</c> もしくは
    /// <c>new KlakSpoutSenderStore(<see cref="SenderNamingPolicy"/>)</c> で構築する。
    /// 既定では <see cref="SenderNamingPolicy.Default"/> が用いられる (Req 12.3)。
    /// </para>
    /// <para>
    /// 公開 API のシグネチャに <c>Klak.Spout.*</c> 名前空間の型を一切露出させない (Req 2.1 / 2.4 / 2.6)。
    /// KlakSpout への参照は <see cref="SpoutSenderSlot"/> および
    /// <see cref="KlakSpoutSenderHost"/> (いずれも <c>internal</c>) に閉じ込められる。
    /// </para>
    /// <para>
    /// Unity メインスレッド前提で利用される。本クラスはマルチスレッドからの並行呼び出しを想定しない
    /// (Req 9.4: 排他制御を追加せず、台数増加に対する線形スケールを担保)。
    /// </para>
    /// <para>
    /// 本ファイルはタスク 5.2 で導入した骨格であり、Camera / Texture モードのアサインおよび
    /// 解放処理の本体は後続タスク (6.2 / 7.2 / 8.2) で本クラスに追加される。
    /// 骨格段階では Assign* / Release / ReleaseAll / Contains は <see cref="NotImplementedException"/>
    /// を投げ、<see cref="Dispose"/> 後の呼び出しのみ <see cref="ObjectDisposedException"/> で
    /// 拒否する状態遷移を提供する。
    /// </para>
    /// </remarks>
    public sealed partial class KlakSpoutSenderStore : ISpoutSenderStore, IDisposable
    {
        private readonly SenderNamingPolicy _namingPolicy;
        private readonly Dictionary<int, SpoutSenderSlot> _slots;
        private bool _disposed;

        /// <summary>
        /// 既定 <see cref="SenderNamingPolicy"/> (<see cref="SenderNamingPolicy.Default"/>) を用いて
        /// 本ストアを構築する (Req 12.3)。
        /// entry-point-facade spec の Facade MonoBehaviour が <c>Awake()</c> で呼び出す経路 (D-8) と、
        /// EditMode / PlayMode テストから直接 <c>new</c> する経路の双方を想定する。
        /// </summary>
        public KlakSpoutSenderStore()
            : this(SenderNamingPolicy.Default)
        {
        }

        /// <summary>
        /// 指定された <see cref="SenderNamingPolicy"/> を用いて本ストアを構築する (DI / テスト注入向け)。
        /// </summary>
        /// <param name="namingPolicy">センダー名の解決に用いる不変ポリシー。<c>null</c> 不可。</param>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="namingPolicy"/> が <c>null</c> の場合 (Req 6.5)。
        /// </exception>
        public KlakSpoutSenderStore(SenderNamingPolicy namingPolicy)
        {
            if (namingPolicy == null)
            {
                throw new ArgumentNullException(nameof(namingPolicy));
            }

            _namingPolicy = namingPolicy;
            _slots = new Dictionary<int, SpoutSenderSlot>();
            _disposed = false;
        }

        /// <inheritdoc/>
        /// <remarks>
        /// 処理順序は (1) <paramref name="camera"/> の null チェック (Req 3.5)、
        /// (2) <see cref="Dispose"/> 後ガード (Req 5.5)、(3) 既存スロットの解放 (Req 3.6 / 5.2)、
        /// (4) <see cref="KlakSpoutSenderHost"/> 生成 (Req 3.2 / 3.3 / 5.8)、
        /// (5) <see cref="SpoutSenderSlot.ApplyCamera"/> による Camera モード適用
        /// (Req 3.1、<paramref name="senderName"/> をそのまま <c>spoutName</c> に反映 — Req 6.2 / 6.6)、
        /// (6) 内部レジストリへの登録 (Req 5.1) で固定する。
        /// 同一 <paramref name="displayIndex"/> に対して常に 1 スロットの不変を保つ
        /// (1 GO = 1 SpoutSender 原則, design.md D-5)。失敗時の巻き戻し / fail-fast 経路は
        /// タスク 6.3 で追加される。
        /// </remarks>
        public void AssignCamera(int displayIndex, string senderName, Camera camera)
        {
            if (camera == null)
            {
                throw new ArgumentNullException(nameof(camera));
            }
            EnsureNotDisposed();

            if (_slots.TryGetValue(displayIndex, out var existing))
            {
                existing.Release();
            }

            var host = new KlakSpoutSenderHost(displayIndex);
            var slot = new SpoutSenderSlot(host, displayIndex);
            slot.ApplyCamera(camera, senderName);
            _slots[displayIndex] = slot;
        }

        /// <inheritdoc/>
        public void AssignRenderTexture(int displayIndex, string senderName, RenderTexture texture)
        {
            EnsureNotDisposed();
            // Texture モードの本体実装はタスク 7.2 で追加される (design.md Camera/Texture 生成フロー)。
            throw new NotImplementedException(
                "AssignRenderTexture implementation is deferred to task 7.2 (Texture mode assignment).");
        }

        /// <inheritdoc/>
        public void Release(int displayIndex)
        {
            EnsureNotDisposed();
            // 通常解放および no-op 契約 (Req 5.3 / 5.4) の本体実装はタスク 8.2 で追加される。
            throw new NotImplementedException(
                "Release implementation is deferred to task 8.2 (Release / Dispose lifecycle).");
        }

        /// <inheritdoc/>
        public void ReleaseAll()
        {
            EnsureNotDisposed();
            // 全件解放 (Req 5.5 / 5.6) の本体実装はタスク 8.2 で追加される。
            throw new NotImplementedException(
                "ReleaseAll implementation is deferred to task 8.2 (Release / Dispose lifecycle).");
        }

        /// <inheritdoc/>
        public bool Contains(int displayIndex)
        {
            EnsureNotDisposed();
            // 内部レジストリ参照 (Req 5.1) の本体実装はタスク 6.2 / 7.2 で登録経路と併せて追加される。
            throw new NotImplementedException(
                "Contains implementation is deferred to task 6.2 / 7.2 (slot registration).");
        }

        /// <summary>
        /// 本ストアを破棄する (Req 5.5 / 7.4)。
        /// </summary>
        /// <remarks>
        /// 骨格段階 (タスク 5.2) では <c>_disposed = true</c> への状態遷移のみを行い、
        /// 管理下スロットの全件解放処理はタスク 8.2 で追加される (
        /// 1 件の例外が他スロットの解放を止めない try/catch ベストエフォート, Req 5.6)。
        /// 多重呼び出しは安全 (idempotent) であり、2 回目以降は no-op となる。
        /// </remarks>
        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
        }

        private void EnsureNotDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(KlakSpoutSenderStore));
            }
        }
    }
}
