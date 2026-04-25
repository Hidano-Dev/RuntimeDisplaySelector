namespace Hidano.RuntimeDisplaySelector
{
    /// <summary>
    /// Spout センダー名の生成規約 (プリフィックス + テンプレート) を表す不変値オブジェクト。
    /// 複数 Unity アプリケーションを同時起動した際のセンダー名衝突を、
    /// プリフィックスやテンプレートの上書きによって回避することを目的とする (FR-04)。
    /// <para>
    /// 不変性 (immutability) は内部状態を <c>readonly</c> とすることで担保され、
    /// プリフィックスおよびテンプレートの変更は <see cref="WithPrefix(string)"/> /
    /// <see cref="WithTemplate(string)"/> が新しいインスタンスを返すことで実現する (With-style)。
    /// <see cref="Default"/> は不変なのでアプリケーション全体で安全に共有できる。
    /// </para>
    /// <para>
    /// <see cref="Resolve(int)"/> が対応するプレースホルダは <c>{Prefix}</c> および <c>{Index}</c> の 2 種類のみである。
    /// それ以外のプレースホルダは本 spec では未サポートであり、将来拡張で追加される可能性がある。
    /// <c>{Index}</c> の数値フォーマットは地域設定に依存しないよう <see cref="System.Globalization.CultureInfo.InvariantCulture"/>
    /// を用いて整形される。
    /// </para>
    /// <para>
    /// 本クラスは <see langword="virtual"/> な <see cref="Resolve(int)"/> を持ち、テストダブル
    /// (例: <c>RecordingSenderNamingPolicy</c>) からのオーバーライドによる呼び出し記録 (spy)
    /// を許容する (R-D / 設計フェーズの注入可能性)。本番コードでは <see cref="Default"/>
    /// もしくは <see cref="WithPrefix(string)"/> / <see cref="WithTemplate(string)"/> 経由で
    /// 構築した不変インスタンスのみを利用する想定である。
    /// </para>
    /// </summary>
    public class SenderNamingPolicy
    {
        /// <summary>
        /// 既定プリフィックス <c>"RuntimeDisplaySelector_Display_"</c>。
        /// </summary>
        public const string DefaultPrefix = "RuntimeDisplaySelector_Display_";

        /// <summary>
        /// 既定テンプレート <c>"{Prefix}{Index}"</c>。
        /// <c>{Prefix}</c> はコンストラクタで指定された <see cref="Prefix"/> に、
        /// <c>{Index}</c> は <see cref="Resolve(int)"/> の引数に置換される。
        /// </summary>
        public const string DefaultTemplate = "{Prefix}{Index}";

        /// <summary>
        /// 既定のプリフィックス / テンプレートで構成された共有インスタンス。
        /// <see cref="SenderNamingPolicy"/> は不変なので複数の呼び出し元から安全に共有できる。
        /// </summary>
        public static SenderNamingPolicy Default { get; } =
            new SenderNamingPolicy(DefaultPrefix, DefaultTemplate);

        /// <summary>センダー名のプリフィックス。<c>null</c> / 空文字は不可 (コンストラクタで検証)。</summary>
        public string Prefix { get; }

        /// <summary>
        /// センダー名のテンプレート。<c>{Prefix}</c> / <c>{Index}</c> のプレースホルダを含む文字列。
        /// <c>null</c> / 空文字は不可 (コンストラクタで検証)。
        /// </summary>
        public string Template { get; }

        /// <summary>
        /// <see cref="SenderNamingPolicy"/> を生成する。
        /// </summary>
        /// <param name="prefix">センダー名のプリフィックス。<c>null</c> / 空文字は <see cref="System.ArgumentException"/>。</param>
        /// <param name="template">センダー名のテンプレート。<c>null</c> / 空文字は <see cref="System.ArgumentException"/>。</param>
        /// <exception cref="System.ArgumentException">
        /// <paramref name="prefix"/> または <paramref name="template"/> が <c>null</c> または空文字の場合。
        /// </exception>
        public SenderNamingPolicy(string prefix, string template)
        {
            if (string.IsNullOrEmpty(prefix))
            {
                throw new System.ArgumentException("Prefix must not be null or empty.", nameof(prefix));
            }

            if (string.IsNullOrEmpty(template))
            {
                throw new System.ArgumentException("Template must not be null or empty.", nameof(template));
            }

            Prefix = prefix;
            Template = template;
        }

        /// <summary>
        /// 論理ディスプレイ番号からセンダー名を生成する。
        /// <see cref="Template"/> 中の <c>{Prefix}</c> を <see cref="Prefix"/> に、
        /// <c>{Index}</c> を <paramref name="displayIndex"/> の 10 進表記 (InvariantCulture) に置換する。
        /// 本メソッドは副作用を持たず、同一入力に対し同一結果を返す (決定論的)。
        /// </summary>
        /// <param name="displayIndex">0 始まりの論理ディスプレイ番号。</param>
        /// <returns>解決されたセンダー名文字列。</returns>
        /// <remarks>
        /// 本メソッドはテストダブル (記録 / 戻り値書き換え) からのオーバーライドを許容する。
        /// 本番実装は <see cref="Template"/> / <see cref="Prefix"/> による決定的置換のみを行う。
        /// </remarks>
        public virtual string Resolve(int displayIndex)
        {
            return Template
                .Replace("{Prefix}", Prefix)
                .Replace("{Index}", displayIndex.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }

        /// <summary>
        /// <see cref="Prefix"/> を差し替えた新しい <see cref="SenderNamingPolicy"/> を返す (元インスタンスは変更されない)。
        /// </summary>
        /// <param name="prefix">新しいプリフィックス。<c>null</c> / 空文字は <see cref="System.ArgumentException"/>。</param>
        /// <exception cref="System.ArgumentException">
        /// <paramref name="prefix"/> が <c>null</c> または空文字の場合。
        /// </exception>
        public SenderNamingPolicy WithPrefix(string prefix) => new SenderNamingPolicy(prefix, Template);

        /// <summary>
        /// <see cref="Template"/> を差し替えた新しい <see cref="SenderNamingPolicy"/> を返す (元インスタンスは変更されない)。
        /// </summary>
        /// <param name="template">新しいテンプレート。<c>null</c> / 空文字は <see cref="System.ArgumentException"/>。</param>
        /// <exception cref="System.ArgumentException">
        /// <paramref name="template"/> が <c>null</c> または空文字の場合。
        /// </exception>
        public SenderNamingPolicy WithTemplate(string template) => new SenderNamingPolicy(Prefix, template);
    }
}
