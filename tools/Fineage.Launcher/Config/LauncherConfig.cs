using System.Text.Json.Serialization;

namespace Fineage.Launcher.Config;

internal sealed class LauncherConfig
{
    [JsonPropertyName("manifestUrl")]
    public string? ManifestUrl { get; set; }

    [JsonPropertyName("channel")]
    public string? Channel { get; set; }

    [JsonPropertyName("installDir")]
    public string? InstallDir { get; set; }

    [JsonPropertyName("launchExecutable")]
    public string? LaunchExecutable { get; set; }

    [JsonPropertyName("publicKeyBase64")]
    public string? PublicKeyBase64 { get; set; }

    [JsonPropertyName("launcherManifestUrl")]
    public string? LauncherManifestUrl { get; set; }

    public LauncherConfig Clone() => new()
    {
        ManifestUrl = ManifestUrl,
        Channel = Channel,
        InstallDir = InstallDir,
        LaunchExecutable = LaunchExecutable,
        PublicKeyBase64 = PublicKeyBase64,
        LauncherManifestUrl = LauncherManifestUrl,
    };
}