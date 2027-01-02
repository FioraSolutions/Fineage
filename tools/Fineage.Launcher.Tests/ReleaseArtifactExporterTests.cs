using Xunit;
using Fineage.Launcher.Manifest;

namespace Fineage.Launcher.Tests;

public sealed class ReleaseArtifactExporterTests
{
    [Fact]
    public async Task Export_writes_chunk_files_addressed_by_sha256()
    {
        var root = Path.Combine(Path.GetTempPath(), "fineage-launcher-" + Guid.NewGuid());
        try
        {
            var (buildDir, manifest, _) = await LauncherTestContent.CreateBuildV1Async(
                root,
                new DateTimeOffset(2026, 1, 2, 0, 0, 0, TimeSpan.Zero));
            var publishDir = Path.Combine(root, "publish");
            var exporter = new ReleaseArtifactExporter();
            await exporter.ExportAsync(buildDir, manifest, publishDir, CancellationToken.None);

            var assets = manifest.Files.Single(f => f.RelativePath.EndsWith("sharedassets0.assets"));
            Assert.NotNull(assets.Chunks);
            foreach (var chunk in assets.Chunks!)
            {
                var chunkPath = Path.Combine(publishDir, "chunks", chunk.Sha256);
                Assert.True(File.Exists(chunkPath));
                Assert.Equal(chunk.Size, new FileInfo(chunkPath).Length);
            }

            var readme = manifest.Files.Single(f => f.RelativePath == "readme.txt");
            var readmePath = Path.Combine(publishDir, readme.RelativePath);
            Assert.True(File.Exists(readmePath));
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
    public async Task Build_release_manifest_script_end_to_end()
    {
        var root = Path.Combine(Path.GetTempPath(), "fineage-launcher-" + Guid.NewGuid());
        var repoRoot = FindRepoRoot();
        var script = Path.Combine(repoRoot, "scripts", "build-release-manifest.sh");
        try
        {
            var (buildDir, _, _) = await LauncherTestContent.CreateBuildV1Async(
                root,
                new DateTimeOffset(2026, 1, 2, 0, 0, 0, TimeSpan.Zero));
            var outDir = Path.Combine(root, "dist");
            var psi = new System.Diagnostics.ProcessStartInfo
            {
                FileName = "bash",
                ArgumentList = { script, "--build-dir", buildDir, "--version", "1.0.0", "--platform", "win-x64", "--out-dir", outDir },
                WorkingDirectory = repoRoot,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            using var process = System.Diagnostics.Process.Start(psi)
                                ?? throw new InvalidOperationException("Failed to start build-release-manifest.sh");
            await process.WaitForExitAsync();
            var stderr = await process.StandardError.ReadToEndAsync();
            Assert.True(process.ExitCode == 0, stderr);

            Assert.True(File.Exists(Path.Combine(outDir, "manifest.json")));
            Assert.True(Directory.Exists(Path.Combine(outDir, "chunks")));
            Assert.True(Directory.EnumerateFiles(Path.Combine(outDir, "chunks")).Any());
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    private static string FindRepoRoot()
    {
        var candidates = new[]
        {
            Environment.GetEnvironmentVariable("FINEAGE_REPO_ROOT"),
            "/agent/repos/Fineage",
        };
        foreach (var candidate in candidates)
        {
            if (string.IsNullOrWhiteSpace(candidate))
            {
                continue;
            }

            if (File.Exists(Path.Combine(candidate, "scripts", "build-release-manifest.sh")))
            {
                return candidate;
            }
        }

        var dir = AppContext.BaseDirectory;
        while (!string.IsNullOrEmpty(dir))
        {
            if (File.Exists(Path.Combine(dir, "scripts", "build-release-manifest.sh")))
            {
                return dir;
            }

            dir = Path.GetDirectoryName(dir) ?? string.Empty;
        }

        throw new InvalidOperationException("Repository root not found");
    }
}