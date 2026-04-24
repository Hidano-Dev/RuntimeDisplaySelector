# Design Document

## Overview

本設計は `RuntimeDisplaySelector` パッケージの「アサイン情報永続化」機能の具象実装を定義する。`package-foundation` spec が抽象として整備した `IAssignmentStore` インターフェースおよび `AssignmentRecord` 値型に対し、Newtonsoft.Json をバックエンドとする具象クラス `JsonAssignmentStore` を提供する。本具象はピュア C# クラスとして Runtime アセンブリに配置され、`IDisplayAssigner` / `IDisplayInfoProvider` をコンストラクタ注入で受け取って復元時のアサイン再適用と論理番号有効性検証を行う。

**Purpose**: アサイン情報を JSON ファイルへ保存し、起動時または手動要求で復元する機能を提供することで、親要求定義書 FR-07 / FR-08 / FR-09 を充足する。
**Users**: パッケージ利用者 (Unity アプリ開発者) は Facade (`entry-point-facade`) 経由または直接 `JsonAssignmentStore` を生成し、Save / Load / Restore API を呼び出す。運用者は保存された JSON ファイルを手編集することで現場毎の微調整を行える。
**Impact**: v0.1.0 では Camera アサインのみを永続化対象とする。アサインの自動復元タイミング (起動直後 / 手動) は Facade 側の責務であり、本 spec は同期 API のみを提供する。

### Goals
- `IAssignmentStore` 契約 (package-foundation Req 7) を逸脱しない具象 `JsonAssignmentStore` の提供
- Newtonsoft.Json による可読性の高い JSON シリアライズ (Version 0.1.0, Records[] 構造) と手編集互換性
- StreamingAssets 既定 + 任意パス上書きの二面サポートによる FR-09 充足
- Save / Load / Restore 全経路での非例外フォールバック (`ArgumentNullException` のみ fail-fast)
- 原子的リネームによる Save 中断耐性 (FR-09 運用前提)
- `display-assignment` spec Req 9 で pin された CameraPath 規則の「逆引き」適用による安定した Camera 解決

### Non-Goals
- RenderTexture アサインの永続化 (v0.1.0 スコープ外、Req 9 / 親要求定義書 FR-07 ノート)
- JSON スキーマバージョニング / マイグレーション機構 (将来要件、Req 11.7)
- 自動復元タイミング (シーンロード後 / Awake 直後) の発火制御 (`entry-point-facade` spec の責務、Req 6.7)
- `IDisplayAssigner` 具象の提供 / CameraPath 生成規則の定義 / Win32 列挙具象 (他 spec の責務、Req 11)
- 非同期 API (`async`/`await`) / 暗号化 / 改ざん検出

## Boundary Commitments

### This Spec Owns
- `JsonAssignmentStore` 具象クラスの実装 (`IAssignmentStore` を実装)
- JSON ルート構造 (`Version: int`, `Records: AssignmentRecord[]`) の定義と v0.1.0 での `Version = 1` pin
- 既定保存先パス (`Application.streamingAssetsPath` 配下 / `runtime-display-selector.json`) の決定
- 保存時の原子的リネーム (temp → `File.Replace` / `File.Move` 置換) 手順
- Load / Save / Restore の同期 API シグネチャと戻り値型 (`RestoreResult` 値型を本 spec で定義)
- 復元時の CameraPath 逆引きロジック (display-assignment Req 9 規則の検索側適用)
- 復元時の論理番号有効性検証 (`IDisplayInfoProvider` を呼び出し毎に再列挙)
- Camera 対象のみサポート方針の具体化 (CameraPath 空 / null レコードの保存除外・復元スキップ)
- `RenderTexture` アサインが永続化対象外である旨の警告ログポリシー

### Out of Boundary
- `IAssignmentStore` / `AssignmentRecord` / `DisplayInfo` 抽象・共通型の定義 (`package-foundation` spec が所有)
- `IDisplayAssigner` 具象 / Camera アサイン本体ロジック (`display-assignment` spec が所有)
- CameraPath 生成規則 (DontDestroyOnLoad / 加算シーン / 兄弟インデックスの決定アルゴリズム) の定義 (`display-assignment` spec Req 9 が所有。本 spec は「逆引き側」のみ定義)
- Win32 API によるディスプレイ列挙 (`display-info-provider` spec が所有)
- 起動タイミング制御 / Inspector UI / static アクセサ (`entry-point-facade` spec が所有)
- Spout センダーのライフサイクル (`spout-sender-integration` spec が所有)
- 非同期 I/O / 暗号化 / 改ざん検出 (将来要件)

### Allowed Dependencies
- **Upstream specs**:
  - `package-foundation` (Runtime アセンブリ / 名前空間 / `IAssignmentStore` / `AssignmentRecord` / `DisplayInfo` / Newtonsoft.Json 依存宣言)
  - `display-assignment` (`IDisplayAssigner` 抽象 / Req 9 CameraPath 規則)
  - `display-info-provider` (`IDisplayInfoProvider` 抽象 / Req 5 ホットプラグ追従契約)
- **Frameworks / Libraries**:
  - `Newtonsoft.Json` (`com.unity.nuget.newtonsoft-json >= 3.2.1`) — JSON シリアライザ
  - `System.IO` / `System.Text` — ファイル I/O、UTF-8 エンコーディング
  - `UnityEngine` (`Application`, `Camera`, `Debug`, `SceneManagement.Scene`, `SceneManagement.SceneManager`) — パス定数、Camera 参照、ログ、Scene 列挙
- **Dependency direction constraint**:
  - `JsonAssignmentStore` は抽象 (`IAssignmentStore` / `IDisplayAssigner` / `IDisplayInfoProvider`) へのみ依存し、他 spec の具象型 (`DisplayAssigner` / `Win32DisplayInfoProvider` 等) を直接参照しない
  - Editor 専用名前空間 (`UnityEditor.*`) を参照しない

### Revalidation Triggers
以下の変更が発生した場合、本 spec と依存側 spec の再検証が必要となる:
- `IAssignmentStore` / `AssignmentRecord` / `DisplayInfo` のシグネチャ変更 (package-foundation)
- `IDisplayAssigner` の Camera アサイン API シグネチャ変更 (display-assignment)
- `IDisplayInfoProvider` の列挙 API シグネチャ変更 / `DisplayInfo.LogicalIndex` 契約変更 (display-info-provider)
- CameraPath 生成規則の追加・変更 (display-assignment Req 9)
- JSON スキーマの `Version` 昇格 (v0.2.x+ でのマイグレーション要件発生時)
- 保存先パス既定値の変更 (StreamingAssets → persistentDataPath への切替方針変更時)

## Architecture

### Architecture Pattern & Boundary Map

```mermaid
graph TB
    subgraph UserLayer[User / Facade layer]
        Facade[entry-point-facade MonoBehaviour]
    end
    subgraph CoreLogic[Core logic pure C-sharp]
        Store[JsonAssignmentStore]
        RestoreResult[RestoreResult value type]
    end
    subgraph UpstreamAbstractions[package-foundation abstractions]
        IStore[IAssignmentStore]
        IAssigner[IDisplayAssigner]
        IProvider[IDisplayInfoProvider]
        Record[AssignmentRecord]
        Info[DisplayInfo]
    end
    subgraph DownstreamConcretes[Other specs concretes]
        Assigner[DisplayAssigner concrete]
        Provider[Win32DisplayInfoProvider concrete]
    end
    subgraph ExternalDeps[External]
        Newtonsoft[Newtonsoft.Json 3.2.1]
        FileIO[System.IO File and Directory]
        UnityScene[UnityEngine SceneManager]
    end

    Facade -->|owns and invokes| Store
    Store -.implements.-> IStore
    Store -->|ctor injection| IAssigner
    Store -->|ctor injection| IProvider
    Store -->|serialize Records| Newtonsoft
    Store -->|atomic write| FileIO
    Store -->|reverse lookup CameraPath| UnityScene
    Store -->|returns| RestoreResult
    Store -->|reads and writes| Record
    IAssigner -.implemented by.-> Assigner
    IProvider -.implemented by.-> Provider
    Store -.uses enumeration of.-> Info
```

**Architecture Integration**:
- **Selected pattern**: Repository + Dependency Injection。永続化層として `IAssignmentStore` 抽象を本 spec が具象化し、復元時に必要な上位 API (`IDisplayAssigner`) と外部状態 (`IDisplayInfoProvider`) をコンストラクタ経由で注入する。Unity ライフサイクル非依存。
- **Domain / feature boundaries**: 本 spec は「JSON 永続化」と「CameraPath 逆引き」の 2 つのドメイン責務のみを所有。アサイン本体 / 列挙本体 / 起動制御は上位・下位 spec に委譲。
- **Existing patterns preserved**: package-foundation Req 10 のピュア C# 原則、Req 2 の Runtime / Editor アセンブリ分離、Req 3 の名前空間規約。
- **New components rationale**:
  - `JsonAssignmentStore`: 唯一の具象クラス。`IAssignmentStore` の実装に加え、Restore API を合成 (Load + CameraPath 逆引き + 論理番号検証 + `IDisplayAssigner` への再適用) する。
  - `RestoreResult` 値型: 復元結果のサマリ (AppliedCount / SkippedCount / LoadedFromDefaultState) を呼び出し側に返すため導入 (Req 6.5 / D-12)。
  - `PersistedAssignmentDocument` 内部 DTO: JSON ルートオブジェクトの Newtonsoft マッピング用 (Version + Records)。本 spec の内部実装詳細として `internal` で閉じる。
- **Steering compliance**: プロジェクト `CLAUDE.md` に従い、日本語で design.md を生成し、ピュア C# + 非例外フォールバック方針を維持。

### Dependency Direction

```
Newtonsoft.Json / System.IO / UnityEngine core types
            ↑
package-foundation abstractions (IAssignmentStore / AssignmentRecord / DisplayInfo / IDisplayAssigner / IDisplayInfoProvider)
            ↑
JsonAssignmentStore (this spec) ← depends only on abstractions, never on other specs' concretes
            ↑
entry-point-facade (downstream, invokes this spec through IAssignmentStore)
```

各層は左側 (下位) からのみインポート可能。逆方向の依存は禁止。`JsonAssignmentStore` は `DisplayAssigner` / `Win32DisplayInfoProvider` といった他 spec の具象型を名指しで参照しない。

### Technology Stack

| Layer | Choice / Version | Role in Feature | Notes |
|-------|------------------|-----------------|-------|
| Serialization | `com.unity.nuget.newtonsoft-json >= 3.2.1` | AssignmentRecord コレクションの JSON 直列化 / 逆直列化 | package-foundation D-2 / D-5 と整合。v0.1.0 では `JsonConvert.SerializeObject` / `JsonConvert.DeserializeObject<T>` を使用し、`Formatting.Indented` + UTF-8 BOM なし + LF 改行で出力。 |
| Data / Storage | Plain JSON file on local filesystem | アサイン状態の永続化 | 既定パス `Application.streamingAssetsPath/runtime-display-selector.json`。任意絶対パス上書き可。 |
| File I/O | `System.IO.File`, `System.IO.Directory`, `System.IO.FileStream`, `System.IO.StreamWriter`, `System.Text.UTF8Encoding(false)` | 原子的書き込み (temp + `File.Replace` / `File.Move`) | `File.Replace` は既存ファイル必須のため、初回書き込みは `File.Move` フォールバック。詳細は Error Handling 節参照。 |
| Scene lookup | `UnityEngine.SceneManagement.SceneManager`, `UnityEngine.SceneManagement.Scene`, `UnityEngine.Object.FindObjectsByType<Camera>` | CameraPath からの Camera 逆引き | `FindObjectsByType` (Unity 6.x 推奨) を用い、`Camera.gameObject.scene` でシーン判定。`DontDestroyOnLoad` シーンは `scene.name == "DontDestroyOnLoad"` 相当で判定。 |
| Logging | `UnityEngine.Debug.LogWarning` / `Debug.LogError` | 非例外フォールバック通知 | Editor / Standalone 共通。 |
| Runtime | Unity 6.3 / URP / Windows Standalone (x86 / x64) | 実行環境 | package-foundation Req 1.3 / 6.1 と整合。 |

> Newtonsoft.Json 選定の詳細比較は `package-foundation` spec D-2 / D-5 にて完了済み。本 spec はその決定を継承する。`File.Replace` と `File.Move` の使い分け理由は Error Handling 節参照。

## File Structure Plan

本 spec は `package-foundation` で確立された UPM パッケージレイアウトの `Runtime/` 配下にコードを追加する。Editor 専用コードは発生しない。

### Directory Structure

```
RuntimeDisplaySelector/
└── Packages/
    └── com.hidano.runtime-display-selector/
        └── Runtime/
            └── Persistence/                         # 本 spec の追加ドメイン
                ├── JsonAssignmentStore.cs           # IAssignmentStore 具象 (public)
                ├── RestoreResult.cs                 # Restore API 戻り値の値型 (public, immutable struct)
                └── Internal/
                    └── PersistedAssignmentDocument.cs  # JSON ルート DTO (internal)
```

- `Runtime/Persistence/JsonAssignmentStore.cs` — `JsonAssignmentStore` public クラス。`IAssignmentStore` を実装し、Save / Load / Restore の各 API を提供する。CameraPath 逆引き・論理番号検証・原子的書き込みの全ロジックをこのクラスにカプセル化する。
- `Runtime/Persistence/RestoreResult.cs` — `RestoreResult` public 読み取り専用構造体。`AppliedCount` / `SkippedCount` / `LoadedFromDefaultState` の 3 プロパティを持つ。呼び出し側 (`entry-point-facade`) が復元結果を可視化するために使用。
- `Runtime/Persistence/Internal/PersistedAssignmentDocument.cs` — Newtonsoft.Json にマッピングするための internal DTO。`Version: int` と `Records: AssignmentRecord[]` のみを持つ。本 spec の内部実装詳細であり、公開サーフェスに露出しない。

### Modified Files
- 本 spec では既存ファイルを変更しない (`package-foundation` が整備した `.asmdef` や `package.json` はそのまま利用)。

### Dependency Direction of Files
- `JsonAssignmentStore.cs` → `RestoreResult.cs` (戻り値として参照)
- `JsonAssignmentStore.cs` → `Internal/PersistedAssignmentDocument.cs` (internal 型として利用)
- `JsonAssignmentStore.cs` → `package-foundation` Runtime 公開型 (`IAssignmentStore`, `AssignmentRecord`, `IDisplayAssigner`, `IDisplayInfoProvider`, `DisplayInfo`)
- 逆方向の依存は発生しない。

## System Flows

### Save Flow (FR-07 + FR-09 原子的書き込み)

```mermaid
sequenceDiagram
    participant Caller
    participant Store as JsonAssignmentStore
    participant FS as File system
    participant Log as Debug log

    Caller->>Store: Save(records, optional path)
    Store->>Store: ArgumentNullException check on records
    Store->>Store: Resolve target path (optional or default)
    Store->>Store: Filter records with empty or null CameraPath
    alt Filtered count > 0
        Store->>Log: LogWarning about RenderTexture not persisted in v0.1.0
    end
    Store->>Store: Serialize Version=1 and Records[] via Newtonsoft
    Store->>FS: EnsureDirectoryExists(target directory)
    Store->>FS: Write to temp file (UTF-8 no BOM LF indented)
    alt target file already exists
        Store->>FS: File.Replace(temp, target, backup=null)
    else target file does not exist
        Store->>FS: File.Move(temp, target)
    end
    alt Success
        Store-->>Caller: return true
    else IOException or UnauthorizedAccessException etc.
        Store->>FS: Cleanup temp file (best-effort)
        Store->>Log: LogError with exception type + message + path
        Store-->>Caller: return false
    end
```

**Key decisions**:
- 一時ファイルは `{target}.tmp` 命名で同一ディレクトリに作成する。同一ボリュームに置くことで `File.Replace` / `File.Move` のアトミック性を NTFS / ReFS 上で成立させる (R-B 緩和)。
- `File.Replace` は destination が既存ファイルのときのみ機能するため、初回書き込みは `FileNotFoundException` を検知して `File.Move` にフォールバックする。
- 書き込み失敗時は `false` 戻り値と `Debug.LogError` の併用で通知し、例外は呼び出し元へ伝播させない (Req 4.2 / 4.3)。

### Load Flow (FR-08 非例外フォールバック)

```mermaid
flowchart TB
    Start([Load path optional]) --> CheckNullArg{path null<br/>argument class valid?}
    CheckNullArg -- invalid --> ThrowANE[ArgumentNullException]
    CheckNullArg -- valid --> ResolvePath[Resolve target path]
    ResolvePath --> FileExists{File exists?}
    FileExists -- No --> LogWarnMissing[LogWarning file missing]
    LogWarnMissing --> ReturnEmpty1[Return empty IReadOnlyList]
    FileExists -- Yes --> ReadBytes[Read file bytes]
    ReadBytes -- IOException --> LogErrorIO[LogError IO]
    LogErrorIO --> ReturnEmpty2[Return empty IReadOnlyList]
    ReadBytes -- Success --> Deserialize[Deserialize via Newtonsoft]
    Deserialize -- JsonException --> LogErrorParse[LogError parse]
    LogErrorParse --> ReturnEmpty3[Return empty IReadOnlyList]
    Deserialize -- Success --> CheckVersion{Version == 1?}
    CheckVersion -- No --> LogWarnVersion[LogWarning unsupported version]
    LogWarnVersion --> ReturnEmpty4[Return empty IReadOnlyList]
    CheckVersion -- Yes --> ReturnRecords[Return Records as IReadOnlyList]
```

**Key decisions**:
- ファイル不存在は初回起動で想定される想定内ケースのため `LogWarning` レベル、JSON パース失敗や I/O 例外は想定外ケースのため `LogError` レベルで区別する (Req 5.1 / 5.2 / 5.3)。
- 全ての非例外ケースで `IReadOnlyList<AssignmentRecord>` の空コレクションを返し、`null` は返さない (Req 5.6 / 5.7)。
- `Version != 1` は将来バージョンの書き込みを検知するガードとして機能し、安全側で「既定状態」として扱う (Req 2.6)。

### Restore Flow (FR-08 with Camera reverse lookup and display index validation)

```mermaid
sequenceDiagram
    participant Caller
    participant Store as JsonAssignmentStore
    participant Provider as IDisplayInfoProvider
    participant Scene as UnityEngine.SceneManager
    participant Assigner as IDisplayAssigner
    participant Log as Debug log

    Caller->>Store: Restore(optional path)
    Store->>Store: Load records via Load flow (above)
    alt LoadedFromDefaultState
        Store-->>Caller: RestoreResult(0, 0, LoadedFromDefaultState=true)
    else Records present
        Store->>Provider: Enumerate displays (single call, cached for this Restore)
        Provider-->>Store: IReadOnlyList DisplayInfo
        loop for each AssignmentRecord
            Store->>Store: Check CameraPath not empty or null
            alt CameraPath empty or null
                Store->>Log: LogWarning CameraPath empty v0.1.0 skip
                Store->>Store: SkippedCount++
            else CameraPath valid
                Store->>Store: Validate LogicalIndex present in Provider result
                alt invalid
                    Store->>Log: LogWarning invalid logical index
                    Store->>Store: SkippedCount++
                else valid
                    Store->>Scene: Reverse lookup Camera by CameraPath
                    alt Camera not found
                        Store->>Log: LogWarning CameraPath not resolved
                        Store->>Store: SkippedCount++
                    else Camera found
                        Store->>Assigner: Assign(camera, logicalIndex, viewportRect)
                        alt Assigner throws
                            Store->>Log: LogError assignment failure
                            Store->>Store: SkippedCount++
                        else success
                            Store->>Store: AppliedCount++
                        end
                    end
                end
            end
        end
        Store-->>Caller: RestoreResult(AppliedCount, SkippedCount, LoadedFromDefaultState=false)
    end
```

**Key decisions**:
- `IDisplayInfoProvider` は Restore 1 回の呼び出しにつき 1 回だけ列挙する (Req 8.4 の「キャッシュしない」はアサイン API 呼び出しまたぎを意味し、単一 Restore 内の反復では同一スナップショットを使って良いと解釈する。display-info-provider Req 5.2 と整合)。
- 個別レコードの失敗は他のレコードへ影響させず、`SkippedCount` を加算して継続する (Req 6.6 / D-11)。
- `IDisplayAssigner` が例外を投げた場合も本 spec はそれを catch して `SkippedCount` 加算 + `LogError` し、Restore 全体は継続する (Req 6.6 + Req 8.5 例外隠蔽禁止の狭間は「下位層例外は Restore API からは伝播させず、スキップ扱いにしてログ出力する」方針とする。Req 8.5 は `IDisplayInfoProvider` の例外のみを対象とし、そちらは伝播させる)。

### CameraPath Reverse Lookup Algorithm

```mermaid
flowchart TB
    Start([Input CameraPath string]) --> Tokenize[Parse prefixes and tokens]
    Tokenize --> HasDDoL{Has DontDestroyOnLoad prefix?}
    HasDDoL -- Yes --> ScopeDDoL[Scope search to DontDestroyOnLoad scene]
    HasDDoL -- No --> HasSceneName{Has sceneName prefix?}
    HasSceneName -- Yes --> ScopeScene[Scope search to named loaded scene]
    HasSceneName -- No --> ScopeAll[Scope search to all loaded scenes]
    ScopeDDoL --> WalkHierarchy[Walk hierarchy tokens with sibling index]
    ScopeScene --> WalkHierarchy
    ScopeAll --> WalkHierarchy
    WalkHierarchy --> MatchSibling{For each token name with optional idx<br/>find child?}
    MatchSibling -- No --> Unresolved[Return null Camera not found]
    MatchSibling -- Yes leaf --> CheckCameraComponent{Leaf has Camera component?}
    CheckCameraComponent -- No --> Unresolved
    CheckCameraComponent -- Yes --> ReturnCamera[Return Camera reference]
```

**Key decisions**:
- 規則の適用順序は Req 7.2 で pin 済み: 「DontDestroyOnLoad プレフィックス → シーン名プレフィックス → 基本パス (兄弟インデックス付き)」を決定論的に適用。
- `name[idx]` 形式のパースは `System.Text.RegularExpressions.Regex` (例: `^(?<name>.+?)(?:\[(?<idx>\d+)\])?$`) で行い、`idx` が省略されている場合は 0 番目 (または単一兄弟) を選択。
- 探索は読み取り専用で、GameObject ヒエラルキーを変更しない (Req 7.7)。

## Requirements Traceability

| Requirement | Summary | Components | Interfaces | Flows |
|-------------|---------|------------|------------|-------|
| 1.1 | `IAssignmentStore` の具象 `JsonAssignmentStore` を提供 | `JsonAssignmentStore` | `IAssignmentStore` (package-foundation) | — |
| 1.2 | Runtime アセンブリ配置 | `JsonAssignmentStore` | — | — |
| 1.3 | `Hidano.RuntimeDisplaySelector` 名前空間配下 | `JsonAssignmentStore` | — | — |
| 1.4 | `IDisplayAssigner` / `IDisplayInfoProvider` をコンストラクタ注入 | `JsonAssignmentStore` | Constructor signature | — |
| 1.5 | `IDisplayAssigner` が null の場合 `ArgumentNullException` | `JsonAssignmentStore` | Constructor | — |
| 1.6 | `IDisplayInfoProvider` が null の場合 `ArgumentNullException` | `JsonAssignmentStore` | Constructor | — |
| 1.7 | `IAssignmentStore` 契約網羅、追加メンバを抽象に逆流させない | `JsonAssignmentStore` | `IAssignmentStore` | — |
| 2.1 | Newtonsoft.Json (3.2.1+) を採用 | `JsonAssignmentStore`, `PersistedAssignmentDocument` | `JsonConvert.SerializeObject / DeserializeObject<T>` | Save / Load flows |
| 2.2 | ルート JSON オブジェクトに `Version` + `Records[]` を含める | `PersistedAssignmentDocument` | JSON schema | Save flow |
| 2.3 | `Version = 1` を v0.1.0 で出力 | `PersistedAssignmentDocument` | JSON schema | Save flow |
| 2.4 | `AssignmentRecord` フィールドをそのまま JSON 化 | `PersistedAssignmentDocument` | JSON schema | Save flow |
| 2.5 | UTF-8 (BOM なし) + LF + 2 スペースインデント | `JsonAssignmentStore` | `UTF8Encoding(false)` + `Formatting.Indented` | Save flow |
| 2.6 | `Version` 欠落 / 非 `1` の場合は警告ログ + 既定状態 | `JsonAssignmentStore` | — | Load flow (Version check branch) |
| 2.7 | JSON パース失敗で例外を伝播させず Req 5 フォールバック適用 | `JsonAssignmentStore` | — | Load flow (JsonException branch) |
| 3.1 | 既定パス `Application.streamingAssetsPath/runtime-display-selector.json` | `JsonAssignmentStore` | `DefaultFileName` const | Save / Load flows |
| 3.2 | Save / Load API がオプションパス引数を受ける | `JsonAssignmentStore` | API signature | Save / Load flows |
| 3.3 | 非 null パスの場合は当該パスを使用 | `JsonAssignmentStore` | Path resolution | Save / Load flows |
| 3.4 | パス上書きにディレクトリ制限を課さない | `JsonAssignmentStore` | Path resolution | — |
| 3.5 | Save 時にディレクトリが存在しない場合は作成する | `JsonAssignmentStore` | `Directory.CreateDirectory` | Save flow |
| 3.6 | StreamingAssets の注意事項を XML doc に明記 | `JsonAssignmentStore` | XML doc | — |
| 4.1 | Save はシリアライズ + ファイル書き込み試行 | `JsonAssignmentStore` | Save API | Save flow |
| 4.2 | I/O 例外を catch して `LogError` (例外型 + メッセージ + パス) | `JsonAssignmentStore` | Save API | Save flow |
| 4.3 | Save で例外を呼び出し元に伝播させない | `JsonAssignmentStore` | Save API | Save flow |
| 4.4 | Save は `bool` 戻り値で成否通知 | `JsonAssignmentStore` | Save API signature | Save flow |
| 4.5 | 引数 null は `ArgumentNullException` (fail-fast、ログなし) | `JsonAssignmentStore` | Save API | — |
| 4.6 | 原子的リネームで既存ファイルを破損させない | `JsonAssignmentStore` | `File.Replace` / `File.Move` | Save flow |
| 4.7 | `UnityEngine.Debug.LogError` を使用 | `JsonAssignmentStore` | Logging | Save flow |
| 5.1 | ファイル不存在は `LogWarning` + 空リスト返却 | `JsonAssignmentStore` | Load API | Load flow |
| 5.2 | JSON パース失敗は `LogError` + 空リスト返却 | `JsonAssignmentStore` | Load API | Load flow |
| 5.3 | I/O 例外は `LogError` + 空リスト返却 | `JsonAssignmentStore` | Load API | Load flow |
| 5.4 | Load は `ArgumentNullException` 以外の例外を伝播させない | `JsonAssignmentStore` | Load API | Load flow |
| 5.5 | Load の null 引数は `ArgumentNullException` | `JsonAssignmentStore` | Load API | — |
| 5.6 | Load 成功時は `IReadOnlyList<AssignmentRecord>` を返却 | `JsonAssignmentStore` | Load API | Load flow |
| 5.7 | 失敗時も常に空コレクションを返し `null` を返さない | `JsonAssignmentStore` | XML doc | Load flow |
| 6.1 | `Restore` API が Load + 適用を 1 呼び出しで完結 | `JsonAssignmentStore` | Restore API | Restore flow |
| 6.2 | 自動復元フラグを Store 側で所有しない | `JsonAssignmentStore` | (intentional absence) | — |
| 6.3 | Load-only API を別途提供 | `JsonAssignmentStore` | Load API | Load flow |
| 6.4 | Restore の内部順序: Load → 検証 → Assigner 呼び出し | `JsonAssignmentStore` | Restore API | Restore flow |
| 6.5 | `RestoreResult` 値型を返す | `RestoreResult`, `JsonAssignmentStore` | Return type | Restore flow |
| 6.6 | 個別レコード失敗でも他を継続 | `JsonAssignmentStore` | Restore API | Restore flow (skip branches) |
| 6.7 | モード切替は Facade が制御する旨を XML doc に明記 | `JsonAssignmentStore` | XML doc | — |
| 7.1 | 全ロードシーン + DontDestroyOnLoad を検索 | `JsonAssignmentStore` | CameraPath reverse lookup | Reverse lookup flow |
| 7.2 | display-assignment Req 9 規則の逆引き適用 | `JsonAssignmentStore` | CameraPath parser | Reverse lookup flow |
| 7.3 | `[DontDestroyOnLoad]/` プレフィックスで探索範囲限定 | `JsonAssignmentStore` | CameraPath parser | Reverse lookup flow |
| 7.4 | `{sceneName}::` プレフィックスで探索範囲限定 | `JsonAssignmentStore` | CameraPath parser | Reverse lookup flow |
| 7.5 | 兄弟インデックス `name[idx]` を解釈 | `JsonAssignmentStore` | CameraPath parser | Reverse lookup flow |
| 7.6 | Camera 未解決時はスキップ + `LogWarning` | `JsonAssignmentStore` | Restore API | Restore flow / Reverse lookup |
| 7.7 | 逆引きは副作用なし (読み取り専用) | `JsonAssignmentStore` | — | — |
| 7.8 | スキップは `RestoreResult.SkippedCount` に加算 | `JsonAssignmentStore`, `RestoreResult` | — | Restore flow |
| 8.1 | Restore 時に `IDisplayInfoProvider` で有効集合取得 | `JsonAssignmentStore` | Restore API | Restore flow |
| 8.2 | `LogicalIndex == n` の存在で有効判定 | `JsonAssignmentStore` | Validation helper | Restore flow |
| 8.3 | 無効番号は `LogWarning` + スキップ | `JsonAssignmentStore` | Restore API | Restore flow |
| 8.4 | Restore 時点で Provider を呼び出し (起動時キャッシュしない) | `JsonAssignmentStore` | Restore API | Restore flow |
| 8.5 | Provider 例外は隠蔽せず呼び出し元へ伝播 | `JsonAssignmentStore` | Restore API | Restore flow (Provider error path) |
| 8.6 | スキップは `SkippedCount` に加算 | `JsonAssignmentStore`, `RestoreResult` | — | Restore flow |
| 8.7 | 最も近い番号への補正は行わない | `JsonAssignmentStore` | — | — |
| 9.1 | Camera アサインのみ永続化対象 | `JsonAssignmentStore` | Save / Restore API | Save / Restore flows |
| 9.2 | 保存時に CameraPath 空 / null を除外 + 1 回の `LogWarning` | `JsonAssignmentStore` | Save API | Save flow |
| 9.3 | 復元時に CameraPath 空 / null をスキップ + `LogWarning` | `JsonAssignmentStore` | Restore API | Restore flow |
| 9.4 | RenderTexture が v0.1.0 対象外である旨を XML doc に明記 | `JsonAssignmentStore` | XML doc | — |
| 9.5 | 未知フィールドが混在しても例外を投げない | `JsonAssignmentStore` / Newtonsoft default | — | Load flow |
| 10.1 | ピュア C# クラスとして定義 (MonoBehaviour 非継承) | `JsonAssignmentStore` | — | — |
| 10.2 | Unity ライフサイクルに依存しない | `JsonAssignmentStore` | — | — |
| 10.3 | `new` で直接インスタンス化可能 | `JsonAssignmentStore` | Constructor | — |
| 10.4 | `UnityEditor` 名前空間を参照しない | `JsonAssignmentStore` | — | — |
| 10.5 | EditMode テストでモック注入可能 | `JsonAssignmentStore` | Constructor | — |
| 10.6 | 任意パスを Save / Load に渡せる (テスト用) | `JsonAssignmentStore` | API signature | — |
| 10.7 | MonoBehaviour / Editor 専用型依存は review で reject | `JsonAssignmentStore` | — | — |
| 11.1 | `IDisplayAssigner` 具象は提供しない | — (absence) | — | — |
| 11.2 | Facade / Prefab / Inspector UI / static アクセサは提供しない | — (absence) | — | — |
| 11.3 | 起動タイミング制御は提供しない | — (absence) | — | — |
| 11.4 | Win32 API 列挙具象は提供しない | — (absence) | — | — |
| 11.5 | `IAssignmentStore` / `AssignmentRecord` を再定義しない | — (absence) | — | — |
| 11.6 | CameraPath 生成規則は定義しない (逆引きのみ) | `JsonAssignmentStore` | — | — |
| 11.7 | JSON マイグレーションは提供しない (`Version = 1` のみ) | `JsonAssignmentStore` | — | Load flow (Version mismatch branch) |
| 11.8 | 境界侵害時は spec 間調整を提起 | — (process) | — | — |

## Components and Interfaces

### Summary

| Component | Domain / Layer | Intent | Req Coverage | Key Dependencies (P0/P1) | Contracts |
|-----------|----------------|--------|--------------|--------------------------|-----------|
| `JsonAssignmentStore` | Core / Persistence | `IAssignmentStore` の Newtonsoft.Json バックエンド具象。Save / Load / Restore API を一箇所にカプセル化 | 1.1–1.7, 2.x, 3.x, 4.x, 5.x, 6.x, 7.x, 8.x, 9.x, 10.x, 11.6–11.7 | `IAssignmentStore` (P0), `IDisplayAssigner` (P0), `IDisplayInfoProvider` (P0), Newtonsoft.Json (P0), `System.IO` (P0), `UnityEngine.SceneManagement` (P0) | Service, State |
| `RestoreResult` | Core / Persistence | Restore API の戻り値。適用数・スキップ数・既定状態フラグの最小 3 フィールド | 6.5, 7.8, 8.6 | `AssignmentRecord` (P2, reference) | State |
| `PersistedAssignmentDocument` (internal) | Core / Persistence (internal) | JSON ルート `Version` + `Records[]` の Newtonsoft DTO | 2.2, 2.3, 2.4 | Newtonsoft.Json (P0), `AssignmentRecord` (P0) | Service (internal) |

### Core / Persistence

#### JsonAssignmentStore

| Field | Detail |
|-------|--------|
| Intent | `IAssignmentStore` を Newtonsoft.Json で具象化し、Save / Load / Restore API を提供する唯一のクラス |
| Requirements | 1.1, 1.2, 1.3, 1.4, 1.5, 1.6, 1.7, 2.1, 2.2, 2.3, 2.4, 2.5, 2.6, 2.7, 3.1, 3.2, 3.3, 3.4, 3.5, 3.6, 4.1, 4.2, 4.3, 4.4, 4.5, 4.6, 4.7, 5.1, 5.2, 5.3, 5.4, 5.5, 5.6, 5.7, 6.1, 6.2, 6.3, 6.4, 6.5, 6.6, 6.7, 7.1, 7.2, 7.3, 7.4, 7.5, 7.6, 7.7, 7.8, 8.1, 8.2, 8.3, 8.4, 8.5, 8.6, 8.7, 9.1, 9.2, 9.3, 9.4, 9.5, 10.1, 10.2, 10.3, 10.4, 10.5, 10.6, 10.7, 11.6, 11.7 |
| Owner / Reviewers | Core persistence team |

**Responsibilities & Constraints**
- `IAssignmentStore` の契約を満たす Save / Load API、および本 spec の追加メンバ (Restore) を提供する。追加メンバは抽象に逆流させず具象クラスの public メンバとする (Req 1.7)。
- 保存先パスの解決 (既定 StreamingAssets または引数による上書き) と、保存ディレクトリの事前作成 (Req 3.5)。
- JSON シリアライズ / デシリアライズを `PersistedAssignmentDocument` DTO を介して行う。
- 原子的書き込み (一時ファイル + `File.Replace` / `File.Move`) を実施する (Req 4.6)。
- CameraPath 逆引き (全ロードシーン + DontDestroyOnLoad の探索) と論理番号有効性検証を行い、有効なレコードのみ `IDisplayAssigner` へ再適用する。
- 全ての非例外エラー経路で `UnityEngine.Debug.LogWarning` / `LogError` を出力し、例外は `ArgumentNullException` のみ呼び出し元へ伝播させる。
- 状態 (`_displayAssigner`, `_displayInfoProvider`) はコンストラクタで固定。インスタンスはスレッド非安全 (Unity メインスレッド専用)。複数インスタンス化は許容されるがロック機構は提供しない。

**Dependencies**
- Inbound: `entry-point-facade` (Facade) — Save / Load / Restore を呼び出す (P0 — Downstream)。`samples-and-docs` — サンプルコード利用 (P2)。
- Outbound: `IDisplayAssigner` — 復元時の Camera アサイン再適用 (P0)。`IDisplayInfoProvider` — 論理番号有効性検証 (P0)。
- External: `Newtonsoft.Json` `JsonConvert` / `JsonSerializer` — JSON 変換 (P0)。`System.IO.File`, `System.IO.Directory`, `System.Text.UTF8Encoding(false)` — 原子的ファイル書き込み (P0)。`UnityEngine.SceneManagement.SceneManager`, `UnityEngine.Object.FindObjectsByType<Camera>` — Camera 逆引き用の Scene 列挙 (P0)。`UnityEngine.Application.streamingAssetsPath` — 既定パス解決 (P0)。`UnityEngine.Debug` — ログ出力 (P1)。

External dependency details (API signatures, version compatibility, rate limits) の詳細背景は `package-foundation` spec D-2 / D-5 を参照。本 spec では Newtonsoft 3.2.1+ の `JsonConvert.SerializeObject(object, Formatting, JsonSerializerSettings)` と `JsonConvert.DeserializeObject<T>(string, JsonSerializerSettings)` を標準 API として使用する。

**Contracts**: Service [x] / API [ ] / Event [ ] / Batch [ ] / State [x]

##### Service Interface

```csharp
namespace Hidano.RuntimeDisplaySelector
{
    /// <summary>
    /// Newtonsoft.Json backed implementation of <see cref="IAssignmentStore"/>.
    /// Provides Save, Load, and Restore APIs for Camera assignments.
    /// Pure C# class; requires no Unity lifecycle hooks.
    /// StreamingAssets default path may be non-writable depending on install location;
    /// callers may override with Application.persistentDataPath via the optional path argument.
    /// Automatic vs manual restore timing is controlled by the entry-point-facade spec, not this store.
    /// RenderTexture assignments are out of scope in v0.1.0.
    /// </summary>
    public sealed class JsonAssignmentStore : IAssignmentStore
    {
        public const string DefaultFileName = "runtime-display-selector.json";
        public const int CurrentSchemaVersion = 1;

        public JsonAssignmentStore(
            IDisplayAssigner displayAssigner,
            IDisplayInfoProvider displayInfoProvider);

        // IAssignmentStore contract
        bool Save(IReadOnlyList<AssignmentRecord> records, string? filePath = null);
        IReadOnlyList<AssignmentRecord> Load(string? filePath = null);

        // Additional member (declared on concrete only, not promoted to the abstraction)
        RestoreResult Restore(string? filePath = null);
    }
}
```

- **Preconditions**:
  - Constructor: both `displayAssigner` と `displayInfoProvider` が非 null であること。`null` は `ArgumentNullException` (Req 1.5 / 1.6)。
  - `Save`: `records` が非 null。`null` は `ArgumentNullException` (Req 4.5)。個別要素の `null` は許容せず、サニタイズせずに例外とする (package-foundation `AssignmentRecord` が struct の場合は該当しない)。
  - `Load` / `Restore`: `filePath` は null 許容 (null の場合は既定値を使用)。string 自体の argument null は構造的に発生しないが、空文字列は `ArgumentException` として拒否する (Req 5.5 と整合: 契約違反のプログラミングエラーは fail-fast)。
- **Postconditions**:
  - `Save` 成功時: `filePath` (または既定) に有効な JSON ファイルが存在。戻り値 `true`。
  - `Save` 失敗時: 一時ファイルは削除され、既存ファイル (あれば) は破損せず元の状態を維持。戻り値 `false` + `LogError`。
  - `Load` 成功時: `IReadOnlyList<AssignmentRecord>` (要素数 >= 0)。
  - `Load` 失敗時 (ファイル不存在 / パース失敗 / I/O 例外 / Version 不一致): 空の `IReadOnlyList<AssignmentRecord>`。`null` は返却しない (Req 5.7)。
  - `Restore`: `RestoreResult` (非 null)。`AppliedCount + SkippedCount` は JSON 内の Records 数 (CameraPath 空でスキップしたものも含む) と整合する。`LoadedFromDefaultState == true` は Load が空の結果を返した場合のみ。
- **Invariants**:
  - 保存された JSON は `UTF-8 (BOM なし)` + `LF 改行` + `2 スペースインデント` + `Version = 1` を常に満たす。
  - Restore 実行中に `IDisplayInfoProvider` が返した結果は単一 Restore 内でのみキャッシュされ、Restore 完了後には破棄される。
  - `JsonAssignmentStore` 自身は内部状態 (キャッシュ / 既定アサイン / デフォルト設定) を保持しない。全ての状態は呼び出し毎の引数または依存オブジェクト側にある。

##### State Management
- **State model**: ステートレス (インスタンス状態はコンストラクタ注入された依存のみ)。Save / Load / Restore は副作用を外部 (ファイルシステム / `IDisplayAssigner` 内部) に委譲する。
- **Persistence & consistency**: JSON ファイル書き込みは `File.Replace` / `File.Move` による原子的置換で整合性を担保。書き込み失敗時は既存ファイルを変更しない (Req 4.6)。
- **Concurrency strategy**: Unity メインスレッド専用を想定 (`FindObjectsByType` / `SceneManager` がメインスレッド API のため)。複数 `JsonAssignmentStore` インスタンスが同一ファイルへ並行書き込みする場合の排他制御は提供しない。利用側が直列化責務を持つ。XML doc にその旨を明記。

**Implementation Notes**
- **Integration**:
  - `entry-point-facade` の MonoBehaviour Facade が `JsonAssignmentStore` を `new` して内部フィールドに保持する想定。Facade は Inspector 設定 (自動復元フラグ / カスタムパス) を読み取って Save / Restore をトリガする。
  - `display-assignment` spec の `DisplayAssigner` 具象が `IDisplayAssigner` として注入される。本 spec は具象型を知らない。
  - `display-info-provider` spec の `Win32DisplayInfoProvider` 具象が `IDisplayInfoProvider` として注入される。テスト時は `InMemoryDisplayInfoProvider` 等のモックに差し替え可能。
- **Validation**:
  - コンストラクタ引数の null 検証 (Req 1.5 / 1.6)。
  - Save 引数 `records` の null 検証 (Req 4.5)。
  - 保存先ディレクトリが存在しない場合の作成 (`Directory.CreateDirectory`、Req 3.5)。
  - JSON デシリアライズ後の `Version` 値検証 (Req 2.6)。
  - 各 `AssignmentRecord` に対する (a) CameraPath 非空 / (b) LogicalIndex 有効 / (c) Camera 解決 の 3 段階検証 (Req 7 / 8 / 9)。
- **Risks**:
  - **R-A (StreamingAssets 書き込み不可)**: `UnauthorizedAccessException` を Save 時に catch して `LogError`。README (`samples-and-docs`) で `Application.persistentDataPath` 切替手順を案内 (本 spec 外対応)。
  - **R-B (非 NTFS ファイルシステム上の `File.Replace` アトミック性)**: Windows Standalone + NTFS を主対象とし、ネットワークドライブ等での挙動はベストエフォート。XML doc で注意喚起。
  - **R-C (兄弟インデックスの揺れ)**: 動的生成された Camera の増減で CameraPath と実行時状態が乖離する。Req 7.6 のスキップで縮退し、README FAQ で手編集手順を案内 (本 spec 外対応)。

#### RestoreResult

| Field | Detail |
|-------|--------|
| Intent | Restore API の戻り値。復元結果の可視化 (適用数・スキップ数・既定状態フラグ) |
| Requirements | 6.5, 7.8, 8.6 |
| Owner / Reviewers | Core persistence team |

**Responsibilities & Constraints**
- immutable value type (`readonly struct` または class with init-only properties)。
- 最小構成の 3 フィールド: `AppliedCount: int`, `SkippedCount: int`, `LoadedFromDefaultState: bool`。
- 失敗理由の詳細列挙は v0.1.0 では含めない (R-D の将来拡張として記録)。

**Dependencies**
- Inbound: `JsonAssignmentStore.Restore` — 戻り値として生成 (P0)。`entry-point-facade` — 結果表示 (P2)。
- Outbound: なし。
- External: なし。

**Contracts**: Service [ ] / API [ ] / Event [ ] / Batch [ ] / State [x]

##### State Management

```csharp
namespace Hidano.RuntimeDisplaySelector
{
    /// <summary>
    /// Summary of a restore operation. Immutable snapshot returned by JsonAssignmentStore.Restore.
    /// </summary>
    public readonly struct RestoreResult
    {
        public int AppliedCount { get; }
        public int SkippedCount { get; }
        public bool LoadedFromDefaultState { get; }

        public RestoreResult(int appliedCount, int skippedCount, bool loadedFromDefaultState);
    }
}
```

- **State model**: 値型、immutable snapshot。
- **Persistence & consistency**: 値型のため永続化や同期の考慮は不要。
- **Concurrency strategy**: 値型のため並行アクセス安全。

**Implementation Notes**
- **Integration**: `entry-point-facade` spec が Inspector または UI に表示する想定。
- **Validation**: コンストラクタで `AppliedCount >= 0` / `SkippedCount >= 0` の軽量 assertion を設ける (負値は論理バグ)。
- **Risks**: フィールド増強 (例: `FailureDetails: IReadOnlyList<string>`) が将来要件化された場合、値型の互換性確保のため追加フィールドのみで済むよう設計。v0.2.x で変更する場合は後方互換性レビューを行う (R-D)。

#### PersistedAssignmentDocument (internal)

| Field | Detail |
|-------|--------|
| Intent | JSON ルート `Version` + `Records[]` の Newtonsoft シリアライズ用 DTO。本 spec の内部実装詳細 |
| Requirements | 2.2, 2.3, 2.4 |
| Owner / Reviewers | Core persistence team |

**Responsibilities & Constraints**
- `internal` 型として `Hidano.RuntimeDisplaySelector.Internal` サブ名前空間に配置 (package-foundation Req 3.4 と整合)。
- Newtonsoft.Json の属性 (`[JsonProperty]`) を使って JSON フィールド名を明示的に `Version` / `Records` にピンする (リネーム耐性)。
- `AssignmentRecord` は package-foundation が Newtonsoft-friendly に定義しているため、追加の converter は不要 (package-foundation Req 7.4 前提)。

**Dependencies**
- Inbound: `JsonAssignmentStore` (P0 — only caller)
- Outbound: `AssignmentRecord` (package-foundation) (P0)
- External: Newtonsoft.Json 属性 (P0)

**Contracts**: Service [ ] / API [ ] / Event [ ] / Batch [ ] / State [x]

##### State Management

```csharp
namespace Hidano.RuntimeDisplaySelector.Internal
{
    internal sealed class PersistedAssignmentDocument
    {
        [JsonProperty("Version")]
        public int Version { get; set; }

        [JsonProperty("Records")]
        public AssignmentRecord[] Records { get; set; } = System.Array.Empty<AssignmentRecord>();
    }
}
```

- **State model**: mutable POCO (Newtonsoft 逆直列化のため setter 必要)。
- **Persistence & consistency**: JSON ファイル 1 件 = `PersistedAssignmentDocument` インスタンス 1 件。
- **Concurrency strategy**: `JsonAssignmentStore` のローカル変数として生成・廃棄するため共有されない。

**Implementation Notes**
- **Integration**: `JsonAssignmentStore` 内の `Save` / `Load` でのみ使用。外部公開しない。
- **Validation**: `Version` フィールドの値検証は `JsonAssignmentStore.Load` 側で行う (Req 2.6)。
- **Risks**: 将来の Version 昇格時にマイグレーション層を追加する場合、本 DTO を `v1`, `v2` 等のサブ型に分離する拡張余地を残す (現在は単一スキーマのみ)。

## Data Models

### Domain Model

本 spec は新規集約を導入せず、package-foundation が定義した `AssignmentRecord` 値型を再利用する。永続化ファイルの集約ルートは `PersistedAssignmentDocument` (internal) で、以下のドメイン不変条件を持つ:

- `PersistedAssignmentDocument` は単一の `Version: int` と、`AssignmentRecord` の配列 `Records` を保持する。
- `Version` はスキーマバージョン識別子。v0.1.0 では `1` 固定。将来のスキーマ変更時に昇格。
- `Records` 配列の各要素は `AssignmentRecord`。v0.1.0 では `CameraPath` が非空のもののみ有効 (Req 9)。
- 同一 JSON ファイル内での `(CameraPath, LogicalIndex)` 組合せの一意性は本 spec では保証しない (保存元 `IDisplayAssigner` のクエリ結果が一意性を持つことに依存する。ミラー送出の場合は同一 CameraPath が複数 LogicalIndex に現れる)。

### Logical Data Model

#### JSON Schema (v0.1.0, `Version = 1`)

```json
{
  "Version": 1,
  "Records": [
    {
      "CameraPath": "Root/Group/Camera[1]",
      "LogicalIndex": 0,
      "ViewportRect": { "X": 0.0, "Y": 0.0, "Width": 1.0, "Height": 1.0 },
      "SenderNameOverride": null
    }
  ]
}
```

**Notes**:
- `ViewportRect` の内部フィールド名 (`X`, `Y`, `Width`, `Height`) は `AssignmentRecord` の実装に従う (package-foundation Req 7.3)。本 spec ではそれらをそのまま JSON 化する (Req 2.4)。
- `SenderNameOverride` (仮称) は `package-foundation` Req 7.3 の「センダー名カスタマイズ情報」に相当。値は `null` 許容 (カスタマイズなしの場合)。
- `CameraPath` の構文は `display-assignment` spec Req 9 の pin に従う:
  - 基本形: `Root/Child/Camera`
  - DontDestroyOnLoad: `[DontDestroyOnLoad]/Root/Camera`
  - 加算シーン: `SceneName::Root/Camera`
  - 両方併用: `[DontDestroyOnLoad]/SceneName::Root/Camera` (プレフィックス順序は Req 7.2 の決定論的順序)
  - 兄弟インデックス: `Root/Group/Camera[1]`
- 未知フィールドが混在しても Newtonsoft.Json の既定挙動 (未知プロパティは無視) により例外を投げない (Req 9.5)。`MissingMemberHandling = MissingMemberHandling.Ignore` を明示設定する。

#### Formatting Invariants (Req 2.5)

| Aspect | Value |
|--------|-------|
| Encoding | UTF-8, BOM なし (`new UTF8Encoding(encoderShouldEmitUTF8Identifier: false)`) |
| Line ending | LF (`\n`) のみ。Newtonsoft は既定で環境依存だが、`JsonTextWriter` の `WriteRaw` 経由で明示的に LF で書き出すか、あるいは `StringWriter` を介して `string.Replace("\r\n", "\n")` で正規化する |
| Indentation | 2 spaces (`Formatting.Indented` + `JsonTextWriter.Indentation = 2` + `JsonTextWriter.IndentChar = ' '`) |
| Property name preservation | `JsonConvert` の既定 (属性または PascalCase 保持)。`CamelCasePropertyNamesContractResolver` は使用しない |

### Physical Data Model

#### File Layout

| Aspect | Detail |
|--------|--------|
| Default absolute path | `{Application.streamingAssetsPath}/runtime-display-selector.json` |
| File extension | `.json` |
| Temp file convention | `{target_path}.tmp` (同一ディレクトリ内) |
| Backup file (File.Replace) | 使用しない (`destinationBackupFileName` に `null` を渡す) |
| Atomic rename strategy | (a) 既存ファイル存在時: `File.Replace(tempPath, targetPath, null)` (b) 既存ファイルなし: `File.Move(tempPath, targetPath)` (`FileNotFoundException` / `FileExists == false` 分岐で選択) |

### Data Contracts & Integration

#### API Data Transfer

| API | Direction | Payload | Format | Notes |
|-----|-----------|---------|--------|-------|
| `Save` | Store → filesystem | `PersistedAssignmentDocument` | JSON (UTF-8, indented) | Req 2.1 / 2.5 |
| `Load` | filesystem → Store | `PersistedAssignmentDocument` | JSON | `MissingMemberHandling.Ignore` |
| `Restore` | Store → `IDisplayAssigner` | `Camera`, `int logicalIndex`, `Rect? viewportRect` | In-process call | display-assignment Req 2 シグネチャに準拠 |
| `Restore` | Store ← `IDisplayInfoProvider` | `IReadOnlyList<DisplayInfo>` | In-process call | display-info-provider Req 1 / 5 |

#### Schema versioning strategy
- v0.1.0: `Version = 1` 固定。`Version != 1` または欠落は Load 時に警告ログ + 既定状態 (Req 2.6)。
- v0.2.x+: マイグレーション層導入時は本 spec のスコープ外。追加 spec で `PersistedAssignmentDocument` を `v1` / `v2` / ... の多形サブクラスに拡張する。

## Error Handling

### Error Strategy

本 spec のエラーハンドリング方針は「契約違反 (プログラミングエラー) は fail-fast で例外、ランタイム失敗は非例外フォールバックで Unity ログ」の二層分離である。

| Error category | Trigger | Response |
|----------------|---------|----------|
| **Contract violation (User errors)** | Constructor 引数 null, Save `records` null, Load `filePath` が空文字列 | `ArgumentNullException` / `ArgumentException` を即時 throw。ログ出力はしない (Req 4.5 / 5.5) |
| **Expected runtime** | Load 時にファイル不存在 | `Debug.LogWarning` + 空コレクション返却 (Req 5.1) |
| **Unexpected runtime (I/O)** | Save / Load での `IOException`, `UnauthorizedAccessException`, `SecurityException`, `PathTooLongException` | `Debug.LogError` + Save は `false` / Load は空コレクション返却 (Req 4.2 / 5.3) |
| **Unexpected runtime (parse)** | Load 時の `JsonException` | `Debug.LogError` + 空コレクション返却 (Req 5.2) |
| **Schema mismatch** | Load 時の `Version != 1` または欠落 | `Debug.LogWarning` + 空コレクション返却 (Req 2.6) |
| **Business logic (partial failure)** | Restore 時の CameraPath 未解決 / LogicalIndex 無効 / CameraPath 空 / `IDisplayAssigner` 例外 | `Debug.LogWarning` (CameraPath / LogicalIndex / CameraPath 空) または `Debug.LogError` (下位層例外) + スキップ継続 + `SkippedCount` 加算 (Req 6.6 / 7.6 / 8.3 / 9.3) |
| **Upstream propagation** | `IDisplayInfoProvider` が例外を伝播 | 本 spec は catch せず呼び出し元へ再伝播 (Req 8.5) |

### Error Categories and Responses

#### User Errors (ArgumentException family)
- **Invalid input**: コンストラクタ null、Save `records` null → `ArgumentNullException`。メッセージには引数名のみを含める (実装詳細の漏洩を避ける)。

#### System Errors (filesystem / parser)
- **Infrastructure failures (I/O)**: `try/catch` で `IOException`, `UnauthorizedAccessException`, `SecurityException`, `PathTooLongException`, `DirectoryNotFoundException` を明示的に catch。ログメッセージには (a) 例外型名、(b) `Exception.Message`、(c) 対象ファイルパスの 3 要素を含める (Req 4.2 / 5.3)。
- **Parser failures**: `Newtonsoft.Json.JsonException` 派生を catch。JSON 構造の詳細 (行番号) がある場合はメッセージに含めるが、個人情報や機密情報となる可能性のあるファイル内容そのものは含めない。

#### Business Logic Errors (Restore partial failures)

```mermaid
flowchart TB
    LoadRecords[Load records via Load API] --> CheckEmpty{Records empty?}
    CheckEmpty -- Yes --> ReturnDefault[RestoreResult 0 0 true]
    CheckEmpty -- No --> EnumerateDisplays[Call IDisplayInfoProvider once]
    EnumerateDisplays --> RecordLoop[for each record]
    RecordLoop --> CheckCameraPath{CameraPath empty or null?}
    CheckCameraPath -- Yes --> WarnEmpty[LogWarning CameraPath empty skip]
    WarnEmpty --> Increment1[SkippedCount plus plus]
    Increment1 --> NextRecord[next record]
    CheckCameraPath -- No --> CheckIndex{LogicalIndex valid?}
    CheckIndex -- No --> WarnInvalid[LogWarning invalid logical index]
    WarnInvalid --> Increment2[SkippedCount plus plus]
    Increment2 --> NextRecord
    CheckIndex -- Yes --> LookupCamera[Reverse lookup CameraPath]
    LookupCamera -- not found --> WarnNotFound[LogWarning CameraPath not resolved]
    WarnNotFound --> Increment3[SkippedCount plus plus]
    Increment3 --> NextRecord
    LookupCamera -- found --> CallAssign[Call IDisplayAssigner]
    CallAssign -- throws --> LogErr[LogError assignment failure]
    LogErr --> Increment4[SkippedCount plus plus]
    Increment4 --> NextRecord
    CallAssign -- success --> IncrementApplied[AppliedCount plus plus]
    IncrementApplied --> NextRecord
    NextRecord --> LoopCheck{More records?}
    LoopCheck -- Yes --> RecordLoop
    LoopCheck -- No --> ReturnResult[RestoreResult AppliedCount SkippedCount false]
```

### Monitoring
- **Error tracking**: `UnityEngine.Debug.LogWarning` / `LogError` を経由するため、Unity Editor Console および `Player.log` / `Editor.log` にすべて記録される。
- **Logging format**: 全ログメッセージにはプレフィックス `[JsonAssignmentStore]` を含め、他のコンポーネントのログと区別可能にする (実装詳細として XML doc に明記しない; ログレベルと情報量は Req 4.2 / 4.7 / 5.1-5.3 / 7.6 / 8.3 / 9.2-9.3 に従う)。
- **Health monitoring**: 本 spec はヘルスチェック API を提供しない。利用側は `Save` の戻り値 / `Restore` の `RestoreResult` / ログ出力で状態を把握する。

## Testing Strategy

### Unit Tests (EditMode, `Tests/Runtime/`)

1. **Save round-trip happy path**: 既知の `AssignmentRecord[]` を Save → Load して同一コレクションが復元されることを検証。ViewportRect / LogicalIndex / CameraPath がすべて保持される。
2. **Save filters empty CameraPath**: CameraPath 空のレコードが Save 出力から除外され、`Debug.LogWarning` が 1 回だけ出ることを `LogAssert.Expect` で検証 (Req 9.2)。
3. **Load returns empty on missing file**: 存在しないパスで Load し、空 `IReadOnlyList` が返り、`LogWarning` が出力されることを検証 (Req 5.1)。
4. **Load returns empty on malformed JSON**: 不正な JSON (`"not json"`) を配置して Load し、空 `IReadOnlyList` + `LogError` を検証 (Req 5.2)。
5. **Load returns empty on unsupported Version**: `{"Version": 99, "Records": []}` を Load し、空 `IReadOnlyList` + `LogWarning` を検証 (Req 2.6)。
6. **Save atomic rename preserves existing file on failure**: 既存の有効 JSON に対し、書き込み途中で `IOException` を発生させるスタブを用いて、既存ファイルが元の内容を保持することを検証 (Req 4.6、`Tests/Runtime/` でモック FS を使うか、読み取り専用パスに対する書き込みで実機テストを行う)。
7. **Restore skip on invalid LogicalIndex**: モック `IDisplayInfoProvider` が `[0, 1]` を返す環境で、Record に `LogicalIndex = 5` を含む JSON を Load → Restore し、`AppliedCount = 0 / SkippedCount = 1`、`LogWarning` 出力を検証 (Req 8.3)。
8. **Restore skip on unresolved CameraPath**: Scene に存在しない CameraPath `"Missing/Camera"` を Restore し、`SkippedCount` 加算 + `LogWarning` を検証 (Req 7.6)。
9. **Restore partial success**: 3 レコード中 1 件が無効 LogicalIndex で 2 件が有効な場合に `AppliedCount = 2 / SkippedCount = 1` となることを検証 (Req 6.6)。
10. **Null constructor args throw**: `displayAssigner` null → `ArgumentNullException`、`displayInfoProvider` null → `ArgumentNullException` (Req 1.5 / 1.6)。

### Integration Tests (PlayMode, `Tests/Runtime/` に PlayMode 属性)

1. **Camera reverse lookup across loaded scenes**: 加算シーンを 2 つロードして `{sceneName}::Root/Camera` 形式の CameraPath が正しく解決されることを検証 (Req 7.4)。
2. **DontDestroyOnLoad lookup**: `Object.DontDestroyOnLoad(go)` で移動させた Camera に対して `[DontDestroyOnLoad]/Root/Camera` 形式で逆引きが成立することを検証 (Req 7.3)。
3. **Sibling index lookup**: 同名兄弟 Camera `Group/Camera`, `Group/Camera[1]` を生成して逆引きが決定論的に機能することを検証 (Req 7.5)。
4. **End-to-end Save then Restore**: 実 `DisplayAssigner` (display-assignment spec) + モック `IDisplayInfoProvider` を合成し、Save → 構成変更 → Restore で元の Camera → LogicalIndex 対応付けが再現されることを検証 (Req 6.4)。

### Performance / Load Tests (目安)
- Save / Load は秒単位の頻度想定のため本 spec でベンチは課さない (親要求定義書 6.2 はアサイン切替 1 フレーム目安、永続化は対象外)。
- 100 レコード級の Save / Load を 500 ms 未満で完了することを目安とする (回帰検出)。

**参照**: `Tests/` 配置方針と `.asmdef` 構成は `package-foundation` Req 12 で方針のみ pin されている。本 spec の具体テストコードは `Tests/Runtime/Persistence/` 配下に配置予定だが、テストコード本体は本 spec 範囲外 (設計のみ)。

## Security Considerations

本 spec は認証や外部通信を含まないため、一般的な脅威モデリングは適用範囲外。ただし以下の点を記録する:

- **Path traversal**: `filePath` 引数はユーザ提供の絶対パスを想定するため、本 spec ではパス検証を行わない (Req 3.4: ディレクトリ制限を課さない)。呼び出し側 (Facade / ユーザコード) が信頼できないソース (例えば遠隔設定) から直接パスを渡す場合は呼び出し側で検証する責務を持つ。XML doc でその旨を明記する。
- **JSON deserialization**: Newtonsoft.Json の既定設定 (`TypeNameHandling = None`) を使用し、型情報埋め込みを許容しないことで insecure deserialization のリスクを排除する。`PersistedAssignmentDocument` は単純 POCO で任意型解決を含まない。
- **Atomic write temp file visibility**: `{target}.tmp` は同一ディレクトリに生成されるため、`StreamingAssets` 配下にテンポラリが一時的に可視となる。処理失敗時の残置は best-effort cleanup で削除する。

## Performance & Scalability

- **Target**: 100 レコード級の Save / Load が 500 ms 未満で完了。Restore 時の CameraPath 逆引きはシーン内 Camera 数に線形 (`FindObjectsByType<Camera>` 1 回 + レコード数線形ループ)。
- **Hot path avoidance**: Save / Load / Restore は高頻度呼び出しを想定しない (起動時 / 明示的ボタン操作)。毎フレーム呼び出しは XML doc で非推奨と明記。
- **Scene enumeration cost**: `FindObjectsByType<Camera>` は Unity 6.x の推奨 API (非ソート版で高速)。Restore 1 回の呼び出しで 1 度だけ実行し、その結果を CameraPath 逆引き全レコードで再利用する (キャッシュ局所性)。
- **File I/O**: 1 ファイル = 全状態スナップショットのため、レコード単位の partial update は存在しない。書き込み量は線形にレコード数に比例する。

## Supporting References

- 親要求定義書: `Docs/runtime-display-selector-requirements.md` FR-07 / FR-08 / FR-09 / 7 節 / 8 節
- Upstream spec requirements:
  - `.kiro/specs/package-foundation/requirements.md` Req 2, 3, 7, 10, 11, 12, D-2, D-3, D-5, D-6, D-7
  - `.kiro/specs/display-assignment/requirements.md` Req 2, 3, 4, 5, 8, 9 (特に Req 9 の CameraPath 規則)
  - `.kiro/specs/display-info-provider/requirements.md` Req 1, 2, 5, 10
- Dig decisions: 本 spec の `requirements.md` D-1 〜 D-17
- Newtonsoft.Json Unity package: `com.unity.nuget.newtonsoft-json` 3.2.1+ (Unity Package Registry)
- Unity 6.x API: `UnityEngine.Object.FindObjectsByType<T>(FindObjectsSortMode)` — Unity 2022.2+ 推奨、`FindObjectsOfType<T>` の後継
- .NET I/O: `System.IO.File.Replace(sourceFileName, destinationFileName, destinationBackupFileName)` — 同一ボリューム内でのアトミック置換 (NTFS / ReFS で保証)
