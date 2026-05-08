using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Hidano.RuntimeDisplaySelector.Assignment.Tests.Support;

namespace Hidano.RuntimeDisplaySelector.Assignment.Tests
{
    /// <summary>
    /// Editor (Play Mode 相当) でのミラー送出検知時に <see cref="Debug.LogWarning"/> が
    /// 中間 RT の新規確保 (= ミラー検知発生時点) で 1 回のみ発火し、
    /// 同一 Camera への追加ミラーアサイン (3 つ目以降) では重複発火しないことを検証する
    /// EditMode テスト (タスク 9.4 / Req 7.3 / D-11)。
    /// </summary>
    /// <remarks>
    /// <para>
    /// 観測対象 (タスク 9.4):
    /// (1) Editor + Play Mode 相当の条件 (Tests asmdef は <c>includePlatforms: Editor</c> のみで
    /// <c>UNITY_EDITOR</c> が定義されるため、本テストは Editor 実行下で常に該当条件を満たす) で
    /// ミラー検知時に <see cref="LogType.Warning"/> が 1 回出る、
    /// (2) 複数回のミラー検知 (3 つ目以降の追加アサイン) でも警告は重複しない、
    /// (3) Standalone ビルドでは警告コード自体がコンパイルから除外される
    /// (<c>#if UNITY_EDITOR</c> ブロックで保証 / Req 7.3 後段「Standalone ビルドでは警告を出さない」)。
    /// </para>
    /// <para>
    /// 警告の発火条件は「中間 RT の新規確保 = ミラー検知の発生時点」と定義しているため、
    /// 同一 Camera に対する 2 回目以降の <c>EnsureMirrorTexture</c> 呼び出し
    /// (既存ハンドルの参照カウント加算経路) では発火しない。これにより
    /// 「1 Camera につき 1 回」「複数論理番号への追加アサインでも重複しない」の双方を満たす。
    /// </para>
    /// </remarks>
    public sealed class DisplayAssignerMirrorWarningTests
    {
        // 警告本文の特徴語をマッチするパターン (Standalone ではこの警告は出ない)。
        private static readonly Regex WarningPattern = new Regex(
            "ミラー送出検知のため中間 RenderTexture を生成");

        [Test]
        public void AssignCamera_NonMirror_DoesNotEmitMirrorWarning()
        {
            // 単独アサイン (= ミラー未検知) では警告を出さない。中間 RT の新規確保が
            // 走らないため、警告ゲートも発火しない。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1 }, 1920, 1080);
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var go = new GameObject("MirrorWarningNonMirrorCam");
            var captured = new LogCapture();
            try
            {
                captured.Start();
                var camera = go.AddComponent<Camera>();

                assigner.AssignCamera(camera, 0, null);

                Assert.That(captured.WarningCountMatching(WarningPattern), Is.EqualTo(0),
                    "非ミラー (単独) アサインではミラー警告は出ない (Req 7.3 / 中間 RT を確保しないため)。");
            }
            finally
            {
                captured.Stop();
                assigner.MirrorManager.Dispose();
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void AssignCamera_MirrorDetected_EmitsDebugLogWarningExactlyOnce()
        {
            // タスク 9.4 観測条件 (1): Editor 実行下でミラー検知時に Debug.LogWarning が 1 回出る。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1 }, 1920, 1080);
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var go = new GameObject("MirrorWarningOnceCam");
            var captured = new LogCapture();
            try
            {
                captured.Start();
                var camera = go.AddComponent<Camera>();

                assigner.AssignCamera(camera, 0, null);
                Assert.That(captured.WarningCountMatching(WarningPattern), Is.EqualTo(0),
                    "1 回目アサイン (ミラー未発生) では警告が発火しない。");

                // LogAssert.Expect: ミラー検知に伴う Warning を 1 回期待として登録する。
                LogAssert.Expect(LogType.Warning, WarningPattern);
                assigner.AssignCamera(camera, 1, null);

                Assert.That(captured.WarningCountMatching(WarningPattern), Is.EqualTo(1),
                    "ミラー検知時 (中間 RT の新規確保時) に Debug.LogWarning が 1 回発火する (Req 7.3)。");
            }
            finally
            {
                captured.Stop();
                assigner.MirrorManager.Dispose();
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void AssignCamera_MirrorDetected_AdditionalLogicalIndexesDoNotEmitDuplicateWarning()
        {
            // タスク 9.4 観測条件 (2): 複数回のミラー検知 (3 つ目以降の追加アサイン) でも
            // 警告は重複しない。中間 RT は 1 つ目検知時のみ新規確保され、以降は既存ハンドル経由の
            // RefCount 加算となるため、警告ゲートも初回 1 回限りで発火する。
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1, 2 }, 1920, 1080);
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var go = new GameObject("MirrorWarningNoDuplicateCam");
            var captured = new LogCapture();
            try
            {
                captured.Start();
                var camera = go.AddComponent<Camera>();

                assigner.AssignCamera(camera, 0, null);

                LogAssert.Expect(LogType.Warning, WarningPattern);
                assigner.AssignCamera(camera, 1, null); // 初回ミラー検知 → 警告 1 回
                assigner.AssignCamera(camera, 2, null); // 追加ミラー → 警告は出さない

                Assert.That(captured.WarningCountMatching(WarningPattern), Is.EqualTo(1),
                    "3 つ目以降の追加ミラーアサインでは警告を重複発火しない (Req 7.3 / D-11 / 1 Camera 1 回)。");
            }
            finally
            {
                captured.Stop();
                assigner.MirrorManager.Dispose();
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void AssignCamera_MirrorDetected_DifferentCamerasEachEmitOwnWarning()
        {
            // 別 Camera 同士は中間 RT を共有しない (1 Camera につき 1 中間 RT) ため、
            // 各 Camera のミラー検知時にそれぞれ警告が 1 回ずつ発火する。
            // (= "1 Camera につき 1 回" の自然な帰結)
            var provider = new InMemoryDisplayInfoProvider(new[] { 0, 1 }, 1920, 1080);
            var store = new FakeSpoutSenderStore();
            var assigner = new DisplayAssigner(provider, store);

            var goA = new GameObject("MirrorWarningCamA");
            var goB = new GameObject("MirrorWarningCamB");
            var captured = new LogCapture();
            try
            {
                captured.Start();
                var cameraA = goA.AddComponent<Camera>();
                var cameraB = goB.AddComponent<Camera>();

                assigner.AssignCamera(cameraA, 0, null);
                LogAssert.Expect(LogType.Warning, WarningPattern);
                assigner.AssignCamera(cameraA, 1, null); // A のミラー検知 → 警告 1 回

                Assert.That(captured.WarningCountMatching(WarningPattern), Is.EqualTo(1),
                    "Camera A のミラー検知で警告は 1 回発火する。");

                // Camera B は別の中間 RT を確保するため、ここでも警告が独立に 1 回発火する。
                // ただし B のミラー検知には少なくとも 2 つの未使用論理番号が必要なので、
                // 先に A の論理番号を解放してから B のミラーを成立させる。
                assigner.Unassign(0);
                assigner.Unassign(1);
                assigner.AssignCamera(cameraB, 0, null);
                LogAssert.Expect(LogType.Warning, WarningPattern);
                assigner.AssignCamera(cameraB, 1, null); // B のミラー検知 → 警告 1 回

                Assert.That(captured.WarningCountMatching(WarningPattern), Is.EqualTo(2),
                    "別 Camera B の独立したミラー検知でも警告は 1 回発火する (合計 2 回)。");
            }
            finally
            {
                captured.Stop();
                assigner.MirrorManager.Dispose();
                UnityEngine.Object.DestroyImmediate(goA);
                UnityEngine.Object.DestroyImmediate(goB);
            }
        }

        /// <summary>
        /// <see cref="Application.logMessageReceived"/> を購読してテスト中の警告ログを集計するヘルパ。
        /// 件数および本文パターン一致でカウントできる。
        /// </summary>
        private sealed class LogCapture
        {
            private readonly System.Collections.Generic.List<string> _warnings = new System.Collections.Generic.List<string>();
            private bool _attached;

            public void Start()
            {
                if (_attached) return;
                Application.logMessageReceived += Handle;
                _attached = true;
            }

            public void Stop()
            {
                if (!_attached) return;
                Application.logMessageReceived -= Handle;
                _attached = false;
            }

            private void Handle(string condition, string stackTrace, LogType type)
            {
                if (type == LogType.Warning)
                {
                    _warnings.Add(condition);
                }
            }

            public int WarningCountMatching(Regex pattern)
            {
                var count = 0;
                for (var i = 0; i < _warnings.Count; i++)
                {
                    if (pattern.IsMatch(_warnings[i])) count++;
                }
                return count;
            }
        }
    }
}
