# Win32DisplayInfoProvider マニュアル検証シナリオ

本ドキュメントは `Win32DisplayInfoProvider` の Windows 実機依存挙動を確認するためのマニュアル検証手順と結果記録欄である。EditMode テスト (`Win32DisplayInfoProviderIntegrationTests` ほか) では検証困難な「物理ディスプレイの抜き差し」「OS 解像度変更」「DPI スケーリング」「同名モニタ構成」を対象とする。

- 対象パッケージ: `com.hidano.runtime-display-selector`
- 対象 API: `Hidano.RuntimeDisplaySelector.Platform.Windows.Win32DisplayInfoProvider.GetDisplays()`
- 関連タスク: `.kiro/specs/display-info-provider/tasks.md` 7.2
- 関連要件: 3.5, 4.4, 5.3, 5.4 (R-A / R-B 含む)
- 推奨実行頻度: メジャーバージョンリリース前、または DPI / Win32 周辺コードに変更が入った時

## 共通準備

1. Unity Editor (Windows) でパッケージを開く
2. EditMode テスト `Win32DisplayInfoProviderIntegrationTests` がグリーンであることを事前確認する
3. 任意のスクリプトまたは EditMode テストランナーから以下を実行できるようにしておく:
   ```csharp
   var provider = new Hidano.RuntimeDisplaySelector.Platform.Windows.Win32DisplayInfoProvider();
   foreach (var d in provider.GetDisplays())
       UnityEngine.Debug.Log($"#{d.Index} {d.Name} {d.Width}x{d.Height}");
   ```
4. 各シナリオの前後で Unity Editor を再起動しないこと (構成変化への追従を確認するため)
5. 各シナリオの結果欄に以下を記録する: 実施日、実施者、Windows / Unity / GPU ドライバのバージョン、観測値 (Pass / Fail / N/A)

## シナリオ S-1: HDMI ホットプラグ (Req 5.3)

### 目的
ディスプレイ構成の実行時変化が `GetDisplays()` の次回呼び出しに反映されることを確認する。Provider は呼び出し毎に Win32 API を再実行する契約のため、内部キャッシュが残らないことを実機で観測する。

### 手順
1. 2 系統以上の出力 (HDMI / DisplayPort 等) を持つ Windows 機を準備する
2. 全ディスプレイを接続した状態で Unity Editor を起動し、`GetDisplays()` を呼び出す (記録: ベースラインの要素数 N)
3. Editor を起動したまま、対象の HDMI ケーブルを物理的に抜く
4. Windows OS 側がディスプレイ切断を認識したことを確認する (タスクバーの再配置、通知音など)
5. 同一 Editor セッション内で再度 `GetDisplays()` を呼び出す (記録: 抜去後の要素数 M)
6. 同じケーブルを再接続する
7. もう一度 `GetDisplays()` を呼び出す (記録: 復帰後の要素数 P)

### 期待結果
- M == N - 1 (抜去後は 1 件減)
- P == N (再接続で復帰)
- 各呼び出しで `Index` は 0 始まり連番、`Name` は非空、`Width` / `Height` は 0 以上
- 例外が伝播せず、Editor コンソールにエラーログが連続して出続けない

### 結果記録欄
| 実施日 | 実施者 | Windows | Unity | GPU ドライバ | N | M | P | 判定 | 備考 |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| 2026-04-25 | _未実施_ | - | - | - | - | - | - | _未実施_ | 自動化セッションでは物理接続変更不可。実機オペレータによる初回実行待ち |

## シナリオ S-2: 解像度変更 (Req 5.4)

### 目的
Windows 設定画面でプライマリディスプレイの解像度を変更したとき、再度 `GetDisplays()` を呼び出した結果に新しい解像度が反映されることを確認する。

### 手順
1. プライマリディスプレイの現在解像度をメモする (例: 3840x2160)
2. `GetDisplays()` を呼び出し、`Index == 0` の要素の `Width`/`Height` をメモする (記録: ベースライン)
3. `Windows 設定 → システム → ディスプレイ → ディスプレイの解像度` を別の値 (例: 1920x1080) に変更する
4. 解像度変更ダイアログで「変更の維持」を押す
5. 同一 Editor セッション内で再度 `GetDisplays()` を呼び出す (記録: 変更後の値)
6. 元の解像度に戻し、再度 `GetDisplays()` を呼び出す (記録: 復帰後の値)

### 期待結果
- 手順 5 の `Width`/`Height` が 1920x1080 (または手順 3 で設定した値) に等しい
- 手順 6 の `Width`/`Height` が 3840x2160 (または手順 1 のベースライン) に等しい
- 解像度変更の前後で `Index` の連番性が保たれる

### 結果記録欄
| 実施日 | 実施者 | ベースライン | 変更後 | 復帰後 | 判定 | 備考 |
| --- | --- | --- | --- | --- | --- | --- |
| 2026-04-25 | _未実施_ | - | - | - | _未実施_ | 自動化セッションでは OS 設定操作不可。実機オペレータによる初回実行待ち |

## シナリオ S-3: DPI スケーリング (Req 4.4 / R-A)

### 目的
FHD パネル (1920x1080) に対し DSR (Dynamic Super Resolution) または Windows カスタムスケーリングで仮想 4K (3840x2160) を適用した場合、`Width=3840`/`Height=2160` が返ることを確認する。設計判断 D-3 / D-4 のとおり、Provider は OS が出力している実モード値を一次真実として返す。

### 前提条件
- 物理パネル: 1920x1080 ネイティブ
- NVIDIA: コントロールパネル → 3D 設定 → DSR 係数で 4.00x を有効化、または
- Intel / AMD / Windows: カスタム解像度 3840x2160 を設定可能なドライバ環境

### 手順
1. NVIDIA コントロールパネルまたは GPU ベンダのツールで DSR / カスタム解像度を有効化する
2. Windows 設定 → ディスプレイで対象ディスプレイの解像度を 3840x2160 に設定する
3. Unity Editor を再起動する (Unity プロセスの DPI awareness がプロセス起動時に確定するため)
4. `GetDisplays()` を呼び出し、対象ディスプレイの `Width`/`Height` を観測する

### 期待結果
- `Width == 3840 && Height == 2160`
- 物理パネル解像度 (1920x1080) ではなく OS が出力している仮想 4K が返ること
- Editor コンソールに `EnumDisplaySettingsW` のエラーログが出ないこと

### 失敗時の調査ポイント
- Unity プロセスが per-monitor DPI aware として起動しているか (`PROCESS_PER_MONITOR_DPI_AWARE`)
- DSR / カスタム解像度が「現在の表示モード」として有効化されているか (Windows 設定上で選択済みか)
- `EnumDisplaySettingsW(ENUM_CURRENT_SETTINGS)` の `dmPelsWidth`/`dmPelsHeight` の生値 (Editor ログで確認)

### 結果記録欄
| 実施日 | 実施者 | 物理パネル | 設定モード | 取得 Width | 取得 Height | 判定 | 備考 |
| --- | --- | --- | --- | --- | --- | --- | --- |
| 2026-04-25 | _未実施_ | - | - | - | - | _未実施_ | 自動化セッションでは GPU ドライバ操作不可。R-A の最重要シナリオなので実機オペレータが必ず実行すること |

## シナリオ S-4: 同名モニタ構成 (Req 3.5 / R-B)

### 目的
同一型番のモニタを 2 台以上接続したとき、`Name` が衝突しても `Index` で区別可能であることを確認する。設計判断 D-5 のとおり Friendly Name に CCD / EDID 解析を適用しないため、Friendly Name 単独では区別不能であることを許容する。

### 前提条件
- 同一型番のモニタを 2 台 (例: 「Dell U2720Q」x2)、または同一の Friendly Name を返す環境

### 手順
1. 同一型番モニタ 2 台を接続する
2. `GetDisplays()` を呼び出し、結果配列の各要素の `Index` と `Name` をメモする
3. `Name` が一致する 2 件 (または全件) があることを確認する
4. `Index` で 0, 1 (および以降の連番) が一意に付与されていることを確認する

### 期待結果
- 同一 `Name` を持つ要素が複数存在しても、`Index` の重複はない
- `Index` で物理ディスプレイを一意に識別できる
- Win32 列挙順に従って 0 始まり連番が付与される

### 結果記録欄
| 実施日 | 実施者 | モニタ型番 | 件数 | Index 重複 | 判定 | 備考 |
| --- | --- | --- | --- | --- | --- | --- |
| 2026-04-25 | _未実施_ | - | - | - | _未実施_ | 同一型番 2 台が無い環境では N/A 判定可。R-B の確認シナリオ |

## 実施記録ガイドライン

- 各シナリオの結果は本ファイルに直接追記する (新しい行を結果欄に追加)
- _未実施_ の行は削除せず履歴として残す。完了後の行は `2026-04-25 / 担当者名 / Pass` のように上書きせず追記する
- 例外発生やログ出力の異常は備考欄に短く記録し、詳細は GitHub Issue または `.kiro/run-tasks.log` 経由で別途トラックする
- 失敗判定が出た場合は `.kiro/specs/display-info-provider/` に課題を起票し、必要に応じて requirements.md / design.md / tasks.md を更新する (Req 11.3)

## 変更履歴

| 日付 | 変更 | 担当 |
| --- | --- | --- |
| 2026-04-25 | 初版。タスク 7.2 によりシナリオ S-1 〜 S-4 の手順と結果欄テンプレートを作成 | 自動化セッション |
| 2026-04-26 | `DisplayInfo` の公開プロパティ名と整合させるため `LogicalIndex` を `Index` に統一 (validate-impl Warning 対応) | 自動化セッション |
