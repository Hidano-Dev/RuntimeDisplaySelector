using System.Collections.Generic;
using UnityEngine;

namespace Hidano.RuntimeDisplaySelector
{
    /// <summary>
    /// 親要求定義書 FR-10 / 4.2 (Facade + Composition) で要求される単一エントリポイント
    /// MonoBehaviour Facade。Prefab 配置だけで本パッケージの全機能 (ディスプレイ列挙 /
    /// Spout センダー生成 / Camera ・ RenderTexture アサイン / JSON 永続化) が
    /// 有効化されることを目的とする (Req 1.1 / 1.2 / 1.3)。
    /// </summary>
    /// <remarks>
    /// <para>
    /// 本ファイルは entry-point-facade tasks.md タスク 3.1〜3.2 の段階的実装であり、
    /// クラス宣言・Inspector 設定 6 項目 (Req 7.1)・<c>Current</c> static アクセサと
    /// <c>Awake</c> / <c>OnDestroy</c> による単純なライフサイクル更新ロジック (Req 4) を保持する。
    /// 以下は後続タスクで段階的に追加される (本ファイルでは未実装):
    /// </para>
    /// <list type="bullet">
    /// <item><description>タスク 3.3: 多重配置検知ロジック (Req 5)。</description></item>
    /// <item><description>タスク 3.4: <c>PersistAcrossScenes</c> / <c>DontDestroyOnLoad</c> の連動 (Req 14)。</description></item>
    /// <item><description>タスク 4.1〜4.4: 4 ファクトリと <c>Awake</c> 構築シーケンス、下位層アクセサ (Req 3 / 15)。</description></item>
    /// <item><description>タスク 5.1〜5.3: 自動復元と <c>InitialAssignments</c> 適用ロジック (Req 6 / 9 / 11)。</description></item>
    /// <item><description>タスク 6.1〜6.4: 公開操作 API と <c>Logger</c> 経路 (Req 7.6 / 9 / 12.3)。</description></item>
    /// <item><description>タスク 7.1〜7.3: <c>OnDestroy</c> Dispose チェーン (Req 12)。</description></item>
    /// </list>
    /// <para>
    /// 多重配置検知 (Req 5) は本 Facade MonoBehaviour 自身にのみ適用され、
    /// <c>package-foundation</c> Req 10 のコアロジック (具象 <c>DisplayAssigner</c> 等)
    /// には多重インスタンス化制約を課さない (Req 5.7)。
    /// </para>
    /// </remarks>
    public sealed class RuntimeDisplaySelector : MonoBehaviour
    {
        /// <summary>
        /// 現在シーン上で有効化されている唯一の Facade インスタンスを返す static アクセサ
        /// (Req 4.1 / FR-13)。未配置時は <c>null</c> を返す (Req 4.2)。
        /// </summary>
        /// <remarks>
        /// <para>
        /// 値は <see cref="Awake"/> で <c>Current == null</c> のときのみ <c>this</c> に設定され
        /// (Req 4.3)、<see cref="OnDestroy"/> で <c>Current == this</c> のときのみ <c>null</c> に
        /// 戻る (Req 4.4 / Req 12.5)。<c>Current != this</c> の Facade が破棄されても
        /// <c>Current</c> は変更されない (Req 4.4 / 多重配置時の不変条件)。
        /// </para>
        /// <para>
        /// setter は private であり、外部コードから上書きできない (Req 4.5)。
        /// シーン遷移を跨ぐ場合の挙動は <see cref="PersistAcrossScenes"/> および Req 14 を参照。
        /// 既定 (<c>PersistAcrossScenes == false</c>) では新シーンの Facade が <see cref="Awake"/> で
        /// <c>Current</c> を再設定するため、<c>Current</c> の値をシーン遷移を跨いでキャッシュしない
        /// こと (Req 4.6)。
        /// </para>
        /// <para>
        /// 多重配置検知 (Req 5) はタスク 3.3 で <see cref="Awake"/> に追加される。本実装段階では
        /// 既存 <c>Current</c> を上書きしない単純ロジックのみであり、2 つ目以降の Facade は
        /// 下位層を構築せず単に存在する (タスク 3.3 で <c>DestroyNewInstance</c> /
        /// <c>ThrowException</c> 分岐が追加される)。
        /// </para>
        /// </remarks>
        public static RuntimeDisplaySelector Current { get; private set; }

        [SerializeField]
        private List<InitialAssignmentEntry> _initialAssignments = new List<InitialAssignmentEntry>();

        [SerializeField]
        private SenderNamingPolicy _senderNamingPolicy;

        [SerializeField]
        private string _assignmentFilePath;

        [SerializeField]
        private AutoRestoreTiming _autoRestoreTiming = AutoRestoreTiming.AfterStart;

        [SerializeField]
        private DuplicateInstanceBehavior _duplicateBehavior = DuplicateInstanceBehavior.DestroyNewInstance;

        [SerializeField]
        private bool _persistAcrossScenes;

        /// <summary>
        /// Inspector 上で編集可能な初期アサインリスト (Req 7.1 / 9.1 / 9.6)。
        /// 適用タイミングは Req 11 の自動復元と <c>InitialAssignments</c> 適用順序に従う
        /// (タスク 5.2 / 5.3 で実装)。
        /// </summary>
        /// <remarks>
        /// Play Mode 中に Inspector フィールドを直接編集した場合の下位層への反映は setter 経路と
        /// 等価に扱われる (Unity の <c>SerializeField</c> 直接編集は setter をバイパスするため、
        /// 動作は基本 <c>Awake</c> 前の設定を想定する、Req 7.7 / D-12)。
        /// </remarks>
        public IList<InitialAssignmentEntry> InitialAssignments
        {
            get => _initialAssignments;
            set
            {
                if (value == null)
                {
                    _initialAssignments = new List<InitialAssignmentEntry>();
                }
                else if (value is List<InitialAssignmentEntry> typed)
                {
                    _initialAssignments = typed;
                }
                else
                {
                    _initialAssignments = new List<InitialAssignmentEntry>(value);
                }
            }
        }

        /// <summary>
        /// Spout センダー名生成ポリシー (Req 7.1 / 7.2)。setter 経由で更新した場合、
        /// 以降の <c>IDisplayAssigner</c> / <c>ISpoutSenderStore</c> 経由でのセンダー生成に反映される
        /// (具体的な伝播ロジックはタスク 6.3 で実装)。
        /// </summary>
        public SenderNamingPolicy SenderNamingPolicy
        {
            get => _senderNamingPolicy;
            set => _senderNamingPolicy = value;
        }

        /// <summary>
        /// JSON 保存先パス (Req 7.1 / 7.3 / 10.3)。<c>null</c> または空文字列の場合は下位層
        /// (<c>JsonAssignmentStore</c>) の既定パス
        /// (<c>Application.streamingAssetsPath/runtime-display-selector.json</c>、
        /// <c>assignment-persistence</c> Req 3.2) が使用される。
        /// </summary>
        public string AssignmentFilePath
        {
            get => _assignmentFilePath;
            set => _assignmentFilePath = value;
        }

        /// <summary>
        /// 自動復元タイミング (Req 7.1 / 6.1 / 10.4)。Prefab メタ上の既定値は
        /// <see cref="AutoRestoreTiming.AfterStart"/> (Req 10.4 / D-9)。setter での変更は
        /// 既に実行された <c>Awake</c> / <c>Start</c> のタイミング判定を遡及せず、
        /// 次回シーンロード後から効果を持つ (Req 7.4)。
        /// </summary>
        public AutoRestoreTiming AutoRestoreTiming
        {
            get => _autoRestoreTiming;
            set => _autoRestoreTiming = value;
        }

        /// <summary>
        /// 多重配置検知時の挙動 (Req 7.1 / 5.2 / 10.5)。Prefab メタ上の既定値は
        /// <see cref="DuplicateInstanceBehavior.DestroyNewInstance"/> (Req 10.5 / D-6)。
        /// setter での変更は次の Facade インスタンスが <c>Awake</c> されるまで効果が発生しない
        /// (判定は <c>Awake</c> でのみ実施、Req 7.5 / D-7)。
        /// </summary>
        public DuplicateInstanceBehavior DuplicateBehavior
        {
            get => _duplicateBehavior;
            set => _duplicateBehavior = value;
        }

        /// <summary>
        /// シーン跨ぎで本 Facade を維持するフラグ (Req 7.1 / 14.1 / 10.6)。Prefab メタ上の既定値は
        /// <c>false</c> (Req 10.6 / D-10)。<c>true</c> 設定時の <c>DontDestroyOnLoad</c> 連動は
        /// タスク 3.4 で実装する (本ファイルでは値の保持のみ)。
        /// </summary>
        /// <remarks>
        /// <c>PersistAcrossScenes == true</c> 時はシーン切替で Camera が新シーンに存在しないため、
        /// 既存アサインが参照切れになる可能性がある (display-assignment D-4 の
        /// <c>DestroyedUnityObjectException</c> は予防的に機能するが、Facade は能動的な再検証を行わない)。
        /// 利用者がアサイン再適用の責務を負う (R-C, design.md Risks)。
        /// </remarks>
        public bool PersistAcrossScenes
        {
            get => _persistAcrossScenes;
            set => _persistAcrossScenes = value;
        }

        // タスク 3.2: Current static プロパティのライフサイクル管理 (Req 4.3 / 4.4 / 12.5)。
        // 多重配置検知 (Req 5) / DontDestroyOnLoad 連動 (Req 14) / 4 ファクトリ呼び出し (Req 3) は
        // 後続タスク (3.3 / 3.4 / 4.x) で同 Awake に追加される。
        private void Awake()
        {
            if (Current == null)
            {
                Current = this;
            }
        }

        // タスク 3.2: Current == this のときのみ null に戻す (Req 4.4 / 12.5)。
        // Dispose チェーン (Req 12.1〜12.4) はタスク 7.1 で追加される。
        private void OnDestroy()
        {
            if (Current == this)
            {
                Current = null;
            }
        }
    }
}
