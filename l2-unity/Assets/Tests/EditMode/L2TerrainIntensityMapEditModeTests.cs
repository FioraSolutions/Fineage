using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// The tile sun grid is official data (<c>TerrainInfo.TIntMap</c>), so these tests read the
/// shipped <c>&lt;tile&gt;_Intensity.bytes</c> assets and check the contract the shader and
/// the tiler depend on: header shape, 257x257 payload, origin law, and slot blending.
/// </summary>
public class L2TerrainIntensityMapEditModeTests
{
    static readonly string MapRoot = Path.Combine(Application.dataPath, "Resources/Data/Maps");

    static string[] ShippedTiles()
    {
        Assert.IsTrue(Directory.Exists(MapRoot), "no tile root at " + MapRoot);
        var tiles = new List<string>();
        foreach (string dir in Directory.GetDirectories(MapRoot))
        {
            string name = Path.GetFileName(dir);
            if (name.Length == 5 && name[2] == '_'
                && char.IsDigit(name[0]) && char.IsDigit(name[1])
                && char.IsDigit(name[3]) && char.IsDigit(name[4]))
            {
                tiles.Add(name);
            }
        }
        tiles.Sort(StringComparer.Ordinal);
        return tiles.ToArray();
    }

    static byte[] ReadGrid(string tile, out float originX, out float originY, out float[] hours)
    {
        string path = Path.Combine(MapRoot, tile, tile + "_Intensity.bytes");
        Assert.IsTrue(File.Exists(path), tile + ": " + tile + "_Intensity.bytes missing");
        byte[] raw = File.ReadAllBytes(path);
        Assert.IsTrue(raw.Length > 2 && raw[0] == 0x1f && raw[1] == 0x8b, tile + ": not gzip");
        using (var input = new MemoryStream(raw))
        using (var gzip = new GZipStream(input, CompressionMode.Decompress))
        using (var output = new MemoryStream())
        {
            gzip.CopyTo(output);
            raw = output.ToArray();
        }

        Assert.AreEqual((byte)'L', raw[0], tile + ": magic");
        Assert.AreEqual((byte)'2', raw[1], tile + ": magic");
        Assert.AreEqual((byte)'I', raw[2], tile + ": magic");
        Assert.AreEqual((byte)'G', raw[3], tile + ": magic");
        Assert.AreEqual(3, BitConverter.ToInt32(raw, 4), tile + ": header version");
        Assert.AreEqual(L2TerrainIntensityMap.Grid, BitConverter.ToInt32(raw, 8), tile + ": grid");
        int count = BitConverter.ToInt32(raw, 12);
        originX = BitConverter.ToSingle(raw, 16);
        originY = BitConverter.ToSingle(raw, 20);

        int plane = L2TerrainIntensityMap.Grid * L2TerrainIntensityMap.Grid;
        Assert.AreEqual(24 + count * (4 + plane), raw.Length, tile + ": payload length");
        Assert.AreEqual(8, count, tile + ": official TIntMap has 8 slices");

        hours = new float[count];
        for (int s = 0; s < count; s++)
            hours[s] = BitConverter.ToSingle(raw, 24 + s * (4 + plane));
        return raw;
    }

    [Test]
    public void Every_shipped_tile_carries_the_official_grid()
    {
        string[] tiles = ShippedTiles();
        Assert.IsNotEmpty(tiles, "no shipped tiles");
        foreach (string tile in tiles)
        {
            ReadGrid(tile, out _, out _, out float[] hours);
            for (int s = 0; s < hours.Length; s++)
                Assert.AreEqual(1.5f + 3f * s, hours[s], 1e-4f, tile + ": slice hour " + s);
        }
    }

    [Test]
    public void Origin_is_the_tile_corner_not_a_world_constant()
    {
        // TerrainInfo.Location is the tile centre; the grid starts 16384 UU back. The old
        // build hard-coded one origin, which is why every tile outside TI sampled one byte.
        var seen = new HashSet<string>();
        foreach (string tile in ShippedTiles())
        {
            ReadGrid(tile, out float x, out float y, out _);
            string key = x + "," + y;
            Assert.IsFalse(seen.Contains(key), tile + ": origin " + key + " already used by another tile");
            seen.Add(key);

            // Origin is TerrainInfo.Location - 16384, which lands on the 32768 UU tile grid.
            Assert.AreEqual(0f, x % 32768f, 1e-3f, tile + ": origin X is not a tile corner");
            Assert.AreEqual(0f, y % 32768f, 1e-3f, tile + ": origin Y is not a tile corner");

        }
    }

    [Test]
    public void Grid_step_matches_the_terrain_scale()
    {
        // 257 cells at 128 UU span one 32768 UU tile plus the shared edge cell.
        Assert.AreEqual(128f, L2TerrainIntensityMap.CellUu);
        Assert.AreEqual(257, L2TerrainIntensityMap.Grid);
        Assert.AreEqual(32768f, (L2TerrainIntensityMap.Grid - 1) * L2TerrainIntensityMap.CellUu);
    }

    [Test]
    public void Slice_blend_truncates_between_its_two_slots()
    {
        // 7.5 and 10.5 are adjacent slots around 13.5 .. use 9.0, the midpoint of 7.5/10.5.
        const int grid = L2TerrainIntensityMap.Grid;
        var map = BuildMap(new[]
        {
            new[] { (byte)0, (byte)100 },
            new[] { (byte)80, (byte)20 },
        }, new[] { 1.5f, 4.5f }, 0f, 0f);

        var plane = new byte[grid * grid];
        map.Sample(3f, plane);
        Assert.AreEqual((byte)40, plane[0], "trunc(0 + (80 - 0) * 0.5)");
        Assert.AreEqual((byte)60, plane[1], "trunc(100 + (20 - 100) * 0.5)");
    }

    [Test]
    public void Slice_blend_wraps_across_midnight()
    {
        const int grid = L2TerrainIntensityMap.Grid;
        // Package order: 1.5 then 22.5. Midnight lies between the last and first slot.
        var map = BuildMap(new[]
        {
            new[] { (byte)200 },
            new[] { (byte)0 },
        }, new[] { 1.5f, 22.5f }, 0f, 0f);

        var plane = new byte[grid * grid];
        map.Sample(0f, plane);
        Assert.AreEqual((byte)100, plane[0], "0h is the midpoint of 22.5 -> 1.5");

        map.Sample(23.5f, plane);
        Assert.AreEqual((byte)66, plane[0], "23.5h is 1/3 of the way from 22.5 to 1.5");
    }

    [Test]
    public void Missing_asset_returns_null_instead_of_a_stand_in_grid()
    {
        LogAssert.Expect(
            LogType.Error,
            new Regex(@"\[World\] \[TerrainIntensity\] 99_99: Data/Maps/99_99/99_99_Intensity\.bytes missing"));
        Assert.IsNull(L2TerrainIntensityMap.Load("99_99"));
        Assert.IsNull(L2TerrainIntensityMap.Load(""));
    }

    [Test]
    public void Out_of_order_slices_are_rejected_instead_of_blending_the_wrong_pair()
    {
        byte[] raw = BuildBlob(new[] { new[] { (byte)1 }, new[] { (byte)2 } }, new[] { 22.5f, 1.5f }, 0f, 0f);
        L2TerrainIntensityMap map = L2TerrainIntensityMap.Parse("test", raw, out string error);
        Assert.IsNull(map, "a descending hour grid must not parse");
        StringAssert.Contains("out of order", error);
    }

    static L2TerrainIntensityMap BuildMap(byte[][] slices, float[] hours, float originX, float originY)
    {
        byte[] raw = BuildBlob(slices, hours, originX, originY);
        L2TerrainIntensityMap map = L2TerrainIntensityMap.Parse("test", raw, out string error);
        Assert.IsNull(error, "synthetic grid is malformed: " + error);
        Assert.IsNotNull(map, "synthetic grid did not parse");
        return map;
    }

    static byte[] BuildBlob(byte[][] slices, float[] hours, float originX, float originY)
    {
        const int grid = L2TerrainIntensityMap.Grid;
        int plane = grid * grid;
        using (var buffer = new MemoryStream())
        using (var writer = new BinaryWriter(buffer))
        {
            writer.Write((byte)'L');
            writer.Write((byte)'2');
            writer.Write((byte)'I');
            writer.Write((byte)'G');
            writer.Write(3);
            writer.Write(grid);
            writer.Write(slices.Length);
            writer.Write(originX);
            writer.Write(originY);
            for (int s = 0; s < slices.Length; s++)
            {
                writer.Write(hours[s]);
                var planeBytes = new byte[plane];
                Array.Copy(slices[s], planeBytes, Math.Min(slices[s].Length, plane));
                writer.Write(planeBytes);
            }

            writer.Flush();
            return buffer.ToArray();
        }
    }
}
