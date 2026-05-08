using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using UnityEngine;
using UnityEngine.TestTools;

namespace Hidano.RuntimeDisplaySelector.SpoutSenderIntegration.Tests.Support
{
    /// <summary>
    /// <see cref="Application.logMessageReceived"/> を購読して
    /// <see cref="LogType.Error"/> / <see cref="LogType.Warning"/> / <see cref="LogType.Exception"/>
    /// の発生メッセージを順序維持で収集するテスト支援ヘルパ (収集パターン)。
    /// </summary>
    /// <remarks>
    /// <para>
    /// Unity の <see cref="LogAssert"/> は「想定したログが発生したか」「想定外のログが発生していないか」
    /// を expect / assert するパターンに最適化されており、後段テスト
    /// (タスク 6.3 / 7.2 / 8.3 等で「Debug.LogError が 1 回だけ」を検証する) で
    /// メッセージ書式が決定的でない場合の柔軟な検査が必要となる。本ヘルパは
    /// 収集パターンによりメッセージ本文を取得しつつ、<see cref="LogAssert.Expect(LogType, string)"/>
    /// に対応する正規化情報を提供する。
    /// </para>
    /// <para>
    /// <see cref="IDisposable"/> を実装しており <c>using</c> 構文で利用することを推奨する。
    /// 破棄時に購読を解除するため、テスト間で副作用が伝播しない (CI / ローカルで安定動作する)。
    /// </para>
    /// <para>
    /// 本クラスは Tests アセンブリ
    /// (<c>Hidano.RuntimeDisplaySelector.SpoutSenderIntegration.Tests</c>) に閉じており、
    /// Runtime 公開 API サーフェスには出現しない。
    /// </para>
    /// </remarks>
    public sealed class LogScope : IDisposable
    {
        /// <summary>1 件分のログ収集レコード (型・本文・スタックトレース)。</summary>
        public readonly struct Entry
        {
            /// <summary>ログ種別。</summary>
            public LogType Type { get; }

            /// <summary>ログ本文。</summary>
            public string Message { get; }

            /// <summary>スタックトレース (スパイ用途で参照する場合に利用)。</summary>
            public string StackTrace { get; }

            internal Entry(LogType type, string message, string stackTrace)
            {
                Type = type;
                Message = message ?? string.Empty;
                StackTrace = stackTrace ?? string.Empty;
            }
        }

        private readonly List<Entry> _entries = new List<Entry>();
        private bool _disposed;

        /// <summary>
        /// 収集を開始する (購読開始)。<c>using</c> ブロックで利用すること。
        /// </summary>
        public LogScope()
        {
            Application.logMessageReceived += OnLogMessageReceived;
        }

        /// <summary>収集された全エントリ (発生順)。</summary>
        public IReadOnlyList<Entry> Entries => new ReadOnlyCollection<Entry>(_entries);

        /// <summary><see cref="LogType.Error"/> のエントリのみを抽出する。</summary>
        public IReadOnlyList<Entry> Errors =>
            new ReadOnlyCollection<Entry>(_entries.Where(e => e.Type == LogType.Error).ToList());

        /// <summary><see cref="LogType.Warning"/> のエントリのみを抽出する。</summary>
        public IReadOnlyList<Entry> Warnings =>
            new ReadOnlyCollection<Entry>(_entries.Where(e => e.Type == LogType.Warning).ToList());

        /// <summary><see cref="LogType.Exception"/> のエントリのみを抽出する。</summary>
        public IReadOnlyList<Entry> Exceptions =>
            new ReadOnlyCollection<Entry>(_entries.Where(e => e.Type == LogType.Exception).ToList());

        /// <summary>
        /// 収集済みエントリを破棄してリセットする (購読は維持)。
        /// </summary>
        public void Reset()
        {
            _entries.Clear();
        }

        /// <summary>
        /// 指定 <paramref name="type"/> かつ本文に <paramref name="substring"/> を含むエントリ数を返す。
        /// </summary>
        /// <param name="type">対象ログ種別。</param>
        /// <param name="substring">本文に含まれるべき部分文字列 (<see langword="null"/> 不可)。</param>
        /// <returns>条件に一致したエントリ数。</returns>
        public int CountContaining(LogType type, string substring)
        {
            if (substring == null) throw new ArgumentNullException(nameof(substring));
            var count = 0;
            foreach (var e in _entries)
            {
                if (e.Type == type && e.Message != null && e.Message.Contains(substring))
                {
                    count++;
                }
            }
            return count;
        }

        /// <summary>
        /// 収集済みエントリを <see cref="LogAssert.Expect(LogType, string)"/> へ転送し、
        /// 「想定外のログ未発生」を <see cref="LogAssert.NoUnexpectedReceived"/> で締める
        /// 共通フローを提供する。後続タスクが「Debug.LogError が 1 回だけ」を検証する際に
        /// 本ヘルパで収集 → 期待登録 → 検証の順を一括で実行できる。
        /// </summary>
        /// <param name="onlyTypes">
        /// 期待として登録する対象ログ種別。<see langword="null"/> または空配列の場合は
        /// <see cref="LogType.Error"/> / <see cref="LogType.Warning"/> / <see cref="LogType.Exception"/>
        /// を対象とする。
        /// </param>
        public void ForwardToLogAssertAndVerifyNoUnexpected(params LogType[] onlyTypes)
        {
            HashSet<LogType> filter;
            if (onlyTypes == null || onlyTypes.Length == 0)
            {
                filter = new HashSet<LogType> { LogType.Error, LogType.Warning, LogType.Exception };
            }
            else
            {
                filter = new HashSet<LogType>(onlyTypes);
            }

            foreach (var entry in _entries)
            {
                if (filter.Contains(entry.Type))
                {
                    LogAssert.Expect(entry.Type, entry.Message);
                }
            }

            LogAssert.NoUnexpectedReceived();
        }

        /// <inheritdoc />
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            Application.logMessageReceived -= OnLogMessageReceived;
        }

        private void OnLogMessageReceived(string condition, string stackTrace, LogType type)
        {
            _entries.Add(new Entry(type, condition, stackTrace));
        }
    }
}
