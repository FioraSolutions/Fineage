using System.Text.Json;
using Xunit;
using Fineage.Launcher.Http;
using Fineage.Launcher.Manifest;
using Fineage.Launcher.Patching;
using Fineage.Launcher.Updates;

namespace Fineage.Launcher.Tests;

public sealed class UpdateCheckTests
{
    [Fact]
    public async Task Check_json_reports_delta_savings_for_partial_patch()
    {
        var root = Path.Combine(Path.GetTempPath(), "fineage-launcher-" + Guid.NewGuid());
        var installDir = Path.Combine(root, "install");
        try
        {
            var (buildV1, manifestV1, manifestV1Bytes) = await LauncherTestContent.CreateBuildV1Async(
                root,
                new DateTimeOffset(2026, 1, 2, 0, 0, 0, TimeSpan.Zero));
            await new DeltaPatcher().ApplyUpdateAsync(
                new Uri(LauncherTestContent.ManifestBaseUrl),
                installDir,
                new FakeHttpFileFetcher(LauncherTestContent.BuildFakeHttpFileMap(buildV1, manifestV1Bytes, manifestV1)),
                null,
                null,
                CancellationToken.None);

            var (manifestV2, manifestV2Bytes) = await LauncherTestContent.CreateBuildV2FromV1Async(
                buildV1,
                new DateTimeOffset(2026, 1, 3, 0, 0, 0, TimeSpan.Zero));
            var httpV2 = LauncherTestContent.BuildFakeHttpFileMap(buildV1, manifestV2Bytes, manifestV2);
            var checker = new UpdateCheckService();
            var summary = await checker.CheckAsync(
                new Uri(LauncherTestContent.ManifestBaseUrl),
                installDir,
                channel: "playtest",
                manifestPublicKey: null,
                new FakeHttpFileFetcher(httpV2),
                CancellationToken.None);

            Assert.Equal("1.0.0", summary.CurrentVersion);
            Assert.Equal("2.0.0", summary.TargetVersion);
            Assert.True(summary.UpdateAvailable);
            Assert.True(summary.BytesToDownload > 0);
            Assert.True(summary.BytesToDownload < summary.FullInstallBytes);
            Assert.True(summary.DeltaSavingsPercent > 0);

            var json = JsonSerializer.Serialize(summary);
            using var doc = JsonDocument.Parse(json);
            Assert.Equal("2.0.0", doc.RootElement.GetProperty("targetVersion").GetString());
            Assert.True(doc.RootElement.GetProperty("deltaSavingsPercent").GetDouble() > 0);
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