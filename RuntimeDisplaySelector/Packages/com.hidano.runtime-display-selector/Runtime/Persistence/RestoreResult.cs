namespace Hidano.RuntimeDisplaySelector
{
    /// <summary>
    /// <see cref="JsonAssignmentStore.Restore(string)"/> の戻り値 (assignment-persistence Req 6.5)。
    /// 復元結果のサマリ (適用数 / スキップ数 / 既定状態フラグ) を不変スナップショットとして保持する。
    /// </summary>
    public readonly struct RestoreResult
    {
        public int AppliedCount { get; }

        public int SkippedCount { get; }

        public bool LoadedFromDefaultState { get; }

        public RestoreResult(int appliedCount, int skippedCount, bool loadedFromDefaultState)
        {
            AppliedCount = appliedCount;
            SkippedCount = skippedCount;
            LoadedFromDefaultState = loadedFromDefaultState;
        }
    }
}
