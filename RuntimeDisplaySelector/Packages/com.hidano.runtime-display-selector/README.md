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

> **メンテナ向けメモ**: 上記 URL に含まれる `hidano/RuntimeDisplaySelector` はリリース前差し替え用のトークンです。公開リポジトリの所有者 / 名が確定次第、本パッケージ配下を `grep` で一括置換します。詳細は本 README 末尾の「リリース前差し替えチェックリスト (メンテナ向け)」章を参照してください。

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

## FAQ / Troubleshooting

本章は、上流仕様 (`assignment-persistence` / `display-info-provider` / `display-assignment` / `spout-sender-integration`) で「設計フェーズで補償」「運用ドキュメントで補償」とフラグ付けされた既知のリスク (R-* / D-*) を、現場運用者向けの対処ガイドとしてドキュメント側で引き受けるためのセクションです。各項目は **(a) 症状 / 状況**、**(b) 原因**、**(c) 対処手順**、**(d) 関連する上流 spec / 要件への参照** の 4 要素で統一して記述されています。

### 1. StreamingAssets 配下への書き込みに失敗する

- **症状 / 状況**: `RuntimeDisplaySelector.SaveAssignments(null)` を呼び出した、または Inspector の `AssignmentFilePath` を未設定のまま自動 Save が実行されたタイミングで、Unity Console に `Debug.LogError`「保存に失敗しました ...」が記録され JSON ファイルが生成されない。代表的な発生ケースは Windows の `C:\Program Files\` 配下や `C:\Program Files (x86)\` 配下に Standalone ビルドをインストールしている場合、または企業環境で `StreamingAssets` ディレクトリが書き込み禁止に設定されている場合です。
- **原因**: 本パッケージの既定保存先は `StreamingAssets/runtime-display-selector.json` (`assignment-persistence` Req 3.2 / D-4) ですが、`StreamingAssets` は Unity 公式仕様上「読み取り専用と扱われるべきディレクトリ」として設計されており、書き込み可否はインストール先のファイルシステム権限に完全に依存します (親要求定義書 FR-09)。Program Files 配下では UAC によりユーザー領域への書き込みが制限されるため、この既定パスは破綻します。
- **対処手順**: 保存先を `Application.persistentDataPath` 配下の書き込み可能ディレクトリ (例: `%LOCALAPPDATA%\<CompanyName>\<ProductName>\`) に切り替えてください。切り替え方法は次の 2 経路があります。
  - **Inspector 経由**: シーンに配置した `RuntimeDisplaySelector` Prefab インスタンスを選択し、Inspector の `AssignmentFilePath` フィールドに `Application.persistentDataPath` 配下の絶対パス (例: `C:\Users\<user>\AppData\LocalLow\<Company>\<Product>\runtime-display-selector.json`) を設定する。
  - **API 経由**: スクリプトから明示的に絶対パスを渡す。
    ```csharp
    var path = System.IO.Path.Combine(UnityEngine.Application.persistentDataPath, "runtime-display-selector.json");
    Hidano.RuntimeDisplaySelector.RuntimeDisplaySelector.Current.SaveAssignments(path);
    Hidano.RuntimeDisplaySelector.RuntimeDisplaySelector.Current.RestoreAssignments(path);
    ```
- **関連する上流 spec / 要件**: `assignment-persistence` Req 3.2 (保存先パスの規約とオプション上書き) / D-4 (既定パスの設計判断) / R-A (StreamingAssets 書込失敗時の運用補償)、親要求定義書 FR-09。

### 2. DPI 非 aware 環境で `DisplayInfo.Width/Height` が物理解像度と異なる

- **症状 / 状況**: `IDisplayInfoProvider.GetDisplays()` が返す `DisplayInfo.Width` / `DisplayInfo.Height` の値が実機の物理解像度と乖離する。代表的な再現シナリオは、FHD (1920×1080) 物理パネルに対して NVIDIA DSR (Dynamic Super Resolution) で 4K (3840×2160) を出力解像度として設定している環境において、本パッケージから取得した `Width = 1920` / `Height = 1080` が返り、4K DSR 仮想解像度 (3840×2160) が反映されないというものです。
- **原因**: 本パッケージの `Win32DisplayInfoProvider` は Win32 `EnumDisplayMonitors` / `GetMonitorInfo` API を直接呼び出しますが、これらの API は呼び出し元プロセスの DPI awareness レベルに応じて返す値を仮想化します (`display-info-provider` Req 4 / D-3 / D-4)。Unity プロセスが per-monitor DPI aware として宣言されていない場合、OS が DPI スケーリング後の論理座標値 (= 仮想化された値) を返すため、物理ディスプレイのネイティブ解像度や DSR 仮想解像度が直接得られません。本パッケージは Unity プロセスの DPI awareness を **変更しません** (副作用を避ける設計、`display-info-provider` D-3 / D-4)。DPI awareness の宣言は Unity プロジェクト側 / アプリマニフェスト側の責務として明示的に分離しています。
- **対処手順**: Unity プロセスを per-monitor DPI aware として宣言してください。
  - **Player Settings 経由**: `Edit > Project Settings > Player > Resolution and Presentation` を開き、`DPI Aware` 系のオプション (Unity バージョンにより `Allow Fullscreen Switch`、`DPI Awareness` 等の名称で提供される場合があります) を有効化します。
  - **アプリマニフェスト経由 (Standalone Windows ビルド)**: ビルド出力先の `<AppName>.exe.manifest` (または `app.manifest`) に per-monitor DPI 宣言を追加します。
    ```xml
    <asmv3:windowsSettings>
      <dpiAware xmlns="http://schemas.microsoft.com/SMI/2005/WindowsSettings">true/PM</dpiAware>
      <dpiAwareness xmlns="http://schemas.microsoft.com/SMI/2016/WindowsSettings">PerMonitorV2</dpiAwareness>
    </asmv3:windowsSettings>
    ```
  上記いずれかの手段で per-monitor DPI aware 宣言を行ったあと再ビルド / 再起動すると、`DisplayInfo.Width` / `Height` が物理解像度 (または DSR 仮想解像度) と一致するようになります。なお、特定の Unity マイナーバージョン / 特定 GPU ドライバでの挙動差分は **検証未了** です。
- **関連する上流 spec / 要件**: `display-info-provider` Req 4 (DPI awareness 前提) / D-3 (本パッケージは DPI awareness を変更しない方針) / D-4 (Win32 直接呼び出しの DPI 仮想化) / R-C (DPI 非 aware 環境での仮想化値返却警告)。

### 3. 兄弟 Camera の動的増減で JSON 復元時に対象 Camera が見つからない

- **症状 / 状況**: `RuntimeDisplaySelector.RestoreAssignments(null)` を呼び出したタイミングで、Unity Console に `Debug.LogWarning`「対応する Camera が見つからない CameraPath: <Hierarchy パス>」が 1 件以上記録され、該当アサインがスキップされて適用されない。代表的な発生ケースは、保存時に同名兄弟 Camera が `Cameras/Camera[0]` / `Cameras/Camera[1]` の 2 個並んでいた状態で JSON を出力したあと、復元時にそのうち 1 個が `Destroy` されたことで兄弟インデックスがずれた、または並び順が動的に並べ替えられたといった状況です。
- **原因**: 本パッケージは `display-assignment` Req 9.4 で定義された `name[idx]` 形式 (0 始まりの兄弟インデックス) で Camera Hierarchy を識別文字列化します。同名兄弟の動的増減や並び順入れ替えにより、保存時のインデックスと復元時のインデックスが乖離した場合、`CameraPath` 文字列ベースの逆引きが失敗します (`assignment-persistence` R-C: 兄弟 Camera インデックス揺れ時の手編集ガイド)。これは「シーン構造のスナップショットと JSON のスナップショットの整合性」が利用側の Camera ライフサイクル管理の責務であるという設計判断に基づいています。
- **対処手順**: 既定保存先 `StreamingAssets/runtime-display-selector.json` (または `AssignmentFilePath` で上書きしている場合はそのパス) の JSON ファイルをエディタで開き、`Records` 配列内の該当エントリの `CameraPath` フィールドを実シーン状態に合わせて手編集します。具体例として、`Cameras/Camera[1]` を指していたエントリを Camera 0 削除後の現状に合わせて `Cameras/Camera[0]` へ書き換える場合、次の 1 行を変更します。
  ```jsonc
  // 編集前
  { "CameraPath": "Cameras/Camera[1]", "DisplayIndex": 1, "ViewportRect": null, "SenderName": null }
  // 編集後
  { "CameraPath": "Cameras/Camera[0]", "DisplayIndex": 1, "ViewportRect": null, "SenderName": null }
  ```
  保存後に再度 `RestoreAssignments(null)` を呼び出すと、当該 Camera が解決されアサインが適用されます。`DontDestroyOnLoad` 配下の Camera を指す場合は `[DontDestroyOnLoad]/<Hierarchy パス>`、加算ロードシーン配下の Camera を指す場合は `<sceneName>::<Hierarchy パス>` のプレフィックスを付与する点に注意してください (`display-assignment` Req 9 のプレフィックス規則)。
- **関連する上流 spec / 要件**: `display-assignment` Req 9.4 (兄弟インデックス記法) / Req 9.7 (CameraPath エッジケース全般)、`assignment-persistence` R-C (兄弟 Camera インデックス揺れ時の手編集ガイド)。

### 4. 他 Unity アプリ / 他プロセスとの Spout センダー名衝突が疑われる

- **症状 / 状況**: 受信側アプリ (OBS Studio の `Spout2 Capture` ソース、または TouchDesigner の `Spout In TOP`) のセンダー候補一覧に、本パッケージから送出していないはずのセンダー名 `RuntimeDisplaySelector_Display_{index}` が表示される、または受信中の映像が突然別プロセスの出力に切り替わる / 重複したように見える。複数の Unity プロセス (例: Editor Play Mode と Standalone ビルドを同時起動) を同一 Windows ホスト上で動かしている場合に発生しやすい状況です。
- **原因**: 本パッケージは `spout-sender-integration` D-7 において **「別プロセスとのセンダー名衝突を能動的に検知しない」** という方針を意図的に採用しています。Spout プロトコル自体がプロセス間の名前衝突を OS レベルで検知 / 排他する仕組みを持たず、プロセスごとに独立してセンダー名を登録する設計のため、複数プロセスから同名センダーを送出すると受信側からは「最後に登録されたもの」または「先に登録されたもの」が見える挙動となります (受信側アプリの実装に依存)。本パッケージはこの衝突を検知 / 警告 / 自動回避しません。
- **対処手順**: 次の 2 段階で対処します。
  1. **受信側アプリでセンダー名一覧を確認する**: OBS Studio では `Spout2 Capture` ソースのプロパティを開き `Spout Senders` ドロップダウンに表示される全センダー名を列挙します。TouchDesigner では `Spout In TOP` の `Sender Name` パラメータのドロップダウンに表示される一覧を列挙します。意図しないプロセスから同名センダーが登録されていないか確認します。
  2. **`SenderNamingPolicy` のプリフィックスを上書きする**: 衝突が確認された場合、本パッケージ側のセンダー名プリフィックス (既定: `RuntimeDisplaySelector_Display_`) を一意な値に変更します。設定経路は次の 2 つで、いずれも等価です (`entry-point-facade` Req 7.2)。
     - **Inspector 経由**: `RuntimeDisplaySelector` Prefab インスタンスの `SenderNamingPolicy` 関連フィールド (Inspector 上のプリフィックス文字列) を一意な値 (例: `MyApp_Display_`) に書き換える。
     - **API 経由**:
       ```csharp
       var policy = new Hidano.RuntimeDisplaySelector.SenderNamingPolicy("MyApp_Display_");
       Hidano.RuntimeDisplaySelector.RuntimeDisplaySelector.Current.SenderNamingPolicy = policy;
       ```
  プリフィックス変更後は受信側アプリのセンダー名指定 (OBS の `Spout2 Capture` プロパティ / TouchDesigner の `Sender Name`) も新しい名前に追従して更新する必要があります。
- **関連する上流 spec / 要件**: `spout-sender-integration` D-7 (センダー名衝突非検知方針)、`package-foundation` Req 8 (`SenderNamingPolicy` 型の定義)、`entry-point-facade` Req 7.2 (Inspector 設定と API の等価性、`SenderNamingPolicy` プロパティ設定経路)、親要求定義書 FR-04 (プリフィックス上書きによる衝突回避)。

> **補足**: 上記 4 項目以外で運用上の問題が発生した場合は、まず関連する上流 spec の要件定義書を参照し、`Risks/Considerations` 節に記載されている R-* / D-* 項目に該当しないかを確認してください。本 FAQ で扱う範囲を超える事項 (例: OBS / TouchDesigner 自体のバグ、特定 GPU ドライバでの Spout 動作差分、特定 Unity マイナーバージョン固有の挙動) は **検証未了** または **将来要件** として扱われ、0.2.0 以降の派生 spec で個別に対応する方針です。

## リリース前差し替えチェックリスト (メンテナ向け)

本章はパッケージのメンテナがリリースコミットを作成する直前に実施する差し替え作業を定義します。本パッケージ配下のドキュメント (README.md / CHANGELOG.md) には、リリース時に実値へ機械的に置換する **grep 可能なプレースホルダトークン** が意図的に 2 種類埋め込まれており、これらをすべて実値に置換した上でリリースタグを切る運用とします。利用者向けの記述ではなく、リリースワークフロー上の手順書として位置付けられます。

### 差し替え必須トークン一覧

リリース時に以下の 2 トークンを grep で一括置換します。両トークンは英数字とハイフンのみで構成され、本パッケージが生成する Markdown / JSON / コードコメントにおいて、下表記載の用途以外の文脈 (通常文中、固有名詞、コード例の値、サンプル日付等) で出現することはありません。

| トークン | 用途 | 出現想定箇所 | リリース時の置換先 |
|---|---|---|---|
| `hidano/RuntimeDisplaySelector` | Git URL のリポジトリ所有者 / 名 | `README.md` のインストール章および本章、`CHANGELOG.md` 等で Git URL を引用する場合 | 実際の GitHub リポジトリ所有者 / 名 (例: `acme-org/RuntimeDisplaySelector`) |
| `YYYY-MM-DD` | `CHANGELOG.md` の `## [0.1.0] - YYYY-MM-DD` 見出し 1 箇所 | `CHANGELOG.md` の 0.1.0 エントリ日付 | 実際のリリース日 (ISO 8601 形式、例: `2026-05-15`) |

### grep による出現箇所の網羅確認手順

リリースコミット作成前に、本パッケージ配下のすべての出現箇所を以下のコマンドで列挙し、置換対象に漏れがないことを目視確認してください。

```bash
# Git URL 用トークンの出現箇所をすべて列挙する
grep -rn "hidano/RuntimeDisplaySelector" ./RuntimeDisplaySelector/Packages/com.hidano.runtime-display-selector/

# CHANGELOG 日付トークンの出現箇所を列挙する (CHANGELOG.md の 0.1.0 エントリ 1 箇所のみがヒットする想定)
grep -rn "YYYY-MM-DD" ./RuntimeDisplaySelector/Packages/com.hidano.runtime-display-selector/CHANGELOG.md
```

`hidano/RuntimeDisplaySelector` の出現箇所は本 README のインストール章 (Git URL 方式の URL 文字列、`Packages/manifest.json` への直接記述例、メンテナ向けメモ) および本「リリース前差し替えチェックリスト」章を主対象とし、加えて `CHANGELOG.md` 0.1.0 エントリ内で本トークン規約の確立を `Added` として記述する箇所 (`samples-and-docs` Req 13 由来) でも引用します。これら以外の箇所でヒットした場合は誤入と見なし修正してください。`YYYY-MM-DD` は `CHANGELOG.md` の `## [0.1.0] - YYYY-MM-DD` 見出し 1 箇所のみがヒットする想定であり、他箇所でヒットした場合は誤入と見なし修正してください。

### 一括置換の実施手順

出現箇所を確認したのち、以下の流れでリリースコミットを作成します。

1. **Git URL の置換**: `hidano/RuntimeDisplaySelector` を実 GitHub リポジトリ所有者 / 名 (例: `acme-org/RuntimeDisplaySelector`) に一括置換します。所有者部分は GitHub の慣例どおり小文字で表記してください。
2. **CHANGELOG 日付の置換**: `CHANGELOG.md` の `## [0.1.0] - YYYY-MM-DD` 見出しの `YYYY-MM-DD` を実際のリリース日 (ISO 8601 形式、例: `2026-05-15`) に置換します。
3. **再確認**: 置換後に再度 `grep` を実行し、いずれのトークンもヒットしないこと (= 出現件数 0) を確認します。残存していた場合は post-release 不整合となるため、この時点で必ず修正してください。
4. **`package.json` の `version` との整合性確認**: `CHANGELOG.md` の最新エントリ見出しのバージョン番号 (`0.1.0`) と `package.json` の `version` フィールド値が完全一致することを確認します。
5. **リリースコミット作成 → タグ付け**: 以上の置換を含めたリリースコミットを作成し、タグ (例: `0.1.0`) を切ります。

### 禁止される曖昧プレースホルダ

差し替え必須項目には次の汎用プレースホルダを **使用しません**。これらの表記は差し替え必須かどうかを `grep` で機械判別できず、本チェックリスト経路に乗らないため置換漏れリスクを生みます。

- `TBD` / `TBA` / `TODO`
- `XXX` / `FIXME` / `HACK`
- `<owner>/<repo>` のような山括弧抽象表記

差し替え必須項目は本章冒頭の 2 トークン (`hidano/RuntimeDisplaySelector` / `YYYY-MM-DD`) に統一し、それ以外の表記は使用しません。

### 未確定項目 (差し替え必須ではない事項) の表記規約

リリース時の差し替え対象 **ではない** が、内容が暫定 / 流動的な項目は次の日本語表記で明示的に区別します。これら 2 表記はリリース時の grep 置換対象から除外され、リリース後のドキュメント追補 / 派生 spec で個別に解消する運用とします。

- **「将来要件」**: v0.1.0 スコープ外で、0.2.0 以降の派生 spec で扱う事項 (例: 英語版 README、OBS シーンコレクション同梱、スクリーンショット素材)。
- **「検証未了」**: 設計上の方針は確定しているが、本 spec 完了時点で実機検証が完了していない事項 (例: 特定 Unity マイナーバージョンでの Spout 動作差分、特定 GPU での DPI 仮想化挙動)。

これらの日本語表記は上記「差し替え必須トークン」とは性質が異なり、リリース時に grep 置換する対象では **ありません**。両者を混同しないよう注意してください。

