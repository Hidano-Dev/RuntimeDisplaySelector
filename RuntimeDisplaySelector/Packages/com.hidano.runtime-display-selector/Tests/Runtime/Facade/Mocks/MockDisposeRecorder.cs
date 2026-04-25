using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace Hidano.RuntimeDisplaySelector.Tests.Facade.Mocks
{
    /// <summary>
    /// 4 抽象モック横断で <see cref="System.IDisposable.Dispose"/> 呼び出し順序を記録する共有レコーダ。
    /// </summary>
    /// <remarks>
    /// <para>
    /// entry-point-facade Req 12.1 / 12.2 の「依存逆順 (AssignmentStore → Assigner → SenderStore → InfoProvider) の Dispose 連鎖」を
    /// 観測するための共有ログである。各 Disposable モックはコンストラクタ引数で本レコーダを受け取り、
    /// 自身の Dispose 呼び出し時に <see cref="Record"/> でラベルを 1 件追加する。
    /// </para>
    /// <para>
    /// 任意の文字列ラベル (例: <c>"AssignmentStore"</c>) を受け付けるため、テスト側で識別可能な名前を選択できる。
    /// </para>
    /// </remarks>
    public sealed class MockDisposeRecorder
    {
        private readonly List<string> _entries = new List<string>();

        public IReadOnlyList<string> Entries => new ReadOnlyCollection<string>(_entries);

        public int Count => _entries.Count;

        public void Record(string label)
        {
            _entries.Add(label);
        }

        public void Reset()
        {
            _entries.Clear();
        }
    }
}
