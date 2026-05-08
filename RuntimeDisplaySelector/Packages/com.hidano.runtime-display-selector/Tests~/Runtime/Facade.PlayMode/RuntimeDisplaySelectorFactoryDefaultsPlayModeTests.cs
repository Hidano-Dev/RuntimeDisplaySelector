using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Hidano.RuntimeDisplaySelector.Tests.Facade
{
    /// <summary>
    /// entry-point-facade tasks.md タスク 4.2「ファクトリ既定実装と具象参照の局在化」の
    /// 観測可能な完了条件「通常 Prefab 配置で 4 下位層インスタンスが実体化し、アクセサ (Req 15) が
    /// 抽象型を返すこと」を PlayMode で pin する。
    /// </summary>
    /// <remarks>
    /// <para>
    /// Req 3.1〜3.4 / 3.5 / 3.8 / 13.2 / 16.1〜16.4 / 15.1〜15.4 / 15.6 と整合。
    /// 本テストでは <see cref="RuntimeDisplaySelector"/> を継承せず、Facade 自身の既定ファクトリ
    /// 実装が <c>display-info-provider</c> / <c>spout-sender-integration</c> /
    /// <c>display-assignment</c> / <c>assignment-persistence</c> 各 spec の具象を <c>new</c> する
    /// ことを実体化された具象インスタンスの型で検証する。
    /// </para>
    /// <para>
    /// MonoBehaviour ライフサイクル (<c>Awake</c>) を経由する必要があるため EditMode ではなく
    /// PlayMode で観測する。AddComponent 直後の 1 フレームで Awake が同期発火するが、副作用安定化の
    /// ため <c>yield return null</c> を 1 回挟む。
    /// </para>
    /// </remarks>
    [TestFixture]
    public sealed class RuntimeDisplaySelectorFactoryDefaultsPlayModeTests
    {
        [SetUp]
        public void SetUp()
        {
            EnsureCurrentIsNull();
        }

        [TearDown]
        public void TearDown()
        {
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

        [UnityTest]
        public IEnumerator DefaultFactories_AfterAwake_PopulateAllFourAccessorsWithConcretes()
        {
            // Req 3.1〜3.4 / 3.5: 既定ファクトリは Awake で 4 下位層具象を順序通りに構築する。
            // Req 15.1〜15.4 / 15.6: 4 アクセサは抽象型として具象を返す。
            Assume.That(RuntimeDisplaySelector.Current, Is.Null);

            var go = new GameObject(nameof(DefaultFactories_AfterAwake_PopulateAllFourAccessorsWithConcretes));
            var facade = go.AddComponent<RuntimeDisplaySelector>();

            // Awake は AddComponent 内で同期発火するが副作用安定化のため 1 フレーム待つ。
            yield return null;

            // Req 3.1 / 16.1: CreateDisplayInfoProvider 既定実装は Win32DisplayInfoProvider を new する。
            Assert.That(facade.DisplayInfoProvider, Is.Not.Null,
                "Req 3.1: 既定実装で IDisplayInfoProvider 具象が構築されていること。");
            Assert.That(facade.DisplayInfoProvider,
                Is.InstanceOf<Hidano.RuntimeDisplaySelector.Platform.Windows.Win32DisplayInfoProvider>(),
                "Req 3.1 / 16.1: 既定実装は display-info-provider spec の具象 Win32DisplayInfoProvider を返す。");

            // Req 3.2 / 16.2: CreateSenderStore 既定実装は KlakSpoutSenderStore を new する。
            Assert.That(facade.SenderStore, Is.Not.Null,
                "Req 3.2: 既定実装で ISpoutSenderStore 具象が構築されていること。");
            Assert.That(facade.SenderStore, Is.InstanceOf<KlakSpoutSenderStore>(),
                "Req 3.2 / 16.2: 既定実装は spout-sender-integration spec の具象 KlakSpoutSenderStore を返す。");

            // Req 3.3 / 16.3: CreateAssigner 既定実装は DisplayAssigner を new する。
            Assert.That(facade.Assigner, Is.Not.Null,
                "Req 3.3: 既定実装で IDisplayAssigner 具象が構築されていること。");
            Assert.That(facade.Assigner, Is.InstanceOf<DisplayAssigner>(),
                "Req 3.3 / 16.3: 既定実装は display-assignment spec の具象 DisplayAssigner を返す。");

            // Req 3.4 / 16.4: CreateAssignmentStore 既定実装は JsonAssignmentStore を new する。
            Assert.That(facade.AssignmentStore, Is.Not.Null,
                "Req 3.4: 既定実装で IAssignmentStore 具象が構築されていること。");
            Assert.That(facade.AssignmentStore, Is.InstanceOf<JsonAssignmentStore>(),
                "Req 3.4 / 16.4: 既定実装は assignment-persistence spec の具象 JsonAssignmentStore を返す。");

            // 後始末
            UnityEngine.Object.DestroyImmediate(go);
        }

        [UnityTest]
        public IEnumerator AccessorReturnTypes_AreAbstract_NotConcrete()
        {
            // Req 13.2 / 15.6 / 16.1〜16.4: 4 アクセサ public プロパティの戻り値型は抽象 (具象を露出しない)。
            // 具象型名 (Win32DisplayInfoProvider 等) は本 Facade public API には一切現れない。
            yield return null;

            var t = typeof(RuntimeDisplaySelector);
            var bindingFlags = BindingFlags.Public | BindingFlags.Instance;

            var infoProviderProp = t.GetProperty("DisplayInfoProvider", bindingFlags);
            Assert.That(infoProviderProp, Is.Not.Null);
            Assert.That(infoProviderProp.PropertyType, Is.EqualTo(typeof(IDisplayInfoProvider)),
                "Req 15.6 / 16.1: DisplayInfoProvider プロパティの戻り値型は抽象 IDisplayInfoProvider。");

            var senderStoreProp = t.GetProperty("SenderStore", bindingFlags);
            Assert.That(senderStoreProp, Is.Not.Null);
            Assert.That(senderStoreProp.PropertyType, Is.EqualTo(typeof(ISpoutSenderStore)),
                "Req 15.6 / 16.2: SenderStore プロパティの戻り値型は抽象 ISpoutSenderStore。");

            var assignerProp = t.GetProperty("Assigner", bindingFlags);
            Assert.That(assignerProp, Is.Not.Null);
            Assert.That(assignerProp.PropertyType, Is.EqualTo(typeof(IDisplayAssigner)),
                "Req 15.6 / 16.3: Assigner プロパティの戻り値型は抽象 IDisplayAssigner。");

            var assignmentStoreProp = t.GetProperty("AssignmentStore", bindingFlags);
            Assert.That(assignmentStoreProp, Is.Not.Null);
            Assert.That(assignmentStoreProp.PropertyType, Is.EqualTo(typeof(IAssignmentStore)),
                "Req 15.6 / 16.4: AssignmentStore プロパティの戻り値型は抽象 IAssignmentStore。");
        }

        [UnityTest]
        public IEnumerator FactoryReturnTypes_AreAbstract_NotConcrete()
        {
            // Req 3.1〜3.4 / 16.1〜16.4: 4 ファクトリメソッドの戻り値型・引数型は抽象であり、
            // 具象型はメソッド本体内のみで参照される。
            yield return null;

            var t = typeof(RuntimeDisplaySelector);
            var bindingFlags = BindingFlags.Instance | BindingFlags.NonPublic;

            var createInfo = t.GetMethod("CreateDisplayInfoProvider", bindingFlags);
            Assert.That(createInfo.ReturnType, Is.EqualTo(typeof(IDisplayInfoProvider)),
                "Req 3.1 / 16.1: CreateDisplayInfoProvider の戻り値型は抽象。");

            var createStore = t.GetMethod("CreateSenderStore", bindingFlags);
            Assert.That(createStore.ReturnType, Is.EqualTo(typeof(ISpoutSenderStore)),
                "Req 3.2 / 16.2: CreateSenderStore の戻り値型は抽象。");

            var createAssigner = t.GetMethod("CreateAssigner", bindingFlags);
            Assert.That(createAssigner.ReturnType, Is.EqualTo(typeof(IDisplayAssigner)),
                "Req 3.3 / 16.3: CreateAssigner の戻り値型は抽象。");
            var assignerParams = createAssigner.GetParameters();
            Assert.That(assignerParams[0].ParameterType, Is.EqualTo(typeof(IDisplayInfoProvider)),
                "Req 3.3: CreateAssigner 第 1 引数は抽象 IDisplayInfoProvider。");
            Assert.That(assignerParams[1].ParameterType, Is.EqualTo(typeof(ISpoutSenderStore)),
                "Req 3.3: CreateAssigner 第 2 引数は抽象 ISpoutSenderStore。");

            var createPersist = t.GetMethod("CreateAssignmentStore", bindingFlags);
            Assert.That(createPersist.ReturnType, Is.EqualTo(typeof(IAssignmentStore)),
                "Req 3.4 / 16.4: CreateAssignmentStore の戻り値型は抽象。");
            var persistParams = createPersist.GetParameters();
            Assert.That(persistParams[0].ParameterType, Is.EqualTo(typeof(IDisplayAssigner)),
                "Req 3.4: CreateAssignmentStore 第 1 引数は抽象 IDisplayAssigner。");
            Assert.That(persistParams[1].ParameterType, Is.EqualTo(typeof(IDisplayInfoProvider)),
                "Req 3.4: CreateAssignmentStore 第 2 引数は抽象 IDisplayInfoProvider。");
        }

        [UnityTest]
        public IEnumerator DefaultSenderStore_UsesSenderNamingPolicyDefault_WhenInspectorPolicyIsNull()
        {
            // Req 3.2 / 10.2: SenderNamingPolicy 未設定 (Inspector 既定 null) のとき、
            // 既定実装は SenderNamingPolicy.Default を使用する (package-foundation Req 8.2 と整合)。
            // 直接観測は内部実装に依存するためここでは「Awake が成功し SenderStore が非 null となる」
            // ことのみを確認する。Policy 反映の具象観測はタスク 6.3 で別途扱う。
            Assume.That(RuntimeDisplaySelector.Current, Is.Null);

            var go = new GameObject(nameof(DefaultSenderStore_UsesSenderNamingPolicyDefault_WhenInspectorPolicyIsNull));
            var facade = go.AddComponent<RuntimeDisplaySelector>();
            yield return null;

            Assume.That(facade.SenderNamingPolicy, Is.Null,
                "Inspector 既定 (未設定) では SenderNamingPolicy は null。");
            Assert.That(facade.SenderStore, Is.Not.Null,
                "Req 3.2: SenderNamingPolicy null でも既定実装は KlakSpoutSenderStore を構築する。");
            Assert.That(facade.SenderStore, Is.InstanceOf<KlakSpoutSenderStore>());

            UnityEngine.Object.DestroyImmediate(go);
        }
    }
}
