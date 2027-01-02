using UnityEngine;

/// <summary>
/// Per-actor StaticMesh visibility radius from official L2 LOD metadata and l2.ini clip bands (#1692).
/// </summary>
public static class L2StaticMeshLodDistancePolicy
{
    /// <summary>
    /// World-space max draw distance in meters from the visibility origin, or positive infinity when range culling is off.
    /// </summary>
    public static float MaxDrawDistanceMeters(
        L2InterludeStaticMeshActorRender flags,
        L2StaticMeshClipDistances.DrawBands bands)
    {
        if (flags == null)
        {
            Debug.LogError("[StaticMeshLod] null render flags on StaticMeshActor");
            return 0f;
        }

        if (flags.bIgnoredRange)
            return float.PositiveInfinity;

        if (flags.hasL2LodViewDuration && flags.hasL2CurrentLod && flags.l2CurrentLod > 0)
            return bands.StaticMeshMeters;

        if (flags.hasL2LodViewDuration)
            return bands.StaticMeshLodMeters;

        return bands.StaticMeshMeters;
    }

    public static bool ShouldCull(
        float distanceMeters,
        L2InterludeStaticMeshActorRender flags,
        L2StaticMeshClipDistances.DrawBands bands)
    {
        float max = MaxDrawDistanceMeters(flags, bands);
        if (float.IsPositiveInfinity(max))
            return false;
        return distanceMeters > max;
    }
}