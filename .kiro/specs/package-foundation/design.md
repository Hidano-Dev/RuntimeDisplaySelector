# 設計ドキュメント: package-foundation

## Overview

本 spec は Unity パッケージ `com.hidano.runtime-display-selector` (v0.1.0) の UPM パッケージ骨格とコア抽象層を整備する基盤 spec である。目的は「コアロジックはピュア C#、映像伝送・永続化・ディスプレイ列挙は抽象インターフェース経由で差し替え可能」という設計方針 (親要求定義書 4.2 / 4.4 / 6.3) を、後続 6 spec (`display-info-provider` / `spout-sender-integration` / `display-assignment` / `assignment-persistence` / `entry-point-facade` / `samples-and-docs`) が参照できる形で型・名前空間・アセンブリ境界として確立することにある。

本ドキュメントでは、以下を決定する: `package.json` の構造、Runtime/Editor アセンブリ定義 (`.asmdef`) の境界、名前空間規約、コア抽象 4 インターフェース (`IDisplayInfoProvider` / `ISpoutSenderStore` / `IDisplayAssigner` / `IAssignmentStore`)、共通データ型 3 種 (`DisplayInfo` / `AssignmentRecord` / `SenderNamingPolicy`)、MIT ライセンスと依存関係宣言、README/CHANGELOG/LICENSE のスケルトン。本 spec は抽象の骨格のみを定義し、具象実装は全て後続 spec に委譲する。

### Goals
- UPM 標準レイアウトで Unity 6.3 / URP / Windows Standalone 向けパッケージを起動可能な状態にする。
- コア抽象 4 インターフェースと共通データ 3 型をピュア C# (MonoBehaviour 非継承) で提供する。
- Runtime / Editor のアセンブリ境界を一方向依存 (Runtime ← Editor) で確立する。
- 親要求定義書 FR-01 / FR-02 / FR-03 / FR-04 / FR-05 / FR-06 / FR-07 / FR-08 / FR-09 / FR-10 / FR-14 / FR-15 の「抽象層」を型レベルで実現する。
- 後続 spec がマージ順序に依存せず並行実装できる型シグネチャを固定する。

### Non-Goals
- `IDisplayInfoProvider` 等の具象実装 (後続 spec に委譲)。
- MonoBehaviour Facade / Prefab / サンプルシーン / テストコード本体。
- Win32 API を用いたディスプレイ列挙、KlakSpout ラッパー、JSON 永続化、Inspector UI の実装。
- `AssignmentRecord.CameraPath` のエッジケース規則 (DontDestroyOnLoad / 加算シーン / 重複パス) は `display-assignment` spec に委譲。

## Boundary Commitments

### This Spec Owns
- `package.json` (`name` / `version` / `unity` / `unityRelease` / `dependencies` / `displayName` / `description` / `author` / `license` / `keywords`) の最終形。
- Runtime / Editor `.asmdef` の GUID、参照構造、プラットフォーム制約。
- 名前空間ツリー: `Hidano.RuntimeDisplaySelector` / `Hidano.RuntimeDisplaySelector.Editor` / `Hidano.RuntimeDisplaySelector.Internal` (必要時)。
- コア抽象 4 インターフェースの型シグネチャおよび XML doc 契約。
- 共通データ型 3 種 (`DisplayInfo` / `AssignmentRecord` / `SenderNamingPolicy`) の公開 API。
- `README.md` / `CHANGELOG.md` / `LICENSE` のスケルトン。

### Out of Boundary
- 各コア抽象の具象実装 (Win32 EnumDisplayDevices / KlakSpout ラッパー / JSON シリアライザ / Facade MonoBehaviour)。
- `DisplayInfo.Name` 取得不能時の代替文字列の具体値 → `display-info-provider` spec。
- センダー名テンプレートのプレースホルダ構文詳細 → 本 spec で最低限の契約のみ、挙動の細部は `spout-sender-integration` spec。
- `AssignmentRecord.CameraPath` の重複・DontDestroyOnLoad・加算シーン解決ルール → `display-assignment` spec。
- `Tests/Runtime/*.asmdef` / `Tests/Editor/*.asmdef` の実体 (本 spec は方針のみ宣言)。
- エントリポイント Prefab、多重配置検知 (FR-13)、Inspector UI (FR-11)、サンプルシーン (FR-12)、受信側セットアップドキュメント本文 (FR-18)。

### Allowed Dependencies
- Unity 公式 UPM レジストリ: `com.unity.render-pipelines.universal`, `com.unity.nuget.newtonsoft-json` (>= 3.2.1)。
- Keijiro scoped registry: `jp.keijiro.klak.spout` (>= 2.0.6)。
- .NET Standard 2.1 / Unity 6.3 (`6000.3`) の標準 BCL のみ。コア抽象は `UnityEngine.MonoBehaviour` / `UnityEngine.ScriptableObject` / `UnityEditor.*` を参照しない。
- コア抽象は `UnityEngine.Camera` / `UnityEngine.RenderTexture` / `UnityEngine.Rect` をパラメータ型として受け取ることを許容する (Req 10.2)。

### Revalidation Triggers
- コア抽象 4 インターフェースまたは共通データ 3 型の public シグネチャ変更。
- 名前空間ツリーの変更、または `Hidano.RuntimeDisplaySelector.Internal` 以外への public 型追加。
- `package.json` の依存関係 (特に `jp.keijiro.klak.spout` / `com.unity.nuget.newtonsoft-json`) のバージョン下限変更。
- Runtime / Editor `.asmdef` の参照方向変更 (Runtime → Editor への参照が発生する等)。
- ライセンス条項の変更 (MIT 以外への移行)。
- `AssignmentRecord` のフィールド構成変更 (CameraPath / DisplayIndex / ViewportRect / SenderName の追加・削除・型変更)。

## Architecture

### Architecture Pattern & Boundary Map

本パッケージは **Ports and Adapters (Hexagonal) アーキテクチャ** を採用する。コア抽象 (Ports) を Runtime アセンブリに配置し、具象実装 (Adapters) は後続 spec が追加する形で、映像伝送・永続化・ディスプレイ列挙の交換可能性を構造として保証する。

```mermaid
graph TB
    subgraph UserApp[User Application]
        UserScripts[User Scripts]
    end

    subgraph EditorAsm[Hidano.RuntimeDisplaySelector.Editor asmdef]
        EditorLayer[Editor Tools deferred]
    end

    subgraph RuntimeAsm[Hidano.RuntimeDisplaySelector asmdef]
        subgraph Ports[Core Abstractions this spec]
            IDIP[IDisplayInfoProvider]
            ISSS[ISpoutSenderStore]
            IDA[IDisplayAssigner]
            IAS[IAssignmentStore]
            SNP[SenderNamingPolicy]
        end

        subgraph Models[Value Types this spec]
            DI[DisplayInfo]
            AR[AssignmentRecord]
        end

        subgraph Facade[Facade deferred]
            FacadeLayer[MonoBehaviour Facade]
        end

        subgraph Adapters[Adapters deferred]
            DIPImpl[Win32 DisplayInfoProvider]
            SSSImpl[KlakSpout SenderStore]
            DAImpl[DisplayAssigner]
            ASImpl[Json AssignmentStore]
        end
    end

    subgraph ExtDeps[External Dependencies]
        URP[com.unity.render-pipelines.universal]
        KS[jp.keijiro.klak.spout 2.0.6+]
        NJ[com.unity.nuget.newtonsoft-json 3.2.1+]
    end

    UserScripts --> FacadeLayer
    FacadeLayer --> IDIP
    FacadeLayer --> ISSS
    FacadeLayer --> IDA
    FacadeLayer --> IAS
    IDIP -.implemented by.-> DIPImpl
    ISSS -.implemented by.-> SSSImpl
    IDA -.implemented by.-> DAImpl
    IAS -.implemented by.-> ASImpl
    DAImpl --> ISSS
    DAImpl --> SNP
    ASImpl --> NJ
    SSSImpl --> KS
    DIPImpl --> URP
    EditorLayer --> Ports
```

**アーキテクチャ統合方針**:
- **採用パターン**: Ports and Adapters。コア抽象を「Port」として固定し、後続 spec が「Adapter」を追加する。
- **ドメイン境界**: (1) ディスプレイ情報列挙、(2) 映像伝送 (Spout センダー)、(3) アサイン操作、(4) 永続化 の 4 ドメインを独立した Port として分離。
- **依存方向**: `User → Facade → Ports (interfaces) ← Adapters (concrete)` の一方向。Ports から Adapters への参照は存在しない (Ports は具象を知らない)。
- **新規コンポーネント根拠**: 将来の NDI / Syphon / persistent DataPath 等への切替を破壊的変更なしに行うための抽象化 (親要求 6.3 保守性・拡張性)。
- **Steering 準拠**: 現時点で `.kiro/steering/` にファイルは存在しないため、親要求定義書 (`Docs/runtime-display-selector-requirements.md`) を正の基準として整合を確認した。

### Technology Stack

| 層 | 選定 / バージョン | 本 spec における役割 | 備考 |
|---|---|---|---|
| ランタイム | Unity 6.3 (`6000.3`) / .NET Standard 2.1 | コア抽象の実行基盤 | `package.json` の `unity: "6000.3"` に固定。`unityRelease` は 0.1.0 では省略。 |
| レンダリング | `com.unity.render-pipelines.universal` | URP 依存宣言 (バージョン下限未指定 = Unity 6.3 同梱版) | 親要求 6.1 で URP 固定。 |
| 映像伝送 | `jp.keijiro.klak.spout` `>= 2.0.6` | Spout 送信の具象は後続 spec、本 spec は依存宣言のみ | Keijiro scoped registry から取得。README で登録手順を案内。 |
| シリアライズ | `com.unity.nuget.newtonsoft-json` `>= 3.2.1` | `AssignmentRecord` の JSON シリアライズを後続 spec で利用 | D-2 / D-5。Unity 公式配布の安定版 (現行 3.2.2 / Newtonsoft.Json 13.0.2 相当)。 |
| アセンブリ境界 | `.asmdef` (Runtime / Editor 分離) | Editor 専用コードを Standalone ビルドから除外 | Req 2 / Req 10.3。 |
| ライセンス | MIT | パッケージ全体に適用 | D-8 で pin。Req 1.8 / Req 9.6 / Req 9.7。 |

## File Structure Plan

### Directory Structure

```
RuntimeDisplaySelector/                                      # Unity プロジェクトルート (D-4)
└── Packages/
    └── com.hidano.runtime-display-selector/                 # UPM パッケージルート (D-1)
        ├── package.json                                     # Req 1
        ├── README.md                                        # Req 9.1 - 9.3, 9.7, 9.8
        ├── CHANGELOG.md                                     # Req 9.4, 9.5
        ├── LICENSE                                          # Req 9.6 (MIT)
        ├── Runtime/
        │   ├── Hidano.RuntimeDisplaySelector.asmdef         # Req 2.1, 2.3, 2.6, 2.7
        │   ├── Abstractions/                                # Port 群 (ピュア C# interfaces)
        │   │   ├── IDisplayInfoProvider.cs                  # Req 4
        │   │   ├── ISpoutSenderStore.cs                     # Req 5
        │   │   ├── IDisplayAssigner.cs                      # Req 6
        │   │   └── IAssignmentStore.cs                      # Req 7
        │   └── Models/                                      # 共通データ型 (immutable)
        │       ├── DisplayInfo.cs                           # Req 4.4 - 4.6
        │       ├── AssignmentRecord.cs                      # Req 7.3, 7.4, 7.7
        │       └── SenderNamingPolicy.cs                    # Req 8
        └── Editor/
            └── Hidano.RuntimeDisplaySelector.Editor.asmdef  # Req 2.2, 2.4, 2.5
                                                             # (本 spec では Editor コードは空)
```

上記以外のトップレベル (`Tests/`, `Samples~/`) は本 spec のスコープ外であり、後続 spec で追加される。`Assets/`, `Library/`, `Temp/`, `ProjectSettings/` はパッケージルート配下に含めない (Req 11.4)。

### Modified Files

本 spec は新規作成のみで、既存ファイルの変更は発生しない。ただし repo ルートの `Docs/`, `.kiro/`, `CLAUDE.md` は out-of-package として保持する (Req 11.2)。

**命名ポリシー補足**:
- `DisplayInfo` の論理番号プロパティは **`Index`** で固定する (R-E を本 spec で解決)。Req 4.4 / 4.8 の「0 始まり論理ディスプレイ番号」を表す。
- `AssignmentRecord` の論理番号プロパティは **`DisplayIndex`** で固定する。`DisplayInfo.Index` との名前衝突を回避し、「どのディスプレイに割り当てるか」の意図を明確化する。
- `SenderNamingPolicy` の既定プリフィックスは **`RuntimeDisplaySelector_Display_`**、既定テンプレートは **`{Prefix}{Index}`** とする (Req 8.2)。

## Requirements Traceability

| Requirement | 要旨 | Components | Interfaces | Flows |
|-------------|---------|------------|------------|-------|
| 1.1 - 1.10 | `package.json` UPM 準拠・依存宣言・ライセンス | `package.json` | (N/A) | Install Flow |
| 2.1 - 2.8 | Runtime / Editor `.asmdef` 分離 | `Hidano.RuntimeDisplaySelector.asmdef`, `Hidano.RuntimeDisplaySelector.Editor.asmdef` | (N/A) | (N/A) |
| 3.1 - 3.5 | 名前空間規約 | 全 Runtime / Editor 公開型 | 全 Ports | (N/A) |
| 4.1 - 4.8 | ディスプレイ情報抽象 | `IDisplayInfoProvider`, `DisplayInfo` | `IDisplayInfoProvider` | (N/A) |
| 5.1 - 5.7 | Spout センダー管理抽象 | `ISpoutSenderStore` | `ISpoutSenderStore` | Assignment Sequence |
| 6.1 - 6.8 | アサイン操作抽象 | `IDisplayAssigner` | `IDisplayAssigner` | Assignment Sequence |
| 7.1 - 7.8 | アサイン永続化抽象 | `IAssignmentStore`, `AssignmentRecord` | `IAssignmentStore` | Persistence Sequence |
| 8.1 - 8.6 | Spout センダー命名ポリシー | `SenderNamingPolicy` | `SenderNamingPolicy` | (N/A) |
| 9.1 - 9.8 | README / CHANGELOG / LICENSE | `README.md`, `CHANGELOG.md`, `LICENSE` | (N/A) | (N/A) |
| 10.1 - 10.5 | コアロジックのピュア C# 原則 | 全 Ports / Models | 全 Ports | (N/A) |
| 11.1 - 11.6 | バージョン整合性と配布形態 | `package.json`, `CHANGELOG.md`, パッケージルート | (N/A) | (N/A) |
| 12.1 - 12.5 | テストアセンブリ分離方針 (方針のみ) | `Tests/` 配下 (本 spec では空) | (N/A) | (N/A) |
| 13.1 - 13.4 | 親要求定義書トレーサビリティ | 全成果物 | (N/A) | (N/A) |

**親要求定義書 FR-ID 対応** (Req 13.1):
- 本 spec がカバー (抽象層): FR-01 (IDisplayInfoProvider/DisplayInfo), FR-02 / FR-03 / FR-05 / FR-06 (IDisplayAssigner), FR-04 (SenderNamingPolicy), FR-07 / FR-08 / FR-09 (IAssignmentStore/AssignmentRecord), FR-10 (API ファースト = 名前空間規約), FR-14 / FR-15 (ISpoutSenderStore).
- 後続 spec に委譲: FR-11 (Inspector) / FR-12 (サンプル) / FR-13 (多重配置検知) / FR-16 (Editor/Standalone 同一挙動) / FR-17 / FR-18 (受信アプリ対応)。

**FR-ID × 本 spec 成果物 マッピング表** (Req 13.1 / task 10.2 最終レビューによる閉じ込み):

| FR-ID | 要旨 | 本 spec での対応 | 委譲先 spec | 状態 |
|---|---|---|---|---|
| FR-01 | ディスプレイ一覧取得 (番号 / 名称 / 解像度) | `IDisplayInfoProvider.GetDisplays()` + `DisplayInfo` (Index/Name/Width/Height) の抽象定義 (Req 4) | `display-info-provider` (Win32 `EnumDisplayDevices` 具象) | 抽象 完了 |
| FR-02 | Camera のアサイン | `IDisplayAssigner.AssignCamera(camera, displayIndex, viewportRect?)` + `ISpoutSenderStore.AssignCamera(int, string, Camera)` (Req 5, 6) | `display-assignment`, `spout-sender-integration` | 抽象 完了 |
| FR-03 | RenderTexture のアサイン | `IDisplayAssigner.AssignRenderTexture(texture, displayIndex)` + `ISpoutSenderStore.AssignRenderTexture(int, string, RenderTexture)` (Req 5, 6) | `display-assignment`, `spout-sender-integration` | 抽象 完了 |
| FR-04 | Spout センダー名の命名規約 | `SenderNamingPolicy` (`DefaultPrefix = "RuntimeDisplaySelector_Display_"`, `DefaultTemplate = "{Prefix}{Index}"`, `Resolve(int)`, `WithPrefix`/`WithTemplate`) (Req 8) | `spout-sender-integration` (適用側), `entry-point-facade` (Inspector 上書き) | 抽象 完了 |
| FR-05 | アサイン解除 / 再アサイン | `IDisplayAssigner.Unassign(int)` + `ISpoutSenderStore.Release(int)` / `ReleaseAll()` + `AssignCamera/AssignRenderTexture` 再呼び出しの暗黙 Release 契約 (Req 5.4, 6.4) | `display-assignment`, `spout-sender-integration` | 抽象 完了 |
| FR-06 | ViewportRect 上書きによる分割表示 | `IDisplayAssigner.AssignCamera` の `viewportRect: Rect?` 引数 + `AssignmentRecord.ViewportRect: ViewportRectValue?` + XML doc 契約 (`null` は既存 `Camera.rect` 保持) (Req 6.3, 6.7) | `display-assignment` (具象での `Camera.rect` 反映) | 抽象 完了 |
| FR-07 | アサイン情報の保存 | `IAssignmentStore.Save(IReadOnlyList<AssignmentRecord>, string?)` + `AssignmentRecord` (CameraPath/DisplayIndex/ViewportRect/SenderName) (Req 7.1-7.4, 7.7) | `assignment-persistence` (JSON シリアライザ具象) | 抽象 完了 |
| FR-08 | アサイン情報の復元 | `IAssignmentStore.Load(string?)` + 失敗時無例外契約 (ログ出力のみ / 空リスト返却) を XML doc に明記 (Req 7.5) | `assignment-persistence` (Newtonsoft.Json 具象), `entry-point-facade` (自動復元フラグ) | 抽象 完了 |
| FR-09 | StreamingAssets 外保存 | `IAssignmentStore.Save/Load` の `path` オプション引数 + `Save` 書込失敗時の明示的エラーログ契約 (Req 7.2, 7.6) | `assignment-persistence` | 抽象 完了 |
| FR-10 | API ファーストの提供形態 | 全公開 API を `Hidano.RuntimeDisplaySelector` 名前空間 (Req 3) のピュア C# 抽象として定義。MonoBehaviour / ScriptableObject 非継承 (Req 10.1) | `entry-point-facade` (Facade MonoBehaviour + `static` アクセサ) | 抽象 完了 |
| FR-11 | Inspector 操作との等価性 | 本 spec では Editor asmdef の境界のみ用意 (コード本体は未配置) | `entry-point-facade` (Inspector UI) | 委譲 |
| FR-12 | 最小サンプルシーン | 本 spec では README `Receiver Setup` プレースホルダ節のみ提供 (Req 9.3) | `samples-and-docs` (`Samples~` / UPM Samples 機能) | 委譲 |
| FR-13 | エントリポイント多重配置検知 | 本 spec では抽象層のみ定義 (コアロジックは複数インスタンス化可能な設計: Req 10) | `entry-point-facade` (MonoBehaviour の `Awake`/`OnEnable` 検知) | 委譲 |
| FR-14 | Spout 送信の実装方針 | `package.json` に `jp.keijiro.klak.spout >= 2.0.6` を dependencies として宣言 (Req 1.5) + `ISpoutSenderStore` を薄いラッパー層の抽象として用意 (Req 5) | `spout-sender-integration` (KlakSpout ラッパー具象) | 抽象 完了 |
| FR-15 | Spout 送信モード (Camera / Texture) | `ISpoutSenderStore` に `AssignCamera` / `AssignRenderTexture` の 2 メソッドを別個に公開 (設計決定 R-A 解決, Req 5.3) | `spout-sender-integration` (KlakSpout `SpoutSender` ラップ具象) | 抽象 完了 |
| FR-16 | Editor / Standalone 同一挙動 | Runtime asmdef に `includePlatforms/excludePlatforms` を未指定として全プラットフォーム許容 (Req 2.3)。コア抽象はピュア C# で Editor / Standalone に同一シグネチャで解決可能 (Req 10.5) | `spout-sender-integration`, `display-info-provider` (Play Mode / Standalone 両対応具象) | 委譲 (前提条件のみ担保) |
| FR-17 | 対応受信アプリ (OBS / TouchDesigner) | README に `Receiver Setup (Placeholder)` 節を配置 (Req 9.3) | `samples-and-docs` (詳細手順) | 委譲 (placeholder のみ) |
| FR-18 | 受信側セットアップドキュメント | README に placeholder 節 + KlakSpout / Newtonsoft.Json のライセンス記載 (Req 9.3, 9.8) | `samples-and-docs` (詳細手順 / プラグインバージョン / 色空間注意事項) | 委譲 (placeholder のみ) |

上記により、親要求定義書 FR-01 ～ FR-18 の 18 項目すべてが「本 spec の抽象層成果物」もしくは「後続 spec への委譲」として明示的に位置づけられ、トレーサビリティ表が閉じる (task 10.2 観測可能な完了条件)。Req 13.4 の「親要求定義書に存在しない機能要件の新規導入」については、task 10.2 における XML doc 横断レビューで該当なしを確認済み (詳細は `traceability-review.md` 参照)。

## Components and Interfaces

### コンポーネント一覧

| Component | Domain/Layer | Intent | Req Coverage | Key Dependencies (P0/P1) | Contracts |
|---|---|---|---|---|---|
| `package.json` | メタデータ | UPM 識別・依存解決 | 1.1 - 1.10, 11.1 - 11.6 | Unity Package Manager (P0) | State (メタデータ) |
| `Hidano.RuntimeDisplaySelector.asmdef` | Runtime アセンブリ | Runtime コード境界 | 2.1, 2.3, 2.6, 2.7, 10.3 | URP (P0), KlakSpout (P0), Newtonsoft.Json (P1) | State |
| `Hidano.RuntimeDisplaySelector.Editor.asmdef` | Editor アセンブリ | Editor コード境界 | 2.2, 2.4, 2.5 | Runtime asmdef (P0) | State |
| `IDisplayInfoProvider` | Port (ディスプレイ列挙) | ディスプレイ列挙の抽象 | 4.1 - 4.8, 10.1 - 10.2 | `DisplayInfo` (P0) | Service |
| `DisplayInfo` | Value Object | ディスプレイ情報の不変値型 | 4.4 - 4.6, 4.8 | (なし) | State |
| `ISpoutSenderStore` | Port (映像伝送) | センダー生成・差替・解放の抽象 | 5.1 - 5.7, 10.1 - 10.2 | `SenderNamingPolicy` (P1), `UnityEngine.Camera` (P0), `UnityEngine.RenderTexture` (P0) | Service |
| `IDisplayAssigner` | Port (アサイン) | アサイン操作の抽象 | 6.1 - 6.8, 10.1 - 10.2 | `UnityEngine.Camera` (P0), `UnityEngine.RenderTexture` (P0), `UnityEngine.Rect` (P0) | Service |
| `IAssignmentStore` | Port (永続化) | アサイン保存・復元の抽象 | 7.1 - 7.8, 10.1 - 10.2 | `AssignmentRecord` (P0), Newtonsoft.Json (P1 / 具象 spec 側依存) | Service |
| `AssignmentRecord` | Value Object | アサイン情報の不変シリアライズ対象 | 7.3, 7.4, 7.7 | (なし) | State |
| `SenderNamingPolicy` | Value Object + 命名生成 | センダー名生成規約の表現 | 8.1 - 8.6 | (なし) | Service, State |
| `README.md` / `CHANGELOG.md` / `LICENSE` | ドキュメント | 利用者向け情報と MIT 宣言 | 9.1 - 9.8, 11.3 | (なし) | State |

### メタデータ層

#### `package.json`

| Field | Detail |
|---|---|
| Intent | UPM パッケージ識別・依存解決・配布メタデータの単一情報源 |
| Requirements | 1.1 - 1.10, 9.6, 11.1, 11.3, 11.6 |

**責務・制約**
- Req 1.1 - 1.10 を満たす必須フィールドを提供する。
- `version` (`0.1.0`) と `CHANGELOG.md` の最新エントリのバージョンを常に一致させる (Req 11.3 / 11.6)。

**依存**
- Outbound: Unity Package Manager — 解決処理 (P0)
- External: Unity Registry, Keijiro scoped registry — 依存取得 (P0)

**Contracts**: State [x]

##### State Schema

```json
{
  "name": "com.hidano.runtime-display-selector",
  "version": "0.1.0",
  "displayName": "Runtime Display Selector",
  "description": "Unity URP 向け、実行時に Camera / RenderTexture を論理ディスプレイへアサインして Spout センダーで送出するパッケージ。",
  "unity": "6000.3",
  "author": {
    "name": "Hidano",
    "url": "https://github.com/Hidano"
  },
  "license": "MIT",
  "keywords": ["spout", "display", "urp", "windows", "runtime", "multi-display"],
  "dependencies": {
    "com.unity.render-pipelines.universal": "17.3.0",
    "jp.keijiro.klak.spout": "2.0.6",
    "com.unity.nuget.newtonsoft-json": "3.2.1"
  }
}
```

- `unity` を `"6000.3"` (Unity 6.3) に固定 (Unity 公式マニフェスト仕様に準拠)。R-C を本 spec で解決。
- `unityRelease` は 0.1.0 では省略 (正式リリース版を前提)。
- URP のバージョン下限は Unity 6.3 同梱版に合わせ `17.3.0` を指定 (Unity 6.3 の URP 同梱バージョン)。具体値は `spec-impl` 時点で Unity 6.3 実機解決結果に合わせて調整可とする。
- Newtonsoft.Json は `3.2.1` 以上 (現行 3.2.2 Newtonsoft 13.0.2 相当) を下限とする (D-5)。
- `author.url` は任意フィールドで、未設定でもレビュー合格とする (Req 1.7 は `author` の存在のみ要求)。

**実装メモ**
- Integration: `Packages/manifest.json` に Keijiro scoped registry (`https://registry.npmjs.com`, scope `jp.keijiro`) の登録が必要 (README に手順記載)。
- Validation: `name` / `version` / `unity` / `dependencies` のいずれかが欠けた場合はレビュー不合格 (Req 1.9)。
- Risks: URP バージョン下限が Unity 6.3 のデフォルトから外れた場合、Unity Package Manager が解決失敗する可能性がある。

### アセンブリ層

#### `Hidano.RuntimeDisplaySelector.asmdef` (Runtime)

| Field | Detail |
|---|---|
| Intent | Runtime 公開 API の境界を定義し、Standalone ビルドに含める唯一のコアアセンブリ |
| Requirements | 2.1, 2.3, 2.6, 2.7, 10.3 |

**責務・制約**
- 全コア抽象・データ型を含む。
- `UnityEditor` 名前空間への直接参照を禁止 (Req 2.7)。
- `includePlatforms` / `excludePlatforms` は未指定 (全プラットフォーム許容、Standalone Windows を除外しない: Req 2.3)。

**Contracts**: State [x]

##### State Schema

```json
{
  "name": "Hidano.RuntimeDisplaySelector",
  "rootNamespace": "Hidano.RuntimeDisplaySelector",
  "references": [
    "Unity.RenderPipelines.Universal.Runtime",
    "Klak.Spout",
    "Newtonsoft.Json"
  ],
  "includePlatforms": [],
  "excludePlatforms": [],
  "allowUnsafeCode": false,
  "overrideReferences": false,
  "precompiledReferences": [],
  "autoReferenced": true,
  "defineConstraints": [],
  "versionDefines": [],
  "noEngineReferences": false
}
```

- `references` は KlakSpout の `Klak.Spout` / Newtonsoft.Json の `Newtonsoft.Json` アセンブリ名を記述 (後続 spec で具象が利用する前提で本 spec から宣言)。
- `autoReferenced: true` により、ユーザースクリプトは `using Hidano.RuntimeDisplaySelector;` のみで参照可能。
- Editor asmdef への参照は記述しない (Req 2.6)。

#### `Hidano.RuntimeDisplaySelector.Editor.asmdef` (Editor)

| Field | Detail |
|---|---|
| Intent | Editor 拡張コードの境界を定義し、Standalone ビルドから除外する |
| Requirements | 2.2, 2.4, 2.5 |

**責務・制約**
- Runtime asmdef を参照 (Req 2.5)。
- `includePlatforms` を `["Editor"]` に固定 (Req 2.4)。
- 本 spec では Editor コード本体は配置せず、asmdef ファイルのみを先行して用意する (後続 `entry-point-facade` / `display-info-provider` の Inspector UI 実装先として確保)。

**Contracts**: State [x]

##### State Schema

```json
{
  "name": "Hidano.RuntimeDisplaySelector.Editor",
  "rootNamespace": "Hidano.RuntimeDisplaySelector.Editor",
  "references": [
    "Hidano.RuntimeDisplaySelector"
  ],
  "includePlatforms": ["Editor"],
  "excludePlatforms": [],
  "allowUnsafeCode": false,
  "overrideReferences": false,
  "precompiledReferences": [],
  "autoReferenced": true,
  "defineConstraints": [],
  "versionDefines": [],
  "noEngineReferences": false
}
```

### Ports (コア抽象層)

> すべての Port は `Hidano.RuntimeDisplaySelector` 名前空間の Runtime アセンブリに配置し、`MonoBehaviour` / `ScriptableObject` を継承しない (Req 10.1 / 10.4)。XML doc コメントで契約を明示し、型シグネチャのみを提供する (具象実装は本 spec 外)。

#### `IDisplayInfoProvider`

| Field | Detail |
|---|---|
| Intent | ディスプレイ列挙操作の抽象化 |
| Requirements | 4.1 - 4.8, 10.1 - 10.2, 12.2 |

**責務・制約**
- 呼び出し時点の最新ディスプレイ構成を返す (Req 4.3)。
- 戻り値は読み取り専用コレクション (Req 4.2)。
- 列挙要素のインデックスと `DisplayInfo.Index` が一致する (Req 4.8)。
- 具象実装は本 spec では提供しない (Req 4.7)。

**依存**
- Outbound: `DisplayInfo` — 戻り値の要素型 (P0)

**Contracts**: Service [x]

##### Service Interface (C#)

```csharp
namespace Hidano.RuntimeDisplaySelector
{
    /// <summary>
    /// OS が認識しているディスプレイを列挙する抽象。呼び出すたびに最新のディスプレイ構成を返す。
    /// 具象実装は display-info-provider spec で提供される。
    /// </summary>
    public interface IDisplayInfoProvider
    {
        /// <summary>
        /// 現在 OS が認識しているディスプレイの読み取り専用一覧を返す。
        /// 戻り値のインデックス i と要素の <see cref="DisplayInfo.Index"/> は常に一致する (契約)。
        /// 呼び出し側はコレクションを書き換えてはならない (IReadOnlyList で担保)。
        /// </summary>
        /// <returns>0 始まりで昇順に並んだ <see cref="DisplayInfo"/> の読み取り専用リスト。</returns>
        System.Collections.Generic.IReadOnlyList<DisplayInfo> GetDisplays();
    }
}
```

- **前提条件**: 呼び出し側は複数スレッドから同時に呼び出さないことを推奨する (具象実装側の契約強化は後続 spec)。
- **事後条件**: 戻り値が `null` になることはない (空リストは許容、取得失敗は XML doc で具象実装に代替文字列要求)。
- **不変条件**: 戻り値コレクションの各要素は、呼び出し完了後に書き換えられない (`DisplayInfo` の immutability により担保、Req 4.5)。

**実装メモ**
- Integration: `display-info-provider` spec で Win32 `EnumDisplayDevices` ベースの具象を実装。
- Validation: `DisplayInfo.Name` 取得不能時は空文字ではなく説明的代替 (例: `"Unknown Display {Index}"`) を設定する契約を XML doc で明記 (Req 4.6)。
- Risks: ディスプレイ構成変化時に列挙順が変わる可能性があるが、本抽象は「呼び出し時点の最新値」のみ保証する (イベント通知は本 spec のスコープ外)。

#### `ISpoutSenderStore`

| Field | Detail |
|---|---|
| Intent | 論理ディスプレイ番号をキーとした Spout センダーの生成・差替・解放の抽象化 |
| Requirements | 5.1 - 5.7, 10.1 - 10.2, 12.2 |

**責務・制約**
- KlakSpout 固有型 (例: `Klak.Spout.SpoutSender`) を public surface に漏らさない (Req 5.5)。
- Camera 入力 (FR-02 / FR-15) と RenderTexture 入力 (FR-03 / FR-15) を別メソッドとして公開する (R-A を本 spec で解決: 単一メソッドのオーバーロードではなく、意図が明確な別メソッドを採用)。
- センダー名の決定は呼び出し側が `SenderNamingPolicy` を用いて行い、本インターフェースは解決済みセンダー名を受け取る (Req 5.6)。
- 具象実装は本 spec では提供しない (Req 5.7)。

**依存**
- Outbound: `UnityEngine.Camera` / `UnityEngine.RenderTexture` — 入力型 (P0)

**Contracts**: Service [x]

##### Service Interface (C#)

```csharp
namespace Hidano.RuntimeDisplaySelector
{
    /// <summary>
    /// 論理ディスプレイ番号をキーに Spout センダーを管理する抽象。
    /// 将来の代替伝送方式 (NDI 等) への差替を想定し、KlakSpout 固有型を公開シグネチャに含めない。
    /// 具象実装は spout-sender-integration spec で提供される。
    /// </summary>
    public interface ISpoutSenderStore
    {
        /// <summary>
        /// 指定された論理ディスプレイ番号に対し、指定センダー名で Camera 入力のセンダーを確保する。
        /// 既に同番号のセンダーが存在する場合は旧センダーを解放してから新しい Camera に差し替える (FR-05)。
        /// </summary>
        /// <param name="displayIndex">0 始まりの論理ディスプレイ番号。</param>
        /// <param name="senderName">送出に用いるセンダー名 (SenderNamingPolicy 等で生成された値)。空文字は不可。</param>
        /// <param name="camera">送出対象の Camera。null 不可。</param>
        void AssignCamera(int displayIndex, string senderName, UnityEngine.Camera camera);

        /// <summary>
        /// 指定された論理ディスプレイ番号に対し、指定センダー名で RenderTexture 入力のセンダーを確保する。
        /// 既存センダーが存在する場合は旧センダーを解放してから新しい RenderTexture に差し替える (FR-05)。
        /// </summary>
        /// <param name="displayIndex">0 始まりの論理ディスプレイ番号。</param>
        /// <param name="senderName">送出に用いるセンダー名 (SenderNamingPolicy 等で生成された値)。空文字は不可。</param>
        /// <param name="texture">送出対象の RenderTexture。null 不可。</param>
        void AssignRenderTexture(int displayIndex, string senderName, UnityEngine.RenderTexture texture);

        /// <summary>
        /// 指定された論理ディスプレイ番号に紐付くセンダーを解放する (FR-05)。
        /// 該当センダーが存在しない場合は no-op とし例外は投げない。
        /// </summary>
        /// <param name="displayIndex">0 始まりの論理ディスプレイ番号。</param>
        void Release(int displayIndex);

        /// <summary>
        /// 管理中の全センダーを解放する。シーン破棄・アプリケーション終了時の後始末に利用する。
        /// </summary>
        void ReleaseAll();

        /// <summary>
        /// 指定された論理ディスプレイ番号にアクティブなセンダーが存在するかを返す。
        /// </summary>
        bool Contains(int displayIndex);
    }
}
```

- **前提条件**: `senderName` は `null` / 空文字不可。`camera` / `texture` は `null` 不可 (契約違反は具象実装側で `ArgumentException` 系を投げる — XML doc に明記)。
- **事後条件**: `AssignCamera` / `AssignRenderTexture` 完了後、`Contains(displayIndex)` は `true` を返す。
- **不変条件**: `displayIndex` ごとのセンダーは単一 (同一番号への再アサインは暗黙の `Release` を含む)。

**実装メモ**
- Integration: `spout-sender-integration` spec で KlakSpout `Klak.Spout.SpoutSender` をラップする具象実装を提供。
- Validation: センダー名の重複検査は具象実装の責務 (同一センダー名を異なる displayIndex に割り当てる誤用は警告ログ推奨、契約強制は後続 spec)。
- Risks: 同一 displayIndex への複数 Camera アサインは、単一センダーに ViewportRect 合成で投入される想定 (FR-05 / FR-06)。`AssignCamera` の複数回呼び出しは「最後の Camera のみ有効」ではなく「複数 Camera の重ね描画」として扱えるよう、後続 `display-assignment` spec で詳細化する (R-A の残部分)。

#### `IDisplayAssigner`

| Field | Detail |
|---|---|
| Intent | Camera / RenderTexture を論理ディスプレイへアサインする操作の抽象化 |
| Requirements | 6.1 - 6.8, 10.1 - 10.2, 12.2 |

**責務・制約**
- Camera / RenderTexture アサイン、ViewportRect 指定、解除、現在状態取得の 4 操作を提供する。
- ViewportRect 未指定時は既存の `Camera.rect` を変更しない契約 (Req 6.3)。
- 複数 Camera を同一 displayIndex に ViewportRect 分割でアサインすることを許容 (Req 6.7 / FR-05 / FR-06)。
- 具象実装は本 spec では提供しない (Req 6.8)。

**依存**
- Outbound: `UnityEngine.Camera` / `UnityEngine.RenderTexture` / `UnityEngine.Rect` — 入力型 (P0)
- Outbound: `AssignmentRecord` — 状態返却型 (P0)

**Contracts**: Service [x]

##### Service Interface (C#)

```csharp
namespace Hidano.RuntimeDisplaySelector
{
    /// <summary>
    /// Camera / RenderTexture を論理ディスプレイ番号にアサインする操作の抽象。
    /// 具象実装は display-assignment spec で提供される。
    /// </summary>
    public interface IDisplayAssigner
    {
        /// <summary>
        /// Camera を論理ディスプレイ番号にアサインする (FR-02)。
        /// viewportRect が null の場合、既存の Camera.rect を変更しない (FR-06)。
        /// 無効な displayIndex (負値 / IDisplayInfoProvider が返す範囲外) が与えられた場合、具象実装は例外を投げる (契約)。
        /// 同一 displayIndex に複数 Camera を割り当てる場合は ViewportRect 分割で単一センダーに合成される (FR-05 / FR-06)。
        /// </summary>
        void AssignCamera(UnityEngine.Camera camera, int displayIndex, UnityEngine.Rect? viewportRect = null);

        /// <summary>
        /// RenderTexture を論理ディスプレイ番号にアサインする (FR-03)。
        /// </summary>
        void AssignRenderTexture(UnityEngine.RenderTexture texture, int displayIndex);

        /// <summary>
        /// 指定された論理ディスプレイ番号のアサインを解除する (FR-05)。
        /// 該当アサインが存在しない場合は no-op。
        /// </summary>
        void Unassign(int displayIndex);

        /// <summary>
        /// 現在のアサイン状態を読み取り専用コレクションとして返す。
        /// 要素の順序は displayIndex 昇順とする (契約)。
        /// </summary>
        System.Collections.Generic.IReadOnlyList<AssignmentRecord> GetCurrentAssignments();
    }
}
```

- **前提条件**: `camera` / `texture` は `null` 不可。`displayIndex` は 0 以上。
- **事後条件**: `AssignCamera` / `AssignRenderTexture` 完了後、`GetCurrentAssignments()` に対応レコードが含まれる。
- **不変条件**: 同一 `displayIndex` + 同一 `CameraPath` の組は `GetCurrentAssignments()` で重複しない。

**実装メモ**
- Integration: `display-assignment` spec が `ISpoutSenderStore` / `SenderNamingPolicy` を合成して具象を実装。
- Validation: `viewportRect` の値域 (0..1) は本 spec では強制しない (Unity 自体が許容するため、後続 spec の責務)。
- Risks: `AssignRenderTexture` の永続化は 0.1.0 では Camera のみ対象 (親要求 FR-07)。本 spec では `AssignmentRecord.CameraPath` を Camera 専用に設計し、RenderTexture は永続化対象外として明示。

#### `IAssignmentStore`

| Field | Detail |
|---|---|
| Intent | アサイン情報の保存・復元の抽象化 |
| Requirements | 7.1 - 7.8, 10.1 - 10.2, 12.2 |

**責務・制約**
- `Save(records, path?)` と `Load(path?)` を提供する (Req 7.1 / 7.2)。
- パス未指定時は具象実装が既定パスを決定する (既定は `Application.streamingAssetsPath/runtime-display-selector.json`、具象実装の責務)。
- `Load` 時にファイル未存在 / JSON パース失敗は例外を投げず、ログ出力のみ行い空リストを返す (Req 7.5)。
- `Save` 失敗時は明示的なエラーログを出力する (Req 7.6)。
- 具象実装は本 spec では提供しない (Req 7.8)。

**依存**
- Outbound: `AssignmentRecord` — 保存対象型 (P0)
- External (具象側): Newtonsoft.Json `com.unity.nuget.newtonsoft-json >= 3.2.1` (P1)

**Contracts**: Service [x]

##### Service Interface (C#)

```csharp
namespace Hidano.RuntimeDisplaySelector
{
    /// <summary>
    /// アサイン情報の永続化抽象。JSON 以外のフォーマットへの切替を破壊的変更なしに行えるよう、
    /// 保存先パスをオプションで受け取るシグネチャとする。
    /// 具象実装は assignment-persistence spec で提供される。
    /// </summary>
    public interface IAssignmentStore
    {
        /// <summary>
        /// アサイン情報を保存する (FR-07)。
        /// path が null の場合、具象実装の既定パスに保存する (FR-09)。
        /// 書き込み失敗時は例外を投げず、明示的なエラーログを出力して false 相当の状態で戻る (XML doc 契約)。
        /// </summary>
        /// <param name="records">保存対象のアサインレコード列。順序は呼び出し側が保証。</param>
        /// <param name="path">保存先ファイルパス。null の場合は具象実装既定パス。</param>
        void Save(System.Collections.Generic.IReadOnlyList<AssignmentRecord> records, string path = null);

        /// <summary>
        /// アサイン情報を復元する (FR-08)。
        /// ファイル未存在 / JSON パース失敗時は例外を投げず、ログ出力のみ行い空リストを返す (契約)。
        /// </summary>
        /// <param name="path">読込元ファイルパス。null の場合は具象実装既定パス。</param>
        /// <returns>読み込まれたアサインレコードの読み取り専用リスト。失敗時は空リスト。</returns>
        System.Collections.Generic.IReadOnlyList<AssignmentRecord> Load(string path = null);
    }
}
```

- **前提条件**: `records` は `null` 不可 (空リストは許容)。`path` は `null` またはプラットフォーム有効なパス文字列。
- **事後条件**: `Save` 成功時、同一 `path` を指定した `Load` が同等のレコード列を返す (Newtonsoft.Json のシリアライズが可逆である前提)。
- **不変条件**: `Load` は `records` の順序を呼び出し側に委ねる (具象実装は入力順を保持推奨)。

**実装メモ**
- Integration: `assignment-persistence` spec が Newtonsoft.Json `JsonConvert.SerializeObject` / `DeserializeObject<List<AssignmentRecord>>` を用いた具象を実装。
- Validation: `path` が `StreamingAssets` 外 (例: `persistentDataPath`) でも動作する契約 (FR-09)。
- Risks: 同時書き込み競合は本 spec では規定しない (単一プロセス前提)。

### Value Objects (共通データ型)

#### `DisplayInfo`

| Field | Detail |
|---|---|
| Intent | ディスプレイ情報の不変値型 |
| Requirements | 4.4, 4.5, 4.6, 4.8 |

**責務・制約**
- `Index` / `Name` / `Width` / `Height` の 4 プロパティを `readonly` または init-only で提供する。
- `struct` として実装し、GC 割当を避ける (`IReadOnlyList<DisplayInfo>` で列挙される前提)。

**Contracts**: State [x]

##### Type Definition (C#)

```csharp
namespace Hidano.RuntimeDisplaySelector
{
    /// <summary>
    /// OS が認識しているディスプレイの不変スナップショット。
    /// IDisplayInfoProvider.GetDisplays() の要素として用いられる。
    /// </summary>
    public readonly struct DisplayInfo
    {
        /// <summary>
        /// 0 始まりの論理ディスプレイ番号。OS の列挙順に付与される (FR-01)。
        /// IDisplayInfoProvider.GetDisplays() の戻り値のインデックス i と常に一致する (契約)。
        /// </summary>
        public int Index { get; }

        /// <summary>
        /// OS が報告するディスプレイ名。取得不能時は空文字ではなく説明的な代替文字列
        /// (例: "Unknown Display 0") が具象実装によって設定される (契約)。
        /// </summary>
        public string Name { get; }

        /// <summary>ディスプレイ幅 (ピクセル)。</summary>
        public int Width { get; }

        /// <summary>ディスプレイ高さ (ピクセル)。</summary>
        public int Height { get; }

        public DisplayInfo(int index, string name, int width, int height)
        {
            Index = index;
            Name = name ?? string.Empty;
            Width = width;
            Height = height;
        }
    }
}
```

- `readonly struct` で immutability を完全担保 (Req 4.5)。
- コンストラクタは `name` の null 防御のみ実装し、空文字の代替変換は具象実装に委譲 (Req 4.6)。

#### `AssignmentRecord`

| Field | Detail |
|---|---|
| Intent | アサイン情報の不変・シリアライズ可能な値型 |
| Requirements | 7.3, 7.4, 7.7 |

**責務・制約**
- `CameraPath` (`string`) / `DisplayIndex` (`int`) / `ViewportRect` (4 × `float`) / `SenderName` (optional `string`) を保持する。
- Newtonsoft.Json でシリアライズ / デシリアライズ可能な構造 (public プロパティ / parameterless constructor もしくは JSON コンストラクタを提供)。
- 不変性は「新インスタンス生成パターン (With-style)」で担保する (Req 7.7)。

**Contracts**: State [x]

##### Type Definition (C#)

```csharp
namespace Hidano.RuntimeDisplaySelector
{
    /// <summary>
    /// アサイン情報の永続化対象レコード。Newtonsoft.Json でシリアライズ可能。
    /// CameraPath はシーンルートから '/' 区切りのヒエラルキーパス (D-3, D-6)。
    /// DontDestroyOnLoad / 加算シーン / 重複パスの解決規則は display-assignment spec に委譲 (D-7)。
    /// </summary>
    public sealed class AssignmentRecord
    {
        /// <summary>シーンルートから '/' 区切りのヒエラルキーパス。Camera 識別子。</summary>
        public string CameraPath { get; }

        /// <summary>0 始まりの論理ディスプレイ番号。</summary>
        public int DisplayIndex { get; }

        /// <summary>
        /// ViewportRect (Camera.rect 相当)。null の場合は「既存の Camera.rect を変更しない」意図を示す (FR-06)。
        /// </summary>
        public ViewportRectValue? ViewportRect { get; }

        /// <summary>
        /// センダー名のカスタマイズ値。null の場合は SenderNamingPolicy の既定テンプレートに従う (FR-04)。
        /// </summary>
        public string SenderName { get; }

        [Newtonsoft.Json.JsonConstructor]
        public AssignmentRecord(
            string cameraPath,
            int displayIndex,
            ViewportRectValue? viewportRect,
            string senderName)
        {
            CameraPath = cameraPath ?? string.Empty;
            DisplayIndex = displayIndex;
            ViewportRect = viewportRect;
            SenderName = senderName;
        }

        /// <summary>ViewportRect を差し替えた新インスタンスを返す (不変性担保)。</summary>
        public AssignmentRecord WithViewportRect(ViewportRectValue? viewportRect)
            => new AssignmentRecord(CameraPath, DisplayIndex, viewportRect, SenderName);

        /// <summary>SenderName を差し替えた新インスタンスを返す。</summary>
        public AssignmentRecord WithSenderName(string senderName)
            => new AssignmentRecord(CameraPath, DisplayIndex, ViewportRect, senderName);
    }

    /// <summary>
    /// UnityEngine.Rect のシリアライズ用ピュア値型。Newtonsoft.Json が直接扱える。
    /// UnityEngine.Rect との相互変換は呼び出し側 (display-assignment spec) の責務。
    /// </summary>
    public readonly struct ViewportRectValue
    {
        public float X { get; }
        public float Y { get; }
        public float Width { get; }
        public float Height { get; }

        public ViewportRectValue(float x, float y, float width, float height)
        {
            X = x;
            Y = y;
            Width = width;
            Height = height;
        }
    }
}
```

- `AssignmentRecord` は `sealed class` とし、`With*` メソッドで不変性を担保 (Req 7.7)。
- `ViewportRectValue` を別途定義することで、`AssignmentRecord` が `UnityEngine.Rect` に直接依存せずシリアライズ可能となる (Req 10.2 の制約を緩和)。
- `SenderName` が null のときは `SenderNamingPolicy.Resolve(DisplayIndex)` が呼び出し側で使われる前提。

#### `SenderNamingPolicy`

| Field | Detail |
|---|---|
| Intent | センダー名生成規約の表現 (プリフィックス + テンプレート) |
| Requirements | 8.1 - 8.6 |

**責務・制約**
- `Prefix` / `Template` を保持し、`Resolve(int displayIndex)` でセンダー名文字列を生成する。
- 既定値: `Prefix = "RuntimeDisplaySelector_Display_"`, `Template = "{Prefix}{Index}"`。
- immutable (`readonly struct` ないし `sealed class`)。With-style でオーバーライド (Req 8.5)。
- `null` / 空文字のプリフィックス・テンプレートは `ArgumentException` を投げる (Req 8.6)。

**Contracts**: Service [x], State [x]

##### Type Definition (C#)

```csharp
namespace Hidano.RuntimeDisplaySelector
{
    /// <summary>
    /// Spout センダー名の生成規約。複数 Unity アプリ同時起動時の名前衝突を回避するため、
    /// プリフィックスおよびテンプレートを上書き可能とする (FR-04)。
    /// immutable。上書きは Withers で新インスタンスを生成する。
    /// </summary>
    public sealed class SenderNamingPolicy
    {
        /// <summary>既定プリフィックス。</summary>
        public const string DefaultPrefix = "RuntimeDisplaySelector_Display_";

        /// <summary>既定テンプレート ({Prefix} と {Index} のプレースホルダを含む)。</summary>
        public const string DefaultTemplate = "{Prefix}{Index}";

        /// <summary>既定ポリシーのシングルトン的ショートカット (不変なので共有可能)。</summary>
        public static SenderNamingPolicy Default { get; } = new SenderNamingPolicy(DefaultPrefix, DefaultTemplate);

        public string Prefix { get; }
        public string Template { get; }

        public SenderNamingPolicy(string prefix, string template)
        {
            if (string.IsNullOrEmpty(prefix))
                throw new System.ArgumentException("Prefix must not be null or empty.", nameof(prefix));
            if (string.IsNullOrEmpty(template))
                throw new System.ArgumentException("Template must not be null or empty.", nameof(template));
            Prefix = prefix;
            Template = template;
        }

        /// <summary>
        /// 論理ディスプレイ番号からセンダー名を生成する。
        /// Template 中の "{Prefix}" を Prefix で、"{Index}" を displayIndex の 10 進表記で置換する。
        /// </summary>
        public string Resolve(int displayIndex)
        {
            return Template
                .Replace("{Prefix}", Prefix)
                .Replace("{Index}", displayIndex.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }

        /// <summary>プリフィックスを上書きした新インスタンスを返す。</summary>
        public SenderNamingPolicy WithPrefix(string prefix) => new SenderNamingPolicy(prefix, Template);

        /// <summary>テンプレートを上書きした新インスタンスを返す。</summary>
        public SenderNamingPolicy WithTemplate(string template) => new SenderNamingPolicy(Prefix, template);
    }
}
```

- `Resolve` は副作用なし、決定論的。同一入力に対し同一出力を返す。
- `Default` は不変なのでスレッドセーフに共有可能 (Req 8.5)。

### ドキュメント層

#### `README.md` (スケルトン)

| Field | Detail |
|---|---|
| Intent | パッケージ目的・導入手順・ライセンスの起点 |
| Requirements | 9.1, 9.2, 9.3, 9.7, 9.8 |

**責務・制約**
- パッケージ目的 / 対応 Unity バージョン / 対応プラットフォームの概要 (Req 9.1)。
- Keijiro scoped registry 追加手順 (Req 9.2)。
- OBS Studio / TouchDesigner 受信セットアップのプレースホルダ節 (詳細は `samples-and-docs` spec に委譲可, Req 9.3)。
- MIT ライセンス表記 + `LICENSE` リンク (Req 9.7)。
- KlakSpout (Unlicense) / Newtonsoft.Json (Unity 配布版) の依存とライセンス明記 (Req 9.8)。

**スケルトン構成**:
```
# Runtime Display Selector
## Overview
## Requirements
## Installation
  ### 1. Add Keijiro Scoped Registry
  ### 2. Install the Package
## Usage (Coming Soon)
## Receiver Setup (Placeholder)
  ### OBS Studio
  ### TouchDesigner
## Dependencies and Licenses
  - KlakSpout (Unlicense)
  - Newtonsoft.Json for Unity (MIT)
  - URP
## License
  MIT (see [LICENSE](./LICENSE))
```

#### `CHANGELOG.md` (スケルトン)

| Field | Detail |
|---|---|
| Intent | バージョンごとの変更履歴 |
| Requirements | 9.4, 9.5, 11.3 |

**責務・制約**
- Keep a Changelog 形式 (Req 9.4)。
- `0.1.0` エントリで本 spec の成果物 (パッケージ骨格、コア抽象層) を列挙 (Req 9.5)。
- `package.json` の `version` と最新エントリが一致すること (Req 11.3 / 11.6)。

**初期エントリ例**:
```
# Changelog
All notable changes to this package are documented in this file.
The format is based on Keep a Changelog, and this project adheres to Semantic Versioning.

## [0.1.0] - YYYY-MM-DD
### Added
- UPM package skeleton (package.json, README, CHANGELOG, LICENSE).
- Runtime / Editor assembly definitions (Hidano.RuntimeDisplaySelector, Hidano.RuntimeDisplaySelector.Editor).
- Core abstractions: IDisplayInfoProvider, ISpoutSenderStore, IDisplayAssigner, IAssignmentStore.
- Value types: DisplayInfo, AssignmentRecord, ViewportRectValue, SenderNamingPolicy.
- MIT license.
```

#### `LICENSE` (MIT 全文)

| Field | Detail |
|---|---|
| Intent | MIT ライセンス本文の提供 |
| Requirements | 9.6, 1.8 |

**責務・制約**
- MIT License 標準本文 (Copyright (c) 2026 Hidano)。
- `package.json` の `license: "MIT"` と対応 (Req 1.8)。

## System Flows

### アサインフロー (参考: 後続 spec 実装時のシーケンス)

```mermaid
sequenceDiagram
    participant User as User Script
    participant Facade as Facade (MonoBehaviour, deferred)
    participant DA as IDisplayAssigner
    participant SNP as SenderNamingPolicy
    participant SS as ISpoutSenderStore

    User->>Facade: AssignCamera(cam, displayIndex, rect?)
    Facade->>DA: AssignCamera(cam, displayIndex, rect)
    DA->>SNP: Resolve(displayIndex)
    SNP-->>DA: "RuntimeDisplaySelector_Display_0"
    DA->>SS: AssignCamera(displayIndex, senderName, cam)
    SS-->>DA: ok
    DA-->>Facade: ok
    Facade-->>User: ok
```

上記は後続 spec 実装時の想定フロー。本 spec では `DA -> SNP -> SS` の責務分離のみを契約として確定する。

### 永続化フロー (参考)

```mermaid
sequenceDiagram
    participant User as User Script
    participant DA as IDisplayAssigner
    participant AS as IAssignmentStore

    User->>DA: GetCurrentAssignments()
    DA-->>User: IReadOnlyList<AssignmentRecord>
    User->>AS: Save(records, path?)
    AS-->>User: (void, errors logged only)

    Note over User,AS: Later / on app start
    User->>AS: Load(path?)
    AS-->>User: IReadOnlyList<AssignmentRecord> (empty on failure)
    User->>DA: AssignCamera per record
```

## Data Models

### Domain Model

本 spec が導入するデータ型は以下の通り (不変値オブジェクト中心)。

```mermaid
classDiagram
    class DisplayInfo {
        +int Index
        +string Name
        +int Width
        +int Height
    }
    class AssignmentRecord {
        +string CameraPath
        +int DisplayIndex
        +ViewportRectValue? ViewportRect
        +string SenderName
        +WithViewportRect(rect) AssignmentRecord
        +WithSenderName(name) AssignmentRecord
    }
    class ViewportRectValue {
        +float X
        +float Y
        +float Width
        +float Height
    }
    class SenderNamingPolicy {
        +string Prefix
        +string Template
        +Resolve(displayIndex) string
        +WithPrefix(prefix) SenderNamingPolicy
        +WithTemplate(template) SenderNamingPolicy
    }

    AssignmentRecord --> ViewportRectValue : optional
```

**業務ルール / 不変条件**:
- `DisplayInfo.Index` は `IDisplayInfoProvider.GetDisplays()` の要素インデックスと一致する (Req 4.8)。
- `AssignmentRecord.CameraPath` はシーンルートからの `/` 区切りパス。`null` は空文字に正規化される。
- `AssignmentRecord.ViewportRect` が `null` の場合、「既存 `Camera.rect` を変更しない」意図を表す (Req 6.3 / FR-06)。
- `SenderNamingPolicy.Prefix` / `Template` は `null` / 空文字不可 (コンストラクタで例外)。

### Data Contracts & Integration

**JSON シリアライズ形式** (具象実装 = `assignment-persistence` spec が利用):

```json
[
  {
    "CameraPath": "Root/Rig/MainCamera",
    "DisplayIndex": 0,
    "ViewportRect": {
      "X": 0.0,
      "Y": 0.0,
      "Width": 1.0,
      "Height": 1.0
    },
    "SenderName": null
  },
  {
    "CameraPath": "Root/Rig/SubCamera",
    "DisplayIndex": 0,
    "ViewportRect": {
      "X": 0.5,
      "Y": 0.0,
      "Width": 0.5,
      "Height": 1.0
    },
    "SenderName": "MyApp_Display_0_Sub"
  }
]
```

- Newtonsoft.Json の既定シリアライズで可読かつ安定 (プロパティ名は PascalCase のまま)。
- 後方互換: 将来のスキーマ変更時は `SchemaVersion` フィールドを追加可能な構造 (トップレベルは配列でなくオブジェクトに変更する破壊的変更が必要 → `assignment-persistence` spec で採用判断)。

## Error Handling

### Error Strategy

本 spec は抽象定義のみのため、エラーハンドリングの実行コードは存在しない。ただし契約として以下を XML doc に明記する。

| 状況 | 契約上の期待挙動 | 根拠 |
|---|---|---|
| `IDisplayAssigner` に無効な displayIndex | 具象実装が例外を投げる | Req 6.6 / FR-02 |
| `IAssignmentStore.Load` でファイル未存在 / パース失敗 | 例外を投げず、ログ出力のみ、空リストを返す | Req 7.5 / FR-08 |
| `IAssignmentStore.Save` で書込失敗 | 明示的エラーログを出力 (例外は任意) | Req 7.6 / FR-09 |
| `ISpoutSenderStore.Release` で対象未存在 | no-op (例外を投げない) | 本 spec 設計決定 |
| `SenderNamingPolicy` に null / 空文字 | コンストラクタで `ArgumentException` | Req 8.6 |

### Monitoring

後続 spec の責務。本 spec では `UnityEngine.Debug.Log` / `LogWarning` / `LogError` を用いた最小ロギング方針のみ宣言する。

## Testing Strategy

本 spec はテストコード本体を含まないが、以下の方針を後続 spec に引き継ぐ (Req 12 / D-9)。

### Default sections

- **Unit Tests (EditMode) — 方針のみ**:
  - `SenderNamingPolicy.Resolve(0)` が `"RuntimeDisplaySelector_Display_0"` を返す。
  - `SenderNamingPolicy` のコンストラクタが null / 空文字プリフィックスで `ArgumentException` を投げる。
  - `AssignmentRecord.WithViewportRect(newRect)` が元インスタンスを変更せず新インスタンスを返す。
  - `DisplayInfo` の値型セマンティクスが readonly で担保される (コンパイルエラーで検出)。
  - モック `IDisplayInfoProvider` / `ISpoutSenderStore` を注入した `IDisplayAssigner` 具象テスト (後続 spec で実装)。

- **Integration Tests**: 後続 spec の責務 (KlakSpout 実機送信、Newtonsoft.Json ラウンドトリップ等)。

- **配置方針**:
  - `Packages/com.hidano.runtime-display-selector/Tests/Runtime/*.asmdef` (EditMode / PlayMode テスト用)
  - `Packages/com.hidano.runtime-display-selector/Tests/Editor/*.asmdef` (Editor 専用テスト用)
  - テスト asmdef は Runtime / Editor asmdef への一方向参照のみ許容 (Req 12.5)。

- **本 spec 時点での状態**: `Tests/` ディレクトリは未作成で問題ない (Req 12.4)。

## Supporting References

- **親要求定義書**: `Docs/runtime-display-selector-requirements.md` — FR-01 〜 FR-18 の正文 (Req 13 トレーサビリティ用)。
- **spec requirements**: `.kiro/specs/package-foundation/requirements.md` — Dig セクションの D-1 〜 D-9、Remaining Risks R-A 〜 R-E の判断根拠。
- **外部依存**:
  - Unity 6.3 package manifest: <https://docs.unity3d.com/6000.3/Documentation/Manual/upm-manifestPkg.html> — `unity: "6000.3"` フォーマット確認済 (R-C 解決)。
  - Newtonsoft Json for Unity: <https://docs.unity3d.com/Packages/com.unity.nuget.newtonsoft-json@3.2/manual/index.html> — 3.2.x / Newtonsoft 13.0.2 相当を確認。
  - KlakSpout 2.0.6 — Keijiro scoped registry 経由で取得 (README に登録手順記載)。
