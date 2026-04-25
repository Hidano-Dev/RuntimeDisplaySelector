using System;
using NUnit.Framework;

namespace Hidano.RuntimeDisplaySelector.Tests.Facade.Mocks
{
    /// <summary>
    /// entry-point-facade tasks.md タスク 1.3 の観測可能な完了条件
    /// 「テストが <see cref="CapturingLogger"/> を Facade に差し込み、任意の 1 件分のログを FIFO で取り出せることを確認する」
    /// を pin する。Facade 本体が未実装のため、<see cref="LogCallback"/> 差し込み挙動は
    /// <c>LogCallback</c> 変数経由の代入で代替する。
    /// </summary>
    [TestFixture]
    public sealed class CapturingLoggerSampleTests
    {
        [Test]
        public void OnLog_RecordsThreeEntries_InFifoOrder()
        {
            var logger = new CapturingLogger();

            logger.OnLog(LogLevel.Info, "first", null);
            logger.OnLog(LogLevel.Warning, "second", null);
            var ex = new InvalidOperationException("boom");
            logger.OnLog(LogLevel.Error, "third", ex);

            Assert.That(logger.Count, Is.EqualTo(3));
            Assert.That(logger.PendingCount, Is.EqualTo(3));

            var first = logger.DequeueNext();
            Assert.That(first.Level, Is.EqualTo(LogLevel.Info));
            Assert.That(first.Message, Is.EqualTo("first"));
            Assert.That(first.Exception, Is.Null);

            var second = logger.DequeueNext();
            Assert.That(second.Level, Is.EqualTo(LogLevel.Warning));
            Assert.That(second.Message, Is.EqualTo("second"));
            Assert.That(second.Exception, Is.Null);

            var third = logger.DequeueNext();
            Assert.That(third.Level, Is.EqualTo(LogLevel.Error));
            Assert.That(third.Message, Is.EqualTo("third"));
            Assert.That(third.Exception, Is.SameAs(ex));

            Assert.That(logger.PendingCount, Is.EqualTo(0));
            Assert.That(logger.Count, Is.EqualTo(3), "履歴件数は Dequeue で減らないこと");
        }

        [Test]
        public void AsCallback_AssignableToLogCallback_AndForwardsCalls()
        {
            var logger = new CapturingLogger();

            // Facade の Logger プロパティ (LogCallback 型) と同じ差し込み経路を再現する。
            LogCallback sink = logger.AsCallback();
            sink(LogLevel.Warning, "warn message", null);

            Assert.That(logger.Count, Is.EqualTo(1));
            var entry = logger.DequeueNext();
            Assert.That(entry.Level, Is.EqualTo(LogLevel.Warning));
            Assert.That(entry.Message, Is.EqualTo("warn message"));
        }

        [Test]
        public void OnLog_AsMethodGroup_AssignableToLogCallback()
        {
            var logger = new CapturingLogger();

            // 直接メソッドグループを LogCallback に代入できることを pin する。
            LogCallback sink = logger.OnLog;
            var ex = new Exception("x");
            sink(LogLevel.Error, "err", ex);

            Assert.That(logger.Count, Is.EqualTo(1));
            Assert.That(logger.Entries[0].Exception, Is.SameAs(ex));
        }

        [Test]
        public void DequeueNext_OnEmpty_ThrowsInvalidOperationException()
        {
            var logger = new CapturingLogger();
            Assert.That(() => logger.DequeueNext(), Throws.InstanceOf<InvalidOperationException>());
            Assert.That(() => logger.Peek(), Throws.InstanceOf<InvalidOperationException>());
        }

        [Test]
        public void Peek_DoesNotConsume_PendingEntry()
        {
            var logger = new CapturingLogger();
            logger.OnLog(LogLevel.Info, "msg", null);

            var peeked = logger.Peek();
            Assert.That(peeked.Message, Is.EqualTo("msg"));
            Assert.That(logger.PendingCount, Is.EqualTo(1));

            var dequeued = logger.DequeueNext();
            Assert.That(dequeued.Message, Is.EqualTo("msg"));
        }

        [Test]
        public void Reset_ClearsHistoryAndQueue()
        {
            var logger = new CapturingLogger();
            logger.OnLog(LogLevel.Info, "a", null);
            logger.OnLog(LogLevel.Error, "b", new Exception());

            logger.Reset();

            Assert.That(logger.Count, Is.EqualTo(0));
            Assert.That(logger.PendingCount, Is.EqualTo(0));
            Assert.That(logger.Entries, Is.Empty);
        }

        [Test]
        public void Entries_IsSnapshot_OfChronologicalOrder()
        {
            var logger = new CapturingLogger();
            logger.OnLog(LogLevel.Info, "1", null);
            logger.OnLog(LogLevel.Warning, "2", null);
            logger.OnLog(LogLevel.Error, "3", null);

            // Dequeue しても Entries 側 (履歴) は古い順を維持する。
            logger.DequeueNext();

            Assert.That(logger.Entries.Count, Is.EqualTo(3));
            Assert.That(logger.Entries[0].Message, Is.EqualTo("1"));
            Assert.That(logger.Entries[1].Message, Is.EqualTo("2"));
            Assert.That(logger.Entries[2].Message, Is.EqualTo("3"));
        }
    }
}
