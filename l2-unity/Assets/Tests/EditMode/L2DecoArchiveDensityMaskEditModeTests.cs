using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Shipped <c>_Deco.bytes</c> density layers must match grayscale RGB from <c>L2DecoLayer/*.png</c>, not solid alpha.
/// </summary>
public sealed class L2DecoArchiveDensityMaskEditModeTests
{
    [Test]
    public void Shipped_archives_do_not_store_solid_density_when_png_mask_is_sparse()
    {
        string maps = Path.Combine(Application.dataPath, "Resources/Data/Maps");
        var failures = new List<string>();
        foreach (string bytesPath in Directory.GetFiles(maps, "*_Deco.bytes", SearchOption.AllDirectories))
        {
            byte[] raw = File.ReadAllBytes(bytesPath);
            if (!L2DecoLayerArchive.TryRead(raw, out L2DecoTileFile tile, out string error))
            {
                failures.Add(error);
                continue;
            }

            if (tile.Layers == null)
                continue;
            for (int i = 0; i < tile.Layers.Length; i++)
            {
                L2DecoLayerInput layer = tile.Layers[i];
                if (layer == null || string.IsNullOrEmpty(layer.DensityRef))
                    continue;
                string png = L2DecoMapReader.ResolvePngOnDisk(
                    Path.GetFullPath(Path.Combine(Application.dataPath, "..")),
                    layer.DensityRef);
                if (string.IsNullOrEmpty(png))
                    continue;
                float pngFrac;
                try
                {
                    pngFrac = PngGrayscaleNonzeroFraction(png);
                }
                catch (InvalidDataException)
                {
                    continue;
                }

                if (pngFrac >= 0.5f || pngFrac <= 0.001f)
                    continue;
                if (L2DecoMapReader.IsSolid255(layer.DensityAlpha))
                {
                    failures.Add(tile.TileId + " layer " + i + ": solid archive density but sparse PNG "
                        + pngFrac.ToString("P2"));
                }
            }
        }

        if (failures.Count > 0)
            Assert.Fail(string.Join("\n", failures));
    }

    static float PngGrayscaleNonzeroFraction(string pngPath)
    {
        byte[] png = File.ReadAllBytes(pngPath);
        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        Assert.IsTrue(tex.LoadImage(png), pngPath);
        int w = tex.width;
        int h = tex.height;
        Color32[] pixels = tex.GetPixels32();
        Object.DestroyImmediate(tex);
        int nz = 0;
        int total = w * h;
        byte[] rgba = new byte[total * 4];
        for (int y = 0; y < h; y++)
        {
            int srcY = h - 1 - y;
            for (int x = 0; x < w; x++)
            {
                Color32 c = pixels[srcY * w + x];
                int o = (y * w + x) * 4;
                rgba[o] = c.r;
                rgba[o + 1] = c.g;
                rgba[o + 2] = c.b;
                rgba[o + 3] = c.a;
            }
        }

        byte[] mask = L2DecoMapReader.FlipPackGrayscaleMask(w, h, rgba, 0, pngPath);
        return L2DecoMapReader.NonzeroFraction(mask);
    }
}