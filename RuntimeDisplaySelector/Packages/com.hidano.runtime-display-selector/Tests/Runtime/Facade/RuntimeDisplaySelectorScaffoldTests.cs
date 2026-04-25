using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace Hidano.RuntimeDisplaySelector.Tests.Facade
{
    /// <summary>
    /// entry-point-facade tasks.md タスク 3.1 の観測可能な完了条件
    /// 「<c>AddComponent&lt;RuntimeDisplaySelector&gt;()</c> が例外なく通り、
    /// 各プロパティの getter / setter が書き込み値を保持すること」を pin する。
    /// </summary>
    /// <remarks>
    /// Req 1.1 / 1.2 / 1.3 / 7.1 / 10.1〜10.6 と整合。
    /// 本タスクは Red フェーズの雛形であり、Awake / Start / 4 ファクトリ / Dispose チェーン等は
    /// 後続タスク (3.2 以降) で実装される。本テストは class 宣言とフィールド / プロパティ
    /// 6 個の存在のみを検証し、Awake 副作用は前提としない。
    /// </remarks>
    [TestFixture]
    public sealed class RuntimeDisplaySelectorScaffoldTests
    {
        private GameObject _go;

        [TearDown]
        public void TearDown()
        {
            if (_go != null)
            {
                UnityEngine.Object.DestroyImmediate(_go);
                _go = null;
            }
        }

        private RuntimeDisplaySelector NewFacade()
        {
            _go = new GameObject(nameof(RuntimeDisplaySelectorScaffoldTests));
            return _go.AddComponent<RuntimeDisplaySelector>();
        }

        [Test]
        public void AddComponent_OnFreshGameObject_DoesNotThrow()
        {
            // Req 1.1 / 1.3: Runtime アセンブリの MonoBehaviour として AddComponent 可能。
            Assert.DoesNotThrow(() =>
            {
                _go = new GameObject(nameof(AddComponent_OnFreshGameObject_DoesNotThrow));
                _go.AddComponent<RuntimeDisplaySelector>();
            });
        }

        [Test]
        public void Class_InheritsFromMonoBehaviour()
        {
            // Req 1.1.
            Assert.That(typeof(MonoBehaviour).IsAssignableFrom(typeof(RuntimeDisplaySelector)), Is.True);
        }

        [Test]
        public void Class_IsSealed()
        {
            // design.md line 433: public sealed class RuntimeDisplaySelector ...
            Assert.That(typeof(RuntimeDisplaySelector).IsSealed, Is.True);
        }

        [Test]
        public void Class_IsInExpectedNamespace()
        {
            // Req 1.2: Hidano.RuntimeDisplaySelector 名前空間配下。
            Assert.That(typeof(RuntimeDisplaySelector).Namespace, Is.EqualTo("Hidano.RuntimeDisplaySelector"));
        }

        [Test]
        public void InitialAssignments_RoundTripsAssignedList()
        {
            // Req 7.1: InitialAssignments は public プロパティで読み書き可能。
            var facade = NewFacade();
            var list = new List<InitialAssignmentEntry>
            {
                new InitialAssignmentEntry { displayIndex = 5 },
            };

            facade.InitialAssignments = list;

            Assert.That(facade.InitialAssignments, Is.Not.Null);
            Assert.That(facade.InitialAssignments.Count, Is.EqualTo(1));
            Assert.That(facade.InitialAssignments[0].displayIndex, Is.EqualTo(5));
        }

        [Test]
        public void SenderNamingPolicy_RoundTripsAssignedValue()
        {
            // Req 7.1 / 7.2: SenderNamingPolicy は public プロパティで読み書き可能。
            var facade = NewFacade();
            var policy = SenderNamingPolicy.Default.WithPrefix("CustomPrefix_");

            facade.SenderNamingPolicy = policy;

            Assert.That(facade.SenderNamingPolicy, Is.SameAs(policy));
        }

        [Test]
        public void AssignmentFilePath_RoundTripsAssignedString()
        {
            // Req 7.1 / 7.3: AssignmentFilePath は public プロパティで読み書き可能。
            var facade = NewFacade();

            facade.AssignmentFilePath = "C:/tmp/path.json";

            Assert.That(facade.AssignmentFilePath, Is.EqualTo("C:/tmp/path.json"));
        }

        [Test]
        public void AssignmentFilePath_AcceptsNull()
        {
            // Req 10.3: 空 / null は既定パス使用。setter は null を許容する契約。
            var facade = NewFacade();

            facade.AssignmentFilePath = null;

            Assert.That(facade.AssignmentFilePath, Is.Null);
        }

        [Test]
        public void AutoRestoreTiming_RoundTripsAssignedValue()
        {
            // Req 7.1 / 6.1: AutoRestoreTiming は public プロパティで読み書き可能。
            var facade = NewFacade();

            facade.AutoRestoreTiming = AutoRestoreTiming.AfterAwake;
            Assert.That(facade.AutoRestoreTiming, Is.EqualTo(AutoRestoreTiming.AfterAwake));

            facade.AutoRestoreTiming = AutoRestoreTiming.None;
            Assert.That(facade.AutoRestoreTiming, Is.EqualTo(AutoRestoreTiming.None));
        }

        [Test]
        public void DuplicateBehavior_RoundTripsAssignedValue()
        {
            // Req 7.1 / 5.2: DuplicateBehavior は public プロパティで読み書き可能。
            var facade = NewFacade();

            facade.DuplicateBehavior = DuplicateInstanceBehavior.ThrowException;
            Assert.That(facade.DuplicateBehavior, Is.EqualTo(DuplicateInstanceBehavior.ThrowException));

            facade.DuplicateBehavior = DuplicateInstanceBehavior.DestroyNewInstance;
            Assert.That(facade.DuplicateBehavior, Is.EqualTo(DuplicateInstanceBehavior.DestroyNewInstance));
        }

        [Test]
        public void PersistAcrossScenes_RoundTripsAssignedValue()
        {
            // Req 7.1 / 14.1: PersistAcrossScenes は public プロパティで読み書き可能。
            var facade = NewFacade();

            facade.PersistAcrossScenes = true;
            Assert.That(facade.PersistAcrossScenes, Is.True);

            facade.PersistAcrossScenes = false;
            Assert.That(facade.PersistAcrossScenes, Is.False);
        }

        [Test]
        public void InspectorBackingFields_HaveSerializeFieldAttribute()
        {
            // Req 7.1: 6 個の Inspector フィールドはいずれも [SerializeField] private 宣言。
            var t = typeof(RuntimeDisplaySelector);
            var bindingFlags = BindingFlags.Instance | BindingFlags.NonPublic;
            var fields = t.GetFields(bindingFlags);

            int serializeFieldCount = 0;
            foreach (var f in fields)
            {
                var attrs = f.GetCustomAttributes(typeof(SerializeField), inherit: false);
                if (attrs.Length > 0)
                {
                    serializeFieldCount++;
                }
            }

            Assert.That(serializeFieldCount, Is.GreaterThanOrEqualTo(6),
                "Req 7.1: InitialAssignments / SenderNamingPolicy / AssignmentFilePath / " +
                "AutoRestoreTiming / DuplicateBehavior / PersistAcrossScenes の 6 個は " +
                "[SerializeField] private フィールドで宣言されること。");
        }

        [Test]
        public void PublicProperties_DeclareSixInspectorEquivalents()
        {
            // Req 7.1: 6 個の Inspector 設定項目に対応する public プロパティが宣言されること。
            var t = typeof(RuntimeDisplaySelector);
            var expected = new[]
            {
                "InitialAssignments",
                "SenderNamingPolicy",
                "AssignmentFilePath",
                "AutoRestoreTiming",
                "DuplicateBehavior",
                "PersistAcrossScenes",
            };

            foreach (var name in expected)
            {
                var prop = t.GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
                Assert.That(prop, Is.Not.Null,
                    $"Req 7.1: public プロパティ '{name}' が宣言されること。");
                Assert.That(prop.CanRead, Is.True, $"Req 7.1: '{name}' は getter を持つこと。");
                Assert.That(prop.CanWrite, Is.True, $"Req 7.1: '{name}' は setter を持つこと。");
            }
        }
    }
}
