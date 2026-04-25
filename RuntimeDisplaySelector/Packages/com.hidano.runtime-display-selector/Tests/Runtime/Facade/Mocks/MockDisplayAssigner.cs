using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using UnityEngine;

namespace Hidano.RuntimeDisplaySelector.Tests.Facade.Mocks
{
    /// <summary>
    /// Facade EditMode テスト用の <see cref="IDisplayAssigner"/> モック (IDisposable 未実装版)。
    /// </summary>
    /// <remarks>
    /// <para>
    /// <see cref="AssignCamera"/> / <see cref="AssignRenderTexture"/> / <see cref="Unassign"/> /
    /// <see cref="GetCurrentAssignments"/> の呼び出しを履歴に残し、各メソッドが投げる例外と
    /// <see cref="GetCurrentAssignments"/> の戻り値スナップショットを差し替え可能にする。
    /// </para>
    /// </remarks>
    public class MockDisplayAssigner : IDisplayAssigner
    {
        private readonly List<AssignmentRecord> _currentAssignments = new List<AssignmentRecord>();

        public MockDisplayAssigner()
        {
            Recorder = new MockCallRecorder();
        }

        public MockCallRecorder Recorder { get; }

        public Func<Camera, int, Rect?, Exception> AssignCameraExceptionFactory { get; set; }

        public Func<RenderTexture, int, Exception> AssignRenderTextureExceptionFactory { get; set; }

        public Func<int, Exception> UnassignExceptionFactory { get; set; }

        public void ConfigureCurrentAssignments(IEnumerable<AssignmentRecord> records)
        {
            if (records == null)
            {
                throw new ArgumentNullException(nameof(records));
            }

            _currentAssignments.Clear();
            _currentAssignments.AddRange(records);
        }

        public void AssignCamera(Camera camera, int displayIndex, Rect? viewportRect = null)
        {
            Recorder.Record(nameof(AssignCamera), camera, displayIndex, viewportRect);

            var ex = AssignCameraExceptionFactory?.Invoke(camera, displayIndex, viewportRect);
            if (ex != null)
            {
                throw ex;
            }
        }

        public void AssignRenderTexture(RenderTexture texture, int displayIndex)
        {
            Recorder.Record(nameof(AssignRenderTexture), texture, displayIndex);

            var ex = AssignRenderTextureExceptionFactory?.Invoke(texture, displayIndex);
            if (ex != null)
            {
                throw ex;
            }
        }

        public void Unassign(int displayIndex)
        {
            Recorder.Record(nameof(Unassign), displayIndex);

            var ex = UnassignExceptionFactory?.Invoke(displayIndex);
            if (ex != null)
            {
                throw ex;
            }
        }

        public IReadOnlyList<AssignmentRecord> GetCurrentAssignments()
        {
            Recorder.Record(nameof(GetCurrentAssignments));
            return new ReadOnlyCollection<AssignmentRecord>(new List<AssignmentRecord>(_currentAssignments));
        }
    }

    /// <summary>
    /// <see cref="MockDisplayAssigner"/> に <see cref="IDisposable"/> を加えた変種 (Req 12.1 動的判定テスト用)。
    /// </summary>
    public sealed class DisposableMockDisplayAssigner : MockDisplayAssigner, IDisposable
    {
        private readonly MockDisposeRecorder _disposeRecorder;
        private readonly string _label;

        public DisposableMockDisplayAssigner(MockDisposeRecorder disposeRecorder, string label = "Assigner")
        {
            _disposeRecorder = disposeRecorder ?? throw new ArgumentNullException(nameof(disposeRecorder));
            _label = label ?? throw new ArgumentNullException(nameof(label));
        }

        public bool DisposeCalled { get; private set; }

        public Func<Exception> DisposeExceptionFactory { get; set; }

        public void Dispose()
        {
            DisposeCalled = true;
            _disposeRecorder.Record(_label);
            Recorder.Record(nameof(Dispose));

            var ex = DisposeExceptionFactory?.Invoke();
            if (ex != null)
            {
                throw ex;
            }
        }
    }
}
