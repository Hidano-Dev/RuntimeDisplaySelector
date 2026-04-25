using System;
using System.Reflection;
using NUnit.Framework;

namespace Hidano.RuntimeDisplaySelector.Assignment.Tests.Exceptions
{
    /// <summary>
    /// タスク 2.2 で導入する <see cref="DestroyedUnityObjectException"/> の仕様検証群。
    /// 型構造 (sealed / public / ArgumentException 派生 / 配置名前空間)、
    /// プロパティ <c>ObjectTypeName</c> の読み取り専用契約、
    /// および <see cref="Exception.Message"/> に対象型名と <c>paramName</c> が
    /// 含まれることを固定する (Req 2.7 / 3.6 / 10.3 / 10.4)。
    /// </summary>
    public sealed class DestroyedUnityObjectExceptionTests
    {
        private static Type Target => typeof(DestroyedUnityObjectException);

        // -----------------------------------------------------------------
        // 型構造 (Req 10.4)
        // -----------------------------------------------------------------

        [Test]
        public void Type_IsPublicSealedClass()
        {
            Assert.That(Target.IsClass, Is.True);
            Assert.That(Target.IsPublic, Is.True);
            Assert.That(Target.IsSealed, Is.True);
        }

        [Test]
        public void Type_DerivesFromArgumentException()
        {
            Assert.That(typeof(ArgumentException).IsAssignableFrom(Target), Is.True,
                "DestroyedUnityObjectException must derive from ArgumentException (D-4 / Req 10.3).");
        }

        [Test]
        public void Type_LivesInRuntimeAssembly_AndExpectedNamespace()
        {
            Assert.That(Target.Namespace, Is.EqualTo("Hidano.RuntimeDisplaySelector"),
                "DestroyedUnityObjectException must live under the Hidano.RuntimeDisplaySelector namespace (Req 10.4).");
            Assert.That(Target.Assembly.GetName().Name, Is.EqualTo("Hidano.RuntimeDisplaySelector"),
                "DestroyedUnityObjectException must reside in the Runtime assembly (Req 10.4).");
        }

        // -----------------------------------------------------------------
        // 公開プロパティ
        // -----------------------------------------------------------------

        [Test]
        public void Property_ObjectTypeName_IsPublicGetterOnlyString()
        {
            var prop = Target.GetProperty(
                "ObjectTypeName",
                BindingFlags.Public | BindingFlags.Instance);

            Assert.That(prop, Is.Not.Null, "ObjectTypeName public getter must be defined.");
            Assert.That(prop.PropertyType, Is.EqualTo(typeof(string)));
            Assert.That(prop.CanRead, Is.True);
            Assert.That(prop.GetSetMethod(nonPublic: false), Is.Null,
                "ObjectTypeName must not expose a public setter (read-only contract).");
        }

        // -----------------------------------------------------------------
        // コンストラクタ + Message / ParamName / ObjectTypeName
        // -----------------------------------------------------------------

        [Test]
        public void Ctor_PreservesObjectTypeName()
        {
            var ex = new DestroyedUnityObjectException("Camera", "camera");

            Assert.That(ex.ObjectTypeName, Is.EqualTo("Camera"));
        }

        [Test]
        public void Ctor_ForwardsParamName_ToBase()
        {
            var ex = new DestroyedUnityObjectException("Camera", "camera");

            Assert.That(ex.ParamName, Is.EqualTo("camera"),
                "Constructor must forward paramName to ArgumentException base.");
        }

        [Test]
        public void Ctor_Message_ContainsObjectTypeName()
        {
            var ex = new DestroyedUnityObjectException("Camera", "camera");

            Assert.That(ex.Message, Does.Contain("Camera"),
                "Message must include the destroyed object's type name (Req 10.3).");
        }

        [Test]
        public void Ctor_Message_ContainsParamName()
        {
            // ArgumentException(message, paramName) が
            // "{message} (Parameter '{paramName}')" を構築するため、
            // 結果として paramName が Message に含まれる。
            var ex = new DestroyedUnityObjectException("Camera", "camera");

            Assert.That(ex.Message, Does.Contain("camera"),
                "Message must surface paramName so logs can localize the bad argument (Req 10.3).");
        }

        [Test]
        public void Ctor_Message_DescribesDestroyedFailure()
        {
            var ex = new DestroyedUnityObjectException("Camera", "camera");

            Assert.That(ex.Message.ToLowerInvariant(), Does.Contain("destroyed"),
                "Message must call out the failing concept ('destroyed') for log readability (Req 10.3).");
        }

        [Test]
        public void Ctor_RenderTexture_ProducesRenderTextureFlavoredMessage()
        {
            var ex = new DestroyedUnityObjectException("RenderTexture", "texture");

            Assert.That(ex.ObjectTypeName, Is.EqualTo("RenderTexture"));
            Assert.That(ex.ParamName, Is.EqualTo("texture"));
            Assert.That(ex.Message, Does.Contain("RenderTexture"));
            Assert.That(ex.Message, Does.Contain("texture"));
        }

        [Test]
        public void Ctor_NullObjectTypeName_FallsBackToUnityEngineObject()
        {
            var ex = new DestroyedUnityObjectException(objectTypeName: null, paramName: "camera");

            Assert.That(ex.ObjectTypeName, Is.Not.Null,
                "ObjectTypeName must never expose null; null input is normalized to a fallback type label.");
            Assert.That(ex.ObjectTypeName, Is.EqualTo("UnityEngine.Object"));
            Assert.That(ex.Message, Does.Contain("UnityEngine.Object"));
            Assert.That(ex.ParamName, Is.EqualTo("camera"));
        }

        [Test]
        public void Ctor_EmptyObjectTypeName_FallsBackToUnityEngineObject()
        {
            var ex = new DestroyedUnityObjectException(objectTypeName: "", paramName: "camera");

            Assert.That(ex.ObjectTypeName, Is.EqualTo("UnityEngine.Object"));
            Assert.That(ex.Message, Does.Contain("UnityEngine.Object"));
        }

        [Test]
        public void Message_FormatExample_MatchesDesignDoc()
        {
            // design.md のメッセージ例:
            //   "Camera is destroyed and cannot be assigned. (Parameter 'camera')"
            // 厳密一致では固定しないが、主要トークンが含まれることを観測する。
            var ex = new DestroyedUnityObjectException("Camera", "camera");

            Assert.That(ex.Message, Does.Contain("Camera"));
            Assert.That(ex.Message, Does.Contain("destroyed"));
            Assert.That(ex.Message, Does.Contain("camera"));
        }
    }
}
