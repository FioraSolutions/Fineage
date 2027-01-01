using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// Covers Commit 5 contracts:
/// 1. Corner-aligned CPU linear bilinear resize (<see cref="L2TerrainMaskResizer"/>) matches
///    <c>L2_TerrainSplatUv</c> bit-for-bit on whole-number scale ratios (2x, 4x) and clamps edges cleanly.
/// 2. <see cref="L2TerrainSourceSlotRule"/> 16_25 trailing no-AlphaMap warning-skip vs middle
///    no-AlphaMap hard-error vs named-but-missing-Unity-AlphaMap hard-error.
/// 3. Failed <see cref="TerrainConverter.ConvertTerrainToMesh"/> leaves existing converted terrain
///    assets (<c>.prefab</c>, <c>_Mesh.asset</c>, <c>_Mat.mat</c>, <c>_Layer.asset</c>, <c>_Alphamap.asset</c>)
///    completely untouched on disk.
/// </summary>
public class L2TerrainMaskResizeAndConverterEditModeTests
{
    private const string TempTileName = "_TestConvGuard_PR2c";
    private string _tempMapFolder;
    private string _tempHeightmapPath;
    private Texture2D _texA;
    private Texture2D _texB;
    private Texture2D _mask;

    [SetUp]
    public void SetUp()
    {
        _texA = new Texture2D(4, 4, TextureFormat.RGBA32, false);
        _texB = new Texture2D(4, 4, TextureFormat.RGBA32, false);
        _mask = new Texture2D(4, 4, TextureFormat.RGBA32, false);
    }

    [TearDown]
    public void TearDown()
    {
        if (_texA != null) UnityEngine.Object.DestroyImmediate(_texA);
        if (_texB != null) UnityEngine.Object.DestroyImmediate(_texB);
        if (_mask != null) UnityEngine.Object.DestroyImmediate(_mask);

        if (!string.IsNullOrEmpty(_tempMapFolder) && AssetDatabase.IsValidFolder(_tempMapFolder))
        {
            AssetDatabase.DeleteAsset(_tempMapFolder);
            AssetDatabase.Refresh();
        }
        if (!string.IsNullOrEmpty(_tempHeightmapPath) && File.Exists(_tempHeightmapPath))
        {
            File.Delete(_tempHeightmapPath);
        }
        foreach (var go in UnityEngine.Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (go != null && go.name.Contains(TempTileName))
                UnityEngine.Object.DestroyImmediate(go);
        }
    }

    [TestCase(128, 128, 512, 512)]
    [TestCase(256, 256, 512, 512)]
    [TestCase(256, 256, 1024, 1024)]
    public void ResizeBilinearCornerAligned_WholeNumberRatio_PreservesEverySourceTexelExact(
        int srcW, int srcH, int dstW, int dstH)
    {
        int kx = dstW / srcW;
        int ky = dstH / srcH;
        Assert.AreEqual(srcW * kx, dstW);
        Assert.AreEqual(srcH * ky, dstH);

        var src = new Color32[srcW * srcH];
        for (int y = 0; y < srcH; y++)
        {
            for (int x = 0; x < srcW; x++)
            {
                byte r = (byte)((x * 37 + y * 17 + 13) & 0xFF);
                byte g = (byte)((x * 11 + y * 53 + 7) & 0xFF);
                byte b = (byte)((x * 29 + y * 71 + 3) & 0xFF);
                byte a = (byte)((x * 43 + y * 19 + 23) & 0xFF);
                src[y * srcW + x] = new Color32(r, g, b, a);
            }
        }

        Color32[] dst = L2TerrainMaskResizer.ResizeBilinearCornerAligned(src, srcW, srcH, dstW, dstH);
        Assert.AreEqual(dstW * dstH, dst.Length);

        for (int y = 0; y < srcH; y++)
        {
            for (int x = 0; x < srcW; x++)
            {
                Color32 expected = src[y * srcW + x];
                int dx = x * kx;
                // V-flip: grid Y maps to block-end rows in the enlarged mask (unlike X block-start).
                int dy = y * ky + (ky - 1);
                Color32 actual = dst[dy * dstW + dx];
                if (actual.r != expected.r || actual.g != expected.g || actual.b != expected.b || actual.a != expected.a)
                {
                    Assert.Fail(
                        $"Mismatch at dst({dx},{dy}) expects src({x},{y}) for {srcW}x{srcH}->{dstW}x{dstH}: "
                        + $"expected ({expected.r},{expected.g},{expected.b},{expected.a}), "
                        + $"got ({actual.r},{actual.g},{actual.b},{actual.a})");
                }
            }
        }
    }

    [Test]
    public void ResizeBilinearCornerAligned_NonIntegerRatio_InterpolatesLinearlyAndClampsEdges()
    {
        var src = new Color32[]
        {
            new Color32(0, 0, 0, 255),     new Color32(100, 100, 100, 255), new Color32(200, 200, 200, 255),
            new Color32(40, 40, 40, 255),  new Color32(140, 140, 140, 255), new Color32(240, 240, 240, 255),
        };

        Color32[] dst = L2TerrainMaskResizer.ResizeBilinearCornerAligned(src, 3, 2, 5, 3);
        Assert.AreEqual(15, dst.Length);

        Assert.AreEqual(0, dst[0].r);
        Assert.AreEqual(60, dst[1].r);
        Assert.AreEqual(120, dst[2].r);
        Assert.AreEqual(180, dst[3].r);
        Assert.AreEqual(200, dst[4].r);

        Assert.AreEqual(40, dst[2 * 5 + 0].r);
        Assert.AreEqual(240, dst[2 * 5 + 4].r);
    }

    [Test]
    public void TrailingOverlay_WithNoAlphaMap_SkipsWithWarning()
    {
        var slots = new[]
        {
            new L2TerrainLayer
            {
                sourceIndex = 0,
                diffuseTextureRef = "Texture'T_sland.Base'",
                texture = _texA,
                uScale = 1f, vScale = 1f,
            },
            new L2TerrainLayer
            {
                sourceIndex = 1,
                diffuseTextureRef = "Texture'T_sland.WR_02'",
                alphaMapTextureRef = "AlphaMap=None",
                texture = _texB,
                alphaMap = null,
                uScale = 1f, vScale = 1f,
            },
        };

        LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex(@"16_25.*layer slot 1.*trailing slot"));
        var kind = L2TerrainSourceSlotRule.Classify("16_25", slots, 1);
        Assert.AreEqual(L2TerrainSourceSlotRule.SlotKind.SkippedTrailingNoAlphaMap, kind);
    }

    [Test]
    public void MiddleOverlay_WithNoAlphaMap_ThrowsHardError()
    {
        var slots = new[]
        {
            new L2TerrainLayer
            {
                sourceIndex = 0,
                diffuseTextureRef = "Texture'T_sland.Base'",
                texture = _texA,
                uScale = 1f, vScale = 1f,
            },
            new L2TerrainLayer
            {
                sourceIndex = 1,
                diffuseTextureRef = "Texture'T_sland.Middle'",
                alphaMapTextureRef = "",
                texture = _texB,
                alphaMap = null,
                uScale = 1f, vScale = 1f,
            },
            new L2TerrainLayer
            {
                sourceIndex = 2,
                diffuseTextureRef = "Texture'T_sland.Later'",
                alphaMapTextureRef = "Texture'16_25.Mask2'",
                texture = _texA,
                alphaMap = _mask,
                uScale = 1f, vScale = 1f,
            },
        };

        LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex(@"16_25.*layer slot 1.*later layer follows"));
        Assert.Throws<InvalidOperationException>(() => L2TerrainSourceSlotRule.Classify("16_25", slots, 1));
    }

    [Test]
    public void TrailingOverlay_WithNamedAlphaMapThatFailedToLoad_ThrowsHardError()
    {
        var slots = new[]
        {
            new L2TerrainLayer
            {
                sourceIndex = 0,
                diffuseTextureRef = "Texture'T_sland.Base'",
                texture = _texA,
                uScale = 1f, vScale = 1f,
            },
            new L2TerrainLayer
            {
                sourceIndex = 1,
                diffuseTextureRef = "Texture'T_sland.Trailing'",
                alphaMapTextureRef = "Texture'16_25.MissingMask'",
                texture = _texB,
                alphaMap = null,
                uScale = 1f, vScale = 1f,
            },
        };

        LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex(@"16_25.*layer slot 1.*AlphaMap Unity texture did not load"));
        Assert.Throws<InvalidOperationException>(() => L2TerrainSourceSlotRule.Classify("16_25", slots, 1));
    }

    private static byte[] BuildMinimalBmp(int width, int height)
    {
        int rowStride = ((width * 2 + 3) / 4) * 4;
        int imageSize = rowStride * height;
        int fileSize = 54 + imageSize;
        var bmp = new byte[fileSize];
        bmp[0] = (byte)'B';
        bmp[1] = (byte)'M';
        BitConverter.GetBytes(fileSize).CopyTo(bmp, 2);
        BitConverter.GetBytes(54).CopyTo(bmp, 10);
        BitConverter.GetBytes(40).CopyTo(bmp, 14);
        BitConverter.GetBytes(width).CopyTo(bmp, 18);
        BitConverter.GetBytes(height).CopyTo(bmp, 22);
        BitConverter.GetBytes((short)1).CopyTo(bmp, 26);
        BitConverter.GetBytes((short)16).CopyTo(bmp, 28);
        BitConverter.GetBytes(imageSize).CopyTo(bmp, 34);
        return bmp;
    }

    private Dictionary<string, byte[]> CreateSentinelConvertedAssets(out string heightmapPath)
    {
        _tempMapFolder = "Assets/Resources/Data/Maps/" + TempTileName;
        string unityTerrainDir = _tempMapFolder + "/UnityTerrain";
        Directory.CreateDirectory(unityTerrainDir);

        heightmapPath = _tempMapFolder + "/hm.bmp";
        _tempHeightmapPath = heightmapPath;
        File.WriteAllBytes(heightmapPath, BuildMinimalBmp(8, 8));

        var td = new TerrainData();
        td.heightmapResolution = 9;
        td.size = new Vector3(100f, 50f, 100f);
        AssetDatabase.CreateAsset(td, unityTerrainDir + "/" + TempTileName + ".asset");
        var go = new GameObject(TempTileName);
        var terrain = go.AddComponent<Terrain>();
        terrain.terrainData = td;
        PrefabUtility.SaveAsPrefabAsset(go, unityTerrainDir + "/" + TempTileName + ".prefab");
        UnityEngine.Object.DestroyImmediate(go);

        // Create real Unity sentinel assets so AssetDatabase imports them cleanly with zero warnings/errors.
        string prefabPath = _tempMapFolder + "/" + TempTileName + ".prefab";
        string meshPath = _tempMapFolder + "/" + TempTileName + "_Mesh.asset";
        string matPath = _tempMapFolder + "/" + TempTileName + "_Mat.mat";
        string layerPath = _tempMapFolder + "/" + TempTileName + "_Layer.asset";
        string alphamapPath = _tempMapFolder + "/" + TempTileName + "_Alphamap.asset";

        var sentinelMesh = new Mesh { name = "SentinelMesh" };
        sentinelMesh.vertices = new[] { Vector3.zero, Vector3.right, Vector3.forward };
        sentinelMesh.triangles = new[] { 0, 1, 2 };
        AssetDatabase.CreateAsset(sentinelMesh, meshPath);

        var sentinelMat = new Material(Shader.Find("Hidden/InternalErrorShader")) { name = "SentinelMat" };
        AssetDatabase.CreateAsset(sentinelMat, matPath);

        var sentinelLayers = new Texture2DArray(4, 4, 1, TextureFormat.RGBA32, false) { name = "SentinelLayers" };
        AssetDatabase.CreateAsset(sentinelLayers, layerPath);

        var sentinelAlpha = new Texture2DArray(4, 4, 1, TextureFormat.R8, false) { name = "SentinelAlpha" };
        AssetDatabase.CreateAsset(sentinelAlpha, alphamapPath);

        var sentinelGo = new GameObject("SentinelConvertedTile");
        PrefabUtility.SaveAsPrefabAsset(sentinelGo, prefabPath);
        UnityEngine.Object.DestroyImmediate(sentinelGo);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        var sentinels = new Dictionary<string, byte[]>
        {
            [prefabPath] = File.ReadAllBytes(prefabPath),
            [meshPath] = File.ReadAllBytes(meshPath),
            [matPath] = File.ReadAllBytes(matPath),
            [layerPath] = File.ReadAllBytes(layerPath),
            [alphamapPath] = File.ReadAllBytes(alphamapPath),
        };
        return sentinels;
    }

    private static void ConfigureTerrainConverterStaticState()
    {
        var t = typeof(TerrainConverter);
        var flags = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
        t.GetField("mapToConvert", flags).SetValue(null, TempTileName);
        t.GetField("convertTerrain", flags).SetValue(null, true);
        t.GetField("writeTerrainMaterial", flags).SetValue(null, true);
        t.GetField("createMapSafenet", flags).SetValue(null, false);
        t.GetField("convertDecoLayer", flags).SetValue(null, false);
        t.GetField("saveAssets", flags).SetValue(null, true);
    }

    private static void AssertSentinelsUntouched(Dictionary<string, byte[]> sentinels)
    {
        foreach (var kv in sentinels)
        {
            Assert.IsTrue(File.Exists(kv.Key), "Sentinel file was deleted: " + kv.Key);
            CollectionAssert.AreEqual(kv.Value, File.ReadAllBytes(kv.Key), "Sentinel file was modified: " + kv.Key);
        }
    }

    [Test]
    public void ConvertTerrainToMesh_InvalidScale_ThrowsAndLeavesExistingAssetsUntouched()
    {
        var sentinels = CreateSentinelConvertedAssets(out string hmPath);
        ConfigureTerrainConverterStaticState();

        var info = new L2TerrainInfo
        {
            mapName = TempTileName,
            terrainMapPath = hmPath,
            terrainScale = new Vector3(0f, 128f, 128f),
            uvLayers = new List<L2TerrainLayer>(),
        };

        LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex(@"TerrainScale"));
        Assert.Throws<InvalidOperationException>(() => TerrainConverter.ConvertTerrainToMesh(info));
        AssertSentinelsUntouched(sentinels);
        AssertNoConvertSceneLeak("InvalidScale failure");
    }

    [Test]
    public void ConvertTerrainToMesh_MissingDiffuse_ThrowsAndLeavesExistingAssetsUntouched()
    {
        var sentinels = CreateSentinelConvertedAssets(out string hmPath);
        ConfigureTerrainConverterStaticState();

        var info = new L2TerrainInfo
        {
            mapName = TempTileName,
            terrainMapPath = hmPath,
            terrainScale = new Vector3(128f, 128f, 128f),
            uvLayers = new List<L2TerrainLayer>
            {
                new L2TerrainLayer
                {
                    sourceIndex = 0,
                    diffuseTextureRef = "Texture'T_test.MissingBase'",
                    texture = null,
                    uScale = 1f, vScale = 1f,
                },
            },
        };

        LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex(@"layer slot 0.*did not load"));
        Assert.Throws<InvalidOperationException>(() => TerrainConverter.ConvertTerrainToMesh(info));
        AssertSentinelsUntouched(sentinels);
        AssertNoConvertSceneLeak("MissingDiffuse failure");
    }

    [Test]
    public void ConvertTerrainToMesh_MissingMiddleAlphaMap_ThrowsAndLeavesExistingAssetsUntouched()
    {
        var sentinels = CreateSentinelConvertedAssets(out string hmPath);
        ConfigureTerrainConverterStaticState();

        string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Resources/Data/Textures" });
        Assert.IsTrue(guids.Length > 0, "Expected at least one Texture2D under Assets/Resources/Data/Textures");
        string texPath = AssetDatabase.GUIDToAssetPath(guids[0]);
        var baseTex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
        Assert.IsNotNull(baseTex);
        string dirName = Path.GetFileName(Path.GetDirectoryName(texPath));
        string fileStem = Path.GetFileNameWithoutExtension(texPath);
        string baseRef = $"Texture'{dirName}.{fileStem}'";

        var info = new L2TerrainInfo
        {
            mapName = TempTileName,
            terrainMapPath = hmPath,
            terrainScale = new Vector3(128f, 128f, 128f),
            uvLayers = new List<L2TerrainLayer>
            {
                new L2TerrainLayer
                {
                    sourceIndex = 0,
                    diffuseTextureRef = baseRef,
                    texture = baseTex,
                    uScale = 1f, vScale = 1f,
                },
                new L2TerrainLayer
                {
                    sourceIndex = 1,
                    diffuseTextureRef = "Texture'T_test.MidNoMask'",
                    alphaMapTextureRef = "AlphaMap=None",
                    texture = _texA,
                    alphaMap = null,
                    uScale = 1f, vScale = 1f,
                },
                new L2TerrainLayer
                {
                    sourceIndex = 2,
                    diffuseTextureRef = "Texture'T_test.LaterValid'",
                    alphaMapTextureRef = "Texture'T_test.Mask2'",
                    texture = _texB,
                    alphaMap = _mask,
                    uScale = 1f, vScale = 1f,
                },
            },
        };

        LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex(@"layer slot 1.*later layer follows"));
        Assert.Throws<InvalidOperationException>(() => TerrainConverter.ConvertTerrainToMesh(info));
        AssertSentinelsUntouched(sentinels);
        AssertNoConvertSceneLeak("MissingMiddleAlphaMap failure");
    }

    /// <summary>
    /// Mesh bake creates <c>destObject</c> named like the instantiated terrain prefab
    /// (<see cref="TerrainConverter"/> passes <c>terrainToConvert.gameObject.name</c>, e.g. <c>_TestConvGuard_PR2c(Clone)</c>).
    /// </summary>
    private static int CountLeakedDestObjects()
    {
        int count = 0;
        foreach (var mf in UnityEngine.Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (mf != null && mf.gameObject.name.Contains(TempTileName))
                count++;
        }
        return count;
    }

    private static int CountLeakedTerrainPrefabClones()
    {
        int count = 0;
        foreach (var terrain in UnityEngine.Object.FindObjectsByType<Terrain>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (terrain != null && terrain.gameObject.name.Contains(TempTileName))
                count++;
        }
        return count;
    }

    private static void AssertNoConvertSceneLeak(string context)
    {
        Assert.AreEqual(0, CountLeakedDestObjects(), context + ": destObject must not leak into scene on failure");
        Assert.AreEqual(0, CountLeakedTerrainPrefabClones(), context + ": terrain prefab clone must not leak on failure");
    }

    // -------------------------------------------------------------------------
    // R2 Must-Fix 1: Mixed 512/256/128 masks -> R8 Texture2DArray at max size, zero errors
    // -------------------------------------------------------------------------

    [Test]
    public void BuildSplatmapsArray_Mixed512_256_128_WithSmallestInSlot0_UsesMaxSizeAndExactTexelsWithZeroErrors()
    {
        Texture2D m128 = MakePatternMask(128, 128, seed: 11);
        Texture2D m512 = MakePatternMask(512, 512, seed: 23);
        Texture2D m256 = MakePatternMask(256, 256, seed: 37);
        var host = new GameObject("_TestArrayGenHost");
        Texture2DArray arr = null;
        try
        {
            var gen = host.AddComponent<Texture2DArrayGenerator>();
            gen.sourceTextures = new[] { m128, m512, m256 }; // smallest in slot 0!
            gen.generateMipmaps = false;
            gen.format = TextureFormat.R8;

            int maxW = Math.Max(m128.width, Math.Max(m512.width, m256.width));
            int maxH = Math.Max(m128.height, Math.Max(m512.height, m256.height));
            Assert.AreEqual(512, maxW);
            Assert.AreEqual(512, maxH);

            arr = gen.BuildTexture2DArray(
                "mixed_r8_test",
                targetWidth: maxW,
                targetHeight: maxH,
                modeOverride: L2TerrainMaskResizer.ResizeMode.MaskCornerAlignedClamped);

            Assert.IsNotNull(arr);
            Assert.AreEqual(512, arr.width);
            Assert.AreEqual(512, arr.height);
            Assert.AreEqual(3, arr.depth);
            Assert.AreEqual(TextureFormat.R8, arr.format);

            VerifySliceExact(arr, 0, m128);
            VerifySliceExact(arr, 1, m512);
            VerifySliceExact(arr, 2, m256);
        }
        finally
        {
            if (arr != null) UnityEngine.Object.DestroyImmediate(arr);
            UnityEngine.Object.DestroyImmediate(host);
            UnityEngine.Object.DestroyImmediate(m128);
            UnityEngine.Object.DestroyImmediate(m512);
            UnityEngine.Object.DestroyImmediate(m256);
        }
    }

    private static Texture2D MakePatternMask(int w, int h, int seed)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        var px = new Color32[w * h];
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                byte v = (byte)((x * 31 + y * 17 + seed) & 0xFF);
                px[y * w + x] = new Color32(v, v, v, 255);
            }
        }
        tex.SetPixels32(px);
        tex.Apply(false, false);
        return tex;
    }

    private static void VerifySliceExact(Texture2DArray arr, int slice, Texture2D src)
    {
        int kx = arr.width / src.width;
        int ky = arr.height / src.height;
        Color32[] expected = L2TerrainMaskResizer.ResizeBilinearCornerAligned(
            src.GetPixels32(0), src.width, src.height, arr.width, arr.height);
        Color32[] dstPx = arr.GetPixels32(slice, 0);
        for (int i = 0; i < expected.Length; i++)
        {
            if (dstPx[i].r != expected[i].r)
            {
                int y = i / arr.width;
                int x = i % arr.width;
                Assert.Fail($"Slice {slice} ({src.width}x{src.height}->512x512) mismatch at dst({x},{y}): expected {expected[i].r}, got {dstPx[i].r}");
            }
        }
    }

    // -------------------------------------------------------------------------
    // R2 Must-Fix 2: Separate diffuse resize (area average shrink + wrapped enlarge)
    // -------------------------------------------------------------------------

    [Test]
    public void ResizeDiffuse_Shrink_512To256_PreservesOnePixelStripeViaAveraging()
    {
        const int srcW = 512, srcH = 512, dstW = 256, dstH = 256;
        var src = new Color32[srcW * srcH];
        // Alternating 1-pixel vertical stripes: even x = 0 (black), odd x = 255 (white).
        // Point/corner-aligned sampling would drop all odd columns and produce solid black (0)!
        for (int y = 0; y < srcH; y++)
        {
            for (int x = 0; x < srcW; x++)
            {
                byte v = (x & 1) == 1 ? (byte)255 : (byte)0;
                src[y * srcW + x] = new Color32(v, v, v, 255);
            }
        }

        Color32[] dst = L2TerrainMaskResizer.ResizeDiffuseCenterAlignedWrapped(src, srcW, srcH, dstW, dstH);
        Assert.AreEqual(dstW * dstH, dst.Length);
        for (int i = 0; i < dst.Length; i++)
        {
            Assert.AreEqual(128, dst[i].r, $"Pixel {i} should average 0 and 255 to 128, not drop the 1px stripe");
        }
    }

    [Test]
    public void ResizeDiffuse_Enlarge_WrapsSmoothlyAcrossEdgesInsteadOfClamping()
    {
        // 4x4 repeating diffuse where col 0 = 0, col 1 = 40, col 2 = 120, col 3 = 200.
        var src = new Color32[16];
        byte[] colVals = { 0, 40, 120, 200 };
        for (int y = 0; y < 4; y++)
            for (int x = 0; x < 4; x++)
                src[y * 4 + x] = new Color32(colVals[x], colVals[x], colVals[x], 255);

        Color32[] dst = L2TerrainMaskResizer.ResizeDiffuseCenterAlignedWrapped(src, 4, 4, 8, 8);
        // At x = 0: s = (0.5 * 4 / 8) - 0.5 = -0.25 -> wraps 0.25 of col 3 (200) + 0.75 of col 0 (0) = 50.
        // Clamped resize would give 0 instead of 50.
        Assert.AreEqual(50, dst[0].r, "Left edge x=0 must wrap with col 3 (200)");
        // At x = 7: s = (7.5 * 4 / 8) - 0.5 = 3.25 -> wraps 0.75 of col 3 (200) + 0.25 of col 0 (0) = 150.
        // Clamped resize would give 200 instead of 150.
        Assert.AreEqual(150, dst[7].r, "Right edge x=7 must wrap with col 0 (0)");
    }

    // -------------------------------------------------------------------------
    // R2 Must-Fix 3: GenerateTerrain persists alphamapTextures & non-empty weights
    // -------------------------------------------------------------------------

    [Test]
    public void GenerateTerrain_PersistsAlphamapTexturesAndNonEmptyLayerWeightsOnReload()
    {
        _tempMapFolder = "Assets/Resources/Data/Maps/" + TempTileName;
        Directory.CreateDirectory(_tempMapFolder + "/UnityTerrain");

        string hmPath = _tempMapFolder + "/hm.bmp";
        _tempHeightmapPath = hmPath;
        File.WriteAllBytes(hmPath, BuildMinimalBmp(8, 8));
        AssetDatabase.Refresh();

        string[] guids = AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Resources/Data/Textures" });
        Assert.IsTrue(guids.Length > 0);
        string texPath = AssetDatabase.GUIDToAssetPath(guids[0]);
        var baseTex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
        string dirName = Path.GetFileName(Path.GetDirectoryName(texPath));
        string fileStem = Path.GetFileNameWithoutExtension(texPath);
        string baseRef = $"Texture'{dirName}.{fileStem}'";

        // Build a non-zero AlphaMap so layer 1 has real non-zero weights on disk.
        var alphaTex = new Texture2D(16, 16, TextureFormat.RGBA32, false);
        var apx = new Color32[256];
        for (int i = 0; i < 256; i++) apx[i] = new Color32(180, 180, 180, 255);
        alphaTex.SetPixels32(apx);
        alphaTex.Apply(false, false);

        var info = new L2TerrainInfo
        {
            mapName = TempTileName,
            terrainMapPath = hmPath,
            terrainScale = new Vector3(128f, 128f, 128f),
            location = new Vector3(16384f, 16384f, 0f),
            uvLayers = new List<L2TerrainLayer>
            {
                new L2TerrainLayer
                {
                    sourceIndex = 0,
                    diffuseTextureRef = baseRef,
                    alphaMapTextureRef = "Texture'Test.Alpha0'",
                    texture = baseTex,
                    alphaMap = alphaTex,
                    uScale = 1f, vScale = 1f,
                },
                new L2TerrainLayer
                {
                    sourceIndex = 1,
                    diffuseTextureRef = baseRef,
                    alphaMapTextureRef = "Texture'Test.Alpha1'",
                    texture = baseTex,
                    alphaMap = alphaTex,
                    uScale = 1f, vScale = 1f,
                },
            },
        };

        var genData = new MapGenerationData
        {
            mapName = TempTileName,
            generateHeightmaps = true,
            generateUVLayers = true,
            generateStaticMeshes = false,
        };

        Terrain created = null;
        try
        {
            var generator = new L2TerrainGenerator();
            created = generator.InstantiateTerrain(genData, info);
            Assert.IsNotNull(created);

            string assetPath = L2InterludeMapPaths.TerrainAssetFolder(TempTileName) + "/" + TempTileName + ".asset";
            TerrainData reloaded = AssetDatabase.LoadAssetAtPath<TerrainData>(assetPath);
            Assert.IsNotNull(reloaded, "Reloaded TerrainData asset should exist at " + assetPath);
            Assert.IsNotNull(reloaded.alphamapTextures);
            Assert.Greater(reloaded.alphamapTextures.Length, 0, "Reloaded TerrainData must have alphamapTextures");
            Assert.IsNotNull(reloaded.alphamapTextures[0], "alphamapTextures[0] must not be null");
            Assert.IsTrue(
                AssetDatabase.Contains(reloaded.alphamapTextures[0]),
                "alphamapTextures[0] must be a persisted sub-asset, not a runtime-only texture");
            Assert.GreaterOrEqual(reloaded.alphamapLayers, 2, "Expected at least 2 terrain layers");

            int sampleW = Math.Min(16, reloaded.alphamapWidth);
            int sampleH = Math.Min(16, reloaded.alphamapHeight);
            float[,,] weights = reloaded.GetAlphamaps(0, 0, sampleW, sampleH);
            Assert.GreaterOrEqual(weights.GetLength(2), 2, "Expected overlay layer at alphamap index 1");
            bool layer1HasWeight = false;
            for (int y = 0; y < weights.GetLength(0) && !layer1HasWeight; y++)
            {
                for (int x = 0; x < weights.GetLength(1); x++)
                {
                    if (weights[y, x, 1] > 0f)
                    {
                        layer1HasWeight = true;
                        break;
                    }
                }
            }
            Assert.IsTrue(
                layer1HasWeight,
                "Overlay layer (index 1) must have non-zero weight after CreateAsset + GenerateUVLayers reload");
        }
        finally
        {
            if (created != null) UnityEngine.Object.DestroyImmediate(created.gameObject);
            UnityEngine.Object.DestroyImmediate(alphaTex);
        }
    }

    // -------------------------------------------------------------------------
    // R2 Must-Fix 4 & 5: Empty layer list / empty slot 0 -> throw, untouched, no scene leak
    // -------------------------------------------------------------------------

    [Test]
    public void ConvertTerrainToMesh_EmptyLayerList_ThrowsLeavesAssetsUntouchedAndNoSceneLeak()
    {
        var sentinels = CreateSentinelConvertedAssets(out string hmPath);
        ConfigureTerrainConverterStaticState();

        var info = new L2TerrainInfo
        {
            mapName = TempTileName,
            terrainMapPath = hmPath,
            terrainScale = new Vector3(128f, 128f, 128f),
            uvLayers = new List<L2TerrainLayer>(),
        };

        LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex(@"base layer slot 0 is missing or empty"));
        Assert.Throws<InvalidOperationException>(() => TerrainConverter.ConvertTerrainToMesh(info));
        AssertSentinelsUntouched(sentinels);
        AssertNoConvertSceneLeak("EmptyLayerList failure");
    }

    [Test]
    public void ConvertTerrainToMesh_EmptyBaseSlot0_ThrowsLeavesAssetsUntouchedAndNoSceneLeak()
    {
        var sentinels = CreateSentinelConvertedAssets(out string hmPath);
        ConfigureTerrainConverterStaticState();

        var info = new L2TerrainInfo
        {
            mapName = TempTileName,
            terrainMapPath = hmPath,
            terrainScale = new Vector3(128f, 128f, 128f),
            uvLayers = new List<L2TerrainLayer>
            {
                new L2TerrainLayer
                {
                    sourceIndex = 0,
                    diffuseTextureRef = "Texture=None",
                    texture = null,
                    uScale = 1f, vScale = 1f,
                },
                new L2TerrainLayer
                {
                    sourceIndex = 1,
                    diffuseTextureRef = "Texture'T_test.Overlay'",
                    alphaMapTextureRef = "Texture'T_test.Mask'",
                    texture = _texA,
                    alphaMap = _mask,
                    uScale = 1f, vScale = 1f,
                },
            },
        };

        LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex(@"base layer slot 0 is missing or empty"));
        Assert.Throws<InvalidOperationException>(() => TerrainConverter.ConvertTerrainToMesh(info));
        AssertSentinelsUntouched(sentinels);
        AssertNoConvertSceneLeak("EmptyBaseSlot0 failure");
    }

    [Test]
    public void In_place_mat_write_keeps_persisted_Layers_and_Splatmap_refs()
    {
        const string folder = "Assets/Resources/Data/Maps/_Test2937MatGuard";
        if (!AssetDatabase.IsValidFolder(folder))
            AssetDatabase.CreateFolder("Assets/Resources/Data/Maps", "_Test2937MatGuard");

        string layerPath = folder + "/Guard_Layer.asset";
        string alphaPath = folder + "/Guard_Alphamap.asset";
        string matPath = folder + "/Guard_Mat.mat";

        var layerEphemeral = new Texture2DArray(4, 4, 1, TextureFormat.RGBA32, false);
        var alphaEphemeral = new Texture2DArray(4, 4, 1, TextureFormat.R8, false);
        Texture2DArray layerAsset = Texture2DArrayGenerator.SaveTexture2DArray(layerEphemeral, layerPath);
        Texture2DArray alphaAsset = Texture2DArrayGenerator.SaveTexture2DArray(alphaEphemeral, alphaPath);
        Assert.IsNotNull(layerAsset);
        Assert.IsNotNull(alphaAsset);
        string layerGuid = AssetDatabase.AssetPathToGUID(layerPath);
        string alphaGuid = AssetDatabase.AssetPathToGUID(alphaPath);

        Shader shader = Shader.Find(L2TerrainLayerStack.BaseShaderName);
        Assert.IsNotNull(shader, L2TerrainLayerStack.BaseShaderName + " must exist for terrain bake tests");

        var fresh = new Material(shader);
        fresh.SetTexture("_Layers", layerAsset);
        fresh.SetTexture("_Splatmaps", alphaAsset);
        fresh.name = "Guard_Mat";
        Material persisted = L2BakedAssetWriter.WriteInPlace(fresh, matPath);

        Assert.IsNotNull(persisted.GetTexture("_Layers"), "_Layers must survive in-place material write");
        Assert.IsNotNull(persisted.GetTexture("_Splatmaps"), "_Splatmaps must survive in-place material write");
        Assert.AreEqual(layerGuid, AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(persisted.GetTexture("_Layers") as Texture2DArray)));
        Assert.AreEqual(alphaGuid, AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(persisted.GetTexture("_Splatmaps") as Texture2DArray)));

        AssetDatabase.DeleteAsset(folder);
    }

    [Test]
    public void Material_full_bake_twice_keeps_Layers_and_Splatmap_asset_refs()
    {
        const string bakeTile = "93_93";
        var t = typeof(TerrainConverter);
        var flags = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
        t.GetField("mapToConvert", flags).SetValue(null, bakeTile);

        _tempMapFolder = "Assets/Resources/Data/Maps/" + bakeTile;
        string unityTerrainDir = _tempMapFolder + "/UnityTerrain";
        Directory.CreateDirectory(unityTerrainDir);

        string texFolder = "Assets/Resources/Data/Textures/T_" + bakeTile;
        if (!AssetDatabase.IsValidFolder(texFolder))
            AssetDatabase.CreateFolder("Assets/Resources/Data/Textures", "T_" + bakeTile);
        string baseTexPath = texFolder + "/Base.png";
        var baseAsset = new Texture2D(8, 8, TextureFormat.RGBA32, false);
        baseAsset.SetPixels32(EnumerableRepeat(new Color32(40, 80, 120, 255), 64));
        baseAsset.Apply(false, false);
        File.WriteAllBytes(baseTexPath, baseAsset.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(baseAsset);
        AssetDatabase.ImportAsset(baseTexPath);
        SetTextureReadable(baseTexPath);
        baseAsset = AssetDatabase.LoadAssetAtPath<Texture2D>(baseTexPath);

        var overlayDiffuse = new Texture2D(8, 8, TextureFormat.RGBA32, false);
        var overlayMask = new Texture2D(8, 8, TextureFormat.RGBA32, false);
        overlayDiffuse.SetPixels32(EnumerableRepeat(new Color32(40, 80, 120, 255), 64));
        overlayMask.SetPixels32(EnumerableRepeat(new Color32(200, 0, 0, 255), 64));
        overlayDiffuse.Apply(false, false);
        overlayMask.Apply(false, false);

        string hmPath = texFolder + "/Height." + bakeTile + ".bmp";
        _tempHeightmapPath = hmPath;
        File.WriteAllBytes(hmPath, BuildMinimalBmp(8, 8));
        AssetDatabase.ImportAsset(hmPath);
        Directory.CreateDirectory(_tempMapFolder + "/Meta");
        File.WriteAllText(
            _tempMapFolder + "/Meta/TerrainInfo0.txt",
            L2TerrainRetailSheetHeightBuilderEditModeTests.SyntheticTerrainInfo0Text(
                "Texture'T_" + bakeTile + ".Height." + bakeTile + "'"));

        var td = new TerrainData();
        td.heightmapResolution = 9;
        td.size = new Vector3(128f, 128f, 128f);
        AssetDatabase.CreateAsset(td, unityTerrainDir + "/" + bakeTile + ".asset");
        var go = new GameObject(bakeTile);
        var terrain = go.AddComponent<Terrain>();
        terrain.terrainData = td;
        PrefabUtility.SaveAsPrefabAsset(go, unityTerrainDir + "/" + bakeTile + ".prefab");
        UnityEngine.Object.DestroyImmediate(go);

        ConfigureTerrainConverterStaticState();
        t.GetField("mapToConvert", flags).SetValue(null, bakeTile);
        string baseRef = "Texture'T_" + bakeTile + ".Base'";
        string maskRef = "Texture'T_" + bakeTile + ".Mask'";
        var info = new L2TerrainInfo
        {
            mapName = bakeTile,
            terrainMapPath = hmPath,
            terrainScale = new Vector3(128f, 128f, 128f),
            location = new Vector3(0f, 0f, 0f),
            uvLayers = new List<L2TerrainLayer>
            {
                new L2TerrainLayer
                {
                    sourceIndex = 0,
                    diffuseTextureRef = baseRef,
                    texture = baseAsset,
                    uScale = 1f,
                    vScale = 1f,
                },
                new L2TerrainLayer
                {
                    sourceIndex = 1,
                    diffuseTextureRef = baseRef,
                    alphaMapTextureRef = maskRef,
                    texture = overlayDiffuse,
                    alphaMap = overlayMask,
                    uScale = 1f,
                    vScale = 1f,
                },
            },
        };

        try
        {
            TerrainConverter.ConvertTerrainToMesh(info);

            string matPath = _tempMapFolder + "/" + bakeTile + "_Mat.mat";
            string layerPath = _tempMapFolder + "/" + bakeTile + "_Layer.asset";
            string alphaPath = _tempMapFolder + "/" + bakeTile + "_Alphamap.asset";
            var mat1 = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            Assert.IsNotNull(mat1, matPath);
            Assert.IsNotNull(mat1.GetTexture("_Layers"));
            Assert.IsNotNull(mat1.GetTexture("_Splatmaps"));
            string layerGuid1 = AssetDatabase.AssetPathToGUID(layerPath);
            string alphaGuid1 = AssetDatabase.AssetPathToGUID(alphaPath);

            TerrainConverter.ConvertTerrainToMesh(info);

            var mat2 = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            Assert.IsNotNull(mat2.GetTexture("_Layers"), "second bake _Layers");
            Assert.IsNotNull(mat2.GetTexture("_Splatmaps"), "second bake _Splatmaps");
            Assert.AreEqual(layerGuid1, AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(mat2.GetTexture("_Layers") as Texture2DArray)));
            Assert.AreEqual(alphaGuid1, AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(mat2.GetTexture("_Splatmaps") as Texture2DArray)));
        }
        finally
        {
            if (overlayDiffuse != null) UnityEngine.Object.DestroyImmediate(overlayDiffuse);
            if (overlayMask != null) UnityEngine.Object.DestroyImmediate(overlayMask);
            if (AssetDatabase.IsValidFolder(texFolder))
                AssetDatabase.DeleteAsset(texFolder);
        }
    }

    static Color32[] EnumerableRepeat(Color32 c, int n)
    {
        var a = new Color32[n];
        for (int i = 0; i < n; i++) a[i] = c;
        return a;
    }

    static void SetTextureReadable(string assetPath)
    {
        var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
        Assert.IsNotNull(importer, assetPath);
        importer.isReadable = true;
        importer.SaveAndReimport();
    }
}
