using System;
using UnityEngine;

public sealed partial class L2PawnRange
{
    public static float AdjustSkipMetersStatic() => VectorUtils.ConvertL2UuToMeters(AdjustSkipUu);

    public static float ChaseVisualMaxDriftMetersStatic() =>
        VectorUtils.ConvertL2UuToMeters(ChaseVisualMaxDriftUu);

    public float AdjustSkipMeters()
    {
        return AdjustSkipMetersStatic();
    }

    public bool IsBow(Entity entity) => CombatStyleEntity.IsRanged(entity);

    public Vector3 StopPointOnDistRing(Vector3 origin, Vector3 pawnLocation, float distMeters)
    {
        Vector3 fromPawn = VectorUtils.To2D(origin) - VectorUtils.To2D(pawnLocation);
        fromPawn.y = 0f;
        float mag = fromPawn.magnitude;
        if (mag < 0.001f || distMeters <= 0.01f)
            return origin;

        Vector3 dir = fromPawn / mag;
        return new Vector3(pawnLocation.x, origin.y, pawnLocation.z) + dir * distMeters;
    }

    public bool ShouldSkipCharInfoPositionSnap(Entity entity, Vector3 newPos)
    {
        if (!(entity is UserEntity))
            return false;

        float d = VectorUtils.Distance2D(entity.transform.position, newPos);
        if (d <= 0.15f)
            return true;

        if (HasReachedPawnDist(entity) && d < AdjustSkipMeters())
            return true;

        return IsBow(entity) && d < AdjustSkipMeters();
    }
}