using Fineage.Launcher.Chunking;
using Fineage.Launcher.Crypto;

namespace Fineage.Launcher.Manifest;

internal sealed class ManifestBuilder
{
    private static readonly HashSet<string> AllowedPlatforms = new(StringComparer.Ordinal)
    {
        "win-x64",
        "osx-arm64",
        "osx-x64",
    };

    public async Task<ReleaseManifest> BuildFromDirectoryAsync(
        string buildDirectory,
        string version,
        string platform,
        DateTimeOffset? generatedAtUtc,
        CancellationToken cancellationToken)
    {
        if (!AllowedPlatforms.Contains(platform))
        {
            throw new ArgumentException($"platform must be one of: {string.Join(", ", AllowedPlatforms)}", nameof(platform));
        }

        if (!Directory.Exists(buildDirectory))
        {
            throw new DirectoryNotFoundException($"Build directory not found: {buildDirectory}");
        }

        var root = Path.GetFullPath(buildDirectory);
        var files = new List<ManifestFileEntry>();

        foreach (var absolutePath in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var relativePath = RelativePathSafety.NormalizeRelativePath(
                Path.GetRelativePath(root, absolutePath));
            if (!RelativePathSafety.IsSafeManifestRelativePath(relativePath))
            {
                throw new InvalidOperationException($"Unsafe path in build tree: {relativePath}");
            }

            var info = new FileInfo(absolutePath);
            var sha256 = await ContentHashes.Sha256HexFileAsync(absolutePath, cancellationToken);
            List<ManifestChunkEntry>? chunks = null;
            if (ChunkPolicy.ShouldChunkFile(relativePath, info.Length))
            {
                chunks = await ChunkBuilder.BuildChunksAsync(absolutePath, info.Length, cancellationToken);
            }

            files.Add(new ManifestFileEntry
            {
                RelativePath = relativePath,
                Size = info.Length,
                Sha256 = sha256,
                Chunks = chunks,
            });
        }

        files.Sort((a, b) => StringComparer.Ordinal.Compare(a.RelativePath, b.RelativePath));

        var timestamp = (generatedAtUtc ?? DateTimeOffset.UtcNow).UtcDateTime;
        return new ReleaseManifest
        {
            Version = version,
            Platform = platform,
            GeneratedAtUtc = timestamp.ToString("O"),
            Files = files,
        };
    }

    public async Task WriteManifestAsync(
        ReleaseManifest manifest,
        string outputPath,
        string? ed25519PrivateKeyPath,
        CancellationToken cancellationToken)
    {
        var jsonBytes = ManifestJson.SerializeDeterministic(manifest);
        var dir = Path.GetDirectoryName(outputPath);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        await File.WriteAllBytesAsync(outputPath, jsonBytes, cancellationToken);

        if (!string.IsNullOrWhiteSpace(ed25519PrivateKeyPath))
        {
            await ManifestSignature.WriteSignatureFileAsync(
                jsonBytes,
                outputPath + ".sig",
                ed25519PrivateKeyPath,
                cancellationToken);
        }
    }
}