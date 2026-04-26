using UnityEngine;

namespace Hidano.RuntimeDisplaySelector.Samples.RuntimeSwitching
{
    /// <summary>
    /// RuntimeSwitching サンプル用のキー入力グルー (samples-and-docs Req 4.3 / 4.4 / 4.5)。
    /// <see cref="RuntimeDisplaySelector"/> Facade の <see cref="RuntimeDisplaySelector.Current"/>
    /// 経由で公開 API を呼び出し、ランタイムでのアサイン変更 / 永続化のデモを提供する。
    /// </summary>
    /// <remarks>
    /// <para>
    /// 本スクリプトは <c>Samples~/</c> 配下に配置されるため、UPM Samples として import されない限り
    /// パッケージ消費側の Unity プロジェクトでアセンブリコンパイル対象にならない
    /// (samples-and-docs Req 12.7)。新規 Runtime 公開 API / 抽象インターフェースは導入せず
    /// (Req 4.4)、<c>Hidano.RuntimeDisplaySelector</c> の既存公開 API のみを参照する。
    /// </para>
    /// <para>
    /// キー入力は旧 Input Manager (<see cref="Input.GetKeyDown(KeyCode)"/>) で取得する
    /// (samples-and-docs design.md R-C pin / Req 4.5、Input System Package には依存しない)。
    /// </para>
    /// <para>
    /// キー → API 対応表 (samples-and-docs design.md L376-380 / Req 4.3 / tasks.md 2.3 事前テーブル):
    /// </para>
    /// <list type="table">
    ///   <listheader>
    ///     <term>KeyCode</term><description>API 呼び出し</description>
    ///   </listheader>
    ///   <item>
    ///     <term><see cref="KeyCode.Alpha1"/></term>
    ///     <description><c>Current.AssignCameraToDisplay(cameraA, 1)</c> (ViewportRect 未指定 = 設計書の <c>AssignCamera(cameraA, 1, null)</c> 等価)</description>
    ///   </item>
    ///   <item>
    ///     <term><see cref="KeyCode.Alpha2"/></term>
    ///     <description><c>Current.AssignCameraToDisplay(cameraB, 0)</c> (ViewportRect 未指定 = 設計書の <c>AssignCamera(cameraB, 0, null)</c> 等価)</description>
    ///   </item>
    ///   <item>
    ///     <term><see cref="KeyCode.Alpha3"/></term>
    ///     <description><c>Current.UnassignDisplay(0); Current.UnassignDisplay(1);</c></description>
    ///   </item>
    ///   <item>
    ///     <term><see cref="KeyCode.Alpha4"/></term>
    ///     <description><c>Current.SaveAssignments(null)</c> (null は下位層既定パス使用、assignment-persistence Req 3.2 / D-4)</description>
    ///   </item>
    ///   <item>
    ///     <term><see cref="KeyCode.Alpha5"/></term>
    ///     <description><c>Current.RestoreAssignments()</c> (引数なし版 = <c>RestoreOptions.Default</c> 相当、entry-point-facade Req 7.6 / 11.5)</description>
    ///   </item>
    /// </list>
    /// <para>
    /// <see cref="RuntimeDisplaySelector.Current"/> が <c>null</c> の場合 (Prefab 未配置 / 多重配置による
    /// 破棄側など)、または <see cref="cameraA"/> / <see cref="cameraB"/> が Inspector で未設定の場合は、
    /// <see cref="Debug.LogWarning(object)"/> を 1 件出して当該キーの処理をスキップする (samples-and-docs Req 4.3 末尾)。
    /// </para>
    /// <para>
    /// Display 1 が存在しない環境で <see cref="KeyCode.Alpha1"/> を押下した場合、Facade 側で
    /// <c>InvalidDisplayIndexException</c> が <see cref="Debug.LogError(object)"/> として記録され、
    /// シーン継続される (entry-point-facade Req 9.5、本スクリプトでは例外を直接 catch しない)。
    /// </para>
    /// </remarks>
    public sealed class RuntimeSwitchingDemo : MonoBehaviour
    {
        [SerializeField] private Camera cameraA;
        [SerializeField] private Camera cameraB;

        /// <summary>
        /// 起動直後に「OBS にソース名は出るが映像が流れない」ように見えるのを防ぐためのフォールバック。
        /// Facade の Restore + InitialAssignments 適用が完了した時点で Assigner にアサインが 1 件も
        /// 存在しなければ、<see cref="cameraA"/> を論理ディスプレイ 0 に自動アサインする (Camera A が
        /// 未設定の場合は <see cref="cameraB"/> を試行し、それも未設定なら何もしない)。
        /// 既存の Restore 復元値 / InitialAssignments 設定値があればそれを尊重し、フォールバックは
        /// 起動しない。
        /// </summary>
        private System.Collections.IEnumerator Start()
        {
            // Facade の Awake/Start で Restore + InitialAssignments の適用が完了するのを 1 フレーム待つ。
            // (AutoRestoreTiming.AfterStart の場合、Facade の Start() で適用されるため、本スクリプトの
            //  Start() より後に発火する可能性がある。次フレームの Update 直前まで待てば確実に完了している。)
            yield return null;

            var facade = RuntimeDisplaySelector.Current;
            if (facade == null)
            {
                yield break;
            }
            var assigner = facade.Assigner;
            if (assigner == null)
            {
                yield break;
            }
            var current = assigner.GetCurrentAssignments();
            if (current != null && current.Count > 0)
            {
                // 既に何か (Restore 復元値 / InitialAssignments) が適用済み → フォールバック不要。
                yield break;
            }

            var fallbackCamera = cameraA != null ? cameraA : cameraB;
            if (fallbackCamera == null)
            {
                yield break;
            }
            facade.AssignCameraToDisplay(fallbackCamera, 0);
        }

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.Alpha1))
            {
                HandleAssignCameraAToDisplay1();
            }
            else if (Input.GetKeyDown(KeyCode.Alpha2))
            {
                HandleAssignCameraBToDisplay0();
            }
            else if (Input.GetKeyDown(KeyCode.Alpha3))
            {
                HandleUnassignDisplays();
            }
            else if (Input.GetKeyDown(KeyCode.Alpha4))
            {
                HandleSaveAssignments();
            }
            else if (Input.GetKeyDown(KeyCode.Alpha5))
            {
                HandleRestoreAssignments();
            }
        }

        private void HandleAssignCameraAToDisplay1()
        {
            var facade = RuntimeDisplaySelector.Current;
            if (facade == null)
            {
                Debug.LogWarning("[RuntimeSwitchingDemo] RuntimeDisplaySelector.Current is null; Alpha1 (AssignCameraToDisplay(cameraA, 1)) skipped.");
                return;
            }
            if (cameraA == null)
            {
                Debug.LogWarning("[RuntimeSwitchingDemo] cameraA is not assigned in the Inspector; Alpha1 (AssignCameraToDisplay(cameraA, 1)) skipped.");
                return;
            }
            facade.AssignCameraToDisplay(cameraA, 1);
        }

        private void HandleAssignCameraBToDisplay0()
        {
            var facade = RuntimeDisplaySelector.Current;
            if (facade == null)
            {
                Debug.LogWarning("[RuntimeSwitchingDemo] RuntimeDisplaySelector.Current is null; Alpha2 (AssignCameraToDisplay(cameraB, 0)) skipped.");
                return;
            }
            if (cameraB == null)
            {
                Debug.LogWarning("[RuntimeSwitchingDemo] cameraB is not assigned in the Inspector; Alpha2 (AssignCameraToDisplay(cameraB, 0)) skipped.");
                return;
            }
            facade.AssignCameraToDisplay(cameraB, 0);
        }

        private void HandleUnassignDisplays()
        {
            var facade = RuntimeDisplaySelector.Current;
            if (facade == null)
            {
                Debug.LogWarning("[RuntimeSwitchingDemo] RuntimeDisplaySelector.Current is null; Alpha3 (UnassignDisplay(0)+UnassignDisplay(1)) skipped.");
                return;
            }
            facade.UnassignDisplay(0);
            facade.UnassignDisplay(1);
        }

        private void HandleSaveAssignments()
        {
            var facade = RuntimeDisplaySelector.Current;
            if (facade == null)
            {
                Debug.LogWarning("[RuntimeSwitchingDemo] RuntimeDisplaySelector.Current is null; Alpha4 (SaveAssignments(null)) skipped.");
                return;
            }
            facade.SaveAssignments(null);
        }

        private void HandleRestoreAssignments()
        {
            var facade = RuntimeDisplaySelector.Current;
            if (facade == null)
            {
                Debug.LogWarning("[RuntimeSwitchingDemo] RuntimeDisplaySelector.Current is null; Alpha5 (RestoreAssignments()) skipped.");
                return;
            }
            facade.RestoreAssignments();
        }
    }
}
