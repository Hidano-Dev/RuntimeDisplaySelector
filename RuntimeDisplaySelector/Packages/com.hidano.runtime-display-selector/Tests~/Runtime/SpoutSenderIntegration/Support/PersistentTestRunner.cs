#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;

namespace Hidano.RuntimeDisplaySelector.SpoutSenderIntegration.Tests.Support
{
    /// <summary>
    /// Editor 内に永続化された TestRunnerApi 駆動ヘルパ。
    /// Unity_RunCommand の動的アセンブリは <c>Execute</c> 直後に GC 対象となるため、
    /// PlayMode テストを駆動するには <see cref="TestRunnerApi"/> のインスタンスと
    /// コールバック実装を本 Tests アセンブリ (永続) 側で保持する必要がある。
    /// 本クラスはテスト経路でのみ参照され、製品コードからは利用されない (Tests asmdef 配下)。
    /// </summary>
    public static class PersistentTestRunner
    {
        private static TestRunnerApi _api;
        private static PersistentTestCallback _callback;
        private static string _resultPath;
        private static List<string> _lines = new List<string>();
        private static int _passed;
        private static int _failed;
        private static int _other;

        [MenuItem("Tools/Hidano/Run Spout PlayMode Tests")]
        public static void RunSpoutPlayModeTestsMenuItem()
        {
            var resultPath = Path.Combine(Application.dataPath, "..", "Library", "spout_baseline.txt");
            Run(TestMode.PlayMode, "Hidano.RuntimeDisplaySelector.SpoutSenderIntegration.Tests", resultPath);
            Debug.Log("[PersistentTestRunner] Spout PlayMode test run queued: " + resultPath);
        }

        [MenuItem("Tools/Hidano/Run Spout EditMode Tests")]
        public static void RunSpoutEditModeTestsMenuItem()
        {
            var resultPath = Path.Combine(Application.dataPath, "..", "Library", "spout_editmode.txt");
            Run(TestMode.EditMode, "Hidano.RuntimeDisplaySelector.SpoutSenderIntegration.Tests", resultPath);
            Debug.Log("[PersistentTestRunner] Spout EditMode test run queued: " + resultPath);
        }

        [MenuItem("Tools/Hidano/Run Affected ModeSwitch Tests")]
        public static void RunAffectedModeSwitchTestsMenuItem()
        {
            var resultPath = Path.Combine(Application.dataPath, "..", "Library", "spout_modeswitch.txt");
            // Filter で fixture full name を指定 (assemblyNames だけだと同期が確立されないケース対策)。
            Run(
                mode: TestMode.PlayMode,
                assemblyName: "Hidano.RuntimeDisplaySelector.SpoutSenderIntegration.Tests",
                resultPath: resultPath,
                fixtureFullName: "Hidano.RuntimeDisplaySelector.SpoutSenderIntegration.Tests.KlakSpoutSenderStoreModeSwitchPlayModeTests");
            Debug.Log("[PersistentTestRunner] ModeSwitch PlayMode test run queued: " + resultPath);
        }

        [MenuItem("Tools/Hidano/Run Affected AssignCamera Tests")]
        public static void RunAffectedAssignCameraTestsMenuItem()
        {
            var resultPath = Path.Combine(Application.dataPath, "..", "Library", "spout_assigncamera.txt");
            Run(
                mode: TestMode.PlayMode,
                assemblyName: "Hidano.RuntimeDisplaySelector.SpoutSenderIntegration.Tests",
                resultPath: resultPath,
                fixtureFullName: "Hidano.RuntimeDisplaySelector.SpoutSenderIntegration.Tests.KlakSpoutSenderStoreAssignCameraPlayModeTests");
            Debug.Log("[PersistentTestRunner] AssignCamera PlayMode test run queued: " + resultPath);
        }

        [MenuItem("Tools/Hidano/Run Affected SpoutSenderSlot Tests")]
        public static void RunAffectedSpoutSenderSlotTestsMenuItem()
        {
            var resultPath = Path.Combine(Application.dataPath, "..", "Library", "spout_slot.txt");
            Run(
                mode: TestMode.PlayMode,
                assemblyName: "Hidano.RuntimeDisplaySelector.SpoutSenderIntegration.Tests",
                resultPath: resultPath,
                fixtureFullName: "Hidano.RuntimeDisplaySelector.SpoutSenderIntegration.Tests.SpoutSenderSlotPlayModeTests");
            Debug.Log("[PersistentTestRunner] SpoutSenderSlot PlayMode test run queued: " + resultPath);
        }

        public static void Run(TestMode mode, string assemblyName, string resultPath, string fixtureFullName = null)
        {
            CleanupExistingRun();

            _resultPath = resultPath;
            _lines = new List<string>();
            _passed = 0;
            _failed = 0;
            _other = 0;

            File.WriteAllText(_resultPath, "QUEUED\n");

            _api = ScriptableObject.CreateInstance<TestRunnerApi>();
            _callback = new PersistentTestCallback();
            _api.RegisterCallbacks(_callback);

            Filter filter;
            if (!string.IsNullOrEmpty(fixtureFullName))
            {
                filter = new Filter
                {
                    testMode = mode,
                    assemblyNames = new[] { assemblyName },
                    groupNames = new[] { fixtureFullName },
                };
            }
            else
            {
                filter = new Filter
                {
                    testMode = mode,
                    assemblyNames = new[] { assemblyName },
                };
            }

            _api.Execute(new ExecutionSettings(filter));
        }

        private static void CleanupExistingRun()
        {
            if (_callback != null && _api != null)
            {
                try { _api.UnregisterCallbacks(_callback); } catch { /* swallow */ }
            }
            if (_api != null)
            {
                Object.DestroyImmediate(_api);
                _api = null;
            }
            _callback = null;
        }

        internal static void OnRunStarted()
        {
            _lines.Clear();
            _lines.Add("=== Run started");
            FlushSafe();
        }

        internal static void OnTestFinished(string fullName, TestStatus status, string message, bool hasChildren)
        {
            // Suite ノード (TestFixture / Test class) は HasChildren=true で来る。
            // これらをカウントすると leaf 数が消えてしまうため、suite はログだけ残してカウント対象外にする。
            if (hasChildren)
            {
                _lines.Add("SUITE_END (" + status + "): " + fullName);
                FlushSafe();
                return;
            }

            if (status == TestStatus.Passed)
            {
                _passed++;
            }
            else if (status == TestStatus.Failed)
            {
                _failed++;
                var msg = message ?? string.Empty;
                if (msg.Length > 240) msg = msg.Substring(0, 240) + "...";
                _lines.Add("FAIL: " + fullName + "\n  msg: " + msg);
            }
            else
            {
                _other++;
                _lines.Add("OTHER (" + status + "): " + fullName);
            }
            FlushSafe();
        }

        internal static void OnRunFinished(double durSec)
        {
            _lines.Add("=== Run finished: pass=" + _passed + " fail=" + _failed + " other=" + _other + " dur_sec=" + durSec.ToString("F1"));
            FlushSafe();
            CleanupExistingRun();
        }

        private static void FlushSafe()
        {
            if (string.IsNullOrEmpty(_resultPath)) return;
            try { File.WriteAllLines(_resultPath, _lines); } catch { /* swallow */ }
        }

        private sealed class PersistentTestCallback : ICallbacks
        {
            public void RunStarted(ITestAdaptor t) { OnRunStarted(); }
            public void RunFinished(ITestResultAdaptor r) { OnRunFinished(r.Duration); }
            public void TestStarted(ITestAdaptor t) { }
            public void TestFinished(ITestResultAdaptor r)
            {
                OnTestFinished(r.FullName, r.TestStatus, r.Message, r.HasChildren);
            }
        }
    }
}
#endif
