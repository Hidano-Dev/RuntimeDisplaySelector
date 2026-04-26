# Requirements Document

## Project Description (Input)
RuntimeDisplaySelector パッケージの Spout 送信機能を実装する。`package-foundation` spec で定義された `ISpoutSenderStore` インターフェースに対する具象実装を提供し、KlakSpout (`jp.keijiro.klak.spout` 2.0.6 以上) を薄くラップする。

含める範囲:
- KlakSpout の Camera 送信モードと Texture 送信モードを `ISpoutSenderStore` の契約に合わせて抽象化するラッパー (例: `KlakSpoutSenderStore`)
- Spout センダー名の命名規約 (`SenderNamingPolicy` を用いたプリフィックス + 論理ディスプレイ番号テンプレートの適用)
- Spout センダーのライフサイクル管理 (生成 / 差し替え / 解放)
- Editor Play Mode と Standalone ビルドで同一挙動 (FR-16)
- KlakSpout 固有型を公開 API 上に漏らさない抽象境界の遵守 (package-foundation Req 5.5)
- KlakSpout の制約に準拠したフォーマット対応 (R8G8B8A8 UNorm, アルファ扱い; FR-15)
- Spout 送信のパフォーマンス要件 (1 センダーあたり GPU テクスチャコピー 1 回分、CPU 負荷ほぼゼロ) の担保方針

含めない範囲:
- Camera / RenderTexture を論理ディスプレイ番号にアサインするユーザー向け API (display-assignment spec の責務)
- ViewportRect 上書きによる分割表示の振る舞い (display-assignment spec の責務)
- Spout 受信側アプリケーション (OBS / TouchDesigner) の設定
- NDI 等、代替伝送方式の実装 (ただし抽象境界は package-foundation Req 5 で確保済み)
- Unity の Game View モード (FR-15 により非対応)

関連する親要求定義書: `Docs/runtime-display-selector-requirements.md` の FR-04 (命名規約), FR-14 (Spout 送信実装方針、KlakSpout 案 A 採用), FR-15 (送信モード), FR-16 (Editor / Standalone 同一挙動), 6.2 パフォーマンス, 6.5 ライセンス・依存関係。
依存する spec: `package-foundation` (`ISpoutSenderStore`, `SenderNamingPolicy` の抽象定義)。

## Introduction
本 spec は RuntimeDisplaySelector パッケージにおける Spout 送信機能の具象実装を整備する。`package-foundation` spec で定義された `ISpoutSenderStore` 抽象に対する最初の具象実装として、`jp.keijiro.klak.spout` 2.0.6 以上を薄くラップする `KlakSpoutSenderStore` (具象クラス名は設計フェーズで確定) を提供する。本 spec の主題は以下の 5 点である。

1. KlakSpout を案 A として採用 (FR-14) しつつ、KlakSpout 固有型を一切公開 API に漏らさない抽象境界の遵守
2. Camera モードと Texture モードの両方 (FR-15) を `ISpoutSenderStore` 契約に沿って提供すること
3. 論理ディスプレイ番号 → センダー名の命名規約 (FR-04) を `SenderNamingPolicy` 経由で適用すること
4. Editor Play Mode と Standalone で同一挙動 (FR-16) を保つこと
5. パフォーマンス要件 (6.2: GPU コピー 1 回分 / CPU 負荷ほぼゼロ) を満たすこと

本ドキュメントにおけるシステム主語は原則として "Spout Sender Integration" (spec が提供する機能全体) と "KlakSpout Sender Store" (本 spec で追加する具象型) を使い分ける。前者はスコープ境界や成果物全体に関わる要件、後者は具象実装の振る舞いに関わる要件で用いる。EARS の構文要素 (`When` / `If` / `While` / `Where` / `The [system] shall`) は英語を維持し、可変部分 (イベント・条件・応答) のみ日本語化する。

## Boundary Context
- **In scope**:
  - `ISpoutSenderStore` の具象実装 (KlakSpout ラッパー) の提供
  - Camera 入力からの Spout 送信 (KlakSpout の Camera 送信モード利用)
  - RenderTexture 入力からの Spout 送信 (KlakSpout の Texture 送信モード利用)
  - 論理ディスプレイ番号からセンダー名を生成する際の `SenderNamingPolicy` の適用
  - センダーのライフサイクル管理 (生成・再アサイン時の差し替え・解放)
  - Editor Play Mode と Standalone ビルドで同一挙動の担保
  - KlakSpout 固有型 (`Klak.Spout.SpoutSender` 等) を公開 API に漏らさない抽象境界の維持
  - KlakSpout の送信フォーマット制約 (R8G8B8A8 UNorm、アルファ扱いは URP の Alpha Output と組み合わせ) の遵守
  - 固有例外型 `SpoutSenderCreationException` の公開
- **Out of scope**:
  - Camera / RenderTexture を論理ディスプレイ番号にアサインするユーザー向け API (`display-assignment` spec の責務)
  - ViewportRect 上書きによる分割表示の振る舞い (`display-assignment` spec の責務)
  - Spout 受信側アプリケーション (OBS Studio / TouchDesigner) の設定および受信手順ドキュメント (`samples-and-docs` spec の責務)
  - NDI など代替伝送方式の具象実装 (抽象境界は `package-foundation` Req 5 で確保済み)
  - Unity Game View モードによる送信 (FR-15 により非対応)
  - Spout センダー名衝突検知やインタラクティブなリネーム UX (将来の検討事項)
- **Adjacent expectations**:
  - `package-foundation` spec が `ISpoutSenderStore` / `SenderNamingPolicy` / `DisplayInfo` 等の抽象を Runtime アセンブリに配置している
  - `jp.keijiro.klak.spout` 2.0.6 以上が Keijiro scoped registry 経由で取得可能である (`Packages/manifest.json` への scoped registry 追加はユーザー責任)
  - `display-assignment` spec が本 spec の `ISpoutSenderStore` 具象実装を注入して利用する
  - `entry-point-facade` spec の Facade MonoBehaviour が本 spec の具象型を `Awake()` で `new` する (D-8)
  - 実行環境は Windows Standalone (x86 / x64) または Unity Editor Play Mode であり、Graphics API は Direct3D 11 / 12 である

## Open Questions and Decisions (Dig)

| ID | トピック | 決定 | 根拠 | リスク |
| --- | --- | --- | --- | --- |
| D-1 | `SpoutSender` (KlakSpout MonoBehaviour) を attach する GameObject | 具象 `ISpoutSenderStore` 実装 (KlakSpout ラッパー) が自身で「論理ディスプレイ番号ごとに独立した GameObject」を内部生成し、そこに `SpoutSender` を attach する (D-1 Round 2 で訂正確定)。entry-point-facade の GameObject には attach しない | 具象クラスが attach 先を外部依存とせず自己完結することで、テスト容易性と副作用局在が両立する。Hierarchy 上にはラッパーが作る GameObject のみが現れる (見える運用方針) | 中: 生成 GameObject のシーンライフサイクル / 親子関係 / 解放タイミングを明確化する必要 |
| D-2 | センダー生成失敗の扱い | エラーログを出しつつ、アサイン操作から例外を抜けて呼び出し元に伝播 (fail fast) | 失敗を早期検知し、ゾンビセンダー化を避ける。アプリ側で try/catch により個別ディスプレイ単位のフォールバックを実装できる | 中: Req 3.4 / Req 4.3 / Req 5.6 / Req 6.5 の例外扱いを整合させる必要あり |
| D-3 | 同一 Camera / RenderTexture の複数論理番号への並行アサイン (ミラー送出) | 許可。異なるセンダー名で同一ソースが 2 以上のセンダーから同時送出される | ライブイベント現場の「同じメイン映像を複数スクリーンに出す」要件に直結。GPU コピーが台数分増えるがパフォーマンス要件の範囲内 | 低: 内部管理で「同じ Camera に複数の SpoutSender コンポーネント」が必要となる設計が追加 |
| D-4 | 生成失敗時の例外型 | 固有例外型 `SpoutSenderCreationException : Exception` を Runtime 公開型として導入。`InnerException` に KlakSpout / Win32 側の原因を格納 | 呼び出し側が Spout 固有の失敗のみを narrow catch できる。Req 2 の抽象境界 (KlakSpout 型を漏らさない) を保ちつつ原因情報を伝播可能 | 低 |
| D-5 | 複数 SpoutSender コンポーネントの配置 | 論理ディスプレイ番号ごとに独立した GameObject を生成し、1 GO = 1 SpoutSender の原則で管理。ミラー送出時は同一 Camera を参照する独立 GameObject を複数作る | D-1 修正版と整合。KlakSpout の `DisallowMultipleComponent` 有無に依存しないため将来の KlakSpout 仕様変更にも頑健 | 低 |
| D-6 | 生成 GameObject のシーンライフサイクル | 生成直後に `DontDestroyOnLoad` へ移動し、シーンロードを跨いで維持。Store の `Dispose` または明示解放で初めて破棄される | シーン切替時に Spout センダーが途切れない。受信側アプリのフレームドロップを最小化し、ライブ用途に適合 | 低: ユーザーが手動で生成 GO を削除した場合のフォールバックはベストエフォート |
| D-7 | 別プロセスとのセンダー名衝突検知 | 検知しない。KlakSpout / Spout ネイティブ層の振る舞い (内部で自動的にサフィックス付与される可能性) に委ねる。衝突回避責務は `SenderNamingPolicy` (FR-04) を通じて利用側に委譲 | 過剰反応を避け、複数 Unity アプリ同時起動ケースに柔軟対応。FR-04 の「プリフィックスを上書き可能」方針と整合 | 低: デバッグ時は受信側アプリのログで確認する運用ガイドを samples-and-docs に記載 |
| D-8 | 具象クラス `KlakSpoutSenderStore` の構築責務 | entry-point-facade の Facade MonoBehaviour が `Awake()` で自動的に `new KlakSpoutSenderStore()` する。利用者は Prefab を配置するだけで構築は意識不要 | Req 10 のピュア C# 原則を保ちつつ、API 利用者の認知負荷を最小化。EditMode テストでは Facade を介さず `new` できる | 低: entry-point-facade spec が本 spec の具象型を知る必要があり、結合が発生するが、許容範囲 |
| D-9 | Built-in Render Pipeline 環境での Camera 入力フォールバック | `GraphicsSettings.currentRenderPipeline == null` (= Built-in pipeline 有効) のとき、KlakSpout `CaptureMethod.Camera` は `CameraCaptureBridge` 依存により無音失敗する。本 spec は当該環境で `BuiltinCameraCaptureProxy` (Internal) を介して `camera.targetTexture` を内部 RT に張り替え、`CaptureMethod.Texture` モードで送出する。SRP 有効時は従来どおり `CaptureMethod.Camera` を直接利用する | URP 設定をプロジェクトに強制する選択肢は不採用。Built-in / SRP 両環境で動作する spec を維持しつつ、KlakSpout の SRP 依存を本ラッパー層で吸収する | 中: Req 8.4 の「入力 Camera プロパティ副作用禁止」から逸脱する。Proxy 生存中は `targetTexture` を書き換え、`Dispose` 時に退避値へ復元する契約 (Amendment A1) で吸収する |
| D-10 | Slot reuse による in-place 再構成 | 既存 `SpoutSenderSlot` の `KlakSpoutSenderHost` が alive な場合、Camera ↔ Texture / 同モード再アサインのいずれにおいても GameObject + `Klak.Spout.SpoutSender` (native Sender 含む) を破棄せず保持し、`ApplyCamera` / `ApplyTexture` で `captureMethod` / `sourceCamera` / `sourceTexture` / `spoutName` を書き換える。fake-null 検出時のみ recovery 経路で破棄 → 再生成する | SpoutSender GameObject の destroy/recreate サイクルは KlakSpout/Spout ネイティブ層で `IssuePluginEvent` 経由のフレーム遅延を伴い、OBS 等の受信側で Spout source ハンドルが古い方に張り付き新フレームが届かなくなる症状が観測されたため、native Sender の継続使用が必須となった | 中: Req 3.6 / 4.5 / 4.6 / 5.2 の「旧解放 → 新生成」原則から逸脱する。利用者から観測可能な状態 (`Contains` 真、`captureMethod` / 入力ソース / `spoutName` の切替後値、内部 GO 数) は in-place でも同一に保つ契約 (Amendment A2) で吸収する |
| D-11 | `AssignmentOptions.BroadcastResolution` の具象固有オーバーロード公開 | 具象 `KlakSpoutSenderStore` は `ISpoutSenderStore` 契約に存在しない `AssignCamera(int displayIndex, string senderName, Camera camera, Vector2Int? broadcastResolution)` を `public` で追加する。Facade (`RuntimeDisplaySelector` MonoBehaviour) は `AssignmentOptions.BroadcastResolution` を `is KlakSpoutSenderStore concreteStore` cast で振り分け、当該オーバーロードへ転送する。`ISpoutSenderStore` / `IDisplayAssigner` 抽象は破壊しない | mirror 中間 RT および Built-in fallback 取り込み RT の解像度を、ユーザーが既定の `camera.pixelWidth × pixelHeight` から上書きしたいケース (例: 物理ディスプレイ非接続時の固定解像度送出) に対応するため、抽象に新規メソッドを追加せず具象拡張点として実装した | 中: Req 2.6 の「契約外公開メンバ追加禁止 (例外型のみ許容)」から逸脱する。具象固有オーバーロードは Facade からのみ呼ばれる「Adapter 拡張ポイント」とし、ISpoutSenderStore を直接利用するコードからは見えない契約 (Amendment A3) で吸収する |
| D-12 | `SpoutResources` 自動解決および `Klak.Spout.Blitter._material` キャッシュ破棄 | `Internal/SpoutResourceProvider` を追加し、`KlakSpoutSenderHost` ctor で `sender.SetResources(SpoutResources)` を呼ぶ。Provider は `Klak.Spout.Blitter._material` static フィールドを reflection 経由で破棄する補助処理も担う | (a) `AddComponent<SpoutSender>` は `_resources` フィールドの .meta 経由 default reference を Inspector 配置時のみ自動設定する仕様で、ランタイム生成では `null` のまま `Blitter.Blit` 経路で NRE を引き起こす (KlakSpout README "Scripting Interface" に明記)。(b) `Klak.Spout.Blitter._material` は `static` キャッシュで PlayMode 反復・assembly reload を跨いで残留し、`SetResources` 経由のシェーダ差し替えが効かない事象が観測された。両 KlakSpout 既知制約をラッパー層で吸収する必要があった | 中: Req 1.3 の「thin wrapper (KlakSpout 型 + 論理番号対応付けのみ)」を超えて KlakSpout 内部実装 (`_material` private static フィールド) に reflection で踏み込むため、KlakSpout のメジャーバージョン更新で破壊される可能性あり。Revalidation Triggers (design.md) に追記する (Amendment A4) |
| D-13 | mirror 中間 RT および Built-in fallback 取り込み RT の既定解像度 | Camera 入力経路の取り込み RT (Built-in fallback) およびミラー送出時の中間 RT は、既定で対象 Camera の `pixelWidth × pixelHeight` を採用する。`AssignmentOptions.BroadcastResolution` (D-11) で上書き可能 | 旧仕様では `DisplayInfo.Width/Height` を採用していたが、物理ディスプレイ未接続環境や仮想ディスプレイ時に意図しない解像度になる問題が発生。通常 Camera 経路と挙動を統一し、利用者の解像度上書きは D-11 のオーバーロードに集約する | 低: Req 8 / Req 9 系で言及される「送信解像度」は具体値を規定していないため意味的逸脱は小さいが、display-assignment spec 側の mirror 中間 RT 解像度仕様も同期更新が必要 (Amendment A5) |

## Hardening Amendments (Post-Implementation)

本セクションは tasks.md 完了後に発生した実装現場の発見事項に基づき、上記 D-9 〜 D-13 を Acceptance Criteria 側へ橋渡しするための例外条項 (Amendments) を集約する。各 Amendment は対応する D-ID を引き、原文の Acceptance Criteria を打ち消すのではなく許容条件付きで補強する。実装と spec を一致させるための差分追記であり、本 spec の Goal / Non-Goal は不変である。

### Amendment A1: Built-in Render Pipeline フォールバック (D-9)

**影響 Req**: 3.1, 4.1, 8.4, 9.1, 9.2

- **Req 3.1 補強**: `When the KlakSpout Sender Store が Camera 入力と論理ディスプレイ番号を受け取る` 時点で `GraphicsSettings.currentRenderPipeline == null` (Built-in pipeline 有効) であれば、`CaptureMethod.Camera` の代替経路として `BuiltinCameraCaptureProxy` (Internal) を構築し、`camera.targetTexture` を内部取り込み RT に張り替えた上で `CaptureMethod.Texture` モードで送出してよい。SRP 有効時は従前どおり `CaptureMethod.Camera` を直接利用する。
- **Req 4.1 補強**: 上記 Built-in fallback 経路で生成される内部取り込み RT を介した送出も `CaptureMethod.Texture` モードでの送出として Req 4.1 の責務範囲に含める (利用者が直接 RenderTexture を渡したケースと挙動は等価)。
- **Req 8.4 例外**: Built-in fallback 経路では `BuiltinCameraCaptureProxy` 生存期間中に限り、入力 `Camera.targetTexture` を内部取り込み RT に書き換えてよい。Proxy `Dispose` 時 (= 当該論理番号の Release / 異 Camera への再アサイン / Store の `Dispose`) に、Proxy 構築前の `targetTexture` 値を退避値から復元しなければならない。`allowHDR` / `cameraType` / `rect` の書き換えは引き続き禁止する。
- **Req 9.1 / 9.2 例外**: Built-in fallback 経路では「対象 Camera の通常描画 (Camera → 取り込み RT) + KlakSpout 標準 V-flip Blit (取り込み RT → Spout 共有テクスチャ)」の 2 段構成となり、SRP 経路の「1 GPU テクスチャコピー相当」より 1 段多い GPU コストを許容する。CPU 読み戻しは引き続き行わない (Req 9.1)。

### Amendment A2: Slot reuse による in-place 再構成 (D-10)

**影響 Req**: 3.6, 4.5, 4.6, 5.2

- **共通条件**: 既存 `SpoutSenderSlot` の `KlakSpoutSenderHost.IsAlive == true` のとき、以下の操作はいずれも GameObject + `Klak.Spout.SpoutSender` を破棄せず維持し、`captureMethod` / `sourceCamera` / `sourceTexture` / `spoutName` のプロパティ書き換えのみで再構成してよい:
  - 同一論理番号への異 Camera 再アサイン (Req 3.6)
  - 同一論理番号への異 RenderTexture 再アサイン (Req 4.5)
  - 同一論理番号への Camera ↔ Texture モード切替 (Req 4.6)
  - 既存スロット差し替え時の旧リソース解放 (Req 5.2)
- **Recovery 経路**: `KlakSpoutSenderHost.IsAlive == false` (= ユーザー手動削除等で fake-null 検出) のときは Req 5.9 の recovery 経路に分岐し、辞書エントリを除去して新規生成する。
- **観測等価性**: 利用者から観測可能な以下の状態は in-place 経路と「旧解放 → 新生成」経路で同一でなければならない:
  - `ISpoutSenderStore.Contains(displayIndex)` の戻り値
  - 新モード適用後の `captureMethod` / `sourceCamera|sourceTexture` / `spoutName` の値 (KlakSpout 側のプロパティとして観測した値)
  - 内部管理 GameObject の数 (1 論理番号あたり 1 個)
  - Hierarchy 残留状態 (Req 5.7 の不変)
- **根拠の記録**: 本 Amendment は SpoutSender GameObject の destroy/recreate サイクルが OBS 等受信側の Spout source ハンドル張り付きを誘発する観測 (HANDOVER 記載) を回避するためのもの。in-place 再構成中の中間状態が `IssuePluginEvent` フレーム遅延を跨いで露出しないよう、プロパティ書き換え順序は実装フェーズで「`captureMethod` 切替 → 入力ソース反映 → `spoutName` 反映」に固定する。

### Amendment A3: `BroadcastResolution` 具象固有オーバーロード (D-11)

**影響 Req**: 2.6

- **Req 2.6 例外**: 具象 `KlakSpoutSenderStore` は `ISpoutSenderStore` 契約に属さない以下のオーバーロードを `public` で公開してよい:
  - `void AssignCamera(int displayIndex, string senderName, Camera camera, Vector2Int? broadcastResolution)`
- **利用契約**: 当該オーバーロードは Facade (`Hidano.RuntimeDisplaySelector.RuntimeDisplaySelector` MonoBehaviour) からのみ呼ばれる「Adapter 拡張ポイント」と位置付ける。`ISpoutSenderStore` インターフェース型のみで本 Store を扱う利用者からは観測できず、抽象境界 (Req 2.1 / 2.5) は維持される。
- **将来の差し替え**: NDI 等の代替伝送方式具象に切り替える際、当該具象が `BroadcastResolution` 同等の機能を提供できない場合は Facade 側で no-op に縮退する (Facade は cast 失敗時に `broadcastResolution` 引数を捨てて契約内シグネチャで呼び出す)。`ISpoutSenderStore` 抽象に当該機能を昇格させる判断は、3 件以上の具象が同等機能を必要とした時点で別 spec で扱う。
- **動作**: `broadcastResolution` の各成分が `> 0` のときに限り上書き解像度として採用し、それ以外は対象 `Camera` の `pixelWidth × pixelHeight` を採用する (D-13 / Amendment A5 と整合)。

### Amendment A4: `SpoutResources` 自動解決と `Blitter._material` キャッシュ破棄 (D-12)

**影響 Req**: 1.3, 2.2

- **Req 1.3 例外**: 「thin wrapper で KlakSpout 型 + 論理番号対応付けの責務のみ」の原則に対し、本ラッパー層は KlakSpout 既知の以下 2 制約を吸収する責務を追加して持つ:
  - (a) `AddComponent<Klak.Spout.SpoutSender>` で生成された `SpoutSender` の `_resources` フィールドが `null` のまま残る制約 (.meta 経由 default reference は Inspector 配置時のみ自動適用される、KlakSpout README "Scripting Interface" に明記)。本 spec は `Internal/SpoutResourceProvider` が Runtime に `Klak.Spout.SpoutResources` を合成して `KlakSpoutSenderHost` ctor で `sender.SetResources(...)` を呼ぶことで吸収する。
  - (b) `Klak.Spout.Blitter._material` の `static` キャッシュが PlayMode 反復・assembly reload を跨いで残留し、`SetResources` 経由のシェーダ差し替えが効かない事象。本 spec は `SpoutResourceProvider.Get()` 内で当該 `static` フィールドを reflection 経由で破棄して吸収する。
- **Req 2.2 補強**: 上記 (a) (b) はいずれも `Internal/` 配下の型で完結し、`Klak.Spout` 型および reflection アクセスは `internal` 実装詳細にとどまる。公開 API への露出はない。
- **メンテナンス**: KlakSpout のメジャーバージョン更新時は `_material` フィールドの存在および private static アクセス可能性を再検証する (design.md `## Architecture` § Revalidation Triggers に追記)。

### Amendment A5: mirror 中間 RT および Built-in fallback 取り込み RT の既定解像度 (D-13)

**影響 Req**: 8 / 9 系 (具体値規定なしのため Acceptance Criteria 直接修正は不要)

- **既定値の固定**: 本 spec の Camera 入力経路 (Built-in fallback / SRP `CaptureMethod.Camera` のいずれも) における取り込み RT、および display-assignment spec が確保する mirror 中間 RT は、既定で対象 `Camera.pixelWidth × Camera.pixelHeight` を採用する (両成分 `> 0` を保証)。
- **上書き経路**: `AssignmentOptions.BroadcastResolution` (`Vector2Int?`) を Facade 経由で渡すことで上書き可能 (D-11 / Amendment A3)。両成分 `> 0` のときのみ採用する。
- **派生影響**: display-assignment spec の mirror RT 解像度仕様 (旧 `DisplayInfo.Width/Height`) は本 Amendment で `camera.pixelWidth × pixelHeight` 既定 + `BroadcastResolution` 上書きへ更新する。display-assignment spec 側の requirements / design 同期は当該 spec の責務とし、本 spec はクロス参照のみ持つ。

## Requirements

### Requirement 1: KlakSpout 依存ラッパーの提供 (FR-14 案 A の採用)
**Objective:** As a RuntimeDisplaySelector パッケージを利用する開発者, I want KlakSpout 2.0.6 以上を薄くラップした `ISpoutSenderStore` 具象実装, so that 親要求定義書 FR-14 で採用された案 A (KlakSpout 依存) の Spout 送信機能を破壊的変更なしで利用できる。

**Traceability:** 親要求定義書 FR-14 / 6.5 / package-foundation Req 5 / package-foundation Req 1.5。

#### Acceptance Criteria
1. The Spout Sender Integration shall provide a concrete implementation of `ISpoutSenderStore` (以下「KlakSpout Sender Store」) in the Runtime assembly of `com.hidano.runtime-display-selector`.
2. The KlakSpout Sender Store shall depend on `jp.keijiro.klak.spout` バージョン `2.0.6` 以上 を介して Spout 送信を行う。
3. The KlakSpout Sender Store shall be implemented as a thin wrapper で、KlakSpout 型 (例: `Klak.Spout.SpoutSender`) および論理ディスプレイ番号とセンダーの対応付けの責務のみを負う。ただし KlakSpout 既知の制約 (`AddComponent` 時の `_resources` 未設定 / `Blitter._material` static キャッシュ残留) を吸収するための補助処理は Internal 実装詳細として許容する (D-12 / Amendment A4)。
4. The Spout Sender Integration shall not include 案 B 相当 (内製 Spout トランスポート実装) を本 spec の範囲で提供しない (将来の内製実装への切替は `ISpoutSenderStore` 抽象境界を通じて行う)。
5. If `jp.keijiro.klak.spout` の依存解決に失敗した場合, then the Spout Sender Integration shall surface the failure as コンパイル時エラー または Package Manager による明示的な解決失敗として扱い、ランタイム送信を開始しない。

### Requirement 2: 抽象境界の遵守 (KlakSpout 固有型の漏出禁止)
**Objective:** As 将来 NDI 等の代替伝送方式への切替や内製実装への差し替えを行いたい開発者, I want KlakSpout 固有型が公開 API 面に一切露出していない抽象境界, so that `ISpoutSenderStore` 利用側コードを破壊的変更なしで別実装へ差し替えられる。

**Traceability:** package-foundation Req 5.5 / 親要求定義書 6.3 保守性・拡張性。

#### Acceptance Criteria
1. The KlakSpout Sender Store shall not expose any `Klak.Spout` 名前空間の型 (例: `Klak.Spout.SpoutSender`, `Klak.Spout.CaptureMethod`) を public API (public メソッドのシグネチャ、プロパティ、戻り値、フィールド、イベント引数のいずれにも) に含めない。
2. The KlakSpout Sender Store shall confine any reference to `Klak.Spout` 名前空間の型を `private` または `internal` アクセスレベルの実装詳細のみとする。
3. Where KlakSpout の内部状態 (例: 既存 `SpoutSender` コンポーネント) を外部から参照する必要が生じた場合, the KlakSpout Sender Store shall expose the capability を本パッケージの Runtime 型 (例: `DisplayInfo` や本 spec で追加する情報レコード) に写し替えてから公開する。
4. If 本 spec が追加するいずれかの public API に `Klak.Spout` 名前空間の型が現れている, then the Spout Sender Integration shall be considered non-conforming and shall be rejected in レビュー。
5. The KlakSpout Sender Store shall implement all public operations のシグネチャを `package-foundation` Req 5 が定義する `ISpoutSenderStore` 契約の範囲内にとどめる。
6. The Spout Sender Integration shall not add public 型 / メソッドを `ISpoutSenderStore` 契約外に追加しない (例外型 `SpoutSenderCreationException` のような本 spec で明示導入する公開型、および D-11 / Amendment A3 で承認された具象固有オーバーロード `KlakSpoutSenderStore.AssignCamera(int, string, Camera, Vector2Int?)` は許容する。後者は Facade からのみ呼ばれる Adapter 拡張ポイントとし、`ISpoutSenderStore` インターフェース型で扱う利用者からは観測できない契約とする)。

### Requirement 3: Camera モード送信 (FR-15)
**Objective:** As 論理ディスプレイ番号に `Camera` の描画結果を送出したい開発者, I want `ISpoutSenderStore` に対する Camera 入力の具象実装, so that 親要求定義書 FR-02 / FR-15 に従い Camera の描画結果を対応する Spout センダーへ GPU 直結で送出できる。

**Traceability:** 親要求定義書 FR-02 / FR-15 / 6.2 / D-1 / D-3 / D-5 / D-6。

#### Acceptance Criteria
1. When the KlakSpout Sender Store が Camera 入力と論理ディスプレイ番号を受け取る, the KlakSpout Sender Store shall KlakSpout の Camera 送信モード (`CaptureMethod.Camera` 相当) を用いて対応する Spout センダーを生成または更新する。ただし `GraphicsSettings.currentRenderPipeline == null` (Built-in pipeline 有効) のときは D-9 / Amendment A1 に基づき、`BuiltinCameraCaptureProxy` 経由で `camera.targetTexture` を内部取り込み RT に張り替えた上で `CaptureMethod.Texture` モード送出にフォールバックする (利用者から観測する論理動作は同一)。
2. When the KlakSpout Sender Store が Camera モードのセンダーを生成する, the KlakSpout Sender Store shall 内部管理 GameObject を論理ディスプレイ番号ごとに 1 つ生成し、その GameObject に 1 つだけ `SpoutSender` コンポーネントを attach する (1 GO = 1 SpoutSender 原則、D-1 / D-5)。ユーザーの `Camera` GameObject へは attach しない。
3. When the KlakSpout Sender Store が 内部管理 GameObject を生成する, the KlakSpout Sender Store shall 生成直後にその GameObject を `DontDestroyOnLoad` へ移動し、シーンロードを跨いで維持する (D-6)。
4. While a Camera が指定論理ディスプレイ番号にアサインされている, the KlakSpout Sender Store shall ensure the Camera の描画結果が毎フレーム対応する Spout センダーへ送出される状態を維持する。
5. If 受け取った Camera が `null` である, then the KlakSpout Sender Store shall reject the operation by throwing `ArgumentNullException` (もしくは `ISpoutSenderStore` 契約が規定する同等のエラー通知)。
6. When 同じ論理ディスプレイ番号に対して 異なる Camera を再アサインする要求が入る, the KlakSpout Sender Store shall Requirement 5 に従って既存の Camera モードセンダーを解放してから、新しい Camera 入力に対応するセンダーへ差し替える。ただし既存スロットの `KlakSpoutSenderHost.IsAlive == true` のときは D-10 / Amendment A2 に基づき GameObject および native `SpoutSender` を破棄せず in-place でプロパティ書き換え (`captureMethod` / `sourceCamera` / `spoutName`) のみで再構成してよい (観測等価性を維持する条件下で許容)。
7. When 同一の `Camera` インスタンスが 2 以上の異なる論理ディスプレイ番号に並行してアサインされる (ミラー送出、D-3), the KlakSpout Sender Store shall 論理番号ごとに独立した内部管理 GameObject と独立した `SpoutSender` コンポーネントを生成し、`SenderNamingPolicy` で決定される異なるセンダー名で同時送出する。
8. If KlakSpout の `SpoutSender` 生成または初期化が失敗した場合, then the KlakSpout Sender Store shall throw a `SpoutSenderCreationException` (Requirement 12、D-2 / D-4) whose `InnerException` に KlakSpout / Win32 側の原因を格納し、呼び出し元に伝播させる (fail fast)。
9. If KlakSpout の `SpoutSender` 生成または初期化が失敗した場合, then the KlakSpout Sender Store shall additionally `Debug.LogError` で原因 (論理ディスプレイ番号、センダー名、内部例外の要約) を記録する。

### Requirement 4: Texture モード送信 (FR-15)
**Objective:** As 論理ディスプレイ番号に `RenderTexture` の内容を送出したい開発者, I want `ISpoutSenderStore` に対する RenderTexture 入力の具象実装, so that 親要求定義書 FR-03 / FR-15 に従い任意の RenderTexture (ポストエフェクト合成済み、オフスクリーンレンダ先等) を Spout センダーへ送出できる。

**Traceability:** 親要求定義書 FR-03 / FR-15 / 6.2 / D-3 / D-5 / D-6。

#### Acceptance Criteria
1. When the KlakSpout Sender Store が RenderTexture 入力と論理ディスプレイ番号を受け取る, the KlakSpout Sender Store shall KlakSpout の Texture 送信モード (`CaptureMethod.Texture` 相当) を用いて対応する Spout センダーを生成または更新する。本契約は Camera 入力に対する Built-in fallback 経路 (D-9 / Amendment A1) で生成される内部取り込み RT 経由の送出も含み、利用者から観測する Texture モード送出と同一に扱う。
2. When the KlakSpout Sender Store が Texture モードのセンダーを生成する, the KlakSpout Sender Store shall 内部管理 GameObject を論理ディスプレイ番号ごとに 1 つ生成し、`SpoutSender` を 1 つだけ attach した上で `DontDestroyOnLoad` に移動する (Requirement 3.2 / 3.3 と同一の配置規則)。
3. While a RenderTexture が指定論理ディスプレイ番号にアサインされている, the KlakSpout Sender Store shall ensure the RenderTexture の内容が毎フレーム対応する Spout センダーへ送出される状態を維持する。
4. If 受け取った RenderTexture が `null` である, then the KlakSpout Sender Store shall reject the operation by throwing `ArgumentNullException` (もしくは `ISpoutSenderStore` 契約が規定する同等のエラー通知)。
5. When 同じ論理ディスプレイ番号に対して 異なる RenderTexture を再アサインする要求が入る, the KlakSpout Sender Store shall Requirement 5 に従って既存の Texture モードセンダーを解放し、新しい RenderTexture 入力に対応するセンダーへ差し替える。ただし既存スロットの `KlakSpoutSenderHost.IsAlive == true` のときは D-10 / Amendment A2 に基づき in-place でプロパティ書き換え (`sourceTexture` / `spoutName`) のみで再構成してよい。
6. When 同じ論理ディスプレイ番号に対して Camera モードから Texture モードへ (または逆へ) 切り替える要求が入る, the KlakSpout Sender Store shall 従前のセンダーを完全に解放してから新しいモードのセンダーを生成する。ただし既存スロットの `KlakSpoutSenderHost.IsAlive == true` のときは D-10 / Amendment A2 に基づき in-place で `captureMethod` 切替 + 入力ソース切替 + `spoutName` 反映の書き換えのみで再構成してよい (観測等価性を維持する条件下で許容)。
7. The Spout Sender Integration shall not use KlakSpout の Game View 送信モード from any public entry point (本 spec の範囲外; FR-15)。
8. When 同一の `RenderTexture` インスタンスが 2 以上の異なる論理ディスプレイ番号に並行してアサインされる (ミラー送出、D-3), the KlakSpout Sender Store shall 論理番号ごとに独立した内部管理 GameObject と独立した `SpoutSender` コンポーネントを生成し、異なるセンダー名で同時送出する。
9. If KlakSpout の Texture モード `SpoutSender` 生成または初期化が失敗した場合, then the KlakSpout Sender Store shall throw a `SpoutSenderCreationException` (Requirement 12、D-2 / D-4) whose `InnerException` に原因を格納し、呼び出し元に伝播させる (fail fast)。
10. If KlakSpout の Texture モード `SpoutSender` 生成または初期化が失敗した場合, then the KlakSpout Sender Store shall additionally `Debug.LogError` で原因 (論理ディスプレイ番号、センダー名、内部例外の要約) を記録する。

### Requirement 5: センダーライフサイクル管理 (`package-foundation` Req 5 の契約履行)
**Objective:** As 再アサインや終了処理時にセンダーリソースが確実に解放されることを期待する開発者, I want 明示的な生成・差し替え・解放のライフサイクル管理, so that ゾンビセンダー (クライアントから見えるが送信実体が存在しないセンダー) や解放漏れが発生しない。

**Traceability:** 親要求定義書 FR-05 / 6.2 / 6.3 / package-foundation Req 5.4 / D-6。

#### Acceptance Criteria
1. The KlakSpout Sender Store shall 論理ディスプレイ番号をキーとして内部でセンダーのライフサイクルを追跡する。
2. When 既存のアサインが存在する論理ディスプレイ番号に対して 新しいアサインが要求される, the KlakSpout Sender Store shall 従前のセンダーに対応する KlakSpout リソース (`SpoutSender` コンポーネントおよび関連 `GameObject`) を解放してから新しいセンダーを生成する。ただし既存スロットの `KlakSpoutSenderHost.IsAlive == true` のときは D-10 / Amendment A2 に基づき GameObject および native `SpoutSender` を破棄せず保持し、in-place でプロパティ書き換えのみによって再構成してよい (Req 3.6 / 4.5 / 4.6 と整合)。`IsAlive == false` のとき (= ユーザーが GameObject を手動破棄した fake-null 検出時) は Req 5.9 の recovery 経路で辞書エントリを除去して新規生成する。
3. When 解放 (release / close) 操作が特定の論理ディスプレイ番号に対して呼び出される, the KlakSpout Sender Store shall 対応する KlakSpout リソースを解放し、以降そのキーに対するセンダー状態を保持しない。
4. When 未アサインの論理ディスプレイ番号に対して 解放操作が呼び出される, the KlakSpout Sender Store shall no-op として扱い、例外を投げずに正常終了する (`ISpoutSenderStore` 契約が明示的に例外を規定する場合はその規定に従う)。
5. When the KlakSpout Sender Store インスタンス自体が破棄される (例: `Dispose` または同等のライフサイクル終端), the KlakSpout Sender Store shall 管理下の全センダーに対して Requirement 5.3 と同等の解放処理を実施する。
6. If KlakSpout リソース解放中に内部例外が発生した場合, then the KlakSpout Sender Store shall `Debug.LogError` で原因を記録し、他の論理ディスプレイ番号に対する解放処理を中断しない (ベストエフォートで全件解放を試行する)。
7. The KlakSpout Sender Store shall ensure that 正常なライフサイクルを通して `SpoutSender` コンポーネントおよび内部管理 `GameObject` が Hierarchy / Scene に残留しない (Play Mode 終了時および明示的解放時の双方で)。
8. The KlakSpout Sender Store shall move 内部管理 GameObject を `DontDestroyOnLoad` upon creation (D-6) so that シーンロードを跨いでもセンダーが維持される。
9. If ユーザーが `DontDestroyOnLoad` 下の内部管理 GameObject を手動で削除した場合, then the KlakSpout Sender Store shall 次回アサイン要求を検出した時点で新しい内部管理 GameObject を生成して整合性を回復する (ベストエフォートの recovery; 詳細は設計フェーズで定義、R-A 参照)。

### Requirement 6: センダー命名規約の適用 (FR-04)
**Objective:** As 受信側アプリからセンダーを一意に識別したい運用者, I want 論理ディスプレイ番号から `SenderNamingPolicy` 経由で一貫した名前が付与されるセンダー, so that OBS Studio / TouchDesigner 側で予測可能な名前によりセンダーを選択でき、複数 Unity アプリ同時起動時の名前衝突も回避できる。

**Traceability:** 親要求定義書 FR-04 / package-foundation Req 8 / D-7。

#### Acceptance Criteria
1. When the KlakSpout Sender Store が 論理ディスプレイ番号に対応するセンダーを生成する, the KlakSpout Sender Store shall `SenderNamingPolicy` (`package-foundation` Req 8) の操作を用いて論理ディスプレイ番号からセンダー名を決定する。
2. The KlakSpout Sender Store shall apply the 決定されたセンダー名を KlakSpout の `SpoutSender` 対応プロパティ (例: `spoutName`) にそのまま設定する (文字列の改変・切り詰め・独自サフィックス付与を行わない)。
3. Where `SenderNamingPolicy` の上書きインスタンス (カスタムプリフィックスまたはテンプレート) が注入された場合, the KlakSpout Sender Store shall 以降のすべてのセンダー生成に対して上書き済みポリシーを使用する。
4. When 同一の `SenderNamingPolicy` が同じ論理ディスプレイ番号に対して使用される, the KlakSpout Sender Store shall 同一のセンダー名を得る (ポリシーの決定性を破壊しない)。
5. If `SenderNamingPolicy` が `null` として注入された場合, then the KlakSpout Sender Store shall reject the configuration by throwing `ArgumentNullException` (もしくは `ISpoutSenderStore` 契約が規定する同等のエラー通知)。
6. The KlakSpout Sender Store shall not hard-code センダー名プリフィックスまたはテンプレート文字列を KlakSpout ラッパーのクラス内部に持たせない (命名規則の一元管理は `SenderNamingPolicy` に委ねる)。
7. The KlakSpout Sender Store shall not detect 他プロセスとのセンダー名衝突 in this spec (D-7); 衝突回避は `SenderNamingPolicy` の上書きを通じて利用側で行う前提とする。

### Requirement 7: Editor / Standalone での同一挙動 (FR-16)
**Objective:** As Editor Play Mode で動作確認し、その結果をもとに Standalone ビルドへ展開する開発者, I want Editor と Standalone で送信経路が同一に動作すること, so that 実行環境差による分岐コードが不要で、Editor 動作確認の結果が Standalone ビルドに正確に引き継がれる。

**Traceability:** 親要求定義書 FR-16 / package-foundation Req 2.7 / Req 10。

#### Acceptance Criteria
1. The Spout Sender Integration shall operate identically in Unity Editor Play Mode and Standalone Windows (x86 / x64) builds (いずれの環境でも同一のパブリック API を用いて同一のセンダーライフサイクル挙動を提供する)。
2. The KlakSpout Sender Store shall not include any `UNITY_EDITOR` branch in its public API surface that produces ユーザーから観測可能な挙動差 (Editor 専用ログや診断は観測可能挙動に含めない)。
3. While Unity Editor Play Mode で動作している, the KlakSpout Sender Store shall emit Spout センダーを継続的に (通常再生中のみ) バックグラウンド出力し、Editor の Game View 動作を阻害しない。
4. When Unity Editor Play Mode が終了する, the KlakSpout Sender Store shall Requirement 5.5 と同等の解放処理を実行して Hierarchy / Scene にセンダー用リソースを残留させない。
5. The Spout Sender Integration shall not depend on any `UnityEditor` 名前空間の型 in the Runtime assembly (`package-foundation` Req 2.7 と整合)。

### Requirement 8: 送信フォーマットとアルファ扱いの遵守 (FR-15)
**Objective:** As Spout 受信側でアルファ合成や色再現を正しく行いたい運用者, I want 本パッケージが KlakSpout の送信フォーマット制約を文書化し、それを逸脱しないこと, so that HDR 表現や高ビット深度画像を期待しない前提で運用設計ができ、アルファ出力が必要な場合の構成が明確になる。

**Traceability:** 親要求定義書 FR-15 / 6.1 / samples-and-docs spec との連携。

#### Acceptance Criteria
1. The Spout Sender Integration shall document in XML ドキュメントコメントまたは README 補足 that 送信フォーマットは KlakSpout 仕様により R8G8B8A8 UNorm に固定される (HDR / 10bit 以上は本 spec の範囲で対応しない)。
2. The KlakSpout Sender Store shall not attempt to override the KlakSpout 送信フォーマット を別の DXGI フォーマット (例: R16G16B16A16_FLOAT) に差し替えない (KlakSpout の公式制約に従う)。
3. Where アルファチャンネル付きで送出したいユースケースが発生する場合, the Spout Sender Integration shall 推奨構成として Texture モード送信 + URP の Alpha Output 設定の組み合わせを XML ドキュメントコメントまたは README で案内する。
4. The KlakSpout Sender Store shall not modify 入力 Camera の `allowHDR`, `cameraType` 等のプロパティ を副作用として書き換えない。`targetTexture` プロパティについては Built-in fallback 経路 (D-9 / Amendment A1) でのみ例外的に書き換え可能で、`BuiltinCameraCaptureProxy` 構築前の値をハンドルに退避し、Proxy `Dispose` 時 (= 当該論理番号の Release / 異 Camera への再アサイン / Store の `Dispose`) に退避値へ復元しなければならない。SRP 経路 (`CaptureMethod.Camera` 直接利用) では従前どおり `targetTexture` を含む全プロパティを副作用として書き換えない。
5. If 入力 RenderTexture のフォーマットが R8G8B8A8 UNorm 以外であった場合, then the KlakSpout Sender Store shall KlakSpout がフォーマット変換した結果を送出するか、または KlakSpout が送出失敗とする挙動をそのまま委譲する (本ラッパー層で独自のフォーマット変換を行わない)。

### Requirement 9: パフォーマンス制約 (6.2)
**Objective:** As 複数 (想定 4 台級) のディスプレイへ 60fps 級の映像を同時送出したい運用者, I want 本実装が KlakSpout のゼロコピー相当の特性を損なわないこと, so that 親要求定義書 6.2 のパフォーマンス要件 (1 センダーあたり GPU テクスチャコピー 1 回分、CPU 負荷ほぼゼロ) が満たされ、ディスプレイ台数の増加に対してスケールする。

**Traceability:** 親要求定義書 6.1 / 6.2。

#### Acceptance Criteria
1. The KlakSpout Sender Store shall rely on KlakSpout の GPU ベース送信経路 そのまま、送信フレームごとの CPU 側テクスチャ読み戻し (`Texture2D.ReadPixels` / `AsyncGPUReadback` 等) を行わない。
2. While センダーが送出中である, the KlakSpout Sender Store shall 恒常処理として 1 センダーあたり GPU テクスチャコピー 1 回分相当に収める (追加のフルフレーム GPU コピー、ブリット、または CPU コピーを本ラッパー層で行わない)。ただし Built-in fallback 経路 (D-9 / Amendment A1) では「対象 Camera の通常描画 (Camera → 取り込み RT) + KlakSpout 標準 V-flip Blit (取り込み RT → Spout 共有テクスチャ)」の 2 段構成となるため、SRP 経路の「1 GPU テクスチャコピー相当」より 1 段多い GPU コストを許容する。CPU 読み戻しは Built-in fallback 経路でも引き続き行わない (Req 9.1 と整合)。
3. The KlakSpout Sender Store shall not allocate フレームごとの GC ヒープアロケーション (例: `new` によるインスタンス生成、LINQ、クロージャ等) を恒常送信ループ内で発生させない (初期化およびライフサイクル遷移時のアロケーションは許容する)。
4. While 複数の論理ディスプレイ番号にセンダーがアサインされている, the KlakSpout Sender Store shall 各センダー間で送信処理を独立に行い、台数増加に対して線形にスケールする特性を維持する (相互に直列化するロック / 排他制御を本ラッパー層で追加しない)。
5. The Spout Sender Integration shall target Direct3D 11 / 12 環境 (親要求定義書 6.1) を前提とし、OpenGL / Vulkan / macOS / Linux での動作保証は本 spec の範囲に含めない。

### Requirement 10: 依存関係と配布形態の整合性 (6.5)
**Objective:** As 本パッケージを UPM 経由で取得する開発者, I want 必要な依存パッケージとそのバージョンが `package-foundation` と矛盾なく明文化されていること, so that インストール手順の誤解や scoped registry 設定漏れによる初回導入の失敗を回避できる。

**Traceability:** 親要求定義書 6.4 / 6.5 / package-foundation Req 1 / Req 9。

#### Acceptance Criteria
1. The Spout Sender Integration shall require `jp.keijiro.klak.spout` バージョン `2.0.6` 以上 に一致する依存宣言が `package-foundation` の `package.json` に存在することを前提とする (本 spec では `package.json` の依存宣言を二重定義しない)。
2. The Spout Sender Integration shall expect that 利用者が `Packages/manifest.json` に Keijiro scoped registry (`https://registry.npmjs.com`, scope `jp.keijiro`) を追加する必要があり、その前提は `package-foundation` Req 9 の README スケルトンに従って案内される。
3. The Spout Sender Integration shall not introduce いかなる追加の外部依存 (`jp.keijiro.klak.spout` 以外の Spout 関連ライブラリや独自ネイティブプラグイン) without an explicit update to `package-foundation` の `package.json`。
4. If `jp.keijiro.klak.spout` バージョンが `2.0.6` 未満 で解決された場合, then the Spout Sender Integration shall rely on Unity Package Manager の依存解決機構 による不適合検出に従い、本ラッパー層でランタイムにバージョンを書き換える試みを行わない。
5. The Spout Sender Integration shall document that ライセンス上 KlakSpout は Unlicense、本パッケージは MIT (`package-foundation` Req 9.6 / D-8) であり両者の併用に問題がない旨を XML ドキュメントコメントまたは README 補足に明記する。

### Requirement 11: スコープ境界の遵守
**Objective:** As 他 spec (`display-assignment`, `samples-and-docs` 等) と責務が重複しないことを期待するレビュアー, I want 本 spec がアサイン API や受信側手順に踏み込まないこと, so that 各 spec の責務境界が明確に保たれ、重複実装や二重仕様化を防げる。

**Traceability:** package-foundation Req 6 / Req 5 / samples-and-docs spec (予定)。

#### Acceptance Criteria
1. The Spout Sender Integration shall not expose a public API that assigns a `Camera` または `RenderTexture` to a 論理ディスプレイ番号 as a higher-level facade (アサイン API の提供は `display-assignment` spec の責務)。
2. The Spout Sender Integration shall not implement ViewportRect 上書きによる分割表示ロジック in this ラッパー層 (ViewportRect 操作は `display-assignment` spec の責務であり、`Camera.rect` を直接書き換えるコードを本 spec の範囲で追加しない)。
3. The Spout Sender Integration shall not provide 受信側アプリケーション (OBS Studio / TouchDesigner 等) のセットアップ手順 as part of this spec (受信側手順は `samples-and-docs` spec の責務)。
4. The Spout Sender Integration shall not implement 代替伝送方式 (NDI / Syphon 等) の具象コード in this spec (抽象境界は `package-foundation` Req 5 で確保済み、具象実装は将来 spec の責務とする)。
5. Where 本 spec の実装が 他 spec の責務範囲に踏み込む必要が判明した場合, the Spout Sender Integration shall 該当 spec との境界を再整理し、本 spec の範囲を狭めるか、関連 spec の範囲を明示的に拡張する提案を行う。

### Requirement 12: 具象クラスの構築責務と固有例外型
**Objective:** As パッケージ利用者が Prefab を配置するだけで Spout 送信機能を使えるようにしたい開発者, I want 具象 `KlakSpoutSenderStore` の構築を entry-point-facade が自動化しつつ、失敗シグナルが Spout 固有の型として捕捉可能であること, so that 典型ユースケースで DI セットアップが不要となり、例外ハンドリングが narrow catch で書ける。

**Traceability:** D-4 / D-8 / package-foundation Req 10 (ピュア C# 原則) / entry-point-facade spec (予定)。

#### Acceptance Criteria
1. The Spout Sender Integration shall expect that entry-point-facade spec の Facade MonoBehaviour が `Awake()` で `new KlakSpoutSenderStore()` を行い、本 spec の具象インスタンスを保持する (D-8)。
2. The Spout Sender Integration shall not require パッケージ利用者が独自コードで `KlakSpoutSenderStore` を直接 `new` すること (DI 用途で代替実装を差し込む余地は `ISpoutSenderStore` 抽象経由で残すが、デフォルト利用では不要とする)。
3. The KlakSpout Sender Store shall expose a public parameterless constructor (または最小の公開コンストラクタ) so that EditMode テストおよび Facade の `Awake()` から `new` で構築可能である (R-D 参照)。
4. The Spout Sender Integration shall provide a public Runtime 型 `SpoutSenderCreationException : Exception` (具体的な名前空間は設計フェーズで確定; R-C 参照) in the Runtime assembly that represents センダー生成・初期化の失敗。
5. `SpoutSenderCreationException` shall capture the underlying cause (KlakSpout / Win32 / .NET 例外) in its `InnerException` プロパティ; `Message` には論理ディスプレイ番号とセンダー名を含む説明文を設定する。
6. The Spout Sender Integration shall not expose `Klak.Spout` 名前空間の型を `SpoutSenderCreationException` の public メンバから漏出させない (Req 2 準拠)。
7. `SpoutSenderCreationException` shall follow .NET 例外型の標準実装 (複数のコンストラクタ、`message` / `innerException` の受け渡し) を提供する so that 呼び出し側で再ラップ / 再スローが容易である。

### Requirement 13: 要求定義書および関連 spec へのトレーサビリティ
**Objective:** As 本 spec と親要求定義書 / 関連 spec との整合性を監査したいレビュアー, I want 各 Requirement が親要求定義書の FR-ID および関連 spec のどの要件と対応するかを明示すること, so that スコープ漏れ・過剰実装・spec 間矛盾を検出できる。

**Traceability:** 親要求定義書全体 / package-foundation spec 全体。

#### Acceptance Criteria
1. The Spout Sender Integration shall document 本 spec がカバーする親要求定義書の FR-ID (FR-04 / FR-14 / FR-15 / FR-16 / 6.1 / 6.2 / 6.3 / 6.5) を各 Requirement の **Traceability** 節または Dig セクションで明示する。
2. The Spout Sender Integration shall not claim ownership of FR-ID that 他 spec の責務範囲に属する (例: FR-02 のアサイン API 提供は `display-assignment`、FR-17 / FR-18 の受信側手順は `samples-and-docs`)。
3. Where 本 spec と `package-foundation` の抽象契約 (XML doc コメント) が矛盾する場合, the Spout Sender Integration shall prioritize `package-foundation` 側の契約を正とし、本 spec の具象実装をその契約に合わせる。
4. If 本 spec の Requirement が親要求定義書に存在しない機能要件を新規に導入している場合, then the Spout Sender Integration shall document その導入根拠を Dig セクションまたは Decisions table に追記し、レビューで承認を得る (例: `SpoutSenderCreationException` の公開、ミラー送出の許可)。
5. The Spout Sender Integration shall maintain 本 spec の Requirement 番号と親要求定義書 FR-ID のマッピング表を Dig Summary セクションに準備する (下記 **Traceability Matrix** 参照)。

## Dig Summary

- **Rounds completed**: 3 + Hardening Amendments 1 (post-implementation)
- **Questions asked**: 10 (Round 1: 3, Round 2: 3, Round 3: 3 + 補足 1)
- **Decisions made**: 13 (D-1 〜 D-8 are pre-implementation Dig outputs; D-9 〜 D-13 are post-implementation Hardening Amendments codified after tasks.md was completed)

### Key Discoveries
1. **独立 GameObject 管理方針の最終確定** (D-1 訂正版, D-5, D-6): 具象ラッパーが自ら `DontDestroyOnLoad` 下の内部管理 GameObject を論理番号ごとに生成し、そこに `SpoutSender` を attach する方式。entry-point-facade への副作用を排除しつつ、シーン切替でセンダーが途切れない運用を実現。
2. **Fail-fast 例外戦略** (D-2, D-4): 固有例外 `SpoutSenderCreationException` を新規公開型として導入し、呼び出し元で narrow catch 可能に。`InnerException` で KlakSpout / Win32 原因を捕捉しつつ抽象境界 (Req 2) は維持。
3. **ミラー送出の原則受容** (D-3): 同一 Camera / RenderTexture を複数論理番号へ並行アサイン可能。ライブイベント現場の「メイン映像を複数画面に出す」要件に直結。1 GO = 1 SpoutSender 原則 (D-5) により内部構造もシンプル。
4. **利用者認知負荷最小化** (D-8): Facade MonoBehaviour が具象を自動 `new` するため、Prefab 配置だけで動作。Req 10 のピュア C# 原則は EditMode テスト経路で保持。

### Decisions Table

| ID | Topic | Decision | Rationale | Risk |
| --- | --- | --- | --- | --- |
| D-1 | SpoutSender attach 先 | 具象が自ら内部管理 GameObject を生成 | 副作用の局在化、自己完結テスト | 中 |
| D-2 | 生成失敗の扱い | fail fast (例外伝播 + ログ) | ゾンビセンダー回避、早期検知 | 中 |
| D-3 | ミラー送出 | 許可 | 現場ライブ要件に直結 | 低 |
| D-4 | 例外型 | 固有 `SpoutSenderCreationException` | narrow catch 可能、抽象境界維持 | 低 |
| D-5 | 複数 SpoutSender 配置 | 1 GO = 1 SpoutSender | KlakSpout 仕様変更に頑健 | 低 |
| D-6 | GO ライフサイクル | `DontDestroyOnLoad` | シーン切替で断絶しない | 低 |
| D-7 | 外部プロセス名衝突 | 検知しない (KlakSpout 任せ) | 過剰反応回避、FR-04 委譲 | 低 |
| D-8 | 具象の構築責務 | Facade が Awake で自動 new | 利用者の認知負荷最小化 | 低 |
| D-9 | Built-in pipeline での Camera 入力 | `BuiltinCameraCaptureProxy` 経由で Texture モードへフォールバック (`GraphicsSettings.currentRenderPipeline == null` 検知) | URP 強制を避け Built-in / SRP 両環境を維持 | 中 (Req 8.4 副作用禁止からの限定的逸脱、復元契約で吸収) |
| D-10 | Slot reuse | alive な GameObject + native SpoutSender を維持し in-place でプロパティ書き換え (Camera / Texture / モード切替) | OBS 受信側 Spout source ハンドル張り付きを回避 | 中 (Req 3.6 / 4.5 / 4.6 / 5.2 「旧解放→新生成」原則からの逸脱、観測等価性で吸収) |
| D-11 | `BroadcastResolution` 拡張点 | 具象 `KlakSpoutSenderStore` に `AssignCamera(int, string, Camera, Vector2Int?)` オーバーロードを公開 | mirror 中間 RT / Built-in 取り込み RT の解像度上書き需要に対応、抽象は破壊しない | 中 (Req 2.6 「契約外公開禁止」からの限定的逸脱、Facade 経由限定契約で吸収) |
| D-12 | `SpoutResources` 自動解決 + Blitter キャッシュ破棄 | `Internal/SpoutResourceProvider` が runtime 合成し `SetResources` 注入 + reflection で `Blitter._material` static フィールドを破棄 | KlakSpout 既知制約 (.meta default reference 非適用 / static キャッシュ残留) を吸収 | 中 (Req 1.3 「thin wrapper」原則からの逸脱、KlakSpout バージョン更新時の再検証必須) |
| D-13 | Camera 入力経路の取り込み RT 既定解像度 | 既定で対象 `Camera.pixelWidth × pixelHeight`、`AssignmentOptions.BroadcastResolution` で上書き可 (D-11 経由) | 物理ディスプレイ非接続環境で `DisplayInfo` ベース解像度が破綻する問題を回避 | 低 (display-assignment spec の mirror RT 仕様も同期更新が必要) |

### Traceability Matrix (本 spec Requirement ↔ 親要求定義書 / 関連 spec)

| 本 spec Req | 主な親要求 FR-ID / 節 | 関連 spec / 依存 |
| --- | --- | --- |
| Req 1 | FR-14, 6.5 | package-foundation Req 1.5, Req 5 |
| Req 2 | 6.3 | package-foundation Req 5.5 |
| Req 3 | FR-02, FR-15, 6.2 | package-foundation Req 5.3 / display-assignment (利用側) |
| Req 4 | FR-03, FR-15, 6.2 | package-foundation Req 5.3 / display-assignment (利用側) |
| Req 5 | FR-05, 6.2, 6.3 | package-foundation Req 5.4 |
| Req 6 | FR-04 | package-foundation Req 8 |
| Req 7 | FR-16 | package-foundation Req 2.7, Req 10 |
| Req 8 | FR-15, 6.1 | samples-and-docs (受信側構成案内) |
| Req 9 | 6.1, 6.2 | (なし) |
| Req 10 | 6.4, 6.5 | package-foundation Req 1, Req 9 |
| Req 11 | (境界宣言) | display-assignment / samples-and-docs |
| Req 12 | (本 spec 由来、D-4 / D-8) | entry-point-facade (Awake での new) / package-foundation Req 10 |
| Req 13 | (本 spec 由来、トレーサビリティ) | 親要求定義書全体 / package-foundation 全体 |
| Amendment A1 | (本 spec 由来、D-9) | display-assignment (Built-in fallback と mirror 経路の整合) / Req 3.1 / 4.1 / 8.4 / 9.1 / 9.2 |
| Amendment A2 | (本 spec 由来、D-10) | Req 3.6 / 4.5 / 4.6 / 5.2 / 5.9 (recovery 経路と排他) |
| Amendment A3 | (本 spec 由来、D-11) | entry-point-facade (Facade 内 cast 振り分け) / display-assignment (`AssignmentOptions.BroadcastResolution` 経路) / Req 2.6 |
| Amendment A4 | (本 spec 由来、D-12) | Req 1.3 / 2.2 / KlakSpout バージョン追跡 (Revalidation Triggers) |
| Amendment A5 | (本 spec 由来、D-13) | display-assignment (mirror RT 既定解像度) / D-11 / Amendment A3 |

### Remaining Risks (flagged for design phase)
- **R-A**: ユーザーが `DontDestroyOnLoad` 下の内部管理 GameObject を手動削除した場合のフォールバック。設計フェーズで「GameObject 消失の検出 → ログ警告 → 次回アサインで再生成」の recovery を Req 5.9 に沿って実装レベルで定義する。
- **R-B**: KlakSpout 2.0.6 の内部 API (Source Camera プロパティ名、送信モード enum 名など) は実装前に最新ソースの確認が必要。Req 3 / 4 の「`CaptureMethod.Camera` 相当」は暫定表記。
- **R-C**: `SpoutSenderCreationException` の名前空間と他例外 (今後追加される可能性) との整合は設計フェーズで決定。`Hidano.RuntimeDisplaySelector.Exceptions` 名前空間を用意するかフラット置きかを検討。
- **R-D**: Facade が自動 new する場合 (D-8)、EditMode テストでは Facade を介さずに `new KlakSpoutSenderStore()` できる契約を維持する必要あり。コンストラクタを public に保ち、副作用 (内部 GameObject 生成) はテスト時にモック GameObject を使えるか検討が必要 (UnityTest 属性での PlayMode テストに寄せる選択肢もある)。
- **R-E**: Req 7.3 の「Editor の Game View 動作を阻害しない」という契約のテスト手段は PlayMode テストに寄せるか、手動検証で担保するかを設計フェーズで決定する。
