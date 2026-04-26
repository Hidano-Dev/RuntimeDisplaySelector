# Split View (Multiple Cameras)

異なる 2 つの `Camera` を同一の論理ディスプレイ 0 へ `ViewportRect` 分割で結線し、単一 Spout センダー (`RuntimeDisplaySelector_Display_0`) に左右分割の合成映像を送出する最小デモです。本サンプル固有のスクリプトは含まず、`RuntimeDisplaySelector` Prefab の `InitialAssignments` 設定のみで分割表示を構成します。

## 前提条件

- 本パッケージ (`com.hidano.runtime-display-selector`) が Unity Package Manager 経由で対象プロジェクトへ導入されていること。
- `Runtime/Prefabs/RuntimeDisplaySelector.prefab` (entry-point-facade Req 2 が提供) が UPM 経由で解決され、シーン内の Prefab インスタンスがミス参照になっていないこと。
- 受信側アプリケーション (OBS Studio + `obs-spout2-plugin` または TouchDesigner) が動作する Windows 環境であること。

## サンプルの目的

FR-06 が定義する「同一論理ディスプレイへの ViewportRect 協調分割」の最小デモです。`Camera A` (青背景) を画面左半分 `(x=0, y=0, w=0.5, h=1)` に、`Camera B` (赤背景) を画面右半分 `(x=0.5, y=0, w=0.5, h=1)` に割り当て、両者を `displayIndex = 0` で共有することで、`KlakSpoutSenderStore` が単一の `RuntimeDisplaySelector_Display_0` センダーへ左右分割の合成映像を送出することを確認します。

## 実行手順

1. Package Manager の「Samples」タブから本サンプルを「Import into Project」する (展開先: `Assets/Samples/com.hidano.runtime-display-selector/<version>/SplitView/`)。
2. 展開された `Scenes/SplitView.unity` を開く。
3. 受信側アプリケーションを起動し、Spout 受信元として `RuntimeDisplaySelector_Display_0` を選択できる状態にする (受信側の詳細手順はパッケージルート `README.md` の「受信側アプリケーションのセットアップ」章を参照)。
4. Unity Editor で Play Mode に入る。
5. 受信側アプリケーションに `RuntimeDisplaySelector_Display_0` が列挙され、`Camera A` の青背景が左半分、`Camera B` の赤背景が右半分に並んだ単一センダー映像が届くことを確認する。

## 分割構成のカスタマイズ

シーン内 `RuntimeDisplaySelector` Prefab インスタンスを Inspector で選択し、`InitialAssignments` 配列の各要素 (`InitialAssignments[0]` = Camera A、`InitialAssignments[1]` = Camera B) の `viewportRect` フィールドを編集することで、分割構成を変更できます。

- 上下 2 分割例: `InitialAssignments[0].viewportRect = (x=0, y=0.5, w=1, h=0.5)` / `InitialAssignments[1].viewportRect = (x=0, y=0, w=1, h=0.5)`
- 4 分割例 (4 Camera への拡張): エントリを 4 件に増やし、`(0, 0.5, 0.5, 0.5)` / `(0.5, 0.5, 0.5, 0.5)` / `(0, 0, 0.5, 0.5)` / `(0.5, 0, 0.5, 0.5)` を割り当てる。
- いずれの場合も `useViewportRect = true` のまま `displayIndex = 0` を全エントリで共有することで、単一の Spout センダーに合成映像を送出できる。

`viewportRect` の値は `Rect(x, y, width, height)` 形式 (左下原点、0.0 〜 1.0 の正規化座標) で指定します。シーン保存後に Play Mode を再開すると新しい分割構成が反映されます。

## 想定 Display 数

1 (論理ディスプレイ 0 のみを使用)。物理ディスプレイは 1 台で動作確認可能です。受信側アプリケーション側でセンダー出力をどの物理ディスプレイへ全画面投影するかは本パッケージの管理範囲外です。

## 注意: 同一 Camera のミラー送出 + ViewportRect 分割構成は成立しない

Camera モードでは `Camera.targetDisplay` がプロセス毎に 1 つしか保持できず、`Camera.rect` も同一 Camera 内で共有されます。したがって「1 つの `Camera` を複数の論理ディスプレイ (例: Display 0 と Display 1) へ同時にミラー送出しつつ、それぞれで異なる `viewportRect` を割り当てる」構成は本パッケージの責務範囲外であり、本サンプルが示す分割構成にも含まれません。詳細は `display-assignment` Req 4.7 / Req 7.7 を参照してください。ミラー出力が必要な場合は、対象 `Camera` を Texture モードへ切り替えて `AssignTexture(displayIndex, RenderTexture)` で複数論理番号へ同一 `RenderTexture` を共有するか、`Camera` を複製して別 `displayIndex` へ独立にアサインしてください。

## Play 停止後の Camera.rect 復元について

Play Mode 終了時、`KlakSpoutSenderStore.Dispose()` は割り当て済み Camera の `Camera.rect` を Inspector 値へ書き戻すベストエフォート復元を行いますが、Editor 側の Undo / Prefab Override の状態によっては Inspector 上で `viewportRect` が初期値のまま残らないケースがあります。その場合は `Camera A` / `Camera B` の `Camera.rect` を Inspector で手動で `(x=0, y=0, w=1, h=1)` に戻すか、`InitialAssignments` を改変していなければシーンを再ロードしてください。

## 関連 FR / 関連 spec

- 親要求定義書 FR-05 (複数 Camera の論理ディスプレイ振り分け)
- 親要求定義書 FR-06 (同一論理ディスプレイへの ViewportRect 協調分割)
- 親要求定義書 FR-12 (分割表示サンプルシーンの提供)
- 上流 spec: `display-assignment` Req 4.7 (Camera モードにおける `Camera.targetDisplay` / `Camera.rect` 制約)
- 上流 spec: `display-assignment` Req 7.7 (同一 `Camera` を複数 `displayIndex` へミラー送出する構成の非サポート)
- 上流 spec: `entry-point-facade` Req 9 (`InitialAssignments` Inspector フィールド)
- 上流 spec: `entry-point-facade` Req 2 (`Runtime/Prefabs/RuntimeDisplaySelector.prefab`)

受信側アプリケーション (OBS Studio / TouchDesigner) のセットアップ詳細は、パッケージルート `README.md` の「受信側アプリケーションのセットアップ」章に集約しています。本 README では重複記述を避け、当該章へのポインタのみを示します。
