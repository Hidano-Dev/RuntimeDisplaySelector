# RuntimeDisplaySelector 要求定義書

| 項目 | 内容 |
| --- | --- |
| パッケージ名 | `com.hidano.runtime-display-selector` |
| バージョン | `0.1.0` |
| 対応 Unity バージョン | Unity 6.3 (URP) |
| 対応プラットフォーム | Windows (x86 / x64 Standalone) |
| 運用形態 | Standalone ビルド / Unity Editor Play Mode |
| 映像出力方式 | Spout (GPU テクスチャのプロセス間共有) |
| 文書バージョン | 第 4 版 |

---

## 1. 背景と目的

Unity で制作された映像出力系アプリケーションにおいて、実行時に複数の物理ディスプレイへ自由に映像を割り当てる需要が存在する。特にバーチャルライブイベントや映像制作の現場では、実行環境ごとに Windows のディスプレイ構成が異なるため、ビルド後にコードを触らずにディスプレイアサインを切り替えられる仕組みが求められる。

本パッケージ **RuntimeDisplaySelector** は、Unity URP プロジェクトに組み込むことで、ランタイム上で「どの `Camera` / `RenderTexture` をどの物理ディスプレイ (Spout センダー) へ出力するか」を API 経由で動的に制御する機能を提供する。GUI ではなく API を一次インターフェースとすることで、プロジェクト固有のコントロール UI や外部制御系（OSC、DMX、社内ツール等）との統合を容易にすることを目的とする。

映像のディスプレイ出力は、Unity 自身が物理ディスプレイを直接制御するのではなく、**Spout (Windows 用 GPU テクスチャ共有システム) を介して受信側アプリケーションに映像を渡し、受信側が物理ディスプレイへ全画面表示する構成**を採用する。これにより以下の利点を得る。

- Unity Editor と Standalone ビルドで、映像出力経路が完全に同一となる (Unity バージョン依存の Editor 非公開 API に頼らない)
- 受信側に OBS / TouchDesigner 等の既存映像エンジンを採用することで、合成・プロジェクションマッピング・配信との統合が容易
- Spout は DirectX 共有ハンドルによるゼロコピーに近い伝送で、CPU 負荷がほぼ発生しない

---

## 2. スコープ

### 2.1 スコープに含まれるもの

- Windows 環境で認識されているディスプレイ情報（番号・名称・解像度）の取得 API
- `Camera` または `RenderTexture` を、指定した論理ディスプレイ番号に対応する Spout センダーへ送出する API
- 送出時に `Camera.rect` (ViewportRect) を上書き設定する機能
- Spout センダー名の命名規約と、受信側アプリからの識別容易性
- 割当状態の JSON ファイルへの永続化とロード
- エントリポイントとしての専用 Prefab および MonoBehaviour
- 最低限の動作確認用サンプルシーン
- 受信側アプリ (OBS / TouchDesigner) の推奨セットアップ手順ドキュメント

### 2.2 スコープに含まれないもの

- Windows 以外の OS (macOS, Linux, Android, iOS 等) への対応
- HDRP および Built-in Render Pipeline への対応
- マルチ GPU 環境における GPU 指定制御
- GUI ベースの包括的な設定画面（サンプル以上のものは提供しない）
- **Spout 受信側アプリケーション本体 (本パッケージから独立、OBS / TouchDesigner 等を利用)**
- **Unity から物理ディスプレイを直接制御する機能 (`Display.Activate` や Editor GameView のリフレクション展開など)**

---

## 3. 用語定義

| 用語 | 定義 |
| --- | --- |
| 論理ディスプレイ番号 | 本パッケージ内で用いる、出力先を識別するインデックス (0 始まり)。物理ディスプレイと 1:1 で対応させる運用を想定するが、対応付けは受信側アプリの設定に委ねる。 |
| ディスプレイ情報 | Windows OS が認識しているディスプレイの情報。ディスプレイ名と解像度を含む。 |
| アサイン | 特定の `Camera` または `RenderTexture` を、特定の論理ディスプレイ番号に紐付け、対応する Spout センダーから送出する操作。 |
| ViewportRect | `Camera.rect` プロパティ。0〜1 の正規化座標で画面内の描画領域を指定する矩形。 |
| エントリポイント Prefab | 本パッケージが提供する、MonoBehaviour 継承スクリプトを搭載した専用 Prefab。シーンに 1 つ配置することで機能が有効になる。 |
| コアロジック | MonoBehaviour に依存しないピュア C# 実装。本パッケージの処理実態。 |
| Spout センダー | Spout プロトコルに準拠した送信エンドポイント。名前付きのテクスチャストリームとしてシステム上に公開され、受信側プロセスから参照できる。 |
| 受信側アプリ | Spout センダーを受信し、物理ディスプレイに全画面表示する別プロセスのアプリケーション。本パッケージでは OBS Studio および TouchDesigner を公式サポート対象とする。 |

---

## 4. システム構成と設計方針

### 4.1 映像伝送経路の概要

本パッケージが提供するのは、下図の「Unity 側」の破線内である。

```
┌─────────────────────────── Unity (本パッケージの範囲) ────┐
│                                                         │
│ Camera / RenderTexture ─→ Spout Sender ─→ (GPU共有)     │
│                      ↑                                  │
│        アサイン API (論理ディスプレイ番号指定)             │
│                                                         │
└──────────────────────────────────────────┬──────────────┘
                                           │ Spout (DirectX 共有ハンドル)
                                           ▼
           ┌────────────── 受信側アプリ (別プロセス) ─────────────┐
           │                                                    │
           │ OBS Studio + obs-spout2-plugin                     │
           │   └→ 全画面プロジェクタ機能でディスプレイ N へ出力    │
           │                                                    │
           │ または                                              │
           │                                                    │
           │ TouchDesigner (Spout In TOP)                       │
           │   └→ Perform モードで特定ディスプレイへ全画面表示    │
           │                                                    │
           └─────────────────────────────────────────────────────┘
```

### 4.2 アーキテクチャ方針 (シングルトン代替の最終案)

要件「シングルトンが検討できる。より適切なデザインパターンがあれば提案」について、以下の方針を採用する。

#### 採用案: Facade + Composition + エントリポイント多重配置の明示的禁止

- **コアロジック** (`DisplayController` 等) は MonoBehaviour 非依存のピュア C# クラスとして実装する。インスタンス生成・破棄・設定注入は自由に行える。
- **エントリポイント Prefab の MonoBehaviour** は、コアロジックのインスタンスを内部に保持し、Inspector からの操作とスクリプトからの呼び出しの両方を単一の API に束ねる Facade として機能する。
- **エントリポイント MonoBehaviour の多重配置はランタイムで検知し、2 つ目以降のインスタンスを拒否する** (FR-13 参照)。これにより、シングルトンの「複数インスタンス不許可」の効果をコアロジックの柔軟性を損なわずに実現する。
- グローバルアクセスが必要な場面では、MonoBehaviour 側が `static` なアクセサ (例: `RuntimeDisplaySelector.Current`) を公開することで、シングルトンに準ずる利便性を確保する。コアロジック自体は `static` に縛られない。

#### この設計を採る理由

| 観点 | 純粋シングルトン | 本採用案 (Facade + Composition + 多重配置検知) |
| --- | --- | --- |
| 複数インスタンス不許可 | 言語レベルで担保 | Facade 層のランタイム検知で担保 (FR-13) |
| テスタビリティ | 困難 (Unity ライフサイクルに縛られる) | 良好 (コアロジックを EditMode で単独検証可能) |
| 拡張性 | 低 (複数ディスプレイグループの独立制御等が破壊的変更になる) | 高 (コアロジックは複数インスタンス化可能) |
| Inspector 連携 | MonoBehaviour シングルトンの場合、ライフサイクル管理が煩雑 | Facade として自然に統合 |
| 呼び出し側の記述量 | 最小 | `static` アクセサにより同等 |

### 4.3 Spout を採用する理由と背景

本パッケージでは、映像のディスプレイ出力経路として Spout 方式のみを採用する。当初検討された「Unity が物理ディスプレイを直接制御する方式」を採らない理由は以下のとおり。

1. **Unity 公式の『Fullscreen on Display X』機能が存在しない**
   Unity 2021.2 頃に Game View に実装されたが Unity 2022.2 で削除され、Unity 2022.3 LTS / Unity 6 系 (Unity 6.4 マニュアル確認済) でも復活していない。Unity の Issue Tracker に公式見解として "Fullscreen Playmode has been removed from Unity in its current iteration. It does not meet the product quality bar." との記載がある。スクリプト API も公開されていない。
2. **Editor 上での代替手段 (リフレクションによる GameView 展開) は保守リスクが高い**
   `UnityEditor.GameView` の非公開 API に依存する keijiro/GameViewLayouter 等の手法は広く使われているが、Unity 2022 で `showToolbar` プロパティが削除される等、バージョンごとに API が変動している。Unity 6.3 以降の長期運用に耐える基盤とは言い難い。
3. **Editor で複数 GameView を展開するオーバーヘッド**
   GameView は EditorWindow であり、IMGUI / UI Toolkit スケジューラと Repaint 管理を伴うため、複数展開するとインスタンス数に比例して Editor 管理コストが発生する。4 台以上・4K 級・60fps 厳守の現場要件では現実的でない。
4. **Spout なら Editor / Standalone で出力経路が同一になる**
   Spout は `Display.Activate` や Editor 非公開 API に一切依存しない。Unity 側は「送信」だけを担当し、「表示」は別プロセスに完全分離される。Editor と Standalone で挙動差が発生しない。
5. **バーチャルライブ・映像制作の現場ワークフローと親和性が高い**
   OBS / TouchDesigner / Resolume / MadMapper 等、既存の映像制作ワークフローが Spout を標準入力として受け付ける。Unity 出力をそれらに差し込めることで、合成・プロジェクション・配信といった後段処理と自然に繋がる。

### 4.4 レイヤ構成

```
┌─────────────────────────────────────────────┐
│ ユーザーアプリケーション層                    │
│  (呼び出し側スクリプト / Inspector 操作)      │
└──────────────────┬──────────────────────────┘
                   │ API (Facade)
┌──────────────────▼──────────────────────────┐
│ Prefab + MonoBehaviour (Facade)             │
│  - Inspector 設定の受け取り                  │
│  - static アクセサの提供                     │
│  - 多重配置の検知と拒否 (FR-13)              │
│  - コアロジックへの委譲                      │
└──────────────────┬──────────────────────────┘
                   │
       ┌───────────┴───────────┐
       │                       │
┌──────▼────────────┐ ┌────────▼─────────────┐
│ コアロジック層      │ │ Spout センダー管理層  │
│ (ピュア C#)        │ │                      │
│ - IDisplayInfo     │ │ - ISpoutSenderStore  │
│   Provider         │ │ - KlakSpout ラッパー  │
│ - IAssignment      │ │   (または内製実装)    │
│   Store            │ │                      │
│ - IDisplayAssigner │ │                      │
└────────────────────┘ └──────────────────────┘
```

---

## 5. 機能要件

### 5.1 ディスプレイ情報取得機能

#### FR-01: ディスプレイ一覧取得

- システムは、現在 Windows が認識している物理ディスプレイの一覧を取得する API を提供する。
- 取得できる情報には以下を含む。
  - 論理ディスプレイ番号 (`int`、0 始まり。OS の列挙順に付与)
  - ディスプレイ名 (`string`、OS が報告する識別名。取得不能な場合は代替文字列)
  - 解像度 (`int width`, `int height`)
- 戻り値は読み取り専用のデータコレクション (例: `IReadOnlyList<DisplayInfo>`) とする。
- ディスプレイ構成が実行中に変化する可能性があるため、呼び出すたびに最新情報を返す。
- Editor 実行時も Standalone と同等の情報を返す (Win32 API ベースの取得機構を共通利用)。
- 本情報は主に「受信側アプリでどの Spout センダーをどの物理ディスプレイに割り当てるか」を決定する際のリファレンスとして提供する。Unity 側は物理ディスプレイを直接制御しないが、ユーザーが対応付けを設計する際の判断材料として必要となる。

### 5.2 アサイン機能 (Spout センダーへの送出)

#### FR-02: Camera のアサイン

- 入力として `Camera` インスタンスと論理ディスプレイ番号を受け取り、対応する Spout センダーを生成・有効化して当該カメラの映像を送出する API を提供する。
- アサイン時、指定された ViewportRect (`Rect`) を `Camera.rect` に適用できる。ViewportRect 指定はオプションとし、未指定時は既存の `Camera.rect` を変更しない。
- 無効な論理ディスプレイ番号 (存在しない / 範囲外) が指定された場合、例外または明示的なエラー通知を行う。
- 同一の論理ディスプレイ番号に対して Camera を再アサインした場合、従前のセンダーは解放され新しい Camera に差し替わる。

#### FR-03: RenderTexture のアサイン

- 入力として `RenderTexture` インスタンスと論理ディスプレイ番号を受け取り、対応する Spout センダーから RenderTexture の内容を送出する API を提供する。
- KlakSpout の RenderTexture 送信モードを利用する。

#### FR-04: Spout センダー名の命名規約

- 各論理ディスプレイ番号に対応する Spout センダーには、既定で予測可能な命名規則でセンダー名を付与する (例: `RuntimeDisplaySelector_Display_0`, `RuntimeDisplaySelector_Display_1` ...)。
- 受信側アプリ側でセンダーを特定しやすいよう、プリフィックスは本パッケージ固有のものを用いる。
- センダー名のプリフィックスおよびテンプレートは Inspector / API から上書き可能とする。これは複数の Unity アプリケーションを同時に起動してセンダー名衝突を避けるケースに対応するため。

#### FR-05: アサイン解除 / 再アサイン

- 既にアサインされている Camera / RenderTexture を別の論理ディスプレイ番号に再アサインできる。
- アサイン解除時、対応する Spout センダーは閉じる。
- 同一の論理ディスプレイ番号に複数の Camera を ViewportRect 分割でアサインできる (FR-06 参照)。この場合、単一の Spout センダーへ複数カメラの描画結果が合成された状態で送出される (ViewportRect による画面分割は、通常の Unity のカメラ描画処理で Spout 送信対象のテクスチャに反映される)。

### 5.3 ViewportRect 制御機能

#### FR-06: ViewportRect 上書きによる分割表示

- Camera を論理ディスプレイへアサインする際、ViewportRect を同時に指定することで、1 つのセンダー出力内に複数 Camera を分割表示できる。
- 例: Camera A を `Display 1`, `Rect(0, 0, 0.5, 1)`、Camera B を `Display 1`, `Rect(0.5, 0, 0.5, 1)` にアサインすることで、Spout センダー `RuntimeDisplaySelector_Display_1` が左右分割された映像を送出する。
- ViewportRect の値は API 経由で後から再設定可能である。

### 5.4 永続化機能

#### FR-07: アサイン情報の保存

- 現在のアサイン状態を JSON ファイルへ保存する API を提供する。
- 保存先はデフォルトで `Application.streamingAssetsPath` 配下とし、ファイル名は本パッケージが規定する既定値 (例: `runtime-display-selector.json`) を使用する。ファイル名はオプションで上書き可能。
- 保存対象は以下の情報とする。
  - 対象 Camera を識別する情報 (シーン内の識別子。例: Prefab/MonoBehaviour の Inspector に設定された名称、またはヒエラルキーパス)
  - アサイン先論理ディスプレイ番号
  - ViewportRect の値 (`x`, `y`, `width`, `height`)
  - Spout センダー名のカスタマイズ設定があればそれも保存
- RenderTexture のアサインは Camera と識別の仕組みが異なるため、保存対象とするか否かは設計フェーズで確定する (初版では Camera のみ対象とする方針を推奨)。

#### FR-08: アサイン情報の復元

- JSON ファイルから設定を読み込み、現行の Camera に再適用する API を提供する。
- システム再起動時に自動的に復元するモードと、手動呼び出しでのみ復元するモードを選択できる (Inspector またはコードで指定)。
- 読み込み対象ファイルが存在しない / JSON パースに失敗した場合は、例外を投げずにログ出力のみ行い、既定状態 (アサインなし) で起動を継続する。

#### FR-09: StreamingAssets の読み書きに関する注意点

- Standalone ビルドにおいて `StreamingAssets` 配下は通常書き込み可能だが、インストール先によってはファイルアクセス権が制限されるケースがある。本パッケージは書き込み失敗時に明示的なエラーログを出力する。
- プラットフォーム制約により書き込み先を `persistentDataPath` に切り替えたいケースも想定されるため、保存先パスをオプションとして API から指定可能にする。

### 5.5 API 設計方針

#### FR-10: API ファーストの提供形態

- 本パッケージの機能はすべて C# API から操作可能とする。
- GUI はサンプル (後述) に限定し、パッケージ本体には同梱しない。
- API は名前空間 `Hidano.RuntimeDisplaySelector` (または同等の企業識別子付き名前空間) を使用する。

#### FR-11: Inspector 操作との等価性

- エントリポイント Prefab に搭載された MonoBehaviour は、Inspector 上で以下の操作が可能とする。
  - 現在のディスプレイ一覧表示 (読み取り専用の情報提示)
  - 初期アサインリストの編集 (Camera 参照 + 論理ディスプレイ番号 + ViewportRect)
  - Spout センダー名プリフィックスの指定
  - JSON 保存先パスの指定
  - 自動復元フラグ
- Inspector 上で行える操作は、すべて API からも等価に行えるものとする。

### 5.6 サンプル

#### FR-12: 最小サンプルシーン

- パッケージには最低限の動作確認用サンプルを同梱する。Unity Package Manager の Samples 機能を通じて提供する。
- サンプル内容は以下を推奨する。
  - Prefab を配置した Minimal シーン (Camera 1 つを論理ディスプレイ 0 にアサイン)
  - 複数 Camera と分割表示を行うシーン
  - API 呼び出しによるランタイム切替を行うサンプルスクリプト
  - OBS Studio / TouchDesigner での受信セットアップ手順書 (README として同梱、画面キャプチャは任意)

### 5.7 シングルトン相当の制約担保

#### FR-13: エントリポイント MonoBehaviour の多重配置検知

- エントリポイント Prefab に搭載された MonoBehaviour は、`Awake()` または `OnEnable()` のタイミングで自身以外の同型インスタンスが既に有効化されていないかを検査する。
- 既に別インスタンスが有効化されている場合、以下のいずれかの挙動を取る。挙動は設定 (Inspector またはコード) で選択可能とする。
  - 新たに配置されたインスタンスを自動で破棄し、警告ログを出力する (推奨デフォルト)
  - 例外を投げて多重配置を開発者に即時通知する
- コアロジック (`DisplayController` 等) 自体には多重インスタンス化の禁止を課さない。これにより、テスト時や将来の拡張時にコアロジックを独立生成できる自由度を保つ。
- `static` アクセサ (例: `RuntimeDisplaySelector.Current`) は、有効化されている唯一のエントリポイント MonoBehaviour を返す。未配置時は `null` を返し、アクセス側で適切にハンドリング可能とする。

### 5.8 Spout 送信機能

#### FR-14: Spout 送信の実装方針

- 本パッケージは Spout 送信機能を提供する。実装方針として以下のいずれかを選択する (設計フェーズで確定)。
  - **案 A (推奨)**: `keijiro/KlakSpout` (パッケージ名 `jp.keijiro.klak.spout`、2025 年 11 月リリースの 2.0.6 で Unity 6.3 正式対応、ライセンス Unlicense) を依存として組み込み、本パッケージはその上に論理ディスプレイ番号とセンダーの対応付けを担う薄いラッパー層を提供する。
  - **案 B**: 同等の Spout 送信機能を本パッケージが内部実装する (開発コストは高いが外部依存を減らせる)。
- 初版 (0.1.0) では案 A を採用することを強く推奨する。KlakSpout は Keijiro scoped registry (`https://registry.npmjs.com`, scope `jp.keijiro`) 経由で取得する。

#### FR-15: Spout 送信モード

- KlakSpout が提供する送信モードのうち、本パッケージは以下を利用する。
  - **Camera モード**: `Camera` インスタンスを入力とし、そのカメラの描画結果を送出する (FR-02 の実装で使用)
  - **Texture モード**: `RenderTexture` を入力とし、その内容を送出する (FR-03 の実装で使用)
- Game View モード (GameView 全体をキャプチャ) は本パッケージでは使用しない。論理ディスプレイ単位での個別制御ができないため。
- アルファチャンネルの扱いは KlakSpout の制約 (送信は R8G8B8A8 UNorm) に準拠する。アルファ出力が必要な場合は Texture モードと URP の Alpha Output 設定を組み合わせる。

#### FR-16: Editor / Standalone での同一挙動

- Spout 送信は Unity Editor Play Mode と Standalone ビルドの両方で動作する。ユーザーのランタイムコードは実行環境による分岐が不要である。
- Unity Editor 上では、本パッケージは物理ディスプレイを直接制御しない。Editor Game View は通常どおり動作し、Spout センダーはバックグラウンドで並行して送出される。開発者は Editor の Game View で動作確認しつつ、同時に受信側アプリで実機相当の全画面出力を確認できる。

### 5.9 受信側アプリケーションとの連携

#### FR-17: 対応受信アプリケーション

- 本パッケージは以下の受信側アプリケーションを公式サポート対象とする。
  - **OBS Studio** + `Off-World-Live/obs-spout2-plugin` (現役メンテ、v1.9.0 時点で確認)
    - Spout2 Capture ソースとして本パッケージのセンダーを入力
    - OBS の「全画面プロジェクタ」機能で任意のディスプレイへ全画面表示
    - 配信・録画との統合が容易
  - **TouchDesigner**
    - Spout In TOP で本パッケージのセンダーを入力
    - Perform モード (全画面表示モード) で指定ディスプレイへ出力
    - 複数センダーを受信して Projection Mapping やレイヤ合成を行うワークフロー向け
- 他の Spout 対応アプリ (Resolume, MadMapper, vvvv, Notch 等) でも同様に動作するが、本パッケージの動作保証対象は上記 2 つに限定する。

#### FR-18: 受信側セットアップドキュメント

- 本パッケージの README に、OBS Studio および TouchDesigner それぞれの受信セットアップ手順を記載する。記載内容は以下を含める。
  - 必要なプラグイン / バージョンの情報
  - センダー名の指定方法
  - 特定ディスプレイへの全画面出力設定手順
  - 複数ディスプレイ運用時の推奨シーン構成例
  - 解像度・色空間・アルファ扱いに関する注意事項

---

## 6. 非機能要件

### 6.1 対応環境

| 項目 | 要件 |
| --- | --- |
| Unity バージョン | 6.3 |
| レンダリングパイプライン | URP |
| OS | Windows 10 / 11 (x86, x64) |
| 実行形態 | Standalone ビルド, Unity Editor Play Mode |
| .NET ランタイム | Unity 6.3 のデフォルト (.NET Standard 2.1 準拠) |
| Graphics API | Direct3D 11 / 12 (Spout の制約による) |

### 6.2 パフォーマンス

- ディスプレイ情報取得 API は、フレームあたりの呼び出しを想定しないが、呼び出しコストは実用的な範囲 (10 ms 未満目安) に収める。
- アサイン切替 API は、切替処理自体のオーバーヘッドを 1 フレーム程度に収めることを目標とする (Spout センダーの新規生成は相応のコストを伴うことを許容する)。
- Spout 送信の恒常コストは、1 センダーあたりカメラ描画結果の GPU テクスチャコピー 1 回分。CPU 負荷はほぼ発生しない (KlakSpout 公式 README による)。ディスプレイ台数の増加に対してもスケールする。

### 6.3 保守性・拡張性

- コアロジックはインターフェースを介して公開し、将来的にモック差し替え・代替実装を容易にする。
- Spout 送信部は `ISpoutSenderStore` (仮名) インターフェース経由で抽象化し、将来 KlakSpout から内製実装への切替や、代替伝送方式 (NDI 等) の追加を破壊的変更なしで行えるようにする。
- 将来的に macOS / Linux 対応 (Syphon へのブリッジ)、HDRP 対応を見据えた設計とする。

### 6.4 配布形態

- Unity Package Manager (UPM) 形式で配布する。
- `package.json` に `name: com.hidano.runtime-display-selector`, `version: 0.1.0` を記載する。
- README と CHANGELOG を同梱する。
- Editor 専用コードは `Editor` フォルダ配下に配置し、`Runtime` / `Editor` のアセンブリ分離を行う。

### 6.5 ライセンス・依存関係

- 依存パッケージ:
  - 必須: `com.unity.render-pipelines.universal`
  - 必須: `jp.keijiro.klak.spout` 2.0.6 以上 (Unlicense、Keijiro scoped registry から取得)
- 本パッケージのライセンスは設計フェーズで確定する (未定)。
- KlakSpout を依存として含めるため、ユーザーは `Packages/manifest.json` に Keijiro scoped registry (`https://registry.npmjs.com`, scopes: `jp.keijiro`) を追加する必要がある。この手順は README に明記する。

---

## 7. 制約事項と既知の注意点

- 本パッケージは Unity 側から物理ディスプレイを直接制御しない。最終的なディスプレイへの全画面表示は受信側アプリ (OBS / TouchDesigner 等) の責務となる。この運用モデルを README で明示し、ユーザーに誤解が生じないようにする。
- Spout は Windows / D3D11 / D3D12 のみ動作する。OpenGL / Vulkan / macOS / Linux では動作しない。
- Spout の送信・受信は同一 PC 上でのみ成立する。ネットワーク経由での伝送が必要な場合は NDI への切替 (将来の拡張要件) を検討する必要がある。
- KlakSpout の送信フォーマットは R8G8B8A8 UNorm のみ。HDR や高ビット深度の映像はこの時点でダウンコンバートされる。
- Windows のディスプレイ識別名 (FR-01) は、Unity 標準 API (`Display.displays`) では取得できないため、Win32 API (EnumDisplayDevices 等) をネイティブ呼び出しで利用する。これにより x86 / x64 Windows 限定の挙動となる点を許容する。
- StreamingAssets は本来「読み取り専用アセット」としての設計であり、書き込み可否はインストール先に依存する。本要件は仕様としてこの挙動を踏襲しつつ、FR-09 で回避策を提供する。
- 受信側アプリ側のディスプレイ割り当て設定 (どのセンダーをどの物理ディスプレイに出すか) は、本パッケージの管理範囲外である。現場運用では受信側アプリのシーン / 設定もセットで管理する必要がある点を README に明記する。

---

## 8. 初版 (0.1.0) における提供範囲

| 分類 | 機能 ID | ステータス |
| --- | --- | --- |
| ディスプレイ情報取得 | FR-01 | 提供 |
| Camera アサイン (Spout 送出) | FR-02 | 提供 |
| RenderTexture アサイン (Spout 送出) | FR-03 | 提供 |
| センダー命名規約 | FR-04 | 提供 |
| 再アサイン | FR-05 | 提供 |
| ViewportRect 分割表示 | FR-06 | 提供 |
| JSON 保存 | FR-07 | 提供 (Camera 対象) |
| JSON 復元 | FR-08 | 提供 |
| StreamingAssets 外保存 | FR-09 | 提供 (オプション) |
| API ファースト | FR-10 | 提供 |
| Inspector 連携 | FR-11 | 提供 |
| サンプルシーン | FR-12 | 提供 |
| 多重配置検知 | FR-13 | 提供 |
| Spout 送信実装 | FR-14 | 提供 (KlakSpout 依存) |
| 送信モード (Camera / Texture) | FR-15 | 提供 |
| Editor / Standalone 同一挙動 | FR-16 | 提供 |
| 受信アプリ対応 (OBS / TouchDesigner) | FR-17 | 提供 (動作保証) |
| 受信セットアップドキュメント | FR-18 | 提供 (README) |

---

## 9. 今後の検討事項

- RenderTexture の永続化対象化 (FR-07 の拡張)
- OSC / DMX / 外部制御系との連携 API 追加
- HDRP 対応
- macOS / Linux 対応 (Syphon ブリッジ)
- NDI 等、ネットワーク経由の映像伝送バックエンドの追加
- 複数 Unity インスタンス同時起動時のセンダー名衝突回避ガイドラインの整備
- 受信側アプリのプリセット (OBS シーンコレクション / TouchDesigner toe ファイル) の参考配布
- ライセンス確定
