# 実装タスク計画: spout-sender-integration

本タスク計画は `.kiro/specs/spout-sender-integration/requirements.md` および `design.md` に基づき、TDD (Red → Green → Refactor) を基本姿勢として、設計済みの抽象境界 (Req 2) と KlakSpout 薄ラッパ方針 (Req 1) を崩さずに段階的に組み上げる分解である。親 spec である `package-foundation` のコア抽象 (`ISpoutSenderStore`, `SenderNamingPolicy`) は本 spec 着手時点で既に導入済みである前提のもと、各タスクは 1〜3 時間のレビュー可能な粒度に揃えている。

> 並列実行 (`(P)`) は、`Architecture Pattern & Boundary Map` に定義された非重複境界 (`KlakSpoutSenderStore` / `SpoutSenderSlot` / `KlakSpoutSenderHost` / `SpoutSenderCreationException`) で成立する箇所にのみ付与する。EditMode / PlayMode テストアセンブリは同一ファイル群に `.asmdef` を追加するため並列から除外している。

---

- [ ] 1. 基盤整備: フォルダ・アセンブリ参照・テスト土台の準備
- [ ] 1.1 SpoutSender 統合コード配置用のディレクトリと既存 Runtime アセンブリ参照の整備
  - `Runtime/SpoutSenderIntegration/` と `Runtime/SpoutSenderIntegration/Internal/` を作成し、`package-foundation` が用意済みの `Hidano.RuntimeDisplaySelector.asmdef` で `Klak.Spout` アセンブリ参照が有効であることを確認する (未有効なら追加)
  - `Hidano.RuntimeDisplaySelector` / `Hidano.RuntimeDisplaySelector.Internal` の名前空間骨格として、空の `KlakSpoutSenderStore.cs` と `SpoutSenderSlot.cs` / `KlakSpoutSenderHost.cs` / `SpoutSenderCreationException.cs` のスケルトンを配置して後続タスクで編集可能な状態にする
  - 観測可能な完了状態: Unity Editor が `Klak.Spout` 型を `Internal/` 配下からのみ解決できる状態でコンパイルが通る
  - _Requirements: 1.1, 1.3, 2.1, 2.2, 10.3_

- [ ] 1.2 EditMode / PlayMode テストアセンブリ定義の追加
  - `Tests/Runtime/Hidano.RuntimeDisplaySelector.SpoutSenderIntegration.Tests.asmdef` を `Runtime` アセンブリ片方向参照で追加し、`nunit.framework` / `UnityEngine.TestRunner` / `UnityEditor.TestRunner` 参照を設定する
  - `defineConstraints` と `optionalUnityReferences` に `UNITY_INCLUDE_TESTS` を設定し、ビルド成果物へテストが混入しないことを保証する
  - 観測可能な完了状態: Test Runner から EditMode と PlayMode の両カテゴリにテストアセンブリが認識され、空のテストクラスでグリーンが取れる
  - _Requirements: 2.1, 2.2, 10.3_

- [ ] 1.3 テスト用フェイク `SenderNamingPolicy` とログスパイのヘルパ整備
  - `Resolve` 呼び出し回数と引数を記録するテストダブルを用意し、決定性 (同入力 → 同出力) の検証に使える状態にする
  - `Debug.LogError` / `Debug.LogWarning` を捕捉する `LogAssert` 前提のヘルパ (収集パターン) を Tests 側に整え、後続テストから再利用可能にする
  - 観測可能な完了状態: ダミーテストからフェイクポリシーを注入し `Resolve` スパイが 1 回呼ばれたことをアサートできる
  - _Requirements: 6.1, 6.4_

---

- [ ] 2. 例外型 `SpoutSenderCreationException` の確立
- [ ] 2.1 (P) `SpoutSenderCreationException` のテスト先行記述
  - 標準 `Exception` コンストラクタ 3 形態 (`()`, `(message)`, `(message, inner)`) が `Message` / `InnerException` を正しく保持することを EditMode テストで表現する
  - KlakSpout 名前空間型を公開メンバから参照しないことをリフレクションで確認するテストを追加する (Req 2.1 / 12.6)
  - 観測可能な完了状態: 期待する API 不在のため最初のテスト実行が Red になることを確認する
  - _Requirements: 12.4, 12.5, 12.6, 12.7_
  - _Boundary: SpoutSenderCreationException_

- [ ] 2.2 (P) `SpoutSenderCreationException` の実装
  - `Hidano.RuntimeDisplaySelector` 名前空間直下に `sealed class` として配置し、`[System.Serializable]` を付与する
  - `Message` の既定書式は `"Failed to create Spout sender for display index {displayIndex} (sender name: '{senderName}'): {inner summary}"` に相当する文字列を組み立てられる補助コンストラクタを提供する (フォーマット自体は XML doc では固定化しない)
  - XML doc に「narrow catch 可能、`InnerException` に KlakSpout / Win32 原因を保持」ことを記述する
  - 観測可能な完了状態: 2.1 のテストが全件 Green、リフレクションチェックで `Klak.Spout.*` 非露出を確認
  - _Requirements: 3.8, 4.9, 12.4, 12.5, 12.6, 12.7_
  - _Boundary: SpoutSenderCreationException_

---

- [ ] 3. 内部管理レイヤ: `KlakSpoutSenderHost` の実装
- [ ] 3.1 `KlakSpoutSenderHost` 生成・`DontDestroyOnLoad` 移送・`IsAlive` 検出の PlayMode テスト先行記述
  - `CreateHost(displayIndex)` 相当の操作で `GameObject` が 1 つ生成され、`DontDestroyOnLoad` シーンに配置されることをアサートするテストを書く
  - 生成された GameObject に `Klak.Spout.SpoutSender` が 1 件だけ attach されることを検証する (1 GO = 1 SpoutSender 原則)
  - 生成済み GameObject を `Object.Destroy` した次フレーム以降、`IsAlive` が `false` を返すことを fake-null 判定で確認するテストを追加する
  - 観測可能な完了状態: 未実装状態で期待テストが Red、名前規則 `"RuntimeDisplaySelector.SpoutSender[{displayIndex}]"` 相当のアサートを用意済み
  - _Requirements: 3.2, 3.3, 4.2, 5.7, 5.8, 5.9, 7.3_

- [ ] 3.2 `KlakSpoutSenderHost` の生成・破棄ロジック実装
  - コンストラクタで `new GameObject(name)` → `Object.DontDestroyOnLoad` → `AddComponent<Klak.Spout.SpoutSender>()` の順に処理し、途中失敗時は生成済み GameObject を巻き戻し破棄する
  - `DestroyHost()` で `Object.Destroy(gameObject)` を呼ぶ (`DestroyImmediate` 分岐は導入しない)
  - `IsAlive` プロパティを Unity の fake-null 判定を踏まえて実装する
  - `Klak.Spout` 名前空間への `using` をこのファイル (および `SpoutSenderSlot`) に閉じ込め、公開型への型漏出を発生させない
  - 観測可能な完了状態: 3.1 のテストが全件 Green、Hierarchy 残留無しの PlayMode 終了ケースもクリアする
  - _Requirements: 3.2, 3.3, 4.2, 5.7, 5.8, 7.2, 7.3, 10.3_

---

- [ ] 4. スロット層: `SpoutSenderSlot` の実装
- [ ] 4.1 `SpoutSenderSlot` モード適用・解放のテスト先行記述
  - `ApplyCamera(camera, senderName)` 呼び出しで `captureMethod = CaptureMethod.Camera`, `sourceCamera` が引数 Camera、`spoutName` が引数と一致することをアサートするテストを書く
  - `ApplyTexture(renderTexture, senderName)` で `captureMethod = CaptureMethod.Texture`, `sourceTexture` が引数 RT と一致することをテストする
  - `Release()` 呼び出し後に関連 `GameObject` が Destroy され、再利用不可となることをアサートする
  - 観測可能な完了状態: 未実装のため初回テスト実行が Red、`CaptureMethod.GameView` を一切設定しないことを負テストで確認可能
  - _Requirements: 3.1, 3.4, 4.1, 4.3, 4.7, 5.3, 5.7_

- [ ] 4.2 `SpoutSenderSlot` の実装 (Camera / Texture モードの適用と解放)
  - `internal sealed class` として `KlakSpoutSenderHost` を保持し、`ApplyCamera` / `ApplyTexture` / `Release` を提供する
  - `ApplyCamera` は入力 Camera の `allowHDR` / `targetTexture` / `cameraType` / `rect` 等を書き換えない (Req 8.4) — この不変をテスト (4.1 に追記) で固定する
  - CPU 読み戻しや追加ブリットを一切呼ばない (Req 9.1 / 9.2) — 委譲のみで完結させる
  - `Release` 呼び出しは複数回発生しても安全 (idempotent) とする
  - 観測可能な完了状態: 4.1 のテストが Green、Req 8.4 の副作用不在アサートが通る
  - _Requirements: 3.1, 3.4, 4.1, 4.3, 4.7, 5.3, 5.7, 8.4, 8.5, 9.1, 9.2_

---

- [ ] 5. 公開エントリ: `KlakSpoutSenderStore` 基本契約の確立
- [ ] 5.1 コンストラクタとポリシー注入・Dispose 後状態のテスト先行記述
  - `new KlakSpoutSenderStore()` が既定 `SenderNamingPolicy` を用い、`new KlakSpoutSenderStore(null)` が `ArgumentNullException` を投げることを表現する
  - `Dispose()` 後に `AssignCamera` / `AssignRenderTexture` / `Release` を呼ぶと `ObjectDisposedException` が投げられることをテストする
  - 観測可能な完了状態: 未実装で 3 ケース全て Red、`ISpoutSenderStore` および `IDisposable` 実装宣言の不足を検出する
  - _Requirements: 6.5, 12.2, 12.3, 5.5_

- [ ] 5.2 `KlakSpoutSenderStore` の骨格実装 (コンストラクタ・`IDisposable`・内部レジストリ)
  - `public KlakSpoutSenderStore()` と `public KlakSpoutSenderStore(SenderNamingPolicy policy)` を公開し、ポリシー未指定時は `SenderNamingPolicy.Default` 等の既定値を採用する
  - `Dictionary<int, SpoutSenderSlot>` と `bool _disposed` をフィールド保持し、`Dispose()` で状態遷移のみ先行実装する (実際の解放処理は 8 章で整備)
  - 公開シグネチャに `Klak.Spout.*` 型が現れないことを CI / レビュー観点でも検査可能な形 (リフレクションテスト追加) にする
  - 観測可能な完了状態: 5.1 のテストが Green、公開 API 型漏出検査が Green
  - _Requirements: 1.1, 1.3, 2.1, 2.5, 2.6, 5.1, 5.5, 6.5, 12.2, 12.3_

---

- [ ] 6. Camera モード送信の実装
- [ ] 6.1 Camera モードアサインのテスト先行記述 (Req 3)
  - `AssignCamera(0, null)` が `ArgumentNullException` を投げることをアサートする
  - `AssignCamera(0, camera)` 成功後に (a) DontDestroyOnLoad 下に内部 GO が 1 つ存在、(b) `captureMethod == Camera` かつ `sourceCamera == camera`、(c) `spoutName == policy.Resolve(0)` であることを検証する PlayMode テストを書く
  - ミラー送出テスト: 同一 Camera を `displayIndex=0, 1` にアサインすると GO が 2 つ生成され異なる `spoutName` が設定されることをアサートする
  - 観測可能な完了状態: 未実装のため全ケース Red、命名決定性と GO 分離の両方が検出可能
  - _Requirements: 3.1, 3.2, 3.3, 3.4, 3.5, 3.7, 6.1, 6.2_

- [ ] 6.2 Camera モードアサインの実装
  - 先頭で null チェック → `_disposed` チェック → 既存スロット解放 → `KlakSpoutSenderHost.CreateHost` → `SenderNamingPolicy.Resolve` → `SpoutSenderSlot.ApplyCamera` の順で処理する
  - 成功したスロットを `Dictionary<int, SpoutSenderSlot>` に登録し、同一 `displayIndex` に対して常に 1 スロットという不変を保つ
  - `SenderNamingPolicy.Resolve` の戻り値を切り詰め・整形せず `spoutName` にそのまま設定する (Req 6.2 / 6.6)
  - 観測可能な完了状態: 6.1 の全テストが Green、ミラー送出で GO が 2 個生成されている
  - _Requirements: 3.1, 3.2, 3.3, 3.4, 3.5, 3.6, 3.7, 5.1, 5.2, 6.1, 6.2, 6.6_

- [ ] 6.3 Camera モード生成失敗時の fail-fast 経路の実装とテスト
  - 生成失敗 (`SpoutSender` 初期化例外) を意図的に起こせるフェイク経路 (例: 失敗を仕込んだ Host 差し替えまたは無効 Camera) を Tests 側に用意する
  - 失敗時に (a) 内部生成 GO が巻き戻し破棄され、(b) `Dictionary` に残らず、(c) `SpoutSenderCreationException` がスローされ、`InnerException` に原因が格納され、(d) `Debug.LogError` が 1 回だけ出ることをアサートする (二重ログ防止)
  - 観測可能な完了状態: 失敗注入ケースで `Assert.Throws<SpoutSenderCreationException>` が Green、Hierarchy に残留 GO がない
  - _Requirements: 3.8, 3.9, 12.4, 12.5_

---

- [ ] 7. Texture モード送信の実装
- [ ] 7.1 Texture モードアサインのテスト先行記述 (Req 4)
  - `AssignRenderTexture(0, null)` が `ArgumentNullException` を投げることをアサートする
  - 成功時に `captureMethod == Texture`, `sourceTexture == renderTexture`, `spoutName == policy.Resolve(0)` を検証する
  - 同一 RenderTexture を複数論理番号にアサインして GO が独立し `spoutName` が別になるミラー送出テストを追加する
  - 観測可能な完了状態: 初回 Red、Texture モード時に `CaptureMethod.GameView` を絶対に設定しないことを負テストで確認
  - _Requirements: 4.1, 4.2, 4.3, 4.4, 4.7, 4.8, 6.1, 6.2_

- [ ] 7.2 Texture モードアサインの実装と失敗時経路
  - Camera 版と同じ骨格で `ApplyTexture` を呼び出すパスを実装し、失敗時は GO 巻き戻し + `SpoutSenderCreationException` + `Debug.LogError` 1 回を担保する
  - `RenderTexture` のフォーマット変換をラッパ側で行わず、KlakSpout 側の挙動をそのまま委譲する (Req 8.2 / 8.5)
  - 観測可能な完了状態: 7.1 のテストが Green、失敗注入ケースでも Hierarchy 残留ゼロ
  - _Requirements: 4.1, 4.2, 4.3, 4.4, 4.5, 4.7, 4.8, 4.9, 4.10, 8.2, 8.5_

- [ ] 7.3 Camera ↔ Texture モード切替と同一ディスプレイ再アサインのテスト・実装
  - 同一 `displayIndex` に `AssignCamera` → `AssignRenderTexture` を連続で呼び、旧 GO が Destroy され新 GO が 1 個のみ存在、`captureMethod` が `Texture` に切り替わることをアサートする (Req 4.6)
  - 同モード内での再アサイン (Camera → 別 Camera) でも旧解放 → 新生成が守られることをアサートする (Req 3.6 / 4.5)
  - 観測可能な完了状態: モード切替 / 同モード再アサイン双方で「GO 数が常に 1」が成立する
  - _Requirements: 3.6, 4.5, 4.6, 5.2_

---

- [ ] 8. ライフサイクル: `Release` / `Dispose` と手動削除 recovery
- [ ] 8.1 `Release(displayIndex)` の no-op 契約と通常解放のテスト先行記述
  - 未アサインの `Release(99)` が例外を投げず正常終了することをアサートする (Req 5.4)
  - アサイン済みキーの `Release` で対応 GO が Destroy され、`Dictionary` から除去されていることを検証する
  - 観測可能な完了状態: no-op ケースと通常解放ケースの両方を Red → 実装後 Green にできる状態
  - _Requirements: 5.3, 5.4_

- [x] 8.2 `Release` と `Dispose` の全件解放実装 (ベストエフォート)
  - `Release(displayIndex)` はスロットの `Release()` を呼び、`Dictionary` からエントリ除去する
  - `Dispose()` はすべてのスロットに対し `Release()` を try/catch で個別包んで呼び、1 件の例外が他スロットの解放を止めないことを保証する (Req 5.6)
  - `Dispose` 完了後に辞書をクリアし、以降の操作は `ObjectDisposedException` を投げる
  - 観測可能な完了状態: 8.1 のテストと「複数スロット一括 Dispose 後に Hierarchy 上の該当 GO が全滅」の PlayMode テストが Green
  - _Requirements: 5.3, 5.4, 5.5, 5.6, 5.7, 7.4_

- [x] 8.3 手動削除 recovery のテストと実装 (Req 5.9 / R-A)
  - `AssignCamera` で生成した内部 GO をテスト側で `Object.Destroy` → 次フレームで再度 `AssignCamera(0, otherCamera)` を呼ぶと、警告ログ 1 回 + 新 GO が 1 個生成されて整合性を回復することをアサートする
  - 実装は Assign / Release 呼び出し時点で `host.IsAlive == false` のエントリを検出し、辞書からの除去 + 警告ログ + 通常フローでの再生成を行う (フレーム単位の能動監視は追加しない — Req 9.3)
  - 観測可能な完了状態: 手動削除ケースで警告ログが観測され、新 GO が `DontDestroyOnLoad` 下に復元される
  - _Requirements: 5.9, 9.3_

---

- [ ] 9. 公開境界と文書化の最終整備
- [ ] 9.1 (P) 抽象境界 (KlakSpout 型非漏出) の網羅的検査テスト
  - `KlakSpoutSenderStore` および `SpoutSenderCreationException` の全 public メンバ (メソッド・プロパティ・フィールド・コンストラクタ引数・戻り値・イベント) をリフレクションで走査し、`Klak.Spout` 名前空間の型が 1 つも現れないことをアサートする
  - `ISpoutSenderStore` 以外の公開 API を追加していないこと (例外型 `SpoutSenderCreationException` を除く) を確認する
  - 観測可能な完了状態: 検査テストが Green、Req 2.1 / 2.4 / 2.6 の違反が CI で早期検出できる
  - _Requirements: 2.1, 2.2, 2.4, 2.5, 2.6, 12.6_
  - _Boundary: KlakSpoutSenderStore, SpoutSenderCreationException_

- [ ] 9.2 (P) XML doc / README 更新 (フォーマット・ライセンス・推奨構成の案内)
  - `KlakSpoutSenderStore` の XML doc に (a) R8G8B8A8 UNorm 固定、(b) アルファ透過は Texture モード + URP Alpha Output 推奨、(c) 入力 Camera のプロパティを書き換えないこと、(d) メインスレッド呼び出し前提、を明記する
  - `CHANGELOG.md` (0.1.0 エントリ) と `README.md` に本 spec 成果物 (KlakSpout ラッパ / 公開例外型 / 推奨構成) の追記と MIT × Unlicense 併用可である旨を記載する
  - 観測可能な完了状態: Package Manager UI から README / CHANGELOG の最新記述が閲覧でき、受信側構成案内を含む
  - _Requirements: 8.1, 8.2, 8.3, 8.4, 10.5_
  - _Boundary: Documentation_

- [ ] 9.3 (P) スコープ越境ガードのレビュー用テスト
  - 本 spec が `Camera.rect` を書き換えるコードを含まないことを静的解析的に確認するテスト (ソース検索または公開シグネチャ検査) を追加する
  - NDI / Syphon など代替伝送方式の公開型が本 spec で導入されていないことを検証する
  - 観測可能な完了状態: 境界越境テストが Green、将来リグレッションで越境が入ると Red になる
  - _Requirements: 11.1, 11.2, 11.3, 11.4, 13.2_
  - _Boundary: Scope Guard Tests_

---

- [ ] 10. 統合検証 (PlayMode) とパフォーマンス確認
- [ ] 10.1 複数スロット統合 PlayMode テスト
  - 4 論理番号に Camera / RenderTexture 混在でアサインし、個別 Release・全件 Dispose・Play Mode 終了の各シナリオで Hierarchy 残留がゼロであることをアサートする
  - ミラー送出 (同一 Camera を 2 論理番号へ) 中の `spoutName` が互いに異なること、および各 GO が独立に `DontDestroyOnLoad` 下にあることを確認する
  - _Depends: 6.2, 7.2, 8.2_
  - 観測可能な完了状態: 4 スロット構成の統合シナリオが Green、Play Mode 終了後のクリーンアップが確認できる
  - _Requirements: 3.7, 4.8, 5.5, 5.7, 7.1, 7.4_

- [x] 10.2 パフォーマンス観測テスト (送信ループの GC / スケール特性)
  - 4 スロット送信中に `Profiler.GetTotalAllocatedMemoryLong` の差分が複数フレームで増加しないことを PlayMode テストで確認する (送信ループ内アロケーション禁止、Req 9.3)
  - 1 / 2 / 4 スロット構成でフレーム時間がおおむね線形にスケールすることを `Time.deltaTime` サンプリングで傾向確認する (絶対値の閾値は `samples-and-docs` 側に委譲)
  - _Depends: 6.2, 7.2_
  - 観測可能な完了状態: 送信ループでの GC 増分ゼロが検出できるテストが Green
  - _Requirements: 9.1, 9.2, 9.3, 9.4, 9.5_

- [ ] 10.3 Editor / Standalone 同一挙動の担保確認
  - Editor Play Mode 終了時に内部管理 GO が残留しないことを PlayMode テストで自動検証する (Req 7.4)
  - 公開 API に `UNITY_EDITOR` 分岐が一切ないことを静的検査 (ソース検索) で担保するテストを追加する (Req 7.2 / 7.5)
  - Standalone ビルドでの同一挙動は `samples-and-docs` spec 連携の手動チェックリスト参照の注記を XML doc / テストコメントに記述する (R-E)
  - _Depends: 8.2_
  - 観測可能な完了状態: Editor Play Mode 終了後 Hierarchy 残留ゼロのテストが Green、`UNITY_EDITOR` 非出現の静的検査が Green
  - _Requirements: 7.1, 7.2, 7.3, 7.4, 7.5_

---

- [ ] 11. 依存宣言とトレーサビリティの最終確認
- [x] 11.1 依存関係・配布形態の整合性確認
  - `package-foundation` の `package.json` に `jp.keijiro.klak.spout >= 2.0.6` が既に宣言されていることを確認し、本 spec が `package.json` の依存宣言を二重定義していないことを確かめる (Req 10.1 / 10.3)
  - Keijiro scoped registry の前提が README (foundation 側) から参照可能である旨を確認し、不足があれば本 spec 側 README 補足へのリンクを追記する (Req 10.2)
  - 観測可能な完了状態: 依存宣言が 1 箇所 (foundation) に集約されていること、scoped registry 案内の到達可能性が確認済み
  - _Requirements: 10.1, 10.2, 10.3, 10.4_

- [ ] 11.2 トレーサビリティマトリクスの最終反映
  - 本 spec の Requirement ID (1〜13) と 親要求定義書 FR-ID (FR-04 / FR-14 / FR-15 / FR-16 / 6.1 / 6.2 / 6.3 / 6.5) の対応を `requirements.md` の Traceability Matrix と齟齬がない状態に保つ
  - 他 spec 責務 (display-assignment / samples-and-docs / entry-point-facade) に踏み込む公開 API / テストが混入していないことをレビュー観点で確認する
  - 観測可能な完了状態: マトリクスと実装タスクの対応が監査可能、境界越境の指摘がゼロ
  - _Requirements: 11.5, 13.1, 13.2, 13.3, 13.4, 13.5_
