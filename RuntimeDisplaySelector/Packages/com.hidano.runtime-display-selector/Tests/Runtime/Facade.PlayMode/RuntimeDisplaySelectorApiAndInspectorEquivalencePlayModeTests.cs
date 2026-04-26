using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Hidano.RuntimeDisplaySelector.Tests.Facade
{
    /// <summary>
    /// entry-point-facade tasks.md タスク 10.2
    /// 「公開 API 経路と Inspector 直接編集経路の等価性検証」の観測可能な完了条件を pin する PlayMode テスト
    /// (Req 7.1 / 7.2 / 7.3 / 7.4 / 7.5 / 7.6 / 7.7、design.md L662 / L708)。
    /// </summary>
    /// <remarks>
    /// <para>
    /// 検証対象 (タスク 10.2):
    /// </para>
    /// <list type="bullet">
    /// <item><description>
    /// <see cref="RuntimeDisplaySelector.SenderNamingPolicy"/> の変更が
    /// (a) public プロパティ setter 経由の場合は Awake 完了後でも下位層
    /// (<see cref="IDisplayAssigner"/> / <see cref="ISpoutSenderStore"/>) へ即時伝播する
    /// (Req 7.2、spout-sender-integration Req 6.3 と整合)。
    /// (b) Inspector 直接編集 (<c>SerializedObject.Update()</c> 相当の <c>[SerializeField]</c>
    /// バックストア直接書き換え) 経由の場合は Awake 完了後にバイパスとなり下位層へは伝播しない (Req 7.7、
    /// design.md L662 / L708)。
    /// </description></item>
    /// <item><description>
    /// <see cref="RuntimeDisplaySelector.AssignmentFilePath"/> の変更が
    /// (a) public プロパティ setter 経由の場合も
    /// (b) Inspector 直接編集経由の場合も、
    /// 以降の <see cref="RuntimeDisplaySelector.SaveAssignments()"/> /
    /// <see cref="RuntimeDisplaySelector.RestoreAssignments()"/> 呼び出しに新値が用いられる (Req 7.3 の XML doc 契約と整合)。
    /// AssignmentFilePath の setter は <c>_assignmentFilePath</c> フィールド代入のみで
    /// 追加副作用を持たないため、両経路は <c>_assignmentFilePath</c> フィールドを介して等価となる。
    /// </description></item>
    /// <item><description>
    /// 「Inspector 直接編集は Awake 前のみ有効」の Awake 前経路を pin する: GameObject が inactive な状態で
    /// <c>[SerializeField]</c> バックストアへ直接書き込んだ後 <see cref="GameObject.SetActive(bool)"/> で
    /// Awake を発火させた場合、ファクトリ既定実装が <c>_senderNamingPolicy</c> フィールドを参照する
    /// (production 既定 <see cref="ISpoutSenderStore"/> ファクトリ <c>CreateSenderStore</c>) ため、
    /// 直接編集値が CreateSenderStore に観測される。
    /// </description></item>
    /// </list>
    /// <para>
    /// 本テストは PlayMode で動作するため、テスト用モック (<c>Tests/Runtime/Facade/Mocks/</c>) を直接参照できない
    /// (PlayMode asmdef は <c>Hidano.RuntimeDisplaySelector.Facade.Tests</c> EditMode-only asmdef を参照しない)。
    /// したがって本ファイル内にインラインの最小モック実装 (<see cref="ProbeDisplayInfoProvider"/> /
    /// <see cref="ProbeSpoutSenderStore"/> / <see cref="ProbeDisplayAssigner"/> / <see cref="ProbeAssignmentStore"/>) を
    /// 配置し、<see cref="EquivalenceProbeFacade"/> が 4 ファクトリ override でこれらを返す。
    /// <see cref="ProbeSpoutSenderStore"/> / <see cref="ProbeDisplayAssigner"/> は public
    /// <c>UpdateNamingPolicy(SenderNamingPolicy)</c> メソッドを公開し、Facade のリフレクション経由
    /// プロパティ伝播 (<c>TryInvokeUpdateNamingPolicy</c>) の観測フックとして機能する。
    /// <see cref="ProbeAssignmentStore"/> は <c>JsonAssignmentStore</c> 具象が公開するシグネチャと等価な
    /// <c>bool Save(IReadOnlyList&lt;AssignmentRecord&gt;, string)</c> および <c>RestoreResult Restore(string)</c>
    /// を公開し、Facade の <c>_saveInvoker</c> / <c>_restoreInvoker</c> リフレクション解決経路に乗せる。
    /// </para>
    /// <para>
    /// 「Inspector 直接編集」のシミュレートには <see cref="UnityEditor"/> 名前空間 (<c>SerializedObject</c> 等) を
    /// 直接 using で参照せず、<see cref="FieldInfo.SetValue(object, object)"/> で
    /// <c>[SerializeField] private</c> バックストアフィールドを直接書き換える方式を採る。これは
    /// <c>SerializedObject.Update() + ApplyModifiedProperties()</c> と「public setter をバイパスして
    /// バックストアフィールドへ値を書き込む」点で意味的に等価であり、setter 副作用 (UpdateNamingPolicy 伝播) の
    /// 非発火を観測するという本テストの目的に対して同じ挙動を生む。
    /// </para>
    /// </remarks>
    [TestFixture]
    public sealed class RuntimeDisplaySelectorApiAndInspectorEquivalencePlayModeTests
    {
        private readonly List<GameObject> _spawned = new List<GameObject>();

        [SetUp]
        public void SetUp()
        {
            EquivalenceProbeFacade.ClearPendingConfig();
            EnsureCurrentIsNull();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var go in _spawned)
            {
                if (go != null)
                {
                    UnityEngine.Object.DestroyImmediate(go);
                }
            }
            _spawned.Clear();
            EquivalenceProbeFacade.ClearPendingConfig();
            EnsureCurrentIsNull();
        }

        private static void EnsureCurrentIsNull()
        {
            var leftover = RuntimeDisplaySelector.Current;
            if (leftover != null)
            {
                UnityEngine.Object.DestroyImmediate(leftover.gameObject);
            }
        }

        // ===================== SenderNamingPolicy: API setter (post-Awake) =====================

        [UnityTest]
        public IEnumerator SenderNamingPolicy_ApiSetter_AfterAwake_PropagatesToDownstream()
        {
            // Req 7.2: SenderNamingPolicy public setter の Awake 完了後の呼び出しは下位層
            // (IDisplayAssigner / ISpoutSenderStore) へ即時伝播する (UpdateNamingPolicy が呼ばれる)。
            var probeAssigner = new ProbeDisplayAssigner();
            var probeStore = new ProbeSpoutSenderStore();
            ConfigureProbes(probeAssigner, probeStore, new ProbeAssignmentStore());

            var facade = NewActiveFacade(nameof(SenderNamingPolicy_ApiSetter_AfterAwake_PropagatesToDownstream));
            yield return null;

            Assume.That(RuntimeDisplaySelector.Current, Is.SameAs(facade),
                "前提: Awake が完了し Current が本 Facade を指すこと。");

            probeAssigner.UpdateNamingPolicyCalls.Clear();
            probeStore.UpdateNamingPolicyCalls.Clear();

            var newPolicy = new SenderNamingPolicy("Api_", "{Prefix}{Index}");
            facade.SenderNamingPolicy = newPolicy; // public setter (API path)

            Assert.That(probeAssigner.UpdateNamingPolicyCalls.Count, Is.EqualTo(1),
                "Req 7.2: API setter は IDisplayAssigner.UpdateNamingPolicy を 1 度呼び出すこと (即時伝播)。");
            Assert.That(probeAssigner.UpdateNamingPolicyCalls[0], Is.SameAs(newPolicy),
                "Req 7.2: 伝播されるポリシーは setter で渡したインスタンスそのもの。");

            Assert.That(probeStore.UpdateNamingPolicyCalls.Count, Is.EqualTo(1),
                "Req 7.2: API setter は ISpoutSenderStore.UpdateNamingPolicy を 1 度呼び出すこと (即時伝播)。");
            Assert.That(probeStore.UpdateNamingPolicyCalls[0], Is.SameAs(newPolicy),
                "Req 7.2: 伝播されるポリシーは setter で渡したインスタンスそのもの。");
        }

        // ===================== SenderNamingPolicy: Inspector direct edit (post-Awake) =====================

        [UnityTest]
        public IEnumerator SenderNamingPolicy_InspectorDirectEdit_AfterAwake_DoesNotPropagateToDownstream()
        {
            // Req 7.7 (design.md L662 / L708): Inspector 直接編集 (SerializedObject 経由) は public setter を
            // バイパスするため、Awake 完了後の直接編集は下位層へ伝播しない。本テストは
            // [SerializeField] private _senderNamingPolicy バックストアへの直接書き込みでこれを観測する。
            var probeAssigner = new ProbeDisplayAssigner();
            var probeStore = new ProbeSpoutSenderStore();
            ConfigureProbes(probeAssigner, probeStore, new ProbeAssignmentStore());

            var facade = NewActiveFacade(nameof(SenderNamingPolicy_InspectorDirectEdit_AfterAwake_DoesNotPropagateToDownstream));
            yield return null;

            probeAssigner.UpdateNamingPolicyCalls.Clear();
            probeStore.UpdateNamingPolicyCalls.Clear();

            var newPolicy = new SenderNamingPolicy("Direct_", "{Prefix}{Index}");
            WriteSenderNamingPolicyBackingField(facade, newPolicy);

            Assert.That(facade.SenderNamingPolicy, Is.SameAs(newPolicy),
                "Inspector 直接編集 (バックストアフィールド書き換え) で getter は新値を返すこと。");
            Assert.That(probeAssigner.UpdateNamingPolicyCalls.Count, Is.EqualTo(0),
                "Req 7.7: 直接編集経路は IDisplayAssigner.UpdateNamingPolicy を呼ばない (setter バイパス)。");
            Assert.That(probeStore.UpdateNamingPolicyCalls.Count, Is.EqualTo(0),
                "Req 7.7: 直接編集経路は ISpoutSenderStore.UpdateNamingPolicy を呼ばない (setter バイパス)。");
        }

        // ===================== SenderNamingPolicy: Inspector direct edit (pre-Awake) =====================

        [UnityTest]
        public IEnumerator SenderNamingPolicy_InspectorDirectEdit_BeforeAwake_IsObservedByCreateSenderStore()
        {
            // Req 7.7 (design.md L662): Inspector 直接編集は「Awake 前のみ有効」を意図する。Awake 前に
            // バックストアへ直接書き込んだ場合、ファクトリ既定実装 CreateSenderStore は
            // _senderNamingPolicy フィールドを参照するため、直接編集値がファクトリ経路で観測される。
            // 本テストでは EquivalenceProbeFacade の CreateSenderStore override が呼び出された時点での
            // _senderNamingPolicy 値を捕捉し、直接編集値と一致することを確認する。
            var probeAssigner = new ProbeDisplayAssigner();
            var probeStore = new ProbeSpoutSenderStore();
            ConfigureProbes(probeAssigner, probeStore, new ProbeAssignmentStore());

            var preAwakePolicy = new SenderNamingPolicy("PreAwake_", "{Prefix}{Index}");

            // GameObject を inactive で作成 → AddComponent しても Awake は発火しない (active 化まで保留)。
            var go = new GameObject(nameof(SenderNamingPolicy_InspectorDirectEdit_BeforeAwake_IsObservedByCreateSenderStore));
            _spawned.Add(go);
            go.SetActive(false);
            var facade = go.AddComponent<EquivalenceProbeFacade>();

            // Inspector 直接編集の Awake 前段相当: バックストアフィールドに直接書き込む。
            WriteSenderNamingPolicyBackingField(facade, preAwakePolicy);

            // Active 化で Awake が発火 → 4 ファクトリが順に呼ばれ、CreateSenderStore は _senderNamingPolicy を読む。
            go.SetActive(true);
            yield return null;

            Assume.That(facade.SenderStore, Is.SameAs(probeStore),
                "前提: Awake で SenderStore がプローブモックを返すよう設定済み。");
            Assert.That(EquivalenceProbeFacade.LastObservedSenderNamingPolicyAtCreate, Is.SameAs(preAwakePolicy),
                "Req 7.7: Awake 前にバックストアへ直接書き込んだポリシーが CreateSenderStore に観測されること " +
                "(\"Inspector 直接編集は Awake 前のみ有効\" 経路の確認)。");
            // getter は当該フィールドを返すため、Awake 完了後も同じインスタンスを観測できる。
            Assert.That(facade.SenderNamingPolicy, Is.SameAs(preAwakePolicy),
                "Awake 完了後の getter も Awake 前に直接編集した値を返すこと。");
        }

        // ===================== AssignmentFilePath: API setter (post-Awake) =====================

        [UnityTest]
        public IEnumerator AssignmentFilePath_ApiSetter_AfterAwake_UsedByNextSaveAndRestore()
        {
            // Req 7.3 / 7.6: AssignmentFilePath public setter の Awake 完了後の呼び出しは
            // 以降の SaveAssignments / RestoreAssignments で使用される (即時反映)。
            var probeStore = new ProbeAssignmentStore();
            probeStore.RestoreResultToReturn = new RestoreResult(0, 0, true);
            ConfigureProbes(new ProbeDisplayAssigner(), new ProbeSpoutSenderStore(), probeStore);

            var facade = NewActiveFacade(nameof(AssignmentFilePath_ApiSetter_AfterAwake_UsedByNextSaveAndRestore),
                f => f.AutoRestoreTiming = AutoRestoreTiming.None);
            yield return null;

            probeStore.SaveCalls.Clear();
            probeStore.RestoreCalls.Clear();

            facade.AssignmentFilePath = "C:/api-set.json";

            Assume.That(facade.SaveAssignments(), Is.True,
                "Probe AssignmentStore は bool true を返す既定。SaveAssignments の戻り値も true。");
            Assert.That(probeStore.SaveCalls.Count, Is.EqualTo(1),
                "Req 7.3: API setter 後の SaveAssignments は下位層 Save を 1 度だけ呼ぶ。");
            Assert.That(probeStore.SaveCalls[0].Path, Is.EqualTo("C:/api-set.json"),
                "Req 7.3: API setter で更新した値が以降の SaveAssignments に転送されること (即時伝播)。");

            facade.RestoreAssignments();
            Assert.That(probeStore.RestoreCalls.Count, Is.EqualTo(1),
                "Req 7.3: API setter 後の RestoreAssignments は下位層 Restore を 1 度だけ呼ぶ。");
            Assert.That(probeStore.RestoreCalls[0], Is.EqualTo("C:/api-set.json"),
                "Req 7.3: API setter で更新した値が以降の RestoreAssignments に転送されること (即時伝播)。");
        }

        // ===================== AssignmentFilePath: Inspector direct edit (post-Awake) =====================

        [UnityTest]
        public IEnumerator AssignmentFilePath_InspectorDirectEdit_AfterAwake_UsedByNextSaveAndRestore()
        {
            // Req 7.7 補足 (design.md L662): AssignmentFilePath の setter は _assignmentFilePath への
            // 単純代入のみで追加副作用を持たないため、Inspector 直接編集 (バックストア書き換え) は
            // setter 経路と「結果として等価」となる ─ 以降の Save / Restore が新値を読む。
            // 本テストは setter バイパス経路でも更新が反映されることを観測し、AssignmentFilePath の
            // 等価性 (FR-11 / Req 7.3 の XML doc 契約「[SerializeField] 経路でも更新される」) を pin する。
            var probeStore = new ProbeAssignmentStore();
            probeStore.RestoreResultToReturn = new RestoreResult(0, 0, true);
            ConfigureProbes(new ProbeDisplayAssigner(), new ProbeSpoutSenderStore(), probeStore);

            var facade = NewActiveFacade(nameof(AssignmentFilePath_InspectorDirectEdit_AfterAwake_UsedByNextSaveAndRestore),
                f => f.AutoRestoreTiming = AutoRestoreTiming.None);
            yield return null;

            probeStore.SaveCalls.Clear();
            probeStore.RestoreCalls.Clear();

            WriteAssignmentFilePathBackingField(facade, "C:/direct-edit.json");

            Assert.That(facade.AssignmentFilePath, Is.EqualTo("C:/direct-edit.json"),
                "Inspector 直接編集後、getter は新値を返すこと (バックストア共有の確認)。");

            facade.SaveAssignments();
            Assert.That(probeStore.SaveCalls.Count, Is.EqualTo(1));
            Assert.That(probeStore.SaveCalls[0].Path, Is.EqualTo("C:/direct-edit.json"),
                "Req 7.3 / 7.7: 直接編集経路でも以降の SaveAssignments に新値が転送される (setter 経路と等価)。");

            facade.RestoreAssignments();
            Assert.That(probeStore.RestoreCalls.Count, Is.EqualTo(1));
            Assert.That(probeStore.RestoreCalls[0], Is.EqualTo("C:/direct-edit.json"),
                "Req 7.3 / 7.7: 直接編集経路でも以降の RestoreAssignments に新値が転送される (setter 経路と等価)。");
        }

        // ===================== AssignmentFilePath: Inspector direct edit (pre-Awake) =====================

        [UnityTest]
        public IEnumerator AssignmentFilePath_InspectorDirectEdit_BeforeAwake_IsObservedByAwakeRestorePath()
        {
            // Req 7.7 (design.md L662): Awake 前にバックストアへ直接書き込んだ AssignmentFilePath は
            // Awake 内の自動復元経路 (AutoRestoreTiming.AfterAwake) で IAssignmentStore.Restore へ転送される。
            // これは「Inspector 直接編集は Awake 前のみ有効」契約を AssignmentFilePath 側で観測する経路。
            var probeStore = new ProbeAssignmentStore();
            probeStore.RestoreResultToReturn = new RestoreResult(0, 0, true);
            ConfigureProbes(new ProbeDisplayAssigner(), new ProbeSpoutSenderStore(), probeStore);

            var go = new GameObject(nameof(AssignmentFilePath_InspectorDirectEdit_BeforeAwake_IsObservedByAwakeRestorePath));
            _spawned.Add(go);
            go.SetActive(false);
            var facade = go.AddComponent<EquivalenceProbeFacade>();

            // AfterAwake 構成にして、Awake 末尾で Restore が 1 度発火するように仕向ける。
            facade.AutoRestoreTiming = AutoRestoreTiming.AfterAwake;
            // Inspector 直接編集 Awake 前段: バックストアフィールドに直接書き込む。
            WriteAssignmentFilePathBackingField(facade, "C:/pre-awake.json");

            go.SetActive(true);
            yield return null;

            Assert.That(probeStore.RestoreCalls.Count, Is.EqualTo(1),
                "Req 6.2: AutoRestoreTiming = AfterAwake で Awake 内 Restore が 1 度呼ばれる。");
            Assert.That(probeStore.RestoreCalls[0], Is.EqualTo("C:/pre-awake.json"),
                "Req 7.7: Awake 前に直接編集した AssignmentFilePath が Awake 経路の Restore に転送される " +
                "(\"Inspector 直接編集は Awake 前のみ有効\" を AssignmentFilePath 側で観測)。");
        }

        // ===================== Equivalence summary: API setter ⇔ direct edit (AssignmentFilePath) =====================

        [UnityTest]
        public IEnumerator AssignmentFilePath_ApiSetter_And_DirectEdit_AreEquivalent_AfterAwake()
        {
            // FR-11 / Req 7.3: AssignmentFilePath については、setter は _assignmentFilePath への代入のみで
            // 副作用を持たないため、API 経路と Inspector 直接編集経路は Awake 完了後でも結果として等価となる。
            // 本テストは同一 path を双方の経路で書き込み、SaveAssignments の Path 引数が両者で同一に
            // 観測されることを 1 つのテスト内で確認する (等価性の pin)。
            var probeStore = new ProbeAssignmentStore();
            ConfigureProbes(new ProbeDisplayAssigner(), new ProbeSpoutSenderStore(), probeStore);

            var facade = NewActiveFacade(nameof(AssignmentFilePath_ApiSetter_And_DirectEdit_AreEquivalent_AfterAwake),
                f => f.AutoRestoreTiming = AutoRestoreTiming.None);
            yield return null;

            const string path = "C:/equivalent.json";

            // (1) API setter 経由
            probeStore.SaveCalls.Clear();
            facade.AssignmentFilePath = path;
            facade.SaveAssignments();

            Assert.That(probeStore.SaveCalls.Count, Is.EqualTo(1));
            var apiPath = probeStore.SaveCalls[0].Path;

            // (2) Inspector 直接編集経由 (バックストア書き換え) ─ 別の path で経路差が出ないか確認するため
            //     一旦 null へクリアした後、同じ path を直接編集で再設定する。
            probeStore.SaveCalls.Clear();
            WriteAssignmentFilePathBackingField(facade, null);
            WriteAssignmentFilePathBackingField(facade, path);
            facade.SaveAssignments();

            Assert.That(probeStore.SaveCalls.Count, Is.EqualTo(1));
            var directPath = probeStore.SaveCalls[0].Path;

            Assert.That(apiPath, Is.EqualTo(directPath),
                "Req 7.3 / 7.7: AssignmentFilePath は API setter と Inspector 直接編集が SaveAssignments の " +
                $"Path 引数として等価な値を渡すこと (api={apiPath}, direct={directPath})。");
        }

        // ===================== Helpers =====================

        private EquivalenceProbeFacade NewActiveFacade(string name, Action<EquivalenceProbeFacade> preAwakeConfig = null)
        {
            // Awake 前に AutoRestoreTiming 等を設定したい場合は inactive で AddComponent → 設定 → SetActive(true)。
            // preAwakeConfig が無い場合は ProbeFacade の既定 AutoRestoreTiming = None で進める。
            var go = new GameObject(name);
            _spawned.Add(go);
            go.SetActive(false);
            var facade = go.AddComponent<EquivalenceProbeFacade>();
            // 既定で復元処理が走らないよう None にしておく (個別ケースで preAwakeConfig が上書きする)。
            facade.AutoRestoreTiming = AutoRestoreTiming.None;
            preAwakeConfig?.Invoke(facade);
            go.SetActive(true);
            return facade;
        }

        private static void ConfigureProbes(
            ProbeDisplayAssigner assigner,
            ProbeSpoutSenderStore senderStore,
            ProbeAssignmentStore assignmentStore)
        {
            EquivalenceProbeFacade.SetReturnValues(
                new ProbeDisplayInfoProvider(),
                senderStore,
                assigner,
                assignmentStore);
        }

        private static FieldInfo GetBackingField(string fieldName)
        {
            var field = typeof(RuntimeDisplaySelector).GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assume.That(field, Is.Not.Null,
                $"RuntimeDisplaySelector.{fieldName} ([SerializeField] private) フィールドが見つかること。");
            return field;
        }

        private static void WriteSenderNamingPolicyBackingField(RuntimeDisplaySelector facade, SenderNamingPolicy value)
        {
            // SerializedObject.Update + ApplyModifiedProperties で対象 [SerializeField] フィールドを直接更新する経路と
            // 等価な「public setter バイパス」を実現するため、リフレクションで private バックストアフィールドへ書き込む。
            GetBackingField("_senderNamingPolicy").SetValue(facade, value);
        }

        private static void WriteAssignmentFilePathBackingField(RuntimeDisplaySelector facade, string value)
        {
            GetBackingField("_assignmentFilePath").SetValue(facade, value);
        }

        // ===================== Inline probes (PlayMode-internal mocks) =====================

        private sealed class ProbeDisplayInfoProvider : IDisplayInfoProvider
        {
            public IReadOnlyList<DisplayInfo> GetDisplays()
                => new ReadOnlyCollection<DisplayInfo>(Array.Empty<DisplayInfo>());
        }

        /// <summary>
        /// <see cref="ISpoutSenderStore"/> の最小実装 + Facade SenderNamingPolicy setter の
        /// 下位層伝播フック (<c>UpdateNamingPolicy</c>) を観測するための public メソッドを公開する
        /// (Facade が <c>TryInvokeUpdateNamingPolicy</c> リフレクション経由で呼び出す経路と整合)。
        /// </summary>
        private sealed class ProbeSpoutSenderStore : ISpoutSenderStore
        {
            public List<SenderNamingPolicy> UpdateNamingPolicyCalls { get; } = new List<SenderNamingPolicy>();

            public void AssignCamera(int displayIndex, string senderName, Camera camera) { }
            public void AssignRenderTexture(int displayIndex, string senderName, RenderTexture texture) { }
            public void Release(int displayIndex) { }
            public void ReleaseAll() { }
            public bool Contains(int displayIndex) => false;

            public void UpdateNamingPolicy(SenderNamingPolicy policy)
            {
                UpdateNamingPolicyCalls.Add(policy);
            }
        }

        private sealed class ProbeDisplayAssigner : IDisplayAssigner
        {
            public List<SenderNamingPolicy> UpdateNamingPolicyCalls { get; } = new List<SenderNamingPolicy>();

            public void AssignCamera(Camera camera, int displayIndex, Rect? viewportRect = null) { }
            public void AssignRenderTexture(RenderTexture texture, int displayIndex) { }
            public void Unassign(int displayIndex) { }

            public IReadOnlyList<AssignmentRecord> GetCurrentAssignments()
                => new ReadOnlyCollection<AssignmentRecord>(Array.Empty<AssignmentRecord>());

            public void UpdateNamingPolicy(SenderNamingPolicy policy)
            {
                UpdateNamingPolicyCalls.Add(policy);
            }
        }

        /// <summary>
        /// <see cref="IAssignmentStore"/> の最小実装。Facade はリフレクションで具象固有の
        /// <c>bool Save(IReadOnlyList&lt;AssignmentRecord&gt;, string)</c> および
        /// <c>RestoreResult Restore(string)</c> を解決して呼び出すため、本プローブは
        /// <c>JsonAssignmentStore</c> と同シグネチャの public メソッドを公開する。
        /// </summary>
        private sealed class ProbeAssignmentStore : IAssignmentStore
        {
            public struct SaveCall
            {
                public IReadOnlyList<AssignmentRecord> Records;
                public string Path;
            }

            public List<SaveCall> SaveCalls { get; } = new List<SaveCall>();
            public List<string> RestoreCalls { get; } = new List<string>();

            public bool SaveReturnValue { get; set; } = true;
            public RestoreResult RestoreResultToReturn { get; set; } = new RestoreResult(0, 0, true);

            public bool Save(IReadOnlyList<AssignmentRecord> records, string path = null)
            {
                SaveCalls.Add(new SaveCall { Records = records, Path = path });
                return SaveReturnValue;
            }

            void IAssignmentStore.Save(IReadOnlyList<AssignmentRecord> records, string path)
                => Save(records, path);

            public IReadOnlyList<AssignmentRecord> Load(string path = null)
                => new ReadOnlyCollection<AssignmentRecord>(Array.Empty<AssignmentRecord>());

            public RestoreResult Restore(string path = null)
            {
                RestoreCalls.Add(path);
                return RestoreResultToReturn;
            }
        }

        /// <summary>
        /// 4 ファクトリを override し、本テスト専用のインラインプローブを返す Facade 継承クラス。
        /// <see cref="CreateSenderStore"/> 呼び出し時点での <c>_senderNamingPolicy</c> 値を
        /// <see cref="LastObservedSenderNamingPolicyAtCreate"/> に捕捉する (Awake 前の直接編集経路観測用)。
        /// </summary>
        private sealed class EquivalenceProbeFacade : RuntimeDisplaySelector
        {
            private static IDisplayInfoProvider _pendingInfoProvider;
            private static ISpoutSenderStore _pendingSenderStore;
            private static IDisplayAssigner _pendingAssigner;
            private static IAssignmentStore _pendingAssignmentStore;

            public static SenderNamingPolicy LastObservedSenderNamingPolicyAtCreate;

            public static void SetReturnValues(
                IDisplayInfoProvider infoProvider,
                ISpoutSenderStore senderStore,
                IDisplayAssigner assigner,
                IAssignmentStore assignmentStore)
            {
                _pendingInfoProvider = infoProvider;
                _pendingSenderStore = senderStore;
                _pendingAssigner = assigner;
                _pendingAssignmentStore = assignmentStore;
            }

            public static void ClearPendingConfig()
            {
                _pendingInfoProvider = null;
                _pendingSenderStore = null;
                _pendingAssigner = null;
                _pendingAssignmentStore = null;
                LastObservedSenderNamingPolicyAtCreate = null;
            }

            protected override IDisplayInfoProvider CreateDisplayInfoProvider() => _pendingInfoProvider;

            protected override ISpoutSenderStore CreateSenderStore()
            {
                // 「Inspector 直接編集 Awake 前のみ有効」観測用: ファクトリ呼び出し時点の SenderNamingPolicy
                // (= _senderNamingPolicy バックストアフィールド) を捕捉する。production CreateSenderStore は
                // _senderNamingPolicy ?? SenderNamingPolicy.Default を KlakSpoutSenderStore に渡す
                // (RuntimeDisplaySelector.cs L1210)。本 override は同等のフィールド読出を行う。
                LastObservedSenderNamingPolicyAtCreate = SenderNamingPolicy;
                return _pendingSenderStore;
            }

            protected override IDisplayAssigner CreateAssigner(IDisplayInfoProvider info, ISpoutSenderStore store)
                => _pendingAssigner;

            protected override IAssignmentStore CreateAssignmentStore(IDisplayAssigner assigner, IDisplayInfoProvider info)
                => _pendingAssignmentStore;
        }
    }
}
