using System.Text.Json.Serialization;

namespace Fineage.Launcher.Updates;

internal sealed class UpdateCheckSummary
{
    [JsonPropertyName("currentVersion")]
    public string? CurrentVersion { get; init; }

    [JsonPropertyName("targetVersion")]
    public required string TargetVersion { get; init; }

    [JsonPropertyName("platform")]
    public required string Platform { get; init; }

    [JsonPropertyName("channel")]
    public string? Channel { get; init; }

    [JsonPropertyName("updateAvailable")]
    public required bool UpdateAvailable { get; init; }

    [JsonPropertyName("filesChanged")]
    public required int FilesChanged { get; init; }

    [JsonPropertyName("filesUnchanged")]
    public required int FilesUnchanged { get; init; }

    [JsonPropertyName("filesObsolete")]
    public required int FilesObsolete { get; init; }

    [JsonPropertyName("bytesToDownload")]
    public required long BytesToDownload { get; init; }

    [JsonPropertyName("fullInstallBytes")]
    public required long FullInstallBytes { get; init; }

    [JsonPropertyName("deltaSavingsPercent")]
    public required double DeltaSavingsPercent { get; init; }

    public static double ComputeDeltaSavingsPercent(long bytesToDownload, long fullInstallBytes)
    {
        if (fullInstallBytes <= 0)
        {
            return 0;
        }

        var ratio = 1.0 - (bytesToDownload / (double)fullInstallBytes);
        return Math.Round(Math.Max(0, Math.Min(100, ratio * 100.0)), 2);
    }
}