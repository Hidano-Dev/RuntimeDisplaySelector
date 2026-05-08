using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace Hidano.RuntimeDisplaySelector.Tests.Facade.Mocks
{
    /// <summary>
    /// Facade EditMode テスト用の <see cref="IDisplayInfoProvider"/> モック (IDisposable 未実装版)。
    /// <see cref="GetDisplays"/> の呼び出し履歴を記録し、戻り値および例外発生有無をテストから差し替え可能にする。
    /// </summary>
    /// <remarks>
    /// <para>
    /// 本クラスは <see cref="IDisposable"/> を実装しない。<see cref="DisposableMockDisplayInfoProvider"/>
    /// と対で使い分けることで、Req 12.1 の <c>is IDisposable</c> 動的判定テストを可能にする。
    /// </para>
    /// <para>
    /// 呼び出し履歴は <see cref="Recorder"/> 経由で読み取り、戻り値は <see cref="ConfigureDisplays"/> で差し替え可能。
    /// </para>
    /// </remarks>
    public class MockDisplayInfoProvider : IDisplayInfoProvider
    {
        private IReadOnlyList<DisplayInfo> _displays;
        private Func<Exception> _getDisplaysExceptionFactory;

        public MockDisplayInfoProvider()
        {
            _displays = Array.Empty<DisplayInfo>();
            Recorder = new MockCallRecorder();
        }

        public MockCallRecorder Recorder { get; }

        public void ConfigureDisplays(IEnumerable<DisplayInfo> displays)
        {
            if (displays == null)
            {
                throw new ArgumentNullException(nameof(displays));
            }

            _displays = new ReadOnlyCollection<DisplayInfo>(new List<DisplayInfo>(displays));
        }

        public void ConfigureGetDisplaysException(Func<Exception> factory)
        {
            _getDisplaysExceptionFactory = factory;
        }

        public IReadOnlyList<DisplayInfo> GetDisplays()
        {
            Recorder.Record(nameof(GetDisplays));

            var ex = _getDisplaysExceptionFactory?.Invoke();
            if (ex != null)
            {
                throw ex;
            }

            return _displays;
        }
    }

    /// <summary>
    /// <see cref="MockDisplayInfoProvider"/> に <see cref="IDisposable"/> 実装を加えた変種。
    /// Facade の Dispose チェーンで動的に <c>is IDisposable</c> 判定された際にのみ Dispose が呼ばれることを
    /// 観測するため、<see cref="MockDisposeRecorder"/> 共有ロガーへ自身のラベルを追記する。
    /// </summary>
    public sealed class DisposableMockDisplayInfoProvider : MockDisplayInfoProvider, IDisposable
    {
        private readonly MockDisposeRecorder _disposeRecorder;
        private readonly string _label;

        public DisposableMockDisplayInfoProvider(MockDisposeRecorder disposeRecorder, string label = "DisplayInfoProvider")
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
