# Design Document

## Overview

**Purpose**: 本機能は、`package-foundation` spec が定義する `ISpoutSenderStore` 抽象に対する最初の具象実装を提供し、RuntimeDisplaySelector パッケージの Spout 送信機能を確立する。対象ユーザーはバーチャルライブ・映像制作現場の Unity 開発者であり、`Camera` または `RenderTexture` を論理ディスプレイ番号ごとの Spout センダーへ GPU 直結で送出するワークフローを API 経由で扱う。

**Users**: RuntimeDisplaySelector パッケージの API 利用者 (開発者) は `ISpoutSenderStore` 契約のみを意識し、実装レイヤ (本 spec が提供する `KlakSpoutSenderStore`) は entry-point-facade の `Awake()` で自動構築される。内部的には `jp.keijiro.klak.spout` 2.0.6 以上 (`Klak.Spout.SpoutSender` MonoBehaviour、`Klak.Spout.CaptureMethod` 列挙型) を薄くラップし、論理ディスプレイ番号ごとに `DontDestroyOnLoad` 下の内部管理 GameObject を生成して 1 GO = 1 SpoutSender の原則でライフサイクルを管理する。

**Impact**: `package-foundation` で宣言された `ISpoutSenderStore` 抽象を実体化し、`display-assignment` / `entry-point-facade` spec が具象 Spout 送信を利用可能な状態にする。KlakSpout 固有型は実装詳細 (`internal` / `private`) に限局され、公開 API は抽象境界 (Req 2) を完全に保つ。

### Goals
- `jp.keijiro.klak.spout` 2.0.6 以上を薄くラップした `KlakSpoutSenderStore` (`ISpoutSenderStore` 具象) を Runtime アセンブリに導入する (Req 1)。
- Camera モードと Texture モードの双方を、論理ディスプレイ番号ごとの独立した `SpoutSender` コンポーネントにマッピングする (Req 3 / Req 4)。
- 論理ディスプレイ番号 → センダー名の解決を `SenderNamingPolicy` に完全委譲し、ラッパー内部に命名知識を持たせない (Req 6)。
- `DontDestroyOnLoad` + 手動削除 recovery を含むライフサイクル管理で、ゾンビセンダーおよびシーン切替時の送信断絶を防ぐ (Req 5)。
- Editor Play Mode と Standalone Windows で同一挙動を保証する (Req 7)。
- `SpoutSenderCreationException` を Runtime 公開型として導入し、narrow catch を可能にしつつ `Klak.Spout` 型を漏出させない (Req 12 / Req 2)。

### Non-Goals
- Camera / RenderTexture を論理ディスプレイ番号にアサインするユーザー向け Facade API (`display-assignment` spec に委譲)。
- `Camera.rect` (ViewportRect) の上書きロジック (同上)。
- 受信側アプリ (OBS / TouchDesigner) のセットアップ手順 (`samples-and-docs` spec に委譲)。
- NDI / Syphon / 内製 Spout 実装 (本 spec の範囲外、抽象は `package-foundation` で確保済み)。
- KlakSpout の Game View 送信モード (FR-15 により非対応)。
- センダー名衝突検知 (KlakSpout / Spout ネイティブ層に委譲、D-7)。

## Boundary Commitments

### This Spec Owns
- `ISpoutSenderStore` の具象実装 `KlakSpoutSenderStore` (Runtime 公開型)。
- 公開例外型 `SpoutSenderCreationException`。
- 論理ディスプレイ番号ごとの内部管理 GameObject のライフサイクル (生成・`DontDestroyOnLoad` 移送・解放・手動削除 recovery、および D-10 の slot reuse による in-place 再構成)。
- `Klak.Spout.SpoutSender` コンポーネントへの Camera モード / Texture モード設定の適用。
- `SenderNamingPolicy` 経由で解決したセンダー名の `spoutName` 反映。
- KlakSpout 固有型 (`Klak.Spout.*`) の `internal` / `private` 限局。
- **D-9 / Amendment A1**: Built-in Render Pipeline 環境での Camera 入力フォールバック (`BuiltinCameraCaptureProxy` 経由の `camera.targetTexture` 張替え + `CaptureMethod.Texture` 切替) と SRP / Built-in 検知 (`GraphicsSettings.currentRenderPipeline != null`)。Proxy 構築前の `targetTexture` 値の退避と復元責務を含む。
- **D-12 / Amendment A4**: KlakSpout 既知制約の吸収 (`SpoutResources` runtime 合成 + `KlakSpoutSenderHost` ctor からの `SetResources` 注入、`Klak.Spout.Blitter._material` static キャッシュの reflection 破棄)。
- **D-11 / Amendment A3**: 具象固有オーバーロード `KlakSpoutSenderStore.AssignCamera(int, string, Camera, Vector2Int?)` の公開と Facade 経由 cast 振り分け契約。
- **D-13 / Amendment A5**: Camera 入力経路の取り込み RT 既定解像度 (`Camera.pixelWidth × Camera.pixelHeight`) と `BroadcastResolution` 上書き経路の解釈責務 (両成分 `> 0` のとき採用)。

### Out of Boundary
- Facade MonoBehaviour 側の Inspector 連携 / 多重配置検知 (`entry-point-facade` spec)。
- 論理ディスプレイ番号 ↔ Camera / RenderTexture の対応付け API (`display-assignment` spec)。
- `SenderNamingPolicy` の型定義本体と既定プリフィックス文字列 (`package-foundation` Req 8)。
- `DisplayInfo` / Win32 ディスプレイ列挙 (`display-info-provider` spec)。
- JSON 永続化と `AssignmentRecord` の読み書き (`assignment-persistence` spec)。
- OBS / TouchDesigner 受信セットアップ手順 (`samples-and-docs` spec)。

### Allowed Dependencies
- **Upstream**: `package-foundation` spec (`ISpoutSenderStore`, `SenderNamingPolicy`, `DisplayInfo` 等の Runtime 抽象)。
- **External**: `jp.keijiro.klak.spout` 2.0.6 以上 (Keijiro scoped registry 経由で取得、`Klak.Spout.SpoutSender` / `Klak.Spout.CaptureMethod` を利用)。
- **Unity**: `UnityEngine.GameObject`, `UnityEngine.Camera`, `UnityEngine.RenderTexture`, `Object.DontDestroyOnLoad`, `Object.Destroy`, `Debug.LogError` (いずれも Runtime アセンブリで利用可)。
- **Constraint**: `UnityEditor` 名前空間への直接参照禁止 (`package-foundation` Req 2.7 / Req 7.5)。

### Revalidation Triggers
- `ISpoutSenderStore` の契約 (メソッドシグネチャ、エラー通知方式) が `package-foundation` 側で変更された場合。
- `SenderNamingPolicy` の API が `package-foundation` 側で変更された場合。
- `jp.keijiro.klak.spout` の major/minor バージョンアップに伴う公開 API (`SpoutSender` プロパティ名、`CaptureMethod` 値、`MonoBehaviour` 属性) の変更。**特に `Klak.Spout.Blitter._material` private static フィールドの存在および可視性 (D-12 / Amendment A4 の reflection 経由破棄処理に直結)、および `SpoutSender.SetResources` API の存在は KlakSpout 更新時に必ず再検証する。**
- 依存 Graphics API の拡張 (Direct3D 11/12 以外への対応を要求された場合)。
- `SpoutSenderCreationException` の名前空間 / メンバを変更する決定。
- 内部管理 GameObject の親子化・階層配置ルールを変更する場合 (`display-assignment` spec 側のテスト前提に影響)。
- Unity の Render Pipeline 検知 API (`GraphicsSettings.currentRenderPipeline`) の挙動 / 戻り値仕様変更 (D-9 / Amendment A1 の SRP / Built-in 分岐に直結)。
- Unity の `Camera.targetTexture` プロパティの副作用挙動が変更された場合 (D-9 / Amendment A1 の Proxy 経路に直結)。

## Architecture

### Existing Architecture Analysis

`package-foundation` spec の Requirement 5 / Req 8 により、以下の抽象 Runtime 型が既に宣言されている (本 spec 作成時点では実装されていないが、契約として確定済み)。

- `ISpoutSenderStore` — 論理ディスプレイ番号 (`int`) をキーとしたセンダー生成・差し替え・解放の抽象 (Req 5.1–5.7)。`Klak.Spout` 型を公開 API に漏出させないことが契約 (Req 5.5)。
- `SenderNamingPolicy` — 論理ディスプレイ番号からセンダー名を決定する不変ポリシー (Req 8.1–8.6)。
- レイヤ構成 (`package-foundation` Req 10) は「コアロジック層 (ピュア C#) ← Spout センダー管理層 ← Prefab + MonoBehaviour Facade」の単方向依存。Editor アセンブリは Runtime に依存するが逆は不可 (Req 2.5 / 2.6)。

本 spec はこの単方向依存を維持したまま、Spout センダー管理層に `KlakSpoutSenderStore` を追加する。

### Architecture Pattern & Boundary Map

```mermaid
graph TB
    subgraph EntryPointFacade
        Facade[Facade MonoBehaviour]
    end

    subgraph DisplayAssignment
        Assigner[IDisplayAssigner 具象]
    end

    subgraph SpoutSenderIntegration
        Store[KlakSpoutSenderStore]
        SenderSlot[SpoutSenderSlot]
        Host[KlakSpoutSenderHost]
        Resources[SpoutResourceProvider]
        Proxy[BuiltinCameraCaptureProxy]
        Exception[SpoutSenderCreationException]
    end

    subgraph PackageFoundation
        IStore[ISpoutSenderStore]
        Naming[SenderNamingPolicy]
    end

    subgraph KlakSpout
        KSender[Klak Spout SpoutSender]
        KCapture[Klak Spout CaptureMethod]
    end

    Facade --> Store
    Assigner --> IStore
    Store -.implements.-> IStore
    Store --> Naming
    Store --> SenderSlot
    SenderSlot --> Host
    SenderSlot --> Proxy
    Host --> Resources
    Host --> KSender
    Resources -.SetResources.-> KSender
    KSender --> KCapture
    Proxy -.targetTexture redirect.-> KSender
    Store -.throws.-> Exception
```

**Architecture Integration**:
- **Selected pattern**: Adapter + Registry。`KlakSpoutSenderStore` は `ISpoutSenderStore` の Adapter として KlakSpout を包み、論理ディスプレイ番号を主キーとする Registry (`Dictionary<int, SpoutSenderSlot>`) で内部状態を管理する。
- **Domain boundaries**: 公開境界は `ISpoutSenderStore` 契約と `SpoutSenderCreationException` のみ。KlakSpout 参照は `SpoutSenderSlot` (internal) 内に限局する。
- **Existing patterns preserved**: `package-foundation` の「コアロジックはピュア C#、MonoBehaviour 境界は Facade」方針を維持。本 spec の `KlakSpoutSenderStore` は MonoBehaviour を継承しないピュア C# であり、MonoBehaviour (`SpoutSender`) は内部管理 GameObject に attach される副作用としてのみ扱う。
- **New components rationale**:
  - `KlakSpoutSenderStore` — `ISpoutSenderStore` 具象化のため必須。`AssignCamera(int, string, Camera, Vector2Int?)` 具象固有オーバーロード (D-11 / Amendment A3) も保持する。
  - `SpoutSenderSlot` (internal) — 1 論理ディスプレイ番号 = 1 GameObject + 1 SpoutSender のペアをカプセル化し、KlakSpout 型の漏出防止・手動削除 recovery・ライフサイクル解放を単一責務として切り出す。`ApplyCamera` / `ApplyTexture` で in-place 再構成 (D-10 / Amendment A2) を実施し、Built-in 環境では `BuiltinCameraCaptureProxy` を保有して Camera → 内部 RT 取り込み + Texture モード送出のフォールバック (D-9 / Amendment A1) を駆動する。
  - `KlakSpoutSenderHost` (internal) — 内部管理 GameObject の生成・`DontDestroyOnLoad` 移送・破棄、`SpoutSender` の `SetResources` 注入 (D-12 / Amendment A4)、fake-null 検出を担う。
  - `SpoutResourceProvider` (internal、新規 / D-12 / Amendment A4) — KlakSpout の `_resources` フィールドが `AddComponent` で `null` 残留する制約を吸収するための `Klak.Spout.SpoutResources` の runtime 合成を担う。同時に `Klak.Spout.Blitter._material` static キャッシュ (PlayMode 反復で残留しシェーダ差し替えが効かなくなる KlakSpout 既知制約) を reflection で破棄する。
  - `BuiltinCameraCaptureProxy` (internal、新規 / D-9 / Amendment A1) — `GraphicsSettings.currentRenderPipeline == null` (Built-in pipeline 有効) のときに Camera 入力経路で構築される取り込み RT のラッパー。`camera.targetTexture` を内部 RT に張り替え、`Dispose` 時に退避値へ復元する。`SpoutSenderSlot` から所有される。
  - `SpoutSenderCreationException` — 例外型による fail-fast 伝播のため Req 12 で新規導入。
- **Steering compliance**: `CLAUDE.md` の「コアロジックはピュア C#、Spout 連携は抽象経由で差し替え可能」方針を維持。`UnityEditor` 非依存、Runtime assembly 配置、KlakSpout 型の非漏出を遵守。

### Technology Stack

| Layer | Choice / Version | Role in Feature | Notes |
|-------|------------------|-----------------|-------|
| Frontend / CLI | (該当なし) | — | 本 spec は Runtime ロジック層。 |
| Backend / Services | `KlakSpoutSenderStore` (本 spec) | `ISpoutSenderStore` 具象実装 | ピュア C#。MonoBehaviour 非継承。 |
| Data / Storage | 内部 `Dictionary<int, SpoutSenderSlot>` | 論理ディスプレイ番号 ↔ センダー状態のメモリ上レジストリ | プロセスライフサイクル内のみ、永続化は範囲外。 |
| Messaging / Events | (該当なし) | — | 同期 API のみ。イベント公開は本 spec で行わない。 |
| Infrastructure / Runtime | Unity 6.3 Runtime / `jp.keijiro.klak.spout` 2.0.6+ / D3D11 or D3D12 | Spout 送信基盤 | Windows Standalone (x86/x64) + Editor Play Mode 対象。 |

**External dependency summary**:
- **KlakSpout 2.0.6+**: `Klak.Spout.SpoutSender` は `MonoBehaviour` であり `[ExecuteInEditMode]` 属性を持つ。公開プロパティとして `captureMethod: Klak.Spout.CaptureMethod` (enum: `GameView`, `Camera`, `Texture`)、`sourceCamera: UnityEngine.Camera`、`sourceTexture: UnityEngine.Texture`、`spoutName: string`、`keepAlpha: bool` を持つ (2.0.6 時点)。`DisallowMultipleComponent` 属性は未確認だが、本設計では 1 GO = 1 SpoutSender 原則 (D-5) により将来の仕様変更に頑健。
- **Unlicense** ライセンスで MIT パッケージと両立可 (Req 10.5、`package-foundation` D-8)。
- 詳細な API シグネチャ・エッジケースは実装フェーズで `Klak.Spout` ソースコードを再確認する (R-B 対応)。

## File Structure Plan

### Directory Structure

```
RuntimeDisplaySelector/Packages/com.hidano.runtime-display-selector/
└── Runtime/
    └── SpoutSenderIntegration/
        ├── KlakSpoutSenderStore.cs       # ISpoutSenderStore 具象実装 (公開型)
        ├── SpoutSenderCreationException.cs  # 生成失敗時の公開例外型
        └── Internal/
            ├── SpoutSenderSlot.cs        # 1 GO + 1 SpoutSender のライフサイクル単位 (internal、in-place 再構成 + Built-in fallback proxy 保有)
            ├── KlakSpoutSenderHost.cs    # 内部管理 GameObject の生成・DontDestroyOnLoad 移送・手動削除検出 + SpoutResources 注入 (internal)
            ├── SpoutResourceProvider.cs  # SpoutResources の runtime 合成 + Blitter._material reflection 破棄 (internal、D-12 / Amendment A4)
            ├── BuiltinCameraCaptureProxy.cs # Built-in pipeline で Camera を内部 RT に取り込むフォールバック (internal、D-9 / Amendment A1)
            └── NoFlipBlit.shader         # Built-in fallback の予備フォールバックシェーダ (現状は KlakSpout 標準 V-flip Blit が正解のため未使用、Provider が保持)
```

**Namespace 割り当て**:
- 公開型: `Hidano.RuntimeDisplaySelector` (`KlakSpoutSenderStore`, `SpoutSenderCreationException`)。
- 内部型: `Hidano.RuntimeDisplaySelector.Internal` (`SpoutSenderSlot`, `KlakSpoutSenderHost`)。Req 2 の KlakSpout 型漏出禁止を徹底するため、`Klak.Spout` 名前空間への `using` は `Internal/` 配下のファイルに限る。

**`SpoutSenderCreationException` の名前空間決定 (R-C 対応)**:
- 本 spec ではフラット配置 (`Hidano.RuntimeDisplaySelector.SpoutSenderCreationException`) を採用する。
- 根拠: Req 2 の公開 API 最小化方針、本 spec 時点で他の公開例外型が存在しない、`Exceptions` サブ名前空間は将来複数の例外が蓄積した段階で導入すれば足りる。

### Modified Files
- `RuntimeDisplaySelector/Packages/com.hidano.runtime-display-selector/CHANGELOG.md` — `0.1.0` エントリに Spout 送信機能の具象実装導入を追記 (`package-foundation` Req 9.5 のエントリに本 spec 成果物を並記する運用)。
- `RuntimeDisplaySelector/Packages/com.hidano.runtime-display-selector/README.md` — 受信側アプリの推奨構成 (Texture モード + URP Alpha Output) に関する補足を、`samples-and-docs` への参照とともに追記 (Req 8.3)。

> `package.json` の依存宣言 (`jp.keijiro.klak.spout >= 2.0.6`) は `package-foundation` Req 1.5 で既に定義済みのため、本 spec では変更しない (Req 10.1 / 10.3)。

## System Flows

### Camera / Texture モード生成フロー (Req 3 / Req 4 / D-9 / D-10 / D-12)

```mermaid
sequenceDiagram
    participant Caller as IDisplayAssigner 具象
    participant Store as KlakSpoutSenderStore
    participant Host as KlakSpoutSenderHost
    participant Resources as SpoutResourceProvider
    participant Slot as SpoutSenderSlot
    participant Proxy as BuiltinCameraCaptureProxy
    participant KSender as Klak.Spout.SpoutSender

    Caller->>Store: AssignCamera(displayIndex, camera, broadcastResolution?)
    Store->>Store: ValidateNotNull(camera)
    Store->>Store: Lookup slot by displayIndex
    alt Slot exists & host.IsAlive (D-10 / Amendment A2)
        Store->>Slot: ApplyCamera(camera, senderName, broadcastResolution)
        Note over Slot,KSender: in-place: GameObject + native SpoutSender 維持<br/>captureMethod / sourceCamera|sourceTexture / spoutName 書き換えのみ
    else Slot exists & host.IsAlive == false (recovery)
        Store->>Slot: Discard slot from dictionary
        Note over Store: Req 5.9 recovery: 新規生成へ
    end
    alt 新規生成 (slot 不在 or recovery)
        Store->>Host: CreateSenderHost(displayIndex)
        Host->>Host: new GameObject + DontDestroyOnLoad
        Host->>KSender: AddComponent<SpoutSender>()
        Host->>Resources: Get() (D-12 / Amendment A4)
        Resources->>Resources: Compose SpoutResources at runtime
        Resources->>Resources: Reflection drop Klak.Spout.Blitter._material static cache
        Resources-->>Host: SpoutResources instance
        Host->>KSender: SetResources(resources)
        Host-->>Store: GameObject + SpoutSender
        Store->>Store: senderName = namingPolicy.Resolve(displayIndex)
        alt SRP 有効 (GraphicsSettings.currentRenderPipeline != null)
            Store->>KSender: captureMethod = Camera
            Store->>KSender: sourceCamera = camera
        else Built-in 有効 (D-9 / Amendment A1)
            Store->>Proxy: Construct(camera, broadcastResolution ?? Camera.pixelWidth × pixelHeight)
            Proxy->>Proxy: 退避: original = camera.targetTexture
            Proxy->>Proxy: Allocate intermediate RT
            Proxy->>Proxy: camera.targetTexture = intermediate RT
            Store->>KSender: captureMethod = Texture
            Store->>KSender: sourceTexture = intermediate RT
        end
        Store->>KSender: spoutName = senderName
        alt Initialization fails
            KSender-->>Store: throws inner exception
            Store->>Proxy: Dispose (Built-in fallback の場合、targetTexture 復元)
            Store->>Host: DestroyHost
            Store-->>Caller: throw SpoutSenderCreationException(inner)
        else Success
            Store->>Slot: new SpoutSenderSlot(host, kSender, proxy?, mode=Camera|Texture)
            Store-->>Caller: return
        end
    end
```

**Key Decisions**:
- 既存スロットが alive なら **in-place 再構成** を優先する (D-10 / Amendment A2)。GameObject + native SpoutSender を破棄せずプロパティ書き換えのみで完了し、OBS 等受信側の Spout source ハンドル張り付きを回避する。fake-null 検出時のみ Req 5.9 recovery 経路で破棄 → 再生成する。
- 旧仕様 (Req 3.6 / 4.5 / 4.6 / 5.2 の素直な「旧解放 → 新生成」) は in-place 経路では発火せず、観測等価性 (Contains 真、`captureMethod` / 入力ソース / `spoutName` の切替後値、内部 GO 数) のみで Req 充足を担保する。
- **Built-in fallback 分岐** (D-9 / Amendment A1): `GraphicsSettings.currentRenderPipeline == null` のとき `BuiltinCameraCaptureProxy` を構築し、`camera.targetTexture` を内部 RT に張り替えて `CaptureMethod.Texture` で送出する。Proxy は SpoutSenderSlot に保有され、Slot `Release` / 異 Camera への再アサイン / Store `Dispose` 時に `Dispose` され、`camera.targetTexture` を退避値に復元する (Req 8.4 例外条項を満たす)。SRP 有効時は従来どおり `CaptureMethod.Camera` を直接利用する。
- **SpoutResources 注入** (D-12 / Amendment A4): `KlakSpoutSenderHost` ctor 内で `SpoutResourceProvider.Get()` を呼び、`SpoutSender.SetResources(...)` で注入する。`AddComponent<SpoutSender>` では `_resources` フィールドの .meta 経由 default reference が継承されないため、注入なしでは `Klak.Spout.Blitter.Blit` 経路で NRE を起こす。Provider は同時に `Klak.Spout.Blitter._material` static フィールドを reflection で破棄し、PlayMode 反復時の旧シェーダ残留を解消する。
- **取り込み RT 解像度** (D-13 / Amendment A5): `broadcastResolution` (各成分 `> 0` のとき有効) → なければ `Camera.pixelWidth × Camera.pixelHeight` の優先順で決定。
- 失敗時は内部生成した GameObject および Proxy を巻き戻して破棄してから例外をスロー (ゾンビ回避、D-2)。
- `Debug.LogError` は例外スロー直前に 1 回だけ実行する (Req 3.9 / Req 4.10)。二重ログ防止。
- Texture モードは Camera 入力 (Built-in fallback 含む) に共通する後段で、`captureMethod = Texture` / `sourceTexture = (利用者 RT or 取り込み RT)` を設定する。利用者が直接 RenderTexture を渡すケースでは Proxy は構築せず、`sourceTexture = renderTexture` のみを設定する。

### Built-in / SRP Render Pipeline 検知フロー (D-9 / Amendment A1)

```mermaid
flowchart LR
    Start[AssignCamera 呼び出し] --> Detect{GraphicsSettings.currentRenderPipeline != null?}
    Detect -- Yes (SRP) --> Direct[CaptureMethod.Camera 直接利用]
    Detect -- No (Built-in) --> Proxy[BuiltinCameraCaptureProxy 構築]
    Proxy --> Save[退避: original = camera.targetTexture]
    Save --> Alloc[内部取り込み RT を確保<br/>サイズ = broadcastResolution ?? camera.pixelWidth × pixelHeight]
    Alloc --> Redirect[camera.targetTexture = 取り込み RT]
    Redirect --> Texture[CaptureMethod.Texture<br/>sourceTexture = 取り込み RT]
    Direct --> Done[送出開始]
    Texture --> Done
    Done --> Release{Release / 異 Camera 再アサイン / Store Dispose?}
    Release -- Yes & Built-in fallback --> Restore[Proxy.Dispose<br/>camera.targetTexture = 退避値]
    Release -- Yes & SRP --> NoOp[副作用なし]
```

**Key Decisions**:
- 検知は **AssignCamera 呼び出し時の 1 回のみ** で、Render Pipeline の動的切替には対応しない (本 spec の責務外)。Render Pipeline をプロセスライフサイクル内で切り替えた場合の振る舞いは未定義とし、利用者は静的に決定された Render Pipeline で実行する想定 (Unity の通常運用と整合)。
- 取り込み RT のフォーマットは `RenderTextureFormat.ARGB32` (R8G8B8A8 UNorm 相当、Req 8.1 / 8.2 と整合)。
- KlakSpout 標準 `Hidden/Klak/Spout/Blit` は V-flip Blit のため、`camera.targetTexture` で書き込んだ Y-up 慣例 RT に対して正しく作用する (OBS 受信時に正立になる、HANDOVER で確認済み)。`NoFlipBlit.shader` は予備フォールバックとして同梱するが現状未使用。
- Proxy 復元は冪等とし、二重 Dispose されても `camera.targetTexture` の復元は 1 回のみ実施する。

### 手動削除 recovery フロー (Req 5.9 / R-A)

```mermaid
stateDiagram-v2
    [*] --> Assigned : Assign 成功
    Assigned --> Assigned : 再アサイン (同モード)
    Assigned --> Assigned : 再アサイン (モード切替、旧解放+新生成)
    Assigned --> Missing : ユーザーが内部管理 GO を手動削除
    Missing --> LogWarning : 次回 Assign 要求時に検出
    LogWarning --> Assigned : 新規 GO を再生成し整合性を回復
    Assigned --> Released : Release(displayIndex)
    Assigned --> Released : Dispose (全件解放)
    Released --> [*]
```

**Key Decisions**:
- 削除検出は次回 `Assign*` / `Release` 操作時の「エントリ存在 + GameObject 参照が null 相当 (Unity の fake-null)」チェックに限定する。フレーム単位の能動監視はパフォーマンス要件 (Req 9.3) に反するため導入しない。
- 削除検出時は `Debug.LogWarning` で「ユーザー操作により内部管理 GameObject が失われたため再生成する」旨を記録し、通常の Assign フローで新しい GameObject を生成する (Req 5.9 のベストエフォート recovery)。
- `Release` 呼び出し時に GameObject が既に削除されていた場合は no-op 相当 (内部辞書からエントリを除去するのみ) とし、例外は投げない (Req 5.4)。

### Editor Play Mode 終了 / Dispose フロー (Req 5.5 / Req 5.7 / Req 7.4)

```mermaid
stateDiagram-v2
    [*] --> Running
    Running --> Disposing : Dispose() 呼び出し
    Running --> Disposing : Play Mode 終了 (Facade 側が Dispose を駆動)
    Disposing --> ReleasingEach : 管理下スロットを列挙
    ReleasingEach --> ReleasingEach : 各スロットで SpoutSender + GO を Destroy
    ReleasingEach --> Disposed : 全件完了 (例外は個別捕捉+Debug.LogError)
    Disposed --> [*]
```

**Key Decisions**:
- 解放処理は「1 スロットの失敗が他スロットの解放を止めない」ベストエフォート方式 (Req 5.6)。try/catch を各スロット解放ごとに配置する。
- Play Mode 終了時の駆動責務は本 spec が持つ `Dispose` を `entry-point-facade` spec の Facade MonoBehaviour が `OnDestroy` / `OnApplicationQuit` で呼ぶ前提 (D-8 の延長)。`KlakSpoutSenderStore` 自体は Unity ライフサイクルフックを持たない (ピュア C# 原則)。

## Requirements Traceability

| Requirement | Summary | Components | Interfaces | Flows |
|-------------|---------|------------|------------|-------|
| 1.1 | `ISpoutSenderStore` 具象を Runtime に提供 | KlakSpoutSenderStore | ISpoutSenderStore | — |
| 1.2 | KlakSpout 2.0.6+ に依存 | SpoutSenderSlot | (external) | — |
| 1.3 | thin wrapper 原則 | KlakSpoutSenderStore, SpoutSenderSlot | — | — |
| 1.4 | 案 B (内製実装) を本 spec で提供しない | — (Non-Goal) | — | — |
| 1.5 | KlakSpout 依存解決失敗は UPM 層で扱う | — (`package-foundation`) | — | — |
| 2.1 | 公開 API に `Klak.Spout` 型を露出しない | KlakSpoutSenderStore, SpoutSenderCreationException | ISpoutSenderStore | — |
| 2.2 | KlakSpout 参照は private/internal に限定 | SpoutSenderSlot, KlakSpoutSenderHost (Internal) | — | — |
| 2.3 | KlakSpout 状態を本パッケージ型に写し替えて公開 | KlakSpoutSenderStore | ISpoutSenderStore | — |
| 2.4 | KlakSpout 型漏出は non-conforming | — (レビュー基準) | — | — |
| 2.5 | 契約は ISpoutSenderStore 範囲内 | KlakSpoutSenderStore | ISpoutSenderStore | — |
| 2.6 | SpoutSenderCreationException のみ許容追加 | SpoutSenderCreationException | — | — |
| 3.1 | Camera モード生成/更新 | KlakSpoutSenderStore | ISpoutSenderStore.AssignCamera 相当 | Camera/Texture 生成 |
| 3.2 | 1 GO = 1 SpoutSender を内部管理 GO に attach | KlakSpoutSenderHost, SpoutSenderSlot | — | Camera/Texture 生成 |
| 3.3 | 生成直後に DontDestroyOnLoad | KlakSpoutSenderHost | — | Camera/Texture 生成 |
| 3.4 | 毎フレーム送出状態を維持 | SpoutSenderSlot (委譲) | — | — |
| 3.5 | Camera が null なら ArgumentNullException | KlakSpoutSenderStore | ISpoutSenderStore | Camera/Texture 生成 |
| 3.6 | 再アサイン時は旧解放 → 新生成 | KlakSpoutSenderStore | — | Camera/Texture 生成 |
| 3.7 | ミラー送出許可 (論理番号ごとに独立 GO) | KlakSpoutSenderStore, KlakSpoutSenderHost | — | — |
| 3.8 | 生成失敗で SpoutSenderCreationException を throw | KlakSpoutSenderStore, SpoutSenderCreationException | — | Camera/Texture 生成 |
| 3.9 | 失敗時は Debug.LogError を追加 | KlakSpoutSenderStore | — | Camera/Texture 生成 |
| 4.1 | Texture モード生成/更新 | KlakSpoutSenderStore | ISpoutSenderStore.AssignTexture 相当 | Camera/Texture 生成 |
| 4.2 | Req 3.2 / 3.3 と同一の配置規則 | KlakSpoutSenderHost, SpoutSenderSlot | — | Camera/Texture 生成 |
| 4.3 | 毎フレーム送出状態を維持 | SpoutSenderSlot | — | — |
| 4.4 | RenderTexture が null なら ArgumentNullException | KlakSpoutSenderStore | — | Camera/Texture 生成 |
| 4.5 | 再アサインは旧解放 → 新生成 | KlakSpoutSenderStore | — | Camera/Texture 生成 |
| 4.6 | Camera↔Texture モード切替も旧解放 → 新生成 | KlakSpoutSenderStore | — | Camera/Texture 生成 |
| 4.7 | GameView モード非使用 | — (Non-Goal) | — | — |
| 4.8 | Texture のミラー送出許可 | KlakSpoutSenderStore | — | — |
| 4.9 | 生成失敗で SpoutSenderCreationException | KlakSpoutSenderStore, SpoutSenderCreationException | — | Camera/Texture 生成 |
| 4.10 | 失敗時は Debug.LogError | KlakSpoutSenderStore | — | Camera/Texture 生成 |
| 5.1 | 論理番号キーのレジストリ | KlakSpoutSenderStore (内部 Dictionary) | — | — |
| 5.2 | 再アサインで旧リソース解放 | KlakSpoutSenderStore, SpoutSenderSlot | — | Camera/Texture 生成 |
| 5.3 | Release で対応リソース解放 | KlakSpoutSenderStore, SpoutSenderSlot | ISpoutSenderStore.Release 相当 | Dispose |
| 5.4 | 未アサインキーの Release は no-op | KlakSpoutSenderStore | — | — |
| 5.5 | Dispose で全件解放 | KlakSpoutSenderStore | IDisposable | Dispose |
| 5.6 | 解放中例外はベストエフォート継続 | KlakSpoutSenderStore | — | Dispose |
| 5.7 | Hierarchy 残留なし | KlakSpoutSenderHost, SpoutSenderSlot | — | Dispose |
| 5.8 | 生成直後に DontDestroyOnLoad 移送 | KlakSpoutSenderHost | — | Camera/Texture 生成 |
| 5.9 | 手動削除 recovery | KlakSpoutSenderStore, SpoutSenderSlot | — | 手動削除 recovery |
| 6.1 | 命名は SenderNamingPolicy 経由 | KlakSpoutSenderStore | SenderNamingPolicy (依存) | Camera/Texture 生成 |
| 6.2 | 決定名を spoutName にそのまま反映 | KlakSpoutSenderStore | — | Camera/Texture 生成 |
| 6.3 | ポリシー上書きを以降の生成全てに適用 | KlakSpoutSenderStore | — | — |
| 6.4 | 決定論的 (同入力 → 同名) | SenderNamingPolicy (`package-foundation`) | — | — |
| 6.5 | Policy が null なら ArgumentNullException | KlakSpoutSenderStore | — | — |
| 6.6 | プリフィックス/テンプレート hard-code 禁止 | KlakSpoutSenderStore | — | — |
| 6.7 | 外部プロセス衝突検知なし | — (Non-Goal) | — | — |
| 7.1 | Editor/Standalone で同一動作 | KlakSpoutSenderStore | — | — |
| 7.2 | 公開 API に UNITY_EDITOR 分岐禁止 | KlakSpoutSenderStore | — | — |
| 7.3 | Play Mode 中の Game View 阻害禁止 | KlakSpoutSenderHost | — | — |
| 7.4 | Play Mode 終了時は Req 5.5 同等 | KlakSpoutSenderStore | IDisposable | Dispose |
| 7.5 | UnityEditor 名前空間参照禁止 | 全 Runtime 型 | — | — |
| 8.1 | R8G8B8A8 UNorm 固定の文書化 | KlakSpoutSenderStore (XML doc) | — | — |
| 8.2 | フォーマット差し替え禁止 | KlakSpoutSenderStore | — | — |
| 8.3 | Alpha Output 推奨構成の案内 | XML doc + README | — | — |
| 8.4 | 入力 Camera プロパティの副作用禁止 | KlakSpoutSenderStore | — | Camera/Texture 生成 |
| 8.5 | RenderTexture フォーマット変換は KlakSpout 任せ | KlakSpoutSenderStore | — | — |
| 9.1 | CPU 読み戻し禁止 | SpoutSenderSlot | — | — |
| 9.2 | 恒常処理は 1 GPU コピー相当 | SpoutSenderSlot | — | — |
| 9.3 | 送信ループでの GC 割り当て禁止 | KlakSpoutSenderStore (送信ループなし) | — | — |
| 9.4 | 台数増加に対して線形スケール | KlakSpoutSenderStore | — | — |
| 9.5 | D3D11/12 前提 | 全コンポーネント | — | — |
| 10.1 | `package.json` 依存は foundation 側で一元管理 | — (`package-foundation`) | — | — |
| 10.2 | Keijiro scoped registry 前提 | — (README 案内) | — | — |
| 10.3 | 追加外部依存なし | 本 spec 全体 | — | — |
| 10.4 | バージョン不適合は UPM 層で処理 | — | — | — |
| 10.5 | ライセンス互換 (MIT / Unlicense) を文書化 | XML doc + README | — | — |
| 11.1 | アサイン API を提供しない | — (Non-Goal) | — | — |
| 11.2 | ViewportRect ロジック不実装 | — (Non-Goal) | — | — |
| 11.3 | 受信手順不提供 | — (Non-Goal) | — | — |
| 11.4 | 代替伝送実装なし | — (Non-Goal) | — | — |
| 11.5 | 境界越境時は spec 境界を再整理 | プロセス規律 | — | — |
| 12.1 | Facade が Awake で自動 new | (`entry-point-facade` 連携前提) | — | — |
| 12.2 | 利用者が直接 new する必要がない | KlakSpoutSenderStore | — | — |
| 12.3 | public parameterless constructor を提供 | KlakSpoutSenderStore | — | — |
| 12.4 | SpoutSenderCreationException を Runtime 公開 | SpoutSenderCreationException | — | — |
| 12.5 | InnerException + Message(論理番号/センダー名) | SpoutSenderCreationException | — | Camera/Texture 生成 |
| 12.6 | Exception 公開メンバに KlakSpout 型を漏出させない | SpoutSenderCreationException | — | — |
| 12.7 | .NET 標準 Exception コンストラクタパターン | SpoutSenderCreationException | — | — |
| 13.1 | FR-ID トレーサビリティ明記 | 本ドキュメント | — | — |
| 13.2 | 他 spec 責務 FR-ID を主張しない | 本ドキュメント | — | — |
| 13.3 | foundation の XML doc を正として整合 | 本ドキュメント | — | — |
| 13.4 | 新規導入要件の根拠を記録 | 本ドキュメント + requirements.md | — | — |
| 13.5 | Requirement↔FR-ID マッピング維持 | requirements.md | — | — |
| Amendment A1 | Built-in pipeline での Camera 入力フォールバック (D-9) | KlakSpoutSenderStore, SpoutSenderSlot, BuiltinCameraCaptureProxy | UnityEngine.Rendering.GraphicsSettings | Built-in/SRP 検知 / Camera 生成 |
| Amendment A2 | Slot reuse による in-place 再構成 (D-10) | KlakSpoutSenderStore, SpoutSenderSlot | ISpoutSenderStore (観測等価) | Camera 生成 (alt 分岐) |
| Amendment A3 | `BroadcastResolution` 具象固有オーバーロード (D-11) | KlakSpoutSenderStore, (Facade 経由 cast 振り分け) | (具象固有 public) | Camera 生成 |
| Amendment A4 | SpoutResources 合成 + Blitter._material 破棄 (D-12) | KlakSpoutSenderHost, SpoutResourceProvider | Klak.Spout.SpoutResources / Klak.Spout.Blitter (reflection) | Camera 生成 (Host 構築段) |
| Amendment A5 | 取り込み RT 既定解像度 = `Camera.pixelWidth × pixelHeight` (D-13) | BuiltinCameraCaptureProxy | UnityEngine.Camera | Camera 生成 / Built-in fallback |

## Components and Interfaces

### Component Summary

| Component | Domain / Layer | Intent | Req Coverage | Key Dependencies (P0/P1) | Contracts |
|-----------|----------------|--------|--------------|--------------------------|-----------|
| KlakSpoutSenderStore | Runtime / Spout 管理 | `ISpoutSenderStore` 具象 + `BroadcastResolution` 具象固有オーバーロード (D-11 / Amendment A3) | 1, 2, 3, 4, 5, 6, 7, 9, 12 + Amendment A2/A3 | SenderNamingPolicy (P0), KlakSpoutSenderHost (P0), SpoutSenderSlot (P0) | Service, State |
| SpoutSenderSlot | Runtime / Internal | 1 論理番号分のライフサイクル単位 + in-place 再構成 (D-10) + Built-in fallback proxy 保有 (D-9) | 3, 4, 5, 9 + Amendment A1/A2 | Klak.Spout.SpoutSender (P0 external), KlakSpoutSenderHost (P0), BuiltinCameraCaptureProxy (P0 if Built-in) | State |
| KlakSpoutSenderHost | Runtime / Internal | 内部管理 GO の生成・DontDestroyOnLoad・手動削除検出 + `SetResources` 注入 (D-12) | 3.2, 3.3, 4.2, 5.7, 5.8, 5.9, 7.3 + Amendment A4 | UnityEngine.GameObject (P0), Klak.Spout.SpoutSender (P0 external), SpoutResourceProvider (P0) | Service |
| SpoutResourceProvider | Runtime / Internal (新規 D-12 / Amendment A4) | KlakSpout `SpoutResources` の runtime 合成 + `Klak.Spout.Blitter._material` static キャッシュ reflection 破棄 | Amendment A4 (Req 1.3 / 2.2 補強) | Klak.Spout.SpoutResources (P0 external、reflection 含む), Klak.Spout.Blitter (P0 external、reflection で `_material` private static field を参照) | Service |
| BuiltinCameraCaptureProxy | Runtime / Internal (新規 D-9 / Amendment A1) | Built-in pipeline で `camera.targetTexture` を内部 RT に張り替え、Texture モード送出を可能にするフォールバック | Amendment A1 (Req 3.1 / 4.1 / 8.4 / 9.1 / 9.2 補強) | UnityEngine.Camera (P0), UnityEngine.RenderTexture (P0), UnityEngine.Rendering.GraphicsSettings (P0、検知用) | State |
| SpoutSenderCreationException | Runtime / Public Exception | 生成失敗の narrow catch 可能化 | 3.8, 4.9, 12.4, 12.5, 12.6, 12.7 | System.Exception (P0) | Service (型のみ) |

### Spout 管理レイヤ

#### KlakSpoutSenderStore

| Field | Detail |
|-------|--------|
| Intent | `ISpoutSenderStore` の具象実装。論理ディスプレイ番号をキーに `SpoutSenderSlot` を管理し、Camera / Texture モードの生成・差し替え・解放を行う。 |
| Requirements | 1.1, 1.2, 1.3, 2.1, 2.2, 2.5, 3.1, 3.5, 3.6, 3.7, 3.8, 3.9, 4.1, 4.4, 4.5, 4.6, 4.8, 4.9, 4.10, 5.1–5.7, 5.9, 6.1, 6.2, 6.3, 6.5, 6.6, 7.1, 7.2, 7.4, 8.4, 9.3, 9.4, 12.2, 12.3 |
| Owner / Reviewers | (spec 承認時に割当) |

**Responsibilities & Constraints**
- 論理ディスプレイ番号 (`int`) を主キーとする `Dictionary<int, SpoutSenderSlot>` を `private readonly` フィールドで保持する (Req 5.1)。
- Assign 要求を受けた際、既存スロットがあれば旧リソースを完全解放してから新規生成 (Req 3.6 / 4.5 / 4.6 / 5.2)。
- 命名はコンストラクタで受け取った `SenderNamingPolicy` のみを用い、ラッパー内部にプリフィックス文字列等を保持しない (Req 6.6)。
- `public KlakSpoutSenderStore()` / `public KlakSpoutSenderStore(SenderNamingPolicy policy)` の 2 コンストラクタを公開。前者は `package-foundation` が定義する規定 `SenderNamingPolicy` (例: `SenderNamingPolicy.CreateDefault()` 相当) を利用 (Req 12.3)。後者は DI / テスト向け。
- `IDisposable` を実装。`Dispose()` は管理下全スロットを解放し、`Dictionary` をクリアする (Req 5.5)。`Dispose` 済みインスタンスへの後続操作は `ObjectDisposedException` を投げる。
- 公開 API のシグネチャは `ISpoutSenderStore` が宣言する型のみを用いる (Req 2.5)。`Klak.Spout.*` 型・`GameObject` 型などを public に露出しない。

**Dependencies**
- Inbound: `entry-point-facade` の Facade MonoBehaviour — `Awake()` での `new` 構築 (P0)。`display-assignment` の具象 — ISpoutSenderStore 経由で利用 (P0)。
- Outbound: `SpoutSenderSlot` (internal, P0), `KlakSpoutSenderHost` (internal, P0), `SenderNamingPolicy` (`package-foundation`, P0)。
- External: `jp.keijiro.klak.spout` 2.0.6+ (P0)。

**Contracts**: Service [x] / API [ ] / Event [ ] / Batch [ ] / State [x]

##### Service Interface

`KlakSpoutSenderStore` の public 面は `ISpoutSenderStore` 契約 (`package-foundation` Req 5 で `spec-design` に委ねられた具象シグネチャ、R-A) に準拠する。本 spec 時点で `ISpoutSenderStore` の確定シグネチャは未公開だが、Req 3 / 4 / 5 / 6 を満たすため以下のメソッド群が必要十分であると特定する。`package-foundation` spec の設計フェーズで最終的な命名・引数順を合わせること。

```csharp
namespace Hidano.RuntimeDisplaySelector
{
    public sealed class KlakSpoutSenderStore : ISpoutSenderStore, System.IDisposable
    {
        public KlakSpoutSenderStore();
        public KlakSpoutSenderStore(SenderNamingPolicy namingPolicy);

        // ISpoutSenderStore 契約 (Req 3 / 4 / 5 / 6 共通)
        // 実装フェーズで実シグネチャは「displayIndex, senderName, source」を取る形で確定済み
        // (senderName は Facade / DisplayAssigner が SenderNamingPolicy.Resolve で先行解決して渡す)。
        void AssignCamera(int displayIndex, string senderName, UnityEngine.Camera camera);
        void AssignRenderTexture(int displayIndex, string senderName, UnityEngine.RenderTexture renderTexture);
        void Release(int displayIndex);
        void ReleaseAll();
        bool Contains(int displayIndex);

        // === 具象固有オーバーロード (D-11 / Amendment A3) ===
        // ISpoutSenderStore 契約に存在しない、KlakSpout 具象専用の拡張ポイント。
        // Facade (`Hidano.RuntimeDisplaySelector.RuntimeDisplaySelector` MonoBehaviour) からのみ
        // `is KlakSpoutSenderStore` cast で振り分けて呼ばれる。
        // broadcastResolution が両成分 > 0 のときに限り Built-in fallback 取り込み RT
        // および mirror 中間 RT (display-assignment spec 側) の解像度上書きとして採用される。
        public void AssignCamera(int displayIndex, string senderName, UnityEngine.Camera camera, UnityEngine.Vector2Int? broadcastResolution);

        // 全解放 (Req 5.5 / 7.4)
        void System.IDisposable.Dispose();
    }
}
```

- **Preconditions**:
  - `AssignCamera`: `camera != null` (Req 3.5) / インスタンスは `Dispose` 未呼び出し。
  - `AssignTexture`: `renderTexture != null` (Req 4.4) / インスタンスは `Dispose` 未呼び出し。
  - コンストラクタ (`SenderNamingPolicy`): `namingPolicy != null` (Req 6.5)。
- **Postconditions**:
  - `AssignCamera/AssignTexture` 成功時: 論理番号 `displayIndex` に対応する内部管理 GameObject が `DontDestroyOnLoad` 下に存在し、`Klak.Spout.SpoutSender` が指定モードで初期化済み、`spoutName` がポリシー解決名と一致する。
  - `Release` 成功時: 指定 `displayIndex` のスロットは内部辞書から除去され、対応する GameObject が破棄されている。
  - `Dispose` 成功時: 全スロットが解放済みで、後続呼び出しは `ObjectDisposedException` を発生させる。
- **Invariants**:
  - 同一 `displayIndex` に同時に 2 つ以上の `SpoutSenderSlot` が存在しない (1 論理番号 = 1 スロット)。
  - 公開メソッドの引数・戻り値に `Klak.Spout.*` 型が現れない (Req 2.1)。
- **Error envelope**:
  - `ArgumentNullException` — 引数 null 違反 (Req 3.5 / 4.4 / 6.5)。
  - `SpoutSenderCreationException` — KlakSpout 生成・初期化失敗 (Req 3.8 / 4.9)。
  - `ObjectDisposedException` — `Dispose` 後の操作。
  - KlakSpout / Win32 例外は上記例外の `InnerException` に詰めて再スロー (Req 12.5)。

##### State Management
- **State model**: `Dictionary<int, SpoutSenderSlot>` + `bool _disposed` + `SenderNamingPolicy _namingPolicy`。
- **Persistence & consistency**: メモリ上のみ。`KlakSpoutSenderStore` インスタンス寿命 = 保持するスロット寿命 (Facade の生存期間と同じ)。
- **Concurrency strategy**: Unity メインスレッド前提 (MonoBehaviour / UnityEngine API と整合)。本 spec はマルチスレッド送信を想定しない (Req 9.4 の「相互に直列化するロックを追加しない」と整合、ただし元々並行呼び出しを受けない設計)。呼び出し側 (Facade / DisplayAssigner) もメインスレッドからのみ呼ぶ前提を XML doc に明記する。

**Implementation Notes**
- Integration: コンストラクタで `SenderNamingPolicy` を保持。`Assign*` 呼び出しのたびに `namingPolicy.Resolve(displayIndex)` を呼び、結果を `Klak.Spout.SpoutSender.spoutName` にそのまま設定する (Req 6.2、切り詰め・整形禁止)。
- Validation: 先頭で null チェック、次に `_disposed` チェック、次に既存スロット探索。存在すれば解放、その後 `KlakSpoutSenderHost.CreateHost(displayIndex)` を呼び出し、返った `SpoutSender` のプロパティを設定、最後に `Dictionary` に登録。KlakSpout 例外は try/catch で捕捉し、生成中の GameObject があれば `KlakSpoutSenderHost.DestroyHost` で巻き戻してから `SpoutSenderCreationException` をスロー。
- Risks:
  - KlakSpout 2.0.6 の `spoutName` 書き換えタイミングに関する副作用 (例: 初期化後の名前変更が反映されない場合) は実装時に検証し、必要なら `Start` 前に設定する順序を実装 (R-B)。
  - `_disposed` 後の Facade 再初期化ケースは本 spec では扱わない (Facade 側で新インスタンスを生成する設計を `entry-point-facade` spec に委ねる)。

#### SpoutSenderSlot (internal)

| Field | Detail |
|-------|--------|
| Intent | 1 論理ディスプレイ番号 = 1 GameObject + 1 SpoutSender のペアをカプセル化し、モード別初期化・解放を単一責務として実行する。 |
| Requirements | 3.1, 3.2, 3.4, 3.8, 4.1, 4.2, 4.3, 4.9, 5.2, 5.3, 5.6, 5.7, 9.1, 9.2 |

**Responsibilities & Constraints**
- 保持する参照: `KlakSpoutSenderHost` (GameObject ラッパー) と `Klak.Spout.SpoutSender`、現在のモード (`enum SpoutSenderMode { Camera, Texture }`)、直近に適用した `int displayIndex`、Built-in fallback 時は `BuiltinCameraCaptureProxy?` (D-9 / Amendment A1)。
- `ApplyCamera(Camera camera, string senderName, Vector2Int? broadcastResolution)` / `ApplyTexture(RenderTexture texture, string senderName)` を提供。`Klak.Spout.SpoutSender` の `captureMethod` / `sourceCamera` / `sourceTexture` / `spoutName` を直接設定する。**D-10 / Amendment A2**: 既存スロットへの再呼び出しでは GameObject + native SpoutSender を破棄せず、in-place でプロパティ書き換えのみで再構成する (Camera ↔ Texture / 同モード再アサイン共通)。
- **D-9 / Amendment A1 (Built-in fallback)**: `ApplyCamera` 開始時に `GraphicsSettings.currentRenderPipeline == null` を検知した場合、`BuiltinCameraCaptureProxy` を構築して `camera.targetTexture` を内部 RT に張り替え、`captureMethod = Texture` / `sourceTexture = 取り込み RT` を設定する。SRP 有効時は `captureMethod = Camera` / `sourceCamera = camera` を直接設定する。Proxy 所有権は Slot が持ち、Camera 入力が外れる遷移 (`ApplyTexture` 切替 / `Release`) で `Proxy.Dispose` を呼んで `camera.targetTexture` を退避値に復元する。
- `Release()` で `BuiltinCameraCaptureProxy?.Dispose` (`camera.targetTexture` 復元) を先行し、続けて `SpoutSender` コンポーネントおよび `GameObject` を `UnityEngine.Object.Destroy` する (Req 5.3 / 5.7)。
- CPU 読み戻しを追加で行わない (Req 9.1)。SRP 経路は KlakSpout 標準の GPU 送信経路をそのまま利用する (Req 9.2 の 1 GPU コピー相当)。Built-in fallback 経路は「Camera → 取り込み RT」(Camera の通常描画) + 「取り込み RT → Spout 共有テクスチャ」(KlakSpout 標準 V-flip Blit) の 2 段構成を許容する (Req 9.2 例外条項 / Amendment A1)。

**Dependencies**
- Inbound: `KlakSpoutSenderStore` (P0)。
- Outbound: `KlakSpoutSenderHost` (P0)。
- External: `Klak.Spout.SpoutSender`, `Klak.Spout.CaptureMethod` (P0、`Internal` 名前空間内に閉じる)。

**Contracts**: Service [ ] / API [ ] / Event [ ] / Batch [ ] / State [x]

##### State Management
- **State model**: `SpoutSenderMode mode`, `int displayIndex`, `KlakSpoutSenderHost host`, `Klak.Spout.SpoutSender sender`, `bool disposed`。
- **Consistency**: 生成 ↔ 解放はアトミックで、部分的に attach 済み / プロパティ未設定の中間状態を外部に露出しない (try/finally で生成失敗時は即破棄)。
- **Concurrency**: メインスレッド前提 (同上)。

**Implementation Notes**
- Integration: `SpoutSenderSlot` は `internal` とし、`KlakSpoutSenderStore` 以外からは生成・操作されない。
- Validation: `ApplyCamera/ApplyTexture` は呼び出し元 (`KlakSpoutSenderStore`) で既に null チェック済み前提。スロット自身では `host.SenderOrNull` が null の場合のみ `InvalidOperationException` を内部で生起し、`KlakSpoutSenderStore` が recovery 分岐で受ける。
- **In-place 再構成順序** (D-10 / Amendment A2): プロパティ書き換えは「`captureMethod` 切替 → 入力ソース反映 (`sourceCamera` / `sourceTexture`) → `spoutName` 反映」の固定順で行う。これは KlakSpout の `IssuePluginEvent` 経由で発生する render thread 側のフレーム遅延を跨いでも、受信側 (OBS 等) が古いソースで送出を継続しないようにするため (中間状態が露出しないことを観測等価性として担保する)。
- Risks: KlakSpout 側でモード切替時に内部リソースを開放しきれないバグがある場合、`Release` + 新スロット生成のフルサイクルで吸収する (Req 4.6 / D-10 / Amendment A2 の recovery 経路で同経路に分岐できる設計とする)。

#### KlakSpoutSenderHost (internal)

| Field | Detail |
|-------|--------|
| Intent | 内部管理 GameObject の生成・`DontDestroyOnLoad` 移送・破棄、および手動削除の検出を担うユーティリティ。`SpoutSenderSlot` から利用される。 |
| Requirements | 3.2, 3.3, 4.2, 5.7, 5.8, 5.9, 7.3 |

**Responsibilities & Constraints**
- `CreateHost(int displayIndex)` — 新しい `GameObject` を `new GameObject(name)` で生成 (name は `"RuntimeDisplaySelector.SpoutSender[{displayIndex}]"` 相当、Hierarchy 識別用の診断情報。Req 7.3 の Game View 阻害禁止に配慮し不可視化は行わない)、直後に `Object.DontDestroyOnLoad(go)` を呼ぶ (Req 5.8)。続けて `go.AddComponent<Klak.Spout.SpoutSender>()` を行い、返却する。
- `DestroyHost()` — `UnityEngine.Object.Destroy(go)` を呼ぶ。Editor での `DestroyImmediate` 分岐は導入しない (Req 7.2)。
- `IsAlive()` — 保持する `GameObject` 参照を Unity の fake-null 判定で確認し、ユーザー手動削除を検出する (Req 5.9 の検出手段、能動監視は行わない)。
- ログは `Debug.LogWarning` (手動削除 recovery) と `Debug.LogError` (解放時例外) のみ使用し、Editor 専用ログ分岐は導入しない (Req 7.2)。

**Dependencies**
- Inbound: `SpoutSenderSlot` (P0)。
- Outbound: `UnityEngine.GameObject`, `UnityEngine.Object.DontDestroyOnLoad`, `UnityEngine.Object.Destroy` (P0)。
- External: `Klak.Spout.SpoutSender` の `AddComponent<T>()` 経由アタッチ (P0)。

**Contracts**: Service [x] / API [ ] / Event [ ] / Batch [ ] / State [ ]

##### Service Interface

```csharp
namespace Hidano.RuntimeDisplaySelector.Internal
{
    internal sealed class KlakSpoutSenderHost
    {
        internal KlakSpoutSenderHost(int displayIndex);

        internal Klak.Spout.SpoutSender Sender { get; }
        internal bool IsAlive { get; }

        internal void DestroyHost();
    }
}
```

- **Preconditions**: コンストラクタ呼び出し時点で Unity メインスレッド。
- **Postconditions**: `Sender` は非 null、対応 GameObject は `DontDestroyOnLoad` 下、`SpoutSender` コンポーネントが attach 済み。プロパティ設定は呼び出し側の責務。
- **Invariants**: 1 インスタンスは 1 GameObject + 1 SpoutSender を保有。
- **Error envelope**: コンストラクタ内で `AddComponent` が失敗した場合、生成済み GameObject を即破棄してからコンストラクタ直下の例外を再スローする。

**Implementation Notes**
- Integration: `SpoutSenderSlot` から唯一利用される。`Internal` 名前空間に配置し、`Klak.Spout` への `using` をここに閉じ込める (Req 2.2)。
- **SpoutResources 注入** (D-12 / Amendment A4): `AddComponent<SpoutSender>()` 直後、`SpoutResourceProvider.Get()` を呼び戻り値の `Klak.Spout.SpoutResources` を `sender.SetResources(...)` に渡す。これは `AddComponent` 経路では `_resources` フィールドの .meta 経由 default reference が継承されないという KlakSpout 既知制約を吸収するためで、これを行わないと `Klak.Spout.Blitter.Blit` 経路で NRE が発生する。
- Validation: `AddComponent<SpoutSender>` の null 戻り値は Unity 仕様上あり得ない想定だが、防御的に null チェックし例外を起こす。
- Risks: Unity が将来 `DontDestroyOnLoad` を変更した場合、Runtime にも影響するため Unity 6.x LTS 範囲でのみ動作保証とする (Req 7.1 の Standalone Windows 前提)。

#### SpoutResourceProvider (internal、D-12 / Amendment A4)

| Field | Detail |
|-------|--------|
| Intent | KlakSpout `SpoutResources` の runtime 合成と `Klak.Spout.Blitter._material` static キャッシュの reflection 破棄を担う Internal ヘルパー。 |
| Requirements | Amendment A4 (Req 1.3 / 2.2 補強) |

**Responsibilities & Constraints**
- `Get()` で `Klak.Spout.SpoutResources` インスタンスを返す。インスタンスはプロセスライフサイクルでキャッシュ可能 (再生成は副作用がないため任意)。
- `Get()` 内で `Klak.Spout.Blitter` 型を reflection で取得し、`_material` private static フィールドを `null` に設定する。これは PlayMode 反復時に static フィールドが残留して旧シェーダ参照が居座り、`SetResources` 経由のシェーダ差し替えが効かなくなる KlakSpout 既知制約への対処である。
- 公開メンバには `Klak.Spout.*` 型を露出しない (Req 2.2)。`Get()` の戻り値は `Klak.Spout.SpoutResources` だが、本クラス自体が `internal` であるため抽象境界 (Req 2.1) は維持される。
- 反射失敗 (例: KlakSpout バージョン更新で `_material` が削除された場合) は `Debug.LogWarning` で通知し、本処理は no-op として続行する (fail-soft)。Provider 全体としてはセンダー生成を阻害しない。

**Dependencies**
- Inbound: `KlakSpoutSenderHost` (P0)。
- Outbound: なし。
- External: `Klak.Spout.SpoutResources` (P0)、`Klak.Spout.Blitter` (P0、reflection 経由で `_material` private static field を参照)。

**Contracts**: Service [x] / API [ ] / Event [ ] / Batch [ ] / State [ ]

**Implementation Notes**
- Integration: `KlakSpoutSenderHost` ctor の `AddComponent<SpoutSender>` 直後で 1 回呼ぶ。Slot 作成のたびに呼ばれてよい (キャッシュは Provider 内部で保持)。
- Risks: `Klak.Spout.Blitter._material` の private static フィールド名 / 可視性が KlakSpout のメジャー更新で変わると壊れる。Revalidation Triggers に追記済み。代替フォールバック (`NoFlipBlit.shader`) を Provider が保持し、再生成された `SpoutResources` で利用するシェーダを Provider が選択できる構造を維持する (現状は KlakSpout 標準 V-flip シェーダが正解のため未使用)。

#### BuiltinCameraCaptureProxy (internal、D-9 / Amendment A1)

| Field | Detail |
|-------|--------|
| Intent | Built-in Render Pipeline 環境下で Camera 入力を Spout 送出可能な Texture モードに橋渡しするフォールバック。`camera.targetTexture` を内部 RT に張り替え、`Dispose` 時に退避値へ復元する。 |
| Requirements | Amendment A1 (Req 3.1 / 4.1 / 8.4 / 9.1 / 9.2 補強) |

**Responsibilities & Constraints**
- 構築時引数: `Camera camera`, `Vector2Int resolution` (= `BroadcastResolution` ?? `camera.pixelWidth × pixelHeight` で呼び出し側決定済み)。
- 構築時動作: (a) 退避: `_originalTargetTexture = camera.targetTexture`, (b) 内部 RT を `RenderTextureFormat.ARGB32` で確保, (c) `camera.targetTexture = 内部 RT`。
- 公開プロパティ: `RenderTexture Texture { get; }` (内部 RT を Slot から `sender.sourceTexture` に渡すため)。
- `Dispose()`: `camera.targetTexture = _originalTargetTexture` で復元 (Camera が fake-null になっていた場合は復元をスキップ、Unity の `==` 演算子で判定)。続けて内部 RT を `Object.Destroy` する。冪等 (二重 Dispose で `targetTexture` 復元は 1 回のみ)。
- 解像度の更新には対応しない (`broadcastResolution` 変更は Slot 側で `Proxy.Dispose` + 再構築で吸収する)。
- 公開メンバは `RenderTexture` のみ。Klak.Spout 型を一切露出しない。

**Dependencies**
- Inbound: `SpoutSenderSlot` (P0)。
- Outbound: `UnityEngine.Camera` (P0)、`UnityEngine.RenderTexture` (P0)。
- External: なし。

**Contracts**: Service [ ] / API [ ] / Event [ ] / Batch [ ] / State [x]

**Implementation Notes**
- Integration: `SpoutSenderSlot.ApplyCamera` で `GraphicsSettings.currentRenderPipeline == null` を検知した場合のみ構築。SRP 経路では構築されない。
- 復元失敗の扱い: Camera が `Dispose` 時点で fake-null (= ユーザーが GameObject ごと破棄済み) の場合、`targetTexture` の復元はスキップし、内部 RT のみ破棄する。この経路では `Debug.LogWarning` で警告を出すか黙って no-op するかは実装判断とする (Hierarchy 残留は発生しないため Req 5.7 とは整合)。
- Risks: Unity が `Camera.targetTexture` の動的書き換え意味論を将来変更した場合に影響する。Revalidation Triggers に追記済み。

### 公開例外型

#### SpoutSenderCreationException

| Field | Detail |
|-------|--------|
| Intent | Spout センダー生成・初期化失敗を narrow catch 可能にする Runtime 公開例外。KlakSpout / Win32 の原因は `InnerException` に格納する。 |
| Requirements | 3.8, 3.9, 4.9, 4.10, 12.4, 12.5, 12.6, 12.7 |

**Responsibilities & Constraints**
- `Hidano.RuntimeDisplaySelector` 名前空間直下に配置する (R-C 結論)。
- `.NET` 例外型の標準実装 (`Exception`, `Exception(string)`, `Exception(string, Exception)`, シリアル化対応コンストラクタ) を提供 (Req 12.7)。
- `Message` は「論理ディスプレイ番号 + センダー名 + 簡潔な原因サマリ」の人間可読テキスト (Req 12.5)。書式例: `"Failed to create Spout sender for display index 1 (sender name: 'RuntimeDisplaySelector_Display_1'): <inner exception summary>."` (フォーマット文字列は XML doc で契約として固定化はしない、Message は観測しやすさ優先)。
- 追加の public メンバ (プロパティ・フィールド) には `Klak.Spout.*` 型を露出しない (Req 12.6)。論理番号とセンダー名は `string Message` 内にのみ含める (独立した `DisplayIndex` プロパティは本 spec では追加しない — 必要が生じた段階で API 拡張として扱う)。

**Dependencies**
- Inbound: `KlakSpoutSenderStore` — 生成失敗時にスロー (P0)。
- Outbound: `System.Exception` (P0)。
- External: なし。

**Contracts**: Service [ ] / API [ ] / Event [ ] / Batch [ ] / State [ ]

```csharp
namespace Hidano.RuntimeDisplaySelector
{
    [System.Serializable]
    public sealed class SpoutSenderCreationException : System.Exception
    {
        public SpoutSenderCreationException();
        public SpoutSenderCreationException(string message);
        public SpoutSenderCreationException(string message, System.Exception innerException);
        // ISerializable constructor for runtime/platform completeness
        // (omit if Unity serialization pipeline disallows it; verify in implementation phase)
    }
}
```

**Implementation Notes**
- Integration: `KlakSpoutSenderStore.AssignCamera/AssignTexture` 内で try/catch により KlakSpout 由来例外を補足し、本例外型でラップして再スロー (Req 3.8 / 4.9)。
- Validation: テストでは `Assert.Throws<SpoutSenderCreationException>` で narrow catch が機能することを検証 (Testing Strategy 参照)。
- Risks: `.NET Standard 2.1` 環境でのシリアライズサポートは限定的。`ISerializable` コンストラクタを実装するか否かは実装時に最終判断する。

## Data Models

### Domain Model

本 spec は永続データを持たない。メモリ上の状態は以下のとおり。

- **KlakSpoutSenderStore (aggregate root)**
  - フィールド: `IDictionary<int, SpoutSenderSlot>`, `SenderNamingPolicy`, `bool disposed`。
  - 不変条件: 同一 `displayIndex` に対して Dictionary 内のスロットは常に 0 または 1 個。
- **SpoutSenderSlot (entity)**
  - フィールド: `int displayIndex`, `SpoutSenderMode mode`, `KlakSpoutSenderHost host`, `Klak.Spout.SpoutSender sender`, `BuiltinCameraCaptureProxy? builtinProxy` (Built-in fallback 経路でのみ非 null、D-9 / Amendment A1)。
  - 不変条件:
    - SRP 経路: `mode == Camera` のとき `sender.sourceCamera != null` かつ `builtinProxy == null`、`mode == Texture` のとき `sender.sourceTexture != null` かつ `builtinProxy == null`。
    - Built-in fallback 経路: `builtinProxy != null` のとき `mode == Texture` かつ `sender.sourceTexture == builtinProxy.Texture` (= 内部取り込み RT)。
- **KlakSpoutSenderHost (value-like wrapper)**
  - フィールド: `GameObject gameObject`, `Klak.Spout.SpoutSender sender`。
  - 不変条件: 生成直後は `DontDestroyOnLoad` 下、Hierarchy 上に親を持たないルート GameObject として配置。`SpoutResources` が `sender.SetResources(...)` で注入済み (D-12 / Amendment A4)。
- **BuiltinCameraCaptureProxy (value-like wrapper、D-9 / Amendment A1)**
  - フィールド: `Camera camera`, `RenderTexture intermediateRt`, `RenderTexture? originalTargetTexture` (退避値、ミラー化前の `camera.targetTexture`), `bool disposed`。
  - 不変条件: 構築直後 `camera.targetTexture == intermediateRt`、`Dispose` 後は (Camera が alive な限り) `camera.targetTexture == originalTargetTexture`。`disposed == true` のとき以降の `Dispose` は no-op。

### Logical Data Model

本 spec は外部ストレージを使用しない (Req 9.3 に基づき送信ループでアロケーションも発生させない)。`Dictionary<int, SpoutSenderSlot>` はプロセス寿命内のみ有効。永続化は `assignment-persistence` spec の責務。

### Data Contracts & Integration

- `SenderNamingPolicy.Resolve(int displayIndex) -> string` の戻り値を `Klak.Spout.SpoutSender.spoutName` にそのまま設定する (Req 6.2、切り詰め・整形禁止)。
- `Klak.Spout.SpoutSender.captureMethod` は本 spec では `CaptureMethod.Camera` もしくは `CaptureMethod.Texture` のみを設定し、`CaptureMethod.GameView` を設定しない (Req 4.7)。
- `Klak.Spout.SpoutSender.keepAlpha` は本 spec で明示的に設定しない (KlakSpout 既定値に委譲)。アルファ透過が必要な場合は Texture モード + URP Alpha Output を README で案内する (Req 8.3)。将来 `keepAlpha` の制御が必要となった場合は `ISpoutSenderStore` 契約拡張として `package-foundation` 側で対応する。
- Req 8.4 に従い、入力 `Camera` の `allowHDR` / `targetTexture` / `cameraType` / `rect` などのプロパティを本ラッパー層で書き換えない。`Klak.Spout.SpoutSender` の振る舞いがこれらを書き換えないことを実装時に確認する (R-B)。書き換える仕様であった場合は副作用の内容を XML doc に明記する。

## Error Handling

### Error Strategy

| エラー種別 | 発生条件 | 応答 | 観測 |
|-----------|---------|------|------|
| 引数 null | Camera / RenderTexture / SenderNamingPolicy が null | `ArgumentNullException` を即時スロー (Req 3.5 / 4.4 / 6.5) | 例外で可視化。ログは出さない。 |
| Dispose 後の操作 | `Dispose` 済みインスタンスへの呼び出し | `ObjectDisposedException` を即時スロー | 例外で可視化。 |
| Spout 生成失敗 | `AddComponent<SpoutSender>` 直後の初期化失敗、KlakSpout 内部例外、Win32 共有ハンドル取得失敗 | 巻き戻し破棄後 `SpoutSenderCreationException` をスロー (Req 3.8 / 4.9) | `Debug.LogError` で論理番号・センダー名・内部例外要約を記録 (Req 3.9 / 4.10)、例外伝播 (fail-fast、D-2)。 |
| 手動削除検出 | 次回 `Assign*` 時に `host.IsAlive == false` | 既存エントリを Dictionary から除去し、通常フローで新規生成 (Req 5.9) | `Debug.LogWarning` で警告 (例: `"Internal GameObject for display {n} was destroyed externally; recreating."`)。 |
| 解放時例外 | `Dispose` / `Release` 中に KlakSpout 側が例外 | 当該スロットの例外を捕捉してログのみ記録し、他スロットの解放は継続 (Req 5.6) | `Debug.LogError` で原因記録。例外は外部に伝播させない。 |

### Error Categories and Responses

- **User Errors**: 引数 null、Dispose 後操作 — API 利用者のバグ。`ArgumentNullException` / `ObjectDisposedException` を narrow catch できる形で即時スロー。
- **System Errors**: KlakSpout / ネイティブ層の Spout 生成失敗 — `SpoutSenderCreationException` でラップし `InnerException` に原因を保持 (Req 12.5)。Recovery は呼び出し側の判断 (D-2)。
- **Business Logic Errors**: 手動削除による内部管理 GameObject 喪失 — ベストエフォート recovery で再生成 (Req 5.9)、`Debug.LogWarning` で運用者に通知。

### Monitoring

- すべてのエラーは `UnityEngine.Debug` (LogError / LogWarning) で出力する。外部観測システム (Sentry 等) への送信は本 spec の範囲外。
- ログ書式に論理ディスプレイ番号とセンダー名を含めることで、複数センダー運用時の問題切り分けを容易にする (Req 3.9 / 4.10)。
- Editor 専用診断 (GameObject を EditorOnly にする等) は導入しない (Req 7.2)。

## Testing Strategy

### Unit Tests (EditMode)

1. **KlakSpoutSenderStore の null 引数検証** — `AssignCamera(0, null)` / `AssignTexture(0, null)` / `new KlakSpoutSenderStore((SenderNamingPolicy)null)` がそれぞれ `ArgumentNullException` をスローすることを確認 (Req 3.5 / 4.4 / 6.5)。
2. **Naming Policy 反映の決定性** — モック `SenderNamingPolicy` を注入し、`AssignCamera(3, camera)` 後に spy で `policy.Resolve(3)` が 1 回呼ばれ、結果が `SpoutSender.spoutName` に反映されることを検証 (Req 6.1 / 6.2 / 6.4)。
3. **Dispose 後の操作が例外** — `Dispose()` 呼び出し後、`AssignCamera` / `AssignTexture` / `Release` がいずれも `ObjectDisposedException` をスローする (Req 5.5 関連の状態遷移保証)。
4. **SpoutSenderCreationException のコンストラクタ/シリアライズ** — 標準 Exception コンストラクタパターンが機能し、`InnerException` が `Message` と独立して伝播することを検証 (Req 12.5 / 12.7)。
5. **Release の no-op 挙動** — 未アサイン論理番号に対する `Release(99)` が例外を起こさず正常終了 (Req 5.4)。

### Integration Tests (PlayMode)

1. **Camera モード生成と DontDestroyOnLoad 配置** — テストシーンで `AssignCamera(0, testCamera)` を呼び、生成された内部管理 GameObject が `DontDestroyOnLoad` シーンに所属し、`Klak.Spout.SpoutSender` が attach されていることを確認 (Req 3.1 / 3.2 / 3.3 / 5.8)。SRP / Built-in の両環境を `GraphicsSettings.currentRenderPipeline != null` の分岐で判定し、SRP 経路では `captureMethod == Camera` / `sourceCamera == camera`、Built-in 経路では `captureMethod == Texture` / `sourceTexture is RenderTexture` を期待する (Amendment A1)。
2. **Camera → Texture モード切替 (in-place 再構成、D-10 / Amendment A2)** — 同一 `displayIndex` に `AssignCamera` → `AssignRenderTexture` を続けて呼び、内部管理 GameObject が **同一インスタンスで維持** され (旧 GO 破棄なし)、モードが `CaptureMethod.Texture` に切替わり、`Contains(displayIndex)` が真であることを確認。`AssertExactlyOneInternalGameObject` で内部 GO 個数 1 を確認 (観測等価性、Req 4.6 / 5.2 / Amendment A2)。
3. **ミラー送出** — 1 つの `Camera` を `displayIndex = 0` と `displayIndex = 1` の双方に割当て、内部管理 GameObject が独立に 2 個存在し、`SenderNamingPolicy` により異なる `spoutName` が設定されていることを確認 (Req 3.7)。
4. **手動削除 recovery** — `AssignCamera` で生成した GameObject を `UnityEngine.Object.Destroy` でテスト側から手動破棄し、再度 `AssignCamera` を呼ぶと警告ログ 1 回 + 新 GameObject 生成を検証 (Req 5.9 / Amendment A2 の recovery 経路、`host.IsAlive == false` 検出ぶん)。
5. **Dispose 時の全件解放と残留なし** — 複数スロット作成後 `Dispose()` を呼ぶと、Hierarchy 上のすべての `RuntimeDisplaySelector.SpoutSender[*]` GameObject が消滅することを確認 (Req 5.5 / 5.7)。Built-in fallback 経路ではさらに `camera.targetTexture` が退避値に復元されていることを確認 (Amendment A1)。
6. **`BroadcastResolution` 上書き (D-11 / Amendment A3)** — 具象 cast 経由 `KlakSpoutSenderStore.AssignCamera(displayIndex, name, camera, new Vector2Int(800, 600))` で、Built-in fallback 経路時に内部取り込み RT の `width / height` が `800 / 600` になることを確認。両成分 `> 0` 以外 (例: `Vector2Int.zero`) は既定値 (`Camera.pixelWidth × pixelHeight`) にフォールバックすることも別ケースで確認。

### Performance / Load

1. **恒常送信時の CPU ほぼゼロ** — PlayMode テストで 4 スロット同時送信中、`Profiler.GetTotalAllocatedMemoryLong` の差分が送信ループで増加しないことを複数フレーム確認 (Req 9.3)。
2. **送信台数スケール** — 1 / 2 / 4 スロット構成で、フレーム時間の増分が概ね線形であることを目視または `Time.deltaTime` サンプリングで確認 (Req 9.4)。詳細な数値基準は `samples-and-docs` spec のパフォーマンス計測に委ねる。
3. **アサイン切替が 1 フレーム程度** — 親要求定義書 6.2 に準拠し、`AssignCamera` 1 回の所要時間が 1 フレーム以内 (目安 16.7ms) であることをベンチマーク。閾値超過時は警告のみ (実装基盤の個体差を許容)。

### Editor / Standalone Parity (手動検証)

Req 7.3 の Editor Play Mode における Game View 阻害禁止、および Req 7.1 の Standalone 同一挙動は自動テスト化が困難なため、`samples-and-docs` spec で提供されるサンプルシーンを用いた手動検証チェックリストを運用する (R-E)。本 spec では PlayMode テストで「Play Mode 終了時に Hierarchy に残留がない」ことを自動検証する (Req 7.4)。

## Performance & Scalability

- **Target metrics**: 1 センダーあたり GPU テクスチャコピー 1 回分、CPU 負荷ほぼゼロ (親要求定義書 6.2)。Built-in fallback 経路ではこれが「Camera → 取り込み RT」+「取り込み RT → Spout 共有テクスチャ」の 2 段に増える (Amendment A1、Req 9.2 例外条項)。
- **Scaling**: 論理ディスプレイ番号ごとに独立した `SpoutSenderSlot` が並列に動作するため、GPU / ネイティブ層のリソースが許す限り台数に対して線形スケール。本ラッパー層にロック / 排他制御を追加しない (Req 9.4)。
- **Optimization trade-offs**:
  - フレームごとに辞書探索が発生するが、`Dictionary<int, T>` は平均 O(1) で Req 9.3 の GC アロケーション禁止と両立する (辞書は事前に確保、`foreach` ループはアロケートしない)。
  - 内部管理 GameObject 名に論理番号を含めるため、生成時に 1 度だけ `string.Concat` / 数値変換のアロケーションが発生するが、送信ループ外であり許容される (Req 9.3)。
  - KlakSpout 側の GPU テクスチャコピーは KlakSpout の実装に完全委譲する (Req 9.1 / 9.2 / 8.2)。
  - **Built-in fallback** (D-9 / Amendment A1): 取り込み RT への描画は Camera の通常レンダリングパスをそのまま流用 (= Camera が `targetTexture` に書き込む 1 回分の GPU コスト)、加えて KlakSpout 標準 V-flip Blit の 1 段が乗る。SRP 経路よりも 1 段多い分のスループット低下を許容する代わりに、Built-in 環境でも本パッケージが動作する (URP 強制を避ける) トレードオフを採る。
  - **Slot reuse** (D-10 / Amendment A2): 再アサイン時の GameObject + native SpoutSender の destroy/recreate オーバーヘッド (`IssuePluginEvent` 経由のフレーム遅延を含む) を回避し、再アサイン応答を 1 フレーム以内に収める。代償として in-place プロパティ書き換えの順序保証が必要 (`captureMethod` → 入力ソース → `spoutName` の固定順、Implementation Notes 参照)。

## Security Considerations

本 spec は認証 / 機密データ / 外部ネットワーク通信を扱わないため、セキュリティ固有の決定事項は存在しない。ただし以下 2 点を記録する。

- Spout は同一 PC 上の別プロセスとの GPU テクスチャ共有であり、ネットワーク越しの機密伝送ではない。受信側プロセスが Spout センダー名を知れば送信内容を受信可能となる (OS ユーザーセッション内で共有)。運用上の秘匿性が必要な場合は Windows ユーザーセッションの分離で対処する (本 spec の範囲外)。
- KlakSpout は Unlicense、本パッケージは MIT (`package-foundation` D-8) であり、両者の併用に法的問題はない (Req 10.5)。

## Supporting References

- `package-foundation/requirements.md` Req 5 (`ISpoutSenderStore` 契約)、Req 8 (`SenderNamingPolicy`)、Req 10 (ピュア C# 原則)、D-8 (MIT ライセンス決定)。
- `Docs/runtime-display-selector-requirements.md` FR-04 / FR-14 / FR-15 / FR-16 / 6.1 / 6.2 / 6.3 / 6.5。
- `keijiro/KlakSpout` GitHub リポジトリ (`Klak.Spout.SpoutSender`, `Klak.Spout.CaptureMethod`) — API シグネチャは実装フェーズで最新ソースを再確認する (R-B)。
