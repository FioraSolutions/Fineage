using System;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

public sealed class L2TerrainSplatUvLawEditModeTests
{
    const string ProbeShaderPath = "Hidden/L2TerrainSplatUvProbe";
    const string ProbeShaderAsset = "Assets/Editor/Shaders/L2TerrainSplatUvProbe.shader";

    static Vector2 SampleGpu(float meshU, float meshV, int sheet, int mask)
    {
        Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(ProbeShaderAsset) ?? Shader.Find(ProbeShaderPath);
        Assert.IsNotNull(shader, ProbeShaderAsset + " missing");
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
        if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
            Assert.Ignore("Skipped under -nographics (no GPU device).");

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
        float gridX = 0.75f * (sheet - 1);
        float gridY = 0.25f * (sheet - 1);
        float expectX = (Mathf.Min(gridX, mask - 1) + 0.5f) / mask;
        float flippedY = (mask - 1) - Mathf.Min(gridY, mask - 1);
        float expectY = (flippedY + 0.5f) / mask;
        Assert.That(uv.x, Is.EqualTo(expectX).Within(1e-5f));
        Assert.That(uv.y, Is.EqualTo(expectY).Within(1e-5f));
    }

    [Test]
    public void EnlargedMask_512To1024_ShiftsByOneTexelAlongV()
    {
        const int sheet = 256;
        TerrainSplatUvLaw.SplatUv(0.4f, 0.6f, sheet, sheet, 512, 512, out float u512, out float v512);
        TerrainSplatUvLaw.SplatUv(0.4f, 0.6f, sheet, sheet, 1024, 1024, out float u1024, out float v1024);
        Vector2 uv512 = new Vector2(u512, v512);
        Vector2 uv1024 = new Vector2(u1024, v1024);
        float texel512 = uv512.y * 512 - 0.5f;
        float texel1024 = uv1024.y * 1024 - 0.5f;
        Assert.That(texel1024, Is.EqualTo(texel512 * 2 + 1).Within(0.001f));
    }

    [Test]
    public void MeshEdge_DoesNotWrapMaskRows()
    {
        const int sheet = 256;
        const int mask = 1024;
        TerrainSplatUvLaw.SplatUv(0.0f, 0.5f, sheet, sheet, mask, mask, out float bu, out float bv);
        TerrainSplatUvLaw.SplatUv(1.0f, 0.5f, sheet, sheet, mask, mask, out float tu, out float tv);
        float bottomTexel = bv * mask - 0.5f;
        float topTexel = tv * mask - 0.5f;
        Assert.That(bottomTexel, Is.EqualTo(1023f).Within(0.01f));
        Assert.That(topTexel, Is.EqualTo(513f).Within(0.01f));
        Assert.Less(topTexel, bottomTexel, "flipped V: opposite mesh-U edges must not share a mask row");
    }

    [Test]
    public void Tile18_14_road_overlap_shift_sweep_best_at_zero_texels()
    {
        string roadPath = "Assets/Resources/Data/Textures/T_18_14/18_14_r.png";
        string bytesPath = "Assets/Resources/Data/Maps/18_14/18_14_Deco.bytes";
        Assert.IsTrue(System.IO.File.Exists(roadPath), roadPath);
        byte[] roadMask = LoadTerrainRoadMaskTopDown(roadPath, out int maskW, out int maskH);
        byte[] raw = System.IO.File.ReadAllBytes(bytesPath);
        Assert.IsTrue(L2DecoLayerArchive.TryRead(raw, out L2DecoTileFile tile, out string err), err);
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
                float vShifted = v + texelShiftY / (float)maskH;
                float sample = L2DecoMapReader.SampleTerrainRoadMaskBilinear(roadMask, maskW, maskH, u, vShifted);
                byte s = (byte)Mathf.Clamp(Mathf.RoundToInt(sample), 0, 255);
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

    static byte[] LoadTerrainRoadMaskTopDown(string assetPath, out int width, out int height)
    {
        byte[] png = System.IO.File.ReadAllBytes(assetPath);
        var image = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
        Assert.IsTrue(image.LoadImage(png), "LoadImage failed for " + assetPath);
        width = image.width;
        height = image.height;
        Color32[] rgba = image.GetPixels32();
        UnityEngine.Object.DestroyImmediate(image);
        var flat = new byte[rgba.Length * 4];
        for (int i = 0; i < rgba.Length; i++)
        {
            int o = i * 4;
            flat[o] = rgba[i].r;
            flat[o + 1] = rgba[i].g;
            flat[o + 2] = rgba[i].b;
            flat[o + 3] = rgba[i].a;
        }

        // Unity GetPixels32 is bottom-up; FlipPack converts to top-down like ImageSharp decode.
        return L2DecoMapReader.FlipPackGrayscaleMask(width, height, flat, 0, assetPath);
    }

    [Test]
    public void Resize_256To1024_ComposesWithSplatUvWithoutExtraShift()
    {
        const int srcW = 256;
        const int srcH = 256;
        const int dstW = 1024;
        const int dstH = 1024;
        const int sheet = 256;
        var src = new Color32[srcW * srcH];
        for (int sy = 0; sy < srcH; sy++)
        {
            for (int sx = 0; sx < srcW; sx++)
                src[sy * srcW + sx] = new Color32((byte)sx, (byte)sy, 0, 255);
        }

        Color32[] dst = L2TerrainMaskResizer.ResizeBilinearCornerAligned(src, srcW, srcH, dstW, dstH);

        for (int z = 0; z < sheet; z++)
        {
            for (int x = 0; x < sheet; x++)
            {
                float meshU = (float)x / (sheet - 1);
                float meshV = (float)z / (sheet - 1);
                TerrainSplatUvLaw.SplatUv(meshU, meshV, sheet, sheet, dstW, dstH, out float uvX, out float uvY);
                int dstX = Mathf.Clamp(Mathf.FloorToInt(uvX * dstW - 0.5f), 0, dstW - 1);
                int dstY = Mathf.Clamp(Mathf.FloorToInt(uvY * dstH - 0.5f), 0, dstH - 1);
                Color32 enlarged = dst[dstY * dstW + dstX];

                TerrainSplatUvLaw.SplatUv(meshU, meshV, sheet, sheet, srcW, srcH, out float srcUvX, out float srcUvY);
                int srcX = Mathf.Clamp(Mathf.FloorToInt(srcUvX * srcW - 0.5f), 0, srcW - 1);
                int srcY = Mathf.Clamp(Mathf.FloorToInt(srcUvY * srcH - 0.5f), 0, srcH - 1);
                Color32 direct = src[srcY * srcW + srcX];

                Assert.AreEqual(direct.r, enlarged.r, $"r at sheet vertex ({x},{z})");
                Assert.AreEqual(direct.g, enlarged.g, $"g at sheet vertex ({x},{z})");
            }
        }
    }
}