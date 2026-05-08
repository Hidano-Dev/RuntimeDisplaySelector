namespace Hidano.RuntimeDisplaySelector
{
    /// <summary>
    /// Facade (<c>RuntimeDisplaySelector</c>) の <c>RestoreAssignments</c> 公開 API に
    /// 渡す追加パラメータを束ねる不変値型。
    /// </summary>
    /// <remarks>
    /// <para>
    /// <see cref="FilePath"/> は <c>IAssignmentStore.Restore</c> へ転送される JSON 保存先パス
    ///。<c>null</c> または空文字列の場合は下位層 (<c>JsonAssignmentStore</c>) の
    /// 既定パス が使用される。
    /// </para>
    /// <para>
    /// <see cref="ApplyInitialOnDefaultState"/> はの <c>InitialAssignments</c>
    /// 適用判定をコール側から上書きするためのフラグ (既定 <c>true</c>)。
    /// <c>true</c> 時は <c>RestoreResult</c> が「既定状態 / 適用 0 件 / スキップ 0 件」のいずれかに
    /// 該当した場合にのみ <c>InitialAssignments</c> が適用される。
    /// <c>false</c> 時は <see cref="ApplyInitialOnDefaultState"/> 判定をスキップし、復元結果に
    /// 関わらず <c>InitialAssignments</c> 適用を抑止する。具体的な適用ロジックは Facade 側
    /// で実装する。
    /// </para>
    /// <para>
    /// 本値型は <c>readonly struct</c> として定義し、構築後不変かつ値セマンティクスを維持する。
    /// 将来の拡張は破壊的変更を避けるためオーバーロードコンストラクタの追加で対応する。
    ///
    /// </para>
    /// </remarks>
    public readonly struct RestoreOptions
    {
        /// <summary>
        /// JSON 保存先パス。<c>null</c> または空文字列のとき下位層既定パスが使用される。
        ///
        /// </summary>
        public string FilePath { get; }

        /// <summary>
        /// <c>RestoreResult</c> が既定状態 / 適用 0 件 / スキップ 0 件のとき <c>InitialAssignments</c>
        /// を適用するか。既定 <c>true</c>。
        /// </summary>
        public bool ApplyInitialOnDefaultState { get; }

        /// <summary>
        /// <see cref="RestoreOptions"/> を構築する。
        /// </summary>
        /// <param name="filePath">JSON 保存先パス。<c>null</c> または空文字列なら下位層既定パスを使用。</param>
        /// <param name="applyInitialOnDefaultState">既定状態のとき <c>InitialAssignments</c> を適用するか (既定 <c>true</c>)。</param>
        public RestoreOptions(string filePath, bool applyInitialOnDefaultState = true)
        {
            FilePath = filePath;
            ApplyInitialOnDefaultState = applyInitialOnDefaultState;
        }

        /// <summary>
        /// <see cref="FilePath"/> = <c>null</c>、<see cref="ApplyInitialOnDefaultState"/> = <c>true</c>
        /// を表す既定インスタンス。オプション未指定時の慣用形として利用する。
        /// </summary>
        public static RestoreOptions Default => new RestoreOptions(null, true);
    }
}
