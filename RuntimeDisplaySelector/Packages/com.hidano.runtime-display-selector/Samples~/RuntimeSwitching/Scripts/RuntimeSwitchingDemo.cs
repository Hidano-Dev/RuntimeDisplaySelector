using UnityEngine;

namespace Hidano.RuntimeDisplaySelector.Samples.RuntimeSwitching
{
    /// <summary>
    /// RuntimeSwitching サンプル用のキー入力グルー。<see cref="RuntimeDisplaySelector"/> Facade の
    /// <see cref="RuntimeDisplaySelector.Current"/> 経由で公開 API を呼び出し、ランタイムでのアサイン変更 /
    /// 永続化のデモを提供する。
    /// </summary>
    /// <remarks>
    /// <para>
    /// 本スクリプトは <c>Samples~/</c> 配下に配置されるため、UPM Samples として import されない限り
    /// パッケージ消費側の Unity プロジェクトでアセンブリコンパイル対象にならない。
    /// 新規 Runtime 公開 API / 抽象インターフェースは導入せず、<c>Hidano.RuntimeDisplaySelector</c> の
    /// 既存公開 API のみを参照する。
    /// </para>
    /// <para>
    /// キー入力は旧 Input Manager (<see cref="Input.GetKeyDown(KeyCode)"/>) で取得する
    /// (Input System Package には依存しない)。
    /// </para>
    /// <para>
    /// キー → API 対応表 (本サンプル独自の操作モデル):
    /// </para>
    /// <list type="table">
    ///   <listheader>
    ///     <term>KeyCode</term><description>動作</description>
    ///   </listheader>
    ///   <item>
    ///     <term><see cref="KeyCode.Keypad1"/> (テンキー 1)</term>
    ///     <description>選択中の送出先を Display 1 (論理ディスプレイ番号 0) に切替</description>
    ///   </item>
    ///   <item>
    ///     <term><see cref="KeyCode.Keypad2"/> (テンキー 2)</term>
    ///     <description>選択中の送出先を Display 2 (論理ディスプレイ番号 1) に切替</description>
    ///   </item>
    ///   <item>
    ///     <term><see cref="KeyCode.Alpha1"/> (数字キー 1)</term>
    ///     <description>選択中の送出先に <see cref="cameraA"/> をアサイン
    ///       (<c>Current.AssignCameraToDisplay(cameraA, selected)</c>)</description>
    ///   </item>
    ///   <item>
    ///     <term><see cref="KeyCode.Alpha2"/> (数字キー 2)</term>
    ///     <description>選択中の送出先に <see cref="cameraB"/> をアサイン
    ///       (<c>Current.AssignCameraToDisplay(cameraB, selected)</c>)</description>
    ///   </item>
    ///   <item>
    ///     <term><see cref="KeyCode.Delete"/> または <see cref="KeyCode.Backspace"/></term>
    ///     <description>選択中の送出先を解除 (<c>Current.UnassignDisplay(selected)</c>)</description>
    ///   </item>
    ///   <item>
    ///     <term><see cref="KeyCode.S"/></term>
    ///     <description><c>Current.SaveAssignments(null)</c> (null は下位層既定パス使用)</description>
    ///   </item>
    ///   <item>
    ///     <term><see cref="KeyCode.R"/></term>
    ///     <description><c>Current.RestoreAssignments()</c> (引数なし版 = <c>RestoreOptions.Default</c> 相当)</description>
    ///   </item>
    /// </list>
    /// <para>
    /// 「選択中の送出先」は本コンポーネントが内部で保持する論理ディスプレイ番号で、起動時は <c>0</c>
    /// (= Display 1) を選択している。テンキーで切り替えてから数字キーで Camera を割り当てるワークフロー。
    /// </para>
    /// <para>
    /// <see cref="RuntimeDisplaySelector.Current"/> が <c>null</c> の場合 (Prefab 未配置 / 多重配置による
    /// 破棄側など)、または <see cref="cameraA"/> / <see cref="cameraB"/> が Inspector で未設定の場合は、
    /// <see cref="Debug.LogWarning(object)"/> を 1 件出して当該キーの処理をスキップする。
    /// </para>
    /// <para>
    /// 選択中の論理ディスプレイ番号が現環境に存在しない場合 (例: Display 2 が無い環境で Keypad2 後に
    /// Camera をアサイン) は Facade 側で <c>InvalidDisplayIndexException</c> が
    /// <see cref="Debug.LogError(object)"/> として記録され、シーン継続される
    /// (本スクリプトでは例外を直接 catch しない)。
    /// </para>
    /// </remarks>
    public sealed class RuntimeSwitchingDemo : MonoBehaviour
    {
        [SerializeField] private Camera cameraA;
        [SerializeField] private Camera cameraB;

        // 選択中の送出先 (論理ディスプレイ番号)。Display 1 = 0, Display 2 = 1。
        // テンキー 1 / 2 で切り替え、数字キー 1 / 2 で当該番号に Camera をアサインする。
        private int _selectedDisplayIndex;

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
            // 各キーは独立した if で評価する。else-if 連鎖だと「テンキーで選択 → 数字キーでアサイン」を
            // 同フレームで叩いた場合に後続の判定がスキップされ、稀に出力切替が反映されない問題が発生する。
            // 1 フレーム内で複数キー入力があった場合もすべて処理する。

            // テンキー 1 / 2: 選択中の送出先を切替。
            if (Input.GetKeyDown(KeyCode.Keypad1))
            {
                SelectDisplay(0);
            }
            if (Input.GetKeyDown(KeyCode.Keypad2))
            {
                SelectDisplay(1);
            }
            // 数字キー 1 / 2: 選択中の送出先に Camera をアサイン。
            if (Input.GetKeyDown(KeyCode.Alpha1))
            {
                AssignCameraToSelected(cameraA, "cameraA");
            }
            if (Input.GetKeyDown(KeyCode.Alpha2))
            {
                AssignCameraToSelected(cameraB, "cameraB");
            }
            // Del / Backspace: 選択中の送出先を解除。
            if (Input.GetKeyDown(KeyCode.Delete) || Input.GetKeyDown(KeyCode.Backspace))
            {
                UnassignSelected();
            }
            // S / R: 保存 / 復元。
            if (Input.GetKeyDown(KeyCode.S))
            {
                HandleSaveAssignments();
            }
            if (Input.GetKeyDown(KeyCode.R))
            {
                HandleRestoreAssignments();
            }
        }

        private void SelectDisplay(int displayIndex)
        {
            _selectedDisplayIndex = displayIndex;
            Debug.Log("[RuntimeSwitchingDemo] Selected display = " + (displayIndex + 1) +
                      " (論理ディスプレイ番号 " + displayIndex + ")");
        }

        private void AssignCameraToSelected(Camera camera, string cameraLabel)
        {
            var facade = RuntimeDisplaySelector.Current;
            if (facade == null)
            {
                Debug.LogWarning("[RuntimeSwitchingDemo] RuntimeDisplaySelector.Current is null; AssignCameraToDisplay(" +
                                 cameraLabel + ", " + _selectedDisplayIndex + ") skipped.");
                return;
            }
            if (camera == null)
            {
                Debug.LogWarning("[RuntimeSwitchingDemo] " + cameraLabel +
                                 " is not assigned in the Inspector; AssignCameraToDisplay(" +
                                 cameraLabel + ", " + _selectedDisplayIndex + ") skipped.");
                return;
            }
            facade.AssignCameraToDisplay(camera, _selectedDisplayIndex);
        }

        private void UnassignSelected()
        {
            var facade = RuntimeDisplaySelector.Current;
            if (facade == null)
            {
                Debug.LogWarning("[RuntimeSwitchingDemo] RuntimeDisplaySelector.Current is null; UnassignDisplay(" +
                                 _selectedDisplayIndex + ") skipped.");
                return;
            }
            facade.UnassignDisplay(_selectedDisplayIndex);
        }

        private void HandleSaveAssignments()
        {
            var facade = RuntimeDisplaySelector.Current;
            if (facade == null)
            {
                Debug.LogWarning("[RuntimeSwitchingDemo] RuntimeDisplaySelector.Current is null; SaveAssignments(null) skipped.");
                return;
            }
            facade.SaveAssignments(null);
        }

        private void HandleRestoreAssignments()
        {
            var facade = RuntimeDisplaySelector.Current;
            if (facade == null)
            {
                Debug.LogWarning("[RuntimeSwitchingDemo] RuntimeDisplaySelector.Current is null; RestoreAssignments() skipped.");
                return;
            }
            facade.RestoreAssignments();
        }
    }
}
