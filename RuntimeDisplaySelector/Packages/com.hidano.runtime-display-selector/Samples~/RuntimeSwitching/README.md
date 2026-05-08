# Runtime Switching (API)

`RuntimeDisplaySelector.Current` 経由でランタイムにアサインを切り替え、永続化 (Save / Restore) を行う API 呼び出しの最小デモです。`RuntimeSwitchingDemo` MonoBehaviour が Input Manager 経由でキー入力を受け取り、Facade 公開 API を呼び出します。

## 前提条件

- 本パッケージ (`com.hidano.runtime-display-selector`) と KlakSpout (`jp.keijiro.klak.spout`) が導入されていること。
- Spout 受信側アプリ (OBS Studio + `obs-spout2-plugin` または TouchDesigner Spout In TOP など) が動作する Windows 環境であること。

## 実行手順

1. Package Manager の `Samples` タブから本サンプルを **Import into Project** する (展開先: `Assets/Samples/com.hidano.runtime-display-selector/<version>/RuntimeSwitching/`)。
2. 展開された `Scenes/RuntimeSwitching.unity` を開く。
3. 受信側アプリを起動し、`RuntimeDisplaySelector_Display_0` および `RuntimeDisplaySelector_Display_1` を Spout 入力として選択できる状態にする。
4. Unity Editor で Play Mode に入る。初期状態で `Camera A` の映像が `RuntimeDisplaySelector_Display_0`、`Camera B` の映像が `RuntimeDisplaySelector_Display_1` に届くことを確認する。
5. ゲームビューにフォーカスがある状態でキー `1` 〜 `5` を押下し、Unity Console に対応する Facade API 呼び出しのログ (および受信側センダーの出現 / 消失) が反映されることを確認する。

## キー操作と API 呼び出し

| キー | API 呼び出し | 期待される動作 |
| --- | --- | --- |
| `1` | `AssignCameraToDisplay(cameraA, 1)` | `Camera A` を論理ディスプレイ 1 へ移動。`Display 0` の `Camera A` 出力は解除され、`RuntimeDisplaySelector_Display_1` に `Camera A` の映像が出る。 |
| `2` | `AssignCameraToDisplay(cameraB, 0)` | `Camera B` を論理ディスプレイ 0 へ移動。`Display 1` の `Camera B` 出力は解除され、`RuntimeDisplaySelector_Display_0` に `Camera B` の映像が出る。 |
| `3` | `UnassignDisplay(0); UnassignDisplay(1);` | 論理ディスプレイ 0 / 1 のアサインを解除。両 Spout センダーが停止し、受信側アプリで該当センダーが消える。 |
| `4` | `SaveAssignments(null)` | 現在のアサイン状態を既定パス (`StreamingAssets/runtime-display-selector.json`) に JSON として保存。 |
| `5` | `RestoreAssignments()` | 既定パスから JSON を読み込み、保存時のアサイン状態を復元。 |

`RuntimeDisplaySelector.Current` が `null` の場合 (Prefab 未配置 / 多重配置で破棄された側など)、または `cameraA` / `cameraB` フィールドが Inspector で未設定の場合は、`Debug.LogWarning` を 1 件出して該当キーの処理がスキップされます。

## 想定 Display 数

論理ディスプレイ 0 / 1 を使用します。物理ディスプレイは 2 台あれば全動作を確認できます。

Display 1 が存在しない環境 (Unity Display Settings で `Display 1` を有効化していない、または物理ディスプレイが 1 台のみの環境) で `1` を押下した場合、Facade 内部で例外が捕捉され `Debug.LogError` として Unity Console に記録されるだけでシーンは継続します。Display 0 のみの環境でも、`2` (`Camera B` を Display 0 へ移動) / `3` (Display 0 / 1 解除) / `4` (Save) / `5` (Restore) は通常通り動作します。

## Save / Restore の保存先

`4` / `5` で `SaveAssignments(null)` / `RestoreAssignments()` を引数なしで呼び出した場合、既定パス `StreamingAssets/runtime-display-selector.json` が使用されます。`StreamingAssets` 配下への書き込みに失敗する環境 (Program Files 配下インストール等) や、保存先を `Application.persistentDataPath` 配下へ切り替えたい場合は、パッケージルート `README.md` の「アサイン状態の保存先」「トラブルシューティング」を参照してください。
