using Microsoft.Win32.SafeHandles;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using SourceCode2OneText.Models;

namespace SourceCode2OneText.Services
{
    /// <summary>
    /// 入出力パスの安全性に関するエラー。
    /// UIはResourceKeyに対応する言語リソースを表示する。
    /// </summary>
    public sealed class OutputPathException : IOException
    {
        public string ResourceKey { get; }

        public OutputPathException(string resourceKey)
            : base(resourceKey)
        {
            ResourceKey = resourceKey;
        }
    }

    /// <summary>
    /// 入力フォルダ内への書き込みを禁止する。
    /// 除外フォルダや未作成の出力ファイルにも適用する。
    /// </summary>
    public static class OutputPathGuard
    {
        private const uint OpenExisting = 3;
        private const uint FileFlagBackupSemantics = 0x02000000;
        private const uint VolumeNameGuid = 1;
        private const uint VolumeNameDos = 0;

        public static string ValidateDirectory(string inputFolder, string outputDirectory)
        {
            if (IsDevicePath(inputFolder) || IsDevicePath(outputDirectory))
                throw new OutputPathException("InvalidOutputPath");

            string inputRoot = Path.GetFullPath(inputFolder);
            string directory = Path.GetFullPath(outputDirectory);
            if (!Directory.Exists(inputRoot))
                throw new OutputPathException("InvalidInputFolder");
            if (IsSameOrDescendant(inputRoot, directory))
                throw new OutputPathException("OutputInsideInput");
            if (!Directory.Exists(directory))
                throw new OutputPathException("OutputFolderNotExist");
            if (IsSameOrDescendant(GetFinalPath(inputRoot), GetFinalPath(directory)))
                throw new OutputPathException("OutputInsideInput");
            return directory;
        }

        public static string Validate(
            string inputFolder, string outputPath,
            IEnumerable<ScannedFile>? scannedFiles = null)
        {
            // 通常のファイルパスのみを扱う（デバイスパスを禁止）。
            if (IsDevicePath(inputFolder) || IsDevicePath(outputPath))
                throw new OutputPathException("InvalidOutputPath");

            string inputRoot = Path.GetFullPath(inputFolder);
            string fullOutputPath = Path.GetFullPath(outputPath);

            if (!Directory.Exists(inputRoot))
                throw new OutputPathException("InvalidInputFolder");

            // 実在するファイルかどうかに関係なく、入力配下を禁止する。
            if (IsSameOrDescendant(inputRoot, fullOutputPath))
                throw new OutputPathException("OutputInsideInput");

            string fileName = Path.GetFileName(fullOutputPath);

            if (string.IsNullOrWhiteSpace(fileName) ||
                fileName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
                fileName.EndsWith(' ') || fileName.EndsWith('.') ||
                Directory.Exists(fullOutputPath))
            {
                throw new OutputPathException("InvalidOutputPath");
            }

            string? outputDirectory = Path.GetDirectoryName(fullOutputPath);

            if (string.IsNullOrWhiteSpace(outputDirectory) ||
                !Directory.Exists(outputDirectory))
            {
                throw new OutputPathException("OutputFolderNotExist");
            }

            // ジャンクション、シンボリックリンク、短いファイル名などの
            // 別名経由でも入力配下を参照していないか確認する。
            // 実体の確認に失敗した場合は安全のため処理を中止する。
            string resolvedInput = GetFinalPath(inputRoot);
            string resolvedOutputDirectory = GetFinalPath(outputDirectory);

            if (IsSameOrDescendant(resolvedInput, resolvedOutputDirectory))
                throw new OutputPathException("OutputInsideInput");

            FileAttributes? outputAttributes = GetExistingFileAttributes(fullOutputPath);

            if (outputAttributes.HasValue)
            {
                if ((outputAttributes.Value &
                    (FileAttributes.Directory | FileAttributes.ReparsePoint)) != 0)
                {
                    throw new OutputPathException("UnsafeOutputLink");
                }

                // 入力にファイルのシンボリックリンクがあり、そのリンク先が
                // 入力外の既存出力先でも、読み込み元の上書きを禁止する。
                if (scannedFiles != null)
                {
                    string resolvedOutput = GetFinalPath(fullOutputPath);

                    foreach (ScannedFile file in scannedFiles)
                    {
                        if (string.Equals(Path.GetFullPath(file.FullPath),
                            fullOutputPath, StringComparison.OrdinalIgnoreCase))
                        {
                            throw new OutputPathException("OutputSameAsSource");
                        }

                        FileAttributes? sourceAttributes =
                            GetExistingFileAttributes(file.FullPath);

                        if (sourceAttributes.HasValue &&
                            (sourceAttributes.Value & FileAttributes.ReparsePoint) != 0)
                        {
                            string resolvedSource = GetFinalPath(file.FullPath);

                            if (string.Equals(resolvedSource, resolvedOutput,
                                StringComparison.OrdinalIgnoreCase))
                            {
                                throw new OutputPathException("OutputSameAsSource");
                            }
                        }
                    }
                }
            }

            return fullOutputPath;
        }

        private static bool IsDevicePath(string path)
        {
            string normalized = path.Replace('/', '\\');
            return normalized.StartsWith(@"\\?\", StringComparison.Ordinal) ||
                   normalized.StartsWith(@"\\.\", StringComparison.Ordinal) ||
                   normalized.StartsWith(@"\??\", StringComparison.Ordinal);
        }

        private static bool IsSameOrDescendant(string directory, string path)
        {
            // 区切り文字を含めて比較し、ProjectとProjectBackupを区別する。
            string folder = directory.TrimEnd('\\', '/');
            string candidate = path.TrimEnd('\\', '/');

            return string.Equals(folder, candidate, StringComparison.OrdinalIgnoreCase) ||
                   candidate.StartsWith(folder + "\\", StringComparison.OrdinalIgnoreCase);
        }

        private static FileAttributes? GetExistingFileAttributes(string path)
        {
            try
            {
                return File.GetAttributes(path);
            }
            catch (FileNotFoundException)
            {
                return null;
            }
        }

        /// <summary>
        /// Windowsが実際に開いたファイル・フォルダの正規化済みパスを取得する。
        /// ローカルではボリュームGUIDを優先し、ネットワーク等ではDOS形式を使用。
        /// </summary>
        private static string GetFinalPath(string path)
        {
            using SafeFileHandle handle = CreateFileW(
                path, 0, FileShare.ReadWrite | FileShare.Delete,
                IntPtr.Zero, OpenExisting, FileFlagBackupSemantics, IntPtr.Zero);

            if (handle.IsInvalid)
                throw new Win32Exception(Marshal.GetLastWin32Error());

            string? resolved = TryGetFinalPath(handle, VolumeNameGuid) ??
                               TryGetFinalPath(handle, VolumeNameDos);

            return resolved ??
                throw new Win32Exception(Marshal.GetLastWin32Error());
        }

        private static string? TryGetFinalPath(SafeFileHandle handle, uint flags)
        {
            var buffer = new StringBuilder(512);

            while (true)
            {
                uint length = GetFinalPathNameByHandleW(
                    handle, buffer, (uint)buffer.Capacity, flags);

                if (length == 0)
                    return null;

                if (length < (uint)buffer.Capacity)
                    return buffer.ToString();

                buffer = new StringBuilder(checked((int)length + 1));
            }
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode,
            SetLastError = true, ExactSpelling = true)]
        private static extern SafeFileHandle CreateFileW(
            string fileName, uint desiredAccess, FileShare shareMode,
            IntPtr securityAttributes, uint creationDisposition,
            uint flagsAndAttributes, IntPtr templateFile);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode,
            SetLastError = true, ExactSpelling = true)]
        private static extern uint GetFinalPathNameByHandleW(
            SafeFileHandle file, [Out] StringBuilder filePath,
            uint filePathLength, uint flags);
    }
}
