using System;
using System.Collections.Generic;

/// <summary>
/// When seamless streaming should schedule another load attempt for a tile.
/// </summary>
public static class MapTileStreamingAvailability
{
    public static bool ShouldScheduleLoad(
        string tile,
        ISet<string> loadedTiles,
        Func<string, bool> canLoadTile,
        MapTilePrefabTileLoadState.Phase phase)
    {
        if (loadedTiles == null || canLoadTile == null)
            return false;
        if (loadedTiles.Contains(tile))
            return false;
        if (!canLoadTile(tile))
            return false;
        if (phase == MapTilePrefabTileLoadState.Phase.Failed)
            return false;
        return true;
    }

    public static bool IsTileLoadSettled(
        string tile,
        ISet<string> loadedTiles,
        Func<string, bool> canLoadTile,
        MapTilePrefabTileLoadState.Phase phase)
    {
        if (loadedTiles == null || canLoadTile == null)
            return false;
        if (loadedTiles.Contains(tile))
            return true;
        if (!canLoadTile(tile))
        {
            if (MapTileCatalogGap.IsPendingInterludeShipTile(tile))
            {
                MapTileCatalogGap.LogShipTileMissingFromStreamingCatalogOnce(tile);
                return false;
            }

            return true;
        }
        if (phase == MapTilePrefabTileLoadState.Phase.Failed)
            return true;
        return false;
    }
}