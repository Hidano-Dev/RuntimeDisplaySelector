# Design Document — samples-and-docs

## Overview

**Purpose**: 本 spec は、先行する 6 spec (`package-foundation`, `display-info-provider`, `spout-sender-integration`, `display-assignment`, `assignment-persistence`, `entry-point-facade`) が確立した成果物を、実際の利用者が UPM 経由で取り込み、動作確認し、運用するための「サンプル群 + 利用者向けドキュメント」として整備する最終層である。

**Users**: (1) UPM 経由で本パッケージを初導入する Unity 開発者、(2) OBS Studio / TouchDesigner などの受信側アプリとの統合を検証する映像エンジニア、(3) StreamingAssets 書込失敗・DPI 非 aware・兄弟 Camera インデックス揺れ・センダー名衝突などの現場問題に遭遇した運用者。

**Impact**: 本 spec は既存パッケージに新規 Runtime API / 抽象 / Prefab を導入しない。`Samples~/` ディレクトリ、`package.json` の `samples` 配列、`README.md` / `CHANGELOG.md` の内容拡張のみによって成立する「純粋なドキュメント・サンプル層」として、v0.1.0 リリースを利用者に開放可能な状態へ仕上げる。

### Goals
- UPM Samples 機構 (`Samples~/` + `package.json` `samples` 配列) による 3 サンプル (Minimal / SplitView / RuntimeSwitching) の配布
- パッケージルート `README.md` に概要 / インストール / 受信側セットアップ / FAQ の 4 章を整備
- パッケージルート `CHANGELOG.md` の 0.1.0 初版エントリを完成
- 上流 spec の R-* / D-* として積み残されたリスクを FAQ / Troubleshooting に落とし込む
- リリース前の差し替え必須項目 (`hidano/RuntimeDisplaySelector`, `YYYY-MM-DD`) を grep 可能なマーカーとして埋め込む

### Non-Goals
- 新規 Runtime 公開 API / 抽象インターフェース / Prefab の導入 (既存 spec 責務)
- OBS Studio / TouchDesigner 本体 / `obs-spout2-plugin` の配布・インストーラ同梱
- OBS シーンコレクション (`.json`) / TouchDesigner `.toe` 参考ファイル配布 (親要求定義書 9 節「今後の検討事項」)
- 英語版 README の完全提供 (v0.1.x 以降の将来要件、D-15)
- スクリーンショット / PV 動画の必須化 (FR-12 ノートで任意扱い、D-7)
- macOS / Linux / モバイル向け受信側手順
- 自動テスト / CI / `.github/workflows` の整備

## Boundary Commitments

### This Spec Owns
- `Samples~/` ディレクトリ配下の全成果物 (3 サンプルシーン、MonoBehaviour グルースクリプト、サンプル専用 README、補助アセット)
- `package.json` の `samples` 配列エントリ (既存フィールドは `package-foundation` 所有、本 spec は `samples` 配列のみ追加)
- `README.md` の本文 (`package-foundation` が提供したスケルトンを本 spec で完成)
- `CHANGELOG.md` の 0.1.0 エントリ本文 (`package-foundation` が提供したスケルトンを本 spec で完成)
- リリース前差し替え項目のマーキング方針 (`hidano/RuntimeDisplaySelector`, `YYYY-MM-DD`)

### Out of Boundary
- Runtime / Editor アセンブリ内のコード (C# スクリプトはサンプルグルースクリプトのみ、かつ `Samples~/` 配下)
- `LICENSE` ファイル本体 (`package-foundation` D-8 / Req 9.6 が所有)
- `Runtime/Prefabs/RuntimeDisplaySelector.prefab` アセット本体 (`entry-point-facade` Req 2 が所有、サンプルシーンは参照のみ)
- `package.json` の `name` / `version` / `unity` / `dependencies` / `displayName` / `description` / `author` / `license` フィールド (`package-foundation` Req 1 が所有)
- 各具象実装 (`Win32DisplayInfoProvider`, `KlakSpoutSenderStore`, `DisplayAssigner`, `JsonAssignmentStore`) のロジック
- Facade API (`RuntimeDisplaySelector.Current`, `AssignCamera`, `UnassignDisplay`, `SaveAssignments`, `RestoreAssignments`) の定義 (`entry-point-facade` Req 4 / Req 7 が所有、サンプルは利用者として呼び出すのみ)
- 受信側アプリ (OBS / TouchDesigner) 本体およびプラグインの配布 / ライセンス

### Allowed Dependencies
- **Upstream specs (完了前提)**:
  - `package-foundation` Req 1 (`package.json` の本体フィールド) / Req 9 (README / CHANGELOG / LICENSE スケルトン) / Req 11 (配布レイアウト)
  - `entry-point-facade` Req 2 (Prefab 配布) / Req 4 (`Current` static アクセサ) / Req 7 (公開 API メソッド群) / Req 9 (InitialAssignments)
  - `display-info-provider` Req 4 / D-3 / D-4 (DPI awareness 方針、FAQ 参照)
  - `display-assignment` Req 9 (CameraPath 規則、FAQ 参照) / Req 4.7 / Req 7.7 (Camera モードのミラー送出制約、SplitView README 注意喚起)
  - `assignment-persistence` Req 3.2 / D-4 / R-A / R-C (StreamingAssets / persistentDataPath 切替、FAQ 参照)
  - `spout-sender-integration` Req 8 (R8G8B8A8 UNorm / アルファ扱い、README 注意喚起) / D-7 (衝突非検知方針、FAQ 参照)
- **Shared infrastructure**: Unity Package Manager の Samples 機構仕様 (`Samples~/` 隠蔽、`samples` 配列展開パス)
- **制約**: サンプルコードは `Hidano.RuntimeDisplaySelector` 名前空間の公開 API のみを利用する。`Klak.Spout` / `UnityEditor` / Win32 P/Invoke への直接参照は禁止。

### Revalidation Triggers
以下の変更が発生した場合、本 spec の成果物を再検証する必要がある。

- `entry-point-facade` の Facade クラス名 / public API シグネチャの変更 → サンプルコードと README のコード例を更新
- `package-foundation` Req 8.2 の `SenderNamingPolicy` 既定プリフィックス文字列の確定 (現在 `RuntimeDisplaySelector_Display_` 相当として仮置き) → README「受信側セットアップ」章のセンダー名例の更新
- `display-assignment` Req 9 の CameraPath エッジケース規則の変更 → FAQ「兄弟 Camera インデックス揺れ」項目の手編集例の更新
- `assignment-persistence` D-3 の既定保存先パス / ファイル名の変更 → RuntimeSwitching README / FAQ のパス記述更新
- `package.json` の `unity` フィールド値 (`6000.3` 相当) の最終確定 → README「対応 Unity バージョン」節の更新
- OBS Studio / TouchDesigner / `obs-spout2-plugin` の主要 UI 変更 (メニュー名 / ダイアログ項目) → 受信側セットアップ章の対応手順更新 (R-A)
- `obs-spout2-plugin` v1.9.0 / TouchDesigner 2023 系 の pin バージョン (D-9 / D-10) の変更

## Architecture

### Existing Architecture Analysis

本 spec は既存 6 spec が確立したパッケージ構造 (`package-foundation` D-4 で pin された `RuntimeDisplaySelector/Packages/com.hidano.runtime-display-selector/` を package root とする UPM レイアウト) に、`Samples~/` ディレクトリおよび既存ファイル (`package.json` / `README.md` / `CHANGELOG.md`) への追加書き込みのみで成立する。以下の境界を尊重する。

- **コアロジック層 / Spout 管理層** (`package-foundation` Req 10 のピュア C# 原則) には一切触れない
- **Prefab + MonoBehaviour 層** (`entry-point-facade`) の Prefab アセット本体を再定義しない (D-4: サンプルシーンはインスタンス参照のみ)
- **Runtime / Editor アセンブリ境界** (`package-foundation` Req 2) を越えない (サンプルスクリプトは `Samples~/` 配下で独立スクリプトとして存在し、Runtime アセンブリに混入しない — UPM 仕様により `Samples~/` はアセンブリコンパイル対象外)

### Architecture Pattern & Boundary Map

```mermaid
graph TB
    subgraph PackageRoot[com.hidano.runtime-display-selector]
        PackageJson[package.json samples field]
        Readme[README.md]
        Changelog[CHANGELOG.md]
        License[LICENSE owned by package-foundation]
        subgraph Runtime[Runtime existing]
            Prefab[RuntimeDisplaySelector.prefab]
            FacadeApi[RuntimeDisplaySelector Facade]
        end
        subgraph SamplesDir[Samples hidden dir]
            Minimal[Minimal]
            SplitView[SplitView]
            RuntimeSwitching[RuntimeSwitching]
        end
    end
    subgraph UserProject[User Unity Project Assets Samples]
        MinimalImported[Imported Minimal]
        SplitImported[Imported SplitView]
        RuntimeSwitchingImported[Imported RuntimeSwitching]
    end
    PackageJson --> SamplesDir
    Minimal -.references.-> Prefab
    SplitView -.references.-> Prefab
    RuntimeSwitching -.references.-> Prefab
    RuntimeSwitching -.calls api.-> FacadeApi
    SamplesDir -- UPM Import into Project --> UserProject
    Readme --> License
```

**Architecture Integration**:
- **Selected pattern**: UPM Samples 配布パターン (Unity 公式機構)。本 spec は独自配布機構を導入せず、Unity Package Manager 標準の `Samples~/` 隠蔽ディレクトリ + `package.json` `samples` 配列 + 「Import into Project」による選択的展開 に準拠する (D-1)。
- **Domain boundaries**: (a) パッケージメタデータ (`package.json` の `samples` 配列)、(b) パッケージドキュメント (`README.md` / `CHANGELOG.md`)、(c) サンプル成果物 (`Samples~/` 配下) の 3 ドメインに分離する。各ドメインは他ドメインのファイルに書き込まない。
- **Existing patterns preserved**: `package-foundation` の UPM 標準レイアウト / Runtime・Editor アセンブリ分離 / ピュア C# 原則、`entry-point-facade` の Prefab 正本の単一性。
- **New components rationale**: サンプルシーン + MonoBehaviour グルースクリプトは Unity Package Manager UI からの個別 import を通じて初めて利用者プロジェクトへ展開されるため、パッケージの通常コンパイル対象外として `Samples~/` に隔離する。
- **Steering compliance**: `.kiro/steering/` は空であるため、プロジェクト指針は `CLAUDE.md` (プロジェクト) + 親要求定義書 + 上流 spec の D 決定を一次ソースとする。日本語記述 (`spec.json.language = "ja"`) を全 Markdown に適用。

### Technology Stack

| Layer | Choice / Version | Role in Feature | Notes |
|-------|------------------|-----------------|-------|
| Package Metadata | UPM `package.json` spec | `samples` 配列による 3 サンプル宣言 | 既存フィールドは `package-foundation` Req 1 が所有。本 spec は `samples` 配列のみ追加。 |
| Sample Distribution | Unity UPM Samples 機構 (`Samples~/` ディレクトリ) | 自動 import から隠蔽しつつ Package Manager UI から選択的 import を可能にする | Unity 6.3 で標準機能。末尾チルダ `~` が隠蔽トリガ。 |
| Scene Format | Unity `.unity` シーン (YAML テキスト) + `.meta` ファイル | 3 サンプルシーン (Minimal / SplitView / RuntimeSwitching) の保存 | D-16: バイナリ形式は採用しない (Git diff 親和性)。 |
| Sample Scripting | C# MonoBehaviour (`Samples~/RuntimeSwitching/Scripts/`) | RuntimeSwitching のキー入力トリガスクリプト | 旧 Input Manager (`Input.GetKeyDown`) を採用 (R-C の pin)。`Hidano.RuntimeDisplaySelector` 公開 API のみ利用。 |
| Documentation Format | Markdown (UTF-8 / LF / BOMなし) | README.md / CHANGELOG.md / 各サンプル README | D-8: 日本語。英数字識別子はそのまま維持 (Req 11.4)。 |
| Changelog Format | Keep a Changelog v1.1.0 準拠 | `CHANGELOG.md` 0.1.0 エントリ | D-11: `Added / Changed / Fixed / Removed / Deprecated / Security` 順。 |
| External Tool (Receiver) | OBS Studio v30 系 + `obs-spout2-plugin` v1.9.0+ | 受信側セットアップ章の一次保証対象 | D-9: OBS 本体バージョンは pin しない。 |
| External Tool (Receiver) | TouchDesigner 2023 系以降 (Spout In TOP) | 受信側セットアップ章の一次保証対象 | D-10: Spout In TOP は長期標準機能。 |

## File Structure Plan

本 spec が新規作成 / 変更するファイルを以下に示す。パッケージルートは `RuntimeDisplaySelector/Packages/com.hidano.runtime-display-selector/` (`package-foundation` D-4)。

### Directory Structure (new or expanded)

```
com.hidano.runtime-display-selector/
├── package.json                                    # 既存、samples 配列を追加 (Req 5)
├── README.md                                       # 既存スケルトン、本 spec で本文完成 (Req 6-8)
├── CHANGELOG.md                                    # 既存スケルトン、0.1.0 エントリ確定 (Req 10)
├── LICENSE                                         # 既存 (package-foundation 所有、本 spec は参照のみ)
├── Runtime/                                        # 既存 (他 spec 所有、本 spec は触れない)
├── Editor/                                         # 既存 (他 spec 所有、本 spec は触れない)
└── Samples~/                                       # 新規作成、末尾チルダで UPM 自動 import から隠蔽
    ├── Minimal/                                    # Req 2
    │   ├── README.md                               # サンプル専用 README (Req 9)
    │   ├── Scenes/
    │   │   └── Minimal.unity                       # Minimal シーン本体 (Req 2.1)
    │   └── Scenes/Minimal.unity.meta
    ├── SplitView/                                  # Req 3
    │   ├── README.md                               # サンプル専用 README (Req 9)
    │   ├── Scenes/
    │   │   └── SplitView.unity                     # SplitView シーン本体 (Req 3.1)
    │   └── Scenes/SplitView.unity.meta
    └── RuntimeSwitching/                           # Req 4
        ├── README.md                               # サンプル専用 README + キー対応表 (Req 9.3)
        ├── Scenes/
        │   └── RuntimeSwitching.unity              # シーン本体 (Req 4.1)
        ├── Scenes/RuntimeSwitching.unity.meta
        └── Scripts/
            ├── RuntimeSwitchingDemo.cs             # キー入力グルースクリプト (Req 4.3)
            └── RuntimeSwitchingDemo.cs.meta
```

> `Samples~/` 配下の `.unity` / `.cs` ファイルはすべて Unity が自動生成する `.meta` ファイルと対になる。`.meta` ファイルは Git コミットされ、GUID を固定する。

### Modified Files

| File | Ownership | Change |
|------|-----------|--------|
| `package.json` | 既存フィールドは `package-foundation` Req 1 | 本 spec はトップレベルに `samples` 配列 (3 エントリ) を追加する。他フィールドは一切変更しない。 |
| `README.md` | スケルトンは `package-foundation` Req 9 | 本 spec で概要 / インストール / 依存関係 / ライセンス / 受信側セットアップ / FAQ の 6 章を埋める。 |
| `CHANGELOG.md` | スケルトンは `package-foundation` Req 9 | 本 spec で 0.1.0 エントリ (`## [0.1.0] - YYYY-MM-DD`) を確定。`Added` セクションに 6 spec + 本 spec の成果物を列挙。 |

> 各ファイルの書き込み責務は単一である (`package.json` へのフィールド追加は本 spec のみ、README / CHANGELOG の本文記述も本 spec のみ)。Prefab / コード / 抽象定義は他 spec から継承するのみで本 spec は書き換えない。

## System Flows

### Sample Import Flow (ユーザー視点)

利用者が Package Manager UI から「Import into Project」を実行した際の流れ。

```mermaid
sequenceDiagram
    participant User
    participant UPM as Unity Package Manager
    participant Package as com.hidano.runtime-display-selector
    participant Project as User Assets Samples

    User->>UPM: Open Package Manager and select package
    UPM->>Package: Read package.json samples array
    Package-->>UPM: Return 3 sample entries
    UPM->>User: Display Samples tab with 3 entries
    User->>UPM: Click Import into Project on Minimal
    UPM->>Package: Read Samples Minimal directory
    Package-->>UPM: Stream Minimal scene and README
    UPM->>Project: Write to Assets Samples com.hidano.runtime-display-selector 0.1.0 Minimal
    Project-->>User: Sample available in project for editing and play
```

**Key decisions**: UPM は `Samples~/` ディレクトリを package import 時に通常の Asset 化対象外とし、`samples` 配列経由の明示的 import 時のみ指定サブディレクトリを `Assets/Samples/<packageName>/<version>/<SampleDir>/` にコピーする。本 spec はこの公式挙動に乗るのみで、独自 import ロジックは提供しない。

### Troubleshooting Decision Flow (FAQ 運用者視点)

```mermaid
flowchart TD
    Start[User encounters runtime issue] --> Q1{Issue type}
    Q1 -->|Save failure| F1[FAQ 1 StreamingAssets write fail]
    Q1 -->|Resolution mismatch| F2[FAQ 2 DPI non aware]
    Q1 -->|Camera not found on restore| F3[FAQ 3 Sibling index shift]
    Q1 -->|Sender name conflict| F4[FAQ 4 Sender name collision]
    F1 --> R1[Switch to persistentDataPath via AssignmentFilePath]
    F2 --> R2[Check DPI settings or manifest]
    F3 --> R3[Edit JSON CameraPath manually]
    F4 --> R4[Verify in receiver app and override SenderNamingPolicy]
```

**Key decisions**: FAQ の各項目は (症状 / 原因 / 対処手順 / 関連 spec Ref) の 4 要素で統一 (Req 8.6)。各項目は上流 spec の R-* / D-* を 1:1 で受け止め、本 spec で完結した運用ガイドを提供する (D-13)。

## Requirements Traceability

| Requirement | Summary | Components | Interfaces / Contracts | Flows |
|-------------|---------|------------|------------------------|-------|
| 1.1 - 1.7 | UPM Samples 配布基盤 (`Samples~/` + `samples` 配列 + 自動 import 除外) | `Samples~/` ディレクトリ構造、`package.json samples` | UPM Samples 機構契約 | Sample Import Flow |
| 2.1 - 2.7 | Minimal サンプル (Camera 1 + Display 0) | `Samples~/Minimal/Scenes/Minimal.unity`, `Samples~/Minimal/README.md`, `package.json samples[0]` | `entry-point-facade` Req 9 `InitialAssignments` フィールド参照 | — |
| 3.1 - 3.7 | SplitView サンプル (複数 Camera + ViewportRect 分割) | `Samples~/SplitView/Scenes/SplitView.unity`, `Samples~/SplitView/README.md`, `package.json samples[1]` | `entry-point-facade` Req 9 `InitialAssignments` + `useViewportRect = true` | — |
| 4.1 - 4.7 | RuntimeSwitching サンプル (キー入力による API 呼び出し) | `Samples~/RuntimeSwitching/Scenes/RuntimeSwitching.unity`, `Samples~/RuntimeSwitching/Scripts/RuntimeSwitchingDemo.cs`, `Samples~/RuntimeSwitching/README.md`, `package.json samples[2]` | `RuntimeDisplaySelector.Current` (entry-point-facade Req 4) + `AssignCamera` / `UnassignDisplay` / `SaveAssignments` / `RestoreAssignments` (entry-point-facade Req 7.6) | — |
| 5.1 - 5.6 | `package.json` `samples` 配列宣言 | `package.json` samples field | UPM package.json spec | Sample Import Flow |
| 6.1 - 6.9 | README 概要・インストール章 | `README.md` 概要節 / インストール章 / 依存関係節 / ライセンス節 / 英文ステートメント | `package-foundation` Req 1 (依存) / Req 9 (スケルトン) / D-1 / D-4 / D-8 | — |
| 7.1 - 7.8 | README 受信側セットアップ章 | `README.md` OBS 節 / TouchDesigner 節 / 複数ディスプレイ構成例 / 色空間注意 / 動作保証対象外節 | `spout-sender-integration` Req 8 (色空間) / D-7 (衝突非検知) | — |
| 8.1 - 8.7 | README FAQ / Troubleshooting 章 | `README.md` FAQ 章 (4 項目) | `assignment-persistence` R-A / R-C / Req 3.2, `display-info-provider` R-C, `display-assignment` Req 9, `spout-sender-integration` D-7 | Troubleshooting Decision Flow |
| 9.1 - 9.6 | 各サンプル専用 README | `Samples~/{Minimal,SplitView,RuntimeSwitching}/README.md` | — | — |
| 10.1 - 10.9 | CHANGELOG 0.1.0 初版エントリ | `CHANGELOG.md` 0.1.0 セクション | Keep a Changelog 形式 | — |
| 11.1 - 11.6 | 言語・フォーマット方針 | 全 Markdown ファイル | UTF-8 / LF / BOMなし | — |
| 12.1 - 12.10 | スコープ境界の遵守 (横断) | 全成果物 | 他 spec の責務境界 | — |
| 13.1 - 13.5 | リリース前差し替え項目のマーキング | README (`hidano/RuntimeDisplaySelector`), CHANGELOG (`YYYY-MM-DD`) | grep 可能なトークン規約 | — |

## Components and Interfaces

本 spec はドキュメント・サンプル層のため、「コンポーネント」は C# クラスではなく成果物アーティファクト (ディレクトリ / ファイル / 配列エントリ / 章) として表現する。各アーティファクトは単一の責務を持ち、他アーティファクトと疎結合に配置される。

### Summary

| Component | Domain | Intent | Req Coverage | Key Dependencies (P0/P1) | Contracts |
|-----------|--------|--------|--------------|---------------------------|-----------|
| SamplesDirectory | Sample Distribution | `Samples~/` 配下の成果物一式を UPM 標準で配布 | 1.1, 1.2, 1.5, 1.7 | UPM Samples 機構 (P0) | State (ディレクトリ構造) |
| MinimalSample | Sample | Camera 1 を Display 0 にアサインする最小シーン | 2.1 - 2.7, 9.1 - 9.6 | entry-point-facade Prefab (P0), Facade Req 9 (P0) | State (Scene + README) |
| SplitViewSample | Sample | 複数 Camera を同一 Display に分割アサインするデモ | 3.1 - 3.7, 9.1 - 9.6 | entry-point-facade Prefab (P0), Facade Req 9 (P0), display-assignment Req 4.7 / 7.7 (P1) | State (Scene + README) |
| RuntimeSwitchingSample | Sample | キー入力で API 呼び出しデモを行うシーン + スクリプト | 4.1 - 4.7, 9.1 - 9.6 | entry-point-facade Prefab / Current / API (P0), assignment-persistence Req 3.2 (P1) | Service (MonoBehaviour glue) + State (Scene + README) |
| SamplesManifestEntries | Package Metadata | `package.json` `samples` 配列に 3 エントリを宣言 | 5.1 - 5.6 | package-foundation Req 1 (P0) | API (UPM manifest) |
| ReadmeOverview | Documentation | README 概要・インストール・依存関係・ライセンス章 | 6.1 - 6.9 | package-foundation D-1 / D-4 / D-8 (P0) | Content (Markdown) |
| ReadmeReceiverSetup | Documentation | README 受信側 (OBS / TouchDesigner) セットアップ章 | 7.1 - 7.8 | spout-sender-integration Req 8 (P0), D-7 (P1), obs-spout2-plugin v1.9.0+ (P1), TouchDesigner 2023+ (P1) | Content (Markdown) |
| ReadmeFaq | Documentation | README FAQ / Troubleshooting 章 (4 項目) | 8.1 - 8.7 | assignment-persistence R-A / R-C (P0), display-info-provider R-C (P0), display-assignment Req 9 (P0), spout-sender-integration D-7 (P0) | Content (Markdown) |
| ChangelogV010Entry | Documentation | CHANGELOG 0.1.0 エントリ | 10.1 - 10.9 | Keep a Changelog (P0), 6 spec 成果物 (P0) | Content (Markdown) |
| ReleasePlaceholders | Release Process | `hidano/RuntimeDisplaySelector` / `YYYY-MM-DD` のマーキング | 13.1 - 13.5 | README / CHANGELOG (P0) | Convention (grep tokens) |

### Sample Distribution Layer

#### SamplesDirectory

| Field | Detail |
|-------|--------|
| Intent | UPM 公式機構に準拠した隠蔽サンプル配布基盤 |
| Requirements | 1.1, 1.2, 1.3, 1.5, 1.7, 11.1, 11.2 |

**Responsibilities & Constraints**
- パッケージルート直下に `Samples~/` ディレクトリを作成し、配下に 3 サンプルディレクトリを配置する。
- `Samples/` (末尾チルダなし) を使用しない (UPM 自動 import 対象となるため)。
- `Runtime/Samples/` など Runtime アセンブリ配下にサンプルを置かない。
- `.meta` ファイルは Unity が `Samples~/` 配下を選択的 import した時点で初めて生成されるため、Git には `Samples~/` 配下のアセット (`*.unity`, `*.cs`) とそれに対応する `.meta` のみコミットする。

**Dependencies**
- External: Unity Package Manager Samples 機構 — `Samples~/` 隠蔽仕様と `Assets/Samples/{packageName}/{version}/{SampleDir}/` 展開 (P0)

**Contracts**: State [x]

##### State Management
- State model: ファイルシステム上のディレクトリ + ファイル
- Persistence: Git リポジトリにコミット。`.meta` ファイルは一緒にコミットして GUID を固定する
- Concurrency strategy: N/A (静的アーティファクト)

**Implementation Notes**
- Integration: UPM は `Samples~/` 配下の全アセットを通常パッケージ解決時に隠す。これは名前のパターンによる挙動であり、別途設定は不要。
- Validation: 本 spec 完了時点で Unity Editor で package を開き、Samples タブに 3 エントリが現れることを手動確認する。
- Risks: サンプル内で Prefab のインスタンスを作る際、Prefab GUID は `entry-point-facade` spec が決定した GUID に一致していなければならない。GUID 変更時は本 spec のサンプルシーンが Missing 参照となるため、`entry-point-facade` 側との GUID 安定化が前提となる。

### Sample Assets

#### MinimalSample

| Field | Detail |
|-------|--------|
| Intent | 最小動作確認用の Camera 1 + Display 0 アサインシーン |
| Requirements | 2.1, 2.2, 2.3, 2.4, 2.5, 2.6, 2.7, 9.1, 9.2, 9.4, 9.5 |

**Responsibilities & Constraints**
- シーン内容 (`Samples~/Minimal/Scenes/Minimal.unity`):
  - ルート GameObject: `Main Camera` (`UnityEngine.Camera`, tag `MainCamera`, 既定 Skybox + Directional Light + 識別用オブジェクト `Cube` 1 つを配置)
  - ルート GameObject: `RuntimeDisplaySelector` Prefab インスタンス (entry-point-facade の `Runtime/Prefabs/RuntimeDisplaySelector.prefab`)
    - `InitialAssignments[0] = { camera = Main Camera, displayIndex = 0, useViewportRect = false, viewportRect = Rect(0,0,1,1) }`
    - その他 Inspector フィールドは既定値 (entry-point-facade Req 10)
  - ルート GameObject: `Directional Light` (Unity 新規シーン既定の light)
- サンプル専用 README (`Samples~/Minimal/README.md`) は以下の 4 節を含む (Req 9.2):
  1. サンプルの目的 (1 〜 2 文: `Camera 1 つを論理ディスプレイ 0 にアサインする最小動作を確認する`)
  2. 実行手順 (`Minimal.unity` を開く → Play Mode → 受信側アプリで `RuntimeDisplaySelector_Display_0` を選択)
  3. 想定 Display 数 (1)
  4. 関連 FR (FR-02 / FR-12) と関連 spec (entry-point-facade Req 9) へのリンク
- サンプルスクリプトは含まない (Inspector 初期アサインのみで完結)

**Dependencies**
- Outbound: `entry-point-facade` Req 2 Prefab — シーン内 Prefab インスタンスの正本参照 (P0)
- Outbound: `entry-point-facade` Req 9 `InitialAssignments` フィールド — Inspector 上での初期アサイン設定 (P0)

**Contracts**: State [x]

**Implementation Notes**
- Integration: シーン保存時に Prefab 参照は UPM パッケージ経由で解決されるため、`Packages/com.hidano.runtime-display-selector/Runtime/Prefabs/RuntimeDisplaySelector.prefab` の GUID をそのまま参照する。
- Validation: Play Mode 起動時に Unity Console に Spout センダー生成ログが 1 件出ること、受信側アプリに `RuntimeDisplaySelector_Display_0` が列挙されることを目視確認。
- Risks: Prefab GUID 変更時のシーン Missing 参照 (SamplesDirectory の Risks と同源)。

#### SplitViewSample

| Field | Detail |
|-------|--------|
| Intent | 同一論理ディスプレイに複数 Camera を ViewportRect 分割でアサインする FR-06 デモ |
| Requirements | 3.1, 3.2, 3.3, 3.4, 3.5, 3.6, 3.7, 9.1, 9.2, 9.4, 9.5 |

**Responsibilities & Constraints**
- シーン内容 (`Samples~/SplitView/Scenes/SplitView.unity`):
  - ルート GameObject: `Camera A` (`UnityEngine.Camera`, Clear Flag = Solid Color / 青背景、Transform.position = 視差を与えるため `(0, 1, -5)` 等)
  - ルート GameObject: `Camera B` (`UnityEngine.Camera`, Clear Flag = Solid Color / 赤背景、Transform.position 別値)
  - ルート GameObject: `Directional Light`
  - ルート GameObject: `Scene Content` (`Cube` や `Sphere` を子に配置。2 Camera で視覚差がつくよう最小限のジオメトリ)
  - ルート GameObject: `RuntimeDisplaySelector` Prefab インスタンス
    - `InitialAssignments[0] = { camera = Camera A, displayIndex = 0, useViewportRect = true, viewportRect = Rect(0, 0, 0.5f, 1f) }`
    - `InitialAssignments[1] = { camera = Camera B, displayIndex = 0, useViewportRect = true, viewportRect = Rect(0.5f, 0, 0.5f, 1f) }`
- サンプル専用 README (`Samples~/SplitView/README.md`) は以下の 4 節を含む (Req 9.2) + ViewportRect 変更手順 (Req 3.5(d)) + Camera モードミラー送出の制約注意 (Req 3.7):
  1. サンプルの目的 (FR-06 分割表示の最小デモ)
  2. 実行手順
  3. 想定 Display 数 (1)
  4. 関連 FR (FR-05 / FR-06 / FR-12) と関連 spec (display-assignment Req 4.7 / 7.7)
  5. 分割構成の変更手順 (Inspector 上で `InitialAssignments[i].viewportRect` を編集)
  6. 制約注意 (「同一 Camera を複数論理番号にミラー送出しつつ同時に ViewportRect 分割する構成は成立しない。`display-assignment` Req 4.7 / Req 7.7 を参照」)

**Dependencies**
- Outbound: `entry-point-facade` Req 2 / Req 9 — Prefab 参照および `InitialAssignments` 設定 (P0)
- Outbound: `display-assignment` Req 4 / Req 6 / Req 7 — ViewportRect 分割と単一センダー合成の振る舞い契約 (P1)

**Contracts**: State [x]

**Implementation Notes**
- Integration: 2 Camera の Clear Flag を Solid Color に設定することで、左右分割後の背景色で分割境界が視覚的に明示される。
- Validation: Play Mode で受信側アプリの `RuntimeDisplaySelector_Display_0` に左右分割された映像が届くことを目視確認。
- Risks: `Camera A` と `Camera B` の `Camera.rect` が `InitialAssignments` 適用後に 0..0.5 / 0.5..1 へ上書きされるため、利用者がシーンを停止した後も `Camera.rect` が残ることがある (Play Mode 終了時に Unity が Inspector 値へ復元する挙動に依存)。README で「Play 停止後に rect がリセットされない場合は手動で 0,0,1,1 に戻す」運用注意を短く記載する。

#### RuntimeSwitchingSample

| Field | Detail |
|-------|--------|
| Intent | `RuntimeDisplaySelector.Current` 経由のキー入力 API 呼び出しデモ |
| Requirements | 4.1, 4.2, 4.3, 4.4, 4.5, 4.6, 4.7, 9.1, 9.2, 9.3, 9.4, 9.5 |

**Responsibilities & Constraints**
- シーン内容 (`Samples~/RuntimeSwitching/Scenes/RuntimeSwitching.unity`):
  - ルート GameObject: `Camera A` / `Camera B` (それぞれ異なる背景色)
  - ルート GameObject: `Directional Light` / `Scene Content`
  - ルート GameObject: `RuntimeDisplaySelector` Prefab インスタンス
    - `InitialAssignments[0] = { camera = Camera A, displayIndex = 0, useViewportRect = false }`
    - `InitialAssignments[1] = { camera = Camera B, displayIndex = 1, useViewportRect = false }`
  - ルート GameObject: `RuntimeSwitchingDemo` (空 GameObject + `RuntimeSwitchingDemo` MonoBehaviour を attach、Inspector フィールド `cameraA` / `cameraB` をシーン内 Camera に結線)
- スクリプト仕様 (`Samples~/RuntimeSwitching/Scripts/RuntimeSwitchingDemo.cs`):
  - 名前空間: `Hidano.RuntimeDisplaySelector.Samples.RuntimeSwitching` (パッケージの Runtime 公開名前空間 `Hidano.RuntimeDisplaySelector` 配下のサブ名前空間扱い)
  - 継承: `UnityEngine.MonoBehaviour`
  - `[SerializeField]` フィールド: `Camera cameraA`, `Camera cameraB`
  - `Update()` で以下 4 キーを処理 (旧 Input Manager / `Input.GetKeyDown`、R-C pin):
    - `KeyCode.Alpha1` → `RuntimeDisplaySelector.Current?.AssignCamera(cameraA, 1, null)`
    - `KeyCode.Alpha2` → `RuntimeDisplaySelector.Current?.AssignCamera(cameraB, 0, null)`
    - `KeyCode.Alpha3` → `RuntimeDisplaySelector.Current?.UnassignDisplay(0); RuntimeDisplaySelector.Current?.UnassignDisplay(1);`
    - `KeyCode.Alpha4` → `RuntimeDisplaySelector.Current?.SaveAssignments(null)`
    - `KeyCode.Alpha5` → `RuntimeDisplaySelector.Current?.RestoreAssignments(null)`
  - `Current` が `null` の場合は `Debug.LogWarning` を出して処理をスキップ
  - 公開 API の引数 `null` は既定値 (ViewportRect 未指定 / 既定 JSON パス) を意味する
- サンプル専用 README (`Samples~/RuntimeSwitching/README.md`) は Req 9.2 の 4 節 + Req 9.3 のキー対応表 + 永続化パス記述 (Req 4.6(e))。
- UI (uGUI / UI Toolkit / TMP) は使用しない (Req 4.5 / D-5)。
- 新規 Runtime 公開 API を一切導入しない (Req 4.4 / 12.7)。

**Dependencies**
- Inbound: サンプルシーン `RuntimeSwitching.unity` が `RuntimeSwitchingDemo` コンポーネントを attach (P0)
- Outbound: `entry-point-facade` Req 4 `RuntimeDisplaySelector.Current` (P0)
- Outbound: `entry-point-facade` Req 7.6 公開 API (`AssignCamera`, `UnassignDisplay`, `SaveAssignments`, `RestoreAssignments`) (P0)
- Outbound: `assignment-persistence` Req 3.2 / D-4 既定保存先パス (P1)

**Contracts**: Service [x] / State [x]

##### Service Interface (Sample glue only, no new public API)

```csharp
namespace Hidano.RuntimeDisplaySelector.Samples.RuntimeSwitching
{
    public sealed class RuntimeSwitchingDemo : UnityEngine.MonoBehaviour
    {
        [UnityEngine.SerializeField] private UnityEngine.Camera cameraA;
        [UnityEngine.SerializeField] private UnityEngine.Camera cameraB;

        private void Update();
    }
}
```

- Preconditions: `RuntimeDisplaySelector.Current != null` であるシーン上に配置されていること。`cameraA` / `cameraB` が Inspector で設定されていること (未設定時はキー操作で `Debug.LogWarning` を出してスキップ)。
- Postconditions: キー入力に対応する Facade API が 1 回呼び出される。戻り値・戻り例外は Facade API のものに準じる (本スクリプトは投げ直さない)。
- Invariants: 本 MonoBehaviour は `Hidano.RuntimeDisplaySelector` の **公開 API のみ** を呼び出す (Req 4.4 / 12.7)。`Klak.Spout` / `UnityEditor` / Win32 P/Invoke を参照しない。

**Implementation Notes**
- Integration: Input System Package は依存に含まれない (Req 4.5 + R-C pin: 旧 Input Manager 採用)。Unity 6.3 の Input Manager デフォルト設定で `KeyCode` 取得が可能であることを前提とする。
- Validation: Display 1 が存在しない環境で `KeyCode.Alpha1` を押した場合、`display-assignment` の `InvalidDisplayIndexException` が Facade によってキャッチされ、`Debug.LogError` が出力されるのみで起動は継続する (entry-point-facade Req 9.5 経由)。
- Risks: 利用者が `RuntimeDisplaySelector` Prefab を配置し忘れてシーンを開いた場合、`Current == null` のまま Update が呼ばれる。この場合は `Debug.LogWarning` のみでクラッシュしない設計。

### Package Metadata Layer

#### SamplesManifestEntries

| Field | Detail |
|-------|--------|
| Intent | `package.json` に `samples` 配列 (3 エントリ) を追加 |
| Requirements | 5.1, 5.2, 5.3, 5.4, 5.5, 5.6 |

**Responsibilities & Constraints**
- `package.json` のトップレベルに以下の構造を追加する。既存フィールドは一切変更しない (Req 5.5 / 12 横断)。

```json
{
  "samples": [
    {
      "displayName": "Minimal Display Assignment",
      "description": "Camera を論理ディスプレイ 0 にアサインする最小サンプル。",
      "path": "Samples~/Minimal"
    },
    {
      "displayName": "Split View (Multiple Cameras)",
      "description": "複数 Camera を同一論理ディスプレイに ViewportRect 分割でアサインする FR-06 デモ。",
      "path": "Samples~/SplitView"
    },
    {
      "displayName": "Runtime Switching (API)",
      "description": "RuntimeDisplaySelector.Current 経由のキー入力による API 呼び出しデモ。",
      "path": "Samples~/RuntimeSwitching"
    }
  ]
}
```

- エントリ順は `Minimal → SplitView → RuntimeSwitching` で固定 (Req 5.6、初学者向けから高度利用者向けへ)。
- 各エントリの `path` は `Samples~/{SampleDir}` 形式で、対応するディレクトリが `SamplesDirectory` により実在する。
- `description` は 1 文、日本語または日本語混じりで記述 (Req 5.3 / D-8)。

**Dependencies**
- Inbound: `package-foundation` Req 1 の既存 `package.json` (P0) — フィールド追加のベース
- Outbound: `SamplesDirectory` (P0) — `path` 値が実在するディレクトリを参照

**Contracts**: API [x] (UPM package.json schema)

**Implementation Notes**
- Integration: JSON は UTF-8 / LF / BOMなし / 末尾改行 1 つ (Unity UPM 標準)。
- Validation: `package.json` を Package Manager UI で読み込ませ、Samples タブに 3 エントリが順序通り表示されることを目視確認。
- Risks: `package-foundation` Req 1 の既存フィールドを誤って削除する事故が起きた場合、Package Manager 解決が失敗する。コードレビュー時に `diff` で既存フィールド保持を確認する。

### Documentation Layer

#### ReadmeOverview

| Field | Detail |
|-------|--------|
| Intent | README の冒頭で概要 / インストール / 依存関係 / ライセンスを案内 |
| Requirements | 6.1, 6.2, 6.3, 6.4, 6.5, 6.6, 6.7, 6.8, 6.9, 11.1, 11.2, 11.4, 13.1, 13.4 |

**Responsibilities & Constraints**
- `README.md` の先頭から以下のセクション順で記述 (Markdown 見出しレベルは `#` = タイトル、`##` = 章、`###` = 節):
  1. **タイトル行** `# RuntimeDisplaySelector`
  2. **英文ステートメント** (Req 6.9): `> This package is currently documented in Japanese only.` (blockquote 1 行)
  3. **パッケージ概要** (Req 6.1): パッケージ名 / 目的 / 対応 Unity / 対応プラットフォームを箇条書き
  4. **インストール** (Req 6.2, 6.3, 6.4):
     - 節 1: 前提条件 (Keijiro scoped registry の追加手順、`Packages/manifest.json` への `scopedRegistries` エントリ例)
     - 節 2: パッケージ追加 (Git URL 方式: `https://github.com/hidano/RuntimeDisplaySelector.git?path=RuntimeDisplaySelector/Packages/com.hidano.runtime-display-selector` を Unity Package Manager の「Add package from git URL」で指定、`#{tag}` / `#{commit}` pinning 例も併記)
     - 節 3: `manifest.json` への直接記述例 (`dependencies` エントリとして `"com.hidano.runtime-display-selector": "https://github.com/hidano/RuntimeDisplaySelector.git?path=RuntimeDisplaySelector/Packages/com.hidano.runtime-display-selector"`)
     - 注記: リリース時に `hidano/RuntimeDisplaySelector` を実名へ grep 置換する旨 (Req 6.8 / 13.1)
  5. **依存関係** (Req 6.6): 3 依存 (URP / KlakSpout 2.0.6+ / Newtonsoft.Json 3.2.1+) と各取得元を表形式で列挙
  6. **ライセンス** (Req 6.7 / D-18): MIT License として配布される旨 + `LICENSE` ファイルへのリンク
- マーカー: Git URL 中の `hidano/RuntimeDisplaySelector` はそのまま記述 (Req 13.1 / 13.4、明確な grep トークン)。

**Dependencies**
- Inbound: `package-foundation` Req 9.1 スケルトン README (P0)
- Outbound: `package-foundation` D-1 / D-4 (Git URL 書式), D-2 / D-5 (Newtonsoft.Json), D-8 (MIT), Req 1.3 - 1.8 (メタデータ整合) (P0)
- Outbound: `LICENSE` ファイル (`package-foundation` 所有、参照のみ) (P1)

**Contracts**: Content (Markdown) [x]

**Implementation Notes**
- Integration: Markdown 記述は UTF-8 / LF / BOMなし (Req 11.2)。識別子・コード例・URL は英数字のまま (Req 11.4)。
- Validation: 本 spec 完了時点で、ユーザーが README 冒頭だけ読んで Unity プロジェクトにインストールできる手順が揃っていることを「6.5 ライセンス・依存関係」の記述と照合する。
- Risks: Keijiro scoped registry の URL (`https://registry.npmjs.com`) は公式ドキュメントに合わせて記述する。表記揺れ (`https://registry.npmjs.org` 等) を避ける。

#### ReadmeReceiverSetup

| Field | Detail |
|-------|--------|
| Intent | OBS Studio + obs-spout2-plugin および TouchDesigner での受信側セットアップ手順 |
| Requirements | 7.1, 7.2, 7.3, 7.4, 7.5, 7.6, 7.7, 7.8, 11.4 |

**Responsibilities & Constraints**
- `README.md` 章 `## 受信側アプリケーションのセットアップ` を配置。インストール章と FAQ 章の間に挿入する。
- サブ節構成:
  1. `### OBS Studio + obs-spout2-plugin` (Req 7.2):
     - 前提: `obs-spout2-plugin` v1.9.0 以上 (公式配布リンク `https://github.com/Off-World-Live/obs-spout2-plugin` を明記)
     - 手順: (a) プラグインインストール、(b) ソースに `Spout2 Capture` 追加、(c) センダー名として `RuntimeDisplaySelector_Display_{index}` (既定プリフィックス) を選択、(d) プレビュー右クリック → 「全画面プロジェクタ (Fullscreen Projector)」 → 対象ディスプレイ選択、(e) 配信・録画との統合ノート
  2. `### TouchDesigner` (Req 7.3):
     - 前提: TouchDesigner 2023 系以降
     - 手順: (a) Spout In TOP を追加、(b) `Sender Name` に `RuntimeDisplaySelector_Display_{index}` 設定、(c) Perform モード有効化と対象ディスプレイ指定、(d) 複数センダー受信でのレイヤ合成 / Projection Mapping ユースケース言及
  3. `### 複数ディスプレイ運用時の推奨シーン構成例` (Req 7.4):
     - Unity 側 Display 0 / 1 / 2 を送出 → OBS で 3 インスタンス or TouchDesigner で 3 Spout In TOP 受信 → 物理ディスプレイ 1 / 2 / 3 へ全画面プロジェクタで出力、の 1 例
  4. `### 解像度・色空間・アルファ扱い` (Req 7.5):
     - (a) 送信フォーマット R8G8B8A8 UNorm 固定 (`spout-sender-integration` Req 8.1)
     - (b) HDR / 10bit 以上非対応 (同 Req 8.1 / 8.2)
     - (c) アルファ出力は Texture モード + URP Alpha Output (同 Req 8.3)
     - (d) 受信側アプリの色空間設定 (sRGB 前提) の注意喚起
  5. `### 注意: 受信側のディスプレイ割り当ては本パッケージの管理範囲外` (Req 7.6): 親要求定義書 7 節を引用する短い明記
  6. `### 動作保証対象外だが利用可能な他 Spout 対応アプリ` (Req 7.7): Resolume / MadMapper / vvvv / Notch を列挙、動作保証外の旨を明記
- OBS シーンコレクション / TouchDesigner `.toe` は同梱しない (Req 7.8 / 12.8)。

**Dependencies**
- External: `obs-spout2-plugin` v1.9.0 以上 (GitHub 公式) — プラグイン仕様 (P1)
- External: TouchDesigner 2023 系以降 (Spout In TOP) — 受信機能 (P1)
- Outbound: `spout-sender-integration` Req 8 (フォーマット・アルファ) (P0)
- Outbound: `spout-sender-integration` D-7 (衝突非検知) — FAQ へ詳細委譲 (P1)

**Contracts**: Content (Markdown) [x]

**Implementation Notes**
- Integration: 各外部ツールのメニュー名 / ダイアログ項目は 2026-04 時点の v1.9.x / 2023 系で検証した内容として記載。バージョン変動時は R-A に基づき運用ルールで対応 (スクリーンショット非必須のため文字ベース更新で追随)。
- Validation: OBS / TouchDesigner 双方で手順通りにセンダー `RuntimeDisplaySelector_Display_0` が受信できることを手動確認 (Minimal サンプルと組み合わせ)。
- Risks: プラグイン UI 変更 (R-A) により手順記述が乖離するリスク。将来リリース (0.1.x / 0.2.0) で追補する。

#### ReadmeFaq

| Field | Detail |
|-------|--------|
| Intent | 上流 spec R-* / D-* の補償 FAQ 4 項目 |
| Requirements | 8.1, 8.2, 8.3, 8.4, 8.5, 8.6, 8.7 |

**Responsibilities & Constraints**
- `README.md` 末尾に `## FAQ / Troubleshooting` 章を配置。
- 各項目の記述構造 (Req 8.6): (a) 症状 / 状況、(b) 原因、(c) 対処手順、(d) 関連 spec / Req への参照 — の 4 要素を `####` サブ見出し単位で統一。
- 4 項目:
  1. `### StreamingAssets 配下への書き込みに失敗する (FR-09 / assignment-persistence R-A)` (Req 8.2):
     - 症状: Program Files 配下等で `Save` 時に `Debug.LogError` が出る
     - 原因: `StreamingAssets` は読み取り専用と設計されており書込可否はインストール先依存 (FR-09)
     - 対処: Facade Inspector の `AssignmentFilePath` に `Application.persistentDataPath` 配下の絶対パスを設定 / または API 呼び出し時に `SaveAssignments(absolutePath)` で明示指定。`assignment-persistence` Req 3.2 / D-4 を参照
     - Ref: `assignment-persistence` Req 3.2 / D-4 / FR-09
  2. `### DPI 非 aware 環境で DisplayInfo.Width/Height が物理解像度と異なる (display-info-provider R-C)` (Req 8.3):
     - 症状: FHD パネルに 4K DSR 設定済みなのに `Width = 1920` が返る
     - 原因: Unity プロセスが per-monitor DPI aware でない場合、OS から仮想化された値が返る (`display-info-provider` Req 4 / D-3 / D-4)
     - 対処: Player Settings の DPI 関連オプション確認 / Windows 側のアプリマニフェスト編集 (`display-info-provider` R-C の示唆)
     - Ref: `display-info-provider` Req 4 / D-3 / D-4 / R-C
  3. `### 兄弟 Camera の動的増減で JSON 復元時に対象 Camera が見つからない (display-assignment Req 9.4 / assignment-persistence R-C)` (Req 8.4):
     - 症状: `Debug.LogWarning`「対応する Camera が見つからない CameraPath: ...」
     - 原因: 保存時と復元時で兄弟インデックスが乖離 (`display-assignment` Req 9.4 の `name[idx]` 形式)
     - 対処: `StreamingAssets/runtime-display-selector.json` の `CameraPath` フィールドを実シーン状態に合わせて手編集する 1 行例を示す
     - Ref: `display-assignment` Req 9.4 / Req 9.7, `assignment-persistence` R-C
  4. `### 他 Unity アプリ / 他プロセスとの Spout センダー名衝突が疑われる (spout-sender-integration D-7)` (Req 8.5):
     - 症状: 受信側に意図しないセンダー名が見える / 送出が別プロセスに割り込まれたように見える
     - 原因: 本パッケージは衝突を検知しない方針 (`spout-sender-integration` D-7)
     - 対処: 受信側アプリ (OBS `Spout2 Capture` ソース一覧 / TouchDesigner Spout In TOP のセンダー候補一覧) で稼働中センダー名を確認 / `SenderNamingPolicy` プリフィックスを上書き (Facade Inspector または API で `SenderNamingPolicy` プロパティを変更、FR-04 / `package-foundation` Req 8 / `entry-point-facade` Req 7.2)
     - Ref: `spout-sender-integration` D-7, `package-foundation` Req 8, `entry-point-facade` Req 7.2
- 未確定情報は明示的に「将来要件」「検証未了」と表記 (Req 8.7)。

**Dependencies**
- Outbound: `assignment-persistence` R-A / R-C / Req 3.2 / D-4 (P0)
- Outbound: `display-info-provider` R-C / Req 4 / D-3 / D-4 (P0)
- Outbound: `display-assignment` Req 9.4 / Req 9.7 (P0)
- Outbound: `spout-sender-integration` D-7 (P0)
- Outbound: `entry-point-facade` Req 7.2 (`SenderNamingPolicy` プロパティ設定経路) (P1)

**Contracts**: Content (Markdown) [x]

**Implementation Notes**
- Integration: FAQ の JSON 手編集例は `CameraPath` フィールド文字列の置換を 1 行で示すに留め、完全な JSON スキーマの再掲は避ける (スキーマは `assignment-persistence` spec の責務)。
- Validation: 各項目の Ref が存在する上流 spec 要件に実際にヒットするか (grep による) を本 spec レビュー時に確認。
- Risks: 上流 spec の R-* / D-* が実装完了時に変化した場合、本 FAQ の記述も追随更新が必要 (D-13 Risk)。

#### ChangelogV010Entry

| Field | Detail |
|-------|--------|
| Intent | `CHANGELOG.md` の 0.1.0 初版エントリを Keep a Changelog 形式で完成 |
| Requirements | 10.1, 10.2, 10.3, 10.4, 10.5, 10.6, 10.7, 10.8, 10.9, 13.1, 13.4 |

**Responsibilities & Constraints**
- エントリ構造:
  ```markdown
  ## [0.1.0] - YYYY-MM-DD

  本パッケージの初版リリース。

  ### Added
  - UPM パッケージ骨格とコア抽象層 (IDisplayInfoProvider / ISpoutSenderStore / IDisplayAssigner / IAssignmentStore, DisplayInfo / AssignmentRecord / SenderNamingPolicy) を導入 (FR-10 基盤 / package-foundation)
  - Windows ディスプレイ列挙 (Win32DisplayInfoProvider) を Win32 API ベースで実装 (FR-01 / display-info-provider)
  - KlakSpout を薄くラップした Spout 送信 (KlakSpoutSenderStore) を Camera モード / Texture モードで実装 (FR-04 / FR-14 / FR-15 / spout-sender-integration)
  - Camera / RenderTexture を論理ディスプレイに ViewportRect 付きでアサインする API (DisplayAssigner) を実装 (FR-02 / FR-03 / FR-05 / FR-06 / display-assignment)
  - CameraPath エッジケース規則 (DontDestroyOnLoad / 加算シーン / 兄弟インデックス) を定義 (display-assignment Req 9)
  - アサイン情報の JSON 永続化 (JsonAssignmentStore) を Newtonsoft.Json ベースで実装 (FR-07 / FR-08 / FR-09 / assignment-persistence)
  - エントリポイント Prefab + MonoBehaviour Facade (RuntimeDisplaySelector) を提供、RuntimeDisplaySelector.Current static アクセサと多重配置検知を実装 (FR-10 / FR-11 / FR-13 / entry-point-facade)
  - UPM Samples 機構経由で 3 サンプル (Minimal / SplitView / RuntimeSwitching) を同梱 (FR-12 / samples-and-docs)
  - README.md に受信側アプリ (OBS Studio + obs-spout2-plugin / TouchDesigner) セットアップ手順を整備 (FR-17 / FR-18 / samples-and-docs)
  - README.md に FAQ / Troubleshooting (StreamingAssets 書込失敗 / DPI 非 aware / 兄弟 Camera インデックス揺れ / センダー名衝突) を整備 (samples-and-docs Req 8)

  ### Dependencies
  - Unity 6.3 / URP が必要
  - jp.keijiro.klak.spout 2.0.6 以上 (Keijiro scoped registry 経由)
  - com.unity.nuget.newtonsoft-json 3.2.1 以上 (Unity 公式)

  ### License
  - MIT License として配布 (package-foundation D-8)
  ```
- Keep a Changelog 形式順序 (`Added → Changed → Fixed → Removed → Deprecated → Security`) を厳守 (Req 11.5)。初版のため `Changed` / `Fixed` / `Removed` / `Deprecated` / `Security` は該当項目なしとして省略 (Req 10.4)。`Dependencies` / `License` は `Added` の拡張セクションとして Keep a Changelog の追加セクションで記述 (package-foundation Req 1 との整合性確保、Req 10.6 / 10.7)。
- `## [0.1.0] - YYYY-MM-DD` の `YYYY-MM-DD` はリリース時に実日付へ差し替える明確な grep トークン (Req 10.2 / 13.1 / 13.4)。
- `version` 記述は `package.json version = "0.1.0"` と一致 (Req 10.8 / `package-foundation` Req 11.3)。

**Dependencies**
- Inbound: `package-foundation` Req 9.4 / Req 9.5 スケルトン CHANGELOG (P0)
- Outbound: 6 spec の成果物 (`Added` 列挙の根拠) (P0)

**Contracts**: Content (Markdown) [x]

**Implementation Notes**
- Integration: Keep a Changelog v1.1.0 に忠実。リンク参照形式 (`[0.1.0]: https://...`) は Git URL 確定後のリリース時に追記する運用とする。
- Validation: 0.1.0 エントリの FR 参照が親要求定義書 8 節 (初版提供範囲表) の全項目を網羅しているか (FR-01〜FR-18) をレビュー時に照合。
- Risks: R-D (0.1.0 確定エントリの凍結タイミング): 6 spec 実装完了後にエントリ内容を見直すタイミングを「リリースコミット直前」と pin する (本 spec の成果物は spec レビュー時点の記述で十分、実装差異は patch レビューで反映)。

#### ReleasePlaceholders (Release Process Convention)

| Field | Detail |
|-------|--------|
| Intent | リリース前差し替え必須項目を grep 可能なトークンで統一 |
| Requirements | 13.1, 13.2, 13.3, 13.4, 13.5 |

**Responsibilities & Constraints**
- 2 つの grep トークンを定義し、README / CHANGELOG 内で統一的に使用する:
  - `hidano/RuntimeDisplaySelector` — Git URL のリポジトリ所有者 / 名 (Req 6.5 / 13.1)
  - `YYYY-MM-DD` — CHANGELOG 0.1.0 エントリの日付 (Req 10.2 / 13.1)
- 曖昧な汎用プレースホルダ (`TBD` / `XXX` / `FIXME` 等) は本リリース差し替え項目に使用しない (Req 13.4)。
- `README.md` 内に差し替え項目の一覧を Markdown コメント (`<!-- release-placeholders: ... -->`) または「リリース前チェックリスト」セクションで明示する (Req 13.2)。本 spec では README 末尾近く (FAQ の後) に以下のセクションを配置する:
  ```markdown
  ## リリース前差し替えチェックリスト (メンテナ向け)
  リリースコミット時に以下のプレースホルダトークンを grep で一括置換する:
  - `hidano/RuntimeDisplaySelector` → 実際の GitHub リポジトリ所有者 / 名
  - `YYYY-MM-DD` (CHANGELOG.md 内) → 実際のリリース日 (ISO 8601)
  ```
- プレースホルダ以外の未確定項目 (将来検討事項 / 検証未了の回避策) は日本語表現「将来要件」または「検証未了」を併記し、リリース差し替え項目と区別する (Req 13.5)。

**Dependencies**
- Outbound: README / CHANGELOG (P0)

**Contracts**: Convention (grep tokens) [x]

**Implementation Notes**
- Integration: トークンは英数字とハイフンのみで構成され、正規の日本語テキスト / コード例と混同されない (例: `hidano` という単語を他箇所で使用しない、`YYYY-MM-DD` 形式の実日付を他箇所で使用しない)。
- Validation: `grep -rn "hidano/RuntimeDisplaySelector" ./RuntimeDisplaySelector/Packages/com.hidano.runtime-display-selector/` で全出現箇所を洗い出し、リリース時に全件置換できることを確認。
- Risks: 置換漏れによる post-release 不整合 (Req 13.3)。チェックリストセクションを必ず自動 CI や手動リリース手順に組み込む前提。

## Data Models

本 spec は新規 Runtime データモデルを導入しない。既存のデータモデル参照のみを行う。

### Sample Manifest Schema (UPM standard)

`package.json` の `samples` 配列は Unity Package Manager 公式スキーマに従う (v1 固定):

| Field | Type | Required | Description |
|-------|------|----------|-------------|
| `displayName` | string | yes | Package Manager UI に表示される可読名 (英数字 + 空白、例: `"Minimal Display Assignment"`) |
| `description` | string | yes (本 spec 要件) | 1 - 2 文の短い説明 (日本語) |
| `path` | string | yes | `Samples~/{SampleDir}` 形式 (絶対パス禁止、package-relative) |

### Sample Scene Composition (Logical)

3 サンプルシーンに配置される GameObject とコンポーネントの論理モデル:

| Sample | Root GameObject | Component | Purpose |
|--------|-----------------|-----------|---------|
| Minimal | `Main Camera` | `Camera` (tag=MainCamera) | 送出対象 Camera |
| Minimal | `Cube` | `MeshRenderer` + `MeshFilter` | 識別用ジオメトリ |
| Minimal | `Directional Light` | `Light` | 照明 |
| Minimal | `RuntimeDisplaySelector` | Prefab Instance (Facade) | InitialAssignments[0] = Main Camera → 0 |
| SplitView | `Camera A` / `Camera B` | `Camera` (Clear Flag = Solid Color) | 青 / 赤 背景の送出対象 |
| SplitView | `Directional Light` / `Scene Content` | Light / Mesh | 照明 + 識別用ジオメトリ |
| SplitView | `RuntimeDisplaySelector` | Prefab Instance | InitialAssignments[0,1] = (A, 0, Rect(0,0,0.5,1)) / (B, 0, Rect(0.5,0,0.5,1)) |
| RuntimeSwitching | `Camera A` / `Camera B` | `Camera` | 2 Display アサイン対象 |
| RuntimeSwitching | `Directional Light` / `Scene Content` | Light / Mesh | 照明 + 識別用ジオメトリ |
| RuntimeSwitching | `RuntimeDisplaySelector` | Prefab Instance | InitialAssignments[0,1] = (A, 0) / (B, 1) |
| RuntimeSwitching | `RuntimeSwitchingDemo` | `RuntimeSwitchingDemo` MonoBehaviour | `cameraA` / `cameraB` フィールドをシーン内 Camera に結線 |

## Error Handling

本 spec はサンプルコードとドキュメントのみで構成され、Runtime 公開 API を導入しないため、エラー戦略は上流 spec の契約を継承する。

### Error Strategy (Sample glue script)

`RuntimeSwitchingDemo.Update()` のエラーハンドリング方針:

- **`RuntimeDisplaySelector.Current == null` の場合**: `Debug.LogWarning("RuntimeDisplaySelector.Current is null. Place the RuntimeDisplaySelector Prefab in the scene.")` を出力し、当該キー入力処理をスキップする (fail-graceful; サンプル停止を避ける)。
- **`cameraA` / `cameraB` が Inspector 未設定 (null) の場合**: 同様に `Debug.LogWarning` を出力し処理をスキップ。
- **Facade API が例外を投げた場合** (`InvalidDisplayIndexException` / `DestroyedUnityObjectException` / `SpoutSenderCreationException` 等): スクリプト側で `try/catch` を行わず Facade / 下位層の既定挙動 (各 spec の fail-fast / ログ方針) に委ねる。`entry-point-facade` Req 9.5 により `Debug.LogError` が出るのみでシーンは継続。

### Error Categories and Responses

**User Errors (サンプル利用者の設定ミス)**:
- Prefab 未配置 / Camera 未設定 → `Debug.LogWarning` で案内
- Display 2 存在しない環境で `KeyCode.Alpha1` (`AssignCamera(cameraA, 1, null)`) → Facade 経由で `InvalidDisplayIndexException` が `Debug.LogError` として記録、シーン継続

**System Errors (外部要因)**:
- Spout センダー生成失敗 → Facade 経由で `SpoutSenderCreationException` が伝播、`Debug.LogError` 記録
- StreamingAssets 書込失敗 → `assignment-persistence` Req 4 のエラーログ + FAQ 項目 1 で運用補償

**Business Logic Errors**: N/A (サンプル・ドキュメントのみ)

### Monitoring

本 spec は独自ロギングを行わない。サンプルスクリプト内のすべてのログ出力は `UnityEngine.Debug.Log*` に集約され、Unity Console で観測される。利用者はサンプル実行時に Console を開いた状態で動作確認することを各サンプル README で案内する。

## Testing Strategy

本 spec は Runtime コード / 抽象インターフェース / 新 API を一切導入しないため、自動テストは対象外 (D-9 上流方針 / Out of scope)。以下は手動検証タスクとしてリリース前に実施する検証項目を示す。

### Manual Validation Matrix

- **Sample import validation** (Req 1.4, 1.7):
  - Unity 6.3 プロジェクトで本パッケージを追加 → Package Manager の Samples タブに 3 エントリ (順序: Minimal / SplitView / RuntimeSwitching) が可読名で表示されることを目視確認
  - 各サンプルを順に Import into Project → `Assets/Samples/com.hidano.runtime-display-selector/0.1.0/{SampleDir}/` に展開されることを確認
  - Minimal / SplitView を Play Mode で実行し、受信側アプリ (OBS または TouchDesigner) で `RuntimeDisplaySelector_Display_0` を受信できることを目視確認
  - RuntimeSwitching を Play Mode で実行し、キー 1 / 2 / 3 / 4 / 5 に対応する API 呼び出しが Unity Console に反映され、Display アサインが動的に切り替わることを目視確認
- **Documentation validation** (Req 6 - 10):
  - README 冒頭の手順だけで、別環境の Unity プロジェクトに本パッケージをインストールできることを確認 (実際にクリーンな Unity プロジェクトでインストール実施)
  - FAQ 4 項目が `assignment-persistence` R-A / `display-info-provider` R-C / `display-assignment` Req 9.4 / `spout-sender-integration` D-7 を 1:1 でカバーしているかレビューチェックリストで照合
  - CHANGELOG 0.1.0 エントリが親要求定義書 8 節の FR-01 〜 FR-18 をすべてカバーしているかを照合
- **Release placeholder validation** (Req 13):
  - `grep -rn "hidano/RuntimeDisplaySelector" ./RuntimeDisplaySelector/Packages/com.hidano.runtime-display-selector/` で全出現箇所を列挙 → README に記載されたチェックリストと一致することを確認
  - `grep -rn "YYYY-MM-DD" ./RuntimeDisplaySelector/Packages/com.hidano.runtime-display-selector/CHANGELOG.md` で 0.1.0 エントリの日付 1 箇所のみヒットすることを確認
- **Boundary validation** (Req 12):
  - サンプルスクリプト `RuntimeSwitchingDemo.cs` が `using Klak.Spout;` / `using UnityEditor;` / 直接の Win32 P/Invoke を含まないことを grep で確認
  - `Samples~/` 配下のすべての `.cs` ファイルが公開 API (`Hidano.RuntimeDisplaySelector`) のみを参照することを確認

## Supporting References

- Parent requirements: `Docs/runtime-display-selector-requirements.md` FR-12 / FR-17 / FR-18 / 6.5 / 9 節
- Upstream specs (依存と対応する design / requirements):
  - `.kiro/specs/package-foundation/requirements.md` — Req 1 (package.json) / Req 9 (README / CHANGELOG / LICENSE スケルトン) / Req 11 (配布レイアウト) / D-1 / D-4 / D-8
  - `.kiro/specs/display-info-provider/requirements.md` — Req 4 / D-3 / D-4 / R-C
  - `.kiro/specs/spout-sender-integration/requirements.md` — Req 8 / D-7
  - `.kiro/specs/display-assignment/requirements.md` — Req 4.7 / Req 7.7 / Req 9
  - `.kiro/specs/assignment-persistence/requirements.md` — Req 3.2 / D-4 / R-A / R-C
  - `.kiro/specs/entry-point-facade/requirements.md` — Req 2 / Req 4 / Req 7 / Req 9
- External references:
  - Unity UPM Samples 機構公式ドキュメント (Samples~/ 隠蔽挙動 / samples 配列 スキーマ)
  - Keep a Changelog v1.1.0 (https://keepachangelog.com/ja/1.1.0/)
  - obs-spout2-plugin (https://github.com/Off-World-Live/obs-spout2-plugin) — v1.9.0+
  - TouchDesigner Spout In TOP 公式ドキュメント (2023 系以降)
  - Keijiro scoped registry (https://registry.npmjs.com, scope jp.keijiro)
