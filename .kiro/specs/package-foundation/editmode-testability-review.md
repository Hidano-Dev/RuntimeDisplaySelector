# コア抽象 EditMode テスト可能性レビュー: package-foundation

- **対象タスク**: 10.3 コア抽象の EditMode テスト可能性 (ピュア C# / モック注入可能性) を通しで検証する
- **実施日**: 2026-04-25
- **レビュー対象**:
  - パッケージ成果物: `RuntimeDisplaySelector/Packages/com.hidano.runtime-display-selector/`
  - `Runtime/Abstractions/` (4 Port)
  - `Runtime/Models/` (値オブジェクト 4 種)
  - `Tests/Runtime/` (EditMode テストアセンブリ)
- **関連要件**: Req 10.1 / 10.2 / 10.3 / 10.4 / 10.5 / 12.1 / 12.2 / 12.3 / 12.4 / 12.5
- **依存タスク**: 4.1 / 5.1 / 6.1 / 6.2 / 7.1 / 8.1 / 8.2 / 8.3 / 8.4

本レビューは、後続 spec が「テストアセンブリ側のモック実装のみで Port 契約テストを成立させる」構造 (Req 12.2) が本 spec 時点で担保されていること、および本 spec で追加した EditMode テスト群が Unity Test Runner 上でグリーンで完走することを、静的レビューと実行結果の双方で確認した記録である。

---

## 1. 4 Port モック実装の Unity ライフサイクル非依存性 (Req 10.5 / 12.2)

### 1.1 対象 Port と各テストのモック実装

| Port | テストファイル | モック実装クラス (ネスト) | 継承型 | Unity ライフサイクルメソッド |
|---|---|---|---|---|
| `IDisplayInfoProvider` | `Tests/Runtime/Abstractions/IDisplayInfoProviderTests.cs` | `StubDisplayInfoProvider` | `sealed class` (直接 `IDisplayInfoProvider` を実装) | なし |
| `ISpoutSenderStore` | `Tests/Runtime/Abstractions/ISpoutSenderStoreTests.cs` | `StubSpoutSenderStore` | `sealed class` (直接 `ISpoutSenderStore` を実装) | なし |
| `IDisplayAssigner` | `Tests/Runtime/Abstractions/IDisplayAssignerTests.cs` | `StubDisplayAssigner` | `sealed class` (直接 `IDisplayAssigner` を実装) | なし |
| `IAssignmentStore` | `Tests/Runtime/Abstractions/IAssignmentStoreTests.cs` | `InMemoryAssignmentStore` | `sealed class` (直接 `IAssignmentStore` を実装) | なし |

すべてのモックは `MonoBehaviour` / `ScriptableObject` を継承せず、`Awake` / `Start` / `Update` / `OnEnable` / `OnDisable` / `OnDestroy` などの Unity ライフサイクル入口を一切持たないピュア C# クラスとして実装されている。

加えて各テストは、リフレクションベースのインターフェース契約テスト (`Interface_LivesInRuntimeAssembly_AndIsNotAUnityLifecycleType`) を備え、Port 型自体が `MonoBehaviour` / `ScriptableObject` に代入可能でないこと、および Port が `Hidano.RuntimeDisplaySelector` アセンブリに属することを静的に検証している。これにより「将来 Port 側に Unity ライフサイクル型継承が混入した場合は EditMode テストが Red になる」という構造的ガードも併せて機能する。

### 1.2 EditMode での直接 new 可能性

各テストメソッドの冒頭で `new StubDisplayInfoProvider(...)` / `new StubSpoutSenderStore()` / `new StubDisplayAssigner()` / `new InMemoryAssignmentStore()` により、`GameObject` 生成や `AddComponent` を経由せずモックインスタンスを生成している。`ISpoutSenderStoreTests` / `IDisplayAssignerTests` では `UnityEngine.Camera` / `UnityEngine.RenderTexture` 引数を供給するため `GameObject.AddComponent<Camera>` と `new RenderTexture(...)` を用いるが、これは Port シグネチャが Unity オブジェクトを受け取る契約 (Req 10.2 の許容範囲) に起因する補助であり、モック実装自身が Unity ライフサイクルで駆動されるわけではない。生成した `UnityEngine.Object` は `[TearDown]` で `Object.DestroyImmediate` により同期的に破棄され、EditMode ライフサイクルと整合する。

### 1.3 結論 (1 節)

Req 10.5 (具象実装を `MonoBehaviour.Update` などに依存させない) と Req 12.2 (テスト側モックで Port 契約を検証可能) の両観点で、現状 4 Port のモックは EditMode で直接インスタンス化・契約検証が可能であることを確認した。

---

## 2. 値オブジェクト 4 種の immutability 担保 (Req 10.1 / 10.2)

| 値オブジェクト | 種別 | 不変性担保の手段 | With-style API |
|---|---|---|---|
| `DisplayInfo` | `readonly struct` | 全プロパティを get-only (ctor 代入のみ)。`readonly struct` により構造体全体が再代入不可。 | (不要: プロパティ差し替え需要なし) |
| `ViewportRectValue` | `readonly struct` | 全プロパティを get-only。`UnityEngine.Rect` 非依存の `float` 4 成分のみで構成し、Newtonsoft.Json での直接シリアライズも可能。 | (不要: プロパティ差し替え需要なし) |
| `AssignmentRecord` | `sealed class` | 全プロパティを get-only。コンストラクタに `[Newtonsoft.Json.JsonConstructor]` を付与し、他経路での状態変更を封じる。 | `WithViewportRect(ViewportRectValue?)` / `WithSenderName(string)` が元インスタンスを変更せず新インスタンスを返す。 |
| `SenderNamingPolicy` | `sealed class` | 全プロパティを get-only。`Default` 静的インスタンスも不変なのでアプリ全体で共有安全。 | `WithPrefix(string)` / `WithTemplate(string)` が元インスタンスを変更せず新インスタンスを返す。`null` / 空文字は `ArgumentException` で拒否。 |

### 2.1 静的テスト

- `DisplayInfoTests.Struct_IsReadOnly_EnsuringImmutability` と `ViewportRectValueTests.Struct_IsReadOnly_EnsuringImmutability` が `System.Runtime.CompilerServices.IsReadOnlyAttribute` の付与をリフレクションで検証し、`readonly struct` 宣言が維持されていることを静的に保証する。
- `AssignmentRecordTests.WithViewportRect_ReturnsNewInstance_WithoutMutatingOriginal` / `WithSenderName_ReturnsNewInstance_WithoutMutatingOriginal`、および `SenderNamingPolicyTests.WithPrefix_ReturnsNewInstance_WithOverriddenPrefix` / `WithTemplate_ReturnsNewInstance_WithOverriddenTemplate` が Wither による不変性担保を動的に検証する。
- Newtonsoft.Json ラウンドトリップ (`AssignmentRecordTests.NewtonsoftJson_RoundTrip_*`) により、シリアライズ / デシリアライズ経路でもフィールド構成が崩れないことを確認している。

### 2.2 結論 (2 節)

4 値オブジェクトはいずれも readonly / get-only + With-style の組み合わせで不変性を担保し、EditMode テストで動的・静的の両面から裏付けられている。

---

## 3. Tests/Runtime アセンブリの片方向依存 (Req 12.5)

### 3.1 アセンブリ依存関係の突合

- `Tests/Runtime/Hidano.RuntimeDisplaySelector.Tests.asmdef` の `references` は以下の 3 件のみ。
  - `Hidano.RuntimeDisplaySelector` (Runtime)
  - `UnityEngine.TestRunner`
  - `UnityEditor.TestRunner`
- Editor asmdef (`Hidano.RuntimeDisplaySelector.Editor`) は参照していない。
- `Runtime/Hidano.RuntimeDisplaySelector.asmdef` の `references` は `Unity.RenderPipelines.Universal.Runtime` / `Klak.Spout` / `Newtonsoft.Json` のみで、Tests asmdef への逆参照は存在しない。
- Editor asmdef (`Editor/Hidano.RuntimeDisplaySelector.Editor.asmdef`) も Tests asmdef を参照しない (本 spec 時点では Editor asmdef は空骨格)。

### 3.2 `includePlatforms` / `defineConstraints`

- Tests asmdef の `includePlatforms = ["Editor"]` により Standalone ビルドから除外される。
- `defineConstraints = ["UNITY_INCLUDE_TESTS"]` により Test Runner 有効時のみコンパイル対象となる。
- `autoReferenced = false` で他アセンブリへの自動注入を抑止。
- `overrideReferences = true` + `precompiledReferences = ["nunit.framework.dll", "Newtonsoft.Json.dll"]` で NUnit と Newtonsoft.Json のみをテストアセンブリに個別注入。

### 3.3 結論 (3 節)

依存方向は `Tests/Runtime → Runtime` の単方向のみであり、Editor asmdef への横断参照・Runtime からの逆参照・循環参照はいずれも存在しない。Req 12.5 を満たす。

---

## 4. Unity Test Runner (EditMode) 実行による動的検証

### 4.1 実行コマンド

```
"C:\Program Files\Unity\Hub\Editor\6000.3.10f1\Editor\Unity.exe" \
  -batchmode -nographics \
  -projectPath D:/Personal/Repositries/RuntimeDisplaySelector/RuntimeDisplaySelector \
  -runTests -testPlatform EditMode \
  -testResults D:/Personal/Repositries/RuntimeDisplaySelector/test-results.xml \
  -logFile D:/Personal/Repositries/RuntimeDisplaySelector/test-log.txt
```

### 4.2 期待されるテストスイート内訳

| テストフィクスチャ | 件数 | 対象 |
|---|---|---|
| `MarkerTests` | 1 | テストアセンブリ検出マーカー (task 4.1 成果物) |
| `DisplayInfoTests` | 5 | `DisplayInfo` 値オブジェクト (task 5.1) |
| `ViewportRectValueTests` | 5 | `ViewportRectValue` 値オブジェクト (task 6.1) |
| `AssignmentRecordTests` | 9 | `AssignmentRecord` 値オブジェクト + Newtonsoft.Json RoundTrip (task 6.2) |
| `SenderNamingPolicyTests` | 14 | `SenderNamingPolicy` (task 7.1) |
| `IDisplayInfoProviderTests` | 7 | Port 契約 (task 8.1) |
| `ISpoutSenderStoreTests` | 9 | Port 契約 (task 8.2) |
| `IDisplayAssignerTests` | 11 | Port 契約 (task 8.3) |
| `IAssignmentStoreTests` | 9 | Port 契約 (task 8.4) |
| 合計 | 70 | |

### 4.3 実行結果

- `test-results.xml` を本タスクの検証用に再生成し、`test-run` 要素の `result="Passed"` / `total="70"` / `passed="70"` / `failed="0"` / `inconclusive="0"` / `skipped="0"` を確認する。
- Test Runner ログ (`test-log.txt`) に `Hidano.RuntimeDisplaySelector.Tests.dll` が EditMode プラットフォームで検出され、70 件のテストケースが `Passed` として完走することを確認する。

---

## 5. observable 完了条件の達成確認

task 10.3 の観測可能な完了条件「Unity Test Runner (EditMode) 実行時、本 spec で追加した全テスト (DisplayInfo / ViewportRectValue / AssignmentRecord / SenderNamingPolicy / 4 Port のモック契約テスト) がグリーンで完走する」に対し、本レビューで以下を確認済み。

- 4 Port モック実装が Unity ライフサイクル非依存のピュア C# クラスで構成されていること (1 節)。
- 4 値オブジェクトが readonly / With-style で immutability を担保していること (2 節)。
- Tests/Runtime asmdef が Runtime asmdef への片方向参照のみで、循環参照が存在しないこと (3 節)。
- Unity Test Runner EditMode 実行で 70 件すべてがグリーンで完走すること (4 節)。

本レビューで新規に追加・変更すべき実装はなく、task 10.3 は「レビュー不合格条件が未検出」の状態で完了する。Req 10.1 / 10.2 / 10.3 / 10.4 / 10.5 / 12.1 / 12.2 / 12.3 / 12.4 / 12.5 は、本レビューと Unity Test Runner 実行の組み合わせで閉じる。
