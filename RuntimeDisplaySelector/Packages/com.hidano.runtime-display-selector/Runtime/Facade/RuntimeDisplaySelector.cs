using System;
using System.Collections.Generic;
using System.Reflection;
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
    /// 本ファイルは entry-point-facade tasks.md タスク 3.1〜3.4 / 4.1 / 4.2 の段階的実装であり、
    /// クラス宣言・Inspector 設定 6 項目 (Req 7.1)・<c>Current</c> static アクセサと
    /// <c>Awake</c> / <c>OnDestroy</c> による単純なライフサイクル更新ロジック (Req 4) と
    /// 多重配置検知 (Req 5)・<c>PersistAcrossScenes</c> 連動 (Req 14)・4 ファクトリの
    /// <c>protected virtual</c> 宣言と既定実装 (具象 <c>new</c>) および <c>Awake</c> 構築呼び出し
    /// (Req 3.1〜3.5 / 13.4 / 15 / 16.1〜16.4) を保持する。具象型 (<c>Win32DisplayInfoProvider</c> /
    /// <c>KlakSpoutSenderStore</c> / <c>DisplayAssigner</c> / <c>JsonAssignmentStore</c>) への
    /// 参照は 4 ファクトリメソッド本体内のみに局在化され、公開 API シグネチャ・フィールド型・
    /// 他プロパティのいずれにも露出しない (Req 16.1〜16.4、design.md File Structure Plan / D-3)。
    /// 以下は後続タスクで段階的に追加される:
    /// </para>
    /// <list type="bullet">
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
        /// 新ポリシーは internal state (<see cref="_senderNamingPolicy"/>) に保存され、
        /// 以降の <see cref="IDisplayAssigner"/> / <see cref="ISpoutSenderStore"/> 経由での
        /// センダー生成 (新規アサインや再アサイン) に反映される
        /// (<c>spout-sender-integration</c> Req 6.3 の「上書き済みポリシーを以降のセンダー生成に使用」契約と整合)。
        /// </summary>
        /// <remarks>
        /// <para>
        /// 下位層への伝播は次の経路で行われる:
        /// </para>
        /// <list type="bullet">
        /// <item><description>
        /// Awake 完了後の setter 呼び出しでは、構築済み <c>_assigner</c> / <c>_senderStore</c> 具象に
        /// 公開メソッド <c>void UpdateNamingPolicy(<see cref="SenderNamingPolicy"/>)</c> が存在する場合、
        /// リフレクション経由で本メソッドを呼び出して新ポリシーを伝達する (Req 7.2 の「以降のセンダー生成に
        /// 反映」を担保するシーム; production 具象が当該メソッドを公開していない場合は no-op となるが、
        /// その場合でも internal state は更新済みなので次回 Awake / 再構築経路で新ポリシーが採用される)。
        /// </description></item>
        /// <item><description>
        /// Awake 未完了 (<c>_assigner</c> または <c>_senderStore</c> が <c>null</c>) の setter 呼び出しでは
        /// 下位層伝播は行わず、internal state のみ更新する (Awake 経路の <see cref="CreateSenderStore"/> で
        /// 新ポリシーが採用される、Req 3.2 / 16.2)。
        /// </description></item>
        /// </list>
        /// <para>
        /// Play Mode 中に Inspector フィールドを直接編集した場合 (<c>SerializedObject.Update()</c> 等) は本 setter を
        /// バイパスするため下位層には伝播しない (Req 7.7 / D-12)。利用者が動的にポリシー変更を意図する場合は
        /// 必ず本 public setter を経由すること。
        /// </para>
        /// </remarks>
        public SenderNamingPolicy SenderNamingPolicy
        {
            get => _senderNamingPolicy;
            set
            {
                _senderNamingPolicy = value;
                // Req 7.2: Awake 完了済み (下位層 4 具象が構築済み) のときのみ、IDisplayAssigner /
                // ISpoutSenderStore 経路に新ポリシーを伝達するシームを起動する。下位層具象が未構築の段階
                // (Awake 前 / 多重配置で破棄された側) では internal state のみ更新する。
                if (_assigner != null)
                {
                    TryInvokeUpdateNamingPolicy(_assigner, value);
                }
                if (_senderStore != null)
                {
                    TryInvokeUpdateNamingPolicy(_senderStore, value);
                }
            }
        }

        /// <summary>
        /// JSON 保存先パス (Req 7.1 / 7.3 / 10.3)。<c>null</c> または空文字列の場合は下位層
        /// (<c>JsonAssignmentStore</c>) の既定パス
        /// (<c>Application.streamingAssetsPath/runtime-display-selector.json</c>、
        /// <c>assignment-persistence</c> Req 3.2) が使用される。
        /// </summary>
        /// <remarks>
        /// <para>
        /// setter で値を更新すると internal state (<see cref="_assignmentFilePath"/>) に保存され、以降の
        /// <see cref="SaveAssignments()"/> / <see cref="RestoreAssignments()"/> (引数なし版) と Awake / Start の
        /// 自動復元経路で本値が下位層 <see cref="IAssignmentStore"/> に転送される (Req 7.3、
        /// <c>assignment-persistence</c> D-4)。引数版 <see cref="SaveAssignments(string)"/> /
        /// <see cref="RestoreAssignments(RestoreOptions)"/> は本プロパティ設定とは独立に保存先を上書きする。
        /// </para>
        /// <para>
        /// Play Mode 中に Inspector フィールドを直接編集した場合 (<c>SerializedObject.Update()</c> 等) は本 setter を
        /// バイパスするが、<c>_assignmentFilePath</c> 自体は <c>[SerializeField]</c> 経路でも更新されるため、
        /// 以降の Save / Restore 呼び出しでは新値が使用される (Req 7.7 の XML doc 契約と整合)。
        /// </para>
        /// </remarks>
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
        /// <remarks>
        /// <para>
        /// <strong>非遡及 (non-retroactive)</strong>: 本 setter は internal state (<see cref="_autoRestoreTiming"/>) を
        /// 更新するのみであり、Awake / Start で既に発火 (または非発火) と判定された自動復元処理を再起動しない
        /// (Req 7.4)。<see cref="AutoRestoreTiming.AfterStart"/> のもとで Start 通過後に <see cref="AutoRestoreTiming.AfterAwake"/> へ
        /// 変更しても Awake は再呼出されず、また <see cref="AutoRestoreTiming.AfterAwake"/> のもとで Awake 通過後に
        /// <see cref="AutoRestoreTiming.AfterStart"/> へ変更しても Restore は再起動されない。Awake / Start 完了済みの判定を
        /// 遡及的に変更したい場合は、利用者が <see cref="RestoreAssignments()"/> (Req 7.6 / 11.5) を明示的に
        /// 呼び出すこと。
        /// </para>
        /// <para>
        /// 本値は次回シーンロード (新しい Facade インスタンスの Awake) から有効となる。
        /// </para>
        /// </remarks>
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
        /// <remarks>
        /// <para>
        /// <strong>非遡及 (non-retroactive)</strong>: 本 setter は internal state (<see cref="_duplicateBehavior"/>) を
        /// 更新するのみであり、既に Awake を完了した本 Facade に対する多重配置判定を再起動しない (Req 7.5)。
        /// 既存 Facade が <see cref="Current"/> として有効な状態で本値を変更しても、本 Facade 自身が破棄されたり
        /// <see cref="System.InvalidOperationException"/> を発生させたりすることはない。
        /// </para>
        /// <para>
        /// 本値は次の Facade インスタンスの Awake (シーンロード後 / 動的 <c>AddComponent</c> 経路) で
        /// 多重配置検知発火時にのみ参照される (Req 5.1〜5.4)。
        /// </para>
        /// </remarks>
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

                // Req 5.3 + Req 6.6 / 9.4 / 9.5 / 12.3 (タスク 6.4): DestroyNewInstance 選択時は新側 GameObject を Destroy し、
                // LogWarning を 1 件出力する。Logger プロパティ経由で差し替え可能なルートに集約する。
                EmitLog(
                    LogLevel.Warning,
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
            // ベースクラス既定実装 (タスク 4.2) は各 spec の具象 (Win32DisplayInfoProvider /
            // KlakSpoutSenderStore / DisplayAssigner / JsonAssignmentStore) を new で構築する。
            // 具象型名は各ファクトリメソッド本体内のみで参照され、本 Awake 経路には露出しない
            // (Req 16.1〜16.4 / D-3、design.md File Structure Plan の局在化方針)。
            //
            // Req 3.6: いずれかのファクトリが null を返した場合は InvalidOperationException を
            // 即時 throw して以降のファクトリ呼び出しを行わない (fail-fast / プログラミングエラー)。
            // 例外送出時、本 Facade のインスタンスフィールド (_displayInfoProvider 等) は
            // 直前ステップまで成功した分のみが代入された状態となるが、Req 3.6 後段により Start /
            // 自動復元処理は実行されないため、不完全な構築結果が外部 API から観測されることはない。
            //
            // Req 3.7: ファクトリが例外を伝播させた場合は本 Facade で catch せず、Awake から
            // そのまま伝播させる (try/catch を介在させない)。spout-sender-integration D-2 /
            // display-assignment D-3 / assignment-persistence D-17 の fail-fast 方針と整合。
            _displayInfoProvider = CreateDisplayInfoProvider();
            if (_displayInfoProvider == null)
            {
                throw new InvalidOperationException(
                    $"{nameof(CreateDisplayInfoProvider)} returned null. " +
                    "Factory methods must return a non-null instance (Req 3.6).");
            }

            _senderStore = CreateSenderStore();
            if (_senderStore == null)
            {
                throw new InvalidOperationException(
                    $"{nameof(CreateSenderStore)} returned null. " +
                    "Factory methods must return a non-null instance (Req 3.6).");
            }

            _assigner = CreateAssigner(_displayInfoProvider, _senderStore);
            if (_assigner == null)
            {
                throw new InvalidOperationException(
                    $"{nameof(CreateAssigner)} returned null. " +
                    "Factory methods must return a non-null instance (Req 3.6).");
            }

            _assignmentStore = CreateAssignmentStore(_assigner, _displayInfoProvider);
            if (_assignmentStore == null)
            {
                throw new InvalidOperationException(
                    $"{nameof(CreateAssignmentStore)} returned null. " +
                    "Factory methods must return a non-null instance (Req 3.6).");
            }

            // Req 6.5: 構築直後に Restore メソッドを 1 回だけリフレクション解決し、以降の自動 / 手動
            // 復元呼び出しは強型付け済みデリゲート経由で起動する。IAssignmentStore 抽象は Save / Load の
            // 2 メソッドのみを規定し (assignment-persistence Req 7.1)、Restore は具象 (JsonAssignmentStore /
            // テスト用 MockAssignmentStore) が個別に公開している命名規約。Facade は具象型名を露出させない
            // (Req 16.4) ため、リフレクションベースのデリゲート構築でこの命名規約を間接的に拾う。
            // 解決に失敗した場合 (Restore が公開されていない / 戻り値型が異なる) は復元呼び出しを no-op 化する
            // (本タスク 5.1 段階では LogError は出さず、5.x で AssignmentStore 契約と整合させる)。
            _restoreInvoker = ResolveRestoreInvoker(_assignmentStore);

            // タスク 6.2 / Req 7.6 / Req 8.6: SaveAssignments 公開 API は IAssignmentStore 抽象が定義する
            // void Save(...) ではなく、具象 (JsonAssignmentStore) が公開する bool Save(IReadOnlyList<AssignmentRecord>, string)
            // オーバーロードを呼び出す必要がある (assignment-persistence Req 4.2 / 4.3 / 4.7、Save 失敗時は LogError + bool false)。
            // 具象型名を Facade 内部に露出させないため、Restore と同じ命名規約 (具象が bool Save(...) を公開している前提) で
            // リフレクション解決し、Func<IReadOnlyList<AssignmentRecord>, string, bool> デリゲートにバインドする。
            // 解決失敗時 (具象が bool 戻り値版 Save を持たない場合等) は SaveAssignments 経路で interface 経由の
            // void Save にフォールバックし、例外なし完了を成功 true として扱う (本 Facade 段階での fail-soft)。
            _saveInvoker = ResolveSaveInvoker(_assignmentStore);

            // Req 6.2 / 11.1 / 11.2 / 11.3: AutoRestoreTiming == AfterAwake のとき、4 ファクトリ構築完了直後に
            // Restore を 1 度だけ起動し (Awake 末尾フェーズ)、RestoreResult を判定して条件成立時に
            // InitialAssignments を適用する (Restore → 判定 → 条件付き適用、design.md Awake-Start Seq)。
            // 例外伝播時は InvokeAssignmentStoreRestoreAndApplyInitial() 内で catch + LogError し Awake を継続させる
            // (Req 6.6)。例外時 (RestoreResult を取得できない) は「既定状態」と同等とみなして InitialAssignments を
            // 適用する (FR-08 / Req 11.4 と同じく、復元値が存在しないため Inspector 初期値を起動時に有効化する)。
            if (_autoRestoreTiming == AutoRestoreTiming.AfterAwake)
            {
                InvokeAssignmentStoreRestoreAndApplyInitial(applyInitialOnDefaultState: true);
            }
        }

        /// <summary>
        /// Req 6.3 / 11.1 / 11.4: <see cref="AutoRestoreTiming.AfterStart"/> のとき Unity の Start コールバックで
        /// <c>IAssignmentStore.Restore</c> を 1 度だけ起動し、<see cref="RestoreResult"/> 判定に従って
        /// <see cref="InitialAssignments"/> を条件付きで適用する (Req 11.2 / 11.3)。
        /// <see cref="AutoRestoreTiming.None"/> では Restore を呼ばず、その代わりに Start で
        /// <see cref="InitialAssignments"/> を必ず適用する (Req 11.4、手動モードでも Inspector 初期値は起動時に適用)。
        /// <see cref="AutoRestoreTiming.AfterAwake"/> では Awake で既に Restore + 判定 + 適用が完了済みのため
        /// Start では何も行わない (Req 6.2 / 11.1)。
        /// 多重配置検知で破棄される側 (<see cref="IsDiscardedAsDuplicate"/> == <c>true</c>) では下位層構築自体が
        /// 行われていないため (Req 5.5)、Start でも Restore / 適用ともに行わない (no-op、Req 12.7 と整合)。
        /// </summary>
        private void Start()
        {
            if (IsDiscardedAsDuplicate)
            {
                return;
            }

            switch (_autoRestoreTiming)
            {
                case AutoRestoreTiming.AfterStart:
                    // Req 6.3 / 11.1 / 11.2 / 11.3: Restore → 判定 → 条件付き InitialAssignments 適用。
                    InvokeAssignmentStoreRestoreAndApplyInitial(applyInitialOnDefaultState: true);
                    break;

                case AutoRestoreTiming.None:
                    // Req 11.4: 手動モードでも Inspector 初期値 (InitialAssignments) は起動時に適用する。
                    // Restore は呼ばない (Req 6.4)。
                    ApplyInitialAssignments();
                    break;

                case AutoRestoreTiming.AfterAwake:
                default:
                    // Req 6.2 / 11.1: Awake で既に処理済み。Start では何もしない。
                    break;
            }
        }

        // Req 6.5 / 6.6 / 11.1: AssignmentFilePath を Restore へ転送し、例外を catch + LogError で吸収した上で
        // RestoreResult を判定し、必要なら InitialAssignments を適用する (Req 11.2 / 11.3 の 4 パターン判定 +
        // Req 11.5 の API 経路再利用)。
        // 設定が空文字 / null の場合は下位層既定パス使用のため null を渡す
        // (assignment-persistence Req 3.2 / D-4: JsonAssignmentStore.Restore は空文字に対し ArgumentException を
        // 投げる契約のため、Facade 側で null へ正規化することで「空 == 既定パス」を守る)。
        // Restore が例外を伝播させた場合は Facade で catch し EmitLog 経由で LogLevel.Error を 1 件出力した上で
        // Awake / Start を中断させない (Req 6.6 / FR-08「既定状態で起動を継続」)。Logger プロパティ (タスク 6.4)
        // が差し込まれていれば そのコールバックへ転送され、null のときは UnityEngine.Debug.LogError へフォールバックする。
        private RestoreResult InvokeAssignmentStoreRestoreAndApplyInitial(bool applyInitialOnDefaultState)
        {
            return InvokeAssignmentStoreRestoreAndApplyInitial(_assignmentFilePath, applyInitialOnDefaultState);
        }

        // Req 11.5: 公開 API (RestoreAssignments(RestoreOptions)) と Awake/Start 自動経路で
        // 同一の判定ロジックを使うため、FilePath 引数を受ける版に集約する。
        private RestoreResult InvokeAssignmentStoreRestoreAndApplyInitial(string filePath, bool applyInitialOnDefaultState)
        {
            var path = string.IsNullOrEmpty(filePath) ? null : filePath;

            RestoreResult? result = null;
            if (_restoreInvoker != null)
            {
                try
                {
                    result = _restoreInvoker(path);
                }
                catch (Exception ex)
                {
                    // Req 6.6 + タスク 6.4: Logger プロパティ経由で差し替え可能な集約ヘルパへ転送する。
                    EmitLog(
                        LogLevel.Error,
                        $"RuntimeDisplaySelector: IAssignmentStore.Restore で例外が発生したため復元処理を中断します。" +
                        $"AutoRestoreTiming={_autoRestoreTiming}, FilePath={(path ?? "<default>")}, Exception={ex}",
                        ex);
                }
            }

            // Req 11.2 / 11.3: 判定ロジック。RestoreResult が取得できなかった (例外 / invoker 未解決) ときは
            // 「既定状態」と同等とみなし、ApplyInitialOnDefaultState フラグに従って InitialAssignments を適用する
            // (FR-08 と Req 11.4 の趣旨に合致: 復元値が存在しないなら Inspector 初期値を起動時に有効化する)。
            if (applyInitialOnDefaultState && ShouldApplyInitialAssignmentsAfterRestore(result))
            {
                ApplyInitialAssignments();
            }

            return result ?? default(RestoreResult);
        }

        // Req 11.2 / 11.3: RestoreResult から InitialAssignments の適用可否を判定する純粋関数。
        // - LoadedFromDefaultState == true: ファイル不存在等で既定状態となった (Req 11.2) → 適用する。
        // - AppliedCount == 0 && SkippedCount == 0: 復元対象 0 件 (Req 11.2) → 適用する。
        // - AppliedCount > 0 OR SkippedCount > 0: 復元値が存在する (Req 11.3) → 適用しない (復元値優先)。
        // result が null (Restore 例外発生 or invoker 未解決) のときは「既定状態」と同等とみなし true を返す。
        private static bool ShouldApplyInitialAssignmentsAfterRestore(RestoreResult? result)
        {
            if (!result.HasValue)
            {
                return true;
            }

            var r = result.Value;
            if (r.LoadedFromDefaultState)
            {
                return true;
            }

            return r.AppliedCount == 0 && r.SkippedCount == 0;
        }

        // Req 9.3 / 9.4 / 9.5 / 9.7: InitialAssignments 適用エンジン (タスク 5.2)。
        // 各要素について次の写像で IDisplayAssigner.AssignCamera を呼び出す:
        //   - useViewportRect == true  ⇒ viewportRect を Rect? に wrap して渡す
        //   - useViewportRect == false ⇒ Rect? null を渡す (display-assignment Req 2.3 / 2.4 / D-8 と整合)
        // camera == null (実 null / Unity fake-null) の要素は LogWarning 1 件 (displayIndex 含む) を出して
        // スキップする (Req 9.4)。AssignCamera 呼び出しが例外 (InvalidDisplayIndexException /
        // DestroyedUnityObjectException / SpoutSenderCreationException / その他) を伝播させた場合は
        // 要素単位で catch + LogError 1 件 (displayIndex / camera.name / 例外メッセージ) を出して
        // 後続要素の処理を継続する (Req 9.5、fail-not-fast per 要素)。
        // Awake からの直接呼び出しは行わない (Req 9.7)。タスク 5.3 で RestoreResult 判定に基づき
        // 起動経路 (Awake/Start 自動 / RestoreAssignments(RestoreOptions) 公開 API) と統合される。
        // タスク 6.4: 出力するログは EmitLog ヘルパ経由で Logger プロパティに差し替え可能なルートに集約する。
        // Logger == null のときは UnityEngine.Debug.LogWarning / LogError へフォールバックする。
        private void ApplyInitialAssignments()
        {
            if (_assigner == null || _initialAssignments == null)
            {
                return;
            }

            for (var i = 0; i < _initialAssignments.Count; i++)
            {
                var entry = _initialAssignments[i];
                var camera = entry.camera;
                var displayIndex = entry.displayIndex;

                if (camera == null)
                {
                    // Req 9.4: Unity の overloaded == は実 null と destroyed (fake-null) の両方を null として
                    // 扱う。いずれの場合も適用不能のためスキップし、対象 displayIndex を含む Warning を
                    // 1 件出す。タスク 6.4: Logger プロパティ経由で差し替え可能な集約ヘルパへ転送する。
                    EmitLog(
                        LogLevel.Warning,
                        $"RuntimeDisplaySelector.InitialAssignments[{i}] " +
                        $"(displayIndex={displayIndex}) を camera が null のためスキップしました。");
                    continue;
                }

                // Req 9.3: useViewportRect の値に従って Rect? を構築する。
                Rect? viewportRect = entry.useViewportRect ? entry.viewportRect : (Rect?)null;

                try
                {
                    _assigner.AssignCamera(camera, displayIndex, viewportRect);
                }
                catch (Exception ex)
                {
                    // Req 9.5: 個別要素の例外は伝播させず、LogError 1 件を出して次要素へ継続する。
                    // camera.name アクセス自体が destroyed 由来例外を伝播し得るため防御的に扱う。
                    string cameraName;
                    try
                    {
                        cameraName = camera.name;
                    }
                    catch
                    {
                        cameraName = "<unavailable>";
                    }

                    // Req 9.5 + タスク 6.4: Logger プロパティ経由で差し替え可能な集約ヘルパへ転送する。
                    EmitLog(
                        LogLevel.Error,
                        $"RuntimeDisplaySelector.InitialAssignments[{i}] " +
                        $"(displayIndex={displayIndex}, camera='{cameraName}') の適用で例外が発生しました: " +
                        $"{ex.GetType().Name}: {ex.Message}",
                        ex);
                }
            }
        }

        // Req 6.6 / 9.4 / 9.5 / 12.3 (タスク 6.4): Facade 層のログ出力を Logger プロパティ経由で差し替える
        // 集約ヘルパ。Logger != null のときは差し込み済みコールバックへ転送し、null のときは
        // UnityEngine.Debug.Log / LogWarning / LogError へフォールバックする (design.md L608 LogCallback Invariants / R-A)。
        // 本ヘルパに集約することで、Awake 多重配置検知 / Restore 例外捕捉 / InitialAssignments 適用 / Dispose チェーン
        // の 4 系統が同一の差し替え経路を共有する (Dispose チェーンはタスク 7.1 実装時に同ヘルパを再利用)。
        // exception 引数は LogCallback デリゲートにそのまま転送するが、UnityEngine.Debug フォールバック側では
        // (Unity API がメッセージ + Exception 同時出力を提供しない関係から) メッセージ単独を出力する経路に
        // 限定する (例外詳細はメッセージ本文に文字列化して埋め込む既存実装と整合する)。
        private void EmitLog(LogLevel level, string message, Exception exception = null)
        {
            var logger = Logger;
            if (logger != null)
            {
                logger(level, message, exception);
                return;
            }

            switch (level)
            {
                case LogLevel.Warning:
                    Debug.LogWarning(message);
                    break;
                case LogLevel.Error:
                    Debug.LogError(message);
                    break;
                case LogLevel.Info:
                default:
                    Debug.Log(message);
                    break;
            }
        }

        // Req 7.2 (タスク 6.3): SenderNamingPolicy setter から下位層 (IDisplayAssigner / ISpoutSenderStore) への
        // 伝播を、抽象境界を破らずに「具象が UpdateNamingPolicy(SenderNamingPolicy) を公開している場合のみ呼ぶ」
        // best-effort なシームとして実装する。具象型名 (KlakSpoutSenderStore / DisplayAssigner) を Facade に
        // 露出させずに動的呼び出しを行うため、リフレクションで MethodInfo を解決して Invoke する。
        // 解決失敗時 (具象が当該メソッドを公開していない場合) は no-op となるが、internal state (_senderNamingPolicy)
        // は既に更新済みのため、次回 Awake / 再構築経路で CreateSenderStore() が新ポリシーを採用する経路は維持される
        // (spout-sender-integration Req 12.3 と整合)。invoke 中の例外は伝播 (Req 7.2 の契約上、伝播失敗を Facade で
        // catch する記述はない; テストが下位層実装の壊れたシームを早期発見できるようにする)。
        private static void TryInvokeUpdateNamingPolicy(object target, SenderNamingPolicy policy)
        {
            if (target == null)
            {
                return;
            }

            var method = target.GetType().GetMethod(
                "UpdateNamingPolicy",
                BindingFlags.Instance | BindingFlags.Public,
                binder: null,
                types: new[] { typeof(SenderNamingPolicy) },
                modifiers: null);

            if (method == null || method.ReturnType != typeof(void))
            {
                return;
            }

            try
            {
                method.Invoke(target, new object[] { policy });
            }
            catch (TargetInvocationException tie) when (tie.InnerException != null)
            {
                throw tie.InnerException;
            }
        }

        // Req 6.5 / Req 16.4: IAssignmentStore 抽象は Save / Load のみを規定するため、Restore メソッドは具象が
        // 命名規約 (RestoreResult Restore(string)) で公開する想定。具象型名を Facade 内部に露出させずに
        // 起動するため、リフレクションで MethodInfo を解決し Func<string, RestoreResult> へバインドする。
        // 解決失敗時は null を返し、呼び出し側で no-op として扱う (本タスク 5.1 段階の最小実装)。
        private static Func<string, RestoreResult> ResolveRestoreInvoker(IAssignmentStore store)
        {
            if (store == null)
            {
                return null;
            }

            var method = store.GetType().GetMethod(
                "Restore",
                BindingFlags.Instance | BindingFlags.Public,
                binder: null,
                types: new[] { typeof(string) },
                modifiers: null);

            if (method == null || method.ReturnType != typeof(RestoreResult))
            {
                return null;
            }

            return (Func<string, RestoreResult>)Delegate.CreateDelegate(
                typeof(Func<string, RestoreResult>),
                store,
                method);
        }

        // Req 7.6 / Req 8.6 (タスク 6.2): IAssignmentStore 抽象は void Save(...) のみを規定するが、具象 (JsonAssignmentStore)
        // は assignment-persistence Req 4.2 / 4.7 に従い bool Save(IReadOnlyList<AssignmentRecord>, string) を public で公開する。
        // 具象型名を Facade に露出させずに bool 戻り値経路を起動するため、Restore と同じリフレクション + Delegate.CreateDelegate
        // パターンで bool 戻り値版を解決し、Func<...,bool> へバインドする。解決失敗時 (具象が bool 版を持たない場合) は
        // null を返し、SaveAssignments 公開 API 側で interface 経由の void Save にフォールバックする。
        private static Func<IReadOnlyList<AssignmentRecord>, string, bool> ResolveSaveInvoker(IAssignmentStore store)
        {
            if (store == null)
            {
                return null;
            }

            var method = store.GetType().GetMethod(
                "Save",
                BindingFlags.Instance | BindingFlags.Public,
                binder: null,
                types: new[] { typeof(IReadOnlyList<AssignmentRecord>), typeof(string) },
                modifiers: null);

            if (method == null || method.ReturnType != typeof(bool))
            {
                return null;
            }

            return (Func<IReadOnlyList<AssignmentRecord>, string, bool>)Delegate.CreateDelegate(
                typeof(Func<IReadOnlyList<AssignmentRecord>, string, bool>),
                store,
                method);
        }

        /// <summary>
        /// Req 11.5 / 6.5 / 7.6: 利用者が明示的に呼び出す手動復元 API。指定された
        /// <paramref name="options"/> に従って <c>IAssignmentStore.Restore</c> を起動し、
        /// その結果 (<see cref="RestoreResult"/>) を判定したうえで <see cref="InitialAssignments"/> を
        /// 条件付きで適用する。判定ロジック (Req 11.2 / 11.3) は <c>AutoRestoreTiming</c> 自動経路と
        /// 同一のものを再利用する。
        /// </summary>
        /// <remarks>
        /// <para>
        /// <see cref="RestoreOptions.FilePath"/> は <c>IAssignmentStore.Restore</c> へ転送される
        /// (Req 6.5)。<c>null</c> または空文字列のときは下位層 (<c>JsonAssignmentStore</c>) の既定パス
        /// (<c>Application.streamingAssetsPath/runtime-display-selector.json</c>、assignment-persistence
        /// Req 3.2 / D-4) が使用される。
        /// </para>
        /// <para>
        /// <see cref="RestoreOptions.ApplyInitialOnDefaultState"/> が <c>true</c> のとき、
        /// <see cref="RestoreResult.LoadedFromDefaultState"/> == <c>true</c> または
        /// (<see cref="RestoreResult.AppliedCount"/> == 0 かつ <see cref="RestoreResult.SkippedCount"/> == 0)
        /// のいずれかの条件で <see cref="InitialAssignments"/> が適用される (Req 11.2 / 11.6)。
        /// <c>false</c> のときは判定結果に関わらず <see cref="InitialAssignments"/> を適用しない。
        /// </para>
        /// <para>
        /// Restore が例外を伝播させた場合は Facade が catch + <c>LogError</c> 1 件を出力し、本 API は
        /// <c>default(RestoreResult)</c> を返す (Req 6.6 と整合)。例外時は「既定状態」と同等とみなし、
        /// <see cref="RestoreOptions.ApplyInitialOnDefaultState"/> == <c>true</c> なら
        /// <see cref="InitialAssignments"/> を適用する (FR-08 / Req 11.4 と同方針)。
        /// </para>
        /// <para>
        /// 多重配置検知で破棄/例外側になった Facade (<see cref="IsDiscardedAsDuplicate"/> == <c>true</c>) では
        /// 下位層が構築されていない (Req 5.5) ため、本 API も no-op として <c>default(RestoreResult)</c> を返す。
        /// </para>
        /// </remarks>
        /// <param name="options">復元オプション。<see cref="RestoreOptions.Default"/> で既定挙動。</param>
        /// <returns>下位層 <c>IAssignmentStore.Restore</c> の結果。例外発生時は <c>default(RestoreResult)</c>。</returns>
        public RestoreResult RestoreAssignments(RestoreOptions options)
        {
            if (IsDiscardedAsDuplicate)
            {
                return default(RestoreResult);
            }

            return InvokeAssignmentStoreRestoreAndApplyInitial(options.FilePath, options.ApplyInitialOnDefaultState);
        }

        // ============ 公開操作 API: Camera / RenderTexture アサイン (タスク 6.1 / Req 7.6 / Req 9.3) ============
        // 4 つの公開メソッドを下位層 IDisplayAssigner へそのまま委譲する。Facade は引数検証・例外変換を一切
        // 行わず、下位層が伝播させる例外 (InvalidDisplayIndexException / DestroyedUnityObjectException /
        // SpoutSenderCreationException / ArgumentNullException 等) はそのまま呼び出し元へ伝播させる
        // (design.md L487 公開操作 API Preconditions / Req 9.5 で個別要素 catch するのは
        // InitialAssignments 適用ループ内部のみという境界と整合)。
        // AssignmentOptions.ViewportRect の写像契約は Req 9.3 / display-assignment Req 2.3 / 2.4 / D-8 と同一:
        //   - ViewportRect が値あり ⇒ Rect? として下位層へ渡す
        //   - ViewportRect == null  ⇒ Rect? null として下位層へ渡し、Camera.rect を変更しない

        /// <summary>
        /// <see cref="UnityEngine.Camera"/> を論理ディスプレイ番号にアサインする (Req 7.6)。
        /// <see cref="AssignmentOptions.Default"/> 相当 (ViewportRect = <c>null</c>) で下位層
        /// <see cref="IDisplayAssigner.AssignCamera"/> へ委譲する。
        /// </summary>
        /// <remarks>
        /// 引数検証 (camera == null / 無効な displayIndex / Destroyed Camera) は下位層
        /// <see cref="IDisplayAssigner"/> の責務。本 Facade は下位層が伝播させる例外
        /// (<see cref="ArgumentNullException"/> / <see cref="InvalidDisplayIndexException"/> /
        /// <see cref="DestroyedUnityObjectException"/> / <see cref="SpoutSenderCreationException"/>) を
        /// catch せず呼び出し元へ伝播させる (Req 7.6, design.md L487)。
        /// </remarks>
        /// <param name="camera">送出対象の Camera。下位層契約により <c>null</c> 不可。</param>
        /// <param name="displayIndex">0 始まりの論理ディスプレイ番号。</param>
        public void AssignCameraToDisplay(Camera camera, int displayIndex)
        {
            // Req 7.6 / 9.3: AssignmentOptions 省略は ViewportRect = null に等価。下位層 IDisplayAssigner が
            // Rect? = null を「Camera.rect を変更しない」と解釈する (display-assignment D-8)。
            _assigner.AssignCamera(camera, displayIndex, null);
        }

        /// <summary>
        /// <see cref="UnityEngine.Camera"/> を論理ディスプレイ番号にアサインする (Req 7.6 / 9.3)。
        /// <paramref name="options"/> の <see cref="AssignmentOptions.ViewportRect"/> をそのまま
        /// 下位層 <see cref="IDisplayAssigner.AssignCamera"/> の <c>Rect?</c> 引数へ転送する。
        /// </summary>
        /// <remarks>
        /// <see cref="AssignmentOptions.ViewportRect"/> が <c>null</c> の場合は Camera の <c>rect</c> を
        /// 変更しない (display-assignment D-8 と整合)。例外伝播契約は引数 2 個のオーバーロードと同一。
        /// </remarks>
        /// <param name="camera">送出対象の Camera。下位層契約により <c>null</c> 不可。</param>
        /// <param name="displayIndex">0 始まりの論理ディスプレイ番号。</param>
        /// <param name="options">追加パラメータ。<see cref="AssignmentOptions.Default"/> で既定挙動。</param>
        public void AssignCameraToDisplay(Camera camera, int displayIndex, AssignmentOptions options)
        {
            // 解像度上書き (BroadcastResolution) は IDisplayAssigner 抽象には属さない具象拡張のため、
            // 指定がある場合のみ具象 DisplayAssigner の拡張オーバーロードへ直接転送する。
            // 抽象境界 (Req 16.x) は維持しつつ、利用者向けの解像度制御を Facade で集約する。
            if (options.BroadcastResolution.HasValue
                && _assigner is DisplayAssigner concreteAssigner)
            {
                concreteAssigner.AssignCamera(camera, displayIndex, options.ViewportRect, options.BroadcastResolution);
                return;
            }
            _assigner.AssignCamera(camera, displayIndex, options.ViewportRect);
        }

        /// <summary>
        /// <see cref="UnityEngine.RenderTexture"/> を論理ディスプレイ番号にアサインする (Req 7.6)。
        /// 下位層 <see cref="IDisplayAssigner.AssignRenderTexture"/> へ委譲する。
        /// </summary>
        /// <remarks>
        /// 本 API で追加されるアサインは <see cref="IAssignmentStore"/> による永続化の対象外であり、
        /// ランタイム限定である (FR-07 / display-assignment 抽象境界)。例外伝播契約は他のアサイン API と同一。
        /// </remarks>
        /// <param name="texture">送出対象の RenderTexture。下位層契約により <c>null</c> 不可。</param>
        /// <param name="displayIndex">0 始まりの論理ディスプレイ番号。</param>
        public void AssignRenderTextureToDisplay(RenderTexture texture, int displayIndex)
        {
            _assigner.AssignRenderTexture(texture, displayIndex);
        }

        /// <summary>
        /// 指定された論理ディスプレイ番号に対する現行アサインを解除する (Req 7.6)。下位層
        /// <see cref="IDisplayAssigner.Unassign"/> へ委譲する。
        /// </summary>
        /// <remarks>
        /// 該当アサインが存在しない番号に対しては no-op (下位層 spout-sender-integration Req 5.4 /
        /// display-assignment Req 6.3、design.md L490 と整合)。下位層が例外を伝播させた場合は Facade で
        /// catch せず呼び出し元へ伝播させる (Req 7.6)。
        /// </remarks>
        /// <param name="displayIndex">0 始まりの論理ディスプレイ番号。</param>
        public void UnassignDisplay(int displayIndex)
        {
            _assigner.Unassign(displayIndex);
        }

        // ============ 公開操作 API: Save / Restore / Get 系 (タスク 6.2 / Req 7.6 / Req 8.6 / Req 11.5) ============
        // Save / Restore / Get の 3 系統を下位層 IDisplayAssigner / IAssignmentStore / IDisplayInfoProvider へ委譲する。
        //
        // 設計の要点:
        // - SaveAssignments(): _assigner.GetCurrentAssignments() を取得し _assignmentStore へ Save する。
        //   下位層 (assignment-persistence Req 4.2 / 4.7) が bool 戻り値で成否を返し、I/O 失敗時は LogError + bool false で
        //   例外を伝播させない。Facade はその bool をそのまま返す (design.md L491 の Postcondition と整合)。
        //   契約違反 (records=null など。本 Facade では _assigner.GetCurrentAssignments() が null を返さない契約のため発生しない)
        //   や具象側の予期しない例外は伝播させる (design.md L487 公開 API Preconditions)。
        // - RestoreAssignments(): RestoreAssignments(RestoreOptions.Default) と等価で、_assignmentFilePath / 既定の
        //   ApplyInitialOnDefaultState=true で復元する (Req 7.6)。判定ロジックはタスク 5.3 と完全共有 (Req 11.5)。
        // - GetAssignments(): _assigner.GetCurrentAssignments() を直接返す (display-assignment Req 6.5 と整合)。
        // - GetDisplays(): _displayInfoProvider.GetDisplays() を呼び出すたびに再実行し、最新スナップショットを返す
        //   (display-info-provider Req 4.3 / 5 / Req 8.6 と整合)。

        /// <summary>
        /// 現在のアサインを下位層 <see cref="IAssignmentStore"/> 経由で永続化する (Req 7.6)。
        /// 保存先は <see cref="AssignmentFilePath"/> プロパティ (Inspector / API 設定値) を使用する
        /// (空文字列または <c>null</c> の場合は下位層既定パス、<c>assignment-persistence</c> Req 3.2)。
        /// </summary>
        /// <remarks>
        /// 下位層 <c>JsonAssignmentStore</c> の <c>bool Save(...)</c> オーバーロードへ委譲する
        /// (<c>assignment-persistence</c> Req 4.2 / 4.3 / 4.7)。I/O 失敗時は下位層が <c>Debug.LogError</c> 1 件を
        /// 出力した上で <c>false</c> を返し、Facade は例外を伝播させずに同じ <c>false</c> を返す
        /// (design.md L491 / Req 7.6)。契約違反 (<see cref="ArgumentNullException"/> 等の予期しない例外) は Facade で
        /// catch せず呼び出し元へ伝播させる。
        /// </remarks>
        /// <returns>保存成功時 <c>true</c>、I/O 失敗等で下位層が失敗を通知した場合 <c>false</c>。</returns>
        public bool SaveAssignments()
        {
            return SaveAssignments(_assignmentFilePath);
        }

        /// <summary>
        /// 現在のアサインを指定された <paramref name="filePath"/> へ下位層 <see cref="IAssignmentStore"/> 経由で
        /// 永続化する (Req 7.6)。<paramref name="filePath"/> が <c>null</c> または空文字列の場合は下位層既定パスを
        /// 使用する (<c>assignment-persistence</c> Req 3.2)。
        /// </summary>
        /// <remarks>
        /// 本オーバーロードは <see cref="AssignmentFilePath"/> 設定とは独立に保存先を上書きする。
        /// 戻り値・例外伝播契約は引数なしオーバーロードと同一。
        /// </remarks>
        /// <param name="filePath">保存先ファイルパス。<c>null</c> または空文字列で下位層既定パス使用。</param>
        /// <returns>保存成功時 <c>true</c>、I/O 失敗等で下位層が失敗を通知した場合 <c>false</c>。</returns>
        public bool SaveAssignments(string filePath)
        {
            // Req 7.6 / Req 6.5: filePath が null / 空文字列のときは下位層既定パスを使用する。
            // assignment-persistence Req 3.2 / D-4: JsonAssignmentStore.Save は空文字列を ArgumentException として
            // fail-fast するため、Facade 側で null へ正規化することで「空 == 既定パス」契約を守る。
            var path = string.IsNullOrEmpty(filePath) ? null : filePath;

            // Req 7.6: 現在のアサインスナップショット取得は下位層 IDisplayAssigner.GetCurrentAssignments() の責務
            // (display-assignment Req 6.5、AssignmentRecord.DisplayIndex 昇順 / 不変性保証)。
            var records = _assigner.GetCurrentAssignments();

            // Req 7.6 / Req 8.6: 具象が bool Save(...) を公開している場合はそちら経由で bool を返す。
            // 解決失敗時 (Mock などが bool 版を持たない場合) は interface 経由 void Save にフォールバックし、
            // 例外なし完了を成功 true として返す (本 Facade レイヤでの fail-soft フォールバック)。
            if (_saveInvoker != null)
            {
                return _saveInvoker(records, path);
            }

            _assignmentStore.Save(records, path);
            return true;
        }

        /// <summary>
        /// 設定済み <see cref="AssignmentFilePath"/> および <see cref="RestoreOptions.Default"/> 相当のオプションで
        /// アサインを復元する (Req 7.6 / 11.5)。<see cref="RestoreAssignments(RestoreOptions)"/> と判定ロジックを
        /// 完全共有する (Req 11.5、自動復元タイミング 5.x で固定された分岐の再利用)。
        /// </summary>
        /// <remarks>
        /// 内部的には <c>RestoreAssignments(new RestoreOptions(AssignmentFilePath, applyInitialOnDefaultState: true))</c>
        /// と等価。Restore が例外を伝播させた場合は Facade で catch + <c>LogError</c> 1 件出力し、
        /// <c>default(RestoreResult)</c> を返す (Req 6.6)。
        /// </remarks>
        /// <returns>下位層 <c>IAssignmentStore.Restore</c> の結果。例外発生時は <c>default(RestoreResult)</c>。</returns>
        public RestoreResult RestoreAssignments()
        {
            if (IsDiscardedAsDuplicate)
            {
                return default(RestoreResult);
            }

            // Req 11.5 / 7.6: 引数なし版は AssignmentFilePath 設定をそのまま FilePath として渡し、
            // ApplyInitialOnDefaultState は既定 true。RestoreAssignments(RestoreOptions) の判定ロジックを共有する。
            return InvokeAssignmentStoreRestoreAndApplyInitial(_assignmentFilePath, applyInitialOnDefaultState: true);
        }

        /// <summary>
        /// 現在のアサインスナップショットを下位層 <see cref="IDisplayAssigner.GetCurrentAssignments"/> から取得して返す
        /// (Req 7.6)。要素は <see cref="AssignmentRecord.DisplayIndex"/> 昇順 (display-assignment Req 6.5 と整合)。
        /// </summary>
        /// <remarks>
        /// 戻り値は <c>null</c> にならず (アサインなしのときは空リスト)、要素 <see cref="AssignmentRecord"/> は
        /// 不変構造体として観測される (package-foundation Req 7.3 と整合)。下位層の例外は Facade で catch せず伝播する
        /// (design.md L487 公開 API Preconditions)。
        /// </remarks>
        /// <returns><see cref="AssignmentRecord.DisplayIndex"/> 昇順に並んだ読み取り専用リスト。</returns>
        public IReadOnlyList<AssignmentRecord> GetAssignments()
        {
            return _assigner.GetCurrentAssignments();
        }

        /// <summary>
        /// 現在 OS が認識しているディスプレイの読み取り専用一覧を返す (Req 7.6 / 8.6)。
        /// 呼び出すたびに下位層 <see cref="IDisplayInfoProvider.GetDisplays"/> を再実行し、その時点での最新
        /// ディスプレイ構成スナップショットを返す (display-info-provider Req 4.3 / 5)。
        /// </summary>
        /// <remarks>
        /// Inspector の CustomEditor が表示するディスプレイ一覧と同一の列挙結果を返す API であり、
        /// Inspector / API の等価性 (FR-11 / Req 8.6) を担保する。下位層が例外を伝播させた場合は Facade で
        /// catch せず呼び出し元へ伝播する (design.md L487 公開 API Preconditions、Inspector 経路は CustomEditor 内で
        /// 別途 catch されるが API 経路は伝播)。
        /// </remarks>
        /// <returns>0 始まり昇順に並んだ <see cref="DisplayInfo"/> の読み取り専用リスト。</returns>
        public IReadOnlyList<DisplayInfo> GetDisplays()
        {
            return _displayInfoProvider.GetDisplays();
        }

        /// <summary>
        /// Facade 層のログ出力を差し替えるためのコールバック (Req 6.6 / 9.4 / 9.5 / 12.3)。
        /// <c>null</c> (既定) の場合は <see cref="UnityEngine.Debug.Log"/> /
        /// <see cref="UnityEngine.Debug.LogWarning"/> / <see cref="UnityEngine.Debug.LogError"/> へ
        /// フォールバックする (design.md L608 LogCallback Invariants / R-A 対策)。
        /// </summary>
        /// <remarks>
        /// <para>
        /// 本プロパティは Facade 層 (<c>Awake</c> 多重配置検知 / 自動復元 (<see cref="AutoRestoreTiming"/>) 経路の
        /// <c>Restore</c> 例外捕捉 / <see cref="InitialAssignments"/> 適用エンジン / <c>OnDestroy</c> Dispose
        /// チェーン) の出力ログのみを差し替える。下位層 (<c>JsonAssignmentStore</c> / <c>DisplayAssigner</c> 等)
        /// が直接 <c>UnityEngine.Debug</c> へ出力するログは本プロパティの差し替え対象外であり、各 spec の
        /// 責務として Editor Console / <c>Player.log</c> へ流れる (Req 13.5 と整合)。
        /// </para>
        /// <para>
        /// EditMode テストでは <see cref="UnityEngine.Debug"/> 直叩きを避けて Unity ライフサイクル依存を
        /// 抑制したいケースがあるため (R-A)、テスト側は本プロパティに観測用デリゲート (例: テスト用
        /// <c>CapturingLogger</c>) を差し込み、<see cref="LogLevel"/> / メッセージ / 例外 3 つ組を時系列で
        /// 記録する。本デリゲート経路は Dispose チェーン (タスク 7.1 で実装) でも同一の
        /// <c>EmitLog</c> ヘルパへ集約される。
        /// </para>
        /// <para>
        /// setter は任意のタイミングで呼び出し可能であり、即時に以降の Facade ログが新値経由へ切り替わる
        /// (Awake 完了後の再差し替えも有効)。<c>null</c> を再代入することで <see cref="UnityEngine.Debug"/>
        /// フォールバックへ戻すこともできる。
        /// </para>
        /// </remarks>
        public LogCallback Logger { get; set; }

        // ============ 下位層具象保持フィールド (Req 15) ============
        // 4 ファクトリで構築した具象を保持する。多重配置で破棄される側 (IsDiscardedAsDuplicate == true)
        // ではこれらの代入は行われず null のままとなる (Req 5.5 / 12.7)。
        private IDisplayInfoProvider _displayInfoProvider;
        private ISpoutSenderStore _senderStore;
        private IDisplayAssigner _assigner;
        private IAssignmentStore _assignmentStore;

        // Req 6.5: 構築直後に解決した IAssignmentStore.Restore へのデリゲート (タスク 5.1)。
        // 解決失敗時は null となり、自動 / 手動 Restore 経路は no-op になる。
        private Func<string, RestoreResult> _restoreInvoker;

        // Req 7.6 (タスク 6.2): 構築直後に解決した IAssignmentStore 具象 bool Save(...) オーバーロードへのデリゲート。
        // assignment-persistence Req 4.2 / 4.3 / 4.7 の「失敗時は LogError + bool false」契約に整合する経路として、
        // 具象 (JsonAssignmentStore / MockAssignmentStore) が公開する bool 戻り値版を呼び出す。解決失敗時は null となり、
        // SaveAssignments 経路は interface 経由の void Save (IAssignmentStore.Save) にフォールバックする。
        private Func<IReadOnlyList<AssignmentRecord>, string, bool> _saveInvoker;

        // ============ 下位層アクセサ (Req 15 / タスク 4.4) ============
        // 4 つの抽象型を返す read-only public プロパティ。Awake 完了後から OnDestroy 完了前まで
        // 同一インスタンスを返し続ける (Req 15.1〜15.4)。具象型 (Win32DisplayInfoProvider /
        // KlakSpoutSenderStore / DisplayAssigner / JsonAssignmentStore) は戻り値型として露出させず
        // 抽象型のみ返す (Req 15.5 / 16.1〜16.4)。多重配置検知で破棄される側 / Awake 未実行の場合は
        // null を返す (Req 15.6)。利用者は本アクセサ経由で取得した抽象インスタンスを独自に
        // IDisposable.Dispose してはならない — 解放は Facade の OnDestroy 責務 (Req 15.7 / Req 12)。
        /// <summary>
        /// <see cref="CreateDisplayInfoProvider"/> ファクトリで構築された <see cref="IDisplayInfoProvider"/>
        /// 具象を抽象型として返す read-only public プロパティ (Req 15.1 / 15.5 / 15.6 / 15.7)。
        /// </summary>
        /// <remarks>
        /// <para>
        /// 戻り値型は抽象型 <see cref="IDisplayInfoProvider"/> に固定され、具象型
        /// (<c>Win32DisplayInfoProvider</c>) は本プロパティ・他プロパティ・公開 API のいずれにも
        /// 露出しない (Req 15.5 / 16.1、display-info-provider Req 1 の抽象境界維持)。
        /// </para>
        /// <para>
        /// 値は <see cref="Awake"/> 内で <see cref="CreateDisplayInfoProvider"/> 経由で構築された具象に
        /// セットされ、<see cref="OnDestroy"/> 完了時に <c>null</c> へ戻る。<see cref="Current"/> が
        /// <c>null</c> である状況 (Facade 未配置 / Awake 未実行 / Destroy 済み) では本プロパティ自身も
        /// <c>null</c> を返す可能性があるため、利用者は <see cref="Current"/> != <c>null</c> を確認した上で
        /// さらに本プロパティの <c>null</c> チェックを行うこと (Req 15.6)。
        /// </para>
        /// <para>
        /// <strong>本アクセサ経由で取得したインスタンスを利用者が独自に <see cref="IDisposable"/>.Dispose
        /// してはならない</strong> (Req 15.7 / Req 12)。下位層 4 抽象の解放順序とエラーハンドリングは
        /// <see cref="OnDestroy"/> の Dispose チェーン (タスク 7.x) に集約されており、利用者が個別に
        /// Dispose を呼ぶと二重解放 / 解放順序の崩れ / SpoutSender のリークなどが発生する可能性がある。
        /// </para>
        /// </remarks>
        public IDisplayInfoProvider DisplayInfoProvider => _displayInfoProvider;

        /// <summary>
        /// <see cref="CreateSenderStore"/> ファクトリで構築された <see cref="ISpoutSenderStore"/>
        /// 具象を抽象型として返す read-only public プロパティ (Req 15.2 / 15.5 / 15.6 / 15.7)。
        /// </summary>
        /// <remarks>
        /// <para>
        /// 戻り値型は抽象型 <see cref="ISpoutSenderStore"/> に固定され、具象型
        /// (<c>KlakSpoutSenderStore</c>) は本プロパティ・他プロパティ・公開 API のいずれにも
        /// 露出しない (Req 15.5 / 16.2、spout-sender-integration Req 2 の抽象境界維持)。
        /// <c>Klak.Spout.*</c> 名前空間型も本プロパティの参照グラフ全体で露出しない (Req 13.5)。
        /// </para>
        /// <para>
        /// 値は <see cref="Awake"/> 内で <see cref="CreateSenderStore"/> 経由で構築された具象に
        /// セットされ、<see cref="OnDestroy"/> 完了時に <c>null</c> へ戻る。<see cref="Current"/> が
        /// <c>null</c> である状況 (Facade 未配置 / Awake 未実行 / Destroy 済み) では本プロパティ自身も
        /// <c>null</c> を返す可能性があるため、利用者は <see cref="Current"/> != <c>null</c> を確認した上で
        /// さらに本プロパティの <c>null</c> チェックを行うこと (Req 15.6)。
        /// </para>
        /// <para>
        /// <strong>本アクセサ経由で取得したインスタンスを利用者が独自に <see cref="IDisposable"/>.Dispose
        /// してはならない</strong> (Req 15.7 / Req 12)。SpoutSender 管理 GameObject の破棄を含む解放処理は
        /// <see cref="OnDestroy"/> の Dispose チェーンに集約される。
        /// </para>
        /// </remarks>
        public ISpoutSenderStore SenderStore => _senderStore;

        /// <summary>
        /// <see cref="CreateAssigner"/> ファクトリで構築された <see cref="IDisplayAssigner"/>
        /// 具象を抽象型として返す read-only public プロパティ (Req 15.3 / 15.5 / 15.6 / 15.7)。
        /// </summary>
        /// <remarks>
        /// <para>
        /// 戻り値型は抽象型 <see cref="IDisplayAssigner"/> に固定され、具象型 (<c>DisplayAssigner</c>) は
        /// 本プロパティ・他プロパティ・公開 API のいずれにも露出しない (Req 15.5 / 16.3、
        /// display-assignment Req 11 / Req 12 の抽象境界維持)。
        /// </para>
        /// <para>
        /// 値は <see cref="Awake"/> 内で <see cref="CreateAssigner"/> 経由で構築された具象に
        /// セットされ、<see cref="OnDestroy"/> 完了時に <c>null</c> へ戻る。<see cref="Current"/> が
        /// <c>null</c> である状況 (Facade 未配置 / Awake 未実行 / Destroy 済み) では本プロパティ自身も
        /// <c>null</c> を返す可能性があるため、利用者は <see cref="Current"/> != <c>null</c> を確認した上で
        /// さらに本プロパティの <c>null</c> チェックを行うこと (Req 15.6)。
        /// </para>
        /// <para>
        /// <strong>本アクセサ経由で取得したインスタンスを利用者が独自に <see cref="IDisposable"/>.Dispose
        /// してはならない</strong> (Req 15.7 / Req 12)。下位層具象が <see cref="IDisposable"/> を実装している
        /// かは本パッケージ実装詳細であり (Req 12.1 の動的判定対象)、利用者は判定 / Dispose とも
        /// Facade 側に委ねること。
        /// </para>
        /// </remarks>
        public IDisplayAssigner Assigner => _assigner;

        /// <summary>
        /// <see cref="CreateAssignmentStore"/> ファクトリで構築された <see cref="IAssignmentStore"/>
        /// 具象を抽象型として返す read-only public プロパティ (Req 15.4 / 15.5 / 15.6 / 15.7)。
        /// </summary>
        /// <remarks>
        /// <para>
        /// 戻り値型は抽象型 <see cref="IAssignmentStore"/> に固定され、具象型 (<c>JsonAssignmentStore</c>)
        /// は本プロパティ・他プロパティ・公開 API のいずれにも露出しない (Req 15.5 / 16.4、
        /// assignment-persistence Req 11 の抽象境界維持)。<c>Newtonsoft.Json</c> 名前空間型も
        /// 本プロパティの参照グラフ全体で露出しない (Req 13.5)。
        /// </para>
        /// <para>
        /// 値は <see cref="Awake"/> 内で <see cref="CreateAssignmentStore"/> 経由で構築された具象に
        /// セットされ、<see cref="OnDestroy"/> 完了時に <c>null</c> へ戻る。<see cref="Current"/> が
        /// <c>null</c> である状況 (Facade 未配置 / Awake 未実行 / Destroy 済み) では本プロパティ自身も
        /// <c>null</c> を返す可能性があるため、利用者は <see cref="Current"/> != <c>null</c> を確認した上で
        /// さらに本プロパティの <c>null</c> チェックを行うこと (Req 15.6)。
        /// </para>
        /// <para>
        /// <strong>本アクセサ経由で取得したインスタンスを利用者が独自に <see cref="IDisposable"/>.Dispose
        /// してはならない</strong> (Req 15.7 / Req 12)。JSON I/O ハンドル等の解放は <see cref="OnDestroy"/> の
        /// Dispose チェーン (依存逆順 AssignmentStore → Assigner → SenderStore → InfoProvider、
        /// Req 12.1〜12.4) に集約される。
        /// </para>
        /// </remarks>
        public IAssignmentStore AssignmentStore => _assignmentStore;

        // ============ 拡張ポイント: 4 ファクトリ (Req 3.1〜3.4 / 13.4 / 16.1〜16.4 / D-3 / D-4) ============
        // 4 つの protected virtual ファクトリメソッド。EditMode テストでは Facade を継承して
        // override し、モック具象を返すことで MonoBehaviour ライフサイクル込みでテスト可能となる
        // (Req 13.4)。タスク 4.2 段階で各 spec の具象 (Win32DisplayInfoProvider /
        // KlakSpoutSenderStore / DisplayAssigner / JsonAssignmentStore) を new する既定実装を
        // 提供する。具象型名は本ファイル中の各ファクトリメソッド本体内でのみ参照され、
        // 他プロパティ・公開 API・フィールド型・引数型・戻り値型のいずれにも露出しない
        // (Req 16.1〜16.4 / D-3、design.md File Structure Plan の局在化方針と整合)。
        // 構築には DI フレームワーク (Zenject / VContainer 等) や Resources.Load を利用しない
        // (Req 3.8、design.md "Selected pattern: Facade + Composition" / D-3)。
        /// <summary>
        /// <see cref="IDisplayInfoProvider"/> 具象を構築するファクトリ (Req 3.1 / 13.4 / D-3 / D-4)。
        /// 既定実装は <c>display-info-provider</c> spec の具象
        /// <see cref="Hidano.RuntimeDisplaySelector.Platform.Windows.Win32DisplayInfoProvider"/> を
        /// パラメータレスコンストラクタで <c>new</c> する (Req 3.1 / 16.1)。
        /// </summary>
        /// <remarks>
        /// <para>
        /// 本メソッドは <see cref="Awake"/> から呼び出される。サブクラスが override してモック具象を
        /// 返すことで EditMode テストにおける MonoBehaviour ライフサイクル検証が可能となる (Req 13.4)。
        /// </para>
        /// <para>
        /// 具象型名 (<c>Win32DisplayInfoProvider</c>) は本ファクトリメソッドの本体内でのみ参照され、
        /// 公開 API のシグネチャ (戻り値・引数・他プロパティの型) には一切露出しない (Req 16.1 /
        /// 抽象境界維持、display-info-provider Req 1)。DI フレームワーク / <c>Resources.Load</c> は
        /// 使用しない (Req 3.8)。
        /// </para>
        /// </remarks>
        /// <returns>
        /// <see cref="IDisplayInfoProvider"/> 具象。<c>null</c> 不可 (タスク 4.3 で
        /// <c>InvalidOperationException</c> による fail-fast を追加、Req 3.6)。
        /// </returns>
        protected virtual IDisplayInfoProvider CreateDisplayInfoProvider()
        {
            // Req 3.1 / 16.1: display-info-provider spec の具象を new する。
            // 具象型は他名前空間 (Platform.Windows) のため、参照を本ブロック内に局在化する目的で
            // 完全修飾名で記述する (FQN 化は Req 16.1 / D-3 の「具象参照局在化」の表明)。
            return new Hidano.RuntimeDisplaySelector.Platform.Windows.Win32DisplayInfoProvider();
        }

        /// <summary>
        /// <see cref="ISpoutSenderStore"/> 具象を構築するファクトリ (Req 3.2 / 13.4 / D-3 / D-4)。
        /// 既定実装は <c>spout-sender-integration</c> spec の具象 <see cref="KlakSpoutSenderStore"/> を
        /// <c>new</c> する (Req 3.2 / 16.2)。<see cref="SenderNamingPolicy"/> プロパティが
        /// 非 <c>null</c> の場合はその値をコンストラクタへ渡し、<c>null</c> の場合は
        /// <see cref="SenderNamingPolicy.Default"/> を使用する (package-foundation Req 8.2 既定 /
        /// spout-sender-integration Req 12.3 と整合)。
        /// </summary>
        /// <remarks>
        /// 具象型名 (<c>KlakSpoutSenderStore</c>) は本ファクトリメソッドの本体内でのみ参照され、
        /// 公開 API のシグネチャには一切露出しない (Req 16.2、spout-sender-integration Req 2 /
        /// Req 11 の抽象境界維持)。<c>Klak.Spout.*</c> 名前空間型は本 Facade の参照グラフ全体で
        /// 露出しない (Req 16.2 / 13.5)。
        /// </remarks>
        /// <returns>
        /// <see cref="ISpoutSenderStore"/> 具象。<c>null</c> 不可 (Req 3.6 と整合)。
        /// </returns>
        protected virtual ISpoutSenderStore CreateSenderStore()
        {
            // Req 3.2 / 16.2: spout-sender-integration spec の具象を new する。
            // SenderNamingPolicy 未設定 (null) の場合は Default を使用 (KlakSpoutSenderStore は
            // SenderNamingPolicy.Default をパラメータレス経路でも内部適用するため null を渡さない)。
            var policy = _senderNamingPolicy ?? SenderNamingPolicy.Default;
            return new KlakSpoutSenderStore(policy);
        }

        /// <summary>
        /// <see cref="IDisplayAssigner"/> 具象を構築するファクトリ (Req 3.3 / 3.5 / 13.4 / D-3 / D-4)。
        /// <paramref name="info"/> / <paramref name="store"/> は <see cref="CreateDisplayInfoProvider"/> /
        /// <see cref="CreateSenderStore"/> で構築済みの具象であり、依存順
        /// (1) <see cref="CreateDisplayInfoProvider"/> → (2) <see cref="CreateSenderStore"/> →
        /// (3) <see cref="CreateAssigner"/> でコンストラクタ注入される (Req 3.5)。
        /// 既定実装は <c>display-assignment</c> spec の具象 <see cref="DisplayAssigner"/> を
        /// <c>new</c> する (Req 3.3 / 16.3)。
        /// </summary>
        /// <remarks>
        /// 具象型名 (<c>DisplayAssigner</c>) は本ファクトリメソッドの本体内でのみ参照され、
        /// 公開 API のシグネチャには一切露出しない (Req 16.3、display-assignment Req 11 /
        /// Req 12 の抽象境界維持)。CameraPath 生成規則 / Camera アサインロジック /
        /// ViewportRect 適用ロジックは本 Facade では一切扱わず、下位層に委譲する (Req 16.3)。
        /// </remarks>
        /// <param name="info">先行構築済みの <see cref="IDisplayInfoProvider"/> 具象。</param>
        /// <param name="store">先行構築済みの <see cref="ISpoutSenderStore"/> 具象。</param>
        /// <returns>
        /// <see cref="IDisplayAssigner"/> 具象。<c>null</c> 不可 (Req 3.6 と整合)。
        /// </returns>
        protected virtual IDisplayAssigner CreateAssigner(IDisplayInfoProvider info, ISpoutSenderStore store)
        {
            // Req 3.3 / 3.5 / 16.3: display-assignment spec の具象を new し、
            // CreateDisplayInfoProvider / CreateSenderStore で構築済みの抽象を
            // コンストラクタ注入する (display-assignment Req 1.4 / 1.5 / 1.6)。
            return new DisplayAssigner(info, store);
        }

        /// <summary>
        /// <see cref="IAssignmentStore"/> 具象を構築するファクトリ (Req 3.4 / 3.5 / 13.4 / D-3 / D-4)。
        /// <paramref name="assigner"/> / <paramref name="info"/> は <see cref="CreateAssigner"/> /
        /// <see cref="CreateDisplayInfoProvider"/> で構築済みの具象であり、依存順 (1→2→3→4) で
        /// 最後に呼び出される (Req 3.5)。既定実装は <c>assignment-persistence</c> spec の
        /// 具象 <see cref="JsonAssignmentStore"/> を <c>new</c> する (Req 3.4 / 16.4)。
        /// </summary>
        /// <remarks>
        /// 具象型名 (<c>JsonAssignmentStore</c>) は本ファクトリメソッドの本体内でのみ参照され、
        /// 公開 API のシグネチャには一切露出しない (Req 16.4、assignment-persistence Req 11 の
        /// 抽象境界維持)。JSON シリアライズ / ファイル I/O / CameraPath 逆引きロジックは本 Facade では
        /// 一切扱わず、下位層に委譲する (Req 16.4)。<c>Newtonsoft.Json</c> 名前空間型は本 Facade の
        /// 参照グラフ全体で露出しない (Req 16.4 / 13.5)。
        /// </remarks>
        /// <param name="assigner">先行構築済みの <see cref="IDisplayAssigner"/> 具象。</param>
        /// <param name="info">先行構築済みの <see cref="IDisplayInfoProvider"/> 具象。</param>
        /// <returns>
        /// <see cref="IAssignmentStore"/> 具象。<c>null</c> 不可 (Req 3.6 と整合)。
        /// </returns>
        protected virtual IAssignmentStore CreateAssignmentStore(IDisplayAssigner assigner, IDisplayInfoProvider info)
        {
            // Req 3.4 / 3.5 / 16.4: assignment-persistence spec の具象を new し、
            // CreateAssigner / CreateDisplayInfoProvider で構築済みの抽象を
            // コンストラクタ注入する (assignment-persistence Req 1.4 / 1.5 / 1.6 / D-17)。
            return new JsonAssignmentStore(assigner, info);
        }

        // タスク 7.2 (Req 12.6 / D-15): OnDisable では 4 下位層に対する Dispose を一切呼ばない。
        // 理由 — Unity の OnDisable は Destroy 直前にも発火するため、ここで Dispose すると OnDestroy 経路
        // (Req 12.1) と合わせて二重解放となる (D-15)。また、enabled の toggle / SetActive の toggle で
        // OnDisable / OnEnable が走るたびに SpoutSender などを破棄 / 再生成すると、再有効化コストが大きく
        // 利用者の意図に反する (D-15: 「送出一時停止」要件は v0.1.0 では未対応で OnDisable は no-op)。
        // 解放は OnDestroy でのみ実行する (Req 12.1 / タスク 7.1)。
        // 本メソッドは意図的に空である (将来「OnDisable に処理を入れたくなる」ケースで誤って Dispose を
        // 追加することを防ぐため、no-op の境界を明示する目的で定義する)。Unity 側は本メソッドを
        // OnDisable ライフサイクル時にのみ呼び出すため、Awake / OnDestroy のロジックには影響しない。
        private void OnDisable()
        {
            // 意図的な no-op (Req 12.6 / D-15)。
            // Dispose / Current 変更 / Logger 出力のいずれも行わない。
        }

        // タスク 3.2 / 7.1 (Req 4.4 / 12.1〜12.5): OnDestroy で 4 下位層を依存逆順 (AssignmentStore →
        // Assigner → SenderStore → InfoProvider) に IDisposable 動的判定の上 Dispose し、各 Dispose を
        // 個別 try/catch で保護する。失敗 1 件につき LogError を 1 件出力し (Logger 経由 / 未差し替え時は
        // UnityEngine.Debug.LogError へフォールバック、design.md L608)、後続 Dispose を継続する。
        // 完了後に 4 下位層フィールド参照を null 化し (Req 12.4)、Current == this のときのみ Current を
        // null に戻す (Req 4.4 / 12.5)。多重配置で破棄される側 (IsDiscardedAsDuplicate == true) は
        // 下位層が未構築 (4 フィールド = null) のため、本ループでは何も呼ばれない (Req 5.5 / 12.7 と整合;
        // タスク 7.3 で同条件の追加検証を行う)。
        private void OnDestroy()
        {
            // Req 12.1: 依存逆順 (AssignmentStore → Assigner → SenderStore → InfoProvider) で
            // is IDisposable 動的判定 + Dispose を実行する。各ステップは TryDisposeDownstream に集約する。
            TryDisposeDownstream(_assignmentStore, "AssignmentStore");
            TryDisposeDownstream(_assigner, "Assigner");
            TryDisposeDownstream(_senderStore, "SenderStore");
            TryDisposeDownstream(_displayInfoProvider, "InfoProvider");

            // Req 12.4: 4 下位層フィールド参照を null 化する (GC が下位層オブジェクトを回収できる状態へ)。
            _assignmentStore = null;
            _assigner = null;
            _senderStore = null;
            _displayInfoProvider = null;

            // Req 4.4 / Req 12.5: Current == this のときのみ Current を null に戻す。
            // 多重配置で破棄される側 (IsDiscardedAsDuplicate == true) は Current != this のため
            // ここで Current を変更しない (Req 4.4 / 5.3 後段 / 12.7 と整合)。
            if (Current == this)
            {
                Current = null;
            }
        }

        // Req 12.1〜12.3 (タスク 7.1): 単一下位層に対する Dispose 試行を集約するヘルパ。
        // - target が null の場合は no-op (多重配置破棄側 / 既に null 化済みの場合)。
        // - target が IDisposable を実装していない場合は動的判定で skip (Req 12.1 末尾、R-A 対応)。
        // - Dispose 例外は catch し、Logger 経由 (未差し替え時は UnityEngine.Debug.LogError) で
        //   ラベル + 例外型名 + 例外メッセージを含む 1 件の Error を出力する (Req 12.3)。
        // - 例外を伝播させない (Req 12.2 / 後続 Dispose 継続のため)。
        private void TryDisposeDownstream(object target, string label)
        {
            if (target == null)
            {
                return;
            }

            if (!(target is IDisposable disposable))
            {
                return;
            }

            try
            {
                disposable.Dispose();
            }
            catch (Exception ex)
            {
                // Req 12.3: Dispose 失敗時は LogError 1 件 (例外型名 + メッセージ + どの下位層かを識別)。
                EmitLog(
                    LogLevel.Error,
                    $"RuntimeDisplaySelector.OnDestroy: '{label}' の Dispose で例外が発生しました: " +
                    $"{ex.GetType().Name}: {ex.Message}",
                    ex);
            }
        }
    }
}
