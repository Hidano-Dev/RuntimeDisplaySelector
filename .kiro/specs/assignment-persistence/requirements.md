# Requirements Document

## Project Description (Input)
RuntimeDisplaySelector パッケージのアサイン情報永続化機能を実装する。`package-foundation` spec で定義された `IAssignmentStore` インターフェースおよび `AssignmentRecord` 型に対する具象実装を提供し、JSON 形式で保存 / 復元する。

含める範囲:
- `IAssignmentStore` の具象実装 (例: `JsonAssignmentStore`)
- Newtonsoft.Json (`com.unity.nuget.newtonsoft-json >= 3.2.1`, package-foundation D-5) を用いた AssignmentRecord のシリアライズ / デシリアライズ
- 保存先パスの規約 (既定: `Application.streamingAssetsPath` 配下。ファイル名既定: `runtime-display-selector.json`)
- 保存先パスのオプション上書き (FR-09: `persistentDataPath` 等への切替)
- Load 失敗時の非例外フォールバック (ファイル不存在 / JSON パース失敗 → ログ出力のみ、既定状態で継続)
- Save 失敗時のエラーログ出力
- 自動復元モード / 手動復元モードの振り分け (FR-08、実行主体は entry-point-facade spec が担うが、Store 側には両モード対応の API を提供)
- 復元時の論理ディスプレイ番号有効性検証、無効アサインの扱い (スキップ / 警告)
- 復元時の Camera の `CameraPath` 解決 (display-assignment spec D-7 規則 + Scene GameObject 探索)
- Camera 対象のみサポート (v0.1.0 方針。RenderTexture は対象外、親要求定義書 FR-07 ノート)
- ピュア C# 原則の維持

含めない範囲:
- アサイン操作そのもの (`display-assignment` spec の責務。本 spec は `IDisplayAssigner` 経由で復元時に呼び出すのみ)
- Prefab / MonoBehaviour Facade の実装 (`entry-point-facade` spec の責務)
- RenderTexture のアサイン情報保存 (v0.1.0 では Camera のみ対象。親要求定義書 FR-07 で Camera のみに絞る方針と整合)
- JSON スキーマバージョニング / マイグレーション機構 (将来要件)

関連する親要求定義書: `Docs/runtime-display-selector-requirements.md` の FR-07 (アサイン情報の保存), FR-08 (アサイン情報の復元), FR-09 (StreamingAssets の読み書きに関する注意点), 6.3 保守性・拡張性。
依存する spec: `package-foundation` (`IAssignmentStore` / `AssignmentRecord` 抽象), `display-assignment` (復元時のアサイン API 呼び出し), `display-info-provider` (復元時の論理番号有効性検証)。

## Introduction
本 spec は RuntimeDisplaySelector パッケージにおける「アサイン情報の永続化機能」の具象実装を整備することを目的とする。`package-foundation` spec (Req 7) が定義した抽象 `IAssignmentStore` インターフェースおよび共通データ型 `AssignmentRecord` に対する最初の具象実装を提供し、Newtonsoft.Json (`com.unity.nuget.newtonsoft-json`, package-foundation D-2 / D-5) を用いて JSON ファイルへの保存と復元を行う。親要求定義書 `Docs/runtime-display-selector-requirements.md` の FR-07 (アサイン情報の保存)、FR-08 (アサイン情報の復元)、FR-09 (StreamingAssets の読み書きに関する注意点) を一次要件とし、4.4 レイヤ構成図の「コアロジック層」(ピュア C#、MonoBehaviour 非依存) に位置付ける。復元時は `display-assignment` spec の Req 9 で pin された CameraPath 規則を用いて Scene 内の `Camera` を逆引きし、`IDisplayAssigner` 抽象経由でアサインを再適用する。Prefab / MonoBehaviour Facade (`entry-point-facade`) およびアサイン API 本体 (`display-assignment`) は明確に out of scope とする。v0.1.0 では Camera を対象とし、RenderTexture の永続化は扱わない (親要求定義書 FR-07 ノート、8 節)。

本ドキュメントにおけるシステム主語は "Assignment Persistence Store" と表記する。これは本 spec が整備する `IAssignmentStore` 具象実装 (仮称 `JsonAssignmentStore`、正式名は設計フェーズで確定) および関連する値型・XML ドキュメントコメントを含む成果物全体を指す。EARS の構文要素 (`When` / `If` / `While` / `Where` / `The [system] shall`) は英語を維持し、可変部分 (イベント・条件・応答) のみ日本語化する (`.kiro/settings/rules/ears-format.md` 準拠)。

## Boundary Context

- **In scope**:
  - `IAssignmentStore` の具象実装 (本 spec では仮称 `JsonAssignmentStore`、正式名は設計フェーズで確定) の提供
  - Newtonsoft.Json (`com.unity.nuget.newtonsoft-json >= 3.2.1`) を用いた `AssignmentRecord` コレクションの JSON シリアライズ / デシリアライズ
  - 既定保存先パス (`Application.streamingAssetsPath` 配下) および既定ファイル名 (`runtime-display-selector.json`) の提供
  - 保存先パスのオプション上書き (FR-09: `persistentDataPath` 等への切替)
  - Save 失敗時のエラーログ出力 (例外は呼び出し元に伝播させない非例外フォールバック方針)
  - Load 失敗時の非例外フォールバック (ファイル不存在 / JSON パース失敗 → ログ出力のみ + 既定状態継続)
  - 自動復元モード / 手動復元モードに対応するための Store 側 API (復元実行自体は可能だが、起動タイミング制御は呼び出し側 = `entry-point-facade` 側の責務)
  - 復元時の論理ディスプレイ番号有効性検証 (無効な `AssignmentRecord` はスキップし警告ログを出力)
  - 復元時の Camera 解決 (`display-assignment` spec Req 9 の CameraPath 規則に従い、ロード済み Scene 群から該当 Camera を逆引きする)
  - 復元時の CameraPath 未解決 (該当 Camera が見つからない) 時のスキップと警告ログ
  - Camera 対象のみサポート (`AssignmentRecord` の `CameraPath` フィールドが空でないレコードのみ復元。RenderTexture に相当するアサインは v0.1.0 では保存・復元とも対象外)
  - Runtime アセンブリ配置 (`package-foundation` Req 2 / Req 10 準拠)
  - 名前空間 `Hidano.RuntimeDisplaySelector` 配下への配置 (`package-foundation` Req 3 準拠)
  - コンストラクタ注入による依存 (`IDisplayAssigner`, `IDisplayInfoProvider`) 受け入れ (ピュア C# 原則、テスタビリティ確保)
  - ピュア C# 原則の維持 (MonoBehaviour / ScriptableObject 非依存)
- **Out of scope**:
  - アサイン操作そのもの (`IDisplayAssigner` 具象の提供は `display-assignment` spec の責務。本 spec は抽象経由で呼び出すのみ)
  - Prefab / MonoBehaviour Facade / エントリポイント UI (`entry-point-facade` spec の責務)
  - 自動復元タイミング (シーンロード後 / Awake 直後 など) そのものの発火 (`entry-point-facade` spec の責務。本 spec は Load API を提供するのみ)
  - RenderTexture のアサイン情報保存・復元 (v0.1.0 スコープ外。親要求定義書 FR-07 ノート)
  - JSON スキーマバージョニング / マイグレーション機構 (将来要件、本 spec では単一スキーマのみサポート)
  - ディスプレイ列挙 / Win32 API 呼び出しの具象 (`display-info-provider` spec の責務。本 spec は `IDisplayInfoProvider` 抽象経由のみ)
  - Spout センダーのライフサイクル管理 (`spout-sender-integration` spec の責務)
  - CameraPath エッジケース規則そのものの定義 (`display-assignment` spec Req 9 の責務。本 spec は規則を適用して逆引きするのみ)
  - 永続化ファイルの暗号化 / 改ざん検出 (将来要件)
  - 非同期 API (`async`/`await`) の提供 (v0.1.0 では同期 API のみ)
- **Adjacent expectations**:
  - `package-foundation` spec が `IAssignmentStore` / `AssignmentRecord` の抽象と共通データモデルを Runtime アセンブリに提供している (Req 7)
  - `package-foundation` spec が Newtonsoft.Json (`com.unity.nuget.newtonsoft-json >= 3.2.1`) を `package.json` の dependencies に宣言している (Req 1.6, D-2, D-5)
  - `display-assignment` spec の `IDisplayAssigner` 具象が実行時に注入され、復元時のアサイン API 呼び出しに利用される (Req 2 / Req 3 / Req 4)
  - `display-assignment` spec が `CameraPath` 生成規則 (DontDestroyOnLoad プレフィックス / 加算シーン名プレフィックス / 兄弟インデックス) を Req 9 で pin し、本 spec はその規則を逆引き (文字列 → Camera 参照) に適用する
  - `display-info-provider` spec の `IDisplayInfoProvider` 具象が実行時に注入され、論理番号有効性検証 (Req 5) に利用される
  - `entry-point-facade` spec が Store の Save / Load / 自動復元フラグの起動タイミング制御を担う (本 spec は API を提供するのみ)
  - `AssignmentRecord` の `CameraPath` フィールドは `package-foundation` D-3 / D-6 で定義された「シーンルートから `/` 区切りのヒエラルキーパス」文字列であり、本 spec は D-7 で後続委譲された具体規則 (display-assignment Req 9) に従って解釈する

## Open Questions and Decisions (Dig)

以下は上流 spec (`package-foundation`, `display-assignment`, `display-info-provider`) および親要求定義書 (FR-07 / FR-08 / FR-09) から自然に導出できる決定を先行して pin し、ユーザーによる検証のみで dig フェーズを短縮するための初期決定表である。各決定はユーザー承認時に修正・追加可能。

| ID | トピック | 決定 | 根拠 | リスク |
| --- | --- | --- | --- | --- |
| D-1 | 具象クラス名 | 仮称 `JsonAssignmentStore` (正式名は設計フェーズで確定)。`IAssignmentStore` インターフェース (package-foundation Req 7) を実装し、Runtime アセンブリ (`Runtime/` 配下) の `Hidano.RuntimeDisplaySelector` 名前空間 (またはサブ名前空間) に配置 | package-foundation Req 2 / Req 3 / Req 10 との整合。命名は「JSON バックエンドの Assignment Store」であることを示唆 | 低 |
| D-2 | シリアライザ | Newtonsoft.Json (`com.unity.nuget.newtonsoft-json`, version `>= 3.2.1`) を採用 (package-foundation D-2 / D-5 の下流適用) | package-foundation が `package.json` dependencies に宣言済みで入手容易、Dictionary / nullable / null 区別の表現力と受信側ツール JSON 互換性を両立 | 低 |
| D-3 | 既定保存先パス | `Application.streamingAssetsPath` 配下、ファイル名 `runtime-display-selector.json` (FR-07) | 親要求定義書 FR-07 明示。Standalone ビルドおよび Editor Play Mode の双方で読み取り可能な Unity 標準配置 | 中: `StreamingAssets` の書き込み可否はインストール先に依存する (親要求定義書 FR-09)。書き込み失敗時は Req 4 のエラーログで補償 |
| D-4 | 保存先パスの上書き API | Save / Load の各 API で 保存先ファイルの絶対パス (`string`) をオプション引数として受け取る。`null` または未指定の場合は D-3 の既定値を用いる | FR-09 明示。利用者が `Application.persistentDataPath` や任意ディレクトリを指定可能となる。API 形を保存先のみ上書き可能とし、ファイル名込みの絶対パスで単純化 | 低 |
| D-5 | Save 失敗時の挙動 | `UnityEngine.Debug.LogError` でエラーログ (例外種別、メッセージ、対象パスを含む) を出力し、Save API からは呼び出し元に例外を伝播させない (`bool` 戻り値または void + 内部ログのみで結果通知)。例外種別の漏洩を避け、利用側のクラッシュを防ぐ | 親要求定義書 FR-09 「書き込み失敗時に明示的なエラーログを出力」と整合。Unity 現場運用では例外による停止より継続を優先 | 低 |
| D-6 | Save 戻り値形 | `bool` を返す (`true`: 成功 / `false`: 失敗。失敗詳細はログ参照)。例外はスローしない (ただし引数検証失敗による `ArgumentNullException` は fail-fast として許容) | 利用側が最小限の成功判定を行えるようにしつつ、FR-09 の非例外方針を満たす | 低 |
| D-7 | Load 失敗時の挙動 | ファイル不存在 / JSON パース失敗 / I/O 例外のいずれも呼び出し元に例外を伝播させず、`Debug.LogWarning` (ファイル不存在の想定ケース) または `Debug.LogError` (JSON パース失敗などの想定外ケース) を出力し、空の `IReadOnlyList<AssignmentRecord>` (= 「既定状態: アサインなし」) を返す | 親要求定義書 FR-08 「ファイル不存在 / JSON パース失敗は例外を投げずにログ出力のみ、既定状態で継続」と整合 | 低 |
| D-8 | JSON ルート構造 | 単一のルートオブジェクトに `Version: int`, `Records: AssignmentRecord[]` の 2 フィールドを持つ構造。`Version` は将来のマイグレーションのための予約フィールド (v0.1.0 は `1` 固定)。`Records` は `AssignmentRecord` の配列 | 将来の JSON スキーマ変更に備えつつ v0.1.0 では単一スキーマのみサポート (Out of scope)。受信側ツールや手編集にも耐える素直な構造 | 低 |
| D-9 | 復元時の Camera 逆引き方針 | `CameraPath` 文字列を `display-assignment` spec Req 9 の規則 (基本パス → DontDestroyOnLoad プレフィックス → シーン名プレフィックス → 兄弟インデックス) で解釈し、現在ロードされている全シーン (加算シーン含む) および DontDestroyOnLoad シーンから該当する Camera コンポーネントを検索する。見つからなければそのレコードはスキップし警告ログを出力 | display-assignment spec Req 9 の規則を本 spec では「生成 (実行時 Camera → CameraPath)」ではなく「逆引き (CameraPath → 実行時 Camera)」として適用する。Req 9 の決定的順序性 (9.5) が逆引きでも再現可能 | 中: 動的生成された兄弟 Camera の増減で兄弟インデックス (display-assignment Req 9.4) が揺れた場合、保存値と実行時 CameraPath が乖離しスキップが発生する可能性がある (display-assignment Req 9.7 の注意事項と整合) |
| D-10 | 復元時の論理番号検証 | 復元対象の各 `AssignmentRecord` に対して、`IDisplayInfoProvider` の列挙結果 (`IReadOnlyList<DisplayInfo>`) に `LogicalIndex` が含まれるかを検証。含まれない場合は当該レコードをスキップし `Debug.LogWarning` を出力する (`display-assignment` spec D-1 / Req 5 と整合する「呼び出し時点での有効性検証」) | display-info-provider Req 5 (ホットプラグ追従) と display-assignment Req 5 の有効性検証契約を復元時にも適用。保存時の構成と異なる環境で安全に復元を継続できる | 低 |
| D-11 | 復元失敗レコードの扱い | 1 件以上のレコード復元に失敗しても (CameraPath 未解決 / 無効論理番号 / アサイン API 例外)、他の有効レコードの復元は継続する。失敗レコード数を復元 API の結果として返す | 現場運用で「1 台のディスプレイが外れていても残りのアサインは復元したい」要件に対応 | 低 |
| D-12 | 復元 API の戻り値形 | `RestoreResult` (仮称) 値型を返す。内容は `AppliedCount: int` (成功適用数), `SkippedCount: int` (スキップ数), `LoadedFromDefaultState: bool` (ファイル不存在等で既定状態となったか) を最小構成で提供 | 利用側 (entry-point-facade Inspector 表示など) が復元結果を可視化できる。戻り値の膨張を避けるため最小構成 | 低 |
| D-13 | 自動復元モード対応の API 面 | Store 自身は「自動復元」と「手動復元」の区別を内部に持たず、`Restore` (または `Load` + 適用) API を 1 本提供する。モード切替の責務 (起動時に呼ぶか、手動呼び出しを待つか) は `entry-point-facade` spec 側の設定フラグとして実装される | 責務境界の明確化。Store は「復元を実行できる」ことのみ保証し、「いつ復元するか」は Facade の設定 | 低 |
| D-14 | `AssignmentRecord.CameraPath` 空 / null の扱い | 保存時: `CameraPath` が空文字列または null のレコードは 保存から除外し、1 回だけ `Debug.LogWarning` で「RenderTexture アサインは v0.1.0 では永続化されない」旨を通知する (ユーザー確認)。復元時: 空 / null は不正レコードとみなしスキップ + 警告ログ | 親要求定義書 FR-07 ノート「初版では Camera のみ対象とする方針を推奨」と整合。警告ログによりユーザーが制約を把握できる教育価値。 | 低 |
| D-15 | JSON ファイル書き込みのアトミック性 | 書き込みは「一時ファイルへ書き出し → `File.Replace` / 原子的リネームで既存ファイルと置換」のパターンで行う。クラッシュや電源断で既存ファイルが破損しないようにする | 親要求定義書 FR-09 運用前提 (ライブ現場での安全な保存) と整合。実装詳細ではあるが、要件として「Save 中の中断で既存ファイルが破損しない」ことを user-observable に規定する | 中: OS / ファイルシステム依存の原子的リネーム保証が必要。Windows NTFS では実用的に機能するが、StreamingAssets 配下のパーミッション次第で失敗する可能性があり、その場合は D-5 のエラーログで補償 |
| D-16 | 文字コード / 改行 / インデント | UTF-8 (BOM なし)、改行は LF、インデントは 2 スペース (Newtonsoft.Json `Formatting.Indented`) | 受信側ツール・手編集・Git diff の可読性を優先。BOM を付けないことで外部ツールとの互換性を確保 | 低 |
| D-17 | 依存注入 | `JsonAssignmentStore` は `IDisplayAssigner` (復元時のアサイン再適用用) と `IDisplayInfoProvider` (復元時の論理番号検証用) をコンストラクタ注入で受け取る。null はすべて `ArgumentNullException` で fail-fast (display-assignment D-3 と整合) | ピュア C# 原則 (package-foundation Req 10) とテスタビリティ確保。モック注入による EditMode テストが可能 | 低 |

## Requirements

### Requirement 1: `IAssignmentStore` 具象実装の提供
**Objective:** As `IAssignmentStore` 抽象経由でアサイン情報を保存・復元したい開発者, I want `package-foundation` Req 7 で定義された抽象に対する具象実装, so that JSON バックエンドでの永続化を Facade や運用スクリプトから統一シグネチャで呼び出せる (FR-07 / FR-08)。

**Traceability:** 親要求定義書 FR-07 / FR-08 / 4.4 (コアロジック層) / package-foundation Req 2 / Req 3 / Req 7 / Req 10 / display-assignment Req 1 / Req 11 / display-info-provider Req 10。

#### Acceptance Criteria
1. The Assignment Persistence Store shall provide a 具象クラス (仮称 `JsonAssignmentStore`、正式名は設計フェーズで確定) that implements the `IAssignmentStore` interface defined in the `package-foundation` spec (see D-1).
2. The Assignment Persistence Store shall place the 具象クラスのソースコードを Runtime アセンブリ (`Runtime/` 配下) に配置する so that Editor 専用依存を持たない (`package-foundation` Req 2 / Req 10 準拠).
3. The Assignment Persistence Store shall place the 具象クラスを `Hidano.RuntimeDisplaySelector` 名前空間 (またはそのサブ名前空間) 配下に配置する (`package-foundation` Req 3 準拠).
4. The Assignment Persistence Store shall accept an `IDisplayAssigner` インスタンス および `IDisplayInfoProvider` インスタンス as constructor 注入パラメータ so that 復元時のアサイン API 呼び出しと論理番号有効性検証をコンパイル時の具象依存なしに行える (see D-17).
5. If the `IDisplayAssigner` argument passed to the constructor is `null`, then the Assignment Persistence Store shall throw `ArgumentNullException` (see D-17).
6. If the `IDisplayInfoProvider` argument passed to the constructor is `null`, then the Assignment Persistence Store shall throw `ArgumentNullException` (see D-17).
7. The Assignment Persistence Store shall implement all public operations そのシグネチャにおいて `package-foundation` Req 7 が定義する `IAssignmentStore` 契約を網羅し、抽象側に逆流するパブリック追加メンバを持ち込まない (具象固有の追加 API が必要な場合は具象クラスの追加メンバとして定義する).

### Requirement 2: JSON シリアライズ / デシリアライズ (Newtonsoft.Json)
**Objective:** As 保存ファイルを手編集したり受信側ツールと連携したい運用者, I want 可読性の高い JSON フォーマットで `AssignmentRecord` を保存・復元できること, so that 現場での手動調整・デバッグ・構成管理が容易になる (`package-foundation` D-2 / D-5)。

**Traceability:** 親要求定義書 FR-07 / FR-08 / 6.5 (依存関係の明示) / package-foundation Req 1.6 / Req 7.4 / D-2 / D-5 / D-6 / 本 spec D-2 / D-8 / D-16。

#### Acceptance Criteria
1. The Assignment Persistence Store shall use Newtonsoft.Json (`com.unity.nuget.newtonsoft-json`, version `>= 3.2.1`) as the serialization backend for `AssignmentRecord` コレクションの JSON 変換 (see D-2, `package-foundation` D-2 / D-5).
2. The Assignment Persistence Store shall serialize アサイン状態を 単一のルート JSON オブジェクトとして出力し、当該オブジェクトは `Version` (int) および `Records` (`AssignmentRecord` の配列) の 2 フィールドを含む (see D-8).
3. The Assignment Persistence Store shall set `Version` to the value `1` in v0.1.0 出力の JSON so that 将来のスキーマ変更に備えた予約フィールドが明示される (see D-8).
4. The Assignment Persistence Store shall serialize 各 `AssignmentRecord` のフィールド (`CameraPath`, 論理ディスプレイ番号, ViewportRect の x/y/width/height, センダー名カスタマイズ情報) を そのまま JSON フィールドとして書き出し、`package-foundation` Req 7.3 / Req 7.4 の型定義を逸脱しない.
5. The Assignment Persistence Store shall write the JSON file as UTF-8 without BOM, with LF line endings, and with 2-space indentation (Newtonsoft.Json `Formatting.Indented`) so that 外部ツールおよび Git diff で可読である (see D-16).
6. When Load 時に読み込まれた JSON が `Version` フィールドを含まない、または `Version` が v0.1.0 でサポートされる値 (`1`) と異なる場合, the Assignment Persistence Store shall log a warning indicating the unsupported version and shall skip loading (既定状態 = アサインなし を返す、Req 5 参照).
7. If Load 時に JSON パースに失敗する (不正な JSON 構造、型不整合、`Newtonsoft.Json.JsonException` 等), then the Assignment Persistence Store shall not propagate the exception to the caller and shall apply Req 5 のフォールバック (既定状態を返し、エラーログを出力する) (see D-7).

### Requirement 3: 保存先パスの規約とオプション上書き (FR-07 / FR-09)
**Objective:** As StreamingAssets のパーミッション制約を回避して任意のパスに保存したい運用者, I want 既定保存先パスと任意パス上書きの両方をサポートする API, so that 親要求定義書 FR-09 の「persistentDataPath 等への切替」を実行環境に応じて選択できる。

**Traceability:** 親要求定義書 FR-07 / FR-09 / 7 節 (StreamingAssets 書き込み可否の運用上の注意) / package-foundation Req 7.2 / 本 spec D-3 / D-4。

#### Acceptance Criteria
1. The Assignment Persistence Store shall use `Application.streamingAssetsPath` 配下の `runtime-display-selector.json` を既定の保存・読み込み対象ファイルパスとする (see D-3, FR-07).
2. The Assignment Persistence Store shall expose Save API および Load API が optional なファイルパス引数 (`string`、絶対パスを期待) を受け取り、`null` または未指定の場合は Req 3.1 の既定パスを使用する (see D-4, FR-09).
3. When Save API または Load API が 非 null のファイルパス引数を伴って呼び出される, the Assignment Persistence Store shall use 当該パスを対象ファイルとして読み書きする (see D-4, FR-09).
4. The Assignment Persistence Store shall not impose 追加のディレクトリ制限 (例: StreamingAssets 以外を拒否する等) on the optional path override (利用者が `Application.persistentDataPath` や任意の絶対パスを自由に指定できる).
5. If 保存先ファイルのディレクトリが存在しない, then the Assignment Persistence Store shall attempt to create the directory before writing the JSON file (Save 成功を可能な限り達成する).
6. The Assignment Persistence Store shall document (XML ドキュメントコメントで) that 既定保存先の `StreamingAssets` 配下はインストール先によって書き込み不可となる場合がある旨、および `persistentDataPath` 等への切替を推奨するケースの注意事項を明記する (FR-09 / 親要求定義書 7 節と整合).

### Requirement 4: Save 失敗時のエラーハンドリング (FR-09)
**Objective:** As 書き込み失敗で起きた異常を運用ログから特定したい現場運用者, I want Save 失敗時に呼び出し元をクラッシュさせない非例外フォールバックと明示的なエラーログ, so that 親要求定義書 FR-09 の「書き込み失敗時に明示的なエラーログを出力」がライブ現場で確実に機能する。

**Traceability:** 親要求定義書 FR-07 / FR-09 / 6.3 (保守性) / package-foundation Req 7.6 / 本 spec D-5 / D-6 / D-15。

#### Acceptance Criteria
1. When Save API がアサイン状態の書き込みを要求される, the Assignment Persistence Store shall attempt to シリアライズおよびファイル書き込みを行う.
2. If ファイル書き込み中に `IOException`, `UnauthorizedAccessException`, `System.Security.SecurityException`, または その他の非 `ArgumentNullException` 系例外 が発生する, then the Assignment Persistence Store shall catch the exception and emit `UnityEngine.Debug.LogError` 1 件 including (a) 失敗の種別 (例外型名), (b) 例外メッセージ, (c) 対象ファイルパス (see D-5, FR-09).
3. If Save 実行中に例外が発生する, then the Assignment Persistence Store shall not propagate the exception to the caller (例外を catch してログ出力のみ行う、see D-5).
4. The Assignment Persistence Store shall return a `bool` result from the Save API that indicates 成否 (`true`: 書き込み成功 / `false`: 失敗。詳細はログ参照) so that 呼び出し側が最小限の成功判定を行える (see D-6).
5. If Save API の引数検証で `null` が検出される (例: 呼び出し側が 保存対象のアサイン状態スナップショットを `null` で渡す等), then the Assignment Persistence Store shall throw `ArgumentNullException` as a fail-fast プログラミングエラー通知 and shall not emit エラーログ (契約違反は Req 4.2 のランタイム失敗とは区別する).
6. While Save 中の書き込みが中断されても (OS クラッシュ / 電源断等を含む), the Assignment Persistence Store shall ensure that 既存の有効な JSON ファイルが途中書きの状態で破損しない (一時ファイルへ書き出し後、原子的リネームで置換する; see D-15).
7. The Assignment Persistence Store shall use `UnityEngine.Debug.LogError` (または同等の Unity ログ出力 API) for Save 失敗時のエラーログ出力 so that Editor / Standalone 双方で一貫したログ基盤に記録される.

### Requirement 5: Load 失敗時の非例外フォールバック (FR-08)
**Objective:** As アサイン JSON が存在しない初回起動や壊れた JSON での誤停止を避けたい現場運用者, I want Load 失敗時に既定状態 (アサインなし) で起動を継続する非例外フォールバック, so that 親要求定義書 FR-08 の「ファイル不存在 / JSON パース失敗は例外を投げずにログ出力のみ、既定状態で継続」が確実に機能する。

**Traceability:** 親要求定義書 FR-08 / 6.3 (保守性) / package-foundation Req 7.5 / 本 spec D-7。

#### Acceptance Criteria
1. When Load API が対象ファイルを読み込もうとして 当該ファイルが存在しない, the Assignment Persistence Store shall emit `UnityEngine.Debug.LogWarning` 1 件 (想定されうる初回起動ケースとして警告レベル) indicating ファイル不存在と対象パス, and shall return an 空の `IReadOnlyList<AssignmentRecord>` (= 既定状態: アサインなし) (see D-7, FR-08).
2. If Load 中に JSON パースが失敗する (不正 JSON 構造 / `JsonException` / 型不整合), then the Assignment Persistence Store shall emit `UnityEngine.Debug.LogError` 1 件 including (a) 失敗の種別, (b) 例外メッセージ, (c) 対象ファイルパス, and shall return an 空の `IReadOnlyList<AssignmentRecord>` (see D-7, FR-08).
3. If Load 中に `IOException`, `UnauthorizedAccessException`, `System.Security.SecurityException`, または その他の非 `ArgumentNullException` 系例外 が発生する, then the Assignment Persistence Store shall emit `UnityEngine.Debug.LogError` 1 件 and shall return an 空の `IReadOnlyList<AssignmentRecord>` (例外を呼び出し元に伝播させない、see D-7).
4. The Assignment Persistence Store shall not propagate any non-`ArgumentNullException` exception from the Load API to its caller (Load API は 引数検証以外の例外で呼び出し元をクラッシュさせない、FR-08 との整合).
5. If Load API の引数検証で `null` が検出される (契約違反), then the Assignment Persistence Store shall throw `ArgumentNullException` as a fail-fast プログラミングエラー通知 (契約違反は Req 5.1 〜 5.3 のランタイム失敗とは区別する).
6. When Load が成功し有効な `AssignmentRecord` コレクションを取得する, the Assignment Persistence Store shall return the ロード結果を `IReadOnlyList<AssignmentRecord>` (呼び出し側が内部コレクションを書き換えられない型) として返す (`package-foundation` Req 7 の read-only 契約と整合).
7. The Assignment Persistence Store shall document (XML ドキュメントコメントで) the 失敗時の戻り値仕様 (常に 空コレクションを返す、`null` は返さない) so that 呼び出し側が null ハンドリングを不要にできる.

### Requirement 6: 自動復元 / 手動復元のモード切替に対応する API 面 (FR-08)
**Objective:** As 自動復元フラグを Inspector から切り替えたいパッケージ利用者, I want Store 側に自動/手動の両モードに対応できる API, so that 起動タイミング制御は `entry-point-facade` が担いつつ、Store は復元の実行責務のみを持つという責務分離が成立する (FR-08, `entry-point-facade` spec)。

**Traceability:** 親要求定義書 FR-08 / FR-10 (エントリポイント Prefab) / 4.4 (レイヤ分担) / package-foundation Req 7.1 / display-assignment Req 2 / Req 3 / Req 6 / 本 spec D-11 / D-12 / D-13。

#### Acceptance Criteria
1. The Assignment Persistence Store shall expose a `Restore` API (または 同等の復元 API) that (a) Load 結果を取得し、(b) 有効なレコードを `IDisplayAssigner` 経由で現行 Scene に再適用する処理を 1 回の呼び出しで完結する.
2. The Assignment Persistence Store shall not own or query 自動復元フラグの状態 (フラグの所有と評価は `entry-point-facade` spec の責務、see D-13).
3. The Assignment Persistence Store shall expose a separate Load-only API that returns `IReadOnlyList<AssignmentRecord>` without invoking `IDisplayAssigner` so that 呼び出し側が Load と Apply を別々のタイミングで実行できる (Load 結果をプレビュー表示してから適用する等のユースケースに対応).
4. When `Restore` API が呼び出される, the Assignment Persistence Store shall internally sequence the steps as (1) Load → (2) Camera 逆引き + 論理番号検証 (Requirement 7 / Requirement 8) → (3) 有効レコードごとに `IDisplayAssigner` のアサイン API を呼び出す.
5. The Assignment Persistence Store shall return a `RestoreResult` 値型 (仮称) from the Restore API containing (a) `AppliedCount: int` (成功適用数), (b) `SkippedCount: int` (スキップ数), (c) `LoadedFromDefaultState: bool` (Load がファイル不存在等で既定状態となったか) so that 呼び出し側が結果を可視化できる (see D-12).
6. While 復元中に 1 件以上のレコードが失敗 (CameraPath 未解決 / 無効論理番号 / 下位層例外) しても, the Assignment Persistence Store shall continue 残りの有効レコードの復元処理 (フェイルファストせず他のアサインを最大限復元する、see D-11).
7. The Assignment Persistence Store shall document (XML ドキュメントコメントで) that 自動復元 / 手動復元 のモード切替は Store 側ではなく `entry-point-facade` spec が設計する起動フラグで制御される旨を明記する (責務境界の明示).

### Requirement 7: 復元時の Camera 逆引き (`display-assignment` spec Req 9 規則の適用)
**Objective:** As 保存時と復元時の Scene 構成が部分的に異なる環境でも安定してアサインを再現したい利用者, I want `CameraPath` 文字列から現行 Scene の Camera を逆引きする機構, so that `display-assignment` spec Req 9 で pin された CameraPath 規則 (DontDestroyOnLoad プレフィックス / 加算シーン名プレフィックス / 兄弟インデックス) を保存値と実行時状態の双方向で整合させられる (`display-assignment` spec D-7 / Req 9)。

**Traceability:** 親要求定義書 FR-07 (安定識別) / FR-08 / package-foundation Req 7.3 / D-3 / D-6 / D-7 (委譲元) / display-assignment Req 9 / D-7 (CameraPath 規則定義) / 本 spec D-9。

#### Acceptance Criteria
1. When Restore API が Load 結果の各 `AssignmentRecord` を処理する, the Assignment Persistence Store shall resolve 対応する `UnityEngine.Camera` 参照を 当該レコードの `CameraPath` 文字列に基づいて現在ロードされている全 Scene (加算シーン含む) および DontDestroyOnLoad シーンから探索する (see D-9).
2. The Assignment Persistence Store shall interpret `CameraPath` の構造 を `display-assignment` spec Req 9 で pin された規則 — 基本パス (シーンルートから `/` 区切り) → DontDestroyOnLoad プレフィックス `[DontDestroyOnLoad]/` → シーン名プレフィックス `{sceneName}::` → 兄弟インデックス `name[idx]` — に従って解釈し、逆引きの対象 Scene / GameObject を決定論的に決定する.
3. Where `CameraPath` が プレフィックス `[DontDestroyOnLoad]/` を持つ, the Assignment Persistence Store shall restrict 逆引きの探索対象を Unity の `DontDestroyOnLoad` シーン (名前が `DontDestroyOnLoad` 相当のシーン) に限定する.
4. Where `CameraPath` が プレフィックス `{sceneName}::` を持つ, the Assignment Persistence Store shall restrict 逆引きの探索対象を `{sceneName}` に一致する名前でロード済みのシーンに限定する.
5. Where `CameraPath` の 任意レベルが 兄弟インデックス記法 `name[idx]` を含む, the Assignment Persistence Store shall select 当該親 Transform の下の同名兄弟のうち 兄弟内 0 始まりのインデックス `idx` に該当するものを選択する (`display-assignment` spec Req 9.4 と整合).
6. If `CameraPath` に対応する `Camera` コンポーネントが現行 Scene 群から見つからない, then the Assignment Persistence Store shall skip 当該レコードの復元 and shall emit `UnityEngine.Debug.LogWarning` 1 件 including 失敗した `CameraPath` 文字列 (see D-9 のリスク注意、`display-assignment` spec Req 9.7 の動的生成時乖離と整合).
7. The Assignment Persistence Store shall not modify 現行 Scene の GameObject ヒエラルキー や Camera コンポーネント構成 during 逆引き探索 (探索は読み取り専用、副作用なし).
8. The Assignment Persistence Store shall count 各レコードのスキップを `RestoreResult.SkippedCount` (Requirement 6.5) に加算し、復元完了時に呼び出し側へ通知する.

### Requirement 8: 復元時の論理ディスプレイ番号有効性検証
**Objective:** As 保存時と復元時のディスプレイ構成が異なる (ホットプラグ / 切断) 環境でも破綻せずに可能な限り復元したい運用者, I want 復元対象レコードの論理番号を現時点の `IDisplayInfoProvider` 列挙結果に照らして検証する機構, so that 無効な番号のレコードは安全にスキップされ、有効なレコードのみがアサインされる (`display-info-provider` spec Req 5, `display-assignment` spec Req 5)。

**Traceability:** 親要求定義書 FR-01 / FR-02 / FR-08 / package-foundation Req 4 / Req 7 / display-info-provider Req 1 / Req 2 / Req 5 / display-assignment Req 5 / D-1 / 本 spec D-10 / D-11。

#### Acceptance Criteria
1. When Restore API が 各 `AssignmentRecord` の復元を判定する, the Assignment Persistence Store shall query `IDisplayInfoProvider` の列挙 API を呼び出して 現時点の有効論理ディスプレイ番号集合を取得する (see D-10, `display-info-provider` Req 5).
2. The Assignment Persistence Store shall treat 論理番号 `n` を有効とみなす iff `IDisplayInfoProvider` が返す `IReadOnlyList<DisplayInfo>` 内に `LogicalIndex == n` を持つ `DisplayInfo` が存在する (`display-assignment` spec Req 5 の検証ルールを復元時にも適用、see D-10).
3. If 対象レコードの 論理ディスプレイ番号が 現時点の有効集合に含まれない, then the Assignment Persistence Store shall skip 当該レコードの復元 and shall emit `UnityEngine.Debug.LogWarning` 1 件 including (a) 当該 `CameraPath`, (b) 該当する無効論理番号, (c) 検証時点での有効論理番号範囲.
4. The Assignment Persistence Store shall query `IDisplayInfoProvider` at Restore 実行のタイミング (キャッシュしない) so that 保存時と異なるディスプレイ構成でも 現在の OS 認識状態に基づいた判定が行われる (`display-info-provider` spec Req 5.2 / `display-assignment` spec D-1 と整合).
5. If `IDisplayInfoProvider` の列挙が 想定外の例外を伝播する, then the Assignment Persistence Store shall not catch the exception silently and shall let it propagate to the caller (下位層例外を隠蔽しない、`display-assignment` spec Req 10.6 の下位層例外方針と整合).
6. The Assignment Persistence Store shall count 論理番号無効によるスキップを `RestoreResult.SkippedCount` (Requirement 6.5) に加算する.
7. The Assignment Persistence Store shall not attempt to 論理番号を「最も近い有効番号」に補正する or 自動再割り当てを行う (復元は 明示的に保存された対応関係のみを再現する、推測による上書きは行わない).

### Requirement 9: Camera 対象のみサポート (v0.1.0 スコープ)
**Objective:** As v0.1.0 の提供範囲 (親要求定義書 8 節、FR-07 ノート) を逸脱しない最小実装で合意したい Reviewer, I want RenderTexture アサインの保存・復元を本 spec で扱わないことを明示, so that 将来の拡張余地を残しつつ v0.1.0 の責務境界が明確になる。

**Traceability:** 親要求定義書 FR-07 ノート / 8 節 (初版 0.1.0 提供範囲) / display-assignment Req 3 / Req 8 / package-foundation Req 7.3 / 本 spec D-14。

#### Acceptance Criteria
1. The Assignment Persistence Store shall support 保存・復元の対象を `Camera` アサインのみとし、RenderTexture アサインは v0.1.0 では保存・復元の対象に含めない (親要求定義書 FR-07 ノート、8 節).
2. When Save API が `IDisplayAssigner` から取得したクエリ結果 (`package-foundation` Req 7 / `display-assignment` Req 8) を シリアライズする, the Assignment Persistence Store shall exclude レコードのうち `CameraPath` が 空文字列 または `null` であるもの (= RenderTexture アサイン相当) を from the JSON output; さらに除外したレコードが 1 件以上ある場合は `Debug.LogWarning` 1 回で 「RenderTexture アサインは v0.1.0 では永続化されない」旨を通知する (see D-14).
3. When Load 結果に `CameraPath` が 空文字列または `null` のレコードが含まれる, the Assignment Persistence Store shall skip 当該レコードの復元 and shall emit `UnityEngine.Debug.LogWarning` 1 件 indicating 「CameraPath 空のレコードは v0.1.0 では復元対象外」であること (see D-14).
4. The Assignment Persistence Store shall document (XML ドキュメントコメントで) that RenderTexture アサインの保存・復元は v0.1.0 では out of scope であり、将来のマイナーバージョンで対応される予定である旨を明記する.
5. The Assignment Persistence Store shall not crash or throw 予期しない例外を when Load 結果に 未知のフィールドが含まれるレコードが混在する (Newtonsoft.Json の既定挙動として未知フィールドは無視、JSON パース成功時の堅牢性を確保).

### Requirement 10: ピュア C# 原則の維持 (`package-foundation` Req 10)
**Objective:** As 本 spec の具象実装を EditMode テストで単独検証したい開発者, I want `JsonAssignmentStore` (仮称) が MonoBehaviour / ScriptableObject / Unity ライフサイクル非依存のピュア C# クラスとして提供されること, so that `package-foundation` Req 10 の設計原則が本 spec の具象でも遵守される。

**Traceability:** 親要求定義書 4.2 / 4.4 (コアロジック層) / 6.3 (保守性・拡張性) / package-foundation Req 2 / Req 10 / Req 12 (テストアセンブリ分離方針) / display-info-provider Req 8 / display-assignment Req 11。

#### Acceptance Criteria
1. The Assignment Persistence Store shall define the 具象クラスを pure C# class として実装する (`UnityEngine.MonoBehaviour` / `UnityEngine.ScriptableObject` を継承しない).
2. The Assignment Persistence Store shall not require Unity ライフサイクルイベント (`Awake` / `Start` / `Update` / `OnDestroy` 等) の発火を 具象の動作条件にしない.
3. The Assignment Persistence Store shall allow 具象クラスを `new` 演算子で直接インスタンス化可能とする (コンストラクタ引数として `IDisplayAssigner` / `IDisplayInfoProvider` を受け取る; Requirement 1.4).
4. The Assignment Persistence Store shall not reference `UnityEditor` 名前空間型 anywhere in the 具象クラスのソースコード (`package-foundation` Req 2.7 と整合).
5. The Assignment Persistence Store shall allow EditMode テストが `IDisplayAssigner` および `IDisplayInfoProvider` のモック実装を コンストラクタ経由で注入して動作検証できる (Unity ライフサイクル非依存).
6. The Assignment Persistence Store shall accept, for EditMode テスト用途で, 任意のファイルパス (テスト用一時ファイルを含む) を Save API / Load API の引数として受け取れる (Requirement 3.2 / 3.3 と整合) so that Scene / Camera 逆引きを伴わないシリアライズ・デシリアライズの単体検証が容易となる.
7. If 具象クラスが MonoBehaviour または Editor 専用型に依存する形で定義されている, then the Assignment Persistence Store shall be considered non-conforming and shall be rejected in review (`package-foundation` Req 10.4 と整合).

### Requirement 11: スコープ境界の遵守
**Objective:** As 他 spec (`display-assignment`, `entry-point-facade`, `display-info-provider`, `package-foundation`) と責務が重複しないことを期待するレビュアー, I want 本 spec がアサイン操作本体 / Facade / Win32 列挙 / 抽象定義 の領域に踏み込まないこと, so that 各 spec の責務境界が明確に保たれ、二重実装や二重仕様化を防げる。

**Traceability:** 親要求定義書 4.4 (レイヤ分担) / package-foundation Req 7 / Req 10 / display-assignment Req 1 / Req 12 (境界宣言) / display-info-provider Req 1 / Req 10 / entry-point-facade (将来 spec)。

#### Acceptance Criteria
1. The Assignment Persistence Store shall not implement `IDisplayAssigner` 具象 / Camera アサイン本体ロジック (アサイン API は `display-assignment` spec の責務、本 spec は抽象経由でのみ呼び出す).
2. The Assignment Persistence Store shall not implement MonoBehaviour Facade / エントリポイント Prefab / Inspector UI / `static` アクセサ (Facade は `entry-point-facade` spec の責務).
3. The Assignment Persistence Store shall not implement 起動タイミング制御 (自動復元をシーンロード後に発火する等の Unity ライフサイクル統合) — 当該制御は `entry-point-facade` spec の責務であり、本 spec は Restore / Load の同期 API を提供するのみ.
4. The Assignment Persistence Store shall not implement Win32 API を用いたディスプレイ列挙の具象 (Win32 列挙は `display-info-provider` spec の責務であり、本 spec は `IDisplayInfoProvider` 抽象経由でのみ依存する).
5. The Assignment Persistence Store shall not redefine `IAssignmentStore` or `AssignmentRecord` 型 (抽象定義は `package-foundation` spec Req 7 の責務であり、本 spec はそれらを実装・利用する).
6. The Assignment Persistence Store shall not implement CameraPath 生成規則 (DontDestroyOnLoad / 加算シーン / 兄弟インデックスの決定) — 当該規則の定義は `display-assignment` spec Req 9 の責務であり、本 spec は規則を逆引き (CameraPath → Camera) 適用するのみ.
7. The Assignment Persistence Store shall not implement JSON スキーマバージョニングおよびマイグレーション (将来要件、本 spec では `Version: 1` の単一スキーマのみをサポートし、非一致バージョンは Req 2.6 に従いロードしない).
8. Where 本 spec の実装が 他 spec の責務範囲に踏み込む必要が判明した場合, the Assignment Persistence Store shall 該当 spec との境界を再整理し、本 spec の範囲を狭めるか、関連 spec の範囲を明示的に拡張する提案を行う.

## Dependencies and References

- **Parent requirements document**: `Docs/runtime-display-selector-requirements.md`
  - FR-07 (アサイン情報の保存) を本 spec の一次要件とする (Requirements 2 / 3 / 4 / 9)
  - FR-08 (アサイン情報の復元) を本 spec の一次要件とする (Requirements 5 / 6 / 7 / 8)
  - FR-09 (StreamingAssets の読み書きに関する注意点) を本 spec の一次要件とする (Requirements 3 / 4)
  - 4.4 レイヤ構成図の「コアロジック層」(ピュア C#) に位置付ける (Requirement 10)
  - 6.3 保守性・拡張性 (`IAssignmentStore` 抽象経由での差し替え可能性) を本 spec 設計の原則とする
  - 8 節 (初版 0.1.0 提供範囲) の「JSON 保存 (Camera 対象)」と整合する (Requirement 9)
- **Upstream specs**:
  - `package-foundation`: Req 2 (アセンブリ境界), Req 3 (名前空間), Req 7 (`IAssignmentStore` / `AssignmentRecord` 抽象), Req 10 (ピュア C# 原則), D-2 / D-5 (Newtonsoft.Json 依存), D-3 / D-6 (CameraPath 型と意味), D-7 (エッジケース規則の display-assignment への委譲)
  - `display-assignment`: Req 2 / Req 3 / Req 4 (アサイン API 本体を復元時に呼び出す), Req 5 (論理番号有効性検証の契約), Req 8 (`AssignmentRecord` をクエリ戻り値型として再利用), Req 9 (CameraPath 規則の具体化: DontDestroyOnLoad / 加算シーン / 兄弟インデックス), D-1 / D-7
  - `display-info-provider`: Req 2 (論理番号付与ルール), Req 5 (ホットプラグ追従 / 呼び出し毎の再列挙) を復元時の有効性検証 (Requirement 8) で利用する
- **Downstream specs** (本 spec の完了を前提とする後続 spec):
  - `entry-point-facade`: 本 spec の Save / Load / Restore API を Facade MonoBehaviour 内部で呼び出し、Inspector 設定の自動復元フラグと JSON 保存先パス指定に束ねる
  - `samples-and-docs`: 本 spec の Save / Load / Restore 利用ハンドラおよび README 上の FAQ (StreamingAssets 書き込み不可時の `persistentDataPath` 切替手順、手編集 JSON の CameraPath 書式) を提供する

### Traceability Matrix (本 spec Requirement ↔ 親要求定義書 / 関連 spec)

| 本 spec Req | 主な親要求 FR-ID / 節 | Upstream 依存 | Downstream 利用者 |
| --- | --- | --- | --- |
| Req 1 | FR-07 / FR-08 / 4.4 | package-foundation Req 2 / Req 3 / Req 7 / Req 10 | entry-point-facade (Facade 経由呼び出し) |
| Req 2 | FR-07 / FR-08 / 6.5 (依存関係) | package-foundation Req 1.6 / Req 7.4 / D-2 / D-5 | samples-and-docs (手編集 JSON の仕様参照) |
| Req 3 | FR-07 / FR-09 / 7 節 | package-foundation Req 7.2 | entry-point-facade (Inspector パス指定) / samples-and-docs (FAQ) |
| Req 4 | FR-07 / FR-09 | package-foundation Req 7.6 | entry-point-facade (Save 成否の UI 通知) |
| Req 5 | FR-08 | package-foundation Req 7.5 | entry-point-facade (Load 結果の UI 通知) |
| Req 6 | FR-08 / FR-10 | display-assignment Req 2 / Req 3 / Req 6 | entry-point-facade (自動復元フラグと起動連携) |
| Req 7 | FR-07 / FR-08 | display-assignment Req 9 / D-7 / package-foundation Req 7.3 | assignment の再現性 (samples-and-docs README 手編集ガイド) |
| Req 8 | FR-01 / FR-02 / FR-08 | display-info-provider Req 1 / Req 2 / Req 5 / display-assignment Req 5 / D-1 | entry-point-facade (復元結果サマリ) |
| Req 9 | FR-07 ノート / 8 節 | display-assignment Req 3 / Req 8 | 将来の RenderTexture 永続化要件 (v0.2.x+) |
| Req 10 | 4.2 / 4.4 / 6.3 | package-foundation Req 10 / Req 12 | テストコード (EditMode 独立検証) |
| Req 11 | 4.4 (レイヤ分担) | package-foundation Req 7 / display-assignment Req 1 / Req 12 / display-info-provider Req 10 | すべての関連 spec のレビュー観点 |

## Dig Summary

- **Rounds completed**: 2 (初期生成 + ユーザー検証ラウンド)
- **Decisions pre-pinned and confirmed**: 17 (D-1 〜 D-17)。D-6 / D-15 はユーザー追認、D-14 はユーザー指示で「警告ログ付き除外」へ調整。その他は上流 spec 由来として承認。

### Key Discoveries (上流継承)
1. **Newtonsoft.Json の採用は確定済み** (`package-foundation` D-2 / D-5, Req 1.6): `package.json` で既に依存宣言されているため本 spec では追加検討不要。版数 `>= 3.2.1` を前提とした API を用いて実装する。
2. **CameraPath 規則は `display-assignment` Req 9 で pin 済み** (`package-foundation` D-7 から委譲): 本 spec は規則を「逆引き (CameraPath → 実行時 Camera)」として適用するだけでよく、規則そのものは定義しない。DontDestroyOnLoad プレフィックス / 加算シーン名 / 兄弟インデックスの 3 点を逆引きロジックに反映する。
3. **論理番号有効性検証の契約も上流 pin 済み** (`display-info-provider` Req 5, `display-assignment` Req 5 / D-1): 「呼び出し時点での再列挙」「ホットプラグ追従」の方針を復元時にもそのまま適用。Restore 実行時に `IDisplayInfoProvider` を毎回呼ぶ。

### Remaining Risks (flagged for design phase)
- **R-A**: `StreamingAssets` 配下の書き込み可否はインストール先に強く依存する (FR-09)。本 spec は Req 4 のエラーログで補償しているが、README (`samples-and-docs` spec) 側で FAQ として「書き込みができない場合は `persistentDataPath` に切り替える」手順を明記する必要がある。
- **R-B**: `File.Replace` / 原子的リネームの挙動 (Requirement 4.6 / D-15) は Windows NTFS では信頼できるが、ネットワークドライブや一部の StreamingAssets 展開方式 (例: Android APK 内)、特殊な FS ではアトミック性が保証されない場合がある。設計フェーズで Windows Standalone 以外のプラットフォームに対する挙動を pin する必要がある (本 spec は Windows 限定スコープに依存しているため影響は限定的)。
- **R-C**: 兄弟 Camera が動的に増減する環境では、保存時と復元時で兄弟インデックス (display-assignment Req 9.4) が乖離し、逆引き (Requirement 7) に失敗する可能性がある。Requirement 7.6 でスキップ + 警告ログとしているが、運用者が手編集で `CameraPath` を修正するケースのドキュメント (README の FAQ として) を `samples-and-docs` spec 側で整備する必要がある。
- **R-D**: `RestoreResult` 値型 (仮称、Requirement 6.5 / D-12) の最終シグネチャ (プロパティ名、失敗理由の詳細列挙を含めるか等) は設計フェーズで pin する。本 spec は `AppliedCount` / `SkippedCount` / `LoadedFromDefaultState` の最小構成のみ要件化している。
- **R-E**: 非同期 API (`async`/`await`) は本 spec スコープ外としているが、ファイル I/O の UI スレッドブロッキングを避けたい将来要件として記録する。現在の同期 API が v0.1.0 運用上で問題となる場合、マイナーバージョンで非同期版 API を追加する余地を残す。
