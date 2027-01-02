using Fineage.Launcher.Chunking;
using Fineage.Launcher.Crypto;
using Fineage.Launcher.Manifest;

namespace Fineage.Launcher.Patching;

internal sealed class PatchPlanner
{
    public async Task<PatchPlan> BuildPlanAsync(
        string installDirectory,
        ReleaseManifest remoteManifest,
        ManifestContentUrls urls,
        string stagingRoot,
        CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(installDirectory);
        Directory.CreateDirectory(stagingRoot);

        var remotePaths = new HashSet<string>(StringComparer.Ordinal);
        var unchanged = new List<ManifestFileEntry>();
        var downloads = new List<DownloadItem>();
        var toMaterialize = new List<string>();
        long totalInstallBytes = 0;
        long bytesToDownload = 0;

        foreach (var remote in remoteManifest.Files)
        {
            cancellationToken.ThrowIfCancellationRequested();
            remotePaths.Add(remote.RelativePath);
            totalInstallBytes += remote.Size;

            var localPath = RelativePathSafety.CombineWithInstallRoot(installDirectory, remote.RelativePath);
            if (!File.Exists(localPath))
            {
                AddDownloadsForRemoteFile(remote, urls, stagingRoot, downloads, ref bytesToDownload);
                toMaterialize.Add(remote.RelativePath);
                continue;
            }

            var localInfo = new FileInfo(localPath);
            if (localInfo.Length != remote.Size)
            {
                AddDownloadsForRemoteFile(remote, urls, stagingRoot, downloads, ref bytesToDownload);
                toMaterialize.Add(remote.RelativePath);
                continue;
            }

            var localSha = await ContentHashes.Sha256HexFileAsync(localPath, cancellationToken);
            if (string.Equals(localSha, remote.Sha256, StringComparison.Ordinal))
            {
                unchanged.Add(remote);
                continue;
            }

            if (remote.Chunks is { Count: > 0 })
            {
                var chunkDownloads = await PlanChunkDownloadsAsync(
                    localPath,
                    remote,
                    urls,
                    stagingRoot,
                    cancellationToken);
                if (chunkDownloads.Count == 0)
                {
                    unchanged.Add(remote);
                    continue;
                }

                foreach (var item in chunkDownloads)
                {
                    downloads.Add(item);
                    bytesToDownload += item.Size;
                }

                toMaterialize.Add(remote.RelativePath);
            }
            else
            {
                AddDownloadsForRemoteFile(remote, urls, stagingRoot, downloads, ref bytesToDownload);
                toMaterialize.Add(remote.RelativePath);
            }
        }

        var obsolete = new List<string>();
        foreach (var absolute in Directory.EnumerateFiles(installDirectory, "*", SearchOption.AllDirectories))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var relative = RelativePathSafety.NormalizeRelativePath(
                Path.GetRelativePath(installDirectory, absolute));
            if (relative.StartsWith(".fineage/", StringComparison.Ordinal)
                || relative.StartsWith(".fineage-patch-tmp/", StringComparison.Ordinal))
            {
                continue;
            }

            if (!remotePaths.Contains(relative))
            {
                obsolete.Add(relative);
            }
        }

        obsolete.Sort(StringComparer.Ordinal);

        return new PatchPlan
        {
            UnchangedFiles = unchanged,
            Downloads = downloads,
            FilesToMaterialize = toMaterialize,
            ObsoleteRelativePaths = obsolete,
            TotalInstallBytes = totalInstallBytes,
            BytesToDownload = bytesToDownload,
        };
    }

    private static void AddDownloadsForRemoteFile(
        ManifestFileEntry remote,
        ManifestContentUrls urls,
        string stagingRoot,
        List<DownloadItem> downloads,
        ref long bytesToDownload)
    {
        if (remote.Chunks is { Count: > 0 })
        {
            foreach (var chunk in remote.Chunks.OrderBy(c => c.Index))
            {
                var stagingPath = Path.Combine(stagingRoot, "chunks", chunk.Sha256);
                downloads.Add(new DownloadItem
                {
                    RelativePath = remote.RelativePath,
                    Kind = DownloadKind.Chunk,
                    Url = urls.ChunkContentUrl(chunk.Sha256),
                    Size = chunk.Size,
                    ExpectedSha256 = chunk.Sha256,
                    ChunkIndex = chunk.Index,
                    StagingPath = stagingPath,
                });
                bytesToDownload += chunk.Size;
            }

            return;
        }

        var fileStaging = Path.Combine(stagingRoot, "files", remote.RelativePath.Replace('/', Path.DirectorySeparatorChar));
        downloads.Add(new DownloadItem
        {
            RelativePath = remote.RelativePath,
            Kind = DownloadKind.FullFile,
            Url = urls.FileContentUrl(remote.RelativePath),
            Size = remote.Size,
            ExpectedSha256 = remote.Sha256,
            StagingPath = fileStaging,
        });
        bytesToDownload += remote.Size;
    }

    private static async Task<List<DownloadItem>> PlanChunkDownloadsAsync(
        string localPath,
        ManifestFileEntry remote,
        ManifestContentUrls urls,
        string stagingRoot,
        CancellationToken cancellationToken)
    {
        var needed = new List<DownloadItem>();
        var localChunks = await ChunkBuilder.BuildChunksAsync(localPath, remote.Size, cancellationToken);
        var localByIndex = localChunks.ToDictionary(c => c.Index);

        foreach (var remoteChunk in remote.Chunks!.OrderBy(c => c.Index))
        {
            if (localByIndex.TryGetValue(remoteChunk.Index, out var localChunk)
                && localChunk.Size == remoteChunk.Size
                && localChunk.Offset == remoteChunk.Offset
                && string.Equals(localChunk.Sha256, remoteChunk.Sha256, StringComparison.Ordinal))
            {
                continue;
            }

            needed.Add(new DownloadItem
            {
                RelativePath = remote.RelativePath,
                Kind = DownloadKind.Chunk,
                Url = urls.ChunkContentUrl(remoteChunk.Sha256),
                Size = remoteChunk.Size,
                ExpectedSha256 = remoteChunk.Sha256,
                ChunkIndex = remoteChunk.Index,
                StagingPath = Path.Combine(stagingRoot, "chunks", remoteChunk.Sha256),
            });
        }

        return needed;
    }
}