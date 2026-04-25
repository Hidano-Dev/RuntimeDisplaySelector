using System;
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
    /// 本ファイルは entry-point-facade tasks.md タスク 3.1〜3.4 / 4.1 の段階的実装であり、
    /// クラス宣言・Inspector 設定 6 項目 (Req 7.1)・<c>Current</c> static アクセサと
    /// <c>Awake</c> / <c>OnDestroy</c> による単純なライフサイクル更新ロジック (Req 4) と
    /// 多重配置検知 (Req 5)・<c>PersistAcrossScenes</c> 連動 (Req 14)・4 ファクトリの
    /// <c>protected virtual</c> 宣言と <c>Awake</c> 構築呼び出し (Req 3 / 13.4 / 15) を保持する。
    /// 以下は後続タスクで段階的に追加される:
    /// </para>
    /// <list type="bullet">
    /// <item><description>タスク 4.2: 4 ファクトリの既定実装 (具象 <c>new</c>) と具象参照の局在化 (Req 3.1〜3.4 / 16)。</description></item>
    /// <item><description>タスク 4.3: ファクトリ <c>null</c> 戻り値時の <c>InvalidOperationException</c> / 例外伝播 (Req 3.6 / 3.7)。</description></item>
    /// <item><description>タスク 5.1〜5.3: 自動復元と <c>InitialAssignments</c> 適用ロジック (Req 6 / 9 / 11)。</description></item>
    /// <item><description>タスク 6.1〜6.4: 公開操作 API と <c>Logger</c> 経路 (Req 7.6 / 9 / 12.3)。</description></item>
    /// <item><description>タスク 7.1〜7.3: <c>OnDestroy</c> Dispose チェーン (Req 12)。</description></item>
    /// </list>
    /// <para>
    /// 多重配置検知 (Req 5) は本 Facade MonoBehaviour 自身にのみ適用され、
    /// <c>package-foundation</c> Req 10 のコアロジック (具象 <c>DisplayAssigner</c> 等)
    /// には多重インスタンス化制約を課さない (Req 5.7)。多重配置で破棄される側
    /// (<see cref="IsDiscardedAsDuplicate"/> == <c>true</c>) は下位層具象構築 (Req 3) を
    /// 一切行わず、その結果 <c>OnDestroy</c> 時の Dispose チェーン (Req 12.7、タスク 7.x) も
    /// スキップされる契約とする (Req 5.5 / 12.7)。
    /// </para>
    /// <para>
    /// 本クラスは <c>sealed</c> ではない。Req 13.4 / D-4 が要求する 4 つの <c>protected virtual</c>
    /// ファクトリメソッド (<see cref="CreateDisplayInfoProvider"/> / <see cref="CreateSenderStore"/> /
    /// <see cref="CreateAssigner"/> / <see cref="CreateAssignmentStore"/>) を EditMode テストで
    /// 継承 override しモック具象に差し替えるため、継承可能性を保持する。
    /// </para>
    /// </remarks>
    public class RuntimeDisplaySelector : MonoBehaviour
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
        /// 多重配置検知 (Req 5) は <see cref="Awake"/> 実行時に <c>Current != null &amp;&amp; Current != this</c>
        /// の条件で発火し、<see cref="DuplicateBehavior"/> に従って新インスタンスを破棄するか例外を
        /// 投げる (Req 5.1 / 5.3 / 5.4)。<c>Current</c> は破棄される側 / 例外を投げる側のいずれの
        /// 経路でも変更されない (Req 5.3 後段)。
        /// </para>
        /// </remarks>
        public static RuntimeDisplaySelector Current { get; private set; }

        /// <summary>
        /// <para>
        /// 多重配置検知 (Req 5) によって本インスタンスが破棄/例外側として処理されたかを示すフラグ
        /// (Req 5.5 / 12.7)。<c>true</c> のとき、本 Facade は下位層 4 抽象 (Req 3) の具象構築を
        /// 一切行っておらず、<c>OnDestroy</c> 時の Dispose チェーン (Req 12) もスキップしなければ
        /// ならない (タスク 7.x で実装される Dispose ロジック側でも本フラグを参照する)。
        /// </para>
        /// <para>
        /// 値は <see cref="Awake"/> でのみ更新される (Req 5.6)。<see cref="OnEnable"/> での
        /// 再判定は行わない。<see cref="DuplicateInstanceBehavior.DestroyNewInstance"/> 経路では
        /// <see cref="Object.Destroy(Object)"/> を呼ぶ前に <c>true</c> がセットされ、
        /// <see cref="DuplicateInstanceBehavior.ThrowException"/> 経路では throw 直前に
        /// <c>true</c> がセットされる。
        /// </para>
        /// </summary>
        /// <remarks>
        /// 本プロパティは Facade 内部状態の検査用 (Tests アセンブリからの観測用) であり、
        /// 公開 API としては利用しない。タスク 7.3 で Dispose チェーン抑止条件として参照される。
        /// </remarks>
        internal bool IsDiscardedAsDuplicate { get; private set; }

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
        /// <c>false</c> (Req 10.6 / D-10)。<c>true</c> のとき <see cref="Awake"/> 内の多重配置検知 (Req 5)
        /// 通過後に <see cref="UnityEngine.Object.DontDestroyOnLoad(UnityEngine.Object)"/> が
        /// 呼び出され、本 Facade の GameObject はシーンロードで自動破棄されなくなる (Req 14.2)。
        /// <c>false</c> の場合は <c>DontDestroyOnLoad</c> を呼ばず、シーンロード時に他の通常 GameObject と
        /// 同様に自動破棄される (Req 14.3)。
        /// </summary>
        /// <remarks>
        /// <para>
        /// <c>PersistAcrossScenes == true</c> 時はシーン切替で Camera が新シーンに存在しないため、
        /// 既存アサインが参照切れになる可能性がある (display-assignment D-4 の
        /// <c>DestroyedUnityObjectException</c> は予防的に機能するが、Facade は能動的な再検証を行わない)。
        /// 利用者がアサイン再適用の責務を負う (R-C, design.md Risks)。
        /// </para>
        /// <para>
        /// <c>PersistAcrossScenes == true</c> 時は本 Facade の GameObject が <c>DontDestroyOnLoad</c> 下に
        /// 移動するため、利用者が明示的に <see cref="UnityEngine.Object.Destroy(UnityEngine.Object)"/> を
        /// 呼ばない限り Dispose チェーン (Req 12) が実行されない (Req 14.5)。さらに
        /// <c>spout-sender-integration</c> D-6 により <c>SpoutSender</c> 管理 GameObject 自身は
        /// 既に <c>DontDestroyOnLoad</c> 下にあるため、本フラグは Facade 自身の生存スコープのみを
        /// 制御する (SpoutSender 側の生存スコープには影響しない、Req 14.5)。
        /// </para>
        /// <para>
        /// 多重配置検知で破棄/例外側になった Facade (<see cref="IsDiscardedAsDuplicate"/> == <c>true</c>) では
        /// <c>DontDestroyOnLoad</c> は呼び出されない (Req 5.5 / 14.2、Awake 早期 return より後の処理が
        /// すべてスキップされる契約)。新シーン側に同型 Facade が配置されたケースでは新 Facade に対して
        /// 多重配置検知 (Req 5) が起動し、既存 Facade が維持される (Req 14.6)。
        /// </para>
        /// </remarks>
        public bool PersistAcrossScenes
        {
            get => _persistAcrossScenes;
            set => _persistAcrossScenes = value;
        }

        // タスク 3.2 / 3.3 / 3.4 / 4.1: Awake で多重配置を検知し (Req 5.1)、DuplicateBehavior に従って
        // 新側を破棄 (Req 5.3) または例外送出 (Req 5.4) を行う。多重配置でない場合のみ
        // Current を本インスタンスに設定し (Req 4.3)、PersistAcrossScenes == true なら
        // DontDestroyOnLoad(gameObject) を呼ぶ (Req 14.2)。検知は Awake のみで実施し
        // OnEnable では再検知しない (Req 5.6)。多重配置で破棄/例外側になった Facade は
        // IsDiscardedAsDuplicate == true となり、下位層構築 (Req 3) と DontDestroyOnLoad を
        // 一切行わない (Req 5.5 / 14.2 後段)。
        // 多重配置検知通過後に 4 ファクトリを依存順 (1→2→3→4) で呼び出して下位層具象を
        // 構築する (Req 3.1〜3.5)。null 戻り値時の InvalidOperationException 投げ分けと
        // 例外伝播 (Req 3.6 / 3.7) はタスク 4.3 で追加される。
        private void Awake()
        {
            if (Current != null && Current != this)
            {
                // Req 5.1: 多重配置検知。新側 (this) は下位層構築を行わない。
                IsDiscardedAsDuplicate = true;

                if (_duplicateBehavior == DuplicateInstanceBehavior.ThrowException)
                {
                    // Req 5.4: ThrowException 選択時は新側 Awake から InvalidOperationException を伝播させる。
                    // 既存 Current は維持される (例外側は Current を上書きしない、Req 4.3 後段)。
                    throw new InvalidOperationException(
                        "RuntimeDisplaySelector の多重配置が検知されました。" +
                        $"既存インスタンスは GameObject '{Current.gameObject.name}' に存在します " +
                        "(Current は維持されます)。" +
                        "DuplicateInstanceBehavior が ThrowException のため例外を発生させます。");
                }

                // Req 5.3: DestroyNewInstance 選択時は新側 GameObject を Destroy し、
                // LogWarning を 1 件出力する。既存 Current は維持される旨を文言に含める。
                Debug.LogWarning(
                    "RuntimeDisplaySelector の多重配置が検知されました。" +
                    $"新たに Awake された GameObject '{gameObject.name}' を破棄します。" +
                    $"既存 Current は GameObject '{Current.gameObject.name}' で維持されます。");
                Destroy(gameObject);
                return;
            }

            // Req 4.3: 多重配置でない場合のみ Current を本インスタンスに設定する。
            if (Current == null)
            {
                Current = this;
            }

            // Req 14.2: PersistAcrossScenes == true のときのみ、多重配置検知通過後に
            // DontDestroyOnLoad(gameObject) を呼んで本 Facade の GameObject をシーンロード時の
            // 自動破棄対象から除外する。false (既定) のときは何もせず、自動破棄を許容する (Req 14.3)。
            if (_persistAcrossScenes)
            {
                DontDestroyOnLoad(gameObject);
            }

            // Req 3.1〜3.5: 4 ファクトリを依存順 (1→2→3→4) で呼び出し、下位層具象を構築する。
            // ベースクラス既定実装 (本タスク 4.1 段階) は null を返す。タスク 4.2 で具象 new、
            // タスク 4.3 で null / 例外ハンドリングを追加する。
            _displayInfoProvider = CreateDisplayInfoProvider();
            _senderStore = CreateSenderStore();
            _assigner = CreateAssigner(_displayInfoProvider, _senderStore);
            _assignmentStore = CreateAssignmentStore(_assigner, _displayInfoProvider);
        }

        // ============ 下位層具象保持フィールド (Req 15) ============
        // 4 ファクトリで構築した具象を保持する。多重配置で破棄される側 (IsDiscardedAsDuplicate == true)
        // ではこれらの代入は行われず null のままとなる (Req 5.5 / 12.7)。
        private IDisplayInfoProvider _displayInfoProvider;
        private ISpoutSenderStore _senderStore;
        private IDisplayAssigner _assigner;
        private IAssignmentStore _assignmentStore;

        // ============ 下位層アクセサ (Req 15) ============
        // 4 つの抽象型を返す read-only public プロパティ。Awake 完了後から OnDestroy 完了前まで
        // 同一インスタンスを返し続ける (Req 15)。多重配置検知で破棄される側 / Awake 未実行の場合は
        // null を返す (タスク 4.4 で XML doc を最終整備、本タスクでは骨格のみ提供)。
        /// <summary>
        /// <see cref="CreateDisplayInfoProvider"/> ファクトリで構築された <see cref="IDisplayInfoProvider"/>
        /// 具象を抽象型として返す (Req 15.1 / 15.6)。Awake 未実行 / 多重配置で破棄された Facade では
        /// <c>null</c>。
        /// </summary>
        public IDisplayInfoProvider DisplayInfoProvider => _displayInfoProvider;

        /// <summary>
        /// <see cref="CreateSenderStore"/> ファクトリで構築された <see cref="ISpoutSenderStore"/>
        /// 具象を抽象型として返す (Req 15.2 / 15.6)。Awake 未実行 / 多重配置で破棄された Facade では
        /// <c>null</c>。
        /// </summary>
        public ISpoutSenderStore SenderStore => _senderStore;

        /// <summary>
        /// <see cref="CreateAssigner"/> ファクトリで構築された <see cref="IDisplayAssigner"/>
        /// 具象を抽象型として返す (Req 15.3 / 15.6)。Awake 未実行 / 多重配置で破棄された Facade では
        /// <c>null</c>。
        /// </summary>
        public IDisplayAssigner Assigner => _assigner;

        /// <summary>
        /// <see cref="CreateAssignmentStore"/> ファクトリで構築された <see cref="IAssignmentStore"/>
        /// 具象を抽象型として返す (Req 15.4 / 15.6)。Awake 未実行 / 多重配置で破棄された Facade では
        /// <c>null</c>。
        /// </summary>
        public IAssignmentStore AssignmentStore => _assignmentStore;

        // ============ 拡張ポイント: 4 ファクトリ (Req 3.1〜3.4 / 13.4 / D-4) ============
        // 4 つの protected virtual ファクトリメソッド。EditMode テストでは Facade を継承して
        // override し、モック具象を返すことで MonoBehaviour ライフサイクル込みでテスト可能となる
        // (Req 13.4)。本タスク 4.1 段階の既定実装は null を返す。タスク 4.2 で各 spec の具象
        // (Win32DisplayInfoProvider / KlakSpoutSenderStore / DisplayAssigner / JsonAssignmentStore)
        // を new する既定実装が追加される。
        /// <summary>
        /// <see cref="IDisplayInfoProvider"/> 具象を構築するファクトリ (Req 3.1 / 13.4 / D-3 / D-4)。
        /// 既定実装はタスク 4.2 で <c>display-info-provider</c> spec の具象 <c>Win32DisplayInfoProvider</c>
        /// を <c>new</c> する経路として追加される。本タスク 4.1 段階の既定戻り値は <c>null</c>。
        /// </summary>
        /// <remarks>
        /// 本メソッドは <see cref="Awake"/> から呼び出される。サブクラスが override してモック具象を
        /// 返すことで EditMode テストにおける MonoBehaviour ライフサイクル検証が可能となる (Req 13.4)。
        /// </remarks>
        /// <returns><see cref="IDisplayInfoProvider"/> 具象。タスク 4.2 以降は <c>null</c> 不可。</returns>
        protected virtual IDisplayInfoProvider CreateDisplayInfoProvider()
        {
            // タスク 4.1: 既定実装は null。タスク 4.2 で Win32DisplayInfoProvider を new する。
            return null;
        }

        /// <summary>
        /// <see cref="ISpoutSenderStore"/> 具象を構築するファクトリ (Req 3.2 / 13.4 / D-3 / D-4)。
        /// 既定実装はタスク 4.2 で <c>spout-sender-integration</c> spec の具象 <c>KlakSpoutSenderStore</c>
        /// を <c>new</c> する経路として追加される。本タスク 4.1 段階の既定戻り値は <c>null</c>。
        /// </summary>
        /// <returns><see cref="ISpoutSenderStore"/> 具象。タスク 4.2 以降は <c>null</c> 不可。</returns>
        protected virtual ISpoutSenderStore CreateSenderStore()
        {
            // タスク 4.1: 既定実装は null。タスク 4.2 で KlakSpoutSenderStore を new する。
            return null;
        }

        /// <summary>
        /// <see cref="IDisplayAssigner"/> 具象を構築するファクトリ (Req 3.3 / 3.5 / 13.4 / D-3 / D-4)。
        /// <paramref name="info"/> / <paramref name="store"/> は <see cref="CreateDisplayInfoProvider"/> /
        /// <see cref="CreateSenderStore"/> で構築済みの具象であり、依存順
        /// (1) <see cref="CreateDisplayInfoProvider"/> → (2) <see cref="CreateSenderStore"/> →
        /// (3) <see cref="CreateAssigner"/> でコンストラクタ注入される (Req 3.5)。
        /// 既定実装はタスク 4.2 で <c>display-assignment</c> spec の具象 <c>DisplayAssigner</c>
        /// を <c>new</c> する経路として追加される。本タスク 4.1 段階の既定戻り値は <c>null</c>。
        /// </summary>
        /// <param name="info">先行構築済みの <see cref="IDisplayInfoProvider"/> 具象。</param>
        /// <param name="store">先行構築済みの <see cref="ISpoutSenderStore"/> 具象。</param>
        /// <returns><see cref="IDisplayAssigner"/> 具象。タスク 4.2 以降は <c>null</c> 不可。</returns>
        protected virtual IDisplayAssigner CreateAssigner(IDisplayInfoProvider info, ISpoutSenderStore store)
        {
            // タスク 4.1: 既定実装は null。タスク 4.2 で DisplayAssigner を new する。
            return null;
        }

        /// <summary>
        /// <see cref="IAssignmentStore"/> 具象を構築するファクトリ (Req 3.4 / 3.5 / 13.4 / D-3 / D-4)。
        /// <paramref name="assigner"/> / <paramref name="info"/> は <see cref="CreateAssigner"/> /
        /// <see cref="CreateDisplayInfoProvider"/> で構築済みの具象であり、依存順 (1→2→3→4) で
        /// 最後に呼び出される (Req 3.5)。既定実装はタスク 4.2 で <c>assignment-persistence</c> spec の
        /// 具象 <c>JsonAssignmentStore</c> を <c>new</c> する経路として追加される。本タスク 4.1 段階の
        /// 既定戻り値は <c>null</c>。
        /// </summary>
        /// <param name="assigner">先行構築済みの <see cref="IDisplayAssigner"/> 具象。</param>
        /// <param name="info">先行構築済みの <see cref="IDisplayInfoProvider"/> 具象。</param>
        /// <returns><see cref="IAssignmentStore"/> 具象。タスク 4.2 以降は <c>null</c> 不可。</returns>
        protected virtual IAssignmentStore CreateAssignmentStore(IDisplayAssigner assigner, IDisplayInfoProvider info)
        {
            // タスク 4.1: 既定実装は null。タスク 4.2 で JsonAssignmentStore を new する。
            return null;
        }

        // タスク 3.2: Current == this のときのみ null に戻す (Req 4.4 / 12.5)。
        // 多重配置で破棄される側 (IsDiscardedAsDuplicate == true) は Current != this のため、
        // ここで Current を変更しない (Req 4.4 / 5.3 後段 / 12.7 と整合)。
        // Dispose チェーン (Req 12.1〜12.4) はタスク 7.1 で追加される。タスク 7.3 で
        // IsDiscardedAsDuplicate == true 時に Dispose チェーンをスキップする実装が追加される。
        private void OnDestroy()
        {
            if (Current == this)
            {
                Current = null;
            }
        }
    }
}
