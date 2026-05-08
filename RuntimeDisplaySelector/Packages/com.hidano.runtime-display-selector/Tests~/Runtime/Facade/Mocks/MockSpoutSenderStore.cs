using System;
using System.Collections.Generic;
using UnityEngine;

namespace Hidano.RuntimeDisplaySelector.Tests.Facade.Mocks
{
    /// <summary>
    /// Facade EditMode テスト用の <see cref="ISpoutSenderStore"/> モック (IDisposable 未実装版)。
    /// </summary>
    /// <remarks>
    /// <para>
    /// AssignCamera / AssignRenderTexture / Release / ReleaseAll / Contains の各呼び出しを履歴に残し、
    /// <see cref="Contains"/> の戻り値判定に用いる「保有中の displayIndex 集合」を内部状態として持つ。
    /// </para>
    /// <para>
    /// IDisposable 判定の動的切替を行うため、Disposable 版は <see cref="DisposableMockSpoutSenderStore"/> として分離する。
    /// </para>
    /// </remarks>
    public class MockSpoutSenderStore : ISpoutSenderStore
    {
        private readonly HashSet<int> _heldIndexes = new HashSet<int>();

        public MockSpoutSenderStore()
        {
            Recorder = new MockCallRecorder();
        }

        public MockCallRecorder Recorder { get; }

        public Func<int, string, Camera, Exception> AssignCameraExceptionFactory { get; set; }

        public Func<int, string, RenderTexture, Exception> AssignRenderTextureExceptionFactory { get; set; }

        public Func<int, Exception> ReleaseExceptionFactory { get; set; }

        public Func<Exception> ReleaseAllExceptionFactory { get; set; }

        public Func<int, bool?> ContainsOverride { get; set; }

        public IReadOnlyCollection<int> HeldIndexes => _heldIndexes;

        public void AssignCamera(int displayIndex, string senderName, Camera camera)
        {
            Recorder.Record(nameof(AssignCamera), displayIndex, senderName, camera);
            _heldIndexes.Add(displayIndex);

            var ex = AssignCameraExceptionFactory?.Invoke(displayIndex, senderName, camera);
            if (ex != null)
            {
                throw ex;
            }
        }

        public void AssignRenderTexture(int displayIndex, string senderName, RenderTexture texture)
        {
            Recorder.Record(nameof(AssignRenderTexture), displayIndex, senderName, texture);
            _heldIndexes.Add(displayIndex);

            var ex = AssignRenderTextureExceptionFactory?.Invoke(displayIndex, senderName, texture);
            if (ex != null)
            {
                throw ex;
            }
        }

        public void Release(int displayIndex)
        {
            Recorder.Record(nameof(Release), displayIndex);
            _heldIndexes.Remove(displayIndex);

            var ex = ReleaseExceptionFactory?.Invoke(displayIndex);
            if (ex != null)
            {
                throw ex;
            }
        }

        public void ReleaseAll()
        {
            Recorder.Record(nameof(ReleaseAll));
            _heldIndexes.Clear();

            var ex = ReleaseAllExceptionFactory?.Invoke();
            if (ex != null)
            {
                throw ex;
            }
        }

        public bool Contains(int displayIndex)
        {
            Recorder.Record(nameof(Contains), displayIndex);

            var overridden = ContainsOverride?.Invoke(displayIndex);
            if (overridden.HasValue)
            {
                return overridden.Value;
            }

            return _heldIndexes.Contains(displayIndex);
        }

        /// <summary>
        /// Facade <c>SenderNamingPolicy</c> setter (タスク 6.3 / Req 7.2) が Awake 完了後に下位層へ
        /// ポリシー差し替えを伝播する経路を観測するための mock 固有 API。
        /// <see cref="ISpoutSenderStore"/> 抽象には含まれず、Facade 側がリフレクションで本メソッドを
        /// 解決して呼び出す前提で公開する (production 具象 <c>KlakSpoutSenderStore</c> が同名メソッドを
        /// 公開した場合は実体に伝播し、未公開の場合は no-op となる)。
        /// </summary>
        /// <param name="policy">新しいセンダー名ポリシー。<c>null</c> も観測対象として記録する。</param>
        public void UpdateNamingPolicy(SenderNamingPolicy policy)
        {
            Recorder.Record(nameof(UpdateNamingPolicy), policy);
        }
    }

    /// <summary>
    /// <see cref="MockSpoutSenderStore"/> に <see cref="IDisposable"/> を加えた変種 (Req 12.1 動的判定テスト用)。
    /// </summary>
    public sealed class DisposableMockSpoutSenderStore : MockSpoutSenderStore, IDisposable
    {
        private readonly MockDisposeRecorder _disposeRecorder;
        private readonly string _label;

        public DisposableMockSpoutSenderStore(MockDisposeRecorder disposeRecorder, string label = "SenderStore")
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
