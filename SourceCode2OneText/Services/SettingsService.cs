using SourceCode2OneText.Models;
using System.IO;
using System.Text.Json;

namespace SourceCode2OneText.Services
{
    public class SettingsService
    {
        private readonly string _settingsDirectory;
        private readonly string _settingsFilePath;

        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            WriteIndented = true
        };

        public SettingsService()
        {
            // アプリの実行フォルダを基準に設定ファイルの場所を決める
            string appDirectory = AppContext.BaseDirectory;

            _settingsDirectory = Path.Combine(
                appDirectory,
                "Settings"
            );

            _settingsFilePath = Path.Combine(
                _settingsDirectory,
                "settings.json"
            );
        }

        /// <summary>
        /// 設定を読み込む
        /// 設定ファイルが存在しない場合は初期設定を返す
        /// </summary>
        public AppSettings Load()
        {
            if (!File.Exists(_settingsFilePath))
            {
                return new AppSettings();
            }

            try
            {
                string json = File.ReadAllText(_settingsFilePath);

                AppSettings? settings =
                    JsonSerializer.Deserialize<AppSettings>(json);

                if (settings == null)
                {
                    return new AppSettings();
                }

                // 言語設定の不正値を補正
                if (settings.AppLanguage != "ja" &&
                    settings.AppLanguage != "en")
                {
                    settings.AppLanguage = "ja";
                }

                // 除外プリセットの不正値を除去
                string[] validPresets =
                [
                    "bin",
                    "obj",
                    ".vs",
                    ".git",
                    "packages",
                    "node_modules",
                    "__pycache__",
                    ".venv"
                ];

                settings.SelectedExcludedPresets ??= [];

                settings.SelectedExcludedPresets =
                    settings.SelectedExcludedPresets
                        .Where(x => validPresets.Contains(
                            x,
                            StringComparer.OrdinalIgnoreCase))
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .ToList();

                settings.CustomExcludedFolders ??= "";
                settings.SettingsVersion = 2;

                if (settings.MaxOutputLines < OutputOptions.MinimumLines ||
                    settings.MaxOutputLines > OutputOptions.MaximumLines)
                    settings.MaxOutputLines = OutputOptions.DefaultMaxLines;

                if (settings.MaxOutputSizeKiB < OutputOptions.MinimumSizeKiB ||
                    settings.MaxOutputSizeKiB > OutputOptions.MaximumSizeKiB)
                    settings.MaxOutputSizeKiB = OutputOptions.DefaultMaxSizeKiB;

                if (settings.OutputExtension != ".md" && settings.OutputExtension != ".txt")
                    settings.OutputExtension = ".md";

                return settings;
            }
            catch
            {
                // 読み込みに失敗した場合は初期設定を使用
                return new AppSettings();
            }
        }

        /// <summary>
        /// 設定を保存する
        /// </summary>
        public void Save(AppSettings settings)
        {
            Directory.CreateDirectory(_settingsDirectory);

            string json = JsonSerializer.Serialize(
                settings,
                JsonOptions
            );

            // 一時ファイルに書き込んでから本来の設定ファイルに置き換える
            string tempFilePath = _settingsFilePath + ".tmp";

            File.WriteAllText(tempFilePath, json);

            File.Move(
                tempFilePath,
                _settingsFilePath,
                overwrite: true
            );
        }
    }
}