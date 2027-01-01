
using System.IO;
using System.Text;

namespace SourceCode2OneText.Services
{
    public class EncodingDetector
    {
        private const int SampleSize = 8192;

        private static readonly Encoding Utf8Strict =
            new UTF8Encoding(false, true);

        private static readonly Encoding Utf16LeStrict =
            new UnicodeEncoding(false, false, true);

        private static readonly Encoding Utf16BeStrict =
            new UnicodeEncoding(true, false, true);

        private static readonly Encoding Utf32LeStrict =
            new UTF32Encoding(false, false, true);

        private static readonly Encoding Utf32BeStrict =
            new UTF32Encoding(true, false, true);

        public EncodingDetector()
        {
            // Shift_JISを利用可能にする
            Encoding.RegisterProvider(
                CodePagesEncodingProvider.Instance);
        }

        public (Encoding? Encoding, bool HasBom) Detect(string filePath)
        {
            using var stream = new FileStream(
                filePath,
                FileMode.Open,
                FileAccess.Read,
                FileShare.Read);

            byte[] sample = new byte[SampleSize];
            int bytesRead = stream.Read(
                sample, 0, sample.Length);

            // 空ファイルはUTF-8として扱う
            if (bytesRead == 0)
                return (Utf8Strict, false);

            // BOM判定
            Encoding? bomEncoding =
                DetectBom(sample, bytesRead);

            if (bomEncoding != null)
                return (bomEncoding, true);

            // BOMなしUTF-16の可能性を確認
            Encoding? utf16Encoding =
                DetectUtf16(sample, bytesRead);

            if (utf16Encoding != null &&
                CanDecode(filePath, utf16Encoding))
            {
                return (utf16Encoding, false);
            }

            // UTF-8を厳密に検証
            if (CanDecode(filePath, Utf8Strict))
                return (Utf8Strict, false);

            // Shift_JISを検証
            Encoding shiftJis = Encoding.GetEncoding(
                932,
                EncoderFallback.ExceptionFallback,
                DecoderFallback.ExceptionFallback);

            if (CanDecode(filePath, shiftJis))
                return (shiftJis, false);

            // いずれにも該当しない
            return (null, false);
        }

        private static Encoding? DetectBom(
            byte[] buffer,
            int length)
        {
            // UTF-32 LE（UTF-16 LEより先に判定）
            if (length >= 4 &&
                buffer[0] == 0xFF &&
                buffer[1] == 0xFE &&
                buffer[2] == 0x00 &&
                buffer[3] == 0x00)
                return Utf32LeStrict;

            // UTF-32 BE
            if (length >= 4 &&
                buffer[0] == 0x00 &&
                buffer[1] == 0x00 &&
                buffer[2] == 0xFE &&
                buffer[3] == 0xFF)
                return Utf32BeStrict;

            // UTF-8 BOM
            if (length >= 3 &&
                buffer[0] == 0xEF &&
                buffer[1] == 0xBB &&
                buffer[2] == 0xBF)
                return Utf8Strict;

            // UTF-16 LE
            if (length >= 2 &&
                buffer[0] == 0xFF &&
                buffer[1] == 0xFE)
                return Utf16LeStrict;

            // UTF-16 BE
            if (length >= 2 &&
                buffer[0] == 0xFE &&
                buffer[1] == 0xFF)
                return Utf16BeStrict;

            return null;
        }

        private static Encoding? DetectUtf16(
            byte[] buffer,
            int length)
        {
            if (length < 4)
                return null;

            int evenZeroCount = 0;
            int oddZeroCount = 0;
            int pairCount = length / 2;

            for (int i = 0; i + 1 < length; i += 2)
            {
                if (buffer[i] == 0)
                    evenZeroCount++;

                if (buffer[i + 1] == 0)
                    oddZeroCount++;
            }

            double evenRatio =
                (double)evenZeroCount / pairCount;

            double oddRatio =
                (double)oddZeroCount / pairCount;

            if (oddRatio >= 0.30)
                return Utf16LeStrict;

            if (evenRatio >= 0.30)
                return Utf16BeStrict;

            return null;
        }

        private static bool CanDecode(
            string filePath,
            Encoding encoding)
        {
            try
            {
                using var stream = new FileStream(
                    filePath,
                    FileMode.Open,
                    FileAccess.Read,
                    FileShare.Read);

                Decoder decoder = encoding.GetDecoder();

                byte[] input = new byte[SampleSize];

                char[] output = new char[
                    encoding.GetMaxCharCount(SampleSize)];

                int bytesRead;

                while ((bytesRead = stream.Read(
                    input, 0, input.Length)) > 0)
                {
                    int offset = 0;

                    while (offset < bytesRead)
                    {
                        decoder.Convert(
                            input,
                            offset,
                            bytesRead - offset,
                            output,
                            0,
                            output.Length,
                            false,
                            out int bytesUsed,
                            out _,
                            out _);

                        if (bytesUsed == 0)
                            return false;

                        offset += bytesUsed;
                    }
                }

                // 最後に未完了の文字が残っていないか確認
                decoder.Convert(
                    Array.Empty<byte>(),
                    0,
                    0,
                    output,
                    0,
                    output.Length,
                    true,
                    out _,
                    out _,
                    out _);

                return true;
            }
            catch (DecoderFallbackException)
            {
                return false;
            }
        }

        public static string GetLabel(Encoding? encoding)
        {
            if (encoding == null)
                return "Unknown";

            return encoding.CodePage switch
            {
                65001 => "UTF-8",
                1200 => "UTF-16 LE",
                1201 => "UTF-16 BE",
                12000 => "UTF-32 LE",
                12001 => "UTF-32 BE",
                932 => "Shift_JIS",
                _ => encoding.WebName
            };
        }
    }
}
