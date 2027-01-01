using System.Globalization;
using System.IO;

namespace SourceCode2OneText.Models
{
    public sealed record OutputOptions(
        string DirectoryPath,
        string BaseName,
        string Extension,
        bool AutoSplit,
        int MaxLines,
        int MaxSizeKiB)
    {
        public const int DefaultMaxLines = 10000;
        public const int DefaultMaxSizeKiB = 256;
        public const int MinimumLines = 12;
        public const int MaximumLines = 10000000;
        public const int MinimumSizeKiB = 1;
        public const int MaximumSizeKiB = 1048576;

        public long MaxBytes => (long)MaxSizeKiB * 1024;

        public string GetPath(int partNumber = 1) =>
            Path.Combine(DirectoryPath, BaseName +
                (AutoSplit ? "_" + partNumber.ToString("D3", CultureInfo.InvariantCulture) : "") +
                Extension);

        public static bool IsValidBaseName(string name)
        {
            if (string.IsNullOrWhiteSpace(name) ||
                name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
                name.EndsWith('.') || name.EndsWith(' ') ||
                name.EndsWith(".md", StringComparison.OrdinalIgnoreCase) ||
                name.EndsWith(".txt", StringComparison.OrdinalIgnoreCase))
                return false;

            // Windowsの予約デバイス名は拡張子を付けても使用しない。
            string first = name.Split('.')[0].TrimEnd(' ').ToUpperInvariant();
            if (first is "CON" or "PRN" or "AUX" or "NUL" or "CONIN$" or "CONOUT$" ||
                (first.Length == 4 &&
                 (first.StartsWith("COM", StringComparison.Ordinal) ||
                  first.StartsWith("LPT", StringComparison.Ordinal)) &&
                 "123456789¹²³".Contains(first[3])))
                return false;

            return true;
        }
    }
}
