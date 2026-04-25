namespace Hidano.RuntimeDisplaySelector
{
    /// <summary>
    /// <see cref="JsonAssignmentStore.Restore(string)"/> の戻り値 (assignment-persistence Req 6.5 / D-12)。
    /// 復元結果のサマリ (適用数 / スキップ数 / 既定状態フラグ) を不変スナップショットとして保持する。
    /// </summary>
    /// <remarks>
    /// <para>
    /// 各プロパティは復元 1 回分のサマリを 1 度のみキャプチャした不変値であり、構造体生成後に
    /// 値が変化することはない (<see langword="readonly struct"/>)。呼び出し側 (例:
    /// <c>entry-point-facade</c> spec の Inspector 表示) はこの値型を読み取るだけで復元結果を
    /// 可視化できる (assignment-persistence Req 6.5 / 6.7)。
    /// </para>
    /// <para>
    /// 不変条件: <see cref="AppliedCount"/> / <see cref="SkippedCount"/> はいずれも
    /// 0 以上の整数であり、負値を取らない。<see cref="JsonAssignmentStore.Restore(string)"/>
    /// 内部での加算ロジック上、レコード単位の成功 / スキップを 1 件ずつ累計するため、
    /// 値が減少することもない (assignment-persistence Req 6.5 / 6.6 / 7.8 / 8.6 / 9.3)。
    /// </para>
    /// </remarks>
    public readonly struct RestoreResult
    {
        /// <summary>
        /// 復元処理で <see cref="IDisplayAssigner.AssignCamera"/> 呼び出しに成功したレコード件数
        /// (0 以上の整数、assignment-persistence Req 6.5 / 6.6)。Load されたレコードのうち
        /// CameraPath 逆引き / 論理番号有効性検証 / アサイン API 呼び出しのすべてが
        /// 成功したものをカウントする。
        /// </summary>
        public int AppliedCount { get; }

        /// <summary>
        /// 復元処理でスキップされたレコード件数 (0 以上の整数、assignment-persistence Req 6.5
        /// / 6.6 / 7.8 / 8.6 / 9.3)。CameraPath 空 / null、論理番号無効、CameraPath 未解決、
        /// または <see cref="IDisplayAssigner.AssignCamera"/> 呼び出し時例外のいずれかで
        /// スキップされたレコードを合算した値であり、個別理由の内訳はログに記録される。
        /// </summary>
        public int SkippedCount { get; }

        /// <summary>
        /// Load 段階で対象ファイルが存在しなかった等の理由で「既定状態 (アサインなし)」として
        /// 復元が完了したかを示すフラグ (assignment-persistence Req 5.1 / 6.5)。
        /// 値が <see langword="true"/> の場合は Load が空リストを返したことを意味し、
        /// <see langword="false"/> の場合はファイルが存在し 0 件以上のレコード列挙を実行した
        /// ことを意味する (空 <c>Records</c> 配列を含む正常 JSON は <see langword="false"/> を返す)。
        /// </summary>
        public bool LoadedFromDefaultState { get; }

        /// <summary>
        /// 復元結果サマリを生成する。
        /// </summary>
        /// <param name="appliedCount">成功適用数 (0 以上)。</param>
        /// <param name="skippedCount">スキップ数 (0 以上)。</param>
        /// <param name="loadedFromDefaultState">
        /// Load がファイル不存在などで既定状態 (アサインなし) を返したか。
        /// </param>
        public RestoreResult(int appliedCount, int skippedCount, bool loadedFromDefaultState)
        {
            AppliedCount = appliedCount;
            SkippedCount = skippedCount;
            LoadedFromDefaultState = loadedFromDefaultState;
        }
    }
}
