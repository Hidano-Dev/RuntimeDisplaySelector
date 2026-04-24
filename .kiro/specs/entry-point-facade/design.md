# Technical Design Document: entry-point-facade

## Overview

**Purpose**: 本 spec は RuntimeDisplaySelector パッケージの「単一エントリポイント Prefab + MonoBehaviour Facade」を設計する。`package-foundation` が定義した 4 つのコア抽象 (`IDisplayInfoProvider` / `ISpoutSenderStore` / `IDisplayAssigner` / `IAssignmentStore`) と、その下流 4 spec が提供する具象 (`Win32DisplayInfoProvider` / `KlakSpoutSenderStore` / `DisplayAssigner` / `JsonAssignmentStore`) を束ね、ユーザーがシーンに 1 つの Prefab を配置するだけで本パッケージの全機能 (ディスプレイ列挙 / Camera・RenderTexture アサイン / Spout 送出 / JSON 永続化) を有効化する。

**Users**: (1) Prefab を配置するだけで機能を有効化したい一般利用者、(2) スクリプトから API で制御したい中級利用者、(3) Facade を継承してモック具象を差し込む EditMode テスト作成者、(4) Inspector 上でディスプレイ一覧を確認しながら初期アサインを設計する現場オペレータ。

**Impact**: これまでの 5 spec (package-foundation / display-info-provider / spout-sender-integration / display-assignment / assignment-persistence) が定義した抽象と具象を、本 spec が「Prefab + MonoBehaviour Facade」レイヤ (親要求定義書 4.4 レイヤ構成図) として統合する。本 spec 自身は新しい抽象や具象アルゴリズムを追加せず、(1) 具象構築ライフサイクル、(2) Inspector / API 等価性、(3) 多重配置検知、(4) 自動復元タイミング、(5) Dispose チェーンの 5 点のみを担う。

### Goals
- シーンに 1 つの Prefab (`RuntimeDisplaySelector.prefab`) を配置するだけで 4 具象が `Awake()` で自動構築され、全機能が有効化される。
- Inspector 操作と API 呼び出しが等価な効果を持ち、Prefab 配置 / スクリプト駆動 / EditMode テストの 3 経路を同一コントラクトで支える (FR-11)。
- 多重配置を `Awake()` で検知し、既存 `Current` を維持しつつ新インスタンスを破棄または例外化する (FR-13)。
- 自動復元 (`AutoRestoreTiming`) と InitialAssignments の適用順序を、JSON 復元値を Inspector 初期値より優先するルール (D-16) で決定的に制御する。
- `OnDestroy()` で下位層 `IDisposable` を依存方向の逆順 (Store → Assigner → SenderStore → InfoProvider) で try/catch 保護付きに解放する (D-14)。
- Editor / Standalone で同一の Facade コードが動作し、Editor 専用コード (CustomEditor) は Editor アセンブリに分離する (FR-16 / package-foundation Req 2)。

### Non-Goals
- 各下位層の具象アルゴリズム実装 (Win32 / KlakSpout / JSON I/O / CameraPath 規則) は本 spec のスコープ外。
- DI フレームワーク (Zenject / VContainer 等) の採用。本 spec では `protected virtual` ファクトリメソッドによる継承差し替えのみをサポートする (D-3 / D-4)。
- 非同期 API (`async` / `await`) の提供。v0.1.0 では同期 API のみ。
- 複数 Facade 同時稼働によるディスプレイグループ独立制御 (多重配置は FR-13 で禁止)。
- GUI ベースの包括的設定画面 (親要求定義書 2.2 スコープ外)。
- サンプルシーン / 受信側アプリ手順 (`samples-and-docs` spec の責務)。

## Boundary Commitments

### This Spec Owns
- `RuntimeDisplaySelector` MonoBehaviour クラス (Facade 本体) の実装と公開 API。
- `Runtime/Prefabs/RuntimeDisplaySelector.prefab` アセット本体 (UPM パッケージ内配布) と既定 Inspector 値。
- `Awake()` での 4 具象の自動構築 (`CreateDisplayInfoProvider` / `CreateSenderStore` / `CreateAssigner` / `CreateAssignmentStore` の 4 つの `protected virtual` ファクトリ)。
- `RuntimeDisplaySelector.Current` static プロパティのライフサイクルセマンティクス (FR-13)。
- `DuplicateInstanceBehavior` / `AutoRestoreTiming` / `PersistAcrossScenes` の 3 列挙・フラグ型と多重配置検知・自動復元タイミング・シーン跨ぎ制御のロジック。
- `InitialAssignmentEntry` serializable struct と `InitialAssignments: List<InitialAssignmentEntry>` Inspector フィールド。
- Inspector 設定項目の等価 public プロパティ (`[SerializeField] private` + public getter/setter) 群、および公開操作 API (`AssignCameraToDisplay` / `AssignRenderTextureToDisplay` / `UnassignDisplay` / `SaveAssignments` / `RestoreAssignments` / `GetAssignments` / `GetDisplays` / `SetSenderNamingPolicy` / `SetAssignmentFilePath`)。
- `OnDestroy()` での Dispose チェーン順序・例外分離ロジック、および `OnDisable` で Dispose しない契約 (D-15)。
- `RuntimeDisplaySelectorEditor` CustomEditor (Editor アセンブリ配置) とディスプレイ一覧読み取り専用表示ロジック。
- ロギング用デリゲート (`LogCallback` 抽象) による `UnityEngine.Debug.Log*` のテスト差し替え経路 (R-A 対策)。

### Out of Boundary
- `IDisplayInfoProvider` 具象 (Win32 API / ディスプレイ列挙) — `display-info-provider` spec。
- `ISpoutSenderStore` 具象 (KlakSpout ラッパー / DontDestroyOnLoad GameObject 管理 / SpoutSenderCreationException) — `spout-sender-integration` spec。
- `IDisplayAssigner` 具象 (Camera / RenderTexture アサイン / ViewportRect / CameraPath 生成 / ミラー送出中間 RT) — `display-assignment` spec。
- `IAssignmentStore` 具象 (JSON シリアライズ / Camera 逆引き / RestoreResult) — `assignment-persistence` spec。
- `package-foundation` の抽象定義・共通データモデル (`DisplayInfo` / `AssignmentRecord` / `SenderNamingPolicy` 等)。
- 受信側アプリ (OBS / TouchDesigner) セットアップ手順 — `samples-and-docs` spec。

### Allowed Dependencies
- `package-foundation` が Runtime アセンブリに公開する抽象と共通型のみを参照する。
- 下位 4 spec の具象型は「既定実装としての `protected virtual` ファクトリメソッド内部でのみ名前参照する」(D-3) ため、具象型名が Facade public API や他プロパティの戻り値に露出してはならない (`spout-sender-integration` Req 2 の抽象境界維持)。
- `UnityEngine` 名前空間は Facade が MonoBehaviour / Prefab であるために必要な範囲でのみ使用する (`MonoBehaviour`, `GameObject`, `Debug`, `Camera`, `RenderTexture`, `Rect`, `Object.DontDestroyOnLoad`)。
- `UnityEditor` 名前空間は Editor アセンブリ (`Editor/RuntimeDisplaySelectorEditor.cs`) 内でのみ使用可能 (package-foundation Req 2.7)。

### Revalidation Triggers
- `package-foundation` の抽象 (`IDisplayInfoProvider` / `ISpoutSenderStore` / `IDisplayAssigner` / `IAssignmentStore` / `AssignmentRecord` / `SenderNamingPolicy`) の公開シグネチャ変更 → 本 Facade のアクセサ・ファクトリメソッド・公開 API すべてを再検証。
- `assignment-persistence` の `RestoreResult` 型フィールド変更 (`LoadedFromDefaultState` / `AppliedCount` / `SkippedCount`) → Requirement 11 の判定条件 (`11.2` / `11.3`) を再検証。
- `display-assignment` の固有例外型 (`InvalidDisplayIndexException` / `DestroyedUnityObjectException`) や `spout-sender-integration` の `SpoutSenderCreationException` の追加・削除 → Requirement 9.5 の catch 挙動を再検証。
- `display-assignment` の CameraPath 規則変更 (Req 9) → Inspector 上 InitialAssignments の Camera 参照に起因する挙動影響の再評価 (Req 9 影響は主に永続化側)。
- `spout-sender-integration` の D-6 (DontDestroyOnLoad 下 SpoutSender GameObject 管理) 方針変更 → 本 Facade の `PersistAcrossScenes` 既定 false (D-10) 前提の見直し。
- Unity Script Execution Order / Awake 発火順序の前提変更 → `AutoRestoreTiming.AfterAwake` (D-9 / R-B) の XML doc 注意事項を更新。

## Architecture

### Existing Architecture Analysis

本 Facade は親要求定義書 4.4 レイヤ構成図における「Prefab + MonoBehaviour (Facade)」層に位置する。下位には「コアロジック層 (ピュア C#)」として 4 具象 (display-info-provider / spout-sender-integration / display-assignment / assignment-persistence) が存在し、それらは `package-foundation` が定義する 4 抽象の契約に従う。依存方向は一方向 (Facade → 抽象 → 具象) で、循環は発生しない。

本 Facade 導入時点で既に次の制約が確立されている:
- `spout-sender-integration` D-6 により `SpoutSender` 管理 GameObject は `DontDestroyOnLoad` 下で維持される → Facade 自身を DontDestroyOnLoad にする必要性は利用者シナリオ依存 → 本 spec D-10 で既定 false の `PersistAcrossScenes` フラグとして制御する。
- `spout-sender-integration` D-8 により「Facade が `Awake()` で `new KlakSpoutSenderStore()` する」契約が pin 済み → 本 spec D-3 でこれを 4 具象に拡張適用する。
- `display-assignment` Req 9 により CameraPath 生成規則がコアロジック側で決定論的に pin されている → Facade は CameraPath を生成・解釈せず `IDisplayAssigner` / `IAssignmentStore` に委譲する。
- `assignment-persistence` D-13 により「自動復元タイミング制御は Facade 側の責務」と委譲済み → 本 spec Requirement 6 / Requirement 11 で具体化する。

### Architecture Pattern & Boundary Map

**Selected pattern**: Facade + Composition (親要求定義書 4.2)。Facade は MonoBehaviour でありながら、コアロジックは下位 4 層のピュア C# 具象へ委譲する。`static` アクセサ `Current` により本質的にシングルトン運用されるが、言語レベルの Singleton パターンではなく「ランタイム検知による多重配置拒否」(FR-13) 方式を採る。

**Domain/feature boundaries**: Facade は「構築」「接続 (アクセサ)」「タイミング制御」「Dispose」のみを担い、各具象の内部アルゴリズムには一切踏み込まない (Requirement 16 のスコープ境界遵守)。

**Existing patterns preserved**:
- `package-foundation` Req 10 のピュア C# 原則: 下位層具象は Facade が `new` するのみで、Facade が MonoBehaviour であっても具象側には MonoBehaviour 依存を持ち込まない。
- 抽象境界 (`spout-sender-integration` Req 2 等): 下位層アクセサは抽象型でのみ公開し、具象型を戻り値型に露出しない (Requirement 15.5)。
- `display-assignment` / `assignment-persistence` の fail-fast 方針: Facade の Awake でファクトリメソッドが例外を投げた場合は伝播させる (Requirement 3.7)。

```mermaid
graph TB
    User[Unity Scene / Script User]
    Prefab[RuntimeDisplaySelector prefab]
    Facade[RuntimeDisplaySelector MonoBehaviour]
    EditorUI[RuntimeDisplaySelectorEditor CustomEditor]

    subgraph Abstractions [package-foundation abstractions]
        IInfo[IDisplayInfoProvider]
        IStore[ISpoutSenderStore]
        IAssign[IDisplayAssigner]
        IPersist[IAssignmentStore]
    end

    subgraph Concretes [Concrete implementations pure C#]
        Win32[Win32DisplayInfoProvider]
        KlakStore[KlakSpoutSenderStore]
        Assigner[DisplayAssigner]
        JsonStore[JsonAssignmentStore]
    end

    User --> Prefab
    Prefab --> Facade
    EditorUI -.Edit Mode.-> IInfo
    EditorUI -.Play Mode.-> Facade

    Facade -->|Awake constructs| Win32
    Facade -->|Awake constructs| KlakStore
    Facade -->|Awake constructs| Assigner
    Facade -->|Awake constructs| JsonStore

    Facade -.aggregates.-> IInfo
    Facade -.aggregates.-> IStore
    Facade -.aggregates.-> IAssign
    Facade -.aggregates.-> IPersist

    Win32 -.implements.-> IInfo
    KlakStore -.implements.-> IStore
    Assigner -.implements.-> IAssign
    JsonStore -.implements.-> IPersist

    Assigner -->|ctor injection| IInfo
    Assigner -->|ctor injection| IStore
    JsonStore -->|ctor injection| IAssign
    JsonStore -->|ctor injection| IInfo
```

**New components rationale**:
- `RuntimeDisplaySelector` (MonoBehaviour): FR-10 / FR-13 が Prefab + MonoBehaviour + static アクセサを要求するため必須。
- `RuntimeDisplaySelectorEditor` (CustomEditor, Editor アセンブリ): FR-11 の「Inspector 上のディスプレイ一覧表示」を Runtime コードに `UnityEditor` 依存を持ち込まずに実現するため。
- `DuplicateInstanceBehavior` / `AutoRestoreTiming` 列挙、`InitialAssignmentEntry` struct、`LogCallback` デリゲート: Inspector で編集可能かつ API で等価に扱えるセマンティクスを表現するため。

**Steering compliance**:
- 言語: 本ドキュメントは Japanese (spec.json.language = "ja") で記述。EARS 構文要素 (When/If/While/Where/The shall) は英語を維持し、可変部分のみ日本語化。
- 名前空間規約: `Hidano.RuntimeDisplaySelector` (Runtime) / `Hidano.RuntimeDisplaySelector.Editor` (Editor) に従う。
- 3-phase approval workflow: 本設計は requirements.md 承認済み (phase: requirements-approved) を前提に生成。

### Technology Stack

| Layer | Choice / Version | Role in Feature | Notes |
|-------|------------------|-----------------|-------|
| Runtime / Unity | Unity 6.3 (`6000.3` 相当) | Facade MonoBehaviour と Prefab のホスト。`Awake` / `OnDestroy` / `OnDisable` ライフサイクルを使用。 | package-foundation Req 1.3 準拠。 |
| Framework | C# 9.0+ (Unity 6.3 同梱 Mono / IL2CPP) | Facade 本体、列挙型、serializable struct、delegate を実装。 | `init`-only プロパティ / null 許容参照型は Unity 設定依存で使用。 |
| Rendering | URP (`com.unity.render-pipelines.universal`) | Camera 描画結果を Spout へ送出する経路の前提。本 Facade は URP 固有 API を直接呼ばず、下位 `ISpoutSenderStore` に委譲。 | package-foundation Req 1.4。 |
| Transport | Spout via `jp.keijiro.klak.spout` 2.0.6+ | 下位層の具象 `ISpoutSenderStore` が使用。Facade は KlakSpout 型を参照しない。 | spout-sender-integration Req 2 抽象境界。 |
| Persistence | `com.unity.nuget.newtonsoft-json` 3.2.1+ | 下位層の具象 `IAssignmentStore` が使用。Facade は JSON / Newtonsoft.Json に直接触れない。 | package-foundation Req 1.6。 |
| Editor Integration | `UnityEditor` 名前空間 | CustomEditor (`RuntimeDisplaySelectorEditor`) でのみ使用。Runtime アセンブリからは参照しない。 | Editor アセンブリに分離 (package-foundation Req 2.4 / 2.7)。 |
| Logging | `UnityEngine.Debug` + `LogCallback` デリゲート | Inspector / API 操作のログ出力。テスト時には `LogCallback` 差し替えで Unity ライフサイクル依存を回避。 | R-A / Req 12 / Req 6 / Req 9。 |

## File Structure Plan

### Directory Structure

```
RuntimeDisplaySelector/Packages/com.hidano.runtime-display-selector/
├── Runtime/
│   ├── Facade/
│   │   ├── RuntimeDisplaySelector.cs            # Facade MonoBehaviour 本体 (全 17 Req の中心)
│   │   ├── RuntimeDisplaySelector.Factories.cs  # 4 つの protected virtual ファクトリメソッド (D-3 / D-4)
│   │   ├── RuntimeDisplaySelector.Api.cs        # 公開操作 API (AssignCameraToDisplay 等の partial 分割)
│   │   ├── RuntimeDisplaySelector.Lifecycle.cs  # Awake / OnDestroy / OnDisable と Dispose チェーン
│   │   ├── DuplicateInstanceBehavior.cs         # enum: DestroyNewInstance / ThrowException (D-6)
│   │   ├── AutoRestoreTiming.cs                 # enum: None / AfterAwake / AfterStart (D-9)
│   │   ├── InitialAssignmentEntry.cs            # serializable struct (Camera + int + bool + Rect, D-11)
│   │   ├── AssignmentOptions.cs                 # struct: Rect? ViewportRect, 将来拡張フィールド (Req 7.6)
│   │   ├── RestoreOptions.cs                    # struct: string FilePath, bool ApplyInitialOnDefaultState 等 (Req 11)
│   │   └── LogCallback.cs                       # delegate (LogLevel, message, exception) — テスト差し替え経路
│   └── Prefabs/
│       └── RuntimeDisplaySelector.prefab        # Facade MonoBehaviour を Root にもつ Prefab アセット (D-2)
├── Editor/
│   └── RuntimeDisplaySelectorEditor.cs          # CustomEditor (ディスプレイ一覧表示, D-13)
└── Tests/
    └── (テスト実装は tasks フェーズで整備。本 spec では `Tests/Runtime/Facade/` 方針のみ示す)
```

> 実装言語は単一の C# クラス (`RuntimeDisplaySelector`) だが、責務を 4 つの `partial` ファイルに分割することで、(1) ファクトリ差し替えの特定、(2) 公開 API サーフェスの把握、(3) ライフサイクル関連変更の局在化、(4) 本体宣言の肥大化抑制を図る。`partial` 以外の分割方針を選択した場合もクラス名・名前空間は不変。

### Modified Files
- なし。本 spec は新規ファイルのみを追加する。既存の `Runtime/` / `Editor/` / `Tests/` 内の他 spec 成果物には変更を加えない。

## System Flows

### Awake 〜 Start 時の構築・復元・初期適用シーケンス

```mermaid
sequenceDiagram
    participant Unity as Unity Engine
    participant Facade as RuntimeDisplaySelector
    participant IProv as IDisplayInfoProvider
    participant Store as ISpoutSenderStore
    participant Assign as IDisplayAssigner
    participant Persist as IAssignmentStore

    Unity->>Facade: Awake
    Facade->>Facade: 多重配置検知 Current != null && Current != this
    alt 重複検知 AND DestroyNewInstance
        Facade->>Facade: Debug.LogWarning
        Facade->>Unity: Destroy this
    else 重複検知 AND ThrowException
        Facade-->>Unity: throw InvalidOperationException
    else 初回インスタンス
        Facade->>Facade: Current = this
        opt PersistAcrossScenes == true
            Facade->>Unity: DontDestroyOnLoad gameObject
        end
        Facade->>IProv: CreateDisplayInfoProvider new
        Facade->>Store: CreateSenderStore new
        Facade->>Assign: CreateAssigner IProv IStore
        Facade->>Persist: CreateAssignmentStore Assign IProv
        alt AutoRestoreTiming == AfterAwake
            Facade->>Persist: Restore RestoreOptions
            Persist-->>Facade: RestoreResult
            Facade->>Facade: Evaluate LoadedFromDefaultState OR Applied==0
            opt 条件成立
                Facade->>Assign: Apply each InitialAssignments entry
            end
        end
    end

    Unity->>Facade: Start
    alt AutoRestoreTiming == AfterStart
        Facade->>Persist: Restore RestoreOptions
        Persist-->>Facade: RestoreResult
        Facade->>Facade: Evaluate
        opt 条件成立
            Facade->>Assign: Apply each InitialAssignments entry
        end
    else AutoRestoreTiming == None
        Facade->>Assign: Apply each InitialAssignments entry
        note over Facade,Assign: 手動モードでも Inspector 初期値は Start で適用 Req 11.4
    end
```

**Key decisions**:
- 多重配置検知で破棄される側は 4 具象を一切構築しない (Requirement 5.5) → Awake の早期リターンで下位層副作用 (DontDestroyOnLoad 下 SpoutSender GameObject 等) を防止。
- ファクトリメソッドは依存順 (1 → 2 → 3 → 4) で固定 (Requirement 3.5) → Assigner / Persist は先行構築済みの IProv / IStore を受け取る必要があるため。
- 自動復元は Restore 完了後に RestoreResult を判定して InitialAssignments 適用を分岐 (Requirement 11.2 / 11.3) → JSON 既存運用の意図しない上書き回避 (D-16)。

### OnDestroy 時の Dispose チェーン

```mermaid
sequenceDiagram
    participant Unity as Unity Engine
    participant Facade as RuntimeDisplaySelector
    participant Persist as IAssignmentStore
    participant Assign as IDisplayAssigner
    participant Store as ISpoutSenderStore
    participant IProv as IDisplayInfoProvider

    Unity->>Facade: OnDestroy
    opt Current == this
        Facade->>Facade: Current = null
    end
    Facade->>Persist: try Dispose
    alt Dispose 例外
        Facade->>Facade: Debug.LogError
    end
    Facade->>Assign: try Dispose
    alt Dispose 例外
        Facade->>Facade: Debug.LogError
    end
    Facade->>Store: try Dispose
    alt Dispose 例外
        Facade->>Facade: Debug.LogError
    end
    Facade->>IProv: try Dispose
    alt Dispose 例外
        Facade->>Facade: Debug.LogError
    end
    Facade->>Facade: Null out field references
```

**Key decisions**:
- 解放順序は依存方向の逆順 (Persist → Assign → Store → IProv)。Persist は Assign/IProv に依存、Assign は IProv/IStore に依存しているため、依存される側が後に解放される。
- 各 Dispose は try/catch で独立保護し、1 つの失敗で後続を中断しない (D-14 / Req 12.2)。
- `is IDisposable` 動的チェックで対応 (R-A 対応)。具象側で IDisposable 未実装の場合はスキップ。
- OnDisable では Dispose を呼ばない (D-15 / Req 12.6) → 一時無効化と解放を区別。

## Requirements Traceability

| Requirement | Summary | Components | Interfaces | Flows |
|-------------|---------|------------|------------|-------|
| 1.1 | Facade MonoBehaviour クラス提供 | RuntimeDisplaySelector | `MonoBehaviour` 継承 | Awake-Start Seq |
| 1.2 | 名前空間 `Hidano.RuntimeDisplaySelector` | RuntimeDisplaySelector | (namespace) | — |
| 1.3 | Runtime アセンブリ配置 | RuntimeDisplaySelector | (asmdef) | — |
| 1.4 | 新規抽象を定義しない | RuntimeDisplaySelector | — | — |
| 1.5 | 公開操作 API を 4 抽象へ委譲 | RuntimeDisplaySelector.Api | `IDisplayAssigner` / `IAssignmentStore` / `ISpoutSenderStore` / `IDisplayInfoProvider` | Awake-Start Seq |
| 1.6 | 具象ロジックを書かない | RuntimeDisplaySelector | — | — |
| 2.1 | Prefab に Facade を添付して配布 | RuntimeDisplaySelector.prefab | — | — |
| 2.2 | `Runtime/Prefabs/` に配置 | (prefab path) | — | — |
| 2.3 | Resources ロードを使わない | (prefab path) | — | — |
| 2.4 | Package Manager 上で可視 | (prefab path) | — | — |
| 2.5 | Prefab 既定値の設定 | RuntimeDisplaySelector.prefab | Inspector fields | — |
| 2.6 | 追加サンプル同梱しない | (prefab path) | — | — |
| 3.1 | `CreateDisplayInfoProvider` ファクトリ | RuntimeDisplaySelector.Factories | `protected virtual IDisplayInfoProvider CreateDisplayInfoProvider()` | Awake-Start Seq |
| 3.2 | `CreateSenderStore` ファクトリ | RuntimeDisplaySelector.Factories | `protected virtual ISpoutSenderStore CreateSenderStore()` | Awake-Start Seq |
| 3.3 | `CreateAssigner` ファクトリ | RuntimeDisplaySelector.Factories | `protected virtual IDisplayAssigner CreateAssigner(IDisplayInfoProvider, ISpoutSenderStore)` | Awake-Start Seq |
| 3.4 | `CreateAssignmentStore` ファクトリ | RuntimeDisplaySelector.Factories | `protected virtual IAssignmentStore CreateAssignmentStore(IDisplayAssigner, IDisplayInfoProvider)` | Awake-Start Seq |
| 3.5 | ファクトリ実行順序 1→2→3→4 | RuntimeDisplaySelector.Lifecycle | — | Awake-Start Seq |
| 3.6 | null 戻り値で `InvalidOperationException` | RuntimeDisplaySelector.Lifecycle | — | Awake-Start Seq |
| 3.7 | ファクトリ例外は伝播 | RuntimeDisplaySelector.Lifecycle | — | Awake-Start Seq |
| 3.8 | DI フレームワーク / Resources 非使用 | RuntimeDisplaySelector.Factories | — | — |
| 4.1 | `Current` public static プロパティ | RuntimeDisplaySelector | `public static RuntimeDisplaySelector? Current` | Awake-Start Seq |
| 4.2 | 未配置時は `null` | RuntimeDisplaySelector | `Current` | — |
| 4.3 | Awake 完了時に `Current = this` (未設定時) | RuntimeDisplaySelector.Lifecycle | `Current` | Awake-Start Seq |
| 4.4 | OnDestroy で `Current == this` 時のみ null 化 | RuntimeDisplaySelector.Lifecycle | `Current` | Dispose Seq |
| 4.5 | Setter は private / private protected | RuntimeDisplaySelector | `Current` | — |
| 4.6 | シーン遷移をまたいでの cache 禁止 | RuntimeDisplaySelector.Lifecycle | `Current` | — |
| 5.1 | Awake で `Current != null && Current != this` 判定 | RuntimeDisplaySelector.Lifecycle | — | Awake-Start Seq |
| 5.2 | `DuplicateInstanceBehavior` 列挙 / 既定 `DestroyNewInstance` | DuplicateInstanceBehavior | `public DuplicateInstanceBehavior DuplicateBehavior` | Awake-Start Seq |
| 5.3 | 重複時 `DestroyNewInstance` で自己 Destroy + Warning | RuntimeDisplaySelector.Lifecycle | — | Awake-Start Seq |
| 5.4 | 重複時 `ThrowException` で `InvalidOperationException` | RuntimeDisplaySelector.Lifecycle | — | Awake-Start Seq |
| 5.5 | 重複時は下位層構築を行わない | RuntimeDisplaySelector.Lifecycle | — | Awake-Start Seq |
| 5.6 | OnEnable では多重検知しない | RuntimeDisplaySelector.Lifecycle | — | — |
| 5.7 | 下位層にはインスタンス制約を課さない XML doc | RuntimeDisplaySelector | — | — |
| 6.1 | `AutoRestoreTiming` 列挙 / 既定 `AfterStart` | AutoRestoreTiming | `public AutoRestoreTiming AutoRestoreTiming` | Awake-Start Seq |
| 6.2 | `AfterAwake` で Awake 末尾に Restore | RuntimeDisplaySelector.Lifecycle | `IAssignmentStore.Restore` | Awake-Start Seq |
| 6.3 | `AfterStart` で Start で Restore | RuntimeDisplaySelector.Lifecycle | `IAssignmentStore.Restore` | Awake-Start Seq |
| 6.4 | `None` で自動 Restore なし | RuntimeDisplaySelector.Lifecycle | — | Awake-Start Seq |
| 6.5 | 保存先パスを引数として渡す | RuntimeDisplaySelector.Api | `RestoreOptions.FilePath` | Awake-Start Seq |
| 6.6 | Restore 例外は catch + LogError | RuntimeDisplaySelector.Lifecycle | — | Awake-Start Seq |
| 6.7 | `AfterAwake` XML doc 注意 | RuntimeDisplaySelector.Factories | — | — |
| 7.1 | `[SerializeField]` + public property 群 | RuntimeDisplaySelector | 各設定プロパティ | — |
| 7.2 | SenderNamingPolicy setter 伝播 | RuntimeDisplaySelector.Api | `SetSenderNamingPolicy` | — |
| 7.3 | AssignmentFilePath setter の内部反映 | RuntimeDisplaySelector.Api | `SetAssignmentFilePath` | — |
| 7.4 | AutoRestoreTiming setter は遡及しない | RuntimeDisplaySelector | — | — |
| 7.5 | DuplicateBehavior setter は次回判定のみ | RuntimeDisplaySelector | — | — |
| 7.6 | 公開操作 API 一式 | RuntimeDisplaySelector.Api | `AssignCameraToDisplay` / `AssignRenderTextureToDisplay` / `UnassignDisplay` / `SaveAssignments` / `RestoreAssignments` / `GetAssignments` / `GetDisplays` | — |
| 7.7 | Inspector 直接編集の挙動 XML doc | RuntimeDisplaySelector | — | — |
| 8.1 | CustomEditor を Editor アセンブリに配置 | RuntimeDisplaySelectorEditor | `UnityEditor.Editor` | — |
| 8.2 | Edit Mode で一時 `IDisplayInfoProvider` | RuntimeDisplaySelectorEditor | — | — |
| 8.3 | Play Mode で `Current.DisplayInfoProvider` | RuntimeDisplaySelectorEditor | `Current` / `DisplayInfoProvider` | — |
| 8.4 | 読み取り専用表示 | RuntimeDisplaySelectorEditor | — | — |
| 8.5 | Inspector 例外は UI で表示 / 伝播させない | RuntimeDisplaySelectorEditor | — | — |
| 8.6 | `GetDisplays()` API の等価 | RuntimeDisplaySelector.Api | `GetDisplays()` | — |
| 9.1 | `InitialAssignments: List<InitialAssignmentEntry>` | InitialAssignmentEntry | `List<InitialAssignmentEntry>` | — |
| 9.2 | 要素型フィールド 4 つ | InitialAssignmentEntry | `camera`, `displayIndex`, `useViewportRect`, `viewportRect` | — |
| 9.3 | 適用時に `IDisplayAssigner` 呼び出し | RuntimeDisplaySelector.Lifecycle | `IDisplayAssigner.AssignCamera` | Awake-Start Seq |
| 9.4 | camera == null の要素はスキップ + Warning | RuntimeDisplaySelector.Lifecycle | — | — |
| 9.5 | 個別要素の例外は catch + LogError で継続 | RuntimeDisplaySelector.Lifecycle | — | — |
| 9.6 | API 等価アクセサ | RuntimeDisplaySelector.Api | `InitialAssignments` プロパティ | — |
| 9.7 | Awake では直接適用しない | RuntimeDisplaySelector.Lifecycle | — | Awake-Start Seq |
| 10.1 | Prefab 既定 InitialAssignments 空 | RuntimeDisplaySelector.prefab | — | — |
| 10.2 | Prefab 既定 SenderNamingPolicy 既定値 | RuntimeDisplaySelector.prefab | `SenderNamingPolicy` | — |
| 10.3 | Prefab 既定 AssignmentFilePath null/空 | RuntimeDisplaySelector.prefab | — | — |
| 10.4 | Prefab 既定 AutoRestoreTiming = AfterStart | RuntimeDisplaySelector.prefab | — | — |
| 10.5 | Prefab 既定 DuplicateBehavior = DestroyNewInstance | RuntimeDisplaySelector.prefab | — | — |
| 10.6 | Prefab 既定 PersistAcrossScenes = false | RuntimeDisplaySelector.prefab | — | — |
| 11.1 | Restore → 判定 → 条件付き Initial 適用 | RuntimeDisplaySelector.Lifecycle | — | Awake-Start Seq |
| 11.2 | `LoadedFromDefaultState OR Applied==0 && Skipped==0` で Initial 適用 | RuntimeDisplaySelector.Lifecycle | `RestoreResult` | Awake-Start Seq |
| 11.3 | `Applied>0 OR Skipped>0` で Initial 非適用 | RuntimeDisplaySelector.Lifecycle | `RestoreResult` | Awake-Start Seq |
| 11.4 | `None` モードでも Start で Initial 適用 | RuntimeDisplaySelector.Lifecycle | — | Awake-Start Seq |
| 11.5 | `RestoreAssignments` API で同一手順 | RuntimeDisplaySelector.Api | `RestoreAssignments(RestoreOptions)` | — |
| 11.6 | 判定ロジック XML doc | RuntimeDisplaySelector | — | — |
| 12.1 | OnDestroy で Dispose チェーン | RuntimeDisplaySelector.Lifecycle | `IDisposable` (動的) | Dispose Seq |
| 12.2 | 各 Dispose を try/catch | RuntimeDisplaySelector.Lifecycle | — | Dispose Seq |
| 12.3 | Dispose 例外は LogError | RuntimeDisplaySelector.Lifecycle | — | Dispose Seq |
| 12.4 | 参照を null に | RuntimeDisplaySelector.Lifecycle | — | Dispose Seq |
| 12.5 | OnDestroy で `Current == this` なら null 化 | RuntimeDisplaySelector.Lifecycle | `Current` | Dispose Seq |
| 12.6 | OnDisable では Dispose しない | RuntimeDisplaySelector.Lifecycle | — | — |
| 12.7 | 重複破棄側は Dispose チェーン走らせない | RuntimeDisplaySelector.Lifecycle | — | Dispose Seq |
| 13.1 | Facade は MonoBehaviour を継承 | RuntimeDisplaySelector | — | — |
| 13.2 | 下位層具象に MonoBehaviour 依存を持ち込まない | — | — | — |
| 13.3 | 下位層を直接 `new` できる経路を保持 | (下位 spec) | — | — |
| 13.4 | ファクトリは `protected virtual` | RuntimeDisplaySelector.Factories | — | — |
| 13.5 | Runtime アセンブリに `UnityEditor` 参照なし | RuntimeDisplaySelector | — | — |
| 13.6 | ピュア C# テスト推奨 XML doc | RuntimeDisplaySelector | — | — |
| 14.1 | `PersistAcrossScenes: bool` / 既定 false | RuntimeDisplaySelector | `PersistAcrossScenes` | Awake-Start Seq |
| 14.2 | true で Awake 末に DontDestroyOnLoad | RuntimeDisplaySelector.Lifecycle | `Object.DontDestroyOnLoad` | Awake-Start Seq |
| 14.3 | false で DontDestroyOnLoad 呼ばない | RuntimeDisplaySelector.Lifecycle | — | Awake-Start Seq |
| 14.4 | true で `Current` を維持 | RuntimeDisplaySelector.Lifecycle | `Current` | — |
| 14.5 | true 時の Dispose タイミング注意 XML doc | RuntimeDisplaySelector | — | — |
| 14.6 | シーン切替で新 Facade に対して重複検知 | RuntimeDisplaySelector.Lifecycle | — | Awake-Start Seq |
| 15.1 | `DisplayInfoProvider` アクセサ | RuntimeDisplaySelector | `public IDisplayInfoProvider? DisplayInfoProvider { get; }` | — |
| 15.2 | `SenderStore` アクセサ | RuntimeDisplaySelector | `public ISpoutSenderStore? SenderStore { get; }` | — |
| 15.3 | `Assigner` アクセサ | RuntimeDisplaySelector | `public IDisplayAssigner? Assigner { get; }` | — |
| 15.4 | `AssignmentStore` アクセサ | RuntimeDisplaySelector | `public IAssignmentStore? AssignmentStore { get; }` | — |
| 15.5 | 具象型を露出しない | RuntimeDisplaySelector | — | — |
| 15.6 | 未初期化 / Destroyed 時は null チェック必要 XML doc | RuntimeDisplaySelector | — | — |
| 15.7 | アクセサ経由での独自 Dispose 禁止 XML doc | RuntimeDisplaySelector | — | — |
| 16.1–16.9 | スコープ境界: Win32 / KlakSpout / CameraPath / JSON / GUI / 非同期 / 複数 Facade に踏み込まない | RuntimeDisplaySelector | — | — |
| 17.1–17.5 | トレーサビリティ: Requirements Traceability テーブル本セクションで充足 | (本 design.md) | — | — |

## Components and Interfaces

| Component | Domain/Layer | Intent | Req Coverage | Key Dependencies (P0/P1) | Contracts |
|-----------|--------------|--------|--------------|--------------------------|-----------|
| RuntimeDisplaySelector | Facade / MonoBehaviour | Prefab エントリポイント、4 具象の構築、アクセサ公開、多重配置検知 | 1, 2, 3, 4, 5, 6, 7, 9, 10, 11, 12, 13, 14, 15, 16 | `IDisplayInfoProvider` (P0), `ISpoutSenderStore` (P0), `IDisplayAssigner` (P0), `IAssignmentStore` (P0), `SenderNamingPolicy` (P1), `UnityEngine.Object.DontDestroyOnLoad` (P1) | Service, State |
| InitialAssignmentEntry | Data / Serialization | Inspector 初期アサインの serializable 要素型 | 9, 10 | `UnityEngine.Camera`, `UnityEngine.Rect` | — |
| DuplicateInstanceBehavior | Enum | 多重配置時の挙動選択 | 5, 10 | — | — |
| AutoRestoreTiming | Enum | 自動復元タイミング選択 | 6, 10, 11 | — | — |
| AssignmentOptions | Struct | AssignCameraToDisplay の追加パラメータ (Rect? + 将来拡張) | 7.6, 9.3 | `UnityEngine.Rect` | — |
| RestoreOptions | Struct | RestoreAssignments の追加パラメータ (ファイルパス + 初期適用上書き) | 6.5, 7.3, 11.5 | — | — |
| LogCallback | Delegate | `Debug.Log*` 差し替え経路 (テスト / カスタムロガー) | 6.6, 9.5, 12.3, R-A | — | — |
| RuntimeDisplaySelectorEditor | Editor / CustomEditor | Inspector にディスプレイ一覧を読み取り専用表示 | 8 | `IDisplayInfoProvider` (P0), `UnityEditor.Editor` (P0) | Service |

### Facade Layer

#### RuntimeDisplaySelector

| Field | Detail |
|-------|--------|
| Intent | Prefab + MonoBehaviour として全機能のエントリポイントを提供し、4 具象を自動構築・接続・解放する。 |
| Requirements | 1.1–1.6, 2.5, 3.1–3.8, 4.1–4.6, 5.1–5.7, 6.1–6.7, 7.1–7.7, 9.3–9.7, 11.1–11.6, 12.1–12.7, 13.1–13.6, 14.1–14.6, 15.1–15.7, 16.1–16.9 |
| Owner / Reviewers | (implementation phase で確定) |

**Responsibilities & Constraints**
- `Awake` で 4 つの `protected virtual` ファクトリを順に呼び出し、下位層具象を構築する。
- `Current` static プロパティの設定・解除を自身のライフサイクルと整合させる (3.x / 4.x / 12.5)。
- Inspector 設定項目を `[SerializeField] private` で保持し、同値の public プロパティ (Inspector / API 等価性、7.x) を提供する。
- 自身の GameObject / コンポーネントが存在しなくなったとき、4 具象の `IDisposable` を依存逆順で解放する (12.1)。
- KlakSpout 型 / UnityEditor 型 / Newtonsoft.Json 型を一切参照しない (16.2 / 13.5)。

**Dependencies**
- Inbound: Unity Scene / ユーザーコード — Prefab 配置または `RuntimeDisplaySelector.Current` アクセサ経由で利用 (P0)。
- Outbound: `IDisplayInfoProvider` (P0), `ISpoutSenderStore` (P0), `IDisplayAssigner` (P0), `IAssignmentStore` (P0) — 4 抽象への委譲。
- Outbound: `SenderNamingPolicy` (P1) — setter 経由で下位層ポリシーを差し替え (7.2)。
- External: `UnityEngine.MonoBehaviour` / `UnityEngine.GameObject` / `UnityEngine.Debug` / `UnityEngine.Object.DontDestroyOnLoad` (P0) — MonoBehaviour ライフサイクルとロギング。
- External: 下位 4 spec が提供する具象型名 (`Win32DisplayInfoProvider` / `KlakSpoutSenderStore` / `DisplayAssigner` / `JsonAssignmentStore`) — `protected virtual` ファクトリの既定実装内でのみ参照 (P1)。継承クラスで差し替え可能。

**Contracts**: Service [x] / API [ ] / Event [ ] / Batch [ ] / State [x]

##### Service Interface

```csharp
namespace Hidano.RuntimeDisplaySelector
{
    public sealed class RuntimeDisplaySelector : UnityEngine.MonoBehaviour, System.IDisposable
    {
        // ============ Static accessor (Requirement 4) ============
        public static RuntimeDisplaySelector Current { get; private set; }

        // ============ Inspector 設定 (Requirement 7 / 9 / 10 / 14) ============
        public System.Collections.Generic.IList<InitialAssignmentEntry> InitialAssignments { get; set; }
        public SenderNamingPolicy SenderNamingPolicy { get; set; }
        public string AssignmentFilePath { get; set; }                    // null / 空 = 既定パス使用
        public AutoRestoreTiming AutoRestoreTiming { get; set; }
        public DuplicateInstanceBehavior DuplicateBehavior { get; set; }
        public bool PersistAcrossScenes { get; set; }

        // ============ 下位層アクセサ (Requirement 15) ============
        public IDisplayInfoProvider DisplayInfoProvider { get; }
        public ISpoutSenderStore SenderStore { get; }
        public IDisplayAssigner Assigner { get; }
        public IAssignmentStore AssignmentStore { get; }

        // ============ 公開操作 API (Requirement 7.6) ============
        public void AssignCameraToDisplay(UnityEngine.Camera camera, int displayIndex);
        public void AssignCameraToDisplay(UnityEngine.Camera camera, int displayIndex, AssignmentOptions options);
        public void AssignRenderTextureToDisplay(UnityEngine.RenderTexture texture, int displayIndex);
        public void UnassignDisplay(int displayIndex);
        public bool SaveAssignments();
        public bool SaveAssignments(string filePath);
        public RestoreResult RestoreAssignments();
        public RestoreResult RestoreAssignments(RestoreOptions options);
        public System.Collections.Generic.IReadOnlyList<AssignmentRecord> GetAssignments();
        public System.Collections.Generic.IReadOnlyList<DisplayInfo> GetDisplays();

        // ============ Logging 差し替え経路 (R-A) ============
        public LogCallback Logger { get; set; }                           // null なら UnityEngine.Debug にフォールバック

        // ============ 拡張ポイント (Requirement 13.4 / D-4) ============
        protected virtual IDisplayInfoProvider CreateDisplayInfoProvider();
        protected virtual ISpoutSenderStore CreateSenderStore();
        protected virtual IDisplayAssigner CreateAssigner(IDisplayInfoProvider info, ISpoutSenderStore store);
        protected virtual IAssignmentStore CreateAssignmentStore(IDisplayAssigner assigner, IDisplayInfoProvider info);

        // ============ IDisposable (R-A / Req 12) ============
        void System.IDisposable.Dispose();                                // 明示 Dispose (OnDestroy 以外での手動解放)

        // ============ Unity ライフサイクル ============
        private void Awake();
        private void Start();
        private void OnDisable();
        private void OnDestroy();
    }
}
```

- **Preconditions** (公開操作 API 共通):
  - `Current != null`、つまり当該 Facade が `Awake` を完了しているか、ユーザーが `new RuntimeDisplaySelector()` せずに Prefab 配置または `AddComponent<T>()` 経由で構築していること。
  - 公開操作 API の引数は下位層契約 (`IDisplayAssigner` / `IAssignmentStore`) にそのまま委譲されるため、下位層が要求する fail-fast (`ArgumentNullException` / `InvalidDisplayIndexException` / `DestroyedUnityObjectException` / `SpoutSenderCreationException`) は Facade 層で catch せずに伝播させる (Requirement 9.5 における個別要素の例外扱いは InitialAssignments 適用ループ内部のみに限定)。
- **Postconditions**:
  - `AssignCameraToDisplay` / `AssignRenderTextureToDisplay` 成功後は `GetAssignments()` 戻り値に該当レコードが含まれる (下位層 `IDisplayAssigner.GetAssignments` の契約に従う)。
  - `UnassignDisplay` は未アサインの番号に対して no-op (下位層 `spout-sender-integration` Req 5.4 / `display-assignment` Req 6.3 に整合)。
  - `SaveAssignments` は `bool` で成否を返し、失敗時は Facade で例外を伝播させず、下位層 `JsonAssignmentStore` が `Debug.LogError` を出力 (assignment-persistence D-5)。
  - `RestoreAssignments` は `RestoreResult` を返し、JSON 不存在時も例外を投げない (assignment-persistence D-7)。Facade は `RestoreResult` を基に InitialAssignments 適用の条件判定を行う (Requirement 11)。
  - `GetDisplays()` は呼び出すたびに下位層 `IDisplayInfoProvider` を呼び出して最新結果を返す (display-info-provider Req 5 / 8.6)。
- **Invariants**:
  - `Current` は最大 1 つの Facade インスタンスのみを指す。Awake 時の競合は `DuplicateInstanceBehavior` に従って解決される (Requirement 5)。
  - 4 下位層プロパティは Awake 完了後から OnDestroy 完了前まで同一インスタンスを返し続ける (Requirement 15)。
  - Facade の public API / プロパティのいずれも `Klak.Spout` / `Newtonsoft.Json` / `UnityEditor` 名前空間の型を露出しない (Requirement 16)。

**Implementation Notes**
- Integration: `Awake` は `[DefaultExecutionOrder(-1000)]` 相当の扱いを XML doc で推奨し、Camera の Awake より先に Facade の Awake が走るよう利用者に案内する (R-B)。実際の属性付与は必要時に検討。
- Validation: `Awake` の終端で 4 アクセサ (`DisplayInfoProvider` / `SenderStore` / `Assigner` / `AssignmentStore`) が非 null であることを `System.Diagnostics.Debug.Assert` 相当で確認し、失敗時は `InvalidOperationException` (Requirement 3.6)。
- Risks:
  - **R-A**: 具象が `IDisposable` を実装するかは spec ごとに揺れる可能性がある (display-assignment Req 11.5、display-info-provider Req 8.4、assignment-persistence は Req 10 で明示なし)。本 Facade は `is IDisposable d` 動的チェックで対応し、未実装具象は no-op (Req 12.1)。
  - **R-B**: `AfterAwake` タイミングは Unity の Awake 順序に依存。Script Execution Order の設定指針を XML doc に明記する (D-9)。
  - **R-C**: `PersistAcrossScenes == true` 時、Camera は新シーンでは存在しないため既存アサインが参照切れになる (display-assignment D-4 の `DestroyedUnityObjectException` は予防的に機能するが、Facade は能動的な再検証を行わない)。XML doc に「PersistAcrossScenes 時のシーン切替では利用者がアサイン再適用の責務を負う」旨を明記。

### Data / Utility Layer

#### InitialAssignmentEntry (serializable struct)

| Field | Detail |
|-------|--------|
| Intent | Inspector で編集可能な初期アサインの 1 要素を表現し、実行時に `IDisplayAssigner.AssignCamera` へ展開される serializable struct。 |
| Requirements | 9.1, 9.2, 10.1 |

**Contracts**: Service [ ] / API [ ] / Event [ ] / Batch [ ] / State [ ]

```csharp
namespace Hidano.RuntimeDisplaySelector
{
    [System.Serializable]
    public struct InitialAssignmentEntry
    {
        public UnityEngine.Camera camera;      // null の場合はスキップ + Warning (Req 9.4)
        public int displayIndex;               // 0 以上 (Req 9.2)
        public bool useViewportRect;           // 既定 false (Req 9.2)
        public UnityEngine.Rect viewportRect;  // 既定 (0, 0, 1, 1)
    }
}
```

**Implementation Notes**
- Integration: Inspector 上で `List<InitialAssignmentEntry>` として編集される。Unity の既定 PropertyDrawer で十分 (カスタム Drawer は Out of scope)。
- Validation: `useViewportRect == false` の場合、内部的に `Rect?` の `null` 相当として `IDisplayAssigner.AssignCamera(camera, displayIndex, null)` を呼び出す (display-assignment D-8 の nullable Rect? 扱い)。
- Risks: Prefab アセット内の Camera 参照とシーン内 Camera 参照は Unity Inspector の解決セマンティクスが異なる (R-F)。XML doc で「Prefab アセット直接参照よりもシーン内配置後の Camera 参照を推奨」と案内する。

#### DuplicateInstanceBehavior (enum)

```csharp
namespace Hidano.RuntimeDisplaySelector
{
    public enum DuplicateInstanceBehavior
    {
        DestroyNewInstance = 0,  // 既定 (Req 5.2 / 10.5)。新 Facade を Destroy + Warning。
        ThrowException = 1,      // 新 Facade から InvalidOperationException を throw。
    }
}
```

- Invariants: 値は増やさない (将来仕様追加時は `[Obsolete]` で段階的に扱う)。

#### AutoRestoreTiming (enum)

```csharp
namespace Hidano.RuntimeDisplaySelector
{
    public enum AutoRestoreTiming
    {
        None = 0,         // 自動復元しない (Req 6.4)。利用者が RestoreAssignments API を呼ぶ。
        AfterAwake = 1,   // Awake で 4 具象構築直後に Restore (Req 6.2)。Awake 順序に注意 (D-9 / R-B)。
        AfterStart = 2,   // Start で Restore (Req 6.3)。既定 (Req 10.4)。
    }
}
```

#### AssignmentOptions (struct)

```csharp
namespace Hidano.RuntimeDisplaySelector
{
    public readonly struct AssignmentOptions
    {
        public UnityEngine.Rect? ViewportRect { get; }  // null なら Camera.rect を変更しない (display-assignment D-8)
        public AssignmentOptions(UnityEngine.Rect? viewportRect);
        public static AssignmentOptions Default { get; } // ViewportRect == null
    }
}
```

- Invariants: `readonly struct` / `init`-only 相当で構築後不変。将来追加フィールド (例: `SenderNamingPolicy Override`) 導入時も破壊的変更を避ける。

#### RestoreOptions (struct)

```csharp
namespace Hidano.RuntimeDisplaySelector
{
    public readonly struct RestoreOptions
    {
        public string FilePath { get; }                 // null / 空 = 既定パス (Req 6.5)
        public bool ApplyInitialOnDefaultState { get; } // 既定 true。Req 11.2 / 11.4 の適用有無を上書き
        public RestoreOptions(string filePath, bool applyInitialOnDefaultState = true);
        public static RestoreOptions Default { get; }
    }
}
```

#### LogCallback (delegate)

```csharp
namespace Hidano.RuntimeDisplaySelector
{
    public delegate void LogCallback(LogLevel level, string message, System.Exception exception);

    public enum LogLevel { Info = 0, Warning = 1, Error = 2 }
}
```

- Invariants: Facade の `Logger` プロパティが `null` の場合、`UnityEngine.Debug.Log` / `LogWarning` / `LogError` にフォールバックする (Req 6.6 / 9.5 / 12.3)。
- Rationale: EditMode テストで Unity ログを抑制 / 検証したいケース (R-A) に対応する唯一の薄い差し替え経路。下位層ログは各 spec の責務で変更不可能だが、Facade 層のログ (Awake / InitialAssignments 適用 / Dispose チェーン) は差し替え可能。

### Editor Layer

#### RuntimeDisplaySelectorEditor

| Field | Detail |
|-------|--------|
| Intent | Inspector 上でディスプレイ一覧を読み取り専用表示する CustomEditor。Edit Mode では一時的に `CreateDisplayInfoProvider()` を呼び出し、Play Mode では `RuntimeDisplaySelector.Current.DisplayInfoProvider` を使用する。 |
| Requirements | 8.1, 8.2, 8.3, 8.4, 8.5 |

**Contracts**: Service [x] / API [ ] / Event [ ] / Batch [ ] / State [ ]

##### Service Interface

```csharp
namespace Hidano.RuntimeDisplaySelector.Editor
{
    [UnityEditor.CustomEditor(typeof(RuntimeDisplaySelector))]
    internal sealed class RuntimeDisplaySelectorEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI();
        // 内部: Edit / Play Mode の判定、ディスプレイ列挙、読み取り専用描画、例外 catch
    }
}
```

- Preconditions: Editor アセンブリ内に配置、Runtime アセンブリは参照しても Editor アセンブリからの逆参照は禁止 (package-foundation Req 2.4 / 2.5)。
- Postconditions: `OnInspectorGUI` は既定の Serialized プロパティ描画 (`DrawDefaultInspector()`) の後にディスプレイ一覧セクションを追加する。編集操作は一覧に対して効果を持たない (読み取り専用、Req 8.4)。
- Invariants: Edit Mode で `CreateDisplayInfoProvider` が Win32 API を呼ぶことによる副作用は受容可能 (R-D)。ただし CustomEditor は一時的な `IDisplayInfoProvider` を `using` で `Dispose` し、リソースを Editor 終了時まで保持しない。

**Implementation Notes**
- Integration: `CustomEditor(typeof(RuntimeDisplaySelector))` により `RuntimeDisplaySelector` を対象とする。`internal sealed` でアセンブリ外からの継承を禁止。
- Validation: ディスプレイ列挙結果が空配列の場合は「ディスプレイ未検出」メッセージを UI 表示。
- Risks:
  - **R-D**: Edit Mode での Win32 API 呼び出しは DPI awareness 設定 (display-info-provider D-4) に影響する可能性。CustomEditor はプロセス DPI awareness を変更しない (Req 4 と整合)。
  - 例外は `try { ... } catch (Exception ex) { EditorGUILayout.HelpBox(...); }` で UI 上に表示 (Req 8.5)。

## Data Models

### Domain Model

本 spec は新しいドメインエンティティを追加せず、以下の既存の `package-foundation` 型と本 spec の Inspector / API 固有型を扱う:

- `DisplayInfo` (package-foundation Req 4.4): 読み取り専用値型。Facade は `GetDisplays()` でそのまま返却 (Req 8.6)。
- `AssignmentRecord` (package-foundation Req 7.3): 読み取り専用値型。Facade は `GetAssignments()` でそのまま返却 (Req 7.6)。
- `SenderNamingPolicy` (package-foundation Req 8): Facade は Inspector / プロパティ経由で下位層へ伝播 (Req 7.2)。
- `RestoreResult` (assignment-persistence D-12): Facade は自動復元時 / `RestoreAssignments` API 呼び出し時に取得し、Requirement 11.2 / 11.3 の判定に使用。戻り値型としても利用者へ透過的に返す。
- 本 spec が追加する: `InitialAssignmentEntry`, `DuplicateInstanceBehavior`, `AutoRestoreTiming`, `AssignmentOptions`, `RestoreOptions`, `LogCallback`, `LogLevel`。

**Invariants**:
- `InitialAssignments` リスト内の `camera == null` 要素は実行時スキップ + Warning (Req 9.4)。Prefab 保存時に null 要素が残っていても壊れない。
- `AssignmentFilePath` が空文字列または null のとき、下位層 `JsonAssignmentStore` が `Application.streamingAssetsPath/runtime-display-selector.json` を既定とする (assignment-persistence Req 3.2)。Facade は変換せずそのまま下位層へ渡す。
- Inspector 直接編集 (`[SerializeField]` 経由) は setter をバイパスするため、Play Mode 中の Inspector 直接編集は「Awake 前のみ有効」を XML doc で明示 (Req 7.7 / D-12)。

### Logical Data Model

本 spec はデータストアを所有しないため、論理データモデルは「Inspector SerializedField → Runtime 状態 → 下位層呼び出し」の一方向フローのみ。

### Data Contracts & Integration

Facade は 4 つの抽象契約を下位層へ委譲するのみで、新しい API ペイロード / イベントスキーマ / 外部通信を導入しない。Inspector と API の等価性 (FR-11) は Component セクションの `[SerializeField] private` + public プロパティのパターンで実現される。

## Error Handling

### Error Strategy

| Error Class | Source | Facade の対応 |
|-------------|--------|---------------|
| 構築失敗 (ファクトリ) | `CreateDisplayInfoProvider` / `CreateSenderStore` / `CreateAssigner` / `CreateAssignmentStore` | ファクトリが `null` 戻り値なら `InvalidOperationException`。例外伝播はそのまま (fail-fast / Req 3.6 / 3.7)。 |
| 多重配置 | Awake で `Current != null && Current != this` | `DuplicateInstanceBehavior == DestroyNewInstance` で `Destroy(gameObject)` + Warning / `ThrowException` で `InvalidOperationException` (Req 5.3 / 5.4)。 |
| 自動復元失敗 | `IAssignmentStore.Restore` | `catch (Exception)` して `LogError` 1 件。Awake/Start を中断せず起動継続 (Req 6.6)。 |
| InitialAssignments 個別失敗 | `IDisplayAssigner.AssignCamera` (`InvalidDisplayIndexException` / `DestroyedUnityObjectException` / `SpoutSenderCreationException` / その他) | 要素単位で `catch` し `LogError` 1 件。他要素の処理継続 (Req 9.5)。 |
| 公開操作 API 呼び出し時の下位層例外 | `AssignCameraToDisplay` / `SaveAssignments` など | Facade は catch せず伝播 (利用者が narrow catch で受けられるよう)。 |
| Dispose チェーン失敗 | 下位層 `IDisposable.Dispose` | 各 Dispose を try/catch で独立保護し、LogError 1 件。後続 Dispose を継続 (Req 12.2 / 12.3)。 |
| Inspector CustomEditor 例外 | `IDisplayInfoProvider` 経由のディスプレイ列挙 | `catch (Exception ex)` して `EditorGUILayout.HelpBox` で表示 (Req 8.5)。 |

### Error Categories and Responses

- **User Errors (プログラミング)**: `ArgumentNullException` / `InvalidOperationException` 等は fail-fast (下位 spec と整合)。
- **System Errors (Unity / ネイティブ)**: 下位層が `Debug.LogError` で記録し、Facade は伝播または catch を使い分け (上表)。
- **Business Logic Errors (ドメイン制約)**: 多重配置 / 重複アサイン / 無効ディスプレイ番号は各下位 spec の固有例外 (`InvalidDisplayIndexException` / `DestroyedUnityObjectException` / `SpoutSenderCreationException`) をそのまま伝播。

### Monitoring

本 spec は `LogCallback` デリゲートによりログ出力を差し替え可能とする (R-A 対策)。既定では `UnityEngine.Debug` にフォールバックし、Editor Console / Standalone の `Player.log` に記録される。メトリクス収集や外部観測ツールとの統合は v0.1.0 スコープ外。

## Testing Strategy

### Unit Tests (EditMode)
1. **多重配置検知**: 同一 GameObject / 別 GameObject に 2 つの Facade を Awake → `DuplicateInstanceBehavior` 両値で期待挙動 (Destroy + Warning / `InvalidOperationException`) が発生。
2. **ファクトリ差し替え**: Facade サブクラスを作成し 4 つの `Create*` を override してモック具象を返す。Awake 後に 4 アクセサがモック具象を指すことを検証。
3. **Dispose チェーン順序**: モック具象が `Dispose` 呼び出し順序をログに記録。OnDestroy 後に Persist → Assign → Store → IProv の順で記録されることを検証。1 つが例外を投げても後続が実行されること。
4. **`Current` ライフサイクル**: Awake で `Current == this`、OnDestroy で `Current == null`。多重配置破棄側は `Current` を変更しない。
5. **InitialAssignments 適用条件**: モック `IAssignmentStore` の `RestoreResult` を (`LoadedFromDefaultState=true` / `Applied=0&Skipped=0` / `Applied>0` / `Skipped>0`) の 4 パターンで差し替え、Req 11.2 / 11.3 の適用有無が期待通りになることを検証。

### Integration Tests (PlayMode or EditMode)
1. **Awake → Start → Restore → InitialAssignments** の一連シーケンス (モック具象): AutoRestoreTiming の 3 値すべてでフローが期待通り。
2. **公開操作 API → 下位層呼び出し等価性**: `AssignCameraToDisplay` / `UnassignDisplay` / `SaveAssignments` / `RestoreAssignments` / `GetAssignments` / `GetDisplays` がモック下位層の期待メソッドを同等に叩くこと。
3. **Inspector 直接編集経由の setter バイパス**: `SerializedObject.Update()` で `SenderNamingPolicy` フィールドを変更した場合、public setter を経由しないため下位層ポリシーへは伝播しない (Req 7.7 の XML doc 契約を確認)。
4. **シーン切替と `PersistAcrossScenes`**: true / false の両構成でシーンロード後の Facade 残留 / 差し替え挙動が Req 14 通りであること。

### E2E / Manual Scenarios (設計時の検証指針)
1. **Prefab 配置 → Play**: サンプルシーンで Prefab を 1 つ配置し、Inspector 既定値のまま Play で Spout センダーが出力されること (samples-and-docs spec 側で補完する運用検証)。
2. **JSON 既存 / 不存在**: `runtime-display-selector.json` 有無で InitialAssignments 適用有無が切り替わること (Req 11)。

### Performance (軽量検証)
- Awake 処理時間: 4 具象構築 + Restore までで 100ms 未満を目標 (親要求定義書 6.2 の間接影響)。Facade 自体はほぼ無視できる想定だが、`Win32DisplayInfoProvider` 初回呼び出し時間に依存。
- OnDestroy 処理時間: Dispose チェーンで 100ms 未満。

## Optional Sections

### Security Considerations

本 Facade は外部ネットワーク通信 / 認証 / 個人情報の扱いを持たず、固有のセキュリティ脅威モデルは存在しない。下位層の JSON 永続化 (`JsonAssignmentStore`) は `StreamingAssets` / `persistentDataPath` 配下へのローカルファイル書き込みのみで、ユーザー任意の絶対パス指定も可能 (assignment-persistence Req 3.4)。Facade 層では当該パスをそのまま下位層へ渡し、パス検証 / サンドボックス化は行わない (利用者責任)。

### Performance & Scalability

- Awake 時の 4 具象構築は逐次実行 (Requirement 3.5)。並列化はファクトリ間依存により不可。
- 公開操作 API は同期実行、非同期版は v0.1.0 スコープ外 (Requirement 16.8)。高頻度アサイン / 解除のユースケースは想定外 (親要求定義書 6.2)。
- Inspector CustomEditor の Edit Mode ディスプレイ列挙は `OnInspectorGUI` 呼び出しごとに Win32 API を叩くため、重い場合は `repaint` 頻度調整の検討余地 (Implementation Phase で `EditorApplication.update` で 1 秒間隔にスロットル可能)。

## Supporting References

- `.kiro/specs/package-foundation/requirements.md` — コア抽象・共通型・名前空間・アセンブリ境界の定義。
- `.kiro/specs/display-info-provider/requirements.md` — `Win32DisplayInfoProvider` の挙動契約。Facade が Edit Mode で一時 `new` する際の副作用 (DPI awareness) と整合する。
- `.kiro/specs/spout-sender-integration/requirements.md` — `KlakSpoutSenderStore` の `DontDestroyOnLoad` GameObject 管理 (D-6) と Facade の `PersistAcrossScenes` (D-10) の責務分離。
- `.kiro/specs/display-assignment/requirements.md` — `DisplayAssigner` のコンストラクタ注入シグネチャ (Req 1.4) と Facade の `CreateAssigner` ファクトリ既定実装が整合。CameraPath 規則 (Req 9) は Facade では一切扱わず、下位層に委譲。
- `.kiro/specs/assignment-persistence/requirements.md` — `JsonAssignmentStore` のコンストラクタ注入 (Req 1.4 / D-17)、`RestoreResult` 型 (D-12)、自動復元タイミング責務の Facade 側委譲 (D-13)。
- `Docs/runtime-display-selector-requirements.md` FR-10 / FR-11 / FR-13 / FR-08 および 4.2 / 4.4 レイヤ構成図。
