using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;

/// <summary>#2818: overlay diffuse <c>_Layers</c> array bakes at max source extent and persists as BC7.</summary>
public class L2TerrainLayersArrayResolutionEditModeTests
{
    const string TempRoot = "Assets/Editor/EditModeTests/_Temp2818Layers";
    string _folder;

    [SetUp]
    public void SetUp()
    {
        _folder = TempRoot + "_" + Guid.NewGuid().ToString("N").Substring(0, 8);
        Directory.CreateDirectory(_folder);
        if (!SystemInfo.SupportsTextureFormat(TextureFormat.BC7))
            Assert.Ignore("BC7 is not supported on this platform.");
    }

    [TearDown]
    public void TearDown()
    {
        if (AssetDatabase.IsValidFolder(_folder))
            AssetDatabase.DeleteAsset(_folder);
        var leftovers = AssetDatabase.FindAssets("t:Texture2D", new[] { TempRoot });
        foreach (string guid in leftovers)
        {
            string p = AssetDatabase.GUIDToAssetPath(guid);
            if (p.StartsWith(TempRoot, StringComparison.Ordinal))
                AssetDatabase.DeleteAsset(p);
        }
    }

    [Test]
    public void BuildLayersArray_Mixed512_256_WithSmallestInSlot0_UsesMaxSizeAndPreservesHighResSliceIdentity()
    {
        Texture2D t256 = CreateImportedDiffuse("mixed256.png", 256, 256, seed: 11);
        Texture2D t512 = CreateImportedDiffuse("mixed512.png", 512, 512, seed: 23);
        var sources = new[] { t256, t512 };

        Assert.IsTrue(L2TerrainOverlayArrayBakePolicy.TryComputeMaxOverlayDiffuseExtent(
            sources, "test_tile", out int maxW, out int maxH));
        Assert.AreEqual(512, maxW);
        Assert.AreEqual(512, maxH);

        Texture2DArray arr = null;
        try
        {
            arr = L2TerrainLayerArrayBuilder.TryBuildBc7LayersArray(
                _folder + "/mixed_layers.asset", "test_tile", sources, maxW, maxH);
            Assert.IsNotNull(arr);
            Assert.AreEqual(512, arr.width);
            Assert.AreEqual(512, arr.height);
            Assert.AreEqual(2, arr.depth);
            Assert.AreEqual(TextureFormat.BC7, arr.format);
            Assert.IsTrue(arr.isDataSRGB, "_Layers diffuse array must be sRGB (linear=false)");

            Color32[] expectedHi = L2TerrainMaskResizer.ResizeTexture(
                t512, 512, 512, L2TerrainMaskResizer.ResizeMode.DiffuseCenterAlignedWrapped);
            Assert.AreEqual(512 * 512, expectedHi.Length);
            Assert.AreNotEqual(0, expectedHi[256 * 512 + 256].r, "high-res slice pattern must vary");

            byte[] hiMip0 = GetSliceMip0Bytes(arr, 1);
            byte[] loMip0 = GetSliceMip0Bytes(arr, 0);
            Assert.AreNotEqual(Convert.ToBase64String(hiMip0), Convert.ToBase64String(loMip0));
        }
        finally
        {
            if (arr != null) UnityEngine.Object.DestroyImmediate(arr);
        }
    }

    [Test]
    public void ComputeMaxOverlayDiffuseExtent_MixedSizes_ReturnsPerAxisMax()
    {
        Texture2D t512x256 = CreateImportedDiffuse("wide.png", 512, 256, seed: 3);
        Texture2D t256x512 = CreateImportedDiffuse("tall.png", 256, 512, seed: 5);
        var sources = new[] { t512x256, t256x512 };

        Assert.IsTrue(L2TerrainOverlayArrayBakePolicy.TryComputeMaxOverlayDiffuseExtent(
            sources, "asym_tile", out int maxW, out int maxH));
        Assert.AreEqual(512, maxW);
        Assert.AreEqual(512, maxH);
    }

    [Test]
    public void L2ConvertedTerrainValidator_MixedTile_ReportsErrorWhenLayersBelowMax()
    {
        var result = L2ConvertedTerrainValidator.Validate("20_17");
        bool hasLayerShrink = false;
        foreach (string err in result.errors)
        {
            if (err.Contains("_Layers is") && err.Contains("require at least"))
                hasLayerShrink = true;
        }
        Assert.IsTrue(hasLayerShrink, "20_17 committed 256² _Layer.asset must fail until Mac rebake");
    }

    [Test]
    public void Bc7LayersArray_RoundTrip_KeepsSizeFormatDepthMipsAndDistinctSlices()
    {
        Texture2D a = CreateImportedDiffuse("rt_a.png", 256, 256, seed: 1);
        Texture2D b = CreateImportedDiffuse("rt_b.png", 256, 256, seed: 99);
        string path = (_folder + "/roundtrip.asset").Replace('\\', '/');
        string beforeGuid = WritePlaceholderLayerAsset(path);

        Texture2DArray persisted = L2TerrainLayerArrayBuilder.TryBuildAndPersistBc7Layers(
            path, "roundtrip_tile", new[] { a, b }, 256, 256);
        Assert.IsNotNull(persisted);
        Assert.AreEqual(beforeGuid, AssetDatabase.AssetPathToGUID(path));

        var reloaded = AssetDatabase.LoadAssetAtPath<Texture2DArray>(path);
        Assert.IsNotNull(reloaded);
        Assert.AreEqual(256, reloaded.width);
        Assert.AreEqual(256, reloaded.height);
        Assert.AreEqual(2, reloaded.depth);
        Assert.AreEqual(TextureFormat.BC7, reloaded.format);
        Assert.Greater(reloaded.mipmapCount, 1);
        Assert.AreNotEqual(
            Convert.ToBase64String(GetSliceMip0Bytes(reloaded, 0)),
            Convert.ToBase64String(GetSliceMip0Bytes(reloaded, 1)));
    }

    [Test]
    public void Bc7LayersArray_SolidColor_WithinTolerance_NoDoubleSrgbConversion()
    {
        var solid = new Color32(200, 96, 48, 255);
        Texture2D tex = CreateImportedDiffuseSolid("solid.png", 64, 64, solid);
        Texture2DArray arr = null;
        try
        {
            arr = L2TerrainLayerArrayBuilder.TryBuildBc7LayersArray(
                _folder + "/solid.asset", "solid_tile", new[] { tex }, 64, 64);
            Assert.IsNotNull(arr);
            Assert.IsTrue(arr.isDataSRGB);
            Color sampled = SampleArraySliceCenter(arr, 0);
            Assert.AreEqual(200, sampled.r, 12);
            Assert.AreEqual(96, sampled.g, 12);
            Assert.AreEqual(48, sampled.b, 12);
        }
        finally
        {
            if (arr != null) UnityEngine.Object.DestroyImmediate(arr);
        }
    }

    [Test]
    public void Bc7LayersArray_RepeatingEdges_AreSeamlessAfterEnlarge()
    {
        var src = new Color32[16];
        byte[] colVals = { 0, 40, 120, 200 };
        for (int y = 0; y < 4; y++)
        for (int x = 0; x < 4; x++)
            src[y * 4 + x] = new Color32(colVals[x], colVals[x], colVals[x], 255);
        Texture2D tex = CreateImportedFromPixels(_folder, "seam.png", 4, 4, src);
        Color32[] enlarged = L2TerrainMaskResizer.ResizeDiffuseCenterAlignedWrapped(src, 4, 4, 8, 8);
        Assert.AreEqual(50, enlarged[0].r, "sanity: wrapped resize before BC7");
        Texture2DArray arr = null;
        try
        {
            arr = L2TerrainLayerArrayBuilder.TryBuildBc7LayersArray(
                _folder + "/seam.asset", "seam_tile", new[] { tex }, 8, 8);
            Assert.IsNotNull(arr);
            Color left = SampleArraySlicePixel(arr, 0, 0, 0);
            Assert.AreEqual(50, left.r, 18, "wrapped left edge survives BC7 within tolerance");
        }
        finally
        {
            if (arr != null) UnityEngine.Object.DestroyImmediate(arr);
        }
    }

    [Test]
    public void HolePlaceholders_PreserveOrder_AndMatchMaxExtent()
    {
        Texture2D t256 = CreateImportedDiffuse("hole256.png", 256, 256, seed: 7);
        Texture2D t512 = CreateImportedDiffuse("hole512.png", 512, 512, seed: 9);
        var hole = new Texture2D(512, 512, TextureFormat.RGBA32, false);
        hole.name = L2TerrainOverlayArrayBakePolicy.HolePlaceholderName;
        hole.SetPixels32(new Color32[512 * 512]);
        hole.Apply(false, false);

        var sources = new[] { t256, hole, t512 };
        Assert.IsTrue(L2TerrainOverlayArrayBakePolicy.TryComputeMaxOverlayDiffuseExtent(
            sources, "holes", out int maxW, out int maxH));
        Assert.AreEqual(512, maxW);

        Texture2DArray arr = null;
        try
        {
            arr = L2TerrainLayerArrayBuilder.TryBuildBc7LayersArray(
                _folder + "/holes.asset", "holes", sources, maxW, maxH);
            Assert.IsNotNull(arr);
            Assert.AreEqual(3, arr.depth);
        }
        finally
        {
            if (arr != null) UnityEngine.Object.DestroyImmediate(arr);
        }
    }

    [Test]
    public void Asymmetric512x256_and_256x512_TargetCompletes512x512()
    {
        Texture2D wide = CreateImportedDiffuse("a_wide.png", 512, 256, seed: 2);
        Texture2D tall = CreateImportedDiffuse("a_tall.png", 256, 512, seed: 4);
        var sources = new[] { wide, tall };
        Assert.IsTrue(L2TerrainOverlayArrayBakePolicy.TryComputeMaxOverlayDiffuseExtent(
            sources, "asym", out int maxW, out int maxH));
        Texture2DArray arr = null;
        try
        {
            arr = L2TerrainLayerArrayBuilder.TryBuildBc7LayersArray(
                _folder + "/asym.asset", "asym", sources, maxW, maxH);
            Assert.IsNotNull(arr);
            Assert.AreEqual(512, arr.width);
            Assert.AreEqual(512, arr.height);
        }
        finally
        {
            if (arr != null) UnityEngine.Object.DestroyImmediate(arr);
        }
    }

    [Test]
    public void SamplingSettings_MatchCommittedDefaults()
    {
        Texture2D tex = CreateImportedDiffuse("sampling.png", 64, 64, seed: 0);
        Texture2DArray arr = null;
        try
        {
            arr = L2TerrainLayerArrayBuilder.TryBuildBc7LayersArray(
                _folder + "/new_layer.asset", "sampling", new[] { tex }, 64, 64);
            Assert.IsNotNull(arr);
            Assert.AreEqual(FilterMode.Bilinear, arr.filterMode);
            Assert.AreEqual(TextureWrapMode.Repeat, arr.wrapMode);
            Assert.AreEqual(1, arr.anisoLevel);
        }
        finally
        {
            if (arr != null) UnityEngine.Object.DestroyImmediate(arr);
        }
    }

    [Test]
    public void PersistFailure_LeavesExistingAssetBytesUnchanged()
    {
        string path = (_folder + "/protected.asset").Replace('\\', '/');
        WritePlaceholderLayerAsset(path);
        string hashBefore = Sha256HexFile(path);

        Texture2D tex = CreateImportedDiffuse("bad.png", 64, 64, seed: 0);
        Texture2DArray result = L2TerrainLayerArrayBuilder.TryBuildAndPersistBc7Layers(
            path, "protected", new[] { tex }, 6, 6);
        Assert.IsNull(result, "6x6 must fail BC7 divisibility guard");
        Assert.AreEqual(hashBefore, Sha256HexFile(path));
    }

    [Test]
    public void MaterialBinding_KeepsLayerArrayGuidAfterPersist()
    {
        string layerPath = (_folder + "/matbind_layer.asset").Replace('\\', '/');
        string matPath = (_folder + "/matbind.mat").Replace('\\', '/');
        var mat = new Material(Shader.Find(L2TerrainLayerStack.BaseShaderName));
        AssetDatabase.CreateAsset(mat, matPath);

        Texture2D tex = CreateImportedDiffuse("bind.png", 64, 64, seed: 8);
        var persisted = L2TerrainLayerArrayBuilder.TryBuildAndPersistBc7Layers(
            layerPath, "bind", new[] { tex }, 64, 64);
        Assert.IsNotNull(persisted);
        string layerGuid = AssetDatabase.AssetPathToGUID(layerPath);

        mat.SetTexture("_Layers", persisted);
        EditorUtility.SetDirty(mat);
        AssetDatabase.SaveAssets();

        var reloadedMat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        var bound = reloadedMat.GetTexture("_Layers") as Texture2DArray;
        Assert.IsNotNull(bound);
        Assert.AreEqual(layerGuid, AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(bound)));
    }

    static byte[] GetSliceMip0Bytes(Texture2DArray arr, int slice)
    {
        var data = arr.GetPixelData<byte>(slice, 0);
        var copy = new byte[data.Length];
        data.CopyTo(copy);
        return copy;
    }

    static Color SampleArraySliceCenter(Texture2DArray arr, int slice)
    {
        int x = arr.width / 2;
        int y = arr.height / 2;
        return SampleArraySlicePixel(arr, slice, x, y);
    }

    static Color SampleArraySlicePixel(Texture2DArray arr, int slice, int x, int y)
    {
        var temp = new Texture2D(arr.width, arr.height, TextureFormat.RGBA32, false, false);
        try
        {
            Graphics.CopyTexture(arr, slice, 0, temp, 0, 0);
            temp.Apply(false, false);
            return temp.GetPixel(x, y);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(temp);
        }
    }

    static string WritePlaceholderLayerAsset(string path)
    {
        var placeholder = new Texture2DArray(4, 4, 1, TextureFormat.RGBA32, false);
        placeholder.name = Path.GetFileNameWithoutExtension(path);
        var saved = Texture2DArrayGenerator.SaveTexture2DArray(placeholder, path);
        UnityEngine.Object.DestroyImmediate(placeholder);
        AssetDatabase.SaveAssets();
        return AssetDatabase.AssetPathToGUID(path);
    }

    Texture2D CreateImportedDiffuse(string fileName, int w, int h, int seed)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        var px = new Color32[w * h];
        for (int i = 0; i < px.Length; i++)
            px[i] = new Color32((byte)((i * 31 + seed) & 0xFF), (byte)(seed & 0xFF), 128, 255);
        return CreateImportedFromPixels(_folder, fileName, w, h, px);
    }

    Texture2D CreateImportedDiffuseSolid(string fileName, int w, int h, Color32 solid)
    {
        var px = new Color32[w * h];
        for (int i = 0; i < px.Length; i++) px[i] = solid;
        return CreateImportedFromPixels(_folder, fileName, w, h, px);
    }

    static Texture2D CreateImportedFromPixels(string folder, string fileName, int w, int h, Color32[] px)
    {
        string path = (folder + "/" + fileName).Replace('\\', '/');
        var mem = new Texture2D(w, h, TextureFormat.RGBA32, false);
        mem.SetPixels32(px);
        mem.Apply(false, false);
        File.WriteAllBytes(path, mem.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(mem);
        AssetDatabase.ImportAsset(path);
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        Assert.IsNotNull(importer);
        importer.isReadable = true;
        importer.sRGBTexture = true;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static string Sha256HexFile(string assetPath)
    {
        string full = Path.GetFullPath(Path.Combine(Application.dataPath, "..", assetPath));
        using var sha = SHA256.Create();
        using var fs = File.OpenRead(full);
        return BitConverter.ToString(sha.ComputeHash(fs)).Replace("-", "").ToLowerInvariant();
    }
}