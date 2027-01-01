using Microsoft.Win32;
using SourceCode2OneText.Models;
using SourceCode2OneText.Services;
using System.IO;
using System.Windows;
using System.Windows.Controls;

namespace SourceCode2OneText
{
    public partial class MainWindow : Window
    {
        private readonly SettingsService _settingsService;
        private readonly LanguageService _languageService;

        private AppSettings _settings;

        private bool _isInitializing = true;

        // 検索結果を保持
        private List<ScannedFile> _scannedFiles = new();

        // 結合処理のキャンセル管理
        private CancellationTokenSource? _mergeCts;

        public MainWindow()
        {
            InitializeComponent();

            _settingsService = new SettingsService();
            _languageService = new LanguageService();

            // 保存済み設定を読み込む
            _settings = _settingsService.Load();

            // 設定内容を画面に反映
            ApplySettingsToUI();

            // 言語を反映
            _languageService.SetLanguage(_settings.AppLanguage);

            _isInitializing = false;

            StatusTextBlock.Text =
                _settings.AppLanguage == "ja" ? "準備完了" : "Ready";
        }

        /// <summary>
        /// 保存された設定を画面に反映する
        /// </summary>
        private void ApplySettingsToUI()
        {
            LanguageComboBox.SelectedValue = _settings.AppLanguage;

            BinCheckBox.IsChecked =
                _settings.SelectedExcludedPresets.Contains("bin");

            ObjCheckBox.IsChecked =
                _settings.SelectedExcludedPresets.Contains("obj");

            VsCheckBox.IsChecked =
                _settings.SelectedExcludedPresets.Contains(".vs");

            GitCheckBox.IsChecked =
                _settings.SelectedExcludedPresets.Contains(".git");

            PackagesCheckBox.IsChecked =
                _settings.SelectedExcludedPresets.Contains("packages");

            NodeModulesCheckBox.IsChecked =
                _settings.SelectedExcludedPresets.Contains("node_modules");

            PycacheCheckBox.IsChecked =
                _settings.SelectedExcludedPresets.Contains("__pycache__");

            VenvCheckBox.IsChecked =
                _settings.SelectedExcludedPresets.Contains(".venv");

            CustomExclusionsTextBox.Text =
                _settings.CustomExcludedFolders;
        }

        /// <summary>
        /// 画面の設定を保存する
        /// </summary>
        private void SaveSettings()
        {
            _settings.AppLanguage =
                LanguageComboBox.SelectedValue as string ?? "ja";

            _settings.SelectedExcludedPresets = [];

            if (BinCheckBox.IsChecked == true)
                _settings.SelectedExcludedPresets.Add("bin");

            if (ObjCheckBox.IsChecked == true)
                _settings.SelectedExcludedPresets.Add("obj");

            if (VsCheckBox.IsChecked == true)
                _settings.SelectedExcludedPresets.Add(".vs");

            if (GitCheckBox.IsChecked == true)
                _settings.SelectedExcludedPresets.Add(".git");

            if (PackagesCheckBox.IsChecked == true)
                _settings.SelectedExcludedPresets.Add("packages");

            if (NodeModulesCheckBox.IsChecked == true)
                _settings.SelectedExcludedPresets.Add("node_modules");

            if (PycacheCheckBox.IsChecked == true)
                _settings.SelectedExcludedPresets.Add("__pycache__");

            if (VenvCheckBox.IsChecked == true)
                _settings.SelectedExcludedPresets.Add(".venv");

            _settings.CustomExcludedFolders =
                CustomExclusionsTextBox.Text;

            _settingsService.Save(_settings);
        }

        /// <summary>
        /// ファイル一覧の表示ラベルを現在の言語に更新
        /// </summary>
        private void UpdateFileDisplayLabels()
        {
            foreach (ScannedFile file in _scannedFiles)
            {
                // ファイル種別
                file.TypeLabel = file.ContentType switch
                {
                    FileContentType.Text =>
                        Application.Current.FindResource("FileTypeText").ToString()!,

                    FileContentType.Binary =>
                        Application.Current.FindResource("FileTypeBinary").ToString()!,

                    _ => ""
                };

                // 文字コード
                if (file.ContentType == FileContentType.Binary)
                {
                    file.EncodingLabel =
                        Application.Current.FindResource(
                            "FileTypeNotApplicable").ToString()!;
                }
                else if (file.TextEncoding == null)
                {
                    file.EncodingLabel =
                        Application.Current.FindResource(
                            "UnknownEncoding").ToString()!;
                }
                else
                {
                    file.EncodingLabel =
                        EncodingDetector.GetLabel(file.TextEncoding)
                        + (file.HasBom ? " BOM" : "");
                }
            }

            // 一覧表示を更新
            FileListBox.Items.Refresh();
        }

        /// <summary>
        /// 言語切り替え
        /// </summary>
        private void LanguageComboBox_SelectionChanged(
            object sender,
            SelectionChangedEventArgs e)
        {
            if (_isInitializing)
                return;

            string language =
                LanguageComboBox.SelectedValue as string ?? "ja";

            _languageService.SetLanguage(language);

            SaveSettings();

            // ファイル一覧の表示言語を更新
            UpdateFileDisplayLabels();

            StatusTextBlock.Text =
                Application.Current.FindResource("Ready").ToString()!;
        }

        /// <summary>
        /// プリセット設定変更時
        /// </summary>
        private void PresetCheckBox_Changed(
            object sender,
            RoutedEventArgs e)
        {
            if (_isInitializing)
                return;

            SaveSettings();
        }

        /// <summary>
        /// カスタム除外設定変更時
        /// </summary>
        private void CustomExclusionsTextBox_LostFocus(
            object sender,
            RoutedEventArgs e)
        {
            if (_isInitializing)
                return;

            SaveSettings();
        }

        /// <summary>
        /// デフォルト設定に戻す
        /// </summary>
        private void DefaultExclusions_Click(
            object sender,
            RoutedEventArgs e)
        {
            BinCheckBox.IsChecked = true;
            ObjCheckBox.IsChecked = true;
            VsCheckBox.IsChecked = true;
            GitCheckBox.IsChecked = true;
            PackagesCheckBox.IsChecked = true;

            NodeModulesCheckBox.IsChecked = false;
            PycacheCheckBox.IsChecked = false;
            VenvCheckBox.IsChecked = false;

            SaveSettings();
        }

        /// <summary>
        /// すべて選択
        /// </summary>
        private void SelectAllExclusions_Click(
            object sender,
            RoutedEventArgs e)
        {
            BinCheckBox.IsChecked = true;
            ObjCheckBox.IsChecked = true;
            VsCheckBox.IsChecked = true;
            GitCheckBox.IsChecked = true;
            PackagesCheckBox.IsChecked = true;
            NodeModulesCheckBox.IsChecked = true;
            PycacheCheckBox.IsChecked = true;
            VenvCheckBox.IsChecked = true;

            SaveSettings();
        }

        /// <summary>
        /// すべて解除
        /// </summary>
        private void ClearAllExclusions_Click(
            object sender,
            RoutedEventArgs e)
        {
            BinCheckBox.IsChecked = false;
            ObjCheckBox.IsChecked = false;
            VsCheckBox.IsChecked = false;
            GitCheckBox.IsChecked = false;
            PackagesCheckBox.IsChecked = false;
            NodeModulesCheckBox.IsChecked = false;
            PycacheCheckBox.IsChecked = false;
            VenvCheckBox.IsChecked = false;

            SaveSettings();
        }

        /// <summary>
        /// 入力フォルダ選択
        /// </summary>
        private void BrowseInputFolder_Click(
            object sender,
            RoutedEventArgs e)
        {
            var dialog = new OpenFolderDialog
            {
                Title = _settings.AppLanguage == "ja"
                    ? "入力フォルダを選択"
                    : "Select Input Folder"
            };

            if (dialog.ShowDialog() == true)
            {
                InputFolderTextBox.Text = dialog.FolderName;
            }
        }

        /// <summary>
        /// 出力ファイル選択
        /// </summary>
        private void BrowseOutputFile_Click(
            object sender,
            RoutedEventArgs e)
        {
            var dialog = new SaveFileDialog
            {
                Title = _settings.AppLanguage == "ja"
                    ? "出力ファイルを指定"
                    : "Select Output File",

                Filter = "Markdown (*.md)|*.md|Text (*.txt)|*.txt",
                DefaultExt = ".md",
                AddExtension = true
            };

            if (dialog.ShowDialog() == true)
            {
                OutputFileTextBox.Text = dialog.FileName;
            }
        }

        /// <summary>
        /// ファイル検索とファイル種別判定
        /// </summary>
        private async void ScanFiles_Click(
            object sender,
            RoutedEventArgs e)
        {
            string inputFolder = InputFolderTextBox.Text.Trim();
            string outputFile = OutputFileTextBox.Text.Trim();

            // 入力フォルダの確認
            if (string.IsNullOrWhiteSpace(inputFolder))
            {
                MessageBox.Show(
                    Application.Current.FindResource(
                        "PleaseSpecifyInputFolder").ToString(),
                    "SourceCode2OneText",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);

                return;
            }

            if (!Directory.Exists(inputFolder))
            {
                MessageBox.Show(
                    Application.Current.FindResource(
                        "InputFolderNotExist").ToString(),
                    "SourceCode2OneText",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);

                return;
            }

            // 除外フォルダ名をまとめる
            var excludedFolders = new List<string>(
                _settings.SelectedExcludedPresets);

            var customFolders = CustomExclusionsTextBox.Text
                .Split(
                    ',',
                    StringSplitOptions.RemoveEmptyEntries |
                    StringSplitOptions.TrimEntries);

            excludedFolders.AddRange(customFolders);

            // 表示を初期化
            FileCountTextBlock.Text = "0";
            TextFileCountTextBlock.Text = "0";
            BinaryFileCountTextBlock.Text = "0";

            _scannedFiles.Clear();
            StartButton.IsEnabled = false;

            FileListBox.ItemsSource = null;
            ProgressBar.Value = 0;

            StatusTextBlock.Text =
                Application.Current.FindResource("Scanning").ToString()!;

            try
            {
                var scanner = new FileScanner();
                var detector = new FileTypeDetector();
                var encodingDetector = new EncodingDetector();

                // 検索と判定をバックグラウンドで実行
                List<ScannedFile> results = await Task.Run(() =>
                {
                    List<ScannedFile> files = scanner.Scan(
                        inputFolder,
                        excludedFolders,
                        string.IsNullOrWhiteSpace(outputFile)
                            ? null
                            : outputFile);

                    foreach (ScannedFile file in files)
                    {
                        FileContentType contentType =
                            detector.Detect(file.FullPath);

                        // ファイルサイズを取得
                        file.FileSize = new FileInfo(file.FullPath).Length;

                        file.ContentType = contentType;

                        // テキストファイルだけ文字コードを判定
                        if (contentType == FileContentType.Text)
                        {
                            var encodingResult =
                                encodingDetector.Detect(file.FullPath);

                            file.TextEncoding = encodingResult.Encoding;
                            file.HasBom = encodingResult.HasBom;
                        }
                        else
                        {
                            file.TextEncoding = null;
                            file.HasBom = false;
                        }
                    }

                    return files;
                });

                // 種別ごとの件数を集計
                int textCount = results.Count(
                    file => file.ContentType == FileContentType.Text);

                int binaryCount = results.Count(
                    file => file.ContentType == FileContentType.Binary);

                // 検索結果を保持
                _scannedFiles = results;

                // 結果を画面に反映
                FileListBox.ItemsSource = results;

                // 表示ラベルを現在の言語に更新
                UpdateFileDisplayLabels();

                FileCountTextBlock.Text = results.Count.ToString("N0");
                TextFileCountTextBlock.Text = textCount.ToString("N0");
                BinaryFileCountTextBlock.Text = binaryCount.ToString("N0");

                // 対象ファイルが1件以上あれば出力可能
                StartButton.IsEnabled = results.Count > 0;

                ProgressBar.Value = 100;

                StatusTextBlock.Text =
                    Application.Current.FindResource("ScanCompleted").ToString()!;

                if (results.Count == 0)
                {
                    MessageBox.Show(
                        Application.Current.FindResource(
                            "NoFilesFound").ToString(),
                        "SourceCode2OneText",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information);
                }
            }
            catch (Exception ex)
            {
                StatusTextBlock.Text =
                    Application.Current.FindResource("ScanError").ToString()!;

                FileListBox.ItemsSource = null;

                FileCountTextBlock.Text = "0";
                TextFileCountTextBlock.Text = "0";
                BinaryFileCountTextBlock.Text = "0";

                _scannedFiles.Clear();
                StartButton.IsEnabled = false;

                ProgressBar.Value = 0;

                string errorMessage =
                    Application.Current.FindResource(
                        "ScanErrorMessage").ToString()!;

                MessageBox.Show(
                    $"{errorMessage}\n\n{ex.Message}",
                    "SourceCode2OneText",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }

        /// <summary>
        /// 結合開始
        /// </summary>
        private async void StartMerge_Click(
            object sender,
            RoutedEventArgs e)
        {
            string GetText(string key) =>
                Application.Current.FindResource(key).ToString()!;

            string inputFolder = InputFolderTextBox.Text.Trim();
            string outputFile = OutputFileTextBox.Text.Trim();

            // 入力フォルダ確認
            if (string.IsNullOrWhiteSpace(inputFolder) ||
                !Directory.Exists(inputFolder))
            {
                MessageBox.Show(
                    GetText("InvalidInputFolder"),
                    "SourceCode2OneText",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);

                return;
            }

            // 出力ファイル確認
            if (string.IsNullOrWhiteSpace(outputFile))
            {
                MessageBox.Show(
                    GetText("SpecifyOutputFile"),
                    "SourceCode2OneText",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);

                return;
            }

            // 検索結果確認
            if (_scannedFiles.Count == 0)
            {
                MessageBox.Show(
                    GetText("ScanBeforeMerge"),
                    "SourceCode2OneText",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);

                return;
            }

            string fullOutputPath;

            try
            {
                // 出力パスを正規化
                fullOutputPath = Path.GetFullPath(outputFile);

                // 検索対象の除外フォルダ名を取得
                var excludedFolders = new List<string>(
                    _settings.SelectedExcludedPresets);

                var customFolders = CustomExclusionsTextBox.Text
                    .Split(
                        ',',
                        StringSplitOptions.RemoveEmptyEntries |
                        StringSplitOptions.TrimEntries);

                excludedFolders.AddRange(customFolders);

                // 出力ファイルを除外せずに、元ファイルのパスを確認する
                var scanner = new FileScanner();

                List<ScannedFile> sourceFiles = scanner.Scan(
                    inputFolder,
                    excludedFolders);

                bool isSourceFile = sourceFiles.Any(file =>
                    string.Equals(
                        file.FullPath,
                        fullOutputPath,
                        StringComparison.OrdinalIgnoreCase));

                if (isSourceFile)
                {
                    MessageBox.Show(
                        GetText("OutputSameAsSource"),
                        "SourceCode2OneText",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);

                    return;
                }

                // 出力先フォルダ確認
                string? outputDirectory =
                    Path.GetDirectoryName(fullOutputPath);

                if (string.IsNullOrWhiteSpace(outputDirectory) ||
                    !Directory.Exists(outputDirectory))
                {
                    MessageBox.Show(
                        GetText("OutputFolderNotExist"),
                        "SourceCode2OneText",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);

                    return;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"{GetText("InvalidOutputPath")}\n\n{ex.Message}",
                    "SourceCode2OneText",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);

                return;
            }

            // 文字コード判定不能ファイルの確認
            ScannedFile? unknownEncodingFile = _scannedFiles.FirstOrDefault(
                file =>
                    file.ContentType == FileContentType.Text &&
                    file.TextEncoding == null);

            if (unknownEncodingFile != null)
            {
                MessageBox.Show(
                    $"{GetText("UnknownEncodingFile")}\n\n" +
                    $"{unknownEncodingFile.RelativePath}\n\n" +
                    GetText("OperationCanceledMessage"),
                    "SourceCode2OneText",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);

                return;
            }

            // 既存ファイルの上書き確認
            if (File.Exists(fullOutputPath))
            {
                MessageBoxResult result = MessageBox.Show(
                    GetText("OverwriteConfirm"),
                    "SourceCode2OneText",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning);

                if (result != MessageBoxResult.Yes)
                {
                    return;
                }
            }

            var cts = new CancellationTokenSource();
            _mergeCts = cts;

            ScanButton.IsEnabled = false;
            StartButton.IsEnabled = false;
            CancelButton.IsEnabled = true;

            ProgressBar.Value = 0;
            StatusTextBlock.Text = GetText("Merging");

            try
            {
                var progress = new Progress<int>(value =>
                {
                    ProgressBar.Value = value;
                });

                var mergeService = new FileMergeService();

                await Task.Run(() =>
                    mergeService.MergeAsync(
                        _scannedFiles,
                        fullOutputPath,
                        inputFolder,
                        "SourceCode2OneText",
                        progress,
                        cts.Token));

                ProgressBar.Value = 100;
                StatusTextBlock.Text = GetText("MergeCompleted");

                MessageBox.Show(
                    $"{GetText("MergeSuccessMessage")}\n\n" +
                    $"{GetText("OutputLabel")}\n{fullOutputPath}",
                    "SourceCode2OneText",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            catch (OperationCanceledException)
            {
                StatusTextBlock.Text = GetText("MergeCanceled");
                ProgressBar.Value = 0;

                MessageBox.Show(
                    GetText("MergeCanceledMessage"),
                    "SourceCode2OneText",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                StatusTextBlock.Text = GetText("MergeError");
                ProgressBar.Value = 0;

                MessageBox.Show(
                    $"{GetText("MergeErrorMessage")}\n\n{ex.Message}",
                    "SourceCode2OneText",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
            finally
            {
                cts.Dispose();
                _mergeCts = null;

                ScanButton.IsEnabled = true;
                StartButton.IsEnabled = _scannedFiles.Count > 0;
                CancelButton.IsEnabled = false;
            }
        }

        /// <summary>
        /// 結合キャンセル
        /// </summary>
        private void CancelMerge_Click(
            object sender,
            RoutedEventArgs e)
        {
            _mergeCts?.Cancel();

            CancelButton.IsEnabled = false;

            StatusTextBlock.Text =
                Application.Current.FindResource("Canceling").ToString()!;
        }

    }
}