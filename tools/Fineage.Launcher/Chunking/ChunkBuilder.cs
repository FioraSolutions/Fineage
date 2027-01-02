using Fineage.Launcher.Crypto;
using Fineage.Launcher.Manifest;

namespace Fineage.Launcher.Chunking;

internal static class ChunkBuilder
{
    public static async Task<List<ManifestChunkEntry>> BuildChunksAsync(
        string filePath,
        long fileSize,
        CancellationToken cancellationToken)
    {
        var chunks = new List<ManifestChunkEntry>();
        await using var stream = File.OpenRead(filePath);
        var buffer = new byte[ChunkPolicy.ChunkSizeBytes];
        var index = 0;
        long offset = 0;

        while (offset < fileSize)
        {
            var toRead = (int)Math.Min(ChunkPolicy.ChunkSizeBytes, fileSize - offset);
            var read = await stream.ReadAsync(buffer.AsMemory(0, toRead), cancellationToken);
            if (read != toRead)
            {
                throw new InvalidOperationException($"Unexpected EOF reading {filePath} at offset {offset}");
            }

            var hash = ContentHashes.Sha256Hex(buffer.AsSpan(0, read));
            chunks.Add(new ManifestChunkEntry
            {
                Index = index,
                Offset = offset,
                Size = read,
                Sha256 = hash,
            });

            offset += read;
            index++;
        }

        return chunks;
    }
}