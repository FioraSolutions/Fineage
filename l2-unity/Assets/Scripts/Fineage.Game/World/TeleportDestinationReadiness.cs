using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Whether seamless tiles around a Unity world position are already loaded.
/// </summary>
public static class TeleportDestinationReadiness
{
    public delegate void AddWantedTiles(Vector3 l2Pos, List<string> wanted);

    public static bool AreSeamlessTilesReady(
        Vector3 unityPos,
        ISet<string> loadedTiles,
        AddWantedTiles resolveWanted,
        Func<string, bool> canAttemptLoad,
        Func<string, MapTilePrefabTileLoadState.Phase> getLoadPhase = null)
    {
        if (loadedTiles == null || resolveWanted == null || canAttemptLoad == null)
            return false;

        Vector3 l2 = VectorUtils.ConvertPosUnityToL2j(unityPos);
        var wanted = new List<string>();
        resolveWanted(l2, wanted);
        for (int i = 0; i < wanted.Count; i++)
        {
            string tile = wanted[i];
            MapTilePrefabTileLoadState.Phase phase = getLoadPhase != null
                ? getLoadPhase(tile)
                : MapTilePrefabTileLoadState.Phase.Idle;
            if (!MapTileStreamingAvailability.IsTileLoadSettled(tile, loadedTiles, canAttemptLoad, phase))
                return false;
        }

        return true;
    }

    public static bool HasPendingShipTileInSeamlessSet(
        Vector3 unityPos,
        AddWantedTiles resolveWanted)
    {
        if (resolveWanted == null)
            return false;

        Vector3 l2 = VectorUtils.ConvertPosUnityToL2j(unityPos);
        var wanted = new List<string>();
        resolveWanted(l2, wanted);
        for (int i = 0; i < wanted.Count; i++)
        {
            if (MapTileCatalogGap.IsPendingInterludeShipTile(wanted[i]))
                return true;
        }

        return false;
    }
}