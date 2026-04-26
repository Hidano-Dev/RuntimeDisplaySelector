using System;
using System.Collections.Generic;
using UnityEngine;

namespace Hidano.RuntimeDisplaySelector
{
    /// <summary>
    /// <see cref="IDisplayAssigner"/> の具象実装の骨格 (タスク 1.1)。
    /// <para>
    /// 後続タスクで段階的に実装される。本クラスはピュア C# として
    /// <see cref="UnityEngine.MonoBehaviour"/> / <see cref="UnityEngine.ScriptableObject"/>
    /// を継承せず (Req 11.1 / 11.7)、コンストラクタ経由で
    /// <see cref="IDisplayInfoProvider"/> および <see cref="ISpoutSenderStore"/> を注入する
    /// (Req 1.4 / 1.5 / 1.6 / 11.3)。
    /// </para>
    /// </summary>
    public sealed class DisplayAssigner : IDisplayAssigner, IDisposable
    {
        private readonly IDisplayInfoProvider _displayInfoProvider;
        private readonly ISpoutSenderStore _spoutSenderStore;
        private readonly SenderNamingPolicy _senderNamingPolicy;
        private readonly AssignmentSlotTable _slots = new AssignmentSlotTable();
        private readonly MirrorIntermediateManager _mirrorManager = new MirrorIntermediateManager();
        private bool _disposed;

        /// <summary>
        /// <see cref="DisplayAssigner"/> の新しいインスタンスを生成する。
        /// </summary>
        /// <param name="displayInfoProvider">論理ディスプレイ番号の有効性検証に用いる Port。<c>null</c> 不可 (Req 1.5)。</param>
        /// <param name="spoutSenderStore">Camera / RenderTexture 送出に用いる Port。<c>null</c> 不可 (Req 1.6)。</param>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="displayInfoProvider"/> または <paramref name="spoutSenderStore"/> が <c>null</c> の場合。
        /// </exception>
        public DisplayAssigner(
            IDisplayInfoProvider displayInfoProvider,
            ISpoutSenderStore spoutSenderStore)
        {
            _displayInfoProvider = displayInfoProvider
                ?? throw new ArgumentNullException(nameof(displayInfoProvider));
            _spoutSenderStore = spoutSenderStore
                ?? throw new ArgumentNullException(nameof(spoutSenderStore));
            _senderNamingPolicy = SenderNamingPolicy.Default;
        }

        /// <summary>
        /// 内部アサインスロットテーブル。Tests アセンブリ (<c>InternalsVisibleTo</c>) から
        /// 観測可能な形で公開し、Unit テストでスロット状態 (Camera / RenderTexture / ViewportRect /
        /// CameraPath) を直接検証できるようにする。Runtime 公開 API サーフェスには出現しない (Req 11.4)。
        /// </summary>
        internal AssignmentSlotTable Slots => _slots;

        /// <summary>
        /// ミラー送出時の中間 RenderTexture / 参照カウント管理。Tests アセンブリ
        /// (<c>InternalsVisibleTo</c>) から観測可能な形で公開し、ミラー検知後の
        /// <see cref="Camera.targetTexture"/> 切替・参照カウント遷移・Dispose 解放を直接検証できるようにする。
        /// Runtime 公開 API サーフェスには出現しない (Req 11.4)。
        /// </summary>
        internal MirrorIntermediateManager MirrorManager => _mirrorManager;

        /// <inheritdoc />
        /// <remarks>
        /// <para>
        /// ミラー送出時の ViewportRect 取り扱い (タスク 9.7 / Req 4.7 / Req 7.7 / D-11):
        /// 同一 <see cref="Camera"/> が 2 以上の論理ディスプレイ番号にアサインされた状態
        /// (= ミラー送出) では、本実装は中間 <see cref="RenderTexture"/> を介した Texture モード
        /// 経路に切替える。Camera は中間 RT に対して 1 回だけ描画されるため、
        /// <see cref="Camera.rect"/> は中間 RT の描画に 1 回のみ適用され、
        /// <see cref="Camera.rect"/> の値はアサイン API 呼び出し順で「最後に適用された値」が
        /// そのまま残る (Unity の <see cref="Camera.rect"/> は 1 つしか保持できないため)。
        /// </para>
        /// <para>
        /// 上記の帰結として、ミラー送出と画面分割 (論理番号ごとに異なる
        /// <paramref name="viewportRect"/> を指定する利用形態) の併用は成立しない。
        /// 内部のアサインスロット (<see cref="AssignmentSlot"/>) には論理番号ごとに
        /// 独立した <paramref name="viewportRect"/> が引き続き保存されるが、
        /// それらは <see cref="GetCurrentAssignments"/> のクエリ結果で参照可能なメタデータに
        /// とどまり、ミラー描画中の <see cref="Camera.rect"/> として「論理番号ごとに異なる Rect を
        /// 同時に適用する」効果は得られない。複数論理番号で異なる ViewportRect を意味あるように
        /// 使いたい場合は、ミラー送出ではなく <see cref="AssignRenderTexture"/> 等の別経路を検討する
        /// 必要がある。
        /// </para>
        /// <para>
        /// <b>下位層例外の再伝播契約 (タスク 11.1 / Req 5.6 / 5.7 / 10.5 / 10.6 / 10.7 / 10.8):</b>
        /// 引数検証通過後に <see cref="ISpoutSenderStore"/> の呼び出しが
        /// <see cref="SpoutSenderCreationException"/> を投げた場合、本メソッドは当該例外を
        /// 独自例外型でラップせず同型・同一インスタンスのまま呼び出し元へ再伝播する。
        /// <see cref="SpoutSenderCreationException"/> 以外の未知例外
        /// (<see cref="InvalidOperationException"/> 等) も同様に再伝播され、ラッピングや
        /// 差し替えは行わない (Req 10.6 / 10.7)。例外発生時の内部状態は呼び出し前と同一に
        /// 維持される (<see cref="AssignmentSlotTable"/> への <c>Upsert</c> および
        /// <see cref="Camera.rect"/> 上書きは下位層呼び出し成功後にのみ実施される設計;
        /// Req 5.7 / 10.8 best-effort atomic 維持)。同様に
        /// <see cref="IDisplayInfoProvider"/> の列挙 API が例外を伝播した場合も
        /// そのまま再伝播され、内部状態は変更されない (Req 5.6)。
        /// </para>
        /// </remarks>
        public void AssignCamera(Camera camera, int displayIndex, Rect? viewportRect = null)
        {
            AssignCamera(camera, displayIndex, viewportRect, null);
        }

        /// <summary>
        /// <see cref="AssignCamera(Camera, int, Rect?)"/> の解像度上書き対応版。
        /// <paramref name="broadcastResolution"/> が値あり (各成分 &gt; 0) のとき、
        /// 通常 Camera 経路 (Built-in pipeline) では内部取り込み RT を当該解像度で確保し、
        /// ミラー経路では中間 RT を当該解像度で確保する。<c>null</c> の場合は <see cref="Camera.pixelWidth"/>
        /// / <see cref="Camera.pixelHeight"/> を採用する。
        /// 本オーバーロードは <see cref="IDisplayAssigner"/> 抽象には属さない具象固有メソッドであり、
        /// Facade からの直接呼び出し経路でのみ使用する。
        /// </summary>
        public void AssignCamera(Camera camera, int displayIndex, Rect? viewportRect, UnityEngine.Vector2Int? broadcastResolution)
        {
            // 引数検証共通パイプライン (Req 1.5 / 1.6 / 2.6 / 2.7 / 4.3 / 5.3 / 10.1 / 10.3 / 10.8)。
            // 検証順序は「null → Destroyed → 論理番号 → ViewportRect 範囲」で先行させ、
            // いずれかが失敗した時点で ISpoutSenderStore を一切呼ばない (Req 10.8)。
            AssignmentArgumentValidator.RequireAliveUnityObject(camera, "Camera", nameof(camera));
            // 論理番号の有効性を検証する (mirror 経路は DisplayInfo を参照しなくなったが、
            // 検証目的で列挙結果を取得する。Req 5.5 / DisplayIndexValidator の戻り値契約に従う)。
            DisplayIndexValidator.Validate(_displayInfoProvider, displayIndex, nameof(displayIndex));
            if (viewportRect.HasValue)
            {
                AssignmentArgumentValidator.RequireNormalizedViewportRect(
                    viewportRect.Value, nameof(viewportRect));
            }

            // 検証通過後の正常経路 (タスク 5.1 / 5.2 / 5.3 / 8.4)。
            // センダー名の解決は SenderNamingPolicy.Default に委譲し (Req 2.2 / FR-04)、
            // CameraPath は CameraPathResolver で解決して内部スロットへ転写する (Req 9.8)。
            // ViewportRect 未指定 (null) の場合は Camera.rect を変更しない (Req 2.4 / D-8)、
            // 明示指定時は Camera.rect へ代入し、同時にスロットにも保存する (Req 2.3 / 4.1 / 4.2)。
            //
            // タスク 8.4 / Req 6.6 / D-5 (差し替え抑止経路):
            // 既存スロットが CameraSlot かつ Camera 参照一致の場合は「同一 Camera 同一論理番号への
            // 重複アサイン」とみなし、ISpoutSenderStore.AssignCamera および Release を一切呼ばずに
            // ViewportRect の更新のみを行う。検出は ReferenceEquals による参照一致で判定する
            // (Equals オーバーライドに依存しない、SetViewportRect と同じ判定方式)。
            //   - viewportRect 明示指定: Camera.rect へ代入し、スロットの ViewportRect を更新する
            //   - viewportRect 未指定 (null): Camera.rect を変更せず、スロットの ViewportRect も
            //                                   既存値を維持する (D-8 と整合)
            // CameraPath は同じ Camera で同じヒエラルキーのため再解決しても同一文字列となるため、
            // 既存値を維持して再解決を省略する (恒常呼び出し時の GC.Alloc を抑制)。
            _slots.TryGet(displayIndex, out var existingSlotForDisplaced);
            if (existingSlotForDisplaced is CameraSlot existingSameSlot
                && ReferenceEquals(existingSameSlot.Camera, camera))
            {
                if (viewportRect.HasValue)
                {
                    camera.rect = viewportRect.Value;
                    _slots.Upsert(new CameraSlot(
                        existingSameSlot.LogicalIndex,
                        existingSameSlot.Camera,
                        viewportRect,
                        existingSameSlot.CameraPath));
                }
                return;
            }

            // displacement 経路の MirrorIntermediateManager 整合 (Req 7.6 補完):
            // 既存スロットが「別 Camera のミラー送出端点」だった場合、当該 Camera の
            // RefCount を 1 減算する (= Unassign(displayIndex) と同等の後始末を行う)。
            // 0 到達時は MirrorIntermediateManager 側で中間 RT 破棄と Camera.targetTexture 復元が走る。
            // この処理を入れないと「ミラー → 非ミラーへ片側だけ切替」で displaced Camera の RefCount が
            // 残り続け、最終的に DisplayAssigner.Dispose まで中間 RT と targetTexture が解放されないリーク
            // 経路が成立する。
            ReleaseMirrorRefForDisplacedSlot(existingSlotForDisplaced, camera);

            var senderName = _senderNamingPolicy.Resolve(displayIndex);
            var cameraPath = CameraPathResolver.Resolve(camera);

            // タスク 9.1 / 9.2 / Req 7.1 / 7.5: ミラー検知 (同一 Camera が 2 以上の論理番号に
            // 並行アサインされる状態) は新規スロット upsert 前の AssignmentSlotTable に対して評価する。
            // 検知は「ReferenceEquals による参照一致」で行い (Equals オーバーライドに依存しない、
            // design line 228)、Camera → 論理番号集合の副次インデックス (O(1)) を用いる。
            // 既存スロットの差し替え (別 Camera または RT) で副次インデックスが変動するため、
            // 検知結果は「現スロット」「最初にミラー化された既存論理番号」と共に確定させてから
            // 後続の Release / AssignCamera / 中間 RT 確保へ進める。
            var wouldBeMirror = MirrorDetector.WouldBeMirror(_slots, camera, displayIndex);
            int firstMirroredIndex = -1;
            if (wouldBeMirror)
            {
                // 既存ミラー先のうち、新規 displayIndex 以外の論理番号 (= 最初にミラー化された A)。
                foreach (var idx in _slots.GetCameraLogicalIndexes(camera))
                {
                    if (idx != displayIndex)
                    {
                        firstMirroredIndex = idx;
                        break;
                    }
                }
            }

            if (wouldBeMirror)
            {
                // ===== タスク 9.3 / Req 7.1: ミラー Texture モード経路 =====
                // ミラー検知時は ISpoutSenderStore を Texture モードに切り替える。Camera モードでは
                // Camera.rect を 1 回しか適用できず、複数論理番号への並行送出には中間 RT 経由の
                // Texture モード接続が必要 (D-11 / design line 187 - 209)。
                //
                // 初回ミラー検知 (既存ハンドル無し):
                //   1) 新規 displayIndex に既存スロットがある場合は Release(displayIndex) (差し替えの先行)
                //   2) Release(firstMirroredIndex) で A の Camera モードセンダーを解放
                //   3) 中間 RT を確保 (RefCount: 0 → 1) し、Camera.targetTexture を中間 RT に差し替え
                //   4) AssignRenderTexture(firstMirroredIndex, senderA, RT) で A を Texture モードで再接続
                //   5) RefCount を B 端点ぶん進める (1 → 2)
                //   6) AssignRenderTexture(displayIndex, senderB, RT) で B を Texture モードで接続
                //
                // 既ミラー検知 (3 つ目以降の追加先 / 既存ハンドル有り):
                //   1) 新規 displayIndex に既存スロットがある場合は Release(displayIndex)
                //   2) 既存 RT を共有し RefCount を +1 (リサイズしない / R-C / design line 543)
                //   3) AssignRenderTexture(displayIndex, sender, RT) で Texture モード接続
                //
                // 中間 RT 解像度の決定:
                //   1) broadcastResolution が指定 (両成分 > 0) → 当該値を採用
                //   2) 未指定 → Camera.pixelWidth × Camera.pixelHeight (= 通常 Camera 経路と同一の解像度)
                // 旧仕様では「最初にミラー化された論理番号の DisplayInfo」を採用していたが、ユーザー要望により
                // 通常 Camera 経路と挙動を統一した。後続の異解像度アサインでもリサイズしない不変は維持する
                // (R-C / design line 543)。
                int firstWidth;
                int firstHeight;
                if (broadcastResolution.HasValue
                    && broadcastResolution.Value.x > 0
                    && broadcastResolution.Value.y > 0)
                {
                    firstWidth = broadcastResolution.Value.x;
                    firstHeight = broadcastResolution.Value.y;
                }
                else
                {
                    firstWidth = camera.pixelWidth > 0 ? camera.pixelWidth : 1;
                    firstHeight = camera.pixelHeight > 0 ? camera.pixelHeight : 1;
                }

                // 旧仕様では displayIndex / firstMirroredIndex の既存スロットを Release してから
                // AssignRenderTexture で再生成していたが、SpoutSender GameObject + 内部 native Sender の
                // 破棄/再生成のたびに OBS の Spout source ハンドルが古い方に張り付いて新フレームが届かない
                // 競合が発生するため、Release を取り除き AssignRenderTexture の in-place 再構成
                // (KlakSpoutSenderStore 側の reuse 経路) に任せる。

                IntermediateTextureHandle handle;
                if (_mirrorManager.TryGetHandle(camera, out _))
                {
                    // 既ミラー状態下の追加アサイン: 既存 RT 共有 + RefCount +1。
                    handle = _mirrorManager.EnsureMirrorTexture(camera, firstWidth, firstHeight);
                }
                else
                {
                    // 初回ミラー検知: 中間 RT 確保 → A 端点を Texture 再接続 → B 端点ぶん RefCount を進める。
                    var firstSenderName = _senderNamingPolicy.Resolve(firstMirroredIndex);
                    handle = _mirrorManager.EnsureMirrorTexture(camera, firstWidth, firstHeight);
                    _spoutSenderStore.AssignRenderTexture(firstMirroredIndex, firstSenderName, handle.Rt);
                    // B 端点ぶん RefCount を進める (RefCount: 1 → 2)。
                    _mirrorManager.EnsureMirrorTexture(camera, firstWidth, firstHeight);
                }

                // B (新規 displayIndex) を Texture モードで接続。
                _spoutSenderStore.AssignRenderTexture(displayIndex, senderName, handle.Rt);

                if (viewportRect.HasValue)
                {
                    camera.rect = viewportRect.Value;
                }

                _slots.Upsert(new CameraSlot(displayIndex, camera, viewportRect, cameraPath));
            }
            else
            {
                // ===== 通常 Camera モード経路 =====
                // 旧仕様では既存スロットを先行 Release してから AssignCamera で再生成していたが、
                // SpoutSender GameObject の破棄/再生成サイクルが OBS 側の Spout ハンドル張り付きを誘発し
                // 連続切替で新フレームが届かなくなる症状が観測されたため、Release を取り除き
                // AssignCamera の in-place 再構成 (KlakSpoutSenderStore 側の reuse 経路) に任せる。
                // 旧スロットの Camera 参照は AssignmentSlotTable.Upsert によって副次インデックスから
                // 自動的に除外される。

                // 解像度上書きは具象 KlakSpoutSenderStore のみが解釈する (ISpoutSenderStore 抽象には属さない)。
                // 抽象境界は維持しつつ、具象が解釈可能ならそちらの拡張オーバーロードへ転送する。
                if (broadcastResolution.HasValue
                    && _spoutSenderStore is KlakSpoutSenderStore concreteStore)
                {
                    concreteStore.AssignCamera(displayIndex, senderName, camera, broadcastResolution);
                }
                else
                {
                    _spoutSenderStore.AssignCamera(displayIndex, senderName, camera);
                }

                if (viewportRect.HasValue)
                {
                    camera.rect = viewportRect.Value;
                }

                _slots.Upsert(new CameraSlot(displayIndex, camera, viewportRect, cameraPath));
            }
        }

        /// <inheritdoc />
        /// <remarks>
        /// <para>
        /// タスク 9.5 / Req 7.4 (同一 RenderTexture の複数論理番号アサイン経路):
        /// 同一の <see cref="RenderTexture"/> インスタンスが 2 以上の異なる論理ディスプレイ番号へ
        /// アサインされる場合、本メソッドは各論理番号に対して独立に
        /// <see cref="ISpoutSenderStore.AssignRenderTexture"/> を呼び出す。中間 RT 生成 /
        /// <see cref="MirrorIntermediateManager"/> 経由は不要 (利用者が既に RenderTexture を
        /// 保持しているため、Camera 入力経路で行うミラー検知 + Texture モード切替は適用しない)。
        /// 各論理番号スロットは独立した <see cref="RenderTextureSlot"/> として保持され、
        /// 同一 RT インスタンスを参照しても <see cref="AssignmentSlotTable"/> の
        /// 主辞書はキー (論理番号) で一意化されるため両アサインは干渉しない (Req 7.5 / 8.4)。
        /// </para>
        /// <para>
        /// <b>下位層例外の再伝播契約 (タスク 11.1 / Req 5.6 / 5.7 / 10.5 / 10.6 / 10.7 / 10.8):</b>
        /// 引数検証通過後に <see cref="ISpoutSenderStore.AssignRenderTexture"/> が
        /// <see cref="SpoutSenderCreationException"/> を投げた場合、本メソッドは当該例外を
        /// 独自例外型でラップせず同型・同一インスタンスのまま呼び出し元へ再伝播する。
        /// <see cref="SpoutSenderCreationException"/> 以外の未知例外
        /// (<see cref="InvalidOperationException"/> 等) も同様に再伝播され、ラッピングや
        /// 差し替えは行わない (Req 10.6 / 10.7)。例外発生時の内部状態は呼び出し前と同一に
        /// 維持される (<see cref="AssignmentSlotTable"/> への <c>Upsert</c> は
        /// 下位層呼び出し成功後にのみ実施される設計; Req 5.7 / 10.8 best-effort atomic 維持)。
        /// </para>
        /// </remarks>
        public void AssignRenderTexture(RenderTexture texture, int displayIndex)
        {
            // 引数検証共通パイプライン (Req 1.5 / 1.6 / 3.5 / 3.6 / 5.3 / 10.1 / 10.3 / 10.8)。
            // RenderTexture モードでは ViewportRect を受け付けない (Req 3.3 / D-9) ため
            // 範囲検証は対象外。シグネチャに Rect が存在しないことで型レベルでも保証される。
            AssignmentArgumentValidator.RequireAliveUnityObject(texture, "RenderTexture", nameof(texture));
            DisplayIndexValidator.Validate(_displayInfoProvider, displayIndex, nameof(displayIndex));

            // 検証通過後の正常経路 (タスク 6.1 / 6.2 / 9.5)。センダー名解決は SenderNamingPolicy.Default に
            // 委譲し (Req 3.2 / FR-04)、ISpoutSenderStore.AssignRenderTexture へ転送する
            // (spout-sender-integration Req 4)。内部スロットは RenderTextureSlot として登録され
            // (Req 3.4)、AssignmentSlotTable.Upsert によって既存 Camera スロットが存在した場合の
            // Camera 副次インデックスの整合性 (排他性) も自動的に維持される (Req 7.5 / 8.4)。
            //
            // 旧仕様では既存スロットが Camera モードのとき先行 Release していたが、SpoutSender 破棄/再生成の
            // 副作用 (OBS Spout ハンドル張り付き) を避けるため Release を取り除き、AssignRenderTexture の
            // in-place 再構成 (KlakSpoutSenderStore 側の reuse 経路で proxy Dispose と Texture モード適用を
            // 同時に行う) に任せる。
            //
            // タスク 9.5 / Req 7.4 (同一 RenderTexture の複数論理番号アサイン経路):
            // 同一 RT インスタンスを 2 以上の異なる論理番号へ順次アサインしても、本メソッドは
            // ミラー検知 (MirrorDetector) や中間 RT 確保 (MirrorIntermediateManager) を一切行わず、
            // 各論理番号に対してそのまま ISpoutSenderStore.AssignRenderTexture(index, senderName, texture)
            // を独立に呼び出す (利用者が既に RT を保持しているため)。
            //
            // displacement 経路の MirrorIntermediateManager 整合 (Req 7.6 補完):
            // 既存スロットが「ミラー送出端点となっている Camera の CameraSlot」だった場合、
            // RT 経路への切替で当該 Camera の RefCount を 1 減算する (Unassign(displayIndex) と同等)。
            // この処理が無いと、ミラー Camera スロットを RT に上書きしただけで RefCount が減らず、
            // 中間 RT および Camera.targetTexture が DisplayAssigner.Dispose まで解放されない。
            _slots.TryGet(displayIndex, out var existingSlotForDisplaced);
            ReleaseMirrorRefForDisplacedSlot(existingSlotForDisplaced, incomingCamera: null);

            var senderName = _senderNamingPolicy.Resolve(displayIndex);
            _spoutSenderStore.AssignRenderTexture(displayIndex, senderName, texture);
            _slots.Upsert(new RenderTextureSlot(displayIndex, texture));
        }

        /// <summary>
        /// 既存スロットが「別 Camera のミラー送出端点」だった場合に、当該 Camera の
        /// <see cref="MirrorIntermediateManager"/> RefCount を 1 減算する displacement 経路の補完処理
        /// (Req 7.6)。<see cref="Unassign"/> 経路では <see cref="DisplayAssigner.Unassign"/> 内で
        /// 同等処理が直接書かれているため、本ヘルパーは
        /// <see cref="AssignCamera(Camera, int, Rect?, UnityEngine.Vector2Int?)"/> と
        /// <see cref="AssignRenderTexture(RenderTexture, int)"/> の displacement 経路でのみ呼ばれる。
        /// </summary>
        /// <remarks>
        /// <para>
        /// 呼び出し条件 (短絡):
        /// (a) <paramref name="existingSlot"/> が <c>null</c> または <see cref="CameraSlot"/> 以外: no-op
        /// (b) <paramref name="incomingCamera"/> 非 <c>null</c> かつ displaced Camera と同一参照: no-op
        ///     (= 同一 Camera 同一スロットのケース。呼び出し側の早期リターンで通常到達しないが
        ///     防御として残す)
        /// (c) displaced Camera が <see cref="MirrorIntermediateManager"/> にハンドル登録されていない: no-op
        ///     (= ミラー状態でない Camera スロットの上書きでは中間 RT 後始末は不要)
        /// </para>
        /// <para>
        /// RefCount 減算後 0 到達した場合は <see cref="MirrorIntermediateManager.OnCameraUnassigned"/> 内で
        /// 中間 <see cref="RenderTexture"/> 破棄と <see cref="Camera.targetTexture"/> の退避値復元が走る
        /// (= ミラー化前の値に戻る)。減算後 RefCount &gt; 0 の場合は中間 RT を保持したまま
        /// 残りのミラー端点 (= displaced されなかった他の論理番号) を Texture モードで送出し続ける。
        /// </para>
        /// <para>
        /// 本ヘルパーは <see cref="MirrorIntermediateManager"/> の RefCount のみを操作し、
        /// <see cref="ISpoutSenderStore"/> 側のセンダー差し替えには関与しない (displacement 経路の
        /// センダー切替は呼び出し側の <c>AssignCamera</c> / <c>AssignRenderTexture</c> 側で
        /// in-place 再構成される)。
        /// </para>
        /// </remarks>
        /// <param name="existingSlot">対象 <see cref="DisplayIndex"/> の displacement 前スロット。<c>null</c> 可。</param>
        /// <param name="incomingCamera">新規アサイン対象の Camera (Camera 経路) または <c>null</c> (RT 経路)。</param>
        private void ReleaseMirrorRefForDisplacedSlot(AssignmentSlot existingSlot, Camera incomingCamera)
        {
            if (!(existingSlot is CameraSlot existingCameraSlot))
            {
                return;
            }

            var displacedCamera = existingCameraSlot.Camera;
            if (incomingCamera != null && ReferenceEquals(displacedCamera, incomingCamera))
            {
                return;
            }

            if (_mirrorManager.TryGetHandle(displacedCamera, out _))
            {
                _mirrorManager.OnCameraUnassigned(displacedCamera);
            }
        }

        /// <summary>
        /// 既にアサイン済みの <paramref name="camera"/> × <paramref name="displayIndex"/> 組に対して
        /// ViewportRect を再設定する (タスク 7.1 / 7.2 / Req 4.2 / 4.3 / 4.5 / 4.6)。
        /// </summary>
        /// <remarks>
        /// <para>
        /// 引数検証は「<c>null</c> → Destroyed → ViewportRect 範囲 → アサイン状態」の順で fail-fast し、
        /// いずれかが失敗した時点で <c>Camera.rect</c> およびスロットの <c>ViewportRect</c> を
        /// 一切変更しない (Req 4.3 / 4.6 / 10.1 / 10.3 / 10.8)。検証通過後、対応スロットが
        /// <see cref="CameraSlot"/> でかつ <see cref="ReferenceEquals(object, object)"/> による
        /// 一致であれば <paramref name="viewportRect"/> を <c>Camera.rect</c> へ反映し、
        /// 同じ <see cref="CameraSlot.CameraPath"/> を保持したままスロットを差し替えて
        /// <see cref="CameraSlot.ViewportRect"/> を更新する (Req 4.2 / 4.5)。
        /// </para>
        /// <para>
        /// 「未アサイン」と判定する条件 (タスク 7.2 / Req 4.6) は以下の 3 ケース:
        /// (a) <paramref name="displayIndex"/> にスロットが存在しない、
        /// (b) スロットは存在するが <see cref="RenderTextureSlot"/> である (Camera としては未アサイン)、
        /// (c) スロットが <see cref="CameraSlot"/> だが Camera 参照が一致しない (異なる Camera が割り当てられている)。
        /// いずれの場合も <see cref="InvalidOperationException"/> を投げ、<c>Camera.rect</c> を変更しない。
        /// </para>
        /// <para>
        /// ミラー送出時の挙動 (タスク 9.7 / Req 4.7 / Req 7.7 / D-11):
        /// <paramref name="camera"/> が 2 以上の論理ディスプレイ番号に並行アサインされている
        /// ミラー送出状態下では、<see cref="Camera.rect"/> は中間 <see cref="RenderTexture"/> への
        /// 描画に 1 回だけ適用される。本メソッドを論理番号ごとに繰り返し呼び出しても、
        /// Unity の <see cref="Camera.rect"/> は 1 つしか保持できないため、
        /// 呼び出し順で「最後に適用された値」だけが <see cref="Camera.rect"/> に残る。
        /// 各論理番号スロットの <see cref="CameraSlot.ViewportRect"/> は引き続き独立に更新されるが、
        /// それらはクエリ用メタデータに留まり、ミラー描画中の Rect として「論理番号ごとに異なる
        /// Rect を同時に適用する」効果は得られない (= ミラー送出と画面分割の併用は成立しない)。
        /// </para>
        /// </remarks>
        /// <param name="camera">対象 Camera。<c>null</c> 不可、Destroyed 不可。</param>
        /// <param name="displayIndex">対象アサインの 0 始まり論理ディスプレイ番号。</param>
        /// <param name="viewportRect">新しい ViewportRect。各成分 <c>[0, 1]</c>。</param>
        /// <exception cref="ArgumentNullException"><paramref name="camera"/> が <c>null</c> の場合。</exception>
        /// <exception cref="DestroyedUnityObjectException">
        /// <paramref name="camera"/> が Destroyed 状態の場合。
        /// </exception>
        /// <exception cref="ArgumentOutOfRangeException">
        /// <paramref name="viewportRect"/> のいずれかの成分が <c>[0, 1]</c> 範囲外の場合 (Req 4.3)。
        /// </exception>
        /// <exception cref="InvalidOperationException">
        /// (<paramref name="camera"/>, <paramref name="displayIndex"/>) 組に対応する Camera スロットが
        /// 現時点で存在しない場合 (Req 4.6)。
        /// </exception>
        public void SetViewportRect(Camera camera, int displayIndex, Rect viewportRect)
        {
            // 引数検証共通パイプライン (Req 10.1 / 10.3 / 10.8)。失敗時は内部状態を変更しない。
            AssignmentArgumentValidator.RequireAliveUnityObject(camera, "Camera", nameof(camera));
            AssignmentArgumentValidator.RequireNormalizedViewportRect(viewportRect, nameof(viewportRect));

            // タスク 7.1 (Req 4.2 / 4.5) / タスク 7.2 (Req 4.6):
            // 既存スロットが対象 Camera と一致する場合のみ更新する。
            // ReferenceEquals による参照一致で判定する (Equals オーバーライドに依存しない)。
            // 該当スロットが存在しない / RenderTextureSlot / 異なる Camera のいずれの場合も
            // 「(camera, displayIndex) は未アサイン」とみなし、Camera.rect を変更せずに
            // InvalidOperationException を投げる (Req 4.6 / 10.8 状態 atomic)。
            if (!_slots.TryGet(displayIndex, out var existing)
                || !(existing is CameraSlot existingCameraSlot)
                || !ReferenceEquals(existingCameraSlot.Camera, camera))
            {
                throw new InvalidOperationException(
                    $"Cannot set viewport rect: the (camera, displayIndex={displayIndex}) pair is not currently assigned. Call AssignCamera first.");
            }

            camera.rect = viewportRect;
            _slots.Upsert(new CameraSlot(
                existingCameraSlot.LogicalIndex,
                existingCameraSlot.Camera,
                viewportRect,
                existingCameraSlot.CameraPath));
        }

        /// <inheritdoc />
        /// <remarks>
        /// <para>
        /// 正常経路 (タスク 8.1 / Req 6.1 / 6.2): 内部スロットテーブルに <paramref name="displayIndex"/> の
        /// エントリが存在する場合、<see cref="ISpoutSenderStore.Release(int)"/> を呼んで送出側センダーを
        /// 解放した上で、当該スロットを <see cref="AssignmentSlotTable"/> から削除する。
        /// 削除は <see cref="ISpoutSenderStore.Release(int)"/> 呼び出し後に実施され、
        /// 下位層が例外を投げた場合は内部スロットは未変更のまま例外を再伝播させる契約 (Req 10.5〜10.8) と整合する。
        /// </para>
        /// <para>
        /// 未アサイン論理番号の no-op 契約 (タスク 8.2 / Req 6.3 / design 6.3 row):
        /// 内部スロットテーブルに <paramref name="displayIndex"/> のエントリが存在しない場合、
        /// 本メソッドは即座に正常終了する (no-op)。例外は投げず、
        /// <see cref="ISpoutSenderStore.Release(int)"/> も呼ばず、内部スロット状態を変更しない。
        /// 設計の責務マトリクス (design.md, Req 6.3 行) で「Spout 依存なし」と pin されているため、
        /// 下位層への副作用は一切発生しない。負値や有効集合外の番号であっても、スロット未登録であれば
        /// 同様に no-op となるため、<see cref="DisplayIndexValidator"/> による
        /// 論理番号の有効性検証も実施されない (Provider 非依存)。
        /// 同じ番号に対する Unassign の連続呼び出し (冪等) も本契約の自然な帰結である。
        /// </para>
        /// <para>
        /// 有効集合外論理番号の掃除許可 (タスク 8.3 / Req 6.7 / design line 388):
        /// <paramref name="displayIndex"/> が現時点の <see cref="IDisplayInfoProvider"/> 有効集合に
        /// 含まれていなくても、内部スロットにエントリが存在する限り Unassign は通常通り進行する。
        /// 具体的には、Camera または RenderTexture のアサインが完了した後に
        /// <see cref="IDisplayInfoProvider.GetDisplays"/> の戻り値から該当論理番号が消えた場合
        /// (ホットプラグや構成変更で論理番号が再割当てされたケース) でも、本メソッドは
        /// <see cref="InvalidDisplayIndexException"/> を投げずに <see cref="ISpoutSenderStore.Release(int)"/>
        /// を呼んで送出を停止し、当該スロットを削除する。これは設計上の「掃除を可能にする」要件
        /// (Req 6.7) を実装で実現するためのもので、Unassign 経路では <see cref="DisplayIndexValidator"/>
        /// による有効性検証を実施しない条件分岐 (= Validator を呼ばない設計) によって実現されている。
        /// </para>
        /// </remarks>
        public void Unassign(int displayIndex)
        {
            // タスク 8.3 / Req 6.7 / design line 388:
            // Unassign 経路では論理番号の有効性検証 (DisplayIndexValidator) を迂回する。
            // スロットに登録されている限り、現時点で IDisplayInfoProvider の有効集合外であっても
            // Release を発行しスロットを削除して「掃除」を可能にする。
            if (!_slots.TryGet(displayIndex, out var existing))
            {
                // タスク 8.2 / Req 6.3 / design 6.3 row:
                // 未アサイン論理番号 (スロット未登録) は no-op で正常終了する。
                // ISpoutSenderStore.Release を呼ばず、内部スロット状態を変更せずに即座にリターンする。
                return;
            }

            _spoutSenderStore.Release(displayIndex);

            // タスク 9.6 / Req 7.6: ミラー送出中の Camera スロットを解除した場合、
            // MirrorIntermediateManager の参照カウントを 1 減算する。最後のミラー送出先が
            // 解除された時点 (RefCount = 0 到達) で中間 RT を破棄し、Camera.targetTexture を
            // 退避値 (= ミラー化前の値) に復元する処理は MirrorIntermediateManager 側で実施される。
            // 非ミラー Camera スロット / RenderTextureSlot の場合は MirrorManager にハンドルが
            // 登録されていないため OnCameraUnassigned は no-op として安全に呼び出せる
            // (TryGetHandle による事前ガード)。
            if (existing is CameraSlot cameraSlot
                && _mirrorManager.TryGetHandle(cameraSlot.Camera, out _))
            {
                _mirrorManager.OnCameraUnassigned(cameraSlot.Camera);
            }

            _slots.Remove(displayIndex);
        }

        /// <inheritdoc />
        /// <remarks>
        /// <para>
        /// タスク 10.1 / Req 8.1 / 8.3 / 8.4 / 8.5 / 8.6 / 9.8:
        /// 本メソッドは <see cref="AssignmentSlotTable.Snapshot"/> の不変スナップショットを基に、
        /// 各 <see cref="AssignmentSlot"/> を <see cref="AssignmentRecord"/> へ射影した新しい
        /// <see cref="List{T}"/> を毎回構築して返す。戻り値取得後に <see cref="AssignCamera"/> /
        /// <see cref="AssignRenderTexture"/> / <see cref="Unassign"/> 等で内部状態が変更されても、
        /// 既に返されたコレクションおよび要素 (<see cref="AssignmentRecord"/> は不変) は影響を受けない (Req 8.4)。
        /// </para>
        /// <para>
        /// 要素は <see cref="AssignmentRecord.DisplayIndex"/> 昇順に整列される (
        /// <see cref="IDisplayAssigner.GetCurrentAssignments"/> 契約)。アサインが 1 件も存在しない場合は
        /// 長さ 0 の <see cref="IReadOnlyList{T}"/> を返し、<c>null</c> および例外は返さない (Req 8.3)。
        /// </para>
        /// <para>
        /// <see cref="CameraSlot"/> は <see cref="AssignmentRecord.CameraPath"/> に
        /// <see cref="CameraPathResolver"/> 解決済み文字列 (Req 9.8) を、
        /// <see cref="AssignmentRecord.ViewportRect"/> にスロット保持の
        /// <see cref="UnityEngine.Rect"/>? を <see cref="ViewportRectValue"/>? へ射影した値を設定する。
        /// </para>
        /// <para>
        /// <b>RenderTexture スロットの表現規約 (タスク 10.2 / Req 8.2 / 8.6 / D-10):</b>
        /// <see cref="RenderTextureSlot"/> 由来のレコードは、<see cref="AssignmentRecord.CameraPath"/>
        /// に <c>null</c> を渡して構築される。<see cref="AssignmentRecord"/> のコンストラクタは
        /// <c>null</c> を <see cref="string.Empty"/> に正規化するため、最終的にクエリ結果の
        /// <see cref="AssignmentRecord.CameraPath"/> は <see cref="string.Empty"/> (= <c>""</c>) となる。
        /// 呼び出し側は「<see cref="AssignmentRecord.CameraPath"/> が <see cref="string.IsNullOrEmpty(string)"/>」
        /// を満たすことを以て当該レコードが RenderTexture モード (= 入力種別が <see cref="RenderTexture"/>)
        /// であると判別できる契約とする。<see cref="CameraSlot"/> は必ず非空の
        /// <see cref="CameraPathResolver"/> 解決値を保持する (Req 9.5 / 9.6 / 9.8) ため、
        /// 空文字を以て両モードを排他的に識別可能である。
        /// </para>
        /// <para>
        /// <see cref="RenderTextureSlot"/> 由来レコードの <see cref="AssignmentRecord.ViewportRect"/>
        /// は常に <c>null</c> となる (RenderTexture モードでは <see cref="UnityEngine.Camera.rect"/>
        /// 概念が成立せず ViewportRect を保持しない、Req 3.3 / D-9)。
        /// <see cref="AssignmentRecord.SenderName"/> も常に <c>null</c> として返却され、
        /// 呼び出し側は <see cref="SenderNamingPolicy"/> 既定テンプレートでセンダー名を解決する
        /// (本 spec ではセンダー名上書きをクエリ結果に露出しない、Req 8.6 / D-10)。
        /// </para>
        /// <para>
        /// なお、<see cref="IDisplayAssigner.AssignRenderTexture"/> で追加されたアサインは
        /// <c>IAssignmentStore</c> による永続化対象外である (FR-07 / 0.1.0 では Camera のみ永続化)。
        /// 本クエリ結果に RenderTexture モードレコードが含まれていても、永続化層側が
        /// <see cref="AssignmentRecord.CameraPath"/> の空判定で除外することを前提とする。
        /// </para>
        /// </remarks>
        public IReadOnlyList<AssignmentRecord> GetCurrentAssignments()
        {
            var slots = _slots.Snapshot();
            var records = new List<AssignmentRecord>(slots.Count);
            foreach (var slot in slots)
            {
                if (slot is CameraSlot cameraSlot)
                {
                    ViewportRectValue? viewport = cameraSlot.ViewportRect.HasValue
                        ? new ViewportRectValue(
                            cameraSlot.ViewportRect.Value.x,
                            cameraSlot.ViewportRect.Value.y,
                            cameraSlot.ViewportRect.Value.width,
                            cameraSlot.ViewportRect.Value.height)
                        : (ViewportRectValue?)null;
                    records.Add(new AssignmentRecord(
                        cameraSlot.CameraPath,
                        cameraSlot.LogicalIndex,
                        viewport,
                        null));
                }
                else
                {
                    records.Add(new AssignmentRecord(
                        null,
                        slot.LogicalIndex,
                        null,
                        null));
                }
            }
            records.Sort((a, b) => a.DisplayIndex.CompareTo(b.DisplayIndex));
            return records;
        }

        /// <summary>
        /// 全アサインスロットの Release 連動および中間 RT の解放を行う終端処理 (タスク 11.2 / Req 7.6 / 11.5)。
        /// </summary>
        /// <remarks>
        /// <para>
        /// 連動解放 (Req 11.5 / design line 213-223): 現時点で登録されている全 <see cref="AssignmentSlot"/> に対して
        /// <see cref="ISpoutSenderStore.Release(int)"/> を呼び、続いて
        /// <see cref="MirrorIntermediateManager.Dispose"/> を呼び出して全中間
        /// <see cref="RenderTexture"/> を破棄する (各 Camera の <see cref="Camera.targetTexture"/> は
        /// ミラー化前の値に復元される)。<see cref="ISpoutSenderStore"/> 自身の <c>Dispose</c> は呼ばない
        /// (オーナーシップは外部 / R-D / design line 231)。
        /// </para>
        /// <para>
        /// 冪等性 (Req 11.5): 複数回呼び出しても例外を投げず、2 回目以降は
        /// <see cref="ISpoutSenderStore.Release(int)"/> を再実行しない。1 回目の終了直後に
        /// <c>_disposed</c> フラグが <c>true</c> へ遷移し、以降の呼び出しは即座に no-op で帰る。
        /// </para>
        /// <para>
        /// ベストエフォート継続 (design line 745 / spout-sender-integration Req 5.6 整合):
        /// Dispose 中に下位層 <see cref="ISpoutSenderStore.Release(int)"/> が例外を投げた場合は
        /// <see cref="Debug.LogError"/> で記録し、残りの論理番号に対する解放処理を継続する。
        /// 中間 RT の破棄も <see cref="MirrorIntermediateManager"/> 側で個別 try-catch されており、
        /// 1 件の失敗が他の解放処理を阻害しない。
        /// </para>
        /// </remarks>
        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }
            _disposed = true;

            // 全アサインスロットに対して Release を発行する (Req 11.5 / design line 219)。
            // Snapshot は新規 List を返すため、列挙中に内部 _slots を変更しても安全。
            // 下位層が例外を投げてもベストエフォートで継続する (design line 745)。
            var slots = _slots.Snapshot();
            for (var i = 0; i < slots.Count; i++)
            {
                var slot = slots[i];
                try
                {
                    _spoutSenderStore.Release(slot.LogicalIndex);
                }
                catch (Exception ex)
                {
                    Debug.LogError(
                        $"[DisplayAssigner] Failed to release sender for displayIndex={slot.LogicalIndex}: {ex}");
                }
            }

            // 中間 RT の破棄および Camera.targetTexture の復元 (Req 7.6)。
            // MirrorIntermediateManager.Dispose は内部で個別 try-catch する設計のため、
            // ここでは追加のラップは不要。
            _mirrorManager.Dispose();
        }
    }
}
