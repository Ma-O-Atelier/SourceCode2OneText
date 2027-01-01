using SourceCode2OneText.Models;
using System.IO;
using System.Text;

namespace SourceCode2OneText.Services
{
    public class FileMergeService
    {
        public async Task MergeAsync(
            List<ScannedFile> files,
            string outputPath,
            string inputFolder,
            string appName,
            bool overwriteExisting,
            IProgress<int>? progress = null,
            CancellationToken cancellationToken = default)
        {
            // 相対パス順に並べる（大文字・小文字を区別しない比較を優先）
            List<ScannedFile> sortedFiles = files
                .OrderBy(file => file.RelativePath,
                    StringComparer.OrdinalIgnoreCase)
                .ThenBy(file => file.RelativePath,
                    StringComparer.Ordinal)
                .ToList();

            int textCount = sortedFiles.Count(
                file => file.ContentType == FileContentType.Text);

            int binaryCount = sortedFiles.Count(
                file => file.ContentType == FileContentType.Binary);

            // テキストファイルの文字コードが未判定なら処理を中止
            if (sortedFiles.Any(file =>
                file.ContentType == FileContentType.Text &&
                file.TextEncoding == null))
            {
                throw new InvalidOperationException(
                    "文字コードが判定できていないテキストファイルがあります。");
            }

            cancellationToken.ThrowIfCancellationRequested();

            // UIの事前確認だけに頼らず、書き込み直前にも検証する。
            string fullOutputPath = OutputPathGuard.Validate(
                inputFolder, outputPath, sortedFiles);

            string outputDirectory =
                Path.GetDirectoryName(fullOutputPath)
                ?? throw new InvalidOperationException(
                    "出力先フォルダを取得できません。");

            // 既存の出力先フォルダだけを使用する。
            // 一時ファイル名は対象ファイル名から独立させる。
            string tempPath = Path.Combine(
                outputDirectory,
                $".SourceCode2OneText.{Guid.NewGuid():N}.tmp");

            bool tempCreated = false;

            try
            {
                Encoding outputEncoding = new UTF8Encoding(false);

                // CreateNewで既存ファイルを意図せず切り詰めない。
                using (var stream = new FileStream(
                    tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    tempCreated = true;
                    using var writer = new StreamWriter(stream, outputEncoding);

                    // ヘッダー
                    await writer.WriteLineAsync($"# {appName}");

                    await writer.WriteLineAsync(
                        $"# Input Folder: {Path.GetFileName(inputFolder.TrimEnd(
                            Path.DirectorySeparatorChar,
                            Path.AltDirectorySeparatorChar))}");

                    await writer.WriteLineAsync(
                        $"# Generated: {DateTime.Now:yyyy-MM-dd HH:mm:ss}");

                    await writer.WriteLineAsync(
                        $"# Included Files: {sortedFiles.Count}");

                    await writer.WriteLineAsync(
                        $"# Text Files: {textCount}");

                    await writer.WriteLineAsync(
                        $"# Binary Files: {binaryCount}");

                    await writer.WriteLineAsync();

                    // ファイル一覧と内容
                    for (int i = 0; i < sortedFiles.Count; i++)
                    {
                        cancellationToken.ThrowIfCancellationRequested();

                        ScannedFile file = sortedFiles[i];

                        await writer.WriteLineAsync(
                            $"===== FILE: {file.RelativePath} =====");

                        if (file.ContentType == FileContentType.Text)
                        {
                            // テキストファイル
                            using (var reader = new StreamReader(
                                file.FullPath,
                                file.TextEncoding!,
                                true))
                            {
                                char[] buffer = new char[8192];
                                int charsRead;

                                while ((charsRead = await reader.ReadAsync(
                                    buffer.AsMemory(),
                                    cancellationToken)) > 0)
                                {
                                    await writer.WriteAsync(
                                        buffer.AsMemory(0, charsRead),
                                        cancellationToken);
                                }
                            }
                        }
                        else if (file.ContentType == FileContentType.Binary)
                        {
                            // バイナリファイル
                            await writer.WriteLineAsync(
                                "[Binary File - Content Omitted]");

                            await writer.WriteLineAsync(
                                $"Size: {file.FileSize:N0} bytes");
                        }

                        await writer.WriteLineAsync();
                        await writer.WriteLineAsync();

                        progress?.Report(
                            (int)((i + 1) * 100.0 / sortedFiles.Count));
                    }
                }

                cancellationToken.ThrowIfCancellationRequested();

                // 結合中にパスが変更されていないか、置き換え直前にも確認する。
                OutputPathGuard.Validate(inputFolder, fullOutputPath, sortedFiles);
                cancellationToken.ThrowIfCancellationRequested();

                // 新規出力時は、処理中に別ファイルが作成されても上書きしない。
                File.Move(tempPath, fullOutputPath, overwriteExisting);
                tempCreated = false;
            }
            finally
            {
                // 失敗・キャンセル時に一時ファイルを削除
                if (tempCreated && File.Exists(tempPath))
                    File.Delete(tempPath);
            }
        }
    }
}