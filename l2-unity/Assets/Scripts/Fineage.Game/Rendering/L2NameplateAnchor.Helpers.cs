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
    /// Interlude pawn Location is capsule centre (feet + CH); the standing skull sits at feet + 2×CH.
    /// Local Y of the capsule top without name offset.
    /// </summary>
    public static float CapsuleTopLocalYFromFeet(float collisionHeight) =>
        HeightFromFeet(collisionHeight, 0f);

    /// <summary>
    /// Slop below capsule top before we treat the bone as death pose / wrong rig and use feet + 2×CH instead.
    /// </summary>
    public const float HeadBoneBelowCapsuleTopToleranceMeters = 0.04f;

    /// <summary>
    /// Interlude name base follows the standing collision cylinder top, not rig attachment nubs above it.
    /// </summary>
    public const float HeadBoneAboveCapsuleTopToleranceMeters = 0.02f;

    /// <summary>
    /// Whether a resolved head bone should drive <see cref="L2OverheadAnchor"/> instead of feet + 2×CH.
    /// </summary>
    public static bool ShouldTrustHeadBoneForOverhead(
        float headLocalYFromFeet,
        float collisionHeight,
        float belowTopToleranceMeters = HeadBoneBelowCapsuleTopToleranceMeters,
        float aboveTopToleranceMeters = HeadBoneAboveCapsuleTopToleranceMeters)
    {
        if (collisionHeight <= 0.0001f)
            return true;

        float capsuleTop = CapsuleTopLocalYFromFeet(collisionHeight);
        if (capsuleTop <= 0.05f)
            return true;

        if (headLocalYFromFeet < capsuleTop - belowTopToleranceMeters)
            return false;

        if (headLocalYFromFeet > capsuleTop + aboveTopToleranceMeters)
            return false;

        return true;
    }
}
