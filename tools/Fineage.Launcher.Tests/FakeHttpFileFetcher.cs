using Fineage.Launcher.Http;

namespace Fineage.Launcher.Tests;

internal sealed class FakeHttpFileFetcher : IHttpFileFetcher
{
    private readonly Dictionary<string, byte[]> _files;
    private long _bytesServed;

    public FakeHttpFileFetcher(Dictionary<string, byte[]> files)
    {
        _files = files;
    }

    public long BytesServed => _bytesServed;

    public Task<byte[]> FetchAsync(Uri url, CancellationToken cancellationToken)
    {
        var bytes = Lookup(url);
        _bytesServed += bytes.Length;
        return Task.FromResult(bytes);
    }

    public async Task FetchToFileAsync(Uri url, string destinationPath, CancellationToken cancellationToken)
    {
        var bytes = Lookup(url);
        var dir = Path.GetDirectoryName(destinationPath);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }

        await File.WriteAllBytesAsync(destinationPath, bytes, cancellationToken);
        _bytesServed += bytes.Length;
    }

    private byte[] Lookup(Uri url)
    {
        var key = url.AbsolutePath.TrimStart('/');
        if (_files.TryGetValue(key, out var bytes))
        {
            return bytes;
        }

        throw new FileNotFoundException($"Fake HTTP missing path: {key}");
    }
}