# RuntimeDisplaySelector

> This package is currently documented in Japanese only.

## 概要

- **パッケージ名**: `com.hidano.runtime-display-selector`
- **目的**: Unity 実行時に任意の Camera または RenderTexture を OS が認識する論理ディスプレイ番号へアサインし、その映像を Spout センダー経由で受信側アプリ (OBS Studio / TouchDesigner 等) へ送出するための Unity パッケージ。
- **対応 Unity バージョン**: Unity 6.3 (`6000.3`) 以上 / Universal Render Pipeline (URP)
- **対応プラットフォーム**: Windows x86 / x64 Standalone および Unity Editor の Play Mode (Windows 上)

## インストール

本パッケージは Keijiro scoped registry 経由で配布される `jp.keijiro.klak.spout` (KlakSpout) と、Unity 公式の `com.unity.nuget.newtonsoft-json` (Newtonsoft.Json for Unity) に依存します。下記 3 節の手順に従い、まず Keijiro scoped registry を Unity プロジェクトへ登録した上で、Git URL 方式または `Packages/manifest.json` への直接記述のいずれかで本パッケージを追加してください。

### 1. Keijiro scoped registry の追加

Unity プロジェクトの `Packages/manifest.json` の `scopedRegistries` セクションに以下のエントリを追加します。

```json
{
  "scopedRegistries": [
    {
      "name": "Keijiro",
      "url": "https://registry.npmjs.com",
      "scopes": [
        "jp.keijiro"
      ]
    }
  ]
}
```

または、Unity Editor のメニューから `Edit > Project Settings > Package Manager > Scoped Registries` を開き、`Name = Keijiro` / `URL = https://registry.npmjs.com` / `Scope(s) = jp.keijiro` を設定して同等のエントリを追加することもできます。

### 2. Git URL 方式 (Unity Package Manager の「Add package from git URL」)

Unity Editor で `Window > Package Manager` を開き、左上の `+` メニューから `Add package from git URL...` を選択し、以下の URL を入力してインストールします。

```
https://github.com/hidano/RuntimeDisplaySelector.git?path=RuntimeDisplaySelector/Packages/com.hidano.runtime-display-selector
```

> **注意**: 本リポジトリはリポジトリ直下ではなく `RuntimeDisplaySelector/Packages/com.hidano.runtime-display-selector/` にパッケージ本体を配置しているため、Git URL 配布の際は `?path=RuntimeDisplaySelector/Packages/com.hidano.runtime-display-selector` を末尾に付与する必要があります。

特定のタグまたはコミットへ pin する場合は、URL の末尾に `#{tag}` または `#{commit}` を追加します。

```
# タグでピン留めする例 (例: 0.1.0)
https://github.com/hidano/RuntimeDisplaySelector.git?path=RuntimeDisplaySelector/Packages/com.hidano.runtime-display-selector#0.1.0

# コミットハッシュでピン留めする例 (短縮形ハッシュ)
https://github.com/hidano/RuntimeDisplaySelector.git?path=RuntimeDisplaySelector/Packages/com.hidano.runtime-display-selector#1a2b3c4
```

### 3. `Packages/manifest.json` への直接記述

Git URL 方式の代替として、`Packages/manifest.json` の `dependencies` セクションに以下のエントリを直接記述することでも導入できます。

```json
{
  "dependencies": {
    "com.hidano.runtime-display-selector": "https://github.com/hidano/RuntimeDisplaySelector.git?path=RuntimeDisplaySelector/Packages/com.hidano.runtime-display-selector"
  }
}
```

> **メンテナ向けメモ**: 上記 URL に含まれる `hidano/RuntimeDisplaySelector` はリリース前差し替え用のトークンです。公開リポジトリの所有者 / 名が確定次第、本パッケージ配下を `grep` で一括置換します。詳細は本 README 末尾の「リリース前差し替えチェックリスト (メンテナ向け)」章 (後続タスクで追加) を参照してください。

## 依存関係

本パッケージは以下の外部依存を持ちます。

| 依存ライブラリ | 必須バージョン | 取得元 |
|---|---|---|
| `com.unity.render-pipelines.universal` (Universal Render Pipeline) | Unity 6.3 同梱版 (17.3.0 以上) | Unity 公式 (Unity Registry に同梱) |
| `jp.keijiro.klak.spout` (KlakSpout) | 2.0.6 以上 | Keijiro scoped registry (`https://registry.npmjs.com`, scope `jp.keijiro`) |
| `com.unity.nuget.newtonsoft-json` (Newtonsoft.Json for Unity) | 3.2.1 以上 | Unity 公式 (Unity Registry に同梱) |

各依存ライブラリのライセンス全文および著作権表記は、それぞれの配布元を参照してください。

## ライセンス

本パッケージは MIT License の下で配布されます。詳細はパッケージルート同梱の [LICENSE](./LICENSE) ファイルを参照してください。

## 受信側アプリケーションのセットアップ

本パッケージは Unity プロセスから Spout センダーとして映像を送出します。送出された映像は、同一 Windows ホスト上で動作する他アプリケーション (受信側アプリ) で取り込み、配信・録画・プロジェクション等の用途に利用します。本章では一次保証対象である **OBS Studio + obs-spout2-plugin** および **TouchDesigner** の 2 アプリについてセットアップ手順を記載します。

> **補足**: 本パッケージは Spout センダーの送出までを責務とし、受信側アプリのインストール・シーン構成・物理ディスプレイへの割り当ては利用者側で管理してください。なお、OBS シーンコレクション (`.json`) や TouchDesigner プロジェクト (`.toe`) は v0.1.0 では同梱しません。

### OBS Studio + obs-spout2-plugin

OBS Studio で本パッケージのセンダー映像を取り込むには、サードパーティ製プラグイン **`obs-spout2-plugin` v1.9.0 以上** が必要です。本パッケージは公式配布元 ([Off-World-Live/obs-spout2-plugin](https://github.com/Off-World-Live/obs-spout2-plugin)) のリリース版を前提として動作確認しています。OBS Studio 本体は、`obs-spout2-plugin` v1.9.0+ が要求するバージョン (おおむね v30 系以降) を推奨します。

セットアップ手順:

1. **プラグインの導入**: [obs-spout2-plugin の Releases](https://github.com/Off-World-Live/obs-spout2-plugin/releases) から v1.9.0 以上のインストーラーを取得し、利用中の OBS Studio に導入します。導入後 OBS を再起動してください。
2. **ソースに `Spout2 Capture` を追加**: OBS Studio のシーンに対して「ソース」パネルの `+` ボタンから `Spout2 Capture` を追加し、任意の名前 (例: `RuntimeDisplaySelector_Display_0`) を付与します。
3. **センダー名の選択**: 追加した `Spout2 Capture` ソースのプロパティを開き、`Spout Senders` (またはセンダー一覧) ドロップダウンから本パッケージが送出するセンダー名 `RuntimeDisplaySelector_Display_{index}` (`{index}` は論理ディスプレイ番号、既定プリフィックスは `RuntimeDisplaySelector_Display_`) を選択します。Unity 側を Play Mode で起動してから OBS のドロップダウンを開くとセンダー一覧に表示されます。
4. **特定ディスプレイへの全画面出力**: OBS のプレビューまたは該当ソースを右クリックし「全画面プロジェクタ (Fullscreen Projector)」 → 出力先の物理ディスプレイを選択することで、受信した映像を任意の物理ディスプレイへ全画面で表示できます。複数ディスプレイへ出力する場合は OBS の複数インスタンス起動か後述の構成例を参照してください。
5. **配信・録画との統合**: `Spout2 Capture` ソースは通常の OBS ソースとして扱われるため、配信 (`配信開始`) や録画 (`録画開始`)、リプレイバッファ等の機能と問題なく組み合わせられます。配信ビットレート / 録画コーデック等は OBS 側の設定に従います。

### TouchDesigner

TouchDesigner は標準機能として `Spout In TOP` を備えており、追加プラグインを導入せずに本パッケージのセンダー映像を取り込めます。推奨バージョンは **TouchDesigner 2023 系以降** です (Spout In TOP は長期にわたり標準機能として提供されているため、より古いビルドでも動作する可能性はありますが、動作確認は 2023 系以降で実施しています)。

セットアップ手順:

1. **Spout In TOP の追加**: TouchDesigner プロジェクトに `Spout In TOP` (Operator → TOP → Spout In) を追加します。
2. **`Sender Name` の設定**: 追加した Spout In TOP のパラメータパネルで `Sender Name` に本パッケージのセンダー名 `RuntimeDisplaySelector_Display_{index}` を入力します。Unity 側を Play Mode で起動した状態で `Active` を有効化すると、Unity の出力映像が TOP に流入します。
3. **Perform モードの有効化と対象ディスプレイ指定**: 出力先の `Window COMP` を作成し、`Operator` パラメータに前段の Spout In TOP (またはそれを経由する合成チェーンの末尾 TOP) を指定します。`Window COMP` の `Monitor` パラメータで対象物理ディスプレイを選択し、`Perform Mode` (F1 キー) を有効化することで対象ディスプレイへ全画面出力されます。
4. **複数センダー受信・レイヤ合成・Projection Mapping**: 複数の Spout In TOP を並列に配置することで複数センダーを同時受信できます。`Composite TOP` / `Over TOP` 等で受信レイヤを合成したり、Projection Mapping ユースケースでは `CamSchnappr` や `Kantan Mapper` 等のコンポーネントと組み合わせる運用例があります (これらの詳細は TouchDesigner 公式ドキュメントを参照)。

### 複数ディスプレイ運用時の推奨シーン構成例

複数の物理ディスプレイへそれぞれ独立した映像を出力したい場合の典型的な構成例を以下に示します。

- **Unity 側**: 1 つの Unity プロセス内で Display 0 / Display 1 / Display 2 にそれぞれ Camera または RenderTexture をアサインし、3 本のセンダー (`RuntimeDisplaySelector_Display_0` / `RuntimeDisplaySelector_Display_1` / `RuntimeDisplaySelector_Display_2`) を送出します。
- **受信側 (OBS Studio パターン)**: OBS Studio を 3 インスタンス起動するか、1 インスタンス内に 3 シーンを作成し、各シーンに `Spout2 Capture` ソースを 1 つずつ配置して上記 3 センダー名を割り当てます。各シーン (またはインスタンス) の全画面プロジェクタ出力先を物理ディスプレイ 1 / 2 / 3 へそれぞれ振り分けます。
- **受信側 (TouchDesigner パターン)**: 1 つの TouchDesigner プロジェクト内に 3 つの `Spout In TOP` を配置して上記 3 センダーを受信し、3 つの `Window COMP` を作成して `Monitor` パラメータでそれぞれ物理ディスプレイ 1 / 2 / 3 を指定し、Perform モード有効化により 3 ディスプレイ同時全画面出力を実現します。

なお、どの受信センダーをどの物理ディスプレイへ出力するかの組み合わせは受信側アプリのシーン / プロジェクト設定として決定されるため、本パッケージの管理範囲外です (後述「注意」を参照)。

### 解像度・色空間・アルファ扱い

本パッケージのセンダー出力には以下の制約があります。受信側アプリの設定もこれに合わせてください。

- **送信フォーマットは R8G8B8A8 UNorm 固定**: KlakSpout 仕様により、本パッケージから送出される全センダーのフォーマットは R8G8B8A8 UNorm に固定されます。受信側アプリ側でフォーマット変換は不要です。
- **HDR / 10bit 以上のフォーマットは非対応**: R16G16B16A16_FLOAT 等の HDR / 10bit 以上のフォーマットは v0.1.0 では非対応です。HDR ワークフローを構築したい場合はトーンマッピング後の SDR 出力を送出してください。
- **アルファ出力は Texture モード + URP Alpha Output を推奨**: アルファ透過付きで送出したい場合は、Camera モードではなく `AssignRenderTexture` (Texture モード) と URP の Alpha Output を組み合わせる構成を推奨します。詳細は本 README の `Spout Sender Integration` 節および URP の Alpha Output ドキュメントを参照してください。
- **受信側は sRGB 色空間が前提**: 送出される映像は sRGB 色空間として扱われます。受信側アプリ (OBS Studio / TouchDesigner) のカラーマネジメント設定は sRGB を前提としてください。Linear / Rec.2020 等の別色空間で受信すると意図しない色調になります。

### 注意: 受信側のディスプレイ割り当ては本パッケージの管理範囲外

本パッケージは Unity プロセスから論理ディスプレイ番号付きの Spout センダーを送出するまでを責務とします。**どの受信センダーをどの物理ディスプレイへ全画面出力するか** は受信側アプリ (OBS Studio / TouchDesigner / その他) のシーン構成およびウィンドウ / モニタ設定として利用者側で管理する必要があります。Unity 側の Display 0 / 1 / 2 と物理ディスプレイ 1 / 2 / 3 の対応関係は受信側で任意に組み替え可能であり、本パッケージはその対応を強制しません。運用にあたっては Unity プロジェクトと受信側アプリのシーン / プロジェクトをセットでバージョン管理することを推奨します。

### 動作保証対象外だが利用可能な他 Spout 対応アプリ

本パッケージが一次保証対象とするのは前述の OBS Studio + obs-spout2-plugin および TouchDesigner の 2 アプリのみですが、Spout プロトコルに対応する以下のアプリでもセンダーを受信して利用できることが知られています。ただし v0.1.0 ではこれらの動作確認は行っておらず、**動作保証対象外** です。

- **Resolume Arena / Avenue**: VJ ソフト。Spout 入力 ソースとしてセンダーを受信可能。
- **MadMapper**: プロジェクションマッピングソフト。Spout 入力に対応。
- **vvvv**: ビジュアルプログラミング環境。Spout 受信ノードを提供。
- **Notch**: リアルタイム VFX ツール。Spout 受信に対応するモジュールあり。

これら他アプリでの利用において発生した問題は、本パッケージの不具合報告対象外となります。サポートが必要な場合は OBS Studio または TouchDesigner への切替をご検討ください。

## Usage (Coming Soon)

本 spec (`package-foundation`) では、コア抽象層の型シグネチャのみが提供されます。具体的な利用方法 (MonoBehaviour Facade・Inspector UI・サンプルシーン) は後続 spec にて追加される予定です。

### Spout Sender Integration (本 spec 成果物)

`spout-sender-integration` spec で追加された Runtime 公開型の利用方針は以下のとおりです。

- `KlakSpoutSenderStore` は `ISpoutSenderStore` の KlakSpout 具象実装です。`new KlakSpoutSenderStore()` または `new KlakSpoutSenderStore(SenderNamingPolicy)` で構築できます (`entry-point-facade` spec の Facade MonoBehaviour が `Awake()` で自動的に `new` する想定)。
- `AssignCamera(displayIndex, senderName, camera)` は KlakSpout の Camera 送信モードを、`AssignRenderTexture(displayIndex, senderName, renderTexture)` は Texture 送信モードを論理ディスプレイ番号にバインドします。
- すべての公開メソッドは Unity メインスレッド前提です。
- 公開 API のシグネチャに `Klak.Spout.*` 名前空間の型は一切露出しません (`KlakSpoutSenderStore` / `SpoutSenderCreationException`)。

### 推奨構成

| ユースケース | 推奨モード | 補足 |
|---|---|---|
| 通常の Camera 描画結果送出 | Camera モード (`AssignCamera`) | URP の出力をそのまま Spout で送出する典型構成 |
| アルファ透過付きで送出したい | Texture モード (`AssignRenderTexture`) + URP の Alpha Output | RenderTexture を URP Alpha Output で書き出してから Texture モードで送出します |
| ポストエフェクト合成済み映像 / オフスクリーンレンダ先の送出 | Texture モード (`AssignRenderTexture`) | RenderTexture を任意のレンダパスで構築して送出できます |

### 送信フォーマット制約

KlakSpout 仕様により、送信フォーマットは **R8G8B8A8 UNorm 固定** です。HDR / 10bit 以上 / 別 DXGI フォーマット (例: R16G16B16A16_FLOAT) への差し替えは本ラッパー層では行いません。入力 RenderTexture のフォーマット変換も本ラッパー層では行わず、KlakSpout 側の挙動 (フォーマット不一致時の送出可否) をそのまま委譲します。

### 入力 Camera への副作用

`AssignCamera` は入力 `Camera` の `allowHDR` / `targetTexture` / `cameraType` / `rect` 等のプロパティを副作用として書き換えません。利用側 Camera の構成は呼び出し前後で完全に保たれます。

