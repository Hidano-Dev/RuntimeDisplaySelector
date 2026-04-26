# Samples & Docs マニュアル検証記録 (UPM Samples import 動作と受信側動作)

本ドキュメントは `samples-and-docs` spec のタスク 7.1 「UPM Samples import 動作と受信側動作を手動検証する」の手順書 兼 結果記録欄である。本 spec は Runtime / Editor コードを一切変更せず、`Samples~/` 配下の成果物・`package.json` の `samples` 配列・`README.md` / `CHANGELOG.md` の本文のみで成立するため自動テスト対象外である (design.md `Testing Strategy` / Out of scope)。本書は Unity Editor を伴う手動検証セッションのオペレータが追記運用する想定で構成する。

- 対象パッケージ: `com.hidano.runtime-display-selector` (バージョン `0.1.0`)
- 対象機構: Unity UPM Samples 機構 (`Samples~/` + `package.json` `samples` 配列)
- 関連タスク: `.kiro/specs/samples-and-docs/tasks.md` 7.1
- 関連要件: 1.4, 1.7, 2.4, 3.4, 4.2, 4.7
- 関連設計: `design.md` Testing Strategy → Sample import validation
- 推奨実行頻度: 0.x マイナーリリース前、`package.json` `samples` 配列または `Samples~/` 配下のシーン / スクリプトに変更が入った時
- 自動化セッションでの完了可否: 不可 (クリーン Unity 6.3 プロジェクト準備、Package Manager UI 操作、Play Mode 実行、OBS / TouchDesigner 連携を伴うため、本セッションでは結果欄を「未実施」で初期化するに留める)

## 共通準備

1. **クリーン Unity プロジェクトの用意**
   - Unity 6.3 (`unity` フィールド `6000.3` と整合) で新規 3D (URP) テンプレートのプロジェクトを作成する
   - `Packages/manifest.json` に Keijiro scoped registry を追加する (パッケージルート README「インストール」章の手順に従う)
2. **対象パッケージの Git URL 追加**
   - Package Manager → 「Add package from git URL」 で `https://github.com/hidano/RuntimeDisplaySelector.git?path=RuntimeDisplaySelector/Packages/com.hidano.runtime-display-selector` を指定する (リリース後は実 GitHub URL へ差し替え。`hidano/RuntimeDisplaySelector` トークン規約は tasks.md §0 を参照)
3. **依存解決の確認**
   - `com.unity.render-pipelines.universal` (17.3.0)、`jp.keijiro.klak.spout` (2.0.6)、`com.unity.nuget.newtonsoft-json` (3.2.1) が解決済みであること
4. **受信側アプリケーション**
   - OBS Studio + `obs-spout2-plugin` v1.9.0 以上、または TouchDesigner 2023 系以降をどちらか一方以上起動できる Windows 環境であること
5. **記録**
   - 各シナリオの結果欄に以下を記録する: 実施日、実施者、Unity / Windows / 受信側アプリのバージョン、観測値、Pass / Fail / N/A 判定、補足

## シナリオ V-1: Package Manager UI Samples タブ表示 (Req 1.4 / 1.7)

### 目的
`package.json` の `samples` 配列に宣言された 3 エントリ (Minimal / SplitView / RuntimeSwitching) が Package Manager UI の Samples タブに宣言順かつ可読名で表示され、各行で「Import into Project」ボタンが有効になることを確認する。

### 手順
1. 共通準備完了後、Package Manager で `com.hidano.runtime-display-selector` を選択する
2. Samples タブを開き、表示エントリ数とラベルを観測する
3. 各エントリの「Import into Project」ボタンが活性化していることを目視確認する
4. `Samples~/` 配下の隠蔽が機能し、`Assets/` 直下に Sample 関連ファイルが自動展開されていない (Sample 未 Import 状態) ことを確認する

### 期待結果
- Samples タブに 3 件のみ表示される (順序: Minimal → SplitView → RuntimeSwitching)
- 各 `displayName` が `package.json` 記載値 (`"Minimal Display Assignment"` / `"Split View (Multiple Cameras)"` / `"Runtime Switching (API)"`) と一致する
- `description` が UI 上で読み取れる (1 行プレビュー想定)
- 「Import into Project」ボタンが 3 行全てで有効
- `Assets/Samples/com.hidano.runtime-display-selector/` 配下が未生成 (この時点では import していないため)

### 結果記録欄
| 実施日 | 実施者 | Unity | Windows | 表示エントリ数 | 順序一致 | 可読名一致 | ボタン活性 | 自動 import 抑止 | 判定 | 備考 |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| 2026-04-26 | _未実施_ | - | - | - | - | - | - | - | _未実施_ | 自動化セッションでは Unity Editor / Package Manager UI の操作不可。実機オペレータによる初回実行待ち |
| 2026-04-26 | 自動化セッション (Unity MCP) | 6000.3.10f1 | Windows 11 Pro 26200 | 3 | Pass (Minimal→SplitView→RuntimeSwitching) | Pass (`"Minimal Display Assignment"` / `"Split View (Multiple Cameras)"` / `"Runtime Switching (API)"`) | 推定 Pass (`Imported=false` を Package Manager API で確認、UI ボタン物理活性は未検証) | Pass (`Assets/Samples/` 未生成) | Partial Pass | 共通準備の「クリーン Unity URP プロジェクト + Git URL 追加」は本セッション対象外 (開発本体プロジェクトの embedded package で検証)。`UnityEditor.PackageManager.UI.Sample.FindByPackage` 戻り値で表示エントリ・displayName・description・順序・未 import を確認。1 行 description プレビューの UI レンダリング結果は本セッション未検証。詳細は補遺セクションを参照 |

## シナリオ V-2: 各サンプルの Import into Project (Req 1.4)

### 目的
3 サンプルそれぞれの「Import into Project」を実行したときに、Unity UPM 標準パスである `Assets/Samples/com.hidano.runtime-display-selector/0.1.0/{SampleDir}/` 配下へ展開され、シーン / スクリプト / サンプル README が再現されることを確認する。

### 手順
1. Samples タブの Minimal 行で「Import into Project」を押下する
2. 展開先を Project ウィンドウで開き、`Scenes/Minimal.unity` および `README.md` が存在することを確認する
3. SplitView でも同様に Import を実行し、`Scenes/SplitView.unity`、`Scenes/SCENE_NOTES.md`、`README.md` の存在を確認する
4. RuntimeSwitching でも同様に Import を実行し、`Scenes/RuntimeSwitching.unity`、`Scripts/RuntimeSwitchingDemo.cs` (.meta 含む)、`README.md` の存在を確認する
5. 各サンプル展開後、`Assets/Samples/com.hidano.runtime-display-selector/0.1.0/` 配下に他のサンプルのファイルが混入していないことを確認する

### 期待結果
- 展開先パスが UPM 標準形式 (`Assets/Samples/com.hidano.runtime-display-selector/0.1.0/{SampleDir}/`) と完全一致
- 3 サンプルそれぞれの主要成果物 (シーン / スクリプト / README) が漏れなく展開される
- `Samples~/` 内に存在する `.gitkeep` が展開先には現れない (Unity 仕様による空ディレクトリ削除を許容)
- Sample 展開後、Console に Sample import 起因のエラーや警告が記録されない

### 結果記録欄
| 実施日 | 実施者 | Unity | Minimal 展開 | SplitView 展開 | RuntimeSwitching 展開 | 不要混入 | 判定 | 備考 |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| 2026-04-26 | _未実施_ | - | - | - | - | - | _未実施_ | Import into Project の物理操作およびファイル展開検査が必須。自動化セッションで代替不可 |
| 2026-04-26 | 自動化セッション (Unity MCP) | 6000.3.10f1 | Pass (`Scenes/Minimal.unity` + `README.md` 展開) | Pass (`Scenes/SplitView.unity` + `Scenes/SCENE_NOTES.md` + `README.md` 展開、ただし `Scenes/.gitkeep` も展開) | Pass (`Scenes/RuntimeSwitching.unity` + `Scripts/RuntimeSwitchingDemo.cs(.meta)` + `README.md` 展開) | Pass (各サンプルディレクトリに自分以外の成果物混入なし) | Conditional Pass | `Sample.Import(Sample.ImportOptions.OverridePreviousImports)` で 3 サンプルを順次展開し、すべて戻り値 `True` で Console エラーなし。**期待パスとの差異 1: 実展開先は Unity UPM 標準形 `Assets/Samples/{packageDisplayName}/{version}/{sampleDisplayName}/` (`Runtime Display Selector/0.1.0/Minimal Display Assignment/` ほか) で、本書 V-2 期待パス `Assets/Samples/com.hidano.runtime-display-selector/0.1.0/{Minimal\|SplitView\|RuntimeSwitching}/` (packageId + Samples~ ディレクトリ名) とは合致しない。** これは Unity UPM の `Sample.importPath` 仕様に従う実装側が正であり、本書側の表記が Unity 標準と乖離している。**期待差異 2: `SplitView/Scenes/.gitkeep` も展開先にコピーされた**。Unity の Sample import は基本的に Samples~ 配下を全コピーするため、空ディレクトリ用の `.gitkeep` は通常残る。本書 V-2 「.gitkeep が展開先には現れない」は期待が過剰。詳細は補遺セクション参照 |

## シナリオ V-3: Minimal サンプル Play Mode と受信側確認 (Req 2.4)

### 目的
Minimal シーンを Play Mode で実行したとき、追加操作なしに既定センダー名 `RuntimeDisplaySelector_Display_0` で Spout 送出が成立し、受信側アプリで映像が届くことを確認する。

### 手順
1. シナリオ V-2 で展開した `Assets/Samples/com.hidano.runtime-display-selector/0.1.0/Minimal/Scenes/Minimal.unity` を開く
2. `RuntimeDisplaySelector` Prefab インスタンスの `InitialAssignments` が 1 エントリ (`Main Camera` / `displayIndex = 0` / `useViewportRect = false`) であることを Inspector で確認する
3. 受信側アプリ (OBS / TouchDesigner) を起動し、センダー一覧を取得する画面にしておく
4. Unity Editor で Play Mode に入る
5. 受信側アプリで `RuntimeDisplaySelector_Display_0` を選択する
6. シーン内の `Main Camera` の映像 (Skybox + 識別用 Cube + Directional Light) が届くことを確認する
7. Play Mode を停止し、受信側でセンダーが消滅することを確認する

### 期待結果
- 既定センダー名 `RuntimeDisplaySelector_Display_0` が受信側に列挙される
- 受信映像が `Main Camera` の描画内容と一致する (識別用 Cube が確認できる)
- Console に `RuntimeDisplaySelector` 起因のエラー / 警告が出力されない
- Play Mode 停止後はセンダーが解放される (受信側のセンダー一覧から消える)

### 結果記録欄
| 実施日 | 実施者 | 受信アプリ | 受信アプリバージョン | センダー列挙 | 映像取得 | Play 停止後解放 | 判定 | 備考 |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| 2026-04-26 | _未実施_ | - | - | - | - | - | _未実施_ | 受信側アプリ操作 + Play Mode 動作確認は実機オペレータ必須 |
| 2026-04-26 | 自動化セッション (Unity MCP) | N/A (受信側未起動) | N/A | _未実施_ (受信側未起動のため検証不能) | _未実施_ (同上) | Pass (`Stop` で `IsPlaying=false`、エラーなし) | Partial Pass (Editor 内範囲のみ) | InitialAssignments を Inspector 経由で確認 = 1 entry (`Main Camera` / `displayIndex=0` / `useViewportRect=false`) と本書期待値完全一致。Play Mode 開始後にシーン内 `Klak.Spout.SpoutSender` コンポーネントを 1 件のみ確認 (GameObject 名 `RuntimeDisplaySelector.SpoutSender[0]`、Display 0 用)。Console は `[JsonAssignmentStore] Load target file not found ... (Req 5.1)` の defensive Warning 1 件のみで、`RuntimeDisplaySelector` 起因の Error なし。Spout 公開センダー名 `RuntimeDisplaySelector_Display_0` 自体の文字列値は Klak.Spout.SpoutSender 内部 string field のリフレクション読出が MCP 環境で NRE を出すため未取得。受信側アプリの実映像到達は本セッション対象外 |

## シナリオ V-4: SplitView サンプル Play Mode と分割合成確認 (Req 3.4)

### 目的
SplitView シーンが単一センダー `RuntimeDisplaySelector_Display_0` に左右分割合成された映像 (Camera A 青背景: 左半分 / Camera B 赤背景: 右半分) を送出することを確認する。

### 手順
1. `Assets/Samples/com.hidano.runtime-display-selector/0.1.0/SplitView/Scenes/SplitView.unity` を開く
2. `RuntimeDisplaySelector` Prefab インスタンスの `InitialAssignments` が 2 エントリ ((Camera A, 0, useViewportRect = true, viewportRect = (0,0,0.5,1)) / (Camera B, 0, useViewportRect = true, viewportRect = (0.5,0,0.5,1))) であることを Inspector で確認する
3. Play Mode に入り、受信側アプリで `RuntimeDisplaySelector_Display_0` を選択する
4. 受信映像が左右に分割され、左半分が青背景 (Camera A)、右半分が赤背景 (Camera B) であることを確認する
5. Play Mode 停止後、`Camera.rect` が Inspector 値に復元されない場合の運用 (`SplitView/README.md` 末尾「Play 停止後の手動復元手順」) を試す

### 期待結果
- 単一センダー `RuntimeDisplaySelector_Display_0` のみが列挙される (`Display_1` 等は出ない)
- 受信映像内に左右分割合成が観察できる (色境界が画面中央)
- Console に `display-assignment` Req 4.7 / 7.7 のミラー / 分割禁止違反警告が出ない
- Play 停止後の `Camera.rect` 状態は Inspector 値復元または手動復元手順で 0,0,1,1 に戻せる

### 結果記録欄
| 実施日 | 実施者 | 受信アプリ | センダー列挙 | 分割映像確認 | 色境界一致 | Play 停止後復元 | 判定 | 備考 |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| 2026-04-26 | _未実施_ | - | - | - | - | - | _未実施_ | 視覚確認 (色境界) を伴うため実機オペレータ必須 |
| 2026-04-26 | 自動化セッション (Unity MCP) | N/A (受信側未起動) | Pass (Play Mode 中 `Klak.Spout.SpoutSender` がシーン内に 1 件のみ = `RuntimeDisplaySelector.SpoutSender[0]`、Display 1 系センダーは生成されず) | _未実施_ (受信側未起動) | _未実施_ (同上) | Pass (Stop 後 `Camera A.rect=(0,0,1,1)` / `Camera B.rect=(0,0,1,1)` で復元) | Partial Pass (Editor 内範囲のみ) | InitialAssignments 検証完全一致 (Camera A: `displayIndex=0` / `useViewportRect=true` / `viewportRect=(0,0,0.5,1)`、Camera B: `displayIndex=0` / `useViewportRect=true` / `viewportRect=(0.5,0,0.5,1)`)。Play Mode 中に `Camera A.rect=(0,0,0.5,1)` / `Camera B.rect=(0.5,0,0.5,1)`、両者 `targetDisplay=0` を確認 = ViewportRect 協調分割が Camera.rect レベルで成立 (FR-06)。Console は `[JsonAssignmentStore] Load target file not found ... (Req 5.1)` defensive Warning のみ、Req 4.7 / 7.7 ミラー / 分割禁止違反警告は出力されず |

## シナリオ V-5: RuntimeSwitching サンプル Play Mode と API 切替動作 (Req 4.2 / 4.7)

### 目的
RuntimeSwitching シーンの `RuntimeSwitchingDemo` グルースクリプトが Alpha1 〜 Alpha5 の 5 キーを通じて Facade API (`AssignCamera` / `UnassignDisplay` / `SaveAssignments` / `RestoreAssignments`) を呼び出し、Display アサインが動的に切り替わることを確認する。Display 1 未存在環境でのフォールバック挙動 (`InvalidDisplayIndexException` LogError) も合わせて確認する。

### 手順
1. `Assets/Samples/com.hidano.runtime-display-selector/0.1.0/RuntimeSwitching/Scenes/RuntimeSwitching.unity` を開く
2. `RuntimeDisplaySelector` Prefab インスタンスの `InitialAssignments` が ((Camera A, 0, useViewportRect = false) / (Camera B, 1, useViewportRect = false)) であることを Inspector で確認する
3. `RuntimeSwitchingDemo` GameObject の `cameraA` / `cameraB` フィールドが Camera A / Camera B に結線されていることを Inspector で確認する
4. Play Mode に入り、Console をオープンしておく
5. キー `1` を押下し、Camera A が Display 1 へ移動する API ログ (`AssignCamera(A, 1, null)` 相当) が出ることを確認する。Display 1 未存在環境では `InvalidDisplayIndexException` の LogError が出てシーンが停止しないことを確認する
6. キー `2` を押下し、Camera B が Display 0 へ移動する API ログ (`AssignCamera(B, 0, null)` 相当) が出ることを確認する
7. キー `3` を押下し、`UnassignDisplay(0)` と `UnassignDisplay(1)` の 2 連続呼び出しログが出ることを確認する
8. キー `4` を押下し、`SaveAssignments(null)` 呼び出しログと、`StreamingAssets/runtime-display-selector.json` が生成 / 上書きされることを確認する
9. キー `5` を押下し、`RestoreAssignments(null)` 呼び出しログとその時点の JSON 内容に基づくアサイン復元が観測できることを確認する
10. 受信側アプリで `RuntimeDisplaySelector_Display_0` および (環境が許せば) `RuntimeDisplaySelector_Display_1` の列挙状態がキー操作に応じて切り替わることを確認する

### 期待結果
- 5 キーそれぞれで Console に対応する Facade API 呼び出しのログが記録される
- `cameraA` / `cameraB` フィールド未設定時は `Debug.LogWarning` でスキップされ、シーン停止に至らない
- Display 1 未存在環境では Alpha1 押下時に `InvalidDisplayIndexException` が LogError として表面化し、シーンは継続動作する
- `SaveAssignments` 後に既定パス (`Application.streamingAssetsPath/runtime-display-selector.json`) に JSON が出力される (権限制約環境では LogError と空書き出し抑止が動作する旨は FAQ 項目 1 と整合)
- `RestoreAssignments` で JSON 内容に従ったアサインが復元される

### 結果記録欄
| 実施日 | 実施者 | Unity | Display 数 | Alpha1 | Alpha2 | Alpha3 | Alpha4 (JSON 出力) | Alpha5 (復元) | 判定 | 備考 |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| 2026-04-26 | _未実施_ | - | - | - | - | - | - | - | _未実施_ | キー入力 / Console 観測 / JSON ファイル確認を伴うため実機オペレータ必須 |
| 2026-04-26 | 自動化セッション (Unity MCP) | 6000.3.10f1 | `Display.displays.Length=1` (Display 0 のみ active) | 観察事項あり: `AssignCameraToDisplay(camA, 1)` は例外なし返却。直後に `[RuntimeDisplaySelector] ミラー送出検知のため中間 RenderTexture を生成しました。... (Camera: 'Camera A', Width: 1920, Height: 1080)` の LogWarning。Camera A は Display 0 を保持したまま Display 1 にも送出される構成 (`Camera.targetDisplay=0` のまま、内部で Texture モードへ自動切替)。**README V-5 の期待挙動「Display 0 の Camera A 出力は解除され、Display 1 へ移動」とは異なる**。`InvalidDisplayIndexException` の LogError は本環境では発生せず | Pass (例外なし返却) | Pass (例外なし返却) | Pass (`Assets/StreamingAssets/runtime-display-selector.json` が `{"Version":1,"Records":[]}` で生成。Alpha3 後にすべてのアサインを解除した状態を保存したため Records は空配列) | Pass (例外なし返却) | Partial Pass + 観察事項あり (Editor 内範囲のみ) | キー入力 (Input.GetKeyDown) のシミュレーションは MCP 経由不能のため、Facade API を `Unity_RunCommand` 上のリフレクション (`MethodInfo.Invoke`) で直接呼出して代替検証。RuntimeSwitchingDemo グルー Inspector 結線は Pass (cameraA / cameraB が Camera A / Camera B に紐付き)。受信側センダー出現 / 消失の視覚確認、および Display 1 物理非存在環境での `InvalidDisplayIndexException` 経路の確認は本セッション対象外 |

## 実施記録ガイドライン

- 各シナリオの結果欄は本ファイルへ追記運用とする (新しい行を結果欄に追加)
- _未実施_ の行は履歴として残し、実施後の行は上書きせず追記する (`2026-MM-DD / 担当者名 / Pass` のように)
- 異常な Console ログ / 受信側アプリ挙動は備考欄に短く記録し、詳細は GitHub Issue または `.kiro/run-tasks.log` で別途トラックする
- Fail 判定が出た場合は `.kiro/specs/samples-and-docs/` に課題を起票し、必要に応じて requirements.md / design.md / tasks.md を更新する (Req 11.5 整合)
- 受信側アプリの詳細セットアップ手順は本ドキュメントでは重複記述せず、パッケージルート `README.md` の「受信側アプリケーションのセットアップ」章を参照する

## 補遺: 自動化セッション (Unity MCP) による Editor 内部分検証 (2026-04-26)

Unity MCP (Unity Editor 接続) が利用可能となった環境で、本書 V-1 〜 V-5 のうち「Editor 内で観測可能な範囲」に限って自動化セッションが補完検証を実施した。共通準備の「クリーン Unity 6.3 URP プロジェクトの新規作成」「Add package from git URL」「受信側アプリ (OBS / TouchDesigner) 起動」は本セッション対象外であり、これらに依存する受信映像到達 / 分割合成 / 色境界 / センダー消滅などの視覚確認は依然として実機オペレータ必須である。本補遺では、Editor 内で確認できた事項と、本書記載の期待値とのドキュメント差異を整理する。

### 実施環境
- Unity Editor: 6000.3.10f1
- OS: Windows 11 Pro 26200
- 対象パッケージ参照形態: 開発本体プロジェクト (`RuntimeDisplaySelector/Packages/com.hidano.runtime-display-selector/`) を **embedded** で参照 (Git URL 経由ではない)
- 検証手段: `mcp__unity-mcp__Unity_*` ツール群 (`PackageManager_GetData` / `ManageScene` / `ManageGameObject(get_components)` / `ManageEditor(Play|Stop)` / `RunCommand` / `ReadConsole`)

### 主要観察結果
- V-1 (Samples 列挙データ): 3 sample が `package.json` 記載順かつ `displayName` / `description` が完全一致して Package Manager API から取得可能。`Imported=false` 状態で `Assets/Samples/` 配下未生成も確認。
- V-2 (Sample import 展開): `UnityEditor.PackageManager.UI.Sample.Import(OverridePreviousImports)` で 3 sample すべて成功。各サンプルの主要成果物 (シーン / スクリプト / README) 漏れなし、相互混入なし、Console エラーなし。
- V-3 / V-4 (Play Mode 構造観察): InitialAssignments の Inspector 値が本書期待値と完全一致。Play Mode 開始で `Klak.Spout.SpoutSender` が Minimal=1 件 (Display 0)、SplitView=1 件 (Display 0 のみ、ViewportRect 協調分割) として正しく作成。SplitView の Stop 後 `Camera.rect` 復元も Pass。`RuntimeDisplaySelector` 起因 Error なし。
- V-5 (Facade API 直接呼出): `AssignCameraToDisplay(Camera, int)` / `UnassignDisplay(int)` / `SaveAssignments(string)` / `RestoreAssignments()` の 5 ステップを `Unity_RunCommand` 上のリフレクションで順次呼出、すべて例外なし返却。`SaveAssignments(null)` で `Assets/StreamingAssets/runtime-display-selector.json` が `{"Version":1,"Records":[]}` で正しく生成。

### 本書記載との差異 (ドキュメント側の修正候補)

1. **V-2 期待パスが Unity UPM 標準と乖離**
   - 本書 V-2 期待: `Assets/Samples/com.hidano.runtime-display-selector/0.1.0/{Minimal|SplitView|RuntimeSwitching}/` (packageId + Samples~ ディレクトリ名)
   - 実 import 展開先 (Unity UPM 標準): `Assets/Samples/{package.displayName}/{version}/{sample.displayName}/`
     - `Assets/Samples/Runtime Display Selector/0.1.0/Minimal Display Assignment/`
     - `Assets/Samples/Runtime Display Selector/0.1.0/Split View (Multiple Cameras)/`
     - `Assets/Samples/Runtime Display Selector/0.1.0/Runtime Switching (API)/`
   - Unity の `Sample.importPath` は `Application.dataPath/Samples/{package.displayName}/{version}/{sample.displayName}` で固定であり、これは実装側 (Unity 仕様) が正。本書 V-2 「期待結果」第一項目の表記をこの標準形に合わせて修正することを推奨。
2. **V-2 「.gitkeep が展開先には現れない」期待が過剰**
   - 実観測: `Assets/Samples/Runtime Display Selector/0.1.0/Split View (Multiple Cameras)/Scenes/.gitkeep` が展開された。
   - Unity の Sample import は基本的に `Samples~/` 配下のファイルツリーをそのままコピーするため、空ディレクトリ用の `.gitkeep` は通常残る (Sample import に gitignore 相当の自動除外は組み込まれていない)。本書の期待文言は「.gitkeep が展開先に残ることは許容する」または「Samples~/ 内に `.gitkeep` を配置しない運用に切り替える」のいずれかへ整理することを推奨。
3. **V-5 Alpha1 の挙動が RuntimeSwitching/README.md・本書記載と差異**
   - 本書 / `Samples~/RuntimeSwitching/README.md` 期待: 「Camera A を Display 1 へ移動 (FR-02)。Display 0 の Camera A 出力は解除され、Display 1 に Camera A の映像が出る」
   - 実観測: `RuntimeDisplaySelector.AssignCameraToDisplay(camA, 1)` 呼出後、Camera A は Display 0 を保持したまま Display 1 にも送出される構成へ移行 (`[RuntimeDisplaySelector] ミラー送出検知のため中間 RenderTexture を生成しました。... (Camera: 'Camera A', Width: 1920, Height: 1080)` の LogWarning が `MirrorIntermediateManager.EnsureMirrorTexture` (`Runtime/Assignment/MirrorIntermediateManager.cs:108`) → `DisplayAssigner.AssignCamera` (`Runtime/Assignment/DisplayAssigner.cs:222`) → `RuntimeDisplaySelector.AssignCameraToDisplay` (`Runtime/Facade/RuntimeDisplaySelector.cs:817`) のスタックで発火)。
   - これは Facade の `AssignCameraToDisplay` が「Camera を新しい Display に追加するセマンティクス (前 Display アサインを保持)」で実装されているのに対し、サンプル README / 本書が「移動セマンティクス (前 Display アサインを解除)」を期待していることに起因する。**実装側を「移動セマンティクス」に変更するか、サンプル README / 本書 V-5 の期待文言を「ミラー送出 + 中間 RT 生成によりテクスチャモード化される」挙動へ修正するか、いずれかの方向で `entry-point-facade` Req 7.6 / `display-assignment` Req 4.7 / 7.7 と整合させる必要がある**。
4. **V-5 「Display 1 未存在環境での `InvalidDisplayIndexException` 検出」は本セッション環境で発生せず**
   - 本書 V-5 / RuntimeSwitching/README.md は「Display 1 が存在しない環境で Alpha1 押下時に `InvalidDisplayIndexException` が `LogError` として表面化、シーン継続 (entry-point-facade Req 9.5)」を期待。
   - 本セッション環境 (`Display.displays.Length=1`、Display 0 のみ active) でも、初期状態の InitialAssignments で Camera B を `displayIndex=1` にアサインした際および Alpha1 で Camera A を `displayIndex=1` にアサインした際のいずれも `InvalidDisplayIndexException` LogError は発生しなかった。
   - 解釈候補: `display-info-provider` の `MaxDisplayCount` が物理 `Display.displays` ではなく上限値 (例: 8) を返しているため、Facade 側の検証では `displayIndex=1` が valid と扱われ、例外経路に入らない。`Req 9.5` で意図された LogError 経路を再現するには、Facade の displayIndex 検証実装を見直すか、本書 V-5 の「未存在環境」の定義 (例: `Display.displays.Length` ではなく特定の API 拒否条件) を明確化する必要がある。

### 本セッションで未実施 (実機オペレータ必須)
- Package Manager UI の Samples タブ表示・「Import into Project」ボタン物理活性確認 (V-1)
- 受信側アプリ (OBS / TouchDesigner) のセンダー列挙、`RuntimeDisplaySelector_Display_0` / `_Display_1` 映像到達 (V-3 / V-4 / V-5)
- SplitView の左右分割色境界 (青/赤) の視覚確認 (V-4)
- 物理ディスプレイが本当に 1 台のみの環境での `InvalidDisplayIndexException` LogError 経路確認 (V-5)

## 変更履歴

| 日付 | 変更 | 担当 |
| --- | --- | --- |
| 2026-04-26 | 初版。タスク 7.1 によりシナリオ V-1 〜 V-5 の手順と結果欄テンプレートを作成 (Req 1.4 / 1.7 / 2.4 / 3.4 / 4.2 / 4.7) | 自動化セッション |
| 2026-04-26 | 自動化セッション (Unity MCP / Unity 6000.3.10f1) による Editor 内部分検証結果を V-1〜V-5 結果欄に追記。本書記載と Unity 実装挙動の差異 (V-2 期待パス・gitkeep 期待・V-5 Alpha1 ミラー挙動・V-5 InvalidDisplayIndexException 経路) を補遺セクションに整理 | 自動化セッション |
