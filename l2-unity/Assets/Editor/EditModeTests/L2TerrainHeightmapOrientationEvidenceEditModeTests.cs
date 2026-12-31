using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>#2937: per-tile orientation evidence for Claude review (logs table, does not gate CI).</summary>
public sealed class L2TerrainHeightmapOrientationEvidenceEditModeTests
{
    const int RetailVertexSide = 257;
    const int RetailVertexCount = RetailVertexSide * RetailVertexSide;
    const double SymmetryEpsilonM = 0.02;
    const double FlatHeightSpanM = 0.25;

    [Test]
    public void Log_orientation_outlier_evidence_table_for_retail_sheet_meshes()
    {
        var rows = new List<string>();
        rows.Add("tile|best_o|med_best_m|second_o|med_second_m|hm_span_m|class|notes");

        foreach (string tile in RetailSheetTiles())
        {
            if (!TryLoadRetailSheetTile(tile, out L2TerrainInfo meta, out TerrainHeightmapSamples heights, out float[] meshY))
                continue;

            float cornerY = L2Ue2Terrain.UnityCorner(
                meta.location, new TerrainGridSpec(256, 256).SheetSizeUu(meta.terrainScale)).y;
            var scores = TerrainHeightmapMeshBinding.ScoreAllOrientationsAgainstMeshHeights(
                heights, meshY, RetailVertexSide, meta.location.z, meta.terrainScale.z, cornerY, L2WorldUnits.UuToUnity);

            int bestO = 0;
            double bestMed = scores[0].MedianAbsErrM;
            int secondO = -1;
            double secondMed = double.PositiveInfinity;
            for (int o = 1; o < scores.Length; o++)
            {
                if (scores[o].MedianAbsErrM < bestMed)
                {
                    secondO = bestO;
                    secondMed = bestMed;
                    bestO = o;
                    bestMed = scores[o].MedianAbsErrM;
                }
                else if (scores[o].MedianAbsErrM < secondMed)
                {
                    secondO = o;
                    secondMed = scores[o].MedianAbsErrM;
                }
            }

            double hmSpanM = HeightmapSpanMeters(heights, meta.location.z, meta.terrainScale.z);
            string cls = Classify(scores, bestO, bestMed, secondMed, hmSpanM);
            string notes = "";
            double medO1 = scores[TerrainHeightmapMeshBinding.RetailBakeOrientation].MedianAbsErrM;
            if (bestO != TerrainHeightmapMeshBinding.RetailBakeOrientation)
                notes = "best!=retail_o1 med_o1=" + medO1.ToString("F3", CultureInfo.InvariantCulture);

            rows.Add(string.Join("|",
                tile,
                bestO.ToString(CultureInfo.InvariantCulture),
                bestMed.ToString("F3", CultureInfo.InvariantCulture),
                secondO.ToString(CultureInfo.InvariantCulture),
                secondMed.ToString("F3", CultureInfo.InvariantCulture),
                hmSpanM.ToString("F3", CultureInfo.InvariantCulture),
                cls,
                notes));
        }

        foreach (string line in rows)
            TestContext.WriteLine(line);

        Assert.Greater(rows.Count, 12, "need orientation evidence rows");
    }

    static IEnumerable<string> RetailSheetTiles()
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

    static bool TryLoadRetailSheetTile(string tile, out L2TerrainInfo meta, out TerrainHeightmapSamples heights, out float[] meshY)
    {
        meta = null;
        heights = null;
        meshY = null;
        if (tile == "l2_lobby")
            return false;

        string meshPath = "Assets/Resources/Data/Maps/" + tile + "/" + tile + "_Mesh.asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
        if (mesh == null || mesh.vertexCount != RetailVertexCount)
            return false;

        meta = L2TerrainInfoParser.ParseTerrainInfo0Geometry(tile);
        if (meta == null)
            return false;
        heights = TerrainHeightmapSamples.ReadBmp(meta.terrainMapPath, tile);
        meshY = new float[mesh.vertexCount];
        var v = mesh.vertices;
        for (int i = 0; i < v.Length; i++)
            meshY[i] = v[i].y;
        return true;
    }

    static double HeightmapSpanMeters(TerrainHeightmapSamples heights, float locationZUu, float scaleZUu)
    {
        ushort min = ushort.MaxValue;
        ushort max = ushort.MinValue;
        for (int y = 0; y < heights.Height; y++)
        {
            for (int x = 0; x < heights.Width; x++)
            {
                ushort t = heights.Texel(x, y);
                if (t < min) min = t;
                if (t > max) max = t;
            }
        }
        double minM = L2Ue2Terrain.HeightUu(min, locationZUu, scaleZUu) * L2WorldUnits.UuToUnity;
        double maxM = L2Ue2Terrain.HeightUu(max, locationZUu, scaleZUu) * L2WorldUnits.UuToUnity;
        return maxM - minM;
    }

    static string Classify(
        TerrainHeightmapMeshBinding.OrientationScore[] scores,
        int bestO,
        double bestMed,
        double secondMed,
        double hmSpanM)
    {
        if (hmSpanM < FlatHeightSpanM)
            return "flat";

        int tied = 0;
        for (int o = 0; o < scores.Length; o++)
        {
            if (scores[o].MedianAbsErrM - bestMed <= SymmetryEpsilonM)
                tied++;
        }
        if (tied >= 2)
            return "symmetric_vote";

        if (bestMed > 1.0 && secondMed > 1.0)
            return "high_error_all";

        if (bestO != TerrainHeightmapMeshBinding.RetailBakeOrientation && bestMed + 0.1 < scores[TerrainHeightmapMeshBinding.RetailBakeOrientation].MedianAbsErrM)
            return "genuine_diff";

        if (bestO == TerrainHeightmapMeshBinding.RetailBakeOrientation)
            return "retail_winner";

        return "outlier_weak";
    }
}