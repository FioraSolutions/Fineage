using System.Collections.Generic;
using UnityEngine;

/// <summary>#1824: rate-limited error when the zone sends locomotion for a zero-speed entity.</summary>
public static class EntitySpawnZeroSpeedMoveLog
{
    static readonly HashSet<int> LoggedObjectIds = new HashSet<int>();

    public static void MaybeLogDisallowedMove(int objectId, float runRealSpeed, float walkRealSpeed, Vector3 origin, Vector3 dest)
    {
        if (objectId <= 0)
            return;
        if (runRealSpeed > 0.001f || walkRealSpeed > 0.001f)
            return;
        if ((origin - dest).sqrMagnitude < 0.0001f)
            return;
        if (LoggedObjectIds.Contains(objectId))
            return;

        LoggedObjectIds.Add(objectId);
        FineageLog.Error(
            FineageLogCategory.Net,
            "EntitySpawn: zero-speed entity objectId=" + objectId
            + " received MoveState with displacement (run=" + runRealSpeed + " walk=" + walkRealSpeed + ")");
    }
}