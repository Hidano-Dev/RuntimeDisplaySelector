# Changelog

All notable changes to this package are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [0.1.0] - YYYY-MM-DD

本パッケージの初版リリース。

### Added

- UPM パッケージ骨格 (`package.json` / `README.md` / `CHANGELOG.md` / `LICENSE`) と Runtime / Editor アセンブリ定義 (`Hidano.RuntimeDisplaySelector` / `Hidano.RuntimeDisplaySelector.Editor`) を整備し、コア抽象層 (`IDisplayInfoProvider` / `ISpoutSenderStore` / `IDisplayAssigner` / `IAssignmentStore`) と値型 (`DisplayInfo` / `ViewportRectValue` / `AssignmentRecord` / `SenderNamingPolicy`) を導入 (FR-10 基盤 / package-foundation)
- Windows ディスプレイ列挙 (`Win32DisplayInfoProvider`) を Win32 API (`EnumDisplayMonitors` / `GetMonitorInfoW` / `EnumDisplayDevicesW` / `EnumDisplaySettingsExW`) ベースで実装し、論理ディスプレイ番号 0 起点の安定付与・Friendly Name フォールバック・非 Windows プラットフォームでの空列挙フォールバックを提供 (FR-01 / display-info-provider)
- KlakSpout (`jp.keijiro.klak.spout` 2.0.6 以上) を薄くラップした Spout 送信実装 `KlakSpoutSenderStore` を Camera モード / Texture モード両対応で提供し、`Klak.Spout.*` 名前空間型を公開 API に漏出させずに 1 GO = 1 SpoutSender ライフサイクル管理と手動削除 recovery を実現。失敗時用の公開例外型 `SpoutSenderCreationException` を追加 (FR-04 / FR-14 / FR-15 / FR-16 / spout-sender-integration)
- Camera / RenderTexture を論理ディスプレイにアサインする API 群 (`DisplayAssigner.AssignCamera` / `AssignRenderTexture` / `SetViewportRect` / `Unassign` / `GetAssignments`) を ViewportRect 分割 (FR-06) およびミラー送出 (同一 Camera を複数論理番号にアサイン) 対応で実装し、無効論理番号 / 破棄済み Unity オブジェクトに対する公開例外 `InvalidDisplayIndexException` / `DestroyedUnityObjectException` を追加 (FR-02 / FR-03 / FR-05 / FR-06 / display-assignment)
- CameraPath エッジケース規則 (`[DontDestroyOnLoad]/` プレフィックス / `{sceneName}::` 加算シーンプレフィックス / `name[idx]` 兄弟インデックス) を確定し、シーンライフサイクルをまたいだ Camera 同定の挙動を明文化 (display-assignment Req 9)
- アサイン情報の JSON 永続化 (`JsonAssignmentStore`) を Newtonsoft.Json (`com.unity.nuget.newtonsoft-json` 3.2.1 以上) ベースで実装し、既定パス `StreamingAssets/runtime-display-selector.json` への原子的書き込み (UTF-8 BOM なし / LF / 2 スペースインデント / `Version = 1`) と CameraPath 逆引きによる Restore、I/O 失敗時の非例外フォールバック (`Debug.LogError` で記録しシーンを停止しない) を提供 (FR-07 / FR-08 / FR-09 / assignment-persistence)
- エントリポイント Prefab `RuntimeDisplaySelector.prefab` と MonoBehaviour Facade `RuntimeDisplaySelector` を提供し、`RuntimeDisplaySelector.Current` static アクセサ / 多重配置検知 (`DuplicateInstanceBehavior`) / `PersistAcrossScenes` (DontDestroyOnLoad) / `AutoRestoreTiming` / Inspector 経由の `InitialAssignments` 適用 / `SenderNamingPolicy` / `AssignmentFilePath` / `Logger` プロパティによるログ差し替えを公開 (FR-10 / FR-11 / FR-13 / entry-point-facade)
- UPM Samples 機構経由で 3 サンプル (`Minimal Display Assignment` / `Split View (Multiple Cameras)` / `Runtime Switching (API)`) を `Samples~/` 配下に同梱し、`package.json` の `samples` 配列で Package Manager UI から個別 Import 可能にした (FR-12 / samples-and-docs)
- `README.md` に受信側アプリ (OBS Studio + obs-spout2-plugin v1.9.0 以上 / TouchDesigner Spout In TOP) のセットアップ手順、複数ディスプレイ運用シーン構成例、解像度・色空間・アルファ扱い (R8G8B8A8 UNorm 固定 / sRGB 前提 / アルファ出力は Texture モード推奨) を整備 (FR-17 / FR-18 / samples-and-docs)
- `README.md` に FAQ / Troubleshooting (StreamingAssets 配下書込失敗 → `persistentDataPath` 切替 / DPI 非 aware 環境での解像度差異 / 兄弟 Camera インデックス揺れによる JSON 復元失敗 / Spout センダー名衝突疑い時の受信側確認手順) を整備 (samples-and-docs Req 8)
- `README.md` 末尾に「リリース前差し替えチェックリスト (メンテナ向け)」セクションを配置し、Git URL のリポジトリ所有者プレースホルダ (`hidano/RuntimeDisplaySelector`) および本 CHANGELOG 0.1.0 エントリ日付の ISO 8601 プレースホルダ (本ファイル冒頭の見出しに残されたリテラルトークン) の grep 可能なリリースマーカー規約を明文化 (samples-and-docs Req 13)

### Dependencies

- Unity 6.3 (`6000.3`) / Universal Render Pipeline (URP) 17.3.0 が必要
- `jp.keijiro.klak.spout` 2.0.6 以上 (Keijiro scoped registry `https://registry.npmjs.com` / scope `jp.keijiro` 経由で取得)
- `com.unity.nuget.newtonsoft-json` 3.2.1 以上 (Unity 公式レジストリ)

### License

- 本パッケージは MIT License として配布する (package-foundation D-8 / Req 9.6 〜 9.8)。同梱する `jp.keijiro.klak.spout` (Unlicense) との併用に法的問題はない。
