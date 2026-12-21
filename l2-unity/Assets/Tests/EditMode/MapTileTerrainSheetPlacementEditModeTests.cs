using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Terrain sheet placement uses <see cref="L2Ue2Terrain.UnityCorner"/> from TerrainInfo0.
/// Static meshes and pawns use that world frame; a normalized prefab offset leaves no ground
/// under the player (e.g. Dion <c>20_22</c>).
/// </summary>
public sealed class MapTileTerrainSheetPlacementEditModeTests
{
    [Test]
    public void Every_shipped_tile_resolves_a_world_corner_from_terraininfo()
    {
        string mapsRoot = Path.Combine(Application.dataPath, "Resources/Data/Maps");
        var failures = new List<string>();
        int checkedTiles = 0;

        foreach (string tileDir in Directory.GetDirectories(mapsRoot))
        {
            string tile = Path.GetFileName(tileDir);
            if (!MapTileLoadPolicy.IsMapTileName(tile))
                continue;

            string infoPath = Path.Combine(tileDir, "Meta", "TerrainInfo0.txt");
            string prefabPath = Path.Combine(tileDir, tile + ".prefab");
            if (!File.Exists(infoPath) || !File.Exists(prefabPath))
                continue;

            checkedTiles++;
            try
            {
                Vector3 corner = MapTileTerrainSheetPlacement.RequireUnityCorner(tile);
                if (!IsFinite(corner))
                    failures.Add(tile + ": corner is not finite " + corner);
            }
            catch (Exception ex)
            {
                failures.Add(tile + ": " + ex.Message);
            }
        }

        Assert.Greater(checkedTiles, 40, "expected catalog tiles with terrain meshes");
        if (failures.Count > 0)
            Assert.Fail(string.Join("\n", failures));
    }

    static bool IsFinite(Vector3 v)
    {
        return !float.IsNaN(v.x) && !float.IsNaN(v.y) && !float.IsNaN(v.z)
            && !float.IsInfinity(v.x) && !float.IsInfinity(v.y) && !float.IsInfinity(v.z);
    }

    [Test]
    public void Giran_22_22_corner_covers_town_teleport()
    {
        const string tile = "22_22";
        Vector3 corner = MapTileTerrainSheetPlacement.RequireUnityCorner(tile);
        string infoPath = Path.Combine(Application.dataPath, "Resources/Data/Maps", tile, "Meta", "TerrainInfo0.txt");
        L2DecoTerrainInfo0Reader.TerrainMeta meta = L2DecoTerrainInfo0Reader.Load(tile, infoPath);
        float extent = meta.GeneratedSectorCounter * meta.ScaleX * L2WorldUnits.UuToUnity;

        const float giranTeleportX = 2830.476f;
        const float giranTeleportZ = 1588.571f;
        Assert.GreaterOrEqual(giranTeleportX, corner.x - 0.5f, "Giran teleport X below terrain min");
        Assert.LessOrEqual(giranTeleportX, corner.x + extent + 0.5f, "Giran teleport X above terrain max");
        Assert.GreaterOrEqual(giranTeleportZ, corner.z - 0.5f, "Giran teleport Z below terrain min");
        Assert.LessOrEqual(giranTeleportZ, corner.z + extent + 0.5f, "Giran teleport Z above terrain max");
    }

    [Test]
    public void Dion_20_22_corner_covers_town_static_mesh_extent()
    {
        const string tile = "20_22";
        string infoPath = Path.Combine(Application.dataPath, "Resources/Data/Maps", tile, "Meta", "TerrainInfo0.txt");
        L2DecoTerrainInfo0Reader.TerrainMeta meta = L2DecoTerrainInfo0Reader.Load(tile, infoPath);
        Vector3 corner = MapTileTerrainSheetPlacement.UnityCornerFromMeta(meta);
        float extent = 256f * meta.ScaleX * L2WorldUnits.UuToUnity;

        // Representative Dion static mesh (town square) must lie over the sheet span.
        const float sampleX = 2567.7f;
        const float sampleZ = 413.3f;
        Assert.GreaterOrEqual(sampleX, corner.x - 0.5f, "town X below terrain min");
        Assert.LessOrEqual(sampleX, corner.x + extent + 0.5f, "town X above terrain max");
        Assert.GreaterOrEqual(sampleZ, corner.z - 0.5f, "town Z below terrain min");
        Assert.LessOrEqual(sampleZ, corner.z + extent + 0.5f, "town Z above terrain max");
    }
}