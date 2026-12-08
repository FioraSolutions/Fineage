using System;
using System.Collections.Generic;
using UnityEngine;
using VContainer;

public sealed partial class CombatFacingService : MonoBehaviour
{
    /// <summary>Bow / magic: face the target until the owner action calls <see cref="EndFollow(int)"/>.</summary>
    public void BeginFollow(int objectId, Transform actor, Transform target, int headingUnitsPerSecond = L2PawnYaw.RotationRateYaw)
    {
        Tracker.BeginFollow(objectId, actor, target, headingUnitsPerSecond);
    }

    /// <summary>Melee / non-bow physical skill: turn toward the target at swing start, then stop by itself.</summary>
    public void TurnOnce(int objectId, Transform actor, Transform target, int headingUnitsPerSecond = L2PawnYaw.RotationRateYaw)
    {
        Tracker.TurnOnce(objectId, actor, target, headingUnitsPerSecond);
    }

    public void EndFollow(int objectId)
    {
        EndFollow(objectId, "explicit");
    }
}
