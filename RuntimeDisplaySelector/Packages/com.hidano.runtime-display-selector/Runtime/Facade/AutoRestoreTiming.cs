namespace Hidano.RuntimeDisplaySelector
{
    /// <summary>
    /// Facade (<c>RuntimeDisplaySelector</c>) が <c>IAssignmentStore.Restore</c> を自動的に呼び出す
    /// タイミングを表す列挙型 (Req 6.1 / D-9)。
    /// </summary>
    /// <remarks>
    /// <para>
    /// 既定値は <see cref="None"/> (= 0) であり、<c>default(AutoRestoreTiming)</c> は <see cref="None"/>
    /// となる。Prefab メタ上の既定値は <see cref="AfterStart"/> であり (Req 10.4 / D-9)、
    /// この差異は Req 10 側のテストで別途検証する。
    /// </para>
    /// <para>
    /// 本列挙の値は破壊的変更として扱う。新しい値を追加すると、既存利用者の switch 文・
    /// シリアライズ済み Prefab メタ値・XML doc の網羅条件が破綻するため、将来の追加は
    /// <see cref="System.ObsoleteAttribute"/> による段階的移行を経て行うこと (Req 17 Traceability)。
    /// 値の削除も同様に <see cref="System.ObsoleteAttribute"/> 段階を経た破壊的変更として扱う。
    /// </para>
    /// </remarks>
    public enum AutoRestoreTiming
    {
        /// <summary>
        /// 自動復元を行わない (Req 6.4)。利用者が <c>RuntimeDisplaySelector.RestoreAssignments(...)</c>
        /// 公開 API を明示的に呼び出すまで <c>IAssignmentStore.Restore</c> は実行されない。
        /// なお Req 11.4 に従い、<see cref="None"/> 設定時でも <c>InitialAssignments</c> は
        /// <c>Start()</c> で適用される (「JSON 復元を自動化しない」だけで Inspector 初期値は適用する)。
        /// </summary>
        None = 0,

        /// <summary>
        /// <c>Awake()</c> 内で 4 具象 (DisplayInfoProvider / SpoutSenderStore / DisplayAssigner /
        /// AssignmentStore) の構築直後に <c>IAssignmentStore.Restore</c> を呼び出す (Req 6.2)。
        /// </summary>
        /// <remarks>
        /// <para>
        /// <see cref="AfterAwake"/> は Unity の <c>Awake</c> 発火順序に依存する (R-B)。
        /// 復元対象の <c>Camera</c> が Facade より後に <c>Awake</c> される場合、
        /// CameraPath 逆引き (assignment-persistence Req 7.6) がスキップされる可能性があるため、
        /// 利用時は Script Execution Order で本 Facade を最終 Awake に設定すること (Req 6.7 / D-9)。
        /// 該当条件を満たせない場合は <see cref="AfterStart"/> を使用すること。
        /// </para>
        /// </remarks>
        AfterAwake = 1,

        /// <summary>
        /// Unity の <c>Start()</c> コールバック内で <c>IAssignmentStore.Restore</c> を呼び出す
        /// (Req 6.3)。Prefab メタ上の既定値はこの値である (Req 10.4 / D-9)。
        /// 全 <c>MonoBehaviour</c> の <c>Awake</c> 完了後に実行されるため、
        /// Camera の生成順序による復元失敗を回避できる。
        /// </summary>
        AfterStart = 2,
    }
}
