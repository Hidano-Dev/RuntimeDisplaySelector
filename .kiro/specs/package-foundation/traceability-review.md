# トレーサビリティ最終レビュー: package-foundation

- **対象タスク**: 10.2 親要求定義書 FR-ID とのトレーサビリティを最終レビューする
- **実施日**: 2026-04-25
- **レビュー対象**:
  - 親要求定義書: `Docs/runtime-display-selector-requirements.md` (FR-01 ～ FR-18)
  - 本 spec: `.kiro/specs/package-foundation/` (requirements.md / design.md / tasks.md)
  - 本 spec 成果物: `RuntimeDisplaySelector/Packages/com.hidano.runtime-display-selector/`

本レビューは Req 13.1 / 13.2 / 13.3 / 13.4 および task 10.2 の観測可能な完了条件に対し、親要求定義書の FR-ID と本 spec 成果物との対応関係を網羅的に突合した結果を記録する。最終的な FR-ID × 本 spec 成果物のマッピング表は `design.md` の「Requirements Traceability」節に確定し、本ドキュメントはレビュープロセスとその根拠を補足する位置づけとする。

---

## 1. FR-ID カバレッジの突合

### 1.1 本 spec がカバーする FR-ID

本 spec の Dig セクション (requirements.md) および design.md Goals / Requirements Traceability に記載されたカバー範囲は以下の 12 件。タスク 10.2 の記述と完全一致することを確認済み。

| FR-ID | タイトル | requirements.md Dig 記載 | design.md Goals 記載 | 本 spec 成果物 |
|---|---|---|---|---|
| FR-01 | ディスプレイ一覧取得 | ✓ | ✓ | `IDisplayInfoProvider` / `DisplayInfo` |
| FR-02 | Camera のアサイン | ✓ | ✓ | `IDisplayAssigner.AssignCamera` / `ISpoutSenderStore.AssignCamera` |
| FR-03 | RenderTexture のアサイン | ✓ | ✓ | `IDisplayAssigner.AssignRenderTexture` / `ISpoutSenderStore.AssignRenderTexture` |
| FR-04 | Spout センダー名の命名規約 | ✓ | ✓ | `SenderNamingPolicy` |
| FR-05 | アサイン解除 / 再アサイン | ✓ | ✓ | `IDisplayAssigner.Unassign` / `ISpoutSenderStore.Release` / `ReleaseAll` |
| FR-06 | ViewportRect 上書きによる分割表示 | ✓ | ✓ | `IDisplayAssigner.AssignCamera(viewportRect)` / `AssignmentRecord.ViewportRect` / `ViewportRectValue` |
| FR-07 | アサイン情報の保存 | ✓ | ✓ | `IAssignmentStore.Save` / `AssignmentRecord` |
| FR-08 | アサイン情報の復元 | ✓ | ✓ | `IAssignmentStore.Load` + 失敗時無例外契約 (XML doc) |
| FR-09 | StreamingAssets 外保存 | ✓ | ✓ | `IAssignmentStore.Save/Load(path)` + `Save` 失敗時エラーログ契約 |
| FR-10 | API ファーストの提供形態 | ✓ | ✓ | `Hidano.RuntimeDisplaySelector` 名前空間 / 全 Port のピュア C# 抽象 |
| FR-14 | Spout 送信の実装方針 | ✓ | ✓ | `package.json` での `jp.keijiro.klak.spout >= 2.0.6` 宣言 / `ISpoutSenderStore` |
| FR-15 | Spout 送信モード (Camera / Texture) | ✓ | ✓ | `ISpoutSenderStore.AssignCamera` / `AssignRenderTexture` の 2 メソッド分離 (R-A 解決) |

### 1.2 後続 spec に委譲する FR-ID

| FR-ID | タイトル | 委譲先 spec | 本 spec での前提条件担保 |
|---|---|---|---|
| FR-11 | Inspector 操作との等価性 | `entry-point-facade` | Editor asmdef の境界を用意 (Req 2) |
| FR-12 | 最小サンプルシーン | `samples-and-docs` | README `Receiver Setup (Placeholder)` 節 (Req 9.3) |
| FR-13 | エントリポイント多重配置検知 | `entry-point-facade` | コアロジックを MonoBehaviour 非依存のピュア C# で提供 (Req 10) |
| FR-16 | Editor / Standalone 同一挙動 | `spout-sender-integration`, `display-info-provider` | Runtime asmdef の全プラットフォーム許容 (Req 2.3) / コア抽象の実行環境非依存性 (Req 10.5) |
| FR-17 | 対応受信アプリ (OBS / TouchDesigner) | `samples-and-docs` | README `Receiver Setup (Placeholder)` 節 (Req 9.3) |
| FR-18 | 受信側セットアップドキュメント | `samples-and-docs` | README placeholder + KlakSpout / Newtonsoft.Json ライセンス記載 (Req 9.3 / 9.8) |

### 1.3 カバレッジ漏れ / 誤分類の有無

- `カバー 12 件 + 委譲 6 件 = 18 件` が `FR-01 ～ FR-18` と完全一致。漏れ / 重複 / 誤分類なし。
- 親要求定義書 8 章の初版 (0.1.0) 提供範囲 (FR-01 ～ FR-18 すべて「提供」) のうち、本 spec で抽象層の提供を担う 12 件と、後続 spec で具象を担う 6 件の切り分けは design.md の Boundary Commitments と整合している。

---

## 2. XML doc と親要求定義書の整合性レビュー (Req 13.3)

本 spec のコア抽象 4 Port + 値オブジェクト 4 種の XML doc を、親要求定義書の各 FR 記述と逐条突合した結果、矛盾は検出されなかった。以下、主要な整合点を FR-ID 別に記録する。

### FR-01 (ディスプレイ一覧取得) ↔ `IDisplayInfoProvider` / `DisplayInfo`

- 親要求: 「論理ディスプレイ番号 (int, 0 始まり)」 → `DisplayInfo.Index` XML doc「0 始まりの論理ディスプレイ番号」と一致。
- 親要求: 「ディスプレイ名 (string, OS が報告する識別名。取得不能な場合は代替文字列)」 → `DisplayInfo.Name` XML doc が「`null` を空文字に正規化するのみ」「説明的な代替文字列の生成は具象実装の責務」と明示しており、親要求の「代替文字列」方針と整合 (Req 4.6)。
- 親要求: 「戻り値は読み取り専用のデータコレクション (例: `IReadOnlyList<DisplayInfo>`)」 → `IDisplayInfoProvider.GetDisplays()` が `IReadOnlyList<DisplayInfo>` を返却、XML doc で「書き換え不可」を明記。
- 親要求: 「呼び出すたびに最新情報を返す」 → `IDisplayInfoProvider` XML doc 「呼び出すたびに最新ディスプレイ構成を返す」と直接一致。
- 親要求: 「列挙要素のインデックスと `DisplayInfo.Index` が一致」 → `IDisplayInfoProvider` XML doc に契約として明記 (Req 4.8 相当)。

### FR-02 (Camera のアサイン) ↔ `IDisplayAssigner.AssignCamera`

- 親要求: 「Camera インスタンスと論理ディスプレイ番号を受け取る」 → `AssignCamera(Camera camera, int displayIndex, Rect? viewportRect = null)` と一致。
- 親要求: 「ViewportRect 未指定時は既存の `Camera.rect` を変更しない」 → XML doc 「`viewportRect` が `null` の場合、既存の `Camera.rect` を変更してはならない」と一致 (Req 6.3)。
- 親要求: 「無効な論理ディスプレイ番号 → 例外または明示的エラー通知」 → XML doc で具象実装に対し `ArgumentOutOfRangeException` 投出を契約化 (Req 6.6)。
- 親要求: 「同一番号への再アサイン → 旧センダー解放」 → `ISpoutSenderStore.AssignCamera` XML doc 「旧センダーを解放してから新しい Camera に差し替える」と一致。

### FR-03 (RenderTexture のアサイン) ↔ `IDisplayAssigner.AssignRenderTexture` / `ISpoutSenderStore.AssignRenderTexture`

- 親要求: 「KlakSpout の RenderTexture 送信モードを利用」 → `ISpoutSenderStore.AssignRenderTexture` XML doc が FR-03 / FR-15 を参照。具象実装は `spout-sender-integration` spec に委譲。
- 親要求定義書 5.4.FR-07 の「RenderTexture のアサインは保存対象とするか否かは設計フェーズで確定する (初版では Camera のみ対象)」は design.md Risks および `IDisplayAssigner` XML doc 「`AssignRenderTexture` で追加されるアサインはランタイム限定であり、`IAssignmentStore` による永続化の対象外」で明示的に反映済み。

### FR-04 (センダー名の命名規約) ↔ `SenderNamingPolicy`

- 親要求: 「既定で予測可能な命名規則 (例: `RuntimeDisplaySelector_Display_0`, `RuntimeDisplaySelector_Display_1` …)」 → `SenderNamingPolicy.Default.Resolve(0)` が `"RuntimeDisplaySelector_Display_0"` を返す実装 (EditMode テスト `SenderNamingPolicyTests` で担保済み)。
- 親要求: 「プリフィックスおよびテンプレートは Inspector / API から上書き可能」 → `WithPrefix(string)` / `WithTemplate(string)` の Wither API で API 経由の上書きを担保 (Req 8.4)。Inspector 上書きは後続 `entry-point-facade` spec に委譲。
- 親要求: 「複数の Unity アプリケーションを同時起動してセンダー名衝突を避けるケースに対応」 → `SenderNamingPolicy` XML doc 「複数 Unity アプリケーションを同時起動した際のセンダー名衝突を … 上書きによって回避」と一致。

### FR-05 (アサイン解除 / 再アサイン) ↔ `IDisplayAssigner.Unassign` / `ISpoutSenderStore.Release(All)`

- 親要求: 「アサイン解除時、対応する Spout センダーは閉じる」 → `ISpoutSenderStore.Release(int)` XML doc 「指定された論理ディスプレイ番号に紐付くセンダーを解放する」と一致。
- 親要求: 「同一の論理ディスプレイ番号に複数の Camera を ViewportRect 分割でアサインできる … 単一の Spout センダーへ複数カメラの描画結果が合成された状態で送出される」 → `IDisplayAssigner` XML doc 「同一 `displayIndex` に対して複数 Camera を `viewportRect` 分割でアサインする利用形態を許容」「単一の Spout センダーに対する ViewportRect 合成として扱われる」と一致 (Req 6.7)。

### FR-06 (ViewportRect 上書きによる分割表示) ↔ `IDisplayAssigner.AssignCamera(viewportRect)` / `AssignmentRecord.ViewportRect`

- 親要求: 「Camera A を Display 1, Rect(0, 0, 0.5, 1)、Camera B を Display 1, Rect(0.5, 0, 0.5, 1) にアサイン」 → `IDisplayAssigner.AssignCamera` の同一 `displayIndex` 複数呼び出し + 異なる `viewportRect` の契約 (Req 6.7) で表現可能。
- 親要求: 「ViewportRect の値は API 経由で後から再設定可能」 → 同一 `displayIndex` + 同一 `camera` に対する `AssignCamera` の再呼び出しで上書き可能。`AssignmentRecord.WithViewportRect(rect)` が「不変性を保ったまま ViewportRect を差し替える」With-style API として存在。

### FR-07 (アサイン情報の保存) ↔ `IAssignmentStore.Save` / `AssignmentRecord`

- 親要求: 「対象 Camera を識別する情報 (シーン内の識別子)」 → `AssignmentRecord.CameraPath` が「シーンルートから `/` 区切りのヒエラルキーパス」として XML doc で固定 (D-3 / D-6)。重複パスなどのエッジケースは `display-assignment` spec に委譲 (D-7) を明示しており、親要求の粒度と整合。
- 親要求: 「アサイン先論理ディスプレイ番号 / ViewportRect / Spout センダー名のカスタマイズ設定」 → `AssignmentRecord.DisplayIndex` / `ViewportRect: ViewportRectValue?` / `SenderName: string` で網羅。
- 親要求: 「初版では Camera のみ対象とする方針を推奨」 → `IDisplayAssigner.AssignRenderTexture` XML doc 「0.1.0 では Camera のみ永続化対象」で明記済み。

### FR-08 (アサイン情報の復元) ↔ `IAssignmentStore.Load`

- 親要求: 「読み込み対象ファイルが存在しない / JSON パースに失敗した場合は、例外を投げずにログ出力のみ行い、既定状態 (アサインなし) で起動を継続する」 → `IAssignmentStore.Load` XML doc 「対象ファイルが存在しない、または JSON パースに失敗した場合、具象実装は例外を呼び出し側に伝播させず、ログ出力のみを行い、既定状態である空リストを返す」と逐条一致 (Req 7.5)。
- 親要求: 「システム再起動時に自動的に復元するモードと、手動呼び出しでのみ復元するモード」 → 自動復元フラグは後続 `entry-point-facade` spec の Facade 層責務として委譲。Port レベルでは `Load` の明示呼び出しのみ提供。

### FR-09 (StreamingAssets 外保存) ↔ `IAssignmentStore.Save/Load(path)`

- 親要求: 「書き込み失敗時に明示的なエラーログを出力する」 → `IAssignmentStore.Save` XML doc 「書き込みに失敗した場合 … 具象実装は例外を呼び出し側に伝播させず、明示的なエラーログ (`UnityEngine.Debug.LogError` 等) を出力する」で一致 (Req 7.6)。
- 親要求: 「保存先パスをオプションとして API から指定可能にする」 → `Save(records, path = null)` / `Load(path = null)` の optional `path` 引数で担保 (Req 7.2)。

### FR-10 (API ファースト) ↔ 名前空間規約 / 全 Port

- 親要求: 「名前空間 `Hidano.RuntimeDisplaySelector` (または同等の企業識別子付き名前空間)」 → Runtime asmdef の `rootNamespace` が `"Hidano.RuntimeDisplaySelector"` / Editor asmdef が `"Hidano.RuntimeDisplaySelector.Editor"` で一致 (Req 3.1 / 3.2)。
- 親要求: 「機能はすべて C# API から操作可能」 → 全 Port が Runtime アセンブリ上でピュア C# 抽象として公開。MonoBehaviour / ScriptableObject 非依存。

### FR-14 (Spout 送信の実装方針) ↔ `package.json` / `ISpoutSenderStore`

- 親要求: 「`keijiro/KlakSpout` (パッケージ名 `jp.keijiro.klak.spout`、… 2.0.6 … ライセンス Unlicense) を依存として組み込み」 → `package.json.dependencies` に `jp.keijiro.klak.spout: "2.0.6"` を宣言 (Req 1.5)。
- 親要求: 「本パッケージはその上に論理ディスプレイ番号とセンダーの対応付けを担う薄いラッパー層を提供」 → `ISpoutSenderStore` が論理ディスプレイ番号 (`int`) をキーとする抽象 (Req 5.2)。

### FR-15 (Spout 送信モード) ↔ `ISpoutSenderStore` の 2 メソッド分離

- 親要求: 「Camera モード / Texture モード」 → `AssignCamera` / `AssignRenderTexture` の 2 メソッド。design.md R-A 「Camera 入力と RenderTexture 入力は別メソッドで公開」と一致。
- 親要求: 「Game View モード (GameView 全体をキャプチャ) は本パッケージでは使用しない」 → `ISpoutSenderStore` に GameView 関連 API を定義していないことで担保。
- 親要求: 「アルファチャンネルの扱いは KlakSpout の制約 (送信は R8G8B8A8 UNorm) に準拠」 → 本 spec では Port の抽象のみ定義し、色空間制約は `spout-sender-integration` spec の具象責務として明示的に委譲 (矛盾なし)。

### 委譲 FR-ID (FR-11 / FR-12 / FR-13 / FR-16 / FR-17 / FR-18) の扱い

- いずれも「抽象層を超える具象 (Inspector UI / MonoBehaviour Facade / サンプルシーン / 受信アプリ連携詳細)」 に属し、親要求定義書の記述と本 spec の Boundary Commitments (Out of Boundary 節) が整合。
- 本 spec は各委譲 FR の「前提条件」のみを担保し (Editor asmdef 境界、全プラットフォーム対応 Runtime asmdef、README placeholder 節、コアロジックのピュア C# 性)、具体実装に踏み込まないことで「親要求に無い機能要件の新規導入」を回避している。

### 矛盾検出の結果

- 本レビューの範囲では、親要求定義書と本 spec のコア抽象契約 (XML doc) との間に矛盾は検出されなかった。
- Req 13.3 の「矛盾があれば本 spec 側を修正する方針」を適用すべき事象なし。

---

## 3. 親要求定義書に無い機能要件の新規導入レビュー (Req 13.4)

本 spec のコア抽象が親要求定義書に記載されない機能要件を新規に導入していないかを、各成果物について逐条チェックした。以下の 5 点のみが「親要求定義書に明示はないが、本 spec で決定された設計上の細目」として Dig / Decisions Table に根拠を持つことを確認済み。いずれも新規機能要件の導入ではなく、親要求定義書記述を型レベルで形式化するための設計決定に留まるため、Req 13.4 に抵触しない。

| # | 項目 | 本 spec での決定 | 親要求定義書における扱い | 根拠 |
|---|---|---|---|---|
| 1 | `AssignmentRecord.CameraPath` が「シーンルートから `/` 区切りヒエラルキーパス」 | D-3 / D-6 で pin | 親要求 5.4.FR-07「シーン内の識別子 (例: Prefab/MonoBehaviour の Inspector に設定された名称、またはヒエラルキーパス)」として例示 | 親要求の例示を型レベルで確定する設計決定。Dig D-3 / D-6 に根拠明記済み |
| 2 | `SenderNamingPolicy` の既定テンプレート `"{Prefix}{Index}"` | 本 spec で pin (design.md "命名ポリシー補足") | 親要求 FR-04 は「予測可能な命名規則 (例: `RuntimeDisplaySelector_Display_0`)」のみ例示し、テンプレート構文自体は未指定 | 親要求の例示 (`..._Display_0`) を再現する最小テンプレートを定義。新規機能要件ではなく、上書き可能性 (Req 8.4) を担保する実装形式 |
| 3 | `AssignmentRecord` に `SenderName` (optional) フィールドを持つ | design.md / 本実装 | 親要求 5.4.FR-07 「Spout センダー名のカスタマイズ設定があればそれも保存」 | 親要求記述の直接的な型表現。新規機能要件ではない |
| 4 | `ViewportRectValue` を `UnityEngine.Rect` 非依存のピュア値型として導入 | design.md | 親要求 FR-06 は `Camera.rect` を使用、永続化構造は未規定 | Newtonsoft.Json シリアライズ互換 (D-2) 担保のための補助型。ViewportRect の機能要件自体は FR-06 の範囲内 |
| 5 | `ISpoutSenderStore` が `Camera` / `RenderTexture` の 2 メソッドを別個に公開 (設計決定 R-A) | design.md | 親要求 FR-15 は Camera / Texture モードの存在のみ規定 | 親要求の「2 つの送信モード」をシグネチャに展開した実装形式。新規機能要件ではない |

Req 13.4 の観点で Issue として記録すべき「親要求定義書に無い機能要件の新規導入」は検出されなかった。

---

## 4. observable 完了条件の達成確認

task 10.2 の観測可能な完了条件「親要求定義書 FR-01〜FR-18 と本 spec 成果物のマッピング表が design.md Requirements Traceability で完全に閉じる」について、本レビューで以下を実施済み。

- design.md「Requirements Traceability」節に「FR-ID × 本 spec 成果物 マッピング表」を追加し、FR-01 ～ FR-18 の 18 項目すべてに「本 spec での対応」「委譲先 spec」「状態 (抽象 完了 / 委譲)」を 1 対 1 で記載した。
- 本ドキュメント (`traceability-review.md`) でレビュー過程と XML doc 整合性の詳細根拠を補足した。

これにより、親要求定義書 FR-01 ～ FR-18 から本 spec 成果物への双方向のトレーサビリティが、design.md と本レビュー文書の組合せで閉じる。

---

## 5. 結論

- **Req 13.1 (FR-ID マッピングの明示)**: design.md Requirements Traceability 節の拡充により充足。
- **Req 13.2 (具象実装を本 spec の成果物として扱わない)**: Boundary Commitments / Out of Boundary 節および FR-11 / FR-12 / FR-13 / FR-16 / FR-17 / FR-18 の委譲状態により充足。
- **Req 13.3 (親要求定義書との矛盾時は本 spec を修正)**: 矛盾検出なし。修正対応不要。
- **Req 13.4 (親要求に無い機能要件の新規導入なし)**: 新規導入なし。Issue として記録すべき事項なし。

task 10.2 の完了条件を満たす。後続 spec の着手判断に対し、本 spec のトレーサビリティは閉じている。
