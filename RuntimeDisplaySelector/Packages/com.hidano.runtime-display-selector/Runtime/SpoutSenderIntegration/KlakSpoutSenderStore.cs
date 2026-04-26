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
    /// すべての公開メソッド (<see cref="AssignCamera"/> / <see cref="AssignRenderTexture"/> /
    /// <see cref="Release"/> / <see cref="ReleaseAll"/> / <see cref="Contains"/> /
    /// <see cref="Dispose"/>) は Unity メインスレッドからのみ呼び出すこと。Editor Play Mode と
    /// Standalone Windows ビルド (x86 / x64, Direct3D 11 / 12) で同一に振る舞う (Req 7.1 / 7.2)。
    /// Editor Play Mode 終了時 / Standalone 終了時の挙動同一性は <c>samples-and-docs</c> spec の
    /// 手動チェックリスト (R-E) と PlayMode テストで担保される。
    /// </para>
    /// <para>
    /// <b>送信フォーマット (Req 8.1 / 8.2)</b>:
    /// 送信フォーマットは KlakSpout 仕様により <b>R8G8B8A8 UNorm 固定</b> である。
    /// HDR / 10bit 以上 / 別 DXGI フォーマット (例: R16G16B16A16_FLOAT) への差し替えは本ラッパー層で
    /// 行わない。入力 <see cref="UnityEngine.RenderTexture"/> のフォーマット変換も本ラッパー層では
    /// 行わず、KlakSpout 側の挙動 (フォーマット不一致時の送出可否) をそのまま委譲する (Req 8.5)。
    /// </para>
    /// <para>
    /// <b>アルファ透過 (Req 8.3)</b>:
    /// アルファチャンネル付きで送出したい場合は、<see cref="AssignRenderTexture"/> による Texture モード
    /// 送信と URP の Alpha Output 設定を組み合わせる構成を推奨する。Camera モード送信は URP の
    /// レンダリング結果に依存するため、アルファ透過の保持は URP 側設定 (Post Processing /
    /// UniversalRenderPipelineAsset の Alpha Output) で担保する必要がある。
    /// </para>
    /// <para>
    /// <b>入力 Camera への副作用 (Req 8.4)</b>:
    /// <see cref="AssignCamera"/> は入力 <see cref="UnityEngine.Camera"/> の
    /// <c>allowHDR</c> / <c>targetTexture</c> / <c>cameraType</c> / <c>rect</c> 等のプロパティを
    /// 副作用として書き換えない。Spout 送信は KlakSpout 側で <c>SpoutSender</c> コンポーネントを
    /// 内部管理 GameObject に attach し、対象 Camera を参照のみで保持する形で実現される。
    /// 利用側 Camera の構成は呼び出し前後で完全に保たれる。
    /// </para>
    /// <para>
    /// <b>ライセンス (Req 10.5)</b>:
    /// 本パッケージは MIT License で配布される。依存ライブラリの <c>jp.keijiro.klak.spout</c>
    /// (KlakSpout) は <see href="https://unlicense.org/">Unlicense</see> で配布されており、
    /// MIT × Unlicense の併用に法的問題はない。
    /// </para>
    /// </remarks>
    public sealed partial class KlakSpoutSenderStore : ISpoutSenderStore, IDisposable
    {
        private readonly SenderNamingPolicy _namingPolicy;
        private readonly Dictionary<int, SpoutSenderSlot> _slots;
        private readonly Func<int, KlakSpoutSenderHost> _hostFactory;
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
            : this(namingPolicy, hostFactory: null)
        {
        }

        /// <summary>
        /// 内部管理 GameObject 生成のシーム (テスト注入用) を受け取るコンストラクタ。
        /// <paramref name="hostFactory"/> が <c>null</c> の場合は本番経路 (
        /// <c>new KlakSpoutSenderHost(displayIndex)</c>) を採用する。タスク 6.3 で追加された
        /// fail-fast 経路の検証 (生成失敗注入) を Tests アセンブリから差し替えるための
        /// <c>internal</c> 限定シームであり、公開 API には漏出しない (Req 2.1 / 2.4)。
        /// </summary>
        internal KlakSpoutSenderStore(SenderNamingPolicy namingPolicy, Func<int, KlakSpoutSenderHost> hostFactory)
        {
            if (namingPolicy == null)
            {
                throw new ArgumentNullException(nameof(namingPolicy));
            }

            _namingPolicy = namingPolicy;
            _slots = new Dictionary<int, SpoutSenderSlot>();
            _hostFactory = hostFactory ?? (displayIndex => new KlakSpoutSenderHost(displayIndex));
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
        /// (1 GO = 1 SpoutSender 原則, design.md D-5)。
        /// <para>
        /// 生成または初期化に失敗した場合 (Req 3.8 / 3.9) は (a) 生成済み内部管理 GameObject を
        /// 巻き戻し破棄し、(b) <see cref="_slots"/> に新規エントリを登録せず、
        /// (c) <see cref="SpoutSenderCreationException"/> を <see cref="Exception.InnerException"/>
        /// に原因を保持した形でスローし、(d) <see cref="Debug.LogError(object)"/> を
        /// 1 回のみ呼び出す (二重ログ防止) ことで fail-fast 契約を担保する。
        /// </para>
        /// </remarks>
        public void AssignCamera(int displayIndex, string senderName, Camera camera)
        {
            AssignCamera(displayIndex, senderName, camera, null);
        }

        /// <summary>
        /// <see cref="AssignCamera(int, string, Camera)"/> の解像度上書き対応版。
        /// <paramref name="broadcastResolution"/> が値あり (各成分 &gt; 0) のとき、Built-in Render Pipeline
        /// 経路では内部取り込み RT を当該解像度で確保する。SRP (URP/HDRP) 経路では KlakSpout 内部 buffer の
        /// 自動サイズ決定に従うため、本値は無視される (将来拡張余地)。
        /// 本オーバーロードは <see cref="ISpoutSenderStore"/> 抽象には属さない具象固有メソッドであり、
        /// Facade からの直接呼び出し経路でのみ使用する。
        /// </summary>
        public void AssignCamera(int displayIndex, string senderName, Camera camera, UnityEngine.Vector2Int? broadcastResolution)
        {
            if (camera == null)
            {
                throw new ArgumentNullException(nameof(camera));
            }
            EnsureNotDisposed();

            // 既存スロット (alive かつ host も生きている) があれば再利用して in-place で再構成する。
            // 旧実装では毎回 GameObject + SpoutSender + native Sender を破棄/再生成していたが、
            // 連続的なアサイン切替で OBS 側の Spout source ハンドルが古いものに張り付いて
            // 新フレームが届かない競合が発生していた。再利用に切り替えると spoutName / displayIndex は
            // 不変なので KlakSpout 内部の native Sender はそのまま継続使用され、ハンドル張り付きは消滅する。
            // (再利用条件を満たさない場合は従来通り再生成する。)
            if (_slots.TryGetValue(displayIndex, out var existingSlot)
                && existingSlot.IsHostAlive)
            {
                try
                {
                    existingSlot.ApplyCamera(camera, senderName, broadcastResolution);
                }
                catch (Exception inner)
                {
                    var creationException = new SpoutSenderCreationException(displayIndex, senderName, inner);
                    Debug.LogError(creationException.Message);
                    throw creationException;
                }
                return;
            }

            DiscardExistingSlotForReassignment(displayIndex);

            KlakSpoutSenderHost host = null;
            SpoutSenderSlot slot;
            try
            {
                host = _hostFactory(displayIndex);
                slot = new SpoutSenderSlot(host, displayIndex);
                slot.ApplyCamera(camera, senderName, broadcastResolution);
            }
            catch (Exception inner)
            {
                if (host != null)
                {
                    try
                    {
                        host.DestroyHost();
                    }
                    catch
                    {
                        // 二次クリーンアップ中の例外は飲み込み、原因例外を伝播優先する
                        // (fail-fast の原因情報を保持するため、design.md D-2)。
                    }
                }

                var creationException = new SpoutSenderCreationException(displayIndex, senderName, inner);
                Debug.LogError(creationException.Message);
                throw creationException;
            }

            _slots[displayIndex] = slot;
        }

        /// <inheritdoc/>
        /// <remarks>
        /// 処理順序は (1) <paramref name="texture"/> の null チェック (Req 4.4)、
        /// (2) <see cref="Dispose"/> 後ガード (Req 5.5)、(3) 既存スロットの解放 (Req 4.5 / 5.2)、
        /// (4) <see cref="KlakSpoutSenderHost"/> 生成 (Req 4.2 / 5.8)、
        /// (5) <see cref="SpoutSenderSlot.ApplyTexture"/> による Texture モード適用
        /// (Req 4.1、<paramref name="senderName"/> をそのまま <c>spoutName</c> に反映 — Req 6.2 / 6.6)、
        /// (6) 内部レジストリへの登録 (Req 5.1) で固定する。
        /// 同一 <paramref name="displayIndex"/> に対して常に 1 スロットの不変を保つ
        /// (1 GO = 1 SpoutSender 原則, design.md D-5)。
        /// <para>
        /// 入力 <see cref="RenderTexture"/> のフォーマット変換は本ラッパー層で行わず、KlakSpout 側の
        /// 挙動 (R8G8B8A8 UNorm 固定、フォーマット不一致時の送出可否) をそのまま委譲する (Req 8.2 / 8.5)。
        /// </para>
        /// <para>
        /// 生成または初期化に失敗した場合 (Req 4.9 / 4.10) は (a) 生成済み内部管理 GameObject を
        /// 巻き戻し破棄し、(b) <see cref="_slots"/> に新規エントリを登録せず、
        /// (c) <see cref="SpoutSenderCreationException"/> を <see cref="Exception.InnerException"/>
        /// に原因を保持した形でスローし、(d) <see cref="Debug.LogError(object)"/> を
        /// 1 回のみ呼び出す (二重ログ防止) ことで fail-fast 契約を担保する。
        /// </para>
        /// </remarks>
        public void AssignRenderTexture(int displayIndex, string senderName, RenderTexture texture)
        {
            if (texture == null)
            {
                throw new ArgumentNullException(nameof(texture));
            }
            EnsureNotDisposed();

            // 既存スロットが alive なら再利用 (AssignCamera と同方針)。
            // モード切替 (Camera → Texture) 時は SpoutSenderSlot.ApplyTexture が内部で旧 proxy を Dispose する。
            if (_slots.TryGetValue(displayIndex, out var existingSlot)
                && existingSlot.IsHostAlive)
            {
                try
                {
                    existingSlot.ApplyTexture(texture, senderName);
                }
                catch (Exception inner)
                {
                    var creationException = new SpoutSenderCreationException(displayIndex, senderName, inner);
                    Debug.LogError(creationException.Message);
                    throw creationException;
                }
                return;
            }

            DiscardExistingSlotForReassignment(displayIndex);

            KlakSpoutSenderHost host = null;
            SpoutSenderSlot slot;
            try
            {
                host = _hostFactory(displayIndex);
                slot = new SpoutSenderSlot(host, displayIndex);
                slot.ApplyTexture(texture, senderName);
            }
            catch (Exception inner)
            {
                if (host != null)
                {
                    try
                    {
                        host.DestroyHost();
                    }
                    catch
                    {
                        // 二次クリーンアップ中の例外は飲み込み、原因例外を伝播優先する
                        // (fail-fast の原因情報を保持するため、design.md D-2)。
                    }
                }

                var creationException = new SpoutSenderCreationException(displayIndex, senderName, inner);
                Debug.LogError(creationException.Message);
                throw creationException;
            }

            _slots[displayIndex] = slot;
        }

        /// <inheritdoc/>
        /// <remarks>
        /// アサイン済み <paramref name="displayIndex"/> に対しては内部 <see cref="SpoutSenderSlot"/>
        /// の <c>Release()</c> を呼び出して内部管理 GameObject を破棄したうえで、内部レジストリ
        /// <c>_slots</c> から該当エントリを除去する (Req 5.3 / 5.7)。未アサインの
        /// <paramref name="displayIndex"/> に対しては no-op として正常終了する (Req 5.4)。
        /// </remarks>
        public void Release(int displayIndex)
        {
            EnsureNotDisposed();

            if (_slots.TryGetValue(displayIndex, out var slot))
            {
                _slots.Remove(displayIndex);

                if (!slot.IsHostAlive)
                {
                    // 手動削除が先行していたケースを検出: 警告ログを記録して整合性を回復する
                    // (Req 5.9 / R-A、フレーム単位の能動監視は行わない — Req 9.3)。
                    LogManualDeletionRecovery(displayIndex);
                }

                slot.Release();
            }
        }

        /// <inheritdoc/>
        /// <remarks>
        /// 管理下の全スロットに対して <see cref="SpoutSenderSlot.Release"/> を try/catch で個別に呼び、
        /// 1 件の解放失敗が他スロットの解放を止めない (Req 5.6)。失敗時は
        /// <see cref="Debug.LogError(object)"/> で原因を記録するが例外は外部に伝播させない。
        /// 完了後に内部レジストリ <c>_slots</c> をクリアし、以降の問合せ・解放は no-op となる。
        /// </remarks>
        public void ReleaseAll()
        {
            EnsureNotDisposed();
            ReleaseAllSlotsBestEffort();
        }

        /// <inheritdoc/>
        public bool Contains(int displayIndex)
        {
            EnsureNotDisposed();
            return _slots.ContainsKey(displayIndex);
        }

        /// <summary>
        /// 本ストアを破棄する (Req 5.5 / 5.6 / 7.4)。
        /// </summary>
        /// <remarks>
        /// 管理下の全スロットに対して <see cref="SpoutSenderSlot.Release"/> を try/catch で個別に呼び、
        /// 1 件の解放失敗が他スロットの解放を止めない (Req 5.6 ベストエフォート方式)。
        /// すべての解放を試行した後に内部レジストリ <c>_slots</c> をクリアし、
        /// <c>_disposed = true</c> へ状態遷移する。以降の <see cref="AssignCamera"/> /
        /// <see cref="AssignRenderTexture"/> / <see cref="Release"/> / <see cref="ReleaseAll"/> /
        /// <see cref="Contains"/> 呼び出しは <see cref="ObjectDisposedException"/> を投げる。
        /// 多重呼び出しは安全 (idempotent) であり、2 回目以降は no-op となる。
        /// </remarks>
        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            ReleaseAllSlotsBestEffort();
            _disposed = true;
        }

        /// <summary>
        /// 管理下の全スロットを try/catch で個別に解放し、内部レジストリをクリアする
        /// (Req 5.5 / 5.6 共通処理)。
        /// </summary>
        private void ReleaseAllSlotsBestEffort()
        {
            if (_slots.Count == 0)
            {
                return;
            }

            // 列挙中の Dictionary 変更を避けるため、一旦値をコピーしてから解放する。
            var slotsSnapshot = new SpoutSenderSlot[_slots.Count];
            var i = 0;
            foreach (var entry in _slots)
            {
                slotsSnapshot[i++] = entry.Value;
            }
            _slots.Clear();

            foreach (var slot in slotsSnapshot)
            {
                if (slot == null)
                {
                    continue;
                }
                try
                {
                    slot.Release();
                }
                catch (Exception ex)
                {
                    Debug.LogError(
                        "Failed to release SpoutSenderSlot for displayIndex " + slot.DisplayIndex +
                        " during best-effort cleanup: " + ex);
                }
            }
        }

        private void EnsureNotDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(nameof(KlakSpoutSenderStore));
            }
        }

        /// <summary>
        /// 再アサイン要求の先頭で既存スロットを処理する (Req 3.6 / 4.5 / 4.6 / 5.2 / 5.9)。
        /// </summary>
        /// <remarks>
        /// 既存スロットの内部管理 GameObject がユーザー操作で先に破棄されていた場合
        /// (<see cref="SpoutSenderSlot.IsHostAlive"/> が <c>false</c>) を Req 5.9 / R-A の
        /// ベストエフォート recovery 経路として検出する。検出時は
        /// <see cref="Debug.LogWarning(object)"/> を 1 回だけ記録し、辞書からエントリを除去
        /// したうえで通常のアサインフロー (新 GameObject の生成) に戻る (能動監視は導入しない、
        /// Req 9.3)。スロットの <c>Release()</c> 自体は idempotent かつ
        /// <see cref="UnityEngine.Object.Destroy(UnityEngine.Object)"/> を fake-null 安全に
        /// 経由するため、手動削除の有無に関わらず安全に呼び出せる。
        /// </remarks>
        private void DiscardExistingSlotForReassignment(int displayIndex)
        {
            if (!_slots.TryGetValue(displayIndex, out var existing))
            {
                return;
            }

            _slots.Remove(displayIndex);

            if (!existing.IsHostAlive)
            {
                LogManualDeletionRecovery(displayIndex);
            }

            existing.Release();
        }

        /// <summary>
        /// 手動削除 recovery の警告ログ (Req 5.9 / R-A) を記録する。
        /// 同一文面で 1 回だけ呼び出され、<see cref="Debug.LogError(object)"/> は使用しない
        /// (運用継続可能なベストエフォート recovery のため warning 階層に固定)。
        /// </summary>
        private static void LogManualDeletionRecovery(int displayIndex)
        {
            Debug.LogWarning(
                "RuntimeDisplaySelector: Internal management GameObject for display index " +
                displayIndex +
                " was destroyed externally; recreating to recover consistency (Req 5.9 best-effort recovery).");
        }
    }
}
