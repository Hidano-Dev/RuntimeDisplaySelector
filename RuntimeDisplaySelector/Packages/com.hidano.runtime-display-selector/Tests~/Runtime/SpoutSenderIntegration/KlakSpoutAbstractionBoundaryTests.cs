using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;

namespace Hidano.RuntimeDisplaySelector.SpoutSenderIntegration.Tests
{
    /// <summary>
    /// タスク 9.1 (P) 抽象境界 (KlakSpout 型非漏出) の網羅的検査テスト。
    /// <see cref="KlakSpoutSenderStore"/> および <see cref="SpoutSenderCreationException"/> の
    /// 全 public メンバ (メソッド・プロパティ・フィールド・コンストラクタ引数・戻り値・イベント・
    /// ネスト型・ジェネリック引数) をリフレクションで走査し、<c>Klak.Spout</c> 名前空間の型が
    /// 1 つも現れないことを固定する (Req 2.1 / 2.2 / 2.4 / 2.5 / 2.6 / 12.6)。
    /// あわせて、本 spec が <see cref="ISpoutSenderStore"/> 契約と
    /// <see cref="SpoutSenderCreationException"/> 以外の公開 API を Runtime アセンブリに追加して
    /// いないことも CI で早期検出可能な形でアサートする (Req 2.5 / 2.6)。
    /// </summary>
    /// <remarks>
    /// <para>
    /// 既存の <c>SpoutSenderCreationExceptionTests.PublicMembers_DoNotLeakKlakSpoutTypes</c> は
    /// 例外型単体の漏出検査として残置し、本テストは KlakSpoutSenderStore と
    /// SpoutSenderCreationException の両方を境界として束ねた包括検査を担う
    /// (タスク 9.1 観測可能完了条件 — 検査テストが Green、Req 2.1 / 2.4 / 2.6 違反を CI で
    /// 早期検出)。
    /// </para>
    /// <para>
    /// 検出ロジックは「型自体・要素型 (配列 / by-ref / ポインタ) ・ジェネリック引数」を再帰的に
    /// 展開し、いずれの段階でも <c>Klak</c> 名前空間に属さないことを保証する。
    /// 基底型 (<see cref="System.Exception"/>) 由来のメンバを誤検知しないよう、走査対象は
    /// <see cref="BindingFlags.DeclaredOnly"/> に絞る (本 spec が宣言した API 面のみを境界として
    /// 評価する意図)。
    /// </para>
    /// </remarks>
    public sealed class KlakSpoutAbstractionBoundaryTests
    {
        private const BindingFlags PublicSurfaceFlags =
            BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static |
            BindingFlags.DeclaredOnly;

        private static readonly Type[] BoundaryTypes =
        {
            typeof(KlakSpoutSenderStore),
            typeof(SpoutSenderCreationException),
        };

        // -----------------------------------------------------------------
        // 公開メンバの網羅的非漏出検査 (Req 2.1 / 2.2 / 2.4 / 12.6)
        // -----------------------------------------------------------------

        [Test]
        public void BoundaryTypes_TypeIdentities_AreNotInKlakSpoutNamespace()
        {
            foreach (var t in BoundaryTypes)
            {
                Assert.That(t.Namespace, Is.EqualTo("Hidano.RuntimeDisplaySelector"),
                    $"Boundary public type '{t.FullName}' must live under the Hidano.RuntimeDisplaySelector namespace (Req 2.1).");
                AssertNotKlakSpout(t, $"boundary type '{t.FullName}' itself");
            }
        }

        [Test]
        public void BoundaryTypes_PublicConstructors_DoNotReferenceKlakSpoutTypes()
        {
            foreach (var t in BoundaryTypes)
            {
                var constructors = t.GetConstructors(PublicSurfaceFlags);
                Assert.That(constructors, Is.Not.Null,
                    $"GetConstructors must not return null for '{t.FullName}'.");

                foreach (var ctor in constructors)
                {
                    foreach (var p in ctor.GetParameters())
                    {
                        AssertNotKlakSpout(p.ParameterType,
                            $"{t.FullName} ctor parameter '{p.Name}'");
                    }
                }
            }
        }

        [Test]
        public void BoundaryTypes_PublicMethods_DoNotReferenceKlakSpoutTypes()
        {
            foreach (var t in BoundaryTypes)
            {
                foreach (var m in t.GetMethods(PublicSurfaceFlags))
                {
                    AssertNotKlakSpout(m.ReturnType,
                        $"{t.FullName}.{m.Name} return type");

                    foreach (var p in m.GetParameters())
                    {
                        AssertNotKlakSpout(p.ParameterType,
                            $"{t.FullName}.{m.Name} parameter '{p.Name}'");
                    }

                    foreach (var arg in m.GetGenericArguments())
                    {
                        AssertNotKlakSpout(arg,
                            $"{t.FullName}.{m.Name} generic argument '{arg.Name}'");
                        foreach (var constraint in arg.GetGenericParameterConstraints())
                        {
                            AssertNotKlakSpout(constraint,
                                $"{t.FullName}.{m.Name} generic constraint on '{arg.Name}'");
                        }
                    }
                }
            }
        }

        [Test]
        public void BoundaryTypes_PublicProperties_DoNotReferenceKlakSpoutTypes()
        {
            foreach (var t in BoundaryTypes)
            {
                foreach (var prop in t.GetProperties(PublicSurfaceFlags))
                {
                    AssertNotKlakSpout(prop.PropertyType,
                        $"{t.FullName}.{prop.Name} property type");

                    foreach (var idx in prop.GetIndexParameters())
                    {
                        AssertNotKlakSpout(idx.ParameterType,
                            $"{t.FullName}.{prop.Name} indexer parameter '{idx.Name}'");
                    }
                }
            }
        }

        [Test]
        public void BoundaryTypes_PublicFields_DoNotReferenceKlakSpoutTypes()
        {
            foreach (var t in BoundaryTypes)
            {
                foreach (var field in t.GetFields(PublicSurfaceFlags))
                {
                    AssertNotKlakSpout(field.FieldType,
                        $"{t.FullName}.{field.Name} field type");
                }
            }
        }

        [Test]
        public void BoundaryTypes_PublicEvents_DoNotReferenceKlakSpoutTypes()
        {
            foreach (var t in BoundaryTypes)
            {
                foreach (var ev in t.GetEvents(PublicSurfaceFlags))
                {
                    AssertNotKlakSpout(ev.EventHandlerType,
                        $"{t.FullName}.{ev.Name} event handler type");
                }
            }
        }

        [Test]
        public void BoundaryTypes_PublicNestedTypes_DoNotReferenceKlakSpoutTypes()
        {
            foreach (var t in BoundaryTypes)
            {
                foreach (var nested in t.GetNestedTypes(BindingFlags.Public))
                {
                    AssertNotKlakSpout(nested,
                        $"{t.FullName} nested type '{nested.Name}'");
                }
            }
        }

        [Test]
        public void BoundaryTypes_ImplementedInterfaces_DoNotIncludeKlakSpoutTypes()
        {
            foreach (var t in BoundaryTypes)
            {
                foreach (var iface in t.GetInterfaces())
                {
                    AssertNotKlakSpout(iface,
                        $"{t.FullName} implemented interface '{iface.FullName}'");
                }
            }
        }

        [Test]
        public void BoundaryTypes_BaseTypeChain_DoesNotIncludeKlakSpoutTypes()
        {
            foreach (var t in BoundaryTypes)
            {
                var current = t.BaseType;
                while (current != null)
                {
                    AssertNotKlakSpout(current,
                        $"{t.FullName} base type chain entry '{current.FullName}'");
                    current = current.BaseType;
                }
            }
        }

        // -----------------------------------------------------------------
        // 本 spec が追加した公開型は 2 種のみ (ISpoutSenderStore は package-foundation 由来)
        // (Req 2.5 / 2.6)
        // -----------------------------------------------------------------

        [Test]
        public void RuntimeAssembly_DoesNotExposeAdditionalSpoutPublicTypes()
        {
            var allowedSpoutPublicTypes = new HashSet<string>(StringComparer.Ordinal)
            {
                // package-foundation 由来 (本 spec は実装するが追加はしない、Req 2.5)。
                "Hidano.RuntimeDisplaySelector.ISpoutSenderStore",
                // 本 spec で導入する公開型 (Req 2.6 で許容される 2 件)。
                "Hidano.RuntimeDisplaySelector.KlakSpoutSenderStore",
                "Hidano.RuntimeDisplaySelector.SpoutSenderCreationException",
            };

            var assembly = typeof(KlakSpoutSenderStore).Assembly;
            var spoutRelatedExportedTypes = assembly.GetExportedTypes()
                .Where(t => (t.FullName ?? string.Empty)
                    .IndexOf("Spout", StringComparison.Ordinal) >= 0)
                .Select(t => t.FullName)
                .ToArray();

            foreach (var fullName in spoutRelatedExportedTypes)
            {
                Assert.That(allowedSpoutPublicTypes.Contains(fullName), Is.True,
                    $"Public Spout-related type '{fullName}' was found in the Runtime assembly but is not on the allow-list. spout-sender-integration spec must add only KlakSpoutSenderStore and SpoutSenderCreationException as public types (Req 2.5 / 2.6).");
            }

            Assert.That(spoutRelatedExportedTypes,
                Has.Member("Hidano.RuntimeDisplaySelector.KlakSpoutSenderStore"),
                "Runtime assembly must export KlakSpoutSenderStore (Req 1.1, design.md KlakSpoutSenderStore).");
            Assert.That(spoutRelatedExportedTypes,
                Has.Member("Hidano.RuntimeDisplaySelector.SpoutSenderCreationException"),
                "Runtime assembly must export SpoutSenderCreationException (Req 12.4).");
        }

        [Test]
        public void RuntimeAssembly_DoesNotExposeKlakSpoutTypesAtAll()
        {
            var assembly = typeof(KlakSpoutSenderStore).Assembly;

            foreach (var t in assembly.GetExportedTypes())
            {
                AssertNotKlakSpout(t, $"exported type '{t.FullName}'");
            }
        }

        // -----------------------------------------------------------------
        // KlakSpoutSenderStore は ISpoutSenderStore 契約の範囲を超えた public メソッドを
        // 追加していないことを宣言メンバ集合の比較で固定する (Req 2.5 / 2.6)。
        // -----------------------------------------------------------------

        [Test]
        public void KlakSpoutSenderStore_DoesNotAdd_PublicInstanceMethods_BeyondISpoutSenderStoreAndIDisposable()
        {
            var declaredMethods = typeof(KlakSpoutSenderStore)
                .GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                .Where(m => !m.IsSpecialName)
                .Select(m => m.Name)
                .Distinct(StringComparer.Ordinal)
                .ToArray();

            var contractMethodNames = new HashSet<string>(StringComparer.Ordinal)
            {
                // ISpoutSenderStore (Req 2.5 契約範囲)
                nameof(ISpoutSenderStore.AssignCamera),
                nameof(ISpoutSenderStore.AssignRenderTexture),
                nameof(ISpoutSenderStore.Release),
                nameof(ISpoutSenderStore.ReleaseAll),
                nameof(ISpoutSenderStore.Contains),
                // IDisposable (Req 5.5)
                nameof(IDisposable.Dispose),
            };

            foreach (var name in declaredMethods)
            {
                Assert.That(contractMethodNames.Contains(name), Is.True,
                    $"KlakSpoutSenderStore declares an additional public instance method '{name}' beyond the ISpoutSenderStore contract and IDisposable.Dispose. spout-sender-integration spec must not extend the public API surface (Req 2.5 / 2.6).");
            }
        }

        // =================================================================
        // Helpers
        // =================================================================

        /// <summary>
        /// 与えられた <see cref="Type"/> およびその要素型 / ジェネリック引数が
        /// <c>Klak.Spout</c> 名前空間 (および <c>Klak.*</c> 全般) に属さないことを再帰的に確認する。
        /// </summary>
        private static void AssertNotKlakSpout(Type type, string context)
        {
            if (type == null) return;

            // 配列 / by-ref / ポインタ — 要素型を再帰的に検査
            if (type.IsArray || type.IsByRef || type.IsPointer)
            {
                var elem = type.GetElementType();
                if (elem != null) AssertNotKlakSpout(elem, context + " (element type)");
                return;
            }

            // ジェネリック型 — 各型引数を再帰的に検査
            if (type.IsGenericType)
            {
                foreach (var arg in type.GetGenericArguments())
                {
                    AssertNotKlakSpout(arg, context + " (generic argument)");
                }
            }

            var fullName = type.FullName ?? string.Empty;
            var ns = type.Namespace ?? string.Empty;

            Assert.That(ns.StartsWith("Klak", StringComparison.Ordinal), Is.False,
                $"{context} must not reference Klak.* namespace (Req 2.1 / 12.6). Actual: {fullName}");
            Assert.That(fullName.IndexOf("Klak.Spout", StringComparison.Ordinal) >= 0, Is.False,
                $"{context} must not reference Klak.Spout types (Req 2.1 / 12.6). Actual: {fullName}");
        }
    }
}
