# Minimal Display Assignment

`Camera` 1 つを論理ディスプレイ 0 にアサインし、Spout センダーへ送出する最小動作を確認するためのサンプルです。Inspector による初期アサインのみで完結し、本サンプル固有のスクリプトは含みません。

## 前提条件

- 本パッケージ (`com.hidano.runtime-display-selector`) が Unity Package Manager 経由で対象プロジェクトへ導入されていること。
- `Runtime/Prefabs/RuntimeDisplaySelector.prefab` (entry-point-facade Req 2 が提供) が UPM 経由で解決され、シーン内の Prefab インスタンスがミス参照になっていないこと。
- 受信側アプリケーション (OBS Studio + `obs-spout2-plugin` または TouchDesigner) が動作する Windows 環境であること。

## サンプルの目的

`Camera` 1 つを論理ディスプレイ 0 にアサインする最小動作確認サンプルです。`RuntimeDisplaySelector` Prefab の `InitialAssignments` に 1 エントリ (`Main Camera` → `displayIndex = 0`) を設定するだけで、Play Mode 開始時に既定センダー名 `RuntimeDisplaySelector_Display_0` が起動することを確認します。

## 実行手順

1. Package Manager の「Samples」タブから本サンプルを「Import into Project」する (展開先: `Assets/Samples/com.hidano.runtime-display-selector/<version>/Minimal/`)。
2. 展開された `Scenes/Minimal.unity` を開く。
3. 受信側アプリケーションを起動し、Spout 受信元として `RuntimeDisplaySelector_Display_0` を選択できる状態にする (受信側の詳細手順はパッケージルート `README.md` の「受信側アプリケーションのセットアップ」章を参照)。
4. Unity Editor で Play Mode に入る。
5. 受信側アプリケーションに `RuntimeDisplaySelector_Display_0` が列挙され、シーン内 `Main Camera` の映像 (Skybox + 識別用 `Cube` + `Directional Light`) が届くことを確認する。

## 想定 Display 数

1 (論理ディスプレイ 0 のみを使用)。物理ディスプレイは 1 台で動作確認可能です。受信側アプリケーション側でセンダー出力をどの物理ディスプレイへ全画面投影するかは本パッケージの管理範囲外です。

## 関連 FR / 関連 spec

- 親要求定義書 FR-02 (Camera → 論理ディスプレイアサイン)
- 親要求定義書 FR-12 (最小サンプルシーンの提供)
- 上流 spec: `entry-point-facade` Req 9 (`InitialAssignments` Inspector フィールド)
- 上流 spec: `entry-point-facade` Req 2 (`Runtime/Prefabs/RuntimeDisplaySelector.prefab`)

受信側アプリケーション (OBS Studio / TouchDesigner) のセットアップ詳細は、パッケージルート `README.md` の「受信側アプリケーションのセットアップ」章に集約しています。本 README では重複記述を避け、当該章へのポインタのみを示します。
