# SourceCode2OneText

**SourceCode2OneText** は、指定したフォルダー内のソースコードやテキストファイルを1つのテキストファイルにまとめるためのWindows向けデスクトップアプリケーションです。

複数のソースファイルを1つにまとめることで、AIへのコード共有やプロジェクトの構造・内容の確認を簡単に行えます。

## 主な機能

- フォルダー内のファイルを再帰的に検索
- 複数のファイルを1つのファイルに結合
- Markdown（`.md`）とテキスト（`.txt`）形式で出力
- 日本語・英語のUIに対応
- フォルダー名による除外設定
- バイナリファイルを自動判定し、内容を除外してファイル情報を記録
- テキストファイルの文字コードを自動判定
- UTF-8、UTF-16、UTF-32、Shift_JISなどに対応
- 元のファイルやフォルダーを変更せずに処理

## 動作環境

- Windows 10 / Windows 11
- .NET 10

## 使い方

1. 入力フォルダーを指定します。
2. 出力ファイルを指定します。
3. 必要に応じて除外するフォルダー名を設定します。
4. 「開始」をクリックします。
5. 指定した場所に結合ファイルが生成されます。

### フォルダーの除外

以下のフォルダー名は初期状態で除外対象に設定されています。

- `bin`
- `obj`
- `.vs`
- `.git`
- `packages`

除外対象は追加・変更できます。

除外判定はフォルダー名で行われ、入力フォルダー内のサブフォルダーに適用されます。

### バイナリファイルの扱い

バイナリファイルは内容を出力せず、ファイル情報のみを記録します。

- ファイルパス
- バイナリファイルであること
- ファイルサイズ

これにより、画像や実行ファイルなどのバイナリファイルが存在することも、結合結果から確認できます。

### 文字コード

テキストファイルの文字コードは自動判定されます。

対応する主な文字コード：

- UTF-8（BOMあり・なし）
- UTF-16 LE / BE
- UTF-32 LE / BE
- Shift_JIS

## 設定ファイル

設定はアプリケーションの実行フォルダー内に保存されます。

```text
Settings/settings.json
```

設定ファイルは設定変更後に作成されます。

## ビルド方法

Visual Studio 2026 または .NET 10 SDKを使用してビルドできます。

```bash
dotnet build
```

## ライセンス

このプロジェクトは [MIT License](LICENSE) のもとで公開されています。

---

# SourceCode2OneText (English)

**SourceCode2OneText** is a Windows desktop application that combines source code and text files from a selected folder into a single text file.

It makes it easier to share source code with AI tools and review project structures and contents.

## Features

- Recursively scans files in a selected folder
- Combines multiple files into a single output file
- Supports Markdown (`.md`) and plain text (`.txt`) output
- Japanese and English UI
- Excludes folders by folder name
- Automatically detects binary files and records their information without including their contents
- Automatically detects text file encodings
- Supports UTF-8, UTF-16, UTF-32, Shift_JIS, and more
- Processes files without modifying the original files or folders

## System Requirements

- Windows 10 / Windows 11
- .NET 10

## Usage

1. Select an input folder.
2. Specify an output file.
3. Configure folder exclusions if needed.
4. Click **Start**.
5. The combined file will be created at the specified location.

### Folder Exclusions

The following folder names are excluded by default:

- `bin`
- `obj`
- `.vs`
- `.git`
- `packages`

You can customize the exclusion list.

Exclusion is based on folder names and applies to subfolders within the input folder.

### Binary Files

Binary files are not included in the output. Instead, their information is recorded:

- File path
- Binary file indicator
- File size

This makes it possible to identify binary files in the project without including their contents.

### File Encoding

Text file encodings are detected automatically.

Major supported encodings include:

- UTF-8 (with or without BOM)
- UTF-16 LE / BE
- UTF-32 LE / BE
- Shift_JIS

## Settings

Settings are saved in the application's directory:

```text
Settings/settings.json
```

The settings file is created when settings are changed.

## Building

You can build the project using Visual Studio 2026 or the .NET 10 SDK.

```bash
dotnet build
```

## License

This project is licensed under the [MIT License](LICENSE).
