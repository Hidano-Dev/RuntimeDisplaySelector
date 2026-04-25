using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace Hidano.RuntimeDisplaySelector.Tests.Support
{
    /// <summary>
    /// Win32 API に依存しないテスト支援用 <see cref="IDisplayInfoProvider"/> 実装。
    /// コンストラクタで注入された <see cref="DisplayInfo"/> シーケンスを順序維持で
    /// 返すのみで、内部状態は不変である (Req 9.1, 9.2, 9.5)。
    /// </summary>
    /// <remarks>
    /// <para>
    /// 本クラスは Tests アセンブリ (<c>Hidano.RuntimeDisplaySelector.Tests</c>) 配下にのみ配置され、
    /// Runtime 公開 API サーフェスには出現しない (D-6, Req 9.3)。EditMode テストから
    /// <see cref="IDisplayInfoProvider"/> 依存ロジックを検証する用途専用である。
    /// </para>
    /// <para>
    /// 本クラスは Win32 API および <see cref="UnityEngine.Application"/>.<c>platform</c> に
    /// 一切依存しないため、非 Windows 環境でも動作する。アンマネージド資源を持たず
    /// <see cref="System.IDisposable"/> は実装しない。
    /// </para>
    /// </remarks>
    public sealed class InMemoryDisplayInfoProvider : IDisplayInfoProvider
    {
        private readonly IReadOnlyList<DisplayInfo> _displays;

        /// <summary>
        /// 注入された <see cref="DisplayInfo"/> シーケンスを固定スナップショットとして取り込む。
        /// </summary>
        /// <param name="displays">
        /// テストが任意に組み立てた <see cref="DisplayInfo"/> 列。<see langword="null"/> は
        /// 空シーケンスとして扱われる。要素の <see cref="DisplayInfo.Index"/> が 0 始まり連番
        /// であること、および <see cref="DisplayInfo.Name"/> が非空であることは呼び出し側
        /// テストコードの責務とする (本クラス自身は検証しない、Req 9.5)。
        /// </param>
        /// <remarks>
        /// 渡されたシーケンスは内部で <see cref="System.Linq.Enumerable.ToList{TSource}"/> +
        /// <see cref="List{T}.AsReadOnly"/> によりコピーして保持するため、構築後に
        /// 呼び出し元が元のコレクションを書き換えても本実装が返すスナップショットは
        /// 影響を受けない (防御的コピー)。
        /// </remarks>
        public InMemoryDisplayInfoProvider(IEnumerable<DisplayInfo> displays)
        {
            var list = displays != null ? displays.ToList() : new List<DisplayInfo>();
            _displays = new ReadOnlyCollection<DisplayInfo>(list);
        }

        /// <summary>
        /// コンストラクタで注入された <see cref="DisplayInfo"/> シーケンスを、
        /// 同じ読み取り専用参照として返す。
        /// </summary>
        /// <returns>
        /// 注入された順序を保つ読み取り専用 <see cref="IReadOnlyList{T}"/>。
        /// 同一インスタンスに対して呼び出すたびに同じ参照を返す。<see langword="null"/> ではない。
        /// </returns>
        public IReadOnlyList<DisplayInfo> GetDisplays() => _displays;
    }
}
