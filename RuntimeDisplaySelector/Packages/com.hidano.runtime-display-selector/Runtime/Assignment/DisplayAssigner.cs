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
        }

        /// <inheritdoc />
        public void AssignCamera(Camera camera, int displayIndex, Rect? viewportRect = null)
        {
            throw new NotImplementedException();
        }

        /// <inheritdoc />
        public void AssignRenderTexture(RenderTexture texture, int displayIndex)
        {
            throw new NotImplementedException();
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
