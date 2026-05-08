using System;
using System.Globalization;
using System.Threading;
using NUnit.Framework;

namespace Hidano.RuntimeDisplaySelector.Tests.Models
{
    public sealed class SenderNamingPolicyTests
    {
        [Test]
        public void Default_Resolve_Index0_ReturnsExpectedSenderName()
        {
            var policy = SenderNamingPolicy.Default;

            Assert.AreEqual("RuntimeDisplaySelector_Display_0", policy.Resolve(0));
        }

        [Test]
        public void Default_Resolve_Index5_ReturnsExpectedSenderName()
        {
            var policy = SenderNamingPolicy.Default;

            Assert.AreEqual("RuntimeDisplaySelector_Display_5", policy.Resolve(5));
        }

        [Test]
        public void Default_ExposesDefaultPrefixAndTemplate()
        {
            Assert.AreEqual("RuntimeDisplaySelector_Display_", SenderNamingPolicy.DefaultPrefix);
            Assert.AreEqual("{Prefix}{Index}", SenderNamingPolicy.DefaultTemplate);
            Assert.AreEqual(SenderNamingPolicy.DefaultPrefix, SenderNamingPolicy.Default.Prefix);
            Assert.AreEqual(SenderNamingPolicy.DefaultTemplate, SenderNamingPolicy.Default.Template);
        }

        [Test]
        public void WithPrefix_ReturnsNewInstance_WithOverriddenPrefix()
        {
            var original = SenderNamingPolicy.Default;
            var custom = original.WithPrefix("MyApp_");

            Assert.AreNotSame(original, custom);
            Assert.AreEqual("MyApp_", custom.Prefix);
            Assert.AreEqual(original.Template, custom.Template);
            Assert.AreEqual("MyApp_2", custom.Resolve(2));
            Assert.AreEqual(SenderNamingPolicy.DefaultPrefix, original.Prefix,
                "original must remain unchanged (immutability)");
        }

        [Test]
        public void WithTemplate_ReturnsNewInstance_WithOverriddenTemplate()
        {
            var original = SenderNamingPolicy.Default;
            var custom = original.WithTemplate("{Prefix}cam{Index}");

            Assert.AreNotSame(original, custom);
            Assert.AreEqual("{Prefix}cam{Index}", custom.Template);
            Assert.AreEqual(original.Prefix, custom.Prefix);
            Assert.AreEqual("RuntimeDisplaySelector_Display_cam3", custom.Resolve(3));
            Assert.AreEqual(SenderNamingPolicy.DefaultTemplate, original.Template,
                "original must remain unchanged (immutability)");
        }

        [Test]
        public void Constructor_NullPrefix_ThrowsArgumentException()
        {
            Assert.Throws<ArgumentException>(
                () => new SenderNamingPolicy(null, SenderNamingPolicy.DefaultTemplate));
        }

        [Test]
        public void Constructor_EmptyPrefix_ThrowsArgumentException()
        {
            Assert.Throws<ArgumentException>(
                () => new SenderNamingPolicy(string.Empty, SenderNamingPolicy.DefaultTemplate));
        }

        [Test]
        public void Constructor_NullTemplate_ThrowsArgumentException()
        {
            Assert.Throws<ArgumentException>(
                () => new SenderNamingPolicy(SenderNamingPolicy.DefaultPrefix, null));
        }

        [Test]
        public void Constructor_EmptyTemplate_ThrowsArgumentException()
        {
            Assert.Throws<ArgumentException>(
                () => new SenderNamingPolicy(SenderNamingPolicy.DefaultPrefix, string.Empty));
        }

        [Test]
        public void WithPrefix_NullOrEmpty_ThrowsArgumentException()
        {
            var policy = SenderNamingPolicy.Default;

            Assert.Throws<ArgumentException>(() => policy.WithPrefix(null));
            Assert.Throws<ArgumentException>(() => policy.WithPrefix(string.Empty));
        }

        [Test]
        public void WithTemplate_NullOrEmpty_ThrowsArgumentException()
        {
            var policy = SenderNamingPolicy.Default;

            Assert.Throws<ArgumentException>(() => policy.WithTemplate(null));
            Assert.Throws<ArgumentException>(() => policy.WithTemplate(string.Empty));
        }

        [Test]
        public void Resolve_UsesInvariantCulture_IndependentOfThreadCulture()
        {
            var policy = SenderNamingPolicy.Default;

            var originalCulture = Thread.CurrentThread.CurrentCulture;
            try
            {
                Thread.CurrentThread.CurrentCulture = new CultureInfo("tr-TR");
                Assert.AreEqual("RuntimeDisplaySelector_Display_1234", policy.Resolve(1234));

                Thread.CurrentThread.CurrentCulture = new CultureInfo("de-DE");
                Assert.AreEqual("RuntimeDisplaySelector_Display_1234", policy.Resolve(1234));

                Thread.CurrentThread.CurrentCulture = new CultureInfo("fa-IR");
                Assert.AreEqual("RuntimeDisplaySelector_Display_1234", policy.Resolve(1234));
            }
            finally
            {
                Thread.CurrentThread.CurrentCulture = originalCulture;
            }
        }

        [Test]
        public void Resolve_WithCustomTemplate_SubstitutesPrefixAndIndex()
        {
            var policy = new SenderNamingPolicy("MyApp_", "{Prefix}cam{Index}");

            Assert.AreEqual("MyApp_cam0", policy.Resolve(0));
            Assert.AreEqual("MyApp_cam7", policy.Resolve(7));
        }

        [Test]
        public void Resolve_IsDeterministic_ForSameInputs()
        {
            var policy = SenderNamingPolicy.Default;

            Assert.AreEqual(policy.Resolve(4), policy.Resolve(4));
        }
    }
}
