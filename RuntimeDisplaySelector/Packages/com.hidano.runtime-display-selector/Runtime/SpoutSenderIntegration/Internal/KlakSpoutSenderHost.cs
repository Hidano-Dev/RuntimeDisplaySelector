using Klak.Spout;
using UnityEngine;

namespace Hidano.RuntimeDisplaySelector.Internal
{
    /// <summary>
    /// 内部管理 GameObject の生成・<c>DontDestroyOnLoad</c> 移送・破棄、および手動削除の検出を担う
    /// ユーティリティ (Req 3.2 / 3.3 / 4.2 / 5.7 / 5.8 / 5.9 / 7.3)。
    /// </summary>
    /// <remarks>
    /// <para>
    /// 1 インスタンスは 1 GameObject + 1 <see cref="Klak.Spout.SpoutSender"/> を保有する
    /// (1 GO = 1 SpoutSender 原則, design.md D-5)。
    /// </para>
    /// <para>
    /// <c>Klak.Spout</c> 名前空間への <c>using</c> は本ファイル (および <see cref="SpoutSenderSlot"/>)
    /// に閉じ込め、公開型への型漏出を発生させない (Req 2.2)。
    /// </para>
    /// </remarks>
    internal sealed partial class KlakSpoutSenderHost
    {
        private const string GameObjectNamePrefix = "RuntimeDisplaySelector.SpoutSender[";
        private const string GameObjectNameSuffix = "]";

        private GameObject _gameObject;
        private SpoutSender _sender;

        /// <summary>
        /// 指定された論理ディスプレイ番号に対応する内部管理 GameObject を生成し、
        /// <c>DontDestroyOnLoad</c> へ移送した後に <see cref="Klak.Spout.SpoutSender"/> を attach する。
        /// </summary>
        /// <param name="displayIndex">論理ディスプレイ番号 (Hierarchy 識別用に GameObject 名へ埋め込む)。</param>
        /// <remarks>
        /// <para>
        /// 生成順序は <c>new GameObject(name)</c> → <see cref="Object.DontDestroyOnLoad(Object)"/>
        /// → <see cref="GameObject.AddComponent{T}()"/> →
        /// <see cref="Klak.Spout.SpoutSender.SetResources(Klak.Spout.SpoutResources)"/> で固定する
        /// (Req 3.2 / 3.3 / 5.8)。途中で例外が発生した場合は生成済み GameObject を巻き戻し破棄してから
        /// 例外を再スローする (ゾンビ回避, design.md D-2)。
        /// </para>
        /// <para>
        /// <see cref="Klak.Spout.SpoutSender"/> の <c>_resources</c> フィールドは KlakSpout の .meta による
        /// default reference によって Inspector からの追加時にのみ自動設定される。
        /// 本コードのように <see cref="GameObject.AddComponent{T}()"/> で生成した場合は default reference が
        /// 適用されないため、
        /// <see cref="SpoutResourceProvider"/> 経由で <see cref="Klak.Spout.SpoutResources"/> を解決し
        /// <see cref="Klak.Spout.SpoutSender.SetResources(Klak.Spout.SpoutResources)"/> で明示的に注入する。
        /// 注入が無いと KlakSpout 内部の <c>Blitter</c> が <c>resrc.blitShader</c> を NRE で参照失敗し、
        /// OBS にはソース名のみ登録されて映像が流れない症状になる
        /// (KlakSpout README "Scripting Interface" 節参照)。
        /// </para>
        /// </remarks>
        internal KlakSpoutSenderHost(int displayIndex)
        {
            var name = GameObjectNamePrefix + displayIndex + GameObjectNameSuffix;
            GameObject go = null;
            try
            {
                go = new GameObject(name);
                Object.DontDestroyOnLoad(go);
                var sender = go.AddComponent<SpoutSender>();
                if (sender == null)
                {
                    throw new System.InvalidOperationException(
                        "Failed to attach Klak.Spout.SpoutSender component to internal management GameObject.");
                }
                var resources = SpoutResourceProvider.Get();
                if (resources != null)
                {
                    sender.SetResources(resources);
                }
                _gameObject = go;
                _sender = sender;
            }
            catch
            {
                if (go != null)
                {
                    Object.Destroy(go);
                }
                throw;
            }
        }

        /// <summary>
        /// 内部管理 GameObject に attach 済みの <see cref="Klak.Spout.SpoutSender"/> コンポーネント。
        /// プロパティ設定 (<c>captureMethod</c> / <c>sourceCamera</c> / <c>sourceTexture</c> /
        /// <c>spoutName</c>) は呼び出し側 (<see cref="SpoutSenderSlot"/>) の責務。
        /// </summary>
        internal SpoutSender Sender => _sender;

        /// <summary>
        /// 内部管理 GameObject が現存するか (Unity の fake-null 判定で確認, Req 5.9)。
        /// ユーザーが <c>Object.Destroy</c> 等で手動削除した場合にも次フレーム以降 false を返す。
        /// </summary>
        internal bool IsAlive => _gameObject != null;

        /// <summary>
        /// 内部管理 GameObject を破棄する。<see cref="Object.Destroy(Object)"/> を用い、
        /// Editor 専用の <c>DestroyImmediate</c> 分岐は導入しない (Req 7.2)。
        /// </summary>
        internal void DestroyHost()
        {
            if (_gameObject != null)
            {
                Object.Destroy(_gameObject);
            }
            _gameObject = null;
            _sender = null;
        }
    }
}
