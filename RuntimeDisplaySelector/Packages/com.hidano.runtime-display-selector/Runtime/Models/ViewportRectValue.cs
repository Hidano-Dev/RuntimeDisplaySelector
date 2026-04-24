namespace Hidano.RuntimeDisplaySelector
{
    /// <summary>
    /// ViewportRect (正規化された矩形領域) のピュア値型。
    /// <see cref="UnityEngine.Rect"/> 非依存の <c>float</c> 4 成分のみで構成され、
    /// Newtonsoft.Json によって public プロパティ経由でそのままシリアライズ可能である。
    /// <para>
    /// 本型と <see cref="UnityEngine.Rect"/> の相互変換 (およびその値域 0..1 の制約)、
    /// ならびに null セマンティクス (「既存 <c>Camera.rect</c> を変更しない」意図) の解釈は、
    /// 本 spec のスコープ外であり <c>display-assignment</c> spec の責務である。
    /// </para>
    /// <para>
    /// 不変性は <c>readonly struct</c> により担保され、呼び出し完了後にプロパティを書き換えることはできない。
    /// </para>
    /// </summary>
    public readonly struct ViewportRectValue
    {
        /// <summary>矩形の左下 X 成分 (Unity の viewport rect 系に合わせた正規化値想定)。</summary>
        public float X { get; }

        /// <summary>矩形の左下 Y 成分 (Unity の viewport rect 系に合わせた正規化値想定)。</summary>
        public float Y { get; }

        /// <summary>矩形の幅成分。</summary>
        public float Width { get; }

        /// <summary>矩形の高さ成分。</summary>
        public float Height { get; }

        /// <summary>
        /// <see cref="ViewportRectValue"/> を 4 成分から生成する。
        /// 値域 (例: 0..1) のバリデーションは本型では行わず、呼び出し側 (<c>display-assignment</c> spec) の責務とする。
        /// </summary>
        /// <param name="x">矩形の左下 X 成分。</param>
        /// <param name="y">矩形の左下 Y 成分。</param>
        /// <param name="width">矩形の幅成分。</param>
        /// <param name="height">矩形の高さ成分。</param>
        public ViewportRectValue(float x, float y, float width, float height)
        {
            X = x;
            Y = y;
            Width = width;
            Height = height;
        }
    }
}
