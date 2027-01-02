namespace Fineage.Launcher;

internal static class RelativePathSafety
{
    public static bool IsSafeManifestRelativePath(string relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath))
        {
            return false;
        }

        if (relativePath.Contains('\0'))
        {
            return false;
        }

        var normalized = relativePath.Replace('\\', '/');
        if (normalized.StartsWith('/') || normalized.StartsWith("./", StringComparison.Ordinal))
        {
            return false;
        }

        var segments = normalized.Split('/', StringSplitOptions.RemoveEmptyEntries);
        foreach (var segment in segments)
        {
            if (segment == "..")
            {
                return false;
            }
        }

        return true;
    }

    public static string NormalizeRelativePath(string relativePath)
    {
        return relativePath.Replace('\\', '/').TrimStart('/');
    }

    public static string CombineWithInstallRoot(string installRoot, string relativePath)
    {
        var combined = Path.GetFullPath(Path.Combine(installRoot, relativePath.Replace('/', Path.DirectorySeparatorChar)));
        var rootFull = Path.GetFullPath(installRoot);
        if (!combined.StartsWith(rootFull + Path.DirectorySeparatorChar, StringComparison.Ordinal)
            && !combined.Equals(rootFull, StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"Manifest path escapes install directory: {relativePath}");
        }

        return combined;
    }
}