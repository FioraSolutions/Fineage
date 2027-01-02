using System.Text.Json;
using System.Text.Json.Serialization;

namespace Fineage.Launcher.Manifest;

internal static class ManifestJson
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static byte[] SerializeDeterministic(ReleaseManifest manifest)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true }))
        {
            WriteManifest(writer, manifest);
        }

        return stream.ToArray();
    }

    public static ReleaseManifest Deserialize(ReadOnlySpan<byte> json)
    {
        var parsed = JsonSerializer.Deserialize<ReleaseManifestDto>(json, SerializerOptions)
            ?? throw new InvalidOperationException("manifest.json is empty or invalid");
        return parsed.ToModel();
    }

    private static void WriteManifest(Utf8JsonWriter writer, ReleaseManifest manifest)
    {
        writer.WriteStartObject();
        writer.WriteString("version", manifest.Version);
        writer.WriteString("platform", manifest.Platform);
        writer.WriteString("generatedAtUtc", manifest.GeneratedAtUtc);
        writer.WriteStartArray("files");

        foreach (var file in manifest.Files.OrderBy(f => f.RelativePath, StringComparer.Ordinal))
        {
            writer.WriteStartObject();
            writer.WriteString("relativePath", file.RelativePath);
            writer.WriteNumber("size", file.Size);
            writer.WriteString("sha256", file.Sha256);

            if (file.Chunks is { Count: > 0 })
            {
                writer.WriteStartArray("chunks");
                foreach (var chunk in file.Chunks.OrderBy(c => c.Index))
                {
                    writer.WriteStartObject();
                    writer.WriteNumber("index", chunk.Index);
                    writer.WriteNumber("offset", chunk.Offset);
                    writer.WriteNumber("size", chunk.Size);
                    writer.WriteString("sha256", chunk.Sha256);
                    writer.WriteEndObject();
                }

                writer.WriteEndArray();
            }

            writer.WriteEndObject();
        }

        writer.WriteEndArray();
        writer.WriteEndObject();
    }

    private sealed class ReleaseManifestDto
    {
        public string? Version { get; set; }

        public string? Platform { get; set; }

        public string? GeneratedAtUtc { get; set; }

        public List<ManifestFileEntryDto>? Files { get; set; }

        public ReleaseManifest ToModel()
        {
            if (string.IsNullOrWhiteSpace(Version)
                || string.IsNullOrWhiteSpace(Platform)
                || string.IsNullOrWhiteSpace(GeneratedAtUtc)
                || Files is null)
            {
                throw new InvalidOperationException("manifest.json missing required fields");
            }

            var files = new List<ManifestFileEntry>();
            foreach (var f in Files)
            {
                if (f.RelativePath is null || f.Sha256 is null)
                {
                    throw new InvalidOperationException("manifest file entry missing path or sha256");
                }

                if (!RelativePathSafety.IsSafeManifestRelativePath(f.RelativePath))
                {
                    throw new InvalidOperationException($"Unsafe manifest path: {f.RelativePath}");
                }

                files.Add(new ManifestFileEntry
                {
                    RelativePath = RelativePathSafety.NormalizeRelativePath(f.RelativePath),
                    Size = f.Size,
                    Sha256 = f.Sha256.ToLowerInvariant(),
                    Chunks = f.Chunks?.Select(c => new ManifestChunkEntry
                    {
                        Index = c.Index,
                        Offset = c.Offset,
                        Size = c.Size,
                        Sha256 = c.Sha256?.ToLowerInvariant() ?? throw new InvalidOperationException("chunk sha256 missing"),
                    }).OrderBy(c => c.Index).ToList(),
                });
            }

            return new ReleaseManifest
            {
                Version = Version,
                Platform = Platform,
                GeneratedAtUtc = GeneratedAtUtc,
                Files = files.OrderBy(f => f.RelativePath, StringComparer.Ordinal).ToList(),
            };
        }
    }

    private sealed class ManifestFileEntryDto
    {
        public string? RelativePath { get; set; }

        public long Size { get; set; }

        public string? Sha256 { get; set; }

        public List<ManifestChunkEntryDto>? Chunks { get; set; }
    }

    private sealed class ManifestChunkEntryDto
    {
        public int Index { get; set; }

        public long Offset { get; set; }

        public int Size { get; set; }

        public string? Sha256 { get; set; }
    }
}