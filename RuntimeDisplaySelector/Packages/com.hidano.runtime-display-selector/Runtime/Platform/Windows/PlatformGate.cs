using UnityEngine;

namespace Hidano.RuntimeDisplaySelector.Platform.Windows
{
    /// <summary>
    /// Windows プラットフォーム判定と、非 Windows 環境での 1 回限り警告発火を担うゲート。
    /// </summary>
    /// <remarks>
    /// プロセス内で 1 回限りの警告発火フラグ <c>_warned</c> を静的に保持する。
    /// Unity メインスレッド専用契約に従う (<c>volatile</c> で二重発火を抑制)。
    /// </remarks>
    internal sealed class PlatformGate
    {
        private const string NonWindowsWarningKey = "NonWindowsPlatform";
        private const string NonWindowsWarningMessage =
            "本パッケージは Windows 専用です。非 Windows プラットフォームでは空のディスプレイ一覧を返します。";

        private static volatile bool _warned;

        /// <summary>現在のランタイムが Windows (Editor または Standalone) かを返す。</summary>
        internal bool IsWindows()
        {
            return IsWindowsPlatform(Application.platform);
        }

        /// <summary>非 Windows 環境で初回のみ警告ログを出力する。</summary>
        /// <param name="logger">レート制限付きロガー。</param>
        internal void NotifyIfNonWindowsOnce(RateLimitedLogger logger)
        {
            NotifyIfNonWindowsCore(logger, IsWindows());
        }

        /// <summary>
        /// テスト用: プラットフォーム判定値を外部注入して 1 回警告ロジックを検証する。
        /// </summary>
        internal void NotifyIfNonWindowsOnceForTesting(RateLimitedLogger logger, bool isWindows)
        {
            NotifyIfNonWindowsCore(logger, isWindows);
        }

        /// <summary>テスト用: プロセス静的な警告済みフラグをリセットする。</summary>
        internal static void ResetWarnedFlagForTesting()
        {
            _warned = false;
        }

        private static void NotifyIfNonWindowsCore(RateLimitedLogger logger, bool isWindows)
        {
            if (isWindows)
            {
                return;
            }
            if (_warned)
            {
                return;
            }
            _warned = true;
            logger.LogWarningOnce(NonWindowsWarningKey, NonWindowsWarningMessage);
        }

        private static bool IsWindowsPlatform(RuntimePlatform platform)
        {
            return platform == RuntimePlatform.WindowsEditor
                || platform == RuntimePlatform.WindowsPlayer;
        }
    }
}
