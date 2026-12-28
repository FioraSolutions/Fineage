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
    public void Tile18_14_offset_fix_reduces_road_overlap_best_shift_is_zero_texels()
    {
        string root = RepoRoot();
        string unity = L2DecoMapReader.UnityProjectRootFromRepo(root);
        string roadPng = Path.Combine(unity, "Assets/Resources/Data/Textures/T_18_14/18_14_r.png");
        string bytesPath = Path.Combine(unity, "Assets/Resources/Data/Maps/18_14/18_14_Deco.bytes");
        byte[] raw = File.ReadAllBytes(bytesPath);
        Assert.True(L2DecoLayerArchive.TryRead(raw, out L2DecoTileFile tile, out string error), error);
        byte[] road = ReadTerrainRoadMask(roadPng, "18_14_r");
        int maskW = (int)Math.Sqrt(road.Length);
        const int splatMask = 1024;

        var instances = new System.Collections.Generic.List<L2DecoInstance>();
        int sectors = (tile.QuadsX + tile.SectorQuads - 1) / tile.SectorQuads;
        for (int sy = 0; sy < sectors; sy++)
        {
            for (int sx = 0; sx < sectors; sx++)
                L2DecoGenerator.AppendSector(tile, 3, sx, sy, instances);
        }

        Assert.True(instances.Count > 0);

        double OverlapAtShift(int texelShiftY)
        {
            int onRoad = 0;
            foreach (L2DecoInstance inst in instances)
            {
                float alpha = SampleLayer3RoadAtShift(tile, road, maskW, splatMask, inst.UnityX, inst.UnityZ, texelShiftY);
                if (alpha > 0.5f)
                    onRoad++;
            }

            return onRoad / (double)instances.Count;
        }

        double atZero = OverlapAtShift(0);
        double best = atZero;
        int bestShift = 0;
        for (int shift = -3; shift <= 3; shift++)
        {
            double overlap = OverlapAtShift(shift);
            if (overlap < best - 1e-12
                || (Math.Abs(overlap - best) <= 1e-12 && Math.Abs(shift) < Math.Abs(bestShift)))
            {
                best = overlap;
                bestShift = shift;
            }
        }

        string sweep = $"instances={instances.Count} shift0={atZero:P4} bestShift={bestShift} best={best:P4}";
        Assert.True(atZero < 0.01, $"shift 0 overlap {atZero:P4}; {sweep}");
        Assert.Equal(0, bestShift);
        Assert.True(best < 0.01, sweep);
    }

    [Fact]
    public void SampleTerrainRoadMaskBilinear_treats_png_top_row_as_unity_texture_top()
    {
        // 2x2 mask: PNG top row is 200,200; bottom row is 0,0 (ImageSharp top-down packing).
        byte[] mask = { 200, 200, 0, 0 };
        float topCentre = L2DecoMapReader.SampleTerrainRoadMaskBilinear(mask, 2, 2, 0.25f, 0.75f);
        float bottomCentre = L2DecoMapReader.SampleTerrainRoadMaskBilinear(mask, 2, 2, 0.25f, 0.25f);
        Assert.True(topCentre > 150f);
        Assert.True(bottomCentre < 50f);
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
        TerrainSplatUvLaw.SplatUv(meshU, meshV, tile.QuadsX, tile.QuadsY, maskW, maskH, out float splatU, out float splatV);
        return L2DecoMapReader.SampleTerrainRoadMaskBilinear(road, maskW, maskH, splatU, splatV) / 255f;
    }

    static float SampleLayer3RoadAtShift(
        L2DecoTileFile tile, byte[] road, int sampleW, int splatMaskW, float unityX, float unityZ, int texelShiftY)
    {
        float ueX = unityZ * L2WorldUnits.UuPerMeter;
        float ueY = unityX * L2WorldUnits.UuPerMeter;
        float qx = (ueX - L2DecoGenerator.TileMinUe(tile.OriginX, tile.QuadsX, tile.ScaleX)) / tile.ScaleX;
        float qy = (ueY - L2DecoGenerator.TileMinUe(tile.OriginY, tile.QuadsY, tile.ScaleY)) / tile.ScaleY;
        float meshU = qx / tile.QuadsX;
        float meshV = qy / tile.QuadsY;
        Pre2817TerrainSplatUv(meshU, meshV, tile.QuadsX, tile.QuadsY, splatMaskW, splatMaskW, out float u, out float v);
        float fx = u * sampleW - 0.5f;
        float fy = v * sampleW - 0.5f + texelShiftY;
        return L2DecoMapReader.SampleGrayscaleMaskAtFxFy(road, sampleW, sampleW, fx, fy) / 255f;
    }

    /// <summary>
    /// Matches committed <c>_r.png</c> vertical convention until #2817 rebaked alphamaps land.
    /// Shift sweep on raw PNGs uses this; gameplay/overlap guards use <see cref="TerrainSplatUvLaw"/>.
    /// </summary>
    static void Pre2817TerrainSplatUv(
        float meshU, float meshV, int sheetW, int sheetH, int maskW, int maskH, out float splatU, out float splatV)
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
        splatU = (texelX + 0.5f) / maskXF;
        splatV = (texelY + 0.5f) / maskYF;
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