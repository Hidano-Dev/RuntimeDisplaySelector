using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Hidano.RuntimeDisplaySelector.Editor
{
    /// <summary>
    /// <see cref="RuntimeDisplaySelector"/> 用 CustomEditor (entry-point-facade tasks.md
    /// タスク 9.1 雛形 / タスク 9.2 ディスプレイ列挙表示)。Editor アセンブリ
    /// (<c>Hidano.RuntimeDisplaySelector.Editor</c>) に配置することで、Runtime アセンブリ
    /// (<c>Hidano.RuntimeDisplaySelector</c>) に <c>UnityEditor</c> 名前空間依存を持ち込まない
    /// (Req 8.1 / Req 13.5 / package-foundation Req 2.7).
    /// </summary>
    /// <remarks>
    /// <para>
    /// <see cref="OnInspectorGUI"/> は <c>DrawDefaultInspector()</c> による既定描画の後ろに
    /// ディスプレイ列挙セクションを描画する (Req 8.2 / 8.3 / 8.4)。
    /// Edit Mode では <see cref="EditModeProviderFactory"/> 経由で一時的な
    /// <see cref="IDisplayInfoProvider"/> を生成し、<c>using</c> 相当 (動的
    /// <c>is IDisposable</c> 判定 + Dispose) でリソースを解放する (タスク 9.2 観測条件)。
    /// Play Mode では <see cref="RuntimeDisplaySelector.Current"/> から既存
    /// <see cref="IDisplayInfoProvider"/> を取得し、列挙結果を再利用する (Req 8.3)。
    /// </para>
    /// <para>
    /// 例外 catch + <see cref="EditorGUILayout.HelpBox"/> 表示はタスク 9.3 のスコープ。
    /// 本タスクでは正常系の列挙表示と空配列時の「ディスプレイ未検出」メッセージのみを担う。
    /// </para>
    /// <para>
    /// 本クラスは <c>internal</c> + <c>sealed</c> である。<c>internal</c> は本 Editor アセンブリ外
    /// (Runtime / 他パッケージ) からの参照を禁止する境界保証 (Req 13.5 / D-13)、<c>sealed</c> は
    /// CustomEditor サブクラス化による予期せぬ Inspector 描画上書きの禁止を意図する。
    /// </para>
    /// </remarks>
    [CustomEditor(typeof(RuntimeDisplaySelector))]
    internal sealed class RuntimeDisplaySelectorEditor : UnityEditor.Editor
    {
        /// <summary>
        /// 列挙結果が空配列のときに <see cref="EditorGUILayout.HelpBox"/> へ提示する文言
        /// (Req 8.4 / タスク 9.2 観測条件)。テストから直接参照するため <c>internal const</c> として公開する。
        /// </summary>
        internal const string NoDisplaysMessage = "ディスプレイ未検出";

        /// <summary>
        /// ディスプレイ一覧セクションの見出し (Req 8.4 読み取り専用表示の視覚区切り)。
        /// </summary>
        internal const string DisplayListHeader = "ディスプレイ一覧 (読み取り専用)";

        /// <summary>
        /// 下位層からの例外を <see cref="EditorGUILayout.HelpBox"/> に表示する際の固定プレフィクス
        /// (Req 8.5、タスク 9.3)。整形は <see cref="FormatErrorMessage"/> に集約する。
        /// </summary>
        internal const string DisplayListErrorPrefix = "ディスプレイ一覧を取得できませんでした";

        /// <summary>
        /// Edit Mode で一時 <see cref="IDisplayInfoProvider"/> を生成するファクトリ。
        /// 既定では <c>display-info-provider</c> spec の具象 (<c>Win32DisplayInfoProvider</c>) を
        /// 直接 <c>new</c> する (タスク 9.2 が許容する「具象の直接 <c>new</c>」経路、Req 8.2)。
        /// EditMode テストではモック <see cref="IDisplayInfoProvider"/> を返す関数を差し替えることで、
        /// Win32 API 副作用なしに列挙ロジックを検証可能にする。
        /// </summary>
        /// <remarks>
        /// <para>
        /// 本ファクトリで生成された provider は呼び出し終了時に <c>(provider as IDisposable)?.Dispose()</c>
        /// で解放される。Win32 具象は <c>IDisposable</c> を実装しないため (display-info-provider Req 8.4
        /// 条件付き不適用)、no-op となる。Disposable なモックを差し込んだ場合のみ実 Dispose が走る。
        /// </para>
        /// </remarks>
        internal static Func<IDisplayInfoProvider> EditModeProviderFactory =
            () => new Hidano.RuntimeDisplaySelector.Platform.Windows.Win32DisplayInfoProvider();

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            DrawDisplayListSection();
        }

        /// <summary>
        /// Inspector に「ディスプレイ一覧 (読み取り専用)」セクションを描画する (Req 8.2 / 8.3 / 8.4 / 8.5)。
        /// Edit Mode と Play Mode で取得元を切り替え、下位層例外は <see cref="TryFetchDisplaysFromEditMode"/> /
        /// <see cref="TryFetchDisplaysFromCurrent"/> 経由で catch して <see cref="EditorGUILayout.HelpBox"/> に集約する。
        /// </summary>
        private void DrawDisplayListSection()
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField(DisplayListHeader, EditorStyles.boldLabel);

            var result = Application.isPlaying
                ? TryFetchDisplaysFromCurrent(RuntimeDisplaySelector.Current)
                : TryFetchDisplaysFromEditMode(EditModeProviderFactory);

            if (result.HasError)
            {
                // Req 8.5: 例外は HelpBox で控えめに通知し、Editor UI スレッドへ伝播させない。
                EditorGUILayout.HelpBox(result.ErrorMessage, MessageType.Error);
                return;
            }

            RenderDisplayList(result.Displays);
        }

        /// <summary>
        /// Edit Mode 用: <paramref name="factory"/> で一時 <see cref="IDisplayInfoProvider"/> を生成し
        /// 列挙結果を取得する (Req 8.2)。生成された provider が <see cref="IDisposable"/> を実装する場合は
        /// <c>finally</c> 経路で確実に <see cref="IDisposable.Dispose"/> を呼び、リソースを Editor 終了時まで
        /// 保持しない (タスク 9.2 観測条件、design.md D-13)。
        /// </summary>
        /// <param name="factory">一時 <see cref="IDisplayInfoProvider"/> を生成するファクトリ。</param>
        /// <returns>
        /// 取得したディスプレイ一覧。<paramref name="factory"/> が <c>null</c> を返した場合や
        /// <see cref="IDisplayInfoProvider.GetDisplays"/> が <c>null</c> を返した場合は空配列を返す。
        /// </returns>
        /// <exception cref="ArgumentNullException">
        /// <paramref name="factory"/> 自体が <c>null</c> の場合。
        /// </exception>
        internal static IReadOnlyList<DisplayInfo> FetchDisplaysFromEditMode(Func<IDisplayInfoProvider> factory)
        {
            if (factory == null)
            {
                throw new ArgumentNullException(nameof(factory));
            }

            var provider = factory();
            if (provider == null)
            {
                return Array.Empty<DisplayInfo>();
            }

            try
            {
                return provider.GetDisplays() ?? Array.Empty<DisplayInfo>();
            }
            finally
            {
                (provider as IDisposable)?.Dispose();
            }
        }

        /// <summary>
        /// Play Mode 用: <see cref="RuntimeDisplaySelector.Current"/> 経由で既存
        /// <see cref="IDisplayInfoProvider"/> から列挙結果を取得する (Req 8.3)。
        /// </summary>
        /// <param name="current">Play Mode 中に存在する Facade インスタンス。<c>null</c> 許容。</param>
        /// <returns>
        /// <paramref name="current"/> または <c>DisplayInfoProvider</c> が <c>null</c> の場合は空配列、
        /// それ以外は <see cref="IDisplayInfoProvider.GetDisplays"/> の結果を返す。
        /// </returns>
        internal static IReadOnlyList<DisplayInfo> FetchDisplaysFromCurrent(RuntimeDisplaySelector current)
        {
            if (current == null)
            {
                return Array.Empty<DisplayInfo>();
            }

            var provider = current.DisplayInfoProvider;
            if (provider == null)
            {
                return Array.Empty<DisplayInfo>();
            }

            return provider.GetDisplays() ?? Array.Empty<DisplayInfo>();
        }

        /// <summary>
        /// 1 件の <see cref="DisplayInfo"/> を Inspector 1 行表示用文字列に整形する (Req 8.4)。
        /// 「論理ディスプレイ番号 / 名称 / 解像度」の 3 情報を含む。
        /// </summary>
        internal static string FormatDisplayLine(DisplayInfo info)
        {
            return $"#{info.Index}  {info.Name}  ({info.Width} x {info.Height})";
        }

        /// <summary>
        /// 下位層例外から HelpBox 表示文字列を生成する (Req 8.5、タスク 9.3)。
        /// 形式: <c>"ディスプレイ一覧を取得できませんでした: {例外メッセージ}"</c>。
        /// <paramref name="ex"/> が <c>null</c> の場合はプレフィクスのみを返し、UI 描画を中断させない。
        /// </summary>
        internal static string FormatErrorMessage(Exception ex)
        {
            if (ex == null)
            {
                return DisplayListErrorPrefix;
            }
            return $"{DisplayListErrorPrefix}: {ex.Message}";
        }

        /// <summary>
        /// ディスプレイ列挙の取得結果 (成功時の <see cref="Displays"/> または失敗時の <see cref="ErrorMessage"/>) を
        /// 集約する読み取り専用構造体 (Req 8.5、タスク 9.3)。<see cref="DrawDisplayListSection"/> は本構造体の
        /// <see cref="HasError"/> をもとに描画分岐 (HelpBox エラー / 通常一覧 / 「ディスプレイ未検出」) を切り替える。
        /// </summary>
        internal readonly struct DisplayListFetchResult
        {
            public DisplayListFetchResult(IReadOnlyList<DisplayInfo> displays, string errorMessage)
            {
                Displays = displays;
                ErrorMessage = errorMessage;
            }

            /// <summary>成功時の列挙結果。失敗時は <c>null</c>。</summary>
            public IReadOnlyList<DisplayInfo> Displays { get; }

            /// <summary>失敗時の HelpBox 表示用文言。成功時は <c>null</c>。</summary>
            public string ErrorMessage { get; }

            /// <summary><see cref="ErrorMessage"/> が設定されているか (= 例外が catch されたか)。</summary>
            public bool HasError => ErrorMessage != null;

            internal static DisplayListFetchResult Success(IReadOnlyList<DisplayInfo> displays)
                => new DisplayListFetchResult(displays ?? Array.Empty<DisplayInfo>(), null);

            internal static DisplayListFetchResult Failure(Exception ex)
                => new DisplayListFetchResult(null, FormatErrorMessage(ex));
        }

        /// <summary>
        /// Edit Mode 用 (Req 8.2 / 8.5、タスク 9.3): <see cref="FetchDisplaysFromEditMode"/> をラップし、
        /// 下位層からの例外を catch して <see cref="DisplayListFetchResult"/> に集約する。Editor UI スレッドへ
        /// 例外を伝播させないため、<paramref name="factory"/> が <c>null</c> のケースも例外化せず Failure として返す。
        /// </summary>
        /// <remarks>
        /// 取得経路本体 (<see cref="FetchDisplaysFromEditMode"/>) の <c>try/finally</c> によって、
        /// 一時 <see cref="IDisplayInfoProvider"/> は例外発生時にも確実に Dispose される (タスク 9.2 観測条件と整合)。
        /// </remarks>
        internal static DisplayListFetchResult TryFetchDisplaysFromEditMode(Func<IDisplayInfoProvider> factory)
        {
            try
            {
                if (factory == null)
                {
                    // factory == null は契約違反だが Editor UI 描画を中断させないため Failure として返す。
                    return DisplayListFetchResult.Failure(new ArgumentNullException(nameof(factory)));
                }
                return DisplayListFetchResult.Success(FetchDisplaysFromEditMode(factory));
            }
            catch (Exception ex)
            {
                return DisplayListFetchResult.Failure(ex);
            }
        }

        /// <summary>
        /// Play Mode 用 (Req 8.3 / 8.5、タスク 9.3): <see cref="FetchDisplaysFromCurrent"/> をラップし、
        /// 下位層からの例外を catch して <see cref="DisplayListFetchResult"/> に集約する。
        /// </summary>
        internal static DisplayListFetchResult TryFetchDisplaysFromCurrent(RuntimeDisplaySelector current)
        {
            try
            {
                return DisplayListFetchResult.Success(FetchDisplaysFromCurrent(current));
            }
            catch (Exception ex)
            {
                return DisplayListFetchResult.Failure(ex);
            }
        }

        /// <summary>
        /// 列挙結果を Inspector に読み取り専用描画する (Req 8.4)。空配列の場合は
        /// <see cref="EditorGUILayout.HelpBox"/> で <see cref="NoDisplaysMessage"/> を表示する
        /// (タスク 9.2 観測条件)。
        /// </summary>
        private static void RenderDisplayList(IReadOnlyList<DisplayInfo> displays)
        {
            if (displays == null || displays.Count == 0)
            {
                EditorGUILayout.HelpBox(NoDisplaysMessage, MessageType.Info);
                return;
            }

            // EditorGUI.DisabledScope で書き込み禁止を視覚化し、Req 8.4「読み取り専用」契約を pin する。
            using (new EditorGUI.DisabledScope(disabled: true))
            {
                foreach (var info in displays)
                {
                    EditorGUILayout.LabelField(FormatDisplayLine(info));
                }
            }
        }
    }
}
