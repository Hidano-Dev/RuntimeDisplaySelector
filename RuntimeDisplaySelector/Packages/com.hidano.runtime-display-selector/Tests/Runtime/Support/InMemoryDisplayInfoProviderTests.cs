using System;
using System.Collections.Generic;
using System.Reflection;
using Hidano.RuntimeDisplaySelector.Tests.Support;
using NUnit.Framework;

namespace Hidano.RuntimeDisplaySelector.Tests.Support
{
    public sealed class InMemoryDisplayInfoProviderTests
    {
        [Test]
        public void GetDisplays_ReturnsInjectedSequence_InOrder()
        {
            // Req 9.1 / 9.2: コンストラクタで注入された IEnumerable<DisplayInfo> を順序維持で返す。
            var injected = new[]
            {
                new DisplayInfo(0, "Primary", 1920, 1080),
                new DisplayInfo(1, "Secondary", 2560, 1440),
                new DisplayInfo(2, "Tertiary", 3840, 2160),
            };

            var provider = new InMemoryDisplayInfoProvider(injected);
            IReadOnlyList<DisplayInfo> result = provider.GetDisplays();

            Assert.That(result, Is.Not.Null);
            Assert.That(result.Count, Is.EqualTo(3));
            Assert.That(result[0].Index, Is.EqualTo(0));
            Assert.That(result[0].Name, Is.EqualTo("Primary"));
            Assert.That(result[0].Width, Is.EqualTo(1920));
            Assert.That(result[0].Height, Is.EqualTo(1080));
            Assert.That(result[1].Index, Is.EqualTo(1));
            Assert.That(result[1].Name, Is.EqualTo("Secondary"));
            Assert.That(result[2].Index, Is.EqualTo(2));
            Assert.That(result[2].Name, Is.EqualTo("Tertiary"));
        }

        [Test]
        public void GetDisplays_AcrossMultipleCalls_ReturnsSameReadOnlyReference()
        {
            // Req 9.5: 複数回呼び出しても同一の読み取り専用コレクションが返る (不変)。
            var provider = new InMemoryDisplayInfoProvider(new[]
            {
                new DisplayInfo(0, "A", 100, 200),
                new DisplayInfo(1, "B", 300, 400),
            });

            var first = provider.GetDisplays();
            var second = provider.GetDisplays();
            var third = provider.GetDisplays();

            Assert.That(first, Is.Not.Null);
            Assert.That(second, Is.SameAs(first),
                "InMemoryDisplayInfoProvider must return the same read-only reference on every call.");
            Assert.That(third, Is.SameAs(first));
        }

        [Test]
        public void GetDisplays_ReturnsReadOnlyList_RejectingMutationViaIListCast()
        {
            // Req 9.5 / Req 1.4: 戻り値は読み取り専用契約であり、IList<T> キャスト経由での
            // 書き換えは InvalidCastException または NotSupportedException で拒否される。
            var provider = new InMemoryDisplayInfoProvider(new[]
            {
                new DisplayInfo(0, "Only", 1024, 768),
            });

            var result = provider.GetDisplays();

            Assert.That(result.Count, Is.EqualTo(1));

            var caught = Assert.Catch<Exception>(() =>
            {
                var mutable = (IList<DisplayInfo>)result;
                mutable.Add(new DisplayInfo(99, "Injected", 0, 0));
            });

            Assert.That(
                caught,
                Is.InstanceOf<InvalidCastException>().Or.InstanceOf<NotSupportedException>(),
                "InMemoryDisplayInfoProvider.GetDisplays must reject IList<T> mutations.");
        }

        [Test]
        public void Constructor_AcceptsArbitraryIEnumerable_AndDoesNotShareBackingArray()
        {
            // Req 9.5: 注入後に呼び出し元の配列を書き換えても provider の状態は変わらない (防御的コピー)。
            var source = new List<DisplayInfo>
            {
                new DisplayInfo(0, "Original", 1920, 1080),
            };

            var provider = new InMemoryDisplayInfoProvider(source);

            source.Clear();
            source.Add(new DisplayInfo(7, "Mutated", 1, 1));

            var result = provider.GetDisplays();
            Assert.That(result.Count, Is.EqualTo(1));
            Assert.That(result[0].Name, Is.EqualTo("Original"),
                "Mutating the source collection must not affect the provider's snapshot.");
        }

        [Test]
        public void GetDisplays_WithEmptySequence_ReturnsEmptyReadOnlyList()
        {
            var provider = new InMemoryDisplayInfoProvider(Array.Empty<DisplayInfo>());

            var result = provider.GetDisplays();

            Assert.That(result, Is.Not.Null);
            Assert.That(result.Count, Is.EqualTo(0));
        }

        [Test]
        public void Type_ImplementsIDisplayInfoProvider_AndLivesInTestsSupportNamespace()
        {
            // Req 9.1 / 9.3 / D-6: IDisplayInfoProvider を実装し、
            // Tests アセンブリ配下の Tests.Support 名前空間に配置する。
            var type = typeof(InMemoryDisplayInfoProvider);

            Assert.That(typeof(IDisplayInfoProvider).IsAssignableFrom(type), Is.True,
                "InMemoryDisplayInfoProvider must implement IDisplayInfoProvider.");
            Assert.That(type.Namespace, Is.EqualTo("Hidano.RuntimeDisplaySelector.Tests.Support"));
        }

        [Test]
        public void Type_LivesInTestsAssembly_NotInRuntimePublicSurface()
        {
            // Req 9.3 / D-6: Tests アセンブリ (Hidano.RuntimeDisplaySelector.Tests) に配置され、
            // Runtime アセンブリ (Hidano.RuntimeDisplaySelector) の公開 API サーフェスには出現しない。
            var assemblyName = typeof(InMemoryDisplayInfoProvider).Assembly.GetName().Name;
            Assert.That(assemblyName, Is.EqualTo("Hidano.RuntimeDisplaySelector.Tests"),
                "InMemoryDisplayInfoProvider must reside in the Tests assembly only.");

            var runtimeAssembly = typeof(IDisplayInfoProvider).Assembly;
            Assert.That(runtimeAssembly.GetName().Name, Is.EqualTo("Hidano.RuntimeDisplaySelector"));

            var leaked = runtimeAssembly.GetType("Hidano.RuntimeDisplaySelector.Tests.Support.InMemoryDisplayInfoProvider");
            Assert.That(leaked, Is.Null,
                "InMemoryDisplayInfoProvider must not appear in the Runtime assembly's type list.");
        }

        [Test]
        public void Implementation_DoesNotReferenceUnityApplicationOrWin32()
        {
            // Req 9.1 / 9.5: Win32 API および Application.platform に一切依存せず、
            // 非 Windows 環境でも動作する (本テスト自体は Windows Editor 上で実行されるが、
            // 静的検証として依存を確認する)。
            var assembly = typeof(InMemoryDisplayInfoProvider).Assembly;
            var type = typeof(InMemoryDisplayInfoProvider);

            // 動作検証: 例外を一切投げず動作する (実プラットフォーム判定経路が無いことの間接確認)。
            var provider = new InMemoryDisplayInfoProvider(new[]
            {
                new DisplayInfo(0, "Probe", 800, 600),
            });
            IReadOnlyList<DisplayInfo> snapshot = null;
            Assert.DoesNotThrow(() => snapshot = provider.GetDisplays());
            Assert.That(snapshot, Is.Not.Null);
            Assert.That(snapshot.Count, Is.EqualTo(1));

            // 構造的検証: 公開コンストラクタが IEnumerable<DisplayInfo> 1 引数のみであり、
            // PlatformGate / RateLimitedLogger / IUser32Bridge 等の Win32 経由依存型を
            // 引数に取らないこと。
            var ctors = type.GetConstructors(BindingFlags.Public | BindingFlags.Instance);
            Assert.That(ctors.Length, Is.EqualTo(1),
                "InMemoryDisplayInfoProvider should expose exactly one public constructor.");
            var parameters = ctors[0].GetParameters();
            Assert.That(parameters.Length, Is.EqualTo(1));
            Assert.That(parameters[0].ParameterType, Is.EqualTo(typeof(IEnumerable<DisplayInfo>)));

            // 実装内で Hidano.RuntimeDisplaySelector.Platform.Windows.* 系型を参照していないことを
            // 静的フィールド / プロパティ / メソッド戻り値の型一覧で確認する (シャロー検査)。
            foreach (var member in type.GetMembers(BindingFlags.Public | BindingFlags.NonPublic
                                                   | BindingFlags.Instance | BindingFlags.Static))
            {
                Type memberType = null;
                switch (member)
                {
                    case FieldInfo f: memberType = f.FieldType; break;
                    case PropertyInfo p: memberType = p.PropertyType; break;
                    case MethodInfo m: memberType = m.ReturnType; break;
                }

                if (memberType == null) continue;
                Assert.That(memberType.Namespace ?? string.Empty,
                    Does.Not.StartWith("Hidano.RuntimeDisplaySelector.Platform.Windows"),
                    $"Member '{member.Name}' must not depend on Platform/Windows types.");
            }

            Assert.That(assembly.GetName().Name, Is.EqualTo("Hidano.RuntimeDisplaySelector.Tests"));
        }
    }
}
