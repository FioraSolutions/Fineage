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

    /// <summary>Spawn-time visual mesh clamp; pick volumes use <see cref="NpcPickVolumeDistortedRigs"/> instead (#3054).</summary>
    public static float MaxSkinnedBoundsHeightMeters(float bodyHeightMeters) =>
        bodyHeightMeters * 2.95f + 0.4f;
}