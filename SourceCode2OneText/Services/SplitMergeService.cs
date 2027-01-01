using System.Globalization;
using System.IO;
using System.Text;
using SourceCode2OneText.Models;

namespace SourceCode2OneText.Services
{
    public sealed class SplitLineLimitException : IOException
    {
        public string RelativePath { get; }
        public int SourceLine { get; }
        public long LineBytes { get; }
        public long MaxBytes { get; }

        public SplitLineLimitException(string path, int line, long bytes, long maxBytes)
            : base("A source line and its required headers exceed the output limit.")
        {
            RelativePath = path;
            SourceLine = line;
            LineBytes = bytes;
            MaxBytes = maxBytes;
        }
    }

    public sealed record FileStamp(long Bytes, DateTime LastWriteUtc)
    {
        public static FileStamp Read(string path)
        {
            var info = new FileInfo(path);
            if (!info.Exists)
                throw new FileNotFoundException("File not found.", path);
            return new FileStamp(info.Length, info.LastWriteTimeUtc);
        }
    }

    public sealed record PlannedBlock(
        ScannedFile File, int PartNumber, int PartCount, int LineCount,
        long BodyBytes, FileStamp? Stamp)
    {
        public string Header =>
            $"===== FILE: {File.RelativePath}" +
            (PartCount > 1
                ? $" [{PartNumber.ToString(CultureInfo.InvariantCulture)}/{PartCount.ToString(CultureInfo.InvariantCulture)}]"
                : "") + " =====";

        public int TotalLines => LineCount + 2; // ファイル見出しと末尾の空行
        public long TotalBytes => SplitMergeService.LineBytes(Header) + BodyBytes + 2;
    }

    public sealed class PlannedOutput
    {
        public List<PlannedBlock> Blocks { get; } = [];
        public string Path { get; set; } = "";
        public int Lines { get; set; }
        public long Bytes { get; set; }
    }

    public sealed record SplitMergePlan(
        string InputFolder, OutputOptions Options, List<ScannedFile> Files,
        string[] CommonHeader, List<PlannedOutput> Outputs);

    /// <summary>
    /// 分割計画を作成後に全パートを一時ファイルへ書き込み、最後に公開する。
    /// </summary>
    public sealed class SplitMergeService
    {
        private static readonly Encoding Utf8 = new UTF8Encoding(false);
        private const string Omitted = "[Binary File - Content Omitted]";
        private static string SizeLine(ScannedFile file) =>
            $"Size: {file.FileSize.ToString("N0", CultureInfo.InvariantCulture)} bytes";

        // 出力はUTF-8 BOMなし・CRLFで統一。ヘッダーも空行も同じ計算。
        internal static long LineBytes(string line) => (long)Utf8.GetByteCount(line) + 2;

        private static string OutputHeader(int number, int total) =>
            $"# Part: {number.ToString("D3", CultureInfo.InvariantCulture)}/{total.ToString("D3", CultureInfo.InvariantCulture)}";

        public async Task<SplitMergePlan> PlanAsync(
            List<ScannedFile> files, string inputFolder, OutputOptions options,
            string appName, IProgress<int>? progress, CancellationToken token)
        {
            if (!options.AutoSplit || options.MaxLines < OutputOptions.MinimumLines ||
                options.MaxLines > OutputOptions.MaximumLines ||
                options.MaxSizeKiB < OutputOptions.MinimumSizeKiB ||
                options.MaxSizeKiB > OutputOptions.MaximumSizeKiB)
                throw new OutputPathException("InvalidSplitLimits");

            var sorted = files.OrderBy(f => f.RelativePath, StringComparer.OrdinalIgnoreCase)
                .ThenBy(f => f.RelativePath, StringComparer.Ordinal).ToList();

            if (sorted.Count == 0)
                throw new OutputPathException("NoFilesFound");

            string[] header =
            [
                $"# {appName}",
                $"# Input Folder: {Path.GetFileName(Path.TrimEndingDirectorySeparator(inputFolder))}",
                $"# Generated: {DateTime.Now:yyyy-MM-dd HH:mm:ss}",
                $"# Included Files: {sorted.Count}",
                $"# Text Files: {sorted.Count(f => f.ContentType == FileContentType.Text)}",
                $"# Binary Files: {sorted.Count(f => f.ContentType == FileContentType.Binary)}"
            ];

            // 総出力数が確定する前は、連番の最大桁数を予約しておく。
            int commonLines = header.Length + 2;
            long commonBytes = header.Sum(LineBytes) +
                LineBytes(OutputHeader(int.MaxValue, int.MaxValue)) + 2;
            if (commonLines + 2 > options.MaxLines || commonBytes + 2 > options.MaxBytes)
                throw new OutputPathException("SplitMetadataTooLarge");

            var outputs = new List<PlannedOutput>();
            PlannedOutput? current = null;

            void AddBlock(PlannedBlock block)
            {
                token.ThrowIfCancellationRequested();
                if ((long)commonLines + block.TotalLines > options.MaxLines ||
                    commonBytes + block.TotalBytes > options.MaxBytes)
                    throw new OutputPathException("SplitMetadataTooLarge");

                if (current == null ||
                    (long)current.Lines + block.TotalLines > options.MaxLines ||
                    current.Bytes + block.TotalBytes > options.MaxBytes)
                {
                    current = new PlannedOutput { Lines = commonLines, Bytes = commonBytes };
                    outputs.Add(current);
                }

                current.Blocks.Add(block);
                current.Lines += block.TotalLines;
                current.Bytes += block.TotalBytes;
            }

            for (int index = 0; index < sorted.Count; index++)
            {
                token.ThrowIfCancellationRequested();
                ScannedFile file = sorted[index];

                if (file.ContentType == FileContentType.Binary)
                {
                    AddBlock(new PlannedBlock(file, 1, 1, 2,
                        LineBytes(Omitted) + LineBytes(SizeLine(file)), null));
                }
                else if (file.ContentType == FileContentType.Text && file.TextEncoding != null)
                {
                    FileStamp stamp = FileStamp.Read(file.FullPath);

                    // 行ごとのバイト数だけを計測。極端に長い行も文字列全体を
                    // メモリに展開せず、上限を超えた時点で中止する。
                    List<int> lengths = await MeasureLinesAsync(file, options.MaxBytes, token);
                    if (FileStamp.Read(file.FullPath) != stamp)
                        throw new OutputPathException("SourceChanged");

                    long totalBytes = lengths.Sum(n => (long)n);
                    var whole = new PlannedBlock(file, 1, 1, lengths.Count, totalBytes, stamp);
                    if ((long)commonLines + whole.TotalLines <= options.MaxLines &&
                        commonBytes + whole.TotalBytes <= options.MaxBytes)
                    {
                        // 次の出力へ移してでも、収まる元ファイルは丸ごと保持。
                        AddBlock(whole);
                    }
                    else
                    {
                        // 分割見出しの桁数を必要な分だけ予約し、総数を先に確定する。
                        List<(int Count, long Bytes)> chunks;
                        int digits = 1;
                        while (true)
                        {
                            string placeholder = new('9', digits);
                            long remainingBytes = options.MaxBytes - commonBytes -
                                LineBytes($"===== FILE: {file.RelativePath} [{placeholder}/{placeholder}] =====") - 2;
                            int remainingLines = options.MaxLines - commonLines - 2;
                            if (remainingLines < 1 || remainingBytes < 2 || lengths.Count == 0)
                                throw new OutputPathException("SplitMetadataTooLarge");

                            chunks = [];
                            int count = 0;
                            long bytes = 0;
                            for (int i = 0; i < lengths.Count; i++)
                            {
                                token.ThrowIfCancellationRequested();
                                int size = lengths[i];
                                if (size > remainingBytes)
                                    throw new SplitLineLimitException(file.RelativePath, i + 1,
                                        size - 2L, options.MaxBytes);

                                if (count > 0 && (count >= remainingLines || bytes + size > remainingBytes))
                                {
                                    chunks.Add((count, bytes));
                                    count = 0;
                                    bytes = 0;
                                }
                                count++;
                                bytes += size;
                            }
                            if (count > 0)
                                chunks.Add((count, bytes));

                            int needed = chunks.Count.ToString(CultureInfo.InvariantCulture).Length;
                            if (needed <= digits)
                                break;
                            digits = needed;
                        }

                        for (int i = 0; i < chunks.Count; i++)
                            AddBlock(new PlannedBlock(file, i + 1, chunks.Count,
                                chunks[i].Count, chunks[i].Bytes, stamp));
                    }
                }
                else
                {
                    throw new OutputPathException("UnknownEncodingFile");
                }

                progress?.Report((int)(30.0 * (index + 1) / sorted.Count));
            }

            for (int i = 0; i < outputs.Count; i++)
            {
                token.ThrowIfCancellationRequested();
                outputs[i].Path = OutputPathGuard.Validate(inputFolder, options.GetPath(i + 1), sorted);
            }

            return new SplitMergePlan(inputFolder, options, sorted, header, outputs);
        }

        private static async Task<List<int>> MeasureLinesAsync(
            ScannedFile file, long maxBytes, CancellationToken token)
        {
            using var reader = new StreamReader(file.FullPath, file.TextEncoding!, true);
            var result = new List<int>();
            char[] buffer = new char[8192];
            long bytes = 0;
            bool pendingHigh = false;
            bool skipLf = false;
            bool hasContent = false;

            void FinishLine()
            {
                if (pendingHigh) bytes += 3;
                if (bytes + 2 > maxBytes)
                    throw new SplitLineLimitException(file.RelativePath, result.Count + 1, bytes, maxBytes);
                result.Add(checked((int)(bytes + 2)));
                bytes = 0;
                pendingHigh = false;
                hasContent = false;
            }

            int read;
            while ((read = await reader.ReadAsync(buffer.AsMemory(), token)) > 0)
            {
                for (int i = 0; i < read; i++)
                {
                    char c = buffer[i];
                    if (skipLf)
                    {
                        skipLf = false;
                        if (c == '\n') continue;
                    }

                    if (c == '\r' || c == '\n')
                    {
                        FinishLine();
                        skipLf = c == '\r';
                        continue;
                    }

                    hasContent = true;
                    if (pendingHigh)
                    {
                        pendingHigh = false;
                        if (char.IsLowSurrogate(c))
                        {
                            bytes += 4;
                            if (bytes + 2 > maxBytes)
                                throw new SplitLineLimitException(file.RelativePath, result.Count + 1, bytes, maxBytes);
                            continue;
                        }
                        bytes += 3; // 置換文字（UTF-8）
                    }

                    if (char.IsHighSurrogate(c))
                        pendingHigh = true;
                    else
                        bytes += c <= 0x7F ? 1 : c <= 0x7FF ? 2 : 3;

                    if (bytes + 2 > maxBytes)
                        throw new SplitLineLimitException(file.RelativePath, result.Count + 1, bytes, maxBytes);
                }
            }

            if (hasContent || pendingHigh)
                FinishLine();

            return result;
        }

        public async Task<PreparedSplitExport> StageAsync(
            SplitMergePlan plan, IProgress<int>? progress, CancellationToken token)
        {
            var batch = new PreparedSplitExport(plan);
            StreamReader? sourceReader = null;
            try
            {
                for (int i = 0; i < plan.Outputs.Count; i++)
                {
                    token.ThrowIfCancellationRequested();
                    PlannedOutput part = plan.Outputs[i];
                    OutputPathGuard.Validate(plan.InputFolder, part.Path, plan.Files);
                    string temp = OutputPathGuard.Validate(plan.InputFolder,
                        Path.Combine(plan.Options.DirectoryPath, $".SourceCode2OneText.{Guid.NewGuid():N}.tmp"));

                    using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    {
                        batch.Add(part.Path, temp);
                        using var writer = new StreamWriter(stream, Utf8) { NewLine = "\r\n" };
                        int lines = 0;
                        long bytes = 0;

                        async Task WriteLine(string line)
                        {
                            token.ThrowIfCancellationRequested();
                            long size = LineBytes(line);
                            if ((long)lines + 1 > plan.Options.MaxLines ||
                                bytes + size > plan.Options.MaxBytes)
                                throw new OutputPathException("SplitLimitChanged");
                            await writer.WriteLineAsync(line);
                            lines++;
                            bytes += size;
                        }

                        foreach (string line in plan.CommonHeader)
                            await WriteLine(line);
                        await WriteLine(OutputHeader(i + 1, plan.Outputs.Count));
                        await WriteLine("");

                        foreach (PlannedBlock block in part.Blocks)
                        {
                            await WriteLine(block.Header);
                            if (block.File.ContentType == FileContentType.Binary)
                            {
                                await WriteLine(Omitted);
                                await WriteLine(SizeLine(block.File));
                            }
                            else
                            {
                                if (block.PartNumber == 1)
                                {
                                    if (sourceReader != null || block.Stamp == null ||
                                        FileStamp.Read(block.File.FullPath) != block.Stamp)
                                        throw new OutputPathException("SourceChanged");
                                    sourceReader = new StreamReader(block.File.FullPath,
                                        block.File.TextEncoding!, true);
                                }

                                if (sourceReader == null)
                                    throw new OutputPathException("SourceChanged");

                                long bodyBytes = 0;
                                for (int n = 0; n < block.LineCount; n++)
                                {
                                    string? line = await sourceReader.ReadLineAsync(token);
                                    if (line == null)
                                        throw new OutputPathException("SourceChanged");
                                    bodyBytes += LineBytes(line);
                                    await WriteLine(line);
                                }

                                if (bodyBytes != block.BodyBytes)
                                    throw new OutputPathException("SourceChanged");

                                if (block.PartNumber == block.PartCount)
                                {
                                    if (await sourceReader.ReadLineAsync(token) != null ||
                                        FileStamp.Read(block.File.FullPath) != block.Stamp)
                                        throw new OutputPathException("SourceChanged");
                                    sourceReader.Dispose();
                                    sourceReader = null;
                                }
                            }
                            await WriteLine("");
                        }

                        await writer.FlushAsync();
                        if (stream.Length != bytes || stream.Length > plan.Options.MaxBytes)
                            throw new OutputPathException("SplitLimitChanged");
                    }

                    progress?.Report(30 + (int)(65.0 * (i + 1) / plan.Outputs.Count));
                }
                if (sourceReader != null)
                    throw new OutputPathException("SourceChanged");
                token.ThrowIfCancellationRequested();
                return batch;
            }
            catch
            {
                batch.Dispose();
                throw;
            }
            finally
            {
                sourceReader?.Dispose();
            }
        }
    }

    /// <summary>
    /// 全ファイルが完成してから公開。既存出力は退避し、失敗時は可能な限り復元する。
    /// </summary>
    public sealed class PreparedSplitExport : IDisposable
    {
        private sealed class Entry(string destination, string temp)
        {
            public string Destination { get; } = destination;
            public string Temp { get; } = temp;
            public string? Backup { get; set; }
            public bool Published { get; set; }
        }

        private readonly SplitMergePlan _plan;
        private readonly List<Entry> _entries = [];
        private bool _disposed;

        internal PreparedSplitExport(SplitMergePlan plan) => _plan = plan;
        internal void Add(string destination, string temp) => _entries.Add(new Entry(destination, temp));

        public List<string> Publish(IReadOnlyDictionary<string, FileStamp> approvedExisting)
        {
            void CheckDestination(Entry entry)
            {
                OutputPathGuard.Validate(_plan.InputFolder, entry.Destination, _plan.Files);
                if (File.Exists(entry.Destination) &&
                    (!approvedExisting.TryGetValue(entry.Destination, out FileStamp? approved) ||
                     FileStamp.Read(entry.Destination) != approved))
                    throw new OutputPathException("OutputChanged");
            }

            // 書き換えを始める前に全パスを再検証する。
            foreach (Entry entry in _entries)
                CheckDestination(entry);

            try
            {
                foreach (Entry entry in _entries)
                {
                    CheckDestination(entry);
                    if (File.Exists(entry.Destination))
                    {
                        if (!approvedExisting.TryGetValue(entry.Destination, out FileStamp? approved) ||
                            FileStamp.Read(entry.Destination) != approved)
                            throw new OutputPathException("OutputChanged");

                        string backup = Path.Combine(_plan.Options.DirectoryPath,
                            $".SourceCode2OneText.{Guid.NewGuid():N}.backup");
                        // 新規名に退避。作成済みの別ファイルを上書きしない。
                        File.Move(entry.Destination, backup, false);
                        entry.Backup = backup;
                    }

                    File.Move(entry.Temp, entry.Destination, false);
                    entry.Published = true;
                }
            }
            catch (Exception original)
            {
                var rollbackErrors = new List<string>();
                foreach (Entry entry in Enumerable.Reverse(_entries))
                {
                    try
                    {
                        if (entry.Published)
                            File.Move(entry.Destination, entry.Temp, false);
                        if (entry.Backup != null)
                        {
                            File.Move(entry.Backup, entry.Destination, false);
                            entry.Backup = null;
                        }
                    }
                    catch (Exception ex)
                    {
                        // 復元できなかったバックアップは削除しない。
                        rollbackErrors.Add($"{entry.Destination}\n{entry.Backup}\n{ex.Message}");
                    }
                }
                if (rollbackErrors.Count > 0)
                    throw new IOException("Rollback incomplete. Recovery files:\n" +
                        string.Join("\n", rollbackErrors), original);
                throw;
            }

            // 既存出力の退避は全件成功後にのみ削除する。
            var remainingBackups = new List<string>();
            foreach (Entry entry in _entries)
            {
                if (entry.Backup == null) continue;
                try { File.Delete(entry.Backup); entry.Backup = null; }
                catch { remainingBackups.Add(entry.Backup); }
            }
            return remainingBackups;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            var remaining = new List<string>();
            foreach (Entry entry in _entries)
            {
                try { if (File.Exists(entry.Temp)) File.Delete(entry.Temp); }
                catch { remaining.Add(entry.Temp); }
            }
            if (remaining.Count > 0)
                throw new IOException("Temporary files could not be removed:\n" + string.Join("\n", remaining));
        }
    }
}
