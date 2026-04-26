# Implementation Plan

本タスク計画は、先行 6 spec (`package-foundation` / `display-info-provider` / `spout-sender-integration` / `display-assignment` / `assignment-persistence` / `entry-point-facade`) の実装完了を前提として、`samples-and-docs` 設計書を実行可能な作業単位へ分解したものである。Runtime / Editor コードの変更は一切行わず、`Samples~/` 配下の新規成果物、`package.json` の `samples` 配列追加、`README.md` / `CHANGELOG.md` の本文拡張のみで完結する。依存順に沿って番号付けし、境界が重ならず安全に並列化可能な作業には `(P)` を付した。

## 0. Conventions: リリース前差し替えトークン規約と運用メモ (Task 1.2 で確立)

以降の全タスク (特に 5.1 / 5.2 / 5.3 / 5.4 / 6.1 / 7.2) が参照する差し替えトークンと命名規約をここに明文化する。Requirements 13.1 / 13.4 / 13.5 および design.md `ReleasePlaceholders` (D-12 / D-14) と整合する。

### 差し替え必須トークン (2 種、grep 可能で固定)

| トークン | 用途 | 出現想定箇所 | リリース時の置換先 | 関連要件 |
|---|---|---|---|---|
| `hidano/RuntimeDisplaySelector` | Git URL のリポジトリ所有者 / 名 | `README.md` (Installation 章 / リリース前チェックリスト章)、`CHANGELOG.md` 等で Git URL を引用する場合 | 実 GitHub リポジトリの `<owner>/<repo>` (例: `acme-org/RuntimeDisplaySelector`) | Req 6.5 / 6.8 / 13.1 / 13.4, design.md L489 / L648 / L655 |
| `YYYY-MM-DD` | CHANGELOG 0.1.0 エントリの日付 | `CHANGELOG.md` の `## [0.1.0] - YYYY-MM-DD` 見出し 1 箇所のみ | 実リリース日の ISO 8601 文字列 (例: `2026-05-15`) | Req 10.2 / 13.1 / 13.4, design.md L600 / L625 / L649 / L656 |

両トークンは英数字とハイフンのみで構成し、本 spec が生成する一切の Markdown / JSON / コードコメントにおいて、上記用途以外の文脈 (通常文中、固有名詞、コード例の値、サンプル日付等) で出現させてはならない。これにより `grep -rn "hidano/RuntimeDisplaySelector" ./RuntimeDisplaySelector/Packages/com.hidano.runtime-display-selector/` および `grep -rn "YYYY-MM-DD" ./RuntimeDisplaySelector/Packages/com.hidano.runtime-display-selector/CHANGELOG.md` でリリース前差し替え項目を漏れなく機械的に列挙できることを保証する (Req 13.1, design.md L666)。

### 命名規約

- Git URL のリポジトリ所有者は **小文字** で `hidano/RuntimeDisplaySelector` と表記する。本 spec の README 既存スケルトン (`package-foundation` Req 9 由来) で `Hidano/RuntimeDisplaySelector` (大文字 H) が残存している場合、Task 5.1 の README 拡張時に `hidano/RuntimeDisplaySelector` へ統一する。
- `YYYY-MM-DD` は ISO 8601 形式の **そのままの大文字リテラル** とし、`yyyy-mm-dd` / `YYYY/MM/DD` / `YYYY-MM-DDTHH:MM:SS` 等の派生形は使用しない。CHANGELOG 0.1.0 エントリ以外の日付表現 (例: 設計上の参考日) は `YYYY-MM-DD` 形式 **以外** の表記 (例: 「2026 年 5 月予定」「Q2 リリース」) を用いて衝突を避ける。

### 禁止される曖昧プレースホルダ

差し替え必須項目には次の汎用プレースホルダを **使用しない** (Req 13.4):

- `TBD` / `TBA` / `TODO`
- `XXX` / `FIXME` / `HACK`
- `<owner>/<repo>` のような山括弧抽象表記 (D-14 で実名 `hidano/RuntimeDisplaySelector` 採用に変更済み)

これらは差し替え必須かどうかを `grep` で機械判別できないため、本 spec のリリース前チェックリスト経路に乗らず置換漏れリスクを生む。

### 未確定項目 (差し替え必須ではないが内容が確定していない事項) の表記規約

Req 13.5 に従い、リリース時の差し替え対象 **ではない** が内容が暫定 / 流動的な項目は次の日本語表記で明示し、上記 2 トークンとは明確に区別する:

- **「将来要件」** — v0.1.0 スコープ外で 0.2.0 以降の派生 spec で扱う事項 (例: 英語版 README、OBS シーンコレクション同梱、スクリーンショット素材)。出現想定箇所: README 末尾の関連リンク章、CHANGELOG `Notes` 等。
- **「検証未了」** — 設計上の方針は確定しているが本 spec 完了時点で実機検証が完了していない事項 (例: 特定 Unity マイナーバージョンでの Spout 動作差分、特定 GPU での DPI 仮想化挙動)。出現想定箇所: README FAQ の補足、CHANGELOG `Notes`。

これら 2 表記はリリース時の grep 置換対象から除外され、リリース後のドキュメント追補 / 派生 spec で個別解消する運用とする。

### 後続タスク参照規約

- Task 5.1 (README 概要・インストール章) は Git URL 内に `hidano/RuntimeDisplaySelector` をそのまま埋め込む (本セクション「差し替え必須トークン」表に従う)。
- Task 5.4 (リリース前差し替えチェックリスト章) は本セクションを README 内に移植する形で `## リリース前差し替えチェックリスト (メンテナ向け)` 章を構築し、grep コマンド例を併記する。
- Task 6.1 (CHANGELOG 0.1.0 エントリ) は見出しを `## [0.1.0] - YYYY-MM-DD` とし、`YYYY-MM-DD` をリテラルのまま残す。CHANGELOG 内で `YYYY-MM-DD` が他箇所に出現してはならない。
- Task 7.2 (ドキュメント整合性検証) は本セクションのトークン定義を基準に grep 件数照合を行う。

## 1. Foundation: Samples ディレクトリとリリースマーカー規約の整備

- [ ] 1.1 `Samples~/` 隠蔽ディレクトリと 3 サンプル用サブディレクトリを作成する
  - パッケージルート直下に末尾チルダ付きの `Samples~/` ディレクトリを新設し、UPM 自動 import の対象外となることを確保する
  - 配下に `Minimal/Scenes/`, `SplitView/Scenes/`, `RuntimeSwitching/Scenes/`, `RuntimeSwitching/Scripts/` の各サブディレクトリを作成し、後続タスクの配置先を確定させる
  - `Runtime/Samples/` など Runtime アセンブリ配下や `Assets/` にサンプル成果物を一切置かないこと、および `Samples/` (末尾チルダなし) を使用しないことを確認する
  - 完了時点で `Samples~/` 配下に上記 4 サブディレクトリが存在し、空ディレクトリ保持用の `.gitkeep` が配置されている (ファイル追加前のコミットを許容する)
  - _Requirements: 1.1, 1.2, 1.5, 1.7, 11.1, 11.2, 12.7_

- [ ] 1.2 リリース前差し替えトークン規約と運用メモを確立する
  - 本 spec 全体で使用する 2 つの grep 可能なプレースホルダを `hidano/RuntimeDisplaySelector` (Git URL 用) と `YYYY-MM-DD` (CHANGELOG 日付用) に固定し、以降の README / CHANGELOG 執筆ですべて統一的に使用する方針を確立する
  - 曖昧な汎用プレースホルダ (`TBD` / `XXX` / `FIXME` 等) を差し替え必須項目には使用せず、将来要件 / 検証未了は日本語表記で明示的に区別する運用を決定する
  - 完了時点で、後続タスクが参照する差し替えトークン 2 種と命名規約が本タスク計画書または README の下書きメモに明文化されている
  - _Requirements: 13.1, 13.4, 13.5_

## 2. Core: 3 サンプルシーンとグルースクリプトの作成

- [ ] 2.1 (P) Minimal サンプルシーンを作成する
  - `Samples~/Minimal/Scenes/Minimal.unity` を YAML 形式で作成し、Main Camera (tag = MainCamera) + 識別用 Cube + Directional Light + `Runtime/Prefabs/RuntimeDisplaySelector.prefab` のインスタンスの 4 ルート GameObject を配置する
  - Prefab インスタンスの `InitialAssignments` に 1 エントリ (camera = Main Camera / displayIndex = 0 / useViewportRect = false / viewportRect = Rect(0,0,1,1)) を Inspector 設定として保存する
  - シーンを開いた状態で Play Mode に入り、受信側アプリで既定センダー名 `RuntimeDisplaySelector_Display_0` を選択するだけで映像が届くことを手動確認する
  - サンプル内に新規 Runtime 公開 API を持つ C# スクリプトは一切追加しない
  - `.unity` と `.meta` が GUID 固定のままリポジトリへコミットできる状態になっていることを確認する
  - _Requirements: 2.1, 2.2, 2.3, 2.4, 2.7, 12.5, 12.7_
  - _Boundary: MinimalSample_

- [ ] 2.2 (P) SplitView サンプルシーンを作成する
  - `Samples~/SplitView/Scenes/SplitView.unity` を作成し、Camera A (青背景) / Camera B (赤背景) / Directional Light / Scene Content / `RuntimeDisplaySelector` Prefab インスタンスの 5 ルート GameObject を配置する
  - Prefab インスタンスの `InitialAssignments` に 2 エントリを設定する: (Camera A, displayIndex = 0, useViewportRect = true, viewportRect = Rect(0, 0, 0.5, 1)) / (Camera B, displayIndex = 0, useViewportRect = true, viewportRect = Rect(0.5, 0, 0.5, 1))
  - Play Mode 起動後に `RuntimeDisplaySelector_Display_0` を受信すると左右分割された単一センダー映像が届くことを手動確認する
  - Camera モードで同一 Camera の複数論理番号ミラー送出と ViewportRect 分割を併用する構成は成立しないという注意を、後続の README 執筆で参照できるようシーン備考に記録する
  - _Requirements: 3.1, 3.2, 3.3, 3.4, 3.7, 12.5, 12.7_
  - _Boundary: SplitViewSample_

- [ ] 2.3 RuntimeSwitching グルースクリプトの TDD ベース実装
  - `Samples~/RuntimeSwitching/Scripts/RuntimeSwitchingDemo.cs` を `Hidano.RuntimeDisplaySelector.Samples.RuntimeSwitching` 名前空間の `sealed class : MonoBehaviour` として作成する
  - `Camera cameraA` / `Camera cameraB` を `[SerializeField]` で公開し、`Update()` 内で `KeyCode.Alpha1` 〜 `Alpha5` の 5 キーを Input Manager (`Input.GetKeyDown`) で拾い、`RuntimeDisplaySelector.Current` 経由で `AssignCamera` / `UnassignDisplay` / `SaveAssignments` / `RestoreAssignments` を呼び出すロジックを実装する (`Current == null` や `cameraA` / `cameraB` 未設定時は `Debug.LogWarning` でスキップ)
  - テスト方針として、公開 API シグネチャと key-to-API 対応表 (Alpha1→AssignCamera(A,1,null) / Alpha2→AssignCamera(B,0,null) / Alpha3→UnassignDisplay(0)+UnassignDisplay(1) / Alpha4→SaveAssignments(null) / Alpha5→RestoreAssignments(null)) を事前テーブルとして固定し、実装後に全分岐が当該テーブル通りにモック `RuntimeDisplaySelector.Current` を呼び出すことを Debug ログ目視または EditMode コンパイル確認で検証する (Runtime 自動テスト資産は後続 spec 責務、本タスクでは未導入)
  - Klak.Spout / UnityEditor / Win32 P/Invoke への参照を一切含まず、`Hidano.RuntimeDisplaySelector` 公開 API のみで構成されていることを `grep` で確認する
  - 新規の Runtime 公開 API / 抽象インターフェースを追加しないこと (本スクリプトは `Samples~/` 配下でアセンブリコンパイル対象外)
  - _Requirements: 4.3, 4.4, 4.5, 12.2, 12.3, 12.4, 12.7_
  - _Boundary: RuntimeSwitchingSample_

- [ ] 2.4 RuntimeSwitching サンプルシーンを作成し、グルースクリプトを結線する
  - `Samples~/RuntimeSwitching/Scenes/RuntimeSwitching.unity` を作成し、Camera A / Camera B / Directional Light / Scene Content / `RuntimeDisplaySelector` Prefab インスタンス / `RuntimeSwitchingDemo` 空 GameObject の 6 ルートを配置する
  - Prefab インスタンスの `InitialAssignments` に (Camera A, displayIndex = 0, useViewportRect = false) / (Camera B, displayIndex = 1, useViewportRect = false) の 2 エントリを設定する
  - `RuntimeSwitchingDemo` GameObject に前タスクで実装した `RuntimeSwitchingDemo` MonoBehaviour を attach し、`cameraA` / `cameraB` フィールドをシーン内 2 Camera に Inspector で結線する
  - Play Mode 起動後にキー 1 / 2 / 3 / 4 / 5 をそれぞれ押下し、Unity Console に対応する Facade API 呼び出しのログが記録され、Display 1 未存在環境では `InvalidDisplayIndexException` が Facade 経由で LogError として出力されるだけでシーンが停止しないことを手動確認する
  - uGUI / UI Toolkit / TextMeshPro に依存する UI を一切追加しない
  - _Requirements: 4.1, 4.2, 4.7, 12.5_
  - _Boundary: RuntimeSwitchingSample_
  - _Depends: 2.3_

## 3. Core: 各サンプル専用 README の作成

- [ ] 3.1 (P) Minimal サンプル専用 README を作成する
  - `Samples~/Minimal/README.md` を UTF-8 / LF / BOM なしの日本語 Markdown で作成する
  - 最低 4 節を配置する: (a) サンプル目的 (1 〜 2 文で「Camera 1 つを論理ディスプレイ 0 にアサインする最小動作確認」と記述)、(b) 実行手順 (`Minimal.unity` を開く → Play Mode → 受信アプリで `RuntimeDisplaySelector_Display_0` 選択)、(c) 想定 Display 数 (1)、(d) 関連 FR (FR-02 / FR-12) と関連 spec (entry-point-facade Req 9) へのリンク
  - 前提条件として本パッケージが正しくインストールされていることおよび `Runtime/Prefabs/RuntimeDisplaySelector.prefab` が UPM 経由で解決されていることを明記する
  - パッケージルート README の受信側セットアップ章への短いポインタのみを含め、OBS / TouchDesigner の詳細手順を重複記述しないこと
  - _Requirements: 9.1, 9.2, 9.4, 9.5, 9.6, 11.1, 11.2, 11.4_
  - _Boundary: MinimalSample_
  - _Depends: 2.1_

- [ ] 3.2 (P) SplitView サンプル専用 README を作成する
  - `Samples~/SplitView/README.md` を作成し、最低 4 節 (目的: FR-06 分割表示の最小デモ / 実行手順 / 想定 Display 数: 1 / 関連 FR: FR-05 / FR-06 / FR-12 と関連 spec: display-assignment Req 4.7 / Req 7.7) を配置する
  - Inspector 上で `InitialAssignments[i].viewportRect` を編集することで分割構成を変更できる手順を追記する
  - 「同一 Camera を複数論理番号にミラー送出しつつ ViewportRect 分割する構成は成立しない。`display-assignment` Req 4.7 / Req 7.7 を参照」の注意文を 1 段落で明記する
  - Play 停止後に Camera.rect が Inspector 値に復元されない場合は手動で 0,0,1,1 に戻す運用メモを短く記載する
  - _Requirements: 3.5, 3.6, 3.7, 9.1, 9.2, 9.4, 9.5, 9.6, 11.1, 11.2, 11.4_
  - _Boundary: SplitViewSample_
  - _Depends: 2.2_

- [ ] 3.3 (P) RuntimeSwitching サンプル専用 README を作成する
  - `Samples~/RuntimeSwitching/README.md` を作成し、最低 4 節 (目的 / 実行手順 / 想定 Display 数: 2 推奨 / 関連 FR: FR-02 / FR-03 / FR-05 / FR-07 / FR-08 と関連 spec: entry-point-facade Req 4 / Req 7.6) を配置する
  - キー操作と API 呼び出しの対応表 (Alpha1 / Alpha2 / Alpha3 / Alpha4 / Alpha5 の 5 行 × 「キー」「API 呼び出し」「期待される動作」の 3 列) を Markdown テーブルで記載する
  - Save / Restore JSON ファイルの既定パス (`StreamingAssets/runtime-display-selector.json`、`assignment-persistence` Req 3.2 / D-4) を明記し、手編集や `persistentDataPath` 切替は FAQ 章を参照する旨のポインタのみ持つ
  - Display 1 未存在環境でのフォールバック挙動 (`InvalidDisplayIndexException` が LogError として記録されシーン継続) を「想定 Display 数」節の補足として明記する
  - _Requirements: 4.6, 9.1, 9.2, 9.3, 9.4, 9.5, 9.6, 11.1, 11.2, 11.4_
  - _Boundary: RuntimeSwitchingSample_
  - _Depends: 2.3, 2.4_

## 4. Integration: パッケージ `package.json` への `samples` 配列追加

- [ ] 4.1 `package.json` に `samples` 配列を追加する
  - 既存 `package.json` (`package-foundation` Req 1 所有) のトップレベルに `samples` 配列を追加し、`name` / `version` / `unity` / `dependencies` / `displayName` / `description` / `author` / `license` / `keywords` など既存フィールドを一切変更しないことを `diff` で確認する
  - 配列に 3 エントリを Minimal → SplitView → RuntimeSwitching の順で配置し、各エントリは `displayName` (例: `"Minimal Display Assignment"` / `"Split View (Multiple Cameras)"` / `"Runtime Switching (API)"`) / `description` (1 文、日本語) / `path` (`Samples~/Minimal` / `Samples~/SplitView` / `Samples~/RuntimeSwitching`) の 3 フィールドを持つ
  - 各 `path` が前段タスクで実在させた `Samples~/{SampleDir}/` に解決できることを確認する
  - Unity Editor で Package Manager UI を開き、対象パッケージの「Samples」タブに 3 エントリが宣言順で可読名表示され、各行で「Import into Project」ボタンが有効になっていることを目視確認する
  - JSON は UTF-8 / LF / BOM なし / 末尾改行 1 つ / インデント統一の Unity UPM 標準に揃える
  - _Requirements: 1.3, 1.4, 2.6, 3.6, 4.7, 5.1, 5.2, 5.3, 5.4, 5.5, 5.6, 12.5_
  - _Boundary: SamplesManifestEntries_
  - _Depends: 2.1, 2.2, 2.4_

## 5. Integration: パッケージルート README の本文執筆

- [ ] 5.1 README の概要・インストール・依存関係・ライセンス章を執筆する
  - `package-foundation` Req 9 が配置したスケルトン `README.md` を日本語で拡張し、最上段に `# RuntimeDisplaySelector` タイトルと `> This package is currently documented in Japanese only.` の英語 blockquote を 1 行配置する
  - 概要節に (a) パッケージ名 `com.hidano.runtime-display-selector`、(b) 目的、(c) 対応 Unity バージョン 6.3 / URP、(d) 対応プラットフォーム Windows x86/x64 Standalone + Editor Play Mode を箇条書きで記述する
  - インストール章に 3 節を配置する: (1) Keijiro scoped registry 追加手順 (`https://registry.npmjs.com`, scope `jp.keijiro`) と `Packages/manifest.json` `scopedRegistries` エントリ例、(2) Git URL 方式 (`https://github.com/hidano/RuntimeDisplaySelector.git?path=RuntimeDisplaySelector/Packages/com.hidano.runtime-display-selector` を UPM「Add package from git URL」で指定、`#{tag}` / `#{commit}` pinning 例も併記)、(3) `manifest.json` への直接記述例
  - 依存関係節に URP / `jp.keijiro.klak.spout` 2.0.6 以上 / `com.unity.nuget.newtonsoft-json` 3.2.1 以上 の 3 依存と各取得元を Markdown 表で列挙する
  - ライセンス節は MIT 配布である旨を 1 〜 2 文で明記し、パッケージルート `LICENSE` ファイルへの相対リンクを張る
  - Git URL 内の `hidano/RuntimeDisplaySelector` をそのまま記述し、Task 1.2 で確立したトークン規約に従う
  - _Requirements: 6.1, 6.2, 6.3, 6.4, 6.5, 6.6, 6.7, 6.8, 6.9, 11.1, 11.2, 11.3, 11.4, 13.1, 13.4_
  - _Boundary: ReadmeOverview_

- [ ] 5.2 README の受信側セットアップ章を執筆する
  - インストール章と FAQ 章の間に `## 受信側アプリケーションのセットアップ` 章を挿入する
  - `### OBS Studio + obs-spout2-plugin` サブ節で、前提プラグイン `obs-spout2-plugin` v1.9.0 以上 (公式配布 URL `https://github.com/Off-World-Live/obs-spout2-plugin` をリンク) と手順 5 項目 (プラグイン導入 / ソースに `Spout2 Capture` 追加 / センダー名 `RuntimeDisplaySelector_Display_{index}` 選択 / プレビュー右クリック → 全画面プロジェクタ → 対象ディスプレイ選択 / 配信・録画との統合ノート) を記述する
  - `### TouchDesigner` サブ節で、推奨バージョン (2023 系以降) と手順 4 項目 (Spout In TOP 追加 / Sender Name 設定 / Perform モード有効化と対象ディスプレイ指定 / 複数センダー受信時のレイヤ合成・Projection Mapping への言及) を記述する
  - `### 複数ディスプレイ運用時の推奨シーン構成例` サブ節で、Unity 側 Display 0/1/2 → OBS 3 インスタンスまたは TouchDesigner 3 Spout In TOP → 物理ディスプレイ 1/2/3 全画面プロジェクタ出力の 1 構成例を具体的に記述する
  - `### 解像度・色空間・アルファ扱い` サブ節で、R8G8B8A8 UNorm 固定 / HDR・10bit 非対応 / アルファ出力は Texture モード + URP Alpha Output 推奨 / 受信側 sRGB 色空間前提 の 4 点を箇条書きで記述する
  - `### 注意: 受信側のディスプレイ割り当ては本パッケージの管理範囲外` 節を 1 段落で明記し、`### 動作保証対象外だが利用可能な他 Spout 対応アプリ` 節に Resolume / MadMapper / vvvv / Notch を列挙して保証対象外である旨を明記する
  - OBS シーンコレクション / TouchDesigner `.toe` ファイルは同梱しないことを念押しする
  - _Requirements: 7.1, 7.2, 7.3, 7.4, 7.5, 7.6, 7.7, 7.8, 11.4, 12.6, 12.8_
  - _Boundary: ReadmeReceiverSetup_
  - _Depends: 5.1_

- [ ] 5.3 README の FAQ / Troubleshooting 章を執筆する
  - README 末尾寄りに `## FAQ / Troubleshooting` 章を配置し、各項目を (a) 症状 / 状況、(b) 原因、(c) 対処手順、(d) 関連する上流 spec / 要件への参照 の 4 要素で統一フォーマット記述する
  - 項目 1 「StreamingAssets 配下への書き込みに失敗する」: Program Files 配下での Save 時 LogError の症状、`StreamingAssets` 読み取り専用設計が原因、`AssignmentFilePath` に `Application.persistentDataPath` 配下絶対パスを指定する対処、参照先 `assignment-persistence` Req 3.2 / D-4 / FR-09 を記述する
  - 項目 2 「DPI 非 aware 環境で DisplayInfo.Width/Height が物理解像度と異なる」: FHD パネル + 4K DSR で Width=1920 が返る症状、Unity プロセスが per-monitor DPI aware でないことが原因、Player Settings / アプリマニフェスト編集による対処、参照先 `display-info-provider` Req 4 / D-3 / D-4 / R-C を記述する
  - 項目 3 「兄弟 Camera の動的増減で JSON 復元時に対象 Camera が見つからない」: LogWarning「対応する Camera が見つからない CameraPath: ...」の症状、保存時と復元時の兄弟インデックス乖離が原因、JSON `CameraPath` フィールドを実シーン状態に合わせて手編集する 1 行例、参照先 `display-assignment` Req 9.4 / Req 9.7 および `assignment-persistence` R-C を記述する
  - 項目 4 「他 Unity アプリ / 他プロセスとの Spout センダー名衝突が疑われる」: 受信側に意図しないセンダー名が見える症状、本パッケージは衝突を検知しない方針が原因、受信側アプリ (OBS `Spout2 Capture` / TouchDesigner Spout In TOP) でのセンダー名一覧確認と `SenderNamingPolicy` プリフィックス上書き手順、参照先 `spout-sender-integration` D-7 / `package-foundation` Req 8 / `entry-point-facade` Req 7.2 を記述する
  - 未確定情報を含める場合は「将来要件」または「検証未了」と日本語で明示的に表記し、リリース差し替え項目と区別する
  - _Requirements: 8.1, 8.2, 8.3, 8.4, 8.5, 8.6, 8.7, 11.1, 11.2, 11.4, 13.5_
  - _Boundary: ReadmeFaq_
  - _Depends: 5.2_

- [ ] 5.4 README 末尾にリリース前差し替えチェックリストを配置する
  - FAQ 章の後に `## リリース前差し替えチェックリスト (メンテナ向け)` セクションを配置し、`hidano/RuntimeDisplaySelector` → 実 GitHub リポジトリ所有者 / 名、`YYYY-MM-DD` (CHANGELOG.md 内) → 実リリース日 (ISO 8601) の 2 項目を grep 対象トークンとして明記する
  - リリース時に `grep -rn "hidano/RuntimeDisplaySelector" ./RuntimeDisplaySelector/Packages/com.hidano.runtime-display-selector/` で出現箇所を網羅確認し一括置換する手順を記述する
  - 曖昧表記 (`TBD` / `XXX` / `FIXME`) を差し替え項目に使用しないこと、および将来要件 / 検証未了は日本語で区別明記する運用を再掲する
  - _Requirements: 13.1, 13.2, 13.3, 13.4, 13.5_
  - _Boundary: ReleasePlaceholders_
  - _Depends: 5.3_

## 6. Integration: CHANGELOG.md の 0.1.0 初版エントリ確定

- [ ] 6.1 CHANGELOG.md に 0.1.0 初版エントリを記述する
  - `package-foundation` Req 9.4 / 9.5 が配置したスケルトン `CHANGELOG.md` に Keep a Changelog v1.1.0 形式で 0.1.0 エントリを追加する
  - 見出しは `## [0.1.0] - YYYY-MM-DD` とし、`YYYY-MM-DD` プレースホルダをリリース時 grep 置換用トークンとして意図的に残す
  - `### Added` セクションに 6 spec + 本 spec の主要成果物を 1 〜 3 件ずつ列挙し、各項目末尾に親要求定義書 FR-xx を併記する (例: IDisplayInfoProvider 抽象層 / Win32DisplayInfoProvider / KlakSpoutSenderStore / DisplayAssigner / JsonAssignmentStore / RuntimeDisplaySelector Facade + Prefab + Current static + 多重配置検知 / 3 サンプル / 受信側セットアップ README / FAQ Troubleshooting)
  - `### Dependencies` セクションに Unity 6.3 / URP 要件、`jp.keijiro.klak.spout` 2.0.6 以上、`com.unity.nuget.newtonsoft-json` 3.2.1 以上 の 3 依存を明示する
  - `### License` セクションに MIT License 配布である旨を `package-foundation` D-8 / Req 9.6 〜 9.8 と整合する形で明記する
  - `Changed` / `Fixed` / `Deprecated` / `Removed` / `Security` は該当項目がないため省略し、`Added` → (任意順) のセクション順序厳守を維持する
  - `CHANGELOG.md` 内で `0.1.0` の記述が `package.json` の `version` フィールド値と完全一致することを確認する
  - 本 spec 完了時点では `YYYY-MM-DD` をそのまま残し、リリースコミット直前に実日付へ差し替える運用を README リリース前チェックリストと整合させる
  - _Requirements: 10.1, 10.2, 10.3, 10.4, 10.5, 10.6, 10.7, 10.8, 10.9, 11.1, 11.2, 11.4, 11.5, 13.1, 13.4_
  - _Boundary: ChangelogV010Entry_
  - _Depends: 4.1, 5.4_

## 7. Validation: パッケージ全体の手動検証と境界遵守確認

- [x] 7.1 UPM Samples import 動作と受信側動作を手動検証する
  - クリーンな Unity 6.3 プロジェクトに本パッケージを Git URL で追加し、Package Manager UI の Samples タブに Minimal / SplitView / RuntimeSwitching が宣言順で表示され可読名になっていることを確認する
  - 3 サンプルを順に「Import into Project」し、`Assets/Samples/com.hidano.runtime-display-selector/0.1.0/{SampleDir}/` に展開されることを確認する
  - Minimal を Play Mode で実行し受信側アプリ (OBS または TouchDesigner) で `RuntimeDisplaySelector_Display_0` を受信できることを確認する
  - SplitView を Play Mode で実行し `RuntimeDisplaySelector_Display_0` に左右分割合成映像が届くことを確認する
  - RuntimeSwitching を Play Mode で実行し、キー 1 / 2 / 3 / 4 / 5 に対応する Facade API 呼び出しが Unity Console に反映され、Display アサインが動的に切替わることを確認する
  - _Requirements: 1.4, 1.7, 2.4, 3.4, 4.2, 4.7_

- [ ] 7.2 ドキュメント整合性とリリースマーカーを検証する
  - README 冒頭のインストール手順のみで別環境のクリーン Unity プロジェクトに本パッケージを追加できることを実機で確認する
  - FAQ 4 項目が `assignment-persistence` R-A / `display-info-provider` R-C / `display-assignment` Req 9.4 / `spout-sender-integration` D-7 を 1:1 でカバーしていることを各 spec へのリンクで照合する
  - CHANGELOG 0.1.0 エントリが親要求定義書 8 節 (初版提供範囲表 FR-01 〜 FR-18) を網羅していることを照合する
  - `grep -rn "hidano/RuntimeDisplaySelector" ./RuntimeDisplaySelector/Packages/com.hidano.runtime-display-selector/` で出現箇所が README 冒頭のリリース前チェックリストに列挙した件数と一致することを確認する
  - `grep -rn "YYYY-MM-DD" ./RuntimeDisplaySelector/Packages/com.hidano.runtime-display-selector/CHANGELOG.md` で 0.1.0 エントリの日付 1 箇所のみヒットすることを確認する
  - `package.json` の `version` と CHANGELOG 最新エントリが `0.1.0` で一致していることを確認する
  - _Requirements: 5.5, 10.8, 10.9, 11.5, 13.1, 13.2, 13.3, 13.4_

- [ ] 7.3 スコープ境界と外部配布制約の遵守を確認する
  - `Samples~/` 配下のすべての `.cs` ファイルが `using Klak.Spout;` / `using UnityEditor;` / Win32 P/Invoke (`[DllImport(...)]`) を含まず、`Hidano.RuntimeDisplaySelector` 公開 API のみを参照することを `grep` で確認する
  - 本 spec の変更が Runtime / Editor アセンブリ内のコードおよび `Runtime/Prefabs/RuntimeDisplaySelector.prefab` を一切変更していないこと、および `LICENSE` ファイルを新設していないことを `git diff` で確認する
  - OBS Studio / TouchDesigner / `obs-spout2-plugin` 本体バイナリ / インストーラ / ライセンス / OBS シーンコレクション (`.json`) / TouchDesigner `.toe` ファイル / 英語版完全ドキュメントが成果物に含まれていないことを確認する
  - サンプルシーン内 Prefab 参照が `Packages/com.hidano.runtime-display-selector/Runtime/Prefabs/RuntimeDisplaySelector.prefab` の GUID にミス参照なく解決されていることを、Prefab を含む 3 シーン全てで確認する
  - _Requirements: 1.6, 12.1, 12.2, 12.3, 12.4, 12.5, 12.6, 12.7, 12.8, 12.9, 12.10_
