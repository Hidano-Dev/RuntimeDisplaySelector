# Split View (Multiple Cameras)

異なる 2 つの `Camera` を同一の論理ディスプレイ 0 へ `ViewportRect` 分割で結線し、単一 Spout センダー (`RuntimeDisplaySelector_Display_0`) に左右分割の合成映像を送出する最小デモです。本サンプル固有のスクリプトは含まず、`RuntimeDisplaySelector` Prefab の `InitialAssignments` 設定のみで分割表示を構成します。

## 前提条件

- 本パッケージ (`com.hidano.runtime-display-selector`) と KlakSpout (`jp.keijiro.klak.spout`) が導入されていること。
- Spout 受信側アプリ (OBS Studio + `obs-spout2-plugin` または TouchDesigner Spout In TOP など) が動作する Windows 環境であること。

## 実行手順

1. Package Manager の `Samples` タブから本サンプルを **Import into Project** する (展開先: `Assets/Samples/com.hidano.runtime-display-selector/<version>/SplitView/`)。
2. 展開された `Scenes/SplitView.unity` を開く。
3. 受信側アプリを起動し、Spout 入力として `RuntimeDisplaySelector_Display_0` を選択できる状態にする。
4. Unity Editor で Play Mode に入る。
5. 受信側アプリに `RuntimeDisplaySelector_Display_0` が列挙され、`Camera A` の青背景が左半分、`Camera B` の赤背景が右半分に並んだ単一センダー映像が届くことを確認する。

## 構成内容

`Camera A` (青背景) を画面左半分 `(x=0, y=0, w=0.5, h=1)`、`Camera B` (赤背景) を画面右半分 `(x=0.5, y=0, w=0.5, h=1)` に割り当て、両者を `displayIndex = 0` で共有しています。同一論理ディスプレイへの 2 件の Camera モードアサインは「最後勝ち」ではなく ViewportRect の協調分割として扱われ、結果として 1 つの Spout センダーに左右分割の合成映像が出力されます。

## 分割構成のカスタマイズ

シーン内 `RuntimeDisplaySelector` Prefab インスタンスを Inspector で選択し、`InitialAssignments` 配列の各要素 (`InitialAssignments[0]` = Camera A、`InitialAssignments[1]` = Camera B) の `viewportRect` フィールドを編集することで、分割構成を変更できます。

- 上下 2 分割例: `(x=0, y=0.5, w=1, h=0.5)` / `(x=0, y=0, w=1, h=0.5)`
- 4 分割例 (4 Camera への拡張): エントリを 4 件に増やし、`(0, 0.5, 0.5, 0.5)` / `(0.5, 0.5, 0.5, 0.5)` / `(0, 0, 0.5, 0.5)` / `(0.5, 0, 0.5, 0.5)` を割り当てる。
- いずれの場合も `useViewportRect = true` のまま `displayIndex = 0` を全エントリで共有することで、単一の Spout センダーに合成映像を送出できる。

`viewportRect` の値は `Rect(x, y, width, height)` 形式 (左下原点、0.0 〜 1.0 の正規化座標) で指定します。シーン保存後に Play Mode を再開すると新しい分割構成が反映されます。

## 注意: 同一 Camera のミラー送出 + ViewportRect 分割は成立しない

Camera モードでは `Camera.targetDisplay` がプロセス毎に 1 つしか保持できず、`Camera.rect` も同一 Camera 内で共有されるため、「1 つの `Camera` を複数の論理ディスプレイへ同時にミラー送出しつつ、それぞれで異なる `viewportRect` を割り当てる」構成はサポート外です。

ミラー出力が必要な場合は、対象 `Camera` を Texture モードへ切り替えて `AssignRenderTextureToDisplay` で複数論理番号へ同一 `RenderTexture` を共有するか、`Camera` を複製して別 `displayIndex` へ独立にアサインしてください。

## Play 停止後の Camera.rect 復元について

Play Mode 終了時、内部実装が割り当て済み Camera の `Camera.rect` を Inspector 値へ書き戻すベストエフォート復元を行いますが、Editor 側の Undo / Prefab Override の状態によっては Inspector 上で `viewportRect` が初期値のまま残らないケースがあります。その場合は `Camera A` / `Camera B` の `Camera.rect` を Inspector で手動で `(x=0, y=0, w=1, h=1)` に戻すか、`InitialAssignments` を改変していなければシーンを再ロードしてください。

## 想定 Display 数

論理ディスプレイ 0 のみを使用するため、物理ディスプレイは 1 台で動作確認可能です。
