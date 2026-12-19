using UnityEngine;

public static partial class L2NameplateAnchor
{
    public static float CollisionHeightToUnityMeters(float collisionHeight)
    {
        if (collisionHeight <= 0.0001f)
            return DefaultCollisionHeightMeters;

        // Raw Interlude UU half-heights are typically ~3..40; converted meters are usually under ~1.
        if (collisionHeight > 2.5f)
            return collisionHeight / L2WorldUnits.UuPerMeter;

        return collisionHeight;
    }

    public static float HeightFromFeet(float collisionHeight, float headHeightOffset)
    {
        float ch = CollisionHeightToUnityMeters(collisionHeight);
        return 2f * ch + headHeightOffset;
    }

    /// <summary>
    /// Interlude capsule half-height → standing head bone is near feet + 2×CH (see <see cref="HeightFromFeet"/>).
    /// Bones below ~upper chest are death poses or misnamed imports; reject them so name/say use the CH fallback.
    /// </summary>
    public const float StandingHeadBoneMinFraction = 0.82f;

    public const float StandingHeadBoneMaxFraction = 1.6f;

    public static bool IsStandingHeadBoneLocalY(
        float localYFromFeet,
        float collisionHeight,
        float minFraction = StandingHeadBoneMinFraction,
        float maxFraction = StandingHeadBoneMaxFraction)
    {
        if (collisionHeight <= 0.0001f)
            return true;

        float expected = HeightFromFeet(collisionHeight, 0f);
        if (expected <= 0.05f)
            return true;

        float minY = expected * minFraction;
        float maxY = expected * maxFraction;
        return localYFromFeet >= minY && localYFromFeet <= maxY;
    }
}
