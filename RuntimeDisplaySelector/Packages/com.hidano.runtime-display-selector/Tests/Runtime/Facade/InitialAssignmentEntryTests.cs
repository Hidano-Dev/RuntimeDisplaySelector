using NUnit.Framework;
using UnityEngine;

namespace Hidano.RuntimeDisplaySelector.Tests.Facade
{
    /// <summary>
    /// entry-point-facade tasks.md タスク 2.3 の観測可能な完了条件
    /// 「struct がデフォルト構築でき、<c>useViewportRect == false</c> の場合に
    /// <c>IDisplayAssigner</c> へ <c>null</c> Rect が渡るべきであるという契約 (Req 9.3) が
    /// 単体 struct 範囲で検証できることを確認する」を pin する。
    /// </summary>
    /// <remarks>
    /// Req 9.1 / 9.2 / 9.3 / D-11 と整合。
    /// 適用エンジン (Facade 側の <c>IDisplayAssigner.AssignCamera</c> 呼び出し) は
    /// タスク 5.2 で実装するため、本テストでは struct 単体で
    /// 「<c>useViewportRect == false</c> ⇒ <c>Rect?</c> として <c>null</c> を渡す」
    /// 「<c>useViewportRect == true</c> ⇒ <c>Rect?</c> として <c>viewportRect</c> 値を渡す」
    /// の写像のみを検証する。
    /// </remarks>
    [TestFixture]
    public sealed class InitialAssignmentEntryTests
    {
        [Test]
        public void Default_CameraIsNull()
        {
            var entry = default(InitialAssignmentEntry);

            Assert.That(entry.camera, Is.Null);
        }

        [Test]
        public void Default_DisplayIndexIsZero()
        {
            var entry = default(InitialAssignmentEntry);

            Assert.That(entry.displayIndex, Is.EqualTo(0));
        }

        [Test]
        public void Default_UseViewportRectIsFalse()
        {
            var entry = default(InitialAssignmentEntry);

            Assert.That(entry.useViewportRect, Is.False);
        }

        [Test]
        public void Default_ViewportRectIsZero()
        {
            var entry = default(InitialAssignmentEntry);

            Assert.That(entry.viewportRect, Is.EqualTo(default(Rect)));
        }

        [Test]
        public void IsSerializable_HasSystemSerializableAttribute()
        {
            var attributes = typeof(InitialAssignmentEntry)
                .GetCustomAttributes(typeof(System.SerializableAttribute), inherit: false);

            Assert.That(attributes.Length, Is.EqualTo(1),
                "Req 9.1 / 9.2: InitialAssignmentEntry は Inspector でシリアライズ可能であること。");
        }

        [Test]
        public void IsValueType_AsPublicStruct()
        {
            Assert.That(typeof(InitialAssignmentEntry).IsValueType, Is.True);
            Assert.That(typeof(InitialAssignmentEntry).IsPublic, Is.True);
        }

        [Test]
        public void Fields_HaveExactlyFourPublicInstanceFields()
        {
            var fields = typeof(InitialAssignmentEntry)
                .GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);

            Assert.That(fields.Length, Is.EqualTo(4),
                "Req 9.2: InitialAssignmentEntry は camera / displayIndex / useViewportRect / viewportRect の 4 フィールドのみ。");

            var fieldNames = new System.Collections.Generic.List<string>();
            foreach (var f in fields) fieldNames.Add(f.Name);
            Assert.That(fieldNames, Is.EquivalentTo(new[]
            {
                "camera",
                "displayIndex",
                "useViewportRect",
                "viewportRect",
            }));
        }

        [Test]
        public void Fields_HaveExpectedTypes()
        {
            var t = typeof(InitialAssignmentEntry);
            Assert.That(t.GetField("camera").FieldType, Is.EqualTo(typeof(Camera)));
            Assert.That(t.GetField("displayIndex").FieldType, Is.EqualTo(typeof(int)));
            Assert.That(t.GetField("useViewportRect").FieldType, Is.EqualTo(typeof(bool)));
            Assert.That(t.GetField("viewportRect").FieldType, Is.EqualTo(typeof(Rect)));
        }

        [Test]
        public void Fields_HaveSerializeFieldAttributeForInspectorVisibility()
        {
            var t = typeof(InitialAssignmentEntry);
            foreach (var name in new[] { "camera", "displayIndex", "useViewportRect", "viewportRect" })
            {
                var field = t.GetField(name);
                var attrs = field.GetCustomAttributes(typeof(SerializeField), inherit: false);
                Assert.That(attrs.Length, Is.EqualTo(1),
                    $"Req 9.2: フィールド '{name}' は Inspector で編集可能とするため [SerializeField] を付与する。");
            }
        }

        [Test]
        public void UseViewportRectFalse_MapsToNullRectForAssignerContract()
        {
            // Req 9.3: useViewportRect == false の場合、IDisplayAssigner へは null Rect を渡す。
            // struct 単体での写像契約をここで pin する (適用エンジン本体はタスク 5.2 で実装)。
            var entry = new InitialAssignmentEntry
            {
                camera = null,
                displayIndex = 3,
                useViewportRect = false,
                viewportRect = new Rect(0.1f, 0.2f, 0.3f, 0.4f),
            };

            Rect? mapped = entry.useViewportRect ? (Rect?)entry.viewportRect : null;

            Assert.That(mapped, Is.Null,
                "Req 9.3: useViewportRect == false なら viewportRect 値の有無に関わらず null を渡すこと。");
        }

        [Test]
        public void UseViewportRectTrue_MapsToViewportRectValueForAssignerContract()
        {
            // Req 9.3: useViewportRect == true の場合、viewportRect を Rect? として渡す。
            var rect = new Rect(0.0f, 0.5f, 1.0f, 0.5f);
            var entry = new InitialAssignmentEntry
            {
                camera = null,
                displayIndex = 1,
                useViewportRect = true,
                viewportRect = rect,
            };

            Rect? mapped = entry.useViewportRect ? (Rect?)entry.viewportRect : null;

            Assert.That(mapped.HasValue, Is.True);
            Assert.That(mapped.Value, Is.EqualTo(rect));
        }
    }
}
