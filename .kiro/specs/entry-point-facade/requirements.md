# Requirements Document

## Project Description (Input)
RuntimeDisplaySelector パッケージの「エントリポイント Prefab + MonoBehaviour Facade」を実装する。これまでの 5 spec で整備された抽象 (`package-foundation`) および具象 (`display-info-provider` / `spout-sender-integration` / `display-assignment` / `assignment-persistence`) を束ね、ユーザーがシーン上に 1 つの Prefab を配置するだけで本パッケージの機能が有効となる単一のエントリポイントを提供する。

含める範囲:
- Facade MonoBehaviour クラス (例: `RuntimeDisplaySelector`) の提供
- 本 Facade を搭載する Prefab アセット (UPM パッケージ内配布)
- Facade の `Awake()` における具象インスタンス化 (display-info-provider / spout-sender-integration / display-assignment / assignment-persistence の各具象を内部で `new` する; spout-sender-integration D-8 と整合)
- Static アクセサ `RuntimeDisplaySelector.Current` (未配置時は `null`) を介したグローバルアクセス (FR-13)
- 多重配置検知 (`Awake()` / `OnEnable()` で同型の他インスタンスを検出、自動破棄または例外を設定で選択。FR-13)
- Inspector から操作可能な設定 (初期アサインリスト、SenderNamingPolicy プリフィックス、JSON 保存先パス、自動復元フラグ、多重配置時の挙動) (FR-11)
- Inspector 操作と API の等価性保証 (FR-11)
- Inspector 上でのディスプレイ一覧表示 (読み取り専用、`IDisplayInfoProvider` 経由) (FR-11)
- 自動復元の起動タイミング制御 (FR-08 / assignment-persistence D-13)
- OnDestroy / OnDisable での Dispose チェーン (下位層の `IDisposable` 呼び出し)

含めない範囲:
- 各具象実装そのもの (他 spec の責務)
- サンプルシーン・サンプルスクリプト (samples-and-docs spec の責務)
- 受信側アプリ (OBS / TouchDesigner) の設定
- GUI ベースの包括的設定画面 (親要求定義書 2.2 スコープ外)

関連する親要求定義書: `Docs/runtime-display-selector-requirements.md` の FR-10 (API ファースト提供形態の Facade 部分), FR-11 (Inspector 操作との等価性), FR-13 (多重配置検知), 4.2 アーキテクチャ方針, 4.4 レイヤ構成。
依存する spec: `package-foundation`, `display-info-provider`, `spout-sender-integration`, `display-assignment`, `assignment-persistence` の全 5 spec。

## Requirements

## Introduction
本 spec は RuntimeDisplaySelector パッケージの「エントリポイント Prefab + MonoBehaviour Facade」の整備を目的とする。これまでに整備された 5 spec (`package-foundation`, `display-info-provider`, `spout-sender-integration`, `display-assignment`, `assignment-persistence`) で定義された抽象と具象を束ね、ユーザーがシーン上に 1 つの Prefab を配置するだけで本パッケージの全機能 (ディスプレイ列挙 / Camera・RenderTexture アサイン / Spout 送出 / JSON 永続化) が有効になる単一のエントリポイントを提供する。

親要求定義書 `Docs/runtime-display-selector-requirements.md` の FR-10 (API ファーストの提供形態の Facade 部分)、FR-11 (Inspector 操作と API の等価性)、FR-13 (多重配置検知)、4.2 アーキテクチャ方針 (Facade + Composition + エントリポイント多重配置の明示的禁止)、4.4 レイヤ構成図の「Prefab + MonoBehaviour (Facade)」レイヤに位置付ける。本 Facade は MonoBehaviour を継承するが、コアロジックは `package-foundation` Req 10 のピュア C# 原則を維持したまま内部的に具象インスタンスへ委譲する構造を取る。

本 spec は「5 spec の統合点」であり、自身は新しい抽象や具象アルゴリズムを導入しない。Facade は (1) 具象の構築・ライフサイクル管理、(2) Inspector 設定と API の等価な反映、(3) 多重配置検知、(4) 自動復元の起動タイミング制御、(5) Dispose チェーンの起動、の 5 点を担う。各具象実装そのもの、サンプルシーン、受信側手順は明確に out of scope とする。

## Boundary Context

- **In scope**:
  - Facade MonoBehaviour クラス (仮称 `RuntimeDisplaySelector`、正式名は設計フェーズで確定) の提供
  - Facade を搭載する Prefab アセットの UPM パッケージ内配布 (`Runtime/Prefabs/` 等、正式配置は設計フェーズで確定)
  - `Awake()` における具象インスタンス化 (`IDisplayInfoProvider` / `ISpoutSenderStore` / `IDisplayAssigner` / `IAssignmentStore` の各具象を `new` し、コンストラクタ注入で依存を解決する)
  - Static アクセサ `RuntimeDisplaySelector.Current` の提供 (未配置時は `null`、FR-13)
  - 多重配置検知 (`Awake()` / `OnEnable()` で同型の他インスタンスを検出し、「自動破棄」または「例外」のいずれかの挙動を設定で選択、FR-13)
  - Inspector 設定項目 (初期アサインリスト、SenderNamingPolicy プリフィックス、JSON 保存先パス、自動復元フラグ、自動復元タイミング、多重配置時挙動) の提供 (FR-11)
  - Inspector 操作と API の等価性保証 (Inspector で設定可能な項目はすべて API 経由でも同値設定できる、FR-11)
  - Inspector 上のディスプレイ一覧の読み取り専用表示 (Editor-only。実行時一覧は `IDisplayInfoProvider` 経由で取得可能) (FR-11)
  - 自動復元の起動タイミング制御 (`Awake` 直後 / `Start` / 手動 のいずれかを選択、`assignment-persistence` D-13 の制御責務を Facade 側で実装)
  - `OnDisable` / `OnDestroy` における Dispose チェーン (`IDisplayAssigner` / `ISpoutSenderStore` / `IAssignmentStore` / `IDisplayInfoProvider` の `IDisposable` 実装を持つものの解放、`display-assignment` Req 11.5 / `spout-sender-integration` Req 5.5 と整合)
  - アクセサ API (`DisplayInfoProvider` / `Assigner` / `SenderStore` / `AssignmentStore` へのゲッタ) を通じた下位層の公開 (Facade 経由で下位層抽象に直接アクセスできる経路の提供)
  - ピュア C# 原則の境界維持 (Facade は MonoBehaviour だが、下位層はすべてピュア C# / 抽象経由で保持される)
- **Out of scope**:
  - `IDisplayInfoProvider` 具象 (`display-info-provider` spec の責務)
  - `ISpoutSenderStore` 具象 (`spout-sender-integration` spec の責務)
  - `IDisplayAssigner` 具象 (`display-assignment` spec の責務)
  - `IAssignmentStore` 具象 (`assignment-persistence` spec の責務)
  - CameraPath 生成規則の定義 (`display-assignment` Req 9 の責務)
  - JSON スキーマおよびファイル I/O の具体実装 (`assignment-persistence` Req 2 / Req 3 / Req 4 の責務)
  - Win32 API を用いたディスプレイ列挙 (`display-info-provider` spec の責務)
  - KlakSpout を呼び出す Spout センダーラッパー内部 (`spout-sender-integration` spec の責務)
  - サンプルシーン、サンプルスクリプト、Prefab 以外のアセット (`samples-and-docs` spec の責務)
  - 受信側アプリ (OBS Studio / TouchDesigner) のセットアップ手順 (`samples-and-docs` spec の責務)
  - GUI ベースの包括的設定画面 (親要求定義書 2.2 スコープ外)
  - 非同期 API (`async`/`await`) の提供 (v0.1.0 では同期 API のみ)
  - 複数 Facade インスタンスを用いたディスプレイグループの独立制御 (多重配置は禁止、将来要件)
- **Adjacent expectations**:
  - `package-foundation` spec が `IDisplayInfoProvider` / `ISpoutSenderStore` / `IDisplayAssigner` / `IAssignmentStore` の各抽象を Runtime アセンブリに提供している (Req 4 / Req 5 / Req 6 / Req 7)
  - `display-info-provider` spec の `Win32DisplayInfoProvider` (仮称) 具象が Runtime アセンブリに存在し、本 Facade から `new` 可能である (Req 1)
  - `spout-sender-integration` spec の `KlakSpoutSenderStore` (仮称) 具象が Runtime アセンブリに存在し、本 Facade が `Awake()` で `new KlakSpoutSenderStore()` する (同 D-8 / Req 12.1)
  - `display-assignment` spec の `DisplayAssigner` (仮称) 具象が `IDisplayInfoProvider` / `ISpoutSenderStore` のコンストラクタ注入を受ける (同 Req 1.4)
  - `assignment-persistence` spec の `JsonAssignmentStore` (仮称) 具象が `IDisplayAssigner` / `IDisplayInfoProvider` のコンストラクタ注入を受け、Restore API を公開する (同 Req 1.4 / Req 6)
  - `assignment-persistence` D-13 により、自動復元タイミング制御は Store ではなく Facade 側の責務である (Facade がフラグを保持し、起動タイミングで Restore API を呼ぶ)
  - `display-assignment` D-11 のミラー送出中間 RT 方式、および `spout-sender-integration` D-6 の `DontDestroyOnLoad` 下 GameObject 管理は、本 Facade の通常ライフサイクルで破綻しないものとする (シーン切替で下位層は維持されるため、Facade 自身の `DontDestroyOnLoad` 扱いを本 spec で決定する)

## Open Questions and Decisions (Dig)

以下は上流 5 spec から自然に導出可能な決定を先行して pin し、ユーザーによる検証のみで dig フェーズを短縮するための初期決定表である。各決定はユーザー承認時に修正・追加可能。

| ID | トピック | 決定 | 根拠 | リスク |
| --- | --- | --- | --- | --- |
| D-1 | Facade クラス名 | 仮称 `RuntimeDisplaySelector` (正式名は設計フェーズで確定)。MonoBehaviour を継承し、`Hidano.RuntimeDisplaySelector` 名前空間 (package-foundation Req 3) 配下に配置 | 親要求定義書 4.2 の Facade 命名例および `RuntimeDisplaySelector.Current` static アクセサ (FR-13) と整合 | 低 |
| D-2 | Prefab 配置 | UPM パッケージ内 `Runtime/Prefabs/RuntimeDisplaySelector.prefab` として配布。`Runtime/Resources/` は採用せず Resources ロードに依存しない (Resources は UPM 配布と相性が悪く、ビルド時肥大化する懸念があるため) | Unity 推奨の Prefab 直参照方式と整合。利用者は Project ウィンドウから Prefab を直接シーンへドラッグ配置する運用 | 低 |
| D-3 | 具象型の依存注入方針 | Facade は 4 つの具象 (`Win32DisplayInfoProvider` / `KlakSpoutSenderStore` / `DisplayAssigner` / `JsonAssignmentStore`) を `Awake()` で直接 `new` する (spout-sender-integration D-8 の拡張適用)。DI フレームワーク (Zenject / VContainer 等) は使用しない | 利用者が Prefab 配置のみで動作する簡便性を最優先 (spout-sender-integration D-8 と整合)。DI 置換が必要な高度利用者は Facade を継承または `new` せず下位層 API を直接利用できる | 中: 具象型との結合が発生するが、抽象経由の依存注入経路は `protected virtual` なファクトリメソッド (D-4) で差し替え可能にする |
| D-4 | テスト / 拡張のための具象差し替え | Facade は 4 つの `protected virtual` ファクトリメソッド (`CreateDisplayInfoProvider()` / `CreateSenderStore()` / `CreateAssigner(info, sender)` / `CreateAssignmentStore(assigner, info)`) を公開し、継承クラスで差し替え可能とする。既定実装は D-3 の具象を返す | テストでは継承クラスでモック具象を返せる。DI フレームワーク利用者は Facade 継承で実装を差し替え可能。抽象境界 (package-foundation Req 10) を維持しつつ柔軟性を確保 | 低 |
| D-5 | Static アクセサ `Current` の型 | `public static RuntimeDisplaySelector Current { get; private set; }` とし、`Awake()` で `this` を代入、`OnDestroy()` で `null` に戻す (多重配置時は 2 つ目を即破棄するため上書きされない、see D-8) | FR-13 の「未配置時は null を返す」契約と整合。MonoBehaviour が Destroy されれば Unity `==` 演算子の fake null で自然に null 判定可能 | 低 |
| D-6 | 多重配置時の挙動既定値 | Inspector の `DuplicateInstanceBehavior` 列挙 (仮称) の既定値は `DestroyNewInstance` (2 つ目以降を自動破棄しつつ `Debug.LogWarning` を出力)。もう 1 つの選択肢は `ThrowException` (`InvalidOperationException` を即時 throw) | 親要求定義書 FR-13 の「推奨デフォルト: 自動破棄 + 警告ログ」と整合 | 低 |
| D-7 | 多重配置検知のタイミング | `Awake()` のみで検知する (`OnEnable()` では行わない)。Awake で `Current != null && Current != this` を判定し、既存インスタンスがある場合は D-6 の設定に従って本インスタンスを処理する | FR-13 の条件 (「`Awake()` または `OnEnable()` のタイミングで検査」) を最も早いタイミング 1 箇所に絞る。`OnEnable` 多重発火で誤検知する可能性を排除する | 低 |
| D-8 | 多重配置時に自動破棄される側 | 「2 つ目以降 (後から Awake された側)」を破棄する。既存の `Current` は維持される | 親要求定義書 FR-13 の「新たに配置されたインスタンスを自動で破棄」と一致。既存 Facade の下位層ライフサイクル (`DontDestroyOnLoad` 下の SpoutSender GameObject 等) を壊さない | 低 |
| D-9 | 自動復元タイミングの選択肢 | `AutoRestoreTiming` 列挙 (仮称) を提供し、`None` (復元しない)、`AfterAwake` (Awake 直後)、`AfterStart` (Start で復元) の 3 値を持つ。既定値は `AfterStart`。手動復元モードは `None` + 明示的 `RestoreAssignments()` API 呼び出しに相当 | `Awake` 直後は他 MonoBehaviour の Awake 順序が未確定なため、通常は `Start` が安全。`AfterAwake` は高速起動要件がある利用者向け。assignment-persistence D-13 の Facade 側制御責務と整合 | 中: Unity の Awake / Start 発火順序はランタイム環境で揺れる可能性があるため、XML doc に「Camera の Awake 完了が前提」である旨を明記する |
| D-10 | Facade の `DontDestroyOnLoad` 扱い | 既定では `DontDestroyOnLoad` に移動しない (Facade は通常シーンに 1 つ配置される前提)。Inspector フラグ `PersistAcrossScenes` (仮称、既定 false) で true に設定された場合のみ `Awake()` で `DontDestroyOnLoad(gameObject)` を呼ぶ | spout-sender-integration D-6 により、SpoutSender 管理 GameObject は既に `DontDestroyOnLoad` 下に維持される。Facade 自身を `DontDestroyOnLoad` 下にする必要性は利用者シナリオ依存であり、既定 false でシーン切替時は新シーンの Facade に置き換わる | 中: Facade が消えた時、下位層 (Assigner / SenderStore) の Dispose が OnDestroy で走る。シーン切替で下位層も破棄したい運用と、維持したい運用が分岐する。XML doc で「PersistAcrossScenes=true 時は明示的 Dispose が必要」である旨を注意喚起する |
| D-11 | Inspector 初期アサインの型 | `InitialAssignments: List<InitialAssignmentEntry>` (仮称 serializable struct) を Inspector フィールドとして提供。各要素は `Camera camera`, `int displayIndex`, `bool useViewportRect`, `Rect viewportRect` の 4 フィールドを持つ。`useViewportRect == false` の場合は Rect 未指定と等価 (display-assignment D-8 の nullable Rect? 扱い) | Inspector はジェネリック型や nullable 型を扱いにくいため `bool + Rect` のフラグ付き表現を採用。Rect の `x/y/w/h` は Unity Inspector が自動対応 | 低 |
| D-12 | Inspector 設定と API の等価性パターン | Facade の各 Inspector フィールドは `[SerializeField] private` として保持し、対応する public プロパティ (getter + setter) を提供する。setter は setter 経由で設定が変更された場合に即時下位層へ伝播する (例: `SenderNamingPolicy` の変更時は以降のセンダー生成に反映される) | FR-11 の Inspector / API 等価性を property による双方向 bind で担保 | 中: Runtime 中に Inspector 値が変更された場合の下位層への反映タイミング (Play Mode 中に Inspector を直接編集するケース) は XML doc で「基本的に Awake 前の設定を想定」と明示する |
| D-13 | Inspector ディスプレイ一覧表示 | Editor-only の `CustomEditor` (仮称 `RuntimeDisplaySelectorEditor`) を `Editor/` アセンブリに配置し、`OnInspectorGUI` で `IDisplayInfoProvider` を一時的に `new` してディスプレイ列挙結果を読み取り専用に表示する。Play Mode 中は Facade の `Current.DisplayInfoProvider` から取得する | FR-11「現在のディスプレイ一覧表示 (読み取り専用)」と整合。Editor / Runtime 両方で機能するため、Editor-only コードは Editor アセンブリに分離 (package-foundation Req 2 準拠) | 低 |
| D-14 | Dispose チェーンの順序 | `OnDestroy()` で (1) `JsonAssignmentStore` の Dispose (もしあれば) → (2) `DisplayAssigner.Dispose()` → (3) `KlakSpoutSenderStore.Dispose()` → (4) `Win32DisplayInfoProvider.Dispose()` (もしあれば) の順で呼び出す。各 Dispose 呼び出しは try/catch でログ出力のみ行い、次の Dispose に進む (連鎖中断を避ける) | 依存方向 (Store → Assigner → SenderStore → InfoProvider の順で参照されている) の逆順で解放する。display-assignment Req 11.5 および spout-sender-integration Req 5.5 / Req 5.6 と整合 | 低 |
| D-15 | OnDisable の扱い | `OnDisable()` では Dispose を呼ばない (一時無効化時にセンダーを破棄すると再有効化コストが高い)。Dispose は `OnDestroy()` でのみ実行する | Unity の `OnDisable` は Destroy 前にも呼ばれるため Dispose すると二重解放になる。`OnDisable` での挙動は「送出一時停止」の将来要件として残すが、v0.1.0 では何もしない | 低 |
| D-16 | 自動アサイン適用のタイミング (InitialAssignments) | `Awake()` では適用せず、自動復元タイミング (D-9) と同じタイミングで InitialAssignments を適用する。JSON 復元が成功した場合は InitialAssignments を適用しない (復元値を優先)。JSON がない / 復元が既定状態だった場合 (`RestoreResult.LoadedFromDefaultState == true` または `AppliedCount == 0`) のみ InitialAssignments を適用する | 「現場運用で JSON 保存値があればそれを優先、初回起動時のみ Inspector 初期値を使う」方針と整合 (親要求定義書 5.4 の永続化方針)。重複適用による予期しない上書きを回避 | 中: `RestoreResult` の `LoadedFromDefaultState` を判定に使うため assignment-persistence D-12 / Req 6.5 の契約に依存する |
| D-17 | 下位層へのアクセサ | Facade は下位層への read-only プロパティを公開する: `IDisplayInfoProvider DisplayInfoProvider { get; }`, `ISpoutSenderStore SenderStore { get; }`, `IDisplayAssigner Assigner { get; }`, `IAssignmentStore AssignmentStore { get; }`。いずれも抽象型で返し、具象型は公開しない | 利用者が Facade 経由で下位層の全機能にアクセスできるようにする (FR-10 API ファーストと整合)。抽象経由により代替実装への切替を破壊しない (package-foundation Req 5.5 / Req 10) | 低 |
| D-18 | `RuntimeDisplaySelector.Current` の値更新セマンティクス | `Awake()` で `Current == null` の場合に `Current = this` を代入、`OnDestroy()` で `Current == this` の場合のみ `Current = null` に戻す (他のインスタンスが `Current` を持っている場合は何もしない) | 多重配置時に既存 `Current` が自分でないときに自分の OnDestroy で null 化すると、正規 Facade まで失われる事故を防ぐ | 低 |

## Requirements

### Requirement 1: Facade MonoBehaviour クラスの提供 (FR-10 Facade 部分 / 4.2 アーキテクチャ方針)
**Objective:** As 本パッケージ利用者, I want シーンに 1 つ配置するだけで全機能が有効になる Facade MonoBehaviour, so that 親要求定義書 4.2 の「Facade + Composition + エントリポイント多重配置の明示的禁止」方針に従って API ファーストの単一エントリポイントが提供される。

**Traceability:** 親要求定義書 FR-10 / 4.2 (Facade + Composition) / 4.4 (Prefab + MonoBehaviour レイヤ) / package-foundation Req 2 / Req 3 / Req 10 / D-1。

#### Acceptance Criteria
1. The Runtime Display Selector Facade shall provide a 具象 MonoBehaviour クラス (仮称 `RuntimeDisplaySelector`、正式名は設計フェーズで確定、see D-1) that inherits from `UnityEngine.MonoBehaviour`.
2. The Runtime Display Selector Facade shall place the Facade クラスを `Hidano.RuntimeDisplaySelector` 名前空間 (またはそのサブ名前空間) 配下に配置する (`package-foundation` Req 3 準拠).
3. The Runtime Display Selector Facade shall place the Facade クラスのソースコードを Runtime アセンブリ (`Runtime/` 配下) に配置する (`package-foundation` Req 2 準拠).
4. The Runtime Display Selector Facade shall not define any 新しい抽象インターフェース または共通データモデル within this spec (抽象定義は `package-foundation` spec の責務、本 Facade は既存抽象を利用するのみ).
5. The Runtime Display Selector Facade shall expose public API operations (Inspector 操作と等価な setter / メソッド) that 内部的に下位層の `IDisplayAssigner` / `IAssignmentStore` / `ISpoutSenderStore` / `IDisplayInfoProvider` へ委譲する.
6. The Runtime Display Selector Facade shall not implement 下位層の具象ロジック (ディスプレイ列挙 / Spout センダー生成 / アサイン操作 / JSON 永続化) を直接 Facade クラス内に記述しない (各責務は既存 spec の具象に委譲する).

### Requirement 2: Prefab アセットの UPM パッケージ内配布 (FR-10 Prefab 配布)
**Objective:** As Unity Editor 上でシーンに 1 クリック配置したい利用者, I want 本 Facade を搭載した Prefab アセットがパッケージ内に同梱されていること, so that UPM 経由で本パッケージを導入した直後に Project ウィンドウから Prefab をドラッグ配置できる。

**Traceability:** 親要求定義書 FR-10 / 6.4 (配布形態) / package-foundation Req 11 (配布レイアウト) / D-2。

#### Acceptance Criteria
1. The Runtime Display Selector Facade shall ship a Prefab アセット (仮称 `RuntimeDisplaySelector.prefab`、正式名は設計フェーズで確定) that has the Facade MonoBehaviour (Requirement 1) attached to its root `GameObject`.
2. The Runtime Display Selector Facade shall place the Prefab アセットを UPM パッケージ内の `Runtime/Prefabs/` ディレクトリ (または設計フェーズで合意した同等のパッケージ内パス) に配置する (see D-2).
3. The Runtime Display Selector Facade shall not rely on `Runtime/Resources/` or `Resources.Load` for the Prefab 取得 (Resources 方式はビルド時肥大化および UPM 配布との相性から採用しない、see D-2).
4. When Unity Package Manager が本パッケージを解決する, the Runtime Display Selector Facade shall expose the Prefab アセットが Project ウィンドウ上で `Packages/com.hidano.runtime-display-selector/Runtime/Prefabs/` 配下に表示される状態とする.
5. The Runtime Display Selector Facade shall ensure that the Prefab 配置直後の Inspector フィールド (Requirement 9 / Requirement 10) が妥当な既定値を持つ (初期アサインリスト: 空、SenderNamingPolicy プリフィックス: `SenderNamingPolicy` の既定値、自動復元タイミング: `AfterStart` see D-9、多重配置時挙動: `DestroyNewInstance` see D-6) so that 追加設定なしで最小動作が可能となる.
6. The Runtime Display Selector Facade shall not ship 追加のサンプル Prefab or サンプルアセット (サンプルは `samples-and-docs` spec の責務).

### Requirement 3: `Awake()` における具象インスタンスの自動構築 (spout-sender-integration D-8 の拡張適用)
**Objective:** As 利用者が DI セットアップを意識せずに Prefab 配置だけで動作させたい開発者, I want Facade が `Awake()` で必要な 4 つの具象 (`IDisplayInfoProvider` / `ISpoutSenderStore` / `IDisplayAssigner` / `IAssignmentStore`) を自動構築して内部に保持すること, so that `spout-sender-integration` D-8 で pin された「Facade が `Awake()` で自動 `new` する」契約がパッケージ全体の統一原則として確立される。

**Traceability:** 親要求定義書 FR-10 / 4.2 (Composition) / display-info-provider Req 1 / Req 10 / spout-sender-integration Req 12 / D-8 / display-assignment Req 1.4 / assignment-persistence Req 1.4 / D-17 / package-foundation Req 10 / D-3 / D-4。

#### Acceptance Criteria
1. When the Runtime Display Selector Facade の `Awake()` が発火する, the Runtime Display Selector Facade shall construct an `IDisplayInfoProvider` 具象 (`display-info-provider` spec が提供する `Win32DisplayInfoProvider` 仮称) by invoking a `protected virtual CreateDisplayInfoProvider()` factory method whose 既定実装は 当該具象を `new` する (see D-3, D-4).
2. When the Runtime Display Selector Facade の `Awake()` が発火する, the Runtime Display Selector Facade shall construct an `ISpoutSenderStore` 具象 (`spout-sender-integration` spec が提供する `KlakSpoutSenderStore` 仮称) by invoking a `protected virtual CreateSenderStore()` factory method whose 既定実装は 当該具象を `new` する (`spout-sender-integration` D-8 / Req 12.1 と整合、see D-3, D-4).
3. When the Runtime Display Selector Facade の `Awake()` が発火する, the Runtime Display Selector Facade shall construct an `IDisplayAssigner` 具象 (`display-assignment` spec が提供する `DisplayAssigner` 仮称) by invoking a `protected virtual CreateAssigner(IDisplayInfoProvider, ISpoutSenderStore)` factory method whose 既定実装は 上記 Requirement 3.1 / 3.2 で構築した具象をコンストラクタ注入して 当該具象を `new` する (`display-assignment` Req 1.4 と整合、see D-3, D-4).
4. When the Runtime Display Selector Facade の `Awake()` が発火する, the Runtime Display Selector Facade shall construct an `IAssignmentStore` 具象 (`assignment-persistence` spec が提供する `JsonAssignmentStore` 仮称) by invoking a `protected virtual CreateAssignmentStore(IDisplayAssigner, IDisplayInfoProvider)` factory method whose 既定実装は 上記 Requirement 3.1 / 3.3 で構築した具象をコンストラクタ注入して 当該具象を `new` する (`assignment-persistence` Req 1.4 / D-17 と整合、see D-3, D-4).
5. The Runtime Display Selector Facade shall perform the 4 つのファクトリメソッド呼び出しを (1) `CreateDisplayInfoProvider` → (2) `CreateSenderStore` → (3) `CreateAssigner` → (4) `CreateAssignmentStore` の順序で実行する (下流依存は上流具象をコンストラクタ注入で必要とするため).
6. If いずれかのファクトリメソッドが `null` を返した場合, then the Runtime Display Selector Facade shall throw `InvalidOperationException` in `Awake()` and shall not proceed to 後続のファクトリ呼び出しおよび Start / 自動復元処理 (契約違反のプログラミングエラーとして扱う).
7. If いずれかのファクトリメソッドが 例外を伝播させた場合, then the Runtime Display Selector Facade shall let the exception propagate out of `Awake()` without catching it (fail-fast; `spout-sender-integration` D-2 / `display-assignment` D-3 / `assignment-persistence` D-17 の fail-fast 方針と整合).
8. The Runtime Display Selector Facade shall not use any DI フレームワーク (Zenject, VContainer 等) or `Resources.Load` for 具象の解決 (see D-3).

### Requirement 4: Static アクセサ `RuntimeDisplaySelector.Current` (FR-13 グローバルアクセス)
**Objective:** As グローバルアクセスで Facade を参照したい利用者, I want `RuntimeDisplaySelector.Current` という static プロパティ, so that 親要求定義書 FR-13 の「`static` アクセサにより、有効化されている唯一のエントリポイント MonoBehaviour を返す。未配置時は `null` を返す」契約が満たされる。

**Traceability:** 親要求定義書 FR-13 / 4.2 (エントリポイント多重配置の禁止) / D-5 / D-18。

#### Acceptance Criteria
1. The Runtime Display Selector Facade shall provide a `public static` プロパティ (仮称 `Current`、正式名は設計フェーズで確定) whose 戻り値型は Facade クラス自身の型 (`RuntimeDisplaySelector` 仮称) である (see D-1, D-5).
2. When no Facade インスタンスがシーン上で有効化されていない, the Runtime Display Selector Facade shall return `null` from `Current` (FR-13 準拠).
3. When a Facade インスタンスが `Awake()` を完了する, the Runtime Display Selector Facade shall set `Current` to `this` provided that `Current == null` at that moment (see D-18).
4. When a Facade インスタンスが `OnDestroy()` を実行する, the Runtime Display Selector Facade shall set `Current` to `null` if and only if `Current == this` at that moment (see D-18). If `Current != this`, then the Facade shall leave `Current` unchanged.
5. The Runtime Display Selector Facade shall expose `Current` as `public static` with `private` (or `private protected`) setter so that 外部コードから `Current` を任意に上書きされない.
6. The Runtime Display Selector Facade shall not cache the previous `Current` value across シーン遷移 (D-10 に従い既定では `DontDestroyOnLoad` しないため、シーン切替で前の Facade は Destroy され、新シーンの Facade が Awake で `Current` を再設定する).

### Requirement 5: 多重配置検知 (FR-13)
**Objective:** As 同種 Facade の意図しない多重配置による下位層の重複初期化を防ぎたい開発者, I want Awake での多重配置検知と設定可能なフォールバック挙動, so that 親要求定義書 FR-13 の「多重配置を検知し、自動破棄または例外のいずれかを設定で選択」契約が確実に機能する。

**Traceability:** 親要求定義書 FR-13 / 4.2 (多重配置の明示的禁止) / D-6 / D-7 / D-8。

#### Acceptance Criteria
1. When the Runtime Display Selector Facade の `Awake()` が発火する, the Runtime Display Selector Facade shall check whether `Current != null && Current != this` であるかを判定する (see D-7).
2. The Runtime Display Selector Facade shall expose an Inspector / API 設定項目 `DuplicateInstanceBehavior` (仮称) whose 値は `DestroyNewInstance` または `ThrowException` の列挙型 (仮称) であり、既定値は `DestroyNewInstance` とする (see D-6).
3. If 多重配置が検知され (Requirement 5.1) かつ `DuplicateInstanceBehavior == DestroyNewInstance` である場合, then the Runtime Display Selector Facade shall destroy the 新たにAwake された自身 (`Destroy(gameObject)` または `Destroy(this)`) and shall emit `Debug.LogWarning` 1 件 indicating 多重配置が検知された旨、および既存インスタンスの `Current` が維持される旨 (see D-6, D-8).
4. If 多重配置が検知され (Requirement 5.1) かつ `DuplicateInstanceBehavior == ThrowException` である場合, then the Runtime Display Selector Facade shall throw `InvalidOperationException` from `Awake()` with a 説明的メッセージ (多重配置が検知されたこと、既存 `Current` のシーン位置ヒント等).
5. If 多重配置が検知された (Requirement 5.1) 場合, then the Runtime Display Selector Facade shall not perform 下位層の具象構築 (Requirement 3) on 自身 (破棄される側 / 例外を投げる側のいずれにおいても、自分の下位層は初期化しない).
6. The Runtime Display Selector Facade shall perform 多重配置検知を `Awake()` タイミングでのみ実施し、`OnEnable()` での再検知は行わない (see D-7).
7. The Runtime Display Selector Facade shall document (XML ドキュメントコメントで) that 多重配置検知は Facade MonoBehaviour 自身にのみ適用され、`package-foundation` Req 10 のコアロジック (具象 `DisplayAssigner` 等) には多重インスタンス化制約を課さない旨を明記する (親要求定義書 4.2 および FR-13 の方針と整合).

### Requirement 6: 自動復元タイミング制御 (assignment-persistence D-13 / FR-08)
**Objective:** As Inspector フラグ 1 つで自動復元を制御したいパッケージ利用者, I want `Awake` 直後 / `Start` / 手動 の 3 択でタイミングを選択できる設定, so that `assignment-persistence` D-13 で Facade 側の責務とされた「自動復元の起動タイミング制御」が本 spec で実装される (FR-08)。

**Traceability:** 親要求定義書 FR-08 / assignment-persistence Req 6 / D-13 / D-12 (`RestoreResult`) / Req 3 (既定パス) / 本 spec D-9。

#### Acceptance Criteria
1. The Runtime Display Selector Facade shall expose an Inspector / API 設定項目 `AutoRestoreTiming` (仮称) whose 値は列挙型 (仮称) の `None` / `AfterAwake` / `AfterStart` のいずれかであり、既定値は `AfterStart` とする (see D-9).
2. When `AutoRestoreTiming == AfterAwake`, the Runtime Display Selector Facade shall invoke `IAssignmentStore.Restore(...)` (assignment-persistence Requirement 6.1) from `Awake()` immediately after Requirement 3 の具象構築が完了したタイミングで呼び出す.
3. When `AutoRestoreTiming == AfterStart`, the Runtime Display Selector Facade shall invoke `IAssignmentStore.Restore(...)` from Unity `Start()` callback (Awake では呼ばない).
4. When `AutoRestoreTiming == None`, the Runtime Display Selector Facade shall not invoke `IAssignmentStore.Restore(...)` automatically; 利用者が `RestoreAssignments()` 公開 API (Requirement 7.1) を呼ぶまで復元は実行されない.
5. When 自動復元が発火される (Requirement 6.2 / 6.3), the Runtime Display Selector Facade shall pass the JSON 保存先パス設定 (Requirement 9.3) を `IAssignmentStore.Restore(...)` API の optional パス引数として渡す (設定が空文字列 / null の場合は既定パスが `IAssignmentStore` 側で使用される、`assignment-persistence` Req 3.2 / D-4 と整合).
6. If 自動復元中に `IAssignmentStore.Restore(...)` が例外を伝播させた場合, then the Runtime Display Selector Facade shall catch the exception and emit `Debug.LogError` 1 件 with exception 詳細, and shall not abort `Awake()` / `Start()` (起動を継続する、FR-08 の「既定状態で起動を継続」と整合).
7. The Runtime Display Selector Facade shall document (XML ドキュメントコメントで) that `AfterAwake` は他 MonoBehaviour の Awake 順序が未確定であるため Camera の生成が Facade より前に完了している必要がある旨を明記する (see D-9).

### Requirement 7: Inspector 設定項目と API の等価性 (FR-11)
**Objective:** As スクリプトからの自動設定と Inspector 手編集の双方で等価な効果を得たい利用者, I want Inspector に現れる全設定項目が API 経由でも同値設定可能であり、逆も成立すること, so that 親要求定義書 FR-11 の「Inspector 上で行える操作は、すべて API からも等価に行えるものとする」が確実に満たされる。

**Traceability:** 親要求定義書 FR-10 / FR-11 / spout-sender-integration Req 6.3 / assignment-persistence Req 3.2 / display-assignment Req 2 / Req 3 / Req 6 / package-foundation Req 8 / 本 spec D-12。

#### Acceptance Criteria
1. The Runtime Display Selector Facade shall expose the 以下の設定項目を いずれも (a) `[SerializeField]` private フィールドとして Inspector に表示し、(b) public プロパティ (getter + setter) として API 経由で読み書き可能とする (see D-12):
    - 初期アサインリスト (`InitialAssignments`, 型は Requirement 9 参照)
    - Spout センダー名ポリシー (`SenderNamingPolicy` 型または そのプリフィックス文字列)
    - JSON 保存先パス (`AssignmentFilePath: string`, null または空文字列は既定パス使用)
    - 自動復元タイミング (`AutoRestoreTiming`, Requirement 6 の列挙)
    - 多重配置時挙動 (`DuplicateInstanceBehavior`, Requirement 5.2 の列挙)
    - (Optional) シーン跨ぎ持続フラグ (`PersistAcrossScenes: bool`, see D-10)
2. When the setter of Spout センダー名ポリシープロパティ が呼び出される, the Runtime Display Selector Facade shall propagate 新ポリシーを internal state に保存し、以降の `IDisplayAssigner` / `ISpoutSenderStore` 経由でのセンダー生成 (新規アサインや再アサイン) に反映する (`spout-sender-integration` Req 6.3 の「上書き済みポリシーを以降のセンダー生成に使用」契約と整合).
3. When the setter of JSON 保存先パスプロパティ が呼び出される, the Runtime Display Selector Facade shall update internal state で保持し、以降の `Save` / `Restore` API 呼び出しに使用する (`assignment-persistence` Req 3.2 / D-4 と整合).
4. When the setter of 自動復元タイミングプロパティ が Awake 完了後に呼び出される, the Runtime Display Selector Facade shall update internal state で保持するが、既に実行された Awake / Start のタイミング判定を遡及しない (次回シーンロード後から新しい設定が有効).
5. When the setter of 多重配置時挙動プロパティ が Awake 完了後に呼び出される, the Runtime Display Selector Facade shall update internal state で保持するが、次の Facade インスタンスが Awake されるまで効果は発生しない (判定は Awake でのみ実施、see D-7).
6. The Runtime Display Selector Facade shall provide public API 操作 (少なくとも `AssignCamera(Camera, int, Rect?)`, `AssignRenderTexture(RenderTexture, int)`, `UnassignDisplay(int)`, `SaveAssignments(string)`, `RestoreAssignments(string)`, `GetAssignments()`, `GetDisplays()`) that 内部的に下位層抽象 (`IDisplayAssigner` / `IAssignmentStore` / `IDisplayInfoProvider`) へ委譲し、Inspector 経由では直接呼び出せない操作も API からは等価にアクセス可能とする.
7. The Runtime Display Selector Facade shall document (XML ドキュメントコメントで) that Play Mode 中に Inspector フィールドを直接編集した場合の 下位層への反映は setter 経路と等価に扱われる (Unity の SerializeField 直接編集は setter をバイパスするため、動作は基本 Awake 前の設定を想定する) 旨を明記する (see D-12).

### Requirement 8: Inspector 上のディスプレイ一覧表示 (FR-11)
**Objective:** As Inspector を見ながらアサイン先ディスプレイを選びたい利用者, I want `IDisplayInfoProvider` で取得されるディスプレイ一覧が Inspector 上に読み取り専用で表示されること, so that 親要求定義書 FR-11 の「現在のディスプレイ一覧表示 (読み取り専用の情報提示)」が実装される。

**Traceability:** 親要求定義書 FR-01 / FR-11 / package-foundation Req 2 (Editor アセンブリ分離) / display-info-provider Req 1 / Req 5 / 本 spec D-13。

#### Acceptance Criteria
1. The Runtime Display Selector Facade shall provide a `CustomEditor` (仮称 `RuntimeDisplaySelectorEditor`) for the Facade クラス in the Editor アセンブリ (`Editor/` 配下) so that Inspector カスタマイズが Editor 専用依存として分離される (see D-13, `package-foundation` Req 2 準拠).
2. When Inspector が Edit Mode (Play Mode でない) で表示されている, the CustomEditor shall invoke 一時的な `IDisplayInfoProvider` 具象 (Facade の `CreateDisplayInfoProvider()` 相当、または `display-info-provider` spec が提供する具象の直接 `new`) を通じてディスプレイ一覧を取得し、論理ディスプレイ番号 / ディスプレイ名 / 解像度を読み取り専用表示する (see D-13).
3. When Inspector が Play Mode で表示されている, the CustomEditor shall prefer 取得元として `RuntimeDisplaySelector.Current.DisplayInfoProvider` を使用し、同じ `IDisplayInfoProvider` インスタンスから列挙結果を取得する (実行中のディスプレイ変化を反映する、see D-13).
4. The CustomEditor shall not allow 編集操作を ディスプレイ一覧表示部分に対して (読み取り専用を徹底する; Inspector 上で ディスプレイの Name / Width / Height を直接変更することは不可).
5. If ディスプレイ一覧取得時に 下位層が例外を伝播させた場合, then the CustomEditor shall catch the exception and display a 控えめなエラーメッセージ (例: `"ディスプレイ一覧を取得できませんでした: {例外メッセージ}"`) in Inspector, and shall not propagate the exception to Editor UI thread (Editor クラッシュを防ぐ).
6. The Runtime Display Selector Facade shall expose a Runtime API `GetDisplays()` (Requirement 7.6) that returns the same `IReadOnlyList<DisplayInfo>` used by Inspector 表示、so that 実行時コードからも Inspector と同じ列挙結果を参照できる (FR-11 の等価性).

### Requirement 9: Inspector 初期アサインリスト設定 (FR-11)
**Objective:** As シーン保存時に初期アサイン関係を残しておきたい利用者, I want Inspector 上で Camera 参照 + 論理ディスプレイ番号 + (optional) ViewportRect を 1 対 1 対応で設定できるリスト, so that FR-11 の「初期アサインリストの編集 (Camera 参照 + 論理ディスプレイ番号 + ViewportRect)」が実装される。

**Traceability:** 親要求定義書 FR-02 / FR-06 / FR-11 / display-assignment Req 2 / D-8 / assignment-persistence D-11 / 本 spec D-11 / D-16。

#### Acceptance Criteria
1. The Runtime Display Selector Facade shall expose an Inspector フィールド `InitialAssignments` whose 型は シリアライズ可能な `List<T>` (T は Requirement 9.2 で定義する serializable struct) である (see D-11).
2. The serializable 要素型 shall expose the 以下 4 フィールドを public フィールドまたは `[SerializeField]` private フィールドとして持ち、Inspector で編集可能とする:
    - `Camera camera` (Unity `Camera` 参照、シーン内オブジェクト / Prefab 参照のいずれも許容)
    - `int displayIndex` (論理ディスプレイ番号、0 以上)
    - `bool useViewportRect` (ViewportRect 指定の有効化フラグ、既定 false)
    - `Rect viewportRect` (`useViewportRect == true` 時のみ有効な ViewportRect 値、既定 `Rect(0, 0, 1, 1)`)
3. When 自動復元タイミングの処理が InitialAssignments を適用する条件 (Requirement 11 参照) に到達する, the Runtime Display Selector Facade shall iterate the `InitialAssignments` リストの各要素に対して `IDisplayAssigner` の Camera アサイン API を呼び出す. `useViewportRect == true` の場合は `viewportRect` を `Rect?` として渡し、`false` の場合は `null` を渡す (`display-assignment` Req 2.3 / Req 2.4 / D-8 と整合).
4. If `InitialAssignments` の要素のうち `camera` フィールドが `null` である, then the Runtime Display Selector Facade shall skip 当該要素 (Unity Inspector で Missing 参照となったケース等) and shall emit `Debug.LogWarning` 1 件 indicating 対象要素の `displayIndex` と「camera が null のためスキップ」した旨を.
5. If `IDisplayAssigner` の呼び出しが例外 (例: `InvalidDisplayIndexException` / `DestroyedUnityObjectException` / `SpoutSenderCreationException`) を伝播させた場合, then the Runtime Display Selector Facade shall catch the exception per 要素, emit `Debug.LogError` 1 件 including 該当要素の `displayIndex`, `camera.name`, 例外メッセージ, and 他の要素の適用処理を継続する (fail-not-fast per 要素; 1 件の失敗で全体を中断しない、`assignment-persistence` D-11 と整合).
6. The Runtime Display Selector Facade shall provide a public API property `InitialAssignments` (または 同等の読み書き可能なアクセサ) so that スクリプト経由で Inspector と同じリストを読み書き可能とする (FR-11 等価性、Requirement 7.1 と整合).
7. The Runtime Display Selector Facade shall not apply `InitialAssignments` を `Awake()` で直接適用しない (適用タイミングは Requirement 11 で規定される復元との整合制御に従う、see D-16).

### Requirement 10: Inspector 設定項目の既定値
**Objective:** As Prefab 配置直後に追加設定なしで動作させたい利用者, I want Inspector 各設定項目に妥当な既定値が設定されていること, so that Prefab を配置するだけで最小動作 (設定未指定時も例外なく起動) が可能となる。

**Traceability:** 親要求定義書 FR-10 / FR-11 / package-foundation Req 8.2 (`SenderNamingPolicy` 既定) / assignment-persistence Req 3.2 (既定パス) / 本 spec D-6 / D-9 / D-10。

#### Acceptance Criteria
1. The Runtime Display Selector Facade shall initialize the `InitialAssignments` フィールドを空のリスト (要素 0) として Prefab アセット上に保持する (Requirement 2.5).
2. The Runtime Display Selector Facade shall initialize the Spout センダー名ポリシー設定を `package-foundation` Req 8.2 の既定値 (プリフィックス `RuntimeDisplaySelector_Display_` 相当、詳細文字列は `package-foundation` の設計フェーズで最終確定) として Prefab アセット上に保持する.
3. The Runtime Display Selector Facade shall initialize the JSON 保存先パス設定を 空文字列または `null` として Prefab アセット上に保持する (空 / null は `assignment-persistence` Req 3.2 により 既定パス `Application.streamingAssetsPath/runtime-display-selector.json` が使用される).
4. The Runtime Display Selector Facade shall initialize the 自動復元タイミング設定を `AfterStart` として Prefab アセット上に保持する (Requirement 6.1 / D-9).
5. The Runtime Display Selector Facade shall initialize the 多重配置時挙動設定を `DestroyNewInstance` として Prefab アセット上に保持する (Requirement 5.2 / D-6).
6. Where a `PersistAcrossScenes` フラグが提供される場合, the Runtime Display Selector Facade shall initialize it を `false` として Prefab アセット上に保持する (see D-10).

### Requirement 11: 自動復元と InitialAssignments の適用順序 (assignment-persistence D-13 / FR-08 の具体化)
**Objective:** As 永続化されたアサイン値を Inspector 初期値より優先したい現場運用者, I want JSON 復元が成功した場合は InitialAssignments を適用せず、JSON がない場合のみ InitialAssignments を適用する制御, so that 既存の現場設定 (JSON ファイル) が意図せず Inspector 初期値で上書きされず、なおかつ初回起動時には Inspector 値が適用される。

**Traceability:** 親要求定義書 FR-08 / 5.4 (永続化方針) / assignment-persistence Req 6.5 / D-12 / D-13 / display-assignment Req 2 / 本 spec D-16。

#### Acceptance Criteria
1. When 自動復元タイミング (Requirement 6) に到達し、かつ `AutoRestoreTiming != None`, the Runtime Display Selector Facade shall perform the 以下の手順を順次実行する: (a) `IAssignmentStore.Restore(...)` を呼び出して `RestoreResult` (assignment-persistence Req 6.5 / D-12) を取得 → (b) 復元結果を判定 → (c) 条件を満たす場合に InitialAssignments を適用する (see D-16).
2. If `RestoreResult.LoadedFromDefaultState == true` (JSON ファイル不存在等で既定状態となった、assignment-persistence D-12 と整合) OR `RestoreResult.AppliedCount == 0 && RestoreResult.SkippedCount == 0` (復元対象が 1 件もなかった), then the Runtime Display Selector Facade shall apply the `InitialAssignments` リスト (Requirement 9.3 の手順) after `IAssignmentStore.Restore(...)` 完了.
3. If `RestoreResult.AppliedCount > 0` OR `RestoreResult.SkippedCount > 0`, then the Runtime Display Selector Facade shall not apply the `InitialAssignments` リスト (復元値を優先、see D-16).
4. When `AutoRestoreTiming == None`, the Runtime Display Selector Facade shall apply the `InitialAssignments` リスト at the タイミング which 同じ経路 (Awake 完了後 `Start()` で適用) を踏む so that 手動復元モードでも Inspector 初期値が起動時に適用される (手動モードは「JSON 復元を自動化しない」だけで、Inspector 初期値は適用する).
5. When 利用者が `RestoreAssignments(path)` public API を明示的に呼び出す, the Runtime Display Selector Facade shall perform Requirement 11.1 と同じ手順 (Restore → 判定 → 条件付き InitialAssignments 適用) を実行する (自動復元タイミングでの挙動と API 呼び出しでの挙動を等価に保つ、FR-11 と整合).
6. The Runtime Display Selector Facade shall document (XML ドキュメントコメントで) the 判定ロジック (Requirement 11.2 / 11.3) を明記し、利用者が「Inspector 初期値と JSON 復元値のどちらが適用されるか」を明確に理解できるようにする.

### Requirement 12: OnDestroy での Dispose チェーン
**Objective:** As Facade の寿命終了時にリソースリークを発生させたくない開発者, I want Facade の `OnDestroy()` が下位層の `IDisposable` を適切な順序で解放すること, so that `display-assignment` Req 11.5 および `spout-sender-integration` Req 5.5 / Req 5.6 の解放契約が Facade レベルで統一的に起動される。

**Traceability:** 親要求定義書 FR-05 / 6.3 (保守性) / display-assignment Req 11.5 / spout-sender-integration Req 5.5 / Req 5.6 / display-info-provider Req 8.4 / 本 spec D-14 / D-15 / D-18。

#### Acceptance Criteria
1. When the Runtime Display Selector Facade の `OnDestroy()` が発火する, the Runtime Display Selector Facade shall invoke Dispose 処理を 下位層に対して 以下の順序で実行する (see D-14): (1) `IAssignmentStore` が `IDisposable` を実装する場合に Dispose → (2) `IDisplayAssigner` が `IDisposable` を実装する場合に Dispose → (3) `ISpoutSenderStore` が `IDisposable` を実装する場合に Dispose → (4) `IDisplayInfoProvider` が `IDisposable` を実装する場合に Dispose.
2. The Runtime Display Selector Facade shall wrap each Dispose 呼び出しを try/catch block で保護し、1 つの Dispose で例外が発生しても 後続の Dispose 呼び出しを中断しない (`spout-sender-integration` Req 5.6 の連鎖中断回避方針と整合、see D-14).
3. If いずれかの Dispose 呼び出しで例外が発生する, then the Runtime Display Selector Facade shall emit `Debug.LogError` 1 件 including 例外型名、メッセージ、およびどの下位層の Dispose で発生したかを識別できる情報.
4. The Runtime Display Selector Facade shall clear 下位層への参照 (フィールド) を `OnDestroy()` 完了後に `null` に設定する so that GC が適切に下位層オブジェクトを回収できる状態にする.
5. The Runtime Display Selector Facade shall update `Current` to `null` during `OnDestroy()` if `Current == this` (Requirement 4.4 の条件を満たす場合).
6. When the Runtime Display Selector Facade の `OnDisable()` が発火する, the Runtime Display Selector Facade shall not invoke Dispose on 下位層 (see D-15; Dispose は OnDestroy でのみ実行、二重解放を防ぐ).
7. If 多重配置検知 (Requirement 5.3) で Facade 自身が破棄された場合, then the Runtime Display Selector Facade shall not execute Requirement 12.1 の Dispose チェーン on 下位層 (多重配置側は下位層を初期化していないため、Requirement 5.5 と整合).

### Requirement 13: ピュア C# 原則の境界 (package-foundation Req 10 との整合)
**Objective:** As コアロジックを EditMode テストで単独検証したい開発者, I want Facade が MonoBehaviour であっても、下位層のコアロジックはピュア C# として保持されること, so that `package-foundation` Req 10 の「コア抽象はピュア C#」原則が Facade レイヤの導入で破壊されない (親要求定義書 4.2 / 4.4)。

**Traceability:** 親要求定義書 4.2 / 4.4 / 6.3 / package-foundation Req 2 / Req 10 / Req 12 / display-assignment Req 11 / assignment-persistence Req 10 / spout-sender-integration Req 7 / Req 12.3 / display-info-provider Req 8 / 本 spec D-4。

#### Acceptance Criteria
1. The Runtime Display Selector Facade shall inherit from `UnityEngine.MonoBehaviour` (Facade はレイヤ構成上 MonoBehaviour レイヤに位置する、親要求定義書 4.4).
2. The Runtime Display Selector Facade shall not introduce MonoBehaviour 依存を 下位層の具象実装 (`IDisplayInfoProvider` / `ISpoutSenderStore` / `IDisplayAssigner` / `IAssignmentStore` の具象) 内部に持ち込まない (各具象は元 spec の契約どおりピュア C# のまま維持する; 本 Facade は `new` するのみで具象の定義には手を加えない).
3. The Runtime Display Selector Facade shall allow 利用者が Facade を使わずに 下位層具象を直接 `new` して EditMode テスト / Standalone シナリオで利用できる経路を 保持する (Facade は簡便化の手段であり、下位層への直接アクセスを塞がない、`spout-sender-integration` D-8 の EditMode テスト契約と整合).
4. The Runtime Display Selector Facade shall expose the 4 つのファクトリメソッド (Requirement 3.1 〜 3.4) as `protected virtual` so that EditMode テストでは Facade を継承してモック具象を返すことで MonoBehaviour を含めたテストが可能となる (see D-4).
5. The Runtime Display Selector Facade shall not use `UnityEditor` 名前空間の型 in the Runtime アセンブリの Facade クラス source code (`package-foundation` Req 2.7 と整合). Editor 専用コード (CustomEditor 等) は Editor アセンブリ (`Editor/` 配下) に分離する (Requirement 8.1 / D-13).
6. The Runtime Display Selector Facade shall document (XML ドキュメントコメントで) that 下位層のコアロジックは MonoBehaviour 非依存である旨、および EditMode テストでは Facade を介さずに下位層を `new` することが推奨される旨を明記する.

### Requirement 14: シーンライフサイクルと `DontDestroyOnLoad`
**Objective:** As シーン切替時の Facade 挙動を制御したい利用者, I want Facade を `DontDestroyOnLoad` 下に置くか否かを Inspector フラグで選択できる機構, so that 「シーン切替で Facade を新シーンのものに差し替える運用」と「シーン切替を跨いで Facade を維持する運用」の両方が成立する。

**Traceability:** 親要求定義書 FR-13 / 4.2 / spout-sender-integration D-6 (DDoL 下 SpoutSender GO) / display-assignment D-4 (Destroyed Camera) / 本 spec D-10。

#### Acceptance Criteria
1. The Runtime Display Selector Facade shall expose an Inspector / API 設定項目 `PersistAcrossScenes` (仮称) whose 型は `bool` であり、既定値は `false` である (see D-10).
2. When `PersistAcrossScenes == true`, the Runtime Display Selector Facade shall invoke `UnityEngine.Object.DontDestroyOnLoad(gameObject)` from `Awake()` after 多重配置検知 (Requirement 5) が通過したタイミングで呼び出す.
3. When `PersistAcrossScenes == false`, the Runtime Display Selector Facade shall not invoke `DontDestroyOnLoad` and shall allow 自身が シーンロード時に自動で Destroy される状態とする.
4. When `PersistAcrossScenes == true` かつシーン切替が発生した場合, the Runtime Display Selector Facade shall maintain `Current` property の指す先を 現 Facade インスタンスに保持する (`DontDestroyOnLoad` 下なので `OnDestroy` は発火しない).
5. The Runtime Display Selector Facade shall document (XML ドキュメントコメントで) that `PersistAcrossScenes == true` 時は利用者が明示的に Facade の GameObject を Destroy しない限り Dispose チェーン (Requirement 12) が実行されない旨、および `spout-sender-integration` D-6 により SpoutSender 管理 GameObject 自身はすでに `DontDestroyOnLoad` 下にある旨を注意喚起する (see D-10).
6. If `PersistAcrossScenes == true` かつ 新シーン側にも同型 Facade が配置されている場合, then the Runtime Display Selector Facade shall apply Requirement 5 の多重配置検知 ロジックを新しい Facade (新シーンで Awake される側) に対して起動する (結果として新 Facade が Destroy または例外を投げる側となり、既存 Facade が維持される、see D-8).

### Requirement 15: 下位層アクセサ API (FR-10 API ファースト)
**Objective:** As Facade 経由で下位層の全機能にアクセスしたい高度利用者, I want 下位層抽象への read-only プロパティ, so that 親要求定義書 FR-10 の API ファースト原則が Facade レイヤでも維持され、利用者が本パッケージの抽象境界を越えない形で全機能にアクセスできる。

**Traceability:** 親要求定義書 FR-10 / 6.3 / package-foundation Req 4 / Req 5 / Req 6 / Req 7 / Req 10 / spout-sender-integration Req 2 (KlakSpout 型漏出禁止) / 本 spec D-17。

#### Acceptance Criteria
1. The Runtime Display Selector Facade shall expose a public read-only プロパティ `DisplayInfoProvider` whose 戻り値型は `IDisplayInfoProvider` であり、Facade が `Awake()` で構築した具象インスタンスを返す (see D-17).
2. The Runtime Display Selector Facade shall expose a public read-only プロパティ `SenderStore` whose 戻り値型は `ISpoutSenderStore` であり、Facade が `Awake()` で構築した具象インスタンスを返す (see D-17).
3. The Runtime Display Selector Facade shall expose a public read-only プロパティ `Assigner` whose 戻り値型は `IDisplayAssigner` であり、Facade が `Awake()` で構築した具象インスタンスを返す (see D-17).
4. The Runtime Display Selector Facade shall expose a public read-only プロパティ `AssignmentStore` whose 戻り値型は `IAssignmentStore` であり、Facade が `Awake()` で構築した具象インスタンスを返す (see D-17).
5. The Runtime Display Selector Facade shall not expose 具象クラス型 (`Win32DisplayInfoProvider` / `KlakSpoutSenderStore` / `DisplayAssigner` / `JsonAssignmentStore` の具象型) を these プロパティから (`package-foundation` Req 5.5 / Req 10 の抽象境界維持と整合).
6. When `Current == null` でかつ Facade が未初期化 または Destroy 済み, the Runtime Display Selector Facade shall not guarantee 下位層アクセサが有効値を返すこと (`Current` 自身が `null` であれば プロパティアクセス前に `null` チェックが必要である旨を XML doc に明記する).
7. The Runtime Display Selector Facade shall document (XML ドキュメントコメントで) that 下位層アクセサから取得した抽象インスタンスを 利用者が `IDisposable` 経由で独自に解放しない (解放は Facade の `OnDestroy` 責務、Requirement 12 と整合).

### Requirement 16: スコープ境界の遵守
**Objective:** As 5 spec の統合点として責務が肥大化しないことを期待するレビュアー, I want Facade が下位層の具象アルゴリズムに踏み込まないこと, so that 各 spec の責務境界が明確に保たれ、Facade が「繋ぐ責務」だけに収束することで保守性が確保される。

**Traceability:** 親要求定義書 4.4 (レイヤ分担) / 2.2 (スコープ外: GUI) / display-info-provider Req 1 / spout-sender-integration Req 2 / Req 11 / display-assignment Req 12 / assignment-persistence Req 11。

#### Acceptance Criteria
1. The Runtime Display Selector Facade shall not implement Win32 API 呼び出し / ディスプレイ列挙の具象ロジック (`display-info-provider` spec の責務).
2. The Runtime Display Selector Facade shall not implement KlakSpout への直接依存 / `Klak.Spout` 名前空間型への参照 / Spout センダーのライフサイクル内部実装 (`spout-sender-integration` spec の責務、Req 2 の抽象境界を Facade 側からも支持).
3. The Runtime Display Selector Facade shall not implement CameraPath 生成規則 / Camera アサインロジック / ViewportRect 適用ロジック (`display-assignment` spec の責務、Facade は `IDisplayAssigner` 抽象経由で呼び出すのみ).
4. The Runtime Display Selector Facade shall not implement JSON シリアライズ / デシリアライズ / ファイル I/O / CameraPath 逆引きロジック (`assignment-persistence` spec の責務、Facade は `IAssignmentStore` 抽象経由で呼び出すのみ).
5. The Runtime Display Selector Facade shall not implement サンプルシーン / サンプルスクリプト / 受信側アプリ設定ガイド (`samples-and-docs` spec の責務).
6. The Runtime Display Selector Facade shall not implement GUI ベースの包括的設定画面 (親要求定義書 2.2 スコープ外).
7. The Runtime Display Selector Facade shall not implement 複数 Facade 同時稼働による ディスプレイグループ独立制御 (親要求定義書 4.2 および FR-13 により多重配置は禁止、将来要件).
8. The Runtime Display Selector Facade shall not provide 非同期 API (`async`/`await`) (v0.1.0 スコープ外、`assignment-persistence` spec の同期 API 方針と整合).
9. Where 本 spec の実装が 他 spec の責務範囲に踏み込む必要が判明した場合, the Runtime Display Selector Facade shall 該当 spec との境界を再整理し、本 spec の範囲を狭めるか、関連 spec の範囲を明示的に拡張する提案を行う.

### Requirement 17: 親要求定義書および関連 spec へのトレーサビリティ
**Objective:** As 本 spec と親要求定義書 / 関連 spec 群 (5 spec) との整合性を監査したいレビュアー, I want 各 Requirement が親要求定義書の FR-ID および関連 spec のどの要件と対応するかを明示すること, so that スコープ漏れ・過剰実装・spec 間矛盾を検出できる (本 spec は統合点であるため特にトレーサビリティが重要)。

**Traceability:** 親要求定義書全体 / package-foundation Req 13 / display-info-provider Req 11 / spout-sender-integration Req 13 / display-assignment Req 1 / assignment-persistence Req 11。

#### Acceptance Criteria
1. The Runtime Display Selector Facade shall document 本 spec がカバーする親要求定義書の FR-ID (FR-08 / FR-10 / FR-11 / FR-13 および 4.2 / 4.4 / 6.3) を各 Requirement の **Traceability** 節または Dig Summary の Traceability Matrix で明示する.
2. The Runtime Display Selector Facade shall not claim ownership of FR-ID that 他 spec の責務範囲に属する (例: FR-01 の Win32 列挙は `display-info-provider`, FR-02 / FR-03 / FR-05 / FR-06 のアサインは `display-assignment`, FR-04 / FR-14 / FR-15 / FR-16 の Spout 送信は `spout-sender-integration`, FR-07 / FR-09 の JSON 永続化は `assignment-persistence`, FR-17 / FR-18 の受信側手順は `samples-and-docs`).
3. Where 本 spec の振る舞いが `package-foundation` / `display-info-provider` / `spout-sender-integration` / `display-assignment` / `assignment-persistence` のいずれかの契約 (XML doc / EARS 記述) と矛盾する場合, the Runtime Display Selector Facade shall prioritize 上流 spec 側の契約を正とし、本 spec の実装 / 仕様記述をそれに合わせる.
4. If 本 spec の Requirement が親要求定義書に存在しない機能要件を新規に導入している場合, then the Runtime Display Selector Facade shall document その導入根拠を Dig Summary の Decisions table に追記し、レビューで承認を得る (例: `AutoRestoreTiming` 列挙、`PersistAcrossScenes` フラグ、`DuplicateInstanceBehavior` 列挙、`InitialAssignments` と JSON 復元の優先度規則 D-16 など、上流 spec から派生した拡張は個別に明示する).
5. The Runtime Display Selector Facade shall maintain 本 spec の Requirement 番号と親要求定義書 FR-ID および 5 spec の Requirement 番号のマッピング表を Dig Summary セクションの **Traceability Matrix** として提供する (下記参照).

## Dependencies and References

- **Parent requirements document**: `Docs/runtime-display-selector-requirements.md`
  - FR-10 (API ファーストの提供形態) の Facade 部分を本 spec の一次要件とする (Requirement 1 / Requirement 15)
  - FR-11 (Inspector 操作との等価性) を本 spec の一次要件とする (Requirements 7 / 8 / 9 / 10)
  - FR-13 (多重配置検知 / `static` アクセサ) を本 spec の一次要件とする (Requirements 4 / 5)
  - FR-08 (アサイン情報の復元) の起動タイミング制御部分を本 spec の一次要件とする (Requirement 6 / Requirement 11)
  - 4.2 アーキテクチャ方針 (Facade + Composition + 多重配置の明示的禁止) を本 spec の設計原則とする (Requirements 1 / 5 / 13)
  - 4.4 レイヤ構成図の「Prefab + MonoBehaviour (Facade)」レイヤに位置付ける (Requirement 1 / Requirement 13)
- **Upstream specs**:
  - `package-foundation`: Req 2 (アセンブリ境界), Req 3 (名前空間), Req 4 (`IDisplayInfoProvider` 抽象), Req 5 (`ISpoutSenderStore` 抽象), Req 6 (`IDisplayAssigner` 抽象), Req 7 (`IAssignmentStore` / `AssignmentRecord` 抽象), Req 8 (`SenderNamingPolicy`), Req 10 (ピュア C# 原則)
  - `display-info-provider`: Req 1 (`Win32DisplayInfoProvider` 具象)、Req 10 (抽象準拠) を本 Facade が `Awake()` で `new` し、Inspector ディスプレイ一覧表示 (Requirement 8) にも利用する
  - `spout-sender-integration`: Req 1 (KlakSpout ラッパー具象), Req 5 (ライフサイクル), D-6 (DontDestroyOnLoad 管理), D-8 (Facade が `Awake()` で `new`), Req 12 (固有例外型) を本 Facade が束ねる
  - `display-assignment`: Req 1 (`DisplayAssigner` 具象), Req 2 / Req 3 (Camera / RenderTexture アサイン), Req 11 (ピュア C# 原則), D-3 / D-11 (ミラー送出) を本 Facade が Inspector と API の等価ルートで公開する
  - `assignment-persistence`: Req 1 (`JsonAssignmentStore` 具象), Req 6 (Restore API), D-12 (`RestoreResult` 型), D-13 (自動復元タイミングは Facade 側責務) を本 Facade が起動タイミング制御と統合する
- **Downstream specs** (本 spec の完了を前提とする後続 spec):
  - `samples-and-docs`: 本 spec の Prefab および Facade API を用いたサンプルシーン / サンプルスクリプト / OBS・TouchDesigner 受信セットアップ手順を提供する

## Dig Summary

- **Rounds completed**: 2 (初期 pin + ユーザー検証ラウンド)
- **Decisions pre-pinned and confirmed**: 18 (D-1 〜 D-18)。ユーザー検証により D-9 (`AfterStart` 既定)、D-10 (`PersistAcrossScenes=false` 既定)、D-16 (JSON 復元成功時は InitialAssignments 非適用) の 3 点が明示承認された。

### Key Discoveries (上流継承)
1. **Facade 具象構築の自動化は spout-sender-integration D-8 の拡張適用** (D-3): `spout-sender-integration` D-8 で「Facade が Awake で KlakSpoutSenderStore を new する」と pin されていた方針を、4 具象すべてに拡張適用する形で本 spec に落とし込む。ピュア C# 原則 (package-foundation Req 10) は下位層の具象では維持され、Facade は「MonoBehaviour レイヤでの構築責務」だけを担う。
2. **自動復元タイミングは Facade 側責務** (D-9): `assignment-persistence` D-13 で「起動タイミング制御は Facade 側で実装」と pin されていた方針を、`AutoRestoreTiming` 列挙 (`None` / `AfterAwake` / `AfterStart`) として具体化。`AfterStart` を既定とし、Awake 順序の揺れによる Camera 未生成問題を回避する。
3. **JSON 復元と InitialAssignments の優先順位** (D-16): JSON 復元が成功した場合は InitialAssignments を適用せず、JSON がない初回起動時のみ Inspector 初期値を適用する制御で、現場運用で意図せぬ上書きを防ぐ。`assignment-persistence` の `RestoreResult.LoadedFromDefaultState` を判定キーとする。
4. **多重配置検知と `Current` の整合性** (D-5, D-7, D-8, D-18): FR-13 の「多重配置検知 + 既存インスタンス維持 + `Current` 未配置時 null」を (a) Awake のみで検知、(b) 新しく来た側を破棄、(c) OnDestroy で `Current == this` のときだけ null 化、の 3 点で実装する。Unity の fake null 判定との相性も含めて事故が起きにくい構造とした。
5. **Dispose チェーン順序** (D-14, D-15): 依存方向の逆順 (Store → Assigner → SenderStore → InfoProvider) で Dispose し、各 Dispose は try/catch でログに留める。OnDisable では Dispose しない (二重解放回避)。

### Decisions Table

| ID | Topic | Decision | Rationale | Risk |
| --- | --- | --- | --- | --- |
| D-1 | Facade クラス名 | 仮称 `RuntimeDisplaySelector` | FR-13 の static アクセサ例と一致 | 低 |
| D-2 | Prefab 配置 | `Runtime/Prefabs/` | Resources 方式を避ける | 低 |
| D-3 | 具象 DI 方針 | 4 具象を Awake で直接 new | spout-sender-integration D-8 の拡張 | 中 |
| D-4 | 拡張ポイント | 4 つの `protected virtual` ファクトリ | テスト / DI 差し替え余地を維持 | 低 |
| D-5 | `Current` 型 | 自身の型の static プロパティ | FR-13 と整合 | 低 |
| D-6 | 多重配置既定値 | `DestroyNewInstance` | FR-13 推奨デフォルト | 低 |
| D-7 | 多重配置検知 | Awake のみ | OnEnable 多重発火の誤検知回避 | 低 |
| D-8 | 破棄される側 | 2 つ目以降 | FR-13 明示 | 低 |
| D-9 | 自動復元タイミング | `None` / `AfterAwake` / `AfterStart`、既定 `AfterStart` | Awake 順序問題回避 | 中 |
| D-10 | `DontDestroyOnLoad` | 既定 false、フラグで切替 | SpoutSender GO は既に DDoL 下なので Facade 自体は選択的 | 中 |
| D-11 | 初期アサイン型 | `List<InitialAssignmentEntry>` (Camera + int + bool + Rect) | Inspector シリアライズの都合 | 低 |
| D-12 | Inspector / API 等価 | `[SerializeField] private` + public property | FR-11 | 中 |
| D-13 | ディスプレイ一覧 | CustomEditor が Editor アセンブリで `new` or `Current` から取得 | Editor / Play 両対応 | 低 |
| D-14 | Dispose 順序 | Store → Assigner → SenderStore → InfoProvider | 依存逆順 | 低 |
| D-15 | OnDisable | Dispose しない | 二重解放回避 | 低 |
| D-16 | 初期アサイン適用条件 | JSON 復元無 / 0 件時のみ InitialAssignments 適用 | 現場運用の意図非上書き | 中 |
| D-17 | 下位層アクセサ | 抽象型 read-only プロパティ | FR-10 API ファースト / 抽象境界維持 | 低 |
| D-18 | `Current` 更新 | OnDestroy で `Current == this` のみ null 化 | 多重配置時の `Current` 事故回避 | 低 |

### Remaining Risks (flagged for design phase)
- **R-A**: D-3 / D-4 のファクトリメソッド設計で、`IDisposable` を持つ具象と持たない具象の扱いを設計フェーズで pin する。`display-info-provider` Req 8.4 / `spout-sender-integration` Req 5.5 / `display-assignment` Req 11.5 / `assignment-persistence` では `IDisposable` 実装の必須度が異なる。Facade 側の Dispose チェーン (Requirement 12.1) は `is IDisposable` の動的チェックで対応するか、各具象に `IDisposable` 実装を必須化するか、設計フェーズで pin。
- **R-B**: D-9 の `AfterAwake` タイミングは Unity の Awake 発火順序に依存する。Camera が Facade より後に Awake される場合、復元時に Camera が未生成で CameraPath 逆引き (`assignment-persistence` Req 7.6) がスキップされる可能性がある。設計フェーズで「`AfterAwake` 使用時は Script Execution Order で Facade を最終 Awake に設定する」指針を XML doc / README に落とす必要がある。
- **R-C**: D-10 の `PersistAcrossScenes == true` 時、Facade の下位層は `DontDestroyOnLoad` 下で維持されるが、その間に Camera (シーン内オブジェクト) が Destroy されて再生成されると、アサイン状態が残留して Destroyed Camera 参照を持つ可能性がある。`display-assignment` D-4 の `DestroyedUnityObjectException` は予防的に機能するが、設計フェーズで「シーン切替時に自動で アサインを再検証する機構」を追加するか判断する余地がある。
- **R-D**: D-13 の Inspector ディスプレイ一覧 CustomEditor は Edit Mode で `IDisplayInfoProvider` を一時 `new` するが、`display-info-provider` の `Win32DisplayInfoProvider` (仮称) が Edit Mode (Play 未開始) で Win32 API 呼び出しを行う際の副作用 (DPI awareness 影響等) を設計フェーズで検証する必要がある。
- **R-E**: D-16 の判定ロジック (`LoadedFromDefaultState` OR `AppliedCount == 0 && SkippedCount == 0`) は `assignment-persistence` D-12 の `RestoreResult` 型に依存する。`RestoreResult` の最終シグネチャ (R-D of assignment-persistence) が変動した場合、本 Requirement 11.2 の判定条件も更新が必要。
- **R-F**: Requirement 9.2 の `InitialAssignmentEntry` serializable struct は Unity Inspector が Prefab インスタンス / シーン内オブジェクトの参照を正しく保持できるかを設計フェーズで検証する (特に Prefab アセット内の Camera 参照は Scene 内参照と異なる扱いになるため、運用ガイドが必要)。

### Traceability Matrix (本 spec Requirement ↔ 親要求定義書 / 関連 spec)

| 本 spec Req | 主な親要求 FR-ID / 節 | Upstream 依存 (5 spec) | Downstream 利用者 |
| --- | --- | --- | --- |
| Req 1 | FR-10 / 4.2 / 4.4 | package-foundation Req 2 / Req 3 / Req 10 | samples-and-docs (Prefab 配置デモ) |
| Req 2 | FR-10 / 6.4 | package-foundation Req 11 (配布レイアウト) | samples-and-docs (Prefab 利用) |
| Req 3 | FR-10 / 4.2 | display-info-provider Req 1 / spout-sender-integration Req 12 / D-8 / display-assignment Req 1.4 / assignment-persistence Req 1.4 | (Facade 自身で完結) |
| Req 4 | FR-13 | (本 spec 自立) | samples-and-docs (`Current` 利用例) |
| Req 5 | FR-13 / 4.2 | (本 spec 自立) | samples-and-docs (多重配置防止ガイド) |
| Req 6 | FR-08 | assignment-persistence Req 6 / D-13 | samples-and-docs (起動タイミング手順) |
| Req 7 | FR-10 / FR-11 | spout-sender-integration Req 6.3 / assignment-persistence Req 3.2 / display-assignment Req 2 / Req 3 / Req 6 / package-foundation Req 8 | samples-and-docs (API 利用例) |
| Req 8 | FR-01 / FR-11 | package-foundation Req 2 / display-info-provider Req 1 / Req 5 | samples-and-docs (Inspector 画像) |
| Req 9 | FR-02 / FR-06 / FR-11 | display-assignment Req 2 / D-8 | samples-and-docs (初期アサイン例) |
| Req 10 | FR-10 / FR-11 | package-foundation Req 8.2 / assignment-persistence Req 3.2 | samples-and-docs (Prefab 既定動作) |
| Req 11 | FR-08 / 5.4 | assignment-persistence Req 6.5 / D-12 / D-13 / display-assignment Req 2 | samples-and-docs (JSON 優先ガイド) |
| Req 12 | FR-05 / 6.3 | display-assignment Req 11.5 / spout-sender-integration Req 5.5 / Req 5.6 / display-info-provider Req 8.4 | (Facade 自身で完結) |
| Req 13 | 4.2 / 4.4 / 6.3 | package-foundation Req 10 / Req 12 / 5 spec のピュア C# 原則 | テスト (EditMode 独立検証) |
| Req 14 | FR-13 | spout-sender-integration D-6 / display-assignment D-4 | samples-and-docs (シーン切替ガイド) |
| Req 15 | FR-10 / 6.3 | package-foundation Req 4 / Req 5 / Req 6 / Req 7 / spout-sender-integration Req 2 | samples-and-docs (高度利用例) |
| Req 16 | 4.4 / 2.2 | 全 5 spec の責務境界 | すべての関連 spec のレビュー観点 |
| Req 17 | (本 spec 由来、トレーサビリティ) | 親要求定義書全体 / 全 5 spec | レビュー / 監査 |

**FR-ID カバレッジサマリ**: 本 spec は親要求定義書の FR-08 (起動タイミング制御部分) / FR-10 (Facade + Prefab + API ファースト) / FR-11 (Inspector 等価) / FR-13 (`Current` static アクセサ + 多重配置検知) および 4.2 / 4.4 / 6.3 / 6.4 を直接カバーする。本 spec が一次責務としない FR-01 / FR-02 / FR-03 / FR-04 / FR-05 / FR-06 / FR-07 / FR-09 / FR-14 / FR-15 / FR-16 / FR-17 / FR-18 は上流 5 spec および `samples-and-docs` (将来 spec) に委譲される。
