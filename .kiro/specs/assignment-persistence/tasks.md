# Implementation Plan

本タスクは `assignment-persistence` spec (JSON による `IAssignmentStore` 具象 `JsonAssignmentStore` とその周辺型の整備) を TDD で段階的に実装するための作業計画である。`package-foundation` spec が提供する抽象・値型 (`IAssignmentStore` / `AssignmentRecord` / `IDisplayAssigner` / `IDisplayInfoProvider` / `DisplayInfo`) が Runtime アセンブリに存在することを前提とし、本 spec は `Packages/com.hidano.runtime-display-selector/Runtime/Persistence/` 配下へ成果物を追加する。タスクは依存順 (Foundation → Core → Integration → Validation) で並び、各サブタスクは 1〜3 時間で検証可能な単位に分割されている。

`(P)` は直前の兄弟タスクと並行実行可能であることを示す。並行可否は `_Boundary:_` に記載するコンポーネント境界で担保する。

---

## 1. Foundation: テスト土台とプロジェクション型の準備

- [ ] 1.1 Persistence サブ名前空間の骨格 (`Runtime/Persistence/` ディレクトリおよび `Internal/` サブディレクトリ) を準備し、本 spec で追加する public 型 3 種 (`JsonAssignmentStore` / `RestoreResult`) と internal 型 1 種 (`PersistedAssignmentDocument`) のソースファイルを最小シグネチャ (空メソッド / `NotImplementedException`) で配置する
  - `Hidano.RuntimeDisplaySelector` 名前空間のもとに `Runtime/Persistence/JsonAssignmentStore.cs`、`Runtime/Persistence/RestoreResult.cs` を、`Hidano.RuntimeDisplaySelector.Internal` 名前空間のもとに `Runtime/Persistence/Internal/PersistedAssignmentDocument.cs` を追加する
  - `JsonAssignmentStore` は `IAssignmentStore` を実装する `sealed class` とし、`Save` / `Load` / `Restore` の 3 つの public メソッドシグネチャと `DefaultFileName` / `CurrentSchemaVersion` 定数を定義する (中身は未実装の throw)
  - `RestoreResult` は `AppliedCount` / `SkippedCount` / `LoadedFromDefaultState` の 3 プロパティを持つ `readonly struct` として定義する
  - `PersistedAssignmentDocument` は `internal sealed class` とし、`Version` と `Records` の 2 プロパティを持つ POCO とする
  - 観測可能な完了条件: パッケージを Unity で開いた際に Runtime アセンブリのコンパイルエラーが発生せず、Editor / Player どちらのビルド対象にも含まれる
  - _Requirements: 1.1, 1.2, 1.3, 1.7, 10.1, 10.3, 10.4_

- [ ] 1.2 EditMode テストアセンブリ (`Tests/Runtime/`) を本 spec のテスト配置先として整備する
  - `Packages/com.hidano.runtime-display-selector/Tests/Runtime/Hidano.RuntimeDisplaySelector.Tests.Runtime.asmdef` を用意し、`Hidano.RuntimeDisplaySelector` Runtime アセンブリ、`nunit.framework.dll`、`UnityEngine.TestRunner`、`UnityEditor.TestRunner` を参照する
  - `Tests/Runtime/Persistence/` サブディレクトリを作成し、後続タスクが EditMode / PlayMode テストをここへ配置できる状態とする
  - `IDisplayAssigner` / `IDisplayInfoProvider` のテスト用インメモリモックを `Tests/Runtime/Persistence/Fakes/` 配下に追加し、アサイン呼び出し履歴と列挙内容の差し替えを行えるようにする (モック自体は純粋な C# クラス)
  - 観測可能な完了条件: Unity Test Runner で空のテストリストが検出され、モッククラスのコンパイルが成功する
  - _Requirements: 10.5, 10.6, 10.7_

---

## 2. Core: JSON スキーマとシリアライズ層 (Save / Load のラウンドトリップ)

- [ ] 2.1 `PersistedAssignmentDocument` の Newtonsoft.Json マッピングを確定し、`Version` / `Records` が固定名で直列化される契約をテストで pin する
  - `[JsonProperty("Version")]` / `[JsonProperty("Records")]` を付与し、`Records` の既定値を空配列とする
  - UTF-8 (BOM なし)、LF 改行、2 スペースインデントで直列化した出力から「`"Version": 1` と `"Records": []` を含む」ことを EditMode テストで検証する
  - 直列化設定として `Formatting.Indented` を用い、既定設定 (`TypeNameHandling = None`) が使われることを明示的に確認する
  - 観測可能な完了条件: 空アサインの PersistedAssignmentDocument を書き出したテスト期待文字列と 1 バイト単位で一致する
  - _Requirements: 2.1, 2.2, 2.3, 2.5_
  - _Boundary: PersistedAssignmentDocument_

- [ ] 2.2 (P) `AssignmentRecord` の JSON ラウンドトリップ (CameraPath / DisplayIndex / ViewportRect / SenderName) が `package-foundation` が定義したフィールドをそのまま保持することをテストで pin する
  - `CameraPath`、`DisplayIndex`、`ViewportRect` (`X`/`Y`/`Width`/`Height`)、`SenderName` が null と非 null の双方で復元後に同一であることを検証する
  - 未知フィールドを含む JSON を `PersistedAssignmentDocument` として読み込んでも例外を投げず、既知フィールドが正しく取得されることを `MissingMemberHandling.Ignore` 設定のもとで検証する
  - 観測可能な完了条件: `AssignmentRecord` コレクションを Serialize → Deserialize した結果が元のコレクションと順序込みで一致する EditMode テストが通る
  - _Requirements: 2.4, 9.5_
  - _Boundary: PersistedAssignmentDocument_
  - _Depends: 2.1_

- [ ] 2.3 `JsonAssignmentStore` コンストラクタ注入と引数検証 (null 時 `ArgumentNullException`) を実装する
  - `IDisplayAssigner` / `IDisplayInfoProvider` をコンストラクタで受け取り、フィールドに保持する
  - いずれかが `null` の場合に `ArgumentNullException` を throw し、ログ出力は行わないこと (契約違反は fail-fast) を EditMode テストで検証する
  - 観測可能な完了条件: 正常注入時に `new JsonAssignmentStore(mockAssigner, mockProvider)` が成功し、null を渡したケースの 2 テストが期待通り `ArgumentNullException` を受け取る
  - _Requirements: 1.4, 1.5, 1.6_
  - _Boundary: JsonAssignmentStore_

- [ ] 2.4 Save API の正常経路 (既定パス / オプションパス) を実装し、JSON ファイルが UTF-8 BOM なし + LF + 2 スペースインデント + `Version=1` で書き出されることを検証する
  - `records` が null の場合は `ArgumentNullException`、空文字の `filePath` は `ArgumentException` として即時 throw する (ログなし)
  - `filePath` が null の場合は `Application.streamingAssetsPath/runtime-display-selector.json` を既定ターゲットとする
  - 保存先ディレクトリが存在しない場合は `Directory.CreateDirectory` で作成する
  - 一時ファイル (`{target}.tmp`) へ書き出し後、既存ファイルが存在する場合は `File.Replace`、存在しない場合は `File.Move` で置換し、成功時 `true` を返す
  - 観測可能な完了条件: 任意一時ディレクトリへ 1 件の `AssignmentRecord` を Save し、書き出されたファイルの先頭バイトに BOM が無く、内容が期待 JSON 文字列と LF 改行を含めて一致する
  - _Requirements: 2.5, 3.1, 3.2, 3.3, 3.4, 3.5, 4.1, 4.4_
  - _Boundary: JsonAssignmentStore_
  - _Depends: 2.1_

- [ ] 2.5 Save 失敗経路 (I/O 例外 / 権限例外 / `PathTooLongException` 等) の非例外フォールバックを実装する
  - `IOException`, `UnauthorizedAccessException`, `SecurityException`, `PathTooLongException`, `DirectoryNotFoundException` をまとめて catch し、`Debug.LogError` に例外型・メッセージ・対象パスを含めて出力する
  - 例外は呼び出し元に伝播させず、戻り値 `false` で通知する
  - 一時ファイルが残っている場合は best-effort で削除する (削除失敗はさらにログに追加しない)
  - 既存ファイルがある状況で一時書き込み後のリネーム直前に失敗しても、既存ファイルが元の内容を保持することを確認する
  - 観測可能な完了条件: 書き込み不可パスへの Save テストが `LogAssert.Expect(LogType.Error, ...)` を満たし、戻り値が `false` となる
  - _Requirements: 4.2, 4.3, 4.5, 4.6, 4.7_
  - _Boundary: JsonAssignmentStore_
  - _Depends: 2.4_

- [ ] 2.6 Save 時に `CameraPath` が空または null のレコードを除外し、除外件数が 1 件以上のときは 1 回の `Debug.LogWarning` を出す v0.1.0 のスコープ制約を実装する
  - フィルタリング後のコレクションのみを `PersistedAssignmentDocument.Records` にシリアライズする
  - 除外があったときは「RenderTexture アサインは v0.1.0 では永続化されない」旨の警告を 1 回だけ出力する
  - 除外対象が 0 件のときは警告を出さない
  - 観測可能な完了条件: CameraPath 空の 1 件と Camera アサイン 1 件を含む records を Save すると、出力 JSON には Camera アサインのみが含まれ `LogWarning` が 1 回出力される
  - _Requirements: 9.1, 9.2_
  - _Boundary: JsonAssignmentStore_
  - _Depends: 2.4_

- [ ] 2.7 Load API のファイル存在・パース・Version 検証経路と非例外フォールバックを実装する
  - `filePath` null → 既定パス、空文字 → `ArgumentException`、ファイル不存在 → `Debug.LogWarning` + 空 `IReadOnlyList<AssignmentRecord>` 返却とする
  - `JsonException` / 型不整合 → `Debug.LogError` + 空リスト、`IOException` / `UnauthorizedAccessException` / `SecurityException` → `Debug.LogError` + 空リストを返却する
  - `Version` フィールド欠落または `Version != 1` の場合は `Debug.LogWarning` を出して空リストを返す (スキーマ非互換ガード)
  - 正常経路では `Records` を `IReadOnlyList<AssignmentRecord>` (`null` は返さない契約) として返す
  - 観測可能な完了条件: ファイル不存在 / 不正 JSON / Version=99 / I/O 例外の 4 パターンすべてで空リストが返り、期待したログレベルがテストでアサートされる
  - _Requirements: 2.6, 2.7, 3.1, 3.2, 3.3, 5.1, 5.2, 5.3, 5.4, 5.5, 5.6, 5.7_
  - _Boundary: JsonAssignmentStore_
  - _Depends: 2.1, 2.4_

- [ ] 2.8 Save → Load のラウンドトリップを EditMode テストで担保する
  - 任意一時ファイルへ 3 件の `AssignmentRecord` を Save し、Load 後に同一内容 (CameraPath / DisplayIndex / ViewportRect / SenderName) が返ることを検証する
  - `ViewportRect` が null の `AssignmentRecord` と非 null の `AssignmentRecord` の両方を同一バッチに含める
  - 観測可能な完了条件: 入出力コレクションが順序・フィールド単位で完全一致するアサーションが成功する
  - _Requirements: 2.4, 3.3, 5.6_
  - _Boundary: JsonAssignmentStore_
  - _Depends: 2.4, 2.7_

---

## 3. Core: 論理番号検証と CameraPath 逆引きアルゴリズム

- [ ] 3.1 論理ディスプレイ番号の有効性検証ヘルパーを実装する
  - Restore 中に `IDisplayInfoProvider.GetDisplays()` を 1 回だけ呼び出し、戻り値から `LogicalIndex` 集合を O(1) で引けるデータ構造 (例: `HashSet<int>`) を構築する
  - ある `AssignmentRecord` の `DisplayIndex` がこの集合に含まれなければ無効とみなし、`CameraPath` と無効番号、検証時点で有効な番号範囲を含めた `Debug.LogWarning` を出力する
  - `IDisplayInfoProvider` が例外を伝播した場合は catch せず呼び出し元へ再 throw する (下位層例外隠蔽の禁止)
  - 観測可能な完了条件: モック Provider が `[0,1]` を返す環境で `DisplayIndex=5` の Record をスキップし、警告ログが 1 回出ることをテストでアサートできる
  - _Requirements: 8.1, 8.2, 8.3, 8.4, 8.5, 8.6, 8.7_
  - _Boundary: JsonAssignmentStore_
  - _Depends: 2.3_

- [ ] 3.2 (P) CameraPath プレフィックス解析 (`[DontDestroyOnLoad]/` と `{sceneName}::`) と兄弟インデックス記法 (`name[idx]`) のパーサを実装する
  - 入力文字列から DontDestroyOnLoad プレフィックス有無、加算シーン名、ヒエラルキートークン列 (各トークンは名前と任意の `idx`) を抽出する内部パーサを定義する
  - `idx` 指定がない場合は 0 番目扱いとし、数値でない `[...]` 記法は構文エラーとして扱わず「名前の一部」と判定する (安全側倒し)
  - EditMode 単体テストでプレフィックスの組合せ (なし / DDoL のみ / シーン名のみ / 両方) と兄弟インデックス指定の有無を網羅する
  - 観測可能な完了条件: パーサが表形式テストケース (入力文字列 → 期待構造体) をすべて通過する
  - _Requirements: 7.2, 7.3, 7.4, 7.5_
  - _Boundary: JsonAssignmentStore (CameraPath parser)_
  - _Depends: 2.3_

- [ ] 3.3 パーサ結果を使って現行ロードシーン + DontDestroyOnLoad から Camera を逆引きするロジックを実装する
  - `SceneManager` からロード中の全シーン列を取得し、プレフィックスに応じて探索対象シーンを絞り込む
  - 指定シーンのルート GameObject 配下を `/` 区切りでたどり、同名兄弟のうち指定インデックスの `Transform` を選択する
  - 葉ノードに `Camera` コンポーネントが存在する場合のみ成功とみなし、見つからない場合は null を返して「CameraPath 未解決」として警告ログを出すようにする (副作用なし、GameObject 変更禁止)
  - Restore ループ内で `UnityEngine.Object.FindObjectsByType<Camera>` を 1 回だけ呼び出し、その結果セットを再利用して逆引きコストを抑える
  - 観測可能な完了条件: テストシーンに配置した Camera が期待どおり逆引きされ、存在しない CameraPath は `null` を返す
  - _Requirements: 7.1, 7.2, 7.3, 7.4, 7.5, 7.6, 7.7_
  - _Boundary: JsonAssignmentStore (CameraPath reverse lookup)_
  - _Depends: 3.2_

---

## 4. Core: Restore API とパーシャル失敗ハンドリング

- [ ] 4.1 Restore API の基本骨格 (Load 合成 / 空結果の早期 return / `RestoreResult` の生成) を実装する
  - Restore は内部で Load を呼び、結果が空リストの場合は `RestoreResult(0, 0, LoadedFromDefaultState: true)` を即座に返す
  - Load が 1 件以上のレコードを返した場合は `LoadedFromDefaultState=false` とし、`AppliedCount` / `SkippedCount` のカウンタを初期化してレコード列を走査する準備を整える
  - 観測可能な完了条件: 空の JSON ファイル (Records=[]) に対する Restore が `RestoreResult(0,0,true)` ではなく `RestoreResult(0,0,false)` を返し、ファイル不存在時のみ `LoadedFromDefaultState=true` になる挙動をテストでアサートできる
  - _Requirements: 5.1, 6.1, 6.3, 6.4, 6.5_
  - _Boundary: JsonAssignmentStore_
  - _Depends: 2.7, 3.1_

- [ ] 4.2 Restore ループで CameraPath 空 / 論理番号無効 / Camera 未解決 / `IDisplayAssigner` 例外の 4 種類のスキップ経路を実装する
  - `CameraPath` が空 / null のレコードは `LogWarning` 出力 + `SkippedCount++` でスキップする (v0.1.0 スコープ外)
  - 論理番号検証ヘルパー (タスク 3.1) と CameraPath 逆引き (タスク 3.3) を順に適用し、いずれかで失敗したら `SkippedCount++` + 対応する `LogWarning`
  - `IDisplayAssigner.AssignCamera` が例外を投げた場合は catch して `LogError` を出し、`SkippedCount++` して次のレコードへ継続する (`IDisplayInfoProvider` 例外は例外的に再伝播させる)
  - すべてのレコード処理後に `RestoreResult(AppliedCount, SkippedCount, false)` を返す
  - 観測可能な完了条件: 3 レコード (1 件成功 / 1 件無効 LogicalIndex / 1 件 CameraPath 空) を投入した Restore テストが `RestoreResult(1,2,false)` を返し、各ログが期待通り出る
  - _Requirements: 6.6, 7.6, 7.8, 8.3, 8.6, 9.3_
  - _Boundary: JsonAssignmentStore_
  - _Depends: 3.1, 3.3, 4.1_

- [ ] 4.3 Restore が `IDisplayAssigner.AssignCamera` を呼び出す際に、`AssignmentRecord.ViewportRect` の有無に応じた引数を渡すことを検証する
  - `ViewportRect` が存在する場合は `UnityEngine.Rect` に変換して渡し、null の場合は `Rect?` として null を渡す (既存 `Camera.rect` を変更しない意図)
  - モック `IDisplayAssigner` の呼び出し履歴を検証して、レコード入力通りの引数が伝播していることをアサートする
  - `AppliedCount` が成功コール数と一致することを確認する
  - 観測可能な完了条件: ViewportRect あり / なしの 2 件を含む Restore で、モック Assigner の受信引数が期待通り (1 件目は `Rect(0,0,1,1)`、2 件目は null) で記録される
  - _Requirements: 6.4_
  - _Boundary: JsonAssignmentStore_
  - _Depends: 4.2_

---

## 5. Integration: XML ドキュメントと責務境界の明示

- [ ] 5.1 `JsonAssignmentStore` の公開メンバに XML ドキュメントコメントを付け、契約と運用ガイダンスを記述する
  - `StreamingAssets` 書き込み不可時に `Application.persistentDataPath` へ切り替える運用を Save / Load / Restore の XML コメントに明記する (FR-09)
  - Load の失敗時戻り値は常に非 null の空コレクションである旨、Save は `false` + `LogError` で失敗通知する旨をメンバ XML コメントに記述する
  - 自動復元 / 手動復元モードの切替制御は `entry-point-facade` spec が担い、Store 側は復元の実行責務のみを持つことを Restore XML コメントに記述する
  - RenderTexture アサインは v0.1.0 では永続化対象外で将来マイナー版で対応予定である旨をクラス XML コメントおよび Save / Restore XML コメントに記述する
  - 観測可能な完了条件: Rider / Visual Studio の IntelliSense で各メンバのコメントが表示され、`dotnet build` の DocFX 警告が発生しない
  - _Requirements: 3.6, 5.7, 6.2, 6.7, 9.4, 11.1, 11.2, 11.3, 11.4, 11.5, 11.6, 11.7_
  - _Boundary: JsonAssignmentStore_
  - _Depends: 2.4, 2.7, 4.1_

- [ ] 5.2 (P) `RestoreResult` と `PersistedAssignmentDocument` の XML ドキュメントコメントを整備する
  - `RestoreResult` の各プロパティ (`AppliedCount` / `SkippedCount` / `LoadedFromDefaultState`) の意味と、負値を取らない不変条件をコメントする
  - `PersistedAssignmentDocument` の JSON レイアウト (`Version` が 1 固定、`Records` が `AssignmentRecord` 配列) および internal 型として公開サーフェスに出さない方針を記述する
  - 観測可能な完了条件: 両型の XML コメントが Roslyn の doc 生成でエクスポートされ、プロパティ単位のコメントが IntelliSense で表示される
  - _Requirements: 6.5_
  - _Boundary: RestoreResult, PersistedAssignmentDocument_
  - _Depends: 1.1_

- [ ] 5.3 (P) スコープ境界 Req 11 に直接対応する「本 spec では提供しないもの」を保証する静的チェックまたはレビュー観点をまとめる
  - `JsonAssignmentStore` が `MonoBehaviour` / `ScriptableObject` を継承していないこと、`UnityEditor.*` への参照を持たないことをレビュアー向けチェックリスト化する (例: `ClassCleanupAttribute` 等ではなく、EditMode テストで `typeof(MonoBehaviour).IsAssignableFrom(typeof(JsonAssignmentStore)) == false` をアサートする形を採用)
  - テスト内で `typeof(JsonAssignmentStore).Assembly.GetReferencedAssemblies()` を走査し、`UnityEditor` 系アセンブリが含まれないことを検証する
  - 観測可能な完了条件: 上記 2 アサートを含む EditMode テストが通ることで、責務境界への侵食が CI で検出できる状態となる
  - _Requirements: 10.1, 10.2, 10.4, 10.7, 11.1, 11.2, 11.3, 11.4, 11.5, 11.6_
  - _Boundary: JsonAssignmentStore (test harness)_

---

## 6. Validation: 総合テストとエッジケース

- [ ] 6.1 EditMode でのシリアライズ / 非例外フォールバック総合テストを整備する
  - Save 成功 / 失敗、Load 成功 / ファイル不存在 / JSON 不正 / Version 非対応 / I/O 例外 の各ケースが設計通りのログレベル (`Warning` / `Error`) で通知されることを `LogAssert` で網羅する
  - CameraPath 空を含む保存ケースで除外警告が 1 回だけ出ることと、除外 0 件のケースで警告が出ないことを両方アサートする
  - 観測可能な完了条件: 上記シナリオを網羅するテストが Unity Test Runner で全件グリーンになる
  - _Requirements: 2.6, 2.7, 4.2, 4.7, 5.1, 5.2, 5.3, 9.2_
  - _Boundary: JsonAssignmentStore_
  - _Depends: 2.5, 2.6, 2.7, 2.8_

- [ ] 6.2 (P) PlayMode で CameraPath 逆引きの実環境動作を検証する
  - 加算シーンを 2 枚ロードし、`{sceneName}::Root/Camera` 形式の CameraPath が対象シーンの Camera のみにマッチすることを確認する
  - `Object.DontDestroyOnLoad` で移動させた Camera を `[DontDestroyOnLoad]/Root/Camera` 形式で逆引きし、該当 Camera が取得できることを検証する
  - 同名兄弟 (`Group/Camera`, `Group/Camera[1]`) を生成し、インデックス指定が決定論的に機能することを確認する
  - 存在しない CameraPath の場合に null 返却 + 警告ログが得られ、Restore 側では `SkippedCount` が加算されることを確認する
  - 観測可能な完了条件: PlayMode テスト 4 ケースすべてが成功し、各ケースのログが期待値と一致する
  - _Requirements: 7.1, 7.2, 7.3, 7.4, 7.5, 7.6, 7.7, 7.8_
  - _Boundary: JsonAssignmentStore (CameraPath reverse lookup)_
  - _Depends: 3.3_

- [ ] 6.3 (P) Restore のパーシャル成功・完全失敗・既定状態の統合シナリオをテストで pin する
  - 3 レコード (うち 1 件は無効 LogicalIndex) の Restore が `AppliedCount=2 / SkippedCount=1` となること
  - ファイル不存在での Restore が `RestoreResult(0,0,LoadedFromDefaultState=true)` を返すこと
  - `IDisplayAssigner` がすべての呼び出しで例外を投げるモックでの Restore が `AppliedCount=0` かつ呼び出し元へ例外が伝播しないこと (`LogError` のみ)
  - `IDisplayInfoProvider` が例外を投げるモックでの Restore は呼び出し元へ例外が伝播すること (Req 8.5)
  - 観測可能な完了条件: 上記 4 シナリオの EditMode テストが全件グリーンとなり、ログレベルとカウンタの期待値が一致する
  - _Requirements: 5.1, 6.1, 6.5, 6.6, 8.5_
  - _Boundary: JsonAssignmentStore_
  - _Depends: 4.2, 4.3_

- [ ] 6.4 原子的書き込みと並行アクセスのエッジケースを pin する
  - 既存の有効な JSON を持つパスに対し、書き込み途中で `IOException` を発生させるテストダブルを用いて、書き込み失敗後も既存ファイルが元内容を保持することを確認する
  - 既存ファイルが無いパスに対しての初回 Save で `File.Move` フォールバックが機能すること
  - 一時ファイル (`{target}.tmp`) が失敗時に残らない (best-effort 削除) ことを確認する
  - 観測可能な完了条件: 3 ケースを検証するテストがすべて通り、対象ディレクトリに想定外のファイルが残存しない
  - _Requirements: 4.6_
  - _Boundary: JsonAssignmentStore_
  - _Depends: 2.5_

- [ ] 6.5*（任意）性能回帰テストを追加する
  - 100 件の `AssignmentRecord` を使った Save / Load を計測し、500 ms 未満で完了することを `Stopwatch` ベースのアサートで確認する
  - ベンチが環境依存で不安定になる場合は `Ignore` 属性付きで残し、必要時に手動実行できるよう維持する
  - 観測可能な完了条件: 100 件 Save + Load が目安時間内で完了することをログに記録するテストが存在する
  - _Requirements: 2.1, 2.4, 5.6_
  - _Boundary: JsonAssignmentStore_
  - _Depends: 2.8_

---

## 付記: 要件カバレッジの確認

- Req 1 (Store 具象提供): タスク 1.1, 2.3, 2.4, 2.7, 4.1 で網羅
- Req 2 (JSON シリアライズ): タスク 2.1, 2.2, 2.4, 2.7, 6.1 で網羅
- Req 3 (パス規約): タスク 2.4, 2.7, 5.1 で網羅
- Req 4 (Save 失敗): タスク 2.4, 2.5, 6.4 で網羅
- Req 5 (Load 失敗): タスク 2.7, 4.1, 5.1, 6.1 で網羅
- Req 6 (モード API 面): タスク 4.1, 4.2, 4.3, 5.1, 6.3 で網羅
- Req 7 (CameraPath 逆引き): タスク 3.2, 3.3, 4.2, 6.2 で網羅
- Req 8 (論理番号検証): タスク 3.1, 4.2, 6.3 で網羅
- Req 9 (Camera のみ対応): タスク 2.6, 4.2, 5.1, 6.1 で網羅
- Req 10 (ピュア C#): タスク 1.1, 1.2, 2.3, 5.3 で網羅
- Req 11 (境界遵守): タスク 5.1, 5.3 で網羅
