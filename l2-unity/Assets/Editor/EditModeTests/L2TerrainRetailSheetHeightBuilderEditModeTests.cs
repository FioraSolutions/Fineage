using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

public sealed class L2TerrainRetailSheetHeightBuilderEditModeTests
{
    [Test]
    public void Retail_quad_visibility_maps_quads_0_100_255_without_off_by_one_shift()
    {
        int[] words = new int[L2TerrainInfoParser.QuadVisibilityWordCount];
        for (int w = 0; w < words.Length; w++)
            words[w] = -1;
        SetUnityQuadVisible(words, 100, 100, false);

        var method = typeof(TerrainToMesh).GetMethod(
            "MeshQuadVisible",
            BindingFlags.NonPublic | BindingFlags.Instance,
            null,
            new[] { typeof(int), typeof(int), typeof(TerrainRetailVertexGrid) },
            null);
        Assert.IsNotNull(method, "MeshQuadVisible(retail)");

        var grid = TerrainRetailVertexGrid.FromHeightmap(new TerrainGridSpec(256, 256));
        var host = new GameObject("_qv_test");
        var ttm = host.AddComponent<TerrainToMesh>();
        ttm.quadVisibilityBitmap = words;

        try
        {
            Assert.IsTrue((bool)method.Invoke(ttm, new object[] { 0, 0, grid }));
            Assert.IsFalse((bool)method.Invoke(ttm, new object[] { 100, 100, grid }));
            Assert.IsTrue((bool)method.Invoke(ttm, new object[] { 255, 255, grid }));
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(host);
        }
    }

    [Test]
    public void Artificial_heightmap_assigns_unique_texel_per_vertex_with_neighbours()
    {
        const string tile = "90_90";
        string folder = "Assets/Resources/Data/Maps/" + tile;
        try
        {
            if (!AssetDatabase.IsValidFolder(folder))
                AssetDatabase.CreateFolder("Assets/Resources/Data/Maps", tile);

            WriteHeightPackage(tile, 8, 8);
            WriteTerrainInfo(tile, "91_90", "90_91", "91_91");
            string hm = "Assets/Resources/Data/Textures/T_" + tile + "/Height." + tile + ".bmp";

            var center = new L2TerrainInfo
            {
                mapName = tile,
                terrainMapPath = hm,
                terrainScale = new Vector3(128f, 128f, 128f),
                location = Vector3.zero,
            };

            var grid = TerrainRetailVertexGrid.FromHeightmap(new TerrainGridSpec(8, 8));
            float[] heights = TerrainRetailSheetHeightBuilder.BuildLocalHeights(tile, center, grid, out _);

            Assert.AreEqual(81, heights.Length);
            float cornerY = L2Ue2Terrain.UnityCorner(
                center.location, grid.SheetSizeUu(center.terrainScale)).y;
            for (int vz = 0; vz < 9; vz++)
            {
                for (int vx = 0; vx < 9; vx++)
                {
                    int idx = grid.VertexIndex(vx, vz);
                    ushort expected = ExpectedSample(tile, vx, vz);
                    float worldY = L2Ue2Terrain.HeightUu(expected, center.location.z, center.terrainScale.z) * L2WorldUnits.UuToUnity;
                    Assert.That(heights[idx], Is.EqualTo(worldY - cornerY).Within(1e-4f),
                        "vertex (" + vx + "," + vz + ")");
                }
            }
        }
        finally
        {
            DeleteTileTree(tile);
            foreach (string n in new[] { "91_90", "90_91", "91_91" })
            {
                DeleteTileTree(n);
                DeleteTexTree(n);
            }
            DeleteTexTree(tile);
        }
    }

    [Test]
    public void Neighbour_TerrainInfo_present_but_unreadable_heightmap_aborts()
    {
        const string tile = "92_92";
        const string n = "93_92";
        string folder = "Assets/Resources/Data/Maps/" + tile;
        string nFolder = "Assets/Resources/Data/Maps/" + n;
        try
        {
            if (!AssetDatabase.IsValidFolder(folder))
                AssetDatabase.CreateFolder("Assets/Resources/Data/Maps", tile);
            Directory.CreateDirectory(folder + "/Meta");
            WriteHeightPackage(tile, 4, 4);
            WriteHeightPackage("92_93", 4, 4);
            WriteHeightPackage("93_93", 4, 4);
            WriteTerrainInfo(tile, "92_93", "93_93");
            string hm = "Assets/Resources/Data/Textures/T_" + tile + "/Height." + tile + ".bmp";

            if (!AssetDatabase.IsValidFolder(nFolder))
                AssetDatabase.CreateFolder("Assets/Resources/Data/Maps", n);
            Directory.CreateDirectory(nFolder + "/Meta");
            File.WriteAllText(
                nFolder + "/Meta/TerrainInfo0.txt",
                SyntheticTerrainInfo0Text("Texture'T_Missing.Height.Missing'"));
            var center = new L2TerrainInfo
            {
                mapName = tile,
                terrainMapPath = hm,
                terrainScale = new Vector3(128f, 128f, 128f),
                location = Vector3.zero,
            };
            var grid = TerrainRetailVertexGrid.FromHeightmap(new TerrainGridSpec(4, 4));
            Assert.Throws<InvalidOperationException>(() =>
                TerrainRetailSheetHeightBuilder.BuildLocalHeights(tile, center, grid, out _));
        }
        finally
        {
            DeleteTileTree(tile);
            DeleteTileTree(n);
            DeleteTexTree(tile);
            foreach (string extra in new[] { "92_93", "93_93" })
            {
                DeleteTileTree(extra);
                DeleteTexTree(extra);
            }
        }
    }

    static void DeleteTileTree(string tile)
    {
        string folder = "Assets/Resources/Data/Maps/" + tile;
        if (AssetDatabase.IsValidFolder(folder))
            AssetDatabase.DeleteAsset(folder);
    }

    static void DeleteTexTree(string tile)
    {
        string folder = "Assets/Resources/Data/Textures/T_" + tile;
        if (AssetDatabase.IsValidFolder(folder))
            AssetDatabase.DeleteAsset(folder);
    }

    static void SetUnityQuadVisible(int[] words, int unityX, int unityZ, bool visible)
    {
        int qx = unityZ;
        int qy = unityX;
        int i = qy * L2TerrainInfoParser.QuadVisibilitySize + qx;
        int w = i / 32;
        int b = i % 32;
        if (visible)
            words[w] |= 1 << b;
        else
            words[w] &= ~(1 << b);
    }

    static ushort ExpectedSample(string tile, int vx, int vz)
    {
        int q = 8;
        string sourceTile = tile;
        int gx = vx;
        int gz = vz;
        if (vz >= q && vx < q)
        {
            sourceTile = "91_90";
            gz = 0;
        }
        else if (vx >= q && vz < q)
        {
            sourceTile = "90_91";
            gx = 0;
        }
        else if (vx >= q && vz >= q)
        {
            sourceTile = "91_91";
            gx = 0;
            gz = 0;
        }

        string path = "Assets/Resources/Data/Textures/T_" + sourceTile + "/Height." + sourceTile + ".bmp";
        var samples = TerrainHeightmapSamples.ReadBmp(path, sourceTile);
        TerrainHeightmapMeshBinding.HeightTexelForMeshGrid(
            TerrainHeightmapMeshBinding.RetailBakeOrientation, gx, gz,
            samples.Width, samples.Height, out int iu, out int iv);
        return samples.Texel(iu, iv);
    }

    static void WriteTerrainInfo(string tileId, params string[] neighbours)
    {
        string mapFolder = "Assets/Resources/Data/Maps/" + tileId;
        Directory.CreateDirectory(mapFolder + "/Meta");
        File.WriteAllText(
            mapFolder + "/Meta/TerrainInfo0.txt",
            SyntheticTerrainInfo0Text("Texture'T_" + tileId + ".Height." + tileId + "'"));
        foreach (string n in neighbours)
        {
            WriteHeightPackage(n, 8, 8);
            string nf = "Assets/Resources/Data/Maps/" + n;
            Directory.CreateDirectory(nf + "/Meta");
            File.WriteAllText(
                nf + "/Meta/TerrainInfo0.txt",
                SyntheticTerrainInfo0Text("Texture'T_" + n + ".Height." + n + "'"));
        }
    }

    /// <summary>Retail-shaped TerrainInfo0 for EditMode synthesis (2048-word visibility plane, all quads visible).</summary>
    internal static string SyntheticTerrainInfo0Text(string terrainMapRef)
    {
        var sb = new StringBuilder(48_000);
        sb.Append("TerrainMap=").Append(terrainMapRef).Append('\n');
        sb.Append("TerrainScale=(X=128,Y=128,Z=128)\nLocation=(X=0,Y=0,Z=0)\nGeneratedSectorCounter=1\n");
        for (int i = 0; i < L2TerrainInfoParser.QuadVisibilityWordCount; i++)
            sb.Append("QuadVisibilityBitmap(").Append(i).Append(")=-1\n");
        return sb.ToString();
    }

    static void WriteHeightPackage(string tileId, int w, int h)
    {
        string texFolder = "Assets/Resources/Data/Textures/T_" + tileId;
        if (!AssetDatabase.IsValidFolder(texFolder))
            AssetDatabase.CreateFolder("Assets/Resources/Data/Textures", "T_" + tileId);
        WriteUniqueHeightBmp(texFolder + "/Height." + tileId + ".bmp", w, h);
    }

    static void WriteUniqueHeightBmp(string path, int w, int h)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path) ?? "");
        int rowBytes = w * 2;
        int pad = (4 - (rowBytes % 4)) % 4;
        int imageSize = (rowBytes + pad) * h;
        var bmp = new byte[54 + imageSize];
        bmp[0] = (byte)'B';
        bmp[1] = (byte)'M';
        BitConverter.GetBytes(bmp.Length).CopyTo(bmp, 2);
        BitConverter.GetBytes(54).CopyTo(bmp, 10);
        BitConverter.GetBytes(40).CopyTo(bmp, 14);
        BitConverter.GetBytes(w).CopyTo(bmp, 18);
        BitConverter.GetBytes(h).CopyTo(bmp, 22);
        BitConverter.GetBytes((short)1).CopyTo(bmp, 26);
        BitConverter.GetBytes((short)16).CopyTo(bmp, 28);
        BitConverter.GetBytes(imageSize).CopyTo(bmp, 34);
        int offset = 54;
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                ushort v = (ushort)((x * 1000 + y + 1) & 0xFFFF);
                BitConverter.GetBytes(v).CopyTo(bmp, offset);
                offset += 2;
            }

            offset += pad;
        }

        File.WriteAllBytes(path, bmp);
        AssetDatabase.ImportAsset(path);
    }
}
