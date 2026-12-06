using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using UnityEngine;

/// <summary>
/// One map tile's official <c>TerrainInfo.TIntMap</c>: the baked sun grid the client
/// interpolates per vertex. Written by <c>tools/interlude-extract/extract_terrain_intensity.py</c>
/// from the original package, so this reads bytes and never derives light.
///
/// Slice layout is the package order (Time 1.5 .. 22.5). A slice is <c>Grid*Grid</c>
/// bytes, row-major with X fastest: <c>index = y * Grid + x</c>. Origin is
/// <c>TerrainInfo.Location - 16384</c> UU, one cell per <see cref="TerrainScaleUu"/>.
/// </summary>
public sealed class L2TerrainIntensityMap
{
    public const int Grid = 257;
    public const int Plane = Grid * Grid;
    /// <summary>TerrainInfo.TerrainScale.x on every shipped tile: UU per grid cell.</summary>
    public const float CellUu = 128f;

    static readonly byte[] Magic = { (byte)'L', (byte)'2', (byte)'I', (byte)'G' };
    const int Version = 3;
    const int HeaderSize = 24;

    readonly byte[][] _slices;

    public string Tile { get; }
    public bool IsEmpty => _slices.Length == 0;
    public int SliceCount => _slices.Length;
    /// <summary>UE X of grid cell (0,0), in UU.</summary>
    public float OriginXUu { get; }
    /// <summary>UE Y of grid cell (0,0), in UU.</summary>
    public float OriginYUu { get; }
    public float[] SliceHours { get; }

    L2TerrainIntensityMap(string tile, float originX, float originY, byte[][] slices, float[] hours)
    {
        Tile = tile;
        OriginXUu = originX;
        OriginYUu = originY;
        _slices = slices;
        SliceHours = hours;
    }

    public static string ResourcePath(string tile)
    {
        return "Data/Maps/" + tile + "/" + tile + "_Intensity";
    }

    /// <summary>
    /// Reads <c>Data/Maps/&lt;tile&gt;/&lt;tile&gt;_Intensity.bytes</c>. Returns null and logs
    /// the concrete reason when the tile has no grid; a caller must not light the tile anyway.
    /// </summary>
    public static L2TerrainIntensityMap Load(string tile)
    {
        if (string.IsNullOrEmpty(tile))
            return null;
        string path = ResourcePath(tile);
        TextAsset asset = Resources.Load<TextAsset>(path);
        if (asset == null)
        {
            FineageLog.Error(
                FineageLogCategory.World,
                "[TerrainIntensity] " + tile + ": " + path + ".bytes missing; the tile has no baked sun grid");
            return null;
        }

        return Parse(tile, asset.bytes, out string error) ?? Fail(tile, path, error);
    }

    static L2TerrainIntensityMap Fail(string tile, string path, string error)
    {
        FineageLog.Error(
            FineageLogCategory.World,
            "[TerrainIntensity] " + tile + ": " + path + ".bytes " + error);
        return null;
    }

    /// <summary>
    /// Decodes an <c>L2IG</c> v3 blob. A structural fault returns null with the reason in
    /// <paramref name="error"/> instead of clamping to a stand-in grid.
    /// </summary>
    public static L2TerrainIntensityMap Parse(string tile, byte[] bytes, out string error)
    {
        error = null;
        if (bytes == null || bytes.Length == 0)
        {
            error = "is empty";
            return null;
        }

        byte[] raw;
        try
        {
            raw = IsGzip(bytes) ? Gunzip(bytes) : bytes;
        }
        catch (Exception ex)
        {
            error = "is not readable: " + ex.Message;
            return null;
        }

        if (raw.Length < HeaderSize
            || raw[0] != Magic[0] || raw[1] != Magic[1] || raw[2] != Magic[2] || raw[3] != Magic[3])
        {
            error = "is not an L2IG grid";
            return null;
        }

        int version = BitConverter.ToInt32(raw, 4);
        int grid = BitConverter.ToInt32(raw, 8);
        int count = BitConverter.ToInt32(raw, 12);
        if (version != Version || grid != Grid || count <= 0)
        {
            error = "is grid v" + version + " " + grid + "x" + grid + " slices=" + count
                + ", expected v" + Version + " " + Grid + "x" + Grid;
            return null;
        }

        int cursor = HeaderSize;
        var slices = new byte[count][];
        var hours = new float[count];
        for (int s = 0; s < count; s++)
        {
            if (cursor + 4 + Plane > raw.Length)
            {
                error = "has slice " + s + " truncated at " + cursor + " of " + raw.Length + " bytes";
                return null;
            }

            hours[s] = BitConverter.ToSingle(raw, cursor);
            cursor += 4;
            var plane = new byte[Plane];
            Buffer.BlockCopy(raw, cursor, plane, 0, Plane);
            cursor += Plane;
            slices[s] = plane;
        }

        if (cursor != raw.Length)
        {
            error = "has " + (raw.Length - cursor) + " trailing bytes after " + count + " slices";
            return null;
        }

        // PickSlots walks the slices in package order; a non-ascending grid would silently
        // blend the wrong pair across midnight.
        for (int s = 1; s < count; s++)
        {
            if (hours[s] <= hours[s - 1])
            {
                error = "has slice hours out of order at " + s + " (" + hours[s - 1] + " then " + hours[s] + ")";
                return null;
            }
        }

        float originX = BitConverter.ToSingle(raw, 16);
        float originY = BitConverter.ToSingle(raw, 20);
        return new L2TerrainIntensityMap(tile, originX, originY, slices, hours);
    }

    /// <summary>
    /// <c>SetInterpolatedIntensityMap</c>: pick the slot pair the same way
    /// <c>UTerrainSector::UpdateShadow</c> does and blend with trunc.
    /// </summary>
    public void Sample(float hours, byte[] destination)
    {
        if (destination == null || destination.Length != Plane)
            throw new ArgumentException("destination must be " + Plane + " bytes", nameof(destination));
        if (IsEmpty)
            return;

        PickSlots(hours, out int a, out int b, out float u);
        byte[] sa = _slices[a];
        byte[] sb = _slices[b];
        if (a == b || u <= 0f)
        {
            Buffer.BlockCopy(sa, 0, destination, 0, Plane);
            return;
        }

        for (int i = 0; i < Plane; i++)
        {
            float mixed = sa[i] + (sb[i] - sa[i]) * u;
            int truncated = (int)mixed;
            if (truncated > 255)
                truncated = 255;
            if (truncated < 0)
                truncated = 0;
            destination[i] = (byte)truncated;
        }
    }

    /// <summary>
    /// The slot pair and blend for <paramref name="hours"/>, so the atlas can key its cache on
    /// the same numbers <see cref="Sample"/> uses.
    /// </summary>
    public void Slots(float hours, out int a, out int b, out float u)
    {
        if (IsEmpty)
        {
            a = -1;
            b = -1;
            u = 0f;
            return;
        }

        PickSlots(hours, out a, out b, out u);
    }

    void PickSlots(float hours, out int a, out int b, out float u)
    {
        int count = _slices.Length;
        float t = hours % 24f;
        if (t < 0f)
            t += 24f;
        if (count == 1)
        {
            a = b = 0;
            u = 0f;
            return;
        }

        float first = SliceHours[0];
        float last = SliceHours[count - 1];
        if (t < first || t > last)
        {
            // Wrap across midnight: 22.5 -> 1.5.
            a = count - 1;
            b = 0;
            float timeA = last;
            float width = (first + 24f) - timeA;
            u = width > 1e-6f ? ((t < first ? t + 24f : t) - timeA) / width : 0f;
            return;
        }

        int index = 1;
        while (index < count && SliceHours[index] < t)
            index++;
        a = index - 1;
        b = index;
        float span = SliceHours[b] - SliceHours[a];
        u = span > 1e-6f ? (t - SliceHours[a]) / span : 0f;
    }

    static bool IsGzip(byte[] bytes)
    {
        return bytes.Length >= 2 && bytes[0] == 0x1f && bytes[1] == 0x8b;
    }

    static byte[] Gunzip(byte[] bytes)
    {
        using (var input = new MemoryStream(bytes))
        using (var gzip = new GZipStream(input, CompressionMode.Decompress))
        using (var output = new MemoryStream())
        {
            gzip.CopyTo(output);
            return output.ToArray();
        }
    }
}
