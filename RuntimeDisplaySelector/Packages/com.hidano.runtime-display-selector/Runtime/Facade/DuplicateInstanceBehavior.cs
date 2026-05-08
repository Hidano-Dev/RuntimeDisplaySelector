namespace Hidano.RuntimeDisplaySelector
{
    /// <summary>
    /// Facade (<c>RuntimeDisplaySelector</c>) の多重配置検知時に取る挙動を表す列挙型。
    /// </summary>
    /// <remarks>
    /// <para>
    /// に基づき、Inspector / API いずれの経路でも本列挙の 2 値のいずれかを設定する。
    /// 既定値は <see cref="DestroyNewInstance"/> (= 0) であり、Prefab メタ上の既定値も同値となる
    ///
    /// </para>
    /// <para>
    /// 本列挙の値は破壊的変更として扱う。新しい値を追加すると、既存利用者の switch 文・
    /// シリアライズ済み Prefab メタ値・XML doc の網羅条件が破綻するため、将来の追加は
    /// <see cref="System.ObsoleteAttribute"/> による段階的移行を経て行うこと。
    /// 値の削除も同様に <see cref="System.ObsoleteAttribute"/> 段階を経た破壊的変更として扱う。
    /// </para>
    /// </remarks>
    public enum DuplicateInstanceBehavior
    {
        /// <summary>
        /// 多重配置を検知した際、後から <c>Awake</c> された側を <c>Destroy(gameObject)</c> で破棄し、
        /// <c>UnityEngine.Debug.LogWarning</c> 相当のログを 1 件出力する。
        /// 既存 <c>Current</c> は維持される。
        /// </summary>
        DestroyNewInstance = 0,

        /// <summary>
        /// 多重配置を検知した際、後から <c>Awake</c> された側の <c>Awake</c> 内で
        /// <see cref="System.InvalidOperationException"/> を throw する。
        /// </summary>
        ThrowException = 1,
    }
}
