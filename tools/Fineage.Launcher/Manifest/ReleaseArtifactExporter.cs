namespace Fineage.Launcher.Manifest;

internal sealed class ReleaseArtifactExporter
{
    public async Task ExportAsync(
        string buildDirectory,
        ReleaseManifest manifest,
        string publishDirectory,
        CancellationToken cancellationToken)
    {
        var buildRoot = Path.GetFullPath(buildDirectory);
        var publishRoot = Path.GetFullPath(publishDirectory);
        Directory.CreateDirectory(publishRoot);

        var exportedChunks = new HashSet<string>(StringComparer.Ordinal);

        foreach (var file in manifest.Files)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var sourcePath = Path.Combine(buildRoot, file.RelativePath.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(sourcePath))
            {
                throw new FileNotFoundException($"Build file missing for manifest entry: {file.RelativePath}", sourcePath);
            }

            if (file.Chunks is { Count: > 0 })
            {
                await ExportChunksAsync(sourcePath, file, publishRoot, exportedChunks, cancellationToken);
                continue;
            }

            var destination = RelativePathSafety.CombineWithInstallRoot(publishRoot, file.RelativePath);
            var destinationDir = Path.GetDirectoryName(destination);
            if (!string.IsNullOrEmpty(destinationDir))
            {
                Directory.CreateDirectory(destinationDir);
            }

            File.Copy(sourcePath, destination, overwrite: true);
        }
    }

    private static async Task ExportChunksAsync(
        string sourcePath,
        ManifestFileEntry file,
        string publishRoot,
        HashSet<string> exportedChunks,
        CancellationToken cancellationToken)
    {
        await using var stream = File.OpenRead(sourcePath);
        foreach (var chunk in file.Chunks!.OrderBy(c => c.Index))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!exportedChunks.Add(chunk.Sha256))
            {
                continue;
            }

            var chunkPath = Path.Combine(publishRoot, "chunks", chunk.Sha256);
            if (File.Exists(chunkPath))
            {
                continue;
            }

            var chunkDir = Path.GetDirectoryName(chunkPath);
            if (!string.IsNullOrEmpty(chunkDir))
            {
                Directory.CreateDirectory(chunkDir);
            }

            stream.Seek(chunk.Offset, SeekOrigin.Begin);
            var buffer = new byte[chunk.Size];
            var read = await stream.ReadAsync(buffer.AsMemory(0, chunk.Size), cancellationToken);
            if (read != chunk.Size)
            {
                throw new InvalidOperationException(
                    $"Unexpected EOF exporting chunk {chunk.Sha256} from {file.RelativePath}");
            }

            await File.WriteAllBytesAsync(chunkPath, buffer, cancellationToken);
        }
    }
}