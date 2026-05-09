using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace Hidano.RuntimeDisplaySelector
{
    /// <summary>
    /// 本パッケージの単一エントリポイント MonoBehaviour Facade。
    /// シーンへ Prefab を配置するだけで、ディスプレイ列挙・Spout センダー生成・
    /// Camera / RenderTexture アサイン・JSON 永続化の機能が利用可能になる。
    /// </summary>
    /// <remarks>
    /// <para>
    /// 静的アクセサ <see cref="Current"/> から実行時に Facade を取得し、
    /// <see cref="AssignCameraToDisplay(Camera, int)"/> / <see cref="AssignRenderTextureToDisplay(RenderTexture, int)"/> /
    /// <see cref="UnassignDisplay(int)"/> / <see cref="SaveAssignments()"/> / <see cref="RestoreAssignments()"/> /
    /// <see cref="GetDisplays()"/> 等の公開 API を呼び出すことができる。
    /// </para>
    /// <para>
    /// シーン上に複数の Facade を配置した場合の挙動は <see cref="DuplicateBehavior"/> で制御する
    /// (既定では新側を破棄する)。シーン遷移を跨いでインスタンスを保持したい場合は
    /// <see cref="PersistAcrossScenes"/> を <c>true</c> に設定する。
    /// </para>
    /// <para>
    /// 本クラスは <c>sealed</c> ではない。テストや特殊用途で下位層実装を差し替えたい場合は、
    /// <see cref="CreateDisplayInfoProvider"/> / <see cref="CreateSenderStore"/> /
    /// <see cref="CreateAssigner"/> / <see cref="CreateAssignmentStore"/> を override する。
    /// </para>
    /// </remarks>
    public class RuntimeDisplaySelector : MonoBehaviour
    {
        /// <summary>
        /// 現在シーン上で有効化されている唯一の Facade インスタンスを返す static アクセサ
        ///。未配置時は <c>null</c> を返す。
        /// </summary>
        /// <remarks>
        /// <para>
        /// 値は <see cref="Awake"/> で <c>Current == null</c> のときのみ <c>this</c> に設定され
        ///、<see cref="OnDestroy"/> で <c>Current == this</c> のときのみ <c>null</c> に
        /// 戻る。<c>Current != this</c> の Facade が破棄されても
        /// <c>Current</c> は変更されない。
        /// </para>
        /// <para>
        /// setter は private であり、外部コードから上書きできない。
        /// シーン遷移を跨ぐ場合の挙動は <see cref="PersistAcrossScenes"/> を参照。
        /// 既定 (<c>PersistAcrossScenes == false</c>) では新シーンの Facade が <see cref="Awake"/> で
        /// <c>Current</c> を再設定するため、<c>Current</c> の値をシーン遷移を跨いでキャッシュしない
        /// こと。
        /// </para>
        /// <para>
        /// 多重配置検知 は <see cref="Awake"/> 実行時に <c>Current != null &amp;&amp; Current != this</c>
        /// の条件で発火し、<see cref="DuplicateBehavior"/> に従って新インスタンスを破棄するか例外を
        /// 投げる。<c>Current</c> は破棄される側 / 例外を投げる側のいずれの
        /// 経路でも変更されない。
        /// </para>
        /// </remarks>
        public static RuntimeDisplaySelector Current { get; private set; }

        /// <summary>
        /// <para>
        /// 多重配置検知 によって本インスタンスが破棄/例外側として処理されたかを示すフラグ
        ///。<c>true</c> のとき、本 Facade は下位層 4 抽象 の具象構築を
        /// 一切行っておらず、<c>OnDestroy</c> 時の Dispose チェーン もスキップしなければ
        /// ならない。
        /// </para>
        /// <para>
        /// 値は <see cref="Awake"/> でのみ更新される。<see cref="OnEnable"/> での
        /// 再判定は行わない。<see cref="DuplicateInstanceBehavior.DestroyNewInstance"/> 経路では
        /// <see cref="Object.Destroy(Object)"/> を呼ぶ前に <c>true</c> がセットされ、
        /// <see cref="DuplicateInstanceBehavior.ThrowException"/> 経路では throw 直前に
        /// <c>true</c> がセットされる。
        /// </para>
        /// </summary>
        /// <remarks>
        /// 本プロパティは Facade 内部状態の検査用 (Tests アセンブリからの観測用) であり、
        /// 公開 API としては利用しない。 で Dispose チェーン抑止条件として参照される。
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
        /// Inspector 上で編集可能な初期アサインリスト。
        /// 適用タイミングはの自動復元と <c>InitialAssignments</c> 適用順序に従う
        ///
        /// </summary>
        /// <remarks>
        /// Play Mode 中に Inspector フィールドを直接編集した場合の下位層への反映は setter 経路と
        /// 等価に扱われる。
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
        /// Spout センダー名生成ポリシー。setter 経由で更新した場合、
        /// 新ポリシーは internal state (<see cref="_senderNamingPolicy"/>) に保存され、
        /// 以降の <see cref="IDisplayAssigner"/> / <see cref="ISpoutSenderStore"/> 経由での
        /// センダー生成 (新規アサインや再アサイン) に反映される。
        ///
        /// </summary>
        /// <remarks>
        /// <para>
        /// 下位層への伝播は次の経路で行われる:
        /// </para>
        /// <list type="bullet">
        /// <item><description>
        /// Awake 完了後の setter 呼び出しでは、構築済み <c>_assigner</c> / <c>_senderStore</c> 具象に
        /// 公開メソッド <c>void UpdateNamingPolicy(<see cref="SenderNamingPolicy"/>)</c> が存在する場合、
        /// リフレクション経由で本メソッドを呼び出して新ポリシーを伝達する。
        /// </description></item>
        /// <item><description>
        /// Awake 未完了 (<c>_assigner</c> または <c>_senderStore</c> が <c>null</c>) の setter 呼び出しでは
        /// 下位層伝播は行わず、internal state のみ更新する。
        /// </description></item>
        /// </list>
        /// <para>
        /// Play Mode 中に Inspector フィールドを直接編集した場合 (<c>SerializedObject.Update</c> 等) は本 setter を
        /// バイパスするため下位層には伝播しない。利用者が動的にポリシー変更を意図する場合は
        /// 必ず本 public setter を経由すること。
        /// </para>
        /// </remarks>
        public SenderNamingPolicy SenderNamingPolicy
        {
            get => _senderNamingPolicy;
            set
            {
                _senderNamingPolicy = value;
                // : Awake 完了済み (下位層 4 具象が構築済み) のときのみ、IDisplayAssigner /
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
        /// JSON 保存先パス。<c>null</c> または空文字列の場合は下位層
        /// (<c>JsonAssignmentStore</c>) の既定パス
        /// が使用される。
        /// </summary>
        /// <remarks>
        /// <para>
        /// setter で値を更新すると internal state (<see cref="_assignmentFilePath"/>) に保存され、以降の
        /// <see cref="SaveAssignments"/> / <see cref="RestoreAssignments"/> (引数なし版) と Awake / Start の
        /// 自動復元経路で本値が下位層 <see cref="IAssignmentStore"/> に転送される。引数版 <see cref="SaveAssignments(string)"/> /
        /// <see cref="RestoreAssignments(RestoreOptions)"/> は本プロパティ設定とは独立に保存先を上書きする。
        /// </para>
        /// <para>
        /// Play Mode 中に Inspector フィールドを直接編集した場合 (<c>SerializedObject.Update</c> 等) は本 setter を
        /// バイパスするが、<c>_assignmentFilePath</c> 自体は <c>[SerializeField]</c> 経路でも更新されるため、
        /// 以降の Save / Restore 呼び出しでは新値が使用される。
        /// </para>
        /// </remarks>
        public string AssignmentFilePath
        {
            get => _assignmentFilePath;
            set => _assignmentFilePath = value;
        }

        /// <summary>
        /// 自動復元タイミング。Prefab メタ上の既定値は
        /// <see cref="AutoRestoreTiming.AfterStart"/>。setter での変更は
        /// 既に実行された <c>Awake</c> / <c>Start</c> のタイミング判定を遡及せず、
        /// 次回シーンロード後から効果を持つ。
        /// </summary>
        /// <remarks>
        /// <para>
        /// <strong>非遡及 (non-retroactive)</strong>: 本 setter は internal state (<see cref="_autoRestoreTiming"/>) を
        /// 更新するのみであり、Awake / Start で既に発火 (または非発火) と判定された自動復元処理を再起動しない
        ///。<see cref="AutoRestoreTiming.AfterStart"/> のもとで Start 通過後に <see cref="AutoRestoreTiming.AfterAwake"/> へ
        /// 変更しても Awake は再呼出されず、また <see cref="AutoRestoreTiming.AfterAwake"/> のもとで Awake 通過後に
        /// <see cref="AutoRestoreTiming.AfterStart"/> へ変更しても Restore は再起動されない。Awake / Start 完了済みの判定を
        /// 遡及的に変更したい場合は、利用者が <see cref="RestoreAssignments"/> を明示的に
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
        /// 多重配置検知時の挙動。Prefab メタ上の既定値は
        /// <see cref="DuplicateInstanceBehavior.DestroyNewInstance"/>。
        /// setter での変更は次の Facade インスタンスが <c>Awake</c> されるまで効果が発生しない。
        ///
        /// </summary>
        /// <remarks>
        /// <para>
        /// <strong>非遡及 (non-retroactive)</strong>: 本 setter は internal state (<see cref="_duplicateBehavior"/>) を
        /// 更新するのみであり、既に Awake を完了した本 Facade に対する多重配置判定を再起動しない。
        /// 既存 Facade が <see cref="Current"/> として有効な状態で本値を変更しても、本 Facade 自身が破棄されたり
        /// <see cref="System.InvalidOperationException"/> を発生させたりすることはない。
        /// </para>
        /// <para>
        /// 本値は次の Facade インスタンスの Awake (シーンロード後 / 動的 <c>AddComponent</c> 経路) で
        /// 多重配置検知発火時にのみ参照される。
        /// </para>
        /// </remarks>
        public DuplicateInstanceBehavior DuplicateBehavior
        {
            get => _duplicateBehavior;
            set => _duplicateBehavior = value;
        }

        /// <summary>
        /// シーン跨ぎで本 Facade を維持するフラグ。Prefab メタ上の既定値は
        /// <c>false</c>。<c>true</c> のとき <see cref="Awake"/> 内の多重配置検知
        /// 通過後に <see cref="UnityEngine.Object.DontDestroyOnLoad(UnityEngine.Object)"/> が
        /// 呼び出され、本 Facade の GameObject はシーンロードで自動破棄されなくなる。
        /// <c>false</c> の場合は <c>DontDestroyOnLoad</c> を呼ばず、シーンロード時に他の通常 GameObject と
        /// 同様に自動破棄される。
        /// </summary>
        /// <remarks>
        /// <para>
        /// <c>PersistAcrossScenes == true</c> 時はシーン切替で Camera が新シーンに存在しないため、
        /// 既存アサインが参照切れになる可能性がある。
        /// 利用者がアサイン再適用の責務を負う。
        /// </para>
        /// <para>
        /// <c>PersistAcrossScenes == true</c> 時は本 Facade の GameObject が <c>DontDestroyOnLoad</c> 下に
        /// 移動するため、利用者が明示的に <see cref="UnityEngine.Object.Destroy(UnityEngine.Object)"/> を
        /// 呼ばない限り Dispose チェーン が実行されない。さらに
        /// により <c>SpoutSender</c> 管理 GameObject 自身は
        /// 既に <c>DontDestroyOnLoad</c> 下にあるため、本フラグは Facade 自身の生存スコープのみを
        /// 制御する。
        /// </para>
        /// <para>
        /// 多重配置検知で破棄/例外側になった Facade (<see cref="IsDiscardedAsDuplicate"/> == <c>true</c>) では
        /// <c>DontDestroyOnLoad</c> は呼び出されない。新シーン側に同型 Facade が配置されたケースでは新 Facade に対して
        /// 多重配置検知 が起動し、既存 Facade が維持される。
        /// </para>
        /// </remarks>
        public bool PersistAcrossScenes
        {
            get => _persistAcrossScenes;
            set => _persistAcrossScenes = value;
        }

        // : Awake で多重配置を検知し、DuplicateBehavior に従って
        // 新側を破棄 または例外送出 を行う。多重配置でない場合のみ
        // Current を本インスタンスに設定し、PersistAcrossScenes == true なら
        // DontDestroyOnLoad(gameObject) を呼ぶ。検知は Awake のみで実施し
        // OnEnable では再検知しない。多重配置で破棄/例外側になった Facade は
        // IsDiscardedAsDuplicate == true となり、下位層構築 と DontDestroyOnLoad を
        // 一切行わない。
        // 多重配置検知通過後に 4 ファクトリを依存順 (1→2→3→4) で呼び出して下位層具象を
        // 構築する。null 戻り値時の InvalidOperationException 投げ分けと
        // 例外伝播 はで追加される。
        private void Awake()
        {
            if (Current != null && Current != this)
            {
                // : 多重配置検知。新側 (this) は下位層構築を行わない。
                IsDiscardedAsDuplicate = true;

                if (_duplicateBehavior == DuplicateInstanceBehavior.ThrowException)
                {
                    // : ThrowException 選択時は新側 Awake から InvalidOperationException を伝播させる。
                    // 既存 Current は維持される。
                    throw new InvalidOperationException(
                        "RuntimeDisplaySelector の多重配置が検知されました。" +
                        $"既存インスタンスは GameObject '{Current.gameObject.name}' に存在します " +
                        "(Current は維持されます)。" +
                        "DuplicateInstanceBehavior が ThrowException のため例外を発生させます。");
                }

                //  + : DestroyNewInstance 選択時は新側 GameObject を Destroy し、
                // LogWarning を 1 件出力する。Logger プロパティ経由で差し替え可能なルートに集約する。
                EmitLog(
                    LogLevel.Warning,
                    "RuntimeDisplaySelector の多重配置が検知されました。" +
                    $"新たに Awake された GameObject '{gameObject.name}' を破棄します。" +
                    $"既存 Current は GameObject '{Current.gameObject.name}' で維持されます。");
                Destroy(gameObject);
                return;
            }

            // : 多重配置でない場合のみ Current を本インスタンスに設定する。
            if (Current == null)
            {
                Current = this;
            }

            // : PersistAcrossScenes == true のときのみ、多重配置検知通過後に
            // DontDestroyOnLoad(gameObject) を呼んで本 Facade の GameObject をシーンロード時の
            // 自動破棄対象から除外する。false (既定) のときは何もせず、自動破棄を許容する。
            if (_persistAcrossScenes)
            {
                DontDestroyOnLoad(gameObject);
            }

            // 〜3.5: 4 ファクトリを依存順 (1→2→3→4) で呼び出し、下位層具象を構築する。
            // ベースクラス既定実装 は各 spec の具象 (Win32DisplayInfoProvider /
            // KlakSpoutSenderStore / DisplayAssigner / JsonAssignmentStore) を new で構築する。
            // 具象型名は各ファクトリメソッド本体内のみで参照され、本 Awake 経路には露出しない
            //
            // : いずれかのファクトリが null を返した場合は InvalidOperationException を
            // 即時 throw して以降のファクトリ呼び出しを行わない (fail-fast / プログラミングエラー)。
            // 例外送出時、本 Facade のインスタンスフィールド (_displayInfoProvider 等) は
            // 直前ステップまで成功した分のみが代入された状態となるが、 後段により Start /
            // 自動復元処理は実行されないため、不完全な構築結果が外部 API から観測されることはない。
            //
            // : ファクトリが例外を伝播させた場合は本 Facade で catch せず、Awake から
            // そのまま伝播させる (try/catch を介在させない)。 /
            //  /  の fail-fast 方針と整合。
            _displayInfoProvider = CreateDisplayInfoProvider();
            if (_displayInfoProvider == null)
            {
                throw new InvalidOperationException(
                    $"{nameof(CreateDisplayInfoProvider)} returned null. " +
                    "Factory methods must return a non-null instance.");
            }

            _senderStore = CreateSenderStore();
            if (_senderStore == null)
            {
                throw new InvalidOperationException(
                    $"{nameof(CreateSenderStore)} returned null. " +
                    "Factory methods must return a non-null instance.");
            }

            _assigner = CreateAssigner(_displayInfoProvider, _senderStore);
            if (_assigner == null)
            {
                throw new InvalidOperationException(
                    $"{nameof(CreateAssigner)} returned null. " +
                    "Factory methods must return a non-null instance.");
            }

            _assignmentStore = CreateAssignmentStore(_assigner, _displayInfoProvider);
            if (_assignmentStore == null)
            {
                throw new InvalidOperationException(
                    $"{nameof(CreateAssignmentStore)} returned null. " +
                    "Factory methods must return a non-null instance.");
            }

            // : 構築直後に Restore メソッドを 1 回だけリフレクション解決し、以降の自動 / 手動
            // 復元呼び出しは強型付け済みデリゲート経由で起動する。IAssignmentStore 抽象は Save / Load の
            // 2 メソッドのみを規定し、Restore は具象 (JsonAssignmentStore /
            // テスト用 MockAssignmentStore) が個別に公開している命名規約。Facade は具象型名を露出させない
            // ため、リフレクションベースのデリゲート構築でこの命名規約を間接的に拾う。
            // 解決に失敗した場合 (Restore が公開されていない / 戻り値型が異なる) は復元呼び出しを no-op 化する
            _restoreInvoker = ResolveRestoreInvoker(_assignmentStore);

            //  / : SaveAssignments 公開 API は IAssignmentStore 抽象が定義する
            // void Save(...) ではなく、具象 (JsonAssignmentStore) が公開する bool Save(IReadOnlyList<AssignmentRecord>, string)
            // オーバーロードを呼び出す必要がある。
            // 具象型名を Facade 内部に露出させないため、Restore と同じ命名規約 (具象が bool Save(...) を公開している前提) で
            // リフレクション解決し、Func<IReadOnlyList<AssignmentRecord>, string, bool> デリゲートにバインドする。
            // 解決失敗時 (具象が bool 戻り値版 Save を持たない場合等) は SaveAssignments 経路で interface 経由の
            // void Save にフォールバックし、例外なし完了を成功 true として扱う (本 Facade 段階での fail-soft)。
            _saveInvoker = ResolveSaveInvoker(_assignmentStore);

            // : AutoRestoreTiming == AfterAwake のとき、4 ファクトリ構築完了直後に
            // Restore を 1 度だけ起動し (Awake 末尾フェーズ)、RestoreResult を判定して条件成立時に
            // InitialAssignments を適用する。
            // 例外伝播時は InvokeAssignmentStoreRestoreAndApplyInitial 内で catch + LogError し Awake を継続させる
            //。例外時 (RestoreResult を取得できない) は「既定状態」と同等とみなして InitialAssignments を
            // 適用する。
            if (_autoRestoreTiming == AutoRestoreTiming.AfterAwake)
            {
                InvokeAssignmentStoreRestoreAndApplyInitial(applyInitialOnDefaultState: true);
            }
        }

        /// <summary>
        /// : <see cref="AutoRestoreTiming.AfterStart"/> のとき Unity の Start コールバックで
        /// <c>IAssignmentStore.Restore</c> を 1 度だけ起動し、<see cref="RestoreResult"/> 判定に従って
        /// <see cref="InitialAssignments"/> を条件付きで適用する。
        /// <see cref="AutoRestoreTiming.None"/> では Restore を呼ばず、その代わりに Start で
        /// <see cref="InitialAssignments"/> を必ず適用する。
        /// <see cref="AutoRestoreTiming.AfterAwake"/> では Awake で既に Restore + 判定 + 適用が完了済みのため
        /// Start では何も行わない。
        /// 多重配置検知で破棄される側 (<see cref="IsDiscardedAsDuplicate"/> == <c>true</c>) では下位層構築自体が
        /// 行われていないため、Start でも Restore / 適用ともに行わない。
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
                    // : Restore → 判定 → 条件付き InitialAssignments 適用。
                    InvokeAssignmentStoreRestoreAndApplyInitial(applyInitialOnDefaultState: true);
                    break;

                case AutoRestoreTiming.None:
                    // : 手動モードでも Inspector 初期値 (InitialAssignments) は起動時に適用する。
                    // Restore は呼ばない。
                    ApplyInitialAssignments();
                    break;

                case AutoRestoreTiming.AfterAwake:
                default:
                    // : Awake で既に処理済み。Start では何もしない。
                    break;
            }
        }

        // : AssignmentFilePath を Restore へ転送し、例外を catch + LogError で吸収した上で
        // RestoreResult を判定し、必要なら InitialAssignments を適用する。
        // 設定が空文字 / null の場合は下位層既定パス使用のため null を渡す
        // Restore が例外を伝播させた場合は Facade で catch し EmitLog 経由で LogLevel.Error を 1 件出力した上で
        // Awake / Start を中断させない。Logger プロパティ
        // が差し込まれていれば そのコールバックへ転送され、null のときは UnityEngine.Debug.LogError へフォールバックする。
        private RestoreResult InvokeAssignmentStoreRestoreAndApplyInitial(bool applyInitialOnDefaultState)
        {
            return InvokeAssignmentStoreRestoreAndApplyInitial(_assignmentFilePath, applyInitialOnDefaultState);
        }

        // : 公開 API (RestoreAssignments(RestoreOptions)) と Awake/Start 自動経路で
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
                    //  + : Logger プロパティ経由で差し替え可能な集約ヘルパへ転送する。
                    EmitLog(
                        LogLevel.Error,
                        $"RuntimeDisplaySelector: IAssignmentStore.Restore で例外が発生したため復元処理を中断します。" +
                        $"AutoRestoreTiming={_autoRestoreTiming}, FilePath={(path ?? "<default>")}, Exception={ex}",
                        ex);
                }
            }

            // : 判定ロジック。RestoreResult が取得できなかった (例外 / invoker 未解決) ときは
            // 「既定状態」と同等とみなし、ApplyInitialOnDefaultState フラグに従って InitialAssignments を適用する
            if (applyInitialOnDefaultState && ShouldApplyInitialAssignmentsAfterRestore(result))
            {
                ApplyInitialAssignments();
            }

            return result ?? default(RestoreResult);
        }

        // : RestoreResult から InitialAssignments の適用可否を判定する純粋関数。
        // - LoadedFromDefaultState == true: ファイル不存在等で既定状態となった → 適用する。
        // - AppliedCount == 0 && SkippedCount == 0: 復元対象 0 件 → 適用する。
        // - AppliedCount > 0 OR SkippedCount > 0: 復元値が存在する → 適用しない (復元値優先)。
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

        // : InitialAssignments 適用エンジン。
        // 各要素について次の写像で IDisplayAssigner.AssignCamera を呼び出す:
        //   - useViewportRect == true  ⇒ viewportRect を Rect? に wrap して渡す
        //   - useViewportRect == false ⇒ Rect? null を渡す
        // camera == null (実 null / Unity fake-null) の要素は LogWarning 1 件 (displayIndex 含む) を出して
        // スキップする。AssignCamera 呼び出しが例外 (InvalidDisplayIndexException /
        // DestroyedUnityObjectException / SpoutSenderCreationException / その他) を伝播させた場合は
        // 要素単位で catch + LogError 1 件 (displayIndex / camera.name / 例外メッセージ) を出して
        // 後続要素の処理を継続する。
        // Awake からの直接呼び出しは行わない。 で RestoreResult 判定に基づき
        // 起動経路 (Awake/Start 自動 / RestoreAssignments(RestoreOptions) 公開 API) と統合される。
        // : 出力するログは EmitLog ヘルパ経由で Logger プロパティに差し替え可能なルートに集約する。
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
                    // : Unity の overloaded == は実 null と destroyed (fake-null) の両方を null として
                    // 扱う。いずれの場合も適用不能のためスキップし、対象 displayIndex を含む Warning を
                    // 1 件出す。: Logger プロパティ経由で差し替え可能な集約ヘルパへ転送する。
                    EmitLog(
                        LogLevel.Warning,
                        $"RuntimeDisplaySelector.InitialAssignments[{i}] " +
                        $"(displayIndex={displayIndex}) を camera が null のためスキップしました。");
                    continue;
                }

                // : useViewportRect の値に従って Rect? を構築する。
                Rect? viewportRect = entry.useViewportRect ? entry.viewportRect : (Rect?)null;

                try
                {
                    _assigner.AssignCamera(camera, displayIndex, viewportRect);
                }
                catch (Exception ex)
                {
                    // : 個別要素の例外は伝播させず、LogError 1 件を出して次要素へ継続する。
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

                    //  + : Logger プロパティ経由で差し替え可能な集約ヘルパへ転送する。
                    EmitLog(
                        LogLevel.Error,
                        $"RuntimeDisplaySelector.InitialAssignments[{i}] " +
                        $"(displayIndex={displayIndex}, camera='{cameraName}') の適用で例外が発生しました: " +
                        $"{ex.GetType().Name}: {ex.Message}",
                        ex);
                }
            }
        }

        // : Facade 層のログ出力を Logger プロパティ経由で差し替える
        // 集約ヘルパ。Logger != null のときは差し込み済みコールバックへ転送し、null のときは
        // UnityEngine.Debug.Log / LogWarning / LogError へフォールバックする。
        // 本ヘルパに集約することで、Awake 多重配置検知 / Restore 例外捕捉 / InitialAssignments 適用 / Dispose チェーン
        // の 4 系統が同一の差し替え経路を共有する。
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

        // : SenderNamingPolicy setter から下位層 (IDisplayAssigner / ISpoutSenderStore) への
        // 伝播を、抽象境界を破らずに「具象が UpdateNamingPolicy(SenderNamingPolicy) を公開している場合のみ呼ぶ」
        // best-effort なシームとして実装する。具象型名 (KlakSpoutSenderStore / DisplayAssigner) を Facade に
        // 露出させずに動的呼び出しを行うため、リフレクションで MethodInfo を解決して Invoke する。
        // 解決失敗時 (具象が当該メソッドを公開していない場合) は no-op となるが、internal state (_senderNamingPolicy)
        // は既に更新済みのため、次回 Awake / 再構築経路で CreateSenderStore が新ポリシーを採用する経路は維持される
        //。invoke 中の例外は伝播。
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

        // : IAssignmentStore 抽象は Save / Load のみを規定するため、Restore メソッドは具象が
        // 命名規約 (RestoreResult Restore(string)) で公開する想定。具象型名を Facade 内部に露出させずに
        // 起動するため、リフレクションで MethodInfo を解決し Func<string, RestoreResult> へバインドする。
        // 解決失敗時は null を返し、呼び出し側で no-op として扱う。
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

        // : IAssignmentStore 抽象は void Save(...) のみを規定するが、具象 (JsonAssignmentStore)
        // はに従い bool Save(IReadOnlyList<AssignmentRecord>, string) を public で公開する。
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
        /// : 利用者が明示的に呼び出す手動復元 API。指定された
        /// <paramref name="options"/> に従って <c>IAssignmentStore.Restore</c> を起動し、
        /// その結果 (<see cref="RestoreResult"/>) を判定したうえで <see cref="InitialAssignments"/> を
        /// 条件付きで適用する。判定ロジック は <c>AutoRestoreTiming</c> 自動経路と
        /// 同一のものを再利用する。
        /// </summary>
        /// <remarks>
        /// <para>
        /// <see cref="RestoreOptions.FilePath"/> は <c>IAssignmentStore.Restore</c> へ転送される
        ///。<c>null</c> または空文字列のときは下位層 (<c>JsonAssignmentStore</c>) の既定パス
        /// が使用される。
        /// </para>
        /// <para>
        /// <see cref="RestoreOptions.ApplyInitialOnDefaultState"/> が <c>true</c> のとき、
        /// <see cref="RestoreResult.LoadedFromDefaultState"/> == <c>true</c> または
        /// (<see cref="RestoreResult.AppliedCount"/> == 0 かつ <see cref="RestoreResult.SkippedCount"/> == 0)
        /// のいずれかの条件で <see cref="InitialAssignments"/> が適用される。
        /// <c>false</c> のときは判定結果に関わらず <see cref="InitialAssignments"/> を適用しない。
        /// </para>
        /// <para>
        /// Restore が例外を伝播させた場合は Facade が catch + <c>LogError</c> 1 件を出力し、本 API は
        /// <c>default(RestoreResult)</c> を返す。例外時は「既定状態」と同等とみなし、
        /// <see cref="RestoreOptions.ApplyInitialOnDefaultState"/> == <c>true</c> なら
        /// <see cref="InitialAssignments"/> を適用する。
        /// </para>
        /// <para>
        /// 多重配置検知で破棄/例外側になった Facade (<see cref="IsDiscardedAsDuplicate"/> == <c>true</c>) では
        /// 下位層が構築されていない ため、本 API も no-op として <c>default(RestoreResult)</c> を返す。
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

        // ============ 公開操作 API: Camera / RenderTexture アサイン ============
        // 4 つの公開メソッドを下位層 IDisplayAssigner へそのまま委譲する。Facade は引数検証・例外変換を一切
        // 行わず、下位層が伝播させる例外 (InvalidDisplayIndexException / DestroyedUnityObjectException /
        // SpoutSenderCreationException / ArgumentNullException 等) はそのまま呼び出し元へ伝播させる
        // AssignmentOptions.ViewportRect の写像契約は  /  /  と同一:
        //   - ViewportRect が値あり ⇒ Rect? として下位層へ渡す
        //   - ViewportRect == null  ⇒ Rect? null として下位層へ渡し、Camera.rect を変更しない

        /// <summary>
        /// <see cref="UnityEngine.Camera"/> を論理ディスプレイ番号にアサインする。
        /// <see cref="AssignmentOptions.Default"/> 相当 (ViewportRect = <c>null</c>) で下位層
        /// <see cref="IDisplayAssigner.AssignCamera"/> へ委譲する。
        /// </summary>
        /// <remarks>
        /// 引数検証 (camera == null / 無効な displayIndex / Destroyed Camera) は下位層
        /// <see cref="IDisplayAssigner"/> の責務。本 Facade は下位層が伝播させる例外
        /// (<see cref="ArgumentNullException"/> / <see cref="InvalidDisplayIndexException"/> /
        /// <see cref="DestroyedUnityObjectException"/> / <see cref="SpoutSenderCreationException"/>) を
        /// catch せず呼び出し元へ伝播させる。
        /// </remarks>
        /// <param name="camera">送出対象の Camera。下位層契約により <c>null</c> 不可。</param>
        /// <param name="displayIndex">0 始まりの論理ディスプレイ番号。</param>
        public void AssignCameraToDisplay(Camera camera, int displayIndex)
        {
            // : AssignmentOptions 省略は ViewportRect = null に等価。下位層 IDisplayAssigner が
            // Rect? = null を「Camera.rect を変更しない」と解釈する。
            _assigner.AssignCamera(camera, displayIndex, null);
        }

        /// <summary>
        /// <see cref="UnityEngine.Camera"/> を論理ディスプレイ番号にアサインする。
        /// <paramref name="options"/> の <see cref="AssignmentOptions.ViewportRect"/> をそのまま
        /// 下位層 <see cref="IDisplayAssigner.AssignCamera"/> の <c>Rect?</c> 引数へ転送する。
        /// </summary>
        /// <remarks>
        /// <see cref="AssignmentOptions.ViewportRect"/> が <c>null</c> の場合は Camera の <c>rect</c> を
        /// 変更しない。例外伝播契約は引数 2 個のオーバーロードと同一。
        /// </remarks>
        /// <param name="camera">送出対象の Camera。下位層契約により <c>null</c> 不可。</param>
        /// <param name="displayIndex">0 始まりの論理ディスプレイ番号。</param>
        /// <param name="options">追加パラメータ。<see cref="AssignmentOptions.Default"/> で既定挙動。</param>
        public void AssignCameraToDisplay(Camera camera, int displayIndex, AssignmentOptions options)
        {
            // 解像度上書き (BroadcastResolution) は IDisplayAssigner 抽象には属さない具象拡張のため、
            // 指定がある場合のみ具象 DisplayAssigner の拡張オーバーロードへ直接転送する。
            // 抽象境界 は維持しつつ、利用者向けの解像度制御を Facade で集約する。
            if (options.BroadcastResolution.HasValue
                && _assigner is DisplayAssigner concreteAssigner)
            {
                concreteAssigner.AssignCamera(camera, displayIndex, options.ViewportRect, options.BroadcastResolution);
                return;
            }
            _assigner.AssignCamera(camera, displayIndex, options.ViewportRect);
        }

        /// <summary>
        /// <see cref="UnityEngine.RenderTexture"/> を論理ディスプレイ番号にアサインする。
        /// 下位層 <see cref="IDisplayAssigner.AssignRenderTexture"/> へ委譲する。
        /// </summary>
        /// <remarks>
        /// 本 API で追加されるアサインは <see cref="IAssignmentStore"/> による永続化の対象外であり、
        /// ランタイム限定である。例外伝播契約は他のアサイン API と同一。
        /// </remarks>
        /// <param name="texture">送出対象の RenderTexture。下位層契約により <c>null</c> 不可。</param>
        /// <param name="displayIndex">0 始まりの論理ディスプレイ番号。</param>
        public void AssignRenderTextureToDisplay(RenderTexture texture, int displayIndex)
        {
            _assigner.AssignRenderTexture(texture, displayIndex);
        }

        /// <summary>
        /// 指定された論理ディスプレイ番号に対する現行アサインを解除する。下位層
        /// <see cref="IDisplayAssigner.Unassign"/> へ委譲する。
        /// </summary>
        /// <remarks>
        /// 該当アサインが存在しない番号に対しては no-op。下位層が例外を伝播させた場合は Facade で
        /// catch せず呼び出し元へ伝播させる。
        /// </remarks>
        /// <param name="displayIndex">0 始まりの論理ディスプレイ番号。</param>
        public void UnassignDisplay(int displayIndex)
        {
            _assigner.Unassign(displayIndex);
        }

        // ============ 公開操作 API: Save / Restore / Get 系 ============
        // Save / Restore / Get の 3 系統を下位層 IDisplayAssigner / IAssignmentStore / IDisplayInfoProvider へ委譲する。
        //
        // 設計の要点:
        // - SaveAssignments: _assigner.GetCurrentAssignments を取得し _assignmentStore へ Save する。
        //   下位層 が bool 戻り値で成否を返し、I/O 失敗時は LogError + bool false で
        //   例外を伝播させない。Facade はその bool をそのまま返す。
        //   契約違反 (records=null など。本 Facade では _assigner.GetCurrentAssignments が null を返さない契約のため発生しない)
        //   や具象側の予期しない例外は伝播させる。
        // - RestoreAssignments: RestoreAssignments(RestoreOptions.Default) と等価で、_assignmentFilePath / 既定の
        //   ApplyInitialOnDefaultState=true で復元する。判定ロジックはと完全共有。
        // - GetAssignments: _assigner.GetCurrentAssignments を直接返す。
        // - GetDisplays: _displayInfoProvider.GetDisplays を呼び出すたびに再実行し、最新スナップショットを返す

        /// <summary>
        /// 現在のアサインを下位層 <see cref="IAssignmentStore"/> 経由で永続化する。
        /// 保存先は <see cref="AssignmentFilePath"/> プロパティ (Inspector / API 設定値) を使用する。
        ///
        /// </summary>
        /// <remarks>
        /// 下位層 <c>JsonAssignmentStore</c> の <c>bool Save(...)</c> オーバーロードへ委譲する
        ///。I/O 失敗時は下位層が <c>Debug.LogError</c> 1 件を
        /// 出力した上で <c>false</c> を返し、Facade は例外を伝播させずに同じ <c>false</c> を返す
        ///。契約違反 (<see cref="ArgumentNullException"/> 等の予期しない例外) は Facade で
        /// catch せず呼び出し元へ伝播させる。
        /// </remarks>
        /// <returns>保存成功時 <c>true</c>、I/O 失敗等で下位層が失敗を通知した場合 <c>false</c>。</returns>
        public bool SaveAssignments()
        {
            return SaveAssignments(_assignmentFilePath);
        }

        /// <summary>
        /// 現在のアサインを指定された <paramref name="filePath"/> へ下位層 <see cref="IAssignmentStore"/> 経由で
        /// 永続化する。<paramref name="filePath"/> が <c>null</c> または空文字列の場合は下位層既定パスを
        /// 使用する。
        /// </summary>
        /// <remarks>
        /// 本オーバーロードは <see cref="AssignmentFilePath"/> 設定とは独立に保存先を上書きする。
        /// 戻り値・例外伝播契約は引数なしオーバーロードと同一。
        /// </remarks>
        /// <param name="filePath">保存先ファイルパス。<c>null</c> または空文字列で下位層既定パス使用。</param>
        /// <returns>保存成功時 <c>true</c>、I/O 失敗等で下位層が失敗を通知した場合 <c>false</c>。</returns>
        public bool SaveAssignments(string filePath)
        {
            // : filePath が null / 空文字列のときは下位層既定パスを使用する。
            //  / : JsonAssignmentStore.Save は空文字列を ArgumentException として
            // fail-fast するため、Facade 側で null へ正規化することで「空 == 既定パス」契約を守る。
            var path = string.IsNullOrEmpty(filePath) ? null : filePath;

            // : 現在のアサインスナップショット取得は下位層 IDisplayAssigner.GetCurrentAssignments の責務
            var records = _assigner.GetCurrentAssignments();

            // : 具象が bool Save(...) を公開している場合はそちら経由で bool を返す。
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
        /// アサインを復元する。<see cref="RestoreAssignments(RestoreOptions)"/> と判定ロジックを
        /// 完全共有する。
        /// </summary>
        /// <remarks>
        /// 内部的には <c>RestoreAssignments(new RestoreOptions(AssignmentFilePath, applyInitialOnDefaultState: true))</c>
        /// と等価。Restore が例外を伝播させた場合は Facade で catch + <c>LogError</c> 1 件出力し、
        /// <c>default(RestoreResult)</c> を返す。
        /// </remarks>
        /// <returns>下位層 <c>IAssignmentStore.Restore</c> の結果。例外発生時は <c>default(RestoreResult)</c>。</returns>
        public RestoreResult RestoreAssignments()
        {
            if (IsDiscardedAsDuplicate)
            {
                return default(RestoreResult);
            }

            // : 引数なし版は AssignmentFilePath 設定をそのまま FilePath として渡し、
            // ApplyInitialOnDefaultState は既定 true。RestoreAssignments(RestoreOptions) の判定ロジックを共有する。
            return InvokeAssignmentStoreRestoreAndApplyInitial(_assignmentFilePath, applyInitialOnDefaultState: true);
        }

        /// <summary>
        /// 現在のアサインスナップショットを下位層 <see cref="IDisplayAssigner.GetCurrentAssignments"/> から取得して返す
        ///。要素は <see cref="AssignmentRecord.DisplayIndex"/> 昇順。
        /// </summary>
        /// <remarks>
        /// 戻り値は <c>null</c> にならず (アサインなしのときは空リスト)、要素 <see cref="AssignmentRecord"/> は
        /// 不変構造体として観測される。下位層の例外は Facade で catch せず伝播する。
        ///
        /// </remarks>
        /// <returns><see cref="AssignmentRecord.DisplayIndex"/> 昇順に並んだ読み取り専用リスト。</returns>
        public IReadOnlyList<AssignmentRecord> GetAssignments()
        {
            return _assigner.GetCurrentAssignments();
        }

        /// <summary>
        /// 現在 OS が認識しているディスプレイの読み取り専用一覧を返す。
        /// 呼び出すたびに下位層 <see cref="IDisplayInfoProvider.GetDisplays"/> を再実行し、その時点での最新
        /// ディスプレイ構成スナップショットを返す。
        /// </summary>
        /// <remarks>
        /// Inspector の CustomEditor が表示するディスプレイ一覧と同一の列挙結果を返す API であり、
        /// Inspector / API の等価性 を担保する。下位層が例外を伝播させた場合は Facade で
        /// catch せず呼び出し元へ伝播する。
        /// </remarks>
        /// <returns>0 始まり昇順に並んだ <see cref="DisplayInfo"/> の読み取り専用リスト。</returns>
        public IReadOnlyList<DisplayInfo> GetDisplays()
        {
            return _displayInfoProvider.GetDisplays();
        }

        /// <summary>
        /// Facade 層のログ出力を差し替えるためのコールバック。
        /// <c>null</c> (既定) の場合は <see cref="UnityEngine.Debug.Log"/> /
        /// <see cref="UnityEngine.Debug.LogWarning"/> / <see cref="UnityEngine.Debug.LogError"/> へ
        /// フォールバックする。
        /// </summary>
        /// <remarks>
        /// <para>
        /// 本プロパティは Facade 層 (<c>Awake</c> 多重配置検知 / 自動復元 (<see cref="AutoRestoreTiming"/>) 経路の
        /// <c>Restore</c> 例外捕捉 / <see cref="InitialAssignments"/> 適用エンジン / <c>OnDestroy</c> Dispose
        /// チェーン) の出力ログのみを差し替える。下位層 (<c>JsonAssignmentStore</c> / <c>DisplayAssigner</c> 等)
        /// が直接 <c>UnityEngine.Debug</c> へ出力するログは本プロパティの差し替え対象外であり、各 spec の
        /// 責務として Editor Console / <c>Player.log</c> へ流れる。
        /// </para>
        /// <para>
        /// EditMode テストでは <see cref="UnityEngine.Debug"/> 直叩きを避けて Unity ライフサイクル依存を
        /// 抑制したいケースがあるため、テスト側は本プロパティに観測用デリゲート (例: テスト用
        /// <c>CapturingLogger</c>) を差し込み、<see cref="LogLevel"/> / メッセージ / 例外 3 つ組を時系列で
        /// 記録する。本デリゲート経路は Dispose チェーン でも同一の
        /// <c>EmitLog</c> ヘルパへ集約される。
        /// </para>
        /// <para>
        /// setter は任意のタイミングで呼び出し可能であり、即時に以降の Facade ログが新値経由へ切り替わる
        /// (Awake 完了後の再差し替えも有効)。<c>null</c> を再代入することで <see cref="UnityEngine.Debug"/>
        /// フォールバックへ戻すこともできる。
        /// </para>
        /// </remarks>
        public LogCallback Logger { get; set; }

        // ============ 下位層具象保持フィールド ============
        // 4 ファクトリで構築した具象を保持する。多重配置で破棄される側 (IsDiscardedAsDuplicate == true)
        // ではこれらの代入は行われず null のままとなる。
        private IDisplayInfoProvider _displayInfoProvider;
        private ISpoutSenderStore _senderStore;
        private IDisplayAssigner _assigner;
        private IAssignmentStore _assignmentStore;

        // : 構築直後に解決した IAssignmentStore.Restore へのデリゲート。
        // 解決失敗時は null となり、自動 / 手動 Restore 経路は no-op になる。
        private Func<string, RestoreResult> _restoreInvoker;

        // : 構築直後に解決した IAssignmentStore 具象 bool Save(...) オーバーロードへのデリゲート。
        //  の「失敗時は LogError + bool false」契約に整合する経路として、
        // 具象 (JsonAssignmentStore / MockAssignmentStore) が公開する bool 戻り値版を呼び出す。解決失敗時は null となり、
        // SaveAssignments 経路は interface 経由の void Save (IAssignmentStore.Save) にフォールバックする。
        private Func<IReadOnlyList<AssignmentRecord>, string, bool> _saveInvoker;

        // ============ 下位層アクセサ ============
        // 4 つの抽象型を返す read-only public プロパティ。Awake 完了後から OnDestroy 完了前まで
        // 同一インスタンスを返し続ける。具象型 (Win32DisplayInfoProvider /
        // KlakSpoutSenderStore / DisplayAssigner / JsonAssignmentStore) は戻り値型として露出させず
        // 抽象型のみ返す。多重配置検知で破棄される側 / Awake 未実行の場合は
        // null を返す。利用者は本アクセサ経由で取得した抽象インスタンスを独自に
        // IDisposable.Dispose してはならない — 解放は Facade の OnDestroy 責務。
        /// <summary>
        /// <see cref="CreateDisplayInfoProvider"/> ファクトリで構築された <see cref="IDisplayInfoProvider"/>
        /// 具象を抽象型として返す read-only public プロパティ。
        /// </summary>
        /// <remarks>
        /// <para>
        /// 戻り値型は抽象型 <see cref="IDisplayInfoProvider"/> に固定され、具象型
        /// (<c>Win32DisplayInfoProvider</c>) は本プロパティ・他プロパティ・公開 API のいずれにも
        /// 露出しない。
        /// </para>
        /// <para>
        /// 値は <see cref="Awake"/> 内で <see cref="CreateDisplayInfoProvider"/> 経由で構築された具象に
        /// セットされ、<see cref="OnDestroy"/> 完了時に <c>null</c> へ戻る。<see cref="Current"/> が
        /// <c>null</c> である状況 (Facade 未配置 / Awake 未実行 / Destroy 済み) では本プロパティ自身も
        /// <c>null</c> を返す可能性があるため、利用者は <see cref="Current"/> != <c>null</c> を確認した上で
        /// さらに本プロパティの <c>null</c> チェックを行うこと。
        /// </para>
        /// <para>
        /// <strong>本アクセサ経由で取得したインスタンスを利用者が独自に <see cref="IDisposable"/>.Dispose
        /// してはならない</strong>。下位層 4 抽象の解放順序とエラーハンドリングは
        /// <see cref="OnDestroy"/> の Dispose チェーン に集約されており、利用者が個別に
        /// Dispose を呼ぶと二重解放 / 解放順序の崩れ / SpoutSender のリークなどが発生する可能性がある。
        /// </para>
        /// </remarks>
        public IDisplayInfoProvider DisplayInfoProvider => _displayInfoProvider;

        /// <summary>
        /// <see cref="CreateSenderStore"/> ファクトリで構築された <see cref="ISpoutSenderStore"/>
        /// 具象を抽象型として返す read-only public プロパティ。
        /// </summary>
        /// <remarks>
        /// <para>
        /// 戻り値型は抽象型 <see cref="ISpoutSenderStore"/> に固定され、具象型
        /// (<c>KlakSpoutSenderStore</c>) は本プロパティ・他プロパティ・公開 API のいずれにも
        /// 露出しない。
        /// <c>Klak.Spout.*</c> 名前空間型も本プロパティの参照グラフ全体で露出しない。
        /// </para>
        /// <para>
        /// 値は <see cref="Awake"/> 内で <see cref="CreateSenderStore"/> 経由で構築された具象に
        /// セットされ、<see cref="OnDestroy"/> 完了時に <c>null</c> へ戻る。<see cref="Current"/> が
        /// <c>null</c> である状況 (Facade 未配置 / Awake 未実行 / Destroy 済み) では本プロパティ自身も
        /// <c>null</c> を返す可能性があるため、利用者は <see cref="Current"/> != <c>null</c> を確認した上で
        /// さらに本プロパティの <c>null</c> チェックを行うこと。
        /// </para>
        /// <para>
        /// <strong>本アクセサ経由で取得したインスタンスを利用者が独自に <see cref="IDisposable"/>.Dispose
        /// してはならない</strong>。SpoutSender 管理 GameObject の破棄を含む解放処理は
        /// <see cref="OnDestroy"/> の Dispose チェーンに集約される。
        /// </para>
        /// </remarks>
        public ISpoutSenderStore SenderStore => _senderStore;

        /// <summary>
        /// <see cref="CreateAssigner"/> ファクトリで構築された <see cref="IDisplayAssigner"/>
        /// 具象を抽象型として返す read-only public プロパティ。
        /// </summary>
        /// <remarks>
        /// <para>
        /// 戻り値型は抽象型 <see cref="IDisplayAssigner"/> に固定され、具象型 (<c>DisplayAssigner</c>) は
        /// 本プロパティ・他プロパティ・公開 API のいずれにも露出しない。
        /// </para>
        /// <para>
        /// 値は <see cref="Awake"/> 内で <see cref="CreateAssigner"/> 経由で構築された具象に
        /// セットされ、<see cref="OnDestroy"/> 完了時に <c>null</c> へ戻る。<see cref="Current"/> が
        /// <c>null</c> である状況 (Facade 未配置 / Awake 未実行 / Destroy 済み) では本プロパティ自身も
        /// <c>null</c> を返す可能性があるため、利用者は <see cref="Current"/> != <c>null</c> を確認した上で
        /// さらに本プロパティの <c>null</c> チェックを行うこと。
        /// </para>
        /// <para>
        /// <strong>本アクセサ経由で取得したインスタンスを利用者が独自に <see cref="IDisposable"/>.Dispose
        /// してはならない</strong>。下位層具象が <see cref="IDisposable"/> を実装している
        /// かは本パッケージ実装詳細であり、利用者は判定 / Dispose とも
        /// Facade 側に委ねること。
        /// </para>
        /// </remarks>
        public IDisplayAssigner Assigner => _assigner;

        /// <summary>
        /// <see cref="CreateAssignmentStore"/> ファクトリで構築された <see cref="IAssignmentStore"/>
        /// 具象を抽象型として返す read-only public プロパティ。
        /// </summary>
        /// <remarks>
        /// <para>
        /// 戻り値型は抽象型 <see cref="IAssignmentStore"/> に固定され、具象型 (<c>JsonAssignmentStore</c>)
        /// は本プロパティ・他プロパティ・公開 API のいずれにも露出しない。<c>Newtonsoft.Json</c> 名前空間型も
        /// 本プロパティの参照グラフ全体で露出しない。
        /// </para>
        /// <para>
        /// 値は <see cref="Awake"/> 内で <see cref="CreateAssignmentStore"/> 経由で構築された具象に
        /// セットされ、<see cref="OnDestroy"/> 完了時に <c>null</c> へ戻る。<see cref="Current"/> が
        /// <c>null</c> である状況 (Facade 未配置 / Awake 未実行 / Destroy 済み) では本プロパティ自身も
        /// <c>null</c> を返す可能性があるため、利用者は <see cref="Current"/> != <c>null</c> を確認した上で
        /// さらに本プロパティの <c>null</c> チェックを行うこと。
        /// </para>
        /// <para>
        /// <strong>本アクセサ経由で取得したインスタンスを利用者が独自に <see cref="IDisposable"/>.Dispose
        /// してはならない</strong>。JSON I/O ハンドル等の解放は <see cref="OnDestroy"/> の
        /// Dispose チェーン に集約される。
        /// </para>
        /// </remarks>
        public IAssignmentStore AssignmentStore => _assignmentStore;

        // ============ 拡張ポイント: 4 ファクトリ ============
        // 4 つの protected virtual ファクトリメソッド。EditMode テストでは Facade を継承して
        // override し、モック具象を返すことで MonoBehaviour ライフサイクル込みでテスト可能となる
        //。 段階で各 spec の具象 (Win32DisplayInfoProvider /
        // KlakSpoutSenderStore / DisplayAssigner / JsonAssignmentStore) を new する既定実装を
        // 提供する。具象型名は本ファイル中の各ファクトリメソッド本体内でのみ参照され、
        // 他プロパティ・公開 API・フィールド型・引数型・戻り値型のいずれにも露出しない
        // 構築には DI フレームワーク (Zenject / VContainer 等) や Resources.Load を利用しない
        ///。
        /// <summary>
        /// <see cref="IDisplayInfoProvider"/> 具象を構築するファクトリ。
        /// 既定実装はの具象
        /// <see cref="Hidano.RuntimeDisplaySelector.Platform.Windows.Win32DisplayInfoProvider"/> を
        /// パラメータレスコンストラクタで <c>new</c> する。
        /// </summary>
        /// <remarks>
        /// <para>
        /// 本メソッドは <see cref="Awake"/> から呼び出される。サブクラスが override してモック具象を
        /// 返すことで EditMode テストにおける MonoBehaviour ライフサイクル検証が可能となる。
        /// </para>
        /// <para>
        /// 具象型名 (<c>Win32DisplayInfoProvider</c>) は本ファクトリメソッドの本体内でのみ参照され、
        /// 公開 API のシグネチャ (戻り値・引数・他プロパティの型) には一切露出しない。DI フレームワーク / <c>Resources.Load</c> は
        /// 使用しない。
        /// </para>
        /// </remarks>
        /// <returns>
        /// <see cref="IDisplayInfoProvider"/> 具象。<c>null</c> 不可。
        /// </returns>
        protected virtual IDisplayInfoProvider CreateDisplayInfoProvider()
        {
            // : 具象を new する。
            // 具象型は他名前空間 (Platform.Windows) のため、参照を本ブロック内に局在化する目的で
            // 完全修飾名で記述する。
            return new Hidano.RuntimeDisplaySelector.Platform.Windows.Win32DisplayInfoProvider();
        }

        /// <summary>
        /// <see cref="ISpoutSenderStore"/> 具象を構築するファクトリ。
        /// 既定実装はの具象 <see cref="KlakSpoutSenderStore"/> を
        /// <c>new</c> する。<see cref="SenderNamingPolicy"/> プロパティが
        /// 非 <c>null</c> の場合はその値をコンストラクタへ渡し、<c>null</c> の場合は
        /// <see cref="SenderNamingPolicy.Default"/> を使用する。
        /// </summary>
        /// <remarks>
        /// 具象型名 (<c>KlakSpoutSenderStore</c>) は本ファクトリメソッドの本体内でのみ参照され、
        /// 公開 API のシグネチャには一切露出しない。<c>Klak.Spout.*</c> 名前空間型は本 Facade の参照グラフ全体で
        /// 露出しない。
        /// </remarks>
        /// <returns>
        /// <see cref="ISpoutSenderStore"/> 具象。<c>null</c> 不可。
        /// </returns>
        protected virtual ISpoutSenderStore CreateSenderStore()
        {
            // : 具象を new する。
            // SenderNamingPolicy 未設定 (null) の場合は Default を使用 (KlakSpoutSenderStore は
            // SenderNamingPolicy.Default をパラメータレス経路でも内部適用するため null を渡さない)。
            var policy = _senderNamingPolicy ?? SenderNamingPolicy.Default;
            return new KlakSpoutSenderStore(policy);
        }

        /// <summary>
        /// <see cref="IDisplayAssigner"/> 具象を構築するファクトリ。
        /// <paramref name="info"/> / <paramref name="store"/> は <see cref="CreateDisplayInfoProvider"/> /
        /// <see cref="CreateSenderStore"/> で構築済みの具象であり、依存順
        /// (1) <see cref="CreateDisplayInfoProvider"/> → (2) <see cref="CreateSenderStore"/> →
        /// (3) <see cref="CreateAssigner"/> でコンストラクタ注入される。
        /// 既定実装はの具象 <see cref="DisplayAssigner"/> を
        /// <c>new</c> する。
        /// </summary>
        /// <remarks>
        /// 具象型名 (<c>DisplayAssigner</c>) は本ファクトリメソッドの本体内でのみ参照され、
        /// 公開 API のシグネチャには一切露出しない。CameraPath 生成規則 / Camera アサインロジック /
        /// ViewportRect 適用ロジックは本 Facade では一切扱わず、下位層に委譲する。
        /// </remarks>
        /// <param name="info">先行構築済みの <see cref="IDisplayInfoProvider"/> 具象。</param>
        /// <param name="store">先行構築済みの <see cref="ISpoutSenderStore"/> 具象。</param>
        /// <returns>
        /// <see cref="IDisplayAssigner"/> 具象。<c>null</c> 不可。
        /// </returns>
        protected virtual IDisplayAssigner CreateAssigner(IDisplayInfoProvider info, ISpoutSenderStore store)
        {
            // : 具象を new し、
            // CreateDisplayInfoProvider / CreateSenderStore で構築済みの抽象を
            // コンストラクタ注入する。
            return new DisplayAssigner(info, store);
        }

        /// <summary>
        /// <see cref="IAssignmentStore"/> 具象を構築するファクトリ。
        /// <paramref name="assigner"/> / <paramref name="info"/> は <see cref="CreateAssigner"/> /
        /// <see cref="CreateDisplayInfoProvider"/> で構築済みの具象であり、依存順 (1→2→3→4) で
        /// 最後に呼び出される。既定実装はの
        /// 具象 <see cref="JsonAssignmentStore"/> を <c>new</c> する。
        /// </summary>
        /// <remarks>
        /// 具象型名 (<c>JsonAssignmentStore</c>) は本ファクトリメソッドの本体内でのみ参照され、
        /// 公開 API のシグネチャには一切露出しない。JSON シリアライズ / ファイル I/O / CameraPath 逆引きロジックは本 Facade では
        /// 一切扱わず、下位層に委譲する。<c>Newtonsoft.Json</c> 名前空間型は本 Facade の
        /// 参照グラフ全体で露出しない。
        /// </remarks>
        /// <param name="assigner">先行構築済みの <see cref="IDisplayAssigner"/> 具象。</param>
        /// <param name="info">先行構築済みの <see cref="IDisplayInfoProvider"/> 具象。</param>
        /// <returns>
        /// <see cref="IAssignmentStore"/> 具象。<c>null</c> 不可。
        /// </returns>
        protected virtual IAssignmentStore CreateAssignmentStore(IDisplayAssigner assigner, IDisplayInfoProvider info)
        {
            // : 具象を new し、
            // CreateAssigner / CreateDisplayInfoProvider で構築済みの抽象を
            // コンストラクタ注入する。
            return new JsonAssignmentStore(assigner, info);
        }

        // : OnDisable では 4 下位層に対する Dispose を一切呼ばない。
        // 理由 — Unity の OnDisable は Destroy 直前にも発火するため、ここで Dispose すると OnDestroy 経路
        // と合わせて二重解放となる。また、enabled の toggle / SetActive の toggle で
        // OnDisable / OnEnable が走るたびに SpoutSender などを破棄 / 再生成すると、再有効化コストが大きく
        // 利用者の意図に反する。
        // 解放は OnDestroy でのみ実行する。
        // 本メソッドは意図的に空である (将来「OnDisable に処理を入れたくなる」ケースで誤って Dispose を
        // 追加することを防ぐため、no-op の境界を明示する目的で定義する)。Unity 側は本メソッドを
        // OnDisable ライフサイクル時にのみ呼び出すため、Awake / OnDestroy のロジックには影響しない。
        private void OnDisable()
        {
            // 意図的な no-op。
            // Dispose / Current 変更 / Logger 出力のいずれも行わない。
        }

        // : OnDestroy で 4 下位層を依存逆順 (AssignmentStore →
        // Assigner → SenderStore → InfoProvider) に IDisposable 動的判定の上 Dispose し、各 Dispose を
        // 個別 try/catch で保護する。失敗 1 件につき LogError を 1 件出力し、後続 Dispose を継続する。
        // 完了後に 4 下位層フィールド参照を null 化し、Current == this のときのみ Current を
        // null に戻す。多重配置で破棄される側 (IsDiscardedAsDuplicate == true) は
        // 下位層が未構築 (4 フィールド = null) のため、本ループでは何も呼ばれない。
        private void OnDestroy()
        {
            // : 依存逆順 (AssignmentStore → Assigner → SenderStore → InfoProvider) で
            // is IDisposable 動的判定 + Dispose を実行する。各ステップは TryDisposeDownstream に集約する。
            TryDisposeDownstream(_assignmentStore, "AssignmentStore");
            TryDisposeDownstream(_assigner, "Assigner");
            TryDisposeDownstream(_senderStore, "SenderStore");
            TryDisposeDownstream(_displayInfoProvider, "InfoProvider");

            // : 4 下位層フィールド参照を null 化する (GC が下位層オブジェクトを回収できる状態へ)。
            _assignmentStore = null;
            _assigner = null;
            _senderStore = null;
            _displayInfoProvider = null;

            // : Current == this のときのみ Current を null に戻す。
            // 多重配置で破棄される側 (IsDiscardedAsDuplicate == true) は Current != this のため
            // ここで Current を変更しない。
            if (Current == this)
            {
                Current = null;
            }
        }

        // 〜12.3: 単一下位層に対する Dispose 試行を集約するヘルパ。
        // - target が null の場合は no-op (多重配置破棄側 / 既に null 化済みの場合)。
        // - target が IDisposable を実装していない場合は動的判定で skip。
        // - Dispose 例外は catch し、Logger 経由 (未差し替え時は UnityEngine.Debug.LogError) で
        //   ラベル + 例外型名 + 例外メッセージを含む 1 件の Error を出力する。
        // - 例外を伝播させない。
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
                // : Dispose 失敗時は LogError 1 件 (例外型名 + メッセージ + どの下位層かを識別)。
                EmitLog(
                    LogLevel.Error,
                    $"RuntimeDisplaySelector.OnDestroy: '{label}' の Dispose で例外が発生しました: " +
                    $"{ex.GetType().Name}: {ex.Message}",
                    ex);
            }
        }
    }
}
