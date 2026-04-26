# SplitView シーン備考

本ファイルは `SplitView.unity` の構成意図と運用上の注意点を記録する備考メモであり、後続タスク 3.2 で作成する `Samples~/SplitView/README.md` から参照される前提で配置している。

## 構成概要

ルート GameObject は宣言順に次の 5 つで構成する:

1. `Camera A` (タグ: MainCamera, 背景色: 青)
2. `Camera B` (タグ: Untagged, 背景色: 赤)
3. `Scene Content` (Cube。両 Camera の被写体)
4. `Directional Light`
5. `RuntimeDisplaySelector` Prefab インスタンス

`RuntimeDisplaySelector` の Inspector 上 `InitialAssignments` には次の 2 エントリが設定済みである:

| index | camera | displayIndex | useViewportRect | viewportRect |
|-------|--------|--------------|-----------------|--------------|
| 0 | Camera A | 0 | true | (x=0, y=0, w=0.5, h=1) |
| 1 | Camera B | 0 | true | (x=0.5, y=0, w=0.5, h=1) |

両エントリが同一 `displayIndex = 0` を共有する。`KlakSpoutSenderStore` は同一論理ディスプレイへの 2 件の Camera モードアサインを「最後勝ち」ではなく「ViewportRect の協調分割」として扱う設計のため、Display 0 への単一センダー (`RuntimeDisplaySelector_Display_0`) に左右分割の合成映像が送出される。

## 注意: 同一 Camera を複数論理番号にミラー送出しつつ ViewportRect 分割する構成は成立しない

Camera モードでは `Camera.targetDisplay` がプロセス毎に 1 つしか保持できず、`Camera.rect` も同一 Camera 内で共有される (`display-assignment` Req 4.7 / Req 7.7)。したがって 1 つの Camera を複数の論理ディスプレイ (例: Display 0 と Display 1) へ同時にミラー送出しつつ、それぞれで異なる `viewportRect` を割り当てる構成は本パッケージの責務範囲外である (上流要件 FR-05 / FR-06 でも未サポートとして明記されている)。

ミラー出力が必要な場合は次のいずれかを選択する:

- 同一 Camera を Texture モードへ切り替え、`AssignTexture(displayIndex, RenderTexture)` で複数論理番号へ同一 RT を共有する (`display-assignment` Req 5)。
- Camera を 2 つ複製し、それぞれ別の `displayIndex` へ Camera モードでアサインする。

このため SplitView サンプルは「**異なる 2 Camera を同一 Display へ ViewportRect 分割で結線する**」という、本パッケージで成立する分割構成のみを示す最小デモと位置付けている。

## Play 停止後の Camera.rect 復元について

Play Mode 終了時、`KlakSpoutSenderStore.Dispose()` は割り当て済み Camera の `Camera.rect` を Inspector 値 (シリアライズ値) へ書き戻すベストエフォート復元を行うが、Editor 側の Undo / Prefab Override の状態によっては Inspector 上で `viewportRect` が `(0, 0, 0.5, 1)` / `(0.5, 0, 0.5, 1)` のまま残らないケースがある。その場合は Camera A / Camera B の `Camera.rect` を手動で `(0, 0, 1, 1)` に戻すか、`InitialAssignments` を改変していなければ単にシーンを再ロードすれば回復する。

この運用メモは README 3.2 タスクで「Play 停止後に Camera.rect が Inspector 値に復元されない場合は手動で 0,0,1,1 に戻す」として再掲する。
