using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace Hidano.RuntimeDisplaySelector.Tests.Facade.Mocks
{
    /// <summary>
    /// Facade EditMode テスト用の <see cref="LogCallback"/> 観測ヘルパ。
    /// Facade から渡された <c>(LogLevel, message, exception)</c> 3 つ組を時系列に記録し、
    /// FIFO で 1 件ずつ取り出せる小さなキャプチャを提供する。
    /// </summary>
    /// <remarks>
    /// <para>
    /// entry-point-facade tasks.md タスク 1.3 (Req 6.6 / 9.4 / 9.5 / 12.3) に対応する。
    /// Facade の <c>Logger</c> プロパティが <see cref="LogCallback"/> 型なので、
    /// テスト側は <c>facade.Logger = capturing.OnLog;</c> のようにメソッドグループを直接代入できる。
    /// </para>
    /// <para>
    /// <b><see cref="UnityEngine.TestTools.LogAssert"/> との使い分け指針:</b>
    /// <list type="bullet">
    /// <item>
    /// <description>
    /// <see cref="UnityEngine.Debug.Log"/> / <see cref="UnityEngine.Debug.LogWarning"/> /
    /// <see cref="UnityEngine.Debug.LogError"/> を直接叩くコード (例: 下位層 spec の
    /// <c>JsonAssignmentStore</c> 等) を検証する場合は、<c>LogAssert.Expect</c> および
    /// <c>LogAssert.NoUnexpectedReceived()</c> を併用する。これは Unity が用意する
    /// テストランナー組み込みの仕組みであり、Editor Console に流れるログを 1 対 1 で照合する。
    /// </description>
    /// </item>
    /// <item>
    /// <description>
    /// 一方、Facade 層が出力するログは <see cref="LogCallback"/> によりテストから差し替え可能で、
    /// <c>UnityEngine.Debug</c> へ流さないルートが正規である (Req 6.6 / 12.3, R-A)。
    /// このルートでは <see cref="CapturingLogger"/> を <c>facade.Logger</c> に差し込み、
    /// <see cref="Entries"/> / <see cref="DequeueNext"/> 等で順序および内容を検証する。
    /// </description>
    /// </item>
    /// <item>
    /// <description>
    /// Facade の <c>Logger</c> が <c>null</c> の場合のフォールバック挙動 (UnityEngine.Debug 直叩き)
    /// を検証するときに限り、<see cref="UnityEngine.TestTools.LogAssert"/> 側を用いる。
    /// それ以外の Facade ログ検証では <see cref="CapturingLogger"/> を優先する。
    /// </description>
    /// </item>
    /// </list>
    /// </para>
    /// </remarks>
    public sealed class CapturingLogger
    {
        private readonly Queue<CapturedLog> _queue = new Queue<CapturedLog>();
        private readonly List<CapturedLog> _history = new List<CapturedLog>();

        /// <summary>
        /// これまでに観測されたログ件数。<see cref="DequeueNext"/> で取り出しても減らない (履歴側カウント)。
        /// </summary>
        public int Count => _history.Count;

        /// <summary>
        /// FIFO キューに残っている (まだ <see cref="DequeueNext"/> されていない) ログ件数。
        /// </summary>
        public int PendingCount => _queue.Count;

        /// <summary>
        /// これまでに観測された全ログのスナップショット (古い順)。
        /// </summary>
        public IReadOnlyList<CapturedLog> Entries => new ReadOnlyCollection<CapturedLog>(_history);

        /// <summary>
        /// <see cref="LogCallback"/> としてそのまま代入できるメソッド。
        /// 受け取った 3 つ組を内部キューと履歴の双方に時系列で記録する。
        /// </summary>
        /// <param name="level">ログ重大度。</param>
        /// <param name="message">人間可読のメッセージ本文。<c>null</c> も許容 (記録時はそのまま保持)。</param>
        /// <param name="exception">関連付けられた例外、なければ <c>null</c>。</param>
        public void OnLog(LogLevel level, string message, Exception exception)
        {
            var entry = new CapturedLog(level, message, exception);
            _queue.Enqueue(entry);
            _history.Add(entry);
        }

        /// <summary>
        /// <see cref="LogCallback"/> としてキャプチャ用メソッドを公開する。
        /// テスト側は <c>facade.Logger = logger.AsCallback();</c> のように差し込める。
        /// </summary>
        public LogCallback AsCallback() => OnLog;

        /// <summary>
        /// FIFO キューの先頭から 1 件取り出す。キューが空のときは <see cref="InvalidOperationException"/>。
        /// </summary>
        public CapturedLog DequeueNext()
        {
            if (_queue.Count == 0)
            {
                throw new InvalidOperationException("CapturingLogger has no pending log entry to dequeue.");
            }

            return _queue.Dequeue();
        }

        /// <summary>
        /// FIFO キューの先頭を取り出さずに覗き見る。キューが空のときは <see cref="InvalidOperationException"/>。
        /// </summary>
        public CapturedLog Peek()
        {
            if (_queue.Count == 0)
            {
                throw new InvalidOperationException("CapturingLogger has no pending log entry to peek.");
            }

            return _queue.Peek();
        }

        /// <summary>
        /// 観測履歴とキューを破棄してクリーン状態に戻す。
        /// </summary>
        public void Reset()
        {
            _queue.Clear();
            _history.Clear();
        }
    }

    /// <summary>
    /// <see cref="CapturingLogger"/> が記録する 1 件分のログエントリ (不変値)。
    /// </summary>
    public readonly struct CapturedLog
    {
        public CapturedLog(LogLevel level, string message, Exception exception)
        {
            Level = level;
            Message = message;
            Exception = exception;
        }

        /// <summary>ログ重大度。</summary>
        public LogLevel Level { get; }

        /// <summary>メッセージ本文 (<c>null</c> もそのまま保持)。</summary>
        public string Message { get; }

        /// <summary>関連付けられた例外、なければ <c>null</c>。</summary>
        public Exception Exception { get; }
    }
}
