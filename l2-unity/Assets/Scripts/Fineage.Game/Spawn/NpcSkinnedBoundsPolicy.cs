using UnityEngine;

public static class NpcSkinnedBoundsPolicy
{
    /// <summary>
    /// Collision height in meters (npcgrp <c>collision_height</c> after ÷ 52.5 is the retail cylinder half-extent).
    /// Used at spawn to disable structurally oversized skinned renderers on the visible mesh, not for pick volumes.
    /// </summary>
    public static float ExpectedBodyHeightMeters(float? collisionHeightMeters, float defaultMeters = 1.8f)
    {
        if (!collisionHeightMeters.HasValue)
            return defaultMeters;
        return Mathf.Max(0.5f, collisionHeightMeters.Value);
    }

    /// <summary>Spawn-time visual mesh clamp and pick-volume plausibility ceiling (#3054).</summary>
    public static float MaxSkinnedBoundsHeightMeters(float bodyHeightMeters) =>
        bodyHeightMeters * 2.95f + 0.4f;

    /// <summary>
    /// Measured Wait/death pick AABB in pawn-root local space is implausible when any axis
    /// exceeds the retail collision cylinder scaled by <see cref="MaxSkinnedBoundsHeightMeters"/>.
    /// </summary>
    public static bool ExceedsRetailPickPlausibility(
        Vector3 measuredSizeLocal,
        float collisionRadiusMeters,
        float collisionHalfHeightMeters)
    {
        if (collisionRadiusMeters <= 0f || collisionHalfHeightMeters <= 0f)
            return false;

        float maxVertical = MaxSkinnedBoundsHeightMeters(
            ExpectedBodyHeightMeters(collisionHalfHeightMeters));
        if (measuredSizeLocal.y > maxVertical)
            return true;

        float footprintDiameter = Mathf.Max(collisionRadiusMeters * 2f, 0.5f);
        float maxHorizontal = MaxSkinnedBoundsHeightMeters(footprintDiameter);
        return Mathf.Max(measuredSizeLocal.x, measuredSizeLocal.z) > maxHorizontal;
    }
}