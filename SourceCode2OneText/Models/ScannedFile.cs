using System.Text;

namespace SourceCode2OneText.Models
{
    public class ScannedFile
    {
        public string FullPath { get; set; } = "";
        public string RelativePath { get; set; } = "";

        public FileContentType? ContentType { get; set; }
        public string TypeLabel { get; set; } = "";

        // ファイルサイズ（バイト）
        public long FileSize { get; set; }

        // 判定された文字コード
        public Encoding? TextEncoding { get; set; }

        // BOM の有無
        public bool HasBom { get; set; } = false;

        // 画面表示用の文字コード名
        public string EncodingLabel { get; set; } = "";
    }
}