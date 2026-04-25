using System;

namespace Hidano.RuntimeDisplaySelector
{
    /// <summary>
    /// <see cref="LogCallback"/> が分類するログ重大度。
    /// </summary>
    /// <remarks>
    /// 値は <c>UnityEngine.Debug.Log</c> / <c>LogWarning</c> / <c>LogError</c> の 3 系統に
    /// 1 対 1 対応する。値の追加 / 削除は破壊的変更として扱う (Req 17 Traceability)。
    /// </remarks>
    public enum LogLevel
    {
        /// <summary>情報レベル。<c>UnityEngine.Debug.Log</c> 相当。</summary>
        Info = 0,

        /// <summary>警告レベル。<c>UnityEngine.Debug.LogWarning</c> 相当。</summary>
        Warning = 1,

        /// <summary>エラーレベル。<c>UnityEngine.Debug.LogError</c> 相当。</summary>
        Error = 2,
    }

    /// <summary>
    /// Facade 層のログ出力を差し替えるためのデリゲート。
    /// </summary>
    /// <param name="level">ログ重大度 (<see cref="LogLevel"/>)。</param>
    /// <param name="message">人間可読のメッセージ本文。<c>null</c> 不可。</param>
    /// <param name="exception">関連付けられた例外。<see cref="LogLevel.Info"/> / <see cref="LogLevel.Warning"/> では <c>null</c> となる場合がある。</param>
    /// <remarks>
    /// <para>
    /// Facade の <c>Logger</c> プロパティが <c>null</c> のとき、Facade 実装は
    /// <c>UnityEngine.Debug.Log</c> / <c>LogWarning</c> / <c>LogError</c> の 3 系統へフォールバックする
    /// (Req 6.6 / 9.5 / 12.3)。詳細な契約とフォールバック実装はタスク 2.5 / 6.4 で確定する。
    /// </para>
    /// <para>
    /// 本デリゲートは EditMode テストで Unity ライフサイクル依存を回避しつつ、
    /// Awake / Restore / InitialAssignments / Dispose チェーンの各ログを観測するための
    /// 唯一の薄い差し替え経路である (R-A 対策, design.md Logging 行)。
    /// </para>
    /// </remarks>
    public delegate void LogCallback(LogLevel level, string message, Exception exception);
}
