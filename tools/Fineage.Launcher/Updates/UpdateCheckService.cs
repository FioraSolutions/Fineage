using Fineage.Launcher.Http;
using Fineage.Launcher.Manifest;
using Fineage.Launcher.Patching;

namespace Fineage.Launcher.Updates;

internal sealed class UpdateCheckService
{
    public async Task<UpdateCheckSummary> CheckAsync(
        Uri manifestUrl,
        string installDirectory,
        string? channel,
        byte[]? manifestPublicKey,
        IHttpFileFetcher fetcher,
        CancellationToken cancellationToken)
    {
        var manifestBytes = await fetcher.FetchAsync(manifestUrl, cancellationToken);
        await ManifestSignature.VerifyOptionalSignatureAsync(
            manifestBytes,
            manifestUrl,
            manifestPublicKey,
            fetcher,
            cancellationToken);

        var remoteManifest = ManifestJson.Deserialize(manifestBytes);
        var localManifest = await InstallManifestStore.TryReadAsync(installDirectory, cancellationToken);

        var stagingRoot = Path.Combine(Path.GetTempPath(), "fineage-check-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(stagingRoot);
        try
        {
            var urls = new ManifestContentUrls(manifestUrl);
            var planner = new PatchPlanner();
            var plan = await planner.BuildPlanAsync(
                installDirectory,
                remoteManifest,
                urls,
                stagingRoot,
                cancellationToken);

            var filesChanged = plan.FilesToMaterialize.Count + plan.ObsoleteRelativePaths.Count;
            var updateAvailable = filesChanged > 0
                                  || plan.BytesToDownload > 0
                                  || !string.Equals(localManifest?.Version, remoteManifest.Version, StringComparison.Ordinal);

            return new UpdateCheckSummary
            {
                CurrentVersion = localManifest?.Version,
                TargetVersion = remoteManifest.Version,
                Platform = remoteManifest.Platform,
                Channel = channel,
                UpdateAvailable = updateAvailable,
                FilesChanged = plan.FilesToMaterialize.Count + plan.ObsoleteRelativePaths.Count,
                FilesUnchanged = plan.UnchangedFiles.Count,
                FilesObsolete = plan.ObsoleteRelativePaths.Count,
                BytesToDownload = plan.BytesToDownload,
                FullInstallBytes = plan.TotalInstallBytes,
                DeltaSavingsPercent = UpdateCheckSummary.ComputeDeltaSavingsPercent(
                    plan.BytesToDownload,
                    plan.TotalInstallBytes),
            };
        }
        finally
        {
            try
            {
                if (Directory.Exists(stagingRoot))
                {
                    Directory.Delete(stagingRoot, recursive: true);
                }
            }
            catch
            {
                // Best-effort temp cleanup after a dry-run plan.
            }
        }
    }
}