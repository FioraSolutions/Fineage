using System;
using UnityEngine;

/// <summary>
/// Places the baked terrain sheet mesh in the same Unity world frame as static meshes and pawns.
/// Corner comes from <c>TerrainInfo0.txt</c> via <see cref="L2Ue2Terrain.UnityCorner"/>, not from
/// the shipped prefab transform (many tiles still carry the normalized editor offset).
/// </summary>
public static class MapTileTerrainSheetPlacement
{
    public static string TerrainInfoResourcesPath(string tile) =>
        "Data/Maps/" + tile + "/Meta/TerrainInfo0";

    public static Vector3 UnityCornerFromMeta(L2DecoTerrainInfo0Reader.TerrainMeta meta)
    {
        var locationUu = new Vector3(meta.OriginX, meta.OriginY, meta.OriginZ);
        var scaleUu = new Vector3(meta.ScaleX, meta.ScaleY, meta.ScaleZ);
        TerrainGridSpec grid = L2Ue2Terrain.ShippedTilePlacementGrid(meta.MapName);
        return L2Ue2Terrain.UnityCorner(locationUu, grid.SheetSizeUu(scaleUu));
    }

    public static Vector3 RequireUnityCorner(string tile)
    {
        if (string.IsNullOrEmpty(tile))
        {
            throw new ArgumentException("[MapTileTerrain] tile id is required", nameof(tile));
        }

        TextAsset info = Resources.Load<TextAsset>(TerrainInfoResourcesPath(tile));
        if (info == null)
        {
            throw new InvalidOperationException(
                "[MapTileTerrain] " + tile + ": missing Resources/" + TerrainInfoResourcesPath(tile) + ".txt;"
                + " cannot place the terrain sheet in world space");
        }

        bool allowMissingQuadVisibility = Resources.Load<TextAsset>(
                "Data/Maps/" + tile + "/Meta/terrain_height_unavailable") != null;
        L2DecoTerrainInfo0Reader.TerrainMeta meta = L2DecoTerrainInfo0Reader.LoadFromText(
            tile,
            info.text,
            TerrainInfoResourcesPath(tile),
            allowMissingQuadVisibility);
        return UnityCornerFromMeta(meta);
    }

    public static void ApplyTerrainCorner(string tile, Transform terrain)
    {
        if (terrain == null)
        {
            throw new ArgumentNullException(nameof(terrain));
        }

        terrain.position = RequireUnityCorner(tile);
    }
}