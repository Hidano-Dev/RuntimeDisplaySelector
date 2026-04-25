namespace Hidano.RuntimeDisplaySelector
{
    /// <summary>
    /// Facade (<c>RuntimeDisplaySelector</c>) の多重配置検知時に取る挙動を表す列挙型。
    /// </summary>
    /// <remarks>
    /// <para>
    /// Req 5.2 / D-6 に基づき、Inspector / API いずれの経路でも本列挙の 2 値のいずれかを設定する。
    /// 既定値は <see cref="DestroyNewInstance"/> (= 0) であり、Prefab メタ上の既定値も同値となる
    /// (Req 10.5)。
    /// </para>
    /// <para>
    /// 本列挙の値は破壊的変更として扱う。新しい値を追加すると、既存利用者の switch 文・
    /// シリアライズ済み Prefab メタ値・XML doc の網羅条件が破綻するため、将来の追加は
    /// <see cref="System.ObsoleteAttribute"/> による段階的移行を経て行うこと (Req 17 Traceability)。
    /// 値の削除も同様に <see cref="System.ObsoleteAttribute"/> 段階を経た破壊的変更として扱う。
    /// </para>
    /// </remarks>
    public enum DuplicateInstanceBehavior
    {
        /// <summary>
        /// 多重配置を検知した際、後から <c>Awake()</c> された側を <c>Destroy(gameObject)</c> で破棄し、
        /// <c>UnityEngine.Debug.LogWarning</c> 相当のログを 1 件出力する (Req 5.3 / D-6 / D-8)。
        /// 既存 <c>Current</c> は維持される。
        /// </summary>
        DestroyNewInstance = 0,

        /// <summary>
        /// 多重配置を検知した際、後から <c>Awake()</c> された側の <c>Awake()</c> 内で
        /// <see cref="System.InvalidOperationException"/> を throw する (Req 5.4)。
        /// </summary>
        ThrowException = 1,
    }
}
