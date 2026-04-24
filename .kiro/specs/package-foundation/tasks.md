# 実装計画: package-foundation

本 spec は「UPM パッケージ骨格 + コア抽象層」の整備であり、ほぼすべての成果物が「型定義 + メタデータ + ドキュメント」である。従って TDD は「(Red) 期待される契約を表す EditMode テストを先に用意する → (Green) 型・シグネチャ・XML doc を追加してテストを通す → (Refactor) 命名・不変条件・XML doc を整える」というループで適用する。テストが意味を持たないもの (`.asmdef` / `package.json` / README 等の静的成果物) は、代わりに「検証観点」をチェックリスト化して観測可能な完了条件とする。

すべてのタスクの成果物は `RuntimeDisplaySelector/Packages/com.hidano.runtime-display-selector/` 配下に配置する (Req 11.2 / D-1 / D-4)。

---

- [ ] 1. 基盤: Unity プロジェクトとパッケージディレクトリの骨組み準備
- [ ] 1.1 Unity ホストプロジェクトとパッケージルートのディレクトリ雛形を作成する
  - リポジトリ内に Unity プロジェクト用サブディレクトリを用意し、その配下に UPM パッケージルートを `Packages/com.hidano.runtime-display-selector/` として確保する (D-1 / D-4)。
  - パッケージルート直下に `Runtime/`, `Editor/`, `Runtime/Abstractions/`, `Runtime/Models/` の空ディレクトリのみを作成し、`.gitkeep` 相当の扱いでコミット可能な状態にする。
  - 観測可能な完了条件: `RuntimeDisplaySelector/Packages/com.hidano.runtime-display-selector/Runtime/` と `.../Editor/` が Git 管理下で存在し、Unity Editor がパッケージとして認識 (Package Manager で "Custom" 扱いで表示) できる。
  - `Assets/`, `Library/`, `Temp/`, `ProjectSettings/` をパッケージルート配下に混入させないことを確認する (Req 11.4)。
  - _Requirements: 11.1, 11.2, 11.4, 11.5_

- [ ] 2. 基盤: UPM パッケージメタデータ (`package.json`) 整備
- [x] 2.1 `package.json` の必須フィールドと依存宣言を最終形で書き下ろす
  - (Red) パッケージ識別・依存解決の期待値をレビューチェックリスト化する: `name = com.hidano.runtime-display-selector`, `version = 0.1.0`, `unity = "6000.3"`, `displayName` / `description` / `author` / `license = "MIT"` / `keywords` の存在、および `dependencies` に `com.unity.render-pipelines.universal`, `jp.keijiro.klak.spout` (>=2.0.6), `com.unity.nuget.newtonsoft-json` (>=3.2.1) が揃っていること。
  - (Green) design.md "State Schema" のスニペットをそのまま `package.json` に反映し、Unity Package Manager がエラーなく解決できる状態を作る。
  - (Refactor) `keywords` の並びと `author.url` などの任意フィールドを整える。
  - 観測可能な完了条件: Unity Editor が `com.hidano.runtime-display-selector @ 0.1.0` を解決済みとしてインポートでき、Package Manager UI で `displayName` / `description` が表示される。
  - `package.json` の `version` と `CHANGELOG.md` のトップエントリが常に一致するポリシーをタスク 9.1 の前提として pin する。
  - _Requirements: 1.1, 1.2, 1.3, 1.4, 1.5, 1.6, 1.7, 1.8, 1.9, 1.10, 11.1, 11.3, 11.6, 13.1_

- [ ] 3. 基盤: Runtime / Editor アセンブリ境界の確立
- [x] 3.1 Runtime アセンブリ定義を配置し Standalone ビルド対象として確定する
  - (Red) レビューチェックリストとして「Runtime asmdef 配下の `UnityEditor` 参照はコンパイルエラーとなる」ことを期待値として記述する。
  - (Green) design.md の Runtime asmdef 用 JSON (`name: Hidano.RuntimeDisplaySelector`, `rootNamespace`, `references` に URP / KlakSpout / Newtonsoft.Json、`includePlatforms = []`, `excludePlatforms = []`, `autoReferenced = true`) をそのまま `Runtime/Hidano.RuntimeDisplaySelector.asmdef` に書き出す。
  - (Refactor) `.asmdef.meta` の GUID が Unity 生成値として保持されていることを確認 (Req 2.8)。
  - 観測可能な完了条件: Unity Editor が `Hidano.RuntimeDisplaySelector.dll` をビルドし、Windows Standalone プラットフォームで除外されない (Package Manager → Inspector の Platforms で全プラットフォームがオン)。
  - _Requirements: 2.1, 2.3, 2.6, 2.7, 2.8, 10.3_

- [ ] 3.2 Editor アセンブリ定義を配置し Editor 専用境界を確立する
  - (Red) レビューチェックリストで「Editor asmdef は `includePlatforms = ["Editor"]` に固定され、Runtime asmdef を参照する」ことを期待値とする。
  - (Green) design.md の Editor asmdef 用 JSON をそのまま `Editor/Hidano.RuntimeDisplaySelector.Editor.asmdef` に書き出す。本 spec ではコード本体は配置せず、asmdef ファイルのみを先行して用意する。
  - (Refactor) Runtime asmdef の `references` に Editor asmdef が含まれないことを再確認し一方向依存を保証する (Req 2.6)。
  - 観測可能な完了条件: Unity Editor が `Hidano.RuntimeDisplaySelector.Editor.dll` を Editor プラットフォームのみで生成し、Standalone ビルド出力にこの DLL が含まれない。
  - _Requirements: 2.2, 2.4, 2.5, 2.8, 10.3_

- [ ] 4. 基盤: テスト用 EditMode アセンブリ雛形の準備
- [ ] 4.1 コア抽象契約を検証するための EditMode テストアセンブリ雛形を用意する
  - (Red) 後続のコア抽象 / 値オブジェクトタスク (5〜8) が参照するテストの置き場所として `Tests/Runtime/Hidano.RuntimeDisplaySelector.Tests.asmdef` を作成する。`references` に `Hidano.RuntimeDisplaySelector` と `UnityEngine.TestRunner` / `UnityEditor.TestRunner` を設定し、`optionalUnityReferences = ["TestAssemblies"]` 相当で EditMode テストが認識される構成にする。
  - (Green) 空のマーカーテストクラスを 1 つ配置し、Unity Test Runner (EditMode) が "0 件以上のテストを検出" する状態を確認する。
  - 観測可能な完了条件: Unity Test Runner (EditMode) のウィンドウに `Hidano.RuntimeDisplaySelector.Tests` アセンブリが検出され、ダミーテストが成功で実行完了する。
  - 本 asmdef は Runtime asmdef への片方向依存のみを持ち、Editor asmdef を参照しない (Req 12.5)。
  - Req 12.3 は「具体の Tests/*.asmdef 定義は design に委ねる」と規定しているが、本 spec の design.md "Testing Strategy" 節で配置方針が確定したため、後続タスク群 (5〜8) の TDD を成立させるためにここで最小限の EditMode テストハーネスを整える。
  - _Requirements: 12.1, 12.2, 12.3, 12.4, 12.5_

- [ ] 5. コア: 値オブジェクト `DisplayInfo` を定義する
- [ ] 5.1 (P) `DisplayInfo` の不変性・プロパティ契約を TDD で固める
  - (Red) EditMode テストを追加し、`new DisplayInfo(index:0, name:"Primary", width:1920, height:1080)` が各プロパティを期待値で返すこと、および `name` に `null` を渡しても `Name` が空文字に正規化されることを assert する。
  - (Green) `Runtime/Models/DisplayInfo.cs` を `readonly struct` で実装し、`Index` / `Name` / `Width` / `Height` を init-only 相当 (readonly property + ctor 代入) で提供する。`name ?? string.Empty` の正規化のみコンストラクタで行う。
  - (Refactor) XML doc で「`Index` は `IDisplayInfoProvider.GetDisplays()` の要素インデックスと一致する」「`Name` 取得不能時の代替文字列は具象実装の責務」を明記する。
  - 観測可能な完了条件: EditMode テストが全件グリーンで、`DisplayInfo` のプロパティへの再代入がコンパイルエラーとなる (readonly による immutability)。
  - _Requirements: 4.4, 4.5, 4.6, 10.1, 10.2_
  - _Boundary: Runtime/Models/DisplayInfo_

- [ ] 6. コア: 値オブジェクト `ViewportRectValue` および `AssignmentRecord` を定義する
- [ ] 6.1 (P) `ViewportRectValue` のピュア値型を TDD で定義する
  - (Red) EditMode テストで `new ViewportRectValue(0.5f, 0.0f, 0.5f, 1.0f)` が 4 プロパティを正しく保持すること、および `readonly struct` 由来の immutability をコンパイル時に担保することを検証する。
  - (Green) `Runtime/Models/ViewportRectValue.cs` を `readonly struct` として実装する。`UnityEngine.Rect` への直接依存を持たず、Newtonsoft.Json から直接シリアライズ可能な public プロパティのみで構成する。
  - (Refactor) XML doc で「`UnityEngine.Rect` との相互変換は `display-assignment` spec の責務である」旨を明記する。
  - 観測可能な完了条件: EditMode テストがグリーンで、`ViewportRectValue` が `UnityEngine.Rect` 非依存のピュア C# 型として Runtime アセンブリに単独コンパイルされる。
  - _Requirements: 7.3, 10.1, 10.2_
  - _Boundary: Runtime/Models/ViewportRectValue_

- [ ] 6.2 `AssignmentRecord` の不変性・With-style オーバーライド・Newtonsoft.Json 互換性を TDD で固める
  - (Red) EditMode テストで以下を順に検証する: (a) コンストラクタ経由で `CameraPath` / `DisplayIndex` / `ViewportRect` / `SenderName` が保持される、(b) `CameraPath = null` が空文字に正規化される、(c) `WithViewportRect(newRect)` と `WithSenderName(newName)` が元インスタンスを書き換えずに新インスタンスを返す、(d) `JsonConvert.SerializeObject` → `DeserializeObject<AssignmentRecord>` のラウンドトリップで同値が復元される。
  - (Green) `Runtime/Models/AssignmentRecord.cs` を `sealed class` として実装する。コンストラクタに `[Newtonsoft.Json.JsonConstructor]` を付与し、design.md の型定義に沿って `With*` メソッドで新インスタンス生成パターンを提供する。
  - (Refactor) XML doc に D-3 / D-6 / D-7 を反映し、「`CameraPath` はシーンルートから `/` 区切りのヒエラルキーパス」「重複・DontDestroyOnLoad・加算シーン解決規則は `display-assignment` spec に委譲」を明記する。`SenderName` null 時は `SenderNamingPolicy` 既定テンプレートが呼び出し側で用いられる旨も併記。
  - 観測可能な完了条件: (a)(b)(c)(d) の EditMode テストがすべてグリーン。Newtonsoft.Json ラウンドトリップで `AssignmentRecord` の全フィールドが一致する。
  - _Depends: 6.1_
  - _Requirements: 7.3, 7.4, 7.7, 10.1, 10.2_

- [ ] 7. コア: 値オブジェクト `SenderNamingPolicy` を定義する
- [ ] 7.1 (P) `SenderNamingPolicy` の生成・上書き・例外契約を TDD で固める
  - (Red) EditMode テストで以下を網羅する: (a) `SenderNamingPolicy.Default.Resolve(0)` が `"RuntimeDisplaySelector_Display_0"` を返す、(b) `Resolve(5)` が `"RuntimeDisplaySelector_Display_5"` を返す (`{Index}` 置換)、(c) `WithPrefix("MyApp_")` で生成した新ポリシーの `Resolve(2)` が `"MyApp_2"` 相当になる、(d) `WithTemplate("{Prefix}cam{Index}")` のオーバーライドが反映される、(e) コンストラクタ / Wither に `null` または空文字のプリフィックス・テンプレートを渡すと `ArgumentException` が投げられる、(f) `Resolve` が `InvariantCulture` を用いるため地域設定に依存しない。
  - (Green) `Runtime/Models/SenderNamingPolicy.cs` を `sealed class` として実装し、`DefaultPrefix` / `DefaultTemplate` / `Default` プロパティ、`Resolve(int)`、`WithPrefix(string)`、`WithTemplate(string)` を design.md の型定義通りに実装する。
  - (Refactor) XML doc に「immutable なので `Default` は安全に共有可能」「`{Prefix}` と `{Index}` 以外のプレースホルダは本 spec では未サポート (将来拡張)」を明記する。
  - 観測可能な完了条件: 上記 (a)〜(f) の EditMode テストが全てグリーン。`SenderNamingPolicy.Default.Resolve(0) == "RuntimeDisplaySelector_Display_0"` が静的テストとして成立する。
  - _Requirements: 8.1, 8.2, 8.3, 8.4, 8.5, 8.6, 10.1, 10.2_
  - _Boundary: Runtime/Models/SenderNamingPolicy_

- [ ] 8. コア: Port インターフェース 4 種を定義する
- [ ] 8.1 (P) `IDisplayInfoProvider` Port を定義し契約を XML doc で固定する
  - (Red) EditMode テストで、`IDisplayInfoProvider` のテスト用モック (テストアセンブリ内) を作り、`GetDisplays()` が `IReadOnlyList<DisplayInfo>` を返すこと、返却されたリストの要素インデックスと `DisplayInfo.Index` が一致すること、`null` を返さない契約を検証する。
  - (Green) `Runtime/Abstractions/IDisplayInfoProvider.cs` に `System.Collections.Generic.IReadOnlyList<DisplayInfo> GetDisplays();` のみを持つ interface を `Hidano.RuntimeDisplaySelector` 名前空間で定義する。
  - (Refactor) XML doc に Req 4.3 / 4.6 / 4.8 の契約 (「呼び出すたびに最新構成」「取得不能時の代替文字列要求」「戻り値インデックスと `DisplayInfo.Index` の一致」) を反映する。
  - 観測可能な完了条件: テスト用スタブが `IDisplayInfoProvider` を実装してモックデータを返し、EditMode テストでインデックス一致契約と読み取り専用性がグリーンになる。具象実装は本 spec では提供されない (Req 4.7)。
  - _Depends: 5.1_
  - _Requirements: 4.1, 4.2, 4.3, 4.6, 4.7, 4.8, 10.1, 10.2, 12.2_
  - _Boundary: Runtime/Abstractions/IDisplayInfoProvider_

- [ ] 8.2 (P) `ISpoutSenderStore` Port を定義し KlakSpout 型漏れ禁止契約を固定する
  - (Red) EditMode テストで `ISpoutSenderStore` のテスト用モックを作り、(a) `AssignCamera` / `AssignRenderTexture` 後に `Contains(displayIndex) == true`、(b) `Release(displayIndex)` 後に `Contains == false`、(c) 存在しない番号への `Release` が例外を投げず no-op、(d) `ReleaseAll` で全センダーが解放される、を検証する。
  - (Green) `Runtime/Abstractions/ISpoutSenderStore.cs` に design.md 定義のメソッド (`AssignCamera(int, string, UnityEngine.Camera)`, `AssignRenderTexture(int, string, UnityEngine.RenderTexture)`, `Release(int)`, `ReleaseAll()`, `Contains(int)`) を定義する。
  - (Refactor) XML doc に Req 5.5 (KlakSpout 固有型を public surface に漏らさない) / Req 5.6 (センダー名は `SenderNamingPolicy` で決定され、本 Port は解決済み名を受け取る) を明記する。また R-A の解決として「Camera 入力と RenderTexture 入力は別メソッドで公開」と設計意図を記載する。
  - 観測可能な完了条件: interface の public surface に `Klak.Spout.*` 名が一切出現せず、EditMode テストのモック実装が Runtime アセンブリのみに依存してコンパイル・実行できる (Req 5.5 を静的に担保)。
  - _Requirements: 5.1, 5.2, 5.3, 5.4, 5.5, 5.6, 5.7, 10.1, 10.2, 12.2_
  - _Boundary: Runtime/Abstractions/ISpoutSenderStore_

- [ ] 8.3 (P) `IDisplayAssigner` Port を定義し ViewportRect 契約を固定する
  - (Red) EditMode テストで `IDisplayAssigner` モックを作り、(a) `AssignCamera(cam, 0, null)` で現在状態に 1 レコード追加、(b) `AssignCamera(cam, 0, new Rect(0,0,0.5f,1f))` が ViewportRect 付きレコードになる、(c) `AssignRenderTexture(tex, 1)` が別レコードを追加、(d) `Unassign(0)` で該当レコード削除、(e) 存在しない番号への `Unassign` が no-op、(f) `GetCurrentAssignments()` が displayIndex 昇順で返る、を検証する。
  - (Green) `Runtime/Abstractions/IDisplayAssigner.cs` に design.md 定義のメソッド (`AssignCamera(UnityEngine.Camera, int, UnityEngine.Rect?)`, `AssignRenderTexture(UnityEngine.RenderTexture, int)`, `Unassign(int)`, `GetCurrentAssignments()`) を定義する。
  - (Refactor) XML doc に Req 6.3 (`viewportRect == null` は既存 `Camera.rect` を変更しない契約)、Req 6.6 (無効な displayIndex への例外要求)、Req 6.7 (同一 displayIndex への複数 Camera ViewportRect 分割サポート)、および「永続化対象は Camera のみ (RenderTexture は対象外)」(design.md Risks) を明記する。
  - 観測可能な完了条件: interface のモックが `AssignmentRecord` を用いて状態管理でき、EditMode テストで displayIndex 昇順・ViewportRect null セマンティクス・no-op 契約がグリーンになる。
  - _Depends: 6.2_
  - _Requirements: 6.1, 6.2, 6.3, 6.4, 6.5, 6.6, 6.7, 6.8, 10.1, 10.2, 12.2_
  - _Boundary: Runtime/Abstractions/IDisplayAssigner_

- [ ] 8.4 (P) `IAssignmentStore` Port を定義し失敗時無例外契約を固定する
  - (Red) EditMode テストで `IAssignmentStore` のインメモリモックを作り、(a) `Save(records, null)` 成功後に同一 `Load(null)` が同値リストを返す、(b) `Load(存在しないパス)` が例外を投げず空リストを返す、(c) `Save(空リスト, path)` 成功後の `Load(path)` が空リストを返す、(d) `records = null` はコンストラクタ契約違反として XML doc で禁止 (モックはガード節あり)、を検証する。
  - (Green) `Runtime/Abstractions/IAssignmentStore.cs` に `Save(IReadOnlyList<AssignmentRecord>, string = null)` と `Load(string = null)` を定義する。
  - (Refactor) XML doc に Req 7.5 (`Load` 失敗時は例外を投げずログと空リスト) / Req 7.6 (`Save` 失敗時は明示的エラーログ) / Req 7.2 (パスは省略可能で具象実装既定パス) を明記する。Newtonsoft.Json 依存は具象実装側で担う旨も併記。
  - 観測可能な完了条件: EditMode テストのインメモリモックで Save/Load ラウンドトリップ、失敗時空リスト、path 省略時の既定解釈がすべてグリーンになる。
  - _Depends: 6.2_
  - _Requirements: 7.1, 7.2, 7.5, 7.6, 7.8, 10.1, 10.2, 12.2_
  - _Boundary: Runtime/Abstractions/IAssignmentStore_

- [ ] 9. 統合: ドキュメント・ライセンス・バージョン整合性の整備
- [ ] 9.1 `README.md` スケルトンを作成しインストール手順とライセンス節を配置する
  - (Red) レビューチェックリストとして以下の節の存在を期待値化する: Overview / Requirements (Unity 6.3, Windows Standalone) / Installation (Keijiro scoped registry 追加手順) / Usage プレースホルダ / Receiver Setup プレースホルダ (OBS Studio, TouchDesigner) / Dependencies and Licenses (KlakSpout = Unlicense, Newtonsoft.Json = MIT, URP) / License (MIT + `LICENSE` へのリンク)。
  - (Green) design.md "README.md (スケルトン)" の構成を本文として書き下ろす。本 spec のスコープ外の手順 (受信側詳細) はプレースホルダ節として `samples-and-docs` spec に委譲する旨を明記する。
  - (Refactor) Git URL 配布時に `?path=RuntimeDisplaySelector/Packages/com.hidano.runtime-display-selector` を付与する運用 (R-D) を Installation 節の注意書きとして追記する。
  - 観測可能な完了条件: `README.md` が package root に存在し、MIT ライセンス表記と Keijiro registry 追加手順が明文化されている。
  - _Requirements: 9.1, 9.2, 9.3, 9.7, 9.8_

- [ ] 9.2 `CHANGELOG.md` スケルトンを Keep a Changelog 形式で作成する
  - (Red) レビューチェックリストとして「`0.1.0` エントリが最上部に存在し、`package.json.version` と一致する」「`Added` セクションに本 spec 成果物 (UPM 骨格・asmdef・コア抽象 4 Port・値オブジェクト 4 種・MIT LICENSE) が列挙されている」を期待値化する。
  - (Green) design.md "CHANGELOG.md (スケルトン)" の初期エントリを書き下ろし、日付は本 spec 完了日を記入する。
  - (Refactor) フォーマットが Keep a Changelog (Added / Changed / Fixed / Removed セクション構造) に準拠していることを確認する。
  - 観測可能な完了条件: `CHANGELOG.md` が package root に存在し、`## [0.1.0]` エントリの版数が `package.json.version` と文字列完全一致する。
  - _Depends: 2.1_
  - _Requirements: 9.4, 9.5, 11.3, 11.6_

- [x] 9.3 `LICENSE` ファイルとして MIT ライセンス全文を配置する
  - (Red) レビューチェックリストで「MIT License 標準本文であること」「著作権表記が `Copyright (c) 2026 Hidano` であること」「`package.json.license == "MIT"` と整合すること」を期待値とする。
  - (Green) MIT License 標準本文 (OSI 公開文面) を package root の `LICENSE` ファイルに書き出す。
  - (Refactor) `README.md` の License 節からの相対リンク (`./LICENSE`) が有効であることを確認する。
  - 観測可能な完了条件: `LICENSE` が package root に存在し、MIT 本文と著作権者が記載されている。`package.json.license` フィールド値 `MIT` とファイル内容が一致する。
  - _Requirements: 1.8, 9.6, 9.7_

- [ ] 10. 検証: spec 全体の整合性レビューとトレーサビリティ確認
- [ ] 10.1 パッケージ骨格の構造整合性とレビュー不合格条件を通しで検証する
  - package root のファイル一覧が UPM 標準レイアウト (`package.json`, `README.md`, `CHANGELOG.md`, `LICENSE`, `Runtime/`, `Editor/`) に一致することを確認する (Req 11.1)。
  - `package.json.version == CHANGELOG.md` トップエントリ版数を目視 + スクリプト双方で一致確認する (Req 11.3 / 11.6)。
  - Runtime アセンブリ内に `UnityEditor.` 名前空間参照が一切存在しないことを `grep` / IDE 検索で確認する (Req 2.7)。
  - 名前空間レビュー: Runtime の公開型が `Hidano.RuntimeDisplaySelector` 配下 (`.Internal` 含む)、Editor の公開型が `Hidano.RuntimeDisplaySelector.Editor` 配下にあり、他の top-level namespace からは公開されていないことを確認する (Req 3.1 / 3.2 / 3.3 / 3.5)。
  - コア抽象の `MonoBehaviour` / `ScriptableObject` / Editor 専用型不継承を静的レビューで確認する (Req 10.1 / 10.4)。
  - 具象実装・Prefab・サンプルが本 spec 時点では含まれていないことを確認する (Req 11.5 / 13.2)。
  - 観測可能な完了条件: 上記 6 観点のチェックが全てグリーンで、package root のツリー構造が design.md "Directory Structure" と 1:1 で一致する。
  - _Depends: 2.1, 3.1, 3.2, 9.1, 9.2, 9.3_
  - _Requirements: 2.7, 3.1, 3.2, 3.3, 3.4, 3.5, 10.1, 10.3, 10.4, 10.5, 11.1, 11.2, 11.3, 11.4, 11.5, 11.6_

- [ ] 10.2 親要求定義書 FR-ID とのトレーサビリティを最終レビューする
  - 本 spec がカバーする FR-ID (FR-01 / FR-02 / FR-03 / FR-04 / FR-05 / FR-06 / FR-07 / FR-08 / FR-09 / FR-10 / FR-14 / FR-15) と、後続 spec に委譲する FR-ID (FR-11 / FR-12 / FR-13 / FR-16 / FR-17 / FR-18) を spec の Dig セクション / design.md Requirements Traceability と突合する。
  - 本 spec のコア抽象契約 (XML doc) が親要求定義書記述と矛盾しないことを確認し、矛盾があれば本 spec 側を修正する方針を適用する (Req 13.3)。
  - コア抽象が親要求定義書に無い機能要件を導入していないことを確認する (Req 13.4)。もし導入しているなら Dig / Decisions Table への根拠追記を Issue として記録する。
  - 観測可能な完了条件: 親要求定義書 FR-01〜FR-18 と本 spec 成果物のマッピング表が design.md Requirements Traceability で完全に閉じる。
  - _Depends: 8.1, 8.2, 8.3, 8.4_
  - _Requirements: 13.1, 13.2, 13.3, 13.4_

- [ ] 10.3 コア抽象の EditMode テスト可能性 (ピュア C# / モック注入可能性) を通しで検証する
  - 4 Port 全てについて、テストアセンブリ側のモック実装が Unity ライフサイクル (`MonoBehaviour.Awake/Start/Update` 等) に依存せず EditMode で実行可能であることを確認する (Req 10.5 / 12.2)。
  - 値オブジェクト 4 種 (`DisplayInfo` / `ViewportRectValue` / `AssignmentRecord` / `SenderNamingPolicy`) について immutability が readonly / With-style で担保されていることを再確認する。
  - `Tests/Runtime/` アセンブリが Runtime への片方向参照のみで循環参照を形成していないことを確認する (Req 12.5)。
  - 観測可能な完了条件: Unity Test Runner (EditMode) 実行時、本 spec で追加した全テスト (DisplayInfo / ViewportRectValue / AssignmentRecord / SenderNamingPolicy / 4 Port のモック契約テスト) がグリーンで完走する。
  - _Depends: 4.1, 5.1, 6.1, 6.2, 7.1, 8.1, 8.2, 8.3, 8.4_
  - _Requirements: 10.1, 10.2, 10.3, 10.4, 10.5, 12.1, 12.2, 12.3, 12.4, 12.5_

---

## 要件カバレッジ・マトリクス

| Requirement | 対応タスク |
|---|---|
| Req 1 (`package.json`) | 2.1, 10.1 |
| Req 2 (asmdef 分離) | 3.1, 3.2, 10.1 |
| Req 3 (名前空間規約) | 5.1, 6.1, 6.2, 7.1, 8.1, 8.2, 8.3, 8.4, 10.1 |
| Req 4 (`IDisplayInfoProvider` / `DisplayInfo`) | 5.1, 8.1 |
| Req 5 (`ISpoutSenderStore`) | 8.2 |
| Req 6 (`IDisplayAssigner`) | 8.3 |
| Req 7 (`IAssignmentStore` / `AssignmentRecord`) | 6.1, 6.2, 8.4 |
| Req 8 (`SenderNamingPolicy`) | 7.1 |
| Req 9 (README / CHANGELOG / LICENSE) | 9.1, 9.2, 9.3 |
| Req 10 (ピュア C# 原則) | 5.1, 6.1, 6.2, 7.1, 8.1, 8.2, 8.3, 8.4, 10.1, 10.3 |
| Req 11 (バージョン整合性・配布形態) | 1.1, 2.1, 9.2, 10.1 |
| Req 12 (テストアセンブリ分離) | 4.1, 10.3 |
| Req 13 (親要求トレーサビリティ) | 2.1, 10.2 |

## 並列実行ヒント

- フェーズ 1 (基盤: 1 → 2 → 3.1 → 3.2 → 4.1) は順次実行。shared infra を確立する。
- フェーズ 2 (コア値オブジェクト / Port 定義) では以下が並列候補:
  - 5.1 (DisplayInfo) / 6.1 (ViewportRectValue) / 7.1 (SenderNamingPolicy) は互いに独立。
  - 8.1 (IDisplayInfoProvider) は 5.1 完了後に並列参加可能。
  - 8.2 (ISpoutSenderStore) は 5/6/7 の値オブジェクトに依存しないため最も独立。
  - 8.3 (IDisplayAssigner) / 8.4 (IAssignmentStore) は 6.2 (AssignmentRecord) 完了後に並列参加可能。
- フェーズ 3 (ドキュメント 9.1 / 9.2 / 9.3) は 2.1 完了後に並列実行可能だが、本計画では依存を明示的に持たないタスクのみ (`9.1`, `9.3`) にとどめ、`9.2` は `package.json.version` との整合を担保するため 2.1 への `_Depends_` を明示している。
- フェーズ 4 (10.1 / 10.2 / 10.3) は全タスク完了後の最終レビューとして順次実行する。
