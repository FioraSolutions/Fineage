using System.Text.Json;

namespace Fineage.Launcher.Config;

internal static class LauncherConfigLoader
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    public static async Task<LauncherConfig> LoadAsync(string? configPath, CancellationToken cancellationToken)
    {
        var path = ResolveConfigPath(configPath);
        if (!File.Exists(path))
        {
            return new LauncherConfig();
        }

        await using var stream = File.OpenRead(path);
        return await JsonSerializer.DeserializeAsync<LauncherConfig>(stream, JsonOptions, cancellationToken)
               ?? new LauncherConfig();
    }

    public static string ResolveConfigPath(string? explicitPath)
    {
        if (!string.IsNullOrWhiteSpace(explicitPath))
        {
            return Path.GetFullPath(explicitPath);
        }

        var exeDir = AppContext.BaseDirectory;
        return Path.Combine(exeDir, "launcher.json");
    }

    public static void ApplyCliOverrides(LauncherConfig config, LauncherCliOverrides overrides)
    {
        if (!string.IsNullOrWhiteSpace(overrides.ManifestUrl))
        {
            config.ManifestUrl = overrides.ManifestUrl;
        }

        if (!string.IsNullOrWhiteSpace(overrides.Channel))
        {
            config.Channel = overrides.Channel;
        }

        if (!string.IsNullOrWhiteSpace(overrides.InstallDir))
        {
            config.InstallDir = overrides.InstallDir;
        }

        if (!string.IsNullOrWhiteSpace(overrides.LaunchExecutable))
        {
            config.LaunchExecutable = overrides.LaunchExecutable;
        }

        if (!string.IsNullOrWhiteSpace(overrides.PublicKeyBase64))
        {
            config.PublicKeyBase64 = overrides.PublicKeyBase64;
        }

        if (!string.IsNullOrWhiteSpace(overrides.LauncherManifestUrl))
        {
            config.LauncherManifestUrl = overrides.LauncherManifestUrl;
        }
    }
}

internal sealed class LauncherCliOverrides
{
    public string? ManifestUrl { get; set; }

    public string? Channel { get; set; }

    public string? InstallDir { get; set; }

    public string? LaunchExecutable { get; set; }

    public string? PublicKeyBase64 { get; set; }

    public string? LauncherManifestUrl { get; set; }
}