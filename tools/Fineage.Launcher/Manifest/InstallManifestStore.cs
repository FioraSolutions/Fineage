namespace Fineage.Launcher.Manifest;

internal static class InstallManifestStore
{
    public const string RelativePath = ".fineage/installed-manifest.json";

    public static string GetPath(string installDirectory) =>
        RelativePathSafety.CombineWithInstallRoot(installDirectory, RelativePath);

    public static async Task<ReleaseManifest?> TryReadAsync(string installDirectory, CancellationToken cancellationToken)
    {
        var path = GetPath(installDirectory);
        if (!File.Exists(path))
        {
            return null;
        }

        var bytes = await File.ReadAllBytesAsync(path, cancellationToken);
        return ManifestJson.Deserialize(bytes);
    }

    public static async Task WriteAsync(string installDirectory, byte[] manifestBytes, CancellationToken cancellationToken)
    {
        var path = GetPath(installDirectory);
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        await File.WriteAllBytesAsync(path, manifestBytes, cancellationToken);
    }
}