using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace Hidano.RuntimeDisplaySelector.Tests.Facade.Mocks
{
    /// <summary>
    /// 各モック具象が共有する呼び出し履歴の保持コンポーネント。
    /// 観測順序を維持しつつ <see cref="MockCall"/> を蓄積し、テスト側で読み取り専用列挙する。
    /// </summary>
    /// <remarks>
    /// 単一モック内の呼び出し順序を観測するための簡易コレクションである。
    /// 4 モック横断の Dispose 順序を取得する用途には <see cref="MockDisposeRecorder"/> を併用する。
    /// </remarks>
    public sealed class MockCallRecorder
    {
        private readonly List<MockCall> _calls = new List<MockCall>();

        public IReadOnlyList<MockCall> Calls => new ReadOnlyCollection<MockCall>(_calls);

        public int Count => _calls.Count;

        public void Record(string methodName, params object[] arguments)
        {
            _calls.Add(new MockCall(methodName, new ReadOnlyCollection<object>(arguments ?? System.Array.Empty<object>())));
        }

        public void Reset()
        {
            _calls.Clear();
        }
    }
}
