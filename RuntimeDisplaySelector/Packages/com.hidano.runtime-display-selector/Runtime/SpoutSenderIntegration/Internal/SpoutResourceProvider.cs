using Klak.Spout;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Hidano.RuntimeDisplaySelector.Internal
{
    /// <summary>
    /// <see cref="Klak.Spout.SpoutSender"/> が内部で参照する
    /// <see cref="Klak.Spout.SpoutResources"/> (blit シェーダ参照を保持する <see cref="ScriptableObject"/>) を
    /// 解決する内部ヘルパ。
    /// </summary>
    /// <remarks>
    /// <para>
    /// KlakSpout の <c>SpoutSender._resources</c> は Inspector 経由で <c>AddComponent</c> された場合に
    /// .meta の default reference によって自動的に設定されるが、
    /// <c>GameObject.AddComponent&lt;SpoutSender&gt;()</c> をスクリプトから呼び出した場合は適用されない。
    /// この状態のまま <c>SpoutSender</c> を起動すると、ネイティブ側のセンダー登録 (OBS のソース名表示) は
    /// 行われるものの、内部の <c>Blitter.Blit</c> が <c>resrc.blitShader</c> を null 参照して NRE を吐き、
    /// 結果として OBS にはソース名だけが現れて映像が流れない症状になる
    /// (KlakSpout README "Scripting Interface" 節も runtime 生成時の <c>SetResources</c> 呼び出しを必須としている)。
    /// </para>
    /// <para>
    /// 解決順序:
    /// (1) <see cref="Resources.Load{T}(string)"/> で <c>SpoutResources</c> を検索 (将来パッケージ Resources/ に
    /// 同梱する場合の経路)、
    /// (2) Editor では <c>UnityEditor.AssetDatabase</c> 経由で KlakSpout 同梱アセットを検索、
    /// (3) いずれも失敗した場合は <see cref="ScriptableObject.CreateInstance{T}"/> +
    /// <see cref="Shader.Find(string)"/>(<c>"Hidden/Klak/Spout/Blit"</c>) でランタイム合成。
    /// </para>
    /// <para>
    /// 取得した <see cref="SpoutResources"/> は静的にキャッシュする。Unity のオーバーロード <c>!=</c>
    /// (fake-null 判定) によって PlayMode 終了時等に破棄された場合は次回 <see cref="Get"/> 呼び出しで
    /// 再取得される。
    /// </para>
    /// </remarks>
    internal static class SpoutResourceProvider
    {
        private const string BlitShaderName = "Hidden/Klak/Spout/Blit";
        private const string ResourcesLoadPath = "SpoutResources";

        private static SpoutResources _cached;

        /// <summary>
        /// 共有 <see cref="SpoutResources"/> を取得する。すべての解決経路が失敗した場合のみ <c>null</c> を返す。
        /// </summary>
        internal static SpoutResources Get()
        {
            if (_cached != null)
            {
                return _cached;
            }

            var resources = LoadFromResources();
            if (resources == null)
            {
                resources = LoadFromEditorAssetDatabase();
            }
            if (resources == null)
            {
                resources = CreateRuntimeFallback();
            }

            _cached = resources;
            return _cached;
        }

        private static SpoutResources LoadFromResources()
        {
            return Resources.Load<SpoutResources>(ResourcesLoadPath);
        }

        private static SpoutResources LoadFromEditorAssetDatabase()
        {
#if UNITY_EDITOR
            var guids = AssetDatabase.FindAssets("t:" + nameof(SpoutResources));
            if (guids == null)
            {
                return null;
            }
            for (var i = 0; i < guids.Length; i++)
            {
                var path = AssetDatabase.GUIDToAssetPath(guids[i]);
                if (string.IsNullOrEmpty(path))
                {
                    continue;
                }
                var asset = AssetDatabase.LoadAssetAtPath<SpoutResources>(path);
                if (asset != null)
                {
                    return asset;
                }
            }
#endif
            return null;
        }

        private static SpoutResources CreateRuntimeFallback()
        {
            var shader = Shader.Find(BlitShaderName);
            if (shader == null)
            {
                Debug.LogError(
                    "RuntimeDisplaySelector: Shader '" + BlitShaderName + "' was not found. " +
                    "KlakSpout の Blit シェーダがビルドに含まれていない可能性があります " +
                    "(Project Settings > Graphics > Always Included Shaders に追加するか、" +
                    "シーン内で参照されるアセットから到達可能な状態にしてください)。" +
                    "解決できないため Spout 送信は OBS 側にソース名のみが表示され、映像が流れない状態になります。");
                return null;
            }

            var resources = ScriptableObject.CreateInstance<SpoutResources>();
            resources.blitShader = shader;
            resources.hideFlags = HideFlags.HideAndDontSave;
            return resources;
        }
    }
}
