# Minimal Display Assignment

`Camera` 1 つを論理ディスプレイ 0 にアサインし、Spout センダーへ送出する最小動作を確認するためのサンプルです。Inspector による初期アサインのみで完結し、本サンプル固有のスクリプトは含みません。

## 前提条件

- 本パッケージ (`com.hidano.runtime-display-selector`) と KlakSpout (`jp.keijiro.klak.spout`) が導入されていること。
- Spout 受信側アプリ (OBS Studio + `obs-spout2-plugin` または TouchDesigner Spout In TOP など) が動作する Windows 環境であること。

## 実行手順

1. Package Manager の `Samples` タブから本サンプルを **Import into Project** する (展開先: `Assets/Samples/com.hidano.runtime-display-selector/<version>/Minimal/`)。
2. 展開された `Scenes/Minimal.unity` を開く。
3. 受信側アプリを起動し、Spout 入力として `RuntimeDisplaySelector_Display_0` を選択できる状態にする。
4. Unity Editor で Play Mode に入る。
5. 受信側アプリに `RuntimeDisplaySelector_Display_0` が列挙され、シーン内 `Main Camera` の映像 (Skybox + 識別用 `Cube` + `Directional Light`) が届くことを確認する。

## 想定 Display 数

論理ディスプレイ 0 のみを使用するため、物理ディスプレイは 1 台で動作確認可能です。Spout センダーをどの物理ディスプレイへ全画面投影するかは受信側アプリの管理範囲です。
