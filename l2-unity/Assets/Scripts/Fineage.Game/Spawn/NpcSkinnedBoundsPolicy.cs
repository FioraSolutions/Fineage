using UnityEngine;

public static class NpcSkinnedBoundsPolicy
{
    /// <summary>
    /// Collision height in meters (npcgrp <c>collision_height</c> after ÷ 52.5 is the retail cylinder half-extent).
    /// </summary>
    public static float ExpectedBodyHeightMeters(float? collisionHeightMeters, float defaultMeters = 1.8f)
    {
        if (!collisionHeightMeters.HasValue)
            return defaultMeters;
        return Mathf.Max(0.5f, collisionHeightMeters.Value);
    }

    public static float MaxSkinnedBoundsHeightMeters(float bodyHeightMeters) =>
        bodyHeightMeters * 2.95f + 0.4f;

    /// <summary>Retail cylinder diameter (meters) from collision radius.</summary>
    public static float RetailCylinderDiameterMeters(float collisionRadiusMeters) =>
        Mathf.Max(0.2f, collisionRadiusMeters * 2f);

    /// <summary>Max horizontal extent for a plausible measured pick body AABB vs retail cylinder diameter.</summary>
    public static float MaxSkinnedBoundsDiameterMeters(float collisionRadiusMeters) =>
        MaxSkinnedBoundsHeightMeters(RetailCylinderDiameterMeters(collisionRadiusMeters));

    static float BodyHeightMetersFromCollisionHalfHeight(float collisionHalfHeightMeters) =>
        ExpectedBodyHeightMeters(collisionHalfHeightMeters * 2f);

    /// <summary>
    /// When baked Wait/death skinned bounds exceed retail-relative limits, discard the entire mesh box (#3054).
    /// </summary>
    public static bool IsMeasuredPickBodyBoundsPlausible(
        Bounds rootLocal,
        float collisionRadiusMeters,
        float collisionHalfHeightMeters)
    {
        if (collisionRadiusMeters <= 0f || collisionHalfHeightMeters <= 0f)
            return false;

        float maxHeight = MaxSkinnedBoundsHeightMeters(
            BodyHeightMetersFromCollisionHalfHeight(collisionHalfHeightMeters));
        float maxDiameter = MaxSkinnedBoundsDiameterMeters(collisionRadiusMeters);
        float horizontal = Mathf.Max(rootLocal.size.x, rootLocal.size.z);

        return rootLocal.size.y <= maxHeight && horizontal <= maxDiameter;
    }
}