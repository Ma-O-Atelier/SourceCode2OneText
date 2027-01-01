namespace SourceCode2OneText.Models
{
    public class AppSettings
    {
        /// <summary>
        /// 設定ファイルのバージョン
        /// </summary>
        public int SettingsVersion { get; set; } = 2;

        /// <summary>
        /// アプリの表示言語（ja / en）
        /// </summary>
        public string AppLanguage { get; set; } = "ja";

        /// <summary>
        /// 選択されている除外フォルダ（プリセット）
        /// </summary>
        public List<string> SelectedExcludedPresets { get; set; } =
        [
            "bin",
            "obj",
            ".vs",
            ".git",
            "packages"
        ];

        /// <summary>
        /// ユーザーが追加した除外フォルダ名
        /// カンマ区切り
        /// </summary>
        public string CustomExcludedFolders { get; set; } = "";

        public bool AutoSplitEnabled { get; set; } = false;
        public int MaxOutputLines { get; set; } = OutputOptions.DefaultMaxLines;
        public int MaxOutputSizeKiB { get; set; } = OutputOptions.DefaultMaxSizeKiB;
        public string OutputExtension { get; set; } = ".md";
    }
}