using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace Hidano.RuntimeDisplaySelector.Persistence.Tests.Fakes
{
    /// <summary>
    /// テスト専用の <see cref="IDisplayInfoProvider"/> 実装。
    /// 任意の論理ディスプレイ番号集合を <see cref="GetDisplays"/> で返却し、
    /// 呼び出し回数を順序維持で記録する (assignment-persistence タスク 1.2 / Req 8.1-8.7 の検証用)。
    /// </summary>
    /// <remarks>
    /// <para>
    /// JsonAssignmentStore の Restore ループから 1 回だけ呼び出されることを期待する
    /// <see cref="GetDisplays"/> の挙動を観測する用途を想定する。
    /// 例外ファクトリで <see cref="GetDisplays"/> から例外を投げ、
    /// 下位層例外の再伝播 (Req 8.5) を pin するシナリオも表現できる。
    /// </para>
    /// <para>
    /// 本クラスは Tests アセンブリ
    /// (<c>Hidano.RuntimeDisplaySelector.Persistence.Tests</c>) に閉じており、
    /// Runtime 公開 API サーフェスには出現しない (Req 11.4)。
    /// </para>
    /// </remarks>
    public sealed class InMemoryDisplayInfoProvider : IDisplayInfoProvider
    {
        private readonly List<int> _getDisplaysCallSizes = new List<int>();
        private IReadOnlyList<DisplayInfo> _current;
        private Func<Exception> _getDisplaysExceptionFactory;

        /// <summary>
        /// 空の列挙結果で初期化する。
        /// </summary>
        public InMemoryDisplayInfoProvider()
        {
            _current = Array.Empty<DisplayInfo>();
        }

        /// <summary>
        /// 既定 Width / Height を 1920x1080 として、指定論理番号集合で初期化する。
        /// </summary>
        /// <param name="logicalIndexes">列挙対象の論理ディスプレイ番号集合。<c>null</c> 不可。</param>
        public InMemoryDisplayInfoProvider(IEnumerable<int> logicalIndexes)
        {
            Configure(logicalIndexes, 1920, 1080);
        }

        /// <summary>
        /// 指定論理番号集合と Width / Height で初期化する。
        /// </summary>
        /// <param name="logicalIndexes">列挙対象の論理ディスプレイ番号集合。<c>null</c> 不可。</param>
        /// <param name="width">全ディスプレイ共通の Width (ピクセル)。</param>
        /// <param name="height">全ディスプレイ共通の Height (ピクセル)。</param>
        public InMemoryDisplayInfoProvider(IEnumerable<int> logicalIndexes, int width, int height)
        {
            Configure(logicalIndexes, width, height);
        }

        /// <summary>
        /// <see cref="GetDisplays"/> が呼び出された総回数。
        /// </summary>
        public int GetDisplaysCallCount => _getDisplaysCallSizes.Count;

        /// <summary>
        /// <see cref="GetDisplays"/> が呼び出された各時点の戻り値要素数の履歴 (呼び出し順)。
        /// </summary>
        public IReadOnlyList<int> GetDisplaysReturnedCounts =>
            new ReadOnlyCollection<int>(_getDisplaysCallSizes);

        /// <summary>
        /// 現在の列挙結果に含まれる論理番号一覧。
        /// </summary>
        public IReadOnlyList<DisplayInfo> CurrentDisplays => _current;

        /// <summary>
        /// 指定論理番号集合と Width / Height で列挙結果を再構成する。
        /// 同じインデックスが複数与えられた場合は最初の出現のみを採用する。
        /// </summary>
        /// <param name="logicalIndexes">列挙対象の論理ディスプレイ番号集合。<c>null</c> 不可。</param>
        /// <param name="width">全ディスプレイ共通の Width (ピクセル)。</param>
        /// <param name="height">全ディスプレイ共通の Height (ピクセル)。</param>
        public void Configure(IEnumerable<int> logicalIndexes, int width, int height)
        {
            if (logicalIndexes == null)
            {
                throw new ArgumentNullException(nameof(logicalIndexes));
            }

            var seen = new HashSet<int>();
            var list = new List<DisplayInfo>();
            foreach (var index in logicalIndexes)
            {
                if (seen.Add(index))
                {
                    list.Add(new DisplayInfo(index, "MockDisplay " + index, width, height));
                }
            }

            _current = new ReadOnlyCollection<DisplayInfo>(list);
        }

        /// <summary>
        /// 列挙結果を <see cref="DisplayInfo"/> シーケンスから直接設定する。
        /// 個別の Width / Height をディスプレイごとに指定したいテストで利用する。
        /// </summary>
        /// <param name="displays">列挙結果として返す不変スナップショット。<c>null</c> 不可。</param>
        public void Configure(IEnumerable<DisplayInfo> displays)
        {
            if (displays == null)
            {
                throw new ArgumentNullException(nameof(displays));
            }

            _current = new ReadOnlyCollection<DisplayInfo>(new List<DisplayInfo>(displays));
        }

        /// <summary>
        /// <see cref="GetDisplays"/> 呼び出し時に投げる例外を決定するファクトリを設定する。
        /// 戻り値が <c>null</c> の場合は例外を投げない。下位層例外再伝播 (Req 8.5) のテスト用。
        /// </summary>
        public void ConfigureGetDisplaysException(Func<Exception> factory)
        {
            _getDisplaysExceptionFactory = factory;
        }

        /// <summary>
        /// 呼び出し履歴のみをクリアする。設定済みの列挙結果と例外ファクトリは保持される。
        /// </summary>
        public void ResetRecording()
        {
            _getDisplaysCallSizes.Clear();
        }

        /// <inheritdoc />
        public IReadOnlyList<DisplayInfo> GetDisplays()
        {
            var snapshot = _current ?? (IReadOnlyList<DisplayInfo>)Array.Empty<DisplayInfo>();
            _getDisplaysCallSizes.Add(snapshot.Count);

            var ex = _getDisplaysExceptionFactory?.Invoke();
            if (ex != null)
            {
                throw ex;
            }

            return snapshot;
        }
    }
}
