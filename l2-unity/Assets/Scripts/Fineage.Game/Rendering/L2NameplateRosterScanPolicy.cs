/// <summary>
/// Throttles full-world nameplate roster upserts while keeping near / new / immediate paths fresh (#2974 / #3066).
/// </summary>
public static class L2NameplateRosterScanPolicy
{
    public const float NearRefreshDistanceMeters = 18f;
    public const int FarStaggerPeriodFrames = 4;

    public static float NearRefreshDistanceSq => NearRefreshDistanceMeters * NearRefreshDistanceMeters;

    /// <summary>
    /// Remote entities already tracked and far from the listener are upserted on a staggered cadence.
    /// Untracked ids always refresh so spawn-in-range and despawn cleanup stay immediate.
    /// </summary>
    public static bool ShouldRefreshRosterEntity(
        int entityId,
        int frameCount,
        float sqrDistanceToPlayer,
        bool alreadyTracked)
    {
        if (!alreadyTracked)
            return true;
        if (sqrDistanceToPlayer <= NearRefreshDistanceSq)
            return true;
        return (entityId + frameCount) % FarStaggerPeriodFrames == 0;
    }
}