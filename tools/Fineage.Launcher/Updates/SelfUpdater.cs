using System.Runtime.InteropServices;
using Fineage.Launcher.Crypto;
using Fineage.Launcher.Http;
using Fineage.Launcher.Manifest;
using Fineage.Launcher.Patching;

namespace Fineage.Launcher.Updates;

internal sealed class SelfUpdater
{
    public const string BackupSuffix = ".old";

    public void CleanupPreviousBackup(string executablePath)
    {
        var backupPath = executablePath + BackupSuffix;
        if (File.Exists(backupPath))
        {
            File.Delete(backupPath);
        }
    }

    public async Task<SelfUpdateResult> CheckAsync(
        Uri launcherManifestUrl,
        string executablePath,
        byte[]? manifestPublicKey,
        IHttpFileFetcher fetcher,
        CancellationToken cancellationToken)
    {
        CleanupPreviousBackup(executablePath);
        var plan = await BuildPlanAsync(launcherManifestUrl, executablePath, manifestPublicKey, fetcher, cancellationToken);
        return new SelfUpdateResult
        {
            CurrentVersion = LauncherVersion.Current,
            TargetVersion = plan.TargetVersion,
            UpdateAvailable = plan.UpdateAvailable,
            ExpectedSha256 = plan.ExpectedSha256,
            DownloadBytes = plan.DownloadBytes,
        };
    }

    public async Task ApplyAsync(
        Uri launcherManifestUrl,
        string executablePath,
        byte[]? manifestPublicKey,
        IHttpFileFetcher fetcher,
        bool dryRun,
        CancellationToken cancellationToken)
    {
        CleanupPreviousBackup(executablePath);
        var plan = await BuildPlanAsync(launcherManifestUrl, executablePath, manifestPublicKey, fetcher, cancellationToken);
        if (!plan.UpdateAvailable)
        {
            return;
        }

        if (dryRun)
        {
            return;
        }

        var stagingPath = executablePath + ".new";
        try
        {
            await fetcher.FetchToFileAsync(plan.DownloadUrl, stagingPath, cancellationToken);
            var hash = await ContentHashes.Sha256HexFileAsync(stagingPath, cancellationToken);
            if (!string.Equals(hash, plan.ExpectedSha256, StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    $"Launcher update hash mismatch (expected {plan.ExpectedSha256}, got {hash})");
            }

            ReplaceExecutable(executablePath, stagingPath);
        }
        finally
        {
            if (File.Exists(stagingPath))
            {
                File.Delete(stagingPath);
            }
        }
    }

    internal static void ReplaceExecutable(string executablePath, string stagedNewPath)
    {
        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            var backupPath = executablePath + BackupSuffix;
            if (File.Exists(executablePath))
            {
                if (File.Exists(backupPath))
                {
                    File.Delete(backupPath);
                }

                File.Move(executablePath, backupPath);
            }

            File.Move(stagedNewPath, executablePath);
            return;
        }

        if (File.Exists(executablePath))
        {
            File.Delete(executablePath);
        }

        File.Move(stagedNewPath, executablePath);
        if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux) || RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
        {
            File.SetUnixFileMode(executablePath, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute
                                                 | UnixFileMode.GroupRead | UnixFileMode.GroupExecute
                                                 | UnixFileMode.OtherRead | UnixFileMode.OtherExecute);
        }
    }

    private static async Task<SelfUpdatePlan> BuildPlanAsync(
        Uri launcherManifestUrl,
        string executablePath,
        byte[]? manifestPublicKey,
        IHttpFileFetcher fetcher,
        CancellationToken cancellationToken)
    {
        var manifestBytes = await fetcher.FetchAsync(launcherManifestUrl, cancellationToken);
        await ManifestSignature.VerifyOptionalSignatureAsync(
            manifestBytes,
            launcherManifestUrl,
            manifestPublicKey,
            fetcher,
            cancellationToken);

        var manifest = ManifestJson.Deserialize(manifestBytes);
        var executableName = Path.GetFileName(executablePath);
        var entry = manifest.Files.FirstOrDefault(f =>
            string.Equals(Path.GetFileName(f.RelativePath), executableName, StringComparison.OrdinalIgnoreCase))
                    ?? manifest.Files.SingleOrDefault();

        if (entry is null)
        {
            throw new InvalidOperationException("Launcher manifest contains no file entries");
        }

        var currentHash = File.Exists(executablePath)
            ? await ContentHashes.Sha256HexFileAsync(executablePath, cancellationToken)
            : null;
        var updateAvailable = currentHash is null
                              || !string.Equals(currentHash, entry.Sha256, StringComparison.Ordinal);

        var urls = new ManifestContentUrls(launcherManifestUrl);
        return new SelfUpdatePlan
        {
            TargetVersion = manifest.Version,
            ExpectedSha256 = entry.Sha256,
            DownloadBytes = entry.Size,
            UpdateAvailable = updateAvailable,
            DownloadUrl = urls.FileContentUrl(entry.RelativePath),
        };
    }

    private sealed class SelfUpdatePlan
    {
        public required string TargetVersion { get; init; }

        public required string ExpectedSha256 { get; init; }

        public required long DownloadBytes { get; init; }

        public required bool UpdateAvailable { get; init; }

        public required Uri DownloadUrl { get; init; }
    }
}

internal sealed class SelfUpdateResult
{
    public required string CurrentVersion { get; init; }

    public required string TargetVersion { get; init; }

    public required bool UpdateAvailable { get; init; }

    public required string ExpectedSha256 { get; init; }

    public required long DownloadBytes { get; init; }
}