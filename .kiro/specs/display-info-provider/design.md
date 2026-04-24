# Design Document

## Overview

**Purpose**: 本設計は `package-foundation` spec が定義する `IDisplayInfoProvider` 抽象および `DisplayInfo` 値型に対する Windows 向け具象実装 (`Win32DisplayInfoProvider`) とテスト支援用インメモリ実装 (`InMemoryDisplayInfoProvider`) の内部構造、P/Invoke 境界、契約、エラー伝播方針を決定する。親要求定義書 FR-01 (ディスプレイ一覧取得) および FR-16 (Editor / Standalone 同一挙動) を一次要件として満たし、Unity 標準 `Display.displays` で取得できないディスプレイ識別名を Win32 API 経由で Editor / Standalone 双方で取得可能にする。

**Users**: 本パッケージを `Hidano.RuntimeDisplaySelector` 名前空間経由で利用する Unity アプリ開発者 / テスト作成者 / 後続 spec (`display-assignment`, `entry-point-facade`) の実装者。直接の呼び出し経路は `IDisplayInfoProvider.GetDisplays()` のみを想定する。

**Impact**: `package-foundation` spec が定義した読み取り専用列挙契約に対して、Win32 API 呼び出しの具象を `Runtime/Platform/Windows/` に追加する。既存の抽象契約は変更しない。Unity プロセスの DPI awareness 設定は一切変更しない (呼び出さない)。

### Goals

- `IDisplayInfoProvider` を Windows プラットフォームで破綻なく実装し、Editor / Standalone で同一挙動を保証する。
- 論理ディスプレイ番号 (0 始まり) を OS の列挙順に従って安定付与する。
- 日本語環境を含む非 ASCII Friendly Name を文字化けなく取得する (Unicode エントリポイント採用)。
- DPI 仮想化を受けない「OS が現在ディスプレイに設定している実モード解像度」を `Width/Height` として返す (per-monitor DPI aware 前提)。
- Win32 API 失敗時に例外を伝播させず、既定値フォールバックとレート制限付きログ出力でアプリ継続性を保つ。
- 非 Windows 環境で空列挙と 1 回限りの警告ログを返し、クロスプラットフォーム Editor での誤起動を安全化する。

### Non-Goals

- 物理ディスプレイの制御 (全画面化、解像度変更、DPI awareness の変更)。
- ディスプレイ構成変化イベントの通知 API (`WM_DISPLAYCHANGE` 購読は Out of scope、ポーリング前提)。
- macOS / Linux / Android / iOS 向けディスプレイ列挙。
- `Display.displays` 経由の列挙 (親要求定義書 7 節制約)。
- CCD API (`DisplayConfigGetDeviceInfo`) / EDID 解析による高精度 Friendly Name 取得 (将来拡張)。
- `SetProcessDpiAwarenessContext` 呼び出し (Unity プロセスの DPI 設定には介入しない、D-4)。

## Boundary Commitments

### This Spec Owns

- `Win32DisplayInfoProvider` 具象クラス (Runtime アセンブリ、`Hidano.RuntimeDisplaySelector.Platform.Windows` サブ名前空間配下)。
- Win32 API (`EnumDisplayMonitorsW` / `GetMonitorInfoW` / `EnumDisplayDevicesW` / `EnumDisplaySettingsW` / `MonitorFromPoint`) の P/Invoke 宣言と呼び出しロジック。
- 論理ディスプレイ番号の付与規則 (OS 列挙順、0 始まり連番)。
- Friendly Name → Device Name → 代替文字列のフォールバック順序。
- 解像度取得 (`DEVMODEW.dmPelsWidth` / `dmPelsHeight` を一次、`MONITORINFO.rcMonitor` を補助)。
- Win32 API 呼び出し失敗時のエラーハンドリング (例外抑止、ログ出力、レート制限)。
- 非 Windows プラットフォームでの空列挙と 1 回限りの警告ログ。
- テスト支援 `InMemoryDisplayInfoProvider` (Tests アセンブリに配置、D-6)。

### Out of Boundary

- `IDisplayInfoProvider` インターフェース / `DisplayInfo` 値型の定義 (`package-foundation` spec Req 4 に帰属)。
- 物理ディスプレイの全画面化 / 解像度変更 (`display-assignment` / 後続 spec の責務外でもなく、本パッケージ全体スコープ外)。
- Spout センダーへの紐付け (`spout-sender-integration` spec)。
- 論理番号とアサイン永続化の整合性検証 (`display-assignment` / `assignment-persistence` spec)。
- DPI awareness の設定変更 (Unity プロセス側に委譲、D-4)。
- ディスプレイ変更通知 (WM_DISPLAYCHANGE / SessionSwitch / CCD API 監視)。

### Allowed Dependencies

- `package-foundation` spec が定義する `IDisplayInfoProvider` / `DisplayInfo` 型 (抽象のみ)。
- .NET Standard 2.1 (Unity 6.3 デフォルト) の `System.Runtime.InteropServices`、`System.Collections.Generic`、`System.Diagnostics`。
- `UnityEngine.Debug` (ログ出力専用)。
- `UnityEngine.Application.platform` または `RuntimeInformation.IsOSPlatform` によるプラットフォーム判定 (Standalone / Editor 双方で動作する API を優先選択)。

### Revalidation Triggers

- `IDisplayInfoProvider` 抽象シグネチャ変更 (`GetDisplays` の戻り型、メソッド名、引数) → 後続 spec 全体が再検証対象。
- `DisplayInfo` フィールド構成変更 (`LogicalIndex` / `Name` / `Width` / `Height` の追加削除、型変更) → 本 spec の populate ロジックと `InMemoryDisplayInfoProvider` が再検証対象。
- 論理ディスプレイ番号の付与規則の再定義 (0 始まり連番 → UUID 等への変更) → `display-assignment`, `assignment-persistence` が再検証対象。
- DPI 取り扱いの方針変更 (DPI 仮想化値を返す選択への転換 / `SetProcessDpiAwarenessContext` 呼び出しの採用) → 受信側アプリの解像度整合が破壊的変更となるため全後続 spec 再検証。
- プラットフォーム範囲の拡張 (macOS / Linux 対応開始) → 抽象の Win32 専属前提が崩れるため `package-foundation` から見直し。

## Architecture

### Existing Architecture Analysis

`package-foundation` spec が確立する以下の構造を前提とする:

- アセンブリ分離: `Runtime/Hidano.RuntimeDisplaySelector.asmdef` (Standalone Windows 対象) と `Editor/Hidano.RuntimeDisplaySelector.Editor.asmdef` (Editor 専用)。本 spec の成果物は Runtime アセンブリ配下のみに配置。
- 名前空間規約: `Hidano.RuntimeDisplaySelector` をルートとし、実装詳細は `Hidano.RuntimeDisplaySelector.Platform.Windows` および `Hidano.RuntimeDisplaySelector.Platform.Windows.Interop` サブ名前空間に配置する。
- コア抽象: `IDisplayInfoProvider` は `GetDisplays(): IReadOnlyList<DisplayInfo>` を公開し、呼び出し毎に最新の構成を返す契約を XML doc で明示する (package-foundation Req 4)。`DisplayInfo` は `LogicalIndex: int` / `Name: string` / `Width: int` / `Height: int` を持つ不変値型。
- ピュア C# 原則: MonoBehaviour 非継承、Unity ライフサイクル非依存 (package-foundation Req 10)。

本 spec の具象は抽象の契約を逸脱せず、Runtime / Editor 間の条件分岐 (`#if UNITY_EDITOR`) を用いず、同一経路で動作する。

### Architecture Pattern & Boundary Map

```mermaid
graph TB
    subgraph Consumer[Consumer Layer]
        Facade[Entry Point Facade]
        Assigner[Display Assigner]
        Tests[EditMode Tests]
    end

    subgraph Abstraction[Package Foundation Abstraction]
        IProvider[IDisplayInfoProvider]
        DisplayInfoType[DisplayInfo value type]
    end

    subgraph ThisSpec[Display Info Provider Spec]
        Win32Provider[Win32DisplayInfoProvider]
        InMemProvider[InMemoryDisplayInfoProvider]
        Enumerator[DisplayEnumerator]
        Logger[RateLimitedLogger]
        PlatformGate[PlatformGate]
        InteropLayer[Win32 Interop Layer]
    end

    subgraph Native[Win32 user32.dll]
        EnumDisplayMonitors[EnumDisplayMonitorsW]
        GetMonitorInfo[GetMonitorInfoW]
        EnumDisplayDevices[EnumDisplayDevicesW]
        EnumDisplaySettings[EnumDisplaySettingsW]
        MonitorFromPoint[MonitorFromPoint]
    end

    Facade --> IProvider
    Assigner --> IProvider
    Tests --> IProvider

    IProvider -.implemented by.-> Win32Provider
    IProvider -.implemented by.-> InMemProvider

    Win32Provider --> PlatformGate
    Win32Provider --> Enumerator
    Win32Provider --> Logger
    Enumerator --> InteropLayer
    InteropLayer --> EnumDisplayMonitors
    InteropLayer --> GetMonitorInfo
    InteropLayer --> EnumDisplayDevices
    InteropLayer --> EnumDisplaySettings
    InteropLayer --> MonitorFromPoint

    Win32Provider --> DisplayInfoType
    InMemProvider --> DisplayInfoType
```

**Architecture Integration**:

- 選択パターン: Adapter + Strategy + 薄い Facade。`Win32DisplayInfoProvider` は Win32 API に対する Adapter、抽象 `IDisplayInfoProvider` に対する実装戦略の一つ。`InMemoryDisplayInfoProvider` は同じ抽象に対する別戦略でテスト注入用。
- ドメイン境界: Interop 層 (P/Invoke 宣言 / 構造体定義) / Enumeration ロジック層 (列挙と fallback) / Provider 公開層 (`IDisplayInfoProvider` 実装) を 3 層で分離し、Interop 層は `internal` を基本とする。
- 既存パターンの維持: `package-foundation` Req 10 のピュア C# 原則、Req 2 のアセンブリ分離、Req 3 の名前空間規約をすべて維持。
- 新コンポーネント根拠: Interop 層の隔離は P/Invoke 宣言の単一ソース化とテスト不能性の明確化のため必要。`RateLimitedLogger` はログ爆発防止 (Req 7.7) のため必要。`PlatformGate` は非 Windows 挙動 (Req 1.8) の単一責任化のため必要。
- Steering 整合: Steering ディレクトリは空のため、親要求定義書 (`Docs/runtime-display-selector-requirements.md`) を一次参照として整合確認済み。

### Technology Stack

| Layer | Choice / Version | Role in Feature | Notes |
|-------|------------------|-----------------|-------|
| Runtime | .NET Standard 2.1 (Unity 6.3) | ピュア C# 実装の基盤、P/Invoke ホスト | Unity 6.3 デフォルトと整合 |
| Interop | `System.Runtime.InteropServices` | P/Invoke 宣言、構造体マーシャリング、`Marshal.GetLastWin32Error` | `CharSet.Unicode` 明示 |
| Platform API | Win32 user32.dll | ディスプレイ列挙と解像度取得 | Unicode エントリポイント (`*W`) |
| Platform API | Win32 user32.dll | プライマリ判定に `MonitorFromPoint` を併用 | MonitorInfo dwFlags で判定 |
| Logging | `UnityEngine.Debug` | エラー / 警告ログの出力 | レート制限は本 spec 内で実装 |
| Platform Gate | `Application.platform` (Unity Runtime 共通) | Windows 判定 | Editor / Standalone 双方で動作 |
| Test Support | 標準 C# (List / Array) | `InMemoryDisplayInfoProvider` | Tests アセンブリ配置 (D-6) |

## File Structure Plan

### Directory Structure

```
RuntimeDisplaySelector/Packages/com.hidano.runtime-display-selector/
├── Runtime/
│   └── Platform/
│       └── Windows/
│           ├── Win32DisplayInfoProvider.cs        # IDisplayInfoProvider 実装 (公開)
│           ├── DisplayEnumerator.cs               # 列挙・fallback ロジック (internal)
│           ├── RateLimitedLogger.cs               # ログ重複抑制 (internal)
│           ├── PlatformGate.cs                    # Windows 判定 + 1 回警告 (internal)
│           └── Interop/
│               ├── User32.cs                      # P/Invoke 宣言 (internal static)
│               ├── DisplayDeviceW.cs              # DISPLAY_DEVICEW 構造体 (internal)
│               ├── MonitorInfoExW.cs              # MONITORINFOEXW 構造体 (internal)
│               ├── DevModeW.cs                    # DEVMODEW 構造体 (internal)
│               ├── RectStruct.cs                  # RECT 構造体 (internal)
│               └── PointStruct.cs                 # POINT 構造体 (internal)
└── Tests/
    └── Runtime/
        └── Support/
            └── InMemoryDisplayInfoProvider.cs     # テスト支援実装 (Req 9)
```

### Modified Files

本 spec 単独では `package-foundation` の既存ファイルは変更しない。`package-foundation` 完了時点で作成される以下の抽象のみ参照:

- `Runtime/Abstractions/IDisplayInfoProvider.cs` (package-foundation 所有、本 spec は参照のみ)
- `Runtime/Abstractions/DisplayInfo.cs` (package-foundation 所有、本 spec は参照のみ)

> 各ファイルは単一責務。`Win32DisplayInfoProvider` は公開 API 表面 (`IDisplayInfoProvider` 実装) に限定し、列挙ロジックは `DisplayEnumerator` に委譲する。Interop サブ名前空間配下は `internal` を原則とし、P/Invoke 宣言が Runtime アセンブリの公開型サーフェスに漏出しない構造を保つ。

## System Flows

### Display Enumeration Sequence

```mermaid
sequenceDiagram
    participant Caller as Caller
    participant Provider as Win32DisplayInfoProvider
    participant Gate as PlatformGate
    participant Enum as DisplayEnumerator
    participant User32 as user32.dll
    participant Logger as RateLimitedLogger

    Caller->>Provider: GetDisplays()
    Provider->>Gate: IsWindows()
    alt Platform is not Windows
        Gate-->>Provider: false
        Gate->>Logger: WarnOnce(NonWindowsMessage)
        Provider-->>Caller: empty IReadOnlyList
    else Platform is Windows
        Gate-->>Provider: true
        Provider->>Enum: Enumerate()
        Enum->>User32: EnumDisplayMonitorsW(callback)
        User32-->>Enum: per-monitor callback invocations
        loop for each HMONITOR
            Enum->>User32: GetMonitorInfoW(hMonitor, &MONITORINFOEXW)
            alt Failure
                User32-->>Enum: FALSE
                Enum->>Logger: LogErrorOnce(GetMonitorInfoW, GetLastError)
                Note over Enum: skip this monitor, continue
            else Success
                Enum->>User32: EnumDisplayDevicesW(szDevice, 0, ...)
                Enum->>User32: EnumDisplaySettingsW(szDevice, ENUM_CURRENT_SETTINGS, &DEVMODEW)
                Enum-->>Enum: build DisplayInfo with fallback
            end
        end
        Enum-->>Provider: List<DisplayInfo>
        Provider-->>Caller: IReadOnlyList<DisplayInfo>
    end
```

**Key Decisions**:

- 列挙は呼び出し毎に Win32 API を再実行する (キャッシュしない、Req 5.1 / 5.2)。
- 個別ディスプレイの取得失敗は列挙全体を失敗させず、該当ディスプレイに既定値を適用して継続する (Req 7.3)。
- プラットフォームゲートと警告ログは `GetDisplays()` の入口で一度だけ判定する。非 Windows 環境では `WM_*` / P/Invoke を一切呼ばない。

### Name Fallback Decision Flow

```mermaid
flowchart TD
    Start[Resolve DisplayInfo.Name] --> A{EnumDisplayDevicesW success and DeviceString non-empty?}
    A -->|Yes| B[Use DeviceString as Friendly Name]
    A -->|No| C{szDevice non-empty?}
    C -->|Yes| D[Use szDevice as Device Name]
    C -->|No| E[Use placeholder Display index]
    B --> End[Assign to DisplayInfo.Name]
    D --> End
    E --> End
```

**Key Decisions**:

- フォールバック順序は Req 3.2 に準拠: Friendly Name → Device Name → 代替文字列。
- 空文字 / null を Name に設定しない (Req 3.6)。代替文字列は論理番号を含めて識別性を確保する (例: `Display 0`)。

## Requirements Traceability

| Requirement | Summary | Components | Interfaces | Flows |
|-------------|---------|------------|------------|-------|
| 1.1 | Win32 向け具象クラスが IDisplayInfoProvider を実装 | Win32DisplayInfoProvider | IDisplayInfoProvider | Display Enumeration |
| 1.2 | Hidano.RuntimeDisplaySelector 配下の名前空間 | Win32DisplayInfoProvider | - | - |
| 1.3 | Runtime アセンブリ配置、Editor 依存なし | Win32DisplayInfoProvider, Interop | - | - |
| 1.4 | IReadOnlyList 返却、内部書き換え不可 | Win32DisplayInfoProvider, DisplayEnumerator | IDisplayInfoProvider.GetDisplays | Display Enumeration |
| 1.5 | Win32 API 経由の取得 | DisplayEnumerator, User32 | User32 P/Invoke | Display Enumeration |
| 1.6 | Display.displays 非依存 | Win32DisplayInfoProvider | - | - |
| 1.7 | MonoBehaviour 非継承 | Win32DisplayInfoProvider | - | - |
| 1.8 | 非 Windows で空列挙 + 1 回警告 | PlatformGate, RateLimitedLogger | - | Display Enumeration |
| 1.9 | 非 Windows で例外を投げない | PlatformGate, Win32DisplayInfoProvider | - | Display Enumeration |
| 2.1 | 論理番号を 0 始まり昇順付与 | DisplayEnumerator | - | Display Enumeration |
| 2.2 | OS 列挙順に従う | DisplayEnumerator | EnumDisplayMonitorsW callback | Display Enumeration |
| 2.3 | 同一構成で同一番号を返す | DisplayEnumerator | - | - |
| 2.4 | 欠番なし連続整数 | DisplayEnumerator | - | - |
| 2.5 | 構成変化後に再計算 | DisplayEnumerator | - | Display Enumeration |
| 2.6 | 論理番号変動を XML doc で明示 | Win32DisplayInfoProvider (XML doc) | - | - |
| 3.1 | Name フィールドを設定 | DisplayEnumerator | - | Name Fallback |
| 3.2 | Friendly → Device → 代替 のフォールバック | DisplayEnumerator | - | Name Fallback |
| 3.3 | Friendly Name 取得時は優先設定 | DisplayEnumerator | EnumDisplayDevicesW | Name Fallback |
| 3.4 | Friendly 取得不可なら Device Name | DisplayEnumerator | - | Name Fallback |
| 3.5 | 双方取得不可なら代替文字列 | DisplayEnumerator | - | Name Fallback |
| 3.6 | Name を空文字/null にしない | DisplayEnumerator | - | Name Fallback |
| 3.7 | 非 ASCII を文字化けなく保持 | Interop (CharSet.Unicode) | User32 P/Invoke | - |
| 3.8 | フォールバック順序を XML doc に明記 | Win32DisplayInfoProvider (XML doc) | - | - |
| 4.1 | Width を現在解像度で設定 | DisplayEnumerator | EnumDisplaySettingsW | Display Enumeration |
| 4.2 | Height を現在解像度で設定 | DisplayEnumerator | EnumDisplaySettingsW | Display Enumeration |
| 4.3 | EnumDisplaySettings 優先、MONITORINFO 補助 | DisplayEnumerator | User32 P/Invoke | Display Enumeration |
| 4.4 | OS 現在モード解像度を返す | DisplayEnumerator | EnumDisplaySettingsW | - |
| 4.5 | SetProcessDpiAwarenessContext を呼ばない | Win32DisplayInfoProvider (制約) | - | - |
| 4.6 | DPI 前提を XML doc に明記 | Win32DisplayInfoProvider (XML doc) | - | - |
| 4.7 | 取得不可で既定値 + エラーログ | DisplayEnumerator, RateLimitedLogger | - | Display Enumeration |
| 4.8 | Width/Height は非負整数 | DisplayEnumerator | - | - |
| 5.1 | 呼び出し毎に Win32 再実行 | DisplayEnumerator | - | Display Enumeration |
| 5.2 | 複数呼び出しにわたるキャッシュ不可 | Win32DisplayInfoProvider | - | - |
| 5.3 | ホットプラグ反映 | DisplayEnumerator | - | Display Enumeration |
| 5.4 | 解像度変更反映 | DisplayEnumerator | - | Display Enumeration |
| 5.5 | 高頻度呼び出し警告を XML doc に明記 | Win32DisplayInfoProvider (XML doc) | - | - |
| 5.6 | WM_DISPLAYCHANGE 購読しない | Win32DisplayInfoProvider (制約) | - | - |
| 6.1 | Editor / Standalone で同一経路 | Win32DisplayInfoProvider | - | - |
| 6.2 | #if UNITY_EDITOR 分岐なし | Win32DisplayInfoProvider | - | - |
| 6.3 | 同一結果を返す | Win32DisplayInfoProvider | - | - |
| 6.4 | UnityEditor.* 非依存 | Win32DisplayInfoProvider | - | - |
| 6.5 | 非 Windows Editor でもフォールバック | PlatformGate | - | Display Enumeration |
| 7.1 | Win32 失敗時に例外抑止 + ログ | DisplayEnumerator, RateLimitedLogger | - | Display Enumeration |
| 7.2 | 列挙初期失敗で空列挙 + エラーログ | Win32DisplayInfoProvider, RateLimitedLogger | - | Display Enumeration |
| 7.3 | 個別失敗で列挙継続 + 既定値 | DisplayEnumerator | - | Display Enumeration |
| 7.4 | 関数名と GetLastError をログ含有 | RateLimitedLogger | - | - |
| 7.5 | UnityEngine.Debug を使用 | RateLimitedLogger | - | - |
| 7.6 | 公開シグネチャから例外を投げない | Win32DisplayInfoProvider | IDisplayInfoProvider.GetDisplays | - |
| 7.7 | レート制限ログ | RateLimitedLogger | - | - |
| 8.1 | pure C# クラス | Win32DisplayInfoProvider, InMemoryDisplayInfoProvider | - | - |
| 8.2 | Unity ライフサイクル非依存 | Win32DisplayInfoProvider | - | - |
| 8.3 | new でインスタンス化可能 | Win32DisplayInfoProvider | コンストラクタ | - |
| 8.4 | IDisposable 実装 (該当時) | Win32DisplayInfoProvider | IDisposable | - |
| 8.5 | Display.displays / UnityEditor 非依存 | Win32DisplayInfoProvider | - | - |
| 8.6 | スレッド安全性契約を XML doc に明記 | Win32DisplayInfoProvider (XML doc) | - | - |
| 9.1 | インメモリ実装が IDisplayInfoProvider を実装 | InMemoryDisplayInfoProvider | IDisplayInfoProvider | - |
| 9.2 | 任意 DisplayInfo を注入可能 | InMemoryDisplayInfoProvider | コンストラクタ注入 | - |
| 9.3 | Tests アセンブリに配置 | InMemoryDisplayInfoProvider | - | - |
| 9.4 | 提供を推奨事項として扱う | InMemoryDisplayInfoProvider | - | - |
| 9.5 | Win32 実装と同一契約を満たす | InMemoryDisplayInfoProvider | IDisplayInfoProvider | - |
| 10.1 | 公開メンバを抽象通りに提供 | Win32DisplayInfoProvider | IDisplayInfoProvider | - |
| 10.2 | 読み取り専用コレクション返却 | Win32DisplayInfoProvider | IDisplayInfoProvider.GetDisplays | - |
| 10.3 | 抽象に追加メンバを逆流させない | Win32DisplayInfoProvider | - | - |
| 10.4 | DisplayInfo 全フィールドを意味通り埋める | DisplayEnumerator | - | Display Enumeration, Name Fallback |
| 10.5 | 抽象契約変更への追随 | Win32DisplayInfoProvider | - | - |
| 10.6 | 抽象経由での参照可能性維持 | Win32DisplayInfoProvider | IDisplayInfoProvider | - |
| 11.1 | FR-01 / FR-16 トレースの明示 | この文書 Section References | - | - |
| 11.2 | 親要求定義書 7 節への準拠 | この文書 Overview / Boundary | - | - |
| 11.3 | 矛盾時は親要求定義書を正とする | 運用ポリシー (この文書 References) | - | - |
| 11.4 | 新規機能の導入根拠を記録 | この文書 References | - | - |

## Components and Interfaces

| Component | Domain/Layer | Intent | Req Coverage | Key Dependencies (P0/P1) | Contracts |
|-----------|--------------|--------|--------------|--------------------------|-----------|
| Win32DisplayInfoProvider | Platform / Windows / Provider | `IDisplayInfoProvider` の Windows 向け具象実装 | 1.1-1.9, 5.1-5.6, 6.1-6.5, 7.2, 7.6, 8.1-8.6, 10.1-10.6 | IDisplayInfoProvider (P0), PlatformGate (P0), DisplayEnumerator (P0), RateLimitedLogger (P1) | Service |
| DisplayEnumerator | Platform / Windows / Logic | Win32 API 呼び出しと fallback 解決の単一責任 | 2.1-2.5, 3.1-3.6, 4.1-4.4, 4.7-4.8, 5.1, 5.3-5.4, 7.1, 7.3, 10.4 | User32 Interop (P0), RateLimitedLogger (P1) | Service |
| PlatformGate | Platform / Windows / Gate | Windows 判定と非 Windows 時の 1 回警告 | 1.8-1.9, 6.5 | RateLimitedLogger (P1), UnityEngine.Application (P0) | Service |
| RateLimitedLogger | Platform / Windows / Logging | 同一キー (関数名 + エラーコード) の重複ログを抑制 | 7.1, 7.4, 7.5, 7.7 | UnityEngine.Debug (P0) | Service |
| User32 Interop | Platform / Windows / Interop | P/Invoke 宣言の単一ソース | 1.5, 3.7, 4.3 | user32.dll (P0) | Service (internal) |
| InMemoryDisplayInfoProvider | Test Support | テスト用の固定列挙実装 | 9.1-9.5 | IDisplayInfoProvider (P0) | Service |

### Platform / Windows / Provider

#### Win32DisplayInfoProvider

| Field | Detail |
|-------|--------|
| Intent | Windows 環境で Win32 API を呼び出して `IDisplayInfoProvider.GetDisplays()` を提供する具象実装 |
| Requirements | 1.1, 1.2, 1.3, 1.4, 1.6, 1.7, 1.8, 1.9, 5.1, 5.2, 5.5, 5.6, 6.1, 6.2, 6.3, 6.4, 7.2, 7.6, 8.1, 8.2, 8.3, 8.5, 8.6, 10.1, 10.2, 10.3, 10.5, 10.6 |

**Responsibilities & Constraints**

- `IDisplayInfoProvider.GetDisplays()` の公開エントリポイントとして、以下の 3 ステップを順に実行する: (1) プラットフォーム判定、(2) 列挙委譲、(3) 読み取り専用コレクション化。
- pure C# クラスとし、`MonoBehaviour` / `ScriptableObject` を継承しない。`new` 演算子で直接生成可能 (Req 8.3)。
- 公開シグネチャから例外を投げない (引数 `null` 等のプログラミングエラーを除く。本 spec のシグネチャは引数なしのため該当しない、Req 7.6)。
- ネイティブハンドルを保持しないため `IDisposable` は実装しない。Req 8.4 は条件付きで「保持する場合」であり、本設計では HMONITOR を呼び出しスコープ内のみで扱い永続保持しない。
- スレッド安全性: **Unity メインスレッド専用**。XML doc コメントで明示する。複数スレッド同時呼び出しの振る舞いは未定義 (Req 8.6、R-E の決定)。
- 内部キャッシュなし。呼び出し毎に `DisplayEnumerator.Enumerate()` を実行する (Req 5.1, 5.2)。
- `#if UNITY_EDITOR` を一切使用しない (Req 6.2)。

**Dependencies**

- Inbound: 後続 spec (Entry Point Facade, Display Assigner) — 抽象経由 (P1)
- Outbound: PlatformGate — Windows 判定と 1 回警告 (P0)
- Outbound: DisplayEnumerator — Win32 列挙ロジック (P0)
- Outbound: RateLimitedLogger — 列挙初期失敗時のエラーログ (P1)
- External: `package-foundation` の `IDisplayInfoProvider` / `DisplayInfo` — 契約準拠 (P0)

**Contracts**: Service [x] / API [ ] / Event [ ] / Batch [ ] / State [ ]

##### Service Interface

```csharp
namespace Hidano.RuntimeDisplaySelector.Platform.Windows
{
    /// <summary>
    /// Windows 向け <see cref="IDisplayInfoProvider"/> 具象実装。
    /// Win32 API (EnumDisplayMonitorsW / GetMonitorInfoW / EnumDisplayDevicesW / EnumDisplaySettingsW)
    /// を通じて OS が認識するディスプレイ構成を取得する。
    /// </summary>
    /// <remarks>
    /// <para>呼び出し毎に Win32 API が実行されるため、毎フレーム等の高頻度呼び出しは推奨されない。</para>
    /// <para>per-monitor DPI aware 環境を前提とする。本実装は DPI awareness を変更しない。
    /// Unity プロセスが DPI aware でない場合、Width / Height に仮想化された値が返る可能性がある。</para>
    /// <para>本実装は Unity メインスレッド専用である。複数スレッドからの同時呼び出しの挙動は未定義。</para>
    /// <para>Name フィールドのフォールバック順序: Friendly Name (EnumDisplayDevicesW.DeviceString)
    /// → Device Name (MONITORINFOEXW.szDevice) → 代替文字列 "Display {index}"。</para>
    /// <para>論理ディスプレイ番号はディスプレイ構成変化時に変化しうる。永続化値との同期は呼び出し側の責任。</para>
    /// </remarks>
    public sealed class Win32DisplayInfoProvider : IDisplayInfoProvider
    {
        public Win32DisplayInfoProvider();

        /// <summary>
        /// 現時点で OS が認識しているディスプレイ構成を返す。
        /// 非 Windows 環境では空のリストを返し、プロセス内で初回のみ警告ログを出力する。
        /// Win32 API 呼び出しに失敗しても例外は伝播せず、ログ出力のみ行う。
        /// </summary>
        /// <returns>論理ディスプレイ番号の昇順で並ぶ読み取り専用コレクション。</returns>
        public IReadOnlyList<DisplayInfo> GetDisplays();
    }
}
```

- Preconditions: なし (引数なし、インスタンス状態なし)。
- Postconditions: 戻り値は非 null。要素数 0 以上。各要素の `Name` は非 null かつ非空。`LogicalIndex` は `0, 1, 2, ...` の連続整数。`Width`, `Height` は 0 以上。
- Invariants: 内部状態を持たない (stateless)。複数回の呼び出しは独立した Win32 API 実行となる。

**Implementation Notes**

- Integration: `package-foundation` の `IDisplayInfoProvider` 抽象が確定し次第、本型を参照側に DI (手動 new 注入) することで統合する。
- Validation: EditMode テストでは `InMemoryDisplayInfoProvider` に差し替え、本型は PlayMode / Standalone の実機検証で確認する (R-A 対応)。
- Risks: per-monitor DPI aware でない Unity 環境 (R-A) と同一モデル並列構成での Friendly Name 衝突 (R-B) は XML doc / README の注意記載で受容する。

### Platform / Windows / Logic

#### DisplayEnumerator

| Field | Detail |
|-------|--------|
| Intent | Win32 API 列挙、Monitor 情報取得、Friendly Name 解決、解像度解決、fallback 適用を一つの呼び出しスコープで実行する |
| Requirements | 2.1, 2.2, 2.3, 2.4, 2.5, 3.1, 3.2, 3.3, 3.4, 3.5, 3.6, 3.7, 4.1, 4.2, 4.3, 4.4, 4.7, 4.8, 5.1, 5.3, 5.4, 7.1, 7.3, 10.4 |

**Responsibilities & Constraints**

- `internal static` なクラスとして公開せず、`Win32DisplayInfoProvider` の内部委譲先として配置する。
- 列挙処理全体を 1 メソッド `Enumerate()` で完結させ、中間状態を呼び出しスコープ内のローカル変数でのみ保持する (Req 5.2)。
- `EnumDisplayMonitorsW` のコールバック内で `HMONITOR` を収集し、コールバック終了後に各 `HMONITOR` に対して `GetMonitorInfoW` / `EnumDisplayDevicesW` / `EnumDisplaySettingsW` を呼び出す。
- 個別ディスプレイの API 失敗 (例: `GetMonitorInfoW` が FALSE を返す) は `RateLimitedLogger` 経由でログ出力し、該当ディスプレイを fallback 値 (Width/Height = 0、Name = "Display {index}") で `DisplayInfo` 化して列挙を継続する (Req 7.3)。
- `EnumDisplayMonitorsW` 自体が失敗した場合は空リストを返す (Req 7.2)。呼び出し元の `Win32DisplayInfoProvider` が `IReadOnlyList<DisplayInfo>` として返却する。
- 論理番号は 0 から始まる連番を `EnumDisplayMonitorsW` のコールバック呼び出し順に付与する (Req 2.1, 2.2, 2.4)。

**Dependencies**

- Inbound: Win32DisplayInfoProvider — 呼び出し元 (P0)
- Outbound: User32 Interop — P/Invoke 呼び出し (P0)
- Outbound: RateLimitedLogger — 失敗時のログ出力 (P1)
- External: なし

**Contracts**: Service [x] / API [ ] / Event [ ] / Batch [ ] / State [ ]

##### Service Interface

```csharp
namespace Hidano.RuntimeDisplaySelector.Platform.Windows
{
    internal static class DisplayEnumerator
    {
        /// <summary>
        /// Win32 API を呼び出して現時点のディスプレイ構成を列挙する。
        /// 個別ディスプレイの取得失敗は fallback 値で埋めて継続する。
        /// 列挙全体が失敗した場合は空リストを返す。
        /// </summary>
        /// <param name="logger">失敗時ログ出力のためのレート制限ロガー。</param>
        /// <returns>OS 列挙順に従う連続論理番号付きの DisplayInfo リスト。</returns>
        internal static IReadOnlyList<DisplayInfo> Enumerate(RateLimitedLogger logger);
    }
}
```

- Preconditions: `logger` は非 null。呼び出しプロセスが Windows プラットフォーム上で実行されている (上位層 `PlatformGate` で保証済み)。
- Postconditions: 戻り値は非 null。各要素の `LogicalIndex` は `0, 1, 2, ...`。`Name` は非空。`Width`, `Height` は 0 以上。
- Invariants: ステートレス。呼び出し間の共有状態なし。

**Implementation Notes**

- Integration: `EnumDisplayMonitorsW` のコールバック (`MonitorEnumProc`) は `GCHandle` で管理されるデリゲート参照が GC されないよう、列挙の呼び出しスコープ内でローカル変数として保持する。
- Validation: プライマリ判定は `MONITORINFO.dwFlags & MONITORINFOF_PRIMARY` を利用。`MonitorFromPoint(POINT{0,0}, MONITOR_DEFAULTTOPRIMARY)` は補助的な検証手段として研究用途のみに利用し、本実装では `dwFlags` を一次とする (プライマリ判定自体は現行要件外のため、将来 `DisplayInfo.IsPrimary` 追加時に再検討)。
- Risks: `EnumDisplayDevicesW` のデバイス名 (`DISPLAY_DEVICEW.DeviceName`) と `MONITORINFOEXW.szDevice` は同一形式 (`\\.\DISPLAY1` 等) であり、両者を関連付けてモニタ単位の Friendly Name を引くための一致比較が必要。

##### Enumeration Procedure (contract-level, non-implementation)

1. 呼び出しスコープ内ローカル `List<IntPtr> hMonitors = new()` を用意。
2. `EnumDisplayMonitorsW(IntPtr.Zero, IntPtr.Zero, proc, IntPtr.Zero)` を呼び出す。`proc` は `(HMONITOR, HDC, LPRECT, LPARAM) => { hMonitors.Add(hMonitor); return true; }` 相当のコールバック。
3. 戻り値が FALSE の場合、`Marshal.GetLastWin32Error()` を取得して `logger.LogErrorOnce("EnumDisplayMonitorsW", err)` を実行し、空リストを返す (Req 7.2)。
4. `hMonitors` に対して 0 始まりでインデックスを付与しつつ以下を実行する:
   1. `MONITORINFOEXW mi = new(); mi.cbSize = sizeof(MONITORINFOEXW);` を初期化。
   2. `GetMonitorInfoW(hMonitor, ref mi)` を呼び出し、失敗時は fallback (`Width=0, Height=0, Name="Display {index}"`) で `DisplayInfo` を構築して続行。
   3. `mi.szDevice` (デバイスパス、例 `\\.\DISPLAY1`) を利用して `EnumDisplayDevicesW(szDevice, 0, ref dd, 0)` を呼び出し、成功 + `dd.DeviceString` 非空なら Friendly Name とする。失敗または空なら `szDevice` を Device Name として採用。
   4. `DEVMODEW dm = new(); dm.dmSize = sizeof(DEVMODEW);` を初期化し、`EnumDisplaySettingsW(szDevice, ENUM_CURRENT_SETTINGS, ref dm)` を呼び出す。成功時は `dm.dmPelsWidth` / `dm.dmPelsHeight` を `Width` / `Height` に採用 (Req 4.3, 4.4)。失敗時は `mi.rcMonitor.right - mi.rcMonitor.left` / `mi.rcMonitor.bottom - mi.rcMonitor.top` を補助的に採用 (Req 4.3)。補助も失敗なら `Width = Height = 0` の既定値を採用し `logger.LogErrorOnce("EnumDisplaySettingsW", err)` (Req 4.7, 7.3)。
   5. `Name` が空文字 / null になっていないことを最終確認し、該当する場合のみ `"Display {index}"` を代入 (Req 3.5, 3.6)。
   6. `DisplayInfo` を構築してリストに追加。
5. 構築したリストを `AsReadOnly()` 同等の読み取り専用ビューとして返却。

### Platform / Windows / Gate

#### PlatformGate

| Field | Detail |
|-------|--------|
| Intent | Windows プラットフォーム判定と非 Windows 時の 1 回限り警告ログ発火を担う |
| Requirements | 1.8, 1.9, 6.5 |

**Responsibilities & Constraints**

- `internal` クラスとし、プロセス内で 1 回限りのフラグ (`volatile bool _warned`) を静的に保持する。
- `IsWindows()` は `UnityEngine.Application.platform == RuntimePlatform.WindowsEditor || RuntimePlatform.WindowsPlayer` の判定を行う。`RuntimeInformation.IsOSPlatform(OSPlatform.Windows)` は Unity ランタイムで利用可能な代替案として保持する (最終選択は実装時に決定)。
- 非 Windows 時に `LogWarningOnce()` を通じて「本パッケージは Windows 専用」メッセージを出力する。2 回目以降は出力しない (Req 1.8 の「初回呼び出し時 1 回限り」)。
- 非 Windows でも例外を投げない (Req 1.9)。

**Dependencies**

- Inbound: Win32DisplayInfoProvider (P0)
- Outbound: RateLimitedLogger (P1)
- External: `UnityEngine.Application.platform`

**Contracts**: Service [x] / API [ ] / Event [ ] / Batch [ ] / State [x]

##### Service Interface

```csharp
namespace Hidano.RuntimeDisplaySelector.Platform.Windows
{
    internal sealed class PlatformGate
    {
        /// <summary>現在のランタイムが Windows (Editor または Standalone) かを返す。</summary>
        internal bool IsWindows();

        /// <summary>非 Windows 環境で初回のみ警告ログを出力する。</summary>
        internal void NotifyIfNonWindowsOnce(RateLimitedLogger logger);
    }
}
```

##### State Management

- State model: プロセス内で 1 回きりの警告発火フラグ (`_warned`) のみを保持する。`Win32DisplayInfoProvider` のインスタンス間で共有する必要があるため `static` フィールドで実装する。
- Persistence & consistency: プロセス終了で消失する揮発状態。永続化不要。
- Concurrency strategy: メインスレッド専用契約 (Req 8.6) に従うが、保険として `Interlocked.CompareExchange` または `volatile` 宣言で二重発火を抑制する。

### Platform / Windows / Logging

#### RateLimitedLogger

| Field | Detail |
|-------|--------|
| Intent | 同一失敗キー (関数名 + エラーコード) のログを 1 回のみ出力して爆発を抑制する |
| Requirements | 7.1, 7.4, 7.5, 7.7 |

**Responsibilities & Constraints**

- 公開 API は `LogErrorOnce(string functionName, int lastError, string context = null)` および `LogWarningOnce(string key, string message)`。
- 内部で `HashSet<string>` (キー: `$"{functionName}:{lastError}"`) を保持し、既出キーはスキップする。
- ログメッセージフォーマット: `[RuntimeDisplaySelector] {functionName} failed with GetLastError={lastError}. context={context}` (Req 7.4)。
- 出力先は `UnityEngine.Debug.LogError` / `UnityEngine.Debug.LogWarning` (Req 7.5)。
- Win32 API 失敗以外のコンテキスト (例: 非 Windows 警告) は `LogWarningOnce` を利用する。
- スレッド安全性: メインスレッド専用契約に合わせ、`lock` は付与しない (Req 8.6 と整合)。
- インスタンス寿命は `Win32DisplayInfoProvider` のインスタンス寿命と一致するため、`PlatformGate` の 1 回警告フラグだけは `static` に昇格する。

**Contracts**: Service [x] / State [x]

### Platform / Windows / Interop

#### User32 (Interop 集約)

| Field | Detail |
|-------|--------|
| Intent | P/Invoke 宣言の単一ソース。外部から参照されない内部型。 |
| Requirements | 1.5, 3.7, 4.3 |

**Responsibilities & Constraints**

- `internal static class` とし、Runtime アセンブリ公開型サーフェスに含めない (Req 1.3, 1.6)。
- 全エントリポイントは Unicode (`*W`) で宣言し、`CharSet = CharSet.Unicode` を明示する (Req 3.7)。
- `SetLastError = true` を指定し、失敗時に `Marshal.GetLastWin32Error()` で取得する (Req 7.4)。
- `DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)` を共通属性とする。`ExactSpelling = true` により `W` サフィックスが自動補完されないことを保証する。

**Contracts**: Service [x] (internal)

##### P/Invoke Signatures (contract-level)

```csharp
namespace Hidano.RuntimeDisplaySelector.Platform.Windows.Interop
{
    internal static class User32
    {
        internal delegate bool MonitorEnumProc(
            IntPtr hMonitor, IntPtr hdc, ref RectStruct lprcMonitor, IntPtr dwData);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool EnumDisplayMonitors(
            IntPtr hdc, IntPtr lprcClip, MonitorEnumProc lpfnEnum, IntPtr dwData);

        [DllImport("user32.dll", EntryPoint = "GetMonitorInfoW",
                   CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool GetMonitorInfo(IntPtr hMonitor, ref MonitorInfoExW lpmi);

        [DllImport("user32.dll", EntryPoint = "EnumDisplayDevicesW",
                   CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool EnumDisplayDevices(
            [MarshalAs(UnmanagedType.LPWStr)] string lpDevice,
            uint iDevNum, ref DisplayDeviceW lpDisplayDevice, uint dwFlags);

        [DllImport("user32.dll", EntryPoint = "EnumDisplaySettingsW",
                   CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool EnumDisplaySettings(
            [MarshalAs(UnmanagedType.LPWStr)] string lpszDeviceName,
            int iModeNum, ref DevModeW lpDevMode);

        [DllImport("user32.dll", ExactSpelling = true)]
        internal static extern IntPtr MonitorFromPoint(PointStruct pt, uint dwFlags);

        internal const int ENUM_CURRENT_SETTINGS = -1;
        internal const uint MONITORINFOF_PRIMARY = 0x00000001;
        internal const uint MONITOR_DEFAULTTOPRIMARY = 0x00000001;
    }
}
```

##### Struct Layouts (contract-level)

```csharp
namespace Hidano.RuntimeDisplaySelector.Platform.Windows.Interop
{
    [StructLayout(LayoutKind.Sequential)]
    internal struct RectStruct { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    internal struct PointStruct { public int X, Y; }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    internal struct MonitorInfoExW
    {
        public int cbSize;
        public RectStruct rcMonitor;
        public RectStruct rcWork;
        public uint dwFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string szDevice; // CCHDEVICENAME = 32
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    internal struct DisplayDeviceW
    {
        public uint cb;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string DeviceName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string DeviceString;
        public uint StateFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string DeviceID;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string DeviceKey;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    internal struct DevModeW
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string dmDeviceName;
        public ushort dmSpecVersion;
        public ushort dmDriverVersion;
        public ushort dmSize;
        public ushort dmDriverExtra;
        public uint dmFields;
        public int dmPositionX;
        public int dmPositionY;
        public uint dmDisplayOrientation;
        public uint dmDisplayFixedOutput;
        public short dmColor;
        public short dmDuplex;
        public short dmYResolution;
        public short dmTTOption;
        public short dmCollate;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string dmFormName;
        public ushort dmLogPixels;
        public uint dmBitsPerPel;
        public uint dmPelsWidth;
        public uint dmPelsHeight;
        public uint dmDisplayFlags; // union with dmNup
        public uint dmDisplayFrequency;
        public uint dmICMMethod;
        public uint dmICMIntent;
        public uint dmMediaType;
        public uint dmDitherType;
        public uint dmReserved1;
        public uint dmReserved2;
        public uint dmPanningWidth;
        public uint dmPanningHeight;
    }
}
```

**Implementation Notes**

- Integration: `MonitorInfoExW.cbSize` および `DevModeW.dmSize` は呼び出し前に `Marshal.SizeOf<T>()` で必ず初期化する。未初期化の場合 API が ERROR_INVALID_PARAMETER で失敗する。
- Validation: 構造体サイズは Win32 の SDK 定義 (`CCHDEVICENAME=32`, `DeviceString[128]` 等) に厳密整合させる。64bit プロセス / 32bit プロセスともに `LayoutKind.Sequential` + `CharSet.Unicode` で動作する。
- Risks: `DEVMODEW` は ANSI 版と Unicode 版でサイズが異なる。本実装は `*W` 版に pin し、`ExactSpelling = true` と `EntryPoint = "*W"` の併記で取り違えを防ぐ。

### Test Support

#### InMemoryDisplayInfoProvider

| Field | Detail |
|-------|--------|
| Intent | テストコードから任意の `DisplayInfo` シーケンスを注入して `IDisplayInfoProvider` 依存ロジックを検証可能にする |
| Requirements | 9.1, 9.2, 9.3, 9.4, 9.5 |

**Responsibilities & Constraints**

- Tests アセンブリ (`Tests/Runtime/Support/`) に配置し、Runtime 公開 API に含めない (Req 9.3, D-6)。
- コンストラクタで `IEnumerable<DisplayInfo>` を受け取り、内部で `IReadOnlyList<DisplayInfo>` として保持する。
- 注入された `DisplayInfo` シーケンスの `LogicalIndex` が 0 始まり連番か、`Name` が非空かを呼び出し側テストコードで保証する責務 (本クラス自身は検証しないが、XML doc で契約を明示する、Req 9.5)。
- Win32 API を一切呼ばない。非 Windows 環境でも動作する。
- `IDisposable` は実装しない (アンマネージド資源なし)。

**Contracts**: Service [x]

##### Service Interface

```csharp
namespace Hidano.RuntimeDisplaySelector.Tests.Support
{
    /// <summary>
    /// Win32 API に依存しないテスト用 <see cref="IDisplayInfoProvider"/> 実装。
    /// コンストラクタ注入された DisplayInfo シーケンスをそのまま返す。
    /// </summary>
    public sealed class InMemoryDisplayInfoProvider : IDisplayInfoProvider
    {
        public InMemoryDisplayInfoProvider(IEnumerable<DisplayInfo> displays);

        public IReadOnlyList<DisplayInfo> GetDisplays();
    }
}
```

- Preconditions: `displays` は非 null。要素の `LogicalIndex` は 0 始まり連番であることをテストコード側で保証。
- Postconditions: 呼び出し毎に同じ参照を返す (不変)。
- Invariants: コンストラクタ後は内部コレクションを変更しない。

**Implementation Notes**

- Integration: Tests アセンブリ定義が未整備の場合、本 spec 完了時点では配置を保留し、後続 spec (`display-assignment` の Tests 整備タイミング) に合流する (Req 9.4)。
- Validation: 挙動等価性テスト (同一構成を `Win32DisplayInfoProvider` と `InMemoryDisplayInfoProvider` で返したとき、下流ロジックが同一振る舞いとなる) を後続 spec の Tests で確認する。
- Risks: なし (アンマネージド依存なし、静的状態なし)。

## Data Models

### Domain Model

本 spec は `DisplayInfo` 値型を新規定義しない。`package-foundation` spec が確立する `DisplayInfo` (不変値型、`LogicalIndex: int`, `Name: string`, `Width: int`, `Height: int`) をそのまま populate する。

**Populate 規約** (本 spec が契約する意味付け):

| フィールド | ソース | 既定値 (取得不能時) |
|----------|--------|------|
| `LogicalIndex` | `EnumDisplayMonitorsW` コールバック呼び出し順 (0 始まり) | n/a (常に成功) |
| `Name` | `DISPLAY_DEVICEW.DeviceString` → `MONITORINFOEXW.szDevice` → `"Display {index}"` | `"Display {index}"` |
| `Width` | `DEVMODEW.dmPelsWidth` → `rcMonitor.Right - rcMonitor.Left` → `0` | `0` |
| `Height` | `DEVMODEW.dmPelsHeight` → `rcMonitor.Bottom - rcMonitor.Top` → `0` | `0` |

### Logical Data Model

本 spec は永続化を行わず、揮発的な列挙結果のみを返す。リレーショナルテーブル / イベントストアは使用しない。

### Data Contracts & Integration

- API Data Transfer: なし。`IDisplayInfoProvider` は C# API 契約のみで、HTTP / gRPC / メッセージングは使用しない。
- Event Schemas: 本 spec はイベントを発行しない (Req 5.6)。
- Cross-Service Data Management: なし。

## Error Handling

### Error Strategy

**Fail Soft + Log + Continue** 戦略を採用する。Win32 API 呼び出し失敗を例外として伝播させず、該当ディスプレイに既定値を適用して列挙を継続する (Req 7.3)。列挙そのものが失敗した場合のみ空リストを返す (Req 7.2)。プログラミングエラー (引数 null 等、本 spec のシグネチャでは該当なし) は `ArgumentNullException` を投げる余地を残すが、公開 API には引数がないため発生しない (Req 7.6)。

### Error Categories and Responses

**System Errors** (Win32 API 失敗):

- `EnumDisplayMonitorsW` 失敗 → 空リスト返却、`LogErrorOnce("EnumDisplayMonitorsW", GetLastError)` (Req 7.2, 7.4)。
- `GetMonitorInfoW` 失敗 → 該当ディスプレイを既定値 (`Width=0, Height=0, Name="Display {index}"`) で構築、`LogErrorOnce("GetMonitorInfoW", GetLastError)`、列挙継続 (Req 7.3)。
- `EnumDisplayDevicesW` 失敗 → Name を `szDevice` にフォールバック (Req 3.4)。ログは必須としない (fallback が成功した場合)。`szDevice` も空なら代替文字列に fallback (Req 3.5)、`LogErrorOnce("EnumDisplayDevicesW", GetLastError)`。
- `EnumDisplaySettingsW` 失敗 → `MONITORINFOEXW.rcMonitor` から導出。それも失敗したら `Width=Height=0`、`LogErrorOnce("EnumDisplaySettingsW", GetLastError)` (Req 4.7)。

**Business Logic Errors**: 本 spec には業務ルール違反に相当するエラーカテゴリは存在しない。

**Platform Errors** (非 Windows 環境):

- 非 Windows 判定 → 空リスト返却、プロセス内 1 回限り `LogWarningOnce("NonWindowsPlatform", message)` (Req 1.8)。例外を投げない (Req 1.9)。

### Monitoring

- ログ出力は `UnityEngine.Debug.LogError` / `LogWarning` を利用する (Req 7.5)。
- ログメッセージに以下を必ず含める: パッケージ識別子 (`[RuntimeDisplaySelector]`)、Win32 関数名、`GetLastError` 値、コンテキスト (該当があれば HMONITOR のハンドル値や `szDevice`)。
- 同一キー (関数名 + エラーコード) の重複ログはプロセス内 1 回のみに抑制する (Req 7.7)。キーは `RateLimitedLogger` 内の `HashSet<string>` で管理。
- 外部モニタリングシステム (例: Application Insights、Sentry) との統合は本 spec の責務外。Unity ログ経由で利用者が自由に収集可能。

## Testing Strategy

### Unit Tests

1. `InMemoryDisplayInfoProvider.GetDisplays()` が注入された `DisplayInfo` シーケンスを順序通り返すこと (Req 9.1, 9.2, 9.5)。
2. `RateLimitedLogger.LogErrorOnce` が同一キーで 2 回目以降のログを抑制すること (Req 7.7)。
3. `PlatformGate.NotifyIfNonWindowsOnce` が非 Windows 環境で 1 回のみ警告を出力すること (Req 1.8)。
4. `DisplayEnumerator` のフォールバック規則が Friendly Name → Device Name → 代替文字列の順序で解決すること (モックした Interop 層で検証、Req 3.2-3.6)。
5. `Win32DisplayInfoProvider` が非 Windows 環境で空リストを返し例外を伝播しないこと (Req 1.8, 1.9)。

### Integration Tests (Windows のみ実行)

1. Windows Editor / Windows Standalone 双方で `Win32DisplayInfoProvider.GetDisplays()` が非空リストを返すこと (Req 6.1, 6.3)。
2. 論理番号 (`LogicalIndex`) が 0 始まり連続整数であること (Req 2.1, 2.4)。
3. ディスプレイ名が非空かつ非 ASCII 文字 (日本語 Windows) を含む場合も文字化けなく取得できること (Req 3.6, 3.7)。
4. 解像度が DPI 仮想化を受けない実モード値 (DEVMODEW.dmPelsWidth/Height) と一致すること (Req 4.4、per-monitor DPI aware 環境下)。
5. 同一プロセスで `GetDisplays()` を複数回呼び出したとき、各呼び出しが独立した Win32 API 呼び出しとして実行されること (Req 5.1, 5.2)。

### Manual / Field Tests

1. HDMI ホットプラグ: ディスプレイを物理的に抜き差しした後に `GetDisplays()` を呼び出し、結果に反映されること (Req 5.3)。
2. 解像度変更: Windows 設定画面から解像度を変更した後に `GetDisplays()` を呼び出し、新解像度が返ること (Req 5.4)。
3. DPI スケーリング: FHD パネルに 4K DSR / カスタムスケーリング適用時、`Width=3840, Height=2160` が返ること (Req 4.4、R-A 検証)。
4. 同名モニタ構成: 同一モデルのモニタ 2 台構成で、`LogicalIndex` による区別が可能であること (R-B 検証)。

### Performance Tests

1. `GetDisplays()` の単一呼び出しコストが 10 ms 未満に収まること (親要求定義書 6.2)。ディスプレイ 4 台構成での測定を基準とする。

## Security Considerations

- 本 spec は外部入力を受け取らない (引数なし)。インジェクション / 権限昇格の攻撃面は存在しない。
- P/Invoke 呼び出しは `user32.dll` のみに限定され、カスタム DLL ローディングを行わない。`DllImport("user32.dll")` は OS 標準の DLL 検索パスに従う。
- Win32 API の戻り値は `SetLastError = true` で取得し、アンマネージドバッファのオーバーフロー回避のため `MONITORINFOEXW` / `DEVMODEW` の `cbSize` / `dmSize` は呼び出し前に `Marshal.SizeOf<T>()` で厳密初期化する。
- ネイティブハンドル (`HMONITOR`) は呼び出しスコープ外に保持しない。リソースリークなし。

## Performance & Scalability

- Target: `GetDisplays()` 呼び出しコスト < 10 ms (ディスプレイ 4 台以下、親要求定義書 6.2)。
- Scaling: Win32 API 自体がディスプレイ台数に対して O(N) スケールし、4 台〜8 台の現場運用想定では問題にならない。
- 最適化: 本 spec は意図的にキャッシュを設けない (Req 5.1, 5.2)。毎フレーム呼び出しを避けることを XML doc で利用者に促す (Req 5.5)。キャッシュが必要な呼び出し側は自前で実装する。

## References

### Parent Requirements Traceability

- 親要求定義書 `Docs/runtime-display-selector-requirements.md` の FR-01 (ディスプレイ一覧取得) を本 spec の一次要件として満たす (Req 11.1)。
- 同 FR-16 (Editor / Standalone 同一挙動) を Req 6 および本設計の Win32DisplayInfoProvider 設計で満たす (Req 11.1)。
- 同 7 節 (Windows / D3D 限定、`Display.displays` 非採用) に準拠する (Req 11.2)。Overview / Non-Goals / Boundary Commitments で明示済み。
- 親要求定義書と本 spec の契約 (XML doc) が矛盾した場合は親要求定義書を正とし、本 spec 側を修正する (Req 11.3)。
- 本 spec は親要求定義書に存在しない新規機能要件を導入していない (Req 11.4、インメモリ実装は package-foundation の抽象に対するテスト支援として許容範囲内)。

### Upstream Spec Dependency

- `package-foundation` spec Req 2 (アセンブリ分離) に準拠する構成を採る。
- `package-foundation` spec Req 3 (名前空間 `Hidano.RuntimeDisplaySelector`) のサブ名前空間 `Platform.Windows` / `Platform.Windows.Interop` を採用する。
- `package-foundation` spec Req 4 (`IDisplayInfoProvider` / `DisplayInfo` 抽象) を本 spec の実装対象とする。
- `package-foundation` spec Req 10 (ピュア C# 原則) に準拠する。
- `package-foundation` spec Req 11 (配布形態) に従い、ソースを `RuntimeDisplaySelector/Packages/com.hidano.runtime-display-selector/Runtime/Platform/Windows/` に配置、テスト支援を `Tests/Runtime/Support/` に配置する。

### Downstream Spec Impact

- `display-assignment` spec: 本 spec の `IDisplayInfoProvider` を論理番号の有効性検証に利用する。本 spec の Req 2 (論理番号規則) に依存。
- `entry-point-facade` spec: Inspector 上のディスプレイ一覧表示 (FR-11) で本 spec の具象実装を利用する。本 spec の Req 5 (呼び出し毎の最新取得) に依存。

### Risk Acknowledgement (Residuals)

- R-A (DPI 非 aware 環境での仮想化値): XML doc で利用者に注意喚起。実機検証で裏付ける。
- R-B (同名モニタ並列構成での Friendly Name 衝突): `LogicalIndex` で区別可能とする運用設計で受容。
- R-C (DPI unaware Unity プロジェクトでの静かな誤解像度): `samples-and-docs` spec の README FAQ で解説予定。
- R-D (GPU ドライバ / OS 言語差による文字列表現差異): Unicode エントリポイント採用で文字化けは回避。表現差異は実機検証で確認。
- R-E (スレッド安全性契約): **Unity メインスレッド専用** を本設計で確定 (Req 8.6)。`Win32DisplayInfoProvider` および `DisplayEnumerator` の XML doc に明記する。

## Supporting References

- Win32 公式ドキュメント: `EnumDisplayDevicesW`, `GetMonitorInfoW`, `EnumDisplaySettingsW`, `EnumDisplayMonitors` (Microsoft Learn)
- pinvoke.net の P/Invoke リファレンス (構造体レイアウト照合用)
- `DISPLAY_DEVICEW` / `MONITORINFOEXW` / `DEVMODEW` 構造体の SDK 定義 (wingdi.h, winuser.h)
