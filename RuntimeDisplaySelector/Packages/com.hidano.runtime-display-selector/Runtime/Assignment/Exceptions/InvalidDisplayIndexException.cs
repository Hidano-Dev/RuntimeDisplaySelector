using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Text;

namespace Hidano.RuntimeDisplaySelector
{
    /// <summary>
    /// 指定された論理ディスプレイ番号が <see cref="IDisplayInfoProvider"/> の有効集合
    /// (<see cref="IDisplayInfoProvider.GetDisplays"/> の戻り値に含まれる
    /// <see cref="DisplayInfo.Index"/> 集合) に存在しない場合に投げられる Runtime 公開例外。
    /// </summary>
    /// <remarks>
    /// <para>
    /// 本例外は <see cref="ArgumentException"/> を基底とし、呼び出し側が
    /// <c>catch (InvalidDisplayIndexException)</c> による narrow catch、もしくは既存の
    /// <c>catch (ArgumentException)</c> による広い捕捉のいずれでも扱えるよう設計されている
    /// (D-2 / Req 10.2)。
    /// </para>
    /// <para>
    /// <see cref="Exception.Message"/> には指定番号 (<see cref="SpecifiedIndex"/>) と
    /// 検証時点の有効集合 (<see cref="ValidIndexes"/>) の整形済み文字列を含める。
    /// メッセージ例: <c>"Display index 3 is not valid. Valid indexes: [0, 1, 2]."</c> (Req 5.4)。
    /// </para>
    /// </remarks>
    [Serializable]
    public sealed class InvalidDisplayIndexException : ArgumentException
    {
        /// <summary>
        /// 呼び出し側が指定し、検証で拒否された論理ディスプレイ番号。
        /// </summary>
        public int SpecifiedIndex { get; }

        /// <summary>
        /// 検証時点で有効と認められていた論理ディスプレイ番号の不変スナップショット。
        /// 入力が <c>null</c> の場合でも本プロパティは <c>null</c> を返さず、要素 0 件の
        /// 読み取り専用コレクションを返す。
        /// </summary>
        public IReadOnlyList<int> ValidIndexes { get; }

        /// <summary>
        /// <see cref="InvalidDisplayIndexException"/> の新しいインスタンスを生成する。
        /// </summary>
        /// <param name="specifiedIndex">呼び出し側が指定した論理ディスプレイ番号。</param>
        /// <param name="validIndexes">
        /// 検証時点で有効な論理ディスプレイ番号集合。<c>null</c> 可 (空集合として扱う)。
        /// 渡されたコレクションは内部で防御的にコピーされ、構築後に呼び出し側が変更しても
        /// <see cref="ValidIndexes"/> には影響しない。
        /// </param>
        public InvalidDisplayIndexException(int specifiedIndex, IReadOnlyList<int> validIndexes)
            : base(BuildMessage(specifiedIndex, validIndexes))
        {
            SpecifiedIndex = specifiedIndex;
            ValidIndexes = Snapshot(validIndexes);
        }

        /// <summary>
        /// <see cref="InvalidDisplayIndexException"/> の新しいインスタンスを <paramref name="paramName"/> 付きで生成する。
        /// </summary>
        /// <param name="specifiedIndex">呼び出し側が指定した論理ディスプレイ番号。</param>
        /// <param name="validIndexes">
        /// 検証時点で有効な論理ディスプレイ番号集合。<c>null</c> 可 (空集合として扱う)。
        /// </param>
        /// <param name="paramName">
        /// <see cref="ArgumentException.ParamName"/> として基底へ転送するパラメータ名 (例: <c>"displayIndex"</c>)。
        /// </param>
        public InvalidDisplayIndexException(int specifiedIndex, IReadOnlyList<int> validIndexes, string paramName)
            : base(BuildMessage(specifiedIndex, validIndexes), paramName)
        {
            SpecifiedIndex = specifiedIndex;
            ValidIndexes = Snapshot(validIndexes);
        }

        private static IReadOnlyList<int> Snapshot(IReadOnlyList<int> source)
        {
            if (source == null || source.Count == 0)
            {
                return Array.Empty<int>();
            }

            var copy = new int[source.Count];
            for (var i = 0; i < source.Count; i++)
            {
                copy[i] = source[i];
            }

            return new ReadOnlyCollection<int>(copy);
        }

        private static string BuildMessage(int specifiedIndex, IReadOnlyList<int> validIndexes)
        {
            var builder = new StringBuilder();
            builder.Append("Display index ");
            builder.Append(specifiedIndex.ToString(CultureInfo.InvariantCulture));
            builder.Append(" is not valid. Valid indexes: ");
            AppendIndexList(builder, validIndexes);
            builder.Append('.');
            return builder.ToString();
        }

        private static void AppendIndexList(StringBuilder builder, IReadOnlyList<int> indexes)
        {
            builder.Append('[');
            if (indexes != null)
            {
                for (var i = 0; i < indexes.Count; i++)
                {
                    if (i > 0)
                    {
                        builder.Append(", ");
                    }

                    builder.Append(indexes[i].ToString(CultureInfo.InvariantCulture));
                }
            }

            builder.Append(']');
        }
    }
}
