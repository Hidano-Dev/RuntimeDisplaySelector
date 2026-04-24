# 実装計画: display-info-provider

本計画は `package-foundation` spec が確立する `IDisplayInfoProvider` / `DisplayInfo` 抽象に対する Windows 向け具象実装 (`Win32DisplayInfoProvider`) とテスト支援実装 (`InMemoryDisplayInfoProvider`) を、TDD (Red → Green → Refactor) サイクルで段階的に構築するためのタスク一覧である。各サブタスクは 1〜3 時間程度で完結する粒度で、design.md の `Requirements Traceability` に従って要件 ID と対応付けている。

> **前提**: `package-foundation` spec の成果物 (`Runtime/Hidano.RuntimeDisplaySelector.asmdef`, `IDisplayInfoProvider`, `DisplayInfo`) が存在する状態を起点とする。本 spec は当該抽象を変更せず、Runtime アセンブリの `Platform/Windows/` 配下に新規実装を追加する。
>
> **TDD サイクル**: 各実装サブタスクは「失敗するテストを追加 (Red) → 実装して緑化 (Green) → リファクタ (Refactor)」を 1 単位とする。Windows 固有の P/Invoke 部分は EditMode テスト不能なため、Interop 境界を分離して上位ロジックをモック可能にする方針を採る。
>
> **並列マーカー (P)**: 同一親タスク配下で、互いの成果物に依存しないサブタスクに付与する。Interop 層の構造体定義など独立性の高い単位に限る。

## 1. 基盤: テストアセンブリとビルド境界の整備

- [ ] 1.1 Tests アセンブリ定義と EditMode テスト受け皿を整備する
  - `Tests/Runtime/` 配下に EditMode テスト用アセンブリ定義を作成し、`Hidano.RuntimeDisplaySelector.Tests` として Runtime アセンブリ (`Hidano.RuntimeDisplaySelector`) と Unity Test Framework (`UnityEngine.TestRunner` / `UnityEditor.TestRunner`) を参照する構成にする
  - `includePlatforms` は Editor のみに制限し、`optionalUnityReferences` に `TestAssemblies` を追加する
  - `Tests/Runtime/Support/` および `Tests/Runtime/Platform/Windows/` の空ディレクトリを用意し、後続タスクのテスト配置先とする
  - Unity Editor で Test Runner ウィンドウを開いたときに `Hidano.RuntimeDisplaySelector.Tests` アセンブリが EditMode タブに現れ、0 件のテストがグリーンで走ることを観察可能な完了条件とする
  - _Requirements: 9.3, 9.4_
  - _Boundary: Tests Assembly_

- [ ] 1.2 Runtime 側のサブ名前空間ディレクトリを用意する
  - `Runtime/Platform/Windows/` および `Runtime/Platform/Windows/Interop/` のディレクトリを作成し、`package-foundation` 側の名前空間規約 (`Hidano.RuntimeDisplaySelector` ルート) を逸脱しない配置を確立する
  - 本タスクの完了時点ではコード本体は未配置で、`.asmdef` の既存設定 (Runtime) がそのまま両ディレクトリ配下をコンパイル対象に含めることを `Library/ScriptAssemblies/` の出力または Editor コンソールの無エラー状態で確認する
  - _Requirements: 1.2, 1.3, 6.4_
  - _Boundary: Runtime Assembly_

## 2. コア値オブジェクトとロギング基盤 (ピュア C#・Interop 非依存)

- [ ] 2.1 (P) `RateLimitedLogger` のレート制限挙動を TDD で実装する
  - Red: 同一 `functionName` + `lastError` キーで `LogErrorOnce` を 2 回呼んだとき、`UnityEngine.Debug.LogError` 相当の出力が 1 回のみであることを検証する EditMode テストを追加する (`UnityEngine.TestTools.LogAssert.Expect` で 1 件、2 回目は `LogAssert.NoUnexpectedReceived` で 0 件を担保)
  - Red: 異なるキー (`functionName` または `lastError` が違う) の場合は独立してログが出ることを検証するテストを追加する
  - Red: `LogWarningOnce(key, message)` が同一キーで 1 回のみ `Debug.LogWarning` を発火することを検証するテストを追加する
  - Green: `HashSet<string>` によるキー管理と `UnityEngine.Debug.LogError` / `LogWarning` 呼び出しを実装し、パッケージ識別子 `[RuntimeDisplaySelector]` + 関数名 + `GetLastError=` の書式でメッセージを組み立てる
  - Refactor: キー生成ロジックとメッセージフォーマッタを private メソッドに抽出し、可読性を高める
  - 観察可能な完了条件: 上記テスト 3 件がグリーンで通り、Test Runner に `[RuntimeDisplaySelector]` を含む期待ログが 1 回ずつ出力される
  - _Requirements: 7.1, 7.4, 7.5, 7.7_
  - _Boundary: Platform/Windows/Logging_

- [ ] 2.2 (P) `PlatformGate` の Windows 判定と 1 回警告を TDD で実装する
  - Red: `IsWindows()` が `Application.platform == RuntimePlatform.WindowsEditor` の Editor 環境で `true` を返すことを EditMode テストで検証する (Windows Editor 前提)
  - Red: `NotifyIfNonWindowsOnce(logger)` を非 Windows 相当の経路 (テストダブルまたはプラットフォーム判定差し替え) で 2 回呼んでも警告ログが 1 回だけ発火することを検証する
  - Green: `Application.platform` を参照する判定と、プロセス内共有の `static volatile bool _warned` フラグで 1 回限り `RateLimitedLogger.LogWarningOnce("NonWindowsPlatform", ...)` を呼ぶ実装を追加する
  - Refactor: `RuntimePlatform` 判定のヘルパーを private static メソッドに抽出し、将来 `RuntimeInformation.IsOSPlatform` への差し替えを容易にする
  - 観察可能な完了条件: テスト 2 件がグリーンで通り、非 Windows 経路では "本パッケージは Windows 専用" を含む警告が 1 回のみ出力される
  - _Requirements: 1.8, 1.9, 6.5_
  - _Boundary: Platform/Windows/Gate_
  - _Depends: 2.1_

## 3. Win32 Interop 層の定義 (P/Invoke 境界)

- [ ] 3.1 (P) 構造体レイアウトを定義する (`RECT` / `POINT` / `MONITORINFOEXW` / `DISPLAY_DEVICEW` / `DEVMODEW`)
  - design.md `Struct Layouts` の厳密な定義に従って `[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]` 付きの internal struct を `Runtime/Platform/Windows/Interop/` に配置する
  - `MONITORINFOEXW.szDevice` は `ByValTStr` SizeConst=32、`DISPLAY_DEVICEW.DeviceString` は SizeConst=128、`DeviceName` / `DeviceID` / `DeviceKey` も SDK 定数に準拠させる
  - `DEVMODEW` の `dmSize` / `dmPelsWidth` / `dmPelsHeight` フィールドを正しいオフセットで配置し、`dmDeviceName` を SizeConst=32、`dmFormName` を SizeConst=32 とする
  - `Marshal.SizeOf<MonitorInfoExW>()` が 104 (32bit) / 108 前後 (Unicode 2 バイト × 32 + 40) の期待値域であることを EditMode テストで検証し、レイアウト破損を検出する
  - 観察可能な完了条件: 5 つの構造体がコンパイル成功し、`Marshal.SizeOf<T>()` 検証テストが Windows Editor でグリーンとなる
  - _Requirements: 1.5, 3.7, 4.3_
  - _Boundary: Platform/Windows/Interop_

- [ ] 3.2 P/Invoke 宣言を `User32` 集約クラスに集める
  - `EnumDisplayMonitors` / `GetMonitorInfoW` / `EnumDisplayDevicesW` / `EnumDisplaySettingsW` / `MonitorFromPoint` を `internal static extern` で宣言し、`DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)` 共通属性を付与する
  - `MonitorEnumProc` デリゲートを `internal delegate bool` で定義し、`[return: MarshalAs(UnmanagedType.Bool)]` をコールバックシグネチャに一貫適用する
  - `ENUM_CURRENT_SETTINGS = -1`、`MONITORINFOF_PRIMARY = 0x1`、`MONITOR_DEFAULTTOPRIMARY = 0x1` 等の定数を公開する
  - Red: `EnumDisplayMonitors` を `IntPtr.Zero` で呼び出してコールバックが少なくとも 1 回発火し最終戻り値が TRUE となることを Windows Editor 上の EditMode テストで検証する (実機依存、`#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN` ではなく Runtime 判定で分岐)
  - Green: 宣言を追加してテストを通す
  - Refactor: `DllImport` 属性の重複を `const` の共通文字列化などで整理する (実害がない場合は形のみ整える)
  - 観察可能な完了条件: Windows Editor 実行時に `EnumDisplayMonitors` コールバックが現在の接続ディスプレイ数だけ呼ばれ、テストが配列長 >= 1 でグリーンとなる
  - _Requirements: 1.5, 3.7, 4.3, 6.1, 6.2_
  - _Boundary: Platform/Windows/Interop_
  - _Depends: 3.1_

## 4. コア列挙ロジック (`DisplayEnumerator`) の構築

- [ ] 4.1 モニタハンドル収集ステップを TDD で実装する
  - Red: `DisplayEnumerator.Enumerate(logger)` を Windows Editor 上で呼び出したとき、戻り値が非 null でかつ要素数が少なくとも 1 以上であることを検証する EditMode テストを追加する (Req 1.4 / 5.1 の観察)
  - Red: `EnumDisplayMonitors` 失敗時 (モック Interop または失敗を誘発するシナリオ) に空リストが返り、`RateLimitedLogger` に `EnumDisplayMonitorsW` のエラーログが 1 回出ることを検証するテストを追加する
  - Green: コールバック内で `HMONITOR` をローカル `List<IntPtr>` に収集し、戻り値が FALSE の場合は `Marshal.GetLastWin32Error()` を取得してログ出力後に空リストを返す実装を追加する
  - Refactor: コールバックデリゲートを列挙呼び出しスコープ内ローカル変数に保持して GC を回避する注意コメントを残す
  - 観察可能な完了条件: Windows Editor 上で実機モニタ数に一致する HMONITOR が収集され、失敗誘発テストでは空リスト + 1 回のエラーログが観測される
  - _Requirements: 1.5, 2.2, 5.1, 7.2_
  - _Boundary: Platform/Windows/Logic_
  - _Depends: 2.1, 3.2_

- [ ] 4.2 論理ディスプレイ番号の付与規則を TDD で実装する
  - Red: モック Interop で HMONITOR 3 件を返させた場合、`DisplayInfo.LogicalIndex` が 0, 1, 2 の連続整数で昇順に並ぶことを検証する EditMode テストを追加する (Req 2.1 / 2.4)
  - Red: モニタ列挙順を変えて再列挙したとき、`LogicalIndex` が新しい順序に従って 0 始まりで再計算されることを検証するテストを追加する (Req 2.5)
  - Green: `hMonitors` リストに対する `for` ループで 0 始まりインデックスを付与し、`DisplayInfo` コンストラクタに渡す実装を追加する
  - Refactor: インデックス付与の責務を `DisplayEnumerator` 内の private メソッドに分離し、後続のフィールド populate 処理と疎結合化する
  - 観察可能な完了条件: モック注入テストで `LogicalIndex` が `{0,1,2}` の配列となり、並び替えシナリオでも 0 起点の連番が維持される
  - _Requirements: 2.1, 2.2, 2.3, 2.4, 2.5_
  - _Boundary: Platform/Windows/Logic_
  - _Depends: 4.1_

- [ ] 4.3 `MONITORINFOEXW` 取得と失敗時 fallback を TDD で実装する
  - Red: `GetMonitorInfoW` 成功時に `szDevice` (例: `\\.\DISPLAY1`) が取得され、後続の Name/解像度解決に引き継がれることを検証するテストを追加する
  - Red: `GetMonitorInfoW` 失敗時 (モック) に当該ディスプレイが `Width=0, Height=0, Name="Display {index}"` の既定値で `DisplayInfo` 化され列挙が継続し、`GetMonitorInfoW` のエラーログが 1 回出ることを検証するテストを追加する (Req 7.3)
  - Green: 構造体の `cbSize = Marshal.SizeOf<MonitorInfoExW>()` 初期化、`GetMonitorInfoW(hMonitor, ref mi)` 呼び出し、失敗時の fallback 構築を実装する
  - Refactor: fallback 構築を `BuildFallbackDisplayInfo(int index)` 等の private メソッドに抽出する
  - 観察可能な完了条件: 成功/失敗両経路でテストがグリーンとなり、失敗経路では既定値つき `DisplayInfo` が要素として残りつつ列挙全体は他のディスプレイを含めて継続する
  - _Requirements: 1.5, 4.3, 4.7, 7.1, 7.3, 7.4_
  - _Boundary: Platform/Windows/Logic_
  - _Depends: 4.2_

- [ ] 4.4 Friendly Name → Device Name → 代替文字列フォールバックを TDD で実装する
  - Red: `EnumDisplayDevicesW` が成功し `DeviceString` が非空の場合、`DisplayInfo.Name` がその Friendly Name に設定されることを検証するテストを追加する (Req 3.3)
  - Red: `EnumDisplayDevicesW` 失敗または `DeviceString` 空の場合は `szDevice` が設定されることを検証するテストを追加する (Req 3.4)
  - Red: `szDevice` も空の場合、`"Display {index}"` 形式の代替文字列 (論理番号を含む識別可能な値) が設定され、`Name` が決して空文字 / null にならないことを検証するテストを追加する (Req 3.5 / 3.6)
  - Red: 非 ASCII (日本語) `DeviceString` が文字化けせず保持されることを、モック経路で UTF-16 文字列を注入するテストで検証する (Req 3.7)
  - Green: `EnumDisplayDevicesW(szDevice, 0, ref dd, 0)` を呼び出し、上記フォールバック順序を実装する
  - Refactor: フォールバック分岐を `ResolveDisplayName(szDevice, index, logger)` に抽出し、単体テストしやすい純関数として切り出す
  - 観察可能な完了条件: 4 シナリオのテストがグリーン。実機 Windows で 1 つのディスプレイの Name が OS 表記どおり (例: `Generic PnP Monitor` や日本語モデル名) で取得される
  - _Requirements: 3.1, 3.2, 3.3, 3.4, 3.5, 3.6, 3.7_
  - _Boundary: Platform/Windows/Logic_
  - _Depends: 4.3_

- [ ] 4.5 解像度取得 (`DEVMODEW` 一次 / `rcMonitor` 補助) を TDD で実装する
  - Red: `EnumDisplaySettingsW(szDevice, ENUM_CURRENT_SETTINGS, ref dm)` 成功時に `dm.dmPelsWidth` / `dm.dmPelsHeight` が `Width` / `Height` に反映されることを検証するテストを追加する (Req 4.1 / 4.2 / 4.3 / 4.4)
  - Red: `EnumDisplaySettingsW` 失敗時に `rcMonitor.Right - Left` / `Bottom - Top` が採用されることを検証するテストを追加する (Req 4.3 補助)
  - Red: 両方失敗時に `Width = Height = 0` となり、`EnumDisplaySettingsW` のエラーログが 1 回出ることを検証するテストを追加する (Req 4.7)
  - Red: 返される `Width` / `Height` が常に非負整数であることを不変条件として検証するプロパティベース/代表値テストを追加する (Req 4.8)
  - Green: `DEVMODEW` の `dmSize = Marshal.SizeOf<DevModeW>()` 初期化、`EnumDisplaySettingsW` 呼び出し、補助経路と既定値経路の実装を追加する
  - Refactor: 解像度解決を `ResolveResolution(szDevice, mi, logger)` に抽出して純関数化する
  - 観察可能な完了条件: 3 経路 (一次/補助/既定) のテストがグリーン。Windows Editor 実機で DEVMODEW 経由の実モード解像度 (例: 3840x2160) が返る
  - _Requirements: 4.1, 4.2, 4.3, 4.4, 4.7, 4.8_
  - _Boundary: Platform/Windows/Logic_
  - _Depends: 4.4_

- [ ] 4.6 列挙結果の読み取り専用化と呼び出し毎の再実行を TDD で保証する
  - Red: 戻り値が `IReadOnlyList<DisplayInfo>` であり、呼び出し側が `IList<T>` へのキャストで書き換えを試みても `InvalidCastException` または `NotSupportedException` となることを検証するテストを追加する (Req 1.4)
  - Red: `Enumerate()` を 2 回連続呼び出したとき、内部に結果をキャッシュせず毎回 `EnumDisplayMonitors` が呼ばれる (モック Interop の呼び出し回数で検証) ことを確認するテストを追加する (Req 5.1 / 5.2)
  - Red: 2 回目の呼び出し前にモック Interop のディスプレイ構成を変更したとき、2 回目の結果が新しい構成を反映することを検証するテストを追加する (Req 5.3 / 5.4 のモック検証。実機ホットプラグはマニュアル検証)
  - Green: `List<DisplayInfo>` を構築後に `AsReadOnly()` または `IReadOnlyList<T>` として返す実装にし、`DisplayEnumerator` を stateless に保つ
  - Refactor: `Enumerate` シグネチャの XML doc に「呼び出し毎に Win32 API を再実行する」「キャッシュしない」旨を追記する
  - 観察可能な完了条件: 3 件のテストがグリーン。キャッシュ無効化と読み取り専用契約が EditMode で自動検証される
  - _Requirements: 1.4, 5.1, 5.2, 5.3, 5.4_
  - _Boundary: Platform/Windows/Logic_
  - _Depends: 4.5_

## 5. Provider 公開層 (`Win32DisplayInfoProvider`) の実装

- [ ] 5.1 `Win32DisplayInfoProvider` の公開シグネチャと非 Windows フォールバックを TDD で実装する
  - Red: `new Win32DisplayInfoProvider()` が引数なしで成功し、MonoBehaviour / ScriptableObject を継承していないことをリフレクションで検証するテストを追加する (Req 1.7 / 8.1 / 8.3)
  - Red: 非 Windows 経路 (PlatformGate モック差し替えまたは事前フラグ) で `GetDisplays()` が空の `IReadOnlyList<DisplayInfo>` を返し例外を投げず、初回のみ警告ログが出ることを検証するテストを追加する (Req 1.8 / 1.9 / 6.5)
  - Red: Windows 経路で `GetDisplays()` が `DisplayEnumerator.Enumerate` の結果をそのまま返し、内部キャッシュを持たないことを検証するテストを追加する (Req 5.2)
  - Green: `PlatformGate` → 非 Windows なら `NotifyIfNonWindowsOnce` + 空リスト、Windows なら `DisplayEnumerator.Enumerate(logger)` に委譲する実装を追加する。コンストラクタで `PlatformGate` / `RateLimitedLogger` をインスタンス化する (`new` 直接生成でよい)
  - Refactor: 非 Windows ゲートのための DI 可能な `PlatformGate` / `RateLimitedLogger` を内部プロパティとして保持する (テスト容易性確保)
  - 観察可能な完了条件: 3 シナリオのテストがグリーン。Windows Editor で `GetDisplays()` が非空、非 Windows 経路で空リスト + 1 回警告が出る
  - _Requirements: 1.1, 1.4, 1.6, 1.7, 1.8, 1.9, 5.2, 6.1, 6.2, 6.3, 6.4, 6.5, 7.2, 7.6, 8.1, 8.2, 8.3, 8.5, 10.1, 10.2_
  - _Boundary: Platform/Windows/Provider_
  - _Depends: 2.2, 4.6_

- [ ] 5.2 公開シグネチャからの例外伝播禁止を TDD で保証する
  - Red: Win32 API 全段階が失敗する状況 (モック Interop で常に FALSE) で `GetDisplays()` が例外を投げず空リストを返し、`EnumDisplayMonitorsW` のエラーログが 1 回だけ出力されることを検証するテストを追加する (Req 7.2 / 7.6 / 7.7)
  - Red: `GetDisplays()` 呼び出し内で想定外の例外 (テスト用の `InvalidOperationException` 注入) が発生した場合でも呼び出し元に伝播させず、`Debug.LogError` で記録して空リストを返すことを検証するテストを追加する (Req 7.6 の防衛的契約)
  - Green: `GetDisplays()` の外枠に `try/catch (Exception ex)` を配置し、キャッチ時に `LogError` + 空リスト返却する実装を追加する (プログラミングエラーの `ArgumentNullException` は本 API 引数なしのため非該当)
  - Refactor: try/catch のログメッセージに呼び出し箇所識別子を含めて、障害時の原因調査を容易にする
  - 観察可能な完了条件: 2 件のテストがグリーン。例外が利用者に伝播することは一切ない
  - _Requirements: 7.1, 7.2, 7.6, 7.7_
  - _Boundary: Platform/Windows/Provider_
  - _Depends: 5.1_

- [ ] 5.3 XML ドキュメントコメントで契約を明記する
  - `Win32DisplayInfoProvider` クラスおよび `GetDisplays()` メソッドに、(a) 呼び出し毎に Win32 API を実行しキャッシュしないこと、(b) 高頻度呼び出し非推奨 (親要求 6.2 の 10ms 目安)、(c) per-monitor DPI aware 環境前提、(d) DPI awareness を変更しないこと、(e) DPI aware でない場合に仮想化値が返る可能性、(f) Unity メインスレッド専用、(g) Name フォールバック順序、(h) 論理番号が構成変化時に変化しうる、(i) CCD / EDID 非採用、の 9 項目を XML doc で明記する
  - `IDisposable` は本実装では HMONITOR を呼び出しスコープ内でしか扱わないため実装しない旨をクラスコメントに記載する (Req 8.4 の条件付き不適用)
  - 観察可能な完了条件: クラス / メソッドをエディタで展開したとき、ホバーツールチップに上記 9 項目が表示される。`docfx` または `dotnet build /p:GenerateDocumentationFile=true` 相当で XML 出力に反映される (本リポジトリでビルドドキュメント出力を行わない場合は目視確認で代替)
  - _Requirements: 2.6, 3.8, 4.5, 4.6, 5.5, 5.6, 8.4, 8.6_
  - _Boundary: Platform/Windows/Provider_
  - _Depends: 5.1_

## 6. テスト支援実装 (`InMemoryDisplayInfoProvider`)

- [ ] 6.1 `InMemoryDisplayInfoProvider` を Tests アセンブリに配置して TDD で実装する
  - Red: コンストラクタで `IEnumerable<DisplayInfo>` (例: 3 件の `DisplayInfo`) を注入し、`GetDisplays()` がそれを順序維持で返すことを検証するテストを追加する (Req 9.1 / 9.2)
  - Red: 注入後に `GetDisplays()` を複数回呼び出しても同一の読み取り専用コレクションが返り、呼び出し側からの書き換えが不可能であることを検証するテストを追加する (Req 9.5)
  - Red: Win32 API に一切依存せず、非 Windows 環境でも正常に動作することを (`Application.platform` を参照しない経路として) 検証するテストを追加する (Req 9.1 / 9.5)
  - Green: コンストラクタで `IReadOnlyList<DisplayInfo>` に `ToList()` → `AsReadOnly()` で固定化し、`GetDisplays()` が同じ参照を返す実装を追加する
  - Refactor: コンストラクタ引数の XML doc に「`LogicalIndex` が 0 始まり連番であること、`Name` が非空であることは呼び出し側テストの責務」と明記する
  - 観察可能な完了条件: 3 件のテストがグリーン。Tests アセンブリ配置で Runtime 公開 API サーフェスには出現しないことを `Hidano.RuntimeDisplaySelector` アセンブリの型一覧から確認できる
  - _Requirements: 9.1, 9.2, 9.3, 9.4, 9.5_
  - _Boundary: Tests/Runtime/Support_
  - _Depends: 1.1_

## 7. 統合検証 (EditMode / Windows 実機 / マニュアル)

- [ ] 7.1 Windows Editor での統合 EditMode テストを追加する
  - Windows Editor 上で `Win32DisplayInfoProvider.GetDisplays()` が非空のリストを返し、全要素の `LogicalIndex` が 0 始まり連番、`Name` が非空、`Width` / `Height` が 0 以上であることを一括検証する統合テストを追加する (Req 1.1 / 2.1 / 2.4 / 3.6 / 4.8 / 6.1 / 6.3)
  - `GetDisplays()` を 2 回連続で呼び出したとき、各呼び出しが独立した Win32 API 実行となり結果の要素数が整合することを検証する (Req 5.1 / 5.2)
  - 非 ASCII 文字を含む `Name` が文字化けせず `string` 長と UTF-16 表現で期待通りに取得できることを、実機環境次第で条件付きに検証する (skippable、Req 3.7)
  - 観察可能な完了条件: Windows Editor Test Runner でこれらの統合テストがグリーン。実行時間が 10 ms 未満の目安に収まる (計測ログを test output に残す、親要求 6.2)
  - _Requirements: 1.1, 1.4, 2.1, 2.4, 3.6, 3.7, 4.8, 5.1, 5.2, 6.1, 6.3_
  - _Boundary: Tests/Runtime/Platform/Windows_
  - _Depends: 5.1, 5.2_

- [ ] 7.2* マニュアル検証シナリオを README / テストドキュメントに記録する (任意)
  - HDMI ホットプラグ: 実行中の Unity Editor で物理的にディスプレイを抜き差しし、再度 `GetDisplays()` を呼び出した結果に構成変化が反映されることを手動確認する (Req 5.3)
  - 解像度変更: Windows 設定でプライマリディスプレイの解像度を変更し、再度 `GetDisplays()` で新解像度が返ることを手動確認する (Req 5.4)
  - DPI スケーリング: FHD パネル + 4K DSR / カスタムスケーリング適用時に `Width=3840, Height=2160` が返ることを手動確認する (Req 4.4 / R-A)
  - 同名モニタ構成: 同一モデル 2 台接続時に `LogicalIndex` で区別可能であることを手動確認する (Req 3.5 / R-B)
  - `Tests/Runtime/Platform/Windows/ManualScenarios.md` または同等のメモに結果を記録する
  - 観察可能な完了条件: マニュアル検証レポート (日付 + 結果) がリポジトリに 1 ファイル追加される
  - _Requirements: 4.4, 5.3, 5.4_
  - _Boundary: Manual Verification_
  - _Depends: 7.1_

- [ ] 7.3 親要求定義書トレーサビリティを最終確認する
  - `Docs/runtime-display-selector-requirements.md` の FR-01 (ディスプレイ一覧取得) と FR-16 (Editor/Standalone 同一挙動) に対し、本 spec 成果物 (Win32DisplayInfoProvider + InMemoryDisplayInfoProvider + 関連テスト) が全カバーしていることを design.md の References 表で最終確認する
  - 矛盾発見時は親要求定義書を正として本 spec 側を更新する方針 (Req 11.3) に従い、必要なら requirements.md / design.md の改訂ブランチを分岐させる
  - 観察可能な完了条件: design.md の `Requirements Traceability` テーブルに未カバーの Requirement ID が残っていないことをレビュー記録として spec.json または PR 説明にメモする
  - _Requirements: 10.1, 10.2, 10.3, 10.4, 10.5, 10.6, 11.1, 11.2, 11.3, 11.4_
  - _Boundary: Documentation / Traceability_
  - _Depends: 5.3, 6.1, 7.1_

## 要件カバレッジサマリ

| Requirement | 主な担当タスク |
|---|---|
| 1.1 Windows 向け具象クラスが `IDisplayInfoProvider` を実装 | 5.1 |
| 1.2 `Hidano.RuntimeDisplaySelector` 名前空間配下 | 1.2 |
| 1.3 Runtime アセンブリ配置、Editor 依存なし | 1.2 |
| 1.4 `IReadOnlyList<DisplayInfo>` 返却、書き換え不可 | 4.6, 5.1, 7.1 |
| 1.5 Win32 API 経由で取得 | 3.2, 4.1, 4.3 |
| 1.6 `Display.displays` 非依存 | 5.1 |
| 1.7 MonoBehaviour 非継承 | 5.1 |
| 1.8 非 Windows で空列挙 + 1 回警告 | 2.2, 5.1 |
| 1.9 非 Windows で例外を投げない | 2.2, 5.1 |
| 2.1-2.5 論理番号の付与規則 | 4.2 |
| 2.6 論理番号変動の XML doc | 5.3 |
| 3.1-3.6 Name フォールバック | 4.4 |
| 3.7 Unicode 非 ASCII 保持 | 3.1, 3.2, 4.4, 7.1 |
| 3.8 フォールバック順序 XML doc | 5.3 |
| 4.1-4.4, 4.7, 4.8 解像度取得 | 4.5 |
| 4.5, 4.6 DPI awareness 前提 XML doc | 5.3 |
| 5.1-5.4 呼び出し毎の最新取得 | 4.6, 5.1, 7.1, 7.2 |
| 5.5, 5.6 XML doc 契約 | 5.3 |
| 6.1-6.5 Editor / Standalone 等価性 | 1.2, 5.1, 7.1 |
| 7.1-7.7 エラーハンドリング | 2.1, 4.3, 4.5, 5.2 |
| 8.1-8.3, 8.5 ピュア C# | 5.1 |
| 8.4 IDisposable 条件付不要 | 5.3 |
| 8.6 スレッド安全性 XML doc | 5.3 |
| 9.1-9.5 `InMemoryDisplayInfoProvider` | 6.1 |
| 10.1-10.6 抽象契約準拠 | 5.1, 7.3 |
| 11.1-11.4 親要求トレーサビリティ | 7.3 |

すべての要件 ID が少なくとも 1 つのタスクにマップされていることを確認済み。
