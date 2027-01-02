using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>#2937: independent heightmap orientation proof on shipped retail lattice sheets.</summary>
public sealed class L2TerrainHeightmapOrientationEditModeTests
{
    const int RetailVertexSide = 257;
    const int RetailVertexCount = RetailVertexSide * RetailVertexSide;

    static IEnumerable<string> SheetTiles()
    {
        string root = "Assets/Resources/Data/Maps";
        return AssetDatabase.FindAssets("t:Mesh", new[] { root })
            .Select(AssetDatabase.GUIDToAssetPath)
            .Where(p => p.EndsWith("_Mesh.asset", System.StringComparison.Ordinal))
            .Select(p => Path.GetFileName(Path.GetDirectoryName(p)))
            .Where(t => !string.IsNullOrEmpty(t) && t.Contains("_"))
            .Distinct()
            .OrderBy(t => t, System.StringComparer.Ordinal);
    }

    [Test]
    public void Retail_sheet_meshes_heightmap_orientation_has_clear_winner_on_non_flat_tiles()
    {
        var wins = new int[TerrainHeightmapMeshBinding.OrientationVariantCount];
        var rows = new List<string>();
        int voted = 0;

        foreach (string tile in SheetTiles())
        {
            if (tile == "l2_lobby")
                continue;

            string meshPath = "Assets/Resources/Data/Maps/" + tile + "/" + tile + "_Mesh.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
            if (mesh == null || mesh.vertexCount != RetailVertexCount)
                continue;

            L2TerrainInfo meta = L2TerrainInfoParser.ParseTerrainInfo0Geometry(tile);
            Assert.IsNotNull(meta, tile + " TerrainInfo0");
            var heights = TerrainHeightmapSamples.ReadBmp(meta.terrainMapPath, tile);

            var y = new float[mesh.vertexCount];
            var v = mesh.vertices;
            for (int i = 0; i < v.Length; i++)
                y[i] = v[i].y;

            float cornerY = L2Ue2Terrain.UnityCorner(
                meta.location, new TerrainGridSpec(256, 256).SheetSizeUu(meta.terrainScale)).y;
            var best = TerrainHeightmapMeshBinding.BestOrientationAgainstMeshHeights(
                heights, y, RetailVertexSide, meta.location.z, meta.terrainScale.z, cornerY, L2WorldUnits.UuToUnity);

            wins[best.Orientation]++;
            voted++;

            if (best.MedianAbsErrM > 1.0 && best.MaxAbsErrM > 5.0)
            {
                rows.Add(string.Format(CultureInfo.InvariantCulture,
                    "{0} o={1} med={2:F3} max={3:F3}", tile, best.Orientation, best.MedianAbsErrM, best.MaxAbsErrM));
            }
        }

        Assert.Greater(voted, 10, "need enough retail sheet tiles for orientation vote");

        int unanimous = wins.Max();
        int winIdx = System.Array.IndexOf(wins, unanimous);
        TestContext.WriteLine("orientation_vote=" + string.Join(",", wins)
            + " winner=" + winIdx + " tiles_at_best=" + unanimous + "/" + voted);

        Assert.AreEqual(TerrainHeightmapMeshBinding.RetailBakeOrientation, winIdx,
            "retail bake orientation must match shipped mesh proof winner");
        Assert.GreaterOrEqual(unanimous, (int)(voted * 0.6f),
            "orientation must win a majority; outliers:\n" + string.Join("\n", rows));

        foreach (string row in rows.Take(5))
            TestContext.WriteLine("outlier " + row);
    }
}
