using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Hidano.RuntimeDisplaySelector.Tests.Facade.Mocks;

namespace Hidano.RuntimeDisplaySelector.Tests.Facade
{
    /// <summary>
    /// entry-point-facade tasks.md タスク 4.4
    /// 「下位層アクセサ (DisplayInfoProvider / SenderStore / Assigner / AssignmentStore) の公開」の
    /// 観測可能な完了条件 (XML doc と unit テストで null 返却挙動を確認 / 具象型名を戻り値型や他プロパティに
    /// 露出しない) を pin する。
    /// </summary>
    /// <remarks>
    /// Req 15.1 / 15.2 / 15.3 / 15.4 / 15.5 / 15.6 / 15.7 と整合。Awake 完了後に 4 アクセサがモック具象を
    /// 返すこと自体は <see cref="RuntimeDisplaySelectorFactoryTests"/> で検証済み (タスク 4.1〜4.2 段階)。
    /// 本テストはタスク 4.4 が pin する以下の追加観点を担う:
    /// <list type="bullet">
    /// <item><description>Awake 未実行時 / 多重配置で破棄された Facade では 4 アクセサがすべて <c>null</c> を返す (Req 15.6)。</description></item>
    /// <item><description>4 アクセサの戻り値型は抽象型のみで、具象型 (<c>Win32DisplayInfoProvider</c> /
    /// <c>KlakSpoutSenderStore</c> / <c>DisplayAssigner</c> / <c>JsonAssignmentStore</c>) を露出しない (Req 15.5)。</description></item>
    /// <item><description><see cref="RuntimeDisplaySelector"/> の他公開プロパティ / メソッドのシグネチャにも
    /// 具象型は露出しない (Req 15.5 / 16.1〜16.4)。</description></item>
    /// </list>
    /// </remarks>
    [TestFixture]
    public sealed class RuntimeDisplaySelectorAccessorTests
    {
        private GameObject _go;
        private GameObject _go2;

        [SetUp]
        public void SetUp()
        {
            ResetCurrentForSafety();
        }

        [TearDown]
        public void TearDown()
        {
            if (_go != null)
            {
                UnityEngine.Object.DestroyImmediate(_go);
                _go = null;
            }
            if (_go2 != null)
            {
                UnityEngine.Object.DestroyImmediate(_go2);
                _go2 = null;
            }
            ResetCurrentForSafety();
        }

        // RuntimeDisplaySelector.Current は private setter のため、テスト間の汚染を避けるためリフレクションで強制リセット。
        private static void ResetCurrentForSafety()
        {
            var prop = typeof(RuntimeDisplaySelector).GetProperty(
                "Current",
                BindingFlags.Public | BindingFlags.Static);
            prop?.GetSetMethod(nonPublic: true)?.Invoke(null, new object[] { null });
        }

        [Test]
        public void Accessors_BeforeAwake_ReturnNull()
        {
            // Req 15.6: Awake 未実行の Facade では 4 アクセサがすべて null を返す。
            // (AddComponent 直後で Awake が EditMode において未発火な状態を観測する目的)
            _go = new GameObject(nameof(Accessors_BeforeAwake_ReturnNull));
            _go.SetActive(false);
            var facade = _go.AddComponent<RuntimeDisplaySelector>();

            // SetActive(false) かつ AddComponent しただけのオブジェクトでは Awake は発火しないため、
            // 4 アクセサはすべて null を返すことを観測する (Req 15.6 の null 返却契約)。
            Assert.That(facade.DisplayInfoProvider, Is.Null,
                "Req 15.6: Awake 未実行の Facade では DisplayInfoProvider が null を返すこと。");
            Assert.That(facade.SenderStore, Is.Null,
                "Req 15.6: Awake 未実行の Facade では SenderStore が null を返すこと。");
            Assert.That(facade.Assigner, Is.Null,
                "Req 15.6: Awake 未実行の Facade では Assigner が null を返すこと。");
            Assert.That(facade.AssignmentStore, Is.Null,
                "Req 15.6: Awake 未実行の Facade では AssignmentStore が null を返すこと。");
        }

        [Test]
        public void Accessors_OnDiscardedDuplicateFacade_ReturnNull()
        {
            // Req 15.6 / 5.5 / 12.7: 多重配置検知で破棄/例外側になった Facade では下位層構築が
            // 一切行われないため、4 アクセサはすべて null を返す。
            // EditMode では UnityEngine.Object.Destroy(gameObject) が許容されない (DestroyImmediate のみ可) ため、
            // 本テストでは DuplicateInstanceBehavior.ThrowException 側の経路で同等の検証を行う。
            // ThrowException 経路でも IsDiscardedAsDuplicate は true となり、4 ファクトリは呼ばれずに
            // アクセサが null のままとなる契約は同一 (Req 5.4 / 5.5)。

            // 1. 既存 (生存側) Facade を Awake させて Current にセット。
            AccessorTestableFacade.SetPendingConfig(
                new MockDisplayInfoProvider(),
                new MockSpoutSenderStore(),
                new MockDisplayAssigner(),
                new MockAssignmentStore());

            _go = new GameObject("ExistingFacade");
            var existing = _go.AddComponent<AccessorTestableFacade>();
            InvokeAwakeIfNeeded(existing);
            Assume.That(RuntimeDisplaySelector.Current, Is.SameAs(existing),
                "前提: 既存 Facade が Current にセットされていること。");
            Assume.That(existing.DisplayInfoProvider, Is.Not.Null,
                "前提: 既存 Facade の Awake が成功し、アクセサが非 null となっていること。");

            // 2. DuplicateBehavior == ThrowException の状態で新規 Facade を Awake させる。
            //    新側は IsDiscardedAsDuplicate == true がセットされ、続いて InvalidOperationException が投げられる。
            //    ファクトリは一切呼ばれない (Req 5.4 / 5.5)。
            AccessorTestableFacade.SetPendingConfig(
                new MockDisplayInfoProvider(),
                new MockSpoutSenderStore(),
                new MockDisplayAssigner(),
                new MockAssignmentStore());

            _go2 = new GameObject("NewDuplicateFacade");
            _go2.SetActive(false); // Awake 自動発火を抑止し、本テストで明示的に呼ぶ。
            var duplicate = _go2.AddComponent<AccessorTestableFacade>();
            duplicate.DuplicateBehavior = DuplicateInstanceBehavior.ThrowException;

            // Awake をリフレクション経由で呼ぶと InvalidOperationException は TargetInvocationException で
            // ラップされて伝播する (Req 5.4)。
            var ex = Assert.Throws<TargetInvocationException>(() => InvokeAwakeForce(duplicate));
            Assert.That(ex.InnerException, Is.TypeOf<InvalidOperationException>(),
                "Req 5.4: ThrowException 選択時は新側 Awake から InvalidOperationException を伝播させること。");

            // Req 5.5 / 12.7: 破棄/例外側は下位層構築を一切行わないため、4 アクセサは null。
            Assert.That(duplicate.DisplayInfoProvider, Is.Null,
                "Req 15.6 / 5.5: 多重配置検知で破棄/例外側 Facade の DisplayInfoProvider は null。");
            Assert.That(duplicate.SenderStore, Is.Null,
                "Req 15.6 / 5.5: 多重配置検知で破棄/例外側 Facade の SenderStore は null。");
            Assert.That(duplicate.Assigner, Is.Null,
                "Req 15.6 / 5.5: 多重配置検知で破棄/例外側 Facade の Assigner は null。");
            Assert.That(duplicate.AssignmentStore, Is.Null,
                "Req 15.6 / 5.5: 多重配置検知で破棄/例外側 Facade の AssignmentStore は null。");

            // 既存 Facade のアクセサは維持され、Current も既存を指したまま (Req 4.3 後段 / 5.3 後段)。
            Assert.That(RuntimeDisplaySelector.Current, Is.SameAs(existing),
                "Req 4.3: 多重配置検知後も Current は既存 Facade を指したままであること。");
            Assert.That(existing.DisplayInfoProvider, Is.Not.Null,
                "Req 15.6: 既存 (生存側) Facade のアクセサは引き続き非 null を返すこと。");
        }

        [Test]
        public void Accessors_ReturnTypes_AreAbstractInterfacesOnly()
        {
            // Req 15.5: 4 アクセサの戻り値型は抽象型のみ。Facade public API のシグネチャに具象型
            // (Win32DisplayInfoProvider / KlakSpoutSenderStore / DisplayAssigner / JsonAssignmentStore) は
            // 一切露出しない (16.1〜16.4 の抽象境界維持と整合)。
            var t = typeof(RuntimeDisplaySelector);
            var expected = new (string Name, Type ExpectedType)[]
            {
                ("DisplayInfoProvider", typeof(IDisplayInfoProvider)),
                ("SenderStore", typeof(ISpoutSenderStore)),
                ("Assigner", typeof(IDisplayAssigner)),
                ("AssignmentStore", typeof(IAssignmentStore)),
            };

            foreach (var (name, expectedType) in expected)
            {
                var prop = t.GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
                Assert.That(prop, Is.Not.Null, $"Req 15: アクセサ '{name}' が public で宣言されていること。");
                Assert.That(prop.PropertyType, Is.EqualTo(expectedType),
                    $"Req 15.5: アクセサ '{name}' の戻り値型は抽象型 '{expectedType.Name}' であること。");
                Assert.That(prop.PropertyType.IsInterface, Is.True,
                    $"Req 15.5: アクセサ '{name}' の戻り値型はインターフェース (抽象型) であること。");
            }
        }

        [Test]
        public void Accessors_AreReadOnly_NoPublicSetter()
        {
            // Req 15.1〜15.4: 4 アクセサは read-only public プロパティ。public setter は持たない。
            var t = typeof(RuntimeDisplaySelector);
            var names = new[] { "DisplayInfoProvider", "SenderStore", "Assigner", "AssignmentStore" };

            foreach (var name in names)
            {
                var prop = t.GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
                Assert.That(prop, Is.Not.Null, $"Req 15: '{name}' が public で宣言されていること。");
                Assert.That(prop.CanRead, Is.True, $"Req 15: '{name}' は getter を持つこと。");

                var setMethod = prop.GetSetMethod(nonPublic: true);
                if (setMethod != null)
                {
                    Assert.That(setMethod.IsPublic, Is.False,
                        $"Req 15: '{name}' は public setter を持たないこと (read-only)。");
                }
            }
        }

        [Test]
        public void RuntimeDisplaySelector_PublicSurface_DoesNotExposeConcreteDownstreamTypes()
        {
            // Req 15.5 / 16.1〜16.4: Facade の public surface (プロパティ・メソッド・フィールド・イベント)
            // のシグネチャに 4 具象型 (Win32DisplayInfoProvider / KlakSpoutSenderStore / DisplayAssigner /
            // JsonAssignmentStore) が一切露出しないこと。具象型参照は 4 ファクトリ既定実装内のみに局在化される
            // (本検証は型名一致による単純チェックであり、戻り値型 / 引数型 / フィールド型を網羅する)。
            var t = typeof(RuntimeDisplaySelector);
            var concreteTypeNames = new[]
            {
                "Win32DisplayInfoProvider",
                "KlakSpoutSenderStore",
                "DisplayAssigner",
                "JsonAssignmentStore",
            };

            // 公開プロパティの戻り値型に具象型が現れないこと。
            foreach (var prop in t.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static))
            {
                AssertTypeNotConcrete(prop.PropertyType, concreteTypeNames,
                    $"Req 15.5 / 16: 公開プロパティ '{prop.Name}' の戻り値型 '{prop.PropertyType.FullName}' に具象型名が含まれないこと。");
            }

            // 公開メソッドの戻り値型 / 引数型に具象型が現れないこと (プロパティアクセサ get_X / set_X は除外)。
            foreach (var method in t.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static))
            {
                if (method.IsSpecialName)
                {
                    continue;
                }
                if (method.DeclaringType != null && method.DeclaringType != t && method.DeclaringType.Namespace != null
                    && (method.DeclaringType.Namespace.StartsWith("UnityEngine") || method.DeclaringType.Namespace.StartsWith("System")))
                {
                    // MonoBehaviour / Object / object から継承された一般メソッドは Facade 設計の対象外。
                    continue;
                }

                AssertTypeNotConcrete(method.ReturnType, concreteTypeNames,
                    $"Req 15.5 / 16: 公開メソッド '{method.Name}' の戻り値型 '{method.ReturnType.FullName}' に具象型名が含まれないこと。");

                foreach (var param in method.GetParameters())
                {
                    AssertTypeNotConcrete(param.ParameterType, concreteTypeNames,
                        $"Req 15.5 / 16: 公開メソッド '{method.Name}' の引数 '{param.Name}' 型 '{param.ParameterType.FullName}' に具象型名が含まれないこと。");
                }
            }

            // 公開フィールドの型に具象型が現れないこと (RuntimeDisplaySelector の Inspector フィールドは
            // private + [SerializeField] のため、public フィールドは想定されないが念のため検査)。
            foreach (var field in t.GetFields(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static))
            {
                AssertTypeNotConcrete(field.FieldType, concreteTypeNames,
                    $"Req 15.5 / 16: 公開フィールド '{field.Name}' の型 '{field.FieldType.FullName}' に具象型名が含まれないこと。");
            }
        }

        private static void AssertTypeNotConcrete(Type type, string[] concreteTypeNames, string message)
        {
            if (type == null)
            {
                return;
            }
            // 配列やジェネリック型を考慮するため、フル名・ジェネリック引数を再帰的に確認する。
            var names = CollectAllTypeNames(type);
            foreach (var concrete in concreteTypeNames)
            {
                Assert.That(names.Any(n => n == concrete), Is.False,
                    $"{message} 検出した型名: [{string.Join(", ", names)}]");
            }
        }

        private static System.Collections.Generic.IEnumerable<string> CollectAllTypeNames(Type type)
        {
            if (type == null)
            {
                yield break;
            }
            yield return type.Name;
            if (type.IsArray)
            {
                foreach (var n in CollectAllTypeNames(type.GetElementType()))
                {
                    yield return n;
                }
            }
            if (type.IsGenericType)
            {
                foreach (var arg in type.GetGenericArguments())
                {
                    foreach (var n in CollectAllTypeNames(arg))
                    {
                        yield return n;
                    }
                }
            }
        }

        private static void InvokeAwakeIfNeeded(RuntimeDisplaySelector facade)
        {
            if (facade.DisplayInfoProvider != null)
            {
                return;
            }
            InvokeAwakeForce(facade);
        }

        private static void InvokeAwakeForce(RuntimeDisplaySelector facade)
        {
            var awake = typeof(RuntimeDisplaySelector).GetMethod(
                "Awake",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assume.That(awake, Is.Not.Null,
                "RuntimeDisplaySelector.Awake (private) が見つからない場合、本テストはセットアップ不能。");
            awake.Invoke(facade, null);
        }

        /// <summary>
        /// EditMode テスト用に <see cref="RuntimeDisplaySelector"/> を継承し、4 ファクトリを override して
        /// 静的フィールド経由で指定したモック具象を返す。<see cref="RuntimeDisplaySelectorFactoryTests"/> の
        /// <c>TestableFacade</c> と同じ意図で本テスト固有のクラスとして用意する (アクセス可視性のため)。
        /// </summary>
        private sealed class AccessorTestableFacade : RuntimeDisplaySelector
        {
            private static IDisplayInfoProvider _pendingInfo;
            private static ISpoutSenderStore _pendingStore;
            private static IDisplayAssigner _pendingAssigner;
            private static IAssignmentStore _pendingPersist;

            public static void SetPendingConfig(
                IDisplayInfoProvider info,
                ISpoutSenderStore store,
                IDisplayAssigner assigner,
                IAssignmentStore persist)
            {
                _pendingInfo = info;
                _pendingStore = store;
                _pendingAssigner = assigner;
                _pendingPersist = persist;
            }

            protected override IDisplayInfoProvider CreateDisplayInfoProvider() => _pendingInfo;

            protected override ISpoutSenderStore CreateSenderStore() => _pendingStore;

            protected override IDisplayAssigner CreateAssigner(IDisplayInfoProvider info, ISpoutSenderStore store) => _pendingAssigner;

            protected override IAssignmentStore CreateAssignmentStore(IDisplayAssigner assigner, IDisplayInfoProvider info) => _pendingPersist;
        }
    }
}
