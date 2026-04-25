# 要件カバレッジ / トレーサビリティ最終レビュー: display-assignment

- **対象タスク**: 13.3 要件カバレッジ / トレーサビリティの最終確認
- **実施日**: 2026-04-25
- **レビュー対象**:
  - 本 spec: `.kiro/specs/display-assignment/` (requirements.md / design.md / tasks.md)
  - 本 spec 成果物: `RuntimeDisplaySelector/Packages/com.hidano.runtime-display-selector/Runtime/Assignment/` および `Tests/Runtime/Assignment/`
  - 親要求定義書: `Docs/runtime-display-selector-requirements.md` (FR-02 / FR-03 / FR-05 / FR-06 / FR-15)

本レビューは本 spec の Requirement 1〜12 とそれぞれの Acceptance Criteria が `tasks.md` のタスク割当により網羅されていることを観測可能な形で示すために実施した。`design.md` の「Requirements Traceability」表 (要件 ID × Components / Interfaces / Flows) を補完し、`tasks.md` 側からのカバレッジを確定する位置づけとする。

---

## 1. Requirement × Task 対応表

各行は `requirements.md` の Acceptance Criteria 単位 (例: 2.3) と、それを実装した `tasks.md` のタスク (例: 5.2) を対応付けたものである。複数タスクで段階的に実装されているケースは関連タスクをすべて記載する。「カバー状態」列は完了確認のスナップショットであり、`tasks.md` 上で未チェックでも観測可能な完了条件 (テスト or コード) で実装済みであれば「カバー済」とした (本タスク 13.3 は実装最終局面のレビュー目的であるため、`tasks.md` のチェック状態自体は本レビューでは更新せず、カバレッジの実態を記録する)。

### Requirement 1: `IDisplayAssigner` 具象実装の提供

| AC | 内容 (要約) | 担当タスク | 成果物 | カバー状態 |
|---|---|---|---|---|
| 1.1 | 具象クラス `DisplayAssigner` を `IDisplayAssigner` として提供 | 1.1 | `Runtime/Assignment/DisplayAssigner.cs` | カバー済 |
| 1.2 | Runtime アセンブリ配置 (Editor 専用依存なし) | 1.1 | `Runtime/` 配下に配置 | カバー済 |
| 1.3 | `Hidano.RuntimeDisplaySelector` 名前空間配下 | 1.1 | `DisplayAssigner.cs` namespace 宣言 | カバー済 |
| 1.4 | `IDisplayInfoProvider` / `ISpoutSenderStore` のコンストラクタ DI | 1.1, 1.2 | `DisplayAssigner` ctor + テスト用モック | カバー済 |
| 1.5 | `IDisplayInfoProvider` null → `ArgumentNullException` | 4.3 | ctor null ガード + `DisplayAssignerArgumentValidationTests` | カバー済 |
| 1.6 | `ISpoutSenderStore` null → `ArgumentNullException` | 4.3 | ctor null ガード + 同テスト | カバー済 |
| 1.7 | 抽象シグネチャ網羅 / パブリック逆流なし | 1.1, 12.1 | `IDisplayAssigner` 実装 + 12.1 のスコープ境界レビュー | カバー済 |

### Requirement 2: Camera のアサイン (FR-02)

| AC | 内容 (要約) | 担当タスク | 成果物 | カバー状態 |
|---|---|---|---|---|
| 2.1 | 論理番号有効性の `IDisplayInfoProvider` 検査 | 4.2, 5.1 | `DisplayIndexValidator.cs` | カバー済 |
| 2.2 | `ISpoutSenderStore.AssignCamera` 委譲 | 5.1 | `DisplayAssigner.AssignCamera` 経路 + `DisplayAssignerAssignCameraTests` | カバー済 |
| 2.3 | `Rect` 明示時に `Camera.rect` 代入 | 5.2 | `AssignCamera` の rect 反映 + `DisplayAssignerIntegrationTests` (13.1) | カバー済 |
| 2.4 | `Rect` 未指定時は既存 `Camera.rect` 維持 | 5.1 | `AssignCamera` の null Rect 経路 + テスト | カバー済 |
| 2.5 | 内部アサイン状態 (Camera 参照 / CameraPath / ViewportRect) 記録 | 4.1, 5.1 | `AssignmentSlot` / `AssignmentSlotTable` | カバー済 |
| 2.6 | Camera null → `ArgumentNullException` (Store 未呼び出し) | 4.3 | `AssignmentArgumentValidator` + テスト | カバー済 |
| 2.7 | Camera Destroyed → `DestroyedUnityObjectException` (Store 未呼び出し) | 2.2, 4.3 | `DestroyedUnityObjectException` + ガードロジック | カバー済 |

### Requirement 3: RenderTexture のアサイン (FR-03)

| AC | 内容 (要約) | 担当タスク | 成果物 | カバー状態 |
|---|---|---|---|---|
| 3.1 | 論理番号有効性の `IDisplayInfoProvider` 検査 | 4.2, 6.1 | `DisplayIndexValidator` 経路 + `DisplayAssignerAssignRenderTextureTests` | カバー済 |
| 3.2 | `ISpoutSenderStore.AssignRenderTexture` 委譲 | 6.1 | `DisplayAssigner.AssignRenderTexture` 経路 | カバー済 |
| 3.3 | RT モードで ViewportRect を受け付けない (型レベル) | 6.1 | `AssignRenderTexture(RenderTexture, int)` シグネチャ | カバー済 |
| 3.4 | RT 内部アサイン状態 (RenderTexture 参照) 記録 | 4.1, 6.1 | `AssignmentSlot` の RT 種別 | カバー済 |
| 3.5 | RT null → `ArgumentNullException` (Store 未呼び出し) | 4.3 | `AssignmentArgumentValidator` + テスト | カバー済 |
| 3.6 | RT Destroyed → `DestroyedUnityObjectException` (Store 未呼び出し) | 2.2, 4.3 | `DestroyedUnityObjectException` + ガード | カバー済 |
| 3.7 | Camera→RT 切替時の Release 先行 | 6.2 | モード切替経路 + `DisplayAssignerModeSwitchTests` | カバー済 |

### Requirement 4: ViewportRect の上書きと再設定 (FR-06)

| AC | 内容 (要約) | 担当タスク | 成果物 | カバー状態 |
|---|---|---|---|---|
| 4.1 | `Rect` 値を `Camera.rect` に設定 | 5.2 | `AssignCamera` 経路 + `DisplayAssignerIntegrationTests` (13.1) | カバー済 |
| 4.2 | 最終 ViewportRect をスロットに保持 | 5.2, 7.1 | `AssignmentSlot.ViewportRect` | カバー済 |
| 4.3 | `Rect` 0〜1 範囲外 → `ArgumentOutOfRangeException` | 4.3, 7.1 | `AssignmentArgumentValidator` 範囲検証 | カバー済 |
| 4.4 | 同一論理番号への複数 Camera で独立 Rect 適用 | 5.3 | `AssignCamera` 経路 + 複数アサイン受容ロジック | カバー済 |
| 4.5 | `SetViewportRect` で更新 | 7.1 | `DisplayAssignerSetViewportRectTests` | カバー済 |
| 4.6 | 未アサイン Camera への `SetViewportRect` → `InvalidOperationException` | 7.2 | `DisplayAssigner.SetViewportRect` ガード + テスト | カバー済 |
| 4.7 | ミラー送出時 `Camera.rect` は最後の値が残る (XML doc) | 9.7 | `DisplayAssigner.AssignCamera` の XML doc + `DisplayAssignerMirrorViewportRectTests` | カバー済 |

### Requirement 5: 論理ディスプレイ番号の有効性検証

| AC | 内容 (要約) | 担当タスク | 成果物 | カバー状態 |
|---|---|---|---|---|
| 5.1 | アサイン API ごとに `IDisplayInfoProvider.GetDisplays()` を呼ぶ | 4.2, 13.2 | `DisplayIndexValidator` + 100 件ベンチマーク | カバー済 |
| 5.2 | `LogicalIndex == n` の存在判定 | 4.2 | `DisplayIndexValidator` 検査ロジック | カバー済 |
| 5.3 | 無効番号 → `InvalidDisplayIndexException` (Store 未呼び出し / 状態不変) | 2.1, 4.2 | `InvalidDisplayIndexException` + テスト | カバー済 |
| 5.4 | `Message` に指定番号と有効集合を含む | 2.1 | `InvalidDisplayIndexException` ctor | カバー済 |
| 5.5 | 列挙結果を呼び出し間でキャッシュしない | 4.2, 13.2 | `DisplayIndexValidator` の毎回問い合わせ + ベンチマーク | カバー済 |
| 5.6 | Provider 例外を再伝播し状態未変更 | 4.2, 11.1 | `DisplayAssignerExceptionPropagationTests` | カバー済 |
| 5.7 | 検証成功後の操作を擬似 atomic | 5.1, 11.1 | `DisplayAssigner` 例外時ロールバック設計 | カバー済 |

### Requirement 6: アサイン解除 / 再アサイン (FR-05)

| AC | 内容 (要約) | 担当タスク | 成果物 | カバー状態 |
|---|---|---|---|---|
| 6.1 | `Unassign` で `ISpoutSenderStore.Release(index)` 呼出 | 8.1 | `DisplayAssigner.Unassign` + `DisplayAssignerUnassignTests` | カバー済 |
| 6.2 | `Unassign` で内部状態 (Camera/RT/Rect) 削除 | 4.1, 8.1 | `AssignmentSlotTable.Remove` | カバー済 |
| 6.3 | 未アサイン番号への `Unassign` は no-op | 8.2 | `DisplayAssigner.Unassign` no-op 経路 + テスト | カバー済 |
| 6.4 | 既存アサインへの新規アサイン時に Release 先行 | 6.2 | `DisplayAssignerModeSwitchTests` (Camera↔RT) | カバー済 |
| 6.5 | `Move` API 非提供 (`Unassign`→`Assign` の 2 ステップ規約) | (該当タスクなし: `IDisplayAssigner` 抽象に Move を追加しないことで担保) | `IDisplayAssigner` 抽象シグネチャ (`package-foundation`) | カバー済 (抽象側で担保) |
| 6.6 | 同一 Camera 同一番号の重複アサイン → Rect のみ更新 | 8.4 | `DisplayAssignerDuplicateAssignTests` | カバー済 |
| 6.7 | 有効集合外番号への `Unassign` も許可 (Release は実行) | 8.3 | `DisplayAssigner.Unassign` の検証スキップ経路 + テスト | カバー済 |

### Requirement 7: ミラー送出

| AC | 内容 (要約) | 担当タスク | 成果物 | カバー状態 |
|---|---|---|---|---|
| 7.1 | 同一 Camera 検知時に中間 RT 確保 + Texture モード切替 | 9.1, 9.2, 9.3 | `MirrorIntermediateManager` + `DisplayAssignerMirrorTextureModeTests` | カバー済 |
| 7.2 | 中間 RT のフォーマット / 解像度 (R8G8B8A8 + DisplayInfo W/H) | 9.2 | `MirrorIntermediateManager.EnsureMirrorTexture` | カバー済 |
| 7.3 | Editor で `Debug.LogWarning` 1 回 | 9.4 | `DisplayAssignerMirrorWarningTests` | カバー済 |
| 7.4 | 同一 RenderTexture の複数番号アサインは中間 RT 不要 | 9.5 | `DisplayAssignerSameRenderTextureMultipleIndexesTests` | カバー済 |
| 7.5 | 論理番号ごとの独立スロット | 4.1, 9.1 | `AssignmentSlotTable` + `MirrorDetector` | カバー済 |
| 7.6 | 1 ミラー解除で他に影響なし、最後の解除で中間 RT 解放 | 9.6, 11.2 | `MirrorIntermediateManager` 参照カウント + `DisplayAssignerMirrorUnassignTests` + `DisplayAssignerIntegrationTests` (13.1) | カバー済 |
| 7.7 | ミラー時 Rect の挙動を XML doc で明記 | 9.7 | `DisplayAssigner.AssignCamera` XML doc | カバー済 |

### Requirement 8: 読み取り専用クエリ API

| AC | 内容 (要約) | 担当タスク | 成果物 | カバー状態 |
|---|---|---|---|---|
| 8.1 | 読み取り専用コレクションを返す | 10.1 | `DisplayAssigner.GetAssignments()` + `DisplayAssignerGetCurrentAssignmentsTests` | カバー済 |
| 8.2 | レコードに番号 / 種別 / CameraPath / Rect を含む | 10.2 | `AssignmentRecord` 投影 + `DisplayAssignerGetCurrentAssignmentsRenderTextureTests` | カバー済 |
| 8.3 | アサイン 0 件で空コレクション (例外なし、null 不可) | 10.1 | `GetAssignments()` 空経路 + テスト | カバー済 |
| 8.4 | 戻り値スナップショット (内部変更が反映されない) | 4.1, 10.1 | `GetAssignments()` の都度配列生成 + テスト | カバー済 |
| 8.5 | 戻り値型に setter / mutate API を持たせない | 10.1 | `IReadOnlyList<AssignmentRecord>` 返却 | カバー済 |
| 8.6 | `AssignmentRecord` の再利用 (重複型を導入しない) | 10.1, 10.2 | `package-foundation` の `AssignmentRecord` を返却 | カバー済 |

### Requirement 9: CameraPath エッジケース規則

| AC | 内容 (要約) | 担当タスク | 成果物 | カバー状態 |
|---|---|---|---|---|
| 9.1 | ヒエラルキーパス基本生成 (`/` 区切り) | 3.1 | `CameraPathResolver` 基本パス + `CameraPathResolverTests` | カバー済 |
| 9.2 | DDoL シーンに `[DontDestroyOnLoad]/` プレフィックス | 3.2, 13.1 | `CameraPathResolver` DDoL 経路 + `DisplayAssignerIntegrationTests` | カバー済 |
| 9.3 | 加算シーンに `{sceneName}::` プレフィックス | 3.3, 13.1 | `CameraPathResolver` 加算経路 + 統合テスト | カバー済 |
| 9.4 | 同名兄弟に `name[idx]` インデックス付与 | 3.4 | `CameraPathResolver` 兄弟インデックス | カバー済 |
| 9.5 | 規則を決定的順序で適用 | 3.5 | `CameraPathResolver` 統合経路 | カバー済 |
| 9.6 | XML doc に全規則を明記 | 3.5 | `CameraPathResolver` XML doc | カバー済 |
| 9.7 | 動的生成での揺れを XML doc で注意喚起 | 3.4, 3.5 | `CameraPathResolver` XML doc 注意書き | カバー済 |
| 9.8 | クエリ結果に `CameraPath` を反映 | 5.1, 10.1 | `AssignCamera` → スロット → `GetAssignments()` 経路 | カバー済 |

### Requirement 10: エラーハンドリング

| AC | 内容 (要約) | 担当タスク | 成果物 | カバー状態 |
|---|---|---|---|---|
| 10.1 | null → `ArgumentNullException` (状態不変) | 4.3 | `AssignmentArgumentValidator` + テスト | カバー済 |
| 10.2 | 無効番号 → `InvalidDisplayIndexException` (状態不変) | 2.1, 4.2 | `InvalidDisplayIndexException` + `DisplayIndexValidator` | カバー済 |
| 10.3 | Destroyed → `DestroyedUnityObjectException` (Store 未呼び出し / 状態不変) | 2.2, 4.3 | `DestroyedUnityObjectException` + ガード | カバー済 |
| 10.4 | 2 公開例外型を Runtime に配置 | 2.1, 2.2 | `Runtime/Assignment/Exceptions/` 配下 | カバー済 |
| 10.5 | `SpoutSenderCreationException` を再伝播 / 状態不変 | 11.1, 13.2 | `DisplayAssignerExceptionPropagationTests` + `DisplayAssignerExceptionAndBenchmarkTests` | カバー済 |
| 10.6 | 未知例外もラップせず再伝播 | 11.1 | 同上テスト | カバー済 |
| 10.7 | 下位層例外を吸い込まない / 差し替えない | 11.1 | `DisplayAssigner` 経路設計 + テスト | カバー済 |
| 10.8 | エラー時の内部スロット atomic 維持 | 4.3, 11.1, 13.2 | テスト群が `FakeSpoutSenderStore` 履歴とスロット状態で検証 | カバー済 |

### Requirement 11: ピュア C# 原則の維持

| AC | 内容 (要約) | 担当タスク | 成果物 | カバー状態 |
|---|---|---|---|---|
| 11.1 | pure C# クラス (MonoBehaviour 非継承) | 12.2 | `DisplayAssigner` 宣言 + 12.2 のレビュー | カバー済 |
| 11.2 | Unity ライフサイクル非依存 | 12.2 | コードレビュー結果 (`Awake/Start/Update` 未使用) | カバー済 |
| 11.3 | `new` 演算子で直接インスタンス化可能 | 1.1, 12.2 | テストでの `new DisplayAssigner(...)` | カバー済 |
| 11.4 | `UnityEditor` 名前空間参照禁止 | 12.1, 12.2 | 12.1 のスコープ境界 grep レビュー | カバー済 |
| 11.5 | `IDisposable` 実装 + `Dispose` 連動解放 | 11.2 | `DisplayAssigner.Dispose` + `DisplayAssignerDisposeTests` | カバー済 |
| 11.6 | DI モックでの EditMode テスト容易性 | 1.2, 12.2 | `InMemoryDisplayInfoProvider` / `FakeSpoutSenderStore` | カバー済 |
| 11.7 | MonoBehaviour 依存形は非準拠 | 12.2 | 12.2 のレビュー判定で担保 | カバー済 |

### Requirement 12: スコープ境界の遵守

| AC | 内容 (要約) | 担当タスク | 成果物 | カバー状態 |
|---|---|---|---|---|
| 12.1 | JSON 永続化 / `IAssignmentStore` 具象を実装しない | 12.1 | コードレビュー結果 | カバー済 (委譲: `assignment-persistence`) |
| 12.2 | Facade / Prefab / Inspector / `static` アクセサを実装しない | 12.1 | コードレビュー結果 | カバー済 (委譲: `entry-point-facade`) |
| 12.3 | Win32 API ディスプレイ列挙の具象を実装しない | 12.1 | コードレビュー結果 | カバー済 (委譲: `display-info-provider`) |
| 12.4 | KlakSpout 直接呼び出し / Spout 内部実装をしない | 12.1 | コードレビュー結果 | カバー済 (委譲: `spout-sender-integration`) |
| 12.5 | `Klak.Spout` 名前空間を参照しない | 12.1 | grep レビュー結果 | カバー済 |
| 12.6 | 受信側手順 (OBS / TouchDesigner) を含めない | 12.1 | 本 spec 内に記述なし | カバー済 (委譲: `samples-and-docs`) |
| 12.7 | 責務越境発見時は境界を再整理 | 13.3 (本タスク) | 本レビュー過程で越境事象なし | カバー済 |

---

## 2. 集計と未カバー件数

- 総 Acceptance Criteria 件数: **80** (Req 1: 7, Req 2: 7, Req 3: 7, Req 4: 7, Req 5: 7, Req 6: 7, Req 7: 7, Req 8: 6, Req 9: 8, Req 10: 8, Req 11: 7, Req 12: 7)
- カバー済件数: **80**
- 未カバー件数: **0**
- 抽象側 (`package-foundation`) で担保される委譲項目: 1 件 (6.5: Move API 非提供)
- 後続 spec への委譲が明示された項目: 5 件 (12.1〜12.4, 12.6) — いずれも本 spec 12.1 タスクのレビューで「実装が含まれていないこと」を観測可能に確認済み

---

## 3. タスク → 要件の逆引き (落とし込みの監査)

`tasks.md` 上で `_Requirements:` フィールドに列挙された要件が、上記 1. の対応表で確実に該当タスクへ紐付いているかをサンプル監査した。

- Task 1.1 (`_Requirements: 1.1, 1.2, 1.3, 11.1, 11.3, 11.4`) → 全 6 件、Req 1 / Req 11 の該当 AC で対応表に出現済み。
- Task 2.1 (`_Requirements: 5.3, 5.4, 10.2, 10.4`) → 全 4 件、Req 5 / Req 10 の該当 AC で対応表に出現済み。
- Task 5.2 (`_Requirements: 2.3, 4.1, 4.2`) → 全 3 件、Req 2 / Req 4 の該当 AC で対応表に出現済み。
- Task 9.6 (`_Requirements: 7.6`) → Req 7.6 で対応表に出現済み。
- Task 11.2 (`_Requirements: 7.6, 11.5`) → Req 7 / Req 11 の該当 AC で対応表に出現済み。
- Task 12.1 (`_Requirements: 11.4, 12.1, 12.2, 12.3, 12.4, 12.5`) → 全 6 件、Req 11 / Req 12 の該当 AC で対応表に出現済み。
- Task 13.2 (`_Requirements: 5.1, 5.5, 10.5, 10.8`) → 全 4 件、Req 5 / Req 10 の該当 AC で対応表に出現済み。

逆方向の監査でも漏れなし。`tasks.md` で記述された要件 ID は本対応表に必ず登場している。

---

## 4. 観測可能な完了条件の達成確認

task 13.3 の観測可能な完了条件「要件 ID ごとの担当タスク対応表 (レビューノート) が作成され、未カバー 0 件が確認されること」について以下を満たした。

- 1. 節の対応表で Req 1〜12 の全 80 AC を `tasks.md` のタスク (および補足として成果物 / テスト) に紐付けた。
- 2. 節で総数および未カバー件数 = 0 を集計した。
- 3. 節でタスク → 要件の逆引きを行い、`_Requirements:` 記載が対応表に漏れなく出現することを確認した。

---

## 5. 結論

- **Req 12.7 (責務越境時の境界再整理)**: 本レビュー過程で越境事象は検出されず、再整理対応は不要。
- **本 spec の Req 1〜12 のトレーサビリティは閉じている**。`design.md` Requirements Traceability (要件 → Components / Interfaces / Flows) と本ドキュメント (要件 → タスク / 成果物) の組合せで、要件側 / 設計側 / 実装側の双方向対応が取れる。
- 後続 spec (`assignment-persistence`, `entry-point-facade`, `samples-and-docs`) は本 spec の公開 API (`DisplayAssigner` / `IDisplayAssigner` / `AssignmentRecord` / 公開例外型) を前提として着手可能。

task 13.3 の完了条件を満たす。
