
using SourceCode2OneText.Models;
using System.Buffers.Binary;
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

            int bytesRead = 0;

            while (bytesRead < buffer.Length)
            {
                int count = stream.Read(
                    buffer,
                    bytesRead,
                    buffer.Length - bytesRead);

                if (count == 0)
                    break;

                bytesRead += count;
            }

            // 空ファイルはテキストとして扱う
            if (bytesRead == 0)
            {
                return FileContentType.Text;
            }

            // 既知のバイナリ形式を先に確認
            if (HasBinarySignature(buffer, bytesRead, stream.Length))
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
            int length,
            long fileLength)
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

            // .NET Portable PDB / CLIメタデータ
            if (HasPortableMetadataHeader(buffer, length))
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

            // PDF（バージョンを含むヘッダー行）
            if (HasPdfHeader(buffer, length))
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

            // GIF87a / GIF89a（論理画面と最初のブロックも確認）
            if (HasGifHeader(buffer, length))
            {
                return true;
            }

            // BMP（ファイルヘッダーとDIBヘッダーも確認）
            if (HasBmpHeader(buffer, length, fileLength))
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

            // Windows EXE / DLL（MZだけでなく後続ヘッダーも確認）
            if (HasExecutableHeader(buffer, length))
            {
                return true;
            }

            return false;
        }

        /// <summary>
        /// BSJBシグネチャとCLIメタデータルートの基本構造を確認する。
        /// </summary>
        private static bool HasPortableMetadataHeader(byte[] buffer, int length)
        {
            if (length < 20 ||
                !StartsWith(buffer, length, 0x42, 0x53, 0x4A, 0x42))
            {
                return false;
            }

            // 予約領域とバージョン文字列（4バイト境界に整列）を確認。
            uint reserved = BinaryPrimitives.ReadUInt32LittleEndian(
                buffer.AsSpan(8, 4));
            uint versionLength = BinaryPrimitives.ReadUInt32LittleEndian(
                buffer.AsSpan(12, 4));

            if (reserved != 0 ||
                versionLength < 4 ||
                versionLength % 4 != 0 ||
                versionLength > (uint)(length - 20))
            {
                return false;
            }

            // バージョン文字列の末尾と、その後のフラグ・ストリーム数の領域。
            return buffer[16 + (int)versionLength - 1] == 0;
        }

        /// <summary>
        /// PDFのヘッダー行を確認する。単なる"%PDF-"という文字列は除外する。
        /// </summary>
        private static bool HasPdfHeader(byte[] buffer, int length)
        {
            if (length < 9 ||
                !StartsWith(buffer, length, 0x25, 0x50, 0x44, 0x46, 0x2D))
            {
                return false;
            }

            // %PDF-x.y + 改行
            return buffer[5] >= (byte)'0' && buffer[5] <= (byte)'9' &&
                   buffer[6] == (byte)'.' &&
                   buffer[7] >= (byte)'0' && buffer[7] <= (byte)'9' &&
                   (buffer[8] == 0x0A || buffer[8] == 0x0D);
        }

        /// <summary>
        /// GIFの完全な識別子、論理画面記述子、最初のブロックを確認する。
        /// </summary>
        private static bool HasGifHeader(byte[] buffer, int length)
        {
            if (length < 14 ||
                !(StartsWith(buffer, length, 0x47, 0x49, 0x46, 0x38, 0x37, 0x61) ||
                  StartsWith(buffer, length, 0x47, 0x49, 0x46, 0x38, 0x39, 0x61)))
            {
                return false;
            }

            ushort width = BinaryPrimitives.ReadUInt16LittleEndian(
                buffer.AsSpan(6, 2));
            ushort height = BinaryPrimitives.ReadUInt16LittleEndian(
                buffer.AsSpan(8, 2));

            if (width == 0 || height == 0)
                return false;

            int firstBlockOffset = 13;
            byte packed = buffer[10];

            // グローバルカラーテーブルがある場合は、その直後を確認する。
            if ((packed & 0x80) != 0)
                firstBlockOffset += 3 * (1 << ((packed & 0x07) + 1));

            if (firstBlockOffset >= length)
                return false;

            byte blockType = buffer[firstBlockOffset];

            // 拡張ブロック、画像記述子、またはトレーラー。
            return blockType == 0x21 || blockType == 0x2C || blockType == 0x3B;
        }

        /// <summary>
        /// BMシグネチャ以外に、予約領域・ファイルサイズ・画像データ位置を確認する。
        /// </summary>
        private static bool HasBmpHeader(byte[] buffer, int length, long fileLength)
        {
            if (length < 26 ||
                !StartsWith(buffer, length, 0x42, 0x4D))
            {
                return false;
            }

            uint declaredSize = BinaryPrimitives.ReadUInt32LittleEndian(
                buffer.AsSpan(2, 4));
            uint reserved = BinaryPrimitives.ReadUInt32LittleEndian(
                buffer.AsSpan(6, 4));
            uint pixelOffset = BinaryPrimitives.ReadUInt32LittleEndian(
                buffer.AsSpan(10, 4));
            uint dibSize = BinaryPrimitives.ReadUInt32LittleEndian(
                buffer.AsSpan(14, 4));

            // 14バイトのファイルヘッダーにDIBヘッダーが続く。
            return reserved == 0 &&
                   dibSize >= 12 &&
                   pixelOffset >= 14L + dibSize &&
                   declaredSize >= pixelOffset &&
                   declaredSize <= fileLength;
        }

        /// <summary>
        /// MZシグネチャと、そのヘッダーが指すPE/NE/LE/LX識別子を確認する。
        /// サンプル外のヘッダーや旧形式は通常のバイナリ推定に委ねる。
        /// </summary>
        private static bool HasExecutableHeader(byte[] buffer, int length)
        {
            if (length < 64 ||
                !StartsWith(buffer, length, 0x4D, 0x5A))
            {
                return false;
            }

            uint headerOffset = BinaryPrimitives.ReadUInt32LittleEndian(
                buffer.AsSpan(0x3C, 4));

            if (headerOffset < 64 || headerOffset > (uint)(length - 2))
                return false;

            int offset = (int)headerOffset;
            byte first = buffer[offset];
            byte second = buffer[offset + 1];

            // PE
            if (offset <= length - 4 &&
                first == (byte)'P' && second == (byte)'E' &&
                buffer[offset + 2] == 0 && buffer[offset + 3] == 0)
            {
                return true;
            }

            // 旧Windows/OS2実行ファイル
            return (first == (byte)'N' && second == (byte)'E') ||
                   (first == (byte)'L' &&
                    (second == (byte)'E' || second == (byte)'X'));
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

            // EncodingDetectorと同じ優先順（LE → BE）で推定する。
            bool littleEndian = oddZeroRatio >= 0.30;

            if (!littleEndian && evenZeroRatio < 0.30)
                return false;

            int controlCount = 0;

            for (int i = 0; i + 1 < length; i += 2)
            {
                ushort codeUnit = littleEndian
                    ? BinaryPrimitives.ReadUInt16LittleEndian(buffer.AsSpan(i, 2))
                    : BinaryPrimitives.ReadUInt16BigEndian(buffer.AsSpan(i, 2));

                // NULが連続するバイナリをUTF-16テキストと誤認しない。
                if (codeUnit == 0)
                    return false;

                if ((codeUnit < 0x20 &&
                     codeUnit != 0x09 &&
                     codeUnit != 0x0A &&
                     codeUnit != 0x0C &&
                     codeUnit != 0x0D) ||
                    codeUnit == 0x7F)
                {
                    controlCount++;
                }
            }

            return (double)controlCount / pairCount < 0.01;
        }
    }
}
