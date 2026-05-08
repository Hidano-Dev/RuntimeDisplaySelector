using System.Reflection;
using NUnit.Framework;

namespace Hidano.RuntimeDisplaySelector.Tests.Facade
{
    /// <summary>
    /// entry-point-facade tasks.md タスク 2.4 の観測可能な完了条件
    /// 「<c>Default</c> プロパティが期待どおりの値を返し、両 struct が <c>readonly</c> 契約を
    /// 満たすことを検証する」のうち <see cref="RestoreOptions"/> 側を pin する。
    /// </summary>
    /// <remarks>
    /// Req 6.5 / 7.3 / 11.5 / D-12 と整合。<c>ApplyInitialOnDefaultState</c> の既定値は
    /// <c>true</c> (Req 11.2 / 11.4 と整合)。
    /// </remarks>
    [TestFixture]
    public sealed class RestoreOptionsTests
    {
        [Test]
        public void Default_FilePathIsNull()
        {
            var options = RestoreOptions.Default;

            Assert.That(options.FilePath, Is.Null,
                "Req 6.5: RestoreOptions.Default.FilePath は null (下位層既定パスを使用)。");
        }

        [Test]
        public void Default_ApplyInitialOnDefaultStateIsTrue()
        {
            var options = RestoreOptions.Default;

            Assert.That(options.ApplyInitialOnDefaultState, Is.True,
                "Req 11.2 / 11.4: RestoreOptions.Default.ApplyInitialOnDefaultState は true (既定挙動)。");
        }

        [Test]
        public void Constructor_WithFilePathAndDefaultFlag_AppliesInitialIsTrue()
        {
            var options = new RestoreOptions("custom/path.json");

            Assert.That(options.FilePath, Is.EqualTo("custom/path.json"));
            Assert.That(options.ApplyInitialOnDefaultState, Is.True,
                "Req 11.2: コンストラクタの applyInitialOnDefaultState 既定値は true。");
        }

        [Test]
        public void Constructor_WithExplicitFalse_PreservesFlag()
        {
            var options = new RestoreOptions("custom/path.json", applyInitialOnDefaultState: false);

            Assert.That(options.FilePath, Is.EqualTo("custom/path.json"));
            Assert.That(options.ApplyInitialOnDefaultState, Is.False);
        }

        [Test]
        public void Constructor_WithNullFilePath_PreservesNull()
        {
            var options = new RestoreOptions(null);

            Assert.That(options.FilePath, Is.Null);
        }

        [Test]
        public void Constructor_WithEmptyFilePath_PreservesEmpty()
        {
            var options = new RestoreOptions(string.Empty);

            Assert.That(options.FilePath, Is.EqualTo(string.Empty),
                "Req 6.5: 空文字列も下位層既定パスへフォールバックされる契約。値はそのまま保持。");
        }

        [Test]
        public void IsValueType_AsPublicStruct()
        {
            Assert.That(typeof(RestoreOptions).IsValueType, Is.True);
            Assert.That(typeof(RestoreOptions).IsPublic, Is.True);
        }

        [Test]
        public void Type_IsReadonlyStruct()
        {
            var attr = typeof(RestoreOptions)
                .GetCustomAttributes(inherit: false);

            var hasReadOnly = false;
            foreach (var a in attr)
            {
                if (a.GetType().FullName == "System.Runtime.CompilerServices.IsReadOnlyAttribute")
                {
                    hasReadOnly = true;
                    break;
                }
            }

            Assert.That(hasReadOnly, Is.True,
                "design.md: RestoreOptions は readonly struct として宣言する (構築後不変)。");
        }

        [Test]
        public void Properties_AreReadOnly_NoPublicSetters()
        {
            var props = typeof(RestoreOptions)
                .GetProperties(BindingFlags.Public | BindingFlags.Instance);

            foreach (var p in props)
            {
                Assert.That(p.GetSetMethod(nonPublic: false), Is.Null,
                    $"プロパティ '{p.Name}' は public setter を持たないこと (readonly 契約)。");
            }
        }

        [Test]
        public void DefaultStruct_FieldsAreNullAndFalse()
        {
            // default(RestoreOptions) は FilePath == null、ApplyInitialOnDefaultState == false
            // (bool の既定が false)。Default プロパティ (= ApplyInitialOnDefaultState=true) と
            // 区別される。Req 11.5 のため、Default プロパティ経由で構築するのが慣用形。
            var options = default(RestoreOptions);

            Assert.That(options.FilePath, Is.Null);
            Assert.That(options.ApplyInitialOnDefaultState, Is.False,
                "default(RestoreOptions) は bool 既定値で false。Default プロパティとは区別される。");
        }
    }
}
