using System;
using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using Hidano.RuntimeDisplaySelector.Persistence.Tests.Fakes;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Debug = UnityEngine.Debug;

namespace Hidano.RuntimeDisplaySelector.Persistence.Tests
{
    /// <summary>
    /// assignment-persistence タスク 6.5 (任意): 100 件規模の
    /// <see cref="JsonAssignmentStore.Save"/> / <see cref="JsonAssignmentStore.Load"/>
    /// が目安時間 (500 ms 未満) で完了することを <see cref="Stopwatch"/> ベースで pin する
    /// 性能回帰テスト (Req 2.1 / 2.4 / 5.6)。
    /// </summary>
    /// <remarks>
    /// <para>
    /// 観測対象: 100 件の <see cref="AssignmentRecord"/> を含むラウンドトリップ
    /// (Save → Load) が 500 ms 未満で完了する。経過時間は <see cref="Debug.Log"/>
    /// に出力し、回帰検出の手掛かりとして残す (タスク 6.5 観測可能な完了条件)。
    /// </para>
    /// <para>
    /// 性能テストは CI / 開発機の差異で揺らぎやすい性質があるため、本クラスでは
    /// 観測値を必ずログに出力したうえで上限アサーションを行う。実行環境で
    /// 不安定が観測された場合はクラス先頭の <see cref="ExplicitAttribute"/> を
    /// 有効化するか、個別テストへ <see cref="IgnoreAttribute"/> を付与し、
    /// 必要時のみ手動で実行できるよう維持する (タスク 6.5)。
    /// </para>
    /// <para>
    /// 本テストは Save の出力 JSON を再度 Load してレコード件数のみを検証し、
    /// 内容のフィールド単位検証は <c>JsonAssignmentStoreRoundTripTests</c>
    /// (タスク 2.8) に委譲する。性能観点を 1 ヶ所に閉じるため、ここでは
    /// I/O 量と件数の妥当性のみを確認する。
    /// </para>
    /// </remarks>
    public sealed class JsonAssignmentStorePerformanceTests
    {
        private const int RecordCount = 100;
        private const long RoundTripBudgetMilliseconds = 500;

        private string _tempDirectory;

        [SetUp]
        public void SetUp()
        {
            _tempDirectory = Path.Combine(
                Path.GetTempPath(),
                "rds-persist-6_5-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDirectory);
        }

        [TearDown]
        public void TearDown()
        {
            if (_tempDirectory != null && Directory.Exists(_tempDirectory))
            {
                try
                {
                    Directory.Delete(_tempDirectory, recursive: true);
                }
                catch
                {
                    // ベストエフォート削除。テスト失敗を上書きしない。
                }
            }
        }

        [Test]
        public void SaveAndLoad_With100Records_CompletesWithinBudget_AndLogsElapsedTimes()
        {
            var targetPath = Path.Combine(_tempDirectory, "perf-100.json");
            var records = BuildRecords(RecordCount);
            var store = NewStore();

            // ウォームアップ: JIT / Newtonsoft.Json 初期化コストを 1 回だけ吸収する。
            var warmupPath = Path.Combine(_tempDirectory, "perf-warmup.json");
            Assert.That(store.Save(records, warmupPath), Is.True,
                "ウォームアップ Save は成功する想定 (前提条件)。");
            Assert.That(store.Load(warmupPath).Count, Is.EqualTo(RecordCount),
                "ウォームアップ Load も整合する (前提条件)。");

            var saveStopwatch = Stopwatch.StartNew();
            var saveResult = store.Save(records, targetPath);
            saveStopwatch.Stop();

            Assert.That(saveResult, Is.True,
                "100 件 Save は成功する想定 (Req 2.4)。");

            var loadStopwatch = Stopwatch.StartNew();
            var loaded = store.Load(targetPath);
            loadStopwatch.Stop();

            Assert.That(loaded, Is.Not.Null, "Load 戻り値は常に非 null (Req 5.7)。");
            Assert.That(loaded.Count, Is.EqualTo(RecordCount),
                "ラウンドトリップでレコード件数が保持される (Req 5.6)。");

            var totalMs = saveStopwatch.ElapsedMilliseconds + loadStopwatch.ElapsedMilliseconds;

            // 観測可能な完了条件: 100 件 Save + Load の経過時間をログに記録する (タスク 6.5)。
            // 経過時間はランタイム差で揺らぐため、LogAssert.Expect では固定プレフィックスのみを照合する。
            LogAssert.Expect(LogType.Log, BuildExpectedTimingLogRegex());
            Debug.Log(
                $"[JsonAssignmentStorePerformanceTests] {RecordCount} records: " +
                $"Save={saveStopwatch.ElapsedMilliseconds} ms, " +
                $"Load={loadStopwatch.ElapsedMilliseconds} ms, " +
                $"Total={totalMs} ms (budget < {RoundTripBudgetMilliseconds} ms).");

            Assert.That(totalMs, Is.LessThan(RoundTripBudgetMilliseconds),
                $"100 件の Save + Load 合計時間は {RoundTripBudgetMilliseconds} ms 未満で完了する想定 (タスク 6.5)。" +
                $" 実測 Save={saveStopwatch.ElapsedMilliseconds} ms / Load={loadStopwatch.ElapsedMilliseconds} ms。");

            LogAssert.NoUnexpectedReceived();
        }

        // -----------------------------------------------------------------
        // Log expectation
        // -----------------------------------------------------------------

        private static Regex BuildExpectedTimingLogRegex()
        {
            return new Regex(
                @"^\[JsonAssignmentStorePerformanceTests\] " + RecordCount + @" records: " +
                @"Save=\d+ ms, Load=\d+ ms, Total=\d+ ms \(budget < " +
                RoundTripBudgetMilliseconds + @" ms\)\.$",
                RegexOptions.Singleline);
        }

        // -----------------------------------------------------------------
        // Helpers
        // -----------------------------------------------------------------

        private static JsonAssignmentStore NewStore()
        {
            var assigner = new InMemoryDisplayAssigner();
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1, 2, 3 });
            return new JsonAssignmentStore(assigner, provider);
        }

        private static AssignmentRecord[] BuildRecords(int count)
        {
            var records = new AssignmentRecord[count];
            for (var i = 0; i < count; i++)
            {
                // ViewportRect は偶数番のレコードでのみ非 null として、null / 非 null
                // 双方の経路がシリアライズ / デシリアライズコストに含まれるようにする。
                ViewportRectValue? viewport = (i % 2 == 0)
                    ? new ViewportRectValue(0f, 0f, 1f, 1f)
                    : (ViewportRectValue?)null;

                records[i] = new AssignmentRecord(
                    cameraPath: "Root/Group" + (i % 4) + "/Camera" + i,
                    displayIndex: i % 4,
                    viewportRect: viewport,
                    senderName: (i % 3 == 0) ? "Sender" + i : null);
            }

            return records;
        }
    }
}
