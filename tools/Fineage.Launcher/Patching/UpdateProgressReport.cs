namespace Fineage.Launcher.Patching;

internal readonly record struct UpdateProgressReport(
    int FilesChecked,
    long BytesToDownload,
    long TotalInstallBytes,
    long BytesDownloaded);