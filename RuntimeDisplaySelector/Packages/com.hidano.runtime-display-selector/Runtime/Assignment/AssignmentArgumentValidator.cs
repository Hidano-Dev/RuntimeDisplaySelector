using System;
using System.Globalization;
using UnityEngine;

namespace Hidano.RuntimeDisplaySelector
{
    /// <summary>
    /// <see cref="DisplayAssigner"/> の公開アサイン API における引数検証共通パイプラインを担う
    /// 内部ヘルパー (タスク 4.3)。
    /// </summary>
    /// <remarks>
    /// <para>
    /// 各検証メソッドは fail-fast で例外を投げ、内部状態を一切変更しない。検証順序は
    /// <see cref="DisplayAssigner"/> の公開メソッド実装側で「<c>null</c> → Destroyed →
    /// 論理ディスプレイ番号 → ViewportRect 範囲」の順に必ず行うことが契約であり、
    /// 検証段階で例外が投げられた時点で下位層 (<see cref="ISpoutSenderStore"/>) を一切呼ばない
    /// (Req 1.5 / 1.6 / 2.6 / 2.7 / 3.5 / 3.6 / 4.3 / 5.3 / 10.1 / 10.2 / 10.3 / 10.8)。
    /// </para>
    /// <para>
    /// Unity の <c>==</c> 演算子による fake-null 判定は <see cref="UnityEngine.Object"/> 派生型に
    /// 対する operator overload に依存するため、ジェネリック制約を使った汎用 API ではなく、
    /// 静的型 <see cref="UnityEngine.Object"/> を直接受け取る非ジェネリック API を提供する。
    /// 呼び出し側 (<see cref="DisplayAssigner.AssignCamera"/> /
    /// <see cref="DisplayAssigner.AssignRenderTexture"/>) は Camera / RenderTexture の派生型を
    /// 暗黙アップキャストで渡し、対応する型名 (<c>"Camera"</c> / <c>"RenderTexture"</c>) を
    /// 同時に明示する (<see cref="DestroyedUnityObjectException.ObjectTypeName"/> に転写される)。
    /// </para>
    /// <para>
    /// 本ヘルパーは Tests アセンブリ (<c>InternalsVisibleTo</c>) からのみ参照可能な internal 型であり、
    /// Runtime 公開 API サーフェスには出現しない。論理ディスプレイ番号の検証は責務分離の観点から
    /// <see cref="DisplayIndexValidator"/> が担当する。
    /// </para>
    /// </remarks>
    internal static class AssignmentArgumentValidator
    {
        /// <summary>
        /// 公開アサイン API へ渡された <see cref="UnityEngine.Object"/> 派生引数の <c>null</c> および
        /// Unity ライフサイクル上の Destroyed 状態 (fake-null) を検証する (Req 2.6 / 2.7 / 3.5 / 3.6 /
        /// 10.1 / 10.3)。
        /// </summary>
        /// <param name="value">
        /// 検証対象の Unity オブジェクト参照。<c>null</c> または Destroyed の場合に例外が投げられる。
        /// </param>
        /// <param name="objectTypeName">
        /// Destroyed 例外メッセージへ転写する対象型名 (例: <c>"Camera"</c>, <c>"RenderTexture"</c>)。
        /// </param>
        /// <param name="paramName">
        /// 例外発生時に <see cref="ArgumentException.ParamName"/> として基底へ転送するパラメータ名
        /// (例: <c>"camera"</c>, <c>"texture"</c>)。
        /// </param>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="value"/> が真に <c>null</c> 参照 (managed null) の場合 (Req 10.1)。
        /// </exception>
        /// <exception cref="DestroyedUnityObjectException">
        /// <paramref name="value"/> は managed null ではないが、Unity の <c>==</c> 演算子による
        /// fake-null 判定で Destroyed と判定される場合 (Req 10.3)。
        /// </exception>
        internal static void RequireAliveUnityObject(
            UnityEngine.Object value,
            string objectTypeName,
            string paramName)
        {
            if (ReferenceEquals(value, null))
            {
                throw new ArgumentNullException(paramName);
            }

            // 静的型 UnityEngine.Object に対する == はオーバーロードされた fake-null 判定を行う。
            if (value == null)
            {
                throw new DestroyedUnityObjectException(objectTypeName, paramName);
            }
        }

        /// <summary>
        /// ViewportRect (<see cref="UnityEngine.Camera.rect"/> 相当) の各成分 (x / y / width / height)
        /// が <c>[0, 1]</c> 範囲内にあることを検証する (Req 4.3)。範囲外成分が 1 つでもあれば
        /// <see cref="ArgumentOutOfRangeException"/> を投げ、内部状態を変更しない。
        /// </summary>
        /// <param name="viewportRect">検証対象の <see cref="Rect"/>。</param>
        /// <param name="paramName">
        /// 例外発生時に <see cref="ArgumentException.ParamName"/> として基底へ転送するパラメータ名
        /// (例: <c>"viewportRect"</c>)。
        /// </param>
        /// <exception cref="ArgumentOutOfRangeException">
        /// <paramref name="viewportRect"/> のいずれかの成分が <c>[0, 1]</c> 範囲外の場合 (Req 4.3)。
        /// </exception>
        internal static void RequireNormalizedViewportRect(Rect viewportRect, string paramName)
        {
            if (IsInRange(viewportRect.x)
                && IsInRange(viewportRect.y)
                && IsInRange(viewportRect.width)
                && IsInRange(viewportRect.height))
            {
                return;
            }

            throw new ArgumentOutOfRangeException(
                paramName,
                viewportRect,
                BuildOutOfRangeMessage(viewportRect));
        }

        private static bool IsInRange(float component)
        {
            return component >= 0f && component <= 1f;
        }

        private static string BuildOutOfRangeMessage(Rect viewportRect)
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                "ViewportRect components must be in [0, 1]. Actual: (x={0}, y={1}, width={2}, height={3}).",
                viewportRect.x,
                viewportRect.y,
                viewportRect.width,
                viewportRect.height);
        }
    }
}
