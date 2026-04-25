using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace Hidano.RuntimeDisplaySelector.Tests.Facade.Mocks
{
    /// <summary>
    /// Facade EditMode テスト用の <see cref="IAssignmentStore"/> モック (IDisposable 未実装版)。
    /// </summary>
    /// <remarks>
    /// <para>
    /// <see cref="Save"/> / <see cref="Load"/> の呼び出しを履歴に残し、Load の戻り値をテストから差し替え可能にする。
    /// 加えて、<see cref="JsonAssignmentStore"/> 具象が公開している <c>RestoreResult Restore(string)</c>
    /// と等価な <see cref="Restore"/> メソッドを mock 固有 API として提供し、Facade 側 Restore 経路の
    /// 統合テスト (Req 11.x) で <see cref="RestoreResult"/> を任意に差し替えられるようにする。
    /// </para>
    /// <para>
    /// IDisposable 実装の有無を切り替えるため、Disposable 版は <see cref="DisposableMockAssignmentStore"/> として分離する。
    /// </para>
    /// </remarks>
    public class MockAssignmentStore : IAssignmentStore
    {
        private IReadOnlyList<AssignmentRecord> _loadedRecords =
            new ReadOnlyCollection<AssignmentRecord>(Array.Empty<AssignmentRecord>());

        private RestoreResult _restoreResult = new RestoreResult(0, 0, true);

        private bool _saveReturnValue = true;

        public MockAssignmentStore()
        {
            Recorder = new MockCallRecorder();
        }

        public MockCallRecorder Recorder { get; }

        public Func<IReadOnlyList<AssignmentRecord>, string, Exception> SaveExceptionFactory { get; set; }

        public Func<string, Exception> LoadExceptionFactory { get; set; }

        public Func<string, Exception> RestoreExceptionFactory { get; set; }

        public void ConfigureLoadedRecords(IEnumerable<AssignmentRecord> records)
        {
            if (records == null)
            {
                throw new ArgumentNullException(nameof(records));
            }

            _loadedRecords = new ReadOnlyCollection<AssignmentRecord>(new List<AssignmentRecord>(records));
        }

        public void ConfigureRestoreResult(RestoreResult result)
        {
            _restoreResult = result;
        }

        /// <summary>
        /// Facade <c>SaveAssignments</c> 経路 (タスク 6.2 / Req 7.6) が <c>JsonAssignmentStore.Save</c> 具象が公開する
        /// <c>bool Save(IReadOnlyList&lt;AssignmentRecord&gt;, string)</c> オーバーロードと等価な mock API を必要とするため、
        /// 本 mock の <see cref="Save(IReadOnlyList{AssignmentRecord}, string)"/> は <c>bool</c> 戻り値版を公開し、
        /// 戻り値を <see cref="ConfigureSaveResult"/> で差し替えられる。<see cref="IAssignmentStore.Save"/> は
        /// 明示インターフェース実装で本メソッドへ委譲する (<c>JsonAssignmentStore</c> と同パターン)。
        /// </summary>
        public void ConfigureSaveResult(bool result)
        {
            _saveReturnValue = result;
        }

        public bool Save(IReadOnlyList<AssignmentRecord> records, string path = null)
        {
            Recorder.Record(nameof(Save), records, path);

            var ex = SaveExceptionFactory?.Invoke(records, path);
            if (ex != null)
            {
                throw ex;
            }

            return _saveReturnValue;
        }

        void IAssignmentStore.Save(IReadOnlyList<AssignmentRecord> records, string path)
            => Save(records, path);

        public IReadOnlyList<AssignmentRecord> Load(string path = null)
        {
            Recorder.Record(nameof(Load), path);

            var ex = LoadExceptionFactory?.Invoke(path);
            if (ex != null)
            {
                throw ex;
            }

            return _loadedRecords;
        }

        /// <summary>
        /// Facade が下位層へ委譲する <c>Restore</c> 経路 (assignment-persistence Req 6 / D-12) の
        /// 観測用 mock API。<see cref="IAssignmentStore"/> 自体は <c>Restore</c> を含まないが、
        /// 具象 <see cref="JsonAssignmentStore"/> は公開しており、Facade 側 Lifecycle テストでは
        /// 本 mock を経由して任意の <see cref="RestoreResult"/> を差し替える運用を想定する。
        /// </summary>
        public RestoreResult Restore(string path = null)
        {
            Recorder.Record(nameof(Restore), path);

            var ex = RestoreExceptionFactory?.Invoke(path);
            if (ex != null)
            {
                throw ex;
            }

            return _restoreResult;
        }
    }

    /// <summary>
    /// <see cref="MockAssignmentStore"/> に <see cref="IDisposable"/> を加えた変種 (Req 12.1 動的判定テスト用)。
    /// </summary>
    public sealed class DisposableMockAssignmentStore : MockAssignmentStore, IDisposable
    {
        private readonly MockDisposeRecorder _disposeRecorder;
        private readonly string _label;

        public DisposableMockAssignmentStore(MockDisposeRecorder disposeRecorder, string label = "AssignmentStore")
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
