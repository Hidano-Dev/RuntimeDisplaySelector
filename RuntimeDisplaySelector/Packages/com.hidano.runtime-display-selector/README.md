# Runtime Display Selector

Unity URP 向け、実行時に Camera / RenderTexture を論理ディスプレイへアサインし、Spout センダーで送出するパッケージ。

## Overview

Runtime Display Selector は、Unity 実行時に任意の Camera または RenderTexture を OS が認識する論理ディスプレイ番号へアサインし、その映像を Spout センダー経由で OBS Studio / TouchDesigner などの受信アプリに送出するための Unity パッケージです。本パッケージは Ports and Adapters アーキテクチャを採用し、コアロジックはピュア C# で実装されています。映像伝送・永続化・ディスプレイ列挙はすべて抽象インターフェース (`IDisplayInfoProvider` / `ISpoutSenderStore` / `IDisplayAssigner` / `IAssignmentStore`) の背後に隠蔽され、差し替え可能な構造となっています。

本 `package-foundation` spec の時点では、パッケージ骨格とコア抽象層のみが提供され、具象実装・MonoBehaviour Facade・Inspector UI・サンプルシーンは後続 spec で追加されます。

`spout-sender-integration` spec の追加により、`ISpoutSenderStore` の KlakSpout 具象実装 (`KlakSpoutSenderStore`) と公開例外型 `SpoutSenderCreationException` が Runtime アセンブリに導入されました。これらは KlakSpout (`jp.keijiro.klak.spout` 2.0.6 以上) を薄くラップし、`Klak.Spout.*` 名前空間の型を公開 API に一切漏出させずに Camera モード / Texture モードの Spout 送信を提供します。

## Requirements

- **Unity**: 6.3 (`6000.3`) 以上
- **Render Pipeline**: Universal Render Pipeline (URP)
- **対応プラットフォーム**: Windows Standalone
- **映像伝送方式**: Spout (Windows 専用)

## Installation

本パッケージは `jp.keijiro.klak.spout` に依存しており、Keijiro scoped registry を利用して取得する必要があります。以下の手順でインストールしてください。

### 1. Keijiro Scoped Registry の追加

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

または、Unity Editor のメニューから `Edit > Project Settings > Package Manager > Scoped Registries` を開き、同等の設定を追加しても構いません。

### 2. パッケージのインストール

#### A. Git URL 経由で取得する場合

`Packages/manifest.json` の `dependencies` セクションに以下を追加します。

```json
{
  "dependencies": {
    "com.hidano.runtime-display-selector": "https://github.com/Hidano/RuntimeDisplaySelector.git?path=RuntimeDisplaySelector/Packages/com.hidano.runtime-display-selector"
  }
}
```

> **注意**: 本リポジトリはリポジトリ直下ではなく `RuntimeDisplaySelector/Packages/com.hidano.runtime-display-selector/` にパッケージ本体を配置しているため、Git URL 配布の際は `?path=RuntimeDisplaySelector/Packages/com.hidano.runtime-display-selector` を末尾に付与する必要があります。

#### B. ローカルパス参照 (embedded package) の場合

Unity プロジェクトの `Packages/` ディレクトリ配下にパッケージルート (`com.hidano.runtime-display-selector/`) を配置することで、Unity Package Manager が自動的に embedded package として認識します。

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

## Dependencies and Licenses

本パッケージは以下の外部依存を持ちます。

| Dependency | Version | License | Notes |
|---|---|---|---|
| `com.unity.render-pipelines.universal` (URP) | Unity 6.3 同梱版 (17.3.0 以上) | Unity Companion License | Unity 公式パッケージ |
| `jp.keijiro.klak.spout` (KlakSpout) | 2.0.6 以上 | [Unlicense](https://unlicense.org/) | Keijiro scoped registry 経由で取得 |
| `com.unity.nuget.newtonsoft-json` (Newtonsoft.Json for Unity) | 3.2.1 以上 | MIT | Unity 公式配布の Newtonsoft.Json |

各依存ライブラリのライセンス全文および著作権表記は、それぞれの配布元を参照してください。

> **MIT × Unlicense の併用について**: 本パッケージは MIT License、依存ライブラリの KlakSpout (`jp.keijiro.klak.spout`) は Unlicense (パブリックドメイン同等) で配布されています。両ライセンスは互いに互換性があり、本パッケージを MIT のまま再配布する際に KlakSpout 側の追加義務 (帰属表示等) は発生しません (Unlicense は条件なし)。

## License

本パッケージは MIT License の下で配布されます。詳細は同梱の [LICENSE](./LICENSE) ファイルを参照してください。
