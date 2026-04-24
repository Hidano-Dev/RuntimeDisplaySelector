# Requirements Document

## Project Description (Input)
RuntimeDisplaySelector パッケージの Windows ディスプレイ情報取得機能を実装する。`package-foundation` spec で定義された `IDisplayInfoProvider` インターフェースと `DisplayInfo` 値型に対する、Windows 向け具象実装を提供する。

含める範囲:
- Win32 API (`EnumDisplayMonitors` / `GetMonitorInfo` / `EnumDisplayDevices` / `EnumDisplaySettings` など) を P/Invoke で呼び出す具象 `IDisplayInfoProvider` 実装 (例: `Win32DisplayInfoProvider`)
- 論理ディスプレイ番号 (0 始まり) の付与規則 (OS の列挙順に沿う)
- ディスプレイ名の取得 (Friendly Name / Device Name のフォールバック順序)
- ディスプレイ解像度 (幅 / 高さ) の取得
- ディスプレイ構成の実行時変化 (ホットプラグ・解像度変更) への追従 (呼び出すたびに最新情報を返す)
- Editor / Standalone 双方で同一挙動
- エラーハンドリング (Win32 API 呼び出し失敗時のログ出力と既定値フォールバック)
- EditMode テスト向けのモック実装 (`InMemoryDisplayInfoProvider` 等) の提供は任意

含めない範囲:
- 物理ディスプレイの制御 (全画面化、解像度変更、DPI 変更)
- macOS / Linux 向けディスプレイ列挙 (本 spec は Windows 限定)
- Unity 標準 `Display.displays` API の利用 (ディスプレイ名取得不能のため採用しない)

関連する親要求定義書: `Docs/runtime-display-selector-requirements.md` の FR-01 (ディスプレイ一覧取得), 7 節の制約事項 (Windows / D3D 限定)。
依存する spec: `package-foundation` (コア抽象 `IDisplayInfoProvider` と `DisplayInfo` 型の定義)。

## Open Questions and Decisions (Dig)

| ID | トピック | 決定 | 根拠 | リスク |
| --- | --- | --- | --- | --- |
| D-1 | 非 Windows 環境での挙動 (Req 1.8) | 空の `IReadOnlyList<DisplayInfo>` を返し、初回呼び出し時 1 回限り `Debug.LogWarning` で「Windows 専用」を通知する | 例外を投げずアプリを継続可能にする。Unity Editor 上での誤起動時も安全。CI / クロスプラットフォームテストでも安定。 | 低 |
| D-2 | 論理番号と Unity `Display.displays` の関係 | `DisplayInfo.LogicalIndex` は Win32 列挙順のみに従う独立した番号。Unity `Display.displays` との対応付けは利用者責任として契約化 | 親要求定義書 FR-01 の「OS の列挙順」に正確に従う。Unity 側の揺れの影響を受けない。 | 低 |
| D-3 | 解像度取得と DPI 扱い | Windows が現在設定しているディスプレイモード (`EnumDisplaySettings(ENUM_CURRENT_SETTINGS)` の `DEVMODE.dmPelsWidth` / `dmPelsHeight`) を `DisplayInfo.Width/Height` として返す。物理パネルの固有解像度ではなく「OS がそのディスプレイに対して出力している実解像度」(例: FHD パネル上で 4K DSR / カスタムスケーリングが適用されている場合は 4K を返す)。DPI スケーリングによる仮想化を避けるため、プロセスは per-monitor DPI aware として振る舞う | ユーザー要望: 「FHD の物理モニタに対して DPI で 4K にしている場合はアプリ内で 4K と認識してほしい」。OS が出力している実モード値を一次真実と置くことで、受信側アプリとの解像度整合が取れる。 | 中: DPI awareness 設定の責務と、仮想化を受けない API 選択の精度が実装側に求められる |
| D-4 | DPI awareness の責務 | Unity プロセスの DPI 設定に任せ、本パッケージは `SetProcessDpiAwarenessContext` を呼ばない。XML doc に「per-monitor DPI aware 環境を前提とする」旨を明記する | 既存プロセスの DPI 設定を一方的に変更しない安全側の選択。Unity 6.3 デフォルトで per-monitor DPI aware になっているケースが多く、現場運用上も問題が出にくい。 | 中: Unity バージョンや互換性設定次第で DPI aware でない場合があり、その場合は `DisplayInfo.Width/Height` に仮想化された値が返る可能性がある — XML doc で利用者に注意喚起する |
| D-5 | Friendly Name の取得深度 | `EnumDisplayDevices` の `DeviceString` (アダプタ/モニタ名相当) を Friendly Name ソースとして採用。CCD API / レジストリ EDID 解析は本 spec では行わない | 実装容易性と契約充足のバランス。一般的なモニタで「Dell U2720Q」等のモデル名は取得可能。複数ディスプレイで同名衝突が発生しても論理番号 (D-2) で識別可能。 | 低: 同名モニタが並ぶ現場では Friendly Name だけでの区別は不可能。CCD API 併用の拡張は将来要件。 |
| D-6 | `InMemoryDisplayInfoProvider` の配置 | Tests アセンブリ (`Tests/Runtime/`) に限定して提供。Runtime 公開 API には含めない | Runtime API サーフェスを最小に保ち、テスト支援を分離。サンプルから直接利用はできないが、サンプルコードには専用の簡易実装を埋め込む方針で対応可能。 | 低 |
| D-7 | Win32 API 呼び出し経路の文字コード | `EnumDisplayDevices` / `EnumDisplaySettings` / `GetMonitorInfo` は Unicode エントリポイント (`EnumDisplayDevicesW` / `EnumDisplaySettingsW` / `GetMonitorInfoW`) を優先採用する。`CharSet = CharSet.Unicode` を P/Invoke に明示する | 日本語 Windows 等で非 ASCII 文字を含む Friendly Name を文字化けなく取得するため。Unity の文字列型 (`string`) は UTF-16 であり、Unicode エントリポイントと整合する。 | 低: 実装確定は `spec-design` に委譲するが、要件として Unicode 取得を保証しておくことで R-D を早期に低減する |

## Introduction
本 spec は RuntimeDisplaySelector パッケージにおける「Windows ディスプレイ情報取得機能」の具象実装を整備することを目的とする。`package-foundation` spec (Req 4) が定義した抽象 `IDisplayInfoProvider` インターフェースおよび `DisplayInfo` 値型に対して、Win32 API を P/Invoke 経由で呼び出す具象実装を提供する。親要求定義書 `Docs/runtime-display-selector-requirements.md` の FR-01 (ディスプレイ一覧取得) を実装上の一次ソースとし、Unity 標準 `Display.displays` API ではディスプレイ識別名が取得できないという 7 節制約事項を背景に、Win32 API ベースの取得機構を Editor / Standalone で共通利用する。本 spec では物理ディスプレイの制御 (全画面化、解像度変更、DPI 変更) は扱わず、読み取り専用の列挙 API のみを提供する。

本ドキュメントにおけるシステム主語は "Display Info Provider" と表記する。これは本 spec が整備する Windows 向け `IDisplayInfoProvider` 具象実装 (仮称 `Win32DisplayInfoProvider`、正式名は設計フェーズで確定) および関連するテスト支援実装を含めた成果物全体を指す。EARS の構文要素 (`When` / `If` / `While` / `Where` / `The [system] shall`) は英語を維持し、可変部分 (イベント・条件・応答) のみ日本語化する。

## Boundary Context
- **In scope**:
  - `IDisplayInfoProvider` の Windows 向け具象実装 (本 spec では仮称 `Win32DisplayInfoProvider`、正式名は設計フェーズで確定) の提供
  - Win32 API (`EnumDisplayMonitors` / `GetMonitorInfo` / `EnumDisplayDevices` / `EnumDisplaySettings` 等) の P/Invoke 宣言と呼び出し
  - 論理ディスプレイ番号 (0 始まり) の付与 (OS の列挙順に沿う)
  - ディスプレイ名の取得 (Friendly Name → Device Name → フォールバック値のフォールバック順序)
  - ディスプレイ解像度 (幅 / 高さ、ピクセル単位) の取得
  - 呼び出し毎に最新のディスプレイ構成を返す (ホットプラグ・解像度変更への追従)
  - Editor Play Mode と Standalone ビルドで同一挙動
  - Win32 API 呼び出し失敗時のエラーハンドリング (ログ出力と既定値フォールバック)
- **Out of scope**:
  - 物理ディスプレイの制御 (全画面化 / 解像度変更 / DPI 変更)
  - macOS / Linux / Android / iOS 向けディスプレイ列挙
  - Unity 標準 `Display.displays` API の利用 (ディスプレイ識別名を取得できないため非採用)
  - ディスプレイ構成変化イベントの通知 API (ポーリング前提、イベント通知は将来要件)
  - `IDisplayInfoProvider` 抽象および `DisplayInfo` 型の定義 (`package-foundation` spec に帰属)
  - Spout センダーへのアサイン (`display-assignment` / `spout-sender-integration` spec の責務)
- **Adjacent expectations**:
  - 本 spec の成果物は `package-foundation` spec が定義した `IDisplayInfoProvider` / `DisplayInfo` 契約 (package-foundation Req 4) に完全準拠する
  - 本 spec の成果物は `package-foundation` spec で確立された Runtime アセンブリ境界 (Req 2) および名前空間規約 (Req 3) に準拠する
  - 本 spec の成果物は `package-foundation` spec のコア原則 (Req 10: ピュア C#、MonoBehaviour 非依存) を維持する
  - 後続 spec (`display-assignment`, `entry-point-facade`) は本 spec の具象実装を `IDisplayInfoProvider` 抽象経由で参照する
  - `Display.displays` の利用を避ける決定は親要求定義書 7 節および上記 Out of scope に従う

## Requirements

### Requirement 1: Win32 API ベースのディスプレイ列挙具象実装
**Objective:** As 本パッケージの API 利用者, I want Windows が認識するディスプレイ一覧を取得できる `IDisplayInfoProvider` の具象実装, so that Unity 標準 API では得られないディスプレイ識別情報を含めた列挙結果を Editor / Standalone 双方で取得できる (FR-01)。

#### Acceptance Criteria
1. The Display Info Provider shall provide a Windows 向け具象クラス (例: `Win32DisplayInfoProvider`) that implements the `IDisplayInfoProvider` interface defined by the `package-foundation` spec.
2. The Display Info Provider shall place 具象クラスを `Hidano.RuntimeDisplaySelector` 名前空間 (またはそのサブ名前空間) 配下 (package-foundation Req 3 準拠).
3. The Display Info Provider shall place 具象クラスのソースコードを Runtime アセンブリ (`Runtime/` 配下) に配置し、Editor 専用依存 (`UnityEditor.*`) を一切持たない (package-foundation Req 2 および Req 10 準拠).
4. The Display Info Provider shall return ディスプレイ一覧を読み取り専用コレクション型 (例: `IReadOnlyList<DisplayInfo>`) として返却し、呼び出し側から内部コレクションを書き換えられない状態を保つ.
5. When `IDisplayInfoProvider` の列挙 API が呼び出される, the Display Info Provider shall invoke Win32 API (例: `EnumDisplayMonitors` / `GetMonitorInfo` / `EnumDisplayDevices` / `EnumDisplaySettings`) を通じて Windows が認識するディスプレイ構成を取得する.
6. The Display Info Provider shall not depend on `UnityEngine.Display.displays` for ディスプレイ名取得 (親要求定義書 7 節および Out of scope 参照).
7. The Display Info Provider shall not inherit from `UnityEngine.MonoBehaviour` or `UnityEngine.ScriptableObject` (package-foundation Req 10 準拠).
8. If 呼び出し環境が Windows プラットフォームでない (例: macOS / Linux Editor), then the Display Info Provider shall return 空の `IReadOnlyList<DisplayInfo>` and shall emit a `Debug.LogWarning` one time per プロセス起動 indicating 「本パッケージは Windows 専用である」(see D-1).
9. If 呼び出し環境が Windows プラットフォームでない, then the Display Info Provider shall not throw exceptions from 列挙 API の公開シグネチャ.

### Requirement 2: 論理ディスプレイ番号の付与規則
**Objective:** As 本パッケージの利用者および受信側アプリで論理番号を物理ディスプレイに対応付ける運用者, I want 0 始まりの論理ディスプレイ番号が OS の列挙順に沿って安定的に付与されること, so that 受信側アプリでの割り当て設計と Unity 側のアサインが予測可能に対応する (FR-01)。

#### Acceptance Criteria
1. The Display Info Provider shall assign 論理ディスプレイ番号 (`DisplayInfo.LogicalIndex` または package-foundation Req 4 で定義された同等フィールド) を 0 から昇順の整数で付与する.
2. The Display Info Provider shall determine 論理ディスプレイ番号の並び順を Win32 API が列挙コールバックを呼び出す順序 (OS の列挙順) に従って決定する.
3. When 同一のディスプレイ構成に対して ディスプレイ列挙 API が複数回呼び出される, the Display Info Provider shall return 同一のディスプレイに対して同一の論理ディスプレイ番号を付与する (OS の列挙順が変化しない限り).
4. The Display Info Provider shall assign 論理ディスプレイ番号を 0, 1, 2, ... の連続な整数として付与する (欠番を作らない).
5. When ディスプレイ構成が変化した後 (ホットプラグ・切断・順序変更) に ディスプレイ列挙 API が呼び出される, the Display Info Provider shall assign 再列挙結果に対して 0 始まりの連続な論理ディスプレイ番号を改めて付与する (構成変化後の OS 列挙順に従って再計算する).
6. The Display Info Provider shall document (XML ドキュメントコメント等で) 論理ディスプレイ番号がディスプレイ構成変化時に変化しうる旨を明記し、利用側が永続化値との同期タイミングを設計できる状態を提供する.

### Requirement 3: ディスプレイ名の取得とフォールバック
**Objective:** As 受信側アプリでディスプレイを識別する運用者, I want OS が報告するディスプレイ識別名が取得できる API, so that 複数ディスプレイ構成での対応付けが人間にとって判別しやすくなる (FR-01)。

#### Acceptance Criteria
1. The Display Info Provider shall populate `DisplayInfo.Name` (または package-foundation Req 4 で定義された同等の名称フィールド) を OS が報告するディスプレイ名で設定する.
2. The Display Info Provider shall attempt to resolve ディスプレイ名を次のフォールバック順序で解決する: (1) Friendly Name として `EnumDisplayDevices` の `DISPLAY_DEVICE.DeviceString` (アダプタ/モニタ名相当、see D-5) → (2) Device Name として `MONITORINFOEX.szDevice` 相当のデバイスパス (例: `\\.\DISPLAY1`) → (3) 説明的な代替文字列.
3. When Friendly Name を Win32 API から取得できる, the Display Info Provider shall set Friendly Name を `DisplayInfo.Name` に設定する.
4. If Friendly Name を Win32 API から取得できない, then the Display Info Provider shall fall back to Device Name を `DisplayInfo.Name` に設定する.
5. If Friendly Name と Device Name のどちらも Win32 API から取得できない, then the Display Info Provider shall set `DisplayInfo.Name` を説明的な代替文字列 (空文字ではなく論理ディスプレイ番号を含む識別可能な値、例: `"Display {index}"` 相当) に設定する (package-foundation Req 4.6 準拠).
6. The Display Info Provider shall not set `DisplayInfo.Name` to 空文字列 ("") または `null` under any 取得条件 (フォールバック経路を経ても常に非空値を保証する).
7. Where Win32 API の Unicode エントリポイント (`EnumDisplayDevicesW` 等) を採用する場合, the Display Info Provider shall preserve 非 ASCII 文字 (日本語等) を文字化けなく `DisplayInfo.Name` に反映する (see D-7).
8. The Display Info Provider shall document フォールバック順序 (Friendly Name → Device Name → 代替文字列) および CCD API / EDID 非採用の方針を XML ドキュメントコメントに明記する.

### Requirement 4: ディスプレイ解像度の取得
**Objective:** As ViewportRect 設計および受信側アプリの出力解像度確認を行う開発者, I want 各ディスプレイの現在の解像度 (幅 / 高さ) をピクセル単位で取得できる API, so that 分割表示レイアウトの設計と送出解像度の整合確認が行える (FR-01)。

#### Acceptance Criteria
1. The Display Info Provider shall populate `DisplayInfo.Width` (`int`, ピクセル) with 当該ディスプレイの現在の水平解像度.
2. The Display Info Provider shall populate `DisplayInfo.Height` (`int`, ピクセル) with 当該ディスプレイの現在の垂直解像度.
3. The Display Info Provider shall obtain 解像度情報を Win32 API (優先的に `EnumDisplaySettings` with `ENUM_CURRENT_SETTINGS` の `DEVMODE.dmPelsWidth` / `dmPelsHeight`; 補助的に `MONITORINFO.rcMonitor` の width / height) を通じて取得する.
4. The Display Info Provider shall return 解像度として Windows が当該ディスプレイに対して現在出力している実モード解像度 (`DEVMODE.dmPelsWidth` / `dmPelsHeight` 相当、see D-3) を返し、DPI スケーリングによる仮想化値や物理パネル固有解像度ではなく OS が現在のディスプレイモードとして設定している値を一次真実とする (例: FHD パネルに対して 4K DSR / カスタムスケーリング適用時は 4K を返す).
5. The Display Info Provider shall assume 実行プロセスが per-monitor DPI aware であり、`SetProcessDpiAwarenessContext` を含む プロセス DPI awareness を変更する API を呼び出してはならない (see D-4).
6. The Display Info Provider shall document (XML ドキュメントコメントで) 「per-monitor DPI aware 環境を前提とする。本パッケージは DPI awareness を変更しない。Unity プロセスが DPI aware でない場合、Width / Height に仮想化された値が返る可能性がある」旨を明記する.
7. If 当該ディスプレイの解像度が Win32 API から取得できない, then the Display Info Provider shall set `DisplayInfo.Width` および `DisplayInfo.Height` を説明的な既定値 (例: `0`) に設定し、該当ディスプレイに対するエラーログを出力する (Req 7 参照).
8. The Display Info Provider shall set `DisplayInfo.Width` および `DisplayInfo.Height` を非負整数 (`>= 0`) のみ (負値は決して返さない).

### Requirement 5: 実行時ディスプレイ構成変化への追従
**Objective:** As ライブイベント中に HDMI 接続の抜き差しが発生する現場運用者, I want 呼び出すたびに最新のディスプレイ構成が返される API, so that ホットプラグや解像度変更後も追加のリセット操作なしに最新状態を取得できる (FR-01)。

#### Acceptance Criteria
1. When ディスプレイ列挙 API が呼び出される, the Display Info Provider shall invoke Win32 API を呼び出し直し、呼び出し時点で OS が認識する最新のディスプレイ構成を返す.
2. The Display Info Provider shall not cache ディスプレイ列挙結果を複数の API 呼び出しにわたって再利用しない (呼び出し毎に再列挙する方針を採用し、単一呼び出し内部のローカルキャッシュのみ許容する).
3. When ディスプレイがホットプラグにより追加または切断される, the Display Info Provider shall reflect 追加または切断結果を次回の列挙 API 呼び出しの結果に反映する.
4. When 当該ディスプレイの解像度が OS 側で変更される, the Display Info Provider shall reflect 変更後の解像度を次回の列挙 API 呼び出しの結果に反映する.
5. The Display Info Provider shall document (XML ドキュメントコメントで) 呼び出し毎に Win32 API が呼ばれるため、高頻度 (毎フレーム等) の呼び出しは推奨されない旨を明記する (親要求定義書 6.2 のパフォーマンス要件 10 ms 未満目安を維持するため).
6. The Display Info Provider shall not register OS イベント (`WM_DISPLAYCHANGE` 等) の購読や変更通知コールバックを本 spec のスコープで提供しない (ポーリング前提、イベント通知は将来要件として Out of scope).

### Requirement 6: Editor / Standalone の挙動等価性
**Objective:** As Unity Editor での動作確認と Standalone ビルド後の現場動作を同一経路で保証したい開発者, I want Editor Play Mode と Standalone ビルドで同一の列挙ロジックが動作すること, so that Editor 確認のみで Standalone 挙動を高信頼で推定できる (FR-01, FR-16)。

#### Acceptance Criteria
1. The Display Info Provider shall invoke 同一の Win32 API 呼び出し経路を Unity Editor Play Mode および Standalone ビルドの双方で使用する.
2. The Display Info Provider shall not branch 内部実装を Editor / Standalone で条件分岐させる (プリプロセッサ `#if UNITY_EDITOR` 等により挙動差を生じさせない).
3. When 同一のディスプレイ構成に対して Unity Editor Play Mode と Standalone ビルドで ディスプレイ列挙 API が呼び出される, the Display Info Provider shall return 等価な `DisplayInfo` シーケンス (同一の論理ディスプレイ番号、ディスプレイ名、解像度) を返す.
4. The Display Info Provider shall not depend on Editor 専用型 (`UnityEditor.*`) within 具象実装のソースコード (package-foundation Req 2.7 準拠).
5. Where Windows 以外の Editor (例: macOS Editor) で本具象実装がインスタンス化された場合, the Display Info Provider shall exhibit the 同一のフォールバック挙動 (Req 1.8 参照) regardless of Play Mode / Edit Mode.

### Requirement 7: Win32 API 呼び出し失敗時のエラーハンドリング
**Objective:** As 実行環境の不具合によりディスプレイ情報が取得できない状況でもアプリケーションをクラッシュさせたくない開発者, I want Win32 API 呼び出し失敗時の安全なフォールバック, so that ディスプレイ構成が不明な状況でもアプリケーションが継続動作できる。

#### Acceptance Criteria
1. If Win32 API 呼び出し (例: `EnumDisplayMonitors`, `GetMonitorInfo`, `EnumDisplayDevices`, `EnumDisplaySettings`) が失敗する (戻り値が失敗を示す、または `GetLastError` が非ゼロ値を返す), then the Display Info Provider shall suppress 例外の伝播し、エラーログを出力する.
2. If ディスプレイ列挙の初期段階で Win32 API が致命的に失敗する (モニタ列挙そのものが不可能な状態), then the Display Info Provider shall return 空の `IReadOnlyList<DisplayInfo>` and shall emit an エラーログ.
3. If 個別のディスプレイに対する情報取得 (名前 / 解像度) が失敗する, then the Display Info Provider shall continue to 列挙を継続 for the その他のディスプレイ, and shall apply 既定値 to the 失敗したディスプレイ per Req 3.5 (名称フォールバック) and Req 4.7 (解像度フォールバック).
4. The Display Info Provider shall include 失敗した Win32 API の関数名 および `GetLastError` で取得したエラーコード in the エラーログメッセージ, so that 調査時に原因を特定できる.
5. The Display Info Provider shall use `UnityEngine.Debug.LogError` / `UnityEngine.Debug.LogWarning` (または同等の Unity ログ出力 API) for エラーログ出力.
6. The Display Info Provider shall not throw exceptions from 列挙 API の公開シグネチャ (`IDisplayInfoProvider` の API) except for プログラミングエラー (契約違反、例: 引数 `null` に対する `ArgumentNullException`).
7. If 同一プロセス内で 繰り返し同一の Win32 API 失敗が発生する, then the Display Info Provider shall rate-limit または抑制 ログ出力 (例: 同一失敗につき 1 プロセス中 1 回のみ出力する) so that ログが爆発的に増加しない状態を保つ.

### Requirement 8: ピュア C# 原則とテスタビリティの維持
**Objective:** As コア抽象 `IDisplayInfoProvider` を EditMode テストでモック実装を注入して検証したい開発者, I want 具象実装が Unity ライフサイクル非依存のピュア C# クラスとして提供されること, so that package-foundation の設計原則 (Req 10) が具象実装でも遵守される。

#### Acceptance Criteria
1. The Display Info Provider shall define 具象実装を pure C# クラスとして (MonoBehaviour / ScriptableObject を継承せず).
2. The Display Info Provider shall not require Unity ライフサイクル (`Awake`, `Start`, `Update` など) の発火を具象実装の動作条件としない.
3. The Display Info Provider shall allow 具象実装を `new` 演算子で直接インスタンス化可能とする (コンストラクタ引数が必要な場合はその契約を XML ドキュメントコメントで明示する).
4. Where 具象実装がネイティブハンドルまたはアンマネージドリソースを保持する場合, the Display Info Provider shall implement `IDisposable` (または等価な明示的解放 API) and shall document その解放契約を XML ドキュメントコメントに明記する.
5. The Display Info Provider shall not rely on `UnityEngine.Display.displays` or `UnityEditor.*` within 具象実装 (package-foundation Req 10 準拠および Out of scope 参照).
6. The Display Info Provider shall keep 具象実装のスレッド安全性契約 (Unity メインスレッド専用 / 任意スレッド呼び出し可) を XML ドキュメントコメントに明記する (既定方針は Unity メインスレッド専用とし、設計フェーズで最終確定する).

### Requirement 9: オプションのインメモリ実装 (テスト支援)
**Objective:** As EditMode テストで `IDisplayInfoProvider` に依存するロジックを検証したいテスト作成者, I want Win32 API に依存しないインメモリ実装, so that テスト実行時に任意のディスプレイ構成を注入できる。

#### Acceptance Criteria
1. Where 本 spec でインメモリ実装を提供する場合, the Display Info Provider shall provide インメモリ実装クラス (例: `InMemoryDisplayInfoProvider`) that implements `IDisplayInfoProvider` and does not invoke Win32 API.
2. Where 本 spec でインメモリ実装を提供する場合, the Display Info Provider shall allow テストコードが任意の `DisplayInfo` シーケンスをインメモリ実装にコンストラクタ注入またはセッター注入できる構成とする.
3. Where 本 spec でインメモリ実装を提供する場合, the Display Info Provider shall place インメモリ実装を Tests アセンブリ (`Tests/Runtime/` 配下) に限定して配置し、Runtime 公開 API サーフェスには含めない (see D-6).
4. The Display Info Provider shall treat インメモリ実装の提供を本 spec 成果物の推奨事項 (SHOULD) とし、本 spec 完了時点で Tests アセンブリが未整備である場合は後続 spec (`display-assignment` / `assignment-persistence`) の Tests 整備タイミングに合流して提供することを許容する.
5. Where インメモリ実装が提供される場合, the Display Info Provider shall ensure インメモリ実装が Req 1.4 (読み取り専用コレクション) / Req 2.1-2.4 (論理番号規則) / Req 3.6 (Name 非空保証) と同一の契約を満たす, so that テストコードから見た Win32 実装との挙動等価性が担保される.

### Requirement 10: API 契約の package-foundation 抽象への準拠
**Objective:** As コア抽象に依存する後続 spec (`display-assignment`, `entry-point-facade`) の実装者, I want 本 spec の具象実装が package-foundation で定義された抽象契約から逸脱しないこと, so that 抽象経由でのみ依存する呼び出し側コードが破壊的変更を受けない (package-foundation Req 4, Req 10)。

#### Acceptance Criteria
1. The Display Info Provider shall implement すべての `IDisplayInfoProvider` 公開メンバ (package-foundation spec Req 4 で定義されたもの) を抽象の契約どおりに提供する.
2. The Display Info Provider shall return collection types that match the 抽象が要求する読み取り専用コレクション型 (例: `IReadOnlyList<DisplayInfo>`).
3. The Display Info Provider shall not extend the `IDisplayInfoProvider` 契約 で抽象側に追加メンバを逆流させない (具象実装固有の追加 API が必要な場合は具象クラス自身の追加メンバとして定義する).
4. The Display Info Provider shall populate each field of `DisplayInfo` (`LogicalIndex`, `Name`, `Width`, `Height`) following the 意味契約 defined in package-foundation Req 4 および本 spec の Req 2 / Req 3 / Req 4.
5. If package-foundation の `IDisplayInfoProvider` または `DisplayInfo` の契約が将来変更される, then the Display Info Provider shall update 具象実装を変更後の契約に整合するように追随する (本 spec のスコープ外の変更管理として記録する).
6. While 後続 spec が 本 spec の具象実装を参照する場合, the Display Info Provider shall guarantee 参照は `IDisplayInfoProvider` 抽象経由で可能であり、具象クラス型への直接キャストを強制しない状態を保つ.

### Requirement 11: 親要求定義書へのトレーサビリティ
**Objective:** As 本 spec と親要求定義書の整合性を監査したいレビュアー, I want 本 spec の各要求項目と親要求定義書の FR-ID との対応関係が明示されること, so that スコープ漏れ・過剰実装を検出できる。

#### Acceptance Criteria
1. The Display Info Provider shall trace 本 spec の要件がカバーする親要求定義書の FR-ID を FR-01 (ディスプレイ一覧取得) および FR-16 (Editor / Standalone 同一挙動) として Dependencies and References セクションに明記する.
2. The Display Info Provider shall document 親要求定義書 7 節 (制約事項: Windows / D3D 限定、`Display.displays` 非採用方針) に本 spec の実装方針が準拠していることを Introduction / Boundary Context セクションで明示する.
3. Where 親要求定義書の記述と本 spec のコア抽象契約 (XML doc コメント) が矛盾する場合, the Display Info Provider shall prioritize 親要求定義書を正とし、本 spec 側を修正する方針を採る.
4. If 本 spec が親要求定義書に存在しない機能要件を新規に導入している場合, then the Display Info Provider shall document その導入根拠を Dig セクションまたは Decisions table に追記し、レビューで承認を得る.

## Dependencies and References

- **Parent requirements document**: `Docs/runtime-display-selector-requirements.md`
  - FR-01 (ディスプレイ一覧取得) を本 spec の一次要件とする
  - 7 節 (制約事項) の Windows / D3D 限定および `Display.displays` 非採用方針に準拠する
  - FR-16 (Editor / Standalone 同一挙動) に準拠する
- **Upstream spec**: `package-foundation`
  - Req 2 (Runtime / Editor アセンブリ分離) に準拠する
  - Req 3 (名前空間規約 `Hidano.RuntimeDisplaySelector`) に準拠する
  - Req 4 (`IDisplayInfoProvider` / `DisplayInfo` 抽象の定義) が本 spec の具象化対象である
  - Req 10 (コアロジックのピュア C# 原則) に準拠する
  - Req 11 (配布形態) / Req 12 (テストアセンブリ分離方針) に従い、本 spec の具象実装ソースコードは `RuntimeDisplaySelector/Packages/com.hidano.runtime-display-selector/Runtime/` 配下、テスト支援 (`InMemoryDisplayInfoProvider` 等) は `Tests/Runtime/` 配下に配置する
- **Downstream specs** (本 spec の完了を前提とする後続 spec):
  - `display-assignment`: 本 spec の `IDisplayInfoProvider` 具象実装を用いて論理ディスプレイ番号の有効性検証を行う
  - `entry-point-facade`: Inspector 上のディスプレイ一覧表示機能 (FR-11) で本 spec の具象実装を利用する

## Dig Summary

- **Rounds completed**: 2
- **Questions asked**: 7 (Round 1: 3, Round 2: 3 + 補足 1)
- **Decisions made**: 7 (D-1 〜 D-7)

### Key Discoveries
1. **DPI 扱いの方針決定** (D-3, D-4): ユーザーの現場要件は「OS が出力している実モード解像度」であり、DPI 仮想化された値ではない。これを受けて取得 API を `EnumDisplaySettings(ENUM_CURRENT_SETTINGS)` の DEVMODE に pin。一方で DPI awareness 変更は Unity プロセスの責務に委ね、本パッケージは前提条件として XML doc に明記する方針とした。
2. **論理番号の独立性** (D-2): Unity `Display.displays` との紐付けを意図的に行わないことで、親要求定義書 FR-01 の「OS の列挙順」に厳密に従う設計とした。受信側アプリがどちらのインデックスに従うかは利用者責任。
3. **Tests アセンブリ合流戦略** (D-6): `InMemoryDisplayInfoProvider` は後続 spec (display-assignment / assignment-persistence) の Tests 整備タイミングに合流して提供する方針。本 spec を単独で完結させる必要なしに、Tests は横断的に一括整備する。
4. **Unicode エントリポイントの採用** (D-7): 日本語 Windows 等で非 ASCII 文字を含む Friendly Name を文字化けなく取得するため、`EnumDisplayDevicesW` / `EnumDisplaySettingsW` / `GetMonitorInfoW` を採用する方針を要件 (Req 3.7) に組み込んだ。

### Decisions Table

| ID | Topic | Decision | Rationale | Risk |
| --- | --- | --- | --- | --- |
| D-1 | 非 Windows 挙動 | 空列挙 + 1 回限りの `LogWarning` | 安全側、例外を投げない | 低 |
| D-2 | Unity Display.displays との関係 | 独立した論理番号 (Win32 列挙順のみ) | FR-01 準拠、依存を最小化 | 低 |
| D-3 | 解像度の意味 | OS 現在モード (DEVMODE) | ユーザー要望 (FHD→4K DSR) に直結 | 中 |
| D-4 | DPI awareness | Unity 任せ、XML doc で前提明記 | プロセス設定を一方的に変えない | 中 |
| D-5 | Friendly Name 深度 | `EnumDisplayDevices.DeviceString` まで | 実装容易性と識別性のバランス | 低 |
| D-6 | InMemory 実装配置 | Tests アセンブリ限定 | Runtime サーフェス最小化 | 低 |
| D-7 | P/Invoke 文字コード | Unicode エントリポイント (`*W`) + `CharSet.Unicode` | 非 ASCII 文字の文字化け回避 | 低 |

### Remaining Risks (flagged for design phase)
- **R-A**: per-monitor DPI aware でない Unity 環境での挙動 (D-4) は XML doc 警告のみに留まる。EditMode テストで DPI 非 aware 状態の再現が難しく、実機検証に依存する。
- **R-B**: 同一モデルのモニタが複数並ぶ現場では Friendly Name だけでの識別不可 (D-5)。受信側アプリ側で論理番号 (D-2) を主キーとする設計が必要。
- **R-C**: `SetProcessDpiAwarenessContext` を呼ばない (D-4) 方針は、ユーザーが明示的に DPI unaware な Unity プロジェクトを作っていた場合に静かに誤った解像度を返す。README の FAQ として記載する必要がある (samples-and-docs spec)。
- **R-D**: `EnumDisplayDevices.DeviceString` の内容は GPU ドライバおよび OS 言語設定に依存する (英語ドライバ vs 日本語 Windows 等)。Unicode エントリポイントの採用 (D-7) で文字化けは回避できるが、取得文字列自体の表現差異は残る。実機検証が必要。
- **R-E**: Req 8.6 で言及したスレッド安全性契約 (メインスレッド専用 / 任意スレッド可) の最終判断は `spec-design` で確定する。現時点では「メインスレッド専用」を既定方針として XML doc に記載する想定。
