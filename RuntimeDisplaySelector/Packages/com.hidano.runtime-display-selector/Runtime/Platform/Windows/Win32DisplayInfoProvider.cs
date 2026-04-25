using System;
using System.Collections.Generic;
using UnityEngine;

namespace Hidano.RuntimeDisplaySelector.Platform.Windows
{
    /// <summary>
    /// Windows 向け <see cref="IDisplayInfoProvider"/> の具象実装。
    /// </summary>
    /// <remarks>
    /// <para>
    /// 呼び出し毎に <see cref="DisplayEnumerator.Enumerate(RateLimitedLogger)"/> を介して
    /// Win32 API を再実行し、結果をインスタンス内にキャッシュしない (Req 5.1, 5.2)。
    /// </para>
    /// <para>
    /// 非 Windows プラットフォームでは空の <see cref="IReadOnlyList{T}"/> を返し、
    /// プロセス内で初回のみ「Windows 専用」警告を出力する (Req 1.8, 1.9)。
    /// </para>
    /// <para>
    /// pure C# クラスとして提供され、<see cref="UnityEngine.MonoBehaviour"/> /
    /// <see cref="UnityEngine.ScriptableObject"/> を継承しない (Req 1.7, 8.1)。
    /// 引数なしの <c>new</c> でインスタンス化可能 (Req 8.3)。
    /// </para>
    /// </remarks>
    public sealed class Win32DisplayInfoProvider : IDisplayInfoProvider
    {
        private const string UnexpectedExceptionLogPrefix =
            "[RuntimeDisplaySelector] Win32DisplayInfoProvider.GetDisplays caught unexpected exception: ";

        internal delegate IReadOnlyList<DisplayInfo> EnumerateDelegate(RateLimitedLogger logger);

        private readonly PlatformGate _gate;
        private readonly RateLimitedLogger _logger;
        private readonly bool? _isWindowsOverrideForTesting;
        private readonly EnumerateDelegate _enumerate;

        /// <summary>
        /// 既定の <see cref="PlatformGate"/> / <see cref="RateLimitedLogger"/> /
        /// <see cref="DisplayEnumerator.Enumerate(RateLimitedLogger)"/> を組み合わせて生成する。
        /// </summary>
        public Win32DisplayInfoProvider()
            : this(
                gate: new PlatformGate(),
                logger: new RateLimitedLogger(),
                isWindowsOverrideForTesting: null,
                enumerate: DisplayEnumerator.Enumerate)
        {
        }

        // テスト容易性のための内部コンストラクタ。プロダクション経路では使用しない。
        // isWindowsOverrideForTesting が null の場合は実プラットフォーム判定を採用する。
        internal Win32DisplayInfoProvider(
            PlatformGate gate,
            RateLimitedLogger logger,
            bool? isWindowsOverrideForTesting,
            EnumerateDelegate enumerate)
        {
            _gate = gate ?? new PlatformGate();
            _logger = logger ?? new RateLimitedLogger();
            _isWindowsOverrideForTesting = isWindowsOverrideForTesting;
            _enumerate = enumerate ?? DisplayEnumerator.Enumerate;
        }

        internal PlatformGate Gate => _gate;

        internal RateLimitedLogger Logger => _logger;

        /// <summary>
        /// 現時点で OS が認識しているディスプレイ構成を返す。
        /// </summary>
        /// <remarks>
        /// 非 Windows 環境では空のリストを返し、初回のみ警告ログを出力する。
        /// 例外は伝播せず、Win32 API の失敗は内部でログ化される。
        /// </remarks>
        public IReadOnlyList<DisplayInfo> GetDisplays()
        {
            try
            {
                var isWindows = _isWindowsOverrideForTesting ?? _gate.IsWindows();
                if (!isWindows)
                {
                    _gate.NotifyIfNonWindowsOnceForTesting(_logger, isWindows: false);
                    return Array.Empty<DisplayInfo>();
                }
                return _enumerate(_logger);
            }
            catch (Exception ex)
            {
                Debug.LogError(UnexpectedExceptionLogPrefix + ex);
                return Array.Empty<DisplayInfo>();
            }
        }
    }
}
