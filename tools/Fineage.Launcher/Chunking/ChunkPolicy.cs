namespace Fineage.Launcher.Chunking;

internal static class ChunkPolicy
{
    public const int ChunkSizeBytes = 4 * 1024 * 1024;
    public const long LargeFileThresholdBytes = 8L * 1024 * 1024;

    public static bool ShouldChunkFile(string relativePath, long sizeBytes)
    {
        if (sizeBytes <= LargeFileThresholdBytes)
        {
            return false;
        }

        var path = relativePath.Replace('\\', '/');
        var fileName = Path.GetFileName(path);
        if (fileName.EndsWith(".assets", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (fileName.StartsWith("sharedassets", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (path.Contains("/StreamingAssets/", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("StreamingAssets/", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return sizeBytes > LargeFileThresholdBytes;
    }
}