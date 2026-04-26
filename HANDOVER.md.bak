# セッション引き継ぎノート

## 今回やったこと

- KlakSpout 経由 Spout 送出の OBS 映像なし問題を切り分け・修正
  - 原因: `AddComponent<SpoutSender>()` で .meta 経由の `_resources` default reference が適用されず、`Blitter.Blit` が `resrc.blitShader` を NRE 参照していた
  - 対策: `SpoutResourceProvider` で `SpoutResources` を解決し `KlakSpoutSenderHost` ctor で `SetResources` を呼ぶ
- プロジェクトの Render Pipeline 状態を調査 → URP パッケージは入っているが `m_CustomRenderPipeline` 未設定で **Built-in 動作** と判明
  - `KlakSpout` の `CaptureMethod.Camera` は SRP の `CameraCaptureBridge` 依存で Built-in では何も流れない仕様
  - `BuiltinCameraCaptureProxy` を新規追加し、`camera.targetTexture` 経由で内部 RT に取り込み、SpoutSender は Texture モードで送る経路を確立
- ミラー切替後の Display 1 固まり / 数字キー連打で稀にしか反映されない問題を解決
  - 真因: SpoutSender slot 再生成のたびに native Sender の deregister が render thread 経由でフレーム遅延し OBS 側 handle が古い物に張り付く
  - 対策: `KlakSpoutSenderStore.AssignCamera` / `AssignRenderTexture` を slot reuse に変更 (alive なら in-place で `ApplyCamera` / `ApplyTexture`)
  - `DisplayAssigner` の先行 `Release` 呼び出しも除去 (reuse を阻害していた)
- Demo `RuntimeSwitchingDemo` のキーマップを刷新
  - テンキー1/2 = 送出先選択、数字キー1/2 = 選択中先に Camera をアサイン、Del/Backspace = 解除、S/R = 保存/復元
  - `Update()` を独立 `if` に分離 (else-if 連鎖は同フレーム複数キーを取りこぼす)
  - `Start()` コルーチンに「アサイン 0 件なら cameraA → display 0」フォールバック
- 解像度の統一とユーザー上書き
  - mirror RT を `camera.pixelWidth × pixelHeight` に統一 (旧仕様は `DisplayInfo.Width/Height`)
  - `AssignmentOptions.BroadcastResolution: Vector2Int?` を追加、Facade → 具象 `DisplayAssigner` / `KlakSpoutSenderStore` に直接転送 (`IDisplayAssigner` / `ISpoutSenderStore` 抽象は不変)
- `jp.keijiro.klak.motion@1.1.1` 導入、サンプルシーンの "Scene Content" Cube に `BrownianMotion` を attach
- 上下反転の最終解決
  - `KlakSpout.Blitter._material` が **static キャッシュ** で初回シェーダを永続保持し続けることが判明
  - `SpoutResourceProvider.Get()` で reflection 経由で当該キャッシュを破棄
  - `camera.targetTexture` 方式 + KlakSpout 標準 `Hidden/Klak/Spout/Blit` (V-flip) の組合せで OBS 正立を確認

## 決定事項

- Built-in / SRP の判定は `GraphicsSettings.currentRenderPipeline != null` で実行時分岐 (SRP 有効なら KlakSpout `CaptureMethod.Camera` をそのまま使う)
- Built-in fallback では `camera.targetTexture` を内部 RT に張り替える (CommandBuffer + `BuiltinRenderTextureType.CurrentActive` は scale/offset での V-flip が効かないため不採用)
- SpoutSender 用 `SpoutResources` は `SpoutResourceProvider` でランタイム合成し、`Klak.Spout.Blitter._material` の static キャッシュも同所で破棄する
- Slot は `_slots` 辞書から消えていない限り再生成せず in-place で再構成する (公開 API レベルでの観測可能な挙動は同一)
- mirror RT の解像度は通常 Camera 経路と同じ `camera.pixelWidth × pixelHeight` 既定。`AssignmentOptions.BroadcastResolution` で上書き可 (両成分 > 0 のときのみ有効)
- 解像度上書きや mirror 経路の差し替えは具象 `DisplayAssigner` / `KlakSpoutSenderStore` の追加オーバーロードで実装し、`IDisplayAssigner` / `ISpoutSenderStore` 抽象は破壊しない (Facade 側で `is KlakSpoutSenderStore concrete` cast で振り分け)
- Demo の入力ハンドラは独立 `if` で記述する (else-if は禁止)

## 捨てた選択肢と理由

- **URP 設定をプロジェクトに追加して KlakSpout `CaptureMethod.Camera` を素直に使う案**
  - URP RenderPipelineAsset を作って `GraphicsSettings.currentRenderPipeline` に差せば Camera mode が動くが、利用者の RP 選択を強制することになるため不採用
- **CommandBuffer + `BuiltinRenderTextureType.CurrentActive` + scale/offset V-flip での Built-in 取り込み**
  - `cb.Blit(BuiltinRenderTextureType.CurrentActive, dst, scale, offset)` の scale/offset が `BuiltinRenderTextureType` source に対して反映されないため OBS で上下反転を解消できず、`camera.targetTexture` 方式に切替
- **NoFlipBlit (V-flip 無し) 自前シェーダで KlakSpout Blit を置き換える案**
  - `camera.targetTexture` 経路の内部 RT は Unity Y-up 慣例なので、KlakSpout 標準の V-flip がむしろ正解。NoFlipBlit を入れると OBS 側で逆方向に反転する。Provider はフォールバックとしてシェーダを残しているが、現状は使われない
- **AssignmentOptions の解像度上書きを `IDisplayAssigner` 抽象メソッドに追加する案**
  - 全実装者 (テストモック含む) を破壊するため、具象専用オーバーロード + Facade cast に留めた
- **mirror 中の slot 切替時に `OnCameraUnassigned` で MirrorIntermediateManager の RefCount を整合させる案**
  - 今回のスコープ外。mirror 状態から非 mirror へ片側だけ切替えると RefCount が減算されないリーク経路は残置 (要 follow-up、後述)

## ハマりどころ

- KlakSpout `Blitter._material` が **`static`** で Editor PlayMode 終了/再開や assembly reload を跨いでも残留し、`SetResources` での差し替えが効かない (reflection で破棄が必要)
- Editor の MCP RunCommand で `BindingFlags.Static | BindingFlags.NonPublic` を使う reflection が高頻度で `UNEXPECTED_ERROR: Object reference not set to an instance of an object` で落ちる (具体的な原因不明、Debug.Log + ファイル出力に切替えて回避)
- Unity Editor が play 中のスクリプト編集で `IsCompiling=true` のまま固まることがある。`Stop` → `Play` の手動リセットで復帰
- `Application.runInBackground = false` のままだと Editor フォーカス外で `Time.frameCount` が進まず WaitForEndOfFrame が発火しないため、MCP 経由でのフレーム検証時は明示的に `runInBackground = true` をセット
- `Resources.FindObjectsOfTypeAll` は Object.Destroy 後の deferred 状態のオブジェクトも返す。古い slot との混同に注意
- 旧 `JsonAssignmentStore` の Restore が `Camera B → 0, Camera A → 1` の保存ファイルを毎回ロードしていたため、検証中の InitialAssignments が常に上書きされる現象に遭遇 (state リセット時は明示的 unassign + assign が必要)

## 学び

- KlakSpout の Texture mode blit シェーダは常に V-flip する (Unity Y-up → DX Y-down 変換目的)。`camera.targetTexture` で書き込んだ RT は Y-up 慣例なのでこの V-flip が正しく作用する
- `cb.Blit` の scale/offset は source が `BuiltinRenderTextureType.*` のような特殊 target だと反映されないことがある (Texture オブジェクトを source に取る場合は反映される)
- KlakSpout `SpoutSender._resources` は .meta 経由 default reference で Inspector 追加時のみ自動設定。`AddComponent` には適用されない (README "Scripting Interface" に明記)
- Built-in pipeline 環境では KlakSpout `CaptureMethod.Camera` は無音失敗 (NRE はせず、buffer が空のまま送る)。OBS には source 名だけ表示され映像なしの状態になる
- SpoutSender の native Sender は `IssuePluginEvent` で render thread 経由のフレーム遅延がある。GameObject の destroy → recreate を高速で繰り返すと OBS 側 handle がスタックする

## 次にやること

優先度: 高
- `MirrorIntermediateManager` の RefCount リーク対策。mirror 状態から非 mirror へ片側だけ切替えると `OnCameraUnassigned` が呼ばれず RefCount が残り、`camera.targetTexture` の復元と中間 RT 破棄が走らない経路を整理する
- `/kiro:validate-impl <feature>` を 7 spec 分回して、今回の変更 (Built-in fallback / slot reuse / 解像度上書き / V-flip 対策) が requirements / design に逆流すべき項目を抽出する

優先度: 中
- 既存テスト (`KlakSpoutSenderStoreAssignCameraPlayModeTests` 等) が `captureMethod == Camera` を直接アサート。Built-in fallback 経路では `Texture` になるため、両 RP 対応にテストを書き換える (現状 Built-in での Test Runner 実行は赤になる)
- spec ドキュメント (`spout-sender-integration` design.md / requirements.md / tasks.md) に Built-in fallback / slot reuse / `BroadcastResolution` の項目追記
- README に「Built-in pipeline で動作させる場合は本パッケージが内部で `camera.targetTexture` を使うため対象 Camera は GameView に描画されない」旨を明記

優先度: 低
- パッケージ単体での Spout 受信側サンプル (送出形式の自己検証用) の追加検討
- Demo の操作キーを README に図解で追記

## 関連ファイル

- `RuntimeDisplaySelector/Packages/com.hidano.runtime-display-selector/Runtime/SpoutSenderIntegration/Internal/SpoutResourceProvider.cs` (新規)
- `RuntimeDisplaySelector/Packages/com.hidano.runtime-display-selector/Runtime/SpoutSenderIntegration/Internal/BuiltinCameraCaptureProxy.cs` (新規)
- `RuntimeDisplaySelector/Packages/com.hidano.runtime-display-selector/Runtime/SpoutSenderIntegration/Internal/NoFlipBlit.shader` (新規、現状未使用フォールバック)
- `RuntimeDisplaySelector/Packages/com.hidano.runtime-display-selector/Runtime/SpoutSenderIntegration/Internal/KlakSpoutSenderHost.cs` (`SetResources` 呼び出し追加)
- `RuntimeDisplaySelector/Packages/com.hidano.runtime-display-selector/Runtime/SpoutSenderIntegration/Internal/SpoutSenderSlot.cs` (Built-in fallback 分岐 / `_builtinProxy` 追加 / `ApplyCamera` 解像度上書きオーバーロード)
- `RuntimeDisplaySelector/Packages/com.hidano.runtime-display-selector/Runtime/SpoutSenderIntegration/KlakSpoutSenderStore.cs` (slot reuse / `AssignCamera` 解像度上書きオーバーロード)
- `RuntimeDisplaySelector/Packages/com.hidano.runtime-display-selector/Runtime/Assignment/DisplayAssigner.cs` (mirror 解像度を `camera.pixelWidth × pixelHeight` 統一 / 解像度上書きオーバーロード / 先行 Release 除去)
- `RuntimeDisplaySelector/Packages/com.hidano.runtime-display-selector/Runtime/Facade/AssignmentOptions.cs` (`BroadcastResolution` 追加)
- `RuntimeDisplaySelector/Packages/com.hidano.runtime-display-selector/Runtime/Facade/RuntimeDisplaySelector.cs` (options 経由で具象に解像度上書き転送)
- `RuntimeDisplaySelector/Packages/com.hidano.runtime-display-selector/Samples~/RuntimeSwitching/Scripts/RuntimeSwitchingDemo.cs` (キーマップ刷新 / Start フォールバック / `if` 分離)
- `RuntimeDisplaySelector/Packages/com.hidano.runtime-display-selector/Samples~/RuntimeSwitching/Scenes/RuntimeSwitching.unity` (BrownianMotion 追加)
- `RuntimeDisplaySelector/Assets/Samples/Runtime Display Selector/0.1.0/Runtime Switching (API)/Scripts/RuntimeSwitchingDemo.cs` (上記同期)
- `RuntimeDisplaySelector/Assets/Samples/Runtime Display Selector/0.1.0/Runtime Switching (API)/Scenes/RuntimeSwitching.unity` (BrownianMotion 追加)
- `RuntimeDisplaySelector/Packages/manifest.json` (`jp.keijiro.klak.motion@1.1.1` 追加)
