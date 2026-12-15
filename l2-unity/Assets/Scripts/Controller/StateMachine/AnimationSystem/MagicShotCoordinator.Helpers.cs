using System.Collections.Generic;
using UnityEngine;

public static partial class MagicShotCoordinator
{
    private static void CleanupStaleSessions(float now)
    {
        if (SessionsByObjectId.Count == 0)
        {
            return;
        }

        List<int> staleObjectIds = null;
        foreach (KeyValuePair<int, ShotSession> pair in SessionsByObjectId)
        {
            if (now - pair.Value.LastUpdatedTime > StaleSessionLifetimeSeconds)
            {
                if (staleObjectIds == null)
                {
                    staleObjectIds = new List<int>();
                }

                staleObjectIds.Add(pair.Key);
            }
        }

        if (staleObjectIds == null)
        {
            return;
        }

        for (int i = 0; i < staleObjectIds.Count; i++)
        {
            SessionsByObjectId.Remove(staleObjectIds[i]);
        }
    }
}
