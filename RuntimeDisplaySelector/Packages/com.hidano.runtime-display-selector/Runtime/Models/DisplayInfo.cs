namespace Hidano.RuntimeDisplaySelector
{
    /// <summary>
    /// OS が認識しているディスプレイの不変スナップショット値型。
    /// <see cref="IDisplayInfoProvider"/>.<c>GetDisplays()</c> の要素として用いられ、
    /// 呼び出し完了後にプロパティが書き換えられないことを <c>readonly struct</c> で保証する。
    /// </summary>
    public readonly struct DisplayInfo
    {
        /// <summary>
        /// 0 始まりの論理ディスプレイ番号。
        /// <see cref="IDisplayInfoProvider"/>.<c>GetDisplays()</c> が返すコレクションにおいて、
        /// 要素インデックス <c>i</c> と本プロパティの値は常に一致する (契約)。
        /// </summary>
        public int Index { get; }

        /// <summary>
        /// OS が報告するディスプレイ名。
        /// コンストラクタは <c>null</c> を空文字 (<see cref="string.Empty"/>) に正規化するのみで、
        /// 取得不能時に用いる説明的な代替文字列 (例: <c>"Unknown Display 0"</c>) の生成は
        /// <see cref="IDisplayInfoProvider"/> の具象実装の責務である。
        /// </summary>
        public string Name { get; }

        /// <summary>ディスプレイ幅 (ピクセル)。</summary>
        public int Width { get; }

        /// <summary>ディスプレイ高さ (ピクセル)。</summary>
        public int Height { get; }

        /// <summary>
        /// <see cref="DisplayInfo"/> を生成する。<paramref name="name"/> に <c>null</c> が渡された場合は
        /// <see cref="string.Empty"/> に正規化する。
        /// </summary>
        /// <param name="index">0 始まりの論理ディスプレイ番号。</param>
        /// <param name="name">ディスプレイ名。<c>null</c> の場合は空文字に正規化される。</param>
        /// <param name="width">ディスプレイ幅 (ピクセル)。</param>
        /// <param name="height">ディスプレイ高さ (ピクセル)。</param>
        public DisplayInfo(int index, string name, int width, int height)
        {
            Index = index;
            Name = name ?? string.Empty;
            Width = width;
            Height = height;
        }
    }
}
