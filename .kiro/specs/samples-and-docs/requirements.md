# Requirements Document

## Project Description (Input)
RuntimeDisplaySelector パッケージの「サンプルシーンと受信側セットアップドキュメント」を整備する。これまでの 6 spec で実装された機能を、UPM Samples 機構経由でユーザーに実例として提供する。加えて、受信側アプリ (OBS Studio / TouchDesigner) のセットアップ手順を README ドキュメントとして同梱する。

含める範囲:
- UPM Samples 機構 (`Samples~/` ディレクトリ) を通じたサンプルシーン / スクリプトの配布
- サンプル 1: Minimal シーン (Camera 1 つを論理ディスプレイ 0 にアサイン、最小動作確認用)
- サンプル 2: 分割表示シーン (複数 Camera + ViewportRect 分割 、FR-06 デモ)
- サンプル 3: API 呼び出しによるランタイム切替スクリプト (FR-02 / FR-03 / FR-05 デモ)
- README.md (パッケージルート): パッケージ概要、Unity バージョン要件、Keijiro scoped registry 追加手順、Git URL インストール手順、ライセンス (MIT)、各種リンク
- README.md (受信側セットアップ章): OBS Studio (obs-spout2-plugin) 手順、TouchDesigner 手順、解像度・色空間・アルファ扱い注意事項、複数ディスプレイ運用時の推奨シーン構成例
- CHANGELOG.md (パッケージルート): 0.1.0 初版エントリ (package-foundation Req 9 で骨格は整備済み、本 spec で内容を確定)
- FAQ / Troubleshooting セクション: StreamingAssets 書き込み失敗時の対処 (assignment-persistence R-A)、DPI 非 aware 時の挙動 (display-info-provider R-C)、兄弟 Camera インデックス揺れ時の手編集方法 (assignment-persistence R-C)

含めない範囲:
- パッケージ本体の機能実装 (各他 spec の責務)
- OBS Studio / TouchDesigner 本体の配布・ライセンス (外部ツール)
- 画面キャプチャ画像の必須化 (任意: あれば良いが必須ではない、親要求定義書 FR-12 ノート)
- プレゼンテーション動画・紹介 PV 等のマーケティング素材

関連する親要求定義書: `Docs/runtime-display-selector-requirements.md` の FR-12 (最小サンプルシーン), FR-17 (対応受信アプリケーション), FR-18 (受信側セットアップドキュメント), 9 節 (今後の検討事項: OBS シーンコレクション / TouchDesigner toe ファイル 参考配布)。
依存する spec: これまでの 6 spec すべて (package-foundation / display-info-provider / spout-sender-integration / display-assignment / assignment-persistence / entry-point-facade)。

## Requirements

## Introduction
本 spec は RuntimeDisplaySelector パッケージにおける「サンプルシーンと受信側セットアップドキュメント」の整備を目的とする。これまでに整備された 6 spec (`package-foundation`, `display-info-provider`, `spout-sender-integration`, `display-assignment`, `assignment-persistence`, `entry-point-facade`) で実装される機能に対して、(1) UPM Samples 機構を通じた 3 種類のサンプル (Minimal / 分割表示 / ランタイム切替) を配布し、(2) パッケージルート `README.md` にパッケージ概要・インストール手順・受信側 (OBS Studio / TouchDesigner) セットアップ手順・FAQ / Troubleshooting を整備し、(3) パッケージルート `CHANGELOG.md` の 0.1.0 初版エントリ (package-foundation Req 9 のスケルトン) を本 spec で内容を確定する。

親要求定義書 `Docs/runtime-display-selector-requirements.md` の FR-12 (最小サンプルシーン)、FR-17 (対応受信アプリケーション: OBS Studio + obs-spout2-plugin / TouchDesigner)、FR-18 (受信側セットアップドキュメント) を一次要件とする。6.5 節 (ライセンス・依存関係) の MIT ライセンスおよび Keijiro scoped registry 手順 (package-foundation D-8 / Req 9.6 / Req 9.8) を README に落とし込み、display-info-provider R-C (DPI 非 aware 環境注意喚起)、assignment-persistence R-A (StreamingAssets 書き込み失敗時の `persistentDataPath` 切替)、assignment-persistence R-C (兄弟 Camera インデックス揺れ時の手編集ガイド) を FAQ として具体化する。さらに spout-sender-integration D-7 に従った「センダー名衝突時の受信側アプリ側での確認方法」も Troubleshooting として掲載する。

本 spec は「既存 6 spec の実装アーティファクトを利用者へ届ける最終層」であり、自身は新しい Runtime API や抽象を導入しない。各具象実装の内部ロジック、Prefab や MonoBehaviour Facade の実装、受信側アプリ本体の配布・ライセンスは明確に out of scope とする。

### System Subject

本ドキュメントにおける EARS 構文の主語は "Samples and Docs" に統一する。これは本 spec が整備する成果物集合 — すなわち (a) UPM `Samples~/` 配下のサンプル (シーン、スクリプト、サンプル専用 README)、(b) パッケージルート `README.md` および `CHANGELOG.md`、(c) `package.json` の `samples` 配列 — 全体を指す。EARS 構文要素 (`When` / `If` / `While` / `Where` / `The Samples and Docs shall`) は英語を維持し、可変部分 (イベント・条件・応答) のみ日本語化する (see `.kiro/settings/rules/ears-format.md`)。既存の要件文で「The Minimal サンプルシーン」「The SplitView サンプル」「The RuntimeSwitching サンプル」「The `README.md`」「The `CHANGELOG.md`」「The `samples` 配列」等の下位主語が現れる場合も、責務主体は一貫して "Samples and Docs" であり、下位主語は成果物の対象アーティファクトを限定する目的語として扱う。

## Boundary Context

- **In scope**:
  - UPM Samples 機構 (`Samples~/` ディレクトリ、末尾チルダで Unity の自動インポートから隠蔽) を通じた 3 サンプルの配布
    - サンプル 1 (Minimal シーン): `entry-point-facade` の Prefab を配置し、Camera 1 つを論理ディスプレイ 0 にアサインした最小動作確認用シーン
    - サンプル 2 (分割表示シーン): 複数 Camera + ViewportRect 分割を利用した FR-06 デモシーン
    - サンプル 3 (ランタイム切替スクリプト): `IDisplayAssigner` / Facade API 呼び出しによる動的アサイン変更を示すスクリプト付きサンプル
  - 各サンプルの `package.json` `samples` 配列への宣言 (`displayName`, `path` を明記)
  - パッケージルート `README.md` の整備
    - パッケージ概要 (目的、対応 Unity バージョン 6.3、対応プラットフォーム Windows x86/x64)
    - Keijiro scoped registry (`https://registry.npmjs.com`, scope `jp.keijiro`) 追加手順 (FR-14 / 6.5)
    - Git URL インストール手順 (`?path=RuntimeDisplaySelector/Packages/com.hidano.runtime-display-selector` 指定、package-foundation D-1 / D-4)
    - ライセンス明記 (MIT、package-foundation D-8 / Req 9.6 〜 Req 9.8)
    - 各種リンク (親要求定義書・公式 Spout・KlakSpout・obs-spout2-plugin・TouchDesigner 等)
    - 受信側セットアップ章 (OBS Studio + obs-spout2-plugin v1.9.0+、TouchDesigner Spout In TOP + Perform モード、複数ディスプレイ運用シーン構成例、解像度・色空間・アルファ扱い注意、FR-17 / FR-18)
    - FAQ / Troubleshooting 章 (StreamingAssets 書込失敗 / DPI 非 aware / 兄弟 Camera インデックス揺れ / センダー名衝突)
  - パッケージルート `CHANGELOG.md` 0.1.0 初版エントリの内容確定 (package-foundation Req 9.4 / Req 9.5 のスケルトン完成)
  - Samples 配布アセット (シーン、スクリプト、サンプル専用 README / 補足) が UPM パッケージ内の `Samples~/` 配下にあり、利用者が Package Manager UI から「Import into Project」で `Assets/Samples/` 配下に展開できる状態とする
- **Out of scope**:
  - パッケージ本体の機能実装 (各具象・抽象・Facade は既存 6 spec の責務)
  - Prefab アセットそのものの実装 (`entry-point-facade` spec の責務)
  - Win32 API の詳細、KlakSpout ラッパー内部、JSON シリアライズ、CameraPath 生成規則などの実装解説 (各元 spec の XML doc / README 以外での詳述は本 spec の範囲外)
  - OBS Studio / TouchDesigner 本体の配布、ライセンス、インストーラー同梱 (外部ツール、各公式配布へのリンク誘導のみ)
  - OBS シーンコレクション (`.json`) / TouchDesigner `.toe` ファイルの参考配布 (親要求定義書 9 節「今後の検討事項」、v0.1.0 では README のテキスト手順のみ)
  - プレゼンテーション動画、紹介 PV、ロゴ、スクリーンショットのマーケティング用途編集 (必要に応じて README にスクリーンショットを添付するのは可、ただし必須化しない。親要求定義書 FR-12 ノート)
  - macOS / Linux / Android / iOS 向けの受信側手順 (対応プラットフォーム Windows に限定)
  - 非対応受信アプリ (Resolume, MadMapper, vvvv, Notch 等) の詳細手順 (README では「動作するが保証対象外」として簡潔に言及するに留める)
  - サンプル内で新規の Runtime API を導入する行為 (サンプルは既存公開 API のみを利用する)
  - 自動テスト / CI 設定 (`.github/workflows` 等) の整備
  - 将来バージョン (0.2.0 以降) の CHANGELOG エントリ
- **Adjacent expectations**:
  - `package-foundation` spec が `README.md` / `CHANGELOG.md` / `LICENSE` のスケルトン (Req 9) および MIT ライセンス方針 (D-8) を整備済みである
  - `entry-point-facade` spec が `Runtime/Prefabs/RuntimeDisplaySelector.prefab` (仮) を UPM パッケージ内に配布済みであり、サンプルシーンから参照可能である (entry-point-facade Req 2)
  - `display-info-provider` spec の R-C (DPI 非 aware 環境で仮想化された解像度が返る警告) が FAQ に落とし込まれることを期待している
  - `assignment-persistence` spec の R-A (`StreamingAssets` 書き込み失敗時の `persistentDataPath` 切替)、R-C (兄弟 Camera インデックス揺れ時の手編集ガイド) が FAQ / Troubleshooting に落とし込まれることを期待している
  - `spout-sender-integration` spec の D-7 (センダー名衝突は検知しない、確認は受信側アプリ) が Troubleshooting に落とし込まれることを期待している
  - `spout-sender-integration` spec の Req 8 (R8G8B8A8 UNorm / アルファ扱い、Alpha Output 推奨構成) が README の「解像度・色空間・アルファ扱い注意」節に落とし込まれることを期待している
  - `display-assignment` spec の Req 9 (CameraPath 規則: DontDestroyOnLoad / 加算シーン / 兄弟インデックス) が FAQ の「兄弟 Camera インデックス揺れ時の手編集方法」で参照されることを期待している
  - Unity Package Manager の Samples 機構 (`Samples~/` ディレクトリおよび `package.json` `samples` 配列) が v0.1.0 の対応 Unity 6.3 で正しく機能する (Unity 公式仕様に準拠)
  - ユーザーの受信環境として OBS Studio 本体 (v30 系以降想定) と obs-spout2-plugin v1.9.0 以上、および TouchDesigner 公式ビルド (2023 系以降想定) が別途入手可能である (本パッケージは配布しない)

## Open Questions and Decisions (Dig)

以下は上流 6 spec および親要求定義書 (FR-12 / FR-17 / FR-18 / 6.5 / 9 節) から自然に導出できる決定を先行して pin し、ユーザーによる検証のみで dig フェーズを短縮するための初期決定表である。各決定はユーザー承認時に修正・追加可能。

| ID | トピック | 決定 | 根拠 | リスク |
| --- | --- | --- | --- | --- |
| D-1 | サンプル配布機構 | UPM Samples 機構を採用し、サンプル一式を `Samples~/` ディレクトリ (末尾チルダ) 配下に配置する。`Samples/` ではなく `Samples~/` とすることで Unity の自動インポートから隠蔽し、利用者が Package Manager UI から明示的に「Import into Project」した場合のみ `Assets/Samples/com.hidano.runtime-display-selector/{version}/{sample-name}/` に展開される運用とする | Unity 公式 UPM 仕様。`Samples~/` は UPM 標準で、明示 import によりプロジェクトが肥大化しない。利用者が必要なサンプルだけを取り込める | 低 |
| D-2 | サンプル数と分類 | 3 サンプルを配布: (1) `Minimal` (Camera 1 + Display 0 アサイン)、(2) `SplitView` (複数 Camera + ViewportRect 分割、FR-06 デモ)、(3) `RuntimeSwitching` (API 呼び出しによる動的アサイン変更、FR-02 / FR-03 / FR-05 デモ) | 親要求定義書 FR-12 の「推奨するサンプル内容」と 1:1 に対応。3 つに絞ることでメンテナンス負荷を抑えつつ、Facade + Inspector ワークフロー (1, 2) と API ワークフロー (3) の両パスを示せる | 低 |
| D-3 | `package.json` `samples` 配列宣言 | 各サンプルにつき `displayName` と `path` を `samples` 配列に 1 エントリずつ明示する。`path` は `Samples~/{SampleDir}` 形式、`displayName` は英数字 + 空白の可読名 (例: `"Minimal Display Assignment"`, `"Split View (Multiple Cameras)"`, `"Runtime Switching (API)"`)。`description` フィールドも各エントリに付与 | Unity UPM 仕様準拠。`displayName` は Package Manager UI で利用者が選択する際の識別子となる | 低 |
| D-4 | サンプル内 Prefab / アセット依存 | 各サンプルは `entry-point-facade` spec の Prefab (`Runtime/Prefabs/RuntimeDisplaySelector.prefab`、entry-point-facade D-2) を UPM パッケージ経由で直接参照する。サンプル内で Prefab を重複配布しない | 親要求定義書 FR-12 「Prefab を配置した Minimal シーン」と整合。Prefab の唯一の正本は entry-point-facade spec が配布する `Runtime/Prefabs/` 配下であり、サンプルはシーン `.unity` ファイル内にその Prefab インスタンスを含むのみ | 低 |
| D-5 | サンプル 3 のスクリプト実装方針 | `RuntimeDisplaySelector.Current` (entry-point-facade Req 4) を介してアクセスし、`AssignCamera(Camera, int, Rect?)` / `UnassignDisplay(int)` / `SaveAssignments(...)` / `RestoreAssignments(...)` (entry-point-facade Req 7.6) をキー入力 (またはタイマー) でトリガーするシンプルな MonoBehaviour スクリプトを提供する。UI (uGUI / UI Toolkit) は利用しない | サンプルを読みやすく保つため。UI フレームワークに依存するとサンプルの本質 (API 呼び出しパターン) が見えにくくなる。キー入力ベースなら任意の Camera / Display 構成で即試せる | 低 |
| D-6 | サンプル専用 README | 各サンプルディレクトリ (`Samples~/{SampleDir}/`) 直下に `README.md` を 1 件ずつ配置し、サンプルの目的・実行手順・想定 Display 数・確認ポイントを記述する | 各サンプルが Package Manager UI で個別に import される設計上、パッケージルート README だけでは文脈が伝わりにくい。サンプル単位の自己完結ドキュメントが親切 | 低 |
| D-7 | スクリーンショット / 画像の扱い | パッケージルート README にスクリーンショットや図を含めることは任意とし、本 spec の必須要件には含めない (親要求定義書 FR-12 ノート「画面キャプチャは任意」)。レイヤ構成図は ASCII アート (親要求定義書 4.4 から流用) または外部 SVG リンクに留める | 初版では文章ベースで要件を満たし、画像アセット管理の運用負担を後回しにする。スクリーンショットは将来追加可能 | 低 |
| D-8 | ドキュメント言語 | README.md / CHANGELOG.md / 各サンプル README はすべて日本語で記述する (`spec.json.language = "ja"` に従う)。ただしコード例 / ファイルパス / API 名 / CLI コマンドは英数字表記のまま保持する | プロジェクトの開発指針 (日本語コンテンツ) と整合。英語版 README は将来要件として残す (D-15) | 中: 国際展開を将来検討する際に英語版を追加する必要がある |
| D-9 | OBS Studio 受信手順の pin バージョン | `obs-spout2-plugin` v1.9.0 以上を前提とする。OBS Studio 本体のバージョンは v30 系以降を推奨 (明示的な下限は設けず、「obs-spout2-plugin v1.9.0+ が要求する OBS Studio バージョン」に従う旨を記載) | 親要求定義書 FR-17 で「v1.9.0 時点で確認」と記載済み。本体バージョンを過度に pin すると現場運用で古い OBS が使えなくなる | 低 |
| D-10 | TouchDesigner 受信手順の pin バージョン | TouchDesigner 2023 系以降を推奨 (明示的な下限は設けず、「Spout In TOP が正式対応する任意のビルド」で動作する旨を記載) | Spout In TOP は長期にわたって TouchDesigner 標準機能として存在。バージョンを過度に pin する必要性は低い | 低 |
| D-11 | CHANGELOG.md のフォーマット | `Keep a Changelog` 形式を採用 (package-foundation Req 9.4 と整合)。セクションは `Added` / `Changed` / `Fixed` / `Removed` / `Deprecated` / `Security` の標準順。日付は ISO 8601 (`YYYY-MM-DD`) | package-foundation Req 9.4 で既定の形式。一般的で Git diff / 外部ツールとの親和性が高い | 低 |
| D-12 | CHANGELOG.md 0.1.0 初版の記述粒度 | 各 spec 単位で `Added` セクションに箇条書きエントリを 1 〜 3 件ずつ記載する (例: `"ディスプレイ情報取得 API (`IDisplayInfoProvider`) を Win32 API ベースで実装"` 等)。過度に細かい内部実装の列挙は避け、親要求定義書 FR-xx 粒度での機能単位の列挙とする。バージョン日付は Release 確定時に差し替える前提で、暫定値は本 spec 完了時点で未定 (リリースコミット時に確定) | 利用者が 0.1.0 で何が利用可能かを一目で把握できる粒度が望ましい。内部詳細は XML doc / 元 spec に委譲する | 低 |
| D-13 | FAQ / Troubleshooting の章構成 | README 末尾に「FAQ / Troubleshooting」章を 1 つ設け、以下 4 項目を最小セットとして掲載する: (1) StreamingAssets 書き込み失敗時に `persistentDataPath` へ切り替える手順 (assignment-persistence R-A / FR-09)、(2) DPI 非 aware 環境で解像度が想定と異なる場合の対処 (display-info-provider R-C / D-4)、(3) 兄弟 Camera が動的増減する環境で JSON の `CameraPath` を手編集する手順 (assignment-persistence R-C / display-assignment Req 9.4)、(4) センダー名衝突が疑われる場合の受信側アプリでの確認方法 (spout-sender-integration D-7) | 上流 spec で "flagged for design phase" / "R-*" として残されたリスクをドキュメント側で補償する責務を本 spec が引き受ける | 中: 上流 spec の R-* が実装フェーズで追加 / 削除された場合、本 spec の FAQ も追随更新が必要 |
| D-14 | Git URL インストール手順の書式 | README の「Installation」節で 2 通りを案内する: (a) Unity Package Manager 「Add package from git URL」経由で `https://github.com/hidano/RuntimeDisplaySelector.git?path=RuntimeDisplaySelector/Packages/com.hidano.runtime-display-selector` (package-foundation D-1 / D-4 に従った `?path=` 指定を明示)、(b) `Packages/manifest.json` への直接記述例。オプションとして `#{tag}` や `#{commit}` による pinning 例も併記。**v0.1.0 時点は repo owner を `hidano` (仮) で埋めて配布し、リリースコミット時に実際の GitHub ユーザー名 / リポジトリ名で上書きする運用** (ユーザー指示) | package-foundation D-4 で pin されたリポジトリ構造 (`RuntimeDisplaySelector/` サブディレクトリ配下が Unity プロジェクトルート) を利用者が正しく Git URL 化できるようにするため。抽象的プレースホルダ (`<owner>/<repo>`) ではなく実名に近い仮値を埋めることで、spec レビュー時にも機能する Git URL として読める | 中: リリース時に `hidano` / `RuntimeDisplaySelector` を実名で grep 置換する運用を CHANGELOG / README 両方で徹底する必要がある |
| D-15 | 英語版 README / ドキュメントの提供 | v0.1.0 では日本語版のみを提供し、英語版は将来要件として保留する。README 冒頭に「This package is currently documented in Japanese only.」の一文を英語で添えて非日本語圏の利用者に状況を明示する | 親要求定義書および本 spec の一次言語が日本語であり、翻訳メンテナンスコストを初版では背負わない | 中: OSS 公開時の国際認知度に影響する可能性があるが、v0.1.x マイナーリリースでの追加で補える |
| D-16 | サンプルのシーン保存形式 | Unity の標準 `.unity` シーンファイル形式 (YAML) で保存する。バイナリ形式は採用しない | Git diff / merge がテキストで可能な YAML 形式が UPM サンプル配布の標準 | 低 |
| D-17 | サンプル内 Camera / RenderTexture 構成 | サンプル 1 (Minimal): `Camera` 1 つ (Main Camera、既定 tag)。サンプル 2 (SplitView): `Camera` を最低 2 つ (A: 左半分, B: 右半分。必要に応じて 4 分割版も追加可)、両者を同じ Display 0 にアサイン (FR-06)。サンプル 3 (RuntimeSwitching): `Camera` 2 つ (A, B) を異なる Display 0 / 1 にアサイン、キー入力で入れ替え | 親要求定義書 FR-06 の分割例 (`Rect(0,0,0.5,1)` + `Rect(0.5,0,0.5,1)`) と整合。Display 数が 1 しかない環境でもサンプル 1 のみなら動作確認可能 | 低 |
| D-18 | ライセンスファイルの位置 | package-foundation Req 9.6 / D-8 で既に `LICENSE` がパッケージルート配置済みであることを前提とし、本 spec では `LICENSE` ファイルを追加定義しない。README のライセンス節はこの `LICENSE` ファイルを参照する形で短く記述する | 重複定義を避け、package-foundation と責務を分離 | 低 |
| D-19 | 受信側アプリ対応範囲の段階表現 | README 「対応受信アプリ」節では (a) 動作保証対象: OBS Studio + obs-spout2-plugin / TouchDesigner、(b) 動作保証対象外だが利用可能: Resolume / MadMapper / vvvv / Notch 等、の 2 段階で明示する (親要求定義書 FR-17 と整合) | 「保証対象」と「動作するが保証外」の境界を利用者に誤認させない。サポート問い合わせの期待値管理 | 低 |
| D-20 | サンプル 3 の永続化デモ範囲 | サンプル 3 にはランタイム API 呼び出し例として `SaveAssignments` / `RestoreAssignments` の簡易デモも含める (キー入力トリガー)。ただし JSON 手編集や `persistentDataPath` 切替は FAQ 側で説明し、サンプルコードには含めない | API 使用パターンをサンプルで見せ、運用ドキュメントは FAQ に集約するという責務分離 | 低 |

## Requirements

### Requirement 1: UPM Samples 機構によるサンプル配布基盤
**Objective:** As a 本パッケージを UPM 経由で導入する Unity 開発者, I want Unity Package Manager UI から個別に import 可能なサンプル一式が同梱されていること, so that プロジェクトに不要なサンプルを展開することなく、必要な動作確認用アセットだけを取り込める (FR-12)。

#### Acceptance Criteria
1. The Samples and Docs shall place all sample assets under a `Samples~/` directory (末尾チルダ付き) at the package root of `com.hidano.runtime-display-selector` so that Unity は当該ディレクトリを自動 import 対象から除外する (see D-1).
2. The Samples and Docs shall not ship any sample asset outside the `Samples~/` directory (例: `Runtime/Samples/` や `Assets/` 配下には配置しない) so that UPM パッケージとしての Runtime / Editor アセンブリへ混入しない.
3. The Samples and Docs shall declare a `samples` array in `package.json` at the package root so that Unity Package Manager UI が サンプル一覧を 「Samples」 タブに表示する (see D-3).
4. When Unity Package Manager UI から「Import into Project」が実行される, the Samples and Docs shall allow the target sample to be extracted under `Assets/Samples/com.hidano.runtime-display-selector/{version}/{SampleDir}/` following Unity の UPM 標準展開パス (see D-1).
5. The Samples and Docs shall structure each sample として self-contained ディレクトリ (`Samples~/{SampleDir}/`) whose contents include only the files strictly necessary for that sample (シーン、スクリプト、サンプル専用 README、任意の meta ファイル等).
6. The Samples and Docs shall not bundle redundant copies of the `entry-point-facade` Prefab within the `Samples~/` directory; サンプルシーンは UPM パッケージの `Runtime/Prefabs/RuntimeDisplaySelector.prefab` (entry-point-facade D-2) を参照することで正本の Prefab を共有する (see D-4).
7. If Unity Package Manager が `Samples~/` ディレクトリ内のアセットを自動 import してしまう挙動が発生した場合, then the Samples and Docs shall be considered non-conforming and shall be rejected in review (`Samples~/` の隠蔽仕様が機能していないことを意味するため).

### Requirement 2: サンプル 1 — Minimal シーン (FR-12)
**Objective:** As a 初めて本パッケージを試す Unity 開発者, I want Camera を 1 つだけ論理ディスプレイ 0 にアサインする最小サンプルシーン, so that エントリポイント Prefab 配置 + Inspector 初期アサイン値の設定だけで Spout 送出が成立する最小動作を即座に確認できる (FR-12)。

#### Acceptance Criteria
1. The Samples and Docs shall provide a sample directory named `Samples~/Minimal/` (正式名は設計フェーズで確定、以降の要件では `Minimal` として参照する) that contains a Unity シーンファイル (`.unity`, YAML 形式) demonstrating 最小動作構成 (see D-2, D-16, D-17).
2. The Minimal サンプルシーン shall contain an `RuntimeDisplaySelector` Prefab インスタンス (entry-point-facade D-2) configured with `InitialAssignments` の 1 エントリ: `camera = Main Camera`, `displayIndex = 0`, `useViewportRect = false` (entry-point-facade Req 9.2 と整合).
3. The Minimal サンプルシーン shall contain a `Camera` GameObject (Main Camera) with 基本的な Skybox またはテスト用シーン要素 (例: Cube / Light) を配置 so that 動作確認時に送出映像が黒ではなく視覚的に識別可能である.
4. The Minimal サンプルシーン shall not require additional user setup beyond (a) シーンを開く、(b) 受信側アプリ (OBS / TouchDesigner) でセンダー `RuntimeDisplaySelector_Display_0` を選択する、の 2 ステップで Spout 受信が成立する構成とする.
5. The Samples and Docs shall place a sample README (仮称 `Samples~/Minimal/README.md`, 正式名は設計フェーズで確定) in the Minimal sample directory which describes: (a) サンプルの目的、(b) 実行手順 (シーンを開く → Play Mode → 受信側アプリで確認)、(c) 想定 Display 数 (最小 1)、(d) 確認ポイント (センダー名・送出フォーマット等) (see D-6).
6. The Minimal サンプル shall be declared in `package.json` の `samples` 配列に 1 エントリとして、`displayName` に可読名 (例: `"Minimal Display Assignment"`)、`path` に `Samples~/Minimal` を含める (see D-3).
7. The Minimal サンプル shall not include any code that introduces a new Runtime public API を (既存 `Hidano.RuntimeDisplaySelector` 名前空間の公開 API のみを利用する、see Out of scope).

### Requirement 3: サンプル 2 — 分割表示シーン (FR-06 / FR-12)
**Objective:** As a FR-06 の ViewportRect 分割表示を試したい Unity 開発者, I want 複数 Camera を同一論理ディスプレイに ViewportRect 分割でアサインするサンプルシーン, so that 1 つの Spout センダー出力内に 2 画面合成される動作をシーン単体で確認できる (FR-06, FR-12)。

#### Acceptance Criteria
1. The Samples and Docs shall provide a sample directory named `Samples~/SplitView/` (仮称、正式名は設計フェーズで確定) that contains a Unity シーンファイル demonstrating ViewportRect 分割表示構成 (see D-2, D-17).
2. The SplitView サンプルシーン shall contain an `RuntimeDisplaySelector` Prefab インスタンス whose `InitialAssignments` includes at least 2 entries with (a) `camera = Camera A`, `displayIndex = 0`, `useViewportRect = true`, `viewportRect = Rect(0, 0, 0.5, 1)`, (b) `camera = Camera B`, `displayIndex = 0`, `useViewportRect = true`, `viewportRect = Rect(0.5, 0, 0.5, 1)` (親要求定義書 FR-06 の例と整合).
3. The SplitView サンプルシーン shall contain 2 (or more) `Camera` GameObjects 互いに異なる視点 / 背景色で区別可能な構成 (例: Camera A は青背景、Camera B は赤背景) so that 分割結果が視覚的に左右で区別できる.
4. The SplitView サンプルシーン shall demonstrate that 同一論理ディスプレイ番号 (`Display 0`) に 2 Camera が ViewportRect 分割でアサインされ、単一の Spout センダー `RuntimeDisplaySelector_Display_0` から左右合成映像が送出される動作 (親要求定義書 FR-05 / FR-06 と整合).
5. The Samples and Docs shall place a sample README (仮称 `Samples~/SplitView/README.md`) in the SplitView sample directory which describes: (a) サンプルの目的 (FR-06 分割表示デモ)、(b) 実行手順、(c) 想定 Display 数 (最小 1)、(d) 分割構成の変更手順 (Inspector 上で `InitialAssignments.viewportRect` を編集) (see D-6).
6. The SplitView サンプル shall be declared in `package.json` の `samples` 配列に 1 エントリとして、`displayName` に可読名 (例: `"Split View (Multiple Cameras)"`) と `path` に `Samples~/SplitView` を含める (see D-3).
7. The SplitView サンプル shall document (シーン / サンプル README 上で) that Camera モードで同一 Camera を複数論理番号にミラー送出しつつ分割を併用する構成は成立しない旨 (`display-assignment` Req 4.7 / Req 7.7 の注意) を一言言及する.

### Requirement 4: サンプル 3 — ランタイム切替スクリプト (FR-02 / FR-03 / FR-05 / FR-12)
**Objective:** As a API 呼び出しによる動的アサイン変更のパターンを学びたい Unity 開発者, I want キー入力トリガーで `AssignCamera` / `UnassignDisplay` / `SaveAssignments` / `RestoreAssignments` を呼び出すサンプルスクリプト, so that `RuntimeDisplaySelector.Current` 経由での API 呼び出し方法と Save / Restore の実行タイミングを具体例から理解できる (FR-02 / FR-03 / FR-05)。

#### Acceptance Criteria
1. The Samples and Docs shall provide a sample directory named `Samples~/RuntimeSwitching/` (仮称、正式名は設計フェーズで確定) that contains a Unity シーンファイル および 動作スクリプト (C# MonoBehaviour) demonstrating API 呼び出しによるアサイン変更 (see D-2, D-5, D-17).
2. The RuntimeSwitching サンプルシーン shall contain an `RuntimeDisplaySelector` Prefab インスタンス and 2 以上の `Camera` GameObjects (A, B) configured with 初期状態として `Camera A → Display 0`, `Camera B → Display 1` (Display 数 2 以上の環境でフル動作する前提。Display 1 が存在しない場合は後述の切替時に `InvalidDisplayIndexException` が警告ログに出る形で安全にフォールバック).
3. The RuntimeSwitching サンプル shall include a MonoBehaviour スクリプト (仮称 `RuntimeSwitchingDemo`) which uses `RuntimeDisplaySelector.Current` (entry-point-facade Req 4) to invoke API 呼び出し on キー入力: 少なくとも以下 4 操作をキー 1 つずつに割り当てる: (a) `AssignCamera(cameraA, 1, null)` (A を Display 1 に移動、FR-02)、(b) `AssignCamera(cameraB, 0, null)` (B を Display 0 に移動、FR-02)、(c) `UnassignDisplay(0)` および `UnassignDisplay(1)` (アサイン解除、FR-05)、(d) `SaveAssignments(null)` / `RestoreAssignments(null)` (永続化デモ、FR-07 / FR-08) (see D-5, D-20).
4. The RuntimeSwitching サンプル shall use only 公開 API (`Hidano.RuntimeDisplaySelector` 名前空間の public メンバ) そして Unity 標準型 に限定し、サンプル固有の新規 Runtime 公開 API を導入しない.
5. The RuntimeSwitching サンプル shall not use uGUI / UI Toolkit / TextMeshPro for 操作 UI (キー入力ベースのみで完結、see D-5).
6. The Samples and Docs shall place a sample README (仮称 `Samples~/RuntimeSwitching/README.md`) in the RuntimeSwitching sample directory which describes: (a) サンプルの目的、(b) 実行手順、(c) 各キー操作の対応 (キー → API 呼び出しの対応表)、(d) 想定 Display 数 (最小 2 推奨、1 でも一部動作は確認可能)、(e) Save / Restore JSON ファイルのパス (既定 `StreamingAssets/runtime-display-selector.json`) (see D-6, D-20).
7. The RuntimeSwitching サンプル shall be declared in `package.json` の `samples` 配列に 1 エントリとして、`displayName` に可読名 (例: `"Runtime Switching (API)"`) と `path` に `Samples~/RuntimeSwitching` を含める (see D-3).

### Requirement 5: `package.json` の `samples` 配列宣言
**Objective:** As a Package Manager UI からサンプルを選択的に import したい Unity 開発者, I want `package.json` に各サンプルが明示的に宣言されていること, so that Unity Package Manager の「Samples」タブに 3 サンプルが可読名で表示され、個別に import 可能になる (UPM 仕様準拠)。

#### Acceptance Criteria
1. The Samples and Docs shall add a top-level `samples` array to the existing `package.json` (package-foundation Req 1 が提供済み) at the package root of `com.hidano.runtime-display-selector` (see D-3).
2. The `samples` array shall contain exactly 3 エントリ corresponding to Requirement 2 (Minimal)、Requirement 3 (SplitView)、Requirement 4 (RuntimeSwitching) そしてそれ以外のサンプルを含めない (v0.1.0 スコープ).
3. Each entry in the `samples` array shall include `displayName` (可読名、英数字 + 空白、例: `"Minimal Display Assignment"`)、`description` (1 〜 2 文の短い説明、日本語または英語)、`path` (`Samples~/{SampleDir}` 形式) を minimum フィールドセットとして持つ (see D-3, D-8).
4. Each `path` value shall reference an existing directory under `Samples~/` at the package root (e.g., `"Samples~/Minimal"`, `"Samples~/SplitView"`, `"Samples~/RuntimeSwitching"`) そして 当該ディレクトリには対応するサンプルシーン / スクリプトが実在する.
5. If `package.json` が `samples` 配列以外の既存フィールド (`name`, `version`, `unity`, `dependencies` 等、package-foundation Req 1) を持たない、または本 spec での追加が原因で破壊される, then the Samples and Docs shall be considered non-conforming and shall be rejected in review (package-foundation Req 1 との互換性維持は前提).
6. The `samples` 配列のエントリ順 shall match the 実行難度順 (Minimal → SplitView → RuntimeSwitching) so that Package Manager UI に表示される順序が初学者向けから高度利用者向けへ自然に並ぶ.

### Requirement 6: パッケージルート README — パッケージ概要とインストール (FR-18 / 6.5)
**Objective:** As a 本パッケージを初めて見る Unity 開発者, I want README の冒頭でパッケージ目的・対応環境・インストール手順を把握できること, so that Keijiro scoped registry と Git URL の両経路で迷わず導入し、Unity 6.3 / Windows 環境の前提を理解できる (FR-18, 6.5)。

#### Acceptance Criteria
1. The Samples and Docs shall expand the existing `README.md` (package-foundation Req 9.1 が提供済みのスケルトン) at the package root to include a 概要節 that states (a) パッケージ名 (`com.hidano.runtime-display-selector`), (b) 目的 (ランタイムでの Camera / RenderTexture → 論理ディスプレイ番号アサインおよび Spout 送出), (c) 対応 Unity バージョン (6.3 / URP), (d) 対応プラットフォーム (Windows x86 / x64 Standalone + Unity Editor Play Mode) (6.1 準拠).
2. The `README.md` shall include a dedicated「インストール (Installation)」章 that describes Keijiro scoped registry 追加手順 (`https://registry.npmjs.com`, scope `jp.keijiro`) and `Packages/manifest.json` への記述例 を掲載する (FR-14 / 6.5 / package-foundation Req 9.2 の具体化).
3. The `README.md` shall include Git URL インストール手順を「インストール」章で案内し、`?path=RuntimeDisplaySelector/Packages/com.hidano.runtime-display-selector` を付与する形式の URL を少なくとも 1 例記載する (package-foundation D-1 / D-4、see D-14).
4. The `README.md` shall include a `Packages/manifest.json` への直接記述例 (`"com.hidano.runtime-display-selector": "https://github.com/hidano/RuntimeDisplaySelector.git?path=RuntimeDisplaySelector/Packages/com.hidano.runtime-display-selector"` 形式) as an alternative installation method (see D-14).
5. Where the repository owner / name is not finalized at spec 時点, the Samples and Docs shall use 仮置き実名 `hidano/RuntimeDisplaySelector` in README instructions (see D-14). リリース前に公開リポジトリ URL が確定次第、grep 置換で実値へ上書きする運用を明示する.
6. The `README.md` shall include a 依存関係節 which lists (a) `com.unity.render-pipelines.universal` (URP), (b) `jp.keijiro.klak.spout` 2.0.6 以上 (Keijiro scoped registry 経由), (c) `com.unity.nuget.newtonsoft-json` 3.2.1 以上 (Unity 公式) の 3 つを明示する (package-foundation Req 1.4 〜 Req 1.6 / D-2 / D-5 と整合).
7. The `README.md` shall state that 本パッケージは MIT License (package-foundation D-8 / Req 9.6 / Req 9.8) で配布される旨を明記し、詳細は package root の `LICENSE` ファイルを参照する旨を記述する (see D-18).
8. The Samples and Docs shall treat `hidano/RuntimeDisplaySelector` as 仮置き実名であり、公開リポジトリ URL 確定後に grep 置換で実値へ上書きする必要がある旨を spec ドキュメントおよびリリースチェックリスト (`CHANGELOG.md` 等) に明記する (see D-14).
9. Where the English 話者向けに最低限の状況案内を含める場合, the Samples and Docs shall include a 1 文の英語ステートメント `"This package is currently documented in Japanese only."` at the top of the README so that 非日本語圏の利用者にドキュメント言語状況が伝わる (see D-15).

### Requirement 7: パッケージルート README — 受信側セットアップ章 (FR-17 / FR-18)
**Objective:** As an OBS Studio または TouchDesigner で Spout センダーを受信したい運用者, I want 各受信アプリのセットアップ手順が README に整備されていること, so that 親要求定義書 FR-18 の 5 項目 (プラグイン情報・センダー名指定・全画面出力・複数ディスプレイ構成例・色空間/アルファ注意) を本 README だけで完結して参照できる。

#### Acceptance Criteria
1. The `README.md` shall include a dedicated「受信側アプリケーションのセットアップ」章 that covers 2 official receivers: (a) OBS Studio + `Off-World-Live/obs-spout2-plugin`, (b) TouchDesigner (親要求定義書 FR-17 と整合).
2. The OBS Studio セクション shall describe (a) 必要なプラグイン (`obs-spout2-plugin` v1.9.0 以上、公式配布 URL リンクを含む、see D-9), (b) センダー選択手順 (ソースに `Spout2 Capture` を追加し、本パッケージ既定センダー名 `RuntimeDisplaySelector_Display_{index}` を選択), (c) 特定ディスプレイへの全画面出力手順 (プレビューを右クリック → 「全画面プロジェクタ」 → 対象ディスプレイ選択), (d) 配信・録画との統合可否の短いノート (FR-17 と整合).
3. The TouchDesigner セクション shall describe (a) Spout In TOP の追加手順 (`Sender Name` プロパティへ `RuntimeDisplaySelector_Display_{index}` を設定), (b) Perform モードの有効化手順と対象ディスプレイ指定手順, (c) 複数センダー受信時のレイヤ合成 / Projection Mapping ユースケースへの簡潔な言及, (d) 推奨バージョン (2023 系以降、see D-10).
4. The 受信側セットアップ章 shall include a「複数ディスプレイ運用時の推奨シーン構成例」サブセクション that shows at least 1 の構成例 (例: Unity 側で Display 0 / 1 / 2 を送出 → OBS で 3 インスタンス or TouchDesigner で 3 つの Spout In TOP を受信 → それぞれ物理ディスプレイ 1 / 2 / 3 に全画面プロジェクタで出力) (FR-18 準拠).
5. The 受信側セットアップ章 shall include a「解像度・色空間・アルファ扱い」サブセクション which notes: (a) 送信フォーマットは R8G8B8A8 UNorm 固定 (`spout-sender-integration` Req 8.1), (b) HDR / 10bit 以上は非対応 (`spout-sender-integration` Req 8.1 / 8.2), (c) アルファ出力が必要な場合は Texture モード + URP Alpha Output の組み合わせを推奨 (`spout-sender-integration` Req 8.3), (d) 受信側アプリでの色空間設定 (sRGB 前提) の注意喚起 を含める.
6. The 受信側セットアップ章 shall state in a clear note that 受信側アプリのディスプレイ割り当て設定 (どのセンダーをどの物理ディスプレイに出すか) は本パッケージの管理範囲外であり、受信側アプリのシーン / 設定もセットで管理する必要がある旨 (親要求定義書 7 節「制約事項と既知の注意点」と整合) を明記する.
7. The 受信側セットアップ章 shall list 非保証だが動作可能な 他 Spout 対応受信アプリ (Resolume / MadMapper / vvvv / Notch 等) を「動作保証対象外」節として短く列挙する (see D-19、親要求定義書 FR-17 と整合).
8. The Samples and Docs shall not ship OBS シーンコレクション (`.json`) or TouchDesigner `.toe` ファイルを v0.1.0 の範囲で (親要求定義書 9 節「今後の検討事項」の対象、see Out of scope).

### Requirement 8: パッケージルート README — FAQ / Troubleshooting (上流 R-* の補償)
**Objective:** As a 現場運用で書き込み失敗 / DPI 非 aware / 兄弟 Camera インデックス揺れ / センダー名衝突に遭遇した運用者, I want README 末尾の FAQ / Troubleshooting 章でそれぞれの対処手順を参照できること, so that 上流 spec で "flagged for design phase" / "R-*" として残されたリスクがドキュメント側で補償され、運用者が迷わず解決できる。

#### Acceptance Criteria
1. The `README.md` shall include a dedicated「FAQ / Troubleshooting」章 at the end of the document that covers 最低 4 項目 (see D-13) そして以下の Acceptance Criteria で指定される内容を含む.
2. If 利用者が `StreamingAssets` 配下への書き込みに失敗する状況 (インストール先のパーミッション制約等) に遭遇する, then the FAQ / Troubleshooting shall describe (a) 失敗が発生する代表ケース (例: Program Files 配下インストール), (b) `Application.persistentDataPath` 配下への切替手順 (Facade Inspector の `AssignmentFilePath` に絶対パスを設定、または API 呼び出し時に引数で渡す), (c) `assignment-persistence` Req 3.2 / D-4 / FR-09 を参照する形で詳細ポインタを示す (see D-13 項目 (1)、`assignment-persistence` R-A).
3. If 利用者の Unity プロセスが per-monitor DPI aware でない環境で `DisplayInfo.Width/Height` に仮想化された値 (物理解像度と異なる値) が返る状況に遭遇する, then the FAQ / Troubleshooting shall describe (a) 症状 (例: FHD パネルに 4K DSR を設定しているのに Width=1920 が返る), (b) `display-info-provider` Req 4 / D-3 / D-4 に基づく前提 (per-monitor DPI aware が前提、本パッケージは DPI awareness を変更しない), (c) Unity プロジェクト設定 (Player Settings → Resolution and Presentation → DPI 関連オプション) の確認手順 or マニフェスト編集案内 (`display-info-provider` R-C が示唆する対処) を案内する (see D-13 項目 (2)、`display-info-provider` R-C).
4. If 動的に生成される兄弟 Camera がある環境で保存時と復元時の兄弟インデックスが乖離し JSON 復元で対象 Camera が見つからずスキップされる状況に遭遇する, then the FAQ / Troubleshooting shall describe (a) 症状 (例: `Debug.LogWarning` に「対応する Camera が見つからない CameraPath: ...」が出る), (b) `display-assignment` Req 9.4 の兄弟インデックス規則 (`name[idx]` 形式、0 始まり) の再掲, (c) 該当 JSON ファイル (`StreamingAssets/runtime-display-selector.json` 既定) の手編集例 (`CameraPath` フィールドを実際のシーン状態に合わせて修正する 1 〜 2 行の具体例), (d) `display-assignment` Req 9.7 / `assignment-persistence` R-C を参照する形で詳細ポインタを示す (see D-13 項目 (3)、`assignment-persistence` R-C).
5. If 利用者が 他の Unity アプリケーションまたは他プロセスとの間で Spout センダー名衝突が疑われる状況に遭遇する, then the FAQ / Troubleshooting shall describe (a) 本パッケージは別プロセスとのセンダー名衝突を検知しない方針 (`spout-sender-integration` D-7) の前提, (b) 受信側アプリ (OBS の Spout2 Capture ソース一覧 / TouchDesigner の Spout In TOP のセンダー候補一覧) で稼働中のセンダー名を確認する手順, (c) 衝突回避のための `SenderNamingPolicy` プリフィックス上書き手順 (Facade Inspector またはコードで `SenderNamingPolicy` プロパティを変更、FR-04 / `package-foundation` Req 8 / `entry-point-facade` Req 7.2) を案内する (see D-13 項目 (4)、`spout-sender-integration` D-7).
6. The FAQ / Troubleshooting 章 shall format each 項目 as (a) 症状 / 状況、(b) 原因、(c) 対処手順、(d) 関連する上流 spec / 要件への参照 (例: `assignment-persistence` R-A, `display-assignment` Req 9.4) の 4 要素を最低セットとして持つ (see D-13).
7. The FAQ / Troubleshooting 章 shall not include 未確定の情報 (例: 将来バージョンで対応予定の項目、検証未了の回避策) without clearly marking them as such (例: 「将来要件」「未検証の参考情報」と明記する).

### Requirement 9: 各サンプル専用 README
**Objective:** As a Package Manager UI から個別サンプルを import した Unity 開発者, I want 各サンプルディレクトリに自己完結した README が同梱されていること, so that パッケージルート README に戻らずに当該サンプルの目的・実行手順・確認ポイントを把握できる。

#### Acceptance Criteria
1. The Samples and Docs shall place a `README.md` file in each of the 3 sample directories (`Samples~/Minimal/`, `Samples~/SplitView/`, `Samples~/RuntimeSwitching/`) so that each sample ships 自己完結したドキュメントを持つ (see D-6).
2. Each sample README shall include 最低 4 節: (a) サンプルの目的 (1 〜 2 文で簡潔に), (b) 実行手順 (Play Mode に入るまでの操作、想定される動作、受信側アプリでの確認方法を手順化), (c) 想定 Display 数 (Minimal は 1、SplitView は 1、RuntimeSwitching は 2 推奨), (d) 関連する親要求定義書 FR-xx / spec 要件への参照 (Minimal: FR-02 / FR-12、SplitView: FR-06 / FR-12、RuntimeSwitching: FR-02 / FR-03 / FR-05 / FR-07 / FR-08).
3. The RuntimeSwitching サンプル README shall additionally include キー操作とAPI呼び出しの対応表 (少なくとも 4 キー、Requirement 4.3 の a / b / c / d に対応) so that 利用者がスクリプトを読まなくてもキー操作で何が起こるかを把握できる (see D-5, D-20).
4. Each sample README shall describe 「前提条件」として本パッケージが正しくインストールされていること、および `entry-point-facade` の Prefab (`Runtime/Prefabs/RuntimeDisplaySelector.prefab`) が UPM 経由で解決されていることを明記する (see D-4).
5. Each sample README shall be written in Japanese (`spec.json.language = "ja"` 準拠、see D-8).
6. Each sample README shall not duplicate 受信側アプリ (OBS / TouchDesigner) の詳細セットアップ手順 (詳細はパッケージルート README の該当章を参照する形で短いポインタのみ持つ、see Requirement 7).

### Requirement 10: CHANGELOG.md の 0.1.0 初版エントリ (package-foundation Req 9 のスケルトン完成)
**Objective:** As a 0.1.0 リリース時に何が提供されるかを 1 ファイルで把握したい利用者, I want `CHANGELOG.md` に 0.1.0 の `Added` エントリが整備されていること, so that package-foundation Req 9.4 / Req 9.5 で骨格が整ったスケルトンが本 spec で完全な内容になり、リリース後に利用者が導入範囲を確認できる。

#### Acceptance Criteria
1. The Samples and Docs shall expand the existing `CHANGELOG.md` (package-foundation Req 9.4 / Req 9.5 が提供済み) at the package root to include a complete 0.1.0 エントリ whose structure follows `Keep a Changelog` 形式 (see D-11).
2. The 0.1.0 エントリ shall be headed with a level-2 Markdown heading in the format `## [0.1.0] - YYYY-MM-DD` where `YYYY-MM-DD` は リリース日 (ISO 8601) であり、本 spec 完了時点では仮の日付プレースホルダ (例: `YYYY-MM-DD` の文字列) を使用し、リリースコミット時に実日付へ差し替える運用とする (see D-12).
3. The 0.1.0 エントリ shall include an `### Added` セクション that enumerates 各 spec の主要機能を 1 〜 3 件ずつ列挙する so that 6 spec (`package-foundation`, `display-info-provider`, `spout-sender-integration`, `display-assignment`, `assignment-persistence`, `entry-point-facade`) の成果物 + 本 spec のサンプル / ドキュメントが網羅される (see D-12).
4. The 0.1.0 エントリ shall include 以下のカテゴリに該当する項目が存在する場合はそれぞれのセクション (`### Changed` / `### Fixed` / `### Deprecated` / `### Removed` / `### Security`) を設ける が、0.1.0 は初版のため これらのセクションは 項目がない場合は省略できる (see D-11).
5. The 0.1.0 エントリ shall reference the 親要求定義書 FR-xx を 少なくとも主要機能エントリには併記する (例: `"ディスプレイ情報取得 API (IDisplayInfoProvider) を Win32 API ベースで実装 (FR-01)"`) so that 利用者が要件書と CHANGELOG を相互参照できる (see D-12).
6. The 0.1.0 エントリ shall include a 依存関係に関するエントリ that notes (a) Unity 6.3 / URP 要件, (b) `jp.keijiro.klak.spout` 2.0.6 以上, (c) `com.unity.nuget.newtonsoft-json` 3.2.1 以上 の 3 依存を明示する (package-foundation Req 1 と整合).
7. The 0.1.0 エントリ shall include a ライセンスに関するエントリ that notes MIT License adopted (package-foundation D-8 / Req 9.6 〜 Req 9.8 と整合、see D-18).
8. The `CHANGELOG.md` の `version` 記述 shall match the `package.json` `version` フィールドの値 `0.1.0` (package-foundation Req 11.3 と整合).
9. If the `CHANGELOG.md` が 0.1.0 エントリを欠いたまま、または仮の日付プレースホルダを残したままリリースされた場合, then the Samples and Docs shall be considered non-conforming and shall be rejected in release review.

### Requirement 11: ドキュメントの言語とフォーマット方針
**Objective:** As a 本パッケージのドキュメントを読む利用者およびレビュアー, I want README / CHANGELOG / サンプル README が一貫した言語・フォーマット方針で整備されていること, so that 日本語を一次言語とする方針 (`spec.json.language = "ja"`) と Markdown / Keep a Changelog / UTF-8 等の標準フォーマットが揃い、将来の翻訳展開や外部ツール連携が容易になる。

#### Acceptance Criteria
1. The Samples and Docs shall write all Markdown document contents (README.md / CHANGELOG.md / 各サンプル README) in Japanese (`spec.json.language = "ja"` 準拠、see D-8).
2. The Samples and Docs shall save all Markdown documents as UTF-8 without BOM and with LF line endings (`assignment-persistence` D-16 の方針と統一).
3. The Samples and Docs shall not include 英語以外の非日本語テキスト (第三言語) を本 spec の範囲で導入しない (英語の短い状況ステートメント 1 文 (Requirement 6.9) は例外、see D-15).
4. The Samples and Docs shall preserve 英数字表記 for コード例、ファイルパス、API 名、CLI コマンド、識別子 (例: `com.hidano.runtime-display-selector`, `RuntimeDisplaySelector.Current`) so that 検索性とコピー&ペーストの正確性が保たれる (see D-8).
5. The `CHANGELOG.md` shall follow the `Keep a Changelog` 形式 (package-foundation Req 9.4 / see D-11) そしてセクション順序 (`Added` → `Changed` → `Fixed` → `Removed` → `Deprecated` → `Security`) を厳守する.
6. Where 将来的な英語版ドキュメント追加が必要となる場合, the Samples and Docs shall treat it as a separate future requirement (本 spec のスコープ外、see D-15).

### Requirement 12: スコープ境界の遵守
**Objective:** As a 他 spec (`package-foundation`, `display-info-provider`, `spout-sender-integration`, `display-assignment`, `assignment-persistence`, `entry-point-facade`) と責務が重複しないことを期待するレビュアー, I want 本 spec が具象実装 / Prefab / 抽象 / 受信側アプリ本体 に踏み込まないこと, so that 各 spec の責務境界が明確に保たれ、サンプルとドキュメントが「既存成果物の紹介と運用支援」に収束することで保守性が確保される。

#### Acceptance Criteria
1. The Samples and Docs shall not implement Win32 API 呼び出し / ディスプレイ列挙の具象ロジック (`display-info-provider` spec の責務).
2. The Samples and Docs shall not implement KlakSpout への直接依存 / `Klak.Spout` 名前空間型への参照 / Spout センダーのライフサイクル内部実装 (`spout-sender-integration` spec の責務、Req 2 の抽象境界をサンプルコード側からも支持する).
3. The Samples and Docs shall not implement CameraPath 生成規則 / Camera アサインロジック / ViewportRect 適用ロジック (`display-assignment` spec の責務).
4. The Samples and Docs shall not implement JSON シリアライズ / デシリアライズ / ファイル I/O / CameraPath 逆引きロジック (`assignment-persistence` spec の責務).
5. The Samples and Docs shall not redefine または modify the `entry-point-facade` Prefab (`Runtime/Prefabs/RuntimeDisplaySelector.prefab`). サンプルシーンは Prefab のインスタンスを参照することに留める (see D-4).
6. The Samples and Docs shall not bundle OBS Studio / TouchDesigner / obs-spout2-plugin の本体バイナリ / インストーラー / ライセンス (外部ツールは各公式配布へのリンク誘導のみ).
7. The Samples and Docs shall not introduce 新しい Runtime 公開 API or 抽象インターフェース within this spec; サンプルコードは `Hidano.RuntimeDisplaySelector` 名前空間の既存 public API のみを利用する.
8. The Samples and Docs shall not ship OBS シーンコレクション (`.json`) / TouchDesigner `.toe` 参考ファイル in v0.1.0 (親要求定義書 9 節「今後の検討事項」、see D-19 / Out of scope).
9. The Samples and Docs shall not provide 英語版の完全ドキュメント (v0.1.0 スコープ外、see D-15).
10. Where 本 spec の実装が 他 spec の責務範囲に踏み込む必要が判明した場合, the Samples and Docs shall 該当 spec との境界を再整理し、本 spec の範囲を狭めるか、関連 spec の範囲を明示的に拡張する提案を行う.

### Requirement 13: リリース前差し替え項目のマーキング
**Objective:** As a リリース前レビューを担当するメンテナ, I want 本 spec の成果物に含まれるプレースホルダ (Git URL のリポジトリ所有者 / CHANGELOG 日付) が機械的に発見可能な形でマークされていること, so that リリースコミット時に差し替え漏れを防止できる (see D-14 / D-12)。

#### Acceptance Criteria
1. The Samples and Docs shall use specific release-replacement markers that are grep-friendly: (a) Git URL のリポジトリ所有者 / 名は 仮置き実名 `hidano/RuntimeDisplaySelector` で記述 (Requirement 6.5 と整合、see D-14), (b) CHANGELOG 0.1.0 の日付は ISO 8601 形式のプレースホルダ `YYYY-MM-DD` でマーク (Requirement 10.2 と整合、see D-12).
2. The Samples and Docs shall document (README or CHANGELOG 内の非公開コメントとして、または別途 `Docs/` 配下の運用メモとして) the 差し替えが必要な placeholder の一覧 so that リリース担当者が `grep` 等で一括確認できる.
3. If release artifacts (GitHub Release / UPM 公開バージョン) が placeholder tokens を残したまま公開された場合, then the Samples and Docs shall be considered non-conforming and shall be rejected in post-release review (事後修正で patch リリースを伴う可能性があることを明記する).
4. The Samples and Docs shall not use ambiguous placeholder 表記 (例: `TBD`, `XXX`, `FIXME` 等) が差し替え必須かどうか機械的に判別困難なもの for these リリース差し替え項目 (明確なトークン `hidano/RuntimeDisplaySelector` / `YYYY-MM-DD` に統一する、see D-14 / D-12).
5. Where プレースホルダ以外の 未確定項目 (例: 将来検討事項、検証未了の回避策) が README / CHANGELOG に含まれる場合, the Samples and Docs shall mark them explicitly with 日本語表現「将来要件」または「検証未了」と記載し、リリース差し替え項目と区別する (see Requirement 8.7).

## Dependencies and References

- **Parent requirements document**: `Docs/runtime-display-selector-requirements.md`
  - FR-12 (最小サンプルシーン) を本 spec の一次要件とする (Requirements 1 〜 5 / 9)
  - FR-17 (対応受信アプリケーション: OBS Studio + obs-spout2-plugin / TouchDesigner) を本 spec の一次要件とする (Requirement 7)
  - FR-18 (受信側セットアップドキュメント) を本 spec の一次要件とする (Requirement 7)
  - 6.5 (ライセンス・依存関係、Keijiro scoped registry) を本 spec の README インストール節で落とし込む (Requirement 6)
  - 9 節 (今後の検討事項: OBS シーンコレクション / TouchDesigner `.toe` 参考配布) は v0.1.0 スコープ外として明示 (Requirement 7.8 / Requirement 12.8)
- **Upstream specs** (本 spec が依存し、成果物を利用・参照する):
  - `package-foundation`: Req 1 (`package.json` 基盤、`samples` 配列を本 spec で追加), Req 9 (README.md / CHANGELOG.md / LICENSE スケルトン、本 spec で内容完成), Req 11 (配布形態), D-1 / D-4 (`?path=` 付き Git URL 配布形式), D-2 / D-5 (Newtonsoft.Json 依存、README 依存関係節で明示), D-8 (MIT ライセンス採用、README / CHANGELOG で明記)
  - `display-info-provider`: R-C (DPI 非 aware 環境で仮想化解像度が返る注意喚起、本 spec の FAQ で補償), Req 4 / D-3 / D-4 (per-monitor DPI aware 前提と本パッケージは DPI awareness を変更しない方針)
  - `spout-sender-integration`: Req 8 (R8G8B8A8 UNorm / アルファ扱い、README の「解像度・色空間・アルファ扱い」節で明示), D-7 (センダー名衝突は検知しない方針、本 spec の FAQ で受信側確認手順を補償), Req 10 (依存関係と配布形態、README 依存関係節と整合), FR-04 (`SenderNamingPolicy` プリフィックス上書きによる衝突回避、FAQ で案内)
  - `display-assignment`: Req 9 (`CameraPath` 規則: DontDestroyOnLoad / 加算シーン / 兄弟インデックス、本 spec の FAQ「兄弟 Camera インデックス揺れ時の手編集」で参照), Req 4 / Req 7 (Camera モードミラー送出時の `Camera.rect` 制約注意、SplitView サンプル README で一言言及)
  - `assignment-persistence`: R-A (`StreamingAssets` 書き込み失敗時の `persistentDataPath` 切替、本 spec の FAQ で補償), R-C (兄弟 Camera インデックス揺れ時の手編集ガイド、本 spec の FAQ で補償), Req 3 (保存先パスの規約とオプション上書き、README で案内), FR-08 / FR-09 (復元 / StreamingAssets 注意点、README で案内)
  - `entry-point-facade`: Req 2 (Prefab アセット `Runtime/Prefabs/RuntimeDisplaySelector.prefab` 配布、本 spec のサンプルシーンが参照する正本), Req 4 (`RuntimeDisplaySelector.Current` 静的アクセサ、RuntimeSwitching サンプルで使用), Req 7 (Inspector 設定と API の等価性、`SenderNamingPolicy` 上書き手順の FAQ で参照), Req 9 (`InitialAssignments` Inspector フィールド、Minimal / SplitView サンプルで設定)
- **Downstream specs** (本 spec の完了を前提とする後続 spec):
  - 本 spec は v0.1.0 リリース時点で最終段の spec であり、直接の後続 spec は存在しない。将来バージョン (0.2.0 以降) で (a) 英語版 README (D-15)、(b) OBS シーンコレクション / TouchDesigner `.toe` 参考配布 (親要求定義書 9 節)、(c) スクリーンショット / 動画素材の追加 が派生 spec として検討される余地を残す。

## Dig Summary

- **Rounds completed**: 2 (初期 pin + ユーザー検証ラウンド)
- **Decisions pre-pinned and confirmed**: 20 (D-1 〜 D-20)。ユーザー検証により D-8 / D-15 (日本語のみで v0.1.0) および D-13 (FAQ 4 項目最小セット) は既定方針を追認。D-14 は「`<owner>/<repo>` 抽象プレースホルダ」から「仮置き実名 `hidano/RuntimeDisplaySelector` (リリース時 grep 置換)」へ変更。

### Key Discoveries (上流継承)
1. **UPM Samples 機構の採用は自然な帰結** (D-1, D-3, 親要求定義書 FR-12): Unity Package Manager 標準の `Samples~/` 隠蔽ディレクトリ + `package.json` `samples` 配列宣言によって、利用者に選択的 import を許しつつプロジェクト肥大化を避けられる。本 spec は Unity 公式仕様に準拠するのみで独自配布機構は導入しない。
2. **MIT ライセンスは既に確定済み** (package-foundation D-8, Req 9.6 〜 Req 9.8): 本 spec では `LICENSE` ファイルを新設せず、README のライセンス節から既存 `LICENSE` を参照する短い記述に留める (D-18)。責務重複を避ける。
3. **FAQ 章は上流 R-* の補償責務を引き受ける** (D-13): `display-info-provider` R-C, `assignment-persistence` R-A / R-C, `spout-sender-integration` D-7 で "flagged for design phase" / "運用ドキュメントで補償" とされた項目を本 spec の FAQ が網羅的に受け止める。上流 spec に運用ドキュメントを押し付けず、本 spec が「最後のドキュメント層」として引き受ける設計。
4. **リリース前差し替え項目の明示的マーキング** (D-12, D-14, Requirement 13): Git URL の仮置き実名 `hidano/RuntimeDisplaySelector` および CHANGELOG の `YYYY-MM-DD` プレースホルダが grep 可能なトークンで統一されており、リリースコミット時の差し替え漏れを機械的に防止できる構造を本 spec が要求する。

### Decisions Table

| ID | Topic | Decision | Rationale | Risk |
| --- | --- | --- | --- | --- |
| D-1 | サンプル配布機構 | `Samples~/` (末尾チルダで隠蔽) | UPM 標準、選択的 import | 低 |
| D-2 | サンプル数と分類 | 3 サンプル (Minimal / SplitView / RuntimeSwitching) | FR-12 推奨と 1:1 対応 | 低 |
| D-3 | `samples` 配列宣言 | 各エントリに displayName / description / path | UPM 仕様 | 低 |
| D-4 | Prefab 依存 | `Runtime/Prefabs/` 正本を参照、重複配布なし | 責務分離 | 低 |
| D-5 | サンプル 3 実装方針 | キー入力ベース MonoBehaviour、UI フレーム非依存 | 可読性とポータビリティ | 低 |
| D-6 | サンプル専用 README | 各サンプルディレクトリ直下に 1 件ずつ | 自己完結ドキュメント | 低 |
| D-7 | スクリーンショット | 任意 (必須化しない) | FR-12 ノート、運用負担抑制 | 低 |
| D-8 | ドキュメント言語 | 日本語 (spec.json.language=ja) | プロジェクト指針 | 中 |
| D-9 | OBS バージョン pin | obs-spout2-plugin v1.9.0+ | FR-17 と整合 | 低 |
| D-10 | TouchDesigner pin | 2023 系以降を推奨 | Spout In TOP 長期標準機能 | 低 |
| D-11 | CHANGELOG フォーマット | Keep a Changelog | package-foundation Req 9.4 | 低 |
| D-12 | CHANGELOG 粒度 | spec 単位で 1 〜 3 件の機能列挙 + 日付プレースホルダ | 利用者視点の可読性 | 低 |
| D-13 | FAQ 章構成 | 4 項目最小セット (書込失敗 / DPI / 兄弟インデックス / 名前衝突) | 上流 R-* の補償 | 中 |
| D-14 | Git URL 書式 | `?path=...` 指定 + manifest.json 例 + 仮置き実名 `hidano/RuntimeDisplaySelector` (リリース時 grep 置換) | package-foundation D-4 と整合、spec レビュー時も機能する URL | 中 |
| D-15 | 英語版 | v0.1.0 では日本語のみ、英語は将来要件 | 翻訳コスト抑制 | 中 |
| D-16 | シーン保存形式 | YAML (`.unity` 標準) | Git 親和性 | 低 |
| D-17 | サンプル構成 | Minimal: 1 Camera、SplitView: 2+ Camera 左右分割、RuntimeSwitching: 2 Camera で Display 0/1 | FR-06 例と整合 | 低 |
| D-18 | LICENSE ファイル位置 | package-foundation 配置を継承、本 spec では追加しない | 責務分離 | 低 |
| D-19 | 受信側対応範囲 | 保証対象 (OBS/TD) と保証外 (Resolume 等) の 2 段階表現 | FR-17 明確化 | 低 |
| D-20 | サンプル 3 永続化デモ | API 呼び出し例のみ、手編集は FAQ へ集約 | 責務分離 | 低 |

### Remaining Risks (flagged for design phase)
- **R-A**: OBS Studio および TouchDesigner の UI 手順は将来のバージョンアップで細部が変化する可能性がある (メニュー名、ダイアログ項目等)。README の該当記述は 2026-04 時点の v1.9.x / 2023 系で検証した内容であり、実装フェーズでのスクリーンショット追補や定期メンテナンスの運用ルールを設計フェーズで決める必要がある (スクリーンショット非必須 D-7 とのトレードオフ)。
- **R-B**: Git URL の `?path=` 指定は GitHub / GitLab 等の主要ホスティングで動作するが、一部セルフホスト Git サーバー (例: Gitea 旧版) では UPM の `?path=` 解決がバグる報告が過去にある。README の Installation 節に「主要ホスティング (GitHub / GitLab) 以外での動作は未検証」と注記するかは設計フェーズで判断する。
- **R-C**: サンプル 3 (RuntimeSwitching) のキーアサインは任意決定だが、Unity 新旧 Input System の両方を考慮するかは設計フェーズで決める必要がある。旧 Input Manager (`Input.GetKeyDown`) に pin するか、Input System Package 利用で記述するかによってサンプルの依存関係が変わる可能性がある (v0.1.0 では旧 Input Manager で良いが、新規 Unity 6.x プロジェクトのデフォルト設定次第で Input System への移行を推奨するケースもある)。
- **R-D**: `CHANGELOG.md` の 0.1.0 エントリで列挙する各 spec 機能の粒度は D-12 で「spec 単位で 1 〜 3 件」と pin したが、実装完了時に各 spec の実装内容が変化した場合はエントリ追加・修正が必要となる。設計フェーズで「0.1.0 確定エントリの凍結タイミング」(全 spec 実装完了後 vs. リリースコミット直前) を決める必要がある。
- **R-E**: 将来の英語版 README 追加 (D-15) および OBS シーンコレクション / `.toe` 参考配布 (親要求定義書 9 節) は本 spec スコープ外だが、v0.1.x マイナーリリースで追加要件として派生 spec を起票する可能性が残る。現時点では Out of scope として明示に留める。
