using Xunit;
using Fineage.Launcher.Config;

namespace Fineage.Launcher.Tests;

public sealed class LauncherConfigTests
{
    [Fact]
    public async Task Load_reads_launcher_json_fields()
    {
        var root = Path.Combine(Path.GetTempPath(), "fineage-launcher-" + Guid.NewGuid());
        var configPath = Path.Combine(root, "launcher.json");
        try
        {
            Directory.CreateDirectory(root);
            var json = """
                       {
                         "manifestUrl": "https://example.invalid/client/win-x64/manifest.json",
                         "channel": "playtest",
                         "installDir": "/games/fineage",
                         "launchExecutable": "Fineage.exe",
                         "publicKeyBase64": "base64:AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA=",
                         "launcherManifestUrl": "https://example.invalid/launcher/win-x64/manifest.json"
                       }
                       """;
            await File.WriteAllTextAsync(configPath, json);

            var config = await LauncherConfigLoader.LoadAsync(configPath, CancellationToken.None);
            Assert.Equal("https://example.invalid/client/win-x64/manifest.json", config.ManifestUrl);
            Assert.Equal("playtest", config.Channel);
            Assert.Equal("/games/fineage", config.InstallDir);
            Assert.Equal("Fineage.exe", config.LaunchExecutable);
            Assert.Equal("https://example.invalid/launcher/win-x64/manifest.json", config.LauncherManifestUrl);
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
    public async Task Load_migrates_prior_dl_host_to_fineage_world()
    {
        var root = Path.Combine(Path.GetTempPath(), "fineage-launcher-" + Guid.NewGuid());
        var configPath = Path.Combine(root, "launcher.json");
        try
        {
            Directory.CreateDirectory(root);
            var json = """
                       {
                         "manifestUrl": "https://dl.fineage.evpoint.by/client/win-x64/manifest.json",
                         "installDir": "/games/fineage",
                         "launcherManifestUrl": "https://dl.fineage.evpoint.by/launcher/win-x64/manifest.json"
                       }
                       """;
            await File.WriteAllTextAsync(configPath, json);

            var config = await LauncherConfigLoader.LoadAsync(configPath, CancellationToken.None);
            Assert.Equal("https://dl.fineage.world/client/win-x64/manifest.json", config.ManifestUrl);
            Assert.Equal("https://dl.fineage.world/launcher/win-x64/manifest.json", config.LauncherManifestUrl);
            Assert.Equal("/games/fineage", config.InstallDir);

            var rewritten = await File.ReadAllTextAsync(configPath);
            Assert.Contains("dl.fineage.world", rewritten, StringComparison.Ordinal);
            Assert.DoesNotContain("evpoint", rewritten, StringComparison.Ordinal);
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
    public void Cli_overrides_take_precedence_over_file()
    {
        var config = new LauncherConfig
        {
            ManifestUrl = "https://example.invalid/from-file/manifest.json",
            InstallDir = "/from-file",
        };

        LauncherConfigLoader.ApplyCliOverrides(config, new LauncherCliOverrides
        {
            ManifestUrl = "https://example.invalid/from-cli/manifest.json",
        });

        Assert.Equal("https://example.invalid/from-cli/manifest.json", config.ManifestUrl);
        Assert.Equal("/from-file", config.InstallDir);
    }
}