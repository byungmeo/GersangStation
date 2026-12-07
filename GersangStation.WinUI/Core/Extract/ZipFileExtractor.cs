using System.Buffers;
using System.Diagnostics;
using System.IO.Compression;

namespace Core.Extract;

public sealed class ZipFileExtractor : IExtractor, IExtractorSupportProbe
{
    /// <summary>
    /// Zip 추출 실패 지점을 구분합니다.
    /// </summary>
    public enum ZipExtractionFailureStage
    {
        PrepareDestinationRoot,
        OpenArchive,
        ValidateEntryPath,
        ExtractEntry
    }

    /// <summary>
    /// Zip 추출 실패 시 단계, 아카이브, 대상 경로, 엔트리명을 함께 보존합니다.
    /// </summary>
    public sealed class ZipExtractionOperationException : IOException
    {
        public string ArchivePath { get; }
        public string DestinationPath { get; }
        public string? EntryName { get; }
        public ZipExtractionFailureStage Stage { get; }

        public ZipExtractionOperationException(
            string message,
            string archivePath,
            string destinationPath,
            ZipExtractionFailureStage stage,
            Exception innerException,
            string? entryName = null)
            : base(message, innerException)
        {
            ArchivePath = archivePath;
            DestinationPath = destinationPath;
            EntryName = entryName;
            Stage = stage;
        }
    }

    public string Name => "System.IO.Compression.ZipFile Wrapper";

    public bool CanHandle(string archivePath)
    {
        return ProbeSupport(archivePath).CanHandle;
    }

    /// <summary>
    /// Zip 아카이브를 현재 추출기가 처리할 수 있는지 실패 이유와 함께 반환합니다.
    /// </summary>
    public ExtractorSupportProbeResult ProbeSupport(string archivePath)
    {
        if (string.IsNullOrWhiteSpace(archivePath))
            return new(false, "archive path is empty.");

        if (!File.Exists(archivePath))
            return new(false, $"archive file does not exist: {archivePath}");

        try
        {
            using ZipArchive _ = ZipFile.OpenRead(archivePath);
            return new(true, string.Empty);
        }
        catch (InvalidDataException ex)
        {
            return new(false, $"archive is not a valid zip file: {archivePath}", ex);
        }
        catch (IOException ex)
        {
            return new(false, $"archive could not be opened due to I/O failure: {archivePath}", ex);
        }
        catch (UnauthorizedAccessException ex)
        {
            return new(false, $"access denied while opening archive: {archivePath}", ex);
        }
    }

    public Task ExtractAsync(
        string archivePath,
        string destinationPath,
        IProgress<ExtractionProgress>? progress = null,
        CancellationToken ct = default)
        => ExtractAsync(archivePath, [destinationPath], progress, ct);

    internal async Task ExtractAsync(
        string archivePath,
        IReadOnlyList<string> destinationPaths,
        IProgress<ExtractionProgress>? progress = null,
        CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(archivePath);
        ArgumentOutOfRangeException.ThrowIfZero(destinationPaths.Count);

        var roots = new string[destinationPaths.Count];
        for (int index = 0; index < roots.Length; index++)
        {
            ct.ThrowIfCancellationRequested();
            string destination = destinationPaths[index];
            ArgumentException.ThrowIfNullOrWhiteSpace(destination);
            try
            {
                string root = Directory.CreateDirectory(destination).FullName;
                roots[index] = Path.EndsInDirectorySeparator(root) ? root : root + Path.DirectorySeparatorChar;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                throw new ZipExtractionOperationException(
                    $"Failed to prepare extraction destination '{destination}'.",
                    archivePath, destination, ZipExtractionFailureStage.PrepareDestinationRoot, ex);
            }
        }

        ZipArchive archive;
        try
        {
            archive = await ZipFile.OpenReadAsync(archivePath, ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            throw new ZipExtractionOperationException(
                $"Failed to open zip archive '{archivePath}'.",
                archivePath, roots[0], ZipExtractionFailureStage.OpenArchive, ex);
        }

        using (archive)
        {
            int totalEntries = archive.Entries.Count(entry => entry.Name.Length > 0);
            if (totalEntries == 0)
            {
                progress?.Report(new ExtractionProgress(Name, 100, 0, 0, null));
                return;
            }

            int processedEntries = 0;
            string currentArchive = Path.GetFileName(archivePath);
            var targets = new string[roots.Length];
            byte[]? buffer = roots.Length > 1 ? ArrayPool<byte>.Shared.Rent(128 * 1024) : null;
            try
            {
                foreach (ZipArchiveEntry entry in archive.Entries)
                {
                    ct.ThrowIfCancellationRequested();
                    for (int index = 0; index < roots.Length; index++)
                        targets[index] = PrepareEntryDestination(archivePath, roots[index], entry);

                    if (entry.Name.Length == 0)
                        continue;

                    if (buffer is not null)
                    {
                        await WriteEntryToAllAsync(archivePath, entry, targets, buffer, ct).ConfigureAwait(false);
                    }
                    else
                    {
                        try
                        {
                            await entry.ExtractToFileAsync(targets[0], overwrite: true, cancellationToken: ct).ConfigureAwait(false);
                        }
                        catch (Exception ex) when (ex is not OperationCanceledException)
                        {
                            throw EntryFailure(archivePath, entry, targets[0], ex);
                        }
                    }

                    processedEntries++;
                    int percentage = (int)((long)processedEntries * 100 / totalEntries);
                    progress?.Report(new ExtractionProgress(Name, percentage, processedEntries, totalEntries, currentArchive));
                }
            }
            finally
            {
                if (buffer is not null)
                    ArrayPool<byte>.Shared.Return(buffer);
            }
        }
    }

    private static string PrepareEntryDestination(string archivePath, string root, ZipArchiveEntry entry)
    {
        string path;
        try
        {
            path = Path.GetFullPath(Path.Combine(root, entry.FullName));
            if (!path.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                throw new IOException($"Entry escapes destination directory: {entry.FullName}");
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            throw new ZipExtractionOperationException(
                $"Invalid destination path for zip entry '{entry.FullName}'.",
                archivePath, root, ZipExtractionFailureStage.ValidateEntryPath, ex, entry.FullName);
        }

        try
        {
            Directory.CreateDirectory(entry.Name.Length == 0 ? path : Path.GetDirectoryName(path)!);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            throw EntryFailure(archivePath, entry, path, ex);
        }

        return path;
    }

    private static async Task WriteEntryToAllAsync(
        string archivePath, ZipArchiveEntry entry, string[] targets, byte[] buffer, CancellationToken ct)
    {
        List<PendingFile> pending = new(targets.Length);
        string currentPath = targets[0];
        try
        {
            // Write beside each destination so a failed write cannot truncate an existing file.
            foreach (string target in targets)
            {
                ct.ThrowIfCancellationRequested();
                currentPath = target;
                string temporaryPath = Path.Combine(Path.GetDirectoryName(target)!, Path.GetRandomFileName() + ".patch-tmp");
                var stream = new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write,
                    FileShare.None, bufferSize: 4096, FileOptions.Asynchronous | FileOptions.SequentialScan);
                pending.Add(new PendingFile(target, temporaryPath, stream));
            }

            currentPath = targets[0];
            using (Stream input = entry.Open())
            {
                while (true)
                {
                    currentPath = targets[0];
                    int bytesRead = await input.ReadAsync(buffer.AsMemory(), ct).ConfigureAwait(false);
                    if (bytesRead == 0)
                        break;

                    ReadOnlyMemory<byte> chunk = buffer.AsMemory(0, bytesRead);
                    foreach (PendingFile file in pending)
                    {
                        currentPath = file.TargetPath;
                        await file.Stream.WriteAsync(chunk, ct).ConfigureAwait(false);
                    }
                }
            }

            foreach (PendingFile file in pending)
            {
                currentPath = file.TargetPath;
                await file.Stream.DisposeAsync().ConfigureAwait(false);
                File.SetLastWriteTime(file.TemporaryPath, entry.LastWriteTime.DateTime);
            }

            foreach (PendingFile file in pending)
            {
                currentPath = file.TargetPath;
                ct.ThrowIfCancellationRequested();
                File.Move(file.TemporaryPath, file.TargetPath, overwrite: true);
                file.Published = true;
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            throw EntryFailure(archivePath, entry, currentPath, ex);
        }
        finally
        {
            foreach (PendingFile file in pending)
            {
                if (file.Published)
                    continue;

                try { await file.Stream.DisposeAsync().ConfigureAwait(false); }
                catch (IOException ex) { Debug.WriteLine(ex); }
                try { File.Delete(file.TemporaryPath); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Debug.WriteLine(ex); }
            }
        }
    }

    private static ZipExtractionOperationException EntryFailure(
        string archivePath, ZipArchiveEntry entry, string destinationPath, Exception exception)
        => new($"Failed to extract zip entry '{entry.FullName}' to '{destinationPath}'.",
            archivePath, destinationPath, ZipExtractionFailureStage.ExtractEntry, exception, entry.FullName);

    private sealed record PendingFile(string TargetPath, string TemporaryPath, FileStream Stream)
    {
        public bool Published { get; set; }
    }
}
