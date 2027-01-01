using SourceCode2OneText.Models;
using System.IO;

namespace SourceCode2OneText.Services
{
    public class FileScanner
    {
        /// <summary>
        /// 入力フォルダ内のファイルを検索する
        /// </summary>
        public List<ScannedFile> Scan(
            string inputFolder,
            IEnumerable<string> excludedFolderNames,
            string? outputFilePath = null)
        {
            string rootPath = Path.GetFullPath(inputFolder);

            if (!Directory.Exists(rootPath))
            {
                throw new DirectoryNotFoundException(
                    $"入力フォルダが見つかりません: {rootPath}");
            }

            // 除外フォルダ名を大文字・小文字を区別せずに管理する
            var excludedNames = new HashSet<string>(
                excludedFolderNames
                    .Where(name => !string.IsNullOrWhiteSpace(name))
                    .Select(name => name.Trim()),
                StringComparer.OrdinalIgnoreCase);

            // 出力ファイルの絶対パス
            string? normalizedOutputPath = null;

            if (!string.IsNullOrWhiteSpace(outputFilePath))
            {
                normalizedOutputPath = Path.GetFullPath(outputFilePath);
            }

            var results = new List<ScannedFile>();

            // 検索対象のフォルダを保持するスタック
            var pendingDirectories = new Stack<string>();

            pendingDirectories.Push(rootPath);

            while (pendingDirectories.Count > 0)
            {
                string currentDirectory = pendingDirectories.Pop();

                // 現在のフォルダにあるファイルを取得
                string[] files = Directory.GetFiles(currentDirectory);

                foreach (string filePath in files)
                {
                    string fullPath = Path.GetFullPath(filePath);

                    // 出力ファイル自身は対象にしない
                    if (normalizedOutputPath != null &&
                        string.Equals(
                            fullPath,
                            normalizedOutputPath,
                            StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    string relativePath =
                        Path.GetRelativePath(rootPath, fullPath);

                    // 出力形式で使用するパス区切り文字を統一
                    relativePath = relativePath.Replace('\\', '/');

                    results.Add(new ScannedFile
                    {
                        FullPath = fullPath,
                        RelativePath = relativePath
                    });
                }

                // 子フォルダを取得
                string[] directories =
                    Directory.GetDirectories(currentDirectory);

                foreach (string directoryPath in directories)
                {
                    string folderName =
                        Path.GetFileName(directoryPath);

                    // 除外対象のフォルダは検索しない
                    if (excludedNames.Contains(folderName))
                    {
                        continue;
                    }

                    // ジャンクションなどによる循環や意図しない
                    // 外部フォルダへの移動を防ぐため、
                    // ディレクトリの再解析ポイントはたどらない
                    FileAttributes attributes =
                        File.GetAttributes(directoryPath);

                    if ((attributes & FileAttributes.ReparsePoint) != 0)
                    {
                        continue;
                    }

                    pendingDirectories.Push(directoryPath);
                }
            }

            // 相対パス順に並べる
            results.Sort((a, b) =>
            {
                int result = StringComparer.OrdinalIgnoreCase.Compare(
                    a.RelativePath,
                    b.RelativePath);

                if (result == 0)
                {
                    result = StringComparer.Ordinal.Compare(
                        a.RelativePath,
                        b.RelativePath);
                }

                return result;
            });

            return results;
        }
    }
}