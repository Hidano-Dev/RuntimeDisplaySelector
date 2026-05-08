using System.Reflection;
using NUnit.Framework;
using UnityEngine;

namespace Hidano.RuntimeDisplaySelector.Tests.Facade
{
    /// <summary>
    /// entry-point-facade tasks.md タスク 3.2 (Current static プロパティの仕様固定 / TDD)
    /// に対応する EditMode テスト。Req 4.1 / 4.2 / 4.5 のうち、Unity Awake / OnDestroy を
    /// 必要としない静的契約 (型・setter 可視性・未配置時の null) のみを EditMode で pin する。
    /// </summary>
    /// <remarks>
    /// Awake / OnDestroy を伴うランタイム挙動 (Req 4.3 / 4.4 / 12.5) は EditMode では
    /// MonoBehaviour ライフサイクルが発火しないため、PlayMode テスト
    /// (<c>RuntimeDisplaySelectorCurrentPlayModeTests</c>) で観測する。
    /// </remarks>
    [TestFixture]
    public sealed class RuntimeDisplaySelectorCurrentTests
    {
        [Test]
        public void Current_StaticProperty_Exists_OnFacadeType()
        {
            // Req 4.1: public static プロパティ `Current` が宣言されること。
            var prop = typeof(RuntimeDisplaySelector).GetProperty(
                "Current",
                BindingFlags.Public | BindingFlags.Static);

            Assert.That(prop, Is.Not.Null,
                "Req 4.1: public static `Current` プロパティが宣言されること。");
            Assert.That(prop.PropertyType, Is.EqualTo(typeof(RuntimeDisplaySelector)),
                "Req 4.1: 戻り値型は Facade クラス自身 (RuntimeDisplaySelector) であること。");
        }

        [Test]
        public void Current_Getter_IsPublic()
        {
            // Req 4.1 / 4.5: getter は public で外部から参照可能。
            var prop = typeof(RuntimeDisplaySelector).GetProperty(
                "Current",
                BindingFlags.Public | BindingFlags.Static);
            var getter = prop.GetGetMethod(nonPublic: false);

            Assert.That(getter, Is.Not.Null, "Req 4.1: getter は public であること。");
            Assert.That(getter.IsStatic, Is.True, "Req 4.1: static であること。");
        }

        [Test]
        public void Current_Setter_IsNotPublic()
        {
            // Req 4.5: setter は private / private protected で、外部から上書きされないこと。
            var prop = typeof(RuntimeDisplaySelector).GetProperty(
                "Current",
                BindingFlags.Public | BindingFlags.Static);

            var setter = prop.GetSetMethod(nonPublic: true);
            Assert.That(setter, Is.Not.Null, "Req 4.5: setter は (private でも) 存在すること。");
            Assert.That(setter.IsPublic, Is.False,
                "Req 4.5: setter は public であってはならない (private / private protected を要求)。");

            var publicSetter = prop.GetSetMethod(nonPublic: false);
            Assert.That(publicSetter, Is.Null,
                "Req 4.5: 外部公開された setter があってはならない。");
        }

        [Test]
        public void Current_BeforeAnyInstancePlaced_IsNull()
        {
            // Req 4.2: 未配置時は null。
            // EditMode 単独実行時はシーンに Facade が存在しないため Current は null である。
            // (PlayMode テストの後始末は別 fixture の TearDown で実施済みである前提)。
            // 仮に他テストが Current に値を残した場合は DestroyImmediate で初期化する。
            var leftover = RuntimeDisplaySelector.Current;
            if (leftover != null)
            {
                UnityEngine.Object.DestroyImmediate(leftover.gameObject);
            }

            Assert.That(RuntimeDisplaySelector.Current, Is.Null);
        }
    }
}
