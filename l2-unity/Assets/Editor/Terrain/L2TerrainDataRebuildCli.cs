#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Rebuilds a tile's TerrainData from its own Meta/TerrainInfo0.txt — the same
/// <see cref="L2TerrainGeneratorTool.GenerateTerrainForMap"/> path the normal bake uses, so the
/// terrain size comes from <c>GeneratedSectorCounter × TerrainScale</c> and is never written by hand.
///
/// Needed when a tile's committed TerrainData predates the terrain-size contract and still reports
/// size (0, 0, 0): the converter and every height query must fail loudly on that, so the tile has to be
/// regenerated before it can be meshed again.
///
/// Unity -batchmode (NO -nographics: texture arrays need GPU Blit)
///   -executeMethod L2TerrainDataRebuildCli.RunCli
/// Env: FINEAGE_INTERLUDE_TILES=20_22,21_21[,...]
/// </summary>
public static class L2TerrainDataRebuildCli
{
    public static void RunCli()
    {
        string raw = Environment.GetEnvironmentVariable("FINEAGE_INTERLUDE_TILES") ?? "";
        string[] tiles = raw.Split(new[] { ',', ' ', '\n', '\r', '\t' }, StringSplitOptions.RemoveEmptyEntries);

        bool ok = tiles.Length > 0;
        if (!ok)
        {
            Debug.LogError("[TerrainDataRebuild] FINEAGE_INTERLUDE_TILES is empty; naming no tile is not a success.");
        }

        foreach (string tile in tiles)
        {
            string id = tile.Trim();
            try
            {
                Terrain terrain = L2TerrainGeneratorTool.GenerateTerrainForMap(id);
                if (terrain == null)
                {
                    Debug.LogError("[TerrainDataRebuild] " + id + ": generator returned no terrain.");
                    ok = false;
                    continue;
                }

                TerrainData data = terrain.terrainData;
                Vector3 size = data.size;
                if (!(size.x > 0f && size.y > 0f && size.z > 0f))
                {
                    Debug.LogError("[TerrainDataRebuild] " + id + ": regenerated TerrainData still has size "
                        + size + "; check GeneratedSectorCounter/TerrainScale in Meta/TerrainInfo0.txt.");
                    ok = false;
                    continue;
                }

                Debug.Log("[TerrainDataRebuild] " + id + ": TerrainData size " + size
                    + ", heightmap " + data.heightmapResolution);
                UnityEngine.Object.DestroyImmediate(terrain.gameObject);
            }
            catch (Exception e)
            {
                Debug.LogError("[TerrainDataRebuild] " + id + " failed: " + e);
                ok = false;
            }
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        EditorApplication.Exit(ok ? 0 : 1);
    }
}
#endif
