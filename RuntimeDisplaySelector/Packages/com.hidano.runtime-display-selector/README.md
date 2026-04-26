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

## Receiver Setup (Placeholder)

Spout 経由で送出された映像を他アプリケーションで受信する場合の設定概要を記載します。詳細な手順は後続 `samples-and-docs` spec で提供されます。

### OBS Studio

Spout2 プラグインを導入することで、OBS Studio から Spout センダーを映像ソースとして取り込むことができます。具体的なセットアップ手順は `samples-and-docs` spec に委譲します。

### TouchDesigner

TouchDesigner は標準機能として Spout In TOP をサポートしており、追加プラグイン不要で Spout センダー映像を取り込むことができます。具体的なセットアップ手順は `samples-and-docs` spec に委譲します。
