using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace Hidano.RuntimeDisplaySelector.Assignment.Tests.Support
{
    /// <summary>
    /// テスト専用の <see cref="IDisplayInfoProvider"/> 実装。
    /// 任意の論理ディスプレイ番号集合と Width / Height を指定可能で、
    /// <see cref="GetDisplays"/> 呼び出しの履歴を順序維持で記録する (タスク 1.2)。
    /// </summary>
    /// <remarks>
    /// <para>
    /// 注入先 (<c>DisplayAssigner</c>) からの問い合わせ回数および呼び出し時のスナップショットを
    /// 観測する用途を想定する。`Configure` 系 API でテスト中に列挙結果を差し替えることで
    /// ホットプラグ相当のシナリオも表現できる (Req 5.5 / display-info-provider Req 5)。
    /// </para>
    /// <para>
    /// 本クラスは Tests アセンブリ
    /// (<c>Hidano.RuntimeDisplaySelector.Assignment.Tests</c>) に閉じており、
    /// Runtime 公開 API サーフェスには出現しない (Req 11.4 / 12.3)。
    /// </para>
    /// </remarks>
    public sealed class InMemoryDisplayInfoProvider : IDisplayInfoProvider
    {
        private readonly List<int> _getDisplaysCallSizes = new List<int>();
        private IReadOnlyList<DisplayInfo> _current;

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
        /// 呼び出し履歴のみをクリアする。設定済みの列挙結果は保持される。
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
            return snapshot;
        }
    }
}
