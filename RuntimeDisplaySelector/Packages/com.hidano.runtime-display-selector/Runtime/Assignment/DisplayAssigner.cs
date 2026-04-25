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

        /// <inheritdoc />
        public void AssignCamera(Camera camera, int displayIndex, Rect? viewportRect = null)
        {
            // 引数検証共通パイプライン (Req 1.5 / 1.6 / 2.6 / 2.7 / 4.3 / 5.3 / 10.1 / 10.3 / 10.8)。
            // 検証順序は「null → Destroyed → 論理番号 → ViewportRect 範囲」で先行させ、
            // いずれかが失敗した時点で ISpoutSenderStore を一切呼ばない (Req 10.8)。
            AssignmentArgumentValidator.RequireAliveUnityObject(camera, "Camera", nameof(camera));
            DisplayIndexValidator.Validate(_displayInfoProvider, displayIndex, nameof(displayIndex));
            if (viewportRect.HasValue)
            {
                AssignmentArgumentValidator.RequireNormalizedViewportRect(
                    viewportRect.Value, nameof(viewportRect));
            }

            // 検証通過後の正常経路 (タスク 5.1 / 5.2 / 5.3)。
            // センダー名の解決は SenderNamingPolicy.Default に委譲し (Req 2.2 / FR-04)、
            // CameraPath は CameraPathResolver で解決して内部スロットへ転写する (Req 9.8)。
            // ViewportRect 未指定 (null) の場合は Camera.rect を変更しない (Req 2.4 / D-8)、
            // 明示指定時は Camera.rect へ代入し、同時にスロットにも保存する (Req 2.3 / 4.1 / 4.2)。
            var senderName = _senderNamingPolicy.Resolve(displayIndex);
            var cameraPath = CameraPathResolver.Resolve(camera);

            // タスク 5.3 / 6.2 / Req 4.4 / 6.4 / 3.7 (design line 230): 既存スロットの種別差分を
            // 検出し、新規 AssignCamera より先行して ISpoutSenderStore.Release(index) を発行する。
            //   - 既存が CameraSlot かつ別 Camera: Camera 差し替え (Req 4.4 / 6.4)
            //   - 既存が RenderTextureSlot:        RT→Camera モード切替 (Req 6.4 / design 230)
            //   - 既存が CameraSlot かつ同 Camera: 重複アサインのため Release は発行しない
            //                                      (タスク 8.4 で扱う ViewportRect のみ更新経路)
            // 各 Camera.rect は独立に保持され、旧スロットの Camera 参照は
            // AssignmentSlotTable.Upsert によって副次インデックスからも自動的に除外される。
            if (_slots.TryGet(displayIndex, out var existing))
            {
                var needsRelease =
                    (existing is CameraSlot existingCameraSlot
                        && !ReferenceEquals(existingCameraSlot.Camera, camera))
                    || existing is RenderTextureSlot;
                if (needsRelease)
                {
                    _spoutSenderStore.Release(displayIndex);
                }
            }

            _spoutSenderStore.AssignCamera(displayIndex, senderName, camera);

            if (viewportRect.HasValue)
            {
                camera.rect = viewportRect.Value;
            }

            _slots.Upsert(new CameraSlot(displayIndex, camera, viewportRect, cameraPath));
        }

        /// <inheritdoc />
        public void AssignRenderTexture(RenderTexture texture, int displayIndex)
        {
            // 引数検証共通パイプライン (Req 1.5 / 1.6 / 3.5 / 3.6 / 5.3 / 10.1 / 10.3 / 10.8)。
            // RenderTexture モードでは ViewportRect を受け付けない (Req 3.3 / D-9) ため
            // 範囲検証は対象外。シグネチャに Rect が存在しないことで型レベルでも保証される。
            AssignmentArgumentValidator.RequireAliveUnityObject(texture, "RenderTexture", nameof(texture));
            DisplayIndexValidator.Validate(_displayInfoProvider, displayIndex, nameof(displayIndex));

            // 検証通過後の正常経路 (タスク 6.1 / 6.2)。センダー名解決は SenderNamingPolicy.Default に
            // 委譲し (Req 3.2 / FR-04)、ISpoutSenderStore.AssignRenderTexture へ転送する
            // (spout-sender-integration Req 4)。内部スロットは RenderTextureSlot として登録され
            // (Req 3.4)、AssignmentSlotTable.Upsert によって既存 Camera スロットが存在した場合の
            // Camera 副次インデックスの整合性 (排他性) も自動的に維持される (Req 7.5 / 8.4)。
            //
            // タスク 6.2 / Req 3.7 / 6.4 (design line 230): 既存スロットが Camera モードの場合は
            // Camera→RT モード切替に該当するため、新規 AssignRenderTexture より先行して
            // ISpoutSenderStore.Release(index) を発行する。同一 RenderTexture インスタンスへの
            // 重複アサイン抑止 / 別 RT への差し替え時の Release 先行は本タスクのスコープ外
            // (本タスクは「Camera/RT モード切替」のみを扱う)。
            var senderName = _senderNamingPolicy.Resolve(displayIndex);
            if (_slots.TryGet(displayIndex, out var existing) && existing is CameraSlot)
            {
                _spoutSenderStore.Release(displayIndex);
            }

            _spoutSenderStore.AssignRenderTexture(displayIndex, senderName, texture);
            _slots.Upsert(new RenderTextureSlot(displayIndex, texture));
        }

        /// <inheritdoc />
        public void Unassign(int displayIndex)
        {
            throw new NotImplementedException();
        }

        /// <inheritdoc />
        public IReadOnlyList<AssignmentRecord> GetCurrentAssignments()
        {
            throw new NotImplementedException();
        }

        /// <inheritdoc />
        public void Dispose()
        {
            throw new NotImplementedException();
        }
    }
}
