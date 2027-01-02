namespace Fineage.Launcher.Patching;

internal sealed class ManifestContentUrls
{
    public ManifestContentUrls(Uri manifestUri)
    {
        var withoutFile = manifestUri.AbsoluteUri;
        var lastSlash = withoutFile.LastIndexOf('/');
        BaseUri = lastSlash >= 0
            ? new Uri(withoutFile[..(lastSlash + 1)])
            : manifestUri;
    }

    public Uri BaseUri { get; }

    public Uri FileContentUrl(string relativePath)
    {
        var escaped = string.Join('/',
            relativePath.Split('/', StringSplitOptions.RemoveEmptyEntries).Select(Uri.EscapeDataString));
        return new Uri(BaseUri, escaped);
    }

    public Uri ChunkContentUrl(string chunkSha256Hex)
    {
        return new Uri(BaseUri, $"chunks/{chunkSha256Hex}");
    }
}