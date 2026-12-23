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
        IReadOnlyCollection<string> loadedTiles,
        AddWantedTiles resolveWanted,
        System.Func<string, bool> canAttemptLoad)
    {
        if (loadedTiles == null || resolveWanted == null || canAttemptLoad == null)
            return false;

        Vector3 l2 = VectorUtils.ConvertPosUnityToL2j(unityPos);
        var wanted = new List<string>();
        resolveWanted(l2, wanted);
        for (int i = 0; i < wanted.Count; i++)
        {
            string tile = wanted[i];
            if (loadedTiles.Contains(tile))
                continue;
            if (canAttemptLoad(tile))
                return false;
        }

        return true;
    }
}