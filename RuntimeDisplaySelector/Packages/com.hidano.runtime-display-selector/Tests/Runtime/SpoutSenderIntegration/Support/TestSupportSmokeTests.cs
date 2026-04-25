using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Hidano.RuntimeDisplaySelector.SpoutSenderIntegration.Tests.Support
{
    /// <summary>
    /// タスク 1.3 で整備した <see cref="RecordingSenderNamingPolicy"/> および
    /// <see cref="LogScope"/> ヘルパが期待通り動作することを検証するスモークテスト。
    /// 後続テスト (5 章以降) で本ヘルパが再利用されるため、ここで最小限の契約を固定する。
    /// </summary>
    public sealed class TestSupportSmokeTests
    {
        // ------------ RecordingSenderNamingPolicy ------------

        [Test]
        public void RecordingPolicy_IsSenderNamingPolicy_AndCanBeInjectedAsBaseType()
        {
            // 観測可能な完了状態 (タスク 1.3): フェイクポリシーを SenderNamingPolicy として注入できる。
            var fake = new RecordingSenderNamingPolicy();
            SenderNamingPolicy injected = fake;

            Assert.That(injected, Is.Not.Null);
            Assert.That(injected, Is.InstanceOf<SenderNamingPolicy>());
            Assert.That(injected, Is.SameAs(fake));
        }

        [Test]
        public void RecordingPolicy_Resolve_RecordsCallCountAndArguments()
        {
            // 観測可能な完了状態: Resolve スパイが 1 回呼ばれたことをアサートできる。
            var fake = new RecordingSenderNamingPolicy();

            var name0 = fake.Resolve(0);

            Assert.That(fake.ResolveCallCount, Is.EqualTo(1));
            Assert.That(fake.ResolvedIndices, Is.EqualTo(new[] { 0 }));
            Assert.That(fake.ResolvedNames, Is.EqualTo(new[] { name0 }));
        }

        [Test]
        public void RecordingPolicy_Resolve_DefaultBehaviorMatchesBaseTemplate()
        {
            // 決定性: 同入力 → 同出力 を維持する (Req 6.4)。
            var fake = new RecordingSenderNamingPolicy();
            var basePolicy = SenderNamingPolicy.Default;

            Assert.That(fake.Resolve(0), Is.EqualTo(basePolicy.Resolve(0)));
            Assert.That(fake.Resolve(7), Is.EqualTo(basePolicy.Resolve(7)));
            Assert.That(fake.Resolve(7), Is.EqualTo(fake.Resolve(7)),
                "RecordingSenderNamingPolicy must remain deterministic for the same input.");
        }

        [Test]
        public void RecordingPolicy_RecordsMultipleCalls_InOrder()
        {
            var fake = new RecordingSenderNamingPolicy();

            fake.Resolve(2);
            fake.Resolve(5);
            fake.Resolve(2);

            Assert.That(fake.ResolveCallCount, Is.EqualTo(3));
            Assert.That(fake.ResolvedIndices, Is.EqualTo(new[] { 2, 5, 2 }));
        }

        [Test]
        public void RecordingPolicy_ResolveOverride_OverridesBaseTemplate_AndStillRecordsCalls()
        {
            var fake = new RecordingSenderNamingPolicy
            {
                ResolveOverride = idx => $"FAKE[{idx}]",
            };

            var name = fake.Resolve(3);

            Assert.That(name, Is.EqualTo("FAKE[3]"));
            Assert.That(fake.ResolveCallCount, Is.EqualTo(1));
            Assert.That(fake.ResolvedIndices, Is.EqualTo(new[] { 3 }));
            Assert.That(fake.ResolvedNames, Is.EqualTo(new[] { "FAKE[3]" }));
        }

        [Test]
        public void RecordingPolicy_ResetRecording_ClearsHistory_ButKeepsConfiguration()
        {
            var fake = new RecordingSenderNamingPolicy("MyApp_", "{Prefix}{Index}");
            fake.Resolve(0);
            fake.Resolve(1);

            fake.ResetRecording();

            Assert.That(fake.ResolveCallCount, Is.EqualTo(0));
            Assert.That(fake.ResolvedIndices.Count, Is.EqualTo(0));
            Assert.That(fake.ResolvedNames.Count, Is.EqualTo(0));
            Assert.That(fake.Resolve(2), Is.EqualTo("MyApp_2"),
                "ResetRecording must keep prefix/template configuration intact.");
        }

        // ------------ LogScope ------------

        [Test]
        public void LogScope_CapturesError_AndSatisfiesLogAssertExpectation()
        {
            using (var scope = new LogScope())
            {
                Debug.LogError("KlakSpoutSenderStore: simulated failure 1");

                Assert.That(scope.Errors.Count, Is.EqualTo(1));
                Assert.That(scope.Warnings.Count, Is.EqualTo(0));
                Assert.That(scope.Errors[0].Message, Does.Contain("simulated failure 1"));
                Assert.That(
                    scope.CountContaining(LogType.Error, "simulated failure 1"),
                    Is.EqualTo(1));

                LogAssert.Expect(LogType.Error, "KlakSpoutSenderStore: simulated failure 1");
            }
        }

        [Test]
        public void LogScope_CapturesWarning_AndForwardingHelperRegistersExpectations()
        {
            using (var scope = new LogScope())
            {
                Debug.LogWarning("KlakSpoutSenderStore: simulated warning A");
                Debug.LogWarning("KlakSpoutSenderStore: simulated warning B");

                Assert.That(scope.Warnings.Count, Is.EqualTo(2));
                Assert.That(scope.Errors.Count, Is.EqualTo(0));

                scope.ForwardToLogAssertAndVerifyNoUnexpected(LogType.Warning);
            }
        }

        [Test]
        public void LogScope_Reset_ClearsCollectedEntries_ButKeepsSubscription()
        {
            using (var scope = new LogScope())
            {
                Debug.LogWarning("KlakSpoutSenderStore: pre-reset warning");
                LogAssert.Expect(LogType.Warning, "KlakSpoutSenderStore: pre-reset warning");

                scope.Reset();
                Assert.That(scope.Entries.Count, Is.EqualTo(0));

                Debug.LogWarning("KlakSpoutSenderStore: post-reset warning");
                LogAssert.Expect(LogType.Warning, "KlakSpoutSenderStore: post-reset warning");

                Assert.That(scope.Warnings.Count, Is.EqualTo(1));
                Assert.That(scope.Warnings[0].Message, Does.Contain("post-reset"));
            }
        }

        [Test]
        public void LogScope_Dispose_UnsubscribesFromApplicationLog()
        {
            LogScope scope = null;
            try
            {
                scope = new LogScope();
                Debug.LogWarning("KlakSpoutSenderStore: inside scope");
                LogAssert.Expect(LogType.Warning, "KlakSpoutSenderStore: inside scope");
                Assert.That(scope.Warnings.Count, Is.EqualTo(1));
            }
            finally
            {
                scope?.Dispose();
            }

            // Dispose 後は購読が外れているため、新たなログは収集されない (副作用未漏出)。
            Debug.LogWarning("KlakSpoutSenderStore: after dispose");
            LogAssert.Expect(LogType.Warning, "KlakSpoutSenderStore: after dispose");

            Assert.That(scope.Warnings.Count, Is.EqualTo(1),
                "LogScope must stop collecting after Dispose().");
        }

        // ------------ Combined scenario ------------

        [Test]
        public void RecordingPolicy_AndLogScope_CanBeUsedTogether_FromASingleTest()
        {
            // 観測可能な完了状態: ダミーテストからフェイクポリシー注入 + 1 回呼ばれたことの検証 +
            // ログ収集パターンの併用が成立することを確認。
            var fake = new RecordingSenderNamingPolicy();

            using (var scope = new LogScope())
            {
                SenderNamingPolicy injected = fake;
                var resolved = injected.Resolve(0);

                Debug.LogError(
                    $"KlakSpoutSenderStore: failure for displayIndex 0, sender '{resolved}'");

                Assert.That(fake.ResolveCallCount, Is.EqualTo(1));
                Assert.That(fake.ResolvedIndices, Is.EqualTo(new[] { 0 }));
                Assert.That(scope.Errors.Count, Is.EqualTo(1));
                Assert.That(scope.Errors[0].Message, Does.Contain(resolved));

                LogAssert.Expect(
                    LogType.Error,
                    $"KlakSpoutSenderStore: failure for displayIndex 0, sender '{resolved}'");
            }
        }
    }
}
