using System;
using System.Collections.Generic;
using UnityEngine;

namespace Hidano.RuntimeDisplaySelector
{
    /// <summary>
    /// 論理ディスプレイ番号 → <see cref="AssignmentSlot"/> の主辞書と、
    /// Camera インスタンス → 論理番号集合の副次インデックスを併せ持つ内部状態テーブル (タスク 4.1)。
    /// </summary>
    /// <remarks>
    /// <para>
    /// Camera スロットと RenderTexture スロットは同一論理番号に対して排他的に保持される
    /// (Req 7.5 / 8.4)。<see cref="Upsert"/> で別種別が上書きされた場合、副次インデックス
    /// (Camera → 論理番号集合) からも当該番号が確実に外され、整合性が保たれる。
    /// </para>
    /// <para>
    /// 副次インデックスは「同一 Camera が複数論理番号にアサインされているか」のミラー検知 (Req 7.1)
    /// を O(1) で判定するために維持される。
    /// </para>
    /// <para>
    /// 本テーブルは Unity メインスレッド専用の利用を契約とし、ロックを持たない
    /// (<see cref="ISpoutSenderStore"/> / <see cref="IDisplayInfoProvider"/> も同前提)。
    /// </para>
    /// </remarks>
    internal sealed class AssignmentSlotTable
    {
        private readonly Dictionary<int, AssignmentSlot> _byIndex = new Dictionary<int, AssignmentSlot>();
        private readonly Dictionary<Camera, HashSet<int>> _byCamera = new Dictionary<Camera, HashSet<int>>();

        /// <summary>現在登録されている論理ディスプレイ番号スロットの総数。</summary>
        public int Count => _byIndex.Count;

        /// <summary>
        /// 指定論理番号に対応する <see cref="AssignmentSlot"/> を取得する。
        /// </summary>
        /// <param name="logicalIndex">取得対象の論理ディスプレイ番号。</param>
        /// <param name="slot">該当スロット。存在しない場合は <c>null</c>。</param>
        /// <returns>該当スロットが存在する場合 <c>true</c>。</returns>
        public bool TryGet(int logicalIndex, out AssignmentSlot slot)
        {
            return _byIndex.TryGetValue(logicalIndex, out slot);
        }

        /// <summary>
        /// 指定スロットを論理番号キーで挿入または上書きする。既存スロットが Camera モードであった場合、
        /// 副次インデックスから当該番号を取り除いてから新スロットを格納する (排他性 / 整合性担保)。
        /// </summary>
        /// <param name="slot">登録対象スロット。<c>null</c> 不可。</param>
        /// <exception cref="ArgumentNullException"><paramref name="slot"/> が <c>null</c> の場合。</exception>
        public void Upsert(AssignmentSlot slot)
        {
            if (slot == null)
            {
                throw new ArgumentNullException(nameof(slot));
            }

            if (_byIndex.TryGetValue(slot.LogicalIndex, out var existing) && existing is CameraSlot existingCameraSlot)
            {
                RemoveFromCameraReverseIndex(existingCameraSlot.Camera, slot.LogicalIndex);
            }

            _byIndex[slot.LogicalIndex] = slot;

            if (slot is CameraSlot cameraSlot)
            {
                if (!_byCamera.TryGetValue(cameraSlot.Camera, out var set))
                {
                    set = new HashSet<int>();
                    _byCamera[cameraSlot.Camera] = set;
                }
                set.Add(slot.LogicalIndex);
            }
        }

        /// <summary>
        /// 指定論理番号のスロットを削除する。Camera スロットの場合は副次インデックスからも除外する。
        /// </summary>
        /// <param name="logicalIndex">削除対象の論理ディスプレイ番号。</param>
        /// <returns>該当スロットが存在し削除された場合 <c>true</c>、未登録の場合 <c>false</c>。</returns>
        public bool Remove(int logicalIndex)
        {
            if (!_byIndex.TryGetValue(logicalIndex, out var existing))
            {
                return false;
            }

            _byIndex.Remove(logicalIndex);

            if (existing is CameraSlot cameraSlot)
            {
                RemoveFromCameraReverseIndex(cameraSlot.Camera, logicalIndex);
            }

            return true;
        }

        /// <summary>
        /// 指定 Camera が現在アサインされている論理ディスプレイ番号集合を返す。
        /// 同一 Camera が複数論理番号にアサインされているか (ミラー検知) の判定に用いる (Req 7.1)。
        /// </summary>
        /// <param name="camera">対象 Camera。<c>null</c> 不可。</param>
        /// <returns>論理番号集合。未アサインの場合は空コレクション。</returns>
        /// <exception cref="ArgumentNullException"><paramref name="camera"/> が <c>null</c> の場合。</exception>
        public IReadOnlyCollection<int> GetCameraLogicalIndexes(Camera camera)
        {
            if (ReferenceEquals(camera, null))
            {
                throw new ArgumentNullException(nameof(camera));
            }

            if (_byCamera.TryGetValue(camera, out var set))
            {
                return set;
            }

            return Array.Empty<int>();
        }

        /// <summary>
        /// 現在のスロット集合の不変スナップショットを新規 <see cref="List{T}"/> として返す。
        /// 戻り値取得後に内部状態が変更されても、返されたコレクションは影響を受けない (Req 8.4)。
        /// </summary>
        /// <returns>スナップショット時点の全 <see cref="AssignmentSlot"/>。順序は保証しない。</returns>
        public IReadOnlyList<AssignmentSlot> Snapshot()
        {
            var list = new List<AssignmentSlot>(_byIndex.Count);
            foreach (var entry in _byIndex)
            {
                list.Add(entry.Value);
            }
            return list;
        }

        private void RemoveFromCameraReverseIndex(Camera camera, int logicalIndex)
        {
            if (_byCamera.TryGetValue(camera, out var set))
            {
                set.Remove(logicalIndex);
                if (set.Count == 0)
                {
                    _byCamera.Remove(camera);
                }
            }
        }
    }
}
