using Fineage.Launcher.Chunking;
using Fineage.Launcher.Crypto;
using Fineage.Launcher.Http;
using Fineage.Launcher.Manifest;

namespace Fineage.Launcher.Patching;

internal sealed class DeltaPatcher
{
    public const string StagingDirectoryName = ".fineage-patch-tmp";

    public async Task ApplyUpdateAsync(
        Uri manifestUrl,
        string installDirectory,
        IHttpFileFetcher fetcher,
        byte[]? manifestPublicKey,
        Action<UpdateProgressReport>? onProgress,
        CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(installDirectory);
        var stagingRoot = Path.Combine(installDirectory, StagingDirectoryName);
        Directory.CreateDirectory(stagingRoot);

        var manifestBytes = await fetcher.FetchAsync(manifestUrl, cancellationToken);
        await ManifestSignature.VerifyOptionalSignatureAsync(
            manifestBytes,
            manifestUrl,
            manifestPublicKey,
            fetcher,
            cancellationToken);

        var manifest = ManifestJson.Deserialize(manifestBytes);
        ValidateManifest(manifest);

        var urls = new ManifestContentUrls(manifestUrl);
        var planner = new PatchPlanner();
        var plan = await planner.BuildPlanAsync(installDirectory, manifest, urls, stagingRoot, cancellationToken);

        long bytesDownloaded = 0;
        int filesChecked = plan.UnchangedFiles.Count;
        Report();

        foreach (var download in plan.Downloads)
        {
            cancellationToken.ThrowIfCancellationRequested();
            bytesDownloaded += await DownloadVerifiedAsync(download, fetcher, cancellationToken);
            Report();
        }

        foreach (var relativePath in plan.FilesToMaterialize.OrderBy(p => p, StringComparer.Ordinal))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var entry = manifest.Files.First(f => f.RelativePath == relativePath);
            var destination = RelativePathSafety.CombineWithInstallRoot(installDirectory, relativePath);
            await MaterializeFileAsync(entry, destination, stagingRoot, installDirectory, cancellationToken);
            filesChecked++;
            Report();
        }

        foreach (var relative in plan.ObsoleteRelativePaths)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var path = RelativePathSafety.CombineWithInstallRoot(installDirectory, relative);
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }

        TryCleanupEmptyDirs(installDirectory, installDirectory);
        await InstallManifestStore.WriteAsync(installDirectory, manifestBytes, cancellationToken);

        void Report() => onProgress?.Invoke(new UpdateProgressReport(
            filesChecked,
            plan.BytesToDownload,
            plan.TotalInstallBytes,
            bytesDownloaded));
    }

    private static void ValidateManifest(ReleaseManifest manifest)
    {
        foreach (var file in manifest.Files)
        {
            if (!RelativePathSafety.IsSafeManifestRelativePath(file.RelativePath))
            {
                throw new InvalidOperationException($"Unsafe manifest path rejected: {file.RelativePath}");
            }
        }
    }

    private static async Task<long> DownloadVerifiedAsync(
        DownloadItem item,
        IHttpFileFetcher fetcher,
        CancellationToken cancellationToken)
    {
        var dir = Path.GetDirectoryName(item.StagingPath);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        if (File.Exists(item.StagingPath))
        {
            var existingHash = await ContentHashes.Sha256HexFileAsync(item.StagingPath, cancellationToken);
            if (string.Equals(existingHash, item.ExpectedSha256, StringComparison.Ordinal))
            {
                var info = new FileInfo(item.StagingPath);
                return info.Length;
            }

            File.Delete(item.StagingPath);
        }

        await fetcher.FetchToFileAsync(item.Url, item.StagingPath, cancellationToken);
        var hash = await ContentHashes.Sha256HexFileAsync(item.StagingPath, cancellationToken);
        if (!string.Equals(hash, item.ExpectedSha256, StringComparison.Ordinal))
        {
            File.Delete(item.StagingPath);
            throw new InvalidOperationException(
                $"Downloaded content hash mismatch for {item.Url} (expected {item.ExpectedSha256}, got {hash})");
        }

        return item.Size;
    }

    private static async Task MaterializeFileAsync(
        ManifestFileEntry entry,
        string destinationPath,
        string stagingRoot,
        string installDirectory,
        CancellationToken cancellationToken)
    {
        var dir = Path.GetDirectoryName(destinationPath);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        var tempPath = destinationPath + ".fineage-new";
        var localPath = RelativePathSafety.CombineWithInstallRoot(installDirectory, entry.RelativePath);
        var localExists = File.Exists(localPath);

        if (entry.Chunks is { Count: > 0 })
        {
            await using (var outStream = File.Create(tempPath))
            {
                FileStream? localStream = localExists ? File.OpenRead(localPath) : null;
                try
                {
                    foreach (var chunk in entry.Chunks.OrderBy(c => c.Index))
                    {
                        var chunkPath = Path.Combine(stagingRoot, "chunks", chunk.Sha256);
                        if (File.Exists(chunkPath))
                        {
                            await using var chunkStream = File.OpenRead(chunkPath);
                            await chunkStream.CopyToAsync(outStream, cancellationToken);
                            continue;
                        }

                        if (localStream is not null)
                        {
                            localStream.Seek(chunk.Offset, SeekOrigin.Begin);
                            var buffer = new byte[chunk.Size];
                            var read = await localStream.ReadAsync(buffer.AsMemory(0, chunk.Size), cancellationToken);
                            if (read != chunk.Size)
                            {
                                throw new InvalidOperationException($"Local file too short for chunk {chunk.Index} of {entry.RelativePath}");
                            }

                            var chunkHash = ContentHashes.Sha256Hex(buffer);
                            if (!string.Equals(chunkHash, chunk.Sha256, StringComparison.Ordinal))
                            {
                                throw new InvalidOperationException(
                                    $"Local chunk {chunk.Index} hash mismatch for {entry.RelativePath}; expected download missing");
                            }

                            await outStream.WriteAsync(buffer, cancellationToken);
                            continue;
                        }

                        throw new InvalidOperationException($"Missing staged chunk {chunk.Sha256} for {entry.RelativePath}");
                    }
                }
                finally
                {
                    localStream?.Dispose();
                }
            }
        }
        else
        {
            var stagedFile = Path.Combine(stagingRoot, "files", entry.RelativePath.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(stagedFile))
            {
                throw new InvalidOperationException($"Missing staged file for {entry.RelativePath}");
            }

            File.Copy(stagedFile, tempPath, overwrite: true);
        }

        var hash = await ContentHashes.Sha256HexFileAsync(tempPath, cancellationToken);
        if (!string.Equals(hash, entry.Sha256, StringComparison.Ordinal))
        {
            File.Delete(tempPath);
            throw new InvalidOperationException(
                $"Assembled file hash mismatch for {entry.RelativePath} (expected {entry.Sha256}, got {hash})");
        }

        if (File.Exists(destinationPath))
        {
            File.Delete(destinationPath);
        }

        File.Move(tempPath, destinationPath);
    }

    private static void TryCleanupEmptyDirs(string root, string stopAt)
    {
        try
        {
            foreach (var dir in Directory.EnumerateDirectories(root, "*", SearchOption.AllDirectories).OrderByDescending(d => d.Length))
            {
                if (dir.Contains(StagingDirectoryName, StringComparison.Ordinal))
                {
                    continue;
                }

                if (Directory.EnumerateFileSystemEntries(dir).Any())
                {
                    continue;
                }

                Directory.Delete(dir);
            }
        }
        catch
        {
            // Best-effort cleanup after obsolete file removal.
        }
    }
}