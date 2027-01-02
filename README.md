# SourceCode2OneText

[日本語](#日本語) | [English](#english)

## 日本語

**SourceCode2OneText** は、指定したフォルダー内のソースコードやテキストファイルを、1つまたは複数のテキストファイルにまとめる Windows 向けデスクトップアプリケーションです。

複数のファイルの内容と相対パスをまとめることで、AI へのソースコード共有やプロジェクト構成の確認を簡単に行えます。アプリには AI サービスへの自動送信機能はありません。

### 主な機能

- 指定フォルダーを再帰的に検索し、ファイル種別と文字コードを一覧表示
- フォルダー名による除外設定（プリセットとカスタム設定）
- ファイルの拡張子に依存しないテキスト・バイナリの自動判定
- テキストファイルの内容と、バイナリファイルの情報を相対パス順にまとめて出力
- 行数とサイズの上限に合わせた自動分割（行の途中では分割しない）
- Markdown（`.md`）またはテキスト（`.txt`）として保存（どちらも UTF-8 BOM なしの同じテキスト形式）
- 入力フォルダー内への出力を禁止し、元ファイルの意図しない上書きを防止
- 結合処理中のキャンセル、日本語・英語の表示に対応
- 設定ファイルを実行フォルダーに保存するポータブル構成

### ダウンロード

[最新版をダウンロード（GitHub Releases）](https://github.com/Ma-O-Atelier/SourceCode2OneText/releases/latest)

1. リリースページの **Assets** から、`SourceCode2OneText_v1.0.0_win-x64.zip`（ファイル名のバージョン番号はリリースによって異なります）をダウンロードします。
2. ZIP ファイルを任意のフォルダーに展開します。
3. 展開先の `SourceCode2OneText.exe` を起動します。

インストールや .NET ランタイムの別途導入は不要です。同梱の DLL やライセンス文書も実行ファイルと一緒に保管してください。

### 動作環境

- Windows 11（x64、動作確認済み）
- Windows 10（動作未確認）
- 公式配布版：Windows x64 向けの自己完結型（.NET 10 Desktop Runtime 同梱）
- フレームワーク依存の実行ファイルを利用する場合：対応するアーキテクチャの .NET 10 Desktop Runtime
- ソースコードからビルドする場合：.NET 10 SDK、または Visual Studio 2026（.NET デスクトップ開発ワークロード）
- 設定保存のため、アプリケーションの実行フォルダーへの書き込み権限が必要です。

### 使い方

1. 入力フォルダーを指定します。
2. 入力フォルダーの外にある既存の出力先フォルダーを選び、ファイル名（拡張子なし）と拡張子を指定します。必要に応じて自動分割を有効にし、上限を設定します。
3. 必要に応じて除外フォルダーを設定し、「ファイル検索」をクリックします。
4. 検出されたファイルの一覧・種別・文字コードを確認します。
5. 「結合開始」をクリックします。既存の出力ファイルを上書きする場合は確認画面が表示されます。
6. 指定した出力先に1つまたは複数の結合ファイルが生成されます。

入力・出力フォルダー、ファイル名、拡張子や除外設定を変更した場合は、再検索が必要です。結合中は「キャンセル」で中断できます。書き込みは一時ファイルに対して行い、正常終了時に正式な出力先へ移動することで、処理途中の不完全なファイルによる上書きを防ぎます。

**注意：** 入力フォルダー内の出力は、除外対象のサブフォルダーを含めて禁止されています。検索後に元ファイルを編集・移動・削除した場合は、再検索してください。

### 自動分割

- 初期状態では無効です。無効時は指定したファイル名で従来どおり1ファイルを生成します。
- 有効時は、最大行数（初期値 10,000 行）と最大サイズ（初期値 256 KiB、1 KiB = 1,024 バイト）の両方を満たすように分割します。見出しと空行も上限に含まれます。
- 出力名が `MyProject`、拡張子が `.md` の場合は、`MyProject_001.md`、`MyProject_002.md` のように連番が付きます。出力が1ファイルの場合も連番が付きます。
- 元ファイルが1つの出力に収まる場合は、できるだけ丸ごと収録します。収まらない場合は行の境界で分割し、`===== FILE: relative/path [1/3] =====` のように元ファイル内の分割番号と総数を表示します。各出力の先頭にも全出力の番号と総数を表示します。
- 分割出力の改行は CRLF に統一されます。元ファイルの末尾に改行がない場合も、行の区切りとして改行を補います。
- 1行と必要な見出しが上限に収まらない場合は、行の途中で切らずに中止します。上限を増やして再実行するか、対象のフォルダーを除外してください。
- 連番の必要な桁数を先に予約するため、上限に達する少し前に次の出力に移る場合があります。

すべての分割ファイルを一時ファイルに書き込んでから正式な出力へ切り替えます。切り替え前まではキャンセル可能です。既存出力がある場合はまとめて上書き確認を表示し、今回の対象外となる旧連番ファイルは警告しますが削除しません。出力の切り替え中に失敗した場合は可能な限り元の状態に戻します（複数ファイルの同時・完全な原子性は保証されません）。

### フォルダーの除外

初期状態で除外されるフォルダー名は `bin`、`obj`、`.vs`、`.git`、`packages` です。

追加のプリセットとして `node_modules`、`__pycache__`、`.venv` を選択できます。カスタム除外欄には、フォルダー名をカンマ区切りで指定できます。

- フォルダー名の一致で判定し、大文字・小文字は区別しません。
- 除外設定は入力フォルダー内のサブフォルダーに適用され、入力フォルダー自体には適用されません。
- 循環や意図しない外部フォルダーの検索を防ぐため、子フォルダーのジャンクションやディレクトリのシンボリックリンクなどの再解析ポイントはたどりません。

### バイナリファイルの扱い

バイナリファイルの内容は結合せず、入力フォルダーからの相対パス、バイナリであることを示す表示、ファイルサイズを記録します。

ファイル先頭のデータや既知のファイル形式のヘッダーをもとに判定します。すべてのファイル形式を完全に識別できるわけではないため、結合前に検索結果を確認してください。

### 文字コード

テキストファイルについて、以下の文字コードを自動判定します。

| 文字コード | BOM あり | BOM なし |
| --- | --- | --- |
| UTF-8 | 対応 | 対応 |
| UTF-16 LE / BE | 対応 | 推定 |
| UTF-32 LE / BE | 対応 | 非対応 |
| Shift_JIS（CP932） | — | 対応 |

自動判定は推定を含むため、すべてのテキストファイルの文字コードを正確に判定できるとは限りません。文字コードが判定不能のテキストファイルが含まれる場合、結合は中止されます。

### 設定ファイル

表示言語、除外設定、出力形式、自動分割の有効・無効と上限は、アプリケーションの実行フォルダー内の以下の場所に保存されます。設定変更時に作成・更新されます。

```text
Settings/settings.json
```

### AI・第三者への共有に関する注意

除外設定はフォルダー単位であり、機密情報や個人情報を自動検出・除去する機能はありません。`.env`、設定ファイル、認証情報、API キー、秘密鍵、個人情報などが結合結果に含まれる可能性があります。

AI サービスや第三者にファイルを共有する前に、対象のフォルダーと出力内容を必ず確認してください。共有権限のあるファイルのみを使用してください。

### ビルド方法

Windows 上の Visual Studio 2026 で `SourceCode2OneText.slnx` を開き、ビルドします。または、.NET 10 SDK がインストールされた環境で、リポジトリのルートから以下を実行できます。

```bash
dotnet build SourceCode2OneText.slnx -c Release
```

追加のサードパーティ NuGet パッケージへの明示的な参照はありません。

### ライセンス

このプロジェクトのソースコードは [MIT License](LICENSE) のもとで公開されています。

公式配布版に同梱される .NET ランタイムなどのコンポーネントには、それぞれのライセンス条件が適用されます。配布 ZIP に含まれるライセンス文書をご確認ください。

---

## English

**SourceCode2OneText** is a Windows desktop application that combines source code and text files from a selected folder into one or more text files.

It includes file contents and relative paths to make it easier to share source code with AI tools and review project structures. The application does not automatically upload files to AI services.

### Features

- Recursively scans a selected folder and displays file types and text encodings
- Excludes folders by name using presets and custom exclusions
- Detects text and binary files independently of file extensions
- Combines text contents and binary file information in relative-path order
- Automatic splitting by maximum line count and byte size, without breaking a source line
- Saves as Markdown (`.md`) or plain text (`.txt`), using the same UTF-8 text format without a BOM
- Prevents output within the input folder to help protect source files from accidental overwrites
- Supports cancellation during merging and a Japanese/English user interface
- Portable settings stored in the application's directory

### Download

[Download the latest release (GitHub Releases)](https://github.com/Ma-O-Atelier/SourceCode2OneText/releases/latest)

1. Download `SourceCode2OneText_v1.0.0_win-x64.zip` from the **Assets** section of the release page (the version number in the filename varies by release).
2. Extract the ZIP file to a folder of your choice.
3. Run `SourceCode2OneText.exe` from the extracted folder.

No installation or separate .NET runtime installation is required. Keep the bundled DLLs and license documents together with the executable.

### System requirements

- Windows 11 (x64, tested)
- Windows 10 (not tested)
- Official release: self-contained Windows x64 build with the .NET 10 Desktop Runtime included
- For framework-dependent builds: .NET 10 Desktop Runtime for the appropriate architecture
- To build from source: .NET 10 SDK, or Visual Studio 2026 with the .NET desktop development workload
- Write permission to the application directory is required to save settings.

### Usage

1. Select the input folder.
2. Select an existing output directory outside the input folder, enter the base file name without the extension, and choose the extension. Enable auto split and configure limits if needed.
3. Configure folder exclusions if needed, then click **Scan Files**.
4. Review the detected files, file types, and encodings.
5. Click **Start**. A confirmation dialog appears if the output file already exists.
6. One or more combined files are created in the specified output directory.

Scan again after changing the input or output folder, base file name, extension, or folder exclusions. Click **Cancel** to stop a merge in progress. The application writes to a temporary file and moves it to the final destination after successful completion, protecting the previous output from partial writes.

**Note:** Output within the input folder, including excluded subfolders, is prohibited. Scan again if source files are edited, moved, or removed after scanning.

### Auto split

- Disabled by default. When disabled, a single file is generated using the chosen name.
- When enabled, both the maximum line count (default: 10,000) and maximum size (default: 256 KiB; 1 KiB = 1,024 bytes) are enforced, including headers and blank lines.
- With the base name `MyProject` and extension `.md`, files are named `MyProject_001.md`, `MyProject_002.md`, and so on. Numbering is used even if only one file is generated.
- A source file is kept whole if it fits in one output. Larger source files are split at line boundaries, with headers such as `===== FILE: relative/path [1/3] =====`. Each output also identifies its number and the total number of outputs.
- Split outputs use CRLF line endings, adding a line ending after an unterminated final source line.
- If a single line and its required headers cannot fit, the operation stops without breaking the line. Increase the limit or exclude the containing folder.
- A small amount of space is reserved for part-number digits, so a new output may start slightly before the size limit.

All parts are written to temporary files before publication. Cancellation is available until publication starts. Existing targets are confirmed as a batch; older numbered files outside the current export are reported but not deleted. If publication fails, the application attempts to restore the previous outputs (multi-file atomicity is not guaranteed).

### Folder exclusions

By default, the following folder names are excluded: `bin`, `obj`, `.vs`, `.git`, and `packages`.

Additional presets include `node_modules`, `__pycache__`, and `.venv`. Enter custom folder names separated by commas.

- Exclusions use case-insensitive folder-name matching.
- Exclusions apply to subfolders within the input folder, not to the input folder itself.
- Child directory reparse points, such as junctions and directory symbolic links, are not followed, to avoid loops and unintentional traversal outside the selected folder.

### Binary files

Binary file contents are omitted. The output records each binary file's relative path, a binary file indicator, and its file size.

Detection uses data from the start of each file and known file-format headers. It cannot identify every file format perfectly, so review the scan results before merging.

### File encoding

The following text encodings are automatically detected.

| Encoding | With BOM | Without BOM |
| --- | --- | --- |
| UTF-8 | Supported | Supported |
| UTF-16 LE / BE | Supported | Heuristic detection |
| UTF-32 LE / BE | Supported | Not supported |
| Shift_JIS (CP932) | — | Supported |

Encoding detection uses heuristics and cannot guarantee correct identification of every text file. If any text file has an unknown encoding, merging is stopped.

### Settings

The interface language, folder exclusions, output format, auto-split setting, and limits are saved in the following location within the application's directory. The file is created or updated when settings change.

```text
Settings/settings.json
```

### Sharing with AI tools or third parties

Exclusions operate at folder level. The application does not automatically detect or remove secrets or personal information. The merged output may include `.env` files, configuration files, credentials, API keys, private keys, or personal data.

Always review the input folders and output before sharing with an AI service or a third party. Only use files you are authorized to share.

### Building

Open `SourceCode2OneText.slnx` in Visual Studio 2026 on Windows and build the solution. Alternatively, with the .NET 10 SDK installed, run the following from the repository root:

```bash
dotnet build SourceCode2OneText.slnx -c Release
```

The project has no explicit references to additional third-party NuGet packages.

### License

The source code of this project is licensed under the [MIT License](LICENSE).

Components bundled with the official release, including the .NET runtime, are subject to their respective licenses. Please review the license documents included in the distribution ZIP.
