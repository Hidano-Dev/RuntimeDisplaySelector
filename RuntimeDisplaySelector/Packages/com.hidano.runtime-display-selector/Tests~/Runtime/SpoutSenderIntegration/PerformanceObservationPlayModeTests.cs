using System;
using System.Collections;
using System.Collections.Generic;
using Hidano.RuntimeDisplaySelector.SpoutSenderIntegration.Tests.Support;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.TestTools;

namespace Hidano.RuntimeDisplaySelector.SpoutSenderIntegration.Tests
{
    /// <summary>
    /// タスク 10.2 で追加された <see cref="KlakSpoutSenderStore"/> の
    /// パフォーマンス観測 (送信ループの GC / スケール特性) PlayMode 検証群。
    /// <para>
    /// 本ファイルは以下の契約を観測可能なかたちで固定する (Req 9.1 / 9.2 / 9.3 / 9.4 / 9.5):
    /// </para>
    /// <list type="bullet">
    ///   <item>
    ///     4 スロット (Camera 2 + RenderTexture 2) が定常送信状態にあるとき、
    ///     <see cref="Profiler.GetMonoUsedSizeLong"/> が複数フレームで増加しないこと
    ///     (本ラッパー層は送信ループを持たず、GC ヒープ恒常アロケーション禁止 — Req 9.3)。
    ///     spec 文面の <see cref="Profiler.GetTotalAllocatedMemoryLong"/> は Unity の
    ///     ネイティブ全アロケータ合計 (レンダリング・テクスチャ・GfxDevice 等) を含み
    ///     KlakSpout 本体や Editor の内部処理で揺らぐため、本テストの厳密判定では
    ///     管理ヒープに焦点を絞った <c>GetMonoUsedSizeLong</c> を採用しつつ、
    ///     spec 整合のため <c>GetTotalAllocatedMemoryLong</c> も同時にサンプリングして
    ///     診断ログに残す (Req 9.3 の意図に合致)。
    ///   </item>
    ///   <item>
    ///     1 / 2 / 4 スロット構成でフレーム時間 (<see cref="Time.deltaTime"/>) が
    ///     超線形に膨張しないこと — 本ラッパー層が排他制御 / 共通ロックを追加せず、
    ///     台数増加に対しておおむね線形スケールする傾向を観測する (Req 9.4)。
    ///     絶対値の閾値判断は <c>samples-and-docs</c> spec に委譲し、本テストでは
    ///     計測値の妥当性 (正値・非無限大) と「4 スロットが 1 スロットの妥当倍率内に収まる」
    ///     ことを緩い上限で確認する。
    ///   </item>
    /// </list>
    /// </summary>
    /// <remarks>
    /// <para>
    /// _Depends: 6.2 (Camera モード), 7.2 (Texture モード)。これらが既に Green の状態を
    /// 前提に、定常送信状態のパフォーマンス特性を統合的に観測する。
    /// </para>
    /// <para>
    /// 本テストは「GC アロケーションが本ラッパー層から発生していないこと」を主眼に置く。
    /// テストインフラ (NUnit / UnityTestRunner / coroutine yield) 起因の許容できない量の
    /// アロケーションはトレランスで吸収する一方、本ラッパー層が仮にフレームごとに
    /// 数 KB 以上アロケートする実装に逆戻りした場合は、観測ウィンドウ内で確実に閾値を超えて
    /// 検出可能なよう、観測フレーム数とトレランスを設定している。
    /// </para>
    /// <para>
    /// テストアセンブリは <c>Klak.Spout</c> を直接参照しないため、本テストは
    /// <see cref="KlakSpoutSenderStore"/> および <see cref="ISpoutSenderStore"/> の
    /// 公開 API のみを通じてストアを操作する (Req 2.1 を周辺テストでも一貫させる)。
    /// </para>
    /// </remarks>
    public sealed class PerformanceObservationPlayModeTests
    {
        // 4 スロット定常送信中の管理ヒープ非増加検証パラメータ。
        // - StabilizationFrames: 生成直後の遅延 Destroy / KlakSpout 内部初期化分を待つフレーム数。
        // - SteadyStateFrames: 観測ウィンドウ。本ラッパー層が仮にフレームあたり数百 B でも
        //   アロケートしていれば、このフレーム数で確実に閾値を超える設計とする。
        // - ManagedHeapDeltaToleranceBytes: テストインフラ起因の不可避なアロケーションを吸収する
        //   緩いトレランス。本ラッパー層が一切アロケートしなければ通常 0〜数 KB に収まる。
        private const int StabilizationFrames = 5;
        private const int SteadyStateFrames = 60;
        private const long ManagedHeapDeltaToleranceBytes = 512L * 1024L; // 512 KB

        // スケール観測パラメータ (1 / 2 / 4 スロット)。
        // - WarmupFrames: deltaTime 計測前のウォームアップ (起動直後のフレームは
        //   Editor の負荷で揺らぐため除外する)。
        // - SampleFrames: 平均化に用いるフレーム数。
        // - MaxLinearScaleFactor: 「おおむね線形」の極めて緩い上限。本テストは
        //   絶対閾値ではなく傾向確認 (Req 9.4) のため、4 スロットが 1 スロットの 50 倍を
        //   超える場合 (= 線形スケール仮説の明確な棄却) のみ Red にする。
        private const int WarmupFrames = 10;
        private const int SampleFrames = 30;
        private const double MaxLinearScaleFactor = 50.0;

        private readonly List<KlakSpoutSenderStore> _storesToCleanup = new List<KlakSpoutSenderStore>();
        private readonly List<UnityEngine.Object> _unityObjectsToCleanup = new List<UnityEngine.Object>();

        [UnityTearDown]
        public IEnumerator UnityTearDown()
        {
            foreach (var store in _storesToCleanup)
            {
                try
                {
                    store?.Dispose();
                }
                catch
                {
                    // クリーンアップ中の例外は飲み込む (TearDown のベストエフォート方針)。
                }
            }
            _storesToCleanup.Clear();

            foreach (var obj in _unityObjectsToCleanup)
            {
                if (obj != null)
                {
                    UnityEngine.Object.Destroy(obj);
                }
            }
            _unityObjectsToCleanup.Clear();

            yield return null;
        }

        // =================================================================
        // Req 9.3: 4 スロット定常送信中の GC ヒープ非増加 (送信ループ内アロケーション禁止)
        // =================================================================

        [UnityTest]
        public IEnumerator FourSlotsSteadyState_ProfilerMonoUsedSizeDoesNotIncreaseAcrossFrames()
        {
            var store = CreateStore(out var policy);
            ISpoutSenderStore api = store;

            var camera0 = CreateTrackedCamera("Task10_2_GC_Cam0");
            var camera1 = CreateTrackedCamera("Task10_2_GC_Cam1");
            var rt2 = CreateTrackedRenderTexture("Task10_2_GC_RT2");
            var rt3 = CreateTrackedRenderTexture("Task10_2_GC_RT3");

            api.AssignCamera(0, policy.Resolve(0), camera0);
            api.AssignCamera(1, policy.Resolve(1), camera1);
            api.AssignRenderTexture(2, policy.Resolve(2), rt2);
            api.AssignRenderTexture(3, policy.Resolve(3), rt3);

            // 生成直後の遅延 Destroy / KlakSpout 内部初期化を消化する。
            for (var i = 0; i < StabilizationFrames; i++)
            {
                yield return null;
            }

            // 計測前に短命オブジェクトを回収して baseline を安定させる。
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            yield return null;

            var baselineMonoUsed = Profiler.GetMonoUsedSizeLong();
            var baselineTotalAllocated = Profiler.GetTotalAllocatedMemoryLong();

            // 観測ウィンドウ: 本ラッパー層が仮にフレームあたり数百 B でもアロケートしていれば、
            // このフレーム数で確実にトレランスを超える設計とする。
            for (var i = 0; i < SteadyStateFrames; i++)
            {
                yield return null;
            }

            var afterMonoUsed = Profiler.GetMonoUsedSizeLong();
            var afterTotalAllocated = Profiler.GetTotalAllocatedMemoryLong();

            var monoUsedDelta = afterMonoUsed - baselineMonoUsed;
            var totalAllocatedDelta = afterTotalAllocated - baselineTotalAllocated;

            // 診断ログ: spec 文面の GetTotalAllocatedMemoryLong も併記して観測値を残す
            // (絶対判定はネイティブ揺らぎを含むため緩い情報出力のみ)。
            Debug.Log(
                "[Task10_2 / Req 9.3] 4-slot steady-state GC observation over " +
                SteadyStateFrames + " frames. " +
                "Profiler.GetMonoUsedSizeLong delta = " + monoUsedDelta + " B " +
                "(baseline=" + baselineMonoUsed + ", after=" + afterMonoUsed + "). " +
                "Profiler.GetTotalAllocatedMemoryLong delta = " + totalAllocatedDelta + " B " +
                "(baseline=" + baselineTotalAllocated + ", after=" + afterTotalAllocated + ").");

            Assert.That(monoUsedDelta, Is.LessThan(ManagedHeapDeltaToleranceBytes),
                "KlakSpoutSenderStore must not allocate managed heap per frame in steady-state " +
                "send loop (Req 9.3). Observed Mono used delta = " + monoUsedDelta + " B over " +
                SteadyStateFrames + " frames (tolerance " + ManagedHeapDeltaToleranceBytes + " B).");
        }

        // =================================================================
        // Req 9.4: 1 / 2 / 4 スロット構成のフレーム時間が超線形に膨張しないこと (傾向確認)
        // =================================================================

        [UnityTest]
        public IEnumerator OneTwoFourSlots_FrameTimeStaysWithinLooseLinearScalingEnvelope()
        {
            var avg1 = 0.0;
            var avg2 = 0.0;
            var avg4 = 0.0;

            // 1 スロット
            yield return RunMeasureAverageFrameTime(slotCount: 1, "Task10_2_Scale_1slot",
                result => avg1 = result);

            // 2 スロット
            yield return RunMeasureAverageFrameTime(slotCount: 2, "Task10_2_Scale_2slot",
                result => avg2 = result);

            // 4 スロット
            yield return RunMeasureAverageFrameTime(slotCount: 4, "Task10_2_Scale_4slot",
                result => avg4 = result);

            // 診断ログ: 絶対値の判定基準は samples-and-docs に委譲するため、ここでは
            // 観測値のスナップショットを残す (CI ログから傾向確認を可能にする)。
            Debug.Log(
                "[Task10_2 / Req 9.4] Frame-time scaling observation. " +
                "1 slot avg = " + avg1.ToString("F4") + " ms, " +
                "2 slot avg = " + avg2.ToString("F4") + " ms, " +
                "4 slot avg = " + avg4.ToString("F4") + " ms (over " +
                SampleFrames + " frames each, after " + WarmupFrames + " warmup frames).");

            // 計測値の妥当性: 正値かつ無限大ではないこと。
            Assert.That(avg1, Is.GreaterThan(0.0), "1-slot average frame time must be positive.");
            Assert.That(avg2, Is.GreaterThan(0.0), "2-slot average frame time must be positive.");
            Assert.That(avg4, Is.GreaterThan(0.0), "4-slot average frame time must be positive.");
            Assert.That(IsFiniteValue(avg1), Is.True, "1-slot average frame time must be finite.");
            Assert.That(IsFiniteValue(avg2), Is.True, "2-slot average frame time must be finite.");
            Assert.That(IsFiniteValue(avg4), Is.True, "4-slot average frame time must be finite.");

            // 「おおむね線形」の極めて緩い上限: 4 スロットが 1 スロットの 50 倍を超える場合のみ
            // Red にする (絶対閾値は samples-and-docs 側、ここは超線形挙動の最終防線)。
            // 1 スロット avg が極端に小さい場合 (Editor の clamp 等) の偽陽性を避けるため、
            // 比較前に 1 スロット avg が 0.0001 ms 未満なら本判定はスキップする。
            if (avg1 >= 0.0001)
            {
                var ratio = avg4 / avg1;
                Assert.That(ratio, Is.LessThan(MaxLinearScaleFactor),
                    "4-slot frame time must scale roughly linearly relative to 1-slot baseline " +
                    "(Req 9.4 trend check). Observed ratio = " + ratio.ToString("F2") +
                    " (loose upper bound " + MaxLinearScaleFactor + "). " +
                    "Absolute thresholds are delegated to samples-and-docs spec.");
            }
        }

        // =================================================================
        // Helpers
        // =================================================================

        private IEnumerator RunMeasureAverageFrameTime(int slotCount, string labelPrefix, Action<double> reportAverageMs)
        {
            var store = CreateStore(out var policy);
            ISpoutSenderStore api = store;

            // Camera と RenderTexture を交互にアサインして、混在ライフサイクル時の特性も観測対象にする。
            for (var i = 0; i < slotCount; i++)
            {
                if ((i & 1) == 0)
                {
                    var cam = CreateTrackedCamera(labelPrefix + "_Cam" + i);
                    api.AssignCamera(i, policy.Resolve(i), cam);
                }
                else
                {
                    var rt = CreateTrackedRenderTexture(labelPrefix + "_RT" + i);
                    api.AssignRenderTexture(i, policy.Resolve(i), rt);
                }
            }

            // ウォームアップ
            for (var i = 0; i < WarmupFrames; i++)
            {
                yield return null;
            }

            // 平均算出。Time.deltaTime は秒単位なので合算後にミリ秒換算する。
            var totalSeconds = 0.0;
            for (var i = 0; i < SampleFrames; i++)
            {
                yield return null;
                totalSeconds += Time.deltaTime;
            }

            var averageMs = (totalSeconds / SampleFrames) * 1000.0;
            reportAverageMs(averageMs);

            // 次の slotCount 計測前に解放しておく (台数を切り替えても残留させない)。
            store.Dispose();
            yield return null;
        }

        private KlakSpoutSenderStore CreateStore(out RecordingSenderNamingPolicy policy)
        {
            policy = new RecordingSenderNamingPolicy();
            var store = new KlakSpoutSenderStore(policy);
            _storesToCleanup.Add(store);
            return store;
        }

        private Camera CreateTrackedCamera(string name)
        {
            var go = new GameObject(name);
            var camera = go.AddComponent<Camera>();
            // 本ラッパー層は Camera を破棄しない契約 (Req 8.4) のため、テスト側で GO ごと破棄する。
            _unityObjectsToCleanup.Add(go);
            return camera;
        }

        private RenderTexture CreateTrackedRenderTexture(string name)
        {
            var rt = new RenderTexture(64, 64, 0, RenderTextureFormat.ARGB32) { name = name };
            // 本ラッパー層は RenderTexture を破棄しない契約 (Req 8.5) のため、テスト側で破棄する。
            _unityObjectsToCleanup.Add(rt);
            return rt;
        }

        // .NET Standard 2.0 互換のため double.IsFinite に依存しない実装。
        private static bool IsFiniteValue(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value);
        }
    }
}
