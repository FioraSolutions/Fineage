namespace Fineage.Launcher.Http;

internal sealed class HttpFileFetcher : IHttpFileFetcher, IDisposable
{
    private readonly HttpClient _client;

    public HttpFileFetcher(HttpMessageHandler? handler = null)
    {
        _client = handler is null ? new HttpClient() : new HttpClient(handler);
    }

    public async Task<byte[]> FetchAsync(Uri url, CancellationToken cancellationToken)
    {
        using var response = await _client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsByteArrayAsync(cancellationToken);
    }

    public async Task FetchToFileAsync(Uri url, string destinationPath, CancellationToken cancellationToken)
    {
        var dir = Path.GetDirectoryName(destinationPath);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        await using var target = File.Create(destinationPath);
        using var response = await _client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        response.EnsureSuccessStatusCode();
        await response.Content.CopyToAsync(target, cancellationToken);
        await target.FlushAsync(cancellationToken);
    }

    public void Dispose()
    {
        _client.Dispose();
    }
}