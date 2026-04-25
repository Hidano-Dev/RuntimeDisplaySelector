using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using UnityEngine;

namespace Hidano.RuntimeDisplaySelector.Persistence.Tests.Fakes
{
    /// <summary>
    /// テスト専用の <see cref="IDisplayAssigner"/> 実装。
    /// <see cref="AssignCamera"/> / <see cref="AssignRenderTexture"/> / <see cref="Unassign"/>
    /// の呼び出し履歴を順序維持で記録し、任意のメソッドで例外を投げる失敗モードを持つ
    /// (assignment-persistence タスク 1.2 / Req 6.6, 9.3 の検証用)。
    /// </summary>
    /// <remarks>
    /// <para>
    /// JsonAssignmentStore の Restore ループから呼び出される <see cref="AssignCamera"/> の
    /// 引数 (Camera, displayIndex, viewportRect) を順序維持でキャプチャすることで、
    /// ViewportRect の有無やパーシャル失敗時の挙動を検証する用途を想定する。
    /// </para>
    /// <para>
    /// 本クラスは Tests アセンブリ
    /// (<c>Hidano.RuntimeDisplaySelector.Persistence.Tests</c>) に閉じており、
    /// Runtime 公開 API サーフェスには出現しない (Req 11.4)。
    /// </para>
    /// </remarks>
    public sealed class InMemoryDisplayAssigner : IDisplayAssigner
    {
        /// <summary>呼び出し種別。</summary>
        public enum CallKind
        {
            /// <see cref="IDisplayAssigner.AssignCamera"/>
            AssignCamera,

            /// <see cref="IDisplayAssigner.AssignRenderTexture"/>
            AssignRenderTexture,

            /// <see cref="IDisplayAssigner.Unassign"/>
            Unassign,
        }

        /// <summary>
        /// <see cref="IDisplayAssigner"/> 各メソッドの呼び出し記録。
        /// </summary>
        public readonly struct Call
        {
            public Call(CallKind kind, Camera camera, RenderTexture texture, int displayIndex, Rect? viewportRect)
            {
                Kind = kind;
                Camera = camera;
                RenderTexture = texture;
                DisplayIndex = displayIndex;
                ViewportRect = viewportRect;
            }

            public CallKind Kind { get; }

            public Camera Camera { get; }

            public RenderTexture RenderTexture { get; }

            public int DisplayIndex { get; }

            public Rect? ViewportRect { get; }
        }

        private readonly List<Call> _calls = new List<Call>();
        private readonly List<AssignmentRecord> _currentAssignments = new List<AssignmentRecord>();

        private Func<Camera, int, Rect?, Exception> _assignCameraExceptionFactory;
        private Func<RenderTexture, int, Exception> _assignRenderTextureExceptionFactory;
        private Func<int, Exception> _unassignExceptionFactory;

        /// <summary>
        /// 観測された呼び出し履歴 (呼び出し順)。
        /// </summary>
        public IReadOnlyList<Call> Calls => new ReadOnlyCollection<Call>(_calls);

        /// <summary>
        /// <see cref="GetCurrentAssignments"/> が返す既定スナップショットを差し替える。
        /// </summary>
        /// <param name="records">列挙対象の <see cref="AssignmentRecord"/> 集合。<c>null</c> 不可。</param>
        public void ConfigureCurrentAssignments(IEnumerable<AssignmentRecord> records)
        {
            if (records == null)
            {
                throw new ArgumentNullException(nameof(records));
            }

            _currentAssignments.Clear();
            _currentAssignments.AddRange(records);
        }

        /// <summary>
        /// <see cref="AssignCamera"/> 呼び出し時に投げる例外を任意レコード単位で決定するファクトリを設定する。
        /// 戻り値が <c>null</c> の場合は例外を投げない。
        /// </summary>
        public void ConfigureAssignCameraException(Func<Camera, int, Rect?, Exception> factory)
        {
            _assignCameraExceptionFactory = factory;
        }

        /// <summary>
        /// <see cref="AssignRenderTexture"/> 呼び出し時に投げる例外を任意レコード単位で決定するファクトリを設定する。
        /// </summary>
        public void ConfigureAssignRenderTextureException(Func<RenderTexture, int, Exception> factory)
        {
            _assignRenderTextureExceptionFactory = factory;
        }

        /// <summary>
        /// <see cref="Unassign"/> 呼び出し時に投げる例外を任意レコード単位で決定するファクトリを設定する。
        /// </summary>
        public void ConfigureUnassignException(Func<int, Exception> factory)
        {
            _unassignExceptionFactory = factory;
        }

        /// <summary>
        /// 呼び出し履歴のみをクリアする。設定済みの列挙結果と例外ファクトリは保持される。
        /// </summary>
        public void ResetRecording()
        {
            _calls.Clear();
        }

        /// <inheritdoc />
        public void AssignCamera(Camera camera, int displayIndex, Rect? viewportRect = null)
        {
            _calls.Add(new Call(CallKind.AssignCamera, camera, null, displayIndex, viewportRect));

            var ex = _assignCameraExceptionFactory?.Invoke(camera, displayIndex, viewportRect);
            if (ex != null)
            {
                throw ex;
            }
        }

        /// <inheritdoc />
        public void AssignRenderTexture(RenderTexture texture, int displayIndex)
        {
            _calls.Add(new Call(CallKind.AssignRenderTexture, null, texture, displayIndex, null));

            var ex = _assignRenderTextureExceptionFactory?.Invoke(texture, displayIndex);
            if (ex != null)
            {
                throw ex;
            }
        }

        /// <inheritdoc />
        public void Unassign(int displayIndex)
        {
            _calls.Add(new Call(CallKind.Unassign, null, null, displayIndex, null));

            var ex = _unassignExceptionFactory?.Invoke(displayIndex);
            if (ex != null)
            {
                throw ex;
            }
        }

        /// <inheritdoc />
        public IReadOnlyList<AssignmentRecord> GetCurrentAssignments()
        {
            return new ReadOnlyCollection<AssignmentRecord>(new List<AssignmentRecord>(_currentAssignments));
        }
    }
}
