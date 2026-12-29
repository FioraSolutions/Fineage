using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEditor;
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

    [Test]
    public void Every_shipped_terrain_ground_prefab_root_y_matches_retail_unity_corner()
    {
        const float yTol = 0.001f;
        string mapsRoot = Path.Combine(Application.dataPath, "Resources/Data/Maps");
        var failures = new List<string>();
        int checkedTiles = 0;

        foreach (string tileDir in Directory.GetDirectories(mapsRoot))
        {
            string tile = Path.GetFileName(tileDir);
            if (!MapTileLoadPolicy.IsMapTileName(tile))
                continue;

            Vector3 sheetCorner = MapTileTerrainSheetPlacement.RequireUnityCorner(tile);
            string[] prefabPaths =
            {
                "Assets/Resources/Data/Maps/" + tile + "/" + tile + ".prefab",
                "Assets/Resources/Data/Maps/" + tile + "/UnityTerrain/" + tile + ".prefab",
            };

            foreach (string prefabAssetPath in prefabPaths)
            {
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabAssetPath);
                if (prefab == null)
                    continue;

                checkedTiles++;
                float dy = Mathf.Abs(prefab.transform.localPosition.y - sheetCorner.y);
                if (dy > yTol)
                {
                    failures.Add(tile + " " + prefabAssetPath + ": prefab Y " + prefab.transform.localPosition.y
                        + " vs retail UnityCorner Y " + sheetCorner.y + " (delta " + dy + " m)");
                }
            }
        }

        Assert.Greater(checkedTiles, 90, "expected catalog terrain sheet + UnityTerrain prefabs");
        if (failures.Count > 0)
            Assert.Fail(string.Join("\n", failures));
    }

    [Test]
    public void Every_shipped_tile_runtime_corner_matches_prefab_corner()
    {
        string mapsRoot = Path.Combine(Application.dataPath, "Resources/Data/Maps");
        var failures = new List<string>();
        int checkedTiles = 0;

        foreach (string tileDir in Directory.GetDirectories(mapsRoot))
        {
            string tile = Path.GetFileName(tileDir);
            if (!MapTileLoadPolicy.IsMapTileName(tile))
                continue;

            string prefabAssetPath = "Assets/Resources/Data/Maps/" + tile + "/" + tile + ".prefab";
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabAssetPath);
            if (prefab == null)
                continue;

            checkedTiles++;
            Vector3 sheetCorner = MapTileTerrainSheetPlacement.RequireUnityCorner(tile);
            Vector3 prefabPivot = prefab.transform.localPosition;
            if (!PrefabPivotMatchesResolvedCorner(tile, sheetCorner, prefabPivot, out string why))
                failures.Add(tile + ": " + why);
        }

        Assert.Greater(checkedTiles, 40, "expected catalog terrain prefabs");
        if (failures.Count > 0)
            Assert.Fail(string.Join("\n", failures));
    }

    [TestCase("17_24")]
    [TestCase("16_25")]
    public void Wrong_GeneratedSectorCounter_does_not_shift_runtime_corner(string tile)
    {
        string infoPath = Path.Combine(Application.dataPath, "Resources/Data/Maps", tile, "Meta", "TerrainInfo0.txt");
        L2DecoTerrainInfo0Reader.TerrainMeta meta = L2DecoTerrainInfo0Reader.Load(tile, infoPath);
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
            "Assets/Resources/Data/Maps/" + tile + "/" + tile + ".prefab");
        Assert.IsNotNull(prefab, tile + ".prefab");

        Vector3 sheetCorner = MapTileTerrainSheetPlacement.UnityCornerFromMeta(meta);
        Assert.IsTrue(
            PrefabPivotMatchesResolvedCorner(tile, sheetCorner, prefab.transform.localPosition, out string why),
            tile + " placement must ignore GeneratedSectorCounter=" + meta.GeneratedSectorCounter + "; " + why);
    }

    /// <summary>
    /// Baked prefabs use one of three X/Z pivots: full sheet corner (recent rebakes e.g. Dion),
    /// sheet corner minus 128 UU on Unity X/Z (most TI / shore tiles), or normalized
    /// <c>(-128 UU, *, -128 UU)</c> local. Root Y always matches retail
    /// <see cref="L2Ue2Terrain.UnityCorner"/>; streaming still overwrites the full position via
    /// <see cref="MapTileTerrainSheetPlacement.ApplyTerrainCorner"/>.
    /// </summary>
    static bool PrefabPivotMatchesResolvedCorner(
        string tile,
        Vector3 sheetCorner,
        Vector3 prefabPivot,
        out string failure)
    {
        failure = null;
        const float yTol = 0.001f;
        const float tol = 0.05f;
        if (Mathf.Abs(prefabPivot.y - sheetCorner.y) > yTol)
        {
            failure = "prefab Y " + prefabPivot.y + " vs retail UnityCorner Y " + sheetCorner.y + " (" + tile + ")";
            return false;
        }

        if (Vector3.Distance(sheetCorner, prefabPivot) <= tol)
            return true;

        float uu128 = 128f * L2WorldUnits.UuToUnity;
        Vector3 legacyPivot = sheetCorner + new Vector3(-uu128, 0f, -uu128);
        if (Vector3.Distance(legacyPivot, prefabPivot) <= tol)
            return true;

        Vector3 normalized = new Vector3(-uu128, sheetCorner.y, -uu128);
        if (Vector3.Distance(normalized, prefabPivot) <= tol)
            return true;

        failure = "sheet corner " + sheetCorner + " / legacy pivot " + legacyPivot
            + " vs prefab " + prefabPivot + " (" + tile + ")";
        return false;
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
        float extent = 256f * meta.ScaleX * L2WorldUnits.UuToUnity;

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