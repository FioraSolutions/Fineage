using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Interlude client map tiles that are not yet listed in <see cref="TileStreamingManifest"/>.
/// </summary>
public static class MapTileCatalogGap
{
    static readonly HashSet<string> Logged = new HashSet<string>();

    public static bool IsPendingInterludeShipTile(string tile)
    {
        if (!MapTileLoadPolicy.IsMapTileName(tile))
            return false;
        if (TileStreamingManifest.Contains(tile))
            return false;
        return InterludeClientMapCatalog.Contains(tile);
    }

    public static void LogShipTileMissingFromStreamingCatalogOnce(string tile)
    {
        if (!IsPendingInterludeShipTile(tile))
            return;
        if (Logged.Contains(tile))
            return;

        Logged.Add(tile);
        MapTileMissingException missing = MapTileLoadPolicy.Missing(tile);
        Debug.LogError(missing.Message);
    }
}