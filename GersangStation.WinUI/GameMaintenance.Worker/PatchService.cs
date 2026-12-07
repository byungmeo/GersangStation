using Core;
using Core.Download;
using Core.Extract;
using Core.Models;
using System.Diagnostics;
using static Core.PatchManager;

namespace GameMaintenance.Worker;

internal sealed class PatchService
{
    private readonly Downloader _downloader = new(HttpClientProvider.Http);
    private readonly ZipFileExtractor _extractor = new();

    public async Task RunAsync(
    GameServer targetServer,
    int currentClientVersion,
    string originClientPath,
    PatchRunOptions options,
    ClientSettings clientSettings,
    IProgress<PatchProgress>? progress,
    CancellationToken ct,
    Action<Exception>? recordDiagnostic = null,
    IReadOnlyList<string>? copyPatchPaths = null)
    {
        Debug.WriteLine(
            $"RunAsync\n\t" +
            $"targetServer: {targetServer}\n\t" +
            $"currentVersion: {currentClientVersion}\n\t" +
            $"clientPath: {originClientPath}");

        CopyPatchClient[]? copyClients = copyPatchPaths is null
            ? null : ValidateCopyPatchClients(targetServer, currentClientVersion, copyPatchPaths);
        if (copyClients is not null)
            originClientPath = copyClients[0].Path;

        string[] patchRoots = copyClients is null
            ? [Path.GetFullPath(originClientPath.Trim())]
            : copyClients.Select(client => client.Path).ToArray();
        CreateSymbolMultiClientArgs? multiClientPatchArgs = copyClients is null
            ? BuildExistingMultiClientPatchArgs(targetServer, originClientPath, clientSettings)
            : null;
        CheckCopyTargetsAreStopped();

        int latestClientVersion;
        try
        {
            latestClientVersion = await GetLatestServerVersionAsync(targetServer, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            throw new PatchOperationException(
                $"Failed to resolve the latest patch version for server '{targetServer}'.",
                targetServer,
                PatchFailureStage.ResolveLatestVersion,
                ex);
        }

        if (copyClients is not null)
        {
            CopyPatchClient? newer = copyClients.FirstOrDefault(client => client.Version > latestClientVersion);
            if (newer is not null)
                throw InvalidCopyTarget(targetServer, newer.Path, "대상 클라이언트가 서버 패치 버전보다 최신입니다.");
            if (currentClientVersion < GameClientHelper.MultiClientLayoutBoundaryVersion
                && latestClientVersion >= GameClientHelper.MultiClientLayoutBoundaryVersion)
            {
                throw InvalidCopyTarget(targetServer, originClientPath, "이 버전의 클라이언트는 재설치가 필요합니다.");
            }
        }

        if (multiClientPatchArgs is not null)
            multiClientPatchArgs.LayoutPolicy = latestClientVersion >= GameClientHelper.MultiClientLayoutBoundaryVersion
                ? GameClientHelper.MultiClientLayoutPolicy.V34100OrLater
                : GameClientHelper.MultiClientLayoutPolicy.Legacy;

        string tempRoot = GetPatchTempRoot(originClientPath, currentClientVersion, latestClientVersion);

        if (options.ArchiveReuseMode == PatchArchiveReuseMode.RestartFromScratch)
        {
            Debug.WriteLine($"[PatchManager] RestartFromScratch. Delete temp root: {tempRoot}");

            DirectoryDeleteResult deleteResult = await TryDeleteDirectoryIfExistsAsync(tempRoot, ct).ConfigureAwait(false);
            if (!deleteResult.Success)
            {
                throw new PatchOperationException(
                    $"Failed to delete existing patch temp directory '{tempRoot}'.",
                    targetServer,
                    PatchFailureStage.ResetTempDirectory,
                    deleteResult.Exception ?? new IOException($"Failed to delete existing patch temp directory: {tempRoot}"),
                    targetPath: tempRoot);
            }
        }

        try
        {
            Directory.CreateDirectory(tempRoot);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            throw new PatchOperationException(
                $"Failed to prepare patch temp directory '{tempRoot}'.",
                targetServer,
                PatchFailureStage.PrepareTempDirectory,
                ex,
                targetPath: tempRoot);
        }

        List<PatchItem> items;
        try
        {
            items = await BuildPatchItemsAsync(
                targetServer,
                currentClientVersion,
                latestClientVersion,
                patchRoots,
                tempRoot,
                ct);
            if (copyClients is not null)
            {
                // Keep a failed or interrupted copy eligible for a normal retry.
                items = items.OrderBy(item => item.DownloadUrl.AbsolutePath.EndsWith(
                    "/Online/vsn.dat.gsz", StringComparison.OrdinalIgnoreCase)).ToList();
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            throw new PatchOperationException(
                $"Failed to build patch item list for server '{targetServer}'.",
                targetServer,
                PatchFailureStage.BuildPatchItems,
                ex,
                targetPath: tempRoot);
        }

        Debug.WriteLine("패치 파일 목록(압축 푸는 순서대로 정렬):");
        foreach (PatchItem item in items)
        {
            Debug.WriteLine(
                $"\t[{item.FileName}]\n\t" +
                $"{item.DownloadUrl}\n\t" +
                $"{item.DownloadDestPath}\n\t" +
                $"{string.Join(", ", item.ExtractDestPaths)}\n");
        }

        PatchProgressState state = new()
        {
            DownloadTotalCount = items.Count,
            ExtractionTotalCount = items.Count
        };

        void ReportProgressSnapshot()
        {
            if (progress is null)
                return;

            progress.Report(state.Snapshot());
        }

        Progress<DownloadProgress>? downloadProgress = null;
        if (progress is not null)
        {
            downloadProgress = new Progress<DownloadProgress>(p =>
            {
                double? percent = null;
                if (p.TotalBytes is long totalBytes && totalBytes > 0)
                    percent = (double)p.BytesReceived / totalBytes * 100.0;

                state.Update(s =>
                {
                    s.DownloadingPercent = percent;
                });

                ReportProgressSnapshot();
            });
        }

        Progress<ExtractionProgress>? extractionProgress = null;
        if (progress is not null)
        {
            extractionProgress = new Progress<ExtractionProgress>(p =>
            {
                state.Update(s =>
                {
                    s.ExtractingPercent = p.Percentage;
                });

                ReportProgressSnapshot();
            });
        }

        DownloadOptions downloadOptions = CreateDownloadOptions(options);

        bool patchSucceeded = false;
        bool startedExtracting = false;

        try
        {
            try
            {
                await ApplyPatchAsync(
                    targetServer,
                    items,
                    downloadOptions: downloadOptions,
                    onBeforeDownload: item =>
                    {
                        state.Update(s =>
                        {
                            s.DownloadingFileName = item.FileName;
                            s.DownloadingPercent = 0;
                        });

                        ReportProgressSnapshot();
                    },
                    onAfterDownload: item =>
                    {
                        state.Update(s =>
                        {
                            s.DownloadedCount++;
                            s.DownloadingFileName = item.FileName;
                            s.DownloadingPercent = 100;
                        });

                        ReportProgressSnapshot();
                    },
                    onBeforeExtract: item =>
                    {
                        CheckCopyTargetsAreStopped();
                        if (copyClients is not null && !startedExtracting)
                        {
                            foreach (CopyPatchClient client in copyClients)
                            {
                                if (CopyPatchClient.Read(targetServer, client.Path)?.Version != client.Version)
                                    throw InvalidCopyTarget(targetServer, client.Path, "대상 경로나 설치 버전이 바뀌었습니다. 다시 시도해 주세요.");
                            }
                            startedExtracting = true;
                        }

                        state.Update(s =>
                        {
                            s.ExtractingFileName = item.FileName;
                            s.ExtractingPercent = 0;
                        });

                        ReportProgressSnapshot();
                    },
                    onAfterExtract: item =>
                    {
                        state.Update(s =>
                        {
                            s.ExtractedCount++;
                            s.ExtractingFileName = item.FileName;
                            s.ExtractingPercent = 100;
                        });

                        ReportProgressSnapshot();
                    },
                    downloadProgress: downloadProgress,
                    extractionProgress: extractionProgress,
                    ct: ct).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException and PatchOperationException)
            {
                throw new PatchOperationException(
                    $"Failed to download or extract patch items for server '{targetServer}'.",
                    targetServer,
                    PatchFailureStage.DownloadPatchItem,
                    ex,
                    targetPath: tempRoot);
            }

            try
            {
                ApplyMultiClientPatchIfNeeded(multiClientPatchArgs, ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                throw new PatchOperationException(
                    $"Failed to apply multi-client patch updates for server '{targetServer}'.",
                    targetServer,
                    PatchFailureStage.ApplyMultiClientPatch,
                    ex,
                    version: latestClientVersion,
                    targetPath: originClientPath);
            }

            patchSucceeded = true;
        }
        finally
        {
            // 성공적으로 전체 패치가 끝났을 때만 temp 루트를 정리한다.
            // 실패/중단 시에는 archive/temp/meta를 그대로 남겨 다음 실행에서
            // 이어받기 / 새로 받기 선택이 가능해야 한다.
            if (patchSucceeded && options.DeleteTempFilesAfterPatch)
            {
                try
                {
                    // 이미 적용된 패치는 정리 중 취소/오류 때문에 실패로 바뀌지 않습니다.
                    DirectoryDeleteResult deleteResult = await TryDeleteDirectoryIfExistsAsync(tempRoot, CancellationToken.None).ConfigureAwait(false);
                    if (!deleteResult.Success)
                        throw deleteResult.Exception ?? new IOException("패치 임시 파일을 정리하지 못했습니다.");
                }
                catch (Exception ex)
                {
                    var diagnostic = new PatchOperationException("패치는 완료되었지만 임시 파일 정리에 실패했습니다.",
                        targetServer, PatchFailureStage.CleanupTempDirectory, ex, targetPath: tempRoot);
                    try { recordDiagnostic?.Invoke(diagnostic); }
                    catch (Exception recordException)
                    {
                        // 진단 전달 실패도 이미 완료된 패치의 성공 결과를 바꾸지 않습니다.
                        Debug.WriteLine($"[PatchService] Cleanup diagnostic delivery failed: {recordException}; original: {diagnostic}");
                    }
                }
            }
        }

        void CheckCopyTargetsAreStopped()
        {
            if (copyClients is null)
                return;

            string? runningPath = GameProcessPaths.FindRunningInstallPaths(patchRoots).FirstOrDefault();
            if (runningPath is not null)
                throw InvalidCopyTarget(targetServer, runningPath, "패치 대상 클라이언트가 실행 중입니다. 게임을 종료한 뒤 다시 시도해 주세요.");
        }
    }

    public async Task ApplyPatchAsync(
        GameServer targetServer,
        IReadOnlyList<PatchItem> items,
        DownloadOptions downloadOptions,
        Action<PatchItem>? onBeforeDownload = null,
        Action<PatchItem>? onAfterDownload = null,
        Action<PatchItem>? onBeforeExtract = null,
        Action<PatchItem>? onAfterExtract = null,
        IProgress<DownloadProgress>? downloadProgress = null,
        IProgress<ExtractionProgress>? extractionProgress = null,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(downloadOptions);

        using CancellationTokenSource cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        ExtractorWorker worker = new(_extractor, 3, cts.Token);
        // A failed extractor must also unblock a download waiting to enqueue its next archive.
        Task stopOnExtractFailure = worker.Completion.ContinueWith(_ => cts.Cancel(),
            CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default);
        bool completedQueue = false;

        try
        {
            foreach (PatchItem item in items)
            {
                onBeforeDownload?.Invoke(item);

                try
                {
                    await _downloader.DownloadFileAsync(
                        item.DownloadUrl,
                        item.DownloadDestPath,
                        downloadOptions,
                        downloadProgress,
                        cts.Token).ConfigureAwait(false);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    throw new PatchOperationException(
                        $"Failed to download patch item '{item.FileName}'.",
                        targetServer,
                        PatchFailureStage.DownloadPatchItem,
                        ex,
                        targetPath: item.DownloadDestPath,
                        fileName: item.FileName);
                }

                onAfterDownload?.Invoke(item);

                if (item.ExtractDestPaths.Count > 0)
                {
                    await worker.EnqueueAsync(
                        new ExtractJob(
                            item.DownloadDestPath,
                            item.ExtractDestPaths,
                            extractionProgress,
                            OnBeforeExtract: () => onBeforeExtract?.Invoke(item),
                            OnAfterExtract: () => onAfterExtract?.Invoke(item))).ConfigureAwait(false);
                }
            }

            worker.Complete();
            completedQueue = true;
            await worker.Completion.ConfigureAwait(false);
        }
        catch
        {
            cts.Cancel();
            if (!completedQueue) worker.Complete();
            // Do not acknowledge cancellation while extraction is still touching game files.
            try { await worker.Completion.ConfigureAwait(false); }
            catch (OperationCanceledException) { }
            catch (PatchOperationException) { throw; }
            catch (Exception ex)
            {
                throw new PatchOperationException("Failed while extracting downloaded patch items.",
                    targetServer, PatchFailureStage.ExtractPatchItem, ex,
                    targetPath: (ex as ExtractorWorkerException)?.DestinationPath);
            }
            throw;
        }
        finally
        {
            // Observe the continuation before disposing its cancellation source.
            try { await stopOnExtractFailure.ConfigureAwait(false); }
            catch (OperationCanceledException) { }
        }
    }

    private async Task<List<PatchItem>> BuildPatchItemsAsync(
    GameServer targetServer,
    int currentClientVersion,
    int latestClientVersion,
    IReadOnlyList<string> patchRoots,
    string tempRoot,
    CancellationToken ct)
    {
        HashSet<string> added = [];
        List<PatchItem> items = [];

        // 구버전부터 해도 되는 이유:
        // 동일한 파일이 여러 버전 구간에 등장하더라도 downloadUrl은 항상 최신 archive 경로를 가리킨다.
        // 압축 해제는 구버전부터 순서대로 수행되어야 하므로 이 순서가 자연스럽다.
        for (int version = currentClientVersion + 1; version <= latestClientVersion; ++version)
        {
            ct.ThrowIfCancellationRequested();

            VersionInfo? versionInfo = await DownloadVersionInfo(targetServer, version, ct);
            if (versionInfo is null)
                continue;

            foreach (VersionInfoRow row in versionInfo.Rows)
            {
                string relativeDirForUrl = NormalizeRelativeDirForUrl(row.RelativeDir);
                string relativeDirForPath = NormalizeRelativeDirForPath(row.RelativeDir);

                string relativeArchiveUrlPath = string.IsNullOrEmpty(relativeDirForUrl)
                    ? row.ZipFileName
                    : $"{relativeDirForUrl}/{row.ZipFileName}";

                string downloadUrl = GameServerHelper.GetPatchFileUrl(targetServer, relativeArchiveUrlPath);
                if (!added.Add(downloadUrl))
                    continue;

                string downloadDestPath = string.IsNullOrEmpty(relativeDirForPath)
                    ? Path.Combine(tempRoot, row.ZipFileName)
                    : Path.Combine(tempRoot, relativeDirForPath, row.ZipFileName);

                EnsureContainedPath(tempRoot, downloadDestPath);
                List<string> destinations = new(patchRoots.Count);
                foreach (string root in patchRoots)
                {
                    string destination = Path.Combine(root, relativeDirForPath);
                    EnsureContainedPath(root, destination);
                    destinations.Add(destination);
                }

                items.Add(new PatchItem(
                    row.FileNameAfterUnZip,
                    new Uri(downloadUrl),
                    downloadDestPath,
                    destinations));
            }
        }

        return items;
    }

    private static CopyPatchClient[] ValidateCopyPatchClients(GameServer server, int fromVersion, IReadOnlyList<string> paths)
    {
        HashSet<string> seen = new(StringComparer.OrdinalIgnoreCase);
        List<CopyPatchClient> clients = [];
        foreach (string path in paths)
        {
            CopyPatchClient? client = CopyPatchClient.Read(server, path);
            if (client is null || client.Version < fromVersion || !seen.Add(client.Path))
                throw InvalidCopyTarget(server, path, "패치 대상 경로나 버전이 올바르지 않습니다.");
            clients.Add(client);
        }
        return clients.ToArray();
    }

    private static PatchOperationException InvalidCopyTarget(GameServer server, string path, string message)
        => new($"{message}\n{path}", server, PatchFailureStage.ValidatePatchTargets,
            new InvalidOperationException(message), targetPath: path);

    internal static CreateSymbolMultiClientArgs BuildExistingMultiClientPatchArgs(
        GameServer targetServer, string originClientPath, ClientSettings clientSettings)
    {
        return new CreateSymbolMultiClientArgs
        {
            InstallPath = originClientPath,
            DestPath2 = GameClientHelper.TryValidateCloneInstallPath(targetServer, clientSettings.Client2Path).Success
                ? clientSettings.Client2Path : string.Empty,
            DestPath3 = GameClientHelper.TryValidateCloneInstallPath(targetServer, clientSettings.Client3Path).Success
                ? clientSettings.Client3Path : string.Empty
        };
    }

    private static void ApplyMultiClientPatchIfNeeded(CreateSymbolMultiClientArgs? args, CancellationToken ct)
    {
        if (args is null || (string.IsNullOrWhiteSpace(args.DestPath2) && string.IsNullOrWhiteSpace(args.DestPath3)))
            return;

        CreateSymbolMultiClientResult result = new MultiClientService(ct).TryCreateSymbolMultiClient(args);
        if (!result.Success)
        {
            throw result.Exception is null
                ? new IOException($"다클라 패치 적용 실패: {result.Reason}")
                : new IOException($"다클라 패치 적용 실패: {result.Reason}", result.Exception);
        }
    }

    private static DownloadOptions CreateDownloadOptions(PatchRunOptions options)
    {
        DownloadExistingArtifactMode existingArtifactMode =
            options.ArchiveReuseMode == PatchArchiveReuseMode.RestartFromScratch
                ? DownloadExistingArtifactMode.RestartFromScratch
                : DownloadExistingArtifactMode.ResumeIfPossible;

        return new DownloadOptions(
            Overwrite: true,
            MaxRetries: 8,
            BufferSize: 1024 * 1024,
            ExistingArtifactMode: existingArtifactMode);
    }

    private static async Task<DirectoryDeleteResult> TryDeleteDirectoryIfExistsAsync(
    string path,
    CancellationToken ct,
    int maxAttempts = 5)
    {
        if (!Directory.Exists(path))
            return new DirectoryDeleteResult(true, path, null, null);

        Exception? lastException = null;

        for (int attempt = 1; attempt <= maxAttempts; ++attempt)
        {
            ct.ThrowIfCancellationRequested();

            try
            {
                if (Directory.Exists(path))
                    Directory.Delete(path, recursive: true);

                if (!Directory.Exists(path))
                    return new DirectoryDeleteResult(true, path, null, null);

                lastException = new IOException($"Directory still exists after delete attempt: {path}");
            }
            catch (IOException ex)
            {
                lastException = ex;
            }
            catch (UnauthorizedAccessException ex)
            {
                lastException = ex;
            }

            Debug.WriteLine(
                $"[PatchManager] Delete temp root failed. " +
                $"attempt={attempt}/{maxAttempts}, " +
                $"path={path}, " +
                $"error={lastException?.Message}");

            if (attempt < maxAttempts)
                await Task.Delay(TimeSpan.FromMilliseconds(200 * attempt), ct).ConfigureAwait(false);
        }

        Debug.WriteLine(
            $"[PatchManager] Delete temp root gave up. " +
            $"path={path}, " +
            $"error={lastException}");

        return new DirectoryDeleteResult(
            false,
            path,
            DirectoryDeleteFailureStage.DeleteDirectory,
            lastException ?? new IOException($"Failed to delete directory: {path}"));
    }

    private static void EnsureContainedPath(string root, string target)
    {
        string basePath = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        string path = Path.GetFullPath(target);
        if (!path.Equals(Path.TrimEndingDirectorySeparator(basePath), StringComparison.OrdinalIgnoreCase)
            && !path.StartsWith(basePath, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException($"Patch path escapes the selected game folder: {target}");
    }
}

