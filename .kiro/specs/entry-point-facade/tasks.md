# 実装計画: entry-point-facade

本タスク計画は `requirements.md` (Req 1–17) と `design.md` (Facade Layer / Data & Utility Layer / Editor Layer / Error Handling / Testing Strategy) に基づき、RuntimeDisplaySelector パッケージの「エントリポイント Prefab + MonoBehaviour Facade」を TDD サイクルで段階的に構築するための作業単位に分解したものである。

- 依存する spec の具象 (`Win32DisplayInfoProvider` / `KlakSpoutSenderStore` / `DisplayAssigner` / `JsonAssignmentStore`) および `package-foundation` の抽象は実装済みと仮定する。
- 各サブタスクは 1–3 時間で完了できる粒度に保ち、少なくとも 1 件の観測可能な完了条件を明記する。
- TDD 原則 (Red → Green → Refactor) に従い、各機能ブロックで最初にテストを書いてから実装に進む。
- 並列実行可能なタスクには `(P)` を付与し、必要に応じて `_Boundary:_` / `_Depends:_` を明示する。

## タスク

- [ ] 1. Foundation: テスト基盤とモック下位層の整備
  - Facade の EditMode テストで 4 抽象を差し替えるためのモック具象と共通ユーティリティを準備する。以降すべてのテストタスクがこのモック基盤に依存するため、最初に完成させる。

- [ ] 1.1 Tests アセンブリ定義とディレクトリ構成の整備
  - `Tests/Runtime/Facade/` (EditMode) / `Tests/Runtime/Facade.PlayMode/` (PlayMode) 用の `.asmdef` を作成し、`Runtime` アセンブリ (`Hidano.RuntimeDisplaySelector`) と `Editor` アセンブリを必要に応じて参照する。
  - `NUnit` / `UnityEngine.TestRunner` 参照、および `InternalsVisibleTo` の必要性を検討して設定する。
  - Test Runner で `Hidano.RuntimeDisplaySelector.Tests.Facade` 名前空間のテストが 0 件状態で認識されることを確認する (観測可能な完了条件)。
  - _Requirements: 13.3, 13.4, 13.6_

- [ ] 1.2 モック下位層 (4 抽象) の実装
  - `IDisplayInfoProvider` / `ISpoutSenderStore` / `IDisplayAssigner` / `IAssignmentStore` の各抽象を実装するフェイク具象をテスト用 `Mocks/` ディレクトリに用意する。各モックは呼び出し履歴 (メソッド名・引数) を記録し、`RestoreResult` や戻り値を差し替え可能とする。
  - モックの一部 (`IDisposable` 実装の有無を切り替えられる 2 種類) を用意し、Req 12.1 の動的判定テストを可能にする。
  - サンプルテストが 4 モックを生成し `Dispose 呼び出し順序` ログを取得できることを確認する (観測可能な完了条件)。
  - _Requirements: 12.1, 12.2, 13.3_
  - _Boundary: Test Mocks_

- [ ] 1.3 LogCallback キャプチャ用ヘルパの実装
  - `LogCallback` デリゲートへ渡された `(LogLevel, message, exception)` を時系列で記録する `CapturingLogger` を実装する。
  - `UnityEngine.Debug` 直叩きを検証する `LogAssert` の使い分け指針をコメントで残す。
  - テストが `CapturingLogger` を Facade に差し込み、任意の 1 件分のログを FIFO で取り出せることを確認する (観測可能な完了条件)。
  - _Requirements: 6.6, 9.4, 9.5, 12.3_
  - _Boundary: Test Mocks_

- [ ] 2. Data & Utility Layer: serializable 型・enum・delegate の実装
  - Facade 本体が参照する値型・列挙型・デリゲートを先行実装する。これらは Facade 実装タスク (#3 以降) の前提となる。

- [ ] 2.1 (P) DuplicateInstanceBehavior enum の実装
  - `DestroyNewInstance = 0` / `ThrowException = 1` の 2 値を持つ enum を `Runtime/Facade/DuplicateInstanceBehavior.cs` に配置する。
  - 値の追加を禁止する XML doc (将来は `[Obsolete]` で段階的に扱う旨) を付与する。
  - EditMode テストで `default(DuplicateInstanceBehavior) == DestroyNewInstance` を検証する (観測可能な完了条件)。
  - _Requirements: 5.2, 10.5_
  - _Boundary: Data & Utility Layer_

- [ ] 2.2 (P) AutoRestoreTiming enum の実装
  - `None = 0` / `AfterAwake = 1` / `AfterStart = 2` の 3 値を持つ enum を定義する。
  - 各値の使い分け (`AfterAwake` 使用時の Script Execution Order 注意) を XML doc に記述する。
  - EditMode テストで 3 値がすべて列挙できることと、既定値が `None (=0)` であることを検証する (観測可能な完了条件、Prefab 既定 `AfterStart` は Req 10 側で別途検証)。
  - _Requirements: 6.1, 6.7_
  - _Boundary: Data & Utility Layer_

- [ ] 2.3 (P) InitialAssignmentEntry serializable struct の実装
  - `camera` (Camera)、`displayIndex` (int)、`useViewportRect` (bool)、`viewportRect` (Rect) の 4 フィールドを持つ `[System.Serializable]` struct を実装する。
  - `viewportRect` の既定値 `Rect(0, 0, 1, 1)` を Unity Inspector 上で確認できるよう、フィールドを `[SerializeField]` 付きで用意する。
  - EditMode テストで struct がデフォルト構築でき、`useViewportRect == false` の場合に `IDisplayAssigner` へ `null` Rect が渡るべきであるという契約 (Req 9.3) が単体 struct 範囲で検証できることを確認する (観測可能な完了条件)。
  - _Requirements: 9.1, 9.2_
  - _Boundary: Data & Utility Layer_

- [ ] 2.4 (P) AssignmentOptions / RestoreOptions readonly struct の実装
  - `AssignmentOptions` は `Rect? ViewportRect` と `static Default { ViewportRect = null }` を持つ。
  - `RestoreOptions` は `string FilePath` / `bool ApplyInitialOnDefaultState` (既定 true) と `static Default` を持つ。
  - EditMode テストで `Default` プロパティが期待どおりの値を返し、両 struct が `readonly` 契約を満たすことを検証する (観測可能な完了条件)。
  - _Requirements: 6.5, 7.3, 7.6, 11.5_
  - _Boundary: Data & Utility Layer_

- [ ] 2.5 (P) LogCallback delegate と LogLevel enum の実装
  - `LogLevel { Info, Warning, Error }` enum と `delegate void LogCallback(LogLevel level, string message, Exception exception)` を定義する。
  - `null` の場合に `UnityEngine.Debug.Log` / `LogWarning` / `LogError` へフォールバックする契約を XML doc に明記する (実装は Facade 側、ここでは型のみ)。
  - EditMode テストで delegate に匿名メソッドを代入し 3 レベルを呼び分けられることを検証する (観測可能な完了条件)。
  - _Requirements: 6.6, 9.5, 12.3_
  - _Boundary: Data & Utility Layer_

- [ ] 3. Facade Core: MonoBehaviour 骨格と Current ライフサイクル
  - Facade クラス本体の骨格と、多重配置検知前の純粋な `Current` ライフサイクルを TDD で固める。具象構築は次のフェーズで追加する。

- [ ] 3.1 RuntimeDisplaySelector クラスの宣言と Inspector 設定フィールドの雛形 (Red フェーズ)
  - `Hidano.RuntimeDisplaySelector` 名前空間に `sealed class RuntimeDisplaySelector : MonoBehaviour` を宣言する (Runtime アセンブリ)。
  - `InitialAssignments` / `SenderNamingPolicy` / `AssignmentFilePath` / `AutoRestoreTiming` / `DuplicateBehavior` / `PersistAcrossScenes` の 6 個の `[SerializeField] private` フィールドと対応 public プロパティを宣言する (初回は空実装)。
  - EditMode テストで `AddComponent<RuntimeDisplaySelector>()` が例外なく通り、各プロパティの getter / setter が書き込み値を保持することを検証 (観測可能な完了条件)。
  - _Requirements: 1.1, 1.2, 1.3, 7.1, 10.1, 10.2, 10.3, 10.4, 10.5, 10.6_

- [ ] 3.2 Current static プロパティの仕様固定 (TDD)
  - 未配置時 `Current == null`、Awake で `Current == null` ならば `Current = this`、OnDestroy で `Current == this` の場合のみ `null` に戻す、の 3 契約に対するテストを先に書く。
  - 上記を満たす最小実装を行う (多重配置ロジックは 3.3 で追加)。
  - PlayMode テストでシーンロード直後の `Current` が 1 つの Facade を指し、Destroy 後に null に戻ることを確認する (観測可能な完了条件)。
  - _Requirements: 4.1, 4.2, 4.3, 4.4, 4.5, 4.6, 12.5_

- [ ] 3.3 多重配置検知ロジックの実装 (TDD)
  - `DuplicateInstanceBehavior` 両値 × 同一 GameObject / 別 GameObject の 2 軸 4 ケースをテストとして列挙する。
  - `DestroyNewInstance` 選択時は新側 `Destroy(gameObject)` + `LogWarning` 1 件、`ThrowException` 選択時は新側 `InvalidOperationException` を `Awake()` で throw する実装を追加する。
  - 多重配置で破棄される側は下位層構築を一切行わず、Dispose チェーンも走らせないことを (次フェーズ #4 実装後に再検証、ただし本タスクではフラグのみテスト) XML doc と unit テストで明示する。
  - 4 ケースすべてが期待通りに観測ログ / 例外を生成することを確認する (観測可能な完了条件)。
  - _Requirements: 5.1, 5.2, 5.3, 5.4, 5.5, 5.6, 5.7, 12.7_

- [ ] 3.4 PersistAcrossScenes フラグと DontDestroyOnLoad の実装 (TDD)
  - フラグ既定 false、true のとき `Awake()` の多重配置検知通過後に `DontDestroyOnLoad(gameObject)` を呼ぶ実装を追加する。
  - 新シーン側に同型 Facade が配置されたケースで、新側が多重配置検知で処理される (既存 Facade が維持される) ことをテストで検証する。
  - PlayMode テストで true / false の 2 構成下でシーンロード後に Facade が残存 / 再生成される挙動が Req 14 通りとなることを確認する (観測可能な完了条件)。
  - _Requirements: 14.1, 14.2, 14.3, 14.4, 14.5, 14.6_

- [ ] 4. Factories と Awake 構築シーケンス
  - 4 つの `protected virtual` ファクトリメソッドを整備し、`Awake()` で依存順に具象を構築する中核ロジックを TDD で実装する。

- [ ] 4.1 4 ファクトリメソッドの protected virtual 宣言 (TDD)
  - `CreateDisplayInfoProvider()` / `CreateSenderStore()` / `CreateAssigner(info, store)` / `CreateAssignmentStore(assigner, info)` の 4 つを `protected virtual` で宣言する (既定実装は次タスクで追加)。
  - Facade 継承サブクラスで 4 メソッドを override してモック具象を返すパターンが成立することをテストで検証する (観測可能な完了条件: override された Facade の Awake 後に 4 アクセサがモック具象を返す)。
  - _Requirements: 3.1, 3.2, 3.3, 3.4, 13.4_
  - _Depends: 1.2_

- [ ] 4.2 ファクトリ既定実装と具象参照の局在化
  - 既定実装では `Win32DisplayInfoProvider` / `KlakSpoutSenderStore` / `DisplayAssigner` / `JsonAssignmentStore` を `new` し、具象型名が public API / 他プロパティに露出しないことを XML doc と `internal` 境界で保証する。
  - DI フレームワーク / Resources.Load を使用しないことをコードレビュー観点として `design.md` と整合確認する。
  - 通常 Prefab 配置で 4 下位層インスタンスが実体化し、アクセサ (Req 15) が抽象型を返すことを PlayMode テストで確認する (観測可能な完了条件)。
  - _Requirements: 3.1, 3.2, 3.3, 3.4, 3.8, 13.2, 16.1, 16.2, 16.3, 16.4_
  - _Depends: 4.1_

- [ ] 4.3 Awake でのファクトリ呼び出し順序と null / 例外ハンドリング (TDD)
  - 呼び出し順序 (1) InfoProvider → (2) SenderStore → (3) Assigner → (4) AssignmentStore を unit テストで検証する。
  - いずれかのファクトリが `null` を返した場合に `InvalidOperationException` を throw し、以降のファクトリを呼ばないことをテスト化する。
  - ファクトリが例外を伝播させた場合は Facade が catch せず伝播させること (fail-fast) を検証する (観測可能な完了条件)。
  - _Requirements: 3.5, 3.6, 3.7_
  - _Depends: 4.1, 4.2_

- [ ] 4.4 下位層アクセサ (DisplayInfoProvider / SenderStore / Assigner / AssignmentStore) の公開
  - 4 つの read-only public プロパティを追加し、`Awake()` で構築した具象を抽象型として返す。
  - 具象型名を戻り値型や他プロパティに露出しないことを静的解析またはレビュー観点で確認する。
  - アクセサ経由での独自 Dispose を禁止する旨 / 未初期化時の null チェック必要性を XML doc に明記する (観測可能な完了条件: XML doc と unit テストで null 返却挙動を確認)。
  - _Requirements: 15.1, 15.2, 15.3, 15.4, 15.5, 15.6, 15.7_
  - _Depends: 4.2_

- [ ] 5. 復元フローと InitialAssignments 適用
  - 自動復元タイミング制御と、`RestoreResult` に基づく InitialAssignments 条件付き適用ロジックを TDD で実装する。

- [ ] 5.1 AutoRestoreTiming による Restore 呼び出し分岐 (TDD)
  - `None` / `AfterAwake` / `AfterStart` の 3 値それぞれで `IAssignmentStore.Restore` が呼ばれるタイミング (Awake 末 / Start / 呼ばれない) を検証するテストを先に書く。
  - `AssignmentFilePath` を `RestoreOptions.FilePath` として Restore API に渡す (空 / null の場合は下位層既定パス使用) ロジックを実装する。
  - Restore が例外を伝播させた場合は Facade が catch し `LogError` 1 件を残し、Awake / Start を中断しないことを観測する (観測可能な完了条件)。
  - _Requirements: 6.1, 6.2, 6.3, 6.4, 6.5, 6.6, 6.7_
  - _Depends: 1.2, 1.3, 4.3_

- [ ] 5.2 InitialAssignments 適用エンジンの実装 (TDD)
  - `InitialAssignments` の各要素に対して `useViewportRect == true` なら Rect? に wrap、false なら null を渡し、`IDisplayAssigner.AssignCamera` を呼び出すルーチンを実装する。
  - `camera == null` の要素はスキップ + `LogWarning` 1 件 (対象 `displayIndex` 含む) で継続することを検証する。
  - 個別要素の例外 (`InvalidDisplayIndexException` / `DestroyedUnityObjectException` / `SpoutSenderCreationException` / その他) は catch + `LogError` 1 件で継続し、後続要素処理を止めないことを検証する (観測可能な完了条件)。
  - _Requirements: 9.3, 9.4, 9.5, 9.6, 9.7_
  - _Depends: 1.2, 1.3, 2.3_

- [x] 5.3 Restore ↔ InitialAssignments 適用条件の統合 (TDD)
  - `RestoreResult` を (`LoadedFromDefaultState=true`) / (`Applied=0 && Skipped=0`) / (`Applied>0`) / (`Skipped>0`) の 4 パターンに差し替え、Req 11.2 / 11.3 のとおり InitialAssignments が適用/非適用となることをテスト化する。
  - `AutoRestoreTiming == None` のときも Start で InitialAssignments を適用する経路 (Req 11.4) を実装する。
  - `RestoreAssignments(RestoreOptions)` 公開 API 呼び出し時も同じ判定ロジックを再利用することを検証する (観測可能な完了条件)。
  - _Requirements: 11.1, 11.2, 11.3, 11.4, 11.5, 11.6_
  - _Depends: 5.1, 5.2_

- [ ] 6. 公開操作 API の実装
  - Inspector と等価な API サーフェスを下位層へ委譲する。契約違反時の例外伝播セマンティクスを厳守する。

- [ ] 6.1 (P) Camera / RenderTexture アサイン API の実装 (TDD)
  - `AssignCameraToDisplay(Camera, int)` / `AssignCameraToDisplay(Camera, int, AssignmentOptions)` / `AssignRenderTextureToDisplay(RenderTexture, int)` / `UnassignDisplay(int)` を実装し、下位層 `IDisplayAssigner` へ委譲する。
  - 下位層例外 (`InvalidDisplayIndexException` / `DestroyedUnityObjectException` / `SpoutSenderCreationException` / `ArgumentNullException`) は catch せず伝播することをテストで確認する (観測可能な完了条件)。
  - _Requirements: 7.6, 9.3_
  - _Boundary: Facade.Api (Assignment)_
  - _Depends: 4.2, 4.4_

- [ ] 6.2 (P) Save / Restore / Get 系 API の実装 (TDD)
  - `SaveAssignments()` / `SaveAssignments(string)` / `RestoreAssignments()` / `RestoreAssignments(RestoreOptions)` / `GetAssignments()` / `GetDisplays()` を実装する。
  - `SaveAssignments` は下位層で例外を起こさず bool 成否を返す契約を検証する (下位層 `JsonAssignmentStore` が `LogError` 出力する挙動)。
  - `RestoreAssignments(RestoreOptions)` は 5.3 の判定ロジックと一貫した `RestoreResult` を返し、`GetDisplays()` 呼び出しごとに下位層 `IDisplayInfoProvider` を呼び直すことを確認する (観測可能な完了条件)。
  - _Requirements: 7.3, 7.6, 8.6, 11.5_
  - _Boundary: Facade.Api (Persistence / Query)_
  - _Depends: 4.2, 4.4, 5.3_

- [ ] 6.3 (P) SenderNamingPolicy / AssignmentFilePath setter の下位層伝播 (TDD)
  - `SenderNamingPolicy` setter が以降のセンダー生成 (`IDisplayAssigner` / `ISpoutSenderStore`) に反映されることをモックで観測する。
  - `AssignmentFilePath` setter が以降の `Save` / `Restore` で使用されることを検証する。
  - `AutoRestoreTiming` / `DuplicateBehavior` の setter は遡及しない (次回判定/次回 Awake でのみ効果) 契約を XML doc とテストで確認する (観測可能な完了条件)。
  - _Requirements: 7.2, 7.3, 7.4, 7.5, 7.7_
  - _Boundary: Facade.Api (Policy Propagation)_
  - _Depends: 4.2_

- [ ] 6.4 (P) Logger プロパティによるログ差し替え経路の実装 (TDD)
  - `Logger` プロパティ (LogCallback) を追加し、`null` のときは `UnityEngine.Debug` にフォールバックする実装を行う。
  - Awake / InitialAssignments 適用 / Restore 例外 / Dispose チェーンの 4 系統で `Logger` が優先的に呼ばれることを `CapturingLogger` で検証する (観測可能な完了条件)。
  - _Requirements: 6.6, 9.4, 9.5, 12.3_
  - _Boundary: Facade.Api (Logging)_
  - _Depends: 1.3, 2.5_

- [ ] 7. Dispose チェーンと OnDisable / OnDestroy 契約
  - 下位層の解放順序と try/catch 保護、`OnDisable` で Dispose しない契約を TDD で固定する。

- [x] 7.1 OnDestroy Dispose チェーン順序の実装 (TDD)
  - 依存逆順 (AssignmentStore → Assigner → SenderStore → InfoProvider) で `is IDisposable d` 動的チェックの上 Dispose を呼び出す。
  - 各 Dispose を個別 try/catch で保護し、1 件失敗しても後続を継続することをモック具象のログ順で検証する。
  - 完了後に 4 フィールド参照を `null` 化し、Req 12.5 の `Current == this` 時 null 化を連動させる (観測可能な完了条件: モックの Dispose 順序ログが Persist→Assign→Store→InfoProvider となる)。
  - _Requirements: 12.1, 12.2, 12.3, 12.4, 12.5_
  - _Depends: 1.2_

- [ ] 7.2 OnDisable で Dispose しない契約の固定 (TDD)
  - `OnDisable()` は下位層 Dispose を呼ばないことをモックで検証する。
  - 一時無効化 → 再有効化のシナリオで下位層が維持されていることを PlayMode テストで確認する (観測可能な完了条件)。
  - _Requirements: 12.6_
  - _Depends: 7.1_

- [ ] 7.3 多重配置破棄側の Dispose 抑止 (TDD)
  - 多重配置検知で破棄される側の Facade では下位層構築が行われないため、Dispose チェーンも走らせないことを検証する。
  - 破棄側の `OnDestroy` で `Current == this` でないことから `Current` も変更しないことを確認する (観測可能な完了条件)。
  - _Requirements: 5.5, 12.7, 4.4_
  - _Depends: 3.3, 7.1_

- [ ] 8. Prefab アセットと既定値の整備
  - UPM パッケージ配布用の Prefab アセットを追加し、Inspector 既定値が Req 10 に一致する状態を確定させる。

- [x] 8.1 RuntimeDisplaySelector.prefab アセットの作成
  - `Packages/com.hidano.runtime-display-selector/Runtime/Prefabs/RuntimeDisplaySelector.prefab` を新規作成し、Facade MonoBehaviour をルートにアタッチする。
  - Resources ロードに依存しないこと、サンプル Prefab を同梱しないことをレビュー観点で確認する。
  - Unity Project ウィンドウ上で `Packages/com.hidano.runtime-display-selector/Runtime/Prefabs/` 配下に Prefab が可視であることを手動確認する (観測可能な完了条件)。
  - _Requirements: 2.1, 2.2, 2.3, 2.4, 2.6_
  - _Depends: 4.2_

- [ ] 8.2 Prefab 既定値の確定とリグレッションテスト
  - `InitialAssignments` 空、`SenderNamingPolicy` `package-foundation` 既定値、`AssignmentFilePath` 空/null、`AutoRestoreTiming = AfterStart`、`DuplicateBehavior = DestroyNewInstance`、`PersistAcrossScenes = false` を Prefab メタに保存する。
  - PlayMode テストで Prefab Instantiate 後、各プロパティが上記既定値を持つことを検証する (観測可能な完了条件)。
  - _Requirements: 2.5, 10.1, 10.2, 10.3, 10.4, 10.5, 10.6_
  - _Depends: 8.1_

- [ ] 9. Editor 層: CustomEditor とディスプレイ一覧表示
  - Editor アセンブリ側で Inspector にディスプレイ一覧を読み取り専用表示する CustomEditor を実装する。Runtime アセンブリは `UnityEditor` に依存しない。

- [ ] 9.1 Editor アセンブリ定義と RuntimeDisplaySelectorEditor 雛形
  - `Editor/` 配下に `.asmdef` を配置し Runtime アセンブリを参照させる (逆参照は禁止)。
  - `internal sealed class RuntimeDisplaySelectorEditor : UnityEditor.Editor` を `[CustomEditor(typeof(RuntimeDisplaySelector))]` で宣言し、`OnInspectorGUI` は最初 `DrawDefaultInspector()` のみを呼ぶ。
  - Runtime アセンブリに `UnityEditor` 参照がないことを静的検証で確認する (観測可能な完了条件)。
  - _Requirements: 8.1, 13.5_

- [x] 9.2 Edit / Play モード切替によるディスプレイ列挙表示 (TDD)
  - Edit Mode では `CreateDisplayInfoProvider()` 相当 (または `display-info-provider` 具象の直接 `new`) で一時 `IDisplayInfoProvider` を取得し、`using` で Dispose する実装を行う。
  - Play Mode では `RuntimeDisplaySelector.Current?.DisplayInfoProvider` から列挙結果を取得する。
  - 論理番号・名称・解像度を読み取り専用 UI で描画し、空配列のときは「ディスプレイ未検出」メッセージを表示する (観測可能な完了条件: Edit Mode で複数ディスプレイ列挙結果が HelpBox / GUILayout で可視)。
  - _Requirements: 8.2, 8.3, 8.4_

- [ ] 9.3 CustomEditor 例外 catch と UI 表示 (TDD)
  - 下位層からの例外を `EditorGUILayout.HelpBox` で表示し、Editor UI スレッドへ伝播させないことを EditMode テストで確認する。
  - `GetDisplays()` 公開 API が Inspector 表示と同じ列挙結果を返すことを確認する (観測可能な完了条件)。
  - _Requirements: 8.5, 8.6_
  - _Depends: 6.2, 9.2_

- [ ] 10. 統合テストと検証
  - Facade 全体の主要シナリオを end-to-end に近い形で検証し、スコープ境界 (Req 16) と Traceability (Req 17) を確認する。

- [ ] 10.1 Awake→Start→Restore→InitialAssignments 一連シーケンスの統合テスト
  - モック具象を差し替えた Facade で `AutoRestoreTiming` 3 値 × `RestoreResult` 4 パターン × `InitialAssignments` 有無を組み合わせ、シーケンスが期待通りとなることを検証する。
  - `Awake` 総処理時間が 100ms 未満 (モック計測) であること、`OnDestroy` の Dispose チェーン総時間が 100ms 未満であることを計測ログで記録する (観測可能な完了条件)。
  - _Requirements: 3.5, 6.2, 6.3, 6.4, 11.1, 11.2, 11.3, 11.4_
  - _Depends: 5.3, 7.1_

- [ ] 10.2 公開 API 経路と Inspector 直接編集経路の等価性検証
  - Inspector プロパティ setter 経由 / Inspector 直接編集 (SerializedObject.Update 経由) で下位層反映の差異を検証し、Req 7.7 の XML doc 契約どおり「直接編集は setter をバイパスする」旨が再現されることを確認する。
  - `SenderNamingPolicy` / `AssignmentFilePath` 変更が API 経由では即時伝播、Inspector 直接編集では Awake 前のみ有効、となることを PlayMode テストで記録する (観測可能な完了条件)。
  - _Requirements: 7.1, 7.2, 7.3, 7.4, 7.5, 7.6, 7.7_
  - _Depends: 6.1, 6.2, 6.3_

- [ ] 10.3 スコープ境界 / Traceability レビューと受入確認
  - `Klak.Spout` / `Newtonsoft.Json` / `UnityEditor` 名前空間型が Runtime アセンブリ公開 API に露出していないことをアセンブリリフレクションで検証する。
  - Requirement 16 / 17 を満たすことを `requirements.md` Traceability Matrix と突き合わせ、全 17 Requirement がタスクでカバーされていることをチェックリストで確認する (観測可能な完了条件: レビュー結果がマージ可能な状態)。
  - 非同期 API / 複数 Facade / GUI 設定画面 / サンプル同梱がスコープ外のままである旨を最終確認する。
  - _Requirements: 13.5, 16.1, 16.2, 16.3, 16.4, 16.5, 16.6, 16.7, 16.8, 16.9, 17.1, 17.2, 17.3, 17.4, 17.5_
  - _Depends: 7.2, 7.3, 8.2, 9.3, 10.1, 10.2_

## Requirements Coverage Summary

| Requirement | 対応タスク |
| --- | --- |
| 1 Facade MonoBehaviour 提供 | 3.1, 4.2 |
| 2 Prefab 配布 | 8.1, 8.2 |
| 3 Awake 構築 | 4.1, 4.2, 4.3, 10.1 |
| 4 Current アクセサ | 3.2, 7.3 |
| 5 多重配置検知 | 3.3, 7.3 |
| 6 自動復元タイミング | 5.1, 2.2, 6.4 |
| 7 Inspector / API 等価 | 3.1, 6.1, 6.2, 6.3, 10.2 |
| 8 ディスプレイ一覧表示 | 9.1, 9.2, 9.3 |
| 9 InitialAssignments | 2.3, 5.2 |
| 10 既定値 | 3.1, 8.2 |
| 11 Restore ↔ Initial 適用順序 | 5.3, 10.1 |
| 12 Dispose チェーン | 7.1, 7.2, 7.3, 6.4 |
| 13 ピュア C# 境界 | 1.1, 4.1, 4.2, 9.1, 10.3 |
| 14 PersistAcrossScenes | 3.4 |
| 15 下位層アクセサ | 4.4 |
| 16 スコープ境界 | 4.2, 10.3 |
| 17 Traceability | 10.3 |

全 17 Requirement がいずれかのタスクに割り当てられていることを確認済み。
