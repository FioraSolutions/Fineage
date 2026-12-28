using System;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;

public sealed class L2TerrainSplatUvLawEditModeTests
{
    const string ProbeShaderPath = "Hidden/L2TerrainSplatUvProbe";

    static Vector2 SampleGpu(float meshU, float meshV, int sheet, int mask)
    {
        Shader shader = Shader.Find(ProbeShaderPath);
        Assert.IsNotNull(shader, ProbeShaderPath + " missing");
        var mat = new Material(shader);
        mat.SetVector("_ProbeMeshUv", new Vector2(meshU, meshV));
        mat.SetVector("_ProbeSplatGrid", new Vector4(sheet, sheet, mask, mask));
        var rt = new RenderTexture(1, 1, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
        var prev = RenderTexture.active;
        try
        {
            Graphics.Blit(null, rt, mat);
            RenderTexture.active = rt;
            var tex = new Texture2D(1, 1, TextureFormat.RGBAFloat, false, true);
            tex.ReadPixels(new Rect(0, 0, 1, 1), 0, 0);
            tex.Apply(false, false);
            Color c = tex.GetPixel(0, 0);
            UnityEngine.Object.DestroyImmediate(tex);
            return new Vector2(c.r, c.g);
        }
        finally
        {
            RenderTexture.active = prev;
            UnityEngine.Object.DestroyImmediate(mat);
            rt.Release();
            UnityEngine.Object.DestroyImmediate(rt);
        }
    }

    static void AssertGpuMatchesCpu(float meshU, float meshV, int sheet, int mask)
    {
        TerrainSplatUvLaw.SplatUv(meshU, meshV, sheet, sheet, mask, mask, out float cpuU, out float cpuV);
        Vector2 cpu = new Vector2(cpuU, cpuV);
        Vector2 gpu = SampleGpu(meshU, meshV, sheet, mask);
        Assert.That(gpu.x, Is.EqualTo(cpu.x).Within(1e-4f), "maskU");
        Assert.That(gpu.y, Is.EqualTo(cpu.y).Within(1e-4f), "maskV");
    }

    [TestCase(256)]
    [TestCase(512)]
    [TestCase(1024)]
    public void GpuShader_MatchesTerrainSplatUvLaw(int maskSize)
    {
        const int sheet = 256;
        AssertGpuMatchesCpu(0.0f, 0.0f, sheet, maskSize);
        AssertGpuMatchesCpu(0.25f, 0.75f, sheet, maskSize);
        AssertGpuMatchesCpu(1.0f, 1.0f, sheet, maskSize);
        AssertGpuMatchesCpu(0.5f, 0.5f, sheet, maskSize);
    }

    [Test]
    public void SameSizeMask_Zw256_IsIdentityOnInteriorTexels()
    {
        const int sheet = 256;
        const int mask = 256;
        TerrainSplatUvLaw.SplatUv(0.25f, 0.75f, sheet, sheet, mask, mask, out float uvX, out float uvY);
        Vector2 uv = new Vector2(uvX, uvY);
        float gridX = 0.25f * (sheet - 1);
        float gridY = 0.75f * (sheet - 1);
        float expectX = (Mathf.Min(gridX, mask - 1) + 0.5f) / mask;
        float flippedY = (mask - 1) - Mathf.Min(gridY, mask - 1);
        float expectY = (flippedY + 0.5f) / mask;
        Assert.That(uv.x, Is.EqualTo(expectX).Within(1e-5f));
        Assert.That(uv.y, Is.EqualTo(expectY).Within(1e-5f));
    }

    [Test]
    public void EnlargedMask_512To1024_ShiftsByTwoTexelsAlongV()
    {
        const int sheet = 256;
        TerrainSplatUvLaw.SplatUv(0.4f, 0.6f, sheet, sheet, 512, 512, out float u512, out float v512);
        TerrainSplatUvLaw.SplatUv(0.4f, 0.6f, sheet, sheet, 1024, 1024, out float u1024, out float v1024);
        Vector2 uv512 = new Vector2(u512, v512);
        Vector2 uv1024 = new Vector2(u1024, v1024);
        float texel512 = uv512.y * 512 - 0.5f;
        float texel1024 = uv1024.y * 1024 - 0.5f;
        Assert.That(texel1024, Is.EqualTo(texel512 * 2 + 2).Within(0.55f));
    }

    [Test]
    public void MeshEdge_DoesNotWrapMaskRows()
    {
        const int sheet = 256;
        const int mask = 1024;
        TerrainSplatUvLaw.SplatUv(0.5f, 0.0f, sheet, sheet, mask, mask, out float bu, out float bv);
        TerrainSplatUvLaw.SplatUv(0.5f, 1.0f, sheet, sheet, mask, mask, out float tu, out float tv);
        Vector2 bottom = new Vector2(bu, bv);
        Vector2 top = new Vector2(tu, tv);
        float bottomTexel = bottom.y * mask - 0.5f;
        float topTexel = top.y * mask - 0.5f;
        Assert.Greater(topTexel, bottomTexel);
        Assert.GreaterOrEqual(bottomTexel, 0f);
        Assert.LessOrEqual(topTexel, mask - 1);
    }

    [Test]
    public void Tile18_14_road_overlap_shift_sweep_best_at_zero_texels()
    {
        string roadPath = "Assets/Resources/Data/Textures/T_18_14/18_14_r.png";
        string bytesPath = "Assets/Resources/Data/Maps/18_14/18_14_Deco.bytes";
        var roadTex = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(roadPath);
        Assert.IsNotNull(roadTex);
        byte[] raw = System.IO.File.ReadAllBytes(bytesPath);
        Assert.IsTrue(L2DecoLayerArchive.TryRead(raw, out L2DecoTileFile tile, out string err), err);

        int maskW = roadTex.width;
        int maskH = roadTex.height;
        const int sheet = 256;
        const int maskZw = 1024;

        var instances = new System.Collections.Generic.List<L2DecoInstance>();
        int sectors = (tile.QuadsX + tile.SectorQuads - 1) / tile.SectorQuads;
        for (int sy = 0; sy < sectors; sy++)
        {
            for (int sx = 0; sx < sectors; sx++)
                L2DecoGenerator.AppendSector(tile, 3, sx, sy, instances);
        }

        int BestShift(int texelShiftY, out double overlap)
        {
            int onRoad = 0;
            foreach (L2DecoInstance inst in instances)
            {
                float ueX = inst.UnityZ * L2WorldUnits.UuPerMeter;
                float ueY = inst.UnityX * L2WorldUnits.UuPerMeter;
                float qx = (ueX - L2DecoGenerator.TileMinUe(tile.OriginX, tile.QuadsX, tile.ScaleX)) / tile.ScaleX;
                float qy = (ueY - L2DecoGenerator.TileMinUe(tile.OriginY, tile.QuadsY, tile.ScaleY)) / tile.ScaleY;
                float meshU = qx / tile.QuadsX;
                float meshV = qy / tile.QuadsY;
                TerrainSplatUvLaw.SplatUv(meshU, meshV, sheet, sheet, maskZw, maskZw, out float u, out float v);
                float fy = v * maskH - 0.5f + texelShiftY;
                float fx = u * maskW - 0.5f;
                byte s = SampleRoadBilinear(roadTex, fx, fy);
                if (s > 127)
                    onRoad++;
            }

            overlap = instances.Count == 0 ? 0 : onRoad / (double)instances.Count;
            return texelShiftY;
        }

        double atZero = 0;
        BestShift(0, out atZero);
        Assert.Less(atZero, 0.01, "shift 0 overlap");

        double best = atZero;
        int bestShift = 0;
        for (int shift = -6; shift <= 6; shift++)
        {
            double overlap;
            BestShift(shift, out overlap);
            if (overlap < best)
            {
                best = overlap;
                bestShift = shift;
            }
        }

        Assert.AreEqual(0, bestShift, $"best shift {bestShift} overlap {best:P4} vs zero {atZero:P4}");
    }

    static byte SampleRoadBilinear(Texture2D road, float fx, float fy)
    {
        int w = road.width;
        int h = road.height;
        int x0 = Mathf.Clamp(Mathf.FloorToInt(fx), 0, w - 1);
        int y0 = Mathf.Clamp(Mathf.FloorToInt(fy), 0, h - 1);
        int x1 = Mathf.Clamp(x0 + 1, 0, w - 1);
        int y1 = Mathf.Clamp(y0 + 1, 0, h - 1);
        float tx = fx - x0;
        float ty = fy - y0;
        float s00 = road.GetPixel(x0, y0).r;
        float s10 = road.GetPixel(x1, y0).r;
        float s01 = road.GetPixel(x0, y1).r;
        float s11 = road.GetPixel(x1, y1).r;
        float s = (1 - tx) * (1 - ty) * s00 + tx * (1 - ty) * s10 + (1 - tx) * ty * s01 + tx * ty * s11;
        return (byte)Mathf.RoundToInt(s * 255f);
    }

    [Test]
    public void Resize_256To1024_ComposesWithSplatUvWithoutExtraShift()
    {
        var src = new Color32[256 * 256];
        for (int sy = 0; sy < 256; sy++)
            for (int sx = 0; sx < 256; sx++)
                src[sy * 256 + sx] = new Color32((byte)sx, 0, 0, 255);
        Color32[] dst = L2TerrainMaskResizer.ResizeBilinearCornerAligned(src, 256, 256, 1024, 1024);
        float meshU = 0.25f;
        float meshV = 0.5f;
        TerrainSplatUvLaw.SplatUv(meshU, meshV, 256, 256, 1024, 1024, out float uvX, out float uvY);
        Vector2 uv = new Vector2(uvX, uvY);
        int dstX = Mathf.Clamp(Mathf.FloorToInt(uv.x * 1024 - 0.5f), 0, 1023);
        int dstY = Mathf.Clamp(Mathf.FloorToInt(uv.y * 1024 - 0.5f), 0, 1023);
        int srcX = Mathf.Clamp(Mathf.FloorToInt(meshU * 255f * 256f / 256f), 0, 255);
        Assert.AreEqual(src[srcX].r, dst[dstY * 1024 + dstX].r, "resized slice samples same column at mesh edge law");
    }
}