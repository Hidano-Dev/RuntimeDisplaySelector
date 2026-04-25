using System;
using System.Globalization;
using System.Text;

namespace Hidano.RuntimeDisplaySelector
{
    /// <summary>
    /// Unity の <c>==</c> 演算子による fake-null 判定で Destroyed と判定された
    /// <see cref="UnityEngine.Object"/> 派生型 (例: <see cref="UnityEngine.Camera"/>,
    /// <see cref="UnityEngine.RenderTexture"/>) が公開アサイン API へ渡された場合に
    /// 投げられる Runtime 公開例外。
    /// </summary>
    /// <remarks>
    /// <para>
    /// 本例外は <see cref="ArgumentException"/> を基底とし、呼び出し側が
    /// <c>catch (DestroyedUnityObjectException)</c> による narrow catch、もしくは
    /// 既存の <c>catch (ArgumentException)</c> による広い捕捉のいずれでも扱える
    /// よう設計されている (D-4 / Req 10.3)。
    /// </para>
    /// <para>
    /// <see cref="ArgumentNullException"/> とは区別して送出されるため、利用側は
    /// 「参照は通常 null」 (<see cref="ArgumentNullException"/>) と
    /// 「参照は非 null だが Unity ライフサイクル上は破棄済 (fake-null)」
    /// (<see cref="DestroyedUnityObjectException"/>) を別個にハンドリングできる。
    /// </para>
    /// <para>
    /// <see cref="Exception.Message"/> には Destroyed と判定された対象型名
    /// (<see cref="ObjectTypeName"/>) と <paramref name="paramName"/> 由来の
    /// パラメータ名が含まれる (例:
    /// <c>"Camera is destroyed and cannot be assigned. (Parameter 'camera')"</c>) (Req 10.3 / 10.4)。
    /// </para>
    /// </remarks>
    [Serializable]
    public sealed class DestroyedUnityObjectException : ArgumentException
    {
        /// <summary>
        /// Destroyed と判定された対象オブジェクトの型名 (例: <c>"Camera"</c>,
        /// <c>"RenderTexture"</c>)。コンストラクタへ <c>null</c> または空文字列が
        /// 渡された場合は <c>"UnityEngine.Object"</c> にフォールバックする。
        /// </summary>
        public string ObjectTypeName { get; }

        /// <summary>
        /// <see cref="DestroyedUnityObjectException"/> の新しいインスタンスを生成する。
        /// </summary>
        /// <param name="objectTypeName">
        /// Destroyed と判定された対象オブジェクトの型名。<c>null</c> または空文字列の場合は
        /// <c>"UnityEngine.Object"</c> として扱う (D-4 / Req 10.3)。
        /// </param>
        /// <param name="paramName">
        /// <see cref="ArgumentException.ParamName"/> として基底へ転送するパラメータ名
        /// (例: <c>"camera"</c>, <c>"texture"</c>)。
        /// </param>
        public DestroyedUnityObjectException(string objectTypeName, string paramName)
            : base(BuildMessage(NormalizeTypeName(objectTypeName)), paramName)
        {
            ObjectTypeName = NormalizeTypeName(objectTypeName);
        }

        private static string NormalizeTypeName(string objectTypeName)
        {
            return string.IsNullOrEmpty(objectTypeName)
                ? "UnityEngine.Object"
                : objectTypeName;
        }

        private static string BuildMessage(string objectTypeName)
        {
            var builder = new StringBuilder();
            builder.Append(objectTypeName);
            builder.Append(" is destroyed and cannot be assigned.");
            return builder.ToString();
        }
    }
}
