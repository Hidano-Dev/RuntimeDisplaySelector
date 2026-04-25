using System;
using System.Collections.Generic;
using UnityEngine;

namespace Hidano.RuntimeDisplaySelector.Platform.Windows
{
    /// <summary>
    /// Windows 向け <see cref="IDisplayInfoProvider"/> の具象実装。
    /// Win32 API (<c>EnumDisplayMonitorsW</c> / <c>GetMonitorInfoW</c> /
    /// <c>EnumDisplayDevicesW</c> / <c>EnumDisplaySettingsW</c>) を通じて
    /// OS が認識するディスプレイ構成を取得する。
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>(a) 呼び出し毎の Win32 API 実行 / キャッシュなし</b>:
    /// <see cref="GetDisplays"/> は呼び出し毎に
    /// <see cref="DisplayEnumerator.Enumerate(RateLimitedLogger)"/> を介して
    /// Win32 API を再実行し、結果を複数呼び出しにわたってキャッシュしない (Req 5.1, 5.2)。
    /// 単一呼び出し内部のローカル変数による中間キャッシュのみ許容される。
    /// </para>
    /// <para>
    /// <b>(b) 高頻度呼び出し非推奨</b>:
    /// 親要求定義書 6.2 (1 回あたり 10 ms 未満を目安) を維持するため、
    /// 毎フレーム呼び出し等の高頻度ポーリングは推奨されない (Req 5.5)。
    /// ディスプレイ構成変化の検知が必要な場合、利用側でデバウンス / ポーリング間隔を
    /// 設計すること。<c>WM_DISPLAYCHANGE</c> 等の OS イベント購読は本実装の
    /// スコープ外である (Req 5.6)。
    /// </para>
    /// <para>
    /// <b>(c) per-monitor DPI aware 環境前提</b>:
    /// 本実装は実行プロセスが per-monitor DPI aware であることを前提とし、
    /// <see cref="DisplayInfo.Width"/> / <see cref="DisplayInfo.Height"/> として
    /// OS が当該ディスプレイに対して現在出力している実モード解像度
    /// (<c>DEVMODE.dmPelsWidth</c> / <c>dmPelsHeight</c>) を返す (Req 4.4)。
    /// </para>
    /// <para>
    /// <b>(d) DPI awareness を変更しない</b>:
    /// 本実装は <c>SetProcessDpiAwarenessContext</c> を含む プロセス DPI awareness を
    /// 変更する Win32 API を呼び出さない (Req 4.5)。Unity プロセスの DPI 設定には介入しない。
    /// </para>
    /// <para>
    /// <b>(e) DPI aware でない場合の仮想化値</b>:
    /// Unity プロセスが per-monitor DPI aware でない場合、Width / Height に
    /// DPI スケーリングで仮想化された値が返る可能性がある (Req 4.6)。
    /// この場合の動作は OS / Unity バージョン依存であり、本実装はこれを補正しない。
    /// </para>
    /// <para>
    /// <b>(f) Unity メインスレッド専用</b>:
    /// 本実装は Unity メインスレッドからの呼び出しのみをサポートする (Req 8.6)。
    /// 複数スレッドからの同時呼び出しの振る舞いは未定義である。
    /// <c>UnityEngine.Debug</c> 等のログ API もメインスレッド前提のため、
    /// 別スレッドからの呼び出しを行わないこと。
    /// </para>
    /// <para>
    /// <b>(g) Name フォールバック順序</b>:
    /// <see cref="DisplayInfo.Name"/> は次の順序で解決される (Req 3.8):
    /// (1) Friendly Name = <c>EnumDisplayDevicesW.DeviceString</c> (アダプタ / モニタ名相当) →
    /// (2) Device Name = <c>MONITORINFOEXW.szDevice</c> (例: <c>\\.\DISPLAY1</c>) →
    /// (3) 代替文字列 <c>"Display {index}"</c>。
    /// 本実装は CCD API (<c>DisplayConfigGetDeviceInfo</c>) や EDID 解析を採用しないため、
    /// 同一モデルが複数並ぶ構成では Friendly Name のみでの識別はできず、
    /// 論理ディスプレイ番号 (<see cref="DisplayInfo.Index"/>) を併用すること。
    /// </para>
    /// <para>
    /// <b>(h) 論理ディスプレイ番号の変動</b>:
    /// 論理番号は <c>EnumDisplayMonitorsW</c> のコールバック呼び出し順に 0 始まりで
    /// 付与される (Req 2.6)。ホットプラグ / 順序変更 / 解像度変更等で OS の列挙順が
    /// 変化した場合、再列挙時に同一物理ディスプレイへの番号が変化しうる。
    /// 永続化値との同期タイミングは利用側の責任であり、論理番号を恒久的識別子として
    /// 用いてはならない。
    /// </para>
    /// <para>
    /// <b>(i) CCD / EDID 非採用</b>:
    /// 本 spec のスコープでは <c>DisplayConfigGetDeviceInfo</c> 等の CCD API および
    /// レジストリ EDID 解析は採用しない (Req 3.8)。高精度な Friendly Name 取得や
    /// 物理パネル個体識別は将来要件として扱う。
    /// </para>
    /// <para>
    /// <b>IDisposable 不採用</b>:
    /// 本実装はネイティブハンドル (HMONITOR) を <see cref="GetDisplays"/> の
    /// 呼び出しスコープ内でしか保持せず、永続的なアンマネージドリソースを抱えないため
    /// <see cref="System.IDisposable"/> を実装しない (Req 8.4 の条件付き不適用)。
    /// </para>
    /// <para>
    /// <b>その他のクラス特性</b>:
    /// pure C# クラスとして提供され、<see cref="UnityEngine.MonoBehaviour"/> /
    /// <see cref="UnityEngine.ScriptableObject"/> を継承しない (Req 1.7, 8.1)。
    /// Unity ライフサイクル (<c>Awake</c> / <c>Start</c> / <c>Update</c>) に依存せず、
    /// 引数なしの <c>new</c> で直接インスタンス化可能 (Req 8.2, 8.3)。
    /// <c>UnityEditor.*</c> および <see cref="UnityEngine.Display"/>.<c>displays</c> に
    /// 依存しない (Req 1.6, 6.4, 8.5)。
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
        /// 現時点で OS が認識しているディスプレイ構成を、論理ディスプレイ番号
        /// (<see cref="DisplayInfo.Index"/>) の昇順で並ぶ読み取り専用コレクションとして返す。
        /// </summary>
        /// <remarks>
        /// <para>
        /// <b>(a) 呼び出し毎の Win32 API 実行 / キャッシュなし</b>:
        /// 本メソッドは呼び出すたびに <c>EnumDisplayMonitorsW</c> /
        /// <c>GetMonitorInfoW</c> / <c>EnumDisplayDevicesW</c> /
        /// <c>EnumDisplaySettingsW</c> を再実行し、結果を複数呼び出しにわたって
        /// キャッシュしない (Req 5.1, 5.2)。ホットプラグや解像度変更は次回呼び出し時に
        /// 反映される。
        /// </para>
        /// <para>
        /// <b>(b) 高頻度呼び出し非推奨</b>:
        /// 親要求定義書 6.2 のパフォーマンス目安 (1 回 10 ms 未満) を維持するため、
        /// 毎フレーム等の高頻度呼び出しは推奨されない (Req 5.5)。
        /// </para>
        /// <para>
        /// <b>(c)(d)(e) DPI awareness</b>:
        /// per-monitor DPI aware 環境を前提とし (Req 4.5, 4.6)、本実装は DPI awareness を
        /// 変更しない。プロセスが DPI aware でない場合、Width / Height に仮想化された値が
        /// 返る可能性がある。詳細はクラスコメントを参照。
        /// </para>
        /// <para>
        /// <b>(f) スレッド安全性</b>:
        /// Unity メインスレッド専用 (Req 8.6)。複数スレッドからの同時呼び出しの挙動は未定義。
        /// </para>
        /// <para>
        /// <b>(g) Name フォールバック順序</b>:
        /// Friendly Name (<c>EnumDisplayDevicesW.DeviceString</c>) →
        /// Device Name (<c>MONITORINFOEXW.szDevice</c>) →
        /// 代替文字列 (<c>"Display {index}"</c>) の順で解決され、
        /// <see cref="DisplayInfo.Name"/> が空文字 / <see langword="null"/> となることはない (Req 3.6, 3.8)。
        /// </para>
        /// <para>
        /// <b>(h) 論理番号の変動</b>:
        /// <see cref="DisplayInfo.Index"/> は OS 列挙順に従う 0 始まり連番であり、
        /// ホットプラグ等でディスプレイ構成が変化した場合は再列挙時に番号が変化しうる (Req 2.6)。
        /// </para>
        /// <para>
        /// <b>(i) CCD / EDID 非採用</b>:
        /// 本実装は CCD API (<c>DisplayConfigGetDeviceInfo</c>) や EDID 解析を行わない (Req 3.8)。
        /// </para>
        /// <para>
        /// <b>非 Windows 環境</b>:
        /// 空の <see cref="IReadOnlyList{T}"/> を返し、プロセス内で初回のみ
        /// 「Windows 専用」警告ログを出力する (Req 1.8, 1.9)。
        /// </para>
        /// <para>
        /// <b>例外契約</b>:
        /// Win32 API 呼び出しの失敗および想定外の例外はすべて内部で捕捉され、
        /// 呼び出し元には伝播しない (Req 7.6)。失敗内容は <c>UnityEngine.Debug</c> へ
        /// レート制限付きでログ出力される (Req 7.7)。引数なしのため
        /// <see cref="System.ArgumentNullException"/> 等のプログラミングエラーも発生しない。
        /// </para>
        /// </remarks>
        /// <returns>
        /// 論理ディスプレイ番号 (0 始まり) の昇順で並ぶ
        /// <see cref="DisplayInfo"/> の読み取り専用リスト。<see langword="null"/> ではない。
        /// 非 Windows 環境および Win32 API 致命的失敗時は空リスト。
        /// </returns>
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
