# Runtime Switching (API)

`RuntimeDisplaySelector.Current` 経由でランタイムにアサインを切り替え、永続化 (Save / Restore) を行う API 呼び出しの最小デモです。`RuntimeSwitchingDemo` MonoBehaviour が Input Manager 経由でキー入力を受け取り、Facade 公開 API を呼び出します。

## 前提条件

- 本パッケージ (`com.hidano.runtime-display-selector`) が Unity Package Manager 経由で対象プロジェクトへ導入されていること。
- `Runtime/Prefabs/RuntimeDisplaySelector.prefab` (entry-point-facade Req 2 が提供) が UPM 経由で解決され、シーン内の Prefab インスタンスがミス参照になっていないこと。
- 受信側アプリケーション (OBS Studio + `obs-spout2-plugin` または TouchDesigner) が動作する Windows 環境であること。

## サンプルの目的

`RuntimeDisplaySelector.Current` (entry-point-facade Req 4) を経由した公開 API 呼び出しによる動的アサイン変更と、Save / Restore による永続化のパターンを学ぶためのサンプルです。`Camera A` / `Camera B` の 2 Camera を初期状態で `Display 0` / `Display 1` にアサインし、Play Mode 中にキー入力で `AssignCameraToDisplay` / `UnassignDisplay` / `SaveAssignments` / `RestoreAssignments` を呼び出して挙動を確認します。

## 実行手順

1. Package Manager の「Samples」タブから本サンプルを「Import into Project」する (展開先: `Assets/Samples/com.hidano.runtime-display-selector/<version>/RuntimeSwitching/`)。
2. 展開された `Scenes/RuntimeSwitching.unity` を開く。
3. 受信側アプリケーションを起動し、Spout 受信元として `RuntimeDisplaySelector_Display_0` および `RuntimeDisplaySelector_Display_1` を選択できる状態にする (受信側の詳細手順はパッケージルート `README.md` の「受信側アプリケーションのセットアップ」章を参照)。
4. Unity Editor で Play Mode に入る。初期状態で `Camera A` の映像が `RuntimeDisplaySelector_Display_0`、`Camera B` の映像が `RuntimeDisplaySelector_Display_1` に届くことを確認する。
5. ゲームビューにフォーカスがある状態でキー `1` 〜 `5` を押下し、Unity Console に対応する Facade API 呼び出しのログ (および受信側センダーの出現 / 消失) が反映されることを確認する。

## キー操作と API 呼び出しの対応表

| キー | API 呼び出し | 期待される動作 |
| --- | --- | --- |
| `Alpha1` (`1`) | `RuntimeDisplaySelector.Current.AssignCameraToDisplay(cameraA, 1)` | `Camera A` を論理ディスプレイ 1 へ移動 (FR-02)。`Display 0` の `Camera A` 出力は解除され、`RuntimeDisplaySelector_Display_1` に `Camera A` の映像が出る。 |
| `Alpha2` (`2`) | `RuntimeDisplaySelector.Current.AssignCameraToDisplay(cameraB, 0)` | `Camera B` を論理ディスプレイ 0 へ移動 (FR-02)。`Display 1` の `Camera B` 出力は解除され、`RuntimeDisplaySelector_Display_0` に `Camera B` の映像が出る。 |
| `Alpha3` (`3`) | `RuntimeDisplaySelector.Current.UnassignDisplay(0); RuntimeDisplaySelector.Current.UnassignDisplay(1);` | 論理ディスプレイ 0 / 1 のアサインを解除 (FR-05)。両 Spout センダーが停止し、受信側アプリで該当センダーが消える。 |
| `Alpha4` (`4`) | `RuntimeDisplaySelector.Current.SaveAssignments(null)` | 現在のアサイン状態を既定パス (`StreamingAssets/runtime-display-selector.json`、`assignment-persistence` Req 3.2 / D-4) に JSON として保存 (FR-07)。 |
| `Alpha5` (`5`) | `RuntimeDisplaySelector.Current.RestoreAssignments()` | 既定パスから JSON を読み込み、保存時のアサイン状態を復元 (FR-08)。 |

`RuntimeDisplaySelector.Current` が `null` の場合 (Prefab 未配置 / 多重配置で破棄された側など)、または `cameraA` / `cameraB` フィールドが Inspector で未設定の場合は、`Debug.LogWarning` を 1 件出して該当キーの処理がスキップされます。

## 想定 Display 数

2 推奨 (論理ディスプレイ 0 / 1 を使用)。物理ディスプレイは 2 台あれば全動作を確認できます。

Display 1 が存在しない環境 (Unity Display Settings で `Display 1` を有効化していない、または物理ディスプレイが 1 台のみの環境) で `Alpha1` を押下した場合、Facade 内部で `InvalidDisplayIndexException` が捕捉され、`Debug.LogError` として Unity Console に記録されるだけでシーン継続します (entry-point-facade Req 9.5)。Display 0 のみの環境でも、`Alpha2` (`Camera B` を Display 0 へ移動) / `Alpha3` (Display 0 / 1 解除) / `Alpha4` (Save) / `Alpha5` (Restore) は通常通り動作します。

## Save / Restore JSON ファイルの既定パス

`Alpha4` / `Alpha5` で `SaveAssignments(null)` / `RestoreAssignments()` を引数なしで呼び出した場合、`assignment-persistence` Req 3.2 / D-4 が定める既定パス `StreamingAssets/runtime-display-selector.json` が使用されます。`StreamingAssets` 配下への書き込みに失敗する環境 (Program Files 配下インストール等) や、保存先を `Application.persistentDataPath` 配下へ切り替えたい場合、JSON `CameraPath` フィールドの手編集が必要な場合は、パッケージルート `README.md` の「FAQ / Troubleshooting」章 (項目 1 / 項目 3) を参照してください。

## 関連 FR / 関連 spec

- 親要求定義書 FR-02 (Camera → 論理ディスプレイアサイン)
- 親要求定義書 FR-03 (アサインのランタイム動的変更)
- 親要求定義書 FR-05 (アサイン解除)
- 親要求定義書 FR-07 (アサイン状態の永続化 / Save)
- 親要求定義書 FR-08 (アサイン状態の復元 / Restore)
- 上流 spec: `entry-point-facade` Req 4 (`RuntimeDisplaySelector.Current` static アクセサ)
- 上流 spec: `entry-point-facade` Req 7.6 (`AssignCamera` / `UnassignDisplay` / `SaveAssignments` / `RestoreAssignments` 公開 API)
- 上流 spec: `entry-point-facade` Req 9.5 (`InvalidDisplayIndexException` の `LogError` 補足とシーン継続)
- 上流 spec: `assignment-persistence` Req 3.2 / D-4 (既定 JSON 保存先パス)

受信側アプリケーション (OBS Studio / TouchDesigner) のセットアップ詳細は、パッケージルート `README.md` の「受信側アプリケーションのセットアップ」章に集約しています。本 README では重複記述を避け、当該章へのポインタのみを示します。
