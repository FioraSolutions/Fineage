using Fineage.Launcher.Chunking;
using Fineage.Launcher.Manifest;
using Fineage.Launcher.Patching;

namespace Fineage.Launcher.Tests;

internal static class LauncherTestContent
{
    public const string ManifestBaseUrl = "https://example.invalid/client/win-x64/manifest.json";

    public static async Task<(string BuildDir, ReleaseManifest Manifest, byte[] ManifestBytes)> CreateBuildV1Async(
        string root,
        DateTimeOffset generatedAt)
    {
        var buildDir = Path.Combine(root, "build-v1");
        Directory.CreateDirectory(Path.Combine(buildDir, "Fineage_Data", "StreamingAssets"));
        await File.WriteAllTextAsync(Path.Combine(buildDir, "Fineage.exe"), "client-v1");
        await File.WriteAllTextAsync(Path.Combine(buildDir, "readme.txt"), "v1");

        var assetsPath = Path.Combine(buildDir, "Fineage_Data", "sharedassets0.assets");
        await WriteLargeAssetsAsync(assetsPath, seedByte: 1);

        var builder = new ManifestBuilder();
        var manifest = await builder.BuildFromDirectoryAsync(
            buildDir,
            "1.0.0",
            "win-x64",
            generatedAt,
            CancellationToken.None);
        var json = ManifestJson.SerializeDeterministic(manifest);
        return (buildDir, manifest, json);
    }

    public static async Task<(ReleaseManifest Manifest, byte[] ManifestBytes)> CreateBuildV2FromV1Async(
        string v1BuildDir,
        DateTimeOffset generatedAt)
    {
        await File.WriteAllTextAsync(Path.Combine(v1BuildDir, "readme.txt"), "v2");

        var assetsPath = Path.Combine(v1BuildDir, "Fineage_Data", "sharedassets0.assets");
        await PatchAssetsSecondChunkAsync(assetsPath, patchByte: 200);

        var builder = new ManifestBuilder();
        var manifest = await builder.BuildFromDirectoryAsync(
            v1BuildDir,
            "2.0.0",
            "win-x64",
            generatedAt,
            CancellationToken.None);
        var json = ManifestJson.SerializeDeterministic(manifest);
        return (manifest, json);
    }

    public static Dictionary<string, byte[]> BuildFakeHttpFileMap(
        string buildDir,
        byte[] manifestBytes,
        ReleaseManifest manifest)
    {
        var map = new Dictionary<string, byte[]>(StringComparer.Ordinal)
        {
            ["client/win-x64/manifest.json"] = manifestBytes,
        };

        foreach (var file in manifest.Files)
        {
            var absolute = Path.Combine(buildDir, file.RelativePath.Replace('/', Path.DirectorySeparatorChar));
            map[$"client/win-x64/{file.RelativePath}"] = File.ReadAllBytes(absolute);
            if (file.Chunks is null)
            {
                continue;
            }

            foreach (var chunk in file.Chunks)
            {
                var chunkBytes = File.ReadAllBytes(absolute).AsSpan((int)chunk.Offset, chunk.Size).ToArray();
                map[$"client/win-x64/chunks/{chunk.Sha256}"] = chunkBytes;
            }
        }

        return map;
    }

    private static async Task WriteLargeAssetsAsync(string path, byte seedByte)
    {
        await using var stream = File.Create(path);
        var chunkSize = ChunkPolicy.ChunkSizeBytes;
        var totalSize = (chunkSize * 3) + (512 * 1024);
        var buffer = new byte[chunkSize];
        for (var i = 0; i < buffer.Length; i++)
        {
            buffer[i] = seedByte;
        }

        long written = 0;
        while (written < totalSize)
        {
            var toWrite = (int)Math.Min(buffer.Length, totalSize - written);
            await stream.WriteAsync(buffer.AsMemory(0, toWrite));
            written += toWrite;
        }
    }

    private static async Task PatchAssetsSecondChunkAsync(string path, byte patchByte)
    {
        var chunkSize = ChunkPolicy.ChunkSizeBytes;
        await using var stream = File.Open(path, FileMode.Open, FileAccess.ReadWrite);
        stream.Seek(chunkSize + 100, SeekOrigin.Begin);
        await stream.WriteAsync(new[] { patchByte });
    }
}