using Xunit;
using Fineage.Launcher.Crypto;
using Fineage.Launcher.Manifest;
using Fineage.Launcher.Patching;

namespace Fineage.Launcher.Tests;

public sealed class DeltaPatcherIntegrationTests
{
    [Fact]
    public async Task Fresh_install_downloads_all_files_and_verifies_hashes()
    {
        var root = Path.Combine(Path.GetTempPath(), "fineage-launcher-" + Guid.NewGuid());
        var installDir = Path.Combine(root, "install");
        try
        {
            var (buildDir, manifest, manifestBytes) = await LauncherTestContent.CreateBuildV1Async(
                root,
                new DateTimeOffset(2026, 1, 2, 0, 0, 0, TimeSpan.Zero));
            var httpFiles = LauncherTestContent.BuildFakeHttpFileMap(buildDir, manifestBytes, manifest);
            var fetcher = new FakeHttpFileFetcher(httpFiles);
            var patcher = new DeltaPatcher();

            await patcher.ApplyUpdateAsync(
                new Uri(LauncherTestContent.ManifestBaseUrl),
                installDir,
                fetcher,
                manifestPublicKey: null,
                onProgress: null,
                CancellationToken.None);

            foreach (var entry in manifest.Files)
            {
                var local = Path.Combine(installDir, entry.RelativePath.Replace('/', Path.DirectorySeparatorChar));
                Assert.True(File.Exists(local));
                var hash = await ContentHashes.Sha256HexFileAsync(local, CancellationToken.None);
                Assert.Equal(entry.Sha256, hash);
            }

            Assert.True(fetcher.BytesServed > 0);
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    [Fact]
    public async Task Patch_v1_to_v2_downloads_only_changed_file_and_changed_chunks()
    {
        var root = Path.Combine(Path.GetTempPath(), "fineage-launcher-" + Guid.NewGuid());
        var installDir = Path.Combine(root, "install");
        try
        {
            var (buildV1, manifestV1, manifestV1Bytes) = await LauncherTestContent.CreateBuildV1Async(
                root,
                new DateTimeOffset(2026, 1, 2, 0, 0, 0, TimeSpan.Zero));
            var httpV1 = LauncherTestContent.BuildFakeHttpFileMap(buildV1, manifestV1Bytes, manifestV1);
            await new DeltaPatcher().ApplyUpdateAsync(
                new Uri(LauncherTestContent.ManifestBaseUrl),
                installDir,
                new FakeHttpFileFetcher(httpV1),
                null,
                null,
                CancellationToken.None);

            var fullInstallBytes = httpV1.Values.Sum(b => (long)b.Length);

            var (manifestV2, manifestV2Bytes) = await LauncherTestContent.CreateBuildV2FromV1Async(
                buildV1,
                new DateTimeOffset(2026, 1, 3, 0, 0, 0, TimeSpan.Zero));
            var httpV2 = LauncherTestContent.BuildFakeHttpFileMap(buildV1, manifestV2Bytes, manifestV2);
            var fetcher = new FakeHttpFileFetcher(httpV2);

            await new DeltaPatcher().ApplyUpdateAsync(
                new Uri(LauncherTestContent.ManifestBaseUrl),
                installDir,
                fetcher,
                null,
                null,
                CancellationToken.None);

            var readme = await File.ReadAllTextAsync(Path.Combine(installDir, "readme.txt"));
            Assert.Equal("v2", readme);

            var assetsEntry = manifestV2.Files.Single(f => f.RelativePath.EndsWith("sharedassets0.assets"));
            var localAssets = Path.Combine(installDir, assetsEntry.RelativePath.Replace('/', Path.DirectorySeparatorChar));
            Assert.Equal(assetsEntry.Sha256, await ContentHashes.Sha256HexFileAsync(localAssets, CancellationToken.None));

            Assert.True(fetcher.BytesServed < fullInstallBytes / 4);
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    [Fact]
    public async Task Corrupt_download_does_not_replace_existing_files()
    {
        var root = Path.Combine(Path.GetTempPath(), "fineage-launcher-" + Guid.NewGuid());
        var installDir = Path.Combine(root, "install");
        try
        {
            var (buildDir, _, manifestV1Bytes) = await LauncherTestContent.CreateBuildV1Async(
                root,
                new DateTimeOffset(2026, 1, 2, 0, 0, 0, TimeSpan.Zero));
            var manifestV1 = ManifestJson.Deserialize(manifestV1Bytes);
            await new DeltaPatcher().ApplyUpdateAsync(
                new Uri(LauncherTestContent.ManifestBaseUrl),
                installDir,
                new FakeHttpFileFetcher(LauncherTestContent.BuildFakeHttpFileMap(buildDir, manifestV1Bytes, manifestV1)),
                null,
                null,
                CancellationToken.None);

            var readmePath = Path.Combine(installDir, "readme.txt");
            var assetsPath = Path.Combine(installDir, "Fineage_Data", "sharedassets0.assets");
            var readmeBefore = await File.ReadAllTextAsync(readmePath);
            var assetsHashBefore = await ContentHashes.Sha256HexFileAsync(assetsPath, CancellationToken.None);

            var (manifestV2, manifestV2Bytes) = await LauncherTestContent.CreateBuildV2FromV1Async(
                buildDir,
                new DateTimeOffset(2026, 1, 3, 0, 0, 0, TimeSpan.Zero));
            var corrupt = LauncherTestContent.BuildFakeHttpFileMap(buildDir, manifestV2Bytes, manifestV2);
            var changedChunk = manifestV2.Files.Single(f => f.RelativePath.EndsWith("sharedassets0.assets"))
                .Chunks!
                .First(c => c.Index == 1);
            corrupt[$"client/win-x64/chunks/{changedChunk.Sha256}"] = new byte[changedChunk.Size];

            var ex = await Assert.ThrowsAsync<InvalidOperationException>(async () =>
            {
                await new DeltaPatcher().ApplyUpdateAsync(
                    new Uri(LauncherTestContent.ManifestBaseUrl),
                    installDir,
                    new FakeHttpFileFetcher(corrupt),
                    null,
                    null,
                    CancellationToken.None);
            });

            Assert.Contains("hash mismatch", ex.Message, StringComparison.OrdinalIgnoreCase);
            Assert.Equal(readmeBefore, await File.ReadAllTextAsync(readmePath));
            Assert.Equal(assetsHashBefore, await ContentHashes.Sha256HexFileAsync(assetsPath, CancellationToken.None));
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    [Fact]
    public async Task Interrupted_download_resumes_from_staging_without_redownloading_verified_chunks()
    {
        var root = Path.Combine(Path.GetTempPath(), "fineage-launcher-" + Guid.NewGuid());
        var installDir = Path.Combine(root, "install-partial");
        try
        {
            var (buildDir, manifest, manifestBytes) = await LauncherTestContent.CreateBuildV1Async(
                root,
                new DateTimeOffset(2026, 1, 2, 0, 0, 0, TimeSpan.Zero));
            var httpFiles = LauncherTestContent.BuildFakeHttpFileMap(buildDir, manifestBytes, manifest);
            var assets = manifest.Files.Single(f => f.RelativePath.EndsWith("sharedassets0.assets"));
            var firstChunk = assets.Chunks!.OrderBy(c => c.Index).First();
            var stagingChunk = Path.Combine(installDir, DeltaPatcher.StagingDirectoryName, "chunks", firstChunk.Sha256);
            Directory.CreateDirectory(Path.GetDirectoryName(stagingChunk)!);
            await File.WriteAllBytesAsync(stagingChunk, File.ReadAllBytes(Path.Combine(buildDir,
                assets.RelativePath.Replace('/', Path.DirectorySeparatorChar))).AsSpan((int)firstChunk.Offset, firstChunk.Size).ToArray());

            var fetcher = new FakeHttpFileFetcher(httpFiles);
            await new DeltaPatcher().ApplyUpdateAsync(
                new Uri(LauncherTestContent.ManifestBaseUrl),
                installDir,
                fetcher,
                null,
                null,
                CancellationToken.None);

            Assert.True(File.Exists(Path.Combine(installDir, "Fineage.exe")));
            Assert.True(fetcher.BytesServed < httpFiles.Values.Sum(b => (long)b.Length));
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    [Fact]
    public async Task Obsolete_files_are_removed_after_update()
    {
        var root = Path.Combine(Path.GetTempPath(), "fineage-launcher-" + Guid.NewGuid());
        var installDir = Path.Combine(root, "install");
        try
        {
            var (buildDir, manifest, manifestBytes) = await LauncherTestContent.CreateBuildV1Async(
                root,
                new DateTimeOffset(2026, 1, 2, 0, 0, 0, TimeSpan.Zero));
            Directory.CreateDirectory(installDir);
            var stale = Path.Combine(installDir, "old", "cache.dat");
            Directory.CreateDirectory(Path.GetDirectoryName(stale)!);
            await File.WriteAllTextAsync(stale, "remove-me");

            await new DeltaPatcher().ApplyUpdateAsync(
                new Uri(LauncherTestContent.ManifestBaseUrl),
                installDir,
                new FakeHttpFileFetcher(LauncherTestContent.BuildFakeHttpFileMap(buildDir, manifestBytes, manifest)),
                null,
                null,
                CancellationToken.None);

            Assert.False(File.Exists(stale));
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }
}