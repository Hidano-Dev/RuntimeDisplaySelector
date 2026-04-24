# Design Document — display-assignment

## Overview

**Purpose**: 本 spec は `package-foundation` が定義した `IDisplayAssigner` 抽象の具象実装 `DisplayAssigner` を提供し、`Camera` / `RenderTexture` を論理ディスプレイ番号へアサインする API を確立する。`IDisplayInfoProvider` に依存して論理番号の有効性を検証し、`ISpoutSenderStore` に送出を委譲することで、コアロジック層 (ピュア C#) としての責務境界を厳守する。

**Users**: `entry-point-facade` の Facade MonoBehaviour、`assignment-persistence` の保存 / 復元層、およびサンプルコード (`samples-and-docs`) が、論理ディスプレイ番号ベースの統一 API を通じて本実装を利用する。最終的にライブイベント / 映像制作現場の運用者が複数ディスプレイへ Camera / RenderTexture を割り当てられる状態を実現する。

**Impact**: 本 spec の完了により、`package-foundation` が提供した抽象のうち「アサイン操作」層が埋まり、後続 spec (`assignment-persistence`, `entry-point-facade`) が依存可能な状態となる。`CameraPath` エッジケース規則 (DontDestroyOnLoad / 加算シーン / 兄弟重複) が本 spec で pin され、永続化値と実行時状態の再現性が確立される。

### Goals

- `IDisplayAssigner` 契約を満たす `DisplayAssigner` 具象を Runtime アセンブリに提供する (1.1〜1.7)。
- Camera アサイン時に中間 `RenderTexture` を介した送出経路 (D-11) を提供し、Camera 1 回描画で複数論理番号へミラー送出できる構造を実現する (7.1〜7.7)。
- ViewportRect の上書き / 再設定 / 未指定時の既存値維持を明示的に扱う (4.1〜4.7)。
- `IDisposable` 終端で中間 RT / 内部アサインスロット / `ISpoutSenderStore` の解放を連動させる (11.5, R-D)。
- 固有例外型 `InvalidDisplayIndexException` / `DestroyedUnityObjectException` を公開し、narrow catch を可能にする (10.1〜10.4)。
- CameraPath の 3 規則 (DDoL プレフィックス / 加算シーン名 / 兄弟インデックス) を決定的な順序で適用する (9.1〜9.8)。

### Non-Goals

- JSON 永続化および `IAssignmentStore` 具象の提供 (`assignment-persistence` の責務)。
- Prefab / MonoBehaviour Facade / Inspector UI / static アクセサの提供 (`entry-point-facade` の責務)。
- Win32 API によるディスプレイ列挙の具象実装 (`display-info-provider` の責務)。
- KlakSpout の直接呼び出しおよびセンダーライフサイクル内部実装 (`spout-sender-integration` の責務)。
- Unity Display.displays の直接参照および物理ディスプレイ制御。

## Boundary Commitments

### This Spec Owns

- `IDisplayAssigner` の具象クラス `DisplayAssigner` (Runtime アセンブリ、`Hidano.RuntimeDisplaySelector` 名前空間)。
- 公開例外型 `InvalidDisplayIndexException` / `DestroyedUnityObjectException` の Runtime 配置。
- 論理ディスプレイ番号ごとに独立した内部アサインスロット (`AssignmentSlot`) の保持 / 遷移 / クエリ API。
- CameraPath 生成ロジック (`CameraPathResolver`) の Internal 実装と XML ドキュメント契約。
- ミラー送出検知と中間 RenderTexture (`MirrorIntermediateTexture`) の確保 / Camera.targetTexture の swap / Dispose 連動。
- ViewportRect の範囲検証 (0〜1 正規化座標) および `Camera.rect` への反映。
- 読み取り専用クエリ API の戻り値として `AssignmentRecord` を返却する不変スナップショット生成。

### Out of Boundary

- Spout センダーの生成 / 命名 / 解放 (`ISpoutSenderStore` に委譲)。
- ディスプレイ列挙そのものおよびホットプラグ検知 (`IDisplayInfoProvider` に委譲)。
- JSON 永続化 (`assignment-persistence`)。
- Facade MonoBehaviour / Prefab 配置 (`entry-point-facade`)。
- `Camera.rect` 以外の Camera プロパティ変更 (例: `cameraType`, `allowHDR`)。ただし Camera モードミラー送出時のみ `targetTexture` を本 spec が swap する (後述 4.3)。

### Allowed Dependencies

- `package-foundation`: `IDisplayAssigner`, `IDisplayInfoProvider`, `ISpoutSenderStore`, `AssignmentRecord`, `DisplayInfo`, `SenderNamingPolicy` の公開抽象 / 値型に限定。
- `display-info-provider`: `IDisplayInfoProvider` 具象 (DI 注入、コンストラクタ経由)。
- `spout-sender-integration`: `ISpoutSenderStore` 具象 (DI 注入、コンストラクタ経由) および `SpoutSenderCreationException`。
- `UnityEngine`: `Camera`, `RenderTexture`, `Rect`, `GameObject`, `Transform`, `SceneManagement.Scene`, `Debug` のみ。`UnityEditor` 参照は禁止。

### Revalidation Triggers

- `IDisplayAssigner` 抽象シグネチャの変更 (`package-foundation` Req 6)。
- `AssignmentRecord` のフィールド構成 / 不変性契約の変更。
- `ISpoutSenderStore` の Camera / RenderTexture 入力 API シグネチャの変更。
- `IDisplayInfoProvider.GetDisplays()` 等の列挙 API 契約の変更。
- `SpoutSenderCreationException` の移動 / 派生関係の変更。
- 中間 RT フォーマット方針 (R8G8B8A8 UNorm + alpha) の変更 (後述 Data Models と整合)。

## Architecture

### Architecture Pattern & Boundary Map

本 spec は Unity URP の上に構築される「コアロジック層」である。ピュア C# の `DisplayAssigner` が、注入された 2 つの抽象 (`IDisplayInfoProvider`, `ISpoutSenderStore`) と最小限の `UnityEngine.*` 参照型のみを用いて動作する。

```mermaid
graph TB
    subgraph upstream[利用側]
        Facade[EntryPointFacade MonoBehaviour]
        Persistence[AssignmentStore]
        Sample[Sample Scripts]
    end

    subgraph core[display-assignment コアロジック]
        DisplayAssigner[DisplayAssigner]
        SlotTable[AssignmentSlotTable]
        PathResolver[CameraPathResolver]
        MirrorManager[MirrorIntermediateManager]
    end

    subgraph deps[注入された抽象]
        InfoProvider[IDisplayInfoProvider]
        SenderStore[ISpoutSenderStore]
    end

    subgraph unity[UnityEngine]
        CameraApi[Camera rect targetTexture]
        RTApi[RenderTexture]
    end

    Facade --> DisplayAssigner
    Persistence --> DisplayAssigner
    Sample --> DisplayAssigner

    DisplayAssigner --> SlotTable
    DisplayAssigner --> PathResolver
    DisplayAssigner --> MirrorManager

    DisplayAssigner --> InfoProvider
    DisplayAssigner --> SenderStore
    MirrorManager --> SenderStore

    DisplayAssigner --> CameraApi
    MirrorManager --> CameraApi
    MirrorManager --> RTApi
```

**Architecture Integration**:

- Selected pattern: Facade + Strategy (DI)。`DisplayAssigner` は薄い Facade として公開 API を束ね、内部責務を 3 つのヘルパー (`AssignmentSlotTable`, `CameraPathResolver`, `MirrorIntermediateManager`) に分解する。下位抽象 (`IDisplayInfoProvider`, `ISpoutSenderStore`) は Strategy としてコンストラクタ注入される。
- Domain boundaries: アサイン状態管理 (SlotTable) / 識別子生成 (PathResolver) / ミラー送出最適化 (MirrorManager) を分離することで、各責務が単独でユニットテスト可能になる。
- Existing patterns preserved: `package-foundation` の「抽象 → 具象は後続 spec で注入」原則、`spout-sender-integration` の fail-fast 例外方針、`display-info-provider` の「呼び出し毎に再列挙」方針を尊重する。
- New components rationale: `MirrorIntermediateManager` は D-11 (中間 RT 方式) を実装レベルで pin するために新設する。他の 2 つは `DisplayAssigner` のコンストラクタ肥大化を防ぎ責務分離を明示する目的。
- Steering compliance: steering 未整備のため、親要求定義書の 4.2 (シングルトン非採用 / DI 原則), 4.4 (コアロジック = ピュア C#), 6.3 (保守性 = 抽象経由の差し替え可能性) を直接の拠り所とする。

### Technology Stack

| Layer | Choice / Version | Role in Feature | Notes |
|-------|------------------|-----------------|-------|
| Runtime Language | C# 9.0+ (Unity 6.3 同梱) | `DisplayAssigner` / 公開例外型 / 内部ヘルパー | init-only, nullable annotations を活用可能 |
| Core Engine API | UnityEngine (`Camera`, `RenderTexture`, `Rect`, `SceneManagement.Scene`) | Camera.rect 上書き、中間 RT 生成、シーン名取得 | `UnityEditor` 参照禁止 (11.4) |
| Upstream Abstractions | `package-foundation` (`IDisplayAssigner`, `AssignmentRecord`, `DisplayInfo`, `SenderNamingPolicy`) | 抽象契約 | 本 spec は参照のみ、定義変更は行わない |
| Injected Strategies | `IDisplayInfoProvider` (具象: `Win32DisplayInfoProvider`), `ISpoutSenderStore` (具象: `KlakSpoutSenderStore`) | 検証・送出の委譲 | コンストラクタ注入、`null` は `ArgumentNullException` |
| Render Pipeline | Universal RP (Unity 6.3) | URP カメラスタックとの互換性 | targetTexture 指定時はスタック全体がその RT に合流 (後述) |
| Diagnostics | `UnityEngine.Debug.LogWarning` | ミラー送出検知時の Editor 警告 (7.3) | 1 プロセス / 1 論理番号対につき 1 回 |

## File Structure Plan

### Directory Structure

```
RuntimeDisplaySelector/Packages/com.hidano.runtime-display-selector/
└── Runtime/
    └── Assignment/
        ├── DisplayAssigner.cs                  # 公開具象クラス。IDisplayAssigner 実装の入口
        ├── AssignmentSlot.cs                   # 論理番号ごとの内部状態 (Camera or RT + ViewportRect)
        ├── AssignmentSlotTable.cs              # internal: 論理番号 → スロット辞書
        ├── CameraPathResolver.cs               # internal: CameraPath 生成 (9 規則)
        ├── MirrorIntermediateManager.cs        # internal: 中間 RT 生成 / 解放 / targetTexture swap
        ├── MirrorIntermediateTexture.cs        # internal: 中間 RT と参照カウントのペア
        └── Exceptions/
            ├── InvalidDisplayIndexException.cs # 公開: ArgumentException 派生
            └── DestroyedUnityObjectException.cs# 公開: ArgumentException 派生
```

### Modified Files

- なし。本 spec で新規追加のみ。`package-foundation` の `IDisplayAssigner` / `AssignmentRecord` は参照のみで変更しない。

## System Flows

### Camera Assign Flow (通常アサイン、非ミラー)

```mermaid
sequenceDiagram
    participant Caller
    participant DA as DisplayAssigner
    participant DIP as IDisplayInfoProvider
    participant ST as AssignmentSlotTable
    participant PR as CameraPathResolver
    participant SS as ISpoutSenderStore

    Caller->>DA: AssignCamera(camera, index, rect?)
    DA->>DA: validate null / destroyed
    DA->>DIP: GetDisplays()
    DIP-->>DA: IReadOnlyList DisplayInfo
    DA->>DA: validate LogicalIndex exists
    alt invalid index
        DA-->>Caller: throw InvalidDisplayIndexException
    end
    DA->>ST: tryGetSlot(index)
    alt existing slot with different source
        DA->>SS: Release(index)
    end
    DA->>SS: ConnectCamera(index, camera)
    DA->>DA: apply camera.rect if rect provided
    DA->>PR: Resolve(camera)
    PR-->>DA: cameraPath string
    DA->>ST: upsertSlot(index, CameraSlot)
    DA-->>Caller: void
```

### Mirror Detection and Intermediate RT Flow

```mermaid
sequenceDiagram
    participant Caller
    participant DA as DisplayAssigner
    participant ST as AssignmentSlotTable
    participant MM as MirrorIntermediateManager
    participant SS as ISpoutSenderStore
    participant Cam as UnityEngine Camera

    Caller->>DA: AssignCamera(sameCamera, indexB, rect?)
    DA->>ST: existsCameraInOtherSlot(sameCamera)
    ST-->>DA: true (index A already uses it)
    DA->>MM: EnsureMirrorTexture(sameCamera, displayInfoA)
    MM->>MM: allocate RT R8G8B8A8 UNorm W H
    MM->>Cam: camera.targetTexture := RT
    MM-->>DA: RT handle plus refCount
    DA->>SS: SwitchToTextureMode(indexA, RT)
    DA->>SS: ConnectTexture(indexB, RT)
    DA->>DA: Debug.LogWarning once per camera in Editor
    DA-->>Caller: void
```

### Dispose Chain Flow

```mermaid
stateDiagram-v2
    [*] --> Active: new DisplayAssigner
    Active --> Active: AssignCamera / AssignRenderTexture / Unassign
    Active --> Disposing: Dispose()
    Disposing --> ReleaseSlots: iterate SlotTable
    ReleaseSlots --> ReleaseMirrors: for each slot call SenderStore.Release
    ReleaseMirrors --> MaybeDelegateStore: MirrorManager disposes all intermediate RTs
    MaybeDelegateStore --> Disposed: SenderStore remains untouched owner keeps it
    Disposed --> [*]
```

**Key decisions captured in the flows**:

- 論理番号有効性検証は毎回 `IDisplayInfoProvider.GetDisplays()` を呼び出す (D-1 / 5.1, 5.5)。単一アサイン呼び出し内部でのみローカル変数にキャッシュして再利用する。
- ミラー送出の検知は「同一 `Camera` インスタンスが 2 以上の論理番号に既にアサイン済みか」で判定する (D-6 / 7.1)。`==` 参照一致で判定し、`Equals` オーバーライドには依存しない。
- 中間 RT の Camera 側描画は `Camera.targetTexture` を swap することで URP のレンダラが RT に書き出す (後述 Components)。CameraEvent を直接購読しない。
- 既存スロットに対する差し替え (Camera→RT, RT→Camera, 異なる Camera) では先に `ISpoutSenderStore.Release(index)` を呼び、その後に新規接続を行う (3.7, 6.4)。
- `Dispose` は `ISpoutSenderStore` の `Dispose` を呼ばない (R-D の pin)。Store は Facade / 外部呼び出し元がオーナーシップを持つため、本 spec は「スロット解放 (Release 呼び出し) + 中間 RT の Release のみ」に限定する (後述 11.5)。

## Requirements Traceability

| Requirement | Summary | Components | Interfaces | Flows |
|-------------|---------|------------|------------|-------|
| 1.1 | `IDisplayAssigner` 具象提供 | DisplayAssigner | IDisplayAssigner | Camera Assign Flow |
| 1.2 | Runtime アセンブリ配置 | DisplayAssigner | - | - |
| 1.3 | `Hidano.RuntimeDisplaySelector` 名前空間 | DisplayAssigner | - | - |
| 1.4 | DI 注入 (`IDisplayInfoProvider` / `ISpoutSenderStore`) | DisplayAssigner ctor | - | - |
| 1.5 | `IDisplayInfoProvider` null → ArgumentNullException | DisplayAssigner ctor | - | - |
| 1.6 | `ISpoutSenderStore` null → ArgumentNullException | DisplayAssigner ctor | - | - |
| 1.7 | 契約網羅 (抽象に逆流しない) | DisplayAssigner | IDisplayAssigner | - |
| 2.1 | Camera 論理番号の有効性検査 | DisplayAssigner | IDisplayInfoProvider | Camera Assign Flow |
| 2.2 | Camera 接続委譲 | DisplayAssigner | ISpoutSenderStore | Camera Assign Flow |
| 2.3 | ViewportRect 指定時 `Camera.rect` 代入 | DisplayAssigner | - | Camera Assign Flow |
| 2.4 | ViewportRect 未指定時 `Camera.rect` 維持 | DisplayAssigner | - | - |
| 2.5 | 内部アサイン状態記録 | AssignmentSlotTable | - | Camera Assign Flow |
| 2.6 | Camera null → ArgumentNullException | DisplayAssigner | - | - |
| 2.7 | Camera Destroyed → DestroyedUnityObjectException | DisplayAssigner | - | - |
| 3.1 | RenderTexture 論理番号検査 | DisplayAssigner | IDisplayInfoProvider | - |
| 3.2 | RT 接続委譲 | DisplayAssigner | ISpoutSenderStore | - |
| 3.3 | RT モードで ViewportRect を受け付けない | DisplayAssigner | IDisplayAssigner | - |
| 3.4 | RT 内部状態記録 | AssignmentSlotTable | - | - |
| 3.5 | RT null → ArgumentNullException | DisplayAssigner | - | - |
| 3.6 | RT Destroyed → DestroyedUnityObjectException | DisplayAssigner | - | - |
| 3.7 | Camera→RT 切替時の解放先行 | DisplayAssigner | ISpoutSenderStore | Dispose Chain Flow |
| 4.1 | `Camera.rect` 代入 | DisplayAssigner | - | Camera Assign Flow |
| 4.2 | ViewportRect のスロット保持 | AssignmentSlot | - | - |
| 4.3 | ViewportRect 0〜1 範囲検証 | DisplayAssigner | - | - |
| 4.4 | 複数 Camera で独立 Rect 適用 | DisplayAssigner | - | - |
| 4.5 | ViewportRect 再設定 API | DisplayAssigner | IDisplayAssigner | - |
| 4.6 | 未アサイン Camera Rect 設定 → InvalidOperationException | DisplayAssigner | - | - |
| 4.7 | ミラー送出時 Rect の扱い (最後の値が残る) | MirrorIntermediateManager | - | Mirror Detection Flow |
| 5.1 | アサイン毎に DisplayInfoProvider 問い合わせ | DisplayAssigner | IDisplayInfoProvider | Camera Assign Flow |
| 5.2 | LogicalIndex 存在判定 | DisplayAssigner | - | - |
| 5.3 | 無効番号 → InvalidDisplayIndexException | DisplayAssigner | - | Camera Assign Flow |
| 5.4 | 例外メッセージに指定値と有効集合 | InvalidDisplayIndexException | - | - |
| 5.5 | 列挙結果を呼び出し間でキャッシュしない | DisplayAssigner | - | - |
| 5.6 | DisplayInfoProvider 例外の再伝播 | DisplayAssigner | - | - |
| 5.7 | 検証後の後続操作の擬似 atomic | DisplayAssigner | - | - |
| 6.1 | Unassign 時の Release 呼び出し | DisplayAssigner | ISpoutSenderStore | - |
| 6.2 | Unassign 時の内部状態削除 | AssignmentSlotTable | - | - |
| 6.3 | 未アサイン番号への Unassign は no-op | DisplayAssigner | - | - |
| 6.4 | 既存アサインに対する上書き | DisplayAssigner | ISpoutSenderStore | - |
| 6.5 | Move API を提供しない | IDisplayAssigner | - | - |
| 6.6 | 同一 Camera 同一番号の重複 → Rect のみ更新 | DisplayAssigner | - | - |
| 6.7 | 有効集合外番号の Unassign を許可 | DisplayAssigner | - | - |
| 7.1 | ミラー検知時に中間 RT 確保、Texture モード切替 | MirrorIntermediateManager | ISpoutSenderStore | Mirror Detection Flow |
| 7.2 | 中間 RT フォーマット / 解像度 pin | MirrorIntermediateManager | - | - |
| 7.3 | Editor で `Debug.LogWarning` 1 回 | DisplayAssigner | - | - |
| 7.4 | 同一 RenderTexture の複数番号アサインは中間 RT 不要 | DisplayAssigner | ISpoutSenderStore | - |
| 7.5 | 論理番号ごとの独立スロット | AssignmentSlotTable | - | - |
| 7.6 | 1 ミラー解除で他に影響なし、最後の解除で中間 RT 解放 | MirrorIntermediateManager | - | Dispose Chain Flow |
| 7.7 | ミラー時 rect の XML doc 警告 | DisplayAssigner | - | - |
| 8.1 | 読み取り専用クエリ API | DisplayAssigner | IDisplayAssigner | - |
| 8.2 | レコードフィールド完備 | AssignmentRecord | - | - |
| 8.3 | 空コレクション返却 | DisplayAssigner | - | - |
| 8.4 | 戻り値スナップショット | DisplayAssigner | - | - |
| 8.5 | setter 非提供 | DisplayAssigner | - | - |
| 8.6 | `AssignmentRecord` 再利用 | DisplayAssigner | AssignmentRecord | - |
| 9.1 | ヒエラルキーパス基本生成 | CameraPathResolver | - | - |
| 9.2 | DDoL プレフィックス付与 | CameraPathResolver | - | - |
| 9.3 | 加算シーン名プレフィックス | CameraPathResolver | - | - |
| 9.4 | 兄弟重複インデックス付与 | CameraPathResolver | - | - |
| 9.5 | 決定的順序適用 | CameraPathResolver | - | - |
| 9.6 | XML doc で規則明記 | CameraPathResolver | - | - |
| 9.7 | 動的生成での揺れを XML doc 注意喚起 | CameraPathResolver | - | - |
| 9.8 | クエリ結果に CameraPath 反映 | DisplayAssigner | AssignmentRecord | - |
| 10.1 | null → ArgumentNullException | DisplayAssigner | - | - |
| 10.2 | 無効番号 → InvalidDisplayIndexException | DisplayAssigner | InvalidDisplayIndexException | - |
| 10.3 | Destroyed → DestroyedUnityObjectException | DisplayAssigner | DestroyedUnityObjectException | - |
| 10.4 | 2 公開例外型を Runtime に配置 | Exceptions/* | - | - |
| 10.5 | `SpoutSenderCreationException` を再伝播 | DisplayAssigner | - | Dispose Chain Flow |
| 10.6 | 未知例外もラップせず再伝播 | DisplayAssigner | - | - |
| 10.7 | 下位層例外を吸い込まない / 差し替えない | DisplayAssigner | - | - |
| 10.8 | エラー時の内部状態 atomic 維持 | DisplayAssigner | - | - |
| 11.1 | pure C# クラス | DisplayAssigner | - | - |
| 11.2 | Unity ライフサイクル非依存 | DisplayAssigner | - | - |
| 11.3 | `new` でインスタンス化可能 | DisplayAssigner | - | - |
| 11.4 | `UnityEditor` 参照禁止 | DisplayAssigner | - | - |
| 11.5 | IDisposable 実装 + Store Release 連動 | DisplayAssigner | IDisposable | Dispose Chain Flow |
| 11.6 | DI モックでの EditMode テスト容易性 | DisplayAssigner | - | - |
| 11.7 | MonoBehaviour 依存は非準拠 | DisplayAssigner | - | - |
| 12.1 | JSON 永続化を実装しない | DisplayAssigner | - | - |
| 12.2 | Facade を実装しない | DisplayAssigner | - | - |
| 12.3 | Win32 列挙を実装しない | DisplayAssigner | - | - |
| 12.4 | KlakSpout 直接参照禁止 | DisplayAssigner | - | - |
| 12.5 | `Klak.Spout` 名前空間参照禁止 | DisplayAssigner | - | - |
| 12.6 | 受信側手順を含めない | - | - | - |
| 12.7 | 責務越境時は境界再整理 | - | - | - |

## Components and Interfaces

### Summary Table

| Component | Domain/Layer | Intent | Req Coverage | Key Dependencies (P0/P1) | Contracts |
|-----------|--------------|--------|--------------|--------------------------|-----------|
| DisplayAssigner | コアロジック (公開) | `IDisplayAssigner` 具象 Facade | 1.1〜1.7, 2.*, 3.*, 4.*, 5.*, 6.*, 8.*, 10.*, 11.* | IDisplayInfoProvider (P0), ISpoutSenderStore (P0), AssignmentSlotTable (P0), CameraPathResolver (P1), MirrorIntermediateManager (P0) | Service, State |
| AssignmentSlotTable | コアロジック (internal) | 論理番号 → スロット辞書と差分検知 | 2.5, 3.4, 4.2, 4.4, 6.2, 6.6, 7.5, 8.4 | Dictionary (P2) | State |
| CameraPathResolver | コアロジック (internal) | CameraPath 規則の決定的適用 | 9.1〜9.8 | UnityEngine.Transform / Scene (P1) | Service |
| MirrorIntermediateManager | コアロジック (internal) | 中間 RT 確保 / targetTexture swap / 参照カウント解放 | 4.7, 7.1, 7.2, 7.3, 7.6, 7.7, 11.5 | UnityEngine.RenderTexture / Camera (P0), IDisplayInfoProvider (P1), ISpoutSenderStore (P0) | Service, State |
| InvalidDisplayIndexException | 公開例外型 | 無効な論理番号の fail-fast | 5.3, 5.4, 10.2, 10.4 | ArgumentException (P2) | (Exception) |
| DestroyedUnityObjectException | 公開例外型 | Destroyed `UnityEngine.Object` の fail-fast | 2.7, 3.6, 10.3, 10.4 | ArgumentException (P2) | (Exception) |

### コアロジック層

#### DisplayAssigner

| Field | Detail |
|-------|--------|
| Intent | `IDisplayAssigner` の公開具象。すべての公開 API の入口で、DI 注入された抽象と内部ヘルパーをオーケストレートする |
| Requirements | 1.1, 1.2, 1.3, 1.4, 1.5, 1.6, 1.7, 2.1, 2.2, 2.3, 2.4, 2.5, 2.6, 2.7, 3.1, 3.2, 3.3, 3.4, 3.5, 3.6, 3.7, 4.1, 4.3, 4.4, 4.5, 4.6, 5.1, 5.2, 5.3, 5.5, 5.6, 5.7, 6.1, 6.3, 6.4, 6.6, 6.7, 7.3, 7.4, 7.7, 8.1, 8.3, 8.5, 8.6, 9.8, 10.1, 10.2, 10.3, 10.5, 10.6, 10.7, 10.8, 11.1, 11.2, 11.3, 11.4, 11.5, 11.6 |

**Responsibilities & Constraints**

- `IDisplayAssigner` の全メンバを実装し、抽象側に逆流するパブリック追加メンバを持たない (1.7)。
- 引数検証を最初に実施 (null → `ArgumentNullException`、Destroyed → `DestroyedUnityObjectException`、無効番号 → `InvalidDisplayIndexException`、範囲外 Rect → `ArgumentOutOfRangeException`)。
- 下位抽象への呼び出しは「検証 → 解放差し替え (必要時) → 送出接続 → Camera.rect 適用 (Camera モードのみ) → 内部スロット更新」の固定順序。
- 下位層例外 (`SpoutSenderCreationException` 等) は **ラップせず再伝播** し、その場合も内部スロットは変更しない (10.5〜10.8)。
- `IDisposable` を実装。`Dispose` は冪等で、スロットごとに `ISpoutSenderStore.Release(index)` を呼び、`MirrorIntermediateManager.DisposeAll()` を実行するが、`ISpoutSenderStore` 自身の `Dispose` は呼ばない (後述 Dispose 契約)。

**Dependencies**

- Inbound: `EntryPointFacade` (`entry-point-facade` spec) — Prefab からの利用 (P0)。Inbound: `AssignmentStore` (`assignment-persistence` spec) — 復元時の再アサイン (P0)。
- Outbound: `IDisplayInfoProvider` — 論理番号検証 (P0)。Outbound: `ISpoutSenderStore` — Camera / RT 送出 (P0)。Outbound: `AssignmentSlotTable` (P0), `CameraPathResolver` (P1), `MirrorIntermediateManager` (P0)。
- External: `UnityEngine.Camera` / `RenderTexture` / `Rect` — アサイン対象 (P0)。

**Contracts**: Service [x] / API [ ] / Event [ ] / Batch [ ] / State [x]

##### Service Interface

```csharp
namespace Hidano.RuntimeDisplaySelector
{
    public sealed class DisplayAssigner : IDisplayAssigner, IDisposable
    {
        public DisplayAssigner(
            IDisplayInfoProvider displayInfoProvider,
            ISpoutSenderStore spoutSenderStore);

        // IDisplayAssigner 契約 (package-foundation Req 6) の実装
        public void AssignCamera(Camera camera, int logicalIndex, Rect? viewportRect = null);
        public void AssignRenderTexture(RenderTexture renderTexture, int logicalIndex);
        public void SetViewportRect(Camera camera, int logicalIndex, Rect viewportRect);
        public void Unassign(int logicalIndex);
        public IReadOnlyList<AssignmentRecord> GetAssignments();

        public void Dispose();
    }
}
```

- Preconditions:
  - `AssignCamera`: `camera != null` (非 Destroyed)、`logicalIndex` は `IDisplayInfoProvider.GetDisplays()` の `LogicalIndex` 集合に含まれる、`viewportRect` が指定される場合はすべての成分が `[0, 1]` に収まる。
  - `AssignRenderTexture`: `renderTexture != null` (非 Destroyed)、`logicalIndex` が有効集合に含まれる。
  - `SetViewportRect`: `camera != null`、`(camera, logicalIndex)` ペアが既存のアサイン済みスロットとして存在する (4.6)。
  - `Unassign`: `logicalIndex` の型が `int` であれば可 (負値 / 未アサインは no-op、有効集合外でも no-op で掃除を許可する 6.7)。
- Postconditions:
  - `AssignCamera` 成功後: 指定スロットが Camera モードスロットになり、必要に応じて中間 RT が確保されて `camera.targetTexture` が中間 RT に向く。
  - `AssignRenderTexture` 成功後: 指定スロットが RT モードスロットになり、`ISpoutSenderStore` が該当論理番号に RT 入力として接続される。
  - `Unassign` 成功後: 指定スロットが削除され、`ISpoutSenderStore.Release(index)` 経由でセンダーが閉じる。中間 RT はミラー参照カウントが 0 になった時点で破棄される。
  - `GetAssignments` 戻り値: その時点のスナップショット。後続の変更で影響を受けない (`IReadOnlyList<AssignmentRecord>` の新配列を毎回返す)。
- Invariants:
  - 各論理番号は高々 1 つの `AssignmentSlot` を持つ (Camera モード or RT モードのどちらか一方)。
  - 同一 Camera インスタンスは 2 以上の論理番号にミラー送出される場合、すべて同じ中間 RT を経由する (7.1)。
  - 例外がスロー時されても、内部スロット状態は操作前と同一である (10.8 を可能な限り保証; `ISpoutSenderStore` の失敗 semantics に委ねる)。

**Implementation Notes**

- Integration: `entry-point-facade` spec の Facade MonoBehaviour が `Awake()` で `new DisplayAssigner(infoProvider, senderStore)` する想定 (R-D と整合)。
- Validation: 引数検証は「null → Destroyed → 論理番号 → Rect 範囲」の順に先行させ、fail-fast する (10.* と 4.3 の整合)。
- Risks: Unity の Destroyed 検出は `UnityEngine.Object` の `==` 演算子に依存するため、引数型が `UnityEngine.Object` 派生であることが契約 (抽象は `Camera` / `RenderTexture` を直接受けるので問題なし)。

#### AssignmentSlotTable (internal)

| Field | Detail |
|-------|--------|
| Intent | 論理番号 → `AssignmentSlot` の辞書保持と、ミラー検知に必要な逆引きを提供 |
| Requirements | 2.5, 3.4, 4.2, 4.4, 6.2, 6.6, 7.5, 8.4 |

**Responsibilities & Constraints**

- `Dictionary<int, AssignmentSlot>` を内部保持し、`TryGet` / `Upsert` / `Remove` / `Snapshot` の最小 API のみ public (internal) に公開する。
- 逆引き (Camera インスタンスが何個の論理番号にアサインされているか) を O(1) で返すため、`Dictionary<Camera, HashSet<int>>` の副次インデックスを同時に維持する。
- スナップショットは `List<AssignmentRecord>` の新インスタンスを返し、内部コレクションは返さない (8.4)。

**Dependencies**

- Inbound: `DisplayAssigner` (P0)。
- Outbound: なし (プレーン C# コレクション)。

**Contracts**: Service [ ] / API [ ] / Event [ ] / Batch [ ] / State [x]

##### State Management

- State model: `AssignmentSlot` の discriminated representation (`CameraSlot | RenderTextureSlot`)。
- Persistence & consistency: メモリ内のみ。`DisplayAssigner` のメソッド単位で逐次更新。
- Concurrency strategy: Unity メインスレッド専用を契約とし、ロックを持たない (ISpoutSenderStore / IDisplayInfoProvider も同前提)。

**Implementation Notes**

- Integration: `Dispose` 時に `DisplayAssigner` から foreach で全スロットに対して `Release` 呼び出しを誘発するためのイテレータを公開する。
- Validation: なし (caller 側で検証済み前提)。
- Risks: Camera インスタンスが Destroyed になった後もキーに残る可能性があるため、`Snapshot` 時に Destroyed 検出を行い、該当スロットは「Destroyed」として扱うか除外するかは XML doc で契約化する (本設計では除外せず、`AssignmentRecord.CameraPath` を `"[Destroyed]"` のような sentinel 値で返す方針。詳細は Data Models 参照)。

#### CameraPathResolver (internal)

| Field | Detail |
|-------|--------|
| Intent | `Camera` から `AssignmentRecord.CameraPath` 文字列を決定的に生成 |
| Requirements | 9.1, 9.2, 9.3, 9.4, 9.5, 9.6, 9.7, 9.8 |

**Responsibilities & Constraints**

- 基本規則: `Transform` を親方向に遡り、`GameObject.name` を `/` 区切りで連結する (9.1)。
- DDoL プレフィックス: `camera.gameObject.scene.name == "DontDestroyOnLoad"` のとき先頭に `[DontDestroyOnLoad]/` を付与する (9.2)。
- 加算シーン プレフィックス: `SceneManager.sceneCount > 1` かつ当該 Camera のシーンが DDoL 以外のとき、先頭 (DDoL プレフィックスの直後) に `{sceneName}::` を付与する (9.3)。
- 兄弟重複インデックス: 各レベルで `transform.parent.childCount` を走査し、同名兄弟が存在する場合は `name[idx]` 形式で当該 GameObject のインデックスを付与する (9.4)。インデックスは 0 始まりで、兄弟内の出現順。
- 適用順序は固定: (1) 基本パス生成 → (2) 兄弟インデックス検出 → (3) DDoL プレフィックス → (4) 加算シーン プレフィックス (9.5)。

**Dependencies**

- Outbound: `UnityEngine.Transform`, `UnityEngine.SceneManagement.Scene` / `SceneManager` (P1)。
- External: なし。

**Contracts**: Service [x] / API [ ] / Event [ ] / Batch [ ] / State [ ]

##### Service Interface

```csharp
internal static class CameraPathResolver
{
    internal static string Resolve(Camera camera);
}
```

- Preconditions: `camera != null` かつ非 Destroyed (呼び出し側で検証済み)。
- Postconditions: 戻り値は非空文字列。同一 Unity シーン状態に対して繰り返し呼び出すと同一文字列を返す (9.5)。
- Invariants: `null` / 空文字を返さない。

**Implementation Notes**

- Integration: `DisplayAssigner` が Camera アサイン時と `Snapshot` 時にのみ呼び出す。恒常ループから呼ばれないため軽度の `GC.Alloc` は許容。
- Validation: 入力は `internal` なので事前検証済みと仮定。防御的に `ArgumentNullException` を投げる実装は残す。
- Risks: 動的生成による兄弟インデックス揺れは XML doc に注意喚起 (9.7)。永続化値との乖離可能性は `assignment-persistence` spec 側で再検証する。

#### MirrorIntermediateManager (internal)

| Field | Detail |
|-------|--------|
| Intent | Camera モードでミラー送出検知時に中間 `RenderTexture` を確保し、`Camera.targetTexture` を swap して `ISpoutSenderStore` を RT モードに切替える |
| Requirements | 4.7, 7.1, 7.2, 7.3, 7.6, 7.7, 11.5 |

**Responsibilities & Constraints**

- 論理番号 1 つ目の Camera アサイン時点では通常の Camera モード接続を行う (非ミラー)。
- 2 つ目の論理番号へ同一 Camera がアサインされた時点でミラー検知し、以下を実行する (7.1):
  1. 中間 RT を新規生成 (後述フォーマット / 解像度 pin)。
  2. Camera の `targetTexture` プロパティを中間 RT に差し替え (既存値が非 `null` の場合は異常とみなし、ミラー送出不可として `InvalidOperationException` を投げる、あるいは元の `targetTexture` を尊重するかは「差し替えない」方針とする。ユーザーが既に独自 RT を設定している場合は中間 RT 経由せず、警告ログを出して 1 つ目と 2 つ目両方を独自 RT 入力 (Texture モード) で `ISpoutSenderStore` に接続する)。
  3. `ISpoutSenderStore.Release(indexA)` → `ConnectTexture(indexA, RT)` で 1 つ目を RT モードに切替え、続いて `ConnectTexture(indexB, RT)` で 2 つ目を接続する。
  4. Editor の Play Mode のとき `Debug.LogWarning` を 1 回出す (7.3; `#if UNITY_EDITOR` 分岐で `Application.isEditor && Application.isPlaying` を条件)。
- 参照カウント: 中間 RT は「ミラー送出中の論理番号数」を参照カウントとし、`Unassign` / 再アサインで Decrement する。0 になった時点で RT を破棄し、Camera の `targetTexture` を `null` に戻す (7.6)。
- `DisposeAll`: `DisplayAssigner.Dispose` から呼ばれ、すべての中間 RT を `Object.Destroy` (Play Mode) または `Object.DestroyImmediate` (Edit Mode) で破棄する。

**Dependencies**

- Outbound: `UnityEngine.RenderTexture` / `UnityEngine.Camera` (P0), `IDisplayInfoProvider` (P1, 中間 RT 解像度決定に利用), `ISpoutSenderStore` (P0, モード切替呼び出し)。
- External: なし。

**Contracts**: Service [x] / API [ ] / Event [ ] / Batch [ ] / State [x]

##### Service Interface

```csharp
internal sealed class MirrorIntermediateManager : IDisposable
{
    internal MirrorIntermediateManager(
        IDisplayInfoProvider displayInfoProvider,
        ISpoutSenderStore spoutSenderStore);

    // 戻り値はミラー検知で RT モードに切替えが発生したか (true) 否か (false)
    internal bool OnCameraAssigned(
        Camera camera,
        int newLogicalIndex,
        IReadOnlyCollection<int> existingLogicalIndexesOfSameCamera);

    internal void OnCameraUnassigned(Camera camera, int removedLogicalIndex);

    // Dispose 時
    public void Dispose();
}
```

- Preconditions:
  - `OnCameraAssigned` は `DisplayAssigner` が引数検証済みの Camera / 論理番号で呼ぶ。
  - `existingLogicalIndexesOfSameCamera` は、同 Camera が既にアサインされている論理番号の集合 (`newLogicalIndex` を含まない)。
- Postconditions:
  - 戻り値 `true` の場合、呼び出し側は RT モードでの接続が `ISpoutSenderStore` に既に発生済みであることを前提に追加処理を省略する。
  - 戻り値 `false` の場合、通常の Camera モード接続を呼び出し側で実施する。
- Invariants:
  - 1 Camera につき高々 1 つの中間 RT を保持。
  - 参照カウントが 0 になった中間 RT は即座に破棄。

**State Management**

- State model: `Dictionary<Camera, IntermediateTextureHandle>`。`IntermediateTextureHandle` は `RenderTexture rt, int refCount, int width, int height, RenderTexture originalTargetTexture` を保持する不変ヘルパー。
- Persistence & consistency: メモリ内のみ。
- Concurrency strategy: Unity メインスレッド専用。

**Implementation Notes**

- Integration: 中間 RT の解像度は「2 つ目のアサイン先 `DisplayInfo.Width/Height` または最初にミラー化された論理番号の `DisplayInfo.Width/Height`」を採用する。暫定方針は「最初にミラー化された論理番号の解像度」を一意採用し、後続の異解像度アサインでもリサイズしない (R-C の pin)。ユーザーが異解像度に合わせたい場合は Unassign → Assign で再構築する運用。
- 中間 RT フォーマット: `GraphicsFormat.R8G8B8A8_UNorm` + `depthBufferBits: 24` + `antiAliasing: 1`。alpha を扱うため Format 選択は KlakSpout の `R8G8B8A8` 制約 (spout-sender-integration Req 8.1) と整合する。`useMipMap: false`、`autoGenerateMips: false`、`wrapMode: Clamp`、`filterMode: Bilinear`。
- Validation: `camera.targetTexture` が既に非 `null` の場合はミラー化不可能として、警告ログ + `false` 返却 (ユーザーの独自 RT を尊重し、`ISpoutSenderStore` 側で独自 RT を Texture 入力として接続する、ただしその独自 RT は Camera 1 つに 1 個なので論理番号 2 以上へはそれを Texture モードで接続する)。
- Risks: Camera が URP カメラスタックの Base Camera として使われており、Overlay が存在する場合、URP の仕様で「Base の targetTexture がスタック全体の出力先となる」ため、中間 RT への描画にスタック出力が合流する (期待挙動)。Overlay Camera が本 spec の Camera として直接アサインされた場合は targetTexture を持てない制約があるため、`InvalidOperationException` で拒否する方針を XML doc に明記。

### 公開例外型

#### InvalidDisplayIndexException

| Field | Detail |
|-------|--------|
| Intent | 指定された論理ディスプレイ番号が `IDisplayInfoProvider` の有効集合に含まれないことを fail-fast で通知 |
| Requirements | 5.3, 5.4, 10.2, 10.4 |

**Contracts**: (Exception)

```csharp
namespace Hidano.RuntimeDisplaySelector
{
    public sealed class InvalidDisplayIndexException : ArgumentException
    {
        public int SpecifiedIndex { get; }
        public IReadOnlyList<int> ValidIndexes { get; }

        public InvalidDisplayIndexException(int specifiedIndex, IReadOnlyList<int> validIndexes);
        public InvalidDisplayIndexException(int specifiedIndex, IReadOnlyList<int> validIndexes, string paramName);
    }
}
```

- `Message` に指定番号と有効集合の文字列表現 (例: `"Display index 3 is not valid. Valid indexes: [0, 1, 2]."`) を含める (5.4)。
- `ArgumentException` を基底とすることで既存の `ArgumentException` catch 句でも捕捉できる (D-2)。

#### DestroyedUnityObjectException

| Field | Detail |
|-------|--------|
| Intent | `UnityEngine.Object` の fake-null 判定が `true` の参照 (Destroyed) を受け取った際の fail-fast |
| Requirements | 2.7, 3.6, 10.3, 10.4 |

```csharp
namespace Hidano.RuntimeDisplaySelector
{
    public sealed class DestroyedUnityObjectException : ArgumentException
    {
        public string ObjectTypeName { get; }

        public DestroyedUnityObjectException(string objectTypeName, string paramName);
    }
}
```

- `Message` に「対象型名が Destroyed 状態である」旨を含める (例: `"Camera is destroyed and cannot be assigned. (Parameter 'camera')"`)。
- `ArgumentNullException` とは区別することで利用側が原因 (参照切れ) を narrow catch 可能 (D-4)。

## Data Models

### Domain Model

- **Aggregate root**: `DisplayAssigner` は論理番号 ↔ アサインスロットの集合のコンシステンシー境界。
- **Entities**:
  - `AssignmentSlot`: 論理番号 1 件に対応するアサイン情報。Discriminated union 相当: `CameraSlot(Camera, Rect? rect)` または `RenderTextureSlot(RenderTexture rt)`。C# 9 の record 型で表現する候補があるが、Unity 6.3 の C# 9 対応を前提に record を採用可 (Unity 6.3 は C# 9.0 をサポート)。
- **Value objects**:
  - `IntermediateTextureHandle`: 中間 RT + 参照カウント + オリジナル `targetTexture` のバックアップ。
  - `AssignmentRecord` (package-foundation Req 7 定義) をクエリ戻り値として再利用 (D-10 / 8.6)。
- **Business rules & invariants**:
  - 同一論理番号に対して高々 1 つの `AssignmentSlot`。
  - ミラー送出検知時は必ず中間 RT を経由する (7.1)。
  - `RenderTextureSlot` は `ViewportRect` を持たない (3.3)。

```mermaid
classDiagram
    class DisplayAssigner {
        -IDisplayInfoProvider infoProvider
        -ISpoutSenderStore senderStore
        -AssignmentSlotTable slots
        -MirrorIntermediateManager mirror
        +AssignCamera()
        +AssignRenderTexture()
        +SetViewportRect()
        +Unassign()
        +GetAssignments()
        +Dispose()
    }
    class AssignmentSlotTable {
        -Dictionary~int,AssignmentSlot~ byIndex
        -Dictionary~Camera,HashSet~int~~ byCamera
    }
    class AssignmentSlot {
        <<abstract>>
    }
    class CameraSlot {
        +Camera camera
        +Rect? viewportRect
        +string cameraPath
    }
    class RenderTextureSlot {
        +RenderTexture renderTexture
    }
    class MirrorIntermediateManager {
        -Dictionary~Camera,IntermediateTextureHandle~ handles
    }
    class IntermediateTextureHandle {
        +RenderTexture rt
        +int refCount
        +RenderTexture originalTargetTexture
    }
    DisplayAssigner --> AssignmentSlotTable
    DisplayAssigner --> MirrorIntermediateManager
    AssignmentSlotTable --> AssignmentSlot
    AssignmentSlot <|-- CameraSlot
    AssignmentSlot <|-- RenderTextureSlot
    MirrorIntermediateManager --> IntermediateTextureHandle
```

### Logical Data Model

**AssignmentSlot (internal)**:

```csharp
internal abstract record AssignmentSlot(int LogicalIndex);

internal sealed record CameraSlot(
    int LogicalIndex,
    Camera Camera,
    Rect? ViewportRect,
    string CameraPath) : AssignmentSlot(LogicalIndex);

internal sealed record RenderTextureSlot(
    int LogicalIndex,
    RenderTexture RenderTexture) : AssignmentSlot(LogicalIndex);
```

**IntermediateTextureHandle (internal)**:

```csharp
internal sealed class IntermediateTextureHandle
{
    public RenderTexture Rt { get; }
    public int RefCount { get; private set; }
    public RenderTexture OriginalTargetTexture { get; }
    public int Width { get; }
    public int Height { get; }

    public void IncrementRef();
    public bool DecrementRef(); // true when refCount reached 0
}
```

**AssignmentRecord re-use (from package-foundation)**:

- `AssignmentRecord` は `CameraPath: string`, `LogicalIndex: int`, `ViewportRect` (4 つの float), `SenderNameOverride (optional)` を持つ想定 (package-foundation Req 7.3 準拠)。
- 本 spec の `GetAssignments()` は、CameraSlot には `CameraPath` を設定、RenderTextureSlot には `CameraPath = null` (または空文字) + 入力種別を示すフラグを設定する。package-foundation で `AssignmentRecord` に `SourceKind` 的フィールドが無い場合、本 spec のクエリ戻り値は `AssignmentRecord` + 入力種別を表す本 spec 独自の wrapper 型を追加せず、`CameraPath == null` を「RenderTexture モード」のマーカとして扱う契約を XML doc で明記する。

### Physical Data Model

メモリ内のみ。永続化は `assignment-persistence` spec の責務。

### Data Contracts & Integration

**AssignmentRecord contract**: `package-foundation` が所有する型の契約を尊重し、本 spec からは不変インスタンスとしてのみ生成する。

**Intermediate RT format**:

| Property | Value | Rationale |
|----------|-------|-----------|
| GraphicsFormat | `R8G8B8A8_UNorm` | KlakSpout 送信フォーマット制約 (spout-sender-integration Req 8.1) と整合。Alpha 4bit を含む |
| depthBufferBits | 24 | 通常 Camera 描画で深度必須 |
| antiAliasing | 1 | MSAA は URP 側の Renderer 設定に委譲。中間 RT は MSAA 非適用 |
| sRGB | `true` (linear color space の場合) | Unity の色空間設定に追従 |
| wrapMode | Clamp | 視覚的要求なし、デフォルト |
| filterMode | Bilinear | KlakSpout 側での縮小表示品質確保 |
| useMipMap | false | |
| autoGenerateMips | false | |
| width / height | `DisplayInfo.Width/Height` | ミラー送出最初の論理番号の `DisplayInfo` を採用 (R-C) |

## Error Handling

### Error Strategy

本 spec は fail-fast を原則とする。引数検証で発見された契約違反 (null / Destroyed / 無効番号 / 範囲外 Rect) はすべて即座に例外を投げ、内部状態を変更しない (10.1, 10.8)。下位層例外 (`SpoutSenderCreationException`, `IDisplayInfoProvider` 由来例外) はラップせず再伝播する (10.5〜10.7)。Dispose 中の例外のみベストエフォートで飲み込んで継続する (後述)。

### Error Categories and Responses

**Programmer Errors (ArgumentException ファミリ)**:

| Cause | Exception | Notes |
|-------|-----------|-------|
| `camera` / `renderTexture` / `displayInfoProvider` / `spoutSenderStore` が `null` | `ArgumentNullException` | `paramName` を指定 (10.1, 1.5, 1.6, 2.6, 3.5) |
| Unity `==` で Destroyed 判定 | `DestroyedUnityObjectException` | `ArgumentException` 派生 (10.3, 2.7, 3.6) |
| 論理番号が `IDisplayInfoProvider` の有効集合に含まれない | `InvalidDisplayIndexException` | `ArgumentException` 派生 (10.2, 5.3) |
| `ViewportRect` の成分が `[0, 1]` 範囲外 | `ArgumentOutOfRangeException` | `paramName = "viewportRect"` (4.3) |
| `SetViewportRect` が未アサインの Camera に対して呼ばれた | `InvalidOperationException` | スロットが存在しない場合 (4.6) |
| Camera が既に独自 `targetTexture` を持っている状態でミラー検知された | (決定) `InvalidOperationException` ではなく警告ログ + 独自 RT を Texture モードで接続 | 中間 RT を強制生成しない |

**下位層例外**:

- `ISpoutSenderStore` の `SpoutSenderCreationException` → 再伝播 (10.5)。失敗した論理番号のスロットは更新しない (10.8)。
- `IDisplayInfoProvider` の例外 (契約上は投げない方針) → 再伝播 (5.6)。

**Dispose 中の例外**:

- `DisplayAssigner.Dispose` 内の `ISpoutSenderStore.Release(index)` が例外を投げても、残りの論理番号に対する `Release` 呼び出しを継続する (ベストエフォート)。各例外は `Debug.LogError` で記録する (spout-sender-integration Req 5.6 と整合)。
- 中間 RT の `Object.Destroy` が例外を投げた場合も同様に記録し継続。

**Process Flow Visualization**:

```mermaid
flowchart TD
    Start([AssignCamera called]) --> NullCheck{args null?}
    NullCheck -- yes --> ANE[throw ArgumentNullException]
    NullCheck -- no --> DestroyedCheck{camera destroyed?}
    DestroyedCheck -- yes --> DUE[throw DestroyedUnityObjectException]
    DestroyedCheck -- no --> IndexCheck{index valid?}
    IndexCheck -- no --> IDE[throw InvalidDisplayIndexException]
    IndexCheck -- yes --> RectCheck{rect in 0 to 1?}
    RectCheck -- no --> AOR[throw ArgumentOutOfRangeException]
    RectCheck -- yes --> MirrorCheck{same camera exists in other slot?}
    MirrorCheck -- yes --> MirrorPath[MirrorIntermediateManager path]
    MirrorCheck -- no --> NormalPath[ISpoutSenderStore ConnectCamera]
    MirrorPath --> UpdateSlot
    NormalPath --> UpdateSlot
    UpdateSlot --> Done([void])
    MirrorPath -.-> SenderException[SpoutSenderCreationException]
    NormalPath -.-> SenderException
    SenderException --> PropagateNoMutation[no internal state change, rethrow]
```

### Monitoring

- `Debug.LogWarning`: ミラー送出検知時の Editor Play Mode 1 回限り (7.3)。独自 `targetTexture` 検出による中間 RT 回避時。
- `Debug.LogError`: Dispose 中の例外 (ベストエフォート継続)。
- XML ドキュメントコメント: すべての公開 API に事前/事後条件、例外、CameraPath 規則、ミラー送出の振る舞いを記述する (9.6, 9.7, 7.7)。
- EditMode ユニットテストでは、モック `IDisplayInfoProvider` (package-foundation 方針に基づき Tests アセンブリへ配置される `InMemoryDisplayInfoProvider`) とモック `ISpoutSenderStore` を注入して、全例外経路および正常系の内部状態遷移を検証する (11.6)。

## Testing Strategy

### Unit Tests (EditMode)

1. **引数検証**: `AssignCamera(null, 0, null)` → `ArgumentNullException` が投げられる (2.6)。
2. **無効番号検証**: モック `IDisplayInfoProvider` が `[0, 1]` を返す状況で `AssignCamera(camera, 3, null)` → `InvalidDisplayIndexException`、メッセージに `3` と `[0, 1]` が含まれる (5.3, 5.4)。
3. **ViewportRect 範囲検証**: `AssignCamera(camera, 0, new Rect(1.5f, 0, 1, 1))` → `ArgumentOutOfRangeException` (4.3)。
4. **ミラー検知**: 同一 Camera を論理番号 0, 1 に順次アサインすると 1 回目は Camera モード、2 回目で中間 RT 確保 + 両方 Texture モード切替になる。モック `ISpoutSenderStore` が Release → ConnectTexture を期待順序で受ける (7.1)。
5. **Unassign の参照カウント減算**: ミラー送出中の論理番号 1 を Unassign すると中間 RT は残り (refCount=1)、論理番号 0 も Unassign で refCount=0 → RT 破棄 + `Camera.targetTexture` を `null` に戻す (7.6)。
6. **CameraPath 3 規則**: DDoL シーン上の Camera / 加算シーン上の Camera / 同名兄弟の Camera に対して期待される文字列を `CameraPathResolver.Resolve` が返す (9.1〜9.5)。
7. **GetAssignments スナップショット**: 戻り値取得後にアサイン状態を変更しても、以前の戻り値は影響を受けない (8.4)。
8. **Dispose 冪等**: `Dispose()` を複数回呼んでも例外を投げず、`ISpoutSenderStore.Release` は最初の Dispose のみ呼ばれる (11.5)。

### Integration Tests (EditMode with Unity API)

1. **実 `Camera.rect` 反映**: 実 `Camera` を生成し `AssignCamera` で `rect = new Rect(0, 0, 0.5f, 1)` を指定すると `camera.rect` が同値になる (2.3, 4.1)。
2. **targetTexture swap**: 実 Camera のミラー送出検知で `camera.targetTexture` に中間 RT が設定され、全 Unassign で `null` に戻る (7.1, 7.6)。
3. **SceneManagement**: 実際の加算シーンロードを伴う `CameraPathResolver` の動作検証 (9.3, 9.4)。
4. **下位層例外再伝播**: モック `ISpoutSenderStore` が `SpoutSenderCreationException` を投げると `DisplayAssigner` がそのまま再伝播し、内部スロットが変更されていない (10.5, 10.8)。

### Performance/Load (light)

- アサイン API は 60fps 級の高頻度呼び出しを想定しない (D-1 で `IDisplayInfoProvider.GetDisplays()` を毎回呼ぶ方針)。代わりに 100 件の一括アサインが 50ms 以内に完了することを簡易ベンチマーク化する。
- 恒常送信ループ (毎フレーム) は本 spec ではなく `ISpoutSenderStore` 具象 (KlakSpout) に委譲されるため、本 spec のパフォーマンス要件は「アサイン操作の最大レイテンシ」のみ。

## Optional Sections

### Performance & Scalability

- 中間 RT は Camera ごとに 1 つしか確保しないため、同一 Camera を N 個の論理番号にミラー送出しても GPU メモリは 1 フレーム分の RT 容量のみ増える (spout-sender-integration の「台数分 GPU コピー」要件の前段最適化)。
- `AssignmentSlotTable` の `byCamera` 副次インデックスにより、ミラー検知は O(1)。
- `CameraPathResolver` はアサイン時と `GetAssignments` 時にのみ走り、恒常ループでは呼ばれないため、`string.Concat` / 一時リスト生成の GC Alloc は許容する。

### Security Considerations

- 本 spec は認証 / 外部通信を扱わない。セキュリティ上の新規考慮点なし。

## Supporting References

- `package-foundation/requirements.md` Req 6 (`IDisplayAssigner`), Req 7 (`AssignmentRecord`), Req 10 (ピュア C#), D-3 / D-6 / D-7 (CameraPath 基本規則と委譲)。
- `display-info-provider/requirements.md` Req 1 (列挙 API), Req 2 (論理番号), Req 5 (再列挙追従)。
- `spout-sender-integration/requirements.md` Req 3 (Camera モード), Req 4 (Texture モード), Req 5 (ライフサイクル), Req 8 (R8G8B8A8 UNorm), D-3 / D-4 (ミラー送出許可 / `SpoutSenderCreationException`)。
- `Docs/runtime-display-selector-requirements.md` FR-02 / FR-03 / FR-05 / FR-06 / 4.4 (コアロジック層) / 6.3 (保守性)。
- Unity URP カメラスタックの振る舞い (Base Camera の `targetTexture` がスタック全体の合流先になる仕様) — URP 公式ドキュメント参照。

### Risk Resolutions (R-A〜R-D)

- **R-A (中間 RT 責務)**: 本設計で「中間 RT のオーナーは `DisplayAssigner` 配下の `MirrorIntermediateManager`」と明確化。`ISpoutSenderStore` は RT を受け取るだけで所有権を持たない。Camera の描画タイミング制御は `Camera.targetTexture` swap のみで、CameraEvent は購読しない (URP の通常レンダーループに任せる)。
- **R-B (兄弟インデックス揺れ)**: 本 spec では XML doc 注意喚起のみ (9.7)。Prefab GUID 併用等の代替識別は後続の永続化 spec で `AssignmentRecord` 拡張として検討可能。
- **R-C (中間 RT 解像度ポリシー)**: 「最初にミラー化された論理番号の `DisplayInfo.Width/Height` を採用し、リサイズしない」と pin (Data Models)。後続アサインで異解像度が望まれる場合は Unassign → Assign で再構築する運用。
- **R-D (Dispose 連動)**: 本設計で「`DisplayAssigner.Dispose` は `ISpoutSenderStore.Dispose` を呼ばない」と pin。代わりに全スロットに対する `Release(index)` 呼び出しと中間 RT の解放のみを行う。`ISpoutSenderStore` のオーナーシップは Facade / 外部呼び出し元に留保する。
