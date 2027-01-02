using Fineage.Launcher.Manifest;

namespace Fineage.Launcher.Patching;

internal enum DownloadKind
{
    FullFile,
    Chunk,
}

internal sealed class DownloadItem
{
    public required string RelativePath { get; init; }

    public required DownloadKind Kind { get; init; }

    public required Uri Url { get; init; }

    public required long Size { get; init; }

    public required string ExpectedSha256 { get; init; }

    public int? ChunkIndex { get; init; }

    public required string StagingPath { get; init; }
}

internal sealed class PatchPlan
{
    public required List<ManifestFileEntry> UnchangedFiles { get; init; }

    public required List<DownloadItem> Downloads { get; init; }

    public required List<string> FilesToMaterialize { get; init; }

    public required List<string> ObsoleteRelativePaths { get; init; }

    public long TotalInstallBytes { get; init; }

    public long BytesToDownload { get; init; }
}