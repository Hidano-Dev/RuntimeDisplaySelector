using System;
using System.Reflection;
using NUnit.Framework;

namespace Hidano.RuntimeDisplaySelector.SpoutSenderIntegration.Tests
{
    /// <summary>
    /// タスク 2.1 (テスト先行記述) で追加された <see cref="SpoutSenderCreationException"/> の
    /// 仕様検証群。標準 <see cref="Exception"/> コンストラクタ 3 形態
    /// (<c>()</c> / <c>(message)</c> / <c>(message, inner)</c>) が <see cref="Exception.Message"/> /
    /// <see cref="Exception.InnerException"/> を正しく保持することと、公開メンバから
    /// <c>Klak.Spout.*</c> 型が漏出していないことをリフレクションで固定する
    /// (Req 12.4 / 12.5 / 12.6 / 12.7、および Req 2.1)。
    /// </summary>
    /// <remarks>
    /// 期待 API (例外型継承・各コンストラクタ・<see cref="SerializableAttribute"/>) はタスク 2.2 で
    /// 実装される。本ファイル単体で Test Runner を実行した場合は Red になることが
    /// 観測可能な完了状態である。
    /// </remarks>
    public sealed class SpoutSenderCreationExceptionTests
    {
        private static Type Target => typeof(SpoutSenderCreationException);

        // -----------------------------------------------------------------
        // 型の基本構造 (Req 12.4 / 12.7)
        // -----------------------------------------------------------------

        [Test]
        public void Type_IsPublicSealedClass()
        {
            Assert.That(Target.IsClass, Is.True, "SpoutSenderCreationException must be a class.");
            Assert.That(Target.IsPublic, Is.True, "SpoutSenderCreationException must be public.");
            Assert.That(Target.IsSealed, Is.True, "SpoutSenderCreationException must be sealed.");
        }

        [Test]
        public void Type_DerivesFromSystemException()
        {
            Assert.That(typeof(Exception).IsAssignableFrom(Target), Is.True,
                "SpoutSenderCreationException must derive from System.Exception (Req 12.4).");
        }

        [Test]
        public void Type_LivesInRuntimeAssembly_AndExpectedNamespace()
        {
            Assert.That(Target.Namespace, Is.EqualTo("Hidano.RuntimeDisplaySelector"),
                "SpoutSenderCreationException must live directly under the Hidano.RuntimeDisplaySelector namespace.");
            Assert.That(Target.Assembly.GetName().Name, Is.EqualTo("Hidano.RuntimeDisplaySelector"),
                "SpoutSenderCreationException must reside in the Runtime assembly.");
        }

        [Test]
        public void Type_HasSerializableAttribute()
        {
            var attribute = Target.GetCustomAttribute<SerializableAttribute>(inherit: false);
            Assert.That(attribute, Is.Not.Null,
                "SpoutSenderCreationException must be annotated with [System.Serializable] (design.md SpoutSenderCreationException).");
        }

        // -----------------------------------------------------------------
        // 標準 3 コンストラクタ形態 (Req 12.5 / 12.7)
        // -----------------------------------------------------------------

        [Test]
        public void Ctor_Parameterless_CreatesInstance_WithDefaultMessage_AndNullInner()
        {
            var ctor = Target.GetConstructor(
                BindingFlags.Public | BindingFlags.Instance,
                binder: null,
                types: Type.EmptyTypes,
                modifiers: null);
            Assert.That(ctor, Is.Not.Null,
                "Public parameterless constructor must be defined (Req 12.7).");

            var instance = ctor.Invoke(parameters: null) as Exception;

            Assert.That(instance, Is.Not.Null,
                "Parameterless constructor must yield an instance assignable to System.Exception.");
            Assert.That(instance.Message, Is.Not.Null.And.Not.Empty,
                "Default Message must be the runtime-provided default (delegated to System.Exception).");
            Assert.That(instance.InnerException, Is.Null,
                "Parameterless constructor must leave InnerException as null.");
        }

        [Test]
        public void Ctor_WithMessage_PreservesMessage_AndLeavesInnerNull()
        {
            var ctor = Target.GetConstructor(
                BindingFlags.Public | BindingFlags.Instance,
                binder: null,
                types: new[] { typeof(string) },
                modifiers: null);
            Assert.That(ctor, Is.Not.Null,
                "Public (string) constructor must be defined (Req 12.7).");

            const string message = "Failed to create Spout sender for display index 7 (sender name: 'RuntimeDisplaySelector_Display_7').";
            var instance = ctor.Invoke(new object[] { message }) as Exception;

            Assert.That(instance, Is.Not.Null,
                "(string) constructor must yield an instance assignable to System.Exception.");
            Assert.That(instance.Message, Is.EqualTo(message),
                "(string) constructor must preserve Message verbatim (Req 12.5).");
            Assert.That(instance.InnerException, Is.Null,
                "(string) constructor must leave InnerException as null.");
        }

        [Test]
        public void Ctor_WithMessageAndInner_PreservesBoth()
        {
            var ctor = Target.GetConstructor(
                BindingFlags.Public | BindingFlags.Instance,
                binder: null,
                types: new[] { typeof(string), typeof(Exception) },
                modifiers: null);
            Assert.That(ctor, Is.Not.Null,
                "Public (string, Exception) constructor must be defined (Req 12.5 / 12.7).");

            const string message = "Failed to create Spout sender for display index 1.";
            var inner = new InvalidOperationException("simulated KlakSpout failure");
            var instance = ctor.Invoke(new object[] { message, inner }) as Exception;

            Assert.That(instance, Is.Not.Null,
                "(string, Exception) constructor must yield an instance assignable to System.Exception.");
            Assert.That(instance.Message, Is.EqualTo(message),
                "(string, Exception) constructor must preserve Message verbatim (Req 12.5).");
            Assert.That(instance.InnerException, Is.SameAs(inner),
                "(string, Exception) constructor must preserve the same InnerException reference (Req 12.5).");
        }

        [Test]
        public void Ctor_WithMessageAndInner_AcceptsNullInner()
        {
            var ctor = Target.GetConstructor(
                BindingFlags.Public | BindingFlags.Instance,
                binder: null,
                types: new[] { typeof(string), typeof(Exception) },
                modifiers: null);
            Assume.That(ctor, Is.Not.Null,
                "(string, Exception) constructor must exist before this test is meaningful.");

            const string message = "Failure with no inner exception attached.";
            var instance = ctor.Invoke(new object[] { message, null }) as Exception;

            Assert.That(instance, Is.Not.Null);
            Assert.That(instance.Message, Is.EqualTo(message));
            Assert.That(instance.InnerException, Is.Null,
                "Passing null as inner must leave InnerException as null (consistent with System.Exception).");
        }

        // -----------------------------------------------------------------
        // 抽象境界: KlakSpout 型非漏出 (Req 2.1 / 12.6)
        // -----------------------------------------------------------------

        [Test]
        public void PublicMembers_DoNotLeakKlakSpoutTypes()
        {
            const BindingFlags flags =
                BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static |
                BindingFlags.DeclaredOnly;

            foreach (var ctor in Target.GetConstructors(flags))
            {
                foreach (var p in ctor.GetParameters())
                {
                    AssertNotKlakSpout(p.ParameterType, $"ctor parameter '{p.Name}'");
                }
            }

            foreach (var method in Target.GetMethods(flags))
            {
                AssertNotKlakSpout(method.ReturnType, $"method '{method.Name}' return type");
                foreach (var p in method.GetParameters())
                {
                    AssertNotKlakSpout(p.ParameterType, $"method '{method.Name}' parameter '{p.Name}'");
                }
            }

            foreach (var prop in Target.GetProperties(flags))
            {
                AssertNotKlakSpout(prop.PropertyType, $"property '{prop.Name}'");
            }

            foreach (var field in Target.GetFields(flags))
            {
                AssertNotKlakSpout(field.FieldType, $"field '{field.Name}'");
            }

            foreach (var ev in Target.GetEvents(flags))
            {
                AssertNotKlakSpout(ev.EventHandlerType, $"event '{ev.Name}'");
            }
        }

        private static void AssertNotKlakSpout(Type type, string context)
        {
            if (type == null) return;

            var fullName = type.FullName ?? string.Empty;
            var ns = type.Namespace ?? string.Empty;

            Assert.That(ns.StartsWith("Klak"), Is.False,
                $"{context} must not reference Klak.* namespace. Actual: {fullName}");
            Assert.That(fullName.Contains("Klak.Spout"), Is.False,
                $"{context} must not reference Klak.Spout types. Actual: {fullName}");
        }
    }
}
