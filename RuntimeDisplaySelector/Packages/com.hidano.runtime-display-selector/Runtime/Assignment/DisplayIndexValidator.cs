using System;
using System.Collections.Generic;

namespace Hidano.RuntimeDisplaySelector
{
    /// <summary>
    /// 論理ディスプレイ番号の有効性を <see cref="IDisplayInfoProvider"/> の現時点列挙結果に
    /// 照らして検証する内部ヘルパー (タスク 4.2)。
    /// </summary>
    /// <remarks>
    /// <para>
    /// アサイン API 呼び出し毎に <see cref="IDisplayInfoProvider.GetDisplays"/> を呼び、
    /// 戻り値の <see cref="DisplayInfo.Index"/> 集合に基づき検査する (Req 5.1 / 5.2 / 5.5)。
    /// 呼び出し間でのキャッシュは行わず、単一呼び出し内部でのみ列挙結果をローカル保持して
    /// 後続の中間 RT 解像度決定 (Req 7.2) 等に再利用することを想定する。
    /// </para>
    /// <para>
    /// <see cref="IDisplayInfoProvider.GetDisplays"/> が例外を投げた場合は呼び出し元へ
    /// そのまま再伝播され、本ヘルパー側では内部状態を変更しない (Req 5.6 / 10.6 / 10.7)。
    /// 検証失敗時は <see cref="InvalidDisplayIndexException"/> が投げられ、
    /// 上位 (<see cref="DisplayAssigner"/>) は <see cref="ISpoutSenderStore"/> 呼び出しを
    /// 行わずに失敗を呼び出し元へ返す (Req 5.3 / 10.2 / 10.8)。
    /// </para>
    /// </remarks>
    internal static class DisplayIndexValidator
    {
        /// <summary>
        /// 指定論理ディスプレイ番号が <paramref name="displayInfoProvider"/> の現行有効集合に
        /// 含まれることを検証し、列挙結果を呼び出し元へ返す。
        /// </summary>
        /// <param name="displayInfoProvider">検証に用いる Port。<c>null</c> 不可。</param>
        /// <param name="displayIndex">検証対象の 0 始まり論理ディスプレイ番号。</param>
        /// <param name="paramName">
        /// 例外発生時に <see cref="ArgumentException.ParamName"/> として伝搬するパラメータ名
        /// (例: <c>"displayIndex"</c>)。
        /// </param>
        /// <returns>
        /// 検証時点での列挙結果スナップショット。アサイン API 内部で
        /// <see cref="DisplayInfo.Width"/> / <see cref="DisplayInfo.Height"/> 等の後続再利用を
        /// 可能にするため、検証成功時は同一呼び出し内でローカル保持する目的で公開する (Req 5.5)。
        /// </returns>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="displayInfoProvider"/> が <c>null</c> の場合。
        /// </exception>
        /// <exception cref="InvalidDisplayIndexException">
        /// <paramref name="displayIndex"/> が列挙結果のいずれの <see cref="DisplayInfo.Index"/>
        /// にも一致しない場合 (Req 5.3 / 10.2)。<see cref="Exception.Message"/> には指定値と
        /// 検証時点の有効集合 (例: <c>"[0, 1, 2]"</c>) が含まれる (Req 5.4)。
        /// </exception>
        internal static IReadOnlyList<DisplayInfo> Validate(
            IDisplayInfoProvider displayInfoProvider,
            int displayIndex,
            string paramName)
        {
            if (displayInfoProvider == null)
            {
                throw new ArgumentNullException(nameof(displayInfoProvider));
            }

            // GetDisplays が例外を投げた場合は呼び出し元へそのまま再伝播する (Req 5.6 / 10.6 / 10.7)。
            var displays = displayInfoProvider.GetDisplays() ?? Array.Empty<DisplayInfo>();

            for (var i = 0; i < displays.Count; i++)
            {
                if (displays[i].Index == displayIndex)
                {
                    return displays;
                }
            }

            var validIndexes = new int[displays.Count];
            for (var i = 0; i < displays.Count; i++)
            {
                validIndexes[i] = displays[i].Index;
            }

            throw new InvalidDisplayIndexException(displayIndex, validIndexes, paramName);
        }
    }
}
