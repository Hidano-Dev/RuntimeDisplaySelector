# Requirements Document

## Project Description (Input)
RuntimeDisplaySelector パッケージ (`com.hidano.runtime-display-selector` v0.1.0) の UPM パッケージ骨格とコア抽象層を整備する。Unity 6.3 / URP / Windows Standalone を対象とし、以降のすべての spec（display-info-provider, spout-sender-integration, display-assignment, assignment-persistence, entry-point-facade, samples-and-docs）の土台となる。

含める範囲:
- `package.json` の作成 (`name: com.hidano.runtime-display-selector`, `version: 0.1.0`, Unity 6.3 要件, 依存: `com.unity.render-pipelines.universal`, `jp.keijiro.klak.spout` 2.0.6+)
- Runtime / Editor のアセンブリ定義 (`.asmdef`) 分離
- 名前空間 `Hidano.RuntimeDisplaySelector` (および `Hidano.RuntimeDisplaySelector.Editor`) の採用
- コア抽象インターフェースの定義:
  - `IDisplayInfoProvider` (ディスプレイ列挙の抽象)
  - `ISpoutSenderStore` (Spout センダー管理の抽象。将来の NDI 等への切替を見据える)
  - `IDisplayAssigner` (アサイン操作の抽象)
  - `IAssignmentStore` (永続化の抽象)
- 共通データモデル (`DisplayInfo`, `AssignmentRecord`, `SenderNamingPolicy` 等の型)
- CHANGELOG.md と README.md のスケルトン

含めない範囲 (他 spec に委譲):
- 各インターフェースの具体実装
- Prefab / MonoBehaviour Facade の実装
- サンプルシーンの実装

本 spec の目的は「コアロジックはピュア C# で、Spout 送信部や永続化部は抽象インターフェース経由で差し替え可能」という設計方針 (要求定義書 4.2 / 4.4 / 6.3) を構造として確立することにある。

関連する親要求定義書: `Docs/runtime-display-selector-requirements.md` の FR-10 (基盤部分), 4.4 レイヤ構成, 6.3 保守性・拡張性, 6.4 配布形態, 6.5 ライセンス・依存関係。

## Requirements

## Introduction
本 spec は RuntimeDisplaySelector パッケージの最下層に位置する「UPM パッケージ骨格」および「コア抽象層」の整備を目的とする。後続の各 spec (display-info-provider, spout-sender-integration, display-assignment, assignment-persistence, entry-point-facade, samples-and-docs) が依存する共通基盤 — すなわちパッケージメタデータ、アセンブリ境界、名前空間、コア抽象インターフェース群、および共通データモデル — を確立する。本 spec では抽象の骨格のみを定義し、各抽象の具象実装は後続 spec に委譲する。

## Boundary Context
- **In scope**:
  - `package.json` の作成 (パッケージ名、バージョン、Unity 要件、依存関係宣言)
  - Runtime / Editor のアセンブリ定義 (`.asmdef`) 分離
  - 名前空間 `Hidano.RuntimeDisplaySelector` / `Hidano.RuntimeDisplaySelector.Editor` の採用
  - コア抽象インターフェース (`IDisplayInfoProvider`, `ISpoutSenderStore`, `IDisplayAssigner`, `IAssignmentStore`) の定義
  - 共通データモデル (`DisplayInfo`, `AssignmentRecord`, `SenderNamingPolicy` 等) の定義
  - `CHANGELOG.md` / `README.md` のスケルトン整備
- **Out of scope**:
  - 各抽象インターフェースの具象実装 (後続 spec で実装)
  - エントリポイント Prefab および MonoBehaviour Facade (entry-point-facade spec)
  - サンプルシーン / サンプルスクリプト (samples-and-docs spec)
  - Win32 API を用いたディスプレイ情報取得の実装 (display-info-provider spec)
  - KlakSpout 連携の具象実装 (spout-sender-integration spec)
  - JSON 永続化の具象実装 (assignment-persistence spec)
- **Adjacent expectations**:
  - `jp.keijiro.klak.spout` 2.0.6 以上が Keijiro scoped registry 経由で取得可能である
  - 後続 spec は本 spec が定義する抽象インターフェースに対してのみ依存する
  - ユーザー `Packages/manifest.json` の scoped registry 設定は README で案内する

## Open Questions and Decisions (Dig)

| ID | トピック | 決定 | 根拠 | リスク |
| --- | --- | --- | --- | --- |
| D-1 | UPM パッケージのリポジトリ内配置 | Unity プロジェクト内 `Packages/com.hidano.runtime-display-selector/` を package root とする | ローカル開発効率と Unity Editor 統合 (Package Manager の embedded package 扱い) を優先。Git URL 配布時は `?path=` 指定で対応。 | 中: Git URL 配布手順が `?path` 依存となる点を README で明示する必要がある |
| D-2 | AssignmentRecord のシリアライザ | `com.unity.nuget.newtonsoft-json` (Newtonsoft.Json) | JsonUtility 単独では Dictionary / null 区別等の表現力不足。Unity 公式配布パッケージで調達容易。受信側ツールとの JSON 相互運用性も向上。 | 低: 依存が 1 つ増えるが Unity Registry 経由で標準的に取得可能 |
| D-3 | Camera の一次識別子 | シーンルートから '/' 区切りのヒエラルキーパスを一次識別子として pin | Prefab 内外を問わず一意、インスタンス化順にも頑健、衝突時はシーン名併用で回避可能。Inspector 名称による上書き拡張は後続 spec の余地として残す。 | 中: DontDestroyOnLoad / 加算シーン / 動的生成 Camera の扱いは後続 spec で再検証が必要 |
| D-4 | Host Unity プロジェクトの配置 | repo 内サブディレクトリ `RuntimeDisplaySelector/` を Unity プロジェクトルートとし、package 本体は `RuntimeDisplaySelector/Packages/com.hidano.runtime-display-selector/` に置く | repo ルートに `Docs/`, `CLAUDE.md`, `.kiro/` 等のメタ資料を保持したまま、Unity プロジェクトと UPM パッケージを明確に分離できる。Git URL 配布時は `?path=RuntimeDisplaySelector/Packages/com.hidano.runtime-display-selector` 形式。 | 低: パス長が増えるが repo 構造の見通しは良い |
| D-5 | Newtonsoft.Json のバージョン pin | `com.unity.nuget.newtonsoft-json` `>= 3.2.1` を `package.json` の dependencies で明示 | Unity 公式配布の安定版。後続 spec は 3.2.1 系 API を前提に設計可能。 | 低 |
| D-6 | `AssignmentRecord` の Camera フィールド | `CameraPath: string` とし、「シーンルートから '/' 区切りのヒエラルキーパス」を XML doc 契約で明示 | D-3 を型レベルで不可視化しないことで利用側と後続 spec の設計意図が明確になる。fallback は `FallbackName` 等の別フィールド追加で対応余地を残す。 | 低 |
| D-7 | `CameraPath` のエッジケース規則 | 本 spec では `CameraPath: string` の不変文字列としての堅牢性のみ保証。DontDestroyOnLoad / 加算シーン / 重複パスの具体ルールは `display-assignment` spec に委譲 | 基盤 spec の境界を最小に保つ。識別規則の粒度を一箇所 (display-assignment) に集約できる。 | 中: 後続 spec で contract 強化が必要 |
| D-8 | ライセンス (Req 9.6 を pin) | MIT を採用。`LICENSE` ファイルを package root に配置し、`package.json` の `license` フィールドに `MIT` を明記。README のライセンス節も MIT と記載 | 商用利用を許し、KlakSpout (Unlicense) との併用にも問題なし。Unity パッケージとして標準的。 | 低 |
| D-9 | テストアセンブリ構造 | 本 spec では「コア抽象は EditMode テスト可能であること」と「Tests/ 配下を Runtime/Editor と分離すること」の 2 点を方針として規定。具体の `Tests/Runtime/*.asmdef` / `Tests/Editor/*.asmdef` は `spec-design` フェーズで定義 | 要件段階では境界のみ宣言し、実装レイアウトを過度に pin しない。コアのピュア C# 原則 (Req 10) と整合する。 | 低 |

## Requirements

### Requirement 1: UPM パッケージメタデータ (`package.json`)
**Objective:** As a Unity プロジェクトへ本パッケージを導入する開発者, I want UPM 仕様に準拠した正確な `package.json`, so that Unity Package Manager 経由で一意に識別・解決・インストールできる。

#### Acceptance Criteria
1. The Package Foundation shall provide a `package.json` at the package root with `name` set to `com.hidano.runtime-display-selector`.
2. The Package Foundation shall declare `version` as `0.1.0` in `package.json` following Semantic Versioning.
3. The Package Foundation shall declare `unity` as `6000.3` (または Unity 6.3 を示す UPM 準拠の値) in `package.json` to indicate the minimum supported Unity Editor version.
4. The Package Foundation shall declare a `dependencies` entry for `com.unity.render-pipelines.universal` in `package.json`.
5. The Package Foundation shall declare a `dependencies` entry for `jp.keijiro.klak.spout` with a version constraint of `2.0.6` 以上 in `package.json`.
6. The Package Foundation shall declare a `dependencies` entry for `com.unity.nuget.newtonsoft-json` with a version constraint of `3.2.1` 以上 in `package.json` (see D-2, D-5).
7. The Package Foundation shall include human-readable metadata fields (`displayName`, `description`, `author`) in `package.json` for Unity Package Manager UI 表示.
8. If `package.json` から必須フィールド (`name`, `version`, `unity`, `dependencies`) のいずれかが欠落している, then the Package Foundation shall be considered non-conforming and shall be rejected in review.
9. When Unity Package Manager が `package.json` を解決する, the Package Foundation shall expose `name` と `version` のみによってパッケージを一意に識別できる状態とする.

### Requirement 2: Runtime / Editor アセンブリ分離 (`.asmdef`)
**Objective:** As 本パッケージのコアロジックをピュア C# として保ち, I want Runtime と Editor を別アセンブリとして分離した構成, so that Editor 専用コードが Standalone ビルドに混入せず、テスタビリティと保守性が確保される。

#### Acceptance Criteria
1. The Package Foundation shall place a Runtime assembly definition file at `Runtime/Hidano.RuntimeDisplaySelector.asmdef`.
2. The Package Foundation shall place an Editor assembly definition file at `Editor/Hidano.RuntimeDisplaySelector.Editor.asmdef`.
3. The Runtime assembly definition shall omit `includePlatforms` restrictions that would exclude Standalone Windows targets, and shall be compiled for Standalone Windows (x86 / x64).
4. The Editor assembly definition shall restrict `includePlatforms` to `Editor` so that Editor 専用コードは Standalone ビルドに含まれない.
5. The Editor assembly definition shall reference the Runtime assembly definition so that Editor コードは Runtime の公開型を参照できる.
6. The Runtime assembly definition shall not reference the Editor assembly definition so that Runtime は Editor に対して依存を持たない.
7. If Runtime アセンブリ内に `UnityEditor` 名前空間への直接参照が存在する, then the Package Foundation shall be considered non-conforming and shall be rejected in review.

### Requirement 3: 名前空間規約
**Objective:** As 本パッケージの API 利用者, I want 一貫した名前空間規約で公開される型, so that using ディレクティブや static アクセサの記述が予測可能になり、衝突を回避できる。

#### Acceptance Criteria
1. The Package Foundation shall place all Runtime public types under the `Hidano.RuntimeDisplaySelector` namespace (サブ名前空間の使用は許容する).
2. The Package Foundation shall place all Editor public types under the `Hidano.RuntimeDisplaySelector.Editor` namespace (サブ名前空間の使用は許容する).
3. The Package Foundation shall not expose public types under top-level namespaces other than `Hidano.RuntimeDisplaySelector` (and its subnamespaces) from this package.
4. Where 内部専用の実装詳細を格納するサブ名前空間が必要な場合, the Package Foundation shall use a clearly named subnamespace (例: `Hidano.RuntimeDisplaySelector.Internal`) and mark members `internal` where appropriate.

### Requirement 4: ディスプレイ情報抽象 (`IDisplayInfoProvider` / `DisplayInfo`)
**Objective:** As 後続 spec `display-info-provider` の実装者およびテスト作成者, I want ディスプレイ列挙を抽象化するインターフェースと共通データモデル, so that Win32 API 依存の具象実装をモックに差し替え可能になり、EditMode テストで独立検証できる。

#### Acceptance Criteria
1. The Package Foundation shall define an `IDisplayInfoProvider` interface in the Runtime assembly that exposes a read-only enumeration of displays.
2. The `IDisplayInfoProvider` interface shall return display information as a read-only collection type (例: `IReadOnlyList<DisplayInfo>`) so that 呼び出し側が内部コレクションを書き換えられない.
3. The `IDisplayInfoProvider` interface shall expose semantics where 呼び出すたびに最新のディスプレイ構成が返されることを契約として明記する (XML ドキュメントコメントで明示).
4. The Package Foundation shall define a `DisplayInfo` value type in the Runtime assembly that holds 論理ディスプレイ番号 (int, 0 始まり), ディスプレイ名 (string), 幅 (int), 高さ (int).
5. The `DisplayInfo` type shall be immutable so that 列挙結果を呼び出し側が書き換えられない.
6. If `DisplayInfo.Name` に対応する値が OS から取得できない, then the `IDisplayInfoProvider` 契約 shall require 具象実装が代替文字列 (空文字ではなく説明的な値) を設定することを XML ドキュメントコメントで明記する.
7. The Package Foundation shall not include any concrete implementation of `IDisplayInfoProvider` in this spec (具象実装は display-info-provider spec に委譲).

### Requirement 5: Spout センダー管理抽象 (`ISpoutSenderStore`)
**Objective:** As 後続 spec `spout-sender-integration` および将来の代替伝送方式 (NDI 等) の実装者, I want Spout センダー管理を抽象化するインターフェース, so that KlakSpout から内製実装や他方式への切替を破壊的変更なしで行える (要求定義書 6.3)。

#### Acceptance Criteria
1. The Package Foundation shall define an `ISpoutSenderStore` interface in the Runtime assembly that abstracts センダーの生成・差し替え・解放を.
2. The `ISpoutSenderStore` interface shall expose 論理ディスプレイ番号 (int) をキーとしてセンダー状態を識別する API 契約を持つ.
3. The `ISpoutSenderStore` interface shall expose operations capable of supporting both Camera 入力と RenderTexture 入力 (FR-15 参照) — 具象シグネチャの確定は本 spec のレビュー時に行う.
4. The `ISpoutSenderStore` interface shall expose a センダー解放 (close/release) 操作 so that 再アサイン時に従前のセンダーを確実に閉じられる.
5. The `ISpoutSenderStore` interface shall not leak KlakSpout 固有型 (例: `Klak.Spout.SpoutSender`) through its public surface so that 代替伝送方式への差し替え時に利用側コードが変更不要となる.
6. The Package Foundation shall not include any concrete implementation of `ISpoutSenderStore` in this spec (具象実装は spout-sender-integration spec に委譲).

### Requirement 6: アサイン操作抽象 (`IDisplayAssigner`)
**Objective:** As 後続 spec `display-assignment` の実装者, I want Camera / RenderTexture を論理ディスプレイ番号にアサインする操作を抽象化するインターフェース, so that コアロジックをピュア C# に保ちつつ、Facade や永続化層からの呼び出しを統一できる。

#### Acceptance Criteria
1. The Package Foundation shall define an `IDisplayAssigner` interface in the Runtime assembly that exposes operations to assign a `Camera` to a 論理ディスプレイ番号.
2. The `IDisplayAssigner` interface shall expose operations to assign a `RenderTexture` to a 論理ディスプレイ番号.
3. The `IDisplayAssigner` interface shall expose an operation to optionally specify a ViewportRect (`UnityEngine.Rect`) at assignment time so that 未指定時は既存の `Camera.rect` を変更しない契約が可能となる.
4. The `IDisplayAssigner` interface shall expose an operation to release / unassign an existing assignment by 論理ディスプレイ番号.
5. The `IDisplayAssigner` interface shall expose a query API that returns 現在のアサイン状態を読み取り専用コレクションとして提供する.
6. If 無効な 論理ディスプレイ番号 が指定された場合の振る舞い, the `IDisplayAssigner` interface 契約 shall require 具象実装が例外または明示的なエラー通知を行うことを XML ドキュメントコメントで明記する (FR-02 参照).
7. The Package Foundation shall not include any concrete implementation of `IDisplayAssigner` in this spec (具象実装は display-assignment spec に委譲).

### Requirement 7: アサイン永続化抽象 (`IAssignmentStore` / `AssignmentRecord`)
**Objective:** As 後続 spec `assignment-persistence` の実装者, I want アサイン情報の保存・復元を抽象化するインターフェースと共通レコード型, so that JSON 以外のフォーマットや保存先 (StreamingAssets / persistentDataPath) への切替が破壊的変更なしで可能となる (FR-07 / FR-08 / FR-09)。

#### Acceptance Criteria
1. The Package Foundation shall define an `IAssignmentStore` interface in the Runtime assembly that exposes 保存 (save) と 復元 (load) の操作を持つ.
2. The `IAssignmentStore` interface shall expose 保存先パスをオプションとして指定可能な API 契約を持つ (FR-09 参照).
3. The Package Foundation shall define an `AssignmentRecord` value type in the Runtime assembly that holds `CameraPath` (string — シーンルートからの '/' 区切りのヒエラルキーパス。XML doc でその意味を明記する。see D-3, D-6), 論理ディスプレイ番号 (int), ViewportRect (x / y / width / height の 4 つの float), センダー名カスタマイズ情報 (optional).
4. The `AssignmentRecord` type shall be serialization-friendly for Newtonsoft.Json (Unity 配布パッケージ `com.unity.nuget.newtonsoft-json`) so that 具象 `IAssignmentStore` 実装が直接シリアライズ/デシリアライズできる (see D-2).
5. If `IAssignmentStore.Load` 時に対象ファイルが存在しない または JSON パースに失敗する, then the `IAssignmentStore` 契約 shall require 具象実装が例外を投げずにログ出力のみ行い、既定状態 (アサインなし) を返すことを XML ドキュメントコメントで明記する (FR-08 参照).
6. If `IAssignmentStore.Save` で書き込みに失敗した場合, then the `IAssignmentStore` 契約 shall require 具象実装が明示的なエラーログを出力することを XML ドキュメントコメントで明記する (FR-09 参照).
7. The Package Foundation shall not include any concrete implementation of `IAssignmentStore` in this spec (具象実装は assignment-persistence spec に委譲).

### Requirement 8: Spout センダー命名ポリシー (`SenderNamingPolicy`)
**Objective:** As Spout センダー名衝突を回避したい運用者, I want 命名規約を表現する共通データ型, so that プリフィックスおよびテンプレートを Inspector / API から上書きできる基盤が整う (FR-04)。

#### Acceptance Criteria
1. The Package Foundation shall define a `SenderNamingPolicy` type in the Runtime assembly that encapsulates センダー名プリフィックスおよびテンプレートの表現を持つ.
2. The `SenderNamingPolicy` type shall expose 既定値としてプリフィックス `RuntimeDisplaySelector_Display_` 相当のテンプレートを提供する (具体文字列は設計フェーズで最終確定).
3. The `SenderNamingPolicy` type shall expose an operation that 論理ディスプレイ番号 (int) からセンダー名 (string) を生成する.
4. The `SenderNamingPolicy` type shall allow プリフィックスおよびテンプレートの上書き so that 複数 Unity アプリケーション同時起動時の衝突回避に対応できる (FR-04 参照).
5. The `SenderNamingPolicy` type shall be immutable, or expose override としての新インスタンス生成パターンを提供する so that 並行する複数アサインに対して安全に共有できる.

### Requirement 9: README / CHANGELOG スケルトン
**Objective:** As 本パッケージの利用者および貢献者, I want 最小限の README と CHANGELOG, so that UPM 取得直後にパッケージの目的・導入手順・変更履歴の起点が確認できる。

#### Acceptance Criteria
1. The Package Foundation shall provide a `README.md` at the package root that describes パッケージ目的、対応 Unity バージョン、対応プラットフォームの概要を含む.
2. The `README.md` shall include a placeholder section (または記述) for Keijiro scoped registry (`https://registry.npmjs.com`, scope `jp.keijiro`) の追加手順 (FR-14 / 6.5 参照).
3. The `README.md` shall include placeholder sections for OBS Studio および TouchDesigner 受信セットアップ手順 (詳細記述は samples-and-docs spec に委譲しても可).
4. The Package Foundation shall provide a `CHANGELOG.md` at the package root that follows `Keep a Changelog` 形式 (または同等の構造化) を採用する.
5. The `CHANGELOG.md` shall include an initial entry for version `0.1.0` that describes 本 spec で整備されたパッケージ骨格とコア抽象層を.
6. The Package Foundation shall adopt the MIT License (see D-8) and shall provide a `LICENSE` file at the package root containing the MIT License text with the appropriate copyright holder.
7. The Package Foundation shall declare `license` as `MIT` in `package.json`.
8. The `README.md` shall document the package license as MIT (see D-8).

### Requirement 10: コアロジックのピュア C# 原則
**Objective:** As コアロジックを EditMode テストで単独検証したい開発者, I want Runtime の中核がピュア C# (MonoBehaviour 非依存) で構成される基盤, so that テスタビリティと将来の拡張性が構造として確立される (要求定義書 4.2 / 4.4 / 6.3)。

#### Acceptance Criteria
1. The Package Foundation shall define 本 spec が導入するすべてのコア抽象インターフェース (`IDisplayInfoProvider`, `ISpoutSenderStore`, `IDisplayAssigner`, `IAssignmentStore`) および共通データモデル (`DisplayInfo`, `AssignmentRecord`, `SenderNamingPolicy`) as pure C# types そして MonoBehaviour を継承しない形で提供する.
2. The Package Foundation shall not reference `UnityEngine.MonoBehaviour`, `UnityEngine.ScriptableObject`, or Unity ライフサイクル型 in the public surface of これらのコア抽象 except where Unity 値型 (`UnityEngine.Rect`, `UnityEngine.RenderTexture`, `UnityEngine.Camera` など) をパラメータ型として受け取るために必要な場合に限る.
3. The Package Foundation shall place all コア抽象の型 under the Runtime assembly (`Runtime/` 配下) so that Editor 専用依存を持たない.
4. If コア抽象のいずれかが MonoBehaviour または Editor 専用型に依存する形で定義されている, then the Package Foundation shall be considered non-conforming and shall be rejected in review.

### Requirement 11: パッケージのバージョン整合性と配布形態
**Objective:** As UPM 経由で本パッケージを導入する開発者, I want 配布形態に関する規約が一貫して守られること, so that インストール時に予期しないファイル構成やバージョン齟齬が発生しない (要求定義書 6.4)。

#### Acceptance Criteria
1. The Package Foundation shall organize package contents using UPM 標準レイアウト (`package.json`, `README.md`, `CHANGELOG.md`, `LICENSE`, `Runtime/`, `Editor/`) at the package root.
2. The Package Foundation shall locate the package root at `RuntimeDisplaySelector/Packages/com.hidano.runtime-display-selector/` within this repository (see D-1, D-4) and shall treat repo-level directories (`Docs/`, `.kiro/`, `CLAUDE.md`) as out-of-package assets.
3. The Package Foundation shall ensure that `package.json` の `version` フィールドと `CHANGELOG.md` の最新エントリに記載されるバージョン番号が一致する.
4. The Package Foundation shall not include unrelated top-level directories (例: `Assets/`, `Library/`, `Temp/`) within the package root.
5. Where 本 spec のスコープに含まれないファイル (具象実装・Prefab・サンプル) が本 spec 完了時点で存在する場合, the Package Foundation shall consider those files out of scope and shall not rely on them for conformance of this spec.

### Requirement 12: テストアセンブリ分離方針
**Objective:** As コア抽象が EditMode で単独検証されることを保証したい開発者, I want テストコードが Runtime / Editor アセンブリと明確に分離される方針, so that pure C# 原則 (Req 10) が自動化テストでも裏付けられる (see D-9)。

#### Acceptance Criteria
1. The Package Foundation shall declare that 将来的なテストコードは package root 直下の `Tests/` ディレクトリに配置され、`Tests/Runtime/` (EditMode / PlayMode テスト) および `Tests/Editor/` (Editor 専用テスト) のサブディレクトリに分離する方針 とする.
2. The Package Foundation shall require that コア抽象インターフェース (`IDisplayInfoProvider`, `ISpoutSenderStore`, `IDisplayAssigner`, `IAssignmentStore`) が EditMode テストでモック実装を注入して検証可能な設計 (Unity ライフサイクル非依存) であることを XML doc コメントおよび Req 10 との整合で担保する.
3. The Package Foundation shall leave 具体の `Tests/Runtime/*.asmdef` / `Tests/Editor/*.asmdef` 定義 to the design phase (`spec-design`). テストコードそのものも本 spec の成果物には含めない.
4. Where `Tests/` 配下が本 spec 完了時点で空である場合, the Package Foundation shall consider this a non-defect (方針のみの宣言で十分とする).

## Dig Summary

- **Rounds completed**: 3
- **Questions asked**: 9 (3 per round)
- **Decisions made**: 9 (D-1 〜 D-9)

### Key Discoveries
1. **Repo レイアウト** (D-1, D-4): パッケージ本体を `RuntimeDisplaySelector/Packages/com.hidano.runtime-display-selector/` に固定することで、repo ルートにメタ資料 (`Docs/`, `.kiro/`) を保持しつつ UPM パッケージとして配布可能な構造を確立。Git URL 配布時は `?path=` で抽出する運用になる。
2. **Newtonsoft.Json を基盤依存に採用** (D-2, D-5): AssignmentRecord の表現力要求と受信側ツールとの JSON 互換性を両立するため、`com.unity.nuget.newtonsoft-json >= 3.2.1` を必須依存として `package.json` に追加。Req 1 / Req 7 が更新された。
3. **Camera 識別子をヒエラルキーパスに型レベルで pin** (D-3, D-6, D-7): `AssignmentRecord.CameraPath: string` とし、XML doc で「シーンルートからの '/' 区切りパス」と明示。ただしエッジケース (DontDestroyOnLoad / 加算シーン / 重複) の具体規則は `display-assignment` spec に委譲し、本 spec は string レベルの堅牢性のみ保証する。

### Decisions Table

| ID | Topic | Decision | Rationale | Risk |
| --- | --- | --- | --- | --- |
| D-1 | Repo 内 package 配置 | Unity プロジェクト内 `Packages/` 配下 | ローカル開発・Package Manager 統合の効率を優先 | 中 |
| D-2 | Serializer 選定 | Newtonsoft.Json | Dictionary / null 区別 / 受信側 JSON 互換性 | 低 |
| D-3 | Camera 識別 | ヒエラルキーパスを一次識別子に pin | Prefab 内外で一意・衝突回避可能 | 中 |
| D-4 | Host Unity プロジェクト位置 | repo 内 `RuntimeDisplaySelector/` サブディレクトリ | repo 構造の明瞭化 | 低 |
| D-5 | Newtonsoft 版数 | `>= 3.2.1` を pin | Unity 公式配布の安定版 | 低 |
| D-6 | Camera フィールド型 | `CameraPath: string` + XML doc | 意図の明示、拡張余地確保 | 低 |
| D-7 | Path エッジケース | 本 spec では string 堅牢性のみ、詳細は後続 spec | 基盤 spec の境界最小化 | 中 |
| D-8 | ライセンス | MIT pin, `LICENSE` ファイル追加 | Unity 標準・商用可・KlakSpout 併用可 | 低 |
| D-9 | テスト asm 構造 | `Tests/` 分離方針のみ規定、実体は design で | 境界宣言と実装の分離 | 低 |

### Remaining Risks (flagged for design phase)
- **R-A**: `ISpoutSenderStore` の具象シグネチャ (Req 5.3) は本 spec で未確定。Camera 入力と RenderTexture 入力を単一 / 分離どちらのメソッドに実装するかは `spec-design` で決定する。
- **R-B**: `CameraPath` のエッジケース規則 (D-7 に伴う) は `display-assignment` spec で契約強化が必要。DontDestroyOnLoad プレフィックス、重複時のインデックス付与規則、加算シーンでのシーン名併用ポリシー等。
- **R-C**: Unity 6.3 の `package.json` `unity` フィールド値 (`6000.3` 相当) は Unity 公式ドキュメントの最終確認を `spec-design` で行う。Req 1.3 は柔軟表現を許容。
- **R-D**: Git URL 配布時の `?path=` 指定書式は、後続 `samples-and-docs` spec の README 手順に落とし込む。
