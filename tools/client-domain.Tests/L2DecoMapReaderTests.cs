using System;
using System.IO;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using Xunit;

namespace Fineage.Client.Domain.Tests;

public class L2DecoMapReaderTests
{
    public L2DecoMapReaderTests()
    {
        L2DecoTestPngCodec.EnsureRegistered();
    }

    [Fact]
    public void GrayscaleMaskSample_uses_red_not_alpha_and_allows_dxt_drift()
    {
        Assert.Equal(12, L2DecoMapReader.GrayscaleMaskSample(12, 12, 12, 255, "test"));
        Assert.Equal(247, L2DecoMapReader.GrayscaleMaskSample(246, 250, 246, 255, "dxt"));
        Assert.Throws<InvalidDataException>(() =>
            L2DecoMapReader.GrayscaleMaskSample(10, 30, 12, 255, "bad"));
    }

    [Fact]
    public void PackTopDown_grayscale_reads_imageSharp_top_row_first()
    {
        var rgba = new byte[]
        {
            10, 10, 10, 255, 200, 200, 200, 255,
            0, 0, 0, 255, 50, 50, 50, 255,
        };
        byte[] mask = L2DecoMapReader.PackTopDownGrayscaleMask(2, 2, rgba, 0, "pack");
        Assert.Equal(new byte[] { 10, 200, 0, 50 }, mask);
    }

    [Fact]
    public void Tile18_14_density_texels_on_orc_road_are_below_point_one_percent()
    {
        string root = RepoRoot();
        string unity = L2DecoMapReader.UnityProjectRootFromRepo(root);
        string roadPng = Path.Combine(unity, "Assets/Resources/Data/Textures/T_18_14/18_14_r.png");
        string bytesPath = Path.Combine(unity, "Assets/Resources/Data/Maps/18_14/18_14_Deco.bytes");
        byte[] raw = File.ReadAllBytes(bytesPath);
        Assert.True(L2DecoLayerArchive.TryRead(raw, out L2DecoTileFile tile, out string error), error);
        byte[] decoMask = tile.Layers[3].DensityAlpha;
        byte[] roadFull = ReadTerrainRoadMask(roadPng, "18_14_r");
        int roadW = (int)Math.Sqrt(roadFull.Length);
        byte[] road = ResampleMask(roadFull, roadW, roadW,
            tile.Layers[3].DensityWidth, tile.Layers[3].DensityHeight);

        int decoNz = 0;
        int onRoad = 0;
        for (int i = 0; i < decoMask.Length; i++)
        {
            if (decoMask[i] == 0)
                continue;
            decoNz++;
            if (road[i] > 127)
                onRoad++;
        }

        Assert.True(decoNz > 0);
        double pct = onRoad * 100.0 / decoNz;
        Assert.True(pct < 0.1, $"18_14 layer 3 density texels on road {pct:F4}% ({onRoad}/{decoNz})");
    }

  [Fact]
    public void Tile18_14_rebaked_archive_matches_r_channel_mask()
    {
        string root = RepoRoot();
        string unity = L2DecoMapReader.UnityProjectRootFromRepo(root);
        string decoPng = Path.Combine(unity, "Assets/Resources/Data/Textures/L2DecoLayer/18_14_DECO01.png");
        string bytesPath = Path.Combine(unity, "Assets/Resources/Data/Maps/18_14/18_14_Deco.bytes");
        Assert.True(File.Exists(decoPng), decoPng);
        Assert.True(File.Exists(bytesPath), bytesPath);

        byte[] fromPng = ReadGrayscaleMask(decoPng, "18_14 DECO01");
        byte[] raw = File.ReadAllBytes(bytesPath);
        Assert.True(L2DecoLayerArchive.TryRead(raw, out L2DecoTileFile tile, out string error), error);
        Assert.Equal(fromPng, tile.Layers[0].DensityAlpha);
        float frac = L2DecoMapReader.NonzeroFraction(fromPng);
        Assert.InRange(frac, 0.01, 0.05);
    }

    [Fact]
    public void Tile18_14_full_tile_instances_rarely_land_on_orc_road_alphamap()
    {
        string root = RepoRoot();
        string unity = L2DecoMapReader.UnityProjectRootFromRepo(root);
        string roadPng = Path.Combine(unity, "Assets/Resources/Data/Textures/T_18_14/18_14_r.png");
        string bytesPath = Path.Combine(unity, "Assets/Resources/Data/Maps/18_14/18_14_Deco.bytes");
        Assert.True(File.Exists(roadPng), roadPng);
        Assert.True(File.Exists(bytesPath), bytesPath);

        byte[] raw = File.ReadAllBytes(bytesPath);
        Assert.True(L2DecoLayerArchive.TryRead(raw, out L2DecoTileFile tile, out string error), error);

        byte[] road = ReadTerrainRoadMask(roadPng, "18_14_r");
        int roadW = (int)Math.Sqrt(road.Length);

        var instances = new System.Collections.Generic.List<L2DecoInstance>();
        int sectors = (tile.QuadsX + tile.SectorQuads - 1) / tile.SectorQuads;
        for (int sy = 0; sy < sectors; sy++)
        {
            for (int sx = 0; sx < sectors; sx++)
            {
                for (int layer = 0; layer < tile.Layers.Length; layer++)
                    L2DecoGenerator.AppendSector(tile, layer, sx, sy, instances);
            }
        }

        Assert.True(instances.Count > 100, "expected many deco instances on 18_14");
        int onRoad = 0;
        foreach (L2DecoInstance inst in instances)
        {
            float roadAlpha = SampleRoadAtInstance(tile, road, roadW, roadW, inst.UnityX, inst.UnityZ);
            if (roadAlpha > 0.5f)
                onRoad++;
        }

        double pct = onRoad * 100.0 / instances.Count;
        Assert.True(pct < 1.0, $"road overlap {pct:F4}% ({onRoad}/{instances.Count})");
    }

    static float SampleRoadAtInstance(L2DecoTileFile tile, byte[] road, int maskW, int maskH, float unityX, float unityZ)
    {
        float ueX = unityZ * L2WorldUnits.UuPerMeter;
        float ueY = unityX * L2WorldUnits.UuPerMeter;
        float qx = (ueX - L2DecoGenerator.TileMinUe(tile.OriginX, tile.QuadsX, tile.ScaleX)) / tile.ScaleX;
        float qy = (ueY - L2DecoGenerator.TileMinUe(tile.OriginY, tile.QuadsY, tile.ScaleY)) / tile.ScaleY;
        float meshU = qx / tile.QuadsX;
        float meshV = qy / tile.QuadsY;
        (float splatU, float splatV) = L2TerrainSplatUv(meshU, meshV, tile.QuadsX, tile.QuadsY, maskW, maskH);
        return SampleBilinear(road, maskW, maskH, splatU, splatV) / 255f;
    }

    [Fact]
    public void Tile18_14_offset_fix_reduces_road_overlap_vs_extra_scale_shift()
    {
        string root = RepoRoot();
        string unity = L2DecoMapReader.UnityProjectRootFromRepo(root);
        string roadPng = Path.Combine(unity, "Assets/Resources/Data/Textures/T_18_14/18_14_r.png");
        string bytesPath = Path.Combine(unity, "Assets/Resources/Data/Maps/18_14/18_14_Deco.bytes");
        byte[] raw = File.ReadAllBytes(bytesPath);
        Assert.True(L2DecoLayerArchive.TryRead(raw, out L2DecoTileFile tile, out string error), error);
        byte[] road = ReadTerrainRoadMask(roadPng, "18_14_r");
        int roadW = (int)Math.Sqrt(road.Length);

        double withFix = RoadOverlapFraction(tile, road, roadW, extraScaleShift: false);
        double withBug = RoadOverlapFraction(tile, road, roadW, extraScaleShift: true);
        Assert.True(withFix < withBug, $"fixed {withFix:P4} should beat buggy {withBug:P4}");
        Assert.True(withFix < 0.01, $"fixed overlap {withFix:P4}");
    }

    static double RoadOverlapFraction(L2DecoTileFile tile, byte[] road, int roadW, bool extraScaleShift)
    {
        var instances = new System.Collections.Generic.List<L2DecoInstance>();
        int sectors = (tile.QuadsX + tile.SectorQuads - 1) / tile.SectorQuads;
        for (int sy = 0; sy < sectors; sy++)
        {
            for (int sx = 0; sx < sectors; sx++)
                L2DecoGenerator.AppendSector(tile, 3, sx, sy, instances);
        }

        int onRoad = 0;
        foreach (L2DecoInstance inst in instances)
        {
            float ux = inst.UnityX;
            float uz = inst.UnityZ;
            if (extraScaleShift)
            {
                ux -= tile.ScaleY / L2WorldUnits.UuPerMeter;
                uz -= tile.ScaleX / L2WorldUnits.UuPerMeter;
            }

            float roadAlpha = SampleRoadAtInstance(tile, road, roadW, roadW, ux, uz);
            if (roadAlpha > 0.5f)
                onRoad++;
        }

        return instances.Count == 0 ? 0 : onRoad / (double)instances.Count;
    }


    static (float x, float y) L2TerrainSplatUv(float meshU, float meshV, int sheetW, int sheetH, int maskW, int maskH)
    {
        float u = meshU - 0.5f;
        float v = meshV - 0.5f;
        float tu = v;
        float tv = -u;
        u = tu + 0.5f;
        v = tv + 0.5f;

        float sheetX = Math.Max(sheetW, 2);
        float sheetY = Math.Max(sheetH, 2);
        float maskXF = Math.Max(maskW, 1);
        float maskYF = Math.Max(maskH, 1);
        float gridX = u * (sheetX - 1f);
        float gridY = v * (sheetY - 1f);
        float texelX = Math.Min(gridX * maskXF / sheetX, maskXF - 1f);
        float texelY = Math.Min(gridY * maskYF / sheetY, maskYF - 1f);
        return ((texelX + 0.5f) / maskXF, (texelY + 0.5f) / maskYF);
    }

    static float SampleBilinear(byte[] mask, int w, int h, float u, float v)
    {
        float fx = u * w - 0.5f;
        float fy = v * h - 0.5f;
        int x0 = (int)Math.Floor(fx);
        int y0 = (int)Math.Floor(fy);
        int x1 = x0 + 1;
        int y1 = y0 + 1;
        float tx = fx - x0;
        float ty = fy - y0;
        float s00 = At(mask, w, h, x0, y0);
        float s10 = At(mask, w, h, x1, y0);
        float s01 = At(mask, w, h, x0, y1);
        float s11 = At(mask, w, h, x1, y1);
        float a = s00 + (s10 - s00) * tx;
        float b = s01 + (s11 - s01) * tx;
        return a + (b - a) * ty;
    }

    static float At(byte[] mask, int w, int h, int x, int y)
    {
        if (x < 0) x = 0;
        if (y < 0) y = 0;
        if (x >= w) x = w - 1;
        if (y >= h) y = h - 1;
        return mask[y * w + x];
    }

    static byte[] ResampleMask(byte[] source, int srcW, int srcH, int dstW, int dstH)
    {
        var dst = new byte[dstW * dstH];
        for (int y = 0; y < dstH; y++)
        {
            int sy = (int)(((y + 0.5f) * srcH) / dstH);
            if (sy >= srcH)
                sy = srcH - 1;
            for (int x = 0; x < dstW; x++)
            {
                int sx = (int)(((x + 0.5f) * srcW) / dstW);
                if (sx >= srcW)
                    sx = srcW - 1;
                dst[y * dstW + x] = source[sy * srcW + sx];
            }
        }

        return dst;
    }

    static byte[] ReadGrayscaleMask(string pngPath, string context)
    {
        using Image<Rgba32> image = Image.Load<Rgba32>(pngPath);
        var rgba = new byte[image.Width * image.Height * 4];
        image.CopyPixelDataTo(rgba);
        return L2DecoMapReader.PackTopDownGrayscaleMask(image.Width, image.Height, rgba, 0, context);
    }

    static byte[] ReadTerrainRoadMask(string pngPath, string context)
    {
        using Image<Rgba32> image = Image.Load<Rgba32>(pngPath);
        int w = image.Width;
        int h = image.Height;
        var rgba = new byte[w * h * 4];
        image.CopyPixelDataTo(rgba);
        return L2DecoMapReader.PackTopDownGrayscaleMask(w, h, rgba, 0, context);
    }

    static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "AGENTS.md")))
                return dir.FullName;
            dir = dir.Parent;
        }

        throw new InvalidOperationException("repo root not found");
    }

}