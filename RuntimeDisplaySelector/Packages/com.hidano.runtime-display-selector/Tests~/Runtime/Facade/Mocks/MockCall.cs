using System.Collections.Generic;

namespace Hidano.RuntimeDisplaySelector.Tests.Facade.Mocks
{
    /// <summary>
    /// 4 抽象モックが共通で記録する 1 件分の呼び出し履歴。
    /// メソッド名と引数 (順序付き、任意の値型 / 参照型を許容するため <c>object</c>) を保持する。
    /// </summary>
    /// <remarks>
    /// entry-point-facade tasks.md タスク 1.2 の「呼び出し履歴 (メソッド名・引数) を記録」要件に対応する。
    /// 呼び出しの順序は <see cref="MockCallRecorder"/> の保持リスト側で担保される。
    /// </remarks>
    public readonly struct MockCall
    {
        public MockCall(string methodName, IReadOnlyList<object> arguments)
        {
            MethodName = methodName;
            Arguments = arguments;
        }

        public string MethodName { get; }

        public IReadOnlyList<object> Arguments { get; }
    }
}
