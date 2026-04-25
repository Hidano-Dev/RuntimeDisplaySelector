# Changelog

All notable changes to this package are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [0.1.0] - 2026-04-25

### Added

- UPM package skeleton (`package.json`, `README.md`, `CHANGELOG.md`, `LICENSE`).
- Runtime / Editor assembly definitions (`Hidano.RuntimeDisplaySelector`, `Hidano.RuntimeDisplaySelector.Editor`).
- Core abstractions: `IDisplayInfoProvider`, `ISpoutSenderStore`, `IDisplayAssigner`, `IAssignmentStore`.
- Value types: `DisplayInfo`, `ViewportRectValue`, `AssignmentRecord`, `SenderNamingPolicy`.
- MIT license declaration in `package.json` (`license = "MIT"`).
- **`spout-sender-integration` spec**: `ISpoutSenderStore` の KlakSpout 具象実装 `KlakSpoutSenderStore` と公開例外型 `SpoutSenderCreationException` を Runtime アセンブリに追加。`jp.keijiro.klak.spout` 2.0.6 以上を薄くラップし、`Klak.Spout.*` 名前空間の型を公開 API に一切漏出させずに Camera モード / Texture モードの Spout 送信を提供する。
- 内部管理 GameObject を論理ディスプレイ番号ごとに 1 つ生成し、`DontDestroyOnLoad` 下で 1 GO = 1 SpoutSender 原則のライフサイクル管理を行う (生成・差し替え・解放・手動削除 recovery)。
- 推奨構成案内: アルファ透過は Texture モード (`AssignRenderTexture`) と URP Alpha Output 設定の組み合わせを推奨。送信フォーマットは KlakSpout 仕様により R8G8B8A8 UNorm 固定。
- `KlakSpoutSenderStore.AssignCamera` は入力 Camera の `allowHDR` / `targetTexture` / `cameraType` / `rect` 等のプロパティを副作用として書き換えない契約を XML doc / README に明記。
- ライセンス案内: 本パッケージ (MIT) と KlakSpout (Unlicense) の併用に法的問題がない旨を README に追記。

### Changed

- (No changes in this initial release.)

### Fixed

- (No fixes in this initial release.)

### Removed

- (No removals in this initial release.)
