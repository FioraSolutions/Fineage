namespace Fineage.Launcher.Http;

internal interface IHttpFileFetcher
{
    Task<byte[]> FetchAsync(Uri url, CancellationToken cancellationToken);

    Task FetchToFileAsync(Uri url, string destinationPath, CancellationToken cancellationToken);
}