#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Mesh-only retail rebake for #2937 (preserves committed _Layers/_Splatmaps).
/// FINEAGE_INTERLUDE_TILES=19_18,20_18
/// -executeMethod L2TerrainBaker2937RebakeCli.RunCli
/// </summary>
public static class L2TerrainBaker2937RebakeCli
{
    public static void RunCli()
    {
        string tiles = Environment.GetEnvironmentVariable("FINEAGE_INTERLUDE_TILES");
        if (string.IsNullOrWhiteSpace(tiles))
        {
            Debug.LogError("[L2TerrainBaker2937RebakeCli] FINEAGE_INTERLUDE_TILES is not set.");
            EditorApplication.Exit(1);
            return;
        }

        bool ok = true;
        foreach (string raw in tiles.Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries))
        {
            string tile = raw.Trim();
            if (!TerrainConverter.ConvertTerrainMeshOnlyForMap(tile))
            {
                Debug.LogError("[L2TerrainBaker2937RebakeCli] rebake failed for " + tile);
                ok = false;
            }
            else
            {
                Debug.Log("[L2TerrainBaker2937RebakeCli] rebaked " + tile);
            }
        }

        AssetDatabase.SaveAssets();
        EditorApplication.Exit(ok ? 0 : 1);
    }
}
#endif