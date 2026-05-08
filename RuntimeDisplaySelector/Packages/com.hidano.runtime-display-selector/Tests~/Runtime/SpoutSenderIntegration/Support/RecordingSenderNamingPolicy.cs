using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace Hidano.RuntimeDisplaySelector.SpoutSenderIntegration.Tests.Support
{
    /// <summary>
    /// <see cref="SenderNamingPolicy"/> のテストダブル (spy)。
    /// <see cref="SenderNamingPolicy.Resolve(int)"/> の呼び出し回数と引数 (および結果) を
    /// 順序維持で記録し、注入先 (<c>KlakSpoutSenderStore</c> 等) からの利用を観測可能にする。
    /// </summary>
    /// <remarks>
    /// <para>
    /// 既定では基底実装 (テンプレート置換) をそのまま委譲するため、決定性
    /// (同入力 → 同出力) は基底クラスと同一である (Req 6.4)。任意の戻り値を強制したい
    /// テストでは <see cref="ResolveOverride"/> に <see cref="System.Func{Int32, String}"/>
    /// を設定することで基底ロジックをバイパスできる。
    /// </para>
    /// <para>
    /// 本クラスは Tests アセンブリ
    /// (<c>Hidano.RuntimeDisplaySelector.SpoutSenderIntegration.Tests</c>) に閉じており、
    /// Runtime 公開 API サーフェスには出現しない (Req 6.1 / 6.4)。
    /// </para>
    /// </remarks>
    public sealed class RecordingSenderNamingPolicy : SenderNamingPolicy
    {
        private readonly List<int> _resolvedIndices = new List<int>();
        private readonly List<string> _resolvedNames = new List<string>();

        /// <summary>
        /// 既定プリフィックス / テンプレートで動作するスパイを生成する。
        /// </summary>
        public RecordingSenderNamingPolicy()
            : base(SenderNamingPolicy.DefaultPrefix, SenderNamingPolicy.DefaultTemplate)
        {
        }

        /// <summary>
        /// 任意のプリフィックス / テンプレートで動作するスパイを生成する。
        /// </summary>
        public RecordingSenderNamingPolicy(string prefix, string template)
            : base(prefix, template)
        {
        }

        /// <summary>
        /// 設定すると <see cref="Resolve(int)"/> の戻り値を本デリゲートで決定する。
        /// <see langword="null"/> (既定) の場合は基底クラスのテンプレート置換にフォールバックする。
        /// </summary>
        public System.Func<int, string> ResolveOverride { get; set; }

        /// <summary>
        /// <see cref="Resolve(int)"/> が呼び出された回数。
        /// </summary>
        public int ResolveCallCount => _resolvedIndices.Count;

        /// <summary>
        /// <see cref="Resolve(int)"/> に渡された <c>displayIndex</c> 引数の履歴 (呼び出し順)。
        /// </summary>
        public IReadOnlyList<int> ResolvedIndices => new ReadOnlyCollection<int>(_resolvedIndices);

        /// <summary>
        /// <see cref="Resolve(int)"/> が返した結果の履歴 (呼び出し順)。
        /// </summary>
        public IReadOnlyList<string> ResolvedNames => new ReadOnlyCollection<string>(_resolvedNames);

        /// <inheritdoc />
        public override string Resolve(int displayIndex)
        {
            var result = ResolveOverride != null
                ? ResolveOverride(displayIndex)
                : base.Resolve(displayIndex);

            _resolvedIndices.Add(displayIndex);
            _resolvedNames.Add(result);
            return result;
        }

        /// <summary>
        /// 記録された呼び出し履歴をクリアする。
        /// </summary>
        public void ResetRecording()
        {
            _resolvedIndices.Clear();
            _resolvedNames.Clear();
        }
    }
}
