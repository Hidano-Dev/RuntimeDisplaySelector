# Requirements Document

## Project Description (Input)
RuntimeDisplaySelector パッケージの「アサイン API 本体」を実装する。`package-foundation` spec で定義された `IDisplayAssigner` インターフェースの具象実装を提供し、`display-info-provider` (`IDisplayInfoProvider` 具象) と `spout-sender-integration` (`ISpoutSenderStore` 具象) を組み合わせて Camera / RenderTexture の論理ディスプレイへのアサインを実現する。

含める範囲:
- `IDisplayAssigner` の具象実装 (例: `DisplayAssigner`) - Camera / RenderTexture を論理ディスプレイ番号にアサインする API
- ViewportRect (`Camera.rect`) 上書きによる分割表示制御 (FR-06)
- 同一論理ディスプレイ番号への複数 Camera アサイン (ViewportRect 分割による画面内合成)
- 再アサインおよび解除 (従前のセンダー解放と新規アサインの差し替え)
- アサイン状態の読み取り専用クエリ API
- 論理ディスプレイ番号の有効性検証 (`IDisplayInfoProvider` 経由)
- CameraPath (package-foundation D-3/D-6) のエッジケース規則 (DontDestroyOnLoad / 加算シーン / 重複パス) の具体化 (package-foundation D-7 の委譲元)
- 無効なディスプレイ番号・null 入力・Destroyed Camera 等のエラーハンドリング
- ピュア C# 原則の維持 (MonoBehaviour 非依存)

含めない範囲:
- Spout センダーのライフサイクル管理 (`spout-sender-integration` の責務)
- Win32 ディスプレイ列挙 (`display-info-provider` の責務)
- JSON 永続化 (`assignment-persistence` の責務)
- Prefab / MonoBehaviour Facade の実装 (`entry-point-facade` の責務)
- Inspector UI (`entry-point-facade` の責務)

関連する親要求定義書: `Docs/runtime-display-selector-requirements.md` の FR-02 (Camera のアサイン), FR-03 (RenderTexture のアサイン), FR-05 (アサイン解除 / 再アサイン), FR-06 (ViewportRect 上書き), 4.4 レイヤ構成 (コアロジック層)。
依存する spec: `package-foundation` (抽象定義), `display-info-provider` (ディスプレイ番号有効性検証), `spout-sender-integration` (Spout 送出実体)。

## Requirements

## Introduction
本 spec は RuntimeDisplaySelector パッケージにおける「アサイン API 本体」の具象実装を整備することを目的とする。`package-foundation` spec (Req 6) が定義した抽象 `IDisplayAssigner` インターフェースに対する最初の具象実装を提供し、`display-info-provider` spec の `IDisplayInfoProvider` 具象で論理ディスプレイ番号の有効性を検証し、`spout-sender-integration` spec の `ISpoutSenderStore` 具象に Camera / RenderTexture の送出を委譲する。親要求定義書 `Docs/runtime-display-selector-requirements.md` の FR-02 (Camera のアサイン)、FR-03 (RenderTexture のアサイン)、FR-05 (アサイン解除 / 再アサイン)、FR-06 (ViewportRect 上書きによる分割表示) を一次要件とし、4.4 レイヤ構成図の「コアロジック層」(ピュア C#、MonoBehaviour 非依存) に位置付ける。本 spec ではさらに `package-foundation` D-7 で後続に委譲された `CameraPath` のエッジケース規則 (DontDestroyOnLoad / 加算シーン / 重複パス) をここで具体化する。永続化 (`assignment-persistence`)、Facade / Prefab (`entry-point-facade`) は明確に out of scope とする。

本ドキュメントにおけるシステム主語は "Display Assigner" と表記する。これは本 spec が整備する `IDisplayAssigner` 具象実装 (仮称 `DisplayAssigner`、正式名は設計フェーズで確定) および関連する固有例外型・XML ドキュメントコメントを含む成果物全体を指す。EARS の構文要素 (`When` / `If` / `While` / `Where` / `The [system] shall`) は英語を維持し、可変部分 (イベント・条件・応答) のみ日本語化する (`.kiro/settings/rules/ears-format.md` 準拠)。

## Boundary Context
- **In scope**:
  - `IDisplayAssigner` の具象実装 (本 spec では仮称 `DisplayAssigner`、正式名は設計フェーズで確定) の提供
  - `Camera` を論理ディスプレイ番号にアサインする API (FR-02)
  - `RenderTexture` を論理ディスプレイ番号にアサインする API (FR-03)
  - `Camera.rect` (ViewportRect) をアサイン時および再設定時に上書きする機能 (FR-06)
  - 同一論理ディスプレイ番号に複数 Camera を ViewportRect 分割でアサインする機能 (FR-05 / FR-06 組合せ)
  - 論理ディスプレイ番号単位のアサイン解除 (release / unassign) および差し替え (再アサイン) (FR-05)
  - アサイン状態の読み取り専用クエリ API
  - `IDisplayInfoProvider` 経由での論理ディスプレイ番号の有効性検証
  - `CameraPath` のエッジケース規則の具体化 (DontDestroyOnLoad / 加算シーン / 重複パス。`package-foundation` D-7 の委譲元)
  - `null`、無効な論理ディスプレイ番号、Destroyed な `Camera` / `RenderTexture` に対するエラーハンドリング
  - ピュア C# 原則 (MonoBehaviour / ScriptableObject 非依存) の維持
  - `ISpoutSenderStore` 具象 (spout-sender-integration) のミラー送出許可 (D-3) との整合
- **Out of scope**:
  - `ISpoutSenderStore` 具象実装および Spout センダーのライフサイクル内部実装 (`spout-sender-integration` spec の責務)
  - `IDisplayInfoProvider` 具象実装および Win32 ディスプレイ列挙 (`display-info-provider` spec の責務)
  - アサイン状態の JSON 永続化 / ロード (`assignment-persistence` spec の責務)
  - エントリポイント Prefab および MonoBehaviour Facade の実装 (`entry-point-facade` spec の責務)
  - Inspector UI / static アクセサ (`entry-point-facade` spec の責務)
  - Spout センダー名生成 (命名ポリシー) そのものの決定 (`package-foundation` の `SenderNamingPolicy` と `spout-sender-integration` の責務)
  - 受信側アプリ (OBS / TouchDesigner) の設定 (`samples-and-docs` spec の責務)
- **Adjacent expectations**:
  - `package-foundation` spec が `IDisplayAssigner` / `AssignmentRecord` / `DisplayInfo` の抽象と共通データモデルを定義し、Runtime アセンブリに配置している
  - `display-info-provider` spec の `IDisplayInfoProvider` 具象 (`Win32DisplayInfoProvider` 等) が実行時に注入され、論理ディスプレイ番号の有効性検証に用いられる
  - `spout-sender-integration` spec の `ISpoutSenderStore` 具象 (`KlakSpoutSenderStore` 等) が実行時に注入され、Camera / RenderTexture の送出に用いられる
  - `ISpoutSenderStore` 具象は `package-foundation` D-3 / spout-sender-integration D-3 に従って同一 Camera / RenderTexture の複数論理番号への並行アサイン (ミラー送出) を許可する
  - `assignment-persistence` spec は本 spec の公開 API と `AssignmentRecord` 型を通じて保存 / 復元を行う (本 spec 自身は JSON を知らない)
  - `entry-point-facade` spec は本 spec の `DisplayAssigner` (仮称) を Facade 経由で利用する

## Open Questions and Decisions (Dig)

| ID | トピック | 決定 | 根拠 | リスク |
| --- | --- | --- | --- | --- |
| D-1 | 論理番号有効性検証のタイミング | アサイン操作呼び出しごとに `IDisplayInfoProvider` を呼び出し、現時点の列挙結果に対して検証する (キャッシュしない) | ホットプラグ / 解像度変更への追従 (display-info-provider Req 5) と整合。利用側は永続化復元時に無効化を検出可能。 | 低: アサイン呼び出し毎に Win32 API 経由の再列挙が走るが、アサインは高頻度操作ではない。 |
| D-2 | 無効な論理番号のエラー形式 | 固有例外 `InvalidDisplayIndexException : ArgumentException` を Runtime 公開型として導入。`Message` に指定番号と現在の有効範囲を含める | fail-fast で呼び出し側が narrow catch 可能。`ArgumentException` 派生により既存の引数検証パターンとも整合。 | 低 |
| D-3 | `null` 入力の扱い | `Camera` / `RenderTexture` / `IDisplayInfoProvider` / `ISpoutSenderStore` / その他参照型引数が `null` の場合は `ArgumentNullException` を投げる (fail-fast) | .NET 標準の引数検証慣習。契約違反のプログラミングエラーと位置付ける。 | 低 |
| D-4 | Destroyed Camera / RenderTexture の扱い | Unity の `==` 演算子で Destroyed (fake null) 検出し、`ArgumentException` 派生の専用例外 `DestroyedUnityObjectException` を投げる (fail-fast) | `ArgumentNullException` と区別することで利用側が原因 (参照切れ) を特定しやすい。 | 中: Destroyed 検出のための `UnityEngine.Object` 比較は Unity 値型参照を必要とするが、コア抽象の契約 (package-foundation Req 10.2) で許容されている。 |
| D-5 | 同一論理番号に同一 Camera を重複アサインした場合 | 2 度目以降はスロット (ViewportRect 上書き) を更新するのみ (内部的には差し替えず `rect` のみ再適用)。センダー差し替えは発生しない | 連続呼び出しで不要なセンダー再生成を避け、UI 駆動の連続設定でも安定する。 | 低 |
| D-6 | 同一 Camera を複数論理番号へ並行アサイン (ミラー送出) | 許可。ViewportRect は論理番号ごとに独立に保持する | 親要求定義書 5.5 節および spout-sender-integration D-3 と整合。ライブ現場の「メイン映像を複数画面に出す」要件に直結。 | 低 |
| D-7 | CameraPath 生成規則 (識別) | シーンルートから `/` 区切りのヒエラルキーパス。(a) `DontDestroyOnLoad` シーン上の Camera は固定プレフィックス `[DontDestroyOnLoad]/` を付与、(b) 加算シーン由来の Camera はシーン名プレフィックス `{sceneName}::` を付与、(c) 同一シーン内で重複する兄弟名は `name[idx]` 形式 (兄弟内 0 始まり) でディスアンビギュエートする | 永続化 / 再復元時に安定した識別子を与える。利用者が手書き設定でも同ルールで再現可能。 | 中: 兄弟 Camera が動的生成される環境でインデックスが揺れる可能性があるため XML doc に明記する。 |
| D-8 | ViewportRect 未指定時の既存 `Camera.rect` 保持 | 未指定時は `Camera.rect` を変更しない。明示指定時のみ上書きする (nullable `Rect?` で表現) | FR-02 の明示挙動。既存 `rect` を勝手に初期化しないことで他システムとの共存が容易。 | 低 |
| D-9 | RenderTexture アサインでの ViewportRect | RenderTexture アサインでは ViewportRect 指定を受け付けない (RenderTexture は `Camera.rect` を持たず、分割表示は Camera 側でのみ成立する) | FR-06 の意図 (Camera 分割) と整合。Texture モードに無意味な引数を増やさない。 | 低 |
| D-10 | `AssignmentRecord` の役割 | 本 spec では `AssignmentRecord` を読み取り専用クエリ API の戻り値型として利用し、永続化用途は `assignment-persistence` に委譲する。アサイン時の入力は `AssignmentRecord` ではなく個別引数 (`Camera` / `RenderTexture`, `int displayIndex`, `Rect?`) を受ける | package-foundation Req 7 の型を再利用することで重複定義を避ける。入力は UnityEngine 参照を直接受けるため別シグネチャが自然。 | 低 |
| D-11 | ミラー送出の内部実装方式 (Camera モード) | 同一 Camera が 2 以上の論理ディスプレイ番号にアサインされていることを検知した時点で、内部管理の中間 RenderTexture を 1 つ確保し、Camera の描画結果をその RT へ 1 回レンダした後、各論理番号の SpoutSender は RT を入力とする Texture モードで動作する。Editor Play Mode では「ミラー送出のため中間 RT を生成した」旨の `Debug.LogWarning` を 1 回出す | ユーザー決定。`Camera.rect` が 1 つしか持てない制約 (R-A) を実質的に回避し、Camera 側のレンダリング負荷もミラー台数に依存せず 1 回分で済む。spout-sender-integration D-3 / D-5 (独立 SpoutSender 方式) に対する最適化。 | 中: 本 spec と spout-sender-integration 間の責務分担の再整理が必要。中間 RT のフォーマット・解像度決定、解放タイミング、Camera 側描画タイミング制御 (CameraEvent) は設計フェーズで pin する |
| D-12 | Move / 再アサイン API の形態 | 2 ステップ方式 (`Unassign(fromIndex)` → `Assign(camera, toIndex)`) のみを公式パターンとする。利便 `Move` API は提供しない (R-C を pin) | API サーフェスを最小化。ユーザーが意図 (ミラー送出か移動か) を明示的に表現する責務を持つことで、D-11 の誤検出も避けられる。 | 低 |

## Requirements

### Requirement 1: `IDisplayAssigner` 具象実装の提供
**Objective:** As `IDisplayAssigner` 抽象経由で Camera / RenderTexture を論理ディスプレイに紐付けたい開発者, I want `package-foundation` Req 6 で定義された抽象に対する具象実装, so that アサイン API を Facade や永続化層から統一シグネチャで呼び出せる (FR-02 / FR-03)。

**Traceability:** 親要求定義書 FR-02 / FR-03 / 4.4 (コアロジック層) / package-foundation Req 2 / Req 3 / Req 6 / Req 10 / display-info-provider Req 10 / spout-sender-integration Req 2 / Req 12。

#### Acceptance Criteria
1. The Display Assigner shall provide a 具象クラス (仮称 `DisplayAssigner`、正式名は設計フェーズで確定) that implements the `IDisplayAssigner` interface defined in the `package-foundation` spec.
2. The Display Assigner shall place the 具象クラスのソースコードを Runtime アセンブリ (`Runtime/` 配下) に配置する so that Editor 専用依存を持たない (package-foundation Req 2 / Req 10 準拠).
3. The Display Assigner shall place the 具象クラスを `Hidano.RuntimeDisplaySelector` 名前空間 (またはそのサブ名前空間) 配下に配置する (package-foundation Req 3 準拠).
4. The Display Assigner shall accept an `IDisplayInfoProvider` インスタンス および `ISpoutSenderStore` インスタンス as constructor 注入パラメータ so that 具象依存をコンパイル時に持たず、テスト時にモック実装へ差し替え可能となる.
5. If the `IDisplayInfoProvider` argument passed to the constructor is `null`, then the Display Assigner shall throw `ArgumentNullException` (see D-3).
6. If the `ISpoutSenderStore` argument passed to the constructor is `null`, then the Display Assigner shall throw `ArgumentNullException` (see D-3).
7. The Display Assigner shall implement all public operations そのシグネチャにおいて `package-foundation` Req 6 が定義する `IDisplayAssigner` 契約を網羅し、抽象側に逆流するパブリック追加メンバを持ち込まない (具象固有の追加 API が必要な場合は具象クラスの追加メンバとして定義する).

### Requirement 2: Camera のアサイン (FR-02)
**Objective:** As 論理ディスプレイ番号に `Camera` の描画結果を送出したい開発者, I want Camera と論理番号 (および任意の ViewportRect) を受け取るアサイン API, so that 親要求定義書 FR-02 に従って Camera を Spout 送出パイプラインへ接続できる。

**Traceability:** 親要求定義書 FR-02 / FR-15 / package-foundation Req 6.1 / Req 6.3 / spout-sender-integration Req 3 / display-info-provider Req 1 / Req 10。

#### Acceptance Criteria
1. When Camera アサイン API が `Camera` 参照と論理ディスプレイ番号を伴って呼び出される, the Display Assigner shall validate 論理ディスプレイ番号の有効性を `IDisplayInfoProvider` の列挙結果に照らして検査する (Requirement 5 参照).
2. When Camera アサイン API が有効な入力を伴って呼び出される, the Display Assigner shall invoke `ISpoutSenderStore` の Camera 入力操作 (spout-sender-integration Req 3) を通じて該当論理番号へ Camera を接続する.
3. When Camera アサイン API が ViewportRect (`Rect`) を明示的に伴って呼び出される, the Display Assigner shall assign the 指定された `Rect` 値を当該 Camera の `Camera.rect` プロパティへ代入する (Requirement 4 参照).
4. When Camera アサイン API が ViewportRect を伴わずに呼び出される, the Display Assigner shall leave the Camera の `Camera.rect` 現行値を変更せずに維持する (see D-8, FR-02).
5. The Display Assigner shall record 論理ディスプレイ番号に対する内部アサイン状態 (Camera 参照、CameraPath、ViewportRect) so that 後続のクエリ API (Requirement 8) が現行状態を返却できる.
6. If the `Camera` argument is `null`, then the Display Assigner shall throw `ArgumentNullException` without invoking `ISpoutSenderStore` (see D-3).
7. If the `Camera` argument refers to a Destroyed `UnityEngine.Object` (Unity `==` 演算子による fake null 判定で true), then the Display Assigner shall throw `DestroyedUnityObjectException` (ArgumentException 派生の本 spec 固有例外、see D-4) without invoking `ISpoutSenderStore`.

### Requirement 3: RenderTexture のアサイン (FR-03)
**Objective:** As 論理ディスプレイ番号に `RenderTexture` の内容を送出したい開発者, I want RenderTexture と論理番号を受け取るアサイン API, so that 親要求定義書 FR-03 に従って任意のオフスクリーン描画結果を Spout 送出パイプラインへ接続できる。

**Traceability:** 親要求定義書 FR-03 / FR-15 / package-foundation Req 6.2 / spout-sender-integration Req 4 / Req 5 / display-info-provider Req 1。

#### Acceptance Criteria
1. When RenderTexture アサイン API が `RenderTexture` 参照と論理ディスプレイ番号を伴って呼び出される, the Display Assigner shall validate 論理ディスプレイ番号の有効性を `IDisplayInfoProvider` の列挙結果に照らして検査する (Requirement 5 参照).
2. When RenderTexture アサイン API が有効な入力を伴って呼び出される, the Display Assigner shall invoke `ISpoutSenderStore` の RenderTexture 入力操作 (spout-sender-integration Req 4) を通じて該当論理番号へ RenderTexture を接続する.
3. The Display Assigner shall not accept a ViewportRect parameter on the RenderTexture アサイン API because RenderTexture 経路では ViewportRect 分割の概念が成立しない (see D-9).
4. The Display Assigner shall record 論理ディスプレイ番号に対する内部アサイン状態 (RenderTexture 参照) so that 後続のクエリ API (Requirement 8) が現行状態を返却できる.
5. If the `RenderTexture` argument is `null`, then the Display Assigner shall throw `ArgumentNullException` without invoking `ISpoutSenderStore` (see D-3).
6. If the `RenderTexture` argument refers to a Destroyed `UnityEngine.Object` (Unity `==` 演算子による fake null 判定で true), then the Display Assigner shall throw `DestroyedUnityObjectException` (see D-4) without invoking `ISpoutSenderStore`.
7. When 同一論理ディスプレイ番号に対して Camera モードアサインから RenderTexture モードアサインへの切替が要求される, the Display Assigner shall invoke `ISpoutSenderStore` に対する解放 / 差し替え要求 (Requirement 6) を先行させ、その後に新しい RenderTexture を接続する.

### Requirement 4: ViewportRect の上書きと再設定 (FR-06)
**Objective:** As 1 つの Spout センダー出力内に複数 Camera を分割表示したい映像演出者, I want Camera アサイン時および後から ViewportRect を上書きできる API, so that 親要求定義書 FR-06 の分割表示 (例: `Rect(0,0,0.5,1)` + `Rect(0.5,0,0.5,1)`) を API から構成できる。

**Traceability:** 親要求定義書 FR-06 / FR-02 / package-foundation Req 6.3 / Req 7.3 / D-8 (未指定時の既存 rect 維持) / D-9 (RT モードでは受け付けない) / D-11 (ミラー併用時の制約)。

#### Acceptance Criteria
1. When Camera アサイン API が `Rect` 値を伴って呼び出される, the Display Assigner shall apply the 指定 `Rect` を対象 Camera の `Camera.rect` プロパティへ設定する.
2. The Display Assigner shall store the 最後に適用された ViewportRect を該当アサインスロット (Camera × 論理ディスプレイ番号 の組) に保持する so that 同一 Camera × 同一論理番号の組み合わせに対する後続クエリで取得可能となる.
3. Where ViewportRect の値 (x / y / width / height のいずれか) が `0` 未満 または `1` を超える値である場合, the Display Assigner shall 値を拒否して `ArgumentOutOfRangeException` を投げる (Unity の `Camera.rect` は 0〜1 の正規化座標であり、範囲外値は誤用と位置付ける).
4. When 同一の論理ディスプレイ番号に対して 2 以上の Camera が ViewportRect 分割付きでアサインされる, the Display Assigner shall それぞれの Camera に対して指定 `Rect` を独立に適用する (相互に干渉しない).
5. When ViewportRect 再設定 API が Camera と新しい `Rect` を伴って呼び出される (当該 Camera が既に論理ディスプレイにアサイン済みである場合), the Display Assigner shall 対象 Camera の `Camera.rect` を新しい値に更新し、内部アサイン状態の ViewportRect も更新する.
6. If ViewportRect 再設定 API が未アサインの Camera に対して呼び出された場合, then the Display Assigner shall throw `InvalidOperationException` (アサイン前の Rect 設定は意味を持たないため) without modifying the `Camera.rect`.
7. When the same `Camera` インスタンスが 2 以上の異なる論理ディスプレイ番号に並行アサインされる (ミラー送出、see D-6), the Display Assigner shall treat 各論理番号に対する ViewportRect を独立に保持し、最後に適用された `Camera.rect` の値が Unity 側に残る (Unity の `Camera.rect` は 1 つしか持てないため、利用者はミラー送出時に ViewportRect を意味あるように使えないことを XML ドキュメントコメントに明記する).

### Requirement 5: 論理ディスプレイ番号の有効性検証 (`IDisplayInfoProvider` 経由)
**Objective:** As 存在しない / 範囲外のディスプレイ番号に対する誤ったアサインを早期検出したい開発者, I want 実行時点の OS 認識ディスプレイ構成に照らした有効性検証, so that 親要求定義書 FR-02 の「無効な番号は例外または明示的エラー通知」を現場の構成変化 (ホットプラグ / 切断) に追従しつつ満たせる。

**Traceability:** 親要求定義書 FR-01 / FR-02 / package-foundation Req 4 / Req 6.6 / display-info-provider Req 1 / Req 2 / Req 5 / Req 7 / D-1 (毎回問い合わせ) / D-2 (固有例外型)。

#### Acceptance Criteria
1. When いずれかのアサイン API (Camera / RenderTexture / ViewportRect 再設定) が呼び出される, the Display Assigner shall query `IDisplayInfoProvider` の列挙 API を呼び出して 現時点の有効な論理ディスプレイ番号の範囲を取得する (see D-1).
2. The Display Assigner shall treat 論理ディスプレイ番号 `n` を有効とみなす iff `IDisplayInfoProvider` が返す `IReadOnlyList<DisplayInfo>` 内に `LogicalIndex == n` を持つ `DisplayInfo` が存在する.
3. If 指定された論理ディスプレイ番号が 上記の有効集合に含まれない, then the Display Assigner shall throw `InvalidDisplayIndexException` (ArgumentException 派生の本 spec 固有例外、see D-2) without invoking `ISpoutSenderStore` and without mutating any 内部アサイン状態.
4. The `InvalidDisplayIndexException` shall include in its `Message` (a) 指定された論理ディスプレイ番号、(b) 検証時点で有効な論理ディスプレイ番号の範囲 (例: `[0, 1, 2]`) を含める so that 呼び出し側が原因を特定しやすくする.
5. The Display Assigner shall not cache `IDisplayInfoProvider` の列挙結果を アサイン API 呼び出しをまたいで (呼び出し毎に再列挙する; 単一呼び出し内部でのローカルキャッシュは可。see D-1 および display-info-provider Req 5.2).
6. If `IDisplayInfoProvider` の列挙 API が例外を伝播させた場合, then the Display Assigner shall 当該例外をそのまま呼び出し元へ再伝播させ、内部アサイン状態を変更しない (`IDisplayInfoProvider` の契約では例外を投げない方針だが、防御的に規定する).
7. While 論理ディスプレイ番号の有効性検証が成功している, the Display Assigner shall 以降の操作 (`ISpoutSenderStore` 呼び出し・内部状態更新・`Camera.rect` 設定) を原子的に実行する (途中失敗時は可能な限り整合性を保つが、完全な atomic 保証は `ISpoutSenderStore` の failure semantics に従う。Requirement 10 参照).

### Requirement 6: アサイン解除 / 再アサイン (FR-05)
**Objective:** As 構成変更やシーン切替に伴ってアサインを変更したい運用者, I want 論理ディスプレイ番号に対する解除操作と差し替え操作, so that 親要求定義書 FR-05 に従って従前のセンダーを解放し、新しい対応付けを即時反映できる。

**Traceability:** 親要求定義書 FR-05 / package-foundation Req 6.4 / spout-sender-integration Req 5 / D-5 (同一 Camera 重複アサイン時の差し替え抑止) / D-12 (Move API 非提供)。

#### Acceptance Criteria
1. When アサイン解除 API が 論理ディスプレイ番号を伴って呼び出される, the Display Assigner shall invoke `ISpoutSenderStore` の解放操作 (spout-sender-integration Req 5) を通じて対応するセンダーを閉じる.
2. When アサイン解除 API が 論理ディスプレイ番号を伴って呼び出される, the Display Assigner shall 当該論理番号に紐付くすべての内部アサイン状態 (Camera / RenderTexture 参照および ViewportRect) を削除する.
3. When 未アサインの論理ディスプレイ番号に対して 解除 API が呼び出される, the Display Assigner shall no-op として扱い、例外を投げずに正常終了する (spout-sender-integration Req 5.4 と整合).
4. When 既存のアサインが存在する論理ディスプレイ番号に対して 新しいアサイン (Camera または RenderTexture) が要求される, the Display Assigner shall 当該論理番号に対して 先行して `ISpoutSenderStore` の差し替え / 解放セマンティクス (spout-sender-integration Req 5.2) を誘発してから、新しい入力で内部状態を更新する.
5. The Display Assigner shall not provide a dedicated `Move` / 再アサイン利便 API (例: `Move(camera, fromIndex, toIndex)`). 移動したい利用者は `Unassign(fromIndex)` → `Assign(camera, toIndex)` の 2 ステップを呼ぶ規約とする (see D-12). これによりミラー送出と移動の意図が利用者コードで明示される.
6. When 同一 Camera に対して 同一論理ディスプレイ番号 への重複アサインが要求される (see D-5), the Display Assigner shall センダー差し替えを発生させず、ViewportRect (明示指定があれば) のみを更新する.
7. If アサイン解除 API に渡された論理ディスプレイ番号が `IDisplayInfoProvider` の現行有効集合に含まれなくても, then the Display Assigner shall 当該内部アサイン状態の削除を許可する (既に構成から消えた番号に対する掃除を可能にするため). この場合も `ISpoutSenderStore` の解放操作は呼び出す.

### Requirement 7: ミラー送出 (spout-sender-integration D-3 との整合)
**Objective:** As 同一のメイン映像を複数画面へ同時出力したいライブ映像演出者, I want 同一 Camera / RenderTexture を複数論理ディスプレイ番号へ並行アサインできる API, so that `spout-sender-integration` D-3 で許可されたミラー送出をアサイン API 経由で利用できる。

**Traceability:** 親要求定義書 5.5 (ミラー送出想定) / FR-15 / spout-sender-integration Req 3.7 / Req 4.8 / D-3 / display-info-provider Req 4 (解像度参照) / D-6 (ミラー送出許可) / D-11 (中間 RT 方式)。

#### Acceptance Criteria
1. When 同一の `Camera` インスタンスが 2 以上の異なる論理ディスプレイ番号へアサインされる (ミラー送出検知), the Display Assigner shall allocate an 内部管理の中間 `RenderTexture` を 1 つ確保し、Camera の描画結果をその RT に 1 回レンダした上で、各論理番号の送出を `ISpoutSenderStore` の RenderTexture (Texture) モード (spout-sender-integration Req 4) で構成する (see D-11).
2. The 中間 `RenderTexture` のフォーマットおよび解像度の決定方針 は設計フェーズで pin する (暫定方針: Camera の `targetDisplay` が参照する `DisplayInfo.Width/Height`、または最初にアサインされた論理番号の解像度を初期値として採用。R8G8B8A8 UNorm、KlakSpout 制約と整合).
3. While Unity Editor Play Mode で 本 Requirement 7.1 のミラー送出が検知された時点, the Display Assigner shall emit a `Debug.LogWarning` 1 回 informing the user that 「ミラー送出検知のため中間 RenderTexture を生成した」旨を (see D-11). Standalone ビルドでは警告を出さない.
4. When 同一の `RenderTexture` インスタンスが 2 以上の異なる論理ディスプレイ番号へアサインされる, the Display Assigner shall 各論理番号に対して独立に `ISpoutSenderStore` の RenderTexture 入力操作 を呼び出す (中間 RT 生成は不要。利用者が既に RenderTexture を保持しているため).
5. The Display Assigner shall maintain 論理ディスプレイ番号ごとに独立したアサインスロットを内部管理し、ある論理番号のアサイン変更が他の論理番号の状態へ影響しないことを保証する.
6. When ミラー送出中の 1 つの論理ディスプレイ番号に対して解除 API が呼び出される, the Display Assigner shall 当該論理番号のセンダーのみを解放し、他の論理番号で動作中の同一ソースセンダーには影響を与えない. 最後のミラー送出先が解除された時点で中間 `RenderTexture` も解放する.
7. The Display Assigner shall document (XML ドキュメントコメントで) that Camera モードのミラー送出では中間 RT 方式 (D-11) が採用されるため、`Camera.rect` の値は中間 RT への描画に 1 回だけ適用される旨を明記する. ViewportRect を論理番号ごとに異なる値に設定する用途 (画面分割とミラーの併用) は成立しない.

### Requirement 8: アサイン状態の読み取り専用クエリ API
**Objective:** As 現在のアサイン状態を Inspector 表示や永続化層から参照したい後続 spec 実装者, I want アサイン状態を読み取り専用コレクションとして取得できる API, so that `assignment-persistence` および `entry-point-facade` が本 spec の内部状態を破壊せずに参照できる (`package-foundation` Req 6.5 準拠)。

**Traceability:** 親要求定義書 FR-07 / FR-08 (永続化側の前提としての読み取り) / package-foundation Req 6.5 / Req 7.3 (`AssignmentRecord`) / D-10 (`AssignmentRecord` をクエリ戻り値型として再利用)。

#### Acceptance Criteria
1. The Display Assigner shall expose a クエリ API that returns 現在のアサイン状態 as a read-only collection (例: `IReadOnlyList<AssignmentRecord>` or equivalent; see package-foundation Req 6.5) so that 呼び出し側が内部コレクションを書き換えられない.
2. The クエリ API shall populate each record with (a) 論理ディスプレイ番号、(b) 入力種別 (Camera / RenderTexture) を識別可能な情報、(c) Camera の場合は `CameraPath` (Requirement 9 に従って生成)、(d) ViewportRect (明示設定された場合) を含める.
3. The クエリ API shall return 要素数 0 のコレクション を アサインが 1 件も存在しない場合に返す (例外を投げない、`null` を返さない).
4. The クエリ API の戻り値型 shall be 不変 (immutable) または 呼び出し時点のスナップショットであり、その後に発生するアサイン変更 / 解除は 既に返却済みのコレクションに影響しない.
5. The Display Assigner shall not expose a setter / ミューテーション API on the クエリ結果コレクション (読み取り専用契約を破壊しない).
6. Where `AssignmentRecord` 型 (`package-foundation` Req 7.3) が 本 spec のクエリ API の戻り値表現として十分である場合, the Display Assigner shall reuse the 同型を戻り値要素型として採用し、本 spec で独自の重複型を追加で定義しない (see D-10).

### Requirement 9: CameraPath エッジケース規則の具体化 (`package-foundation` D-7 の委譲元)
**Objective:** As 永続化 / 復元でも安定した Camera 識別を行いたい利用者, I want `package-foundation` D-7 で後続に委譲された CameraPath のエッジケース規則を本 spec で明文化し、具象アサイン実装がそれを適用すること, so that DontDestroyOnLoad / 加算シーン / 重複パスなど Unity 固有の識別難所でも `AssignmentRecord.CameraPath` が一意かつ再現可能になる (`package-foundation` Req 7.3, D-3, D-6, D-7)。

**Traceability:** 親要求定義書 FR-07 (永続化の前提となる安定識別) / package-foundation Req 7.3 / D-3 / D-6 / D-7 (委譲元) / 本 spec D-7 (エッジケース 3 規則)。

#### Acceptance Criteria
1. The Display Assigner shall generate `CameraPath` を 対象 Camera の `Transform` を シーンルートまで遡り、各レベルの `GameObject.name` を `/` 区切りで連結した文字列として構成する (package-foundation D-3 / D-6 の基本規則).
2. Where 対象 Camera が属するシーンが `DontDestroyOnLoad` シーン (Unity が生成する `DontDestroyOnLoad` シーン、`scene.name == "DontDestroyOnLoad"` 相当) である場合, the Display Assigner shall prepend 固定プレフィックス `[DontDestroyOnLoad]/` を `CameraPath` の先頭に付与する (see D-7(a)).
3. Where 対象 Camera が 加算ロードされたシーン (2 つ以上のシーンが同時にロードされている状況) に属する場合, the Display Assigner shall prepend シーン名プレフィックス `{sceneName}::` を `CameraPath` の先頭 (DontDestroyOnLoad プレフィックスの直後、存在しない場合は最先頭) に付与する (see D-7(b)).
4. Where 同一親 Transform の下に 同名の兄弟 GameObject (Camera 自身またはその祖先) が 2 つ以上存在する場合, the Display Assigner shall 兄弟内 0 始まりのインデックスを `name[idx]` 形式で付与してディスアンビギュエートする (例: `Root/Group/Camera[1]`) (see D-7(c)).
5. The Display Assigner shall apply the 上記規則 (1) 〜 (4) を 同一順序 (基本パス生成 → DontDestroyOnLoad プレフィックス → シーン名プレフィックス → 兄弟インデックス) で決定的に適用する so that 同じ Unity シーン状態に対して常に同じ `CameraPath` を生成する.
6. The Display Assigner shall document (XML ドキュメントコメントで) `CameraPath` 規則の全項目 (1) 〜 (4) を明記し、利用側が永続化 JSON を手編集する際にもこの規則を再現可能とする.
7. The Display Assigner shall document (XML ドキュメントコメントで) that 動的生成された兄弟 Camera が実行途中で増減する環境では 兄弟インデックス (項目 4) が揺れる可能性があり、永続化値と実行時 CameraPath が乖離し得る旨を注意喚起する.
8. The Display Assigner shall populate `AssignmentRecord.CameraPath` (package-foundation Req 7.3) のクエリ結果において 本 Requirement で規定した規則に従って生成された文字列を設定する.

### Requirement 10: エラーハンドリング (null / 無効番号 / Destroyed / 例外伝播)
**Objective:** As 誤使用や予期しない構成変化でもアプリケーションの状態一貫性を保ちたい開発者, I want `null` / 無効な論理番号 / Destroyed なオブジェクト / 下位層例外の各ケースに対して明確かつ一貫したエラー通知, so that 呼び出し側が narrow catch でのハンドリングを書けて、失敗時にもアサイン状態が破綻しない。

**Traceability:** 親要求定義書 FR-02 (無効番号の例外) / 6.3 (保守性) / package-foundation Req 6.6 / spout-sender-integration Req 12 (`SpoutSenderCreationException`) / D-2 / D-3 / D-4 (本 spec 固有例外型)。

#### Acceptance Criteria
1. If いずれかの参照型引数 (`Camera`, `RenderTexture`, `IDisplayInfoProvider`, `ISpoutSenderStore` など) が `null` で公開 API へ渡される, then the Display Assigner shall throw `ArgumentNullException` (see D-3) without mutating 内部アサイン状態.
2. If 論理ディスプレイ番号が `IDisplayInfoProvider` の有効集合に含まれない, then the Display Assigner shall throw `InvalidDisplayIndexException` (ArgumentException 派生、see D-2) without mutating 内部アサイン状態 (Requirement 5.3 と整合).
3. If `Camera` または `RenderTexture` 引数が Destroyed (`UnityEngine.Object` の fake null 判定で `==` が `true` を返す) な状態である, then the Display Assigner shall throw `DestroyedUnityObjectException` (ArgumentException 派生の本 spec 固有例外、see D-4) without invoking `ISpoutSenderStore` and without mutating 内部アサイン状態.
4. The Display Assigner shall provide the Runtime 公開例外型 `InvalidDisplayIndexException : ArgumentException` and `DestroyedUnityObjectException : ArgumentException` in the Runtime assembly of the package (具体的な名前空間は設計フェーズで確定).
5. If `ISpoutSenderStore` の呼び出しが `SpoutSenderCreationException` (spout-sender-integration D-4) を伝播する, then the Display Assigner shall 内部アサイン状態の更新を中止し (失敗した論理番号のアサインスロットは変更しない)、例外をそのまま呼び出し元へ再伝播させる.
6. If `ISpoutSenderStore` の呼び出しが `SpoutSenderCreationException` 以外の未知例外を伝播する, then the Display Assigner shall 同様に内部アサイン状態の更新を中止し、例外をそのまま再伝播させる (独自例外型でラップしない).
7. The Display Assigner shall not swallow exceptions from 下位層 (`IDisplayInfoProvider` / `ISpoutSenderStore`) へ伝播した場合, and shall not convert 下位層例外を自身の固有例外型に差し替えない (Requirement 10.5 / 10.6 と整合).
8. While 何らかのエラーで アサイン操作が中断された場合, the Display Assigner shall 中断前の内部アサイン状態を変更しないこと (可能な限りの atomic 保証) を維持する.

### Requirement 11: ピュア C# 原則の維持 (`package-foundation` Req 10)
**Objective:** As 本 spec の具象実装を EditMode テストで単独検証したい開発者, I want `DisplayAssigner` (仮称) が MonoBehaviour / ScriptableObject / Unity ライフサイクル非依存のピュア C# クラスとして提供されること, so that `package-foundation` Req 10 の設計原則が本 spec の具象でも遵守される。

**Traceability:** 親要求定義書 4.2 / 4.4 (コアロジック層) / 6.3 (保守性・拡張性) / package-foundation Req 2 / Req 10 / Req 12 (テストアセンブリ分離方針) / display-info-provider Req 8 / spout-sender-integration Req 7。

#### Acceptance Criteria
1. The Display Assigner shall define the 具象クラスを pure C# class として実装する (`UnityEngine.MonoBehaviour` / `UnityEngine.ScriptableObject` を継承しない).
2. The Display Assigner shall not require Unity ライフサイクルイベント (`Awake` / `Start` / `Update` / `OnDestroy` 等) の発火を 具象の動作条件にしない.
3. The Display Assigner shall allow 具象クラスを `new` 演算子で直接インスタンス化可能とする (コンストラクタ引数として `IDisplayInfoProvider` / `ISpoutSenderStore` を受け取る; Requirement 1.4).
4. The Display Assigner shall not reference `UnityEditor` 名前空間型 anywhere in the 具象クラスのソースコード (`package-foundation` Req 2.7 と整合).
5. Where 具象クラスが リソース (内部コレクションや下位層への参照) を保持する場合, the Display Assigner shall implement `IDisposable` or 明示的な解放 API を提供し、`Dispose` 呼び出し時に `ISpoutSenderStore` の該当解放経路も呼び出す (Requirement 6.5 と整合する端的な終端挙動).
6. The Display Assigner shall allow EditMode テストが `IDisplayInfoProvider` および `ISpoutSenderStore` のモック実装を コンストラクタ経由で注入して動作検証できる (Unity ライフサイクル非依存).
7. If 具象クラスが MonoBehaviour または Editor 専用型に依存する形で定義されている, then the Display Assigner shall be considered non-conforming and shall be rejected in review (`package-foundation` Req 10.4 と整合).

### Requirement 12: スコープ境界の遵守
**Objective:** As 他 spec (`spout-sender-integration`, `display-info-provider`, `assignment-persistence`, `entry-point-facade`) と責務が重複しないことを期待するレビュアー, I want 本 spec が永続化 / Facade / Prefab / Win32 列挙 / Spout ラッパー内部に踏み込まないこと, so that 各 spec の責務境界が明確に保たれ、二重実装や二重仕様化を防げる。

**Traceability:** package-foundation Req 10 / Req 11 / display-info-provider Req 1 / Req 6 (責務境界) / spout-sender-integration Req 2 / Req 11 (境界宣言) / 親要求定義書 4.4 (レイヤ分担)。

#### Acceptance Criteria
1. The Display Assigner shall not implement JSON 永続化 / ファイル I/O / `IAssignmentStore` 具象 (永続化は `assignment-persistence` spec の責務).
2. The Display Assigner shall not implement MonoBehaviour Facade / エントリポイント Prefab / Inspector UI / `static` アクセサ (Facade は `entry-point-facade` spec の責務).
3. The Display Assigner shall not implement Win32 API を用いたディスプレイ列挙の具象 (Win32 列挙は `display-info-provider` spec の責務であり、本 spec は `IDisplayInfoProvider` 抽象経由でのみ依存する).
4. The Display Assigner shall not implement KlakSpout の直接呼び出し / `Klak.Spout` 名前空間型への依存 / Spout センダーライフサイクルの内部実装 (Spout ラッパー内部は `spout-sender-integration` spec の責務であり、本 spec は `ISpoutSenderStore` 抽象経由でのみ依存する).
5. The Display Assigner shall not reference `Klak.Spout` 名前空間型 anywhere in the 具象実装のソースコード (`spout-sender-integration` Req 2 の抽象境界を本 spec 側からも支持する).
6. The Display Assigner shall not provide 受信側アプリ (OBS Studio / TouchDesigner) のセットアップ手順 as part of this spec (受信側手順は `samples-and-docs` spec の責務).
7. Where 本 spec の実装が 他 spec の責務範囲に踏み込む必要が判明した場合, the Display Assigner shall 該当 spec との境界を再整理し、本 spec の範囲を狭めるか、関連 spec の範囲を明示的に拡張する提案を行う.

## Dependencies and References

- **Parent requirements document**: `Docs/runtime-display-selector-requirements.md`
  - FR-02 (Camera のアサイン) を本 spec の一次要件とする (Requirement 2)
  - FR-03 (RenderTexture のアサイン) を本 spec の一次要件とする (Requirement 3)
  - FR-05 (アサイン解除 / 再アサイン) を本 spec の一次要件とする (Requirement 6)
  - FR-06 (ViewportRect 上書きによる分割表示) を本 spec の一次要件とする (Requirement 4)
  - 4.4 レイヤ構成図の「コアロジック層」(ピュア C#) に位置付ける (Requirement 11)
- **Upstream specs**:
  - `package-foundation`: Req 2 (アセンブリ境界), Req 3 (名前空間), Req 6 (`IDisplayAssigner` 抽象), Req 7 (`AssignmentRecord` 型), Req 10 (ピュア C# 原則), D-3 / D-6 / D-7 (CameraPath 基本規則およびエッジケースの委譲元)
  - `display-info-provider`: Req 1 〜 Req 5 (Windows 具象の列挙挙動およびホットプラグ追従)、Req 10 (抽象準拠) を本 spec の有効性検証 (Requirement 5) で利用する
  - `spout-sender-integration`: Req 3 (Camera モード), Req 4 (Texture モード), Req 5 (ライフサイクル), Req 2 (抽象境界), D-3 (ミラー送出許可), D-4 (`SpoutSenderCreationException`) を本 spec の送出・解放経路 (Requirements 2 / 3 / 6 / 7 / 10) で利用する
- **Downstream specs** (本 spec の完了を前提とする後続 spec):
  - `assignment-persistence`: 本 spec の クエリ API (Requirement 8) と `AssignmentRecord` を通じて現行状態を取得し、アサイン API (Requirements 2 / 3 / 4) を呼び出して復元を実行する
  - `entry-point-facade`: 本 spec の `DisplayAssigner` (仮称) を Facade MonoBehaviour 内部に保持し、Inspector 操作 / `static` アクセサから利用する
  - `samples-and-docs`: 本 spec の公開 API に対するサンプルシーン / サンプルスクリプトを提供する

## Dig Summary

- **Rounds completed**: 2 (初期生成 + ユーザー追認ラウンド)
- **Decisions made**: 12 (D-1 〜 D-12)

### Key Discoveries
1. **`CameraPath` エッジケース規則の具体化** (D-7): `package-foundation` D-7 で「display-assignment spec へ委譲」とされていたエッジケースを本 spec で pin。DontDestroyOnLoad プレフィックス、加算シーン名プレフィックス、兄弟重複のインデックス付与、の 3 規則を決定的順序で適用することで、永続化値と実行時状態の再現性を確保する (Requirement 9)。
2. **ミラー送出の整合** (D-6): `spout-sender-integration` D-3 で許可済みの「同一 Camera を複数論理番号へ並行アサイン」をアサイン API 層でも明示的に許可。論理番号ごとに独立アサインスロットを持ち、ViewportRect を論理番号ごとに保持する設計とした。ただし Unity の `Camera.rect` は 1 つしか持てないため、Camera モードのミラー送出で画面分割と併用する用途は成立しない旨を XML doc で明記する方針 (Requirement 4.7, Requirement 7.5)。
3. **固有例外型の導入** (D-2, D-4): 無効な論理番号 (`InvalidDisplayIndexException`) と Destroyed Unity オブジェクト (`DestroyedUnityObjectException`) の両方に対して固有例外を導入し、いずれも `ArgumentException` 派生とすることで既存の .NET 引数検証パターンとの整合を取る。下位層例外 (`SpoutSenderCreationException`) はラップせず再伝播させる (Requirement 10)。

### Decisions Table

| ID | Topic | Decision | Rationale | Risk |
| --- | --- | --- | --- | --- |
| D-1 | 有効性検証のタイミング | 毎回 `IDisplayInfoProvider` を呼び出す | ホットプラグ追従 | 低 |
| D-2 | 無効番号の例外型 | 固有 `InvalidDisplayIndexException : ArgumentException` | narrow catch / 引数検証慣習 | 低 |
| D-3 | `null` の扱い | `ArgumentNullException` (fail-fast) | .NET 標準 | 低 |
| D-4 | Destroyed の扱い | 固有 `DestroyedUnityObjectException : ArgumentException` | 原因識別性 | 中 |
| D-5 | 同一 Camera 同一番号の重複アサイン | ViewportRect のみ更新 (差し替えなし) | 不要な再生成回避 | 低 |
| D-6 | ミラー送出 | 許可 (spout-sender-integration D-3 と整合) | 現場要件 | 低 |
| D-7 | CameraPath エッジケース | DDoL / 加算シーン / 兄弟インデックスの 3 規則を pin | 永続化再現性 | 中 |
| D-8 | ViewportRect 未指定の維持 | `Camera.rect` を変更しない (nullable Rect?) | FR-02 明示挙動 | 低 |
| D-9 | RenderTexture の ViewportRect | 受け付けない | FR-06 の範囲 | 低 |
| D-10 | `AssignmentRecord` の役割 | クエリ戻り値型として再利用、入力は個別引数 | 重複型回避 | 低 |
| D-11 | ミラー送出の内部実装 | Camera モードでは中間 RT を生成し各 SpoutSender は Texture モードで動作。Editor で警告 1 回 | `Camera.rect` 制約回避、Camera 描画 1 回で済む最適化 | 中 |
| D-12 | Move API 形態 | 2 ステップのみ (`Unassign`→`Assign`)。利便 API なし | API 最小化、利用者の意図明示 | 低 |

### Remaining Risks (flagged for design phase)
- **R-A**: D-11 で pin した中間 RT 方式は本 spec と spout-sender-integration の責務境界を跨ぐ。設計フェーズで「中間 RT の所有者は Display Assigner か SpoutSenderStore か」「Camera の描画タイミング制御 (Manual Render / CameraEvent) を誰が行うか」を pin する必要がある。
- **R-B**: `CameraPath` の兄弟インデックス (Requirement 9.4) は動的生成環境で揺れる。設計フェーズで「プレハブ参照 GUID など Unity 固有の別識別子を併用するか」検討する余地がある (本 spec の範囲では pin しない)。
- **R-C**: 中間 RT のフォーマット・解像度選定ポリシー (Requirement 7.2) は設計フェーズで pin。暫定方針は「最初にアサインされた論理番号の DisplayInfo.Width/Height を初期値」とするが、後続アサインで解像度が異なる場合のリサイズ可否など詳細を決める必要がある。
- **R-D**: `Dispose` 終端時の `ISpoutSenderStore` との連携 (Requirement 11.5) は、`ISpoutSenderStore` 自身の `Dispose` (spout-sender-integration Req 5.5) と責務が重なるため、設計フェーズで「本 spec の `DisplayAssigner.Dispose` は下位層の `Dispose` を呼び出すか、それとも個別解除を呼び出すに留めるか」を pin する必要がある。中間 RT の解放も連動する。

### Traceability Matrix (本 spec Requirement ↔ 親要求定義書 / 関連 spec)

| 本 spec Req | 主な親要求 FR-ID / 節 | Upstream 依存 | Downstream 利用者 |
| --- | --- | --- | --- |
| Req 1 | FR-02 / FR-03 / 4.4 | package-foundation Req 2 / Req 3 / Req 6 / Req 10 | entry-point-facade / assignment-persistence |
| Req 2 | FR-02 / FR-15 | package-foundation Req 6.1 / spout-sender-integration Req 3 / display-info-provider Req 1 | entry-point-facade (Facade 経由呼び出し) |
| Req 3 | FR-03 / FR-15 | package-foundation Req 6.2 / spout-sender-integration Req 4 / Req 5 | entry-point-facade (Facade 経由呼び出し) |
| Req 4 | FR-06 / FR-02 | package-foundation Req 6.3 / Req 7.3 | entry-point-facade / assignment-persistence (Rect の保存経路) |
| Req 5 | FR-01 / FR-02 | display-info-provider Req 1 / Req 2 / Req 5 / package-foundation Req 4 | assignment-persistence (復元時の番号検証) |
| Req 6 | FR-05 | package-foundation Req 6.4 / spout-sender-integration Req 5 | entry-point-facade / assignment-persistence (上書き復元) |
| Req 7 | FR-15 / 5.5 (ミラー送出) | spout-sender-integration Req 3.7 / Req 4.8 / D-3 / display-info-provider Req 4 | samples-and-docs (ミラー利用例) |
| Req 8 | FR-07 / FR-08 (読み取り前提) | package-foundation Req 6.5 / Req 7.3 | assignment-persistence / entry-point-facade |
| Req 9 | FR-07 (永続化基盤) | package-foundation Req 7.3 / D-3 / D-6 / D-7 | assignment-persistence (JSON 値との一致) |
| Req 10 | FR-02 / 6.3 | package-foundation Req 6.6 / spout-sender-integration Req 12 (SpoutSenderCreationException) | すべての上位呼び出し元 (narrow catch 可能化) |
| Req 11 | 4.2 / 4.4 / 6.3 | package-foundation Req 10 / Req 12 | テストコード (EditMode 独立検証) |
| Req 12 | 4.4 (レイヤ分担) | package-foundation Req 10 / Req 11 / display-info-provider Req 1 / spout-sender-integration Req 2 | すべての関連 spec のレビュー観点 |
