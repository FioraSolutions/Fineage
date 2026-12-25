#if UNITY_EDITOR
using System;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

public sealed class L2TerrainSizeAndPositionEditModeTests
{
    [Test]
    public void UnitySize_uses_heightmap_dimensions_with_axis_swap_and_constant_256_vertical_span()
    {
        // Non-square 128x512 grid proves X uses grid.Height * scale.Y, Z uses grid.Width * scale.X,
        // and Y uses UE2's 256 height constant (never grid.Width or grid.Height).
        var grid = new TerrainGridSpec(128, 512);
        var scale = new Vector3(64f, 128f, 76f);

        Vector3 size = L2Ue2Terrain.UnitySize(grid, scale, "test_tile");
        Assert.AreEqual(512f * 128f * L2WorldUnits.UuToUnity, size.x, 1e-3f, "Unity X = Height * scale.Y");
        Assert.AreEqual(256f * 76f * L2WorldUnits.UuToUnity, size.y, 1e-3f, "Unity Y = 256 * scale.Z");
        Assert.AreEqual(128f * 64f * L2WorldUnits.UuToUnity, size.z, 1e-3f, "Unity Z = Width * scale.X");

        Vector3 loc = new Vector3(16384f, 49152f, 160f);
        Vector3 corner = L2Ue2Terrain.UnityCorner(loc, grid.SheetSizeUu(scale));
        Assert.AreEqual((loc.y - 512f * 128f * 0.5f) * L2WorldUnits.UuToUnity, corner.x, 1e-3f);
        Assert.AreEqual((loc.z - 256f * 76f * 0.5f) * L2WorldUnits.UuToUnity, corner.y, 1e-3f);
        Assert.AreEqual((loc.x - 128f * 64f * 0.5f) * L2WorldUnits.UuToUnity, corner.z, 1e-3f);
    }

    [TestCase("22_22")]
    [TestCase("17_24")]
    [TestCase("16_25")]
    public void Tiles_without_GeneratedSectorCounter_in_t3d_compute_exact_committed_size_and_corner(string tile)
    {
        if (tile == "16_25")
            LogAssert.Expect(LogType.Warning, new Regex(".*16_25.*layer slot 10.*AlphaMap.*"));
        TerrainDecoGapExpectations.ExpectMissingDecoMeshes(tile);
        L2TerrainInfo info = L2T3DInfoParser.LoadMetadata(tile);
        Assert.IsNotNull(info, tile + " metadata");
        Assert.AreEqual(0, info.generatedSectorCounter, tile + ".t3d omits GeneratedSectorCounter");

        TerrainGridSpec grid = TerrainGridSpec.ReadHeightmap(info.terrainMapPath, tile);
        Vector3 size = L2Ue2Terrain.UnitySize(grid, info.terrainScale, tile);

        string assetPath = "Assets/Resources/Data/Maps/" + tile + "/UnityTerrain/" + tile + ".asset";
        TerrainData committed = AssetDatabase.LoadAssetAtPath<TerrainData>(assetPath);
        Assert.IsNotNull(committed, assetPath);
        Assert.AreEqual(committed.size.x, size.x, 1e-3f, tile + " size.x");
        Assert.AreEqual(committed.size.y, size.y, 1e-3f, tile + " size.y");
        Assert.AreEqual(committed.size.z, size.z, 1e-3f, tile + " size.z");

        Vector3 corner = L2Ue2Terrain.UnityCorner(info.location, grid.SheetSizeUu(info.terrainScale));
        Vector3 expectedCorner = L2Ue2Terrain.UnityCorner(info.location, info.terrainScale, 256);
        Assert.AreEqual(expectedCorner.x, corner.x, 1e-3f, tile + " corner.x");
        Assert.AreEqual(expectedCorner.y, corner.y, 1e-3f, tile + " corner.y");
        Assert.AreEqual(expectedCorner.z, corner.z, 1e-3f, tile + " corner.z");
    }

    [TestCase(0f, 128f, 76f)]
    [TestCase(128f, -1f, 76f)]
    [TestCase(128f, 128f, 0f)]
    [TestCase(float.NaN, 128f, 76f)]
    public void NonPositive_TerrainScale_fails_loud_and_leaves_existing_terrain_asset_untouched(float sx, float sy, float sz)
    {
        string tile = "pr2c_scale_fail_" + Guid.NewGuid().ToString("N").Substring(0, 8);
        string folderRel = L2InterludeMapPaths.TerrainAssetFolder(tile);
        string folderAbs = Path.GetFullPath(Path.Combine(Application.dataPath, "..", folderRel));
        string assetAbs = Path.Combine(folderAbs, tile + ".asset");
        byte[] sentinel = System.Text.Encoding.UTF8.GetBytes("EXISTING_COMMITTED_TERRAIN_SENTINEL");

        try
        {
            Directory.CreateDirectory(folderAbs);
            File.WriteAllBytes(assetAbs, sentinel);

            var info = new L2TerrainInfo
            {
                mapName = tile,
                terrainMapPath = "Assets/Resources/Data/Textures/T_22_22/Height/22_22.bmp",
                terrainScale = new Vector3(sx, sy, sz),
                location = Vector3.zero,
            };
            var genData = new MapGenerationData
            {
                mapName = tile,
                generateStaticMeshes = false, generateHeightmaps = true,
                generateUVLayers = false,
            };

            LogAssert.Expect(LogType.Error, new Regex(".*invalid TerrainScale.*"));
            Assert.Throws<InvalidOperationException>(() => new L2TerrainGenerator().InstantiateTerrain(genData, info));

            Assert.IsTrue(File.Exists(assetAbs), "existing terrain asset must remain on disk");
            CollectionAssert.AreEqual(sentinel, File.ReadAllBytes(assetAbs), "existing terrain asset bytes must be untouched");
        }
        finally
        {
            string mapRoot = Path.GetFullPath(Path.Combine(Application.dataPath, "Resources/Data/Maps", tile));
            if (Directory.Exists(mapRoot))
                Directory.Delete(mapRoot, true);
            string meta = mapRoot + ".meta";
            if (File.Exists(meta))
                File.Delete(meta);
        }
    }

    [Test]
    public void Missing_heightmap_fails_loud_and_leaves_existing_terrain_asset_untouched()
    {
        string tile = "pr2c_hmap_fail_" + Guid.NewGuid().ToString("N").Substring(0, 8);
        string folderRel = L2InterludeMapPaths.TerrainAssetFolder(tile);
        string folderAbs = Path.GetFullPath(Path.Combine(Application.dataPath, "..", folderRel));
        string assetAbs = Path.Combine(folderAbs, tile + ".asset");
        byte[] sentinel = System.Text.Encoding.UTF8.GetBytes("EXISTING_COMMITTED_TERRAIN_SENTINEL_2");

        try
        {
            Directory.CreateDirectory(folderAbs);
            File.WriteAllBytes(assetAbs, sentinel);

            var info = new L2TerrainInfo
            {
                mapName = tile,
                terrainMapPath = "Assets/Resources/Data/Textures/DoesNotExist/Missing.bmp",
                terrainScale = new Vector3(128f, 128f, 76f),
                location = Vector3.zero,
            };
            var genData = new MapGenerationData
            {
                mapName = tile,
                generateStaticMeshes = false, generateHeightmaps = true,
                generateUVLayers = false,
            };

            LogAssert.Expect(LogType.Error, new Regex(".*heightmap.*is missing.*"));
            Assert.Throws<FileNotFoundException>(() => new L2TerrainGenerator().InstantiateTerrain(genData, info));

            Assert.IsTrue(File.Exists(assetAbs), "existing terrain asset must remain on disk");
            CollectionAssert.AreEqual(sentinel, File.ReadAllBytes(assetAbs), "existing terrain asset bytes must be untouched");
        }
        finally
        {
            string mapRoot = Path.GetFullPath(Path.Combine(Application.dataPath, "Resources/Data/Maps", tile));
            if (Directory.Exists(mapRoot))
                Directory.Delete(mapRoot, true);
            string meta = mapRoot + ".meta";
            if (File.Exists(meta))
                File.Delete(meta);
        }
    }
}
#endif
