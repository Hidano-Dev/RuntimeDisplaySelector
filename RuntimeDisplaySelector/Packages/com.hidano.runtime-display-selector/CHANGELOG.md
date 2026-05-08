# Changelog

All notable changes to this package are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [0.1.0] - 2026-05-08

初版リリース。

### Added

- 実行時に `Camera` / `RenderTexture` を論理ディスプレイ番号にアサインし、Spout センダーとして送出する公開 API (`RuntimeDisplaySelector.Current.AssignCameraToDisplay` / `AssignRenderTextureToDisplay` / `UnassignDisplay` 他)
- `MonoBehaviour` Facade `RuntimeDisplaySelector` と Inspector からの初期アサイン (`InitialAssignments`) 設定
- 同一論理ディスプレイへの `ViewportRect` 分割 (Split View) と、同一 Camera / RenderTexture を複数論理ディスプレイへミラー送出する構成
- センダー名プリフィックスのカスタマイズ (`SenderNamingPolicy`、既定値 `RuntimeDisplaySelector_Display_`)
- アサイン状態の JSON 永続化と復元 (`SaveAssignments` / `RestoreAssignments`、既定保存先 `StreamingAssets/runtime-display-selector.json`)
- Windows ディスプレイ列挙 (Win32 API ベース) と非 Windows プラットフォームでの空フォールバック
- Package Manager `Samples` 経由で Import 可能な 3 サンプル: `Minimal Display Assignment` / `Split View (Multiple Cameras)` / `Runtime Switching (API)`

### Dependencies

- Unity 6.3 (`6000.3`) 以上
- Universal Render Pipeline (URP) 17.3.0 以上
- `com.unity.nuget.newtonsoft-json` 3.2.1 以上
- `jp.keijiro.klak.spout` 2.0.6 以上 (利用者側で別途導入)
