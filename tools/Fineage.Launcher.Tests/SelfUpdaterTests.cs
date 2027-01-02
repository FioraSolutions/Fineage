using Xunit;
using Fineage.Launcher.Crypto;
using Fineage.Launcher.Http;
using Fineage.Launcher.Manifest;
using Fineage.Launcher.Updates;

namespace Fineage.Launcher.Tests;

public sealed class SelfUpdaterTests
{
    [Fact]
    public async Task Apply_rejects_corrupt_launcher_binary_hash()
    {
        var root = Path.Combine(Path.GetTempPath(), "fineage-launcher-" + Guid.NewGuid());
        var exePath = Path.Combine(root, "fineage-updater");
        try
        {
            Directory.CreateDirectory(root);
            await File.WriteAllTextAsync(exePath, "version-1");

            var goodBytes = new byte[] { 9, 8, 7, 6 };
            var goodHash = ContentHashes.Sha256Hex(goodBytes);
            var manifest = new ReleaseManifest
            {
                Version = "9.9.9",
                Platform = "osx-x64",
                GeneratedAtUtc = "2026-01-02T00:00:00Z",
                Files =
                [
                    new ManifestFileEntry
                    {
                        RelativePath = "fineage-updater",
                        Size = goodBytes.Length,
                        Sha256 = goodHash,
                    },
                ],
            };
            var manifestBytes = ManifestJson.SerializeDeterministic(manifest);
            var badBytes = new byte[] { 1, 2, 3 };
            var http = new Dictionary<string, byte[]>(StringComparer.Ordinal)
            {
                ["launcher/osx-x64/manifest.json"] = manifestBytes,
                ["launcher/osx-x64/fineage-updater"] = badBytes,
            };

            var updater = new SelfUpdater();
            await Assert.ThrowsAsync<InvalidOperationException>(() => updater.ApplyAsync(
                new Uri("https://example.invalid/launcher/osx-x64/manifest.json"),
                exePath,
                manifestPublicKey: null,
                new FakeHttpFileFetcher(http),
                dryRun: false,
                CancellationToken.None));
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
    public async Task Apply_verifies_sha256_and_replaces_executable_on_unix()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        var root = Path.Combine(Path.GetTempPath(), "fineage-launcher-" + Guid.NewGuid());
        var exePath = Path.Combine(root, "fineage-updater");
        try
        {
            Directory.CreateDirectory(root);
            await File.WriteAllTextAsync(exePath, "version-1");

            var goodBytes = new byte[] { 9, 8, 7, 6 };
            var goodHash = ContentHashes.Sha256Hex(goodBytes);
            var manifest = new ReleaseManifest
            {
                Version = "9.9.9",
                Platform = "osx-x64",
                GeneratedAtUtc = "2026-01-02T00:00:00Z",
                Files =
                [
                    new ManifestFileEntry
                    {
                        RelativePath = "fineage-updater",
                        Size = goodBytes.Length,
                        Sha256 = goodHash,
                    },
                ],
            };
            var manifestBytes = ManifestJson.SerializeDeterministic(manifest);
            var http = new Dictionary<string, byte[]>(StringComparer.Ordinal)
            {
                ["launcher/osx-x64/manifest.json"] = manifestBytes,
                ["launcher/osx-x64/fineage-updater"] = goodBytes,
            };

            var updater = new SelfUpdater();
            await updater.ApplyAsync(
                new Uri("https://example.invalid/launcher/osx-x64/manifest.json"),
                exePath,
                manifestPublicKey: null,
                new FakeHttpFileFetcher(http),
                dryRun: false,
                CancellationToken.None);

            var hash = await ContentHashes.Sha256HexFileAsync(exePath, CancellationToken.None);
            Assert.Equal(goodHash, hash);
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
    public void CleanupPreviousBackup_removes_old_sidecar()
    {
        var root = Path.Combine(Path.GetTempPath(), "fineage-launcher-" + Guid.NewGuid());
        var exePath = Path.Combine(root, "fineage-updater.exe");
        var oldPath = exePath + SelfUpdater.BackupSuffix;
        try
        {
            Directory.CreateDirectory(root);
            File.WriteAllText(exePath, "current");
            File.WriteAllText(oldPath, "previous");

            new SelfUpdater().CleanupPreviousBackup(exePath);
            Assert.False(File.Exists(oldPath));
            Assert.True(File.Exists(exePath));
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