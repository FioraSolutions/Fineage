using System;
using System.IO;

/// <summary>
/// Lossless 16-bit height samples from a UE2 terrain Height.bmp. File row 0 is the BMP
/// bottom row; UE V=0 is the +Y edge, so texel (iu, iv) lives at file row (height-1-iv).
/// </summary>
public sealed class TerrainHeightmapSamples
{
    public readonly int Width;
    public readonly int Height;
    readonly ushort[] _samples;

    TerrainHeightmapSamples(int width, int height, ushort[] samples)
    {
        Width = width;
        Height = height;
        _samples = samples;
    }

    public ushort Texel(int iu, int iv)
    {
        if (iu < 0 || iv < 0 || iu >= Width || iv >= Height)
            throw new ArgumentOutOfRangeException(nameof(iu),
                "[TerrainHeight] texel (" + iu + "," + iv + ") is outside " + Width + "x" + Height);
        int fileRow = Height - 1 - iv;
        return _samples[fileRow * Width + iu];
    }

    /// <summary>Flat ushort buffer in BMP file row order (for <see cref="L2Ue2Terrain.TryHeightAt"/>).</summary>
    public ushort[] CopyFileOrderSamples() => (ushort[])_samples.Clone();

    public static TerrainHeightmapSamples ReadBmp(string assetRelativePath, string tileId)
    {
        string who = string.IsNullOrEmpty(tileId) ? "(unknown tile)" : tileId;
        if (string.IsNullOrEmpty(assetRelativePath))
        {
            throw new InvalidDataException(
                "[TerrainHeight] " + who + ": missing heightmap path.");
        }

        string fullPath = TerrainGridSpec.ResolveExistingPathForRead(assetRelativePath);
        if (fullPath == null || !File.Exists(fullPath))
        {
            throw new FileNotFoundException(
                "[TerrainHeight] " + who + ": heightmap " + assetRelativePath + " is missing.", assetRelativePath);
        }

        byte[] raw = File.ReadAllBytes(fullPath);
        if (raw.Length < 54 || raw[0] != (byte)'B' || raw[1] != (byte)'M')
        {
            throw new InvalidDataException(
                "[TerrainHeight] " + who + ": " + assetRelativePath + " is not a BMP.");
        }

        int width = BitConverter.ToInt32(raw, 18);
        int height = BitConverter.ToInt32(raw, 22);
        int bpp = BitConverter.ToInt16(raw, 28);
        if (height < 0)
            height = -height;
        if (width < 2 || height < 2 || bpp != 16)
        {
            throw new InvalidDataException(
                "[TerrainHeight] " + who + ": " + assetRelativePath + " states "
                + width + "x" + height + " @" + bpp + "bpp; UE2 terrain Height.bmp is 16-bit.");
        }

        int offset = BitConverter.ToInt32(raw, 10);
        int expected = width * height * 2;
        if (raw.Length - offset < expected)
        {
            throw new InvalidDataException(
                "[TerrainHeight] " + who + ": " + assetRelativePath + " payload is "
                + (raw.Length - offset) + " bytes, expected " + expected + ".");
        }

        var samples = new ushort[width * height];
        for (int i = 0; i < samples.Length; i++)
            samples[i] = BitConverter.ToUInt16(raw, offset + i * 2);
        return new TerrainHeightmapSamples(width, height, samples);
    }
}