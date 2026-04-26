# Runtime Display Selector

Unity 上の `Camera` または `RenderTexture` を Spout センダーとして送出し、受信側アプリ (OBS Studio / TouchDesigner など) から任意の物理ディスプレイへ出力するための Unity パッケージです。

> ドキュメントは現時点で日本語のみです。

## 主な特徴

- 実行時に任意の Camera / RenderTexture を論理ディスプレイ番号にアサインし、Spout センダーとして送出
- 1 プロジェクトから複数センダーを同時送出 (マルチディスプレイ運用)
- アサイン状態の JSON 永続化と復元
- センダー名プリフィックスのカスタマイズ (他アプリ・他プロセスとの名前衝突回避)
- 同一 Camera を複数論理ディスプレイへミラー送出
- 同一論理ディスプレイ内の `ViewportRect` 分割 (Split View)
- アルファ透過送出 (`RenderTexture` モード + URP Alpha Output)
- MonoBehaviour Facade による Inspector 操作と、ランタイム API の双方を提供

## 動作環境

- Unity **6.3 (`6000.3`) 以上**
- Universal Render Pipeline (URP) 17.3.0 以上
- Windows 10 / 11 (x86 / x64 Standalone および Editor Play Mode)

## インストール

本パッケージは [npmjs.com](https://www.npmjs.com/) にて配布される予定です。Unity Package Manager の Scoped Registry 経由で導入してください。

### 1. Scoped Registry を登録

`Edit > Project Settings > Package Manager > Scoped Registries` から追加するか、`Packages/manifest.json` に以下を直接記述します。

```json
{
  "scopedRegistries": [
    {
      "name": "Hidano",
      "url": "https://registry.npmjs.com",
      "scopes": [
        "com.hidano"
      ]
    },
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

> Keijiro レジストリは依存パッケージ `jp.keijiro.klak.spout` (KlakSpout) の取得に必要です。

### 2. パッケージを追加

`Window > Package Manager` を開き、左上の `Packages:` を `My Registries` に切り替えて **Runtime Display Selector** を選び Install します。

`Packages/manifest.json` に直接書く場合は次のとおり。

```json
{
  "dependencies": {
    "com.hidano.runtime-display-selector": "0.1.0"
  }
}
```

### Git URL からのインストール (副次的)

npm レジストリが利用できない環境向けの予備手段として Git URL 方式も使えます。

```
https://github.com/hidano/RuntimeDisplaySelector.git?path=RuntimeDisplaySelector/Packages/com.hidano.runtime-display-selector
```

特定タグ / コミットへ pin する場合は URL 末尾に `#0.1.0` のように付与してください。

## 依存関係

| パッケージ | バージョン | 取得元 |
|---|---|---|
| `com.unity.render-pipelines.universal` | 17.3.0 以上 | Unity Registry |
| `jp.keijiro.klak.spout` | 2.0.6 以上 | Keijiro scoped registry |
| `com.unity.nuget.newtonsoft-json` | 3.2.1 以上 | Unity Registry |

## クイックスタート

### Inspector から使う

1. シーンに `RuntimeDisplaySelector` Prefab (`Packages/Runtime Display Selector/Runtime/Prefabs/RuntimeDisplaySelector.prefab`) を配置します。
2. Inspector の `Initial Assignments` リストに、対象 Camera (または RenderTexture) と論理ディスプレイ番号を追加します。
3. 必要に応じて `Sender Naming Policy` のプリフィックス (既定: `RuntimeDisplaySelector_Display_`) を変更します。
4. Play Mode で起動すると、各エントリが Spout センダーとして送出されます。

### スクリプトから使う

```csharp
using Hidano.RuntimeDisplaySelector;

var selector = RuntimeDisplaySelector.Current;

// Camera をディスプレイ 0 にアサイン
selector.AssignCameraToDisplay(myCamera, displayIndex: 0);

// RenderTexture をディスプレイ 1 にアサイン (アルファ透過などの用途)
selector.AssignRenderTextureToDisplay(myRenderTexture, displayIndex: 1);

// 解除
selector.UnassignDisplay(displayIndex: 0);

// アサイン状態を保存 / 復元
selector.SaveAssignments();
selector.RestoreAssignments();

// センダー名プリフィックスをコードから変更
selector.SenderNamingPolicy = new SenderNamingPolicy("MyApp_Display_");

// 検出されたディスプレイ一覧を取得
foreach (var d in selector.GetDisplays())
{
    Debug.Log($"Display {d.Index}: {d.FriendlyName} ({d.Width}x{d.Height})");
}
```

送出されるセンダー名は `<prefix><displayIndex>` (例: `RuntimeDisplaySelector_Display_0`) となります。受信側アプリでこの名前を選択してください。

## サンプル

Package Manager 上で本パッケージを選択し、`Samples` タブから個別にインポートできます。

- **Minimal Display Assignment** — Camera を論理ディスプレイ 0 にアサインする最小例
- **Split View (Multiple Cameras)** — 複数 Camera を 1 つの論理ディスプレイに `ViewportRect` で分割配置
- **Runtime Switching (API)** — `RuntimeDisplaySelector.Current` 経由でキー入力からアサインを動的に切り替え

## アサイン状態の保存先

既定の保存先は `StreamingAssets/runtime-display-selector.json` です。Standalone を Program Files 配下にインストールするなど `StreamingAssets` が書き込み禁止になる環境では、`Application.persistentDataPath` 配下の絶対パスを Inspector の `Assignment File Path` または API 引数で指定してください。

```csharp
var path = System.IO.Path.Combine(
    Application.persistentDataPath,
    "runtime-display-selector.json");

selector.AssignmentFilePath = path;
selector.SaveAssignments();
selector.RestoreAssignments();
```

## トラブルシューティング

### `DisplayInfo.Width` / `Height` が物理解像度と一致しない

NVIDIA DSR や Windows の DPI スケーリング環境で、`GetDisplays()` の返す解像度が実機と乖離することがあります。Unity プロセスを per-monitor DPI aware として宣言してください。

- **Player Settings**: `Edit > Project Settings > Player > Resolution and Presentation` の DPI Awareness 系オプションを有効化
- **アプリマニフェスト** (Standalone Windows): ビルド出力先の `<AppName>.exe.manifest` に以下を追加

```xml
<asmv3:windowsSettings>
  <dpiAware xmlns="http://schemas.microsoft.com/SMI/2005/WindowsSettings">true/PM</dpiAware>
  <dpiAwareness xmlns="http://schemas.microsoft.com/SMI/2016/WindowsSettings">PerMonitorV2</dpiAwareness>
</asmv3:windowsSettings>
```

### 復元時に「対応する Camera が見つからない」と警告が出る

シーン上の同名兄弟 Camera (`Cameras/Camera[0]`, `Cameras/Camera[1]` …) が動的に増減 / 並び替えされると、保存時の兄弟インデックスがずれて復元に失敗することがあります。`runtime-display-selector.json` の `CameraPath` フィールドを実シーンに合わせて手編集してください。

```jsonc
// 編集前
{ "CameraPath": "Cameras/Camera[1]", "DisplayIndex": 1, "ViewportRect": null, "SenderName": null }
// 編集後
{ "CameraPath": "Cameras/Camera[0]", "DisplayIndex": 1, "ViewportRect": null, "SenderName": null }
```

`DontDestroyOnLoad` 配下の Camera は `[DontDestroyOnLoad]/...`、加算ロードシーン配下は `<sceneName>::...` のプレフィックスを付与します。

### Spout センダー名が他プロセスと衝突する

複数 Unity プロセス (Editor + Standalone など) を同時起動すると、既定プリフィックスのセンダー名が衝突して受信側で意図しない映像が見えることがあります。`SenderNamingPolicy` のプリフィックスをアプリ固有の値に変更してください。

```csharp
selector.SenderNamingPolicy = new SenderNamingPolicy("MyApp_Display_");
```

受信側アプリのセンダー名指定も新しい名前に追従して更新してください。

## ライセンス

本パッケージは MIT License で配布されます。詳細は [LICENSE](./LICENSE) を参照してください。
