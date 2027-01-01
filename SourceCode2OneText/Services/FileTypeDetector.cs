
using SourceCode2OneText.Models;
using System.IO;

namespace SourceCode2OneText.Services
{
    public class FileTypeDetector
    {
        // 判定に使用する最大読み込みサイズ
        private const int SampleSize = 8192;

        /// <summary>
        /// ファイルがテキストかバイナリかを判定する
        /// </summary>
        public FileContentType Detect(string filePath)
        {
            using var stream = new FileStream(
                filePath,
                FileMode.Open,
                FileAccess.Read,
                FileShare.Read);

            byte[] buffer = new byte[SampleSize];

            int bytesRead = stream.Read(
                buffer,
                0,
                buffer.Length);

            // 空ファイルはテキストとして扱う
            if (bytesRead == 0)
            {
                return FileContentType.Text;
            }

            // 既知のバイナリ形式を先に確認
            if (HasBinarySignature(buffer, bytesRead))
            {
                return FileContentType.Binary;
            }

            // BOMがあればテキストとして扱う
            if (HasTextBom(buffer, bytesRead))
            {
                return FileContentType.Text;
            }

            // BOMなしUTF-16の可能性を確認
            if (LooksLikeUtf16(buffer, bytesRead))
            {
                return FileContentType.Text;
            }

            // NULL文字は通常のテキストにはほぼ現れない
            for (int i = 0; i < bytesRead; i++)
            {
                if (buffer[i] == 0x00)
                {
                    return FileContentType.Binary;
                }
            }

            // テキストに通常現れない制御文字の割合を調べる
            int controlCharacterCount = 0;

            for (int i = 0; i < bytesRead; i++)
            {
                byte value = buffer[i];

                bool isControlCharacter =
                    (value < 0x20 &&
                     value != 0x09 &&
                     value != 0x0A &&
                     value != 0x0C &&
                     value != 0x0D)
                    || value == 0x7F;

                if (isControlCharacter)
                {
                    controlCharacterCount++;
                }
            }

            double controlRatio =
                (double)controlCharacterCount / bytesRead;

            if (controlRatio >= 0.01)
            {
                return FileContentType.Binary;
            }

            return FileContentType.Text;
        }

        /// <summary>
        /// 既知のバイナリ形式のシグネチャを確認する
        /// </summary>
        private static bool HasBinarySignature(
            byte[] buffer,
            int length)
        {
            // SQLite
            if (StartsWith(
                buffer, length,
                0x53, 0x51, 0x4C, 0x69,
                0x74, 0x65, 0x20, 0x66,
                0x6F, 0x72, 0x6D, 0x61,
                0x74, 0x20, 0x33, 0x00))
            {
                return true;
            }

            // .NET Portable PDB
            if (StartsWith(
                buffer, length,
                0x42, 0x53, 0x4A, 0x42))
            {
                return true;
            }

            // ZIP
            if (StartsWith(
                buffer, length,
                0x50, 0x4B, 0x03, 0x04)
                || StartsWith(
                buffer, length,
                0x50, 0x4B, 0x05, 0x06)
                || StartsWith(
                buffer, length,
                0x50, 0x4B, 0x07, 0x08))
            {
                return true;
            }

            // PDF
            if (StartsWith(
                buffer, length,
                0x25, 0x50, 0x44, 0x46, 0x2D))
            {
                return true;
            }

            // PNG
            if (StartsWith(
                buffer, length,
                0x89, 0x50, 0x4E, 0x47,
                0x0D, 0x0A, 0x1A, 0x0A))
            {
                return true;
            }

            // JPEG
            if (StartsWith(
                buffer, length,
                0xFF, 0xD8, 0xFF))
            {
                return true;
            }

            // GIF
            if (StartsWith(
                buffer, length,
                0x47, 0x49, 0x46, 0x38))
            {
                return true;
            }

            // BMP
            if (StartsWith(
                buffer, length,
                0x42, 0x4D))
            {
                return true;
            }

            // WebP (RIFF + WEBP)
            if (length >= 12 &&
                StartsWith(buffer, length,
                    0x52, 0x49, 0x46, 0x46) &&
                buffer[8] == 0x57 &&
                buffer[9] == 0x45 &&
                buffer[10] == 0x42 &&
                buffer[11] == 0x50)
            {
                return true;
            }

            // Windows EXE / DLL
            if (StartsWith(
                buffer, length,
                0x4D, 0x5A))
            {
                return true;
            }

            return false;
        }

        /// <summary>
        /// 指定されたバイト列で始まるか確認する
        /// </summary>
        private static bool StartsWith(
            byte[] buffer,
            int length,
            params byte[] signature)
        {
            if (length < signature.Length)
            {
                return false;
            }

            for (int i = 0; i < signature.Length; i++)
            {
                if (buffer[i] != signature[i])
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// テキスト系BOMの有無を確認する
        /// </summary>
        private static bool HasTextBom(
            byte[] buffer,
            int length)
        {
            // UTF-32 LE
            if (length >= 4 &&
                buffer[0] == 0xFF &&
                buffer[1] == 0xFE &&
                buffer[2] == 0x00 &&
                buffer[3] == 0x00)
            {
                return true;
            }

            // UTF-32 BE
            if (length >= 4 &&
                buffer[0] == 0x00 &&
                buffer[1] == 0x00 &&
                buffer[2] == 0xFE &&
                buffer[3] == 0xFF)
            {
                return true;
            }

            // UTF-8
            if (length >= 3 &&
                buffer[0] == 0xEF &&
                buffer[1] == 0xBB &&
                buffer[2] == 0xBF)
            {
                return true;
            }

            // UTF-16 LE
            if (length >= 2 &&
                buffer[0] == 0xFF &&
                buffer[1] == 0xFE)
            {
                return true;
            }

            // UTF-16 BE
            if (length >= 2 &&
                buffer[0] == 0xFE &&
                buffer[1] == 0xFF)
            {
                return true;
            }

            return false;
        }

        /// <summary>
        /// BOMなしUTF-16らしいデータかを推定する
        /// </summary>
        private static bool LooksLikeUtf16(
            byte[] buffer,
            int length)
        {
            if (length < 4)
            {
                return false;
            }

            int evenZeroCount = 0;
            int oddZeroCount = 0;
            int pairCount = length / 2;

            for (int i = 0; i + 1 < length; i += 2)
            {
                if (buffer[i] == 0)
                {
                    evenZeroCount++;
                }

                if (buffer[i + 1] == 0)
                {
                    oddZeroCount++;
                }
            }

            double evenZeroRatio =
                (double)evenZeroCount / pairCount;

            double oddZeroRatio =
                (double)oddZeroCount / pairCount;

            return evenZeroRatio >= 0.30 ||
                   oddZeroRatio >= 0.30;
        }
    }
}
