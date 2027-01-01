using Microsoft.Win32;
using SourceCode2OneText.Models;
using SourceCode2OneText.Services;
using System.IO;
using System.Globalization;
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
        private bool _isBusy;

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

            // 検索条件の変更を監視（初期設定の反映後に登録）
            InputFolderTextBox.TextChanged += (_, _) => InvalidateScanResults();
            OutputFolderTextBox.TextChanged += (_, _) => InvalidateScanResults();
            OutputNameTextBox.TextChanged += (_, _) =>
            {
                InvalidateScanResults();
                UpdateOutputPreview();
            };
            OutputFormatComboBox.SelectionChanged += (_, _) =>
            {
                InvalidateScanResults();
                UpdateOutputPreview();
                SaveSettings();
            };
            CustomExclusionsTextBox.TextChanged += (_, _) => InvalidateScanResults();

            _isInitializing = false;

            SetStatus("Ready");
            UpdateOutputPreview();
        }

        /// <summary>
        /// 現在の言語に連動する処理状況を表示する
        /// </summary>
        private void SetStatus(string resourceKey)
        {
            StatusTextBlock.SetResourceReference(
                TextBlock.TextProperty, resourceKey);
        }

        /// <summary>
        /// 検索結果とその表示をクリアする
        /// </summary>
        private void ClearScanResults()
        {
            FileListBox.ItemsSource = null;
            _scannedFiles.Clear();

            FileCountTextBlock.Text = "0";
            TextFileCountTextBlock.Text = "0";
            BinaryFileCountTextBlock.Text = "0";

            ProgressBar.Value = 0;
            StartButton.IsEnabled = false;
        }

        /// <summary>
        /// 検索条件を変更した場合に再検索を要求する
        /// </summary>
        private void InvalidateScanResults()
        {
            if (_isInitializing || _isBusy)
                return;

            ClearScanResults();
            SetStatus("ScanBeforeMerge");
        }

        /// <summary>
        /// 検索・結合中の条件変更と多重実行を防ぐ。
        /// キャンセルボタンは結合中のみ使用できる。
        /// </summary>
        private void SetWindowBusy(bool isBusy, bool allowCancel = false)
        {
            _isBusy = isBusy;

            LanguageComboBox.IsEnabled = !isBusy;
            InputOutputGroupBox.IsEnabled = !isBusy;
            FolderExclusionGroupBox.IsEnabled = !isBusy;

            ScanButton.IsEnabled = !isBusy;
            StartButton.IsEnabled = !isBusy && _scannedFiles.Count > 0;
            CancelButton.IsEnabled = isBusy && allowCancel;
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

            OutputFormatComboBox.SelectedValue = _settings.OutputExtension;
            AutoSplitCheckBox.IsChecked = _settings.AutoSplitEnabled;
            MaxLinesTextBox.Text = _settings.MaxOutputLines.ToString(CultureInfo.InvariantCulture);
            MaxSizeTextBox.Text = _settings.MaxOutputSizeKiB.ToString(CultureInfo.InvariantCulture);
            SplitLimitsGrid.IsEnabled = _settings.AutoSplitEnabled;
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

            _settings.AutoSplitEnabled = AutoSplitCheckBox.IsChecked == true;
            _settings.OutputExtension = OutputFormatComboBox.SelectedValue as string ?? ".md";

            if (int.TryParse(MaxLinesTextBox.Text.Trim(), out int maxLines) &&
                maxLines >= OutputOptions.MinimumLines && maxLines <= OutputOptions.MaximumLines)
                _settings.MaxOutputLines = maxLines;

            if (int.TryParse(MaxSizeTextBox.Text.Trim(), out int maxSize) &&
                maxSize >= OutputOptions.MinimumSizeKiB && maxSize <= OutputOptions.MaximumSizeKiB)
                _settings.MaxOutputSizeKiB = maxSize;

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
            UpdateOutputPreview();

            // 処理状況は動的リソースによって新しい言語に切り替わる
        }

        /// <summary>
        /// プリセット設定変更時
        /// </summary>
        private void PresetCheckBox_Changed(
            object sender,
            RoutedEventArgs e)
        {
            if (_isInitializing || _isBusy)
                return;

            InvalidateScanResults();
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
        /// 出力フォルダ選択
        /// </summary>
        private void BrowseOutputFolder_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new OpenFolderDialog
            {
                Title = GetText("SelectOutputFolder")
            };
            if (dialog.ShowDialog() == true)
                OutputFolderTextBox.Text = dialog.FolderName;
        }

        private string GetText(string key) =>
            Application.Current.FindResource(key).ToString()!;

        private void Warn(string message)
        {
            MessageBox.Show(message, "SourceCode2OneText",
                MessageBoxButton.OK, MessageBoxImage.Warning);
        }

        private void AutoSplit_Changed(object sender, RoutedEventArgs e)
        {
            if (_isInitializing || _isBusy)
                return;

            SplitLimitsGrid.IsEnabled = AutoSplitCheckBox.IsChecked == true;
            UpdateOutputPreview();
            SaveSettings();
        }

        private void SplitLimits_LostFocus(object sender, RoutedEventArgs e)
        {
            if (!_isInitializing)
                SaveSettings();
        }

        private void UpdateOutputPreview()
        {
            if (_isInitializing)
                return;

            string name = OutputNameTextBox.Text.Trim();
            if (name.Length == 0)
                name = "MyProject";
            string ext = OutputFormatComboBox.SelectedValue as string ?? ".md";
            string example = AutoSplitCheckBox.IsChecked == true
                ? $"{name}_001{ext}, {name}_002{ext}, ..."
                : name + ext;
            OutputPreviewTextBlock.Text = $"{GetText("OutputNameExample")} {example}";
        }

        private bool TryGetOutputOptions(string inputFolder, out OutputOptions options)
        {
            options = null!;
            string directory = OutputFolderTextBox.Text.Trim();
            string name = OutputNameTextBox.Text.Trim();
            if (directory.Length == 0)
            {
                Warn(GetText("SpecifyOutputFolder"));
                return false;
            }
            if (!OutputOptions.IsValidBaseName(name))
            {
                Warn(GetText("InvalidOutputName"));
                return false;
            }

            bool split = AutoSplitCheckBox.IsChecked == true;
            int lines = OutputOptions.DefaultMaxLines;
            int size = OutputOptions.DefaultMaxSizeKiB;
            if (split &&
                (!int.TryParse(MaxLinesTextBox.Text.Trim(), out lines) ||
                 lines < OutputOptions.MinimumLines || lines > OutputOptions.MaximumLines ||
                 !int.TryParse(MaxSizeTextBox.Text.Trim(), out size) ||
                 size < OutputOptions.MinimumSizeKiB || size > OutputOptions.MaximumSizeKiB))
            {
                Warn(GetText("InvalidSplitLimits"));
                return false;
            }

            try
            {
                directory = OutputPathGuard.ValidateDirectory(inputFolder, directory);
                string ext = OutputFormatComboBox.SelectedValue as string ?? ".md";
                if (ext != ".md" && ext != ".txt")
                    throw new OutputPathException("InvalidOutputPath");
                options = new OutputOptions(directory, name, ext, split, lines, size);
                return true;
            }
            catch (OutputPathException ex)
            {
                Warn(GetText(ex.ResourceKey));
            }
            catch (Exception ex)
            {
                Warn($"{GetText("InvalidOutputPath")}\n\n{ex.Message}");
            }

            return false;
        }

        /// <summary>
        /// ファイル検索とファイル種別判定
        /// </summary>
        private async void ScanFiles_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (_isBusy)
                return;

            string inputFolder = InputFolderTextBox.Text.Trim();
            string outputFolder = OutputFolderTextBox.Text.Trim();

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

            // 出力フォルダが指定済みなら検索前にも安全性を確認する。
            if (!string.IsNullOrWhiteSpace(outputFolder))
            {
                try
                {
                    OutputPathGuard.ValidateDirectory(inputFolder, outputFolder);
                }
                catch (OutputPathException ex)
                {
                    Warn(GetText(ex.ResourceKey));
                    return;
                }
                catch (Exception ex)
                {
                    Warn($"{GetText("InvalidOutputPath")}\n\n{ex.Message}");
                    return;
                }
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

            // 表示を初期化し、検索中の条件変更を禁止
            ClearScanResults();
            SetWindowBusy(true);
            SetStatus("Scanning");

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
                        excludedFolders);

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

                // 開始ボタンの有効化は finally で行う
                ProgressBar.Value = 100;
                SetStatus("ScanCompleted");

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
                ClearScanResults();
                SetStatus("ScanError");

                string errorMessage =
                    Application.Current.FindResource(
                        "ScanErrorMessage").ToString()!;

                MessageBox.Show(
                    $"{errorMessage}\n\n{ex.Message}",
                    "SourceCode2OneText",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
            finally
            {
                SetWindowBusy(false);
            }
        }

        /// <summary>
        /// 出力先の安全性を確認し、エラーを現在の言語で表示する。
        /// </summary>
        private bool TryValidateOutputPath(
            string inputFolder, string outputFile, out string fullOutputPath,
            IEnumerable<ScannedFile>? scannedFiles = null)
        {
            fullOutputPath = "";

            string GetText(string key) =>
                Application.Current.FindResource(key).ToString()!;

            try
            {
                fullOutputPath = OutputPathGuard.Validate(
                    inputFolder, outputFile, scannedFiles);
                return true;
            }
            catch (OutputPathException ex)
            {
                MessageBox.Show(
                    GetText(ex.ResourceKey),
                    "SourceCode2OneText",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"{GetText("InvalidOutputPath")}\n\n{ex.Message}",
                    "SourceCode2OneText",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }

            return false;
        }

        /// <summary>
        /// 結合開始
        /// </summary>
        private async void StartMerge_Click(object sender, RoutedEventArgs e)
        {
            if (_isBusy)
                return;

            string inputFolder = InputFolderTextBox.Text.Trim();
            if (string.IsNullOrWhiteSpace(inputFolder) || !Directory.Exists(inputFolder))
            {
                Warn(GetText("InvalidInputFolder"));
                return;
            }

            if (_scannedFiles.Count == 0)
            {
                Warn(GetText("ScanBeforeMerge"));
                return;
            }

            if (!TryGetOutputOptions(inputFolder, out OutputOptions options))
                return;

            ScannedFile? unknownEncodingFile = _scannedFiles.FirstOrDefault(
                file => file.ContentType == FileContentType.Text && file.TextEncoding == null);

            if (unknownEncodingFile != null)
            {
                Warn($"{GetText("UnknownEncodingFile")}\n\n{unknownEncodingFile.RelativePath}\n\n" +
                    GetText("OperationCanceledMessage"));
                return;
            }

            // 分割OFFは従来どおりの書き込み処理を使用。
            string fullOutputPath = "";
            bool overwriteExisting = false;
            if (!options.AutoSplit)
            {
                if (!TryValidateOutputPath(inputFolder, options.GetPath(), out fullOutputPath, _scannedFiles))
                    return;
                overwriteExisting = File.Exists(fullOutputPath);
                if (overwriteExisting &&
                    MessageBox.Show(GetText("OverwriteConfirm"), "SourceCode2OneText",
                        MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
                    return;
            }

            List<ScannedFile> filesToMerge = _scannedFiles.ToList();
            var cts = new CancellationTokenSource();
            _mergeCts = cts;

            SetWindowBusy(true, allowCancel: true);
            ProgressBar.Value = 0;
            SetStatus(options.AutoSplit ? "PlanningSplit" : "Merging");

            try
            {
                SaveSettings();
                var progress = new Progress<int>(value =>
                {
                    ProgressBar.Value = value;
                });

                string resultText;
                List<string> remainingBackups = [];
                if (options.AutoSplit)
                {
                    var splitService = new SplitMergeService();
                    SplitMergePlan plan = await Task.Run(() =>
                        splitService.PlanAsync(filesToMerge, inputFolder, options,
                            "SourceCode2OneText", progress, cts.Token));
                    cts.Token.ThrowIfCancellationRequested();

                    // 計画から正確な衝突ファイル一覧を作る。
                    var approved = new Dictionary<string, FileStamp>(StringComparer.OrdinalIgnoreCase);
                    foreach (PlannedOutput part in plan.Outputs)
                    {
                        if (File.Exists(part.Path))
                            approved[part.Path] = FileStamp.Read(part.Path);
                    }

                    var plannedPaths = new HashSet<string>(
                        plan.Outputs.Select(part => part.Path), StringComparer.OrdinalIgnoreCase);
                    List<string> stale = Directory.EnumerateFiles(options.DirectoryPath)
                        .Where(path => IsPreviousPart(path, options) && !plannedPaths.Contains(path))
                        .ToList();

                    if (approved.Count > 0 || stale.Count > 0)
                    {
                        var message = new List<string>();
                        if (approved.Count > 0)
                            message.Add(string.Format(GetText("SplitOverwriteConfirm"), approved.Count) +
                                "\n" + DescribeNames(approved.Keys));
                        if (stale.Count > 0)
                            message.Add(string.Format(GetText("SplitStaleWarning"), stale.Count) +
                                "\n" + DescribeNames(stale));
                        message.Add(GetText("SplitContinueQuestion"));

                        if (MessageBox.Show(string.Join("\n\n", message), "SourceCode2OneText",
                            MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
                        {
                            SetStatus("MergeCanceled");
                            ProgressBar.Value = 0;
                            return;
                        }
                    }

                    cts.Token.ThrowIfCancellationRequested();
                    SetStatus("Merging");
                    using PreparedSplitExport prepared = await Task.Run(() =>
                        splitService.StageAsync(plan, progress, cts.Token));
                    cts.Token.ThrowIfCancellationRequested();

                    // 複数ファイルの公開途中にキャンセルして不完全な組を残さない。
                    CancelButton.IsEnabled = false;
                    SetStatus("PublishingSplit");
                    remainingBackups = await Task.Run(() => prepared.Publish(approved));

                    resultText = $"{GetText("OutputLabel")}\n{options.DirectoryPath}\n" +
                        string.Format(GetText("SplitOutputCount"), plan.Outputs.Count) + "\n" +
                        DescribeNames(plannedPaths);
                }
                else
                {
                    var mergeService = new FileMergeService();
                    await Task.Run(() => mergeService.MergeAsync(
                        filesToMerge, fullOutputPath, inputFolder, "SourceCode2OneText",
                        overwriteExisting, progress, cts.Token));
                    resultText = $"{GetText("OutputLabel")}\n{fullOutputPath}";
                }

                ProgressBar.Value = 100;
                SetStatus("MergeCompleted");
                if (remainingBackups.Count > 0)
                    resultText += "\n\n" + GetText("SplitBackupRemaining") + "\n" +
                        string.Join("\n", remainingBackups);

                MessageBox.Show($"{GetText("MergeSuccessMessage")}\n\n{resultText}",
                    "SourceCode2OneText", MessageBoxButton.OK,
                    remainingBackups.Count > 0 ? MessageBoxImage.Warning : MessageBoxImage.Information);
            }
            catch (OperationCanceledException)
            {
                SetStatus("MergeCanceled");
                ProgressBar.Value = 0;
                MessageBox.Show(GetText("MergeCanceledMessage"), "SourceCode2OneText",
                    MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (SplitLineLimitException ex)
            {
                SetStatus("MergeError");
                ProgressBar.Value = 0;
                Warn(string.Format(GetText("SplitLineTooLarge"),
                    ex.RelativePath, ex.SourceLine, ex.LineBytes, ex.MaxBytes));
            }
            catch (OutputPathException ex)
            {
                SetStatus("MergeError");
                ProgressBar.Value = 0;
                Warn(GetText(ex.ResourceKey));
            }
            catch (Exception ex)
            {
                SetStatus("MergeError");
                ProgressBar.Value = 0;
                MessageBox.Show($"{GetText("MergeErrorMessage")}\n\n{ex.Message}",
                    "SourceCode2OneText", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                cts.Dispose();
                _mergeCts = null;
                SetWindowBusy(false);
            }
        }

        private static bool IsPreviousPart(string path, OutputOptions options)
        {
            string name = Path.GetFileName(path);
            string prefix = options.BaseName + "_";
            if (!name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ||
                !name.EndsWith(options.Extension, StringComparison.OrdinalIgnoreCase))
                return false;

            int length = name.Length - prefix.Length - options.Extension.Length;
            if (length < 3)
                return false;
            string number = name.Substring(prefix.Length, length);
            return number.All(c => c >= '0' && c <= '9');
        }

        private static string DescribeNames(IEnumerable<string> paths)
        {
            var names = paths.Select(path => Path.GetFileName(path))
                .OrderBy(name => name, StringComparer.OrdinalIgnoreCase).ToList();
            return string.Join("\n", names.Take(10)) + (names.Count > 10 ? "\n..." : "");
        }

        /// <summary>
        /// 結合キャンセル
        /// </summary>
        private void CancelMerge_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (_mergeCts == null)
                return;

            _mergeCts.Cancel();

            CancelButton.IsEnabled = false;

            SetStatus("Canceling");
        }

    }
}