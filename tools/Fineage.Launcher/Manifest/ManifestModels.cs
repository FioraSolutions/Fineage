namespace Fineage.Launcher.Manifest;

internal sealed class ReleaseManifest
{
    public required string Version { get; init; }

    public required string Platform { get; init; }

    public required string GeneratedAtUtc { get; init; }

    public required List<ManifestFileEntry> Files { get; init; }
}

internal sealed class ManifestFileEntry
{
    public required string RelativePath { get; init; }

    public required long Size { get; init; }

    public required string Sha256 { get; init; }

    public List<ManifestChunkEntry>? Chunks { get; init; }
}

internal sealed class ManifestChunkEntry
{
    public required int Index { get; init; }

    public required long Offset { get; init; }

    public required int Size { get; init; }

    public required string Sha256 { get; init; }
}