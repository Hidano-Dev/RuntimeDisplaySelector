using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;

namespace Hidano.RuntimeDisplaySelector.Tests.Facade
{
    /// <summary>
    /// entry-point-facade tasks.md タスク 2.5 の観測可能な完了条件
    /// 「delegate に匿名メソッドを代入し 3 レベルを呼び分けられることを検証する」を pin する。
    /// </summary>
    /// <remarks>
    /// <para>
    /// Req 6.6 / 9.5 / 12.3 と整合。<see cref="LogLevel"/> は
    /// <c>Info = 0</c> / <c>Warning = 1</c> / <c>Error = 2</c> の 3 値で構成され、
    /// それぞれ <c>UnityEngine.Debug.Log</c> / <c>LogWarning</c> / <c>LogError</c> の
    /// 3 系統に 1 対 1 対応する (フォールバック契約は Facade 側で実装、本 task では型のみ)。
    /// </para>
    /// <para>
    /// 値の追加・削除は破壊的変更であるため、列挙が <see cref="LogLevel.Info"/> /
    /// <see cref="LogLevel.Warning"/> / <see cref="LogLevel.Error"/> の 3 値のみで構成されること、
    /// および基底値が <c>Info = 0</c> / <c>Warning = 1</c> / <c>Error = 2</c> で固定されていることも
    /// あわせて検証する (Req 17 Traceability)。
    /// </para>
    /// </remarks>
    [TestFixture]
    public sealed class LogCallbackTests
    {
        [Test]
        public void LogLevel_Info_IsZero()
        {
            Assert.That((int)LogLevel.Info, Is.EqualTo(0));
        }

        [Test]
        public void LogLevel_Warning_IsOne()
        {
            Assert.That((int)LogLevel.Warning, Is.EqualTo(1));
        }

        [Test]
        public void LogLevel_Error_IsTwo()
        {
            Assert.That((int)LogLevel.Error, Is.EqualTo(2));
        }

        [Test]
        public void LogLevel_Default_IsInfo()
        {
            var defaultValue = default(LogLevel);

            Assert.That(defaultValue, Is.EqualTo(LogLevel.Info));
        }

        [Test]
        public void LogLevel_Enum_ContainsExactlyThreeValues()
        {
            var values = Enum.GetValues(typeof(LogLevel));

            Assert.That(values.Length, Is.EqualTo(3),
                "Req 17 Traceability: LogLevel は Info / Warning / Error の 3 値のみ。値追加は破壊的変更として扱う。");
        }

        [Test]
        public void LogLevel_Enum_DefinedNames_AreInfoAndWarningAndError()
        {
            var names = Enum.GetNames(typeof(LogLevel));

            Assert.That(names, Is.EquivalentTo(new[]
            {
                nameof(LogLevel.Info),
                nameof(LogLevel.Warning),
                nameof(LogLevel.Error),
            }));
        }

        [Test]
        public void LogCallback_AnonymousMethod_CanBeAssignedAndInvokedForAllThreeLevels()
        {
            // 観測可能な完了条件: delegate に匿名メソッドを代入し 3 レベルを呼び分けられること。
            var captured = new List<(LogLevel level, string message, Exception exception)>();

            LogCallback callback = (level, message, exception) =>
            {
                captured.Add((level, message, exception));
            };

            var infoEx = new InvalidOperationException("info-ex");
            var warnEx = new ArgumentException("warn-ex");
            var errorEx = new Exception("error-ex");

            callback(LogLevel.Info, "info-message", infoEx);
            callback(LogLevel.Warning, "warning-message", warnEx);
            callback(LogLevel.Error, "error-message", errorEx);

            Assert.That(captured.Count, Is.EqualTo(3));

            Assert.That(captured[0].level, Is.EqualTo(LogLevel.Info));
            Assert.That(captured[0].message, Is.EqualTo("info-message"));
            Assert.That(captured[0].exception, Is.SameAs(infoEx));

            Assert.That(captured[1].level, Is.EqualTo(LogLevel.Warning));
            Assert.That(captured[1].message, Is.EqualTo("warning-message"));
            Assert.That(captured[1].exception, Is.SameAs(warnEx));

            Assert.That(captured[2].level, Is.EqualTo(LogLevel.Error));
            Assert.That(captured[2].message, Is.EqualTo("error-message"));
            Assert.That(captured[2].exception, Is.SameAs(errorEx));
        }

        [Test]
        public void LogCallback_AcceptsNullMessageAndNullException()
        {
            // Req 6.6: exception は Info / Warning では null となり得る。
            // message も delegate シグネチャ上は参照型なので null を渡せる
            // (フォールバック側の挙動は Facade 実装タスクで定義)。
            LogCallback callback = (level, message, exception) =>
            {
                Assert.That(level, Is.EqualTo(LogLevel.Info));
                Assert.That(message, Is.Null);
                Assert.That(exception, Is.Null);
            };

            Assert.DoesNotThrow(() => callback(LogLevel.Info, null, null));
        }

        [Test]
        public void LogCallback_IsPublicDelegateType()
        {
            var type = typeof(LogCallback);

            Assert.That(type.IsPublic, Is.True,
                "LogCallback は public 型として公開される (Facade Logger プロパティのシグネチャ)。");
            Assert.That(typeof(MulticastDelegate).IsAssignableFrom(type), Is.True,
                "LogCallback は delegate 型 (MulticastDelegate 派生) であること。");
        }

        [Test]
        public void LogCallback_InvokeSignature_MatchesContract()
        {
            // (LogLevel level, string message, Exception exception) -> void を pin する。
            var invoke = typeof(LogCallback).GetMethod(
                "Invoke",
                BindingFlags.Public | BindingFlags.Instance);

            Assert.That(invoke, Is.Not.Null, "LogCallback には Invoke メソッドが存在する。");
            Assert.That(invoke.ReturnType, Is.EqualTo(typeof(void)),
                "LogCallback の戻り値は void。");

            var parameters = invoke.GetParameters();

            Assert.That(parameters.Length, Is.EqualTo(3));

            Assert.That(parameters[0].ParameterType, Is.EqualTo(typeof(LogLevel)));
            Assert.That(parameters[0].Name, Is.EqualTo("level"));

            Assert.That(parameters[1].ParameterType, Is.EqualTo(typeof(string)));
            Assert.That(parameters[1].Name, Is.EqualTo("message"));

            Assert.That(parameters[2].ParameterType, Is.EqualTo(typeof(Exception)));
            Assert.That(parameters[2].Name, Is.EqualTo("exception"));
        }

        [Test]
        public void LogLevel_IsPublicEnum()
        {
            var type = typeof(LogLevel);

            Assert.That(type.IsPublic, Is.True);
            Assert.That(type.IsEnum, Is.True);
            Assert.That(Enum.GetUnderlyingType(type), Is.EqualTo(typeof(int)),
                "LogLevel の基底型は int (default = 0 = Info を保証)。");
        }
    }
}
