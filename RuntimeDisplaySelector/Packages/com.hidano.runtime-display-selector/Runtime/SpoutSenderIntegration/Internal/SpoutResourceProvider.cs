using System.Reflection;
using Klak.Spout;
using UnityEngine;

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
    /// <b>シェーダ選択方針:</b>
    /// 本パッケージは <c>Hidden/Hidano/RuntimeDisplaySelector/NoFlipBlit</c> (= V-flip 無し) を採用する。
    /// 標準 KlakSpout の <c>Hidden/Klak/Spout/Blit</c> はパス 0/1 で V-flip するが、本パッケージの
    /// Built-in Render Pipeline フォールバック / mirror 経路では <see cref="Camera.targetTexture"/> 経由で
    /// 内部 RT に直接書き込む構成のため、Unity 内部 GPU memory レイアウト都合で実際の pixel(0,0) は既に
    /// DX 慣例 (top-left) になっており、KlakSpout 標準シェーダの V-flip を適用すると OBS 側で上下反転して
    /// 見える。同じ blit パス API (<see cref="Klak.Spout.SpoutSender"/> 内部の <c>Blitter.Blit</c>) を使い
    /// つつ V-flip だけを打ち消した自前シェーダ (<see cref="ResourceShaderName"/>) を <c>SpoutResources</c>
    /// にバインドして渡すことで、OBS 側で正立方向に届く。
    /// </para>
    /// <para>
    /// 取得した <see cref="SpoutResources"/> は静的にキャッシュする。Unity のオーバーロード <c>!=</c>
    /// (fake-null 判定) によって PlayMode 終了時等に破棄された場合は次回 <see cref="Get"/> 呼び出しで
    /// 再合成される。
    /// </para>
    /// </remarks>
    internal static class SpoutResourceProvider
    {
        // KlakSpout 標準シェーダを採用する。本パッケージの Built-in fallback / mirror 経路は
        // camera.targetTexture 経由で内部 RT に直接書き込むため、内部 RT は Unity の Y-up 慣例で
        // 格納される。KlakSpout 標準の V-flip シェーダはこれを Spout 送信用 (DX Y-down) に
        // 変換する設計のため、そのまま採用すれば OBS 側で正立方向に届く。
        // 自前 NoFlipBlit シェーダ (Internal/NoFlipBlit.shader) はフォールバック検証用に残す。
        private const string KlakSpoutBlitShaderName = "Hidden/Klak/Spout/Blit";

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

            var shader = Shader.Find(KlakSpoutBlitShaderName);
            if (shader == null)
            {
                Debug.LogError(
                    "RuntimeDisplaySelector: KlakSpout Blit シェーダ '" + KlakSpoutBlitShaderName + "' が見つかりません。" +
                    "Spout 送信は OBS 側にソース名のみ表示され、映像が流れません。");
                return null;
            }

            var resources = ScriptableObject.CreateInstance<SpoutResources>();
            resources.blitShader = shader;
            resources.hideFlags = HideFlags.HideAndDontSave;
            _cached = resources;

            // KlakSpout の Internal.Blitter は static Material _material を初回 GetMaterial 呼び出しで生成し
            // 以降キャッシュし続ける (Klak.Spout/Internal/Utility.cs L39-49)。Editor PlayMode 終了/再開や
            // assembly reload を跨いで static フィールドに古い (= V-flip 入りの KlakSpout 標準) Material
            // が残ったままだと、本パッケージが SetResources で渡す自前 NoFlipBlit シェーダが効かず
            // OBS 側で映像が上下反転して見える。ここで reflection 経由でキャッシュを破棄して、
            // 次回 GetMaterial 呼び出しで自前シェーダから Material が再生成されるよう強制する。
            InvalidateKlakSpoutBlitterMaterialCache();

            return _cached;
        }

        private static void InvalidateKlakSpoutBlitterMaterialCache()
        {
            var blitterType = typeof(SpoutResources).Assembly.GetType("Klak.Spout.Blitter");
            if (blitterType == null)
            {
                Debug.LogWarning("[RuntimeDisplaySelector] Klak.Spout.Blitter type not found; cannot invalidate material cache.");
                return;
            }
            var materialField = blitterType.GetField("_material", BindingFlags.Static | BindingFlags.NonPublic);
            if (materialField == null)
            {
                Debug.LogWarning("[RuntimeDisplaySelector] Klak.Spout.Blitter._material field not found; cannot invalidate cache.");
                return;
            }
            var existing = materialField.GetValue(null) as Material;
            string previousShader = existing != null && existing.shader != null ? existing.shader.name : "<null>";
            if (existing != null)
            {
                if (Application.isPlaying)
                {
                    Object.Destroy(existing);
                }
                else
                {
                    Object.DestroyImmediate(existing);
                }
            }
            materialField.SetValue(null, null);
            Debug.Log("[RuntimeDisplaySelector] Invalidated Klak.Spout.Blitter._material (was shader='" + previousShader + "'). Next GetMaterial call will use our SpoutResources shader.");
        }
    }
}
