namespace Fineage.Launcher.Config;

/// <summary>
/// Moves shipped launcher defaults from the prior evpoint.by download host to fineage.world.
/// Custom URLs and non-default settings are preserved.
/// </summary>
internal static class LauncherConfigMigrator
{
    internal const string PriorDownloadHost = "dl.fineage.evpoint.by";
    internal const string DownloadHost = "dl.fineage.world";

    public static bool MigrateShippedDefaults(LauncherConfig config)
    {
        bool changed = false;
        if (TryMigrateUrl(config.ManifestUrl, out string? manifestUrl))
        {
            config.ManifestUrl = manifestUrl;
            changed = true;
        }

        if (TryMigrateUrl(config.LauncherManifestUrl, out string? launcherManifestUrl))
        {
            config.LauncherManifestUrl = launcherManifestUrl;
            changed = true;
        }

        return changed;
    }

    static bool TryMigrateUrl(string? value, out string? migrated)
    {
        migrated = value;
        if (string.IsNullOrWhiteSpace(value))
            return false;

        if (!Uri.TryCreate(value.Trim(), UriKind.Absolute, out Uri? uri))
            return false;

        if (!string.Equals(uri.Host, PriorDownloadHost, StringComparison.OrdinalIgnoreCase))
            return false;

        var builder = new UriBuilder(uri)
        {
            Host = DownloadHost,
        };
        migrated = builder.Uri.AbsoluteUri;
        return true;
    }
}